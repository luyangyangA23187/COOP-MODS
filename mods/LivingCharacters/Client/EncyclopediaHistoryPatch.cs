using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.LogEntries;
using TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia.Items;
using TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia.Pages;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;

namespace LivingCharacters
{
    /// <summary>只能注入显示用 History，不能写 GameActionLogs：后者是存档对象且会被 Coop 当战役状态同步。</summary>
    internal static class EncyclopediaHistoryPatch
    {
        private const string HarmonyId = "LivingCharacters.EncyclopediaHistory";

        private const int MaxRows = 8;

        private static bool _installed;
        private static bool _failed;

        public static string LastError = string.Empty;

        private static readonly List<EncyclopediaHistoryEventVM> Injected =
            new List<EncyclopediaHistoryEventVM>();

        private static EncyclopediaHeroPageVM _lastVm;
        private static string _lastHeroId = string.Empty;
        private static FieldInfo _logField;
        private static bool _logFieldResolved;

        public static bool Installed
        {
            get { return _installed; }
        }

        public static bool TryInstall()
        {
            if (Env.IsServer)
            {
                // 双端同一份 DLL（运行时按端分流）：专用服务器不加载 Gauntlet，客户端 UI 补丁一律不装，避免在服务器上白跑反射。
                return false;
            }
            if (_installed)
            {
                return true;
            }
            if (_failed)
            {
                return false;
            }
            if (!Config.Current.EncyclopediaEvents)
            {
                LastError = "配置 encyclopedia_events = false";
                _failed = true;
                return false;
            }

            try
            {
                MethodInfo target = typeof(EncyclopediaHeroPageVM).GetMethod("Refresh",
                    BindingFlags.Instance | BindingFlags.Public);
                if (target == null)
                {
                    LastError = "EncyclopediaHeroPageVM.Refresh 不存在";
                    _failed = true;
                    Log.Warn("[ui] " + LastError);
                    return false;
                }

                MethodInfo postfix = typeof(EncyclopediaHistoryPatch).GetMethod(
                    nameof(Postfix), BindingFlags.Static | BindingFlags.NonPublic);
                HarmonyHandle harmony = HarmonyHost.Create(HarmonyId);
                if (harmony == null || postfix == null)
                {
                    LastError = "harmony/postfix 未就绪";
                    return false; // 下次再试（0Harmony 可能还没加载完）
                }
                if (!harmony.Patch(target, null, postfix, null))
                {
                    LastError = "Refresh 后置挂载失败";
                    _failed = true;
                    Log.Warn("[ui] " + LastError);
                    return false;
                }

                _installed = true;
                LastError = string.Empty;
                Log.Info("[ui] 已挂 RecentlyEvents -> EncyclopediaHeroPageVM.Refresh（插进原版右侧事件列表）");
                return true;
            }
            catch (Exception e)
            {
                LastError = e.GetType().Name + ": " + e.Message;
                Log.Error("[ui] 事件注入安装失败", e);
                _failed = true;
                return false;
            }
        }

        /// <summary>原版 Refresh 会先 Clear 并重建 History，注入必须随每次刷新重跑。</summary>
        private static void Postfix(EncyclopediaHeroPageVM __instance)
        {
            try
            {
                Hero hero = __instance == null ? null : __instance.Obj as Hero;
                string heroId = hero == null ? string.Empty : (hero.StringId ?? string.Empty);
                Inject(__instance, heroId);
            }
            catch (Exception e)
            {
                Log.Error("[ui] 事件注入失败", e);
            }
        }

        public static void RefreshHero(string heroId)
        {
            if (!_installed || _lastVm == null || string.IsNullOrEmpty(heroId))
            {
                return;
            }
            if (!string.Equals(_lastHeroId, heroId, StringComparison.Ordinal))
            {
                return;
            }
            Inject(_lastVm, heroId);
        }

