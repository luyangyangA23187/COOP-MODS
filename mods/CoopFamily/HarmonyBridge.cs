using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
#if NET6_0_OR_GREATER
using HarmonyLib;
#endif

namespace CoopFamily
{
    /// <summary>
    /// 把本模组对 0Harmony 的依赖重定向到「Coop 已经加载的那一份」。
    ///
    /// 背景：专用服务器的模块加载器只从 engine\bin 解析依赖，所以我们自己带的
    /// 0Harmony 副本会被单独加载，进而和 Coop 的 MonoMod/Cecil 版本打架
    /// （上一次的表现是 ILGenerator.MarkSequencePoint 缺失，所有补丁都失败）。
    /// 这里改成优先返回 AppDomain 里已加载的同名程序集，只有在完全没加载时才
    /// 退回到 Coop 模块目录里的那份文件。
    ///
    /// 客户端（.NET Framework 4.7.2）没有编译期引用，靠 HarmonyReflection 走反射。
    /// </summary>
    internal static class HarmonyBridge
    {
        private static bool _resolverInstalled;
        private static bool _installAttempted;

        public static void EnsureResolver()
        {
            if (_resolverInstalled)
            {
                return;
            }
            _resolverInstalled = true;
            AppDomain.CurrentDomain.AssemblyResolve += OnResolve;
            Log.Info("[harmony] assembly resolver installed");
        }

        public static void TryInstall()
        {
            if (_installAttempted)
            {
                return;
            }
            _installAttempted = true;

            EnsureResolver();
        }

#if NET6_0_OR_GREATER
        /// <summary>确保依赖重定向已就绪后，创建我们自己 id 的 Harmony 实例。</summary>
        public static Harmony CreateHarmony(string id)
        {
            EnsureResolver();
            return new Harmony(id);
        }
#endif

        public static Assembly FindLoaded(string simpleName)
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

        /// <summary>没加载过就按模块目录把它 LoadFrom 进来（同一路径后续不会重复加载）。</summary>
        public static Assembly ForceLoad(string simpleName)
        {
            Assembly loaded = FindLoaded(simpleName);
            if (loaded != null)
            {
                return loaded;
            }

            string path = FindOnDisk(simpleName);
            if (path == null)
            {
                return null;
            }

            try
            {
                Log.Info("[harmony] force load " + simpleName + " <- " + path);
                return Assembly.LoadFrom(path);
            }
            catch (Exception e)
            {
                Log.Error("[harmony] force load failed: " + simpleName, e);
                return null;
            }
        }

        public static string SafeLocation(Assembly a)
        {
            try
            {
                return a == null ? "<null>" : (string.IsNullOrEmpty(a.Location) ? "<no-location>" : a.Location);
            }
            catch
            {
                return "<error>";
            }
        }

        private static Assembly OnResolve(object sender, ResolveEventArgs args)
        {
            try
            {
                string simple = new AssemblyName(args.Name).Name;

                Assembly loaded = FindLoaded(simple);
                if (loaded != null)
                {
                    Log.Info("[harmony] resolve " + simple + " -> loaded " + SafeLocation(loaded));
                    return loaded;
                }

                string path = FindOnDisk(simple);
                if (path != null)
                {
                    Assembly fromDisk = Assembly.LoadFrom(path);
                    Log.Info("[harmony] resolve " + simple + " -> file " + path);
                    return fromDisk;
                }

                Log.Info("[harmony] resolve " + simple + " -> NOT FOUND");
            }
            catch (Exception e)
            {
                Log.Error("[harmony] resolve failed: " + args.Name, e);
            }
            return null;
        }

        private static string FindOnDisk(string simpleName)
        {
            List<string> dirs = new List<string>();
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                dirs.Add(baseDir);
                dirs.Add(Path.Combine(baseDir, "..", "..", "Modules", "Coop", "bin", "Win64_Shipping_Server"));
                dirs.Add(Path.Combine(baseDir, "..", "..", "Modules", "Coop", "bin", "Win64_Shipping_Client"));
                dirs.Add(Path.Combine(baseDir, "..", "Modules", "Coop", "bin", "Win64_Shipping_Server"));
                dirs.Add(Path.Combine(baseDir, "..", "Modules", "Coop", "bin", "Win64_Shipping_Client"));
                dirs.Add(Path.Combine(baseDir, "Modules", "Coop", "bin", "Win64_Shipping_Client"));
                dirs.Add(Path.Combine(baseDir, "..", "..", "..", "Modules", "Coop", "bin", "Win64_Shipping_Client"));
            }
            catch
            {
                // ignore
            }

            for (int i = 0; i < dirs.Count; i++)
            {
                try
                {
                    string candidate = Path.GetFullPath(Path.Combine(dirs[i], simpleName + ".dll"));
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
                catch
                {
                    // ignore
                }
            }
            return null;
        }
    }
}
