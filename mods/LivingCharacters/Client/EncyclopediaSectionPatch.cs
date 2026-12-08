using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia.Pages;
using CoopUiExtender;
using UiExt = global::CoopUiExtender.CoopUiExtender;

namespace LivingCharacters
{
    /// <summary>
    /// 百科人物页的附加分区（**业务侧**）：
    ///
    ///     [▸] 人格倾向 ─────────   ← 性情 + 决策倾向（服务端真会乘的系数）+ 10 维数值
    ///
    /// 「近期事件」不在这里：它并进原版右侧的「事件记录」列表，见
    /// <c>Client\EncyclopediaHistoryPatch.cs</c>（2026-11-28 删掉了早期的自建分区方案——
    /// 那条路和原版列表显示同一批数据，纯属重复）。
    ///
    /// 这里只描述「标题 + 每一行显示什么」。注入钩子、原版控件构造、折叠交互、布局探针、
    /// 纯文本兜底全部在公共库 <c>libs\CoopUiExtender</c> 里——
    /// 游戏或 Coop 更新导致 UI 内部变化时，改那边，这个文件不用动。
    /// </summary>
    internal static class EncyclopediaSectionPatch
    {
        private const string HarmonyId = "LivingCharacters.EncyclopediaSection";

        internal const string TraitsSectionId = "living.traits";

        private const string TraitsTitle = "人格倾向";

        private static bool _registered;
        private static bool _loggedHidden;

        public static bool Installed
        {
            get { return UiExt.Installed && _registered; }
        }

        public static bool Failed
        {
            get { return UiExt.Failed; }
        }

        public static string LastError = string.Empty;

        /// <summary>装补丁 + 登记分区。装不上（或配置关掉）返回 false，调用方据此回落纯文本。</summary>
        public static bool TryInstall()
        {
            if (Env.IsServer)
            {
                // 双端同一份 DLL（运行时按端分流）：专用服务器不加载 Gauntlet，
                // 客户端 UI 补丁一律不装，避免在服务器上白跑反射。
                return false;
            }
            if (!Config.Current.EncyclopediaSection)
            {
                LastError = "配置 encyclopedia_section = false";
                return false;
            }

            if (!UiExt.Install(new ExtenderOptions
                {
                    HarmonyId = HarmonyId,
                    Enabled = true,
                    Info = Log.Info,
                    Warn = Log.Warn,
                    Error = Log.Error
                }))
            {
                LastError = UiExt.LastError;
                return false;
            }

            if (!_registered)
            {
                _registered = true;
                Register();
            }
            return true;
        }

        /// <summary>把两个分区交给中间层。分区内容的变化以后只改这里。</summary>
        private static void Register()
        {
            if (Config.Current.PersonalityEnable)
            {
                UiExt.Add(new SectionSpec
                {
                    Id = TraitsSectionId,
                    Title = TraitsTitle,
                    Order = 10,
                    // 夹在「信息」和「好友」之间；原版换 Id 时中间层会按笔刷退到"简介之后"。
                    Anchor = AnchorSpec.EncyclopediaBetweenInfoAndAllies(),
                    Key = PageKey,
                    CanShow = CanShow,
                    Build = BuildTraits,
                    OnFallback = Fallback
                });
            }
            else
            {
                Log.Info("[ui] personality_enable = false，不登记「" + TraitsTitle + "」分区");
            }

            // 「近期事件」不再自建分区：唯一入口是原版右侧的「事件记录」列表
            // （Client\EncyclopediaHistoryPatch.cs，自带 IpcBridge 请求 + 本地记忆兜底）。
        }

        /// <summary>每帧（游戏线程）：把服务端到了的数据刷进已打开的分区 + 让中间层跑探针。</summary>
        public static void Tick()
        {
            RefreshArrivedEvents();
            UiExt.Tick();
        }

        /// <summary>
        /// 网络回调在 Coop 的 Poller 线程上只写缓存；这里才碰控件，而且只重画命中的那几个页面。
        /// 事件只进原版右侧的「事件记录」列表（<see cref="EncyclopediaHistoryPatch"/>）。
        /// </summary>
        internal static void RefreshArrivedEvents()
        {
            string[] heroes = IpcBridge.DrainUpdatedHeroes();
            if (heroes == null || heroes.Length == 0)
            {
                return;
            }
            int refreshed = 0;
            for (int i = 0; i < heroes.Length; i++)
            {
                string heroId = heroes[i];
                if (string.IsNullOrEmpty(heroId))
                {
                    continue;
                }
                // 事件进的是原版右侧列表，不在我们的分区里。
                EncyclopediaHistoryPatch.RefreshHero(heroId);
                refreshed++;
            }
            if (refreshed > 0)
            {
                Log.Info("[ui] 服务端事件已到达，刷新原版事件列表（" + refreshed + " 个英雄）");
            }
        }

        /// <summary>种子在页面已经打开后才到达时，重画现有分区；不需要玩家关掉再打开。</summary>
        internal static void RefreshPersonality()
        {
            if (!Installed)
            {
                return;
            }
            int refreshed = UiExt.Rebuild(TraitsSectionId, null);
            if (refreshed > 0)
            {
                Log.Info("[personality] 世界种子已到达，重画百科人格分区 " + refreshed + " 个");
            }
        }

        // ---- 内容 ----

