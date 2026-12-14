using System;
using System.IO;
using System.Reflection;
using System.Threading;
using IOPath = System.IO.Path;
using CoopBridge;
using TaleWorlds.Engine;
using TaleWorlds.Library;

namespace CalradiaKingdomExpansion
{
    /// <summary>
    /// 战帆开启时 Coop 专用服务器写死读 NavalDLC 的 SceneObj\Main_map，并用内置的战帆地图范围；
    /// 亚马逊的 25 个新定居点在东界之外，只有扩张地图上有地形与寻路面，所以服务器必须改读本模块的地图。
    /// 两处都在服务器加载战役地图之前生效：读场景的模块 id、解析地图范围的方法。
    /// </summary>
    internal static class ServerMapPatches
    {
        private const string ModuleId = "CalradiaKingdomExpansion";
        private const string ServerScene = "Main_map";
        private const int MaxTries = 60;

        private static bool _installed;
        private static bool _gaveUp;
        private static bool _missingLogged;
        private static bool _extentsFailed;
        private static bool _readPatched;
        private static bool _resolvePatched;
        private static bool _pathGuardPatched;
        private static bool _resolveWarned;
        private static bool _fallbackWarned;
        private static bool _pathSceneWarned;
        private static int _tries;
        private static int _invalidPathHits;
        private static DateTime _nextTry = DateTime.MinValue;
        private static MapExtents _extents;
        private static HarmonyHandle _harmony;

        /// <summary>每帧调用；0Harmony 与 DedicatedServer.Core 都可能晚于本模块加载，所以按秒重试，有上限。</summary>
        public static void TryInstall()
        {
            if (_installed || _gaveUp)
            {
                return;
            }

            if (DateTime.UtcNow < _nextTry)
            {
                return;
            }

            _nextTry = DateTime.UtcNow.AddSeconds(1);
            if (++_tries > MaxTries)
            {
                _gaveUp = true;
                Log.Error("[map] 重试 " + MaxTries + " 次仍未装上服务器地图补丁，放弃（读场景="
                    + _readPatched + "，地图范围=" + _resolvePatched + "）");
                return;
            }

            try
            {
                string dir = IOPath.Combine(Paths.ModuleRoot, "SceneObj", ServerScene);
                if (!File.Exists(IOPath.Combine(dir, "scene.xscene")))
                {
                    if (!_missingLogged)
                    {
                        _missingLogged = true;
                        Log.Error("[map] 缺少 " + dir + "\\scene.xscene：服务器继续用战帆原地图，亚马逊定居点会落在地图外");
                    }

                    return;
                }

                if (_extents == null)
                {
                    if (_extentsFailed)
                    {
                        return;
                    }

                    _extents = MapExtents.Load(IOPath.Combine(dir, "extents.json"));
                    if (_extents == null)
                    {
                        _extentsFailed = true;
                        Log.Error("[map] 读不到或解析不了 " + dir + "\\extents.json");
                        return;
                    }
                }

                MethodInfo read = typeof(Scene).GetMethod("Read", new[]
                {
                    typeof(string), typeof(string), typeof(SceneInitializationData).MakeByRefType(), typeof(string),
                });
                MethodInfo resolve = FindExtentsResolver();
                if (read == null || resolve == null)
                {
                    if (_tries == 1)
                    {
                        Log.Info("[map] 补丁目标尚未就绪（Scene.Read=" + (read != null)
                            + "，地图范围解析=" + (resolve != null) + "），按秒重试");
                    }

                    return;
                }

                if (_harmony == null)
                {
                    _harmony = HarmonyHost.Create("com.calradiaKingdomExpansion.servermap");
                    if (_harmony == null)
                    {
                        return;
                    }
                }

                MethodInfo prefix = typeof(ServerMapPatches).GetMethod("ReadPrefix", BindingFlags.Static | BindingFlags.NonPublic);
                MethodInfo postfix = typeof(ServerMapPatches).GetMethod("ExtentsPostfix", BindingFlags.Static | BindingFlags.NonPublic);
                if (!_readPatched && _harmony.Patch(read, prefix))
                {
                    _readPatched = true;
                }

                // Harmony 生成 A.g.A 的包装器时会抛 InvalidProgramException（混淆程序集），只试一次，
                // 失败就改挂 A.k.A 的前缀，避免每帧重试刷日志。
                if (!_resolvePatched && !_resolveWarned)
                {
                    if (_harmony.Patch(resolve, null, postfix))
                    {
                        _resolvePatched = true;
                    }
                    else
                    {
                        _resolveWarned = true;
                        Log.Warn("[map] A.g.A 补丁被 Harmony 拒绝，改用 A.k.A 前缀改写地图范围");
                    }
                }

                if (!_resolvePatched && !_fallbackWarned)
                {
                    MethodInfo apply = FindExtentsApply();
                    MethodInfo applyPrefix = typeof(ServerMapPatches).GetMethod("ExtentsPrefix", BindingFlags.Static | BindingFlags.NonPublic);
                    if (apply != null && applyPrefix != null && _harmony.Patch(apply, applyPrefix))
                    {
                        _resolvePatched = true;
                        Log.Info("[map] 已挂 A.k.A 前缀改写地图范围");
                    }
                    else
                    {
                        _fallbackWarned = true;
                        Log.Error("[map] A.k.A 前缀也装不上：服务端地图范围仍按战帆内置值");
                    }
                }

                // 三条补丁各自只装一次：每帧重试时不能重复叠加前缀。
                if (!_pathGuardPatched)
                {
                    _pathGuardPatched = TryInstallPathGuards();
                }

                if (!_readPatched || !_resolvePatched || !_pathGuardPatched)
                {
                    return;
                }

                _installed = true;
                Log.Info("[map] 服务器地图补丁已安装：读 " + ModuleId + "/SceneObj/" + ServerScene + "，范围 " + _extents);
            }
            catch (Exception e)
            {
                Log.Error("[map] 安装失败", e);
            }
        }

