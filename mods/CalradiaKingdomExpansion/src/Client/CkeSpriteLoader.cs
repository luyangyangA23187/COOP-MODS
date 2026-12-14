using System;
using System.Collections;
using System.Reflection;
using CoopBridge;

namespace CalradiaKingdomExpansion
{
    /// <summary>
    /// 模组自定义 SpriteCategory 即使标了 AlwaysLoad 也不会在启动时常驻，
    /// 客户端必须显式 Load，否则创角立绘、自定义战斗阵营图标与菜单背景会空白。
    /// </summary>
    internal static class CkeSpriteLoader
    {
        private static readonly string[] Categories =
        {
            "ui_charactercreation_rhodok",
            "ui_charactercreation_amazonian",
            "ui_fullbackgrounds_amazonian",
            "ui_rhodok_naval",
            "ui_rhodok_loadscreen",
        };

        private static bool _loaded;

        public static void EnsureLoaded()
        {
            if (_loaded || Env.IsServer)
            {
                return;
            }

            try
            {
                // 客户端专有类型走反射，避免双端共享 DLL 引用 TaleWorlds.Engine.GauntletUI。
                Type uiRes = CoopReflect.FindType("TaleWorlds.Engine.GauntletUI.UIResourceManager", "TaleWorlds.Engine.GauntletUI");
                if (uiRes == null)
                {
                    return;
                }

                object spriteData = uiRes.GetProperty("SpriteData", BindingFlags.Public | BindingFlags.Static)?.GetValue(null, null);
                object context = uiRes.GetProperty("ResourceContext", BindingFlags.Public | BindingFlags.Static)?.GetValue(null, null);
                object depot = uiRes.GetProperty("ResourceDepot", BindingFlags.Public | BindingFlags.Static)?.GetValue(null, null);
                if (spriteData == null || context == null || depot == null)
                {
                    return;
                }

                IDictionary dict = spriteData.GetType().GetProperty("SpriteCategories", BindingFlags.Public | BindingFlags.Instance)
                    ?.GetValue(spriteData, null) as IDictionary;
                if (dict == null)
                {
                    return;
                }

                int ok = 0;
                for (int i = 0; i < Categories.Length; i++)
                {
                    string name = Categories[i];
                    if (!dict.Contains(name))
                    {
                        Log.Warn("[ui] 找不到精灵分类 " + name);
                        continue;
                    }

                    object cat = dict[name];
                    if (cat == null)
                    {
                        continue;
                    }

                    PropertyInfo isLoadedProp = cat.GetType().GetProperty("IsLoaded", BindingFlags.Public | BindingFlags.Instance);
                    bool already = isLoadedProp != null && isLoadedProp.GetValue(cat, null) is bool b && b;
                    if (!already)
                    {
                        MethodInfo loadMethod = cat.GetType().GetMethod("Load", BindingFlags.Public | BindingFlags.Instance);
                        if (loadMethod != null)
                        {
                            loadMethod.Invoke(cat, new[] { context, depot });
                        }
                    }

                    ok++;
                }

                _loaded = true;
                Log.Info("[ui] 客户端精灵分类预加载完成：" + ok + "/" + Categories.Length);
            }
            catch (Exception e)
            {
                Log.Error("[ui] 预加载精灵分类失败", e);
            }
        }
    }
}
