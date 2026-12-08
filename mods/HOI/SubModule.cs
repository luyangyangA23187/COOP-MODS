using System;
using System.IO;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace HOI
{
    public class HOISubModule : MBSubModuleBase
    {
        internal static HoiConfig Cfg = new HoiConfig();

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();

            try
            {
                Log.Init("HOI", CoopBridge.Paths.LogFile("hoi.log", "HOI"), false);
                Cfg = HoiConfig.Load();

                bool dedicated = CoopBridge.Env.IsServer;

                string soundFile = HoiPaths.SoundFile;
                string sourceFile = HoiPaths.SoundSourceFile;
                bool soundExists = SafeExists(soundFile);
                bool sourceExists = SafeExists(sourceFile);

                Log.Info("HOI " + VersionString() + " loaded from " + CoopBridge.Paths.ModuleRoot
                    + " | dedicatedServer=" + dedicated
                    + " | " + Cfg.Describe()
                    + " | sound=" + (soundExists ? "ok" : "MISSING")
                    + " | source=" + (sourceExists ? "ok" : "MISSING"));

                if (!sourceExists)
                {
                    Log.Error("找不到 ModuleSounds\\declare_war_source.wav，无法应用音量；将直接使用现有的 declare_war.wav");
                }
                else if (!soundExists)
                {
                    Log.Error("找不到 ModuleSounds\\declare_war.wav，宣战音效不会响；请检查模块是否完整解压（不要多套一层目录）");
                }

                // 仅客户端生成播放 wav；HOI_SKIP_SCALE=1 供自检避免改 stage 资源。
                if (!dedicated && Cfg.WarSoundEnabled && Cfg.WarSoundVolume > 0
                    && sourceExists && !SkipScalingForTest())
                {
                    string error;
                    bool ok = WavVolume.Apply(sourceFile, soundFile, Cfg.Volume01, out error);
                    if (ok)
                    {
                        Log.Info("宣战音效音量已应用: " + Cfg.WarSoundVolume + "%（"
                            + Path.GetFileName(sourceFile) + " -> " + Path.GetFileName(soundFile) + "）");
                    }
                    else
                    {
                        Log.Error("调节宣战音效音量失败，沿用现有 wav: " + error);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("OnSubModuleLoad 失败: " + e);
            }
        }

        private static bool SafeExists(string path)
        {
            try
            {
                return !string.IsNullOrEmpty(path) && File.Exists(path);
            }
            catch
            {
                return false;
            }
        }

        private static bool SkipScalingForTest()
        {
            try
            {
                return Environment.GetEnvironmentVariable("HOI_SKIP_SCALE") == "1";
            }
            catch
            {
                return false;
            }
        }

        public override void OnGameInitializationFinished(Game game)
        {
            base.OnGameInitializationFinished(game);

            try
            {
                if (Campaign.Current == null)
                {
                    Log.Warn("OnGameInitializationFinished: Campaign.Current 为 null，跳过宣战监听");
                    return;
                }

                WarWatcher.Start();
            }
            catch (Exception e)
            {
                Log.Error("启动宣战监听失败: " + e);
            }
        }

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);

            try
            {
                WarWatcher.Tick();
            }
            catch (Exception e)
            {
                Log.Error("OnApplicationTick 失败: " + e);
            }
        }

        public override void OnGameEnd(Game game)
        {
            base.OnGameEnd(game);

            try
            {
                WarWatcher.Stop();
            }
            catch
            {
                // ignore
            }
        }

        protected override void OnSubModuleUnloaded()
        {
            base.OnSubModuleUnloaded();

            try
            {
                WarWatcher.Stop();
            }
            catch
            {
                // ignore
            }
        }

        private static string VersionString()
        {
            try
            {
                return typeof(HOISubModule).Assembly.GetName().Version.ToString();
            }
            catch
            {
                return "?";
            }
        }
    }
}
