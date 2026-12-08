using CoopBridge;
using System;
using System.Collections.Generic;
using System.Globalization;
using TaleWorlds.CampaignSystem;

namespace LivingCharacters
{
    /// <summary>
    /// 把某个英雄相关的记忆整理成可显示的行（服务端用；客户端本地兜底用同一套格式）。
    /// `local: null` 表示**不按"和我有关"过滤**，取所有观察者记录的、涉及这个英雄的记忆——
    /// 这正是"百科里能看到这个人的全部事件"需要的那份数据。
    /// </summary>
    internal static class HeroEventsLines
    {
        private const int MaxRecordsToScan = 400;

        /// <summary>
        /// 结构化行的前缀。**为什么不在服务端直接拼好句子**：
        /// 专用服务器没有中文语言包，`Hero.Name.ToString()` 出来的是英文（"Wusur of the Jawwal"），
        /// 拼进去之后客户端没法翻。所以服务端只发「谁、对谁、发生了什么」的 id，
        /// 由客户端用**它自己的语言**查名字再拼（见 <see cref="HeroEventText"/>）。
        ///
        /// 格式：`@1|kind|actorId|targetId|objectId|victimId|day|兜底文本`（兜底文本里的 '|' 会被替换掉）。
        /// `day` 是游戏内绝对天数（`CampaignTime.ToDays`），客户端拿它当月历，塞进原版「事件记录」列表时用。
        /// </summary>
        internal const string StructuredPrefix = "@1|";

        public static string[] BuildLines(string heroId, int maxLines, out int total)
        {
            total = 0;
            List<string> lines = new List<string>();
            Hero hero = SafeFindHero(heroId);
            if (hero == null)
            {
                lines.Add("· 没有这个角色的记录");
                return lines.ToArray();
            }

            List<MemoryRecord> records = MemoryStore.Instance.GetRecent(hero, null, MaxRecordsToScan)
                ?? new List<MemoryRecord>();
            total = records.Count;

            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < records.Count && lines.Count < maxLines; i++)
            {
                MemoryRecord record = records[i];
                if (record == null || string.IsNullOrEmpty(record.Kind))
                {
                    continue;
                }
                string actor;
                string target;
                string kind;
                if (!Resolve(record, heroId, out actor, out target, out kind))
                {
                    continue;
                }
                // 去重键用**解出来的方向**，不是原始的 observer/subject：
                // 同一条事件常常存了两份（battle 双向各一条、kin_executed 每个亲属一条），
                // 按原始方向去重会漏，同一个人的页面上就会出现两三条一模一样的句子。
                string key = kind + "|" + actor + "|" + target
                    + "|" + (record.ObjectId ?? string.Empty)
                    + "|" + (record.VictimId ?? string.Empty);
                if (!seen.Add(key))
                {
                    continue;
                }
                lines.Add(StructuredLine(kind, actor, target, record));
            }

            // 「近期事件」就是记忆事件流（需求文档 5.1 事件源表）；没有就写一行占位，
            // 避免分区控件因为 ChildCount == 0 自动隐藏、让人以为没做这个模块。
            if (lines.Count == 0)
            {
                lines.Add("· 暂无相关事件");
            }
            return lines.ToArray();
        }

        /// <summary>
        /// 把一条记忆解成「谁、对谁、什么种类」。返回 false = 这条**不该显示**。
        ///
        /// **原版已经有同义记录的，我们不再重复显示**（记忆照存，行为照用）：
        /// <code>
        /// battle   → DefeatCharacterLogEntry    CommentOnDefeatCharacterBehavior 在 CharacterDefeated 时每条都记
        /// marriage → CharacterMarriedLogEntry   DefaultLogsCampaignBehavior
        /// released → EndCaptivityLogEntry       同上
        /// fief     → ChangeSettlementOwnerLogEntry  CommentOnChangeSettlementOwnerBehavior
        /// </code>
        /// 2026-11-27 实测踩到：一个人结婚，原版列表里出现**三条结婚记录**（原版 1 条 + 我们两个方向各 1 条）。
        /// 原版那几条本来就是本地化好的、带链接、带日期的，我们再叠一遍纯属噪音。
        /// 所以「近期事件」这一层只补**原版没有的**：掠村 / 亲属被处决 / 复仇誓言 / 第三方介入。
        /// </summary>
        private static bool Resolve(MemoryRecord r, string viewerId,
            out string actor, out string target, out string kind)
        {
            actor = null;
            target = null;
            kind = null;

            switch (r.Kind)
            {
                case "battle":
                case "marriage":
                case "released":
                case "fief":
                    return false; // 原版已有同义日志，见上面的说明

                case "raid":
                    actor = r.SubjectId;
                    target = r.ObserverId;
                    kind = "raid";
                    break;

                case "kin_executed":
                    // 观察者是「亲属」，主语是「凶手」。看的是凶手那一页就不用再显示一遍：
                    // 原版 CharacterKilledLogEntry 已经在凶手和死者两页上都写了。
                    if (!string.IsNullOrEmpty(viewerId)
                        && string.Equals(viewerId, r.SubjectId, StringComparison.Ordinal))
                    {
                        return false;
                    }
                    actor = r.SubjectId;
                    target = r.ObserverId;
                    kind = "kin_executed";
                    break;

                case "revenge_oath":
                    // 立誓的人（observer）→ 被记恨的人（subject）
                    actor = r.ObserverId;
                    target = r.SubjectId;
                    kind = "revenge_oath";
                    break;

                case "tp_reinforce":
                case "tp_chivalry":
                case "tp_revenge":
                case "tp_betray":
                case "tp_spy":
                case "tp_loot":
                    // 第三方介入：主语是那支第三方（SubjectId），被影响的一方是 ObserverId。
                    // 动作种类直接当 kind 透传，客户端按种类选措辞。
                    actor = r.SubjectId;
                    target = r.ObserverId;
                    kind = r.Kind;
                    break;

                default:
                    return false;
            }

            return !string.IsNullOrEmpty(actor) && !string.IsNullOrEmpty(target);
        }

