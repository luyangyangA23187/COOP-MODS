using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia.Pages;

namespace LivingCharacters
{
    /// <summary>
    /// 客户端百科页扩展（**兜底**）：把性情/数值/近期事件追加到 InformationText。
    /// 正式方案是 <see cref="EncyclopediaSectionPatch"/> 往控件树里插区块；只有在区块装不上
    /// （配置关掉 / 版本形状变了 / LoadMovieAux 钩子不命中）时才用这份纯文本版。
    /// 不碰 Stats/History 绑定列表，避免 UI 刷新时崩；也不直接引用 0Harmony。
    /// </summary>
    internal static class EncyclopediaPatch
    {
        public static bool Installed { get; private set; }
        public static string LastError = string.Empty;

        private const string HarmonyId = "LivingCharacters.Encyclopedia";
        private const string Marker = "【人格倾向】";
        private const string MarkerEventsOnly = "【近期事件】";

        public static bool TryInstall()
        {
            if (Env.IsServer)
            {
                // 双端同一份 DLL（运行时按端分流）：专用服务器不加载 Gauntlet，
                // 客户端 UI 补丁一律不装，避免在服务器上白跑反射。
                return false;
            }
            if (Installed)
            {
                return true;
            }
            try
            {
                MethodInfo update = typeof(EncyclopediaHeroPageVM).GetMethod(
                    "UpdateInformationText",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (update == null)
                {
                    LastError = "EncyclopediaHeroPageVM.UpdateInformationText not found";
                    return false;
                }

                HarmonyHandle harmony = HarmonyHost.Create(HarmonyId);
                MethodInfo postfix = typeof(EncyclopediaPatch).GetMethod(
                    nameof(Postfix), BindingFlags.Static | BindingFlags.NonPublic);
                if (harmony == null || postfix == null)
                {
                    LastError = "harmony/postfix not ready";
                    return false;
                }

                if (!harmony.Patch(update, null, postfix, null))
                {
                    LastError = "Patch returned false";
                    return false;
                }

                Installed = true;
                LastError = string.Empty;
                Log.Info("[ui] encyclopedia patch installed (text-only)");
                return true;
            }
            catch (Exception e)
            {
                LastError = e.GetType().Name + ": " + e.Message;
                Log.Error("[ui] encyclopedia patch failed", e);
                return false;
            }
        }

        private static void Postfix(EncyclopediaHeroPageVM __instance)
        {
            Render(__instance);
        }

        /// <summary>
        /// 把性格追加到 `InformationText`。除了本补丁的后置会调，
        /// <see cref="EncyclopediaSectionPatch"/> 的布局探针在"区块没渲染出来"时也调它当兜底。
        /// </summary>
        internal static bool Render(EncyclopediaHeroPageVM page)
        {
            try
            {
                Hero hero = page == null ? null : page.Obj as Hero;
                if (hero == null)
                {
                    return false;
                }

                PersonalityVector v = PersonalityCalculator.Compute(hero);

                // personality_enable=false 时不写性情/性格两段，只留「近期」。
                string extra = string.Empty;
                if (Config.Current.PersonalityEnable)
                {
                    if (!PersonalityState.Ready)
                    {
                        extra = "【性情】等待服务端同步…";
                    }
                    else
                    {
                        extra = "【性情】" + PersonalityCalculator.GetCombined(hero)
                            + "（" + PersonalityFormat.TagText(PersonalityCalculator.GetTags(hero)) + "）";
                        string traits = PersonalityTraits.Describe(hero.StringId);
                        if (!string.IsNullOrEmpty(traits))
                        {
                            extra += "\n【特质】" + traits;
                        }
                        extra += "\n【性格】" + PersonalityFormat.StatsLineOne(v)
                            + "\n　　　　" + PersonalityFormat.StatsLineTwo(v);
                    }
                }

                List<MemoryRecord> recent = MemoryStore.Instance.GetRecent(hero, Hero.MainHero, 5);
                if (recent != null && recent.Count > 0)
                {
                    if (extra.Length > 0)
                    {
                        extra += "\n";
                    }
                    extra += "【近期】";
                    for (int i = 0; i < recent.Count; i++)
                    {
                        extra += "\n· " + recent[i].LastSummary;
                    }
                }

                if (extra.Length == 0)
                {
                    return false;
                }

                string marker = Config.Current.PersonalityEnable ? Marker : MarkerEventsOnly;
                string current = page.InformationText ?? string.Empty;
                int markerIndex = current.IndexOf(Marker, StringComparison.Ordinal);
                if (markerIndex < 0)
                {
                    markerIndex = current.IndexOf(MarkerEventsOnly, StringComparison.Ordinal);
                }
                if (markerIndex >= 0)
                {
                    current = current.Substring(0, markerIndex).TrimEnd();
                }
                page.InformationText = current + "\n\n" + marker + "\n" + extra;
                return true;
            }
            catch (Exception e)
            {
                Log.Error("[ui] encyclopedia postfix failed", e);
                return false;
            }
        }
    }
}
