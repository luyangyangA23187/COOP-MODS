using System;
using System.Reflection;

namespace CoopBridge
{
    /// <summary>
    /// Coop 网络侧的唯一入口：拿容器里的服务、发消息。
    ///
    /// 关键事实（踩过的坑）：
    ///   · Coop 每个会话重建容器（退出时 ContainerProvider.Clear()），所以本类
    ///     不缓存实例，失败就 Invalidate() 重新解析；
    ///   · INetwork.SendAll 在 0 个对端时静默丢弃（不抛异常），所以"没抛异常"
    ///     不等于"发出去了"——TrySendAll 的返回值只代表"调用到位"；
    ///   · 订阅消息必须用实例方法（弱引用会回收静态方法组），订阅逻辑仍放在
    ///     各模组的 *Coop 卫星程序集里（那里能编译期引用 Common，避免表达式树反射）。
    /// </summary>
    internal static class CoopNet
    {
        private static Type _containerProviderType;

        public static string LastError { get; private set; }

        public static void Invalidate()
        {
            _containerProviderType = null;
            LastError = null;
        }

        /// <summary>从 Coop 容器里解析一个服务（按完整类型名）。</summary>
        public static object Resolve(string typeName)
        {
            Type serviceType = CoopReflect.FindType(typeName);
            if (serviceType == null)
            {
                LastError = "找不到类型 " + typeName;
                return null;
            }

            try
            {
                Type cp = ContainerProviderType();
                if (cp == null)
                {
                    LastError = "找不到 GameInterface.ContainerProvider";
                    return null;
                }

                MethodInfo tryResolve = null;
                MethodInfo[] methods = cp.GetMethods(BindingFlags.Public | BindingFlags.Static);
                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo m = methods[i];
                    if (m.Name == "TryResolve" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1)
                    {
                        tryResolve = m;
                        break;
                    }
                }

                if (tryResolve == null)
                {
                    LastError = "ContainerProvider.TryResolve 形状对不上";
                    return null;
                }

                object[] args = new object[] { null };
                object ok = tryResolve.MakeGenericMethod(serviceType).Invoke(null, args);
                if (ok is bool && (bool)ok)
                {
                    return args[0];
                }

                LastError = "容器里没有 " + typeName;
                return null;
            }
            catch (Exception e)
            {
                LastError = (e.InnerException ?? e).Message;
                return null;
            }
        }

        /// <summary>广播一条 IMessage。返回 false 只表示"没调到位"，不代表对端收到。</summary>
        public static bool TrySendAll(object message)
        {
            if (message == null)
            {
                return false;
            }

            object network = Resolve("Common.Network.INetwork");
            if (network == null)
            {
                return false;
            }

            try
            {
                MethodInfo[] methods = network.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance);
                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo m = methods[i];
                    if (m.Name != "SendAll")
                    {
                        continue;
                    }

                    ParameterInfo[] ps = m.GetParameters();
                    if (ps.Length != 1 || !ps[0].ParameterType.IsInstanceOfType(message))
                    {
                        continue;
                    }

                    // 跳过 IPacket 重载（两者都只有一个参数，靠 IsInstanceOfType 已经区分）
                    m.Invoke(network, new[] { message });
                    return true;
                }

                LastError = "INetwork.SendAll(IMessage) 找不到";
                return false;
            }
            catch (Exception e)
            {
                LastError = (e.InnerException ?? e).Message;
                return false;
            }
        }

        private static Type ContainerProviderType()
        {
            if (_containerProviderType != null)
            {
                return _containerProviderType;
            }

            _containerProviderType = CoopReflect.FindType("GameInterface.ContainerProvider", "GameInterface");
            return _containerProviderType;
        }
    }
}