        private static void BuildTraits(SectionContext ctx)
        {
            Hero hero = ctx.PageObject as Hero;
            if (hero == null)
            {
                ctx.Hint("· 无可用信息");
                return;
            }

            if (!PersonalityState.Ready)
            {
                ctx.KeyValue("性情", "等待服务端同步…");
                ctx.Hint("· 本战役的性格世界种子尚未到达，不先显示另一套临时性格。");
                return;
            }

            PersonalityVector v = PersonalityCalculator.Compute(hero);
            // 从维度反推的性情词（好战/狡诈/慷慨…）。
            ctx.KeyValue("性情", PersonalityFormat.TagText(PersonalityCalculator.GetTags(hero)));
            // 组合人格（PM `TraitCombinationSystem`）：命中哪些原型 + 它给战斗/守备的乘数。
            ctx.KeyValue("组合人格", PersonalityCalculator.GetCombined(hero));

            // 自定义特质（PM 的 pm_*）：和「性情」里的标签不是一回事——那些是从维度反推的，
            // 这些是独立来源，真正在参与决策计算。
            string traits = PersonalityTraits.Describe(HeroId(hero));
            if (!string.IsNullOrEmpty(traits))
            {
                ctx.KeyValue("特质", traits);
            }

            AppendTendency(ctx, v);

            if (Config.Current.ShowNumbers)
            {
                ctx.SubHeader("性格维度");
                Dim(ctx, "攻", v.Aggression, "守", v.Defensiveness);
                Dim(ctx, "掠", v.Raiding, "交", v.Diplomacy);
                Dim(ctx, "经", v.Economy, "社", v.Social);
                Dim(ctx, "武", v.Combat, "险", v.RiskTaking);
                Dim(ctx, "忠", v.Loyalty, "仁", v.Mercy);
            }
        }

        /// <summary>
        /// 「决策倾向」：直接显示服务端真正会乘的那几个系数（**同一份公式**
        /// <see cref="PersonalityModifiers"/>），让玩家能预判某个领主会不会宣战 / 议和 /
        /// 投靠别的王国，而不是只看到一堆没有意义的数字。
        ///
        /// 每个域跟着它的配置开关走：服务端没挂那一处，这里也不显示（不会骗人）。
        /// </summary>
        private static void AppendTendency(SectionContext ctx, PersonalityVector v)
        {
            if (!Config.Current.AiEnable)
            {
                return;
            }

            float w = Config.Current.PersonalityWeight;

            List<Cell[]> rows = new List<Cell[]>();

            AddPair(rows, Config.Current.AiWar, "对战争",
                    PersonalityFormat.Tendency(PersonalityModifiers.War(v, w), "激进", "厌战"),
                Config.Current.AiPeace, "对议和",
                    PersonalityFormat.Tendency(PersonalityModifiers.Peace(v, w), "求和", "主战"));

            // 投靠/好感这两项在 PM 里还要算「和对方的关系 / 好感 / 相似度」，
            // 百科上只有一个人、没有目标王国，所以只显示他自己的那一侧。
            AddPair(rows, Config.Current.AiJoin, "投靠王国",
                    PersonalityFormat.Tendency(
                        PersonalityModifiers.JoinKingdom(v, 0f, 0f, w), "积极", "冷淡"),
                Config.Current.AiRelation, "人际好感",
                    PersonalityFormat.Tendency(
                        PersonalityModifiers.Blend(PersonalityModifiers.RelationSide(v), w),
                        "热络", "寡淡"));

            if (rows.Count == 0)
            {
                return;
            }

            ctx.SubHeader("决策倾向");
            for (int i = 0; i < rows.Count; i++)
            {
                ctx.Row(rows[i]);
            }
        }

        /// <summary>两个域凑一行；关掉的那个跳过，两个都关就整行不出现。</summary>
        private static void AddPair(List<Cell[]> rows,
            bool on1, string label1, string value1,
            bool on2, string label2, string value2)
        {
            List<Cell> cells = new List<Cell>(2);
            if (on1)
            {
                cells.Add(new Cell(label1, value1));
            }
            if (on2)
            {
                cells.Add(new Cell(label2, value2));
            }
            if (cells.Count > 0)
            {
                rows.Add(cells.ToArray());
            }
        }

        private static void Dim(SectionContext ctx, string label1, float value1,
            string label2, float value2)
        {
            ctx.Row(
                new Cell(label1, PersonalityFormat.Number(value1)),
                new Cell(label2, PersonalityFormat.Number(value2)));
        }

        // ---- 页面判定与兜底 ----

        private static string PageKey(SectionPage page)
        {
            return HeroId(page == null ? null : page.Obj);
        }

        private static bool CanShow(SectionPage page)
        {
            EncyclopediaHeroPageVM vm = page == null ? null : page.ViewModel as EncyclopediaHeroPageVM;
            if (vm != null && vm.IsInformationHidden)
            {
                if (!_loggedHidden)
                {
                    _loggedHidden = true;
                    Log.Info("[ui] 英雄信息未解锁，不注入分区（这是预期行为）");
                }
                return false;
            }
            return page != null && page.Obj is Hero;
        }

        /// <summary>中间层两次探针都说"没渲染出来"时的退路：退回纯文本追加。</summary>
        private static void Fallback(SectionPage page)
        {
            EncyclopediaHeroPageVM vm = page == null ? null : page.ViewModel as EncyclopediaHeroPageVM;
            if (vm == null)
            {
                return;
            }
            Log.Warn("[ui] 分区没渲染出来，退回纯文本追加");
            EncyclopediaPatch.Render(vm);
        }

        private static string HeroId(object obj)
        {
            Hero hero = obj as Hero;
            if (hero == null)
            {
                return string.Empty;
            }
            try
            {
                return hero.StringId ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
