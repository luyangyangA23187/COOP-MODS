// 公共 UI 扩展层的门面：安装钩子、登记分区、调度注入/刷新/探针。
//
// 职责边界（这是"游戏更新时改哪里"的答案）：
//   本文件     —— 钩在哪个方法上、页面 VM 怎么认、什么时候重建
//   SectionRenderer —— 控件怎么造、怎么插、怎么量（唯一碰 Gauntlet 控件的地方）
//   Api.cs / UiTheme —— 业务契约 + 所有游戏侧名字（笔刷、控件类型、尺寸）
//   业务模组   —— 只有"标题 + 行内容"的 Build 回调
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.GauntletUI.Data;
using TaleWorlds.Library;

namespace CoopUiExtender
{
    /// <summary>
    /// 往原版 Gauntlet 页面里附加「原版样式的可折叠分区」。
    ///
    /// 用法：
    /// <code>
    /// if (CoopUiExtender.Install(new ExtenderOptions {
    ///         HarmonyId = "MyMod.Ui",
    ///         Info = Log.Info, Warn = Log.Warn, Error = Log.Error }))
    /// {
    ///     CoopUiExtender.Add(new SectionSpec { Id = "traits", Title = "人格倾向", Build = ... });
    /// }
    /// // 每帧
    /// CoopUiExtender.Tick();
    /// </code>
    /// </summary>
    public static class CoopUiExtender
    {
        private const string HookName = "LoadMovieAux";

        private static readonly List<SectionSpec> Specs = new List<SectionSpec>();
        private static readonly List<LiveSection> Live = new List<LiveSection>();
        private static readonly List<Probe> Probes = new List<Probe>();
        private static readonly Dictionary<Type, PropertyInfo> ObjProperties = new Dictionary<Type, PropertyInfo>();

        /// <summary>挂上的那个 Harmony 实例（<see cref="Shutdown"/> 要拿它摘补丁）。</summary>
        private static object _harmony;

        /// <summary>两次宽度重画之间的最短间隔（毫秒）。</summary>
        private const int ReflowIntervalMs = 500;

        /// <summary>宽度变化小于这个值（未缩放单位）就不重画，避免来回抖。</summary>
        private const float ReflowThreshold = 8f;

        public static bool Installed { get; private set; }
        public static bool Failed { get; private set; }
        public static string LastError = string.Empty;
        public static ExtenderOptions Options { get; private set; }

        /// <summary>成功注入过的次数（诊断用）。</summary>
        public static int InjectedCount { get; private set; }

        /// <summary>最近一次读分区文件的修改时间（热更新的去抖点）。</summary>
        private static DateTime _sectionsStamp;

        /// <summary>最近一次读分区文件时的长度（有的编辑器保存不改时间粒度，用长度兜底）。</summary>
        private static long _sectionsLength = -1;

        /// <summary>下一次检查分区文件的最早时刻（Environment.TickCount）。</summary>
        private static int _nextWatchTick;

        /// <summary>分区文件最近一次成功加载的分区数（诊断用）。</summary>
        public static int FileSectionCount { get; private set; }

        /// <summary>分区文件最近一次加载失败的原因（成功时为空）。</summary>
        public static string FileLastError = string.Empty;

