using System.IO;
using CoopBridge;

namespace AffixLoot
{
    internal static class ModPaths
    {
        public static string ModuleRoot
        {
            get { return Paths.ModuleRoot; }
        }

        public static string ModuleData(string fileName)
        {
            return Path.Combine(ModuleRoot, "ModuleData", fileName);
        }

        public static string ConfigFile
        {
            get { return ModuleData("affix_config.txt"); }
        }

        public static string DefsFile
        {
            get { return ModuleData("affix_defs.xml"); }
        }
    }
}
