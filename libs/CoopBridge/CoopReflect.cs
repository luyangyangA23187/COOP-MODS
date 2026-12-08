using System;
using System.Collections.Generic;
using System.Reflection;

namespace CoopBridge
{
    /// <summary>
    /// 游戏 / Coop 类型的唯一反射入口。
    ///
    /// 以前每个模组各自写一份 FindType + 遍历 AppDomain，出过两个问题：
    ///   1. 每次调用都扫全部程序集（LC 的 PersonalityHooks 每 5 秒扫一次，成了反射风暴）；
    ///   2. 找不到就永久缓存"没找到"，等 Coop 后来加载了也不会重试。
    /// 这里：命中永久缓存；未命中缓存 5 秒（够 Coop 懒加载完成），会话切换时整体失效。
    /// </summary>
    internal static class CoopReflect
    {
        private static readonly object Gate = new object();
        private static readonly Dictionary<string, Type> Types = new Dictionary<string, Type>(StringComparer.Ordinal);
        private static readonly Dictionary<string, DateTime> Misses = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        private static readonly Dictionary<string, MethodInfo> Methods = new Dictionary<string, MethodInfo>(StringComparer.Ordinal);
        private static readonly TimeSpan MissTtl = TimeSpan.FromSeconds(5);

        public static void Invalidate()
        {
            lock (Gate)
            {
                Types.Clear();
                Misses.Clear();
                Methods.Clear();
            }
        }

        /// <summary>按完整类型名找类型；assemblyHint 只是加速，最终会退到扫已加载程序集。</summary>
        public static Type FindType(string fullName, string assemblyHint = null)
        {
            if (string.IsNullOrEmpty(fullName))
            {
                return null;
            }

            lock (Gate)
            {
                Type cached;
                if (Types.TryGetValue(fullName, out cached))
                {
                    return cached;
                }

                DateTime missAt;
                if (Misses.TryGetValue(fullName, out missAt) && DateTime.UtcNow - missAt < MissTtl)
                {
                    return null;
                }
            }

            Type found = Search(fullName, assemblyHint);

            lock (Gate)
            {
                if (found != null)
                {
                    Types[fullName] = found;
                    Misses.Remove(fullName);
                }
                else
                {
                    Misses[fullName] = DateTime.UtcNow;
                }
            }

            return found;
        }

        private static Type Search(string fullName, string assemblyHint)
        {
            if (!string.IsNullOrEmpty(assemblyHint))
            {
                try
                {
                    Type direct = Type.GetType(fullName + ", " + assemblyHint, false);
                    if (direct != null)
                    {
                        return direct;
                    }
                }
                catch
                {
                    // ignore
                }
            }

            Assembly[] all;
            try
            {
                all = AppDomain.CurrentDomain.GetAssemblies();
            }
            catch
            {
                return null;
            }

            for (int i = 0; i < all.Length; i++)
            {
                Assembly a = all[i];
                if (a == null)
                {
                    continue;
                }

                try
                {
                    Type t = a.GetType(fullName, false);
                    if (t != null)
                    {
                        return t;
                    }
                }
                catch
                {
                    // 个别动态程序集会在 GetType 上抛，跳过
                }
            }

            return null;
        }

        /// <summary>
        /// 创建 Coop 的临时战场装备作用域。克隆/构建任务装备时，客户端不能把临时 Equipment
        /// 当成新的战役托管对象；调用方必须用 using/finally 释放返回的作用域。
        /// Coop 未加载、公开类型改名或构造失败时返回 null，调用方应跳过该临时构造。
        /// </summary>
        public static IDisposable CreateTransientEquipmentScope()
        {
            Type scopeType = FindType("GameInterface.Registry.Auto.TransientEquipmentSyncScope", "GameInterface");
            if (scopeType == null || !typeof(IDisposable).IsAssignableFrom(scopeType))
            {
                return null;
            }

            try
            {
                return Activator.CreateInstance(scopeType) as IDisposable;
            }
            catch
            {
                return null;
            }
        }

        public static Assembly FindAssembly(string simpleName)
        {
            try
            {
                Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < all.Length; i++)
                {
                    Assembly a = all[i];
                    if (a == null)
                    {
                        continue;
                    }

                    if (string.Equals(a.GetName().Name, simpleName, StringComparison.OrdinalIgnoreCase))
                    {
                        return a;
                    }
                }
            }
            catch
            {
                // ignore
            }

            return null;
        }

        public static MethodInfo Method(Type type, string name, params Type[] signature)
        {
            if (type == null || string.IsNullOrEmpty(name))
            {
                return null;
            }

            string key = type.FullName + "|" + name + "|" + Signature(signature);
            lock (Gate)
            {
                MethodInfo cached;
                if (Methods.TryGetValue(key, out cached))
                {
                    return cached;
                }
            }

            MethodInfo m = null;
            try
            {
                m = signature == null || signature.Length == 0
                    ? type.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)
                    : type.GetMethod(name,
                        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static,
                        null, signature, null);
            }
            catch
            {
                // ignore
            }

