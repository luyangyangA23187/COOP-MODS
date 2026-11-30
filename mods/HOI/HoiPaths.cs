using System.IO;

namespace HOI
{
    /// <summary>
    /// 本模组自己的资源路径。模块根目录/日志目录/CoopData 都在 <see cref="CoopBridge.Paths"/>，
    /// 这里只留 HOI 专属的音效文件。
    /// </summary>
    internal static class HoiPaths
    {
        public static string SoundFile
        {
            get { return Path.Combine(CoopBridge.Paths.ModuleRoot, "ModuleSounds", "declare_war.wav"); }
        }

        /// <summary>未缩放的原声，启动时按配置音量生成 SoundFile。</summary>
        public static string SoundSourceFile
        {
            get { return Path.Combine(CoopBridge.Paths.ModuleRoot, "ModuleSounds", "declare_war_source.wav"); }
        }
    }
}