        /// <summary>拼成结构化行：语义（谁是施动者、谁是承受者）在这里定，**文字在客户端定**。</summary>
        private static string StructuredLine(string kind, string actor, string target, MemoryRecord record)
        {
            return StructuredPrefix
                + Safe(kind) + "|"
                + Safe(actor) + "|"
                + Safe(target) + "|"
                + Safe(record.ObjectId) + "|"
                + Safe(record.VictimId) + "|"
                + record.LastDay.ToString("R", CultureInfo.InvariantCulture) + "|"
                + Safe(record.LastSummary);
        }

        private static string Safe(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }
            return value.Replace('|', '｜').Replace('\n', ' ');
        }

        /// <summary>能确定算出来的履历：出身/身份/年龄/婚姻/子嗣。</summary>
        private static void AppendProfile(List<string> lines, Hero hero, int maxLines)
        {
            try
            {
                string clan = SafeName(hero.Clan);
                string kingdom = hero.Clan == null ? null : SafeName(hero.Clan.Kingdom);
                string origin = string.IsNullOrEmpty(kingdom) ? clan : kingdom + " · " + clan;
                if (!string.IsNullOrEmpty(origin))
                {
                    lines.Add("· 出身：" + origin);
                }

                string identity;
                if (hero.IsPrisoner)
                {
                    identity = "目前在押";
                }
                else if (!hero.IsAlive)
                {
                    identity = "已故";
                }
                else if (hero.Clan != null && hero.Clan.IsUnderMercenaryService)
                {
                    identity = "雇佣兵";
                }
                else if (hero.Clan != null && hero.Clan.Leader == hero)
                {
                    identity = "家族族长";
                }
                else
                {
                    identity = "贵族";
                }
                lines.Add("· 身份：" + identity + "，现年 " + ((int)hero.Age) + " 岁");
                if (lines.Count >= maxLines)
                {
                    return;
                }

                Hero spouse = hero.Spouse;
                if (spouse != null && spouse != hero)
                {
                    lines.Add("· 配偶：" + SafeName(spouse));
                }
                else
                {
                    lines.Add("· 未婚");
                }

                int children = SafeChildCount(hero);
                if (children > 0)
                {
                    lines.Add("· 子嗣 " + children + " 人");
                }
            }
            catch (Exception e)
            {
                Log.Warn("[events] 生成履历失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        private static int SafeChildCount(Hero hero)
        {
            try
            {
                return hero.Children == null ? 0 : hero.Children.Count;
            }
            catch
            {
                return 0;
            }
        }

        private static string SafeName(object obj)
        {
            try
            {
                if (obj == null)
                {
                    return null;
                }
                Hero hero = obj as Hero;
                if (hero != null)
                {
                    return hero.Name == null ? null : hero.Name.ToString();
                }
                Clan clan = obj as Clan;
                if (clan != null)
                {
                    return clan.Name == null ? null : clan.Name.ToString();
                }
                Kingdom kingdom = obj as Kingdom;
                if (kingdom != null)
                {
                    return kingdom.Name == null ? null : kingdom.Name.ToString();
                }
            }
            catch
            {
                // ignore
            }
            return null;
        }

        private static Hero SafeFindHero(string heroId)
        {
            // 与 `Server\AppearanceServer` 共用同一份查找逻辑（Hero.Find → CampaignObjectManager）。
            return HeroLookup.Find(heroId);
        }
    }
}
