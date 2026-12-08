using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.Localization;

namespace CoopFamily
{
    /// <summary>原版求婚条件直接读 Hero.MainHero.Spouse；调情台词只按玩家性别选词，同性配对必须改按对面性别。</summary>
    internal static class ClientPolygamyPatches
    {
        private const string ConditionMainHero =
            "conversation_player_eligible_for_marriage_with_conversation_hero_on_condition";

        private const string ConditionRelative =
            "conversation_player_eligible_for_marriage_with_hero_rltv_on_condition";

        private const string ConditionFlirt =
            "conversation_player_can_open_courtship_on_condition";

        private static bool _installed;

        public static bool Installed { get; private set; }

        public static void Install()
        {
            if (_installed)
            {
                return;
            }
            _installed = true;

            if (!Env.IsClient)
            {
                return;
            }

            // familyRules 不随 Coop 同步，队友机器上可能整段缺失（默认 false）；按本机配置决定挂不挂会让队友的求婚选项全部消失。
            // 所以无条件挂上，具体条件在补丁里判。
            if (!HarmonyHost.Available)
            {
                Log.Info("[client] 0Harmony 不可用，求婚选项不会放宽（不影响服务端多配偶）");
                return;
            }

            HarmonyHandle harmony;
            try
            {
                harmony = HarmonyHost.Create("CoopFamily.client");
            }
            catch (Exception e)
            {
                Log.Error("[client] Harmony 实例创建失败", e);
                return;
            }

            bool mainCondition = PatchCondition(harmony, ConditionMainHero, nameof(MainHeroConditionPrefix), null);
            bool relativeCondition = PatchCondition(harmony, ConditionRelative, nameof(RelativeConditionPrefix), null);
            bool flirtLine = PatchCondition(harmony, ConditionFlirt, null, nameof(FlirtationLinePostfix));
            Installed = mainCondition && relativeCondition && flirtLine;

            PatchBarterPrice(harmony);
        }

        /// <summary>客户端也要把聘礼价格归零，否则 barter 界面的"同意"按钮是灰的。</summary>
        private static void PatchBarterPrice(HarmonyHandle harmony)
        {
            try
            {
                Type type = typeof(TaleWorlds.CampaignSystem.BarterSystem.Barterables.MarriageBarterable);
                MethodInfo target = CoopReflect.Method(type, "GetUnitValueForFaction");
                if (target == null)
                {
                    Log.Info("[client] MarriageBarterable.GetUnitValueForFaction 未找到");
                    return;
                }

                MethodInfo prefix = CoopReflect.Method(typeof(ClientPolygamyPatches), nameof(UnitValuePrefix));
                bool ok = harmony.Patch(target, prefix: prefix);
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

        private static bool PatchCondition(HarmonyHandle harmony, string methodName, string prefixName, string postfixName)
        {
            try
            {
                MethodInfo target = CoopReflect.Method(typeof(RomanceCampaignBehavior), methodName);
                if (target == null)
                {
                    Log.Info("[client] 条件方法未找到: " + methodName);
                    return false;
                }

                MethodInfo prefix = prefixName == null
                    ? null
                    : CoopReflect.Method(typeof(ClientPolygamyPatches), prefixName);
                MethodInfo postfix = postfixName == null
                    ? null
                    : CoopReflect.Method(typeof(ClientPolygamyPatches), postfixName);

                bool ok = harmony.Patch(target, prefix: prefix, postfix: postfix);
                Log.Info("[client] patch " + (ok ? "OK" : "FAILED") + ": " + methodName);
                return ok;
            }
            catch (Exception e)
            {
                Log.Error("[client] patch failed: " + methodName, e);
                return false;
            }
        }

        /// <summary>客户端只粗筛按钮；最终条件由服务端 FamilyRules.EvaluateMarriageRequest 判定。</summary>
        private static bool MainHeroConditionPrefix(RomanceCampaignBehavior __instance, ref bool __result)
        {
            if (!IsActive())
            {
                return true;
            }

            Hero main = FamilyRules.LocalPlayerHero();
            if (main == null || Polygamy.GetSpouseRaw(main) == null)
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
                bool possible = main.IsAlive
                    && other.IsAlive
                    && !main.IsPrisoner
                    && !other.IsPrisoner
                    && !ReferenceEquals(Polygamy.GetSpouseRaw(main), other)
                    && !FactionManager.IsAtWarAgainstFaction(main.MapFaction, other.MapFaction);

                __result = possible;
                return false;
            }
            catch (Exception e)
            {
                Log.Error("[client] marriage possibility check failed（保持原版结果，最终以服务端回执为准）", e);
                return true;
            }
        }

        private static bool RelativeConditionPrefix(ref bool __result)
        {
            if (!IsActive())
            {
                return true;
            }

            Hero main = FamilyRules.LocalPlayerHero();
            if (main == null || Polygamy.GetSpouseRaw(main) == null)
            {
                return true;
            }

            __result = Hero.OneToOneConversationHero != null;
            return false;
        }

        private static void FlirtationLinePostfix(bool __result)
        {
            // 条件不成立时原版根本没设这个变量，这里也别乱写。
            if (!__result)
            {
                return;
            }

            try
            {
                Hero npc = Hero.OneToOneConversationHero;
                Hero main = Hero.MainHero;
                if (npc == null || main == null || npc == main)
                {
                    return;
                }

                // 原版把「第一次开口」和「上次被拒后再试」拆成两句，这里照着分。
                Romance.RomanceLevelEnum level = Romance.GetRomanticLevel(main, npc);
                bool anotherChance = level == Romance.RomanceLevelEnum.FailedInCompatibility
                    || level == Romance.RomanceLevelEnum.FailedInPracticalities;

                MBTextManager.SetTextVariable("FLIRTATION_LINE", PickFlirtationLine(npc.IsFemale, anotherChance));
            }
            catch (Exception e)
            {
                Log.Error("[client] FLIRTATION_LINE 改写失败（保持原版文案）", e);
            }
        }

        internal static string PickFlirtationLine(bool npcIsFemale, bool anotherChance)
        {
            if (anotherChance)
            {
                return npcIsFemale
                    ? "{=4iTaEZKg}My lady, may you give me another chance to prove myself?"
                    : "{=2WnhUBMM}My lord, may you give me another chance to prove myself?";
            }

            return npcIsFemale
                ? "{=v1hC6Aem}My lady, I wish to profess myself your most ardent admirer."
                : "{=bjJs0eeB}My lord, I note that you have not yet taken a wife.";
        }

        private static bool IsActive()
        {
            return Config.Current != null;
        }
    }
}