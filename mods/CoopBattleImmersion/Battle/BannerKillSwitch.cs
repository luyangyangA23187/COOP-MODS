namespace CoopBattleImmersion
{
    /// <summary>
    /// 战场旗帜功能总闸。只控制运行时，不影响模块 XML 与资源加载。
    /// 原生旗帜覆盖资源已从模块移除；排查用渲染探针和掩码实验不参与正式运行。
    /// </summary>
    internal static class BannerKillSwitch
    {
        internal static readonly bool Disabled = false;
    }
}
