using System.IO;

namespace HOI
{
    internal static class HoiPaths
    {
        public static string SoundFile
        {
            get { return Path.Combine(CoopBridge.Paths.ModuleRoot, "ModuleSounds", "declare_war.wav"); }
        }

        public static string SoundSourceFile
        {
            get { return Path.Combine(CoopBridge.Paths.ModuleRoot, "ModuleSounds", "declare_war_source.wav"); }
        }
    }
}
