using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace MultipleFix
{
    /// <summary>原版零件解锁按「研究点」累积：冶炼/锻造各给一次收益，攒够需求就开一个新零件。
    /// 这里只放大收益，不动需求公式，所以进度按倍速推进而不是跳档。</summary>
    internal sealed class SmithingPartLearningFeature : ModFeature
    {
        private const string ModelTypeName = "TaleWorlds.CampaignSystem.GameComponents.DefaultSmithingModel";
        private const string SmeltMethodName = "GetPartResearchGainForSmeltingItem";
        private const string SmithMethodName = "GetPartResearchGainForSmithingItem";

        private static bool _installed;
        private static bool _failed;

        public override string Id
        {
            get { return "smithing_part_learning"; }
        }

        public override bool IsEnabled(Config cfg)
        {
            return cfg != null && Math.Abs(cfg.SmithingPartLearningSpeed - 1f) > 0.001f;
        }

        public override bool TryEnable()
        {
            if (_installed)
            {
                return true;
            }
            if (_failed)
            {
                return false;
            }

            try
            {
                Type modelType = CoopReflect.FindType(ModelTypeName);
                if (modelType == null)
                {
                    _failed = true;
                    Log.Error("[smithing] 找不到 " + ModelTypeName + "（游戏版本变了？）");
                    return false;
                }

                MethodInfo smelt = CoopReflect.Method(modelType, SmeltMethodName, typeof(ItemObject), typeof(Hero));
                MethodInfo smith = CoopReflect.Method(modelType, SmithMethodName, typeof(ItemObject), typeof(Hero), typeof(bool));
                MethodInfo postfix = CoopReflect.Method(typeof(SmithingPartLearningFeature), "GainPostfix");
                if (smelt == null || smith == null || postfix == null
                    || smelt.ReturnType != typeof(int) || smith.ReturnType != typeof(int))
                {
                    _failed = true;
                    Log.Error("[smithing] 方法形状对不上（游戏版本变了？） 冶炼=" + (smelt != null)
                        + " 锻造=" + (smith != null) + " 后置=" + (postfix != null));
                    return false;
                }

                HarmonyHandle handle = HarmonyHost.Create("MultipleFix.SmithingPartLearning");
                if (handle == null)
                {
                    _failed = true;
                    Log.Warn("[smithing] 0Harmony 不可用，跳过");
                    return false;
                }

                bool okSmelt = handle.Patch(smelt, null, postfix, null);
                bool okSmith = handle.Patch(smith, null, postfix, null);
                if (!okSmelt || !okSmith)
                {
                    _failed = true;
                    Log.Error("[smithing] 补丁安装失败: 冶炼=" + okSmelt + " 锻造=" + okSmith);
                    return false;
                }

                _installed = true;
                Log.Info("[smithing] 零件研究收益 x" + F(MultipleFixSubModule.Cfg.SmithingPartLearningSpeed)
                    + "（冶炼与锻造都生效）");
                return true;
            }
            catch (Exception e)
            {
                _failed = true;
                Log.Error("[smithing] 启用失败: " + e);
                return false;
            }
        }

        /// <summary>原版收益是 int；乘完至少给 1，否则低价值物品会被取整成 0 反而变慢。</summary>
        private static void GainPostfix(ref int __result)
        {
            try
            {
                float speed = MultipleFixSubModule.Cfg.SmithingPartLearningSpeed;
                if (speed <= 0f || Math.Abs(speed - 1f) <= 0.001f)
                {
                    return;
                }

                int scaled = (int)Math.Round(__result * speed, MidpointRounding.AwayFromZero);
                __result = scaled < 1 ? 1 : scaled;
            }
            catch (Exception e)
            {
                Log.Error("[smithing] 收益后置失败: " + e.Message);
            }
        }

        private static string F(float value)
        {
            return value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
