using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.Localization;

namespace CoopFamily
{
    /// <summary>
    /// 客户端（表现层）跟着放宽：原版求婚对话有两个选项条件写着
    /// 「Hero.MainHero.Spouse == null」，第一次结婚之后选项就直接消失了。
    /// 服务端已经允许再娶，客户端也得让这个选项重新出现。
    ///
    /// 只改这几条对话条件，不动 Hero.get_Spouse —— 别的界面（百科、家族栏）
    /// 仍然按真实配偶显示，不会出现"全世界都以为你没结婚"。
    ///
    /// 另外附一条**纯文案**补丁：原版那句调情台词（「大人，我注意到你还没有娶妻」）
    /// 是按**玩家自己的性别**挑的，隐含"对面一定是异性"（见
    /// RomanceCampaignBehavior.conversation_player_can_open_courtship_on_condition）。
    /// 我们放行了玩家参与的同性配对之后，女玩家 × 女 NPC 会冒出男性视角的求婚词。
    /// 这里改成按**对面**的性别挑原版词条（见 <see cref="FlirtationLinePostfix"/>）。
    /// </summary>
    internal static class ClientPolygamyPatches
    {
        private const string ConditionMainHero =
            "conversation_player_eligible_for_marriage_with_conversation_hero_on_condition";

        private const string ConditionRelative =
            "conversation_player_eligible_for_marriage_with_hero_rltv_on_condition";

        private const string ConditionFlirt =
            "conversation_player_can_open_courtship_on_condition";

        private static bool _installed;

        /// <summary>三条原版对话条件补丁是否都挂上了（自检读这个）。</summary>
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

            // 不再用本机的 allowMultipleSpouses 决定要不要挂补丁：
            // familyRules 不随 Coop 同步，队友机器上很可能整段缺失（默认 false），
            // 那样第一次结婚之后，他客户端的原版求婚/完婚选项就会全部消失，
            // 但服务端其实是允许再娶的。挂上补丁、条件里再判断，才不会被配置拖累。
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

        // ── 前缀 ────────────────────────────────────────────────────

        /// <summary>
        /// "跟眼前这位对话英雄求婚"——原版要求玩家未婚。
        /// 这里**只**做「按钮该不该亮」的本地提示：活着、非在押、不同势力交战、不是已有配偶。
        /// 真正的判定（同性/近亲/子女上限/对方已婚/聘礼/是否玩家）全在服务端
        /// FamilyRules.EvaluateMarriageRequest 里做，最终以服务端回执为准；
        /// 客户端不再调 MarriageModel.IsCoupleSuitableForMarriage 自己跑一遍规则。
        /// </summary>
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
                // 本地"能不能点"的提示：只做不需要权威状态就能确定的粗筛。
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

        /// <summary>"替家族里的亲属求婚"——原版同样要求玩家未婚。</summary>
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

        // ── 后缀 ────────────────────────────────────────────────────

        /// <summary>
        /// 原版挑这句调情台词时只看**玩家自己的性别**：
        ///   玩家女 → 「大人，我注意到你还没有娶妻。」（bjJs0eeB）
        ///   玩家男 → 「女士，我是你最热忱的倾慕者。」（v1hC6Aem）
        /// 原版异性婚配下"玩家女 ⇒ 对面男"恒成立，所以从没出过问题；
        /// 我们放行「玩家参与」的同性配对之后，女玩家 × 女 NPC 就会拿到男性视角的求婚词，
        /// 男玩家 × 男 NPC 反过来会把对面叫成「女士」。
        ///
        /// 改成按**对面**的性别挑词：四句全部复用原版词条（不用新加翻译），
        /// 异性场景（= 原版的全部场景）逐字不变，同性场景立刻通顺。
        /// 这条只改界面文案，不动任何状态，服务端权威判定不受影响。
        /// </summary>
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

        /// <summary>
        /// 选词规则（纯函数，自检直接调，不用进战役）：
        ///   对面女 + 初次开口 → v1hC6Aem「女士，我是你最热忱的倾慕者。」
        ///   对面男 + 初次开口 → bjJs0eeB「大人，我注意到你还没有娶妻。」
        ///   对面女 + 再给一次机会 → 4iTaEZKg「我的女士，你能再给我一次证明自己的机会吗？」
        ///   对面男 + 再给一次机会 → 2WnhUBMM「大人，你能再给我一次证明自己的机会吗？」
        /// </summary>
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

        /// <summary>客户端只负责"让选项出现"，能不能真的结婚由服务端判定。</summary>
        private static bool IsActive()
        {
            return Config.Current != null;
        }
    }
}