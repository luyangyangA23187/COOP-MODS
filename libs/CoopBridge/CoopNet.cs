using System;
using System.Reflection;

namespace CoopBridge
{
    /// <summary>
    /// Coop 每个会话重建容器（退出时 ContainerProvider.Clear()），所以不能缓存实例，失败必须 Invalidate() 重解析。
    /// INetwork.SendAll 在 0 个对端时静默丢弃（不抛异常），所以"没抛异常"不等于"发出去了"。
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

        /// <summary>返回值只表示调用到位，不代表对端收到。</summary>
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
