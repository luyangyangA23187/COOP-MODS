using System;
using System.IO;

namespace CoopBridge
{
    /// <summary>路径约定：模块目录、CoopData、日志目录。</summary>
    internal static class Paths
    {
        /// <summary>本模组 DLL 所在目录（Modules\&lt;Mod&gt;\bin\Win64_Shipping_*）。</summary>
        public static string ModuleDir
        {
            get
            {
                try
                {
                    string loc = typeof(Paths).Assembly.Location;
                    if (!string.IsNullOrEmpty(loc))
                    {
                        return Path.GetDirectoryName(loc);
                    }
                }
                catch
                {
                    // ignore
                }

                return AppDomain.CurrentDomain.BaseDirectory ?? ".";
            }
        }

        /// <summary>模组根目录（Modules\&lt;Mod&gt;）。</summary>
        public static string ModuleRoot
        {
            get
            {
                try
                {
                    DirectoryInfo d = new DirectoryInfo(ModuleDir);
                    if (d != null && d.Parent != null && d.Parent.Parent != null)
                    {
                        return d.Parent.Parent.FullName;
                    }
                }
                catch
                {
                    // ignore
                }

                return ModuleDir;
            }
        }

        /// <summary>
        /// 用户数据目录：&lt;Documents&gt;\Mount and Blade II Bannerlord\CoopData。
        /// 允许用环境变量 COOPDATA_DIR 覆盖（测试服用）。
        /// </summary>
        public static string DataRoot
        {
            get
            {
                string env = ReadEnv("COOPDATA_DIR");
                if (!string.IsNullOrEmpty(env))
                {
                    return env;
                }

                try
                {
                    string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                    if (!string.IsNullOrEmpty(docs))
                    {
                        return Path.Combine(docs, "Mount and Blade II Bannerlord", "CoopData");
                    }
                }
                catch
                {
                    // ignore
                }

                return Path.Combine(ModuleRoot, "CoopData");
            }
        }

        public static string ConfigFile
        {
            get { return Path.Combine(DataRoot, "mod-config.json"); }
        }

        /// <summary>日志文件：优先用 &lt;envPrefix&gt;_LOG_DIR 指定目录（多开测试分流），否则放模块根目录。</summary>
        public static string LogFile(string fileName, string envPrefix)
        {
            string dir = ReadEnv(envPrefix + "_LOG_DIR");
            if (string.IsNullOrEmpty(dir))
            {
                dir = ModuleRoot;
            }

            return Path.Combine(dir, fileName);
        }

        public static string EnsureDir(string dir)
        {
            try
            {
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
            }
            catch
            {
                // ignore
            }

            return dir;
        }

        private static string ReadEnv(string name)
        {
            try
            {
                return Environment.GetEnvironmentVariable(name);
            }
            catch
            {
                return null;
            }
        }
    }
}
