using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.ObjectSystem;
using CoopBridge;

namespace AffixLoot
{
    /// <summary>
    /// 词缀总表：读 ModuleData\affix_defs.xml，管 id 生成/解析、稀有度投骰、给物品挂词缀。
    ///
    /// 这里**不创建 ItemModifier**：词缀的 ItemModifier 是构建期由 gen-modifiers.ps1 生成的静态
    /// XML（affix_modifiers.xml），游戏启动时按原版数据加载进 MBObjectManager。
    /// 本类只按 id 去 MBObjectManager 里取现成的对象——这是 Coop 下唯一安全的做法：
    ///   · 双端 id 一致、数值一致，存档能反查；
    ///   · 对象在 ItemModifierGroup 里，Coop 加入服务器时能补登记网络 id；
    ///   · 库存/战利品/装备槽三条同步线都靠 MBObjectManager 反查，静态表都能查到。
    /// </summary>
    internal static class AffixCatalog
    {
        private static readonly List<AffixDefinition> Affixes = new List<AffixDefinition>();
        private static readonly Dictionary<string, AffixDefinition> ById =
            new Dictionary<string, AffixDefinition>(StringComparer.Ordinal);
        private static readonly Dictionary<string, List<AffixDefinition>> ByGroup =
            new Dictionary<string, List<AffixDefinition>>(StringComparer.Ordinal);
        private static readonly Dictionary<string, ItemModifier> ModifierCache =
            new Dictionary<string, ItemModifier>(StringComparer.Ordinal);

        private static readonly Regex NameSuffix = new Regex(@"\{ITEMNAME\}", RegexOptions.Compiled);

        public static bool Loaded { get; private set; }
        public static string LoadError { get; private set; }
        public static int KnownGroupCount { get; private set; }
        public static int ExpectedModifierCount { get; private set; }

        public static int AffixCount
        {
            get { return Affixes.Count; }
        }

        public static int CachedModifierCount
        {
            get { return ModifierCache.Count; }
        }

        // 诊断计数（写日志用，不做任何判断）
        public static int Applied;
        public static int ChanceMissed;
        public static int NoGroup;
        public static int MissingModifier;
        public static int AlreadyAffixed;

        public static string DescribeCounters()
        {
            return "命中 " + Applied + " / 概率未中 " + ChanceMissed + " / 无可用组 " + NoGroup
                + " / 缺modifier " + MissingModifier + " / 已有词缀 " + AlreadyAffixed;
        }

        public static void ResetCounters()
        {
            Applied = 0;
            ChanceMissed = 0;
            NoGroup = 0;
            MissingModifier = 0;
            AlreadyAffixed = 0;
        }

        public static void Load(string path)
        {
            Loaded = false;
            LoadError = null;
            Affixes.Clear();
            ById.Clear();
            ByGroup.Clear();
            ModifierCache.Clear();
            ExpectedModifierCount = 0;

            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    LoadError = "找不到词缀数据源: " + path;
                    Log.Error(LoadError);
                    return;
                }

                System.Xml.XmlDocument doc = new System.Xml.XmlDocument();
                doc.Load(path);

                System.Xml.XmlNode root = doc.SelectSingleNode("/AffixDefs");
                if (root == null)
                {
                    LoadError = "affix_defs.xml 缺少 <AffixDefs> 根节点";
                    Log.Error(LoadError);
                    return;
                }

                RarityTable.Load(root.SelectSingleNode("Rarities"));
                if (RarityTable.Count == 0)
                {
                    LoadError = "affix_defs.xml 没有解析到任何稀有度";
                    Log.Error(LoadError);
                    return;
                }

                System.Xml.XmlNode affixesNode = root.SelectSingleNode("Affixes");
                if (affixesNode != null)
                {
                    foreach (System.Xml.XmlNode node in affixesNode.ChildNodes)
                    {
                        if (node.NodeType != System.Xml.XmlNodeType.Element || node.Name != "Affix")
                        {
                            continue;
                        }
                        AffixDefinition def = ParseAffix(node);
                        if (def == null)
                        {
                            continue;
                        }
                        if (ById.ContainsKey(def.Id))
                        {
                            Log.Warn("重复的词缀 id 被忽略: " + def.Id);
                            continue;
                        }
                        Affixes.Add(def);
                        ById[def.Id] = def;

                        for (int i = 0; i < def.Groups.Length; i++)
                        {
                            List<AffixDefinition> list;
                            if (!ByGroup.TryGetValue(def.Groups[i], out list))
                            {
                                list = new List<AffixDefinition>();
                                ByGroup[def.Groups[i]] = list;
                            }
                            list.Add(def);
                        }
                    }
                }

