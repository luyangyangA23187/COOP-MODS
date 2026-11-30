using CoopBridge;

namespace AffixLoot
{
    /// <summary>
    /// 卫星程序集（AffixLoot.Coop.dll）里的日志出口。
    /// 卫星是另一个程序集，拿不到 internal 的中间层 Log，所以留这个公开小壳；
    /// 两边写的是同一个 affix_loot.log，行首带 [S]/[C] 角色标记。
    /// </summary>
    public static class NetLog
    {
        public static void Write(string message)
        {
            Log.Info(message);
        }
    }
}
