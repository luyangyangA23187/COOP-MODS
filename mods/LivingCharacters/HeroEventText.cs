using System;
using System.Globalization;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace LivingCharacters
{
    /// <summary>
    /// 把服务端发来的**结构化事件行**翻成本地语言的可读句子（客户端用；服务端不用）。
    ///
    /// 为什么这么绕：专用服务器没有中文语言包，它在记记忆时用 `Hero.Name.ToString()` 拼句子，
    /// 拿到的名字永远是英文（截图上就是 "Wusur of the Jawwal 释放了 Hashan"）。名字一旦拼进字符串，
    /// 客户端就没法再翻。所以协议改成只传 id（见 <see cref="HeroEventsLines.StructuredPrefix"/>），
    /// 客户端用**自己的语言**把名字查回来再拼句子。
    ///
    /// 措辞对齐官方简体中文文案（`Modules\Native\ModuleData\Languages\CNs\std_*_zho-CN.xml`）：
    /// 处决用「已被 X 处决」（官方 `{HERO.NAME}已被{KILLER.NAME}处决。`）、占领用「占领」、释放用「释放了」。
    /// </summary>
    internal static class HeroEventText
    {
        /// <summary>把一批行翻成显示文本；非结构化的行（占位、旧服务端发的句子）原样返回。</summary>
        public static string[] FormatAll(string[] lines)
        {
            if (lines == null || lines.Length == 0)
            {
                return lines;
            }
            string[] result = new string[lines.Length];
            for (int i = 0; i < lines.Length; i++)
            {
                result[i] = Format(lines[i]);
            }
            return result;
        }

        public static string Format(string line)
        {
            string text;
            double day;
            if (TryParse(line, out text, out day))
            {
                return string.IsNullOrEmpty(text) ? null : "· " + text;
            }
            return line;
        }

        /// <summary>
        /// 解析一条结构化行 → (**不带项目符号**的句子, 事件发生的绝对天数)。
        /// 返回 false 表示这行不是结构化的（占位行 / 老格式），调用方原样处理。
        /// 天数拿不到时给 <see cref="double.NaN"/>。
        /// </summary>
        public static bool TryParse(string line, out string text, out double day)
        {
            text = null;
            day = double.NaN;
            if (string.IsNullOrEmpty(line) || !line.StartsWith(HeroEventsLines.StructuredPrefix, StringComparison.Ordinal))
            {
                return false;
            }

            try
            {
                string[] parts = line.Split('|');
                if (parts.Length < 7)
                {
                    return false;
                }

                string kind = parts[1];
                string actorId = parts[2];
                string targetId = parts[3];
                string objectId = parts[4];
                string victimId = parts[5];

                // 第 7 段是 day（2026-11-26 加的）。老格式那里是兜底文本，解析不出数字就按老格式走。
                string fallback;
                int fallbackStart;
                double parsed;
                if (parts.Length >= 8
                    && double.TryParse(parts[6], NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                {
                    day = parsed;
                    fallbackStart = 7;
                }
                else
                {
                    fallbackStart = 6;
                }
                fallback = parts.Length > fallbackStart
                    ? string.Join("|", parts, fallbackStart, parts.Length - fallbackStart)
                    : string.Empty;

                string composed = Compose(kind, actorId, targetId, objectId, victimId);
                text = string.IsNullOrEmpty(composed) ? fallback : composed;
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 拼成**带百科链接**的富文本（给原版「事件记录」列表用）。
        ///
        /// 原版那栏每个条目都是 `RichTextWidget Command.LinkClick="ExecuteLink"`，文本里只要带
        /// `HyperlinkTexts` 生成的链接标记，名字就能点进对应百科页 —— 这正是原版
        /// 「{INSULTER.LINK}发誓要报复{INSULTEE.LINK}。」可跳转的原因（`std_action_strings` 的 `8Klpa7Xa`）。
        /// 所以这里用 `{=!}{A.LINK}...` 模板 + `StringHelpers.SetCharacterProperties`，
        /// 和原版日志的写法一致。拿不到人（已死/不在对象表）返回 false，调用方退回纯文本。
        /// </summary>
        public static bool TryBuildLinked(string line, out TextObject text, out double day)
        {
            text = null;
            day = double.NaN;
            if (string.IsNullOrEmpty(line) || !line.StartsWith(HeroEventsLines.StructuredPrefix, StringComparison.Ordinal))
            {
                return false;
            }

            try
            {
                string[] parts = line.Split('|');
                if (parts.Length < 7)
                {
                    return false;
                }

                double parsed;
                if (parts.Length >= 8
                    && double.TryParse(parts[6], NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                {
                    day = parsed;
                }

                text = BuildLinked(parts[1], parts[2], parts[3], parts[4], parts[5]);
                return text != null;
            }
            catch
            {
                text = null;
                return false;
            }
        }

        private static TextObject BuildLinked(string kind, string actorId, string targetId,
            string objectId, string victimId)
        {
            Hero actor = FindHero(actorId);
            Hero target = FindHero(targetId);
            Hero victim = FindHero(victimId);
            Settlement place = FindSettlement(objectId);

            TextObject text;
            switch (kind)
            {
                case "battle":
                    if (actor == null || target == null) return null;
                    text = new TextObject("{=!}{A.LINK}击败了{B.LINK}。");
                    SetHero(text, "A", actor);
                    SetHero(text, "B", target);
                    return text;

                case "raid":
                    if (actor == null) return null;
                    if (place != null)
                    {
                        text = new TextObject("{=!}{A.LINK}劫掠了{S.LINK}。");
                        SetHero(text, "A", actor);
                        SetSettlement(text, "S", place);
                        return text;
                    }
                    if (target == null) return null;
                    text = new TextObject("{=!}{A.LINK}劫掠了{B.LINK}的村子。");
                    SetHero(text, "A", actor);
                    SetHero(text, "B", target);
                    return text;

                case "kin_executed":
                    if (actor == null) return null;
                    if (victim != null)
                    {
                        text = new TextObject("{=!}{V.LINK}已被{A.LINK}处决。");
                        SetHero(text, "A", actor);
                        SetHero(text, "V", victim);
                        return text;
                    }
                    if (target == null) return null;
                    text = new TextObject("{=!}{B.LINK}的一位亲属被{A.LINK}处决。");
                    SetHero(text, "A", actor);
                    SetHero(text, "B", target);
                    return text;

                case "released":
                    if (actor == null || target == null) return null;
                    text = new TextObject("{=!}{A.LINK}释放了{B.LINK}。");
                    SetHero(text, "A", actor);
                    SetHero(text, "B", target);
                    return text;

                case "fief_lost":
                    if (actor == null || place == null) return null;
                    text = new TextObject("{=!}{A.LINK}占领了{S.LINK}。");
                    SetHero(text, "A", actor);
                    SetSettlement(text, "S", place);
                    return text;

                case "fief_got":
                    if (actor == null || target == null || place == null) return null;
                    text = new TextObject("{=!}{A.LINK}把{S.LINK}交给了{B.LINK}。");
                    SetHero(text, "A", actor);
                    SetHero(text, "B", target);
                    SetSettlement(text, "S", place);
                    return text;

                case "marriage":
                    if (actor == null || target == null) return null;
                    text = new TextObject("{=!}{A.LINK}与{B.LINK}成婚。");
                    SetHero(text, "A", actor);
                    SetHero(text, "B", target);
                    return text;

                case "revenge_oath":
                    if (actor == null || target == null) return null;
                    text = new TextObject("{=!}{A.LINK}发誓要报复{B.LINK}。");
                    SetHero(text, "A", actor);
                    SetHero(text, "B", target);
                    return text;

                // ---- 第三方介入（第三方 = A，被影响的一方 = B）----
                case "tp_reinforce":
                    if (actor == null || target == null) return null;
                    text = new TextObject("{=!}{A.LINK}率军赶来增援{B.LINK}。");
                    SetHero(text, "A", actor);
                    SetHero(text, "B", target);
                    return text;

                case "tp_chivalry":
                    if (actor == null || target == null) return null;
                    text = new TextObject("{=!}{A.LINK}路见不平，率部驰援{B.LINK}。");
                    SetHero(text, "A", actor);
                    SetHero(text, "B", target);
                    return text;

                case "tp_revenge":
                    if (actor == null || target == null) return null;
                    text = new TextObject("{=!}{A.LINK}闻讯仇人{B.LINK}在此，率军杀来。");
                    SetHero(text, "A", actor);
                    SetHero(text, "B", target);
                    return text;

                case "tp_betray":
                    if (actor == null || target == null) return null;
                    text = new TextObject("{=!}{A.LINK}假意增援{B.LINK}，实则倒戈。");
                    SetHero(text, "A", actor);
                    SetHero(text, "B", target);
                    return text;

                case "tp_spy":
                    if (actor == null || target == null) return null;
                    text = new TextObject("{=!}{A.LINK}率部混入{B.LINK}的阵营，意图不明。");
                    SetHero(text, "A", actor);
                    SetHero(text, "B", target);
                    return text;

                case "tp_loot":
                    if (actor == null || target == null) return null;
                    text = new TextObject("{=!}{A.LINK}趁乱向{B.LINK}的部队逼近。");
                    SetHero(text, "A", actor);
                    SetHero(text, "B", target);
                    return text;

                default:
                    return null;
            }
        }

        private static Hero FindHero(string id)
        {
            try
            {
                return string.IsNullOrEmpty(id) ? null : Hero.Find(id);
            }
            catch
            {
                return null;
            }
        }

        private static Settlement FindSettlement(string id)
        {
            try
            {
                return string.IsNullOrEmpty(id) ? null : Settlement.Find(id);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>「A.LINK」这种变量：`StringHelpers.SetCharacterProperties` 会把名字包成可点链接。</summary>
        private static void SetHero(TextObject text, string tag, Hero hero)
        {
            try
            {
                if (hero != null && hero.CharacterObject != null)
                {
                    StringHelpers.SetCharacterProperties(tag, hero.CharacterObject, text);
                }
            }
            catch
            {
                // 拿不到就留空变量（句子会缺名字，但不崩）
            }
        }

        private static void SetSettlement(TextObject text, string tag, Settlement settlement)
        {
            try
            {
                if (settlement != null)
                {
                    StringHelpers.SetSettlementProperties(tag, settlement, text);
                }
            }
            catch
            {
                // ignore
            }
        }

        /// <summary>拼句子；缺名字（人已死/不在本机对象表里）就返回 null，让调用方退回服务端的兜底文本。</summary>
        private static string Compose(string kind, string actorId, string targetId,
            string objectId, string victimId)        {
            string actor;
            string target;

            switch (kind)
            {
                case "battle":
                    actor = HeroName(actorId);
                    target = HeroName(targetId);
                    if (actor == null || target == null) return null;
                    return actor + "击败了" + target + "。";

                case "raid":
                    actor = HeroName(actorId);
                    if (actor == null) return null;
                    // 有村子名就报村子；没有（老记录没有 ObjectId）就说「某某的村子」——
                    // 直接写成人名会变成「尼丰劫掠了泰伊思」，读起来像人劫掠了人。
                    string placeName = SettlementName(objectId);
                    if (!string.IsNullOrEmpty(placeName))
                    {
                        return actor + "劫掠了" + placeName + "。";
                    }
                    target = HeroName(targetId);
                    if (target == null) return null;
                    return actor + "劫掠了" + target + "的村子。";

                case "kin_executed":
                    actor = HeroName(actorId);
                    string victim = HeroName(victimId);
                    if (actor == null) return null;
                    if (victim == null)
                    {
                        target = HeroName(targetId);
                        return target == null ? null : target + "的一位亲属被" + actor + "处决。";
                    }
                    return victim + "已被" + actor + "处决。";

                case "released":
                    actor = HeroName(actorId);
                    target = HeroName(targetId);
                    if (actor == null || target == null) return null;
                    return actor + "释放了" + target + "。";

                case "fief_lost":
                    // 事件里的施动者是抢到城的一方。
                    actor = HeroName(actorId);
                    string place = SettlementName(objectId);
                    if (actor == null) return null;
                    return actor + (place == null ? "占领了一座城镇。" : "占领了" + place + "。");

                case "fief_got":
                    actor = HeroName(actorId);
                    target = HeroName(targetId);
                    place = SettlementName(objectId);
                    if (actor == null || target == null) return null;
                    return actor + "把" + (place ?? "一座城镇") + "交给了" + target + "。";

                case "marriage":
                    actor = HeroName(actorId);
                    target = HeroName(targetId);
                    if (actor == null || target == null) return null;
                    return actor + "与" + target + "成婚。";

                case "revenge_oath":
                    // 措辞对齐原版：`{INSULTER.LINK}发誓要报复{INSULTEE.LINK}。`（std_action_strings 8Klpa7Xa）
                    actor = HeroName(actorId);
                    target = HeroName(targetId);
                    if (actor == null || target == null) return null;
                    return actor + "发誓要报复" + target + "。";

                // ---- 第三方介入（第三方 = A，被影响的一方 = B）----
                case "tp_reinforce":
                    actor = HeroName(actorId);
                    target = HeroName(targetId);
                    if (actor == null || target == null) return null;
                    return actor + "率军赶来增援" + target + "。";

                case "tp_chivalry":
                    actor = HeroName(actorId);
                    target = HeroName(targetId);
                    if (actor == null || target == null) return null;
                    return actor + "路见不平，率部驰援" + target + "。";

                case "tp_revenge":
                    actor = HeroName(actorId);
                    target = HeroName(targetId);
                    if (actor == null || target == null) return null;
                    return actor + "闻讯仇人" + target + "在此，率军杀来。";

                case "tp_betray":
                    actor = HeroName(actorId);
                    target = HeroName(targetId);
                    if (actor == null || target == null) return null;
                    return actor + "假意增援" + target + "，实则倒戈。";

                case "tp_spy":
                    actor = HeroName(actorId);
                    target = HeroName(targetId);
                    if (actor == null || target == null) return null;
                    return actor + "率部混入" + target + "的阵营，意图不明。";

                case "tp_loot":
                    actor = HeroName(actorId);
                    target = HeroName(targetId);
                    if (actor == null || target == null) return null;
                    return actor + "趁乱向" + target + "的部队逼近。";

                default:
                    return null;
            }
        }

        private static string HeroName(string heroId)
        {
            if (string.IsNullOrEmpty(heroId))
            {
                return null;
            }
            try
            {
                Hero hero = Hero.Find(heroId);
                if (hero == null)
                {
                    return null;
                }
                return hero.Name == null ? null : hero.Name.ToString();
            }
            catch
            {
                return null;
            }
        }

        private static string SettlementName(string settlementId)
        {
            if (string.IsNullOrEmpty(settlementId))
            {
                return null;
            }
            try
            {
                Settlement settlement = Settlement.Find(settlementId);
                if (settlement == null)
                {
                    return null;
                }
                return settlement.Name == null ? null : settlement.Name.ToString();
            }
            catch
            {
                return null;
            }
        }
    }
}
