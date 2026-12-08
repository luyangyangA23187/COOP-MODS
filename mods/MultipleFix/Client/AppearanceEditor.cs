using CoopBridge;
using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection;
using TaleWorlds.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.GauntletUI.BodyGenerator;
using TaleWorlds.ObjectSystem;
using TaleWorlds.ScreenSystem;

namespace MultipleFix
{
    /// <summary>
    /// 「改外观」的编辑器：直接复用原版 FaceGen（理发师/创建角色用的那一套）。
    ///
    /// 走的是**原版理发师那条路**：`GameStateManager` 里推一个 `BarberState`，
    /// 由原版 `GauntletBarberScreen` 负责界面/场景/缩放。不自己写 `ScreenBase`——
    /// 2026-11-29 试过自己推 `ScreenBase`，界面布局整个塌掉（字挤成一团、取景不对），
    /// 因为那套 GauntletLayer 的尺寸/焦点是 GameState 那条路替它弄好的。
    ///
    /// 但 `GauntletBarberScreen` 的构造函数把角色写死成 `Hero.MainHero.CharacterObject`
    /// （`BarberState.Character` 被忽略），所以这里补两个补丁：
    ///   1. `BodyGeneratorView` 构造函数前缀：把 `character` 换成我们正在编辑的那个人；
    ///   2. `BodyGenerator.SaveCurrentCharacter` 前缀：原版在这里写回（对 NPC 是空操作，
    ///      见 `CharacterObject.cs:474` 的 `IsPlayerCharacter` 判断），我们把
    ///      `CurrentBodyProperties` 抓下来，下一帧交给 <see cref="AppearanceSync"/>。
    ///
    /// 写回：**不放出 `Body` 阶段**（种族/性别/年龄都在那一段，改了会牵动婚姻、怀孕、装备
    /// 和 Coop 的同步），只放脸 / 眼 / 鼻 / 嘴 / 发型 / 面纹。
    /// 联机时客户端不自己写，交给服务端（见 `Client\AppearanceSync.cs`）。
    /// </summary>
    internal static class AppearanceEditor
    {
        private const string HarmonyId = "LivingCharacters.AppearanceBarber";
        private const int PendingTimeoutMs = 10000;

        private static bool _installed;
        private static bool _failed;
        private static bool _shapeWarned;

        /// <summary>正在编辑的人（推了 BarberState、还没保存/取消）。</summary>
        private static Hero _pendingHero;
        private static Action _pendingApplied;
        private static int _pendingAtTick;
        private static bool _sawBarberState;
        private static bool _nudged;

        /// <summary>完成时抓到的外观。</summary>
        private static BodyProperties _captured;
        private static bool _capturedReady;

        public static bool Installed
        {
            get { return _installed; }
        }

        // ---- 安装补丁 ----

