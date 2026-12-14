using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LivingCharacters
{
    /// <summary>宣战/议和事务的界面透出：决策面板说明后补一段「性格大修」，支持者头像悬停时显示这一票的构成。
    /// 只在客户端挂；票数本身由服务端 `PersonalityHooks.VotePostfix` 结算，这里只做展示，不写任何状态。</summary>
    internal static class DecisionUiPatch
    {
        private const string Marker = "性格大修 · ";
        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static bool _installed;
        private static HarmonyHandle _handle;
        private static FieldInfo _clanField;
        private static Type _tooltipType;
        private static ConstructorInfo _tooltipCtor;
        private static readonly ConditionalWeakTable<object, string> Reasons = new ConditionalWeakTable<object, string>();

        internal static bool TryInstall()
        {
            if (_installed)
            {
                return true;
            }
            if (Env.IsServer || !HarmonyHost.Available)
            {
                return false;
            }

            Type optionType = CoopReflect.FindType(
                "TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions.DecisionOptionVM",
                "TaleWorlds.CampaignSystem.ViewModelCollection");
            Type supporterType = CoopReflect.FindType(
                "TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions.DecisionSupporterVM",
                "TaleWorlds.CampaignSystem.ViewModelCollection");
            if (optionType == null || supporterType == null)
            {
                Log.Warn("[ui] 决策界面类型未就绪，稍后重试");
                return false;
            }

            _clanField = supporterType.GetField("_clan", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo hint = supporterType.GetMethod("ExecuteBeginHint", AnyInstance);
            ConstructorInfo ctor = FindOptionCtor(optionType);
            MethodInfo war = typeof(DeclareWarDecision).GetMethod("GetSupportDescription", AnyInstance);
            MethodInfo peace = typeof(MakePeaceKingdomDecision).GetMethod("GetSupportDescription", AnyInstance);
            MethodInfo descriptionPostfix = typeof(DecisionUiPatch).GetMethod("DescriptionPostfix", BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo optionPostfix = typeof(DecisionUiPatch).GetMethod("OptionPostfix", BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo hintPrefix = typeof(DecisionUiPatch).GetMethod("HintPrefix", BindingFlags.Static | BindingFlags.NonPublic);
            if (_clanField == null || hint == null || ctor == null || war == null || peace == null
                || descriptionPostfix == null || optionPostfix == null || hintPrefix == null)
            {
                Log.Warn("[ui] 决策界面成员不齐，跳过说明层");
                return false;
            }

            _handle = HarmonyHost.Create("LivingCharacters.DecisionUi");
            bool ok = _handle.Patch(war, postfix: descriptionPostfix);
            if (ok && !ReferenceEquals(peace, war))
            {
                ok = _handle.Patch(peace, postfix: descriptionPostfix);
            }
            ok = ok && _handle.Patch(ctor, postfix: optionPostfix);
            ok = ok && _handle.Patch(hint, prefix: hintPrefix);
            if (!ok)
            {
                _handle.UnpatchAll();
                return false;
            }

            _installed = true;
            Log.Info("[ui] 决策说明层已挂：宣战/议和说明段 + 支持者悬停理由");
            return true;
        }

        private static ConstructorInfo FindOptionCtor(Type optionType)
        {
            ConstructorInfo[] ctors = optionType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            for (int i = 0; i < ctors.Length; i++)
            {
                if (ctors[i].GetParameters().Length == 5)
                {
                    return ctors[i];
                }
            }
            return null;
        }

        private static void DescriptionPostfix(object __instance, ref TextObject __result)
        {
            try
            {
                string extra = BuildText(__instance, null);
                if (extra == null)
                {
                    return;
                }
                string current = __result == null ? string.Empty : __result.ToString();
                int cut = current.IndexOf(Marker, StringComparison.Ordinal);
                if (cut >= 0)
                {
                    current = current.Substring(0, cut).TrimEnd();
                }
                __result = new TextObject(current.Length == 0 ? extra : current + "\n\n" + extra);
            }
            catch (Exception e)
            {
                Log.Error("[ui] 决策说明追加失败", e);
            }
        }

        /// <summary>`DecisionOptionVM` 构造时把「支持者 → 这一票的构成」记进弱表，供悬停时取用。</summary>
        private static void OptionPostfix(object __instance)
        {
            try
            {
                if (!VoteUiReady())
                {
                    return;
                }
                object decision = CoopReflect.Property(__instance, "Decision");
                object option = CoopReflect.Property(__instance, "Option");
                if (decision == null || option == null)
                {
                    return;
                }
                if (!(decision is DeclareWarDecision) && !(decision is MakePeaceKingdomDecision))
                {
                    return;
                }
                IEnumerable supporters = CoopReflect.Property(__instance, "SupportersOfThisOption") as IEnumerable;
                if (supporters == null)
                {
                    return;
                }
                foreach (object supporter in supporters)
                {
                    Clan supporterClan = _clanField.GetValue(supporter) as Clan;
                    if (supporterClan == null || supporterClan == Clan.PlayerClan)
                    {
                        continue;
                    }
                    string text = BuildText(decision, option, supporterClan);
                    if (!string.IsNullOrEmpty(text))
                    {
                        Reasons.Remove(supporter);
                        Reasons.Add(supporter, text);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("[ui] 决策理由登记失败", e);
            }
        }

        private static bool HintPrefix(object __instance)
        {
            string text;
            if (!Reasons.TryGetValue(__instance, out text))
            {
                return true;
            }
            try
            {
                if (ShowTooltip(text))
                {
                    return false;
                }
            }
            catch (Exception e)
            {
                Log.Error("[ui] 决策理由提示失败", e);
            }
            return true;
        }

        private static bool ShowTooltip(string text)
        {
            if (_tooltipType == null)
            {
                _tooltipType = CoopReflect.FindType(
                    "TaleWorlds.Core.ViewModelCollection.Information.TooltipProperty",
                    "TaleWorlds.Core.ViewModelCollection");
                if (_tooltipType == null)
                {
                    return false;
                }
            }
            if (_tooltipCtor == null)
            {
                ConstructorInfo[] ctors = _tooltipType.GetConstructors();
                for (int i = 0; i < ctors.Length; i++)
                {
                    ParameterInfo[] parameters = ctors[i].GetParameters();
                    if (parameters.Length == 6 && parameters[4].ParameterType.IsEnum)
                    {
                        _tooltipCtor = ctors[i];
                        break;
                    }
                }
                if (_tooltipCtor == null)
                {
                    return false;
                }
            }

            object flag = Enum.ToObject(_tooltipCtor.GetParameters()[4].ParameterType, 1);
            object property = _tooltipCtor.Invoke(new[] { "这一票怎么来的", text, 0, false, flag, null });
            Type listType = typeof(List<>).MakeGenericType(_tooltipType);
            IList list = (IList)Activator.CreateInstance(listType);
            list.Add(property);
            InformationManager.ShowTooltip(listType, list);
            return true;
        }

        /// <summary>说明段（decision 无 outcome）或单票拆解（有 outcome；`clan` 为空返回 null）。</summary>
        private static string BuildText(object decision, object outcome, Clan clan = null)
        {
            if (!VoteUiReady())
            {
                return null;
            }
            DeclareWarDecision war = decision as DeclareWarDecision;
            MakePeaceKingdomDecision peace = decision as MakePeaceKingdomDecision;
            if (!(decision is KingdomDecision) || (war == null && peace == null))
            {
                return null;
            }

            IFaction enemy = war != null ? war.FactionToDeclareWarOn : peace.FactionToMakePeaceWith;
            string topic = war != null ? "宣战" : "议和";
            string enemyName = enemy == null ? "对方" : enemy.Name.ToString();
            if (clan == null)
            {
                clan = SafePlayerClan();
            }
            if (clan == null || clan.Leader == null)
            {
                return null;
            }

            PersonalityVector vector;
            try
            {
                vector = PersonalityCalculator.Compute(clan.Leader);
            }
            catch (Exception)
            {
                return null;
            }

            float instability = VoteInfluence.InstabilityOf(clan);
            float affinity = VoteInfluence.AffinityOf(clan.Leader, enemy);
            float[] terms = new float[VoteInfluence.TraitLabels.Length];
            float traits = war != null
                ? VoteInfluence.WarTraits(vector, terms)
                : VoteInfluence.PeaceTraits(vector, terms);
            float context = war != null
                ? VoteInfluence.WarContext(instability, affinity)
                : VoteInfluence.PeaceContext(instability, affinity);
            float weight = Config.Current.PersonalityWeight;
            float raw = traits + context;
            if (raw < -VoteInfluence.Cap) raw = -VoteInfluence.Cap;
            else if (raw > VoteInfluence.Cap) raw = VoteInfluence.Cap;
            float delta = raw * weight;
            if (outcome != null)
            {
                float sign = (war != null ? WarSide(outcome) : PeaceSide(outcome)) ? 1f : -1f;
                if (sign < 0f)
                {
                    traits = -traits;
                    context = -context;
                    delta = -delta;
                    for (int i = 0; i < terms.Length; i++)
                    {
                        terms[i] = -terms[i];
                    }
                }
            }

            string drivers = Drivers(terms);
            if (outcome == null)
            {
                return Marker + topic + "议事：每个家族领袖的十条性格都会影响这一票，封地的治安与忠诚、对敌方领袖的旧怨也会修正立场。"
                    + "\n你的家族领袖" + clan.Leader.Name + "对" + enemyName + "：" + Breakdown(traits, context, delta, weight, drivers);
            }
            return topic + enemyName + "：" + Breakdown(traits, context, delta, weight, drivers);
        }

        private static string Breakdown(float traits, float context, float delta, float weight, string drivers)
        {
            string text = "性格 " + Signed(traits) + " 分，封地治安/忠诚与旧怨 " + Signed(context) + " 分，合计 " + Signed(delta) + " 分";
            if (Math.Abs(weight - 1f) > 0.001f)
            {
                text += "（性格权重 " + weight.ToString("0.00") + "）";
            }
            if (!string.IsNullOrEmpty(drivers))
            {
                text += "；主要来自 " + drivers;
            }
            return text + "。";
        }

        /// <summary>最强的两三个性格项，带符号；权重为零的项不列。</summary>
        private static string Drivers(float[] terms)
        {
            string positive = null;
            string negative = null;
            for (int i = 0; i < terms.Length; i++)
            {
                float value = terms[i];
                string item = VoteInfluence.TraitLabels[i] + " " + Signed(value);
                if (value >= 0.9f)
                {
                    positive = positive == null ? item : positive + "、" + item;
                }
                else if (value <= -0.9f)
                {
                    negative = negative == null ? item : negative + "、" + item;
                }
            }
            if (positive == null)
            {
                return negative;
            }
            return negative == null ? positive : positive + "；反向 " + negative;
        }

        private static bool WarSide(object outcome)
        {
            DeclareWarDecision.DeclareWarDecisionOutcome typed = outcome as DeclareWarDecision.DeclareWarDecisionOutcome;
            return typed == null || typed.ShouldWarBeDeclared;
        }

        private static bool PeaceSide(object outcome)
        {
            MakePeaceKingdomDecision.MakePeaceDecisionOutcome typed = outcome as MakePeaceKingdomDecision.MakePeaceDecisionOutcome;
            return typed == null || typed.ShouldPeaceBeDeclared;
        }

        private static Clan SafePlayerClan()
        {
            try
            {
                return Clan.PlayerClan;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static bool VoteUiReady()
        {
            Config config = Config.Current;
            if (config == null || !config.Enable || !config.PersonalityEnable || !config.AiEnable || !config.AiVote)
            {
                return false;
            }
            return PersonalityState.Ready;
        }

        private static string Signed(float value)
        {
            return value.ToString("+0.0;-0.0;0.0");
        }
    }
}