        private static void ReadPrefix(ref string sceneName, ref string moduleId)
        {
            if (sceneName == "Main_map" && moduleId == "NavalDLC")
            {
                sceneName = ServerScene;
                moduleId = ModuleId;
                Log.Info("[map] 服务器大地图改读 " + ModuleId + "/SceneObj/" + ServerScene);
            }
        }

        private static void ExtentsPostfix(object __result)
        {
            if (__result == null || _extents == null)
            {
                return;
            }

            try
            {
                Type t = __result.GetType();
                Set(t, __result, "BorderMinX", _extents.MinX);
                Set(t, __result, "BorderMinY", _extents.MinY);
                Set(t, __result, "BorderMaxX", _extents.MaxX);
                Set(t, __result, "BorderMaxY", _extents.MaxY);
                Set(t, __result, "BorderMaxHeight", _extents.MaxHeight);
                Set(t, __result, "TerrainSizeX", _extents.TerrainX);
                Set(t, __result, "TerrainSizeY", _extents.TerrainY);
                Log.Info("[map] 服务器地图范围改为 " + _extents);
            }
            catch (Exception e)
            {
                Log.Error("[map] 写地图范围失败", e);
            }
        }

        /// <summary>兜底：A.g.A 把解析结果传给 A.k.A(MapScene, min, max, maxHeight)，在这里直接改写参数。</summary>
        private static void ExtentsPrefix(ref Vec2 __1, ref Vec2 __2, ref float __3)
        {
            if (_extents == null)
            {
                return;
            }

            __1 = new Vec2(_extents.MinX, _extents.MinY);
            __2 = new Vec2(_extents.MaxX, _extents.MaxY);
            __3 = _extents.MaxHeight;
            Log.Info("[map] 服务器地图范围改为 " + _extents);
        }

