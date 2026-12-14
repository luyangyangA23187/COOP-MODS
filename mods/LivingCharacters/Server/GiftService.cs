using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Core;

namespace LivingCharacters
{
    /// <summary>玩家送礼（本模组自研渠道）：服务端校验金币与三天冷却、扣钱、按领主性格加好感；
    /// 客户端只发命令并按回执提示，不做乐观写。PM 没有这条渠道，选项文案在 GiftDialogue。</summary>
    internal static class GiftService
    {
        public const string Kind = "lc.gift";

        /// <summary>冷却保留 30 天即可，超出的记录在保存时丢弃。</summary>
        private const long KeepHours = 30L * 24L;
        private const int MaxSaveBytes = 24000;

        /// <summary>键是「玩家英雄 id|领主 id」。只放服务端，客户端不读。</summary>
        private static readonly Dictionary<string, long> Cooldowns =
            new Dictionary<string, long>(StringComparer.Ordinal);

        private static bool _installed;

        public static int Count
        {
            get { return Cooldowns.Count; }
        }

        public static void Install()
        {
            if (_installed)
            {
                return;
            }
            _installed = true;
            try
            {
                if (!Env.IsServer)
                {
                    Log.Info("[gift] 客户端：送礼走服务端命令 " + Kind);
                    return;
                }
                SyncKernel.On(Kind, Handle);
                Log.Info("[gift] 服务端：已注册命令 " + Kind);
            }
            catch (Exception e)
            {
                Log.Error("[gift] 命令注册失败", e);
            }
        }

        public static void Clear()
        {
            Cooldowns.Clear();
        }

        private static void Handle(SyncRequest req)
        {
            try
            {
                if (!Env.IsServer)
                {
                    return;
                }
                if (!Config.Current.Enable || !Config.Current.GiftOffer)
                {
                    req.Reply(false, "服务端当前未开启送礼功能。");
                    return;
                }

                Hero actor = ResolveActor(req);
                if (actor == null)
                {
                    req.Reply(false, "无法识别你的玩家身份（服务端没找到你的英雄），请重新进入游戏后再试。");
                    return;
                }

                string lordId = req.Body.Str();
                int amount = req.Body.Int(0);
                if (req.Body.Malformed || string.IsNullOrEmpty(lordId))
                {
                    req.Reply(false, "请求格式损坏，请重试。");
                    return;
                }

                int index;
                if (!GiftMath.TryIndex(amount, out index))
                {
                    req.Reply(false, "礼物金额不在可选的范围内。");
                    return;
                }

                Hero lord = Hero.Find(lordId);
                if (lord == null || !lord.IsAlive)
                {
                    req.Reply(false, "找不到这位领主（可能已经去世）。");
                    return;
                }
                if (!lord.IsLord || ReferenceEquals(lord, actor))
                {
                    req.Reply(false, "对方不是可以收礼的领主。");
                    return;
                }
                if (actor.IsPrisoner || lord.IsPrisoner)
                {
                    req.Reply(false, "被俘期间无法送礼。");
                    return;
                }
                if (actor.MapFaction != null && lord.MapFaction != null
                    && actor.MapFaction.IsAtWarWith(lord.MapFaction))
                {
                    req.Reply(false, "交战期间无法向敌对领主送礼。");
                    return;
                }
                if (actor.Gold < amount)
                {
                    req.Reply(false, "金币不足：需要 " + GiftMath.Label(amount) + "，你只有 " + actor.Gold + "。");
                    return;
                }

                long now = (long)CampaignTime.Now.ToHours;
                long last;
                if (Cooldowns.TryGetValue(Key(actor, lord), out last))
                {
                    long left = GiftMath.CooldownHours - (now - last);
                    if (left > 0)
                    {
                        req.Reply(false, "这位领主三天内已经收过你的礼了，还要再等 "
                            + ((left + 23) / 24) + " 天。");
                        return;
                    }
                }

                PersonalityVector v = PersonalityCalculator.Compute(lord);
                int current = lord.GetRelation(actor);
                int points = PersonalityModifiers.GiftRelation(v,
                    actor.GetSkillValue(DefaultSkills.Charm), GiftMath.BasePoints(index),
                    lord.GetTraitLevel(DefaultTraits.Generosity), lord.GetTraitLevel(DefaultTraits.Mercy),
                    lord.GetTraitLevel(DefaultTraits.Honor), current);

                try
                {
                    GiveGoldAction.ApplyBetweenCharacters(actor, lord, amount, false);
                }
                catch (Exception e)
                {
                    Log.Error("[gift] 金币转移失败", e);
                    req.Reply(false, "服务端转移金币时出错。");
                    return;
                }

                ChangeRelationAction.ApplyRelationChangeBetweenHeroes(actor, lord, points, true);
                Cooldowns[Key(actor, lord)] = now;

                Log.Info("[gift] " + actor.Name + " 送礼 → " + lord.Name
                    + " 金额=" + amount + " 关系+" + points + " 原关系=" + current);
                req.Reply(true, "你送出 " + GiftMath.Label(amount) + " 第纳尔，"
                    + lord.Name + " 对你的好感 +" + points + "。");
            }
            catch (Exception e)
            {
                Log.Error("[gift] 处理失败", e);
                try
                {
                    req.Reply(false, "服务端处理送礼时出错。");
                }
                catch
                {
                    // 回执失败时没有别的恢复手段，只写日志。
                }
            }
        }

        private static Hero ResolveActor(SyncRequest req)
        {
            string id = SyncKernel.ResolveHeroId(req.Peer);
            if (string.IsNullOrEmpty(id))
            {
                id = req.Actor;
            }
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }
            Hero hero = Hero.Find(id);
            if (hero == null || !hero.IsAlive)
            {
                return null;
            }
            // 回退到 req.Actor 时也必须校验是玩家英雄，禁止冒用 AI 领主扣款。
            if (!PlayerProbe.IsPlayer(hero))
            {
                Log.Warn("[gift] 拒绝非玩家身份送礼请求：id=" + id);
                return null;
            }
            return hero;
        }

        private static string Key(Hero actor, Hero lord)
        {
            return actor.StringId + "|" + lord.StringId;
        }

        public static string Serialize()
        {
            if (Cooldowns.Count == 0)
            {
                return string.Empty;
            }

            long now = (long)CampaignTime.Now.ToHours;
            var sb = new StringBuilder();
            int rows = 0;
            int bytes = 0;
            foreach (KeyValuePair<string, long> pair in Cooldowns)
            {
                if (now - pair.Value > KeepHours)
                {
                    continue;
                }
                if (rows >= 400)
                {
                    break;
                }
                string entry = (sb.Length > 0 ? "\n" : string.Empty)
                    + pair.Key + "|" + pair.Value.ToString(CultureInfo.InvariantCulture);
                int entryBytes = Encoding.UTF8.GetByteCount(entry);
                if (bytes + entryBytes > MaxSaveBytes)
                {
                    Log.Warn("[gift] 送礼冷却存档超过 " + MaxSaveBytes + " 字节上限，保留 " + rows + " 条");
                    break;
                }
                sb.Append(entry);
                bytes += entryBytes;
                rows++;
            }
            return sb.ToString();
        }

        public static void Load(string text)
        {
            Cooldowns.Clear();
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0)
                {
                    continue;
                }
                int bar = line.LastIndexOf('|');
                if (bar <= 0 || bar >= line.Length - 1)
                {
                    continue;
                }
                long hours;
                if (!long.TryParse(line.Substring(bar + 1), NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out hours))
                {
                    continue;
                }
                Cooldowns[line.Substring(0, bar)] = hours;
            }
        }
    }
}
