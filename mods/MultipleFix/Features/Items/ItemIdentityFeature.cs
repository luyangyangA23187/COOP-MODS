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
    /// <summary>Coop 的 `ItemModifierSurrogate` 反序列化会 `new ItemModifier()`，而 `ItemRoster.FindIndexOfElement` 比的是对象引用，
    /// 于是 `AddToCounts(元素, -1)` 找不到行、什么也不发生；这里把冒名对象归一成 `MBObjectManager` 里的正版。
    /// 歧义不归并：AffixLoot 同名词缀跨多个 `modifier_group` 且 surrogate 不带组，宁可失败也不换错组。</summary>
    internal sealed class ItemIdentityFeature : ModFeature
    {
        private const string HarmonyId = "MultipleFix.ItemIdentity";

        private static bool _installed;
        private static bool _failed;
        private static bool _surrogatePatched;
        private static bool _addToCountsPatched;

        private static readonly Dictionary<string, ItemModifier> Exact =
            new Dictionary<string, ItemModifier>(StringComparer.Ordinal);

        private static readonly Dictionary<string, ItemModifier> Loose =
            new Dictionary<string, ItemModifier>(StringComparer.Ordinal);

        private static readonly HashSet<string> Ambiguous = new HashSet<string>(StringComparer.Ordinal);

        private static readonly Dictionary<ItemModifier, string> GroupOf =
            new Dictionary<ItemModifier, string>(ObjectReferenceComparer.Instance);

        private static bool _canonicalBuilt;
        private static int _buildAttempts;
        private static int _indexedModifierCount;

        private static int _fixes;
        private static int _ambiguousSkips;
        private static int _lastLogTick;

        internal static void ResetSession()
        {
            ClearCanonical();
            _buildAttempts = 0;
            _fixes = 0;
            _ambiguousSkips = 0;
            _lastLogTick = 0;
        }

        public override string Id
        {
            get { return "item_identity"; }
        }

        /// <summary>`GameInterface`（Coop）比本模块晚加载，装不上时必须让 SubModule 定时重试，否则服务端永久缺席。</summary>
        public override bool WaitsForLateAssembly
        {
            get { return true; }
        }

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

        /// <summary>必须是前置：`op_Implicit` 内部 `new ItemModifier()`，服务端构造器钩子在返回前就把 `StringId` 写成 `Created_N`，
        /// 所以「StringId 非空就跳过」在服务端恒定命中；前置根本不构造对象。</summary>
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
                    // ignore
                }
            }

            string group = GroupOfItem(item);
            ItemModifier found = FindCanonical(modifier, group);
            return found ?? modifier;
        }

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

            if (!string.IsNullOrEmpty(group))
            {
                return Exact.TryGetValue(group + "|" + name + "|" + stats, out found) ? found : null;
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

        private static void ClearCanonical()
        {
            Exact.Clear();
            Loose.Clear();
            Ambiguous.Clear();
            GroupOf.Clear();
            _canonicalBuilt = false;
            _indexedModifierCount = 0;
        }

        private static void EnsureCanonical()
        {
            if (_canonicalBuilt)
            {
                try
                {
                    MBObjectManager current = MBObjectManager.Instance;
                    if (current == null || current.GetObjectTypeList<ItemModifier>().Count == _indexedModifierCount)
                    {
                        return;
                    }
                    ClearCanonical();
                }
                catch
                {
                    return;
                }
            }
            if (_buildAttempts >= 40)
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
                        // ignore
                    }
                }

                if (total == 0)
                {
                    _buildAttempts++;
                    return;
                }

                _canonicalBuilt = true;
                _indexedModifierCount = total;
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
