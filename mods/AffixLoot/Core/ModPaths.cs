using System.IO;
using CoopBridge;

namespace AffixLoot
{
    /// <summary>
    /// 本模组的文件布局。模块根目录来自中间层（CoopBridge.Paths.ModuleRoot），
    /// 这里只补 ModuleData 下的三个固定文件，避免每个调用点自己拼路径。
    /// </summary>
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

        /// <summary>兜底配置文件（mod-config.json 的 affixLoot 段缺失时才用这份）。</summary>
        public static string ConfigFile
        {
            get { return ModuleData("affix_config.txt"); }
        }

        /// <summary>词缀定义源表（构建期被 gen-modifiers.ps1 展开成 affix_modifiers.xml）。</summary>
        public static string DefsFile
        {
            get { return ModuleData("affix_defs.xml"); }
        }
    }
}