        public static bool TryInstall()
        {
            if (Env.IsServer)
            {
                // 双端同一份 DLL（运行时按端分流）：专用服务器不加载 Gauntlet，
                // 客户端 UI 补丁一律不装，避免在服务器上白跑反射。
                return false;
            }
            if (_installed || _failed)
            {
                return _installed;
            }
            if (!MultipleFixSubModule.Cfg.AppearanceEnable)
            {
                _failed = true;
                return false;
            }

            try
            {
                ConstructorInfo viewCtor = FindViewConstructor();
                if (viewCtor == null)
                {
                    // 程序集还没加载（客户端早期 tick）或形状变了：**不能**标成永久失败，下次再来。
                    WarnOnce("[appearance] BodyGeneratorView 还没就绪（程序集未加载或构造函数形状变了），稍后重试");
                    return false;
                }
                MethodInfo save = typeof(BodyGenerator).GetMethod(
                    "SaveCurrentCharacter", BindingFlags.Instance | BindingFlags.Public);
                if (save == null)
                {
                    WarnOnce("[appearance] BodyGenerator.SaveCurrentCharacter 没找到");
                    return false;
                }

                HarmonyHandle harmony = HarmonyHost.Create(HarmonyId);
                if (harmony == null)
                {
                    // 0Harmony 还没就绪，下次 tick 再来。
                    return false;
                }

                MethodInfo viewPrefix = typeof(AppearanceEditor).GetMethod(
                    nameof(BodyGeneratorViewPrefix), BindingFlags.Static | BindingFlags.NonPublic);
                MethodInfo savePrefix = typeof(AppearanceEditor).GetMethod(
                    nameof(SaveCurrentCharacterPrefix), BindingFlags.Static | BindingFlags.NonPublic);
                if (viewPrefix == null || savePrefix == null)
                {
                    _failed = true;
                    return false;
                }

                if (!harmony.Patch(viewCtor, viewPrefix, null, null)
                    || !harmony.Patch(save, savePrefix, null, null))
                {
                    _failed = true;
                    Log.Error("[appearance] 捏脸补丁装不上", null);
                    return false;
                }

                _installed = true;
                Log.Info("[appearance] 捏脸补丁已装（BodyGeneratorView 前缀 + SaveCurrentCharacter 前缀）");
                return true;
            }
            catch (Exception e)
            {
                // 同上：可能是瞬时（程序集正在加载），退避重试，不设 _failed。
                WarnOnce("[appearance] 安装捏脸补丁失败（稍后重试）：" + e.GetType().Name + ": " + e.Message);
                return false;
            }
        }

        private static ConstructorInfo FindViewConstructor()
        {
            // 用 Type.GetType 按名解析：类型所在的 `TaleWorlds.MountAndBlade.GauntletUI.dll` 在
            // `Modules\Native\bin`，客户端早期 tick 可能还没加载；静态引用 `typeof(BodyGeneratorView)`
            // 会直接抛 FileNotFoundException。
            Type viewType = Type.GetType(
                "TaleWorlds.MountAndBlade.GauntletUI.BodyGenerator.BodyGeneratorView, TaleWorlds.MountAndBlade.GauntletUI",
                false);
            if (viewType == null)
            {
                return null;
            }
            ConstructorInfo[] ctors = viewType.GetConstructors();
            for (int i = 0; i < ctors.Length; i++)
            {
                ParameterInfo[] ps = ctors[i].GetParameters();
                // (affirmative, text, negative, text, character, openedFromMultiplayer, filter, ...)
                if (ps.Length >= 7 && ps[4].ParameterType == typeof(BasicCharacterObject))
                {
                    return ctors[i];
                }
            }
            return null;
        }

        // ---- 补丁本体 ----

        /// <summary>
        /// `BodyGeneratorView(..., BasicCharacterObject character, ...)` 的前缀：
        /// 原版理发师界面把角色写死成主英雄，这里换成我们正在编辑的人。
        /// </summary>
        private static void BodyGeneratorViewPrefix(ref BasicCharacterObject character)
        {
            Hero hero = _pendingHero;
            if (hero != null && hero.CharacterObject != null)
            {
                character = hero.CharacterObject;
            }
        }

        /// <summary>`BodyGenerator.SaveCurrentCharacter` 的前缀：完成时把外观抓下来（原版写回对 NPC 无效）。</summary>
        private static void SaveCurrentCharacterPrefix(BodyGenerator __instance)
        {
            if (_pendingHero == null || __instance == null)
            {
                return;
            }
            _captured = __instance.CurrentBodyProperties;
            _capturedReady = true;
            Log.Info("[appearance] 捏脸完成，抓到外观：" + Describe(_pendingHero));
        }

        // ---- 打开 / 收尾 ----

