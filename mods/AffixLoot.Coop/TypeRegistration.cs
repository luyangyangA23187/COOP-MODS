using System;
using System.Collections;
using System.Reflection;

namespace AffixLoot.Coop
{
    /// <summary>
    /// 把我们的消息类型**显式**注册进 Coop 的序列化类型映射器。
    ///
    /// 为什么需要：`SerializableTypeMapper` 默认靠扫程序集里的 `[ProtoContract]` 建表。
    /// 它在扫描时如果某个程序集 `GetTypes()` 抛了 `ReflectionTypeLoadException`，会**静默**
    /// 当成空集处理（源码里就是 `catch → Array.Empty&lt;Type&gt;()`）。我们的卫星程序集是
    /// 运行时才 LoadFrom 进来的，正好处在"可能没被扫到"的位置——一旦没扫到，服务端收到包时
    /// `TryGetType(id)` 返回 false，整个包被丢掉，而且**只写 Coop 的控制台日志**（专用服务器上看不到），
    /// 表现就是"客户端说已发送、服务端毫无反应"。
    ///
    /// 所以两端启动时都主动把这两个类型塞进映射器，绕开扫描的不确定性。
    /// </summary>
    internal static class TypeRegistration
    {
        public static void Register()
        {
            try
            {
                object mapper = FindMapper();
                if (mapper == null)
                {
                    NetLogWrite("[net] 找不到 Coop 的类型映射器，跳过显式注册（将依赖它的自动扫描）");
                    return;
                }

                MethodInfo addTypes = null;
                MethodInfo[] methods = mapper.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public);
                for (int i = 0; i < methods.Length; i++)
                {
                    if (methods[i].Name == "AddTypes")
                    {
                        addTypes = methods[i];
                        break;
                    }
                }

                if (addTypes == null)
                {
                    NetLogWrite("[net] 映射器没有 AddTypes，跳过显式注册");
                    return;
                }

                Type[] ours = new Type[] { typeof(AffixRequest), typeof(AffixResponse) };
                addTypes.Invoke(mapper, new object[] { ours });
                NetLogWrite("[net] 已把消息类型注册进 Coop 序列化表: AffixRequest / AffixResponse");
            }
            catch (Exception e)
            {
                NetLogWrite("[net] 显式注册消息类型失败: " + e.GetType().Name + ": " + e.Message);
            }
        }

        private static object FindMapper()
        {
            // 1) 首选：容器里的 ICommonSerializer，它内部持有映射器
            try
            {
                Type serializerType = FindType("Common.Serialization.ICommonSerializer");
                if (serializerType != null)
                {
                    object serializer = ResolveFromContainer(serializerType);
                    if (serializer != null)
                    {
                        object mapper = GetMember(serializer, "typeMapper") ?? GetMember(serializer, "TypeMapper")
                            ?? GetMember(serializer, "mapper");
                        if (mapper != null)
                        {
                            return mapper;
                        }
                    }
                }
            }
            catch
            {
                // 落到下面的兜底
            }

            // 2) 兜底：直接 new 一个（public 无参构造）。它和容器里那个是两个实例，
            //    但对"服务端能否解析 id"这件事没帮助，只作为最后的诊断手段。
            try
            {
                Type mapperType = FindType("Common.Serialization.SerializableTypeMapper");
                if (mapperType != null)
                {
                    return Activator.CreateInstance(mapperType);
                }
            }
            catch
            {
                // ignore
            }

            return null;
        }

        private static object GetMember(object target, string name)
        {
            try
            {
                Type t = target.GetType();
                FieldInfo field = null;
                for (Type cur = t; cur != null && field == null; cur = cur.BaseType)
                {
                    field = cur.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                }
                if (field != null)
                {
                    return field.GetValue(target);
                }

                PropertyInfo property = t.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                return property == null ? null : property.GetValue(target, null);
            }
            catch
            {
                return null;
            }
        }

        private static object ResolveFromContainer(Type serviceType)
        {
            try
            {
                Type provider = FindType("GameInterface.ContainerProvider");
                if (provider == null)
                {
                    return null;
                }

                MethodInfo tryResolve = null;
                MethodInfo[] methods = provider.GetMethods(BindingFlags.Public | BindingFlags.Static);
                for (int i = 0; i < methods.Length; i++)
                {
                    if (methods[i].Name == "TryResolve" && methods[i].IsGenericMethodDefinition)
                    {
                        tryResolve = methods[i];
                        break;
                    }
                }
                if (tryResolve == null)
                {
                    return null;
                }

                object[] args = new object[] { null };
                object ok = tryResolve.MakeGenericMethod(serviceType).Invoke(null, args);
                return ok is bool && (bool)ok ? args[0] : null;
            }
            catch (Exception e)
            {
                NetLogWrite("[net] 从容器取序列化器失败: " + e.Message);
                return null;
            }
        }

        private static Type FindType(string fullName)
        {
            try
            {
                Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < all.Length; i++)
                {
                    Type type = all[i] == null ? null : all[i].GetType(fullName, false);
                    if (type != null)
                    {
                        return type;
                    }
                }
            }
            catch
            {
                // ignore
            }

            return null;
        }

        private static void NetLogWrite(string message)
        {
            AffixLoot.NetLog.Write(message);
        }
    }
}
