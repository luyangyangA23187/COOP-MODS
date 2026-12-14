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
    /// <summary>GauntletBarberScreen 必须由 BarberState 托管且写死主英雄；自推 ScreenBase 会坏布局，NPC 写回为空操作。
    /// 必须用 BodyGeneratorView 前缀换人、SaveCurrentCharacter 前缀抓 CurrentBodyProperties；Body 阶段不能开放，会牵动婚姻、怀孕、装备与 Coop。</summary>
    internal static class AppearanceEditor
    {
        private const string HarmonyId = "LivingCharacters.AppearanceBarber";
        private const int PendingTimeoutMs = 10000;

        private static bool _installed;
        private static bool _failed;
        private static bool _shapeWarned;

        private static Hero _pendingHero;
        private static Action _pendingApplied;
        private static int _pendingAtTick;
        private static bool _sawBarberState;
        private static bool _nudged;

        private static BodyProperties _captured;
        private static bool _capturedReady;

        public static bool Installed
        {
            get { return _installed; }
        }

        internal static void ResetSession()
        {
            _pendingHero = null;
            _pendingApplied = null;
            _pendingAtTick = 0;
            _sawBarberState = false;
            _nudged = false;
            _captured = default(BodyProperties);
            _capturedReady = false;
        }

        public static bool TryInstall()
        {
            if (Env.IsServer)
            {
                // 专用服务器不加载 Gauntlet，客户端 UI 补丁一律不装。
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
                    // 程序集未加载或形状变了：不能标成永久失败，下次再来。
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

                MethodInfo coopPostfix = FindCoopBarberPostfix();
                if (coopPostfix != null)
                {
                    MethodInfo suppressPrefix = typeof(AppearanceEditor).GetMethod(
                        nameof(SuppressCoopBarberPostfix), BindingFlags.Static | BindingFlags.NonPublic);
                    if (suppressPrefix != null && harmony.Patch(coopPostfix, suppressPrefix, null, null))
                    {
                        Log.Info("[appearance] 已拦截 Coop 理发师 Postfix（改外观期间不覆写主角）");
                    }
                    else
                    {
                        Log.Warn("[appearance] 拦截 Coop 理发师 Postfix 失败");
                    }
                }

                _installed = true;
                Log.Info("[appearance] 捏脸补丁已装（BodyGeneratorView 前缀 + SaveCurrentCharacter 前缀）");
                return true;
            }
            catch (Exception e)
            {
                WarnOnce("[appearance] 安装捏脸补丁失败（稍后重试）：" + e.GetType().Name + ": " + e.Message);
                return false;
            }
        }

        private static ConstructorInfo FindViewConstructor()
        {
            // 用 Type.GetType 按名解析：静态引用 `typeof(BodyGeneratorView)` 在 GauntletUI.dll 未加载时会抛 FileNotFoundException。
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

        private static void BodyGeneratorViewPrefix(ref BasicCharacterObject character)
        {
            Hero hero = _pendingHero;
            if (hero != null && hero.CharacterObject != null)
            {
                character = hero.CharacterObject;
            }
        }

        private static MethodInfo FindCoopBarberPostfix()
        {
            Type patchesType = Type.GetType(
                "GameInterface.Services.Barbers.Patches.BodyGeneratorPatches, GameInterface",
                false);
            if (patchesType == null)
            {
                Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < loaded.Length; i++)
                {
                    if (string.Equals(loaded[i].GetName().Name, "GameInterface", StringComparison.OrdinalIgnoreCase))
                    {
                        patchesType = loaded[i].GetType(
                            "GameInterface.Services.Barbers.Patches.BodyGeneratorPatches",
                            false);
                        break;
                    }
                }
            }
            if (patchesType == null)
            {
                return null;
            }
            return patchesType.GetMethod(
                "SaveCurrentCharacterPostfix",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        }

        private static bool SuppressCoopBarberPostfix()
        {
            return _pendingHero == null;
        }

        private static bool SaveCurrentCharacterPrefix(BodyGenerator __instance)
        {
            if (_pendingHero == null || __instance == null)
            {
                return true;
            }
            _captured = __instance.CurrentBodyProperties;
            _capturedReady = true;
            Log.Info("[appearance] 捏脸完成，抓到外观：" + Describe(_pendingHero));
            return false;
        }

        public static void Open(Hero hero, Action onApplied)
        {
            if (hero == null || !MultipleFixSubModule.Cfg.AppearanceEnable)
            {
                return;
            }
            if (_pendingHero != null)
            {
                // 界面还开着就只提示；上一次没收尾时要自愈，否则玩家只看到「按钮点了没反应」。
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

        /// <summary>界面刚开时 3D 预览常是空的（原版建好 AgentVisuals 后资源没进队列），这里替玩家入队资源并让界面重建一次。</summary>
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

        /// <summary>客户端写外观不会被 Coop 广播，联机必须走 AppearanceSync.Submit。</summary>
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
                // ignore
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