        public static void Open(Hero hero, Action onApplied)
        {
            if (hero == null || !MultipleFixSubModule.Cfg.AppearanceEnable)
            {
                return;
            }
            if (_pendingHero != null)
            {
                // 正常情况是「捏脸界面还开着」；异常情况是上一次没收尾（保存后没提交、界面没起来）。
                // 以前两种都只写一行日志就 return，玩家看到的就是「按钮点了没反应」，所以这里
                // 既要给提示，也要把卡住的待办自愈掉。
                if (IsBarberActive())
                {
                    Notify("捏脸界面已经开着了，直接在窗口里操作就行。");
                    return;
                }

                int busyMs = unchecked(Environment.TickCount - _pendingAtTick);
                if (busyMs <= PendingTimeoutMs)
                {
                    Log.Info("[appearance] 上一次捏脸还没收尾（" + busyMs + "ms），忽略这次请求");
                    Notify("上一次改外观还没收尾，稍等一下再点。");
                    return;
                }

                Log.Warn("[appearance] 上一次捏脸的待办超时卡住（" + busyMs + "ms），清掉后重新打开");
                ClearPending();
            }
            if (hero.IsDead)
            {
                Notify("这个人已经不在了，改不了外观。");
                return;
            }
            if (hero.CharacterObject == null)
            {
                Log.Warn("[appearance] 英雄没有 CharacterObject：" + Describe(hero));
                return;
            }
            if (Mission.Current != null)
            {
                Notify("战斗或场景里打不开捏脸界面，回到地图再试。");
                return;
            }

            if (!_installed && !TryInstall())
            {
                Notify("捏脸补丁还没装好（看日志），这次打不开。");
                return;
            }

            try
            {
                _pendingHero = hero;
                _pendingApplied = onApplied;
                _pendingAtTick = Environment.TickCount;
                _sawBarberState = false;
                _nudged = false;
                _capturedReady = false;
                _captured = default(BodyProperties);

                BarberState state = Game.Current.GameStateManager.CreateState<BarberState>(
                    new object[] { hero.CharacterObject, new AppearanceStages() });
                Game.Current.GameStateManager.PushState(state, 0);

                Log.Info("[appearance] 打开捏脸界面（原版 BarberState）：" + Describe(hero)
                    + "（race=" + hero.CharacterObject.Race + " female=" + hero.IsFemale
                    + " age=" + hero.Age.ToString("0.0") + "）");
            }
            catch (Exception e)
            {
                ClearPending();
                Log.Error("[appearance] 打开捏脸界面失败", e);
                Notify("打开捏脸界面失败，详情见 LivingCharacters.log。");
            }
        }

        /// <summary>客户端每帧调用（游戏线程）：抓到的外观在这里真正提交；取消/超时在这里收尾。</summary>
        public static void Tick()
        {
            if (_pendingHero == null)
            {
                return;
            }

            if (_capturedReady)
            {
                _capturedReady = false;
                Hero hero = _pendingHero;
                BodyProperties body = _captured;
                Action applied = _pendingApplied;
                ClearPending();
                _captured = default(BodyProperties);
                if (hero != null)
                {
                    AppearanceSync.Submit(hero, body, applied);
                }
                return;
            }

            if (IsBarberActive())
            {
                _sawBarberState = true;
                if (!_nudged && unchecked(Environment.TickCount - _pendingAtTick) > 1200)
                {
                    _nudged = true;
                    NudgePreview();
                }
                return;
            }
            if (_sawBarberState)
            {
                // 界面被关掉（取消 / ESC），没有保存。
                Log.Info("[appearance] 捏脸界面关闭（没有保存）");
                ClearPending();
                return;
            }
            if (unchecked(Environment.TickCount - _pendingAtTick) > PendingTimeoutMs)
            {
                Log.Warn("[appearance] 捏脸界面没起来（超时），清掉待办");
                ClearPending();
            }
        }

