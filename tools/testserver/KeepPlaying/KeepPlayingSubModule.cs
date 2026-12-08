using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.MountAndBlade;

namespace KeepPlaying
{
    /// <summary>仅本地测试服务器：Coop 在 0 玩家时锁 Pause；必须同时补丁 getter、写字段并解锁，否则 AI tick 不跑。</summary>
    public class KeepPlayingSubModule : MBSubModuleBase
    {
        private static string _logPath;
        private static int _lastLogTick;
        private static int _forcedCount;
        private static long _tickCount;
        private static FieldInfo _modeField;
        private static FieldInfo _coopModeField;
        private static bool _coopModeLogged;
        private static FieldInfo _dtField;
        private static PropertyInfo _trackerProperty;
        private static MethodInfo _trackerTick;
        private static long _advancedTicks;
        private static int _tickMapErrors;
        private static float Speed = ReadSpeed();
        private static bool _patchAttempted;
        private static object _harmony;

        private static float ReadSpeed()
        {
            try
            {
                string raw = Environment.GetEnvironmentVariable("KEEPPLAYING_SPEED");
                float value;
                if (!string.IsNullOrEmpty(raw) && float.TryParse(raw, out value) && value > 0f && value <= 64f)
                {
                    return value;
                }
            }
            catch
            {
                // ignore
            }
            return 4f;
        }

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();
            TryPatchGetter();
            RecruitProbe.TryInstall();
        }

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);

            Campaign campaign = Campaign.Current;
            if (campaign == null)
            {
                return;
            }

            _tickCount++;
            RecruitProbe.Tick(campaign);
            KingdomProbe.Tick(campaign);
            FoodProbe.Tick(campaign);

            if (_logPath == null)
            {
                _logPath = LogFile();
                Log("keep-playing started");
            }

            bool forced = false;
            try
            {
                if (_modeField == null)
                {
                    _modeField = typeof(Campaign).GetField("_timeControlMode", BindingFlags.Instance | BindingFlags.NonPublic);
                }

                if (_modeField != null)
                {
                    CampaignTimeControlMode current = (CampaignTimeControlMode)_modeField.GetValue(campaign);
                    if (current == CampaignTimeControlMode.Stop || current == CampaignTimeControlMode.FastForwardStop)
                    {
                        _modeField.SetValue(campaign, CampaignTimeControlMode.UnstoppablePlay);
                        forced = true;
                    }
                }

                // Coop 的 Campaign.TimeControlMode getter 返回 TimePatches.CurrentMode，0 玩家时恒为 Stop；
                // EncounterManager.HandleEncounters 以其 != 0 为闸门，必须同步强制该静态字段。
                ForceCoopTimeMode();

                if (campaign.TimeControlModeLock)
                {
                    campaign.SetTimeControlModeLock(false);
                    forced = true;
                }
            }
            catch (Exception e)
            {
                Log("force failed: " + e.GetType().Name + ": " + e.Message);
            }

            if (forced)
            {
                _forcedCount++;
                if (_forcedCount <= 5 || _forcedCount % 2000 == 0)
                {
                    Log("forced #" + _forcedCount + " mode=" + campaign.TimeControlMode + " dt=" + campaign.CampaignDt.ToString("0.00000"));
                }
            }

            if (unchecked(Environment.TickCount - _lastLogTick) > 15000)
            {
                _lastLogTick = Environment.TickCount;
                Log("heartbeat ticks=" + _tickCount
                    + " mode=" + campaign.TimeControlMode
                    + " lock=" + campaign.TimeControlModeLock
                    + " coop=" + CoopModeText()
                    + " dt=" + campaign.CampaignDt.ToString("0.00000")
                    + " time=" + CampaignTime.Now.ToString()
                    + " advanced=" + _advancedTicks);
            }
        }

        private static void ForceCoopTimeMode()
        {
            try
            {
                if (_coopModeField == null)
                {
                    Assembly gameInterface = null;
                    foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        if (a != null && string.Equals(a.GetName().Name, "GameInterface", StringComparison.OrdinalIgnoreCase))
                        {
                            gameInterface = a;
                            break;
                        }
                    }

                    Type timePatches = gameInterface == null
                        ? null
                        : gameInterface.GetType("GameInterface.Services.Heroes.Patches.TimePatches", false);
                    if (timePatches == null)
                    {
                        return;
                    }

                    _coopModeField = timePatches.GetField("CurrentMode", BindingFlags.Static | BindingFlags.NonPublic);
                    if (_coopModeField == null)
                    {
                        return;
                    }
                }

                CampaignTimeControlMode coopMode = (CampaignTimeControlMode)_coopModeField.GetValue(null);
                if (coopMode == CampaignTimeControlMode.Stop || coopMode == CampaignTimeControlMode.FastForwardStop)
                {
                    _coopModeField.SetValue(null, CampaignTimeControlMode.UnstoppablePlay);
                    if (!_coopModeLogged)
                    {
                        _coopModeLogged = true;
                        Log("forced Coop TimePatches.CurrentMode: "
                            + coopMode + " -> " + CampaignTimeControlMode.UnstoppablePlay
                            + " (encounter manager gate re-opened)");
                    }
                }
            }
            catch (Exception e)
            {
                Log("force coop time mode failed: " + e.GetType().Name + ": " + e.Message);
            }
        }

        private static string CoopModeText()
        {
            try
            {
                if (_coopModeField == null)
                {
                    return "?";
                }

                object value = _coopModeField.GetValue(null);
                return value == null ? "null" : value.ToString();
            }
            catch
            {
                return "!";
            }
        }

        private static void TryPatchGetter()
        {
            if (_patchAttempted)
            {
                return;
            }
            _patchAttempted = true;

            try
            {
                Assembly harmonyAsm = FindHarmony();
                if (harmonyAsm == null)
                {
                    Log("0Harmony not available; falling back to field writes only");
                    return;
                }

                Type harmonyType = harmonyAsm.GetType("HarmonyLib.Harmony", false);
                Type hmType = harmonyAsm.GetType("HarmonyLib.HarmonyMethod", false);
                if (harmonyType == null || hmType == null)
                {
                    Log("HarmonyLib types not found");
                    return;
                }

                _harmony = Activator.CreateInstance(harmonyType, new object[] { "KeepPlaying.TestOnly" });

                MethodInfo getter = typeof(Campaign).GetProperty("TimeControlMode").GetGetMethod();
                MethodInfo postfix = typeof(KeepPlayingSubModule).GetMethod(
                    "TimeControlPostfix", BindingFlags.Static | BindingFlags.NonPublic);
                if (getter == null || postfix == null)
                {
                    Log("getter/postfix not found");
                    return;
                }

                object hmPostfix = Activator.CreateInstance(hmType, new object[] { postfix });
                MethodInfo patch = harmonyType.GetMethod("Patch", new[]
                {
                    typeof(MethodBase), hmType, hmType, hmType, hmType
                });
                patch.Invoke(_harmony, new object[] { getter, null, hmPostfix, null, null });
                Log("patched Campaign.get_TimeControlMode (force play when stopped)");

                MethodInfo tickMapTime = typeof(Campaign).GetMethod("TickMapTime", BindingFlags.Instance | BindingFlags.NonPublic);
                MethodInfo prefix = typeof(KeepPlayingSubModule).GetMethod("TickMapTimePrefix", BindingFlags.Static | BindingFlags.NonPublic);
                if (tickMapTime != null && prefix != null)
                {
                    object hmPrefix = Activator.CreateInstance(hmType, new object[] { prefix });
                    patch.Invoke(_harmony, new object[] { tickMapTime, hmPrefix, null, null, null });
                    Log("patched Campaign.TickMapTime (self-driven time, speed=" + Speed + "x)");
                }
                else
                {
                    Log("TickMapTime patch skipped (method=" + (tickMapTime != null) + ", prefix=" + (prefix != null) + ")");
                }

                try
                {
                    MethodInfo applyForParty = typeof(EnterSettlementAction).GetMethod(
                        "ApplyForParty", BindingFlags.Public | BindingFlags.Static, null,
                        new[] { typeof(MobileParty), typeof(Settlement) }, null);
                    MethodInfo attemptPrefix = typeof(KeepPlayingSubModule).GetMethod(
                        "EntryAttemptPrefix", BindingFlags.Static | BindingFlags.NonPublic);
                    if (applyForParty != null && attemptPrefix != null)
                    {
                        object hmAttempt = Activator.CreateInstance(hmType, new object[] { attemptPrefix });
                        patch.Invoke(_harmony, new object[] { applyForParty, hmAttempt, null, null, null });
                        Log("patched EnterSettlementAction.ApplyForParty (entry attempt counter)");
                    }

                    MethodInfo setter = typeof(MobileParty)
                        .GetProperty("CurrentSettlement", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                        .GetSetMethod(true);
                    MethodInfo entryPostfix = typeof(KeepPlayingSubModule).GetMethod(
                        "CurrentSettlementPostfix", BindingFlags.Static | BindingFlags.NonPublic);
                    if (setter != null && entryPostfix != null)
                    {
                        object hmEntry = Activator.CreateInstance(hmType, new object[] { entryPostfix });
                        patch.Invoke(_harmony, new object[] { setter, null, hmEntry, null, null });
                        Log("patched MobileParty.set_CurrentSettlement (entry counter)");
                    }
                }
                catch (Exception e)
                {
                    Log("entry counter patch failed: " + e.GetType().Name + ": " + e.Message);
                }
            }
            catch (Exception e)
            {
                Log("patch failed: " + e.GetType().Name + ": " + e.Message);
            }
        }

        private static void EntryAttemptPrefix()
        {
            FoodProbe.NoteAttempt();
        }

        private static void CurrentSettlementPostfix(MobileParty __instance, Settlement value)
        {
            if (value != null)
            {
                FoodProbe.NoteEntry(__instance);
            }
        }

        /// <summary>原版 TickMapTime 在 Coop Pause 下 dt=0；测试服务器须自行推进 MapTimeTracker。</summary>
        private static bool TickMapTimePrefix(Campaign __instance, float realDt)
        {
            try
            {
                if (_dtField == null)
                {
                    _dtField = typeof(Campaign).GetField("_dt", BindingFlags.Instance | BindingFlags.NonPublic);
                }
                if (_trackerProperty == null)
                {
                    _trackerProperty = typeof(Campaign).GetProperty("MapTimeTracker", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                }
                if (_trackerTick == null && _trackerProperty != null)
                {
                    Type trackerType = _trackerProperty.PropertyType;
                    _trackerTick = trackerType.GetMethod("Tick", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                }

                if (_dtField == null || _trackerProperty == null || _trackerTick == null)
                {
                    return true; // 形状对不上就退回原版
                }

                float dt = 0.25f * realDt * Speed;
                _dtField.SetValue(__instance, dt);
                object tracker = _trackerProperty.GetValue(__instance);
                if (tracker != null)
                {
                    _trackerTick.Invoke(tracker, new object[] { 4320f * dt });
                }
                _advancedTicks++;
                return false;
            }
            catch (Exception e)
            {
                if (_tickMapErrors++ < 3)
                {
                    Log("TickMapTime prefix failed: " + e.GetType().Name + ": " + e.Message);
                }
                return true;
            }
        }
        private static void TimeControlPostfix(ref CampaignTimeControlMode __result)
        {
            if (__result == CampaignTimeControlMode.Stop || __result == CampaignTimeControlMode.FastForwardStop)
            {
                __result = CampaignTimeControlMode.UnstoppablePlay;
            }
        }

        private static Assembly FindHarmony()
        {
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (a != null && string.Equals(a.GetName().Name, "0Harmony", StringComparison.OrdinalIgnoreCase))
                {
                    return a;
                }
            }

            List<string> dirs = new List<string>();
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                dirs.Add(Path.Combine(baseDir, "..", "..", "Modules", "Coop", "bin", "Win64_Shipping_Server"));
                dirs.Add(Path.Combine(baseDir, "..", "..", "Modules", "Coop", "bin", "Win64_Shipping_Client"));
                dirs.Add(baseDir);
            }
            catch
            {
                // ignore
            }

            foreach (string dir in dirs)
            {
                try
                {
                    string candidate = Path.GetFullPath(Path.Combine(dir, "0Harmony.dll"));
                    if (File.Exists(candidate))
                    {
                        return Assembly.LoadFrom(candidate);
                    }
                }
                catch
                {
                    // ignore
                }
            }

            return null;
        }

        private static string ModuleRoot()
        {
            try
            {
                string dir = Path.GetDirectoryName(typeof(KeepPlayingSubModule).Assembly.Location);
                DirectoryInfo bin = string.IsNullOrEmpty(dir) ? null : Directory.GetParent(dir);
                DirectoryInfo module = bin == null ? null : bin.Parent;
                return module == null ? dir : module.FullName;
            }
            catch
            {
                return ".";
            }
        }

        private static string LogFile()
        {
            try
            {
                string dir = Environment.GetEnvironmentVariable("KEEPPLAYING_LOG_DIR");
                if (!string.IsNullOrEmpty(dir))
                {
                    return Path.Combine(dir, "keep_playing.log");
                }
            }
            catch
            {
                // ignore
            }
            return Path.Combine(ModuleRoot(), "keep_playing.log");
        }

        private static void Log(string line)
        {
            try
            {
                File.AppendAllText(
                    _logPath ?? LogFile(),
                    DateTime.Now.ToString("HH:mm:ss.fff") + " " + line + Environment.NewLine,
                    new UTF8Encoding(false));
            }
            catch
            {
                // ignore
            }
        }
    }
}
