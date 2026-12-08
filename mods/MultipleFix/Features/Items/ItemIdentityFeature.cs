using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using CoopBridge;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace MultipleFix
{
    /// <summary>
    /// 「同一件东西在两端必须是同一个对象」修补（默认开，没有配置键）。
    ///
    /// 症状（2026-11-29 实测）：
    ///   · 附魔台服务端回执"成功"，客户端背包里那件装备还是旧词缀；
    ///   · 服务端把英雄换下来的装备还回背包 / 把换上去的从背包扣掉，客户端**数量一点没动**；
    ///   · 装备覆盖的槽位对了，但背包里那件东西还在。
    ///
    /// 机理：`ItemRoster.FindIndexOfElement` 用 `EquipmentElement.IsEqualTo` 找行，
    /// 而 `IsEqualTo` 比的是 `ItemObject` / `ItemModifier` 的**对象引用**（不是 StringId）。
    /// 只要手里那个 `ItemModifier` 不是 `MBObjectManager` 里的那一个，
    /// `AddToCounts(元素, -1)` 就找不到行 → 原版直接 `return -1`（`Debug.FailedAssert` 那一条），
    /// 什么也不会发生；加的那一半会新开一行，看起来就是"旧的那件没变、附魔没成功"。
    ///
    /// 这种"冒名对象"是 Coop 自己造的：`ItemModifierSurrogate` 反序列化时**不带 StringId、
    /// 也不带 modifier 组**，直接 `new ItemModifier()` 再逐字段赋值。而 `ItemModifier` 的无参
    /// 构造器在服务端被自动注册挂了钩子，构造器返回前 `StringId` 就被写成 `Created_N`。
    ///
    /// 两条修补：
    ///   1. `ItemModifierSurrogate.op_Implicit(surrogate) → ItemModifier` **前置**：
    ///      按「名字 + 全部数值」先找正版，找到就直接返回它、根本不 `new`，冒名对象也就不注册。
    ///      （原先是后置 + 「StringId 非空就跳过」，而服务端构造器早已把 StringId 写好，
    ///      等于在最需要归一的那一端恒定空跑；客户端反而因为不注册而能生效。）
    ///   2. `ItemRoster.AddToCounts(EquipmentElement, int)` 前置：
    ///      把参数里的 item / modifier 归一成正版（按物品的 `ItemModifierGroup` 优先匹配），
    ///      让原版 `FindIndexOfElement` 的引用比较能对上。
    ///
    /// **歧义就不归并。** AffixLoot 生成的词缀是「同名词缀 × 多个物品组」
    /// （`al_sharp_r1_sword` / `al_sharp_r1_axe` 名字和数值完全一样，只差 `modifier_group`），
    /// 而 surrogate 不带组。按「名字 + 数值」硬拼会随机挑一个组，等于把剑的词缀换成斧的。
    /// 所以这里分两级：① 带组的精确键；② 不带组但**只有一个候选**时才用。
    /// 有歧义就原样放行（最坏等于没打这个补丁，但绝不把东西改成另一个）。
    /// </summary>
    internal sealed class ItemIdentityFeature : ModFeature
    {
        private const string HarmonyId = "MultipleFix.ItemIdentity";

        private static bool _installed;
        private static bool _failed;
        private static bool _surrogatePatched;
        private static bool _addToCountsPatched;

        /// <summary>`组|名字|数值` → 正版。</summary>
        private static readonly Dictionary<string, ItemModifier> Exact =
            new Dictionary<string, ItemModifier>(StringComparer.Ordinal);

        /// <summary>`名字|数值` → 正版（只收唯一候选）。</summary>
        private static readonly Dictionary<string, ItemModifier> Loose =
            new Dictionary<string, ItemModifier>(StringComparer.Ordinal);

        /// <summary>`名字|数值` 出现过多个不同对象的键（有歧义，不许归并）。</summary>
        private static readonly HashSet<string> Ambiguous = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>modifier → 它所在的第一个 `ItemModifierGroup` 的 StringId。</summary>
        private static readonly Dictionary<ItemModifier, string> GroupOf =
            new Dictionary<ItemModifier, string>(ObjectReferenceComparer.Instance);

        private static bool _canonicalBuilt;
        private static int _buildAttempts;

        private static int _fixes;
        private static int _ambiguousSkips;
        private static int _lastLogTick;

        public override string Id
        {
            get { return "item_identity"; }
        }

        /// <summary>
        /// `GameInterface`（Coop）比本模块晚加载，`ItemModifierSurrogate` 找不到就装不上；
        /// 装不上时必须让 SubModule 定时重试，否则整条修补在服务端永久缺席。
        /// </summary>
        public override bool WaitsForLateAssembly
        {
            get { return true; }
        }

        /// <summary>这是"东西对不上"的根因修补，不给开关（关掉只会更难排查）。</summary>
        public override bool IsEnabled(Config cfg)
        {
            return true;
        }

        public override bool TryEnable()
        {
            if (_installed)
            {
                return true;
            }

            HarmonyHandle handle = HarmonyHost.Create(HarmonyId);
            if (handle == null)
            {
                return false;
            }

            bool patchedAny = false;

            if (!_surrogatePatched)
            {
                MethodInfo surrogate = FindSurrogateOperator();
                if (surrogate != null)
                {
                    MethodInfo pre = CoopReflect.Method(typeof(ItemIdentityFeature), nameof(BeforeSurrogateConversion));
                    if (pre != null && handle.Patch(surrogate, pre, null))
                    {
                        _surrogatePatched = true;
                        patchedAny = true;
                        Log.Info("[identity] ItemModifier 反序列化归一补丁已挂上（防冒名对象进注册表）");
                    }
                }
                else
                {
                    Log.Warn("[identity] 还没加载到 ItemModifierSurrogate.op_Implicit，稍后重试");
                }
            }
            else
            {
                patchedAny = true;
            }

            if (!_addToCountsPatched)
            {
                MethodInfo addToCounts = CoopReflect.Method(
                    typeof(ItemRoster), "AddToCounts", typeof(EquipmentElement), typeof(int));
                if (addToCounts != null)
                {
                    MethodInfo pre = CoopReflect.Method(typeof(ItemIdentityFeature), nameof(BeforeAddToCounts));
                    if (pre != null && handle.Patch(addToCounts, pre, null))
                    {
                        _addToCountsPatched = true;
                        patchedAny = true;
                        Log.Info("[identity] ItemRoster.AddToCounts 归一补丁已挂上（按正版对象找行）");
                    }
                }
                else
                {
                    Log.Warn("[identity] 找不到 ItemRoster.AddToCounts(EquipmentElement,int)");
                }
            }
            else
            {
                patchedAny = true;
            }

            // 两个点都挂上才算装完；只挂上一半时继续让 SubModule 重试（否则另一半永久缺席）。
            _installed = _surrogatePatched && _addToCountsPatched;
            _failed = !patchedAny && !_installed;
            return _installed;
        }

        // ── 补丁点 1：Coop 反序列化出来的 ItemModifier 直接换成正版 ─────────────

        /// <summary>
        /// **前置**替换，不是后置。后置不行：`op_Implicit` 内部会 `new ItemModifier()`，
        /// 而那个构造器在服务端被自动注册挂了钩子，返回前 `StringId` 已经是 `Created_N`。
        /// 所以「StringId 非空就跳过」在服务端恒定命中。前置则根本不构造对象。
        /// </summary>
        private static bool BeforeSurrogateConversion(object __0, ref ItemModifier __result)
        {
            if (__0 == null)
            {
                return true;
            }

            try
            {
                ItemModifier found = FindCanonical(__0, null);
                if (found != null)
                {
                    __result = found;
                    CountFix("反序列化");
                    return false;
                }
            }
            catch (Exception e)
            {
                Warn("反序列化归一失败：" + e.GetType().Name + ": " + e.Message);
            }

            return true;
        }

        // ── 补丁点 2：AddToCounts 的参数归一 ────────────────────────────────

        private static void BeforeAddToCounts(object[] __args)
        {
            try
            {
                if (__args == null || __args.Length == 0 || !(__args[0] is EquipmentElement))
                {
                    return;
                }

                EquipmentElement element = (EquipmentElement)__args[0];
                ItemObject item = element.Item;
                if (item == null)
                {
                    return;
                }

                ItemObject canonicalItem = CanonicalItem(item);
                ItemModifier modifier = element.ItemModifier;
                ItemModifier canonicalModifier = CanonicalModifier(modifier, canonicalItem);

                if (ReferenceEquals(canonicalItem, item) && ReferenceEquals(canonicalModifier, modifier))
                {
                    return;
                }

                __args[0] = new EquipmentElement(
                    canonicalItem, canonicalModifier, element.CosmeticItem, element.IsQuestItem);
                CountFix("物品栏");
            }
            catch (Exception e)
            {
                Warn("物品栏归一失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        // ── 正版解析 ────────────────────────────────────────────────────────

        private static ItemObject CanonicalItem(ItemObject item)
        {
            if (item == null)
            {
                return null;
            }
            string id = item.StringId;
            if (string.IsNullOrEmpty(id))
            {
                return item;
            }

            try
            {
                MBObjectManager manager = MBObjectManager.Instance;
                if (manager == null)
                {
                    return item;
                }
                ItemObject canonical = manager.GetObject<ItemObject>(id);
                return canonical ?? item;
            }
            catch
            {
                return item;
            }
        }

        private static ItemModifier CanonicalModifier(ItemModifier modifier, ItemObject item)
        {
            if (modifier == null)
            {
                return null;
            }

            // 先按 StringId（有就用）
            string id = null;
            try
            {
                id = modifier.StringId;
            }
            catch
            {
                // ignore
            }

            if (!string.IsNullOrEmpty(id))
            {
                try
                {
                    MBObjectManager manager = MBObjectManager.Instance;
                    ItemModifier byId = manager == null ? null : manager.GetObject<ItemModifier>(id);
                    if (byId != null)
                    {
                        return byId;
                    }
                }
                catch
                {
                    // 落到按值找
                }
            }

            string group = GroupOfItem(item);
            ItemModifier found = FindCanonical(modifier, group);
            return found ?? modifier;
        }

        /// <summary>物品所属的 `ItemModifierGroup` 的 id（用来消除同名词缀的歧义）。</summary>
        private static string GroupOfItem(ItemObject item)
        {
            if (item == null)
            {
                return null;
            }
            try
            {
                PropertyInfo property = typeof(ItemObject).GetProperty("ItemModifierGroup",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                object value = property == null ? null : property.GetValue(item, null);
                ItemModifierGroup group = value as ItemModifierGroup;
                return group == null ? null : group.StringId;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 按值找正版。`groupHint` 已知时优先精确匹配；否则只在「名字 + 数值」唯一时才返回。
        /// </summary>
        private static ItemModifier FindCanonical(object source, string groupHint)
        {
            EnsureCanonical();
            if (!_canonicalBuilt)
            {
                return null;
            }

            string name = NameOf(source);
            string stats = StatsOf(source);
            if (name == null || stats == null)
            {
                return null;
            }

            ItemModifier found;

            string group = groupHint;
            if (string.IsNullOrEmpty(group) && source is ItemModifier modifier)
            {
                GroupOf.TryGetValue(modifier, out group);
            }

            if (!string.IsNullOrEmpty(group) && Exact.TryGetValue(group + "|" + name + "|" + stats, out found))
            {
                return found;
            }

            string loose = name + "|" + stats;
            if (Ambiguous.Contains(loose))
            {
                _ambiguousSkips++;
                Warn("按值找词缀有歧义（同名字同数值出现在多个物品组），跳过：" + name);
                return null;
            }

            return Loose.TryGetValue(loose, out found) ? found : null;
        }

        /// <summary>
        /// 一次性把 `MBObjectManager` 里的全部 `ItemModifier`（原版 + 本仓库生成的词缀）建索引，
        /// 顺便反向建立 modifier → 所属组。
        /// </summary>
        private static void EnsureCanonical()
        {
            if (_canonicalBuilt || _buildAttempts >= 40)
            {
                return;
            }

            try
            {
                MBObjectManager manager = MBObjectManager.Instance;
                if (manager == null)
                {
                    _buildAttempts++;
                    return;
                }

                int total = 0;
                foreach (ItemModifier one in manager.GetObjectTypeList<ItemModifier>())
                {
                    total++;
                    if (one == null || string.IsNullOrEmpty(one.StringId))
                    {
                        continue;
                    }
                    IndexLoose(one);
                }

                // 反向组索引（`ItemModifier` 自己没有组字段，组是 `ItemModifierGroup` 里的列表）
                foreach (ItemModifierGroup group in manager.GetObjectTypeList<ItemModifierGroup>())
                {
                    if (group == null || string.IsNullOrEmpty(group.StringId))
                    {
                        continue;
                    }
                    try
                    {
                        foreach (ItemModifier one in group.ItemModifiers)
                        {
                            if (one == null)
                            {
                                continue;
                            }
                            if (!GroupOf.ContainsKey(one))
                            {
                                GroupOf.Add(one, group.StringId);
                            }
                            IndexExact(one, group.StringId);
                        }
                    }
                    catch
                    {
                        // 某个组的列表形状不对就跳过这个组
                    }
                }

                if (total == 0)
                {
                    _buildAttempts++;
                    return;
                }

                _canonicalBuilt = true;
                Log.Info("[identity] 已索引 ItemModifier " + Exact.Count + " 条精确 / " + Loose.Count
                    + " 条无歧义（共 " + total + " 条；有歧义 " + Ambiguous.Count + " 条不归并）");
            }
            catch (Exception e)
            {
                _buildAttempts++;
                Warn("建 ItemModifier 索引失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        private static void IndexExact(ItemModifier modifier, string groupId)
        {
            string name = NameOf(modifier);
            string stats = StatsOf(modifier);
            if (name == null || stats == null)
            {
                return;
            }

            string key = groupId + "|" + name + "|" + stats;
            if (!Exact.ContainsKey(key))
            {
                Exact.Add(key, modifier);
            }
        }

        /// <summary>
        /// 建「名字 + 数值」索引。**同一个键出现第二个不同对象就整条判为有歧义**并丢弃，
        /// 宁可让归一失败（退回原行为），也不能把剑的词缀换成斧的。
        /// </summary>
        private static void IndexLoose(ItemModifier modifier)
        {
            string name = NameOf(modifier);
            string stats = StatsOf(modifier);
            if (name == null || stats == null)
            {
                return;
            }

            string key = name + "|" + stats;
            if (Ambiguous.Contains(key))
            {
                return;
            }

            ItemModifier existing;
            if (Loose.TryGetValue(key, out existing))
            {
                if (!ReferenceEquals(existing, modifier))
                {
                    Loose.Remove(key);
                    Ambiguous.Add(key);
                }
                return;
            }

            Loose.Add(key, modifier);
        }

        /// <summary>名字（`Name` 是 `TextObject`，`{=id}` 标记会被 `ToString()` 吃掉，正好只要文本）。</summary>
        private static string NameOf(object source)
        {
            object name = ReadMember(source, "Name");
            return name == null ? null : name.ToString();
        }

        /// <summary>全部数值字段，拼成一个稳定的字符串（和词缀/稀有度无关，纯数值）。</summary>
        private static string StatsOf(object source)
        {
            try
            {
                return ReadInt(source, "Armor")
                    + "|" + ReadInt(source, "Damage")
                    + "|" + ReadInt(source, "Speed")
                    + "|" + ReadInt(source, "MissileSpeed")
                    + "|" + ReadInt(source, "HitPoints")
                    + "|" + ReadInt(source, "StackCount")
                    + "|" + ReadSource(source, "ItemQuality")
                    + "|" + ReadFloat(source, "Maneuver")
                    + "|" + ReadFloat(source, "ChargeDamage")
                    + "|" + ReadFloat(source, "MountSpeed")
                    + "|" + ReadFloat(source, "MountHitPoints")
                    + "|" + ReadFloat(source, "PriceMultiplier")
                    + "|" + ReadFloat(source, "LootDropScore")
                    + "|" + ReadFloat(source, "ProductionDropScore");
            }
            catch
            {
                return null;
            }
        }

        private static string ReadSource(object source, string name)
        {
            object value = ReadMember(source, name);
            return value == null ? "?" : value.ToString();
        }

        private static string ReadInt(object source, string name)
        {
            object value = ReadMember(source, name);
            if (value == null)
            {
                return "?";
            }
            return Convert.ToInt32(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
        }

        private static string ReadFloat(object source, string name)
        {
            object value = ReadMember(source, name);
            if (value == null)
            {
                return "?";
            }
            return Convert.ToSingle(value, CultureInfo.InvariantCulture).ToString("R", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// 按名字读成员。`ItemModifier` 是属性、Coop 的 surrogate 也是属性，
        /// 统一走反射，避免两份代码各写一遍。
        /// </summary>
        private static object ReadMember(object source, string name)
        {
            if (source == null)
            {
                return null;
            }

            Type type = source.GetType();
            PropertyInfo property = type.GetProperty(name,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (property != null && property.CanRead && property.GetIndexParameters().Length == 0)
            {
                return property.GetValue(source, null);
            }

            return CoopReflect.Field(source, name);
        }

        private static MethodInfo FindSurrogateOperator()
        {
            try
            {
                Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < all.Length; i++)
                {
                    Assembly asm = all[i];
                    if (asm == null)
                    {
                        continue;
                    }

                    Type surrogate = asm.GetType("GameInterface.Surrogates.ItemModifierSurrogate", false);
                    if (surrogate == null)
                    {
                        continue;
                    }

                    MethodInfo[] methods = surrogate.GetMethods(BindingFlags.Public | BindingFlags.Static);
                    for (int m = 0; m < methods.Length; m++)
                    {
                        MethodInfo method = methods[m];
                        if (method.Name == "op_Implicit"
                            && method.ReturnType == typeof(ItemModifier)
                            && method.GetParameters().Length == 1)
                        {
                            return method;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Warn("找 ItemModifierSurrogate 失败：" + e.Message);
            }

            return null;
        }

        // ── 日志 ────────────────────────────────────────────────────────────

        private static void CountFix(string where)
        {
            _fixes++;
            int now = Environment.TickCount;
            if (unchecked(now - _lastLogTick) < 3000)
            {
                return;
            }
            _lastLogTick = now;
            Log.Info("[identity] 已归一 " + _fixes + " 次（最近一次：" + where
                + "；因歧义跳过 " + _ambiguousSkips + " 次）");
        }

        private static void Warn(string message)
        {
            int now = Environment.TickCount;
            if (unchecked(now - _lastLogTick) < 5000)
            {
                return;
            }
            _lastLogTick = now;
            Log.Warn("[identity] " + message);
        }

        /// <summary>`MBObjectBase` 的 `Equals`/`GetHashCode` 按 StringId 走，按对象的字典必须用引用比较。</summary>
        private sealed class ObjectReferenceComparer : IEqualityComparer<ItemModifier>
        {
            public static readonly ObjectReferenceComparer Instance = new ObjectReferenceComparer();

            public bool Equals(ItemModifier x, ItemModifier y)
            {
                return ReferenceEquals(x, y);
            }

            public int GetHashCode(ItemModifier obj)
            {
                return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
            }
        }
    }
}