                KnownGroupCount = ByGroup.Count;
                ExpectedModifierCount = 0;
                foreach (KeyValuePair<string, List<AffixDefinition>> pair in ByGroup)
                {
                    ExpectedModifierCount += pair.Value.Count * RarityTable.Count;
                }

                Loaded = Affixes.Count > 0;
                if (!Loaded)
                {
                    LoadError = "affix_defs.xml 没有解析到任何词缀";
                    Log.Error(LoadError);
                    return;
                }

                Log.Info("词缀表已加载: 词缀 " + Affixes.Count + " 条 × 稀有度 " + RarityTable.Count
                    + " 档 → 预计 ItemModifier " + ExpectedModifierCount + " 条, 物品组 " + KnownGroupCount + " 个");
            }
            catch (Exception e)
            {
                Loaded = false;
                LoadError = "读取 affix_defs.xml 失败: " + e.Message;
                Log.Error(LoadError);
            }
        }

        private static AffixDefinition ParseAffix(System.Xml.XmlNode node)
        {
            string id = XmlUtil.ReadString(node, "id");
            string name = XmlUtil.ReadString(node, "name");
            string groupsRaw = XmlUtil.ReadString(node, "groups");
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(name) || string.IsNullOrEmpty(groupsRaw))
            {
                Log.Warn("跳过缺字段的词缀定义（需要 id/name/groups）");
                return null;
            }

            List<string> groups = new List<string>();
            string[] parts = groupsRaw.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                string g = parts[i].Trim();
                if (g.Length > 0)
                {
                    groups.Add(g);
                }
            }
            if (groups.Count == 0)
            {
                Log.Warn("词缀 " + id + " 的 groups 为空，跳过");
                return null;
            }

            AffixDefinition def = new AffixDefinition();
            def.Id = id;
            def.Name = name;
            def.Groups = groups.ToArray();
            def.Enchantable = XmlUtil.ReadBool(node, "pool", true);

            def.Damage = XmlUtil.ReadInt(node, "damage", 0);
            def.Speed = XmlUtil.ReadInt(node, "speed", 0);
            def.MissileSpeed = XmlUtil.ReadInt(node, "missile_speed", 0);
            def.Armor = XmlUtil.ReadInt(node, "armor", 0);
            def.HitPoints = XmlUtil.ReadInt(node, "hit_points", 0);
            def.StackCount = XmlUtil.ReadInt(node, "stack_count", 0);

            def.HorseSpeed = FactorDeviation(node, "horse_speed");
            def.Maneuver = FactorDeviation(node, "maneuver");
            def.ChargeDamage = FactorDeviation(node, "charge_damage");
            def.HorseHitPoints = FactorDeviation(node, "horse_hit_points");

            CampaignBonus bonus = def.Bonus;
            // party_size 允许写「5,10,25,50」这种按档位的绝对值（见表里 PartySizeTiers）；
            // 写单个数字就还是"基础值 × 档位倍率"。
            def.PartySizeTiers = ReadTiers(node, "party_size");
            bonus.PartySize = def.PartySizeTiers != null
                ? def.PartySizeTiers[0]
                : XmlUtil.ReadFloat(node, "party_size", 0f);
            bonus.PrisonerSize = XmlUtil.ReadFloat(node, "prison_size", 0f);
            bonus.InventoryCapacity = XmlUtil.ReadFloat(node, "inventory_capacity", 0f);
            bonus.Morale = XmlUtil.ReadFloat(node, "morale", 0f);
            bonus.MaxHealth = XmlUtil.ReadFloat(node, "max_health", 0f);

            bonus.PartySpeed = XmlUtil.ReadFloat(node, "party_speed", 0f);
            bonus.WageReduction = XmlUtil.ReadFloat(node, "wage_reduction", 0f);
            bonus.HealingRate = XmlUtil.ReadFloat(node, "healing_rate", 0f);
            bonus.FoodReduction = XmlUtil.ReadFloat(node, "food_reduction", 0f);
            bonus.SpottingRange = XmlUtil.ReadFloat(node, "spotting", 0f);
            bonus.LootQuantity = XmlUtil.ReadFloat(node, "loot_quantity", 0f);
            bonus.LootQuality = XmlUtil.ReadFloat(node, "loot_quality", 0f);
            bonus.Renown = XmlUtil.ReadFloat(node, "renown", 0f);
            bonus.Influence = XmlUtil.ReadFloat(node, "influence", 0f);
            bonus.TroopXp = XmlUtil.ReadFloat(node, "troop_xp", 0f);
            bonus.PrisonerRecruit = XmlUtil.ReadFloat(node, "prisoner_recruit", 0f);
            bonus.SiegeSpeed = XmlUtil.ReadFloat(node, "siege_speed", 0f);
            bonus.TroopSurvival = XmlUtil.ReadFloat(node, "troop_survival", 0f);
            bonus.RecruitmentCost = XmlUtil.ReadFloat(node, "recruitment_cost", 0f);

            // C 层：战旗的编队光环。这些字段不进 ItemModifier（装备上表达不了），
            // 运行时由 FormationBannerAffixes 按"编队里谁扛着附魔旗"现算。
            FormationBonus formation = def.Formation;
            formation.MoveSpeed = XmlUtil.ReadFloat(node, "formation_speed", 0f);
            formation.ArrowAmount = XmlUtil.ReadFloat(node, "formation_arrows", 0f);
            formation.ThrowingAmount = XmlUtil.ReadFloat(node, "formation_throwing", 0f);
            formation.RangedDamage = XmlUtil.ReadFloat(node, "formation_ranged_damage", 0f);
            formation.DamageTaken = XmlUtil.ReadFloat(node, "formation_damage_taken", 0f);
            formation.Health = XmlUtil.ReadFloat(node, "formation_health", 0f);
            formation.BowSkill = XmlUtil.ReadFloat(node, "formation_bow_skill", 0f);
            formation.TwoHandedSkill = XmlUtil.ReadFloat(node, "formation_two_handed_skill", 0f);
            formation.OneHandedSkill = XmlUtil.ReadFloat(node, "formation_one_handed_skill", 0f);
            formation.CrossbowSkill = XmlUtil.ReadFloat(node, "formation_crossbow_skill", 0f);
            formation.BoltAmount = XmlUtil.ReadFloat(node, "formation_bolts", 0f);
            formation.PolearmSkill = XmlUtil.ReadFloat(node, "formation_polearm_skill", 0f);
            formation.ThrowingSkill = XmlUtil.ReadFloat(node, "formation_throwing_skill", 0f);
            formation.RidingSkill = XmlUtil.ReadFloat(node, "formation_riding_skill", 0f);

            return def;
        }

        /// <summary>
        /// 「5,10,25,50」这种按档位写的数列；不是这种形式（没逗号/解析失败）返回 null，
        /// 调用方退回"基础值 × 档位倍率"。
        /// </summary>
        private static float[] ReadTiers(System.Xml.XmlNode node, string attribute)
        {
            string raw = XmlUtil.ReadString(node, attribute);
            if (string.IsNullOrEmpty(raw) || raw.IndexOf(',') < 0)
            {
                return null;
            }

            string[] parts = raw.Split(',');
            float[] values = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                float value;
                if (!float.TryParse(parts[i].Trim(), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out value))
                {
                    Log.Warn("词缀属性 " + attribute + " 的档位表解析失败（按基础值处理）: " + raw);
                    return null;
                }
                values[i] = value;
            }
            return values;
        }

        private static float FactorDeviation(System.Xml.XmlNode node, string attribute)        {
            float raw = XmlUtil.ReadFloat(node, attribute, 0f);
            if (raw <= 0f)
            {
                return 0f;
            }
            return raw - 1f;
        }

        public static AffixDefinition GetById(string id)
        {
            AffixDefinition def;
            return id != null && ById.TryGetValue(id, out def) ? def : null;
        }

        /// <summary>
        /// 物品该用哪个词缀组。优先用物品自带的 ItemModifierGroup（原版 items.xml 里配的），
        /// 拿不到就按物品类型兜底——两条都不通就认为这件物品不吃词缀。
        /// </summary>
        public static string ResolveGroup(ItemObject item)
        {
            if (item == null)
            {
                return null;
            }

            try
            {
                ItemComponent component = item.ItemComponent;
                if (component != null)
                {
                    ItemModifierGroup group = component.ItemModifierGroup;
                    if (group != null && !string.IsNullOrEmpty(group.StringId) && ByGroup.ContainsKey(group.StringId))
                    {
                        return group.StringId;
                    }
                }
            }
            catch
            {
                // 组件缺失/改装物品，走兜底
            }

            return FallbackGroup(item.Type);
        }

        private static string FallbackGroup(ItemObject.ItemTypeEnum type)
        {
            switch (type)
            {
                case ItemObject.ItemTypeEnum.OneHandedWeapon:
                case ItemObject.ItemTypeEnum.TwoHandedWeapon:
                    return "sword";
                case ItemObject.ItemTypeEnum.Polearm:
                    return "polearm";
                case ItemObject.ItemTypeEnum.Bow:
                    return "bow";
                case ItemObject.ItemTypeEnum.Crossbow:
                    return "crossbow";
                case ItemObject.ItemTypeEnum.Arrows:
                    return "arrow";
                case ItemObject.ItemTypeEnum.Bolts:
                    return "bolt";
                case ItemObject.ItemTypeEnum.Shield:
                    return "shield";
                case ItemObject.ItemTypeEnum.Thrown:
                    return "spear_dart_throwing";
                case ItemObject.ItemTypeEnum.HeadArmor:
                case ItemObject.ItemTypeEnum.BodyArmor:
                case ItemObject.ItemTypeEnum.LegArmor:
                case ItemObject.ItemTypeEnum.HandArmor:
                case ItemObject.ItemTypeEnum.Cape:
                case ItemObject.ItemTypeEnum.ChestArmor:
                    return "plate";
                case ItemObject.ItemTypeEnum.Horse:
                    return "horse";
                case ItemObject.ItemTypeEnum.HorseHarness:
                    return "chain";
                // 战旗是我们自己加的组：原版战旗没有 modifier_group，游戏也没给它掷词缀的池子。
                // 组名见 affix_defs.xml 的 banner 段；生成的 modifier 挂的是原版没人用的 companion 组。
                case ItemObject.ItemTypeEnum.Banner:
                    return "banner";
                default:
                    return null;
            }
        }

        /// <summary>这件物品能不能挂词缀（不考虑概率）。</summary>
        public static bool CanAffix(ItemObject item, Config cfg)
        {
            if (!Loaded || item == null)
            {
                return false;
            }

            switch (item.Type)
            {
                case ItemObject.ItemTypeEnum.Invalid:
                case ItemObject.ItemTypeEnum.Goods:
                case ItemObject.ItemTypeEnum.Animal:
                case ItemObject.ItemTypeEnum.Book:
                // 战旗**不参与随机投放**（商店/战利品/锻造/敌人装备都不往它上面生词缀），
                // 但附魔台可以手动打——那边走的是 TryGetPool，不经过这里。
                case ItemObject.ItemTypeEnum.Banner:
                    return false;
            }

            if (item.NotMerchandise)
            {
                return false;
            }

            if (cfg != null && item.Value < cfg.MinItemValue)
            {
                return false;
            }

            string group = ResolveGroup(item);
            if (string.IsNullOrEmpty(group))
            {
                return false;
            }

            List<AffixDefinition> pool;
            return ByGroup.TryGetValue(group, out pool) && pool.Count > 0;
        }

        public static ItemModifier GetModifier(AffixDefinition affix, int rarityLevel, string group)
        {
            if (affix == null || string.IsNullOrEmpty(group))
            {
                return null;
            }

            string id = AffixIds.Build(affix.Id, rarityLevel, group);
            ItemModifier cached;
            if (ModifierCache.TryGetValue(id, out cached))
            {
                return cached;
            }

            try
            {
                MBObjectManager manager = MBObjectManager.Instance;
                ItemModifier modifier = manager == null ? null : manager.GetObject<ItemModifier>(id);
                if (modifier == null)
                {
                    // 只记一次，避免刷屏
                    if (MissingModifier == 0)
                    {
                        Log.Error("找不到词缀 ItemModifier: " + id
                            + "（affix_modifiers.xml 没被加载？检查 SubModule.xml 的 ItemModifiers 节点）");
                    }
                    return null;
                }

                ModifierCache[id] = modifier;
                return modifier;
            }
            catch (Exception e)
            {
                Log.Error("查词缀 ItemModifier 抛异常 " + id + ": " + e.Message);
                return null;
            }
        }

        /// <summary>
        /// 某个物品组能进附魔台组合池的词缀（顺序 = affix_defs.xml 里的先后顺序，
        /// 生成脚本和运行时必须一致，否则组合 id 对不上）。
        /// </summary>
        public static List<AffixDefinition> GetPool(string group)
        {
            List<AffixDefinition> pool = new List<AffixDefinition>();
            if (string.IsNullOrEmpty(group))
            {
                return pool;
            }

            for (int i = 0; i < Affixes.Count; i++)
            {
                AffixDefinition def = Affixes[i];
                if (def.Enchantable && def.AllowsGroup(group))
                {
                    pool.Add(def);
                }
            }
            return pool;
        }

        /// <summary>这件物品的附魔池：先认物品组，再取该组的池子。</summary>
        public static bool TryGetPool(ItemObject item, out string group, out List<AffixDefinition> pool)
        {
            group = ResolveGroup(item);
            pool = GetPool(group);
            return pool.Count > 0;
        }

        /// <summary>
        /// 按"这几条词缀 + 这一档 + 这个物品组"取现成的组合 modifier。
        /// 组合表是构建期生成的，这里只做 id 拼接 + MBObjectManager 反查，绝不 new。
        /// </summary>
        public static ItemModifier GetComboModifier(IList<AffixDefinition> defs, int rarityLevel, string group)
        {
            if (defs == null || defs.Count == 0 || string.IsNullOrEmpty(group) || rarityLevel <= 0)
            {
                return null;
            }

            List<string> ids = new List<string>(defs.Count);
            for (int i = 0; i < defs.Count; i++)
            {
                AffixDefinition def = defs[i];
                if (def == null || !def.AllowsGroup(group))
                {
                    return null;
                }
                ids.Add(def.Id);
            }

            string id = AffixIds.BuildCombo(group, rarityLevel, ids);
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }

            ItemModifier cached;
            if (ModifierCache.TryGetValue(id, out cached))
            {
                return cached;
            }

            try
            {
                MBObjectManager manager = MBObjectManager.Instance;
                ItemModifier modifier = manager == null ? null : manager.GetObject<ItemModifier>(id);
                if (modifier == null)
                {
                    if (MissingModifier == 0)
                    {
                        Log.Error("找不到组合 ItemModifier: " + id
                            + "（affix_modifiers.xml 是不是旧版本？重新构建模块）");
                    }
                    MissingModifier++;
                    return null;
                }

                ModifierCache[id] = modifier;
                return modifier;
            }
            catch (Exception e)
            {
                Log.Error("查组合 ItemModifier 抛异常 " + id + ": " + e.Message);
                return null;
            }
        }

        /// <summary>把一件装备换成"这几条词缀 + 这一档"的组合（附魔台用）。</summary>
        public static bool TryAffixCombo(ref EquipmentElement element, IList<AffixDefinition> defs, int rarityLevel)
        {
            if (!Loaded || element.Item == null || defs == null || defs.Count == 0)
            {
                return false;
            }

            string group = ResolveGroup(element.Item);
            ItemModifier modifier = GetComboModifier(defs, rarityLevel, group);
            if (modifier == null)
            {
                return false;
            }

            element = new EquipmentElement(element.Item, modifier, element.CosmeticItem, element.IsQuestItem);
            return true;
        }

        /// <summary>
        /// 认出一件物品上的全部词缀（组合会有好几条）。
        /// 单条词缀也走这里，返回长度 1 的列表。
        /// </summary>
        public static bool TryIdentifyAll(ItemModifier modifier, out List<AffixDefinition> defs, out RarityTier rarity)
        {
            defs = null;
            rarity = null;
            if (modifier == null)
            {
                return false;
            }

            string id = null;
            try
            {
                id = modifier.StringId;
            }
            catch
            {
                id = null;
            }

            if (AffixIds.IsCombo(id))
            {
                string[] parts;
                int level;
                string group;
                if (!AffixIds.TryParseCombo(id, out parts, out level, out group))
                {
                    return false;
                }

                List<AffixDefinition> found = new List<AffixDefinition>(parts.Length);
                for (int i = 0; i < parts.Length; i++)
                {
                    AffixDefinition def = GetById(parts[i]);
                    if (def != null)
                    {
                        found.Add(def);
                    }
                }
                if (found.Count == 0)
                {
                    return false;
                }

                defs = found;
                rarity = RarityTable.Get(level);
                return true;
            }

            string affixId;
            int singleLevel;
            string singleGroup;
            if (AffixIds.TryParse(id, out affixId, out singleLevel, out singleGroup))
            {
                AffixDefinition def = GetById(affixId);
                if (def != null)
                {
                    defs = new List<AffixDefinition>(1) { def };
                    rarity = RarityTable.Get(singleLevel);
                    return true;
                }
            }

            return false;
        }

        /// <summary>认出一件物品上的词缀（组合时返回第一条；要全部用 TryIdentifyAll）。</summary>
        public static bool TryIdentify(ItemModifier modifier, out AffixDefinition affix, out RarityTier rarity)
        {
            affix = null;
            rarity = null;
            if (modifier == null)
            {
                return false;
            }

            List<AffixDefinition> defs;
            if (TryIdentifyAll(modifier, out defs, out rarity) && defs != null && defs.Count > 0)
            {
                affix = defs[0];
                return true;
            }

            // 兜底：网络副本可能没带 StringId（少数按值传的消息），按名字前缀认词缀。
            // 这时拿不到稀有度，调用方按 null 处理（只显示词缀名、不上色）。
            try
            {
                string display = modifier.Name == null ? null : modifier.Name.ToString();
                if (!string.IsNullOrEmpty(display))
                {
                    // 名字长这样：「紫色·锋锐的{ITEMNAME}」——去掉物品名占位符、去掉档位前缀、去掉"的"
                    string prefix = NameSuffix.Replace(display, string.Empty);
                    int dot = prefix.LastIndexOf('·');
                    if (dot >= 0 && dot + 1 < prefix.Length)
                    {
                        prefix = prefix.Substring(dot + 1);
                    }
                    if (prefix.EndsWith("的", StringComparison.Ordinal))
                    {
                        prefix = prefix.Substring(0, prefix.Length - 1);
                    }
                    prefix = prefix.Trim();

                    for (int i = 0; i < Affixes.Count; i++)
                    {
                        if (string.Equals(Affixes[i].Name, prefix, StringComparison.Ordinal))
                        {
                            affix = Affixes[i];
                            return true;
                        }
                    }
                }
            }
            catch
            {
                // ignore
            }

            return false;
        }

        public static bool IsAffixed(ItemModifier modifier)
        {
            if (modifier == null)
            {
                return false;
            }
            if (AffixIds.LooksLikeOurs(modifier.StringId))
            {
                return true;
            }
            AffixDefinition def;
            RarityTier rarity;
            return TryIdentify(modifier, out def, out rarity);
        }

        /// <summary>
        /// 给一个物品挂词缀（原地改 element）。返回 true 表示真的换上了。
        /// chance 是"要不要挂"的概率，luck（0~1）会提高稀有度档位。
        /// </summary>
        public static bool TryAffix(ref EquipmentElement element, Config cfg, float chance, float luck)
        {
            if (!Loaded || chance <= 0f)
            {
                return false;
            }

            ItemObject item = element.Item;
            if (!CanAffix(item, cfg))
            {
                return false;
            }

            if (IsAffixed(element.ItemModifier))
            {
                AlreadyAffixed++;
                return false;
            }

            if (chance < 1f && MBRandom.RandomFloat >= chance)
            {
                ChanceMissed++;
                return false;
            }

            string group = ResolveGroup(item);
            List<AffixDefinition> pool;
            if (string.IsNullOrEmpty(group) || !ByGroup.TryGetValue(group, out pool) || pool.Count == 0)
            {
                NoGroup++;
                return false;
            }

            RarityTier rarity = RarityTable.Roll(luck);
            if (rarity == null)
            {
                return false;
            }

            AffixDefinition affix = pool[MBRandom.RandomInt(pool.Count)];
            ItemModifier modifier = GetModifier(affix, rarity.Level, group);
            if (modifier == null)
            {
                MissingModifier++;
                return false;
            }

            element = new EquipmentElement(item, modifier, element.CosmeticItem, element.IsQuestItem);
            Applied++;
            return true;
        }

        /// <summary>按 id 直接挂（服务端抽完签、把结果告诉别人的场合用）。</summary>
        public static bool TryAffixExact(ref EquipmentElement element, string affixId, int rarityLevel)
        {
            if (!Loaded || element.Item == null)
            {
                return false;
            }

            AffixDefinition affix = GetById(affixId);
            RarityTier rarity = RarityTable.Get(rarityLevel);
            if (affix == null || rarity == null)
            {
                return false;
            }

            string group = ResolveGroup(element.Item);
            if (!affix.AllowsGroup(group))
            {
                return false;
            }

            ItemModifier modifier = GetModifier(affix, rarityLevel, group);
            if (modifier == null)
            {
                return false;
            }

            element = new EquipmentElement(element.Item, modifier, element.CosmeticItem, element.IsQuestItem);
            return true;
        }

        public static bool IsPlayerOwnedParty(PartyBase party)
        {
            return PlayerScope.IsPlayerParty(party);
        }

        /// <summary>
        /// 启动时抽查一遍"静态表到底进没进 MBObjectManager"：
        /// 宝石物品（affix_items.xml）和每个组最高档的组合 modifier（affix_modifiers.xml）。
        /// 这两样都是纯静态数据，查得到就说明模块包和加载顺序没问题；查不到只记日志，不抛。
        /// </summary>
        public static void ProbeRuntime()
        {
            try
            {
                MBObjectManager manager = MBObjectManager.Instance;
                if (manager == null)
                {
                    Log.Warn("[probe] MBObjectManager 不可用，跳过静态表抽查");
                    return;
                }

                int gems = 0;
                int gemWanted = RarityTable.Count;
                for (int level = 1; level <= gemWanted; level++)
                {
                    ItemObject item = manager.GetObject<ItemObject>("al_gem_" + level);
                    if (item != null)
                    {
                        gems++;
                    }
                }

                RarityTier top = RarityTable.Get(RarityTable.Count > 0
                    ? RarityTable.All[RarityTable.Count - 1].Level
                    : 0);

                int combos = 0;
                int combosTried = 0;
                if (top != null)
                {
                    foreach (KeyValuePair<string, List<AffixDefinition>> pair in ByGroup)
                    {
                        List<AffixDefinition> pool = GetPool(pair.Key);
                        int k = Math.Min(top.Pick, pool.Count);
                        if (k < 2)
                        {
                            continue;
                        }

                        List<AffixDefinition> take = new List<AffixDefinition>(k);
                        for (int i = 0; i < k; i++)
                        {
                            take.Add(pool[i]);
                        }

                        combosTried++;
                        if (GetComboModifier(take, top.Level, pair.Key) != null)
                        {
                            combos++;
                        }
                    }
                }

                Log.Info("[probe] 静态表抽查：宝石物品 " + gems + "/" + gemWanted
                    + "，最高档组合 modifier " + combos + "/" + combosTried);

                if (gems < gemWanted)
                {
                    Log.Error("[probe] 宝石物品没加载全（" + gems + "/" + gemWanted
                        + "）——检查 SubModule.xml 的 Items 节点和 ModuleData\\affix_items.xml");
                }
                if (combosTried > 0 && combos < combosTried)
                {
                    Log.Error("[probe] 有组合 modifier 查不到（" + combos + "/" + combosTried
                        + "）——affix_modifiers.xml 可能是旧版本，重新构建并同步双端");
                }
            }
            catch (Exception e)
            {
                Log.Warn("[probe] 静态表抽查失败: " + e.Message);
            }
        }
    }
}