        private static bool TryInstallPathGuards()
        {
            Type mapScene = CoopReflect.FindType("SandBox.MapScene", "SandBox");
            if (mapScene == null)
            {
                if (!_pathSceneWarned && _tries >= 5)
                {
                    _pathSceneWarned = true;
                    Log.Warn("[map] 未找到 SandBox.MapScene，暂无法安装服务端寻路无效面防护");
                }

                return false;
            }

            MethodInfo betweenPrefix = typeof(ServerMapPatches).GetMethod("PathBetweenPrefix", BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo distancePrefix = typeof(ServerMapPatches).GetMethod("PathDistancePrefix", BindingFlags.Static | BindingFlags.NonPublic);
            if (betweenPrefix == null || distancePrefix == null)
            {
                return false;
            }

            int expected = 0;
            int installed = 0;
            MethodInfo[] methods = mapScene.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            for (int i = 0; i < methods.Length; i++)
            {
                MethodInfo m = methods[i];
                if (m.Name == "GetPathBetweenAIFaces")
                {
                    expected++;
                    if (_harmony.Patch(m, betweenPrefix))
                    {
                        installed++;
                    }
                }
                else if (m.Name == "GetPathDistanceBetweenAIFaces")
                {
                    expected++;
                    if (_harmony.Patch(m, distancePrefix))
                    {
                        installed++;
                    }
                }
            }

            if (expected > 0 && installed == expected)
            {
                Log.Info("[map] 服务端无效寻路面防护已安装（共 " + installed + " 个重载）");
                return true;
            }

            Log.Warn("[map] 服务端无效寻路面防护未完整安装（成功 " + installed + "/" + expected + "）");
            return false;
        }

        private static bool PathBetweenPrefix(PathFaceRecord __0, PathFaceRecord __1, Vec2 __2, Vec2 __3, ref bool __result)
        {
            if (__0.IsValid() && __1.IsValid())
            {
                return true;
            }

            __result = false;
            LogInvalidPath("GetPathBetweenAIFaces", __0, __1, __2, __3);
            return false;
        }

        private static bool PathDistancePrefix(PathFaceRecord __0, PathFaceRecord __1, Vec2 __2, Vec2 __3, ref float __6, ref bool __result)
        {
            if (__0.IsValid() && __1.IsValid())
            {
                return true;
            }

            __6 = 0f;
            __result = false;
            LogInvalidPath("GetPathDistanceBetweenAIFaces", __0, __1, __2, __3);
            return false;
        }

        private static void LogInvalidPath(string methodName, PathFaceRecord startFace, PathFaceRecord endFace, Vec2 startPos, Vec2 endPos)
        {
            int hit = Interlocked.Increment(ref _invalidPathHits);
            if (hit <= 20 || hit % 500 == 0)
            {
                Log.Warn("[map] 拦截无效寻路面（第 " + hit + " 次）" + methodName
                    + " startFace=" + startFace.FaceIndex + "@(" + startPos.x.ToString("0.##") + "," + startPos.y.ToString("0.##") + ")"
                    + " endFace=" + endFace.FaceIndex + "@(" + endPos.x.ToString("0.##") + "," + endPos.y.ToString("0.##") + ")");
            }
        }

        private static void Set(Type type, object target, string name, float value)
        {
            PropertyInfo property = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (property == null)
            {
                throw new MissingMemberException(type.FullName, name);
            }

            MethodInfo setter = property.GetSetMethod(true);
            if (setter == null)
            {
                throw new MissingMethodException(type.FullName, "set_" + name);
            }

            setter.Invoke(target, new object[] { value });
        }

        /// <summary>专用服务器解析地图范围的方法：返回 MapExtents、只收一个字符串参数的那个静态方法。</summary>
        private static MethodInfo FindExtentsResolver()
        {
            Assembly core = CoopReflect.FindAssembly("DedicatedServer.Core");
            if (core == null)
            {
                return null;
            }

            Type type = core.GetType("A.g", false);
            if (type == null)
            {
                return null;
            }

            foreach (MethodInfo m in type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (m.Name != "A" || m.ReturnType == null || m.ReturnType.Name != "MapExtents")
                {
                    continue;
                }

                ParameterInfo[] parameters = m.GetParameters();
                if (parameters.Length == 1 && parameters[0].ParameterType == typeof(string))
                {
                    return m;
                }
            }

            return null;
        }

        /// <summary>把地图范围写进引擎的方法：A.k.A(MapScene, Vec2 min, Vec2 max, float maxHeight)。</summary>
        private static MethodInfo FindExtentsApply()
        {
            Assembly core = CoopReflect.FindAssembly("DedicatedServer.Core");
            if (core == null)
            {
                return null;
            }

            Type type = core.GetType("A.k", false);
            if (type == null)
            {
                return null;
            }

            foreach (MethodInfo m in type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (m.Name != "A")
                {
                    continue;
                }

                ParameterInfo[] parameters = m.GetParameters();
                if (parameters.Length == 4
                    && parameters[1].ParameterType == typeof(Vec2)
                    && parameters[2].ParameterType == typeof(Vec2)
                    && parameters[3].ParameterType == typeof(float))
                {
                    return m;
                }
            }

            return null;
        }
    }
}
