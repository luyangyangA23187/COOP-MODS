using System;
using System.Collections.Generic;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia.Pages;

namespace CoopFamily
{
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
        // 弱引用避免延长 Gauntlet 页面生命周期。
        private static WeakReference _openPage;

        public static bool Installed
        {
            get { return _installed; }
        }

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

        private static void RefreshPostfix(EncyclopediaHeroPageVM __instance)
        {
            if (__instance != null)
            {
                _openPage = new WeakReference(__instance);
            }
        }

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

        private static bool RelationPrefix(
            Hero queriedHero, Hero baseHero, bool uppercaseFirst, ref string __result)
        {
            try
            {
                string role = RoleFor(queriedHero, baseHero);
                if (role == null)
                {
                    return true;
                }

                __result = AdjustCase(role, uppercaseFirst);
                return false;
            }
            catch (Exception e)
            {
                // 前缀异常不能冒进原版刷新；失败时交回原版。
                Log.Error("[ui] RelationPrefix failed", e);
                return true;
            }
        }

        private static string RoleFor(Hero member, Hero owner)
        {
            if (member == null || owner == null || ReferenceEquals(member, owner))
            {
                return null;
            }

            Hero primary = Polygamy.GetSpouseRaw(owner);

            // 正妻槽位空（服务端丧偶后提妾室为正妻多为裸写，Coop 同步不过来）：按服务端 Repair 的同一规则取第一位当正妻。
            // 先要求成员的配偶指针指回主人，否则别的亲戚会被误判成妻子。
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