            if (m != null)
            {
                lock (Gate)
                {
                    Methods[key] = m;
                }
            }

            return m;
        }

        public static MethodInfo MethodOn(string typeName, string assemblyHint, string name, params Type[] signature)
        {
            return Method(FindType(typeName, assemblyHint), name, signature);
        }

        public static object Static(Type type, string member)
        {
            if (type == null || string.IsNullOrEmpty(member))
            {
                return null;
            }

            try
            {
                PropertyInfo p = type.GetProperty(member, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (p != null)
                {
                    return p.GetValue(null, null);
                }

                FieldInfo f = type.GetField(member, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (f != null)
                {
                    return f.GetValue(null);
                }
            }
            catch
            {
                // ignore
            }

            return null;
        }

        public static object Field(object instance, string name)
        {
            if (instance == null || string.IsNullOrEmpty(name))
            {
                return null;
            }

            try
            {
                Type t = instance.GetType();
                FieldInfo f = t.GetField(name,
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
                return f == null ? null : f.GetValue(f.IsStatic ? null : instance);
            }
            catch
            {
                return null;
            }
        }

        public static bool SetField(object instance, string name, object value)
        {
            if (instance == null || string.IsNullOrEmpty(name))
            {
                return false;
            }

            try
            {
                Type t = instance.GetType();
                FieldInfo f = t.GetField(name,
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
                if (f == null)
                {
                    return false;
                }

                f.SetValue(f.IsStatic ? null : instance, value);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>按名读实例属性（含显式接口实现，如 IFoo.Bar，此时按后缀匹配）。</summary>
        public static object Property(object instance, string name)
        {
            if (instance == null || string.IsNullOrEmpty(name))
            {
                return null;
            }

            try
            {
                Type t = instance.GetType();
                PropertyInfo p = FindProperty(t, name);
                return p == null ? null : p.GetValue(instance, null);
            }
            catch
            {
                return null;
            }
        }

        private static PropertyInfo FindProperty(Type type, string name)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

            PropertyInfo p = null;
            try
            {
                p = type.GetProperty(name, flags);
            }
            catch
            {
                // ignore
            }

            if (p != null)
            {
                return p;
            }

            // 显式接口实现：属性名是 "Namespace.IFoo.Bar"，普通 GetProperty 找不到
            try
            {
                PropertyInfo[] all = type.GetProperties(flags);
                for (int i = 0; i < all.Length; i++)
                {
                    string n = all[i].Name;
                    if (n.EndsWith("." + name, StringComparison.Ordinal) || string.Equals(n, name, StringComparison.Ordinal))
                    {
                        return all[i];
                    }
                }
            }
            catch
            {
                // ignore
            }

            return null;
        }

        /// <summary>直接调用已缓存的 MethodInfo；用来避免每次按参数类型重查（泛型/父类参数会查不到）。</summary>
        public static object InvokeMethod(MethodInfo method, object instance, params object[] args)
        {
            if (method == null)
            {
                return null;
            }

            try
            {
                return method.Invoke(method.IsStatic ? null : instance, args);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>取字段（含私有 backing field），返回 FieldInfo 以便调用方自己缓存/复用。</summary>
        public static FieldInfo FieldInfoOf(Type type, string name)
        {
            if (type == null || string.IsNullOrEmpty(name))
            {
                return null;
            }

            try
            {
                return type.GetField(name,
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            }
            catch
            {
                return null;
            }
        }

        public static object Invoke(object instance, string name, params object[] args)
        {
            if (instance == null || string.IsNullOrEmpty(name))
            {
                return null;
            }

            try
            {
                MethodInfo m = Method(instance.GetType(), name, ArgTypes(args));
                return m == null ? null : m.Invoke(instance, args);
            }
            catch
            {
                return null;
            }
        }

        public static Type[] ArgTypes(object[] args)
        {
            if (args == null)
            {
                return Type.EmptyTypes;
            }

            Type[] result = new Type[args.Length];
            for (int i = 0; i < args.Length; i++)
            {
                result[i] = args[i] == null ? typeof(object) : args[i].GetType();
            }

            return result;
        }

        private static string Signature(Type[] signature)
        {
            if (signature == null)
            {
                return string.Empty;
            }

            string s = string.Empty;
            for (int i = 0; i < signature.Length; i++)
            {
                s += (i == 0 ? string.Empty : ",") + (signature[i] == null ? "?" : signature[i].FullName);
            }

            return s;
        }
    }
}
