using System;
using System.Reflection;
using TaleWorlds.CampaignSystem;

namespace LivingCharacters
{
    /// <summary>
    /// 通往 CoopFamily 机制层的反射桥。**没有项目引用**：
    ///
    /// - LivingCharacters 单独装也能跑，只是「提亲」选项不会出现；
    /// - CoopFamily 升级/改名最多让这一条目消失，不会把本模组拖崩；
    /// - 契约是 `CoopFamily.DialogueApi`（v1），见 `mods\CoopFamily\DialogueApi.cs`。
    ///
    /// 解析是**懒重试**的（两个模组的加载顺序由启动器决定，不保证先加载谁）：
    /// 每帧/每次对话求值时试一次，找到就缓存；找不到先返回"不可用"。
    /// 失败只记一次日志，避免每次打开对话都刷屏。
    /// </summary>
    internal static class CoopFamilyBridge
    {
        private const string TypeName = "CoopFamily.DialogueApi";

        /// <summary>期望的契约版本；对方的 ApiVersion 低于这个值就当不可用。</summary>
        private const int RequiredApiVersion = 1;

        private static bool _resolved;
        private static bool _failed;
        private static Type _type;
        private static MethodInfo _localPlayer;
        private static MethodInfo _canOffer;
        private static MethodInfo _blockReason;
        private static MethodInfo _startBarter;
        private static bool _loggedError;

        /// <summary>契约是否已接上（接不上时上层不会注册任何婚姻对话）。</summary>
        public static bool Available
        {
            get { return Resolve() != null; }
        }

        /// <summary>本机玩家英雄（规则层和对话层必须用同一个，否则"我对谁提亲"会算成别人）。</summary>
        public static Hero LocalPlayer()
        {
            Type type = Resolve();
            if (type != null)
            {
                try
                {
                    return _localPlayer.Invoke(null, null) as Hero;
                }
                catch (Exception e)
                {
                    LogOnce("[dlg] CoopFamily.LocalPlayer 调用失败", e);
                }
            }
            try
            {
                return Hero.MainHero;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>值不值得给这个 NPC「提亲」选项（false = 完全不出现）。</summary>
        public static bool CanOffer(Hero me, Hero npc)
        {
            Type type = Resolve();
            if (type == null || me == null || npc == null)
            {
                return false;
            }
            try
            {
                object result = _canOffer.Invoke(null, new object[] { me, npc });
                return result is bool && (bool)result;
            }
            catch (Exception e)
            {
                LogOnce("[dlg] CoopFamily.CanOffer 调用失败", e);
                return false;
            }
        }

        /// <summary>为什么不能提亲（null = 可以点；非空 = 置灰 + 悬停提示这段文字）。</summary>
        public static string BlockReason(Hero me, Hero npc)
        {
            Type type = Resolve();
            if (type == null || me == null || npc == null)
            {
                return null;
            }
            try
            {
                return _blockReason.Invoke(null, new object[] { me, npc }) as string;
            }
            catch (Exception e)
            {
                LogOnce("[dlg] CoopFamily.BlockReason 调用失败", e);
                return null;
            }
        }

        /// <summary>发起婚姻 barter（机制在 CoopFamily，Coop 的客户端婚姻通道只有这一条）。</summary>
        public static void StartBarter(Hero me, Hero npc)
        {
            Type type = Resolve();
            if (type == null || me == null || npc == null)
            {
                return;
            }
            try
            {
                _startBarter.Invoke(null, new object[] { me, npc });
            }
            catch (Exception e)
            {
                LogOnce("[dlg] CoopFamily.StartBarter 调用失败", e);
            }
        }

        /// <summary>找到一个类型/方法就缓存；版本低于 <see cref="RequiredApiVersion"/> 视为不可用。</summary>
        private static Type Resolve()
        {
            if (_resolved)
            {
                return _type;
            }
            if (_failed)
            {
                return null; // 找到了但形状/版本不对：别每帧重试
            }

            try
            {
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length; i++)
                {
                    Type candidate = null;
                    try
                    {
                        candidate = assemblies[i].GetType(TypeName, false);
                    }
                    catch
                    {
                        // 动态程序集之类，跳过
                    }
                    if (candidate == null)
                    {
                        continue;
                    }

                    int version = ReadVersion(candidate);
                    if (version < RequiredApiVersion)
                    {
                        _resolved = true;
                        _failed = true;
                        Log.Warn("[dlg] CoopFamily.DialogueApi 版本过旧（v" + version
                            + " < v" + RequiredApiVersion + "），婚姻对话不注册");
                        return null;
                    }

                    MethodInfo localPlayer = candidate.GetMethod("LocalPlayer",
                        BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                    MethodInfo canOffer = candidate.GetMethod("CanOffer",
                        BindingFlags.Public | BindingFlags.Static, null,
                        new[] { typeof(Hero), typeof(Hero) }, null);
                    MethodInfo blockReason = candidate.GetMethod("BlockReason",
                        BindingFlags.Public | BindingFlags.Static, null,
                        new[] { typeof(Hero), typeof(Hero) }, null);
                    MethodInfo startBarter = candidate.GetMethod("StartBarter",
                        BindingFlags.Public | BindingFlags.Static, null,
                        new[] { typeof(Hero), typeof(Hero) }, null);

                    if (localPlayer == null || canOffer == null || blockReason == null || startBarter == null)
                    {
                        _resolved = true;
                        _failed = true;
                        Log.Warn("[dlg] CoopFamily.DialogueApi 形状对不上（方法缺失），婚姻对话不注册");
                        return null;
                    }

                    _localPlayer = localPlayer;
                    _canOffer = canOffer;
                    _blockReason = blockReason;
                    _startBarter = startBarter;
                    _type = candidate;
                    _resolved = true;
                    Log.Info("[dlg] 已接上 CoopFamily.DialogueApi v" + version);
                    return _type;
                }
            }
            catch (Exception e)
            {
                LogOnce("[dlg] 解析 CoopFamily.DialogueApi 失败", e);
            }

            // 没找到：不缓存"失败"，下次再试（对方可能还没加载）。
            return null;
        }

        private static int ReadVersion(Type type)
        {
            try
            {
                FieldInfo field = type.GetField("ApiVersion", BindingFlags.Public | BindingFlags.Static);
                if (field != null)
                {
                    object raw = field.GetRawConstantValue();
                    if (raw is int)
                    {
                        return (int)raw;
                    }
                }
            }
            catch
            {
                // 读不到就当 0
            }
            return 0;
        }

        private static void LogOnce(string message, Exception e)
        {
            if (_loggedError)
            {
                return;
            }
            _loggedError = true;
            Log.Error(message, e);
        }
    }
}
