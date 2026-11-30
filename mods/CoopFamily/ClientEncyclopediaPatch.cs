using System;
using System.Collections.Generic;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia.Pages;

namespace CoopFamily
{
    /// <summary>
    /// 客户端百科显示：多配偶时「第一个娶的是正妻，后面娶的都是妾室」。
    ///
    /// 原版百科英雄页的「家族」栏只认识 `Hero.Spouse` 这一个槽位，
    /// 单向指针挂着的妾室根本不会出现在页面上；就算出现，关系名也只能掉到
    /// `str_relative_of_player`（「亲戚」）那个兜底上。所以这里补两处：
    ///
    ///   1) `EncyclopediaHeroPageVM.Refresh` 之前，把所有「指向本页英雄」的妻子
    ///      补进页面的家族候选列表 `_allRelatedHeroes`（原版每次翻页都会重建实例，
    ///      构造函数里那个列表只收了 Spouse / 子女 / 前配偶 / 兄弟姐妹）；
    ///   2) `ConversationHelper.GetHeroRelationToHeroTextShort`：给这些关系改称呼。
    ///      原版正妻叫「配偶」，这里在"确实有妾室"时改叫「正妻」，妾室叫「妾室」。
    ///      百科家族栏和人物关系 tooltip 都走这个函数。
    ///
    /// 数据来源：联机时由服务端整份配偶文档说话——客户端 SpouseSync.OnDoc 用
    /// Polygamy.SetSpouseRaw 把 _spouse 裸写成本地副本（不再有 ClientPolygamyMirror 猜 setter），
    /// 应用完调用 RefreshOpenPage() 把正开着的这一页重画一次。
    /// 读档/进服时文档到达前显示的是存档原样（那是服务端保存的同一份指针，不需要额外修）。
    /// </summary>
    internal static class ClientEncyclopediaPatch
    {
        private const string HarmonyId = "CoopFamily.encyclopedia";

        private const string LabelPrimaryWife = "正妻";
        private const string LabelConcubine = "妾室";
        private const string LabelPrimaryHusband = "正夫";
        private const string LabelConsort = "侧夫";

        private const string PageAssembly = "TaleWorlds.CampaignSystem.ViewModelCollection";

        private static bool _installed;
        private static bool _failed;
        private static float _retryTimer;
        private static FieldInfo _relatedField;
        // 最后一帧还开着的百科英雄页（弱引用：页面被 Gauntlet 回收后不该被我们拖住）。
        private static WeakReference _openPage;

        public static bool Installed
        {
            get { return _installed; }
        }

        /// <summary>客户端每帧调用：UI 程序集/0Harmony 还没就绪时重试（最多一秒一次）。</summary>
        public static void Tick(float dt)
        {
            if (_installed || _failed)
            {
                return;
            }

            _retryTimer += dt;
            if (_retryTimer < 1f)
            {
                return;
            }
            _retryTimer = 0f;
            TryInstall();
        }

        public static void TryInstall()
        {
            if (_installed || _failed)
            {
                return;
            }

            try
            {
                if (!HarmonyHost.Available)
                {
                    return; // 0Harmony 还没就绪，下次再试
                }
                if (CoopReflect.FindAssembly(PageAssembly) == null)
                {
                    return; // 百科 UI 程序集还没加载，下次再试
                }

                InstallCore();
            }
            catch (Exception e)
            {
                _failed = true;
                Log.Error("[ui] 百科多配偶显示补丁安装失败", e);
            }
        }

        private static void InstallCore()
        {
            _relatedField = typeof(EncyclopediaHeroPageVM).GetField(
                "_allRelatedHeroes", BindingFlags.Instance | BindingFlags.NonPublic);
            if (_relatedField == null)
            {
                _failed = true;
                Log.Error("[ui] EncyclopediaHeroPageVM._allRelatedHeroes 未找到，百科不显示妾室");
                return;
            }

            HarmonyHandle harmony;
            try
            {
                harmony = HarmonyHost.Create(HarmonyId);
            }
            catch (Exception e)
            {
                _failed = true;
                Log.Error("[ui] 创建 Harmony 实例失败（百科多配偶显示）", e);
                return;
            }

            MethodInfo refresh = CoopReflect.Method(typeof(EncyclopediaHeroPageVM), "Refresh");
            MethodInfo addWives = CoopReflect.Method(typeof(ClientEncyclopediaPatch), nameof(AddWivesPrefix));
            MethodInfo remember = CoopReflect.Method(typeof(ClientEncyclopediaPatch), nameof(RefreshPostfix));
            bool pagePatched = refresh != null && addWives != null && remember != null
                && harmony.Patch(refresh, prefix: addWives, postfix: remember);

            MethodInfo relation = CoopReflect.Method(typeof(ConversationHelper), "GetHeroRelationToHeroTextShort");
            MethodInfo relationPrefix = CoopReflect.Method(typeof(ClientEncyclopediaPatch), nameof(RelationPrefix));
            bool rolePatched = relation != null && relationPrefix != null
                && harmony.Patch(relation, prefix: relationPrefix);

            if (pagePatched && rolePatched)
            {
                _installed = true;
                Log.Info("[ui] 百科多配偶显示已安装：家族栏含妾室，正妻/妾室称呼生效");
                return;
            }

            _failed = true;
            Log.Error("[ui] 百科多配偶显示安装失败 page=" + pagePatched
                + " role=" + rolePatched
                + "（refresh=" + (refresh != null ? "ok" : "missing")
                + ", relation=" + (relation != null ? "ok" : "missing") + "）");
        }

