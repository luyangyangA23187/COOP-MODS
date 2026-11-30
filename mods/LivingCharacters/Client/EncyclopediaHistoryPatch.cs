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
    /// <summary>
    /// 把「近期事件」塞进**原版右侧的「事件记录」列表**，不再自建折叠框。
    ///
    /// 原版那块的结构（`Modules\SandBox\GUI\Prefabs\Encyclopedia\EncyclopediaSubPages\EncyclopediaHeroPage.xml`）：
    /// <code>
    /// &lt;ListPanel&gt;                                        &lt;!-- Event Log --&gt;
    ///   &lt;RichTextWidget Text="@LastSeenText" .../&gt;         &lt;!-- 上次出现在… --&gt;
    ///   &lt;Widget Sprite="Encyclopedia\list_filters_divider"/&gt;  &lt;!-- 横线 --&gt;
    ///   &lt;ListPanel DataSource="{History}"&gt;                 &lt;!-- 带日期的事件条目 --&gt;
    ///     &lt;ItemTemplate&gt;&lt;EncyclopediaSubPageHistoryElement/&gt;&lt;/ItemTemplate&gt;
    ///   &lt;/ListPanel&gt;
    /// </code>
    /// `History` 是 `EncyclopediaHeroPageVM.History`（`MBBindingList&lt;EncyclopediaHistoryEventVM&gt;`），
    /// 每个条目只是一个 <see cref="IEncyclopediaLog"/> 的包装：文本 + `GameTime.ToString()`。
    ///
    /// **所以不用碰 prefab、不用碰控件**：后置 `EncyclopediaHeroPageVM.Refresh()`（它开头就 `History.Clear()`、
    /// 结尾按原版日志填好），我们把自己的 <see cref="IEncyclopediaLog"/> 插进这个列表即可——
    /// 原版 ItemTemplate 会负责排版、日期、分隔线，样式自动一致。
    ///
    /// 为什么不往 `Campaign.Current.LogEntryHistory.GameActionLogs` 里塞真日志：
    /// 那是**存档对象**（要 `SaveableTypeDefiner`），还会被 Coop 当成战役状态看待；而我们这份数据
    /// 是「服务端事件流 + 客户端本地记忆」，属于纯显示层，不该进存档。所以只在 ViewModel 里插。
    /// </summary>
    internal static class EncyclopediaHistoryPatch
    {
        private const string HarmonyId = "LivingCharacters.EncyclopediaHistory";

        /// <summary>最多插几条（原版那块本身不高，太多会顶掉下面的「好友」）。</summary>
        private const int MaxRows = 8;

        private static bool _installed;
        private static bool _failed;

        public static string LastError = string.Empty;

        /// <summary>已经插进去的 VM（重新注入前要先摘掉，避免越删越多）。</summary>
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
                // 双端同一份 DLL（运行时按端分流）：专用服务器不加载 Gauntlet，
                // 客户端 UI 补丁一律不装，避免在服务器上白跑反射。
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

        /// <summary>原版每次刷新都会重建 `History`，我们跟着重插一次。</summary>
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

        /// <summary>服务端事件到了以后重插（数据变了，文本/条数都可能变）。</summary>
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

        /// <summary>事件数据换了一批，让图表重新绑一次（列表项是新建的 VM，Gauntlet 会跟着重排）。</summary>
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

            // 从最旧的开始插，这样每次 Insert 的位置都是最终位置（原版列表是"新→旧"）。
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

        /// <summary>一条待插入的事件：带链接的富文本（拿不到人就退回纯文本）+ 游戏内绝对天数。</summary>
        private sealed class Entry
        {
            public TextObject Text;
            public double Day;
        }

        /// <summary>
        /// 取这个英雄的事件（优先服务端，拿不到就本地记忆），按时间倒序，最多 <see cref="MaxRows"/> 条。
        /// 每条优先拼成**带百科链接**的富文本（原版条目就是可点的），拼不出来才退回纯文本。
        /// </summary>
        private static List<Entry> Collect(string heroId)
        {
            List<Entry> entries = new List<Entry>();

            string[] lines = null;
            if (!IpcBridge.TryGet(heroId, out lines) || lines == null || lines.Length == 0)
            {
                // 没有缓存就顺手要一次（内部有 10 秒节流），先用本地记忆垫着。
                try
                {
                    IpcBridge.Request(heroId);
                }
                catch (Exception e)
                {
                    Log.Warn("[ui] 事件请求失败：" + e.GetType().Name + ": " + e.Message);
                }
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

        /// <summary>按时间找位置：原版列表是「新 → 旧」，插到第一个比我们旧的条目之前。</summary>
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

        /// <summary>读原版条目背后的 `IEncyclopediaLog.GameTime`（字段名变了就退化成"插到最前面"）。</summary>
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

        /// <summary>只实现原版那个三成员接口，不碰存档、不进日志表。</summary>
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
