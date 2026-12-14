using System;
using System.IO;

namespace CoopBridge
{
    /// <summary>
    /// 合并模块（CalradiaKingdomExpansion）的侧别开关。模块根目录的 profile.txt 由 switch-profile.ps1 写入，
    /// 取值 full / rhodok / amazon；rhodok 表示只留罗多克，amazon 表示只留亚马逊。
    /// </summary>
    internal static class CkeProfile
    {
        private static string _name;

        public static string Name
        {
            get
            {
                if (_name == null)
                {
                    _name = Read();
                }

                return _name;
            }
        }

        /// <summary>side 传 "rhodok" 或 "amazon"；被关闭的那一侧返回 true。</summary>
        public static bool Disabled(string side)
        {
            string profile = Name;
            if (profile == "rhodok")
            {
                return side == "amazon";
            }

            if (profile == "amazon")
            {
                return side == "rhodok";
            }

            return false;
        }

        private static string Read()
        {
            try
            {
                string dir = Path.GetDirectoryName(typeof(CkeProfile).Assembly.Location);
                string path = Path.GetFullPath(Path.Combine(dir, "..", "..", "profile.txt"));
                if (File.Exists(path))
                {
                    return File.ReadAllText(path).Trim().ToLowerInvariant();
                }
            }
            catch
            {
                // 读不到就当 full
            }

            return "full";
        }
    }
}
