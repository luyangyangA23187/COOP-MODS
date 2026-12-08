using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia.Pages;
using CoopUiExtender;
using UiExt = global::CoopUiExtender.CoopUiExtender;

namespace LivingCharacters
{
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

        public static bool TryInstall()
        {
            if (Env.IsServer)
            {
                // 双端同一份 DLL（运行时按端分流）：专用服务器不加载 Gauntlet，客户端 UI 补丁一律不装，避免在服务器上白跑反射。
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

        private static void Register()
        {
            if (Config.Current.PersonalityEnable)
            {
                UiExt.Add(new SectionSpec
                {
                    Id = TraitsSectionId,
                    Title = TraitsTitle,
                    Order = 10,
                    // 分区夹在「信息」与「好友」之间；原版 Id 变化时由中间层按笔刷退到简介后。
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

        }

        public static void Tick()
        {
            RefreshArrivedEvents();
            UiExt.Tick();
        }

        /// <summary>Coop Poller 线程只写缓存；控件只能在游戏线程这里重画。</summary>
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
                EncyclopediaHistoryPatch.RefreshHero(heroId);
                refreshed++;
            }
            if (refreshed > 0)
            {
                Log.Info("[ui] 服务端事件已到达，刷新原版事件列表（" + refreshed + " 个英雄）");
            }
        }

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
            ctx.KeyValue("性情", PersonalityFormat.TagText(PersonalityCalculator.GetTags(hero)));
            ctx.KeyValue("组合人格", PersonalityCalculator.GetCombined(hero));

            // pm_* 是独立抽取的决策输入，不是由 10 维向量反推的「性情」标签。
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

            // 投靠/好感这两项在 PM 里还要算「和对方的关系 / 好感 / 相似度」，百科上只有一个人、没有目标王国，所以只显示他自己的那一侧。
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
