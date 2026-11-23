using System;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;

namespace CoopFamily
{
    /// <summary>
    /// 客户端（表现层）跟着放宽：原版求婚对话有两个选项条件写着
    /// 「Hero.MainHero.Spouse == null」，第一次结婚之后选项就直接消失了。
    /// 服务端已经允许再娶，客户端也得让这个选项重新出现。
    ///
    /// 只改这两个条件，不动 Hero.get_Spouse —— 别的界面（百科、家族栏）
    /// 仍然按真实配偶显示，不会出现"全世界都以为你没结婚"。
    /// </summary>
    internal static class ClientPolygamyPatches
    {
        private const string ConditionMainHero =
            "conversation_player_eligible_for_marriage_with_conversation_hero_on_condition";

        private const string ConditionRelative =
            "conversation_player_eligible_for_marriage_with_hero_rltv_on_condition";

        private static bool _installed;

        public static void Install()
        {
            if (_installed)
            {
                return;
            }
            _installed = true;

            if (CoopEnv.IsServer)
            {
                return;
            }

            // 不再用本机的 allowMultipleSpouses 决定要不要挂补丁：
            // familyRules 不随 Coop 同步，队友机器上很可能整段缺失（默认 false），
            // 那样第一次结婚之后，他客户端的原版求婚/完婚选项就会全部消失，
            // 但服务端其实是允许再娶的。挂上补丁、条件里再判断，才不会被配置拖累。
            if (!HarmonyReflection.Available)
            {
                Log.Info("[client] 0Harmony 不可用，求婚选项不会放宽（不影响服务端多配偶）");
                return;
            }

            object harmony = HarmonyReflection.Create("CoopFamily.client");
            if (harmony == null)
            {
                return;
            }

            PatchCondition(harmony, ConditionMainHero, nameof(MainHeroConditionPrefix));
            PatchCondition(harmony, ConditionRelative, nameof(RelativeConditionPrefix));
            PatchBarterPrice(harmony);
        }

        /// <summary>客户端也要把聘礼价格归零，否则 barter 界面的"同意"按钮是灰的。</summary>
        private static void PatchBarterPrice(object harmony)
        {
            try
            {
                Type type = typeof(TaleWorlds.CampaignSystem.BarterSystem.Barterables.MarriageBarterable);
                MethodInfo target = type.GetMethod(
                    "GetUnitValueForFaction", BindingFlags.Instance | BindingFlags.Public);
                if (target == null)
                {
                    Log.Info("[client] MarriageBarterable.GetUnitValueForFaction 未找到");
                    return;
                }

                MethodInfo prefix = typeof(ClientPolygamyPatches).GetMethod(
                    nameof(UnitValuePrefix), BindingFlags.Static | BindingFlags.NonPublic);
                bool ok = HarmonyReflection.Patch(harmony, target, prefix, null);
                Log.Info("[client] patch " + (ok ? "OK" : "FAILED") + ": MarriageBarterable.GetUnitValueForFaction");
            }
            catch (Exception e)
            {
                Log.Error("[client] patch barter price failed", e);
            }
        }

        private static bool UnitValuePrefix(ref int __result)
        {
            Config cfg = Config.Current;
            if (cfg == null || !cfg.EnableDirectProposal || !cfg.InstantMarriageFree)
            {
                return true;
            }
            __result = 0;
            return false;
        }

        private static void PatchCondition(object harmony, string methodName, string prefixName)
        {
            try
            {
                MethodInfo target = typeof(RomanceCampaignBehavior).GetMethod(
                    methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (target == null)
                {
                    Log.Info("[client] 条件方法未找到: " + methodName);
                    return;
                }

                MethodInfo prefix = typeof(ClientPolygamyPatches).GetMethod(
                    prefixName, BindingFlags.Static | BindingFlags.NonPublic);

                bool ok = HarmonyReflection.Patch(harmony, target, prefix, null);
                Log.Info("[client] patch " + (ok ? "OK" : "FAILED") + ": " + methodName);
            }
            catch (Exception e)
            {
                Log.Error("[client] patch failed: " + methodName, e);
            }
        }

        // ── 前缀 ────────────────────────────────────────────────────

        /// <summary>"跟眼前这位对话英雄求婚"——原版要求玩家未婚。</summary>
        private static bool MainHeroConditionPrefix(RomanceCampaignBehavior __instance, ref bool __result)
        {
            if (!IsActive())
            {
                return true;
            }

            Hero main = FamilyRules.LocalPlayerHero();
            if (main == null || main.Spouse == null)
            {
                return true;
            }

            Hero other = Hero.OneToOneConversationHero;
            if (other == null)
            {
                __result = false;
                return false;
            }

            try
            {
                // 等价于原版 private MarriageCourtshipPossibility(main, other)：
                //   IsCoupleSuitableForMarriage(...) && !IsAtWarAgainstFaction(...)
                // 直接调公开 API，不走反射——同性/多配偶/抢婚的判定全在我们自己的
                // MarriageModel 里，这里只要不额外拦住就行。
                bool possible = Campaign.Current != null
                    && Campaign.Current.Models != null
                    && Campaign.Current.Models.MarriageModel.IsCoupleSuitableForMarriage(main, other)
                    && !FactionManager.IsAtWarAgainstFaction(main.MapFaction, other.MapFaction);

                __result = possible;
                return false;
            }
            catch (Exception e)
            {
                Log.Error("[client] marriage possibility check failed", e);
                return true;
            }
        }

        /// <summary>"替家族里的亲属求婚"——原版同样要求玩家未婚。</summary>
        private static bool RelativeConditionPrefix(ref bool __result)
        {
            if (!IsActive())
            {
                return true;
            }

            Hero main = FamilyRules.LocalPlayerHero();
            if (main == null || main.Spouse == null)
            {
                return true;
            }

            __result = Hero.OneToOneConversationHero != null;
            return false;
        }

        /// <summary>客户端只负责"让选项出现"，能不能真的结婚由服务端判定。</summary>
        private static bool IsActive()
        {
            return Config.Current != null;
        }
    }
}
