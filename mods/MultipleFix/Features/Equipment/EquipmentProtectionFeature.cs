using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Inventory;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace MultipleFix
{
    /// <summary>
    /// 装备防吞：修正 COOP 背包里的旧装备基线，在整包覆盖前拦住异常空槽；
    /// 服务端实际拦截后把该英雄的权威装备推回客户端，并观察真实槽位做最终守恒。
    ///
    /// 为什么不能靠逐槽补发（2026-12-06 实测）：
    ///   · Coop 的 EquipmentCollectionPatches 只把 `_itemSlots[index] = value` 的 stelem.ref 换掉；
    ///   · Equipment.set_Item(int, EquipmentElement) 编译出来是 stelem.any（0xA4），拦不到；
    ///   · 所以 AddEquipmentToSlotWithoutAgent 只改本地内存，不发任何网络消息
    ///     （服务端日志里 ItemSlotsArrayUpdated / NetworkUpdateItemSlots 全程为 0 条）。
    ///
    /// 推送分两条，客户端谁先到谁生效（两条都落日志，便于实机对账）：
    ///   · ① Coop 原生整包 UpdateEquipmentClients：由 Coop 自己的客户端处理器落盘；
    ///   · ② 自研文档 equip.auth：客户端直接写 `_itemSlots`（见 EquipmentAuthoritySync）。
    /// 之所以要第二条：01:11–01:12 的实机里 ① 的日志是 `结果=已发送`、包统计也真有 6 包 25KB，
    /// 但客户端下一次整包仍然缺 0–5 槽，而客户端 Coop Serilog 是空的，① 在哪一步失败不可见。
    /// </summary>
    internal sealed class EquipmentProtectionFeature : ModFeature
    {
        private const string HarmonyId = "MultipleFix.EquipmentProtection";
        private const string InventoryRefresherType =
            "GameInterface.Services.Inventory.Interfaces.InventoryScreenRosterRefresher";
        private const string InventoryLogicType =
            "GameInterface.Services.Inventory.Interfaces.InventoryLogicInterface";
        private const string EquipmentDataType = "EquipmentData"; // 全局命名空间，见 Coop 的 Data\EquipmentData.cs
        private const string UpdateEquipmentClientsType =
            "GameInterface.Services.Inventory.Messages.UpdateEquipmentClients";
        private const string ObjectManagerType = "GameInterface.Services.ObjectManager.IObjectManager";
        private const int OccupancyScanMilliseconds = 200;

        private static bool _installed;
        private static bool _baselineInstalled;
        private static bool _packetInstalled;
        private static DateTime _nextOccupancyScan = DateTime.MinValue;
        private static bool _occupancyStarted;

        private sealed class HeroOccupancy
        {
            public readonly Equipment[] Sets = new Equipment[3];
            public readonly EquipmentElement[][] Slots = new EquipmentElement[3][];

            public HeroOccupancy()
            {
                for (int kind = 0; kind < Slots.Length; kind++)
                {
                    Slots[kind] = new EquipmentElement[Equipment.EquipmentSlotLength];
                }
            }
        }

        private static readonly Dictionary<string, HeroOccupancy> Occupancy =
            new Dictionary<string, HeroOccupancy>(StringComparer.Ordinal);

        /// <summary>异常整包被拦截后，下一帧需要向客户端广播权威整包的英雄；只在事件发生时使用。</summary>
        private static readonly HashSet<string> AuthorityReasserts =
            new HashSet<string>(StringComparer.Ordinal);

        // 用以构造 Coop 原生 UpdateEquipmentClients 的反射缓存；Coop 类型在启动早期可能还解析不到，
        // 失败后不置 _coopTypesResolved，下次事件再试。
        private static bool _coopTypesResolved;
        private static Type _equipmentDataType;
        private static ConstructorInfo _equipmentDataConstructor;
        private static Type _updateEquipmentClientsType;
        private static ConstructorInfo _updateEquipmentClientsConstructor;
        private static Type _characterEquipmentsDictionaryType;
        private static MethodInfo _tryGetObjectId;
        private static object _objectManager;

        public override string Id
        {
            get { return "equipment-protection"; }
        }

        public override bool IsEnabled(Config cfg)
        {
            return true;
        }

        public override bool WaitsForLateAssembly
        {
            get { return true; }
        }

        public override bool TryEnable()
        {
            if (_installed)
            {
                return true;
            }

            // 与补丁是否挂上无关：文档通道自己两端注册，客户端应用不依赖 Harmony。
            EquipmentAuthoritySync.Install();

            try
            {
                HarmonyHandle harmony = HarmonyHost.Create(HarmonyId);
                if (harmony == null)
                {
                    return false;
                }

                if (!_baselineInstalled)
                {
                    Type owner = CoopReflect.FindType(InventoryRefresherType, "GameInterface");
                    MethodInfo target = CoopReflect.Method(owner, "RestoreInventoryBackup",
                        typeof(InventoryLogic));
                    MethodInfo postfix = CoopReflect.Method(typeof(EquipmentProtectionFeature),
                        nameof(AfterInventoryBackupRestore));
                    _baselineInstalled = target != null && postfix != null
                        && harmony.Patch(target, null, postfix);
                    if (_baselineInstalled)
                    {
                        Log.Info("[equip] COOP 背包装备基线同步已挂上（RestoreInventoryBackup 后置）");
                    }
                }

                if (!_packetInstalled)
                {
                    Type owner = CoopReflect.FindType(InventoryLogicType, "GameInterface");
                    MethodInfo target = CoopReflect.Method(owner, "UpdateEquipmentWithData",
                        typeof(MobileParty), typeof(Dictionary<CharacterObject, Equipment[]>), typeof(Hero));
                    MethodInfo prefix = CoopReflect.Method(typeof(EquipmentProtectionFeature),
                        nameof(BeforeEquipmentPacket));
                    _packetInstalled = target != null && prefix != null
                        && harmony.Patch(target, prefix, null);
                    if (_packetInstalled)
                    {
                        Log.Info("[equip] COOP 整包异常清槽拦截已挂上（UpdateEquipmentWithData 前置）");
                    }
                }

                _installed = _baselineInstalled && _packetInstalled;
                return _installed;
            }
            catch (Exception e)
            {
                Log.Warn("[equip] 装备防吞补丁暂未装上："
                    + e.GetType().Name + ": " + e.Message);
                return false;
            }
        }

        public override void OnApplicationTick()
        {
            Tick();
        }

        /// <summary>
        /// COOP 开背包时保存全队装备，后续却只更新物品栏基线。RestoreInventoryBackup 把旧基线
        /// 装回 logic 后、Reset 前，把两份装备基线同步成当前真实装备，避免 Reset 用旧空槽覆盖现场。
        /// 直接写基线数组，不经过装备公共写入口，因此不会额外产生网络消息。
        /// </summary>
        private static void AfterInventoryBackupRestore(InventoryLogic logic)
        {
            try
            {
                if (logic == null)
                {
                    return;
                }

                RefreshSnapshot(logic, "_partyInitialEquipment");
                RefreshSnapshot(logic, "_otherPartyInitialEquipment");
            }
            catch (Exception e)
            {
                Log.Warn("[equip] 背包装备基线同步失败："
                    + e.GetType().Name + ": " + e.Message);
            }
        }

        private static void RefreshSnapshot(InventoryLogic logic, string fieldName)
        {
            Dictionary<CharacterObject, Equipment[]> snapshot = ResetSnapshot(logic, fieldName);
            if (snapshot == null)
            {
                return;
            }

            foreach (KeyValuePair<CharacterObject, Equipment[]> pair in snapshot)
            {
                if (pair.Key == null || pair.Value == null)
                {
                    continue;
                }
                CopyLiveToSnapshot(pair.Value, LiveSets(pair.Key));
            }
        }

        private static Dictionary<CharacterObject, Equipment[]> ResetSnapshot(
            InventoryLogic logic, string fieldName)
        {
            object partyEquipment = CoopReflect.Field(logic, fieldName);
            if (partyEquipment == null)
            {
                return null;
            }

            PropertyInfo property = partyEquipment.GetType().GetProperty("CharacterEquipments",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return property == null ? null
                : property.GetValue(partyEquipment, null) as Dictionary<CharacterObject, Equipment[]>;
        }

        private static Equipment[] LiveSets(CharacterObject character)
        {
            return new[]
            {
                character.FirstBattleEquipment,
                character.FirstCivilianEquipment,
                character.FirstStealthEquipment
            };
        }

        private static void CopyLiveToSnapshot(Equipment[] target, Equipment[] live)
        {
            int kinds = Math.Min(live.Length, target.Length);
            for (int kind = 0; kind < kinds; kind++)
            {
                EquipmentElement[] targetSlots = target[kind] == null ? null
                    : CoopReflect.Field(target[kind], "_itemSlots") as EquipmentElement[];
                if (targetSlots == null || live[kind] == null)
                {
                    continue;
                }

                int slots = Math.Min(Equipment.EquipmentSlotLength, targetSlots.Length);
                for (int slot = 0; slot < slots; slot++)
                {
                    targetSlots[slot] = live[kind].GetEquipmentFromSlot((EquipmentIndex)slot);
                }
            }
        }

        /// <summary>
        /// Coop 的交易完成消息会在双端调用这里，随后原方法逐槽直接覆盖三套装备。
        /// 两个调用侧都已切到游戏线程；这里只修正即将被应用的数据，不写真实装备。
        /// </summary>
        private static void BeforeEquipmentPacket(
            Dictionary<CharacterObject, Equipment[]> characterEquipments)
        {
            if (characterEquipments == null)
            {
                return;
            }

            try
            {
                foreach (KeyValuePair<CharacterObject, Equipment[]> pair in characterEquipments)
                {
                    if (pair.Key == null || pair.Value == null)
                    {
                        continue;
                    }
                    Hero hero = pair.Key.HeroObject;
                    int kept = ConserveIncomingEquipment(hero, LiveSets(pair.Key), pair.Value);
                    if (Env.IsServer && kept > 0 && hero != null && !string.IsNullOrEmpty(hero.StringId))
                    {
                        // 前置只能修正服务端即将应用的数据。Coop 在同一个处理器里紧跟着广播的是
                        // 客户端发来的原始整包（不含我们改的数组），所以下一帧补发一条内容正确的整包。
                        AuthorityReasserts.Add(hero.StringId);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("[equip] 整包异常清槽拦截失败："
                    + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>返回拦截的槽数；正常卸装和非空替换保持整包数据原样。</summary>
        internal static int ConserveIncomingEquipment(
            Hero hero, Equipment[] live, Equipment[] incoming)
        {
            int kept = 0;
            if (live == null || incoming == null)
            {
                return kept;
            }

            for (int i = 0; i < incoming.Length; i++)
            {
                Equipment source = incoming[i];
                if (source == null)
                {
                    continue;
                }

                int kind = EquipmentKind(source.ItemEquipmentType);
                if (kind < 0 || kind >= live.Length || live[kind] == null)
                {
                    continue;
                }

                EquipmentElement[] sourceSlots = CoopReflect.Field(source, "_itemSlots")
                    as EquipmentElement[];
                if (sourceSlots == null)
                {
                    continue;
                }

                Equipment target = live[kind];
                int slots = Math.Min(Equipment.EquipmentSlotLength, sourceSlots.Length);
                for (int slot = 0; slot < slots; slot++)
                {
                    EquipmentElement previous = target.GetEquipmentFromSlot((EquipmentIndex)slot);
                    EquipmentElement actual = sourceSlots[slot];
                    if (EquipmentSpec.SameElement(previous, actual))
                    {
                        continue;
                    }

                    bool itemInBag = previous.Item != null && actual.Item == null
                        && EquipmentServer.ItemInBag(hero, previous);
                    if (!ShouldRestoreClearedSlot(previous.Item != null, actual.Item != null, itemInBag))
                    {
                        continue;
                    }

                    sourceSlots[slot] = previous;
                    kept++;
                    Log.Warn("[equip] 已拦截整包异常清槽：英雄="
                        + (hero == null ? "<未知>" : hero.Name + "(" + hero.StringId + ")")
                        + " kind=" + kind + " slot=" + slot + " 物品=" + ElementId(previous));
                }
            }
            return kept;
        }

        private static int EquipmentKind(Equipment.EquipmentType type)
        {
            switch (type)
            {
                case Equipment.EquipmentType.Battle:
                    return 0;
                case Equipment.EquipmentType.Civilian:
                    return 1;
                case Equipment.EquipmentType.Stealth:
                    return 2;
                default:
                    return -1;
            }
        }

        /// <summary>
        /// 在异常整包处理完后补发一次服务端现状：本地原值重写占用槽（只影响服务端内存），
        /// 再构造一条 Coop 原生 UpdateEquipmentClients 广播给客户端。
        /// 不做「比较后跳过」：Coop 的逐槽差分对结构体数组根本不生效，靠差分等于不补发。
        /// </summary>
        private static void ProcessAuthorityReasserts()
        {
            if (AuthorityReasserts.Count == 0)
            {
                return;
            }

            List<string> pending = new List<string>(AuthorityReasserts);
            AuthorityReasserts.Clear();
            for (int i = 0; i < pending.Count; i++)
            {
                string heroId = pending[i];
                Hero hero = HeroLookup.Find(heroId);
                if (hero == null || hero.IsDead || hero.CharacterObject == null)
                {
                    continue;
                }

                try
                {
                    int count = ReassertOccupiedSlots(LiveSets(hero.CharacterObject));
                    if (count > 0 && hero.PartyBelongedTo != null)
                    {
                        hero.PartyBelongedTo.Party.SetVisualAsDirty();
                    }
                    Log.Info("[equip] 异常整包后已触发权威槽位补发：英雄=" + hero.Name
                        + "(" + heroId + ") 占用槽=" + count);

                    // 真正能被客户端收到的只有这条整包消息；逐槽写入不会产生网络消息。
                    BroadcastAuthoritativeEquipment(hero);
                }
                catch (Exception e)
                {
                    Log.Warn("[equip] 权威槽位补发失败：英雄=" + heroId + " "
                        + e.GetType().Name + ": " + e.Message);
                }
            }
        }

        /// <summary>
        /// 原值重写当前占用槽，返回写入数；离线自检直接覆盖这个入口。
        /// 注意它只改服务端本地内存：Coop 的逐槽补丁拦不到 stelem.any，这里不会产生网络消息。
        /// </summary>
        internal static int ReassertOccupiedSlots(Equipment[] live)
        {
            int count = 0;
            if (live == null)
            {
                return count;
            }

            for (int kind = 0; kind < live.Length; kind++)
            {
                Equipment target = live[kind];
                if (target == null)
                {
                    continue;
                }
                for (int slot = 0; slot < Equipment.EquipmentSlotLength; slot++)
                {
                    EquipmentElement current = target.GetEquipmentFromSlot((EquipmentIndex)slot);
                    if (current.Item == null)
                    {
                        continue;
                    }
                    target.AddEquipmentToSlotWithoutAgent((EquipmentIndex)slot, current);
                    count++;
                }
            }
            return count;
        }

        /// <summary>
        /// 把该英雄三套权威装备推给客户端：先用 Coop 自己的 UpdateEquipmentClients 消息
        /// （客户端由 Coop 的 Handle_UpdateEquipmentClients 在游戏线程落盘，与原始整包同一条
        /// reliable-ordered 通道，下一帧发送即可排在原始空包之后），再发一份自研文档兜底。
        /// </summary>
        internal static bool BroadcastAuthoritativeEquipment(Hero hero)
        {
            return BroadcastAuthoritativeEquipment(hero, "异常整包");
        }

        /// <summary>
        /// 带来源标签的推送入口：异常整包补发用「异常整包」，正常 equip.set 用「equip.set」。
        /// 两条通道共用这里算好的 live 装备，日志里保留来源方便对账。
        /// </summary>
        internal static bool BroadcastAuthoritativeEquipment(Hero hero, string cause)
        {
            if (!Env.IsServer || hero == null || hero.CharacterObject == null)
            {
                return false;
            }

            MobileParty party = hero.PartyBelongedTo;
            if (party == null)
            {
                return false;
            }

            if (!EnsureCoopTypes())
            {
                return false;
            }

            try
            {
                string heroId = ObjectId(hero);
                string partyId = ObjectId(party);
                if (string.IsNullOrEmpty(heroId) || string.IsNullOrEmpty(partyId))
                {
                    Log.Warn("[equip] 权威整包跳过：找不到 Coop 网络 id 英雄="
                        + hero.StringId + " heroId=" + (heroId ?? "<null>")
                        + " partyId=" + (partyId ?? "<null>"));
                    return false;
                }

                Equipment[] sets = LiveSets(hero.CharacterObject);
                Array package = Array.CreateInstance(_equipmentDataType, sets.Length);
                for (int kind = 0; kind < sets.Length; kind++)
                {
                    Equipment set = sets[kind];
                    EquipmentElement[] slots = set == null ? null
                        : CoopReflect.Field(set, "_itemSlots") as EquipmentElement[];
                    if (slots == null)
                    {
                        Log.Warn("[equip] 权威整包跳过：拿不到槽位数组 kind=" + kind);
                        return false;
                    }
                    package.SetValue(
                        _equipmentDataConstructor.Invoke(new object[] { set.ItemEquipmentType, slots }),
                        kind);
                }

                IDictionary equipments =
                    (IDictionary)Activator.CreateInstance(_characterEquipmentsDictionaryType);
                equipments[heroId] = package;
                object message = _updateEquipmentClientsConstructor.Invoke(
                    new object[] { equipments, partyId, heroId });
                if (!_updateEquipmentClientsType.IsInstanceOfType(message))
                {
                    Log.Warn("[equip] 权威整包跳过：构造出的消息类型不符");
                    return false;
                }
                bool sent = CoopNet.TrySendAll(message);
                Log.Info("[equip] 已向客户端广播权威整包：英雄=" + hero.Name + "(" + heroId
                    + ") 队伍=" + partyId + " 来源=" + (cause ?? "unknown") + " 结果="
                    + (sent ? "已发送" : "失败：" + (CoopNet.LastError ?? "unknown")));

                // 实机（01:11–01:12）证明 Coop 原生整包到不了客户端：我们这边包统计里明明发了
                // 25KB/6 包，客户端下一次整包仍是空的，而客户端 Serilog 为空、拿不到失败证据。
                // 所以再走一条自己两端都能落日志的文档通道；两条并存，谁先成功都能救回来。
                EquipmentAuthoritySync.Publish(hero.StringId, sets, cause);
                return sent;
            }
            catch (Exception e)
            {
                Log.Warn("[equip] 权威整包广播失败：英雄=" + hero.StringId + " "
                    + e.GetType().Name + ": " + e.Message);
                return false;
            }
        }

        private static bool EnsureCoopTypes()
        {
            if (_coopTypesResolved)
            {
                return true;
            }

            Type equipmentData = CoopReflect.FindType(EquipmentDataType, "GameInterface");
            Type updateClients = CoopReflect.FindType(UpdateEquipmentClientsType, "GameInterface");
            Type objectManager = CoopReflect.FindType(ObjectManagerType, "GameInterface");
            if (equipmentData == null || updateClients == null || objectManager == null)
            {
                Log.Warn("[equip] 权威整包跳过：找不到 Coop 类型（EquipmentData="
                    + (equipmentData != null) + " UpdateEquipmentClients=" + (updateClients != null)
                    + " IObjectManager=" + (objectManager != null) + "）");
                return false;
            }

            ConstructorInfo equipmentDataConstructor = equipmentData.GetConstructor(new[]
            {
                typeof(Equipment.EquipmentType), typeof(EquipmentElement[])
            });
            ConstructorInfo updateClientsConstructor = updateClients.GetConstructor(new[]
            {
                typeof(Dictionary<,>).MakeGenericType(typeof(string), equipmentData.MakeArrayType()),
                typeof(string), typeof(string)
            });
            MethodInfo tryGetId = objectManager.GetMethod("TryGetId", new[]
            {
                typeof(object), typeof(string).MakeByRefType()
            });
            if (equipmentDataConstructor == null || updateClientsConstructor == null
                || tryGetId == null)
            {
                Log.Warn("[equip] 权威整包跳过：Coop 类型形状对不上（构造器或 TryGetId 找不到）");
                return false;
            }

            object manager = CoopNet.Resolve(ObjectManagerType);
            if (manager == null)
            {
                return false;
            }

            _equipmentDataType = equipmentData;
            _equipmentDataConstructor = equipmentDataConstructor;
            _updateEquipmentClientsType = updateClients;
            _updateEquipmentClientsConstructor = updateClientsConstructor;
            _characterEquipmentsDictionaryType =
                typeof(Dictionary<,>).MakeGenericType(typeof(string), equipmentData.MakeArrayType());
            _tryGetObjectId = tryGetId;
            _objectManager = manager;
            _coopTypesResolved = true;
            return true;
        }

        private static string ObjectId(object target)
        {
            if (target == null || _tryGetObjectId == null || _objectManager == null)
            {
                return null;
            }

            try
            {
                object[] args = { target, null };
                object ok = _tryGetObjectId.Invoke(_objectManager, args);
                return ok is bool && (bool)ok ? args[1] as string : null;
            }
            catch (Exception e)
            {
                Log.Warn("[equip] 取 Coop 网络 id 失败：" + target.GetType().Name + " "
                    + e.GetType().Name + ": " + (e.InnerException ?? e).Message);
                return null;
            }
        }

        /// <summary>服务端最终兜底只认一种异常：非空变空，并且旧物没有回到部队背包。</summary>
        private static void Tick()
        {
            if (Env.IsClient)
            {
                // 客户端不跑服务端守恒，但要在这里补放战役未就绪时暂存的权威装备文档。
                EquipmentAuthoritySync.Tick();
                return;
            }

            if (!Env.IsServer || !_installed || Campaign.Current == null
                || MobileParty.All == null || MobileParty.All.Count == 0)
            {
                return;
            }

            // 必须在整包处理后的下一帧执行，使补发的权威整包排在原始整包之后（同一 reliable-ordered 通道）。
            ProcessAuthorityReasserts();

            DateTime now = DateTime.UtcNow;
            if (now < _nextOccupancyScan)
            {
                return;
            }
            _nextOccupancyScan = now.AddMilliseconds(OccupancyScanMilliseconds);
            ConserveOccupiedSlots();
        }

        private static void ConserveOccupiedSlots()
        {
            IEnumerable<Hero> heroes = Hero.AllAliveHeroes;
            if (heroes == null)
            {
                return;
            }

            HashSet<string> active = new HashSet<string>(StringComparer.Ordinal);
            int guardedHeroes = 0;
            foreach (Hero hero in heroes)
            {
                if (hero == null || hero.IsDead || hero.IsPrisoner || hero.CharacterObject == null
                    || hero.PartyBelongedTo == null || string.IsNullOrEmpty(hero.StringId))
                {
                    continue;
                }

                active.Add(hero.StringId);
                try
                {
                    HeroOccupancy occupancy;
                    if (!Occupancy.TryGetValue(hero.StringId, out occupancy))
                    {
                        occupancy = new HeroOccupancy();
                        Occupancy.Add(hero.StringId, occupancy);
                    }
                    ConserveHeroOccupancy(hero, occupancy);
                    guardedHeroes++;
                }
                catch (Exception e)
                {
                    Log.Warn("[equip] 槽位守恒跳过一名英雄：" + hero.StringId + " "
                        + e.GetType().Name + ": " + e.Message);
                }
            }

            RemoveStaleOccupancy(active);
            if (!_occupancyStarted)
            {
                _occupancyStarted = true;
                Log.Info("[equip] 服务端真实槽位守恒已启动：存活、在队、非俘虏英雄="
                    + guardedHeroes + "，扫描间隔=" + OccupancyScanMilliseconds + "ms");
            }
        }

        private static void RemoveStaleOccupancy(HashSet<string> active)
        {
            if (Occupancy.Count <= active.Count)
            {
                return;
            }

            List<string> stale = null;
            foreach (string heroId in Occupancy.Keys)
            {
                if (!active.Contains(heroId))
                {
                    if (stale == null)
                    {
                        stale = new List<string>();
                    }
                    stale.Add(heroId);
                }
            }
            if (stale == null)
            {
                return;
            }
            for (int i = 0; i < stale.Count; i++)
            {
                Occupancy.Remove(stale[i]);
            }
        }

        private static void ConserveHeroOccupancy(Hero hero, HeroOccupancy occupancy)
        {
            Equipment[] live = LiveSets(hero.CharacterObject);
            bool visualsDirty = false;
            int kinds = Math.Min(live.Length, occupancy.Sets.Length);
            for (int kind = 0; kind < kinds; kind++)
            {
                Equipment target = live[kind];
                if (target == null)
                {
                    occupancy.Sets[kind] = null;
                    Array.Clear(occupancy.Slots[kind], 0, occupancy.Slots[kind].Length);
                    continue;
                }

                if (!ReferenceEquals(occupancy.Sets[kind], target))
                {
                    occupancy.Sets[kind] = target;
                    for (int slot = 0; slot < Equipment.EquipmentSlotLength; slot++)
                    {
                        occupancy.Slots[kind][slot] = target.GetEquipmentFromSlot((EquipmentIndex)slot);
                    }
                    continue;
                }

                for (int slot = 0; slot < Equipment.EquipmentSlotLength; slot++)
                {
                    EquipmentElement previous = occupancy.Slots[kind][slot];
                    EquipmentElement actual = target.GetEquipmentFromSlot((EquipmentIndex)slot);
                    if (EquipmentSpec.SameElement(previous, actual))
                    {
                        continue;
                    }

                    bool itemInBag = previous.Item != null && actual.Item == null
                        && EquipmentServer.ItemInBag(hero, previous);
                    if (!ShouldRestoreClearedSlot(previous.Item != null, actual.Item != null, itemInBag))
                    {
                        occupancy.Slots[kind][slot] = actual;
                        continue;
                    }

                    target.AddEquipmentToSlotWithoutAgent((EquipmentIndex)slot, previous);
                    EquipmentElement repaired = target.GetEquipmentFromSlot((EquipmentIndex)slot);
                    bool success = EquipmentSpec.SameElement(repaired, previous);
                    visualsDirty |= success;
                    Log.Warn("[equip] 异常清槽已按真实占用恢复：英雄=" + hero.Name + "("
                        + hero.StringId + ") kind=" + kind + " slot=" + slot
                        + " 物品=" + ElementId(previous) + " 成功=" + success);
                    // 补写失败时保留 previous，下一轮继续尝试。
                }
            }

            if (visualsDirty && hero.PartyBelongedTo != null)
            {
                hero.PartyBelongedTo.Party.SetVisualAsDirty();
            }
        }

        internal static void ResetSession()
        {
            Occupancy.Clear();
            AuthorityReasserts.Clear();
            _nextOccupancyScan = DateTime.MinValue;
            _occupancyStarted = false;

            // Coop 每个会话重建容器，旧的 IObjectManager 已经是死对象；类型定义可以继续用。
            _objectManager = null;
            _coopTypesResolved = false;
            _tryGetObjectId = null;
        }

        private static string ElementId(EquipmentElement element)
        {
            if (element.Item == null)
            {
                return "<空>";
            }
            return element.Item.StringId + (element.ItemModifier == null
                ? string.Empty : "~" + element.ItemModifier.StringId);
        }

        /// <summary>纯规则入口供离线自检；正常卸装、原空槽和非空替换都必须放行。</summary>
        internal static bool ShouldRestoreClearedSlot(bool oldOccupied, bool newOccupied, bool itemInBag)
        {
            return oldOccupied && !newOccupied && !itemInBag;
        }
    }
}
