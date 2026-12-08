using System;
using System.IO;

namespace CoopBridge
{
    internal static class Paths
    {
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

        public static string DataRoot
        {
            get
            {
                string env = ReadEnv("COOPDATA_DIR");
                if (string.IsNullOrEmpty(env))
                {
                    env = ReadEnv("COOP_DATA_DIR");
                }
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