        /// <summary>理发师界面是不是当前活动状态（捏脸窗口由它托管）。异常时按「不是」处理。</summary>
        private static bool IsBarberActive()
        {
            try
            {
                GameState active = Game.Current == null || Game.Current.GameStateManager == null
                    ? null
                    : Game.Current.GameStateManager.ActiveState;
                return active is BarberState;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 捏脸界面开着时每 2 秒打一行现场信息。排查「界面能开、但 3D 人物没出来」用：
        /// 看 `character=`（是不是被我们换成了目标英雄）、`visual=`（AgentVisuals 有没有建出来）、
        /// `screen=`（顶层界面是不是理发师界面）。
        /// </summary>
        /// <summary>
        /// 界面刚开时 3D 预览常常是空的，随便拖一下滑条才出来（原版建好 AgentVisuals 后资源没进队列）。
        /// 这里替玩家"拖一下"：把队列里 entity 的资源入队，再让界面重建一次。
        /// </summary>
        private static void NudgePreview()
        {
            try
            {
                ScreenBase top = ScreenManager.TopScreen;
                if (top == null)
                {
                    return;
                }
                FieldInfo layerField = top.GetType().GetField("_facegenLayer",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                object view = layerField == null ? null : layerField.GetValue(top);
                if (view == null)
                {
                    return;
                }

                FieldInfo preparedField = view.GetType().GetField("_visualsBeingPrepared",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                object prepared = preparedField == null ? null : preparedField.GetValue(view);
                if (prepared is System.Collections.IEnumerable items)
                {
                    foreach (object item in items)
                    {
                        if (item == null)
                        {
                            continue;
                        }
                        object visuals = item.GetType().GetProperty("Key") == null
                            ? null
                            : item.GetType().GetProperty("Key").GetValue(item, null);
                        if (visuals == null)
                        {
                            continue;
                        }
                        MethodInfo getEntity = visuals.GetType().GetMethod("GetEntity", Type.EmptyTypes);
                        object entity = getEntity == null ? null : getEntity.Invoke(visuals, null);
                        if (entity == null)
                        {
                            continue;
                        }
                        MethodInfo check = entity.GetType().GetMethod("CheckResources",
                            new[] { typeof(bool), typeof(bool) });
                        if (check != null)
                        {
                            check.Invoke(entity, new object[] { true, true });
                        }
                    }
                }

                if (view is IFaceGeneratorHandler handler)
                {
                    handler.RefreshCharacterEntity();
                }
                Log.Info("[appearance] 预览还没出来，已催一次重建");
            }
            catch (Exception e)
            {
                Log.Warn("[appearance] 催预览失败：" + e.Message);
            }
        }
        private static void ClearPending()
        {
            _pendingHero = null;
            _pendingApplied = null;
            _capturedReady = false;
            _pendingAtTick = 0;
            _sawBarberState = false;
            _nudged = false;
        }

        // ---- 写回（单机兜底） ----

        /// <summary>
        /// 本地写回。**联机时不该走这里**（客户端写不会被 Coop 广播，队友看不到）——
        /// 联机走 <see cref="AppearanceSync.Submit"/>，由服务端写、Coop 自动广播回所有客户端。
        /// 这里只给单机（没装 Coop）用。
        /// </summary>
        internal static void ApplyLocal(Hero hero, BodyProperties body)
        {
            StaticBodyProperties before = hero.StaticBodyProperties;

            hero.StaticBodyProperties = body.StaticProperties;
            hero.Weight = body.Weight;
            hero.Build = body.Build;

            try
            {
                if (hero.PartyBelongedTo != null)
                {
                    hero.PartyBelongedTo.Party.SetVisualAsDirty();
                }
            }
            catch (Exception e)
            {
                Log.Warn("[appearance] 刷新部队外观失败：" + e.Message);
            }

            RefreshAgents(hero);

            try
            {
                if (ReferenceEquals(hero, Hero.MainHero))
                {
                    CampaignEventDispatcher.Instance.OnPlayerBodyPropertiesChanged();
                }
            }
            catch
            {
                // 事件派发失败不影响主流程。
            }

            Log.Info("[appearance] 外观已写回（本地）：" + Describe(hero)
                + " | faceChanged=" + (!before.Equals(body.StaticProperties))
                + " weight=" + body.Weight.ToString("0.00") + " build=" + body.Build.ToString("0.00"));
        }

        /// <summary>战场里正在跑的 agent 也要换脸，不然要等下一场战斗才看得到。</summary>
        private static void RefreshAgents(Hero hero)
        {
            if (Mission.Current == null || Mission.Current.Agents == null)
            {
                return;
            }
            try
            {
                foreach (Agent agent in Mission.Current.Agents)
                {
                    if (agent == null || agent.Character == null)
                    {
                        continue;
                    }
                    if (!ReferenceEquals(agent.Character, hero.CharacterObject))
                    {
                        continue;
                    }
                    agent.UpdateBodyProperties(hero.BodyProperties);
                    agent.EquipItemsFromSpawnEquipment(false, false, false, 0);
                }
            }
            catch (Exception e)
            {
                Log.Warn("[appearance] 刷新战场 agent 失败：" + e.Message);
            }
        }

        internal static void Notify(string text)
        {
            // 统一走中间层的提示封装（主菜单阶段自动忽略异常）。
            CoopBridge.Notify.Warn(text);
        }

        private static string Describe(Hero hero)
        {
            try
            {
                return hero.Name + "(" + hero.StringId + ")";
            }
            catch
            {
                return "<hero>";
            }
        }

        private static void WarnOnce(string message)
        {
            if (_shapeWarned)
            {
                return;
            }
            _shapeWarned = true;
            Log.Warn(message);
        }

        /// <summary>
        /// 只放出「脸」相关的阶段。发型/胡须的候选索引照原版理发师的做法，
        /// 从 `BodyPropertiesModel` 按种族/性别/年龄取（取所有文化并集，选择多一点）。
        /// </summary>
        private sealed class AppearanceStages : IFaceGeneratorCustomFilter
        {
            private static readonly FaceGeneratorStage[] Allowed =
            {
                FaceGeneratorStage.Face,
                FaceGeneratorStage.Eyes,
                FaceGeneratorStage.Nose,
                FaceGeneratorStage.Mouth,
                FaceGeneratorStage.Hair,
                FaceGeneratorStage.Taint
            };

            public FaceGeneratorStage[] GetAvailableStages()
            {
                return Allowed;
            }

            public int[] GetHaircutIndices(BasicCharacterObject character)
            {
                return Indices(character, false);
            }

            public int[] GetFacialHairIndices(BasicCharacterObject character)
            {
                return Indices(character, true);
            }

            private static int[] Indices(BasicCharacterObject character, bool beard)
            {
                List<int> all = new List<int>();
                try
                {
                    BodyPropertiesModel model = Campaign.Current == null
                        ? null
                        : Campaign.Current.Models.BodyPropertiesModel;
                    if (model != null && character != null)
                    {
                        int race = character.Race;
                        int gender = character.IsFemale ? 1 : 0;
                        float age = character.Age;
                        List<CultureObject> cultures = MBObjectManager.Instance.GetObjectTypeList<CultureObject>();
                        for (int i = 0; i < cultures.Count; i++)
                        {
                            int[] part = beard
                                ? model.GetBeardIndicesForCulture(race, gender, age, cultures[i])
                                : model.GetHairIndicesForCulture(race, gender, age, cultures[i]);
                            if (part != null && part.Length > 0)
                            {
                                all.AddRange(part);
                            }
                        }
                    }
                }
                catch (Exception e)
                {
                    Log.Warn("[appearance] 取发型候选失败：" + e.Message);
                }

                List<int> unique = new List<int>(all.Count);
                HashSet<int> seen = new HashSet<int>();
                for (int i = 0; i < all.Count; i++)
                {
                    if (seen.Add(all[i]))
                    {
                        unique.Add(all[i]);
                    }
                }
                return unique.ToArray();
            }
        }
    }
}
