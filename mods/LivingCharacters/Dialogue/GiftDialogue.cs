using System;
using System.Collections.Generic;
using CoopBridge.Sync;
using CoopDialogue;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace LivingCharacters
{
    /// <summary>玩家送礼的子项：挂在 TalkDialogue 的统一入口下，只负责发命令，金币与好感由服务端 GiftService 计算。
    /// 本地另存一份冷却只用来把档位置灰，判定仍以服务端为准。</summary>
    internal static class GiftDialogue
    {
        private static readonly Dictionary<string, long> LocalCooldown =
            new Dictionary<string, long>(StringComparer.Ordinal);

        private static bool _registered;

        public static void Register()
        {
            if (_registered)
            {
                return;
            }
            _registered = true;

            if (!Config.Current.Enable || !Config.Current.GiftOffer)
            {
                Log.Info("[dlg] gift_offer=false，送礼子项不注册");
                return;
            }
            if (Env.IsServer)
            {
                return;
            }

            DialogueMenu menu = TalkDialogue.Menu;
            DialogueNode start = TalkDialogue.Start;
            if (menu == null || start == null)
            {
                return;
            }

            try
            {
                Session.OnReset("lc.gift.dlg", ResetSession);

                DialogueNode gift = menu.AddNode("gift");
                gift.BackTo = "start";
                gift.BackText = "← 返回";

                DialogueOption entry = start.AddOption("我想送你些薄礼。", "gift");
                entry.Priority = 200;
                entry.Block = ctx => SyncKernel.Available ? null : "同步通道还没就绪，进游戏后稍等再试。";

                for (int i = 0; i < GiftMath.Tiers.Length; i++)
                {
                    int amount = GiftMath.Tiers[i];
                    DialogueOption option = gift.AddOption(GiftMath.OptionText(i), null);
                    option.Block = ctx => BlockReason(ctx, amount);
                    option.Effect = ctx => Send(ctx, amount);
                }

                Log.Info("[dlg] 送礼子项已挂到统一入口：金额档 " + string.Join("/", new string[] {
                    GiftMath.Label(GiftMath.Tiers[0]), GiftMath.Label(GiftMath.Tiers[1]),
                    GiftMath.Label(GiftMath.Tiers[2]), GiftMath.Label(GiftMath.Tiers[3]) })
                    + "，冷却 " + GiftMath.CooldownHours + " 小时");
            }
            catch (Exception e)
            {
                Log.Error("[dlg] 送礼子项挂载失败", e);
            }
        }

        public static void ResetSession()
        {
            LocalCooldown.Clear();
        }

        private static string BlockReason(DialogueContext ctx, int amount)
        {
            if (Env.IsServer)
            {
                return "联机大厅里不能送礼。";
            }
            if (!SyncKernel.Available)
            {
                return "同步通道还没就绪，进游戏后稍等再试。";
            }
            Hero me = ctx.Me;
            Hero lord = ctx.Npc;
            if (me == null || lord == null)
            {
                return "找不到你的角色。";
            }
            if (me.Gold < amount)
            {
                return "金币不够：需要 " + GiftMath.Label(amount) + " 第纳尔。";
            }
            long left = HoursLeft(me, lord);
            if (left > 0)
            {
                return "三天内已经送过礼了，还要等 " + ((left + 23) / 24) + " 天。";
            }
            return null;
        }

        private static void Send(DialogueContext ctx, int amount)
        {
            try
            {
                if (Env.IsServer || !SyncKernel.Available)
                {
                    return;
                }
                Hero me = ctx.Me;
                Hero lord = ctx.Npc;
                if (me == null || lord == null)
                {
                    return;
                }

                string lordId = lord.StringId;
                bool sent = SyncKernel.Send(GiftService.Kind, lordId, w =>
                {
                    w.Add(lordId);
                    w.Add(amount);
                }, (ok, reason) =>
                {
                    if (ok)
                    {
                        if (me != null && lord != null)
                        {
                            LocalCooldown[Key(me, lord)] = (long)CampaignTime.Now.ToHours;
                        }
                    }
                    Message(ok
                        ? (string.IsNullOrEmpty(reason) ? "礼物送到了。" : reason)
                        : (string.IsNullOrEmpty(reason) ? "送礼没成。" : reason));
                });

                if (!sent)
                {
                    Message("同步通道还没就绪，稍后再试。");
                }
            }
            catch (Exception e)
            {
                Log.Error("[gift] 客户端发送失败", e);
            }
        }

        private static long HoursLeft(Hero me, Hero lord)
        {
            if (me == null || lord == null || Campaign.Current == null)
            {
                return 0;
            }
            long last;
            if (!LocalCooldown.TryGetValue(Key(me, lord), out last))
            {
                return 0;
            }
            long left = GiftMath.CooldownHours - ((long)CampaignTime.Now.ToHours - last);
            return left > 0 ? left : 0;
        }

        private static string Key(Hero me, Hero lord)
        {
            return me.StringId + "|" + lord.StringId;
        }

        private static void Message(string text)
        {
            try
            {
                InformationManager.DisplayMessage(new InformationMessage(text));
            }
            catch (Exception)
            {
                // 通知失败不影响命令本身。
            }
        }
    }
}
