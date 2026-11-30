using System;
using System.Reflection;

namespace LivingCharacters
{
    /// <summary>
    /// 给「本机写装备槽」临时开一个 Coop 的允许窗口。
    ///
    /// 为什么必须有这个（2026-11-29 子代理审查查出来，之前一直没发现）：
    /// Coop 用 transpiler 把 `Equipment` 里所有 `_itemSlots[i] = x` 的 `stelem.ref`
    /// 换成了 `GenericPatches.ArrayAssignIntercept`。那个函数是这样：
    ///
    ///     if (CallOriginalPolicy.IsOriginalAllowed()) { items[index] = item; return; }  // 真的写
    ///     if (ModInformation.IsClient) { Logger.Error("Client updated unmanaged {type}"); return; }  // 客户端：丢掉
    ///     ... 服务端：广播 ItemSlotsArrayUpdated
    ///
    /// 也就是说**客户端在 `AllowedThread` 作用域之外写装备槽会被整个丢掉**，连赋值都不做。
    /// 而我们所有本机写入（服务端广播套用、关界面回滚后重套、自愈）全在作用域之外，
    /// 等于一直在空写——日志里的 `slots=3` 是假的（`changed++` 写在调用之后，无条件自增）。
    /// 这就是「脱下来的装备过一会儿又回到手上」「点完成之后又变回旧装备」始终修不掉的原因。
    ///
    /// `AllowedThread` 是引用计数的（`Common.Util.AllowedThread`：`AllowThisThread` /
    /// `RevokeThisThread`，可嵌套），所以进/出成对调用是安全的；它在本模组的主 DLL 里
    /// 不能直接引用（Common 比我们晚加载），只能反射。
    ///
    /// 单机 / 没装 Coop 时找不到类型，`Enter` 返回 false，`Exit` 什么都不做——
    /// 那种情况下本来也没人拦我们的写入。
    /// </summary>
    internal static class CoopWriteGuard
    {
        private static bool _tried;
        private static MethodInfo _allow;
        private static MethodInfo _revoke;
        private static bool _warned;

        private static void Resolve()
        {
            if (_tried)
            {
                return;
            }
            _tried = true;

            try
            {
                Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < all.Length; i++)
                {
                    Assembly assembly = all[i];
                    if (assembly == null)
                    {
                        continue;
                    }

                    Type type = assembly.GetType("Common.Util.AllowedThread", false);
                    if (type == null)
                    {
                        continue;
                    }

                    _allow = type.GetMethod("AllowThisThread",
                        BindingFlags.Static | BindingFlags.Public, null, Type.EmptyTypes, null);
                    _revoke = type.GetMethod("RevokeThisThread",
                        BindingFlags.Static | BindingFlags.Public, null, Type.EmptyTypes, null);
                    if (_allow != null && _revoke != null)
                    {
                        return;
                    }

                    _allow = null;
                    _revoke = null;
                }
            }
            catch (Exception e)
            {
                Log.Warn("[equip] 解析 Coop 的 AllowedThread 失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>进入允许窗口。返回 true 表示这次真的拿到了（`Exit` 必须调用一次）。</summary>
        public static bool Enter(string where)
        {
            if (!Env.IsCoopLoaded)
            {
                return false;
            }

            Resolve();
            if (_allow == null)
            {
                if (!_warned)
                {
                    _warned = true;
                    Log.Warn("[equip] 没找到 Coop 的 Common.Util.AllowedThread：本机装备写入会被 Coop 丢掉"
                        + "（地点 " + where + "）。单机可忽略；联机请把这条报上来。");
                }
                return false;
            }

            try
            {
                _allow.Invoke(null, null);
                return true;
            }
            catch (Exception e)
            {
                Log.Warn("[equip] 进 Coop 写入窗口失败（" + where + "）：" + e.GetType().Name + ": " + e.Message);
                return false;
            }
        }

        /// <summary>离开允许窗口（只会 revoke 一次，多余调用无效）。</summary>
        public static void Exit(bool entered)
        {
            if (!entered || _revoke == null)
            {
                return;
            }

            try
            {
                _revoke.Invoke(null, null);
            }
            catch (Exception e)
            {
                Log.Warn("[equip] 退 Coop 写入窗口失败：" + e.GetType().Name + ": " + e.Message);
            }
        }
    }
}
