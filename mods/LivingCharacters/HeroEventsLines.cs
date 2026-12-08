using CoopBridge;
using System;
using System.Collections.Generic;
using System.Globalization;
using TaleWorlds.CampaignSystem;

namespace LivingCharacters
{
    internal static class HeroEventsLines
    {
        private const int MaxRecordsToScan = 400;

        /// <summary>专用服务器无法产出可本地化的名字；结构化行只传 id，格式 @1|kind|actorId|targetId|objectId|victimId|day|兜底文本。
        /// day 是 CampaignTime.ToDays；兜底文本中的 '|' 必须替换，客户端用本地语言查名。</summary>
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
                // 去重键用解出来的方向，不是原始的 observer/subject：同一条事件常常存了两份（battle 双向各一条、kin_executed 每个亲属一条），按原始方向去重会漏。
                string key = kind + "|" + actor + "|" + target
                    + "|" + (record.ObjectId ?? string.Empty)
                    + "|" + (record.VictimId ?? string.Empty);
                if (!seen.Add(key))
                {
                    continue;
                }
                lines.Add(StructuredLine(kind, actor, target, record));
            }

            // 必须留占位行：分区 ChildCount == 0 会被中间层自动隐藏。
            if (lines.Count == 0)
            {
                lines.Add("· 暂无相关事件");
            }
            return lines.ToArray();
        }

        /// <summary>原版已有同义日志的 battle（DefeatCharacterLogEntry）、marriage（CharacterMarriedLogEntry）、released（EndCaptivityLogEntry）、fief（ChangeSettlementOwnerLogEntry）不再显示，
        /// 记忆仍保存并参与行为；这里只补掠村、亲属处决、复仇誓言和第三方介入。</summary>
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
                    // 观察者是「亲属」、主语是「凶手」；看的是凶手那一页就不用再显示一遍：原版 `CharacterKilledLogEntry` 已经在凶手和死者两页上都写了。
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
                    // 第三方介入：主语是那支第三方（SubjectId），被影响的一方是 ObserverId；动作种类直接当 kind 透传，客户端按种类选措辞。
                    actor = r.SubjectId;
                    target = r.ObserverId;
                    kind = r.Kind;
                    break;

                default:
                    return false;
            }

            return !string.IsNullOrEmpty(actor) && !string.IsNullOrEmpty(target);
        }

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
            return HeroLookup.Find(heroId);
        }
    }
}