        /// <summary>Refresh 后缀：记住当前页，供配偶文档应用后主动重画。</summary>
        private static void RefreshPostfix(EncyclopediaHeroPageVM __instance)
        {
            if (__instance != null)
            {
                _openPage = new WeakReference(__instance);
            }
        }

        /// <summary>
        /// 配偶文档落地后调用：如果百科正停在一个英雄页上，重画一次它的「家族」栏。
        /// 只在有打开的页面时动 UI，其余时候是一次空调用。
        /// </summary>
        public static void RefreshOpenPage()
        {
            try
            {
                EncyclopediaHeroPageVM page = (_openPage == null ? null : _openPage.Target) as EncyclopediaHeroPageVM;
                if (page == null)
                {
                    return;
                }
                Hero hero = page.Obj as Hero;
                if (hero == null)
                {
                    return;
                }
                page.Refresh();
                Log.Debug("[ui] 配偶文档应用后刷新百科页: " + Polygamy.NameOf(hero));
            }
            catch (Exception e)
            {
                Log.Error("[ui] RefreshOpenPage failed", e);
            }
        }

        // ── 补丁 1：把妾室补进家族候选列表 ──────────────────────────

        private static void AddWivesPrefix(EncyclopediaHeroPageVM __instance)
        {
            try
            {
                Hero hero = __instance == null ? null : __instance.Obj as Hero;
                if (hero == null)
                {
                    return;
                }

                List<Hero> related = _relatedField.GetValue(__instance) as List<Hero>;
                if (related == null)
                {
                    return;
                }

                List<Hero> wives = Polygamy.WivesOf(hero);
                for (int i = 0; i < wives.Count; i++)
                {
                    Hero wife = wives[i];
                    if (wife != null && wife != hero && !related.Contains(wife))
                    {
                        related.Add(wife);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("[ui] 百科家族栏补妻子失败", e);
            }
        }

        // ── 补丁 2：正妻 / 妾室 称呼 ────────────────────────────────

        private static bool RelationPrefix(
            Hero queriedHero, Hero baseHero, bool uppercaseFirst, ref string __result)
        {
            try
            {
                string role = RoleFor(queriedHero, baseHero);
                if (role == null)
                {
                    return true; // 交给原版
                }

                __result = AdjustCase(role, uppercaseFirst);
                return false;
            }
            catch (Exception e)
            {
                // 这是插在原版 UI 方法前面的前缀，任何异常都会冒进刷新流程，
                // 所以出错就当没匹配、交回原版。
                Log.Error("[ui] RelationPrefix failed", e);
                return true;
            }
        }

        /// <summary>这一对（成员, 页面主人）要不要改称呼；不要就返回 null。</summary>
        private static string RoleFor(Hero member, Hero owner)
        {
            if (member == null || owner == null || ReferenceEquals(member, owner))
            {
                return null;
            }

            Hero primary = Polygamy.GetSpouseRaw(owner);

            // 正妻槽位空着但还有人指着主人（服务端丧偶后会把某位妾室提成正妻，
            // 大多数时候那是裸写，Coop 同步不过来）：按服务端 Repair 的同一规则
            // 挑第一位当正妻。只有配偶指针指回主人的成员才可能是妻子，先挡掉别的亲戚。
            if (primary == null || !primary.IsAlive)
            {
                if (!ReferenceEquals(Polygamy.GetSpouseRaw(member), owner))
                {
                    return null;
                }

                List<Hero> wives = Polygamy.WivesOf(owner);
                if (wives.Count == 0)
                {
                    return null;
                }
                primary = wives[0];
                if (ReferenceEquals(primary, member))
                {
                    return member.IsFemale ? LabelPrimaryWife : LabelPrimaryHusband;
                }
                return member.IsFemale ? LabelConcubine : LabelConsort;
            }

            if (ReferenceEquals(primary, member))
            {
                // 只有确实存在妾室时才改，普通一夫一妻仍旧显示「配偶」
                if (!HasConcubine(owner))
                {
                    return null;
                }
                return member.IsFemale ? LabelPrimaryWife : LabelPrimaryHusband;
            }

            if (ReferenceEquals(Polygamy.GetSpouseRaw(member), owner))
            {
                return member.IsFemale ? LabelConcubine : LabelConsort;
            }

            return null;
        }

        /// <summary>这位英雄是否还有「单向指向自己」的妻子。</summary>
        private static bool HasConcubine(Hero owner)
        {
            try
            {
                List<Hero> wives = Polygamy.WivesOf(owner);
                for (int i = 0; i < wives.Count; i++)
                {
                    if (!ReferenceEquals(Polygamy.GetSpouseRaw(owner), wives[i]))
                    {
                        return true;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("[ui] HasConcubine failed", e);
            }
            return false;
        }

        private static string AdjustCase(string text, bool uppercaseFirst)
        {
            if (string.IsNullOrEmpty(text) || !char.IsLetter(text[0]))
            {
                return text;
            }

            char first = uppercaseFirst ? char.ToUpperInvariant(text[0]) : char.ToLowerInvariant(text[0]);
            return text.Length == 1 ? first.ToString() : first + text.Substring(1);
        }
    }
}