        /// <summary>当前挂着分区的页面数。</summary>
        public static int LiveCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Live.Count; i++)
                {
                    if (Live[i] != null && Live[i].Attached)
                    {
                        n++;
                    }
                }
                return n;
            }
        }

        // ---- 对外 API ----

        /// <summary>装钩子。装不上返回 false，业务据此退回纯文本方案。幂等。</summary>
        public static bool Install(ExtenderOptions options)
        {
            if (Installed)
            {
                return true;
            }
            if (Failed)
            {
                return false;
            }

            Options = options ?? new ExtenderOptions();
            if (!Options.Enabled)
            {
                Fail("配置关掉了 UI 扩展");
                return false;
            }

            try
            {
                MethodInfo hook = typeof(GauntletLayer).GetMethod(
                    HookName, BindingFlags.Instance | BindingFlags.NonPublic);
                if (!IsExpectedHook(hook))
                {
                    Fail("GauntletLayer." + HookName + " 形状对不上：" + Describe(hook));
                    return false;
                }

                if (!SectionRenderer.ValidateTheme())
                {
                    // 时序问题（原版控件所在程序集还没加载）——不设 Failed，下一帧再试。
                    WarnChanged(SectionRenderer.LastError);
                    return false;
                }

                _harmony = HarmonyHook.Create(Options.HarmonyId);
                if (_harmony == null)
                {
                    WarnChanged("0Harmony 还没加载（" + HarmonyHook.LastError + "）");
                    return false;
                }

                MethodInfo postfix = typeof(CoopUiExtender).GetMethod(
                    nameof(LoadMoviePostfix), BindingFlags.Static | BindingFlags.NonPublic);
                if (postfix == null || !HarmonyHook.Patch(_harmony, hook, postfix))
                {
                    Fail("钩子打不上：" + HarmonyHook.LastError);
                    return false;
                }

                Installed = true;
                LastError = string.Empty;
                Info("[ui] CoopUiExtender 已安装（钩子=GauntletLayer." + HookName + "）");

                // 分区文件先读一遍：里面的分区和 C# 注册的一样参与注入。
                if (!string.IsNullOrEmpty(Options.SectionsFile))
                {
                    LoadSectionsFile(true);
                }
                return true;
            }
            catch (Exception e)
            {
                Fail(e.GetType().Name + ": " + e.Message);
                return false;
            }
        }

        /// <summary>登记一个分区。安装前后都可以调。返回传进来的 spec 方便链式。</summary>
        public static SectionSpec Add(SectionSpec spec)
        {
            if (spec == null || string.IsNullOrEmpty(spec.Id) || string.IsNullOrEmpty(spec.Title)
                || spec.Build == null)
            {
                Warn("[ui] 分区声明不完整（需要 Id/Title/Build），已忽略");
                return spec;
            }
            for (int i = 0; i < Specs.Count; i++)
            {
                if (string.Equals(Specs[i].Id, spec.Id, StringComparison.Ordinal))
                {
                    Warn("[ui] 分区 id 重复，已忽略：" + spec.Id);
                    return spec;
                }
            }
            Specs.Add(spec);
            Specs.Sort((a, b) => a.Order.CompareTo(b.Order));
            Info("[ui] 登记分区 " + spec.Id + "（" + spec.Title + "，order=" + spec.Order
                + "，page=" + ShortType(spec.PageTypeName) + "）");
            return spec;
        }

        // ---- 界面热更新（ui_sections.json） ----

        /// <summary>
        /// 立即重读 <see cref="ExtenderOptions.SectionsFile"/>，把已经挂在页面上的同 id 分区按新内容重画。
        /// 返回重画的分区数；没配文件 / 文件解析失败返回 0（失败会保留上一份并用 Warn 说明原因）。
        ///
        /// 注意：JSON 里**新增**的 id 要等对应页面下次打开才注入 —— 已经渲染好的控件树里没法凭空插
        /// 一个分区而不打乱原版布局。改文案/顺序/显隐/行内容立即生效，加新分区需要重开页面。
        /// </summary>
        public static int Reload()
        {
            return LoadSectionsFile(false);
        }

        private static int LoadSectionsFile(bool initial)
        {
            string path = Options == null ? null : Options.SectionsFile;
            if (string.IsNullOrEmpty(path))
            {
                return 0;
            }

            UiSectionFile file = UiSections.ParseFile(path, Options);
            RememberStamp(path);
            if (!file.Ok)
            {
                FileLastError = file.Error;
                Warn("[ui] 分区文件解析失败（保留上一份）：" + file.Error);
                return 0;
            }

            for (int i = 0; i < file.Warnings.Count; i++)
            {
                Warn("[ui] 分区文件：" + file.Warnings[i]);
            }

            FileLastError = string.Empty;
            FileSectionCount = file.Count;

            // 1) 更新 / 新增：同 id 的原地改（live 分区持有同一个 SectionSpec 对象，改完 Fill 就生效）。
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < file.Sections.Count; i++)
            {
                SectionSpec fresh = file.Sections[i];
                fresh.SourceFile = path;
                seen.Add(fresh.Id);

                SectionSpec existing = FindFileSpec(path, fresh.Id);
                if (existing == null)
                {
                    Specs.Add(fresh);
                    if (!initial)
                    {
                        Info("[ui] 分区文件新增 " + fresh.Id + "（" + fresh.Title + "），下次打开该页面时注入");
                    }
                    continue;
                }

                existing.Title = fresh.Title;
                existing.Order = fresh.Order;
                existing.PageTypeName = fresh.PageTypeName;
                existing.Anchor = fresh.Anchor;
                existing.Enabled = fresh.Enabled;
                existing.Build = fresh.Build;
            }

            // 2) 删掉文件里已经没有的分区（只动"来自这个文件"的，C# 注册的不碰）。
            for (int i = Specs.Count - 1; i >= 0; i--)
            {
                SectionSpec spec = Specs[i];
                if (spec == null || spec.SourceFile != path || seen.Contains(spec.Id))
                {
                    continue;
                }
                DetachSpec(spec.Id);
                Specs.RemoveAt(i);
                if (!initial)
                {
                    Info("[ui] 分区文件移除了 " + spec.Id);
                }
            }

            Specs.Sort((a, b) => a.Order.CompareTo(b.Order));

            Info(initial
                ? "[ui] 分区文件已加载：" + path + "（" + file.Count + " 个分区）"
                : "[ui] 分区文件已重新加载：" + path + "（" + file.Count + " 个分区）");

            // 3) 已打开、且来自这个文件的分区按新内容重画。
            int refilled = 0;
            for (int i = 0; i < Live.Count; i++)
            {
                LiveSection live = Live[i];
                if (live == null || live.Spec == null || live.Spec.SourceFile != path
                    || !live.Attached || live.Divider == null || live.Divider.ParentWidget == null)
                {
                    continue;
                }
                Fill(live);
                refilled++;
            }
            if (refilled > 0)
            {
                Info("[ui] 已按新布局重画 " + refilled + " 个分区");
            }
            return refilled;
        }

        /// <summary>把某个分区从所有已打开的页面上摘掉（文件里删掉一个 id 时用）。</summary>
        private static void DetachSpec(string specId)
        {
            for (int i = Live.Count - 1; i >= 0; i--)
            {
                LiveSection live = Live[i];
                if (live == null || live.Spec == null
                    || !string.Equals(live.Spec.Id, specId, StringComparison.Ordinal))
                {
                    continue;
                }
                if (live.Divider != null)
                {
                    live.Divider.ParentWidget = null;
                }
                DropLive(i);
            }
        }

        private static SectionSpec FindFileSpec(string path, string id)
        {
            for (int i = 0; i < Specs.Count; i++)
            {
                SectionSpec spec = Specs[i];
                if (spec != null && spec.SourceFile == path
                    && string.Equals(spec.Id, id, StringComparison.Ordinal))
                {
                    return spec;
                }
            }
            return null;
        }

        /// <summary>记下文件当前的版本，避免刚读完又被 Watch 判成"变了"。</summary>
        private static void RememberStamp(string path)
        {
            try
            {
                FileInfo info = new FileInfo(path);
                if (!info.Exists)
                {
                    _sectionsStamp = DateTime.MinValue;
                    _sectionsLength = -1;
                    return;
                }
                _sectionsStamp = info.LastWriteTimeUtc;
                _sectionsLength = info.Length;
            }
            catch
            {
                _sectionsStamp = DateTime.MinValue;
                _sectionsLength = -1;
            }
        }

        /// <summary>每 <see cref="ExtenderOptions.WatchIntervalMs"/> 看一次文件是否被改过。</summary>
        private static void WatchSectionsFile(int now)
        {
            if (Options == null || string.IsNullOrEmpty(Options.SectionsFile))
            {
                return;
            }
            if (unchecked(now - _nextWatchTick) < 0)
            {
                return;
            }
            _nextWatchTick = unchecked(now + Math.Max(100, Options.WatchIntervalMs));

            DateTime stamp;
            long length;
            try
            {
                FileInfo info = new FileInfo(Options.SectionsFile);
                if (!info.Exists)
                {
                    return;
                }
                stamp = info.LastWriteTimeUtc;
                length = info.Length;
            }
            catch
            {
                return;
            }

            if (stamp == _sectionsStamp && length == _sectionsLength)
            {
                return;
            }
            _sectionsStamp = stamp;
            _sectionsLength = length;
            LoadSectionsFile(false);
        }

        /// <summary>
        /// 重画已挂载的分区。业务数据后到时调它（必须在游戏线程）。
        /// specId 传 null 表示所有分区；filter 按页面对象筛选（如只刷某个 hero）。
        /// 返回真正重画的页数。
        /// </summary>
        public static int Rebuild(string specId, Func<object, bool> filter)
        {
            int n = 0;
            for (int i = Live.Count - 1; i >= 0; i--)
            {
                LiveSection live = Live[i];
                if (live == null || live.Divider == null || live.Divider.ParentWidget == null)
                {
                    DropLive(i);
                    continue;
                }
                if (!string.IsNullOrEmpty(specId)
                    && !string.Equals(live.Spec.Id, specId, StringComparison.Ordinal))
                {
                    continue;
                }
                if (filter != null)
                {
                    bool match;
                    try
                    {
                        match = filter(live.PageObject);
                    }
                    catch
                    {
                        match = false;
                    }
                    if (!match)
                    {
                        continue;
                    }
                }
                Fill(live);
                n++;
            }
            return n;
        }

        /// <summary>
        /// 每帧调用：清扫已脱离的分区、按新宽度重画、跑布局探针。成本是几次引用比较。
        /// </summary>
        public static void Tick()
        {
            SweepDetached();

            int now = Environment.TickCount;
            for (int i = Live.Count - 1; i >= 0; i--)
            {
                MaybeReflow(Live[i], now);
            }

            for (int i = Probes.Count - 1; i >= 0; i--)
            {
                Probe probe = Probes[i];
                if (unchecked(now - probe.AtTick) < 0)
                {
                    continue;
                }
                Probes.RemoveAt(i);
                try
                {
                    RunProbe(probe, now);
                }
                catch (Exception e)
                {
                    Warn("[ui] 分区探针异常：" + e.GetType().Name + ": " + e.Message);
                }
            }
        }

        // ---- 生命周期 ----

        /// <summary>
        /// 把已经脱离控件树的分区从 Live 里摘掉。
        ///
        /// LiveSection 是强引用（Widget → 页面 ViewModel → PageInfo → 业务对象），而页面关掉后
        /// 原版只是把整棵树丢掉、不会来通知我们：以前只在 Rebuild 里顺手清一次，Tick 只跑探针，
        /// 于是「开百科 → 关掉」这个循环每来一次就挂住一整棵控件树（长会话持续泄漏）。
        /// 判据只有一个：Divider 的 ParentWidget 为 null（被原版重建或整页丢弃）。
        /// </summary>
        private static void SweepDetached()
        {
            for (int i = Live.Count - 1; i >= 0; i--)
            {
                LiveSection live = Live[i];
                if (live == null || live.Divider == null || live.Divider.ParentWidget == null)
                {
                    DropLive(i);
                }
            }
        }

        /// <summary>摘掉第 index 个分区，并切断它身上所有引用（探针里可能还拿着它）。</summary>
        private static void DropLive(int index)
        {
            LiveSection live = Live[index];
            Live.RemoveAt(index);
            if (live == null)
            {
                return;
            }
            // 探针是「稍后再量一次」，页面没了就没意义了，顺手清掉，别让它把分区钉在内存里。
            Probes.RemoveAll(p => p != null && ReferenceEquals(p.Section, live));
            Release(live);
        }

        /// <summary>切断分区对控件树 / 页面 / 业务对象的引用。</summary>
        private static void Release(LiveSection live)
        {
            live.Page = null;
            live.PageObject = null;
            live.PageInfo = null;
            live.Context = null;
            live.Layout = null;
            live.Divider = null;
            live.List = null;
            live.Attached = false;
            live.Rendered = false;
        }

        /// <summary>
        /// 面板宽度变了就按新宽度重画一次。
        /// 注入发生在 LoadMovieAux 后置里，那时原版布局往往还没跑完，只能按兜底宽度画（UiLayout.Provisional）；
        /// 真宽度出来后补这一次，窄面板（百科右侧栏）才不会裁切。
        /// </summary>
        private static void MaybeReflow(LiveSection live, int now)
        {
            if (live == null || !live.Attached || live.List == null)
            {
                return;
            }
            if (unchecked(now - live.NextReflowTick) < 0)
            {
                return;
            }

            float width = UiLayout.AvailableWidth(live.List);
            if (width < 40f)
            {
                return; // 控件树还没布局（Size 还是 0），下一帧再看
            }
            if (Math.Abs(width - live.FilledWidth) < ReflowThreshold)
            {
                return;
            }

            live.NextReflowTick = unchecked(now + ReflowIntervalMs);
            Fill(live);
        }

        /// <summary>
        /// 切换存档 / 退出战役时调：把已挂分区全部摘掉。
        /// 控件树属于旧页面，跨会话留着既是泄漏也是错乱（PageInfo 指向旧对象）。
        /// </summary>
        public static void ResetSession()
        {
            for (int i = Live.Count - 1; i >= 0; i--)
            {
                LiveSection live = Live[i];
                if (live == null)
                {
                    continue;
                }
                if (live.Divider != null)
                {
                    live.Divider.ParentWidget = null;
                }
                Release(live);
            }
            Live.Clear();
            Probes.Clear();
            InjectedCount = 0;
        }

        /// <summary>
        /// 彻底卸下（模组卸载 / 热重载）：摘 Harmony 补丁 + 清分区 + 清登记。
        /// 之后要重新 Install 并重新 Add 所有分区。
        /// </summary>
        public static void Shutdown()
        {
            ResetSession();
            Specs.Clear();
            if (_harmony != null)
            {
                if (!HarmonyHook.Unpatch(_harmony, Options == null ? string.Empty : Options.HarmonyId))
                {
                    Warn("[ui] 摘 Harmony 补丁失败：" + HarmonyHook.LastError);
                }
                _harmony = null;
            }
            Installed = false;
            Failed = false;
            LastError = string.Empty;
        }

        // ---- 钩子 ----

        /// <summary>
        /// GauntletLayer.LoadMovieAux(string movieName, ViewModel dataSource) 的后置。
        /// 参数按名注入 __result，其余按位置。
        /// </summary>
        private static void LoadMoviePostfix(ViewModel dataSource, IGauntletMovie __result)
        {
            if (Failed || dataSource == null || __result == null)
            {
                return;
            }

            try
            {
                List<SectionSpec> matching = MatchingSpecs(dataSource);
                if (matching.Count == 0)
                {
                    return;
                }

                Widget root = __result.RootWidget;
                if (root == null)
                {
                    Warn("[ui] movie 没有 RootWidget，跳过分区注入");
                    return;
                }

                object pageObject = GetPageObject(dataSource);
                for (int i = 0; i < matching.Count; i++)
                {
                    try
                    {
                        TryInject(root, dataSource, pageObject, matching[i], __result);
                    }
                    catch (Exception e)
                    {
                        Warn("[ui] 分区 " + matching[i].Id + " 注入失败：" + e.GetType().Name + ": " + e.Message);
                    }
                }
            }
            catch (Exception e)
            {
                Warn("[ui] 分区钩子异常：" + e.GetType().Name + ": " + e.Message);
            }
        }

        private static void TryInject(Widget root, ViewModel page, object pageObject,
            SectionSpec spec, IGauntletMovie movie)
        {
            if (!spec.Enabled)
            {
                return;
            }

            SectionPage info = new SectionPage { ViewModel = page, Obj = pageObject };
            info.Key = SafeKey(spec, info);

            if (spec.CanShow != null)
            {
                bool show;
                try
                {
                    show = spec.CanShow(info);
                }
                catch (Exception e)
                {
                    Warn("[ui] 分区 " + spec.Id + " 的 CanShow 抛异常，按不显示处理：" + e.Message);
                    show = false;
                }
                if (!show)
                {
                    return;
                }
            }

            LiveSection live = FindLive(page, spec);
            if (live != null && live.Attached && IsInTree(live.Divider, root))
            {
                Fill(live);
                return;
            }

            if (live == null)
            {
                live = new LiveSection { Spec = spec, Page = page };
                Live.Add(live);
            }
            live.PageObject = pageObject;
            live.PageInfo = info;
            live.Key = info.Key;
            live.Attached = false;
            live.Rendered = false;

            Widget insertParent;
            int insertIndex;
            string path;
            if (!SectionRenderer.FindAnchor(root, spec.Anchor, out insertParent, out insertIndex, out path))
            {
                Warn("[ui] 分区 " + spec.Id + " 找不到锚点，跳到下一个页面");
                Live.Remove(live);
                return;
            }

            if (!SectionRenderer.Attach(live, insertParent, insertIndex))
            {
                Live.Remove(live);
                return;
            }

            Fill(live);

            InjectedCount++;
            if (InjectedCount <= 3 || InjectedCount % 50 == 0)
            {
                Info("[ui] 分区注入 #" + InjectedCount
                    + " movie=" + movie.MovieName
                    + " spec=" + spec.Id
                    + " key=" + (string.IsNullOrEmpty(live.Key) ? "<none>" : live.Key)
                    + " 位置=" + path
                    + " parent=" + SectionRenderer.SafeId(insertParent)
                    + "[" + insertIndex + "/" + insertParent.ChildCount + "]"
                    + " 行数=" + live.Context.RowCount);
            }

            Probes.Add(new Probe(live, unchecked(Environment.TickCount + Options.FirstProbeDelayMs), 1));
        }

        private static void Fill(LiveSection live)
        {
            try
            {
                SectionRenderer.Fill(live);
            }
            catch (Exception e)
            {
                Warn("[ui] 分区 " + live.Spec.Id + " 填充失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        // ---- 探针 ----

        private static void RunProbe(Probe probe, int now)
        {
            LiveSection live = probe.Section;
            bool attached;
            bool visible;
            float dividerHeight;
            float listHeight;
            SectionRenderer.Measure(live, out attached, out visible, out dividerHeight, out listHeight);

            bool ok = attached && visible && dividerHeight > 1f && listHeight > 1f;
            Info("[ui] 分区探针 #" + probe.Attempt + " " + live.Spec.Id
                + "：attached=" + attached + " visible=" + visible
                + " divider=" + SectionRenderer.F(dividerHeight)
                + " list=" + SectionRenderer.F(listHeight)
                + "（" + live.Context.RowCount + " 行）");

            if (ok)
            {
                live.Rendered = true;
                if (probe.Attempt == 1)
                {
                    Info("[ui] 分区祖先链：" + SectionRenderer.Describe(live));
                }
                return;
            }

            if (probe.Attempt == 1)
            {
                Probes.Add(new Probe(live, unchecked(now + Options.SecondProbeDelayMs), 2));
                return;
            }

            Warn("[ui] 分区 " + live.Spec.Id + " 两次探针都没渲染出来（divider="
                + SectionRenderer.F(dividerHeight) + "/list=" + SectionRenderer.F(listHeight) + "）");
            if (live.Spec.OnFallback != null)
            {
                try
                {
                    live.Spec.OnFallback(live.PageInfo);
                }
                catch (Exception e)
                {
                    Warn("[ui] 分区 " + live.Spec.Id + " 的 OnFallback 抛异常：" + e.Message);
                }
            }
        }

        // ---- 匹配与反射 ----

        private static List<SectionSpec> MatchingSpecs(object page)
        {
            List<SectionSpec> result = null;
            Type pageType = page.GetType();
            for (int i = 0; i < Specs.Count; i++)
            {
                SectionSpec spec = Specs[i];
                if (!spec.Enabled)
                {
                    continue;
                }
                Type expected = ResolveType(spec.PageTypeName);
                if (expected == null || !expected.IsInstanceOfType(page))
                {
                    continue;
                }
                if (result == null)
                {
                    result = new List<SectionSpec>();
                }
                result.Add(spec);
            }
            return result ?? EmptySpecs;
        }

        private static readonly List<SectionSpec> EmptySpecs = new List<SectionSpec>();

        /// <summary>
        /// 按类型全名惰性解析页面 VM。不缓存 null（可能只是程序集还没加载），
        /// 解析到就缓存，之后只做 IsInstanceOfType。
        /// </summary>
        private static Type ResolveType(string fullName)
        {
            if (string.IsNullOrEmpty(fullName))
            {
                return null;
            }
            Type cached;
            if (PageTypes.TryGetValue(fullName, out cached))
            {
                return cached;
            }

            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                try
                {
                    Type type = assemblies[i].GetType(fullName, false);
                    if (type != null)
                    {
                        PageTypes[fullName] = type;
                        return type;
                    }
                }
                catch
                {
                    // 个别程序集读元数据会抛，跳过。
                }
            }
            return null;
        }

        private static readonly Dictionary<string, Type> PageTypes = new Dictionary<string, Type>();

        /// <summary>读页面 VM 的业务对象（百科页的 Obj → Hero）。</summary>
        private static object GetPageObject(object page)
        {
            if (page == null)
            {
                return null;
            }
            Type type = page.GetType();
            PropertyInfo property;
            if (!ObjProperties.TryGetValue(type, out property))
            {
                property = type.GetProperty("Obj", BindingFlags.Instance | BindingFlags.Public);
                ObjProperties[type] = property;
            }
            if (property == null)
            {
                return null;
            }
            try
            {
                return property.GetValue(page, null);
            }
            catch
            {
                return null;
            }
        }

        private static LiveSection FindLive(object page, SectionSpec spec)
        {
            for (int i = 0; i < Live.Count; i++)
            {
                LiveSection live = Live[i];
                if (live != null && ReferenceEquals(live.Page, page)
                    && string.Equals(live.Spec.Id, spec.Id, StringComparison.Ordinal))
                {
                    return live;
                }
            }
            return null;
        }

        private static string SafeKey(SectionSpec spec, SectionPage info)
        {
            if (spec.Key == null)
            {
                return string.Empty;
            }
            try
            {
                return spec.Key(info) ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static bool IsInTree(Widget widget, Widget root)
        {
            int guard = 0;
            for (Widget w = widget; w != null && guard < 64; w = w.ParentWidget)
            {
                if (ReferenceEquals(w, root))
                {
                    return true;
                }
                guard++;
            }
            return false;
        }

        // ---- 形状校验与小工具 ----

        private static bool IsExpectedHook(MethodInfo method)
        {
            if (method == null)
            {
                return false;
            }
            ParameterInfo[] parameters = method.GetParameters();
            return parameters.Length == 2
                && parameters[0].ParameterType == typeof(string)
                && parameters[1].ParameterType == typeof(ViewModel)
                && method.ReturnType == typeof(IGauntletMovie);
        }

        private static string Describe(MethodInfo method)
        {
            if (method == null)
            {
                return "<未找到>";
            }
            string text = method.ReturnType.Name + " " + method.Name + "(";
            ParameterInfo[] parameters = method.GetParameters();
            for (int i = 0; i < parameters.Length; i++)
            {
                if (i > 0)
                {
                    text += ", ";
                }
                text += parameters[i].ParameterType.Name;
            }
            return text + ")";
        }

        private static string ShortType(string fullName)
        {
            if (string.IsNullOrEmpty(fullName))
            {
                return "<none>";
            }
            int dot = fullName.LastIndexOf('.');
            return dot < 0 ? fullName : fullName.Substring(dot + 1);
        }

        private static void Fail(string reason)
        {
            Failed = true;
            LastError = reason;
            Error("[ui] CoopUiExtender 放弃：" + reason, null);
        }

        private static void Info(string message)
        {
            if (Options != null && Options.Info != null)
            {
                Options.Info(message);
            }
        }

        internal static void Warn(string message)
        {
            if (Options != null && Options.Warn != null)
            {
                Options.Warn(message);
            }
        }

        /// <summary>「还装不上」的原因只在变化时打一次，避免每帧刷屏。</summary>
        private static void WarnChanged(string reason)
        {
            if (string.Equals(reason, _lastWaitReason, StringComparison.Ordinal))
            {
                return;
            }
            _lastWaitReason = reason;
            Warn("[ui] CoopUiExtender 暂不可用（下一帧重试）：" + reason);
        }

        private static string _lastWaitReason;

        private static void Error(string message, Exception e)
        {
            if (Options != null && Options.Error != null)
            {
                Options.Error(message, e);
            }
        }

        // ---- 内部状态 ----

        private sealed class Probe
        {
            public Probe(LiveSection section, int atTick, int attempt)
            {
                Section = section;
                AtTick = atTick;
                Attempt = attempt;
            }

            public LiveSection Section { get; private set; }
            public int AtTick { get; private set; }
            public int Attempt { get; private set; }
        }
    }

    /// <summary>一个已经挂到某个页面上的分区实例（一个页面 × 一个 spec）。</summary>
    internal sealed class LiveSection
    {
        public SectionSpec Spec;
        public object Page;
        public object PageObject;
        public SectionPage PageInfo;
        public string Key = string.Empty;
        public SectionContext Context = new SectionContext();
        public Widget Divider;
        public Widget List;
        public bool Attached;
        public bool Rendered;

        /// <summary>上一次填充用的度量（宽度变了要按新宽度重画）。</summary>
        public UiLayout Layout;

        /// <summary>上一次填充时面板的可用宽度（未缩放单位），用于判断要不要重画。</summary>
        public float FilledWidth;

        /// <summary>下一次允许重画的最早时刻（Environment.TickCount）。</summary>
        public int NextReflowTick;
    }
}
