using System;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace CoopBattleImmersion
{
    /// <summary>
    /// 大旗必须引用真实的 BannerEffect；零增益效果在旗帜物品 XML 加载前注册。
    /// </summary>
    internal static class BannerVisualEffect
    {
        internal const string Id = "CoopVisualOnly";

        internal static bool EnsureRegistered()
        {
            MBObjectManager manager = MBObjectManager.Instance;
            if (manager == null)
            {
                throw new InvalidOperationException("MBObjectManager 尚未初始化");
            }
            if (manager.GetObject<BannerEffect>(Id) != null)
            {
                return false;
            }

            BannerEffect effect = new BannerEffect(Id);
            effect.Initialize("无战斗增益", "纯视觉旗帜，不提供战斗增益。",
                0f, 0f, 0f, EffectIncrementType.Add);
            if (manager.RegisterObject(effect) == null)
            {
                throw new InvalidOperationException("BannerEffect 注册失败: " + Id);
            }
            return true;
        }
    }
}
