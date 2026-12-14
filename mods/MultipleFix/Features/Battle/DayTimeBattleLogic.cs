using System;
using System.Reflection;
using CoopBridge;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace MultipleFix
{
    /// <summary>白天战场开关与进场补丁：挂 MissionState.OpenNew 前缀，避免只开夜天光再改 Scene.TimeOfDay 不亮。</summary>
    internal sealed class DayTimeBattleFeature : ModFeature
    {
        public override string Id
        {
            get { return "battle-daytime"; }
        }

        public override bool IsEnabled(Config config)
        {
            return Env.IsClient && config != null && config.BattleDayTime;
        }

        public override bool WaitsForLateAssembly
        {
            get { return true; }
        }

        public override bool TryEnable()
        {
            return DayTimeBattlePatch.TryInstall();
        }
    }

    internal static class DayTimeBattlePatch
    {
        private const string HarmonyId = "MultipleFix.DayTimeBattle";

        private static bool _installed;
        private static bool _failed;

        public static bool Installed
        {
            get { return _installed; }
        }

        public static bool TryInstall()
        {
            if (Env.IsServer)
            {
                return false;
            }
            if (_installed || _failed)
            {
                return _installed;
            }
            if (MultipleFixSubModule.Cfg == null || !MultipleFixSubModule.Cfg.BattleDayTime)
            {
                _failed = true;
                return false;
            }

            try
            {
                MethodInfo openNew = typeof(MissionState).GetMethod(
                    "OpenNew",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (openNew == null)
                {
                    Log.Warn("[daybattle] MissionState.OpenNew 未找到");
                    _failed = true;
                    return false;
                }

                HarmonyHandle harmony = HarmonyHost.Create(HarmonyId);
                if (harmony == null)
                {
                    return false;
                }

                MethodInfo prefix = typeof(DayTimeBattlePatch).GetMethod(
                    nameof(OpenNewPrefix), BindingFlags.Static | BindingFlags.NonPublic);
                if (prefix == null || !harmony.Patch(openNew, prefix, null, null))
                {
                    _failed = true;
                    Log.Error("[daybattle] MissionState.OpenNew 补丁装不上", null);
                    return false;
                }

                _installed = true;
                Log.Info("[daybattle] 进场正午补丁已安装（MissionState.OpenNew 前缀）");
                return true;
            }
            catch (Exception e)
            {
                _failed = true;
                Log.Error("[daybattle] 安装进场正午补丁失败: " + e.Message, e);
                return false;
            }
        }

        private static void OpenNewPrefix(string missionName, ref MissionInitializerRecord rec)
        {
            if (MultipleFixSubModule.Cfg == null || !MultipleFixSubModule.Cfg.BattleDayTime)
            {
                return;
            }
            if (!IsBattleMission(missionName, rec.SceneName))
            {
                return;
            }

            string beforeAtmo = rec.AtmosphereOnCampaign.AtmosphereName ?? "";
            float beforeTod = rec.AtmosphereOnCampaign.TimeInfo.TimeOfDay;
            ForceDaytime(ref rec);
            Log.Info("[daybattle] 进场大气已切为正午 12:00 (mission=" + (missionName ?? "<null>")
                + ", scene=" + (rec.SceneName ?? "<null>")
                + ", oldTod=" + beforeTod.ToString("0.##")
                + ", atmo=" + beforeAtmo + "->" + (rec.AtmosphereOnCampaign.AtmosphereName ?? "") + ")");
        }

        internal static bool IsBattleMission(string missionName, string sceneName)
        {
            if (ContainsAny(missionName, "conversation", "towncenter", "tavern", "arena", "tournament"))
            {
                return false;
            }
            if (!string.IsNullOrEmpty(sceneName)
                && sceneName.StartsWith("conversation_", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return ContainsAny(missionName, "battle", "siege", "hideout", "sallyout", "raid", "skirmish", "naval")
                || ContainsAny(sceneName, "battle", "siege", "hideout", "sallyout", "raid", "skirmish", "naval");
        }

        internal static void ForceDaytime(ref MissionInitializerRecord rec)
        {
            rec.AtmosphereOnCampaign.TimeInfo.TimeOfDay = 12f;
            rec.AtmosphereOnCampaign.TimeInfo.NightTimeFactor = 0f;
            rec.AtmosphereOnCampaign.AtmosphereName = ReplaceTodHour(rec.AtmosphereOnCampaign.AtmosphereName);
            rec.AtmosphereOnCampaign.InterpolatedAtmosphereName =
                ReplaceTodHour(rec.AtmosphereOnCampaign.InterpolatedAtmosphereName);
        }

        private static string ReplaceTodHour(string name)
        {
            if (string.IsNullOrEmpty(name) || !name.StartsWith("TOD_", StringComparison.OrdinalIgnoreCase))
            {
                return name;
            }
            int second = name.IndexOf('_', 4);
            if (second <= 4)
            {
                return name;
            }
            int third = name.IndexOf('_', second + 1);
            return third < 0 ? "TOD_12_00" : "TOD_12_00" + name.Substring(third);
        }

        private static bool ContainsAny(string text, params string[] tokens)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            for (int i = 0; i < tokens.Length; i++)
            {
                if (text.IndexOf(tokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }
    }

    /// <summary>野战/攻城把场景时间钉在正午：只改光照与火把显示，不动战役时间，也不改战斗结算。</summary>
    internal sealed class DayTimeBattleLogic : MissionLogic
    {
        private const float NoonHour = 12f;

        /// <summary>原版战斗里场景时间会随 AtmosphereInfo 或时钟推进，定期对一次比每帧写好。</summary>
        private const float ReassertSeconds = 1f;

        private const float Tolerance = 0.05f;

        private double _nextCheck;
        private bool _reported;

        public override void OnMissionTick(float dt)
        {
            Mission mission = Mission;
            if (mission == null || mission.MissionEnded || mission.MissionIsEnding)
            {
                return;
            }

            double seconds = MissionTime.Now.ToSeconds;
            if (seconds < _nextCheck)
            {
                return;
            }
            _nextCheck = seconds + ReassertSeconds;

            try
            {
                if (mission.Scene == null || Math.Abs(mission.Scene.TimeOfDay - NoonHour) <= Tolerance)
                {
                    return;
                }

                mission.Scene.TimeOfDay = NoonHour;
                if (!_reported)
                {
                    _reported = true;
                    Log.Info("[daybattle] 场景时间已钉到 12:00（只影响显示，不动战役时间与结算）");
                }
            }
            catch (Exception e)
            {
                if (!_reported)
                {
                    _reported = true;
                    Log.Error("[daybattle] 设置场景时间失败: " + e.Message);
                }
            }
        }
    }
}
