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
    /// <summary>
    /// 测试专用：让专用服务器在「没有玩家连接」时也继续推进战役时间。
    ///
    /// 背景：Coop 在 0 玩家连接时会把战役锁在 Pause（策略名 PlayersConnectedPolicy），
    /// AI 的每小时 tick 完全不跑，服务器冒烟测试就没法观察 AI 行为。
    ///
    /// 做法（全部是原版 API / 原版类型，不碰 Coop 程序集）：
    ///   · 用 Harmony 给 Campaign.get_TimeControlMode 挂 postfix，
    ///     把 Stop / FastForwardStop 改写成 UnstoppablePlay；
    ///   · 同时每帧把私有字段 _timeControlMode 写成 UnstoppablePlay、解除 TimeControlModeLock，
    ///     防止别处再读字段而不是读属性。
    ///
    /// 只用于本地测试服务器，不要放进正式安装。
    /// </summary>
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

                // Coop 把 Campaign.TimeControlMode 的 getter 整个改写成自己的 TimePatches.CurrentMode，
                // 服务器 0 玩家时它一直是 Stop(=0)；而 EncounterManager.HandleEncounters 正是用
                // TimeControlMode != 0 当闸门 → 不强制它，AI 永远“遇到”不了定居点（进不了城、买不了粮、
                // 打不了攻城），只会停在城门口。这里只改测试用的静态字段，不碰 Coop 程序集。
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

        /// <summary>给原版 Campaign.TimeControlMode 的 getter 挂 postfix，强制返回 Play。</summary>
        /// <summary>
        /// 把 Coop 自己那份 TimePatches.CurrentMode（private static）从 Stop 改成 UnstoppablePlay。
        /// 只用于测试服务器：0 玩家时 Coop 不会把它设成 Play，导致 EncounterManager 整段不跑。
        /// </summary>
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

                // 统计「AI 到底进不进城」：ApplyForParty 调用次数 vs 真正把 CurrentSettlement 置非空的次数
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

        /// <summary>进城尝试计数（Harmony prefix，不拦原逻辑）。</summary>
        private static void EntryAttemptPrefix()
        {
            FoodProbe.NoteAttempt();
        }

        /// <summary>CurrentSettlement 置非空时计数（真正进入了定居点）。</summary>
        private static void CurrentSettlementPostfix(MobileParty __instance, Settlement value)
        {
            if (value != null)
            {
                FoodProbe.NoteEntry(__instance);
            }
        }

        /// <summary>
        /// 跳过原版 TickMapTime（它按 TimeControlMode 算 dt，被 Coop 判成 Pause 时 dt=0），
        /// 自己按 1x 速度推进：dt = 0.25 * realDt * 倍速，并推进 MapTimeTracker。
        /// </summary>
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