        private static void Inject(EncyclopediaHeroPageVM vm, string heroId)
        {
            if (vm == null)
            {
                return;
            }
            _lastVm = vm;
            _lastHeroId = heroId ?? string.Empty;

            MBBindingList<EncyclopediaHistoryEventVM> history = vm.History;
            if (history == null)
            {
                return;
            }

            RemoveOurs(history);
            if (string.IsNullOrEmpty(heroId))
            {
                return;
            }

            List<Entry> entries = Collect(heroId);
            if (entries.Count == 0)
            {
                return;
            }

            // 原版 History 按新→旧；从最旧开始 Insert 才能保持最终顺序。
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                try
                {
                    MemoryEncyclopediaLog log = new MemoryEncyclopediaLog(heroId, entries[i].Day, entries[i].Text);
                    EncyclopediaHistoryEventVM item = new EncyclopediaHistoryEventVM(log);
                    int index = FindInsertIndex(history, entries[i].Day);
                    history.Insert(index, item);
                    Injected.Add(item);
                }
                catch (Exception e)
                {
                    Log.Warn("[ui] 插入事件条目失败：" + e.GetType().Name + ": " + e.Message);
                }
            }
        }

        private static void RemoveOurs(MBBindingList<EncyclopediaHistoryEventVM> history)
        {
            if (Injected.Count == 0)
            {
                return;
            }
            for (int i = 0; i < Injected.Count; i++)
            {
                try
                {
                    history.Remove(Injected[i]);
                }
                catch
                {
                    // 列表已经被原版 Clear 掉了，忽略
                }
            }
            Injected.Clear();
        }

        private sealed class Entry
        {
            public TextObject Text;
            public double Day;
        }

        private static List<Entry> Collect(string heroId)
        {
            List<Entry> entries = new List<Entry>();

            try
            {
                IpcBridge.Request(heroId);
            }
            catch (Exception e)
            {
                Log.Warn("[ui] 事件请求失败：" + e.GetType().Name + ": " + e.Message);
            }

            string[] lines = null;
            if (!IpcBridge.TryGet(heroId, out lines) || lines == null || lines.Length == 0)
            {
                int total;
                lines = HeroEventsLines.BuildLines(heroId, MaxRows, out total);
            }

            if (lines == null)
            {
                return entries;
            }

            for (int i = 0; i < lines.Length && entries.Count < MaxRows; i++)
            {
                TextObject linked;
                double day;
                if (HeroEventText.TryBuildLinked(lines[i], out linked, out day))
                {
                    entries.Add(new Entry { Text = linked, Day = double.IsNaN(day) ? 0d : day });
                    continue;
                }

                string plain;
                if (!HeroEventText.TryParse(lines[i], out plain, out day) || string.IsNullOrEmpty(plain))
                {
                    continue; // 占位行 / 老格式：不进原版列表
                }
                entries.Add(new Entry { Text = new TextObject(plain), Day = double.IsNaN(day) ? 0d : day });
            }
            return entries;
        }

        private static int FindInsertIndex(MBBindingList<EncyclopediaHistoryEventVM> history, double day)
        {
            for (int i = 0; i < history.Count; i++)
            {
                double other = TimeOf(history[i]);
                if (other < day)
                {
                    return i;
                }
            }
            return history.Count;
        }

        private static double TimeOf(EncyclopediaHistoryEventVM item)
        {
            try
            {
                if (!_logFieldResolved)
                {
                    _logFieldResolved = true;
                    _logField = typeof(EncyclopediaHistoryEventVM).GetField("_log",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                }
                IEncyclopediaLog log = _logField == null ? null : _logField.GetValue(item) as IEncyclopediaLog;
                if (log == null)
                {
                    return double.MaxValue;
                }
                return log.GameTime.ToDays;
            }
            catch
            {
                return double.MaxValue;
            }
        }

        private sealed class MemoryEncyclopediaLog : IEncyclopediaLog
        {
            private readonly CampaignTime _time;
            private readonly TextObject _text;
            private readonly string _heroId;

            public MemoryEncyclopediaLog(string heroId, double day, TextObject text)
            {
                _heroId = heroId ?? string.Empty;
                _time = CampaignTime.Days((float)day);
                _text = text ?? new TextObject(string.Empty);
            }

            public CampaignTime GameTime
            {
                get { return _time; }
            }

            public bool IsVisibleInEncyclopediaPageOf(MBObjectBase obj)
            {
                Hero hero = obj as Hero;
                return hero != null && string.Equals(hero.StringId, _heroId, StringComparison.Ordinal);
            }

            public TextObject GetEncyclopediaText()
            {
                return _text;
            }
        }
    }
}
