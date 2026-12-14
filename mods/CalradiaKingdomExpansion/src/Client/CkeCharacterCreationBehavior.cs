using System;
using System.Collections.Generic;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterCreationContent;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace CalradiaKingdomExpansion
{
    /// <summary>
    /// 角色创建里补上罗多克与亚马逊两个文化。
    /// 原版 CharacterCreationCampaignBehavior 把可选文化写死成六个原版 id；战帆用"自己的
    /// CampaignBehavior + ICharacterCreationContentHandler（优先级 1000）"把诺德加进去。
    /// 这里照同一个官方扩展点做，优先级排在原版 800 与战帆 1000 之后：轮到我们时叙事菜单
    /// 已经建好，可以直接往里补选项，不需要 Harmony。
    ///
    /// 父母（narrative_parent_menu）与青年（narrative_youth_menu）两个菜单的选项按文化过滤，
    /// 不补就一个选项都没有，玩家会卡在这一步；童年、教育、成年、年龄四个菜单的选项不看文化，
    /// 沿用原版即可。原版拼装备 id 的规则是：
    ///   mother/father_char_creation_{装备id}_{文化}
    ///   player_char_creation_childhood_age_{文化}_{装备id}_{m|f}
    ///   player_char_creation_education_age_{文化}_{装备id}_{m|f}
    ///   player_char_creation_{文化}_{装备id}_{m|f}
    /// 青年/成年/年龄三个菜单的参数方法会直接解引用装备表和坐骑槽，缺表就是空引用，
    /// 所以两个文化的职业映射必须全覆盖，并且给未知职业一个一定存在的兜底 id。
    /// </summary>
    internal sealed class CkeCharacterCreationBehavior : CampaignBehaviorBase, ICharacterCreationContentHandler
    {
        private const string RhodokId = "rhodok";
        private const string AmazonianId = "amazonian";
        private const string ParentMenuId = "narrative_parent_menu";
        private const string ChildhoodMenuId = "narrative_childhood_menu";
        private const string EducationMenuId = "narrative_education_menu";
        private const string YouthMenuId = "narrative_youth_menu";
        private const string MotherCharacterId = "mother_character";
        private const string FatherCharacterId = "father_character";
        private const string YouthCharacterId = "player_youth_character";
        private const string MotherAnimation = "act_character_creation_female_default_side_to_side_1";
        private const string FatherAnimation = "act_character_creation_male_default_side_to_side_1";

        /// <summary>罗多克的职业与头衔直接当装备 id 用；ModuleData 里五种父母职业、六种青年头衔的表都齐。</summary>
        private static readonly Dictionary<string, string> RhodokEquipment = new Dictionary<string, string>
        {
            { "guard", "guard" },
            { "hunter", "hunter" },
            { "herder", "herder" },
            { "merchant", "merchant" },
            { "smith", "smith" },
            { "swordsman", "swordsman" },
            { "riverman", "riverman" },
        };

        /// <summary>亚马逊的装备 id 是 1..6 的编号，与 Amazonian_Equipment.xml 里的表对应。</summary>
        private static readonly Dictionary<string, string> AmazonianEquipment = new Dictionary<string, string>
        {
            { "amazonian_warrior", "1" },
            { "amazonian_merchant", "2" },
            { "amazonian_farmer", "3" },
            { "amazonian_artisan", "4" },
            { "amazonian_scout", "5" },
            { "amazonian_noble", "6" },
            { "amazonian_commander", "1" },
            { "amazonian_infantry", "2" },
            { "amazonian_bow", "3" },
            { "amazonian_skirmisher", "4" },
            { "amazonian_cavalry", "5" },
            { "amazonian_camp", "6" },
        };

        private CharacterCreationManager _manager;
        private CharacterCreationManager _registeredManager;
        private CharacterCreationContent _getterContent;
        private int _focusToAdd = 1;
        private int _skillLevelToAdd = 10;
        private int _attributeLevelToAdd = 1;
        private SkillObject _mariner;

        public override void RegisterEvents()
        {
            CampaignEvents.OnCharacterCreationInitializedEvent.AddNonSerializedListener(this, OnCharacterCreationInitialized);
        }

        public override void SyncData(IDataStore dataStore)
        {
            // 创角内容不进存档；选出来的文化随英雄存档。
        }

        private void OnCharacterCreationInitialized(CharacterCreationManager manager)
        {
            // 同一个管理器只注册一次；重复注册会让父母/青年菜单里出现两遍同样的选项。
            if (ReferenceEquals(_registeredManager, manager))
            {
                return;
            }

            _registeredManager = manager;
            _manager = manager;
            CharacterCreationContent content = manager.CharacterCreationContent;
            _focusToAdd = content.FocusToAdd;
            _skillLevelToAdd = content.SkillLevelToAdd;
            _attributeLevelToAdd = content.AttributeLevelToAdd;

            // 战帆技能不引用 NavalDLC 程序集，按 id 取；没装战帆就退回体能。
            _mariner = Game.Current.ObjectManager.GetObject<SkillObject>("Mariner") ?? DefaultSkills.Athletics;

            // 优先级必须大于原版 800，菜单才已经建好；SortedList 同键会抛 ArgumentException，往上找空位。
            for (int priority = 41000; priority < 41100; priority++)
            {
                try
                {
                    manager.RegisterCharacterCreationContentHandler(this, priority);
                    return;
                }
                catch (ArgumentException)
                {
                }
            }

            Log.Error("[cc] 41000..41099 的处理器优先级都被占用，创角内容不会注册");
        }

        public void InitializeContent(CharacterCreationManager manager)
        {
            try
            {
                _manager = manager;
                CharacterCreationContent content = manager.CharacterCreationContent;

                // 后加的 getter 先被问到；它只在本模块两个文化下给答案，其他文化一律放行给原版。
                if (!ReferenceEquals(_getterContent, content))
                {
                    _getterContent = content;
                    content.AddEquipmentToUseGetter(TryGetEquipmentId);
                }

                int added = 0;
                added += AddCulture(manager, RhodokId);
                added += AddCulture(manager, AmazonianId);
                Log.Info("[cc] 创角文化补完：新增 " + added + " 个文化（rhodok/amazonian），处理器已就位");
            }
            catch (Exception e)
            {
                Log.Error("[cc] 补创角文化失败", e);
            }
        }

        public void AfterInitializeContent(CharacterCreationManager manager)
        {
        }

        public void OnStageCompleted(CharacterCreationStageBase stage)
        {
            string stageName = stage == null ? "<null>" : stage.GetType().Name;
            Log.Info("[cc] 创角阶段完成：" + stageName + "，当前文化=" + (SelectedCultureId() ?? "<none>"));
        }

        public void OnCharacterCreationFinalize(CharacterCreationManager manager)
        {
            CkeMusicPatches.StopCharCreationTheme();
            Log.Info("[cc] 创角结束，最终文化=" + (SelectedCultureId() ?? "<none>"));
        }

        private int AddCulture(CharacterCreationManager manager, string cultureId)
        {
            CultureObject culture = Game.Current.ObjectManager.GetObject<CultureObject>(cultureId);
            if (culture == null)
            {
                Log.Error("[cc] 找不到文化 " + cultureId + "，创角列表里不会有它");
                return 0;
            }

            manager.CharacterCreationContent.AddCharacterCreationCulture(culture, 1, 10);
            AddOptions(manager, cultureId);
            return 1;
        }

        private void AddOptions(CharacterCreationManager manager, string cultureId)
        {
            NarrativeMenu parentMenu = manager.GetNarrativeMenuWithId(ParentMenuId);
            NarrativeMenu childhoodMenu = manager.GetNarrativeMenuWithId(ChildhoodMenuId);
            NarrativeMenu educationMenu = manager.GetNarrativeMenuWithId(EducationMenuId);
            NarrativeMenu youthMenu = manager.GetNarrativeMenuWithId(YouthMenuId);
            if (parentMenu == null || youthMenu == null)
            {
                Log.Error("[cc] 找不到叙事菜单（父母=" + (parentMenu != null) + "，青年=" + (youthMenu != null)
                    + "），" + cultureId + " 的创角选项没补上");
                return;
            }

            List<CreationOption> options = cultureId == RhodokId ? BuildRhodokOptions() : BuildAmazonianOptions();
            foreach (CreationOption option in options)
            {
                NarrativeMenu menu;
                switch (option.MenuId)
                {
                    case ParentMenuId: menu = parentMenu; break;
                    case ChildhoodMenuId: menu = childhoodMenu; break;
                    case EducationMenuId: menu = educationMenu; break;
                    case YouthMenuId: menu = youthMenu; break;
                    default: menu = null; break;
                }

                if (menu == null)
                {
                    continue;
                }

                NarrativeMenuOptionOnSelectDelegate onSelect = option.MenuId == ParentMenuId || option.MenuId == YouthMenuId
                    ? new NarrativeMenuOptionOnSelectDelegate(delegate(CharacterCreationManager cm) { Select(cm, option); })
                    : null;

                menu.AddNarrativeMenuOption(new NarrativeMenuOption(
                    option.Id,
                    new TextObject(option.Title),
                    new TextObject(option.Description),
                    delegate(NarrativeMenuOptionArgs args) { ApplyArgs(args, option); },
                    delegate(CharacterCreationManager cm) { return IsCulture(cm, option.CultureId); },
                    onSelect,
                    null));
            }

            Log.Info("[cc] " + cultureId + " 补了 " + options.Count + " 个创角叙事选项");
        }

        private void ApplyArgs(NarrativeMenuOptionArgs args, CreationOption option)
        {
            args.SetAffectedSkills(option.Skills);
            args.SetFocusToSkills(option.Focus);
            args.SetLevelToSkills(_skillLevelToAdd);
            args.SetLevelToAttribute(option.Attribute, option.AttributeLevel);
        }

        private void Select(CharacterCreationManager cm, CreationOption option)
        {
            try
            {
                string equipmentId = ResolveEquipmentKey(option.CultureId, option.Key);
                if (option.MenuId == YouthMenuId)
                {
                    string gender = Hero.MainHero.IsFemale ? "f" : "m";
                    MBEquipmentRoster roster = Roster("player_char_creation_" + option.CultureId + "_" + equipmentId + "_" + gender);
                    string titleType = option.Key;
                    if (roster == null)
                    {
                        // 青年、成年、年龄三个菜单的参数方法会直接解引用这张表，缺表就是空引用；
                        // 退回本文化一定存在的头衔，宁可装备朴素也不能让创角卡死。
                        titleType = option.CultureId == RhodokId ? "guard" : "amazonian_warrior";
                        equipmentId = ResolveEquipmentKey(option.CultureId, titleType);
                        roster = Roster("player_char_creation_" + option.CultureId + "_" + equipmentId + "_" + gender);
                    }

                    cm.CharacterCreationContent.SelectedTitleType = titleType;
                    foreach (NarrativeMenuCharacter character in cm.CurrentMenu.Characters)
                    {
                        if (character.StringId != YouthCharacterId)
                        {
                            continue;
                        }

                        character.SetAnimationId(option.AnimationId);
                        if (roster != null)
                        {
                            character.SetEquipment(roster);
                        }
                    }

                    return;
                }

                cm.CharacterCreationContent.SetParentOccupation(option.Key);
                MBEquipmentRoster mother = Roster("mother_char_creation_" + equipmentId + "_" + option.CultureId);
                MBEquipmentRoster father = Roster("father_char_creation_" + equipmentId + "_" + option.CultureId);
                foreach (NarrativeMenuCharacter character in cm.CurrentMenu.Characters)
                {
                    if (character.StringId == MotherCharacterId)
                    {
                        if (mother != null)
                        {
                            character.SetEquipment(mother);
                        }

                        character.SetAnimationId(MotherAnimation);
                    }
                    else if (character.StringId == FatherCharacterId)
                    {
                        if (father != null)
                        {
                            character.SetEquipment(father);
                        }

                        character.SetAnimationId(FatherAnimation);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("[cc] 选项 " + option.Id + " 生效失败", e);
            }
        }

        /// <summary>装备 id 解析：未知职业给一个一定存在的兜底，绝不让原版拼出不存在的表。</summary>
        internal static string ResolveEquipmentKey(string cultureId, string key)
        {
            Dictionary<string, string> map = cultureId == RhodokId ? RhodokEquipment : AmazonianEquipment;
            string equipmentId;
            if (key != null && map.TryGetValue(key, out equipmentId))
            {
                return equipmentId;
            }

            return cultureId == RhodokId ? "guard" : "1";
        }

        private bool TryGetEquipmentId(string occupationId, out string equipmentId)
        {
            string cultureId = SelectedCultureId();
            if (cultureId == RhodokId || cultureId == AmazonianId)
            {
                equipmentId = ResolveEquipmentKey(cultureId, occupationId);
                return true;
            }

            equipmentId = null;
            return false;
        }

        private string SelectedCultureId()
        {
            if (_manager == null)
            {
                return null;
            }

            CultureObject culture = _manager.CharacterCreationContent.SelectedCulture;
            return culture == null ? null : culture.StringId;
        }

        private static bool IsCulture(CharacterCreationManager cm, string cultureId)
        {
            CultureObject culture = cm.CharacterCreationContent.SelectedCulture;
            return culture != null && culture.StringId == cultureId;
        }

        private static MBEquipmentRoster Roster(string id)
        {
            MBEquipmentRoster roster = Game.Current.ObjectManager.GetObject<MBEquipmentRoster>(id);
            if (roster == null)
            {
                Log.Error("[cc] 缺少装备表 " + id);
            }

            return roster;
        }

        private CreationOption Parent(string cultureId, string id, string title, string description, string occupation,
            SkillObject[] skills, int focus, CharacterAttribute attribute, int attributeLevel)
        {
            return new CreationOption(cultureId, ParentMenuId, id, title, description, occupation, MotherAnimation, skills, focus, attribute, attributeLevel);
        }

        private CreationOption StageOption(string cultureId, string menuId, string id, string title, string description,
            SkillObject[] skills, int focus, CharacterAttribute attribute, int attributeLevel)
        {
            return new CreationOption(cultureId, menuId, id, title, description, null, null, skills, focus, attribute, attributeLevel);
        }

        private CreationOption Youth(string cultureId, string id, string title, string description, string titleType,
            string animationId, SkillObject[] skills, int focus, CharacterAttribute attribute, int attributeLevel)
        {
            return new CreationOption(cultureId, YouthMenuId, id, title, description, titleType, animationId, skills, focus, attribute, attributeLevel);
        }

        private List<CreationOption> BuildRhodokOptions()
        {
            List<CreationOption> list = new List<CreationOption>();

            // 父母：五种出身，对应 ModuleData 里的 guard/hunter/smith/herder/merchant 五套装备。
            list.Add(Parent(RhodokId, "rhodok_parent_pike_retainer", "{=cke_cc_rhodok_parent_pike}长枪氏族扈从",
                "{=cke_cc_rhodok_parent_pike_desc}你的家族曾作为罗多克氏族领主的长枪卫队，在方阵中手持长枪长大。",
                "guard", new[] { DefaultSkills.Polearm }, 2, DefaultCharacterAttributes.Vigor, _attributeLevelToAdd));
            list.Add(Parent(RhodokId, "rhodok_parent_crossbow_guild", "{=cke_cc_rhodok_parent_crossbow}弩手行会成员",
                "{=cke_cc_rhodok_parent_crossbow_desc}你的父母是弩箭公会的一名资深成员——既是工匠，也是神射手。",
                "hunter", new[] { DefaultSkills.Crossbow }, 2, DefaultCharacterAttributes.Control, _attributeLevelToAdd));
            list.Add(Parent(RhodokId, "rhodok_parent_bladesmith", "{=cke_cc_rhodok_parent_smith}刀匠之家",
                "{=cke_cc_rhodok_parent_smith_desc}你的家族为城镇卫队锻造并测试刀剑；你在学会识字之前就已经挥舞过剑了。",
                "smith", new[] { DefaultSkills.OneHanded }, 2, DefaultCharacterAttributes.Vigor, _attributeLevelToAdd));
            list.Add(Parent(RhodokId, "rhodok_parent_highland_shepherd", "{=cke_cc_rhodok_parent_herder}高地牧羊人",
                "{=cke_cc_rhodok_parent_herder_desc}你的家人在高地山口放牧，这使你变得强健且脚步稳健。",
                "herder", new[] { DefaultSkills.Athletics, DefaultSkills.Scouting }, _focusToAdd, DefaultCharacterAttributes.Endurance, _attributeLevelToAdd));
            list.Add(Parent(RhodokId, "rhodok_parent_town_merchant", "{=cke_cc_rhodok_parent_merchant}城镇商人",
                "{=cke_cc_rhodok_parent_merchant_desc}你的家人在罗多克城镇经营着一个贸易摊位；你从小就在数钱和讨价还价中长大。",
                "merchant", new[] { DefaultSkills.Trade, DefaultSkills.Charm }, _focusToAdd, DefaultCharacterAttributes.Social, _attributeLevelToAdd));

            // 童年与教育：沿用罗多克文化专属选项。
            list.Add(StageOption(RhodokId, ChildhoodMenuId, "rhodok_childhood_pike", "{=cke_cc_rhodok_child_pike}你在军营里训练",
                "{=cke_cc_rhodok_child_pike_desc}小时候，你和年长的男孩们一起拿着练习长矛进行操练。",
                new[] { DefaultSkills.Polearm }, 1, DefaultCharacterAttributes.Vigor, _attributeLevelToAdd));
            list.Add(StageOption(RhodokId, ChildhoodMenuId, "rhodok_childhood_crossbow", "{=cke_cc_rhodok_child_crossbow}你在弩箭靶场的练习",
                "{=cke_cc_rhodok_child_crossbow_desc}你在公会靶场上对着草靶子射击，度过了你的青春。",
                new[] { DefaultSkills.Crossbow }, 1, DefaultCharacterAttributes.Control, _attributeLevelToAdd));
            list.Add(StageOption(RhodokId, ChildhoodMenuId, "rhodok_childhood_billmen", "{=cke_cc_rhodok_child_bill}在田间挥舞农具与钩镰",
                "{=cke_cc_rhodok_child_bill_desc}你在田间挥舞着镰刀长大——在罗多克人的手中，农具变成了武器。",
                new[] { DefaultSkills.OneHanded }, 1, DefaultCharacterAttributes.Vigor, _attributeLevelToAdd));
            list.Add(StageOption(RhodokId, ChildhoodMenuId, "rhodok_childhood_marsh_hunter", "{=cke_cc_rhodok_child_marsh}在河畔沼泽猎取动物",
                "{=cke_cc_rhodok_child_marsh_desc}你在河畔的狩猎技巧非同寻常。",
                new[] { DefaultSkills.Throwing, _mariner }, 1, DefaultCharacterAttributes.Control, _attributeLevelToAdd));
            list.Add(StageOption(RhodokId, ChildhoodMenuId, "rhodok_childhood_mountain", "{=cke_cc_rhodok_child_mountain}经常漫步山间小径",
                "{=cke_cc_rhodok_child_mountain_desc}你攀爬过高地山口，变得动作敏捷且脚步稳健。",
                new[] { DefaultSkills.Athletics, DefaultSkills.Scouting }, _focusToAdd, DefaultCharacterAttributes.Endurance, _attributeLevelToAdd));

            list.Add(StageOption(RhodokId, EducationMenuId, "rhodok_education_militia", "{=cke_cc_rhodok_edu_militia}与城镇民兵一起训练",
                "{=cke_cc_rhodok_edu_militia_desc}你与镇上的民兵一起操练，无论是刀剑还是弩箭，学习如何坚守防线。",
                new[] { DefaultSkills.OneHanded, DefaultSkills.Crossbow }, 1, DefaultCharacterAttributes.Endurance, _attributeLevelToAdd));
            list.Add(StageOption(RhodokId, EducationMenuId, "rhodok_education_guild", "{=cke_cc_rhodok_edu_guild}在当地行会当学徒",
                "{=cke_cc_rhodok_edu_guild_desc}你在罗多克公会当学徒，将你的日子在训练场的长矛和锻炉之间分配。",
                new[] { DefaultSkills.Polearm, DefaultSkills.Crafting }, 1, DefaultCharacterAttributes.Endurance, 1));
            list.Add(StageOption(RhodokId, EducationMenuId, "rhodok_education_scholar", "{=cke_cc_rhodok_edu_scholar}担任河畔仲裁者",
                "{=cke_cc_rhodok_edu_scholar_desc}你学会了在河畔集会上调解纠纷，赢得了山民与河民的信任。",
                new[] { DefaultSkills.Charm, DefaultSkills.Leadership }, _focusToAdd, DefaultCharacterAttributes.Social, _attributeLevelToAdd));

            // 青年：六种出路，头衔决定最终装备。
            list.Add(Youth(RhodokId, "rhodok_youth_pike", "{=cke_cc_rhodok_youth_pike}在长矛墙中服役",
                "{=cke_cc_rhodok_youth_pike_desc}你作为一名年轻士兵加入了著名的罗多克长矛方阵，同时装备了长矛和副武器。",
                "guard", "act_childhood_grit", new[] { DefaultSkills.Polearm, DefaultSkills.OneHanded }, 1, DefaultCharacterAttributes.Vigor, _attributeLevelToAdd));
            list.Add(Youth(RhodokId, "rhodok_youth_crossbow", "{=cke_cc_rhodok_youth_crossbow}以弩兵的身份作战",
                "{=cke_cc_rhodok_youth_crossbow_desc}你在敌人方阵合拢之前就向他们射出了弩箭。",
                "hunter", "act_childhood_streets", new[] { DefaultSkills.Crossbow }, 2, DefaultCharacterAttributes.Control, _attributeLevelToAdd));
            list.Add(Youth(RhodokId, "rhodok_youth_swordsman", "{=cke_cc_rhodok_youth_swordsman}作为城镇守卫队的剑士站岗",
                "{=cke_cc_rhodok_youth_swordsman_desc}你手持长剑与圆盾为镇守队效力，维持着秩序并保管着守卫队长的账本。",
                "swordsman", "act_childhood_grit", new[] { DefaultSkills.OneHanded, DefaultSkills.Steward }, 1, DefaultCharacterAttributes.Vigor, _attributeLevelToAdd));
            list.Add(Youth(RhodokId, "rhodok_youth_rhodok_way", "{=cke_cc_rhodok_youth_riverman}学会了罗多克人的战斗方式",
                "{=cke_cc_rhodok_youth_riverman_desc}你采取了罗多克人的方式——弩箭与船只兼备——守卫着河流要道。",
                "riverman", "act_childhood_streets", new[] { DefaultSkills.Crossbow, _mariner }, 1, DefaultCharacterAttributes.Control, _attributeLevelToAdd));
            list.Add(Youth(RhodokId, "rhodok_youth_outrider", "{=cke_cc_rhodok_youth_herder}巡逻高地",
                "{=cke_cc_rhodok_youth_herder_desc}你作为侦察兵穿行于山隘之间，变得难以追踪。",
                "herder", "act_childhood_grit", new[] { DefaultSkills.Athletics, DefaultSkills.Scouting }, _focusToAdd, DefaultCharacterAttributes.Endurance, _attributeLevelToAdd));
            list.Add(Youth(RhodokId, "rhodok_youth_caravan", "{=cke_cc_rhodok_youth_merchant}曾担任商队护卫",
                "{=cke_cc_rhodok_youth_merchant_desc}你护送商队穿过山隘，学会了洞察人心。",
                "merchant", "act_childhood_streets", new[] { DefaultSkills.Riding, DefaultSkills.Trade }, _focusToAdd, DefaultCharacterAttributes.Social, _attributeLevelToAdd));

            return list;
        }

        private List<CreationOption> BuildAmazonianOptions()
        {
            List<CreationOption> list = new List<CreationOption>();

            // 文本 id 沿用上游亚马逊模组，ModuleData 的中英文语言文件里已经有对应条目。
            list.Add(Parent(AmazonianId, "amazonian_parent_warrior_option", "{=ama.create.parent.warrior}Junior Amazon Princess's Bodyguards",
                "{=ama.create.parent.warrior.desc}Your mother guarded one of the Junior Amazon Princesses. During her service, she met a Servant who had arrived in Amazonia from distant lands, and she fell in love with him.",
                "amazonian_warrior", new[] { DefaultSkills.OneHanded, DefaultSkills.Polearm }, _focusToAdd, DefaultCharacterAttributes.Vigor, _attributeLevelToAdd));
            list.Add(Parent(AmazonianId, "amazonian_parent_merchant_option", "{=ama.create.parent.merchant}Wine Merchants",
                "{=ama.create.parent.merchant.desc}Your parents were wine traders, and their craft granted your family access to every Amazonian hall. You were also taught reading, writing, and sums.",
                "amazonian_merchant", new[] { DefaultSkills.Trade, DefaultSkills.Charm }, _focusToAdd, DefaultCharacterAttributes.Social, _attributeLevelToAdd));
            list.Add(Parent(AmazonianId, "amazonian_parent_farmer_option", "{=ama.create.parent.farmer}Freeholders",
                "{=ama.create.parent.farmer.desc}Your family held a small freehold. They were no brave warriors, but they worked the land and fed the kingdom as free folk.",
                "amazonian_farmer", new[] { DefaultSkills.Athletics, DefaultSkills.Polearm }, _focusToAdd, DefaultCharacterAttributes.Endurance, _attributeLevelToAdd));
            list.Add(Parent(AmazonianId, "amazonian_parent_artisan_option", "{=ama.create.parent.artisan}Blacksmiths",
                "{=ama.create.parent.artisan.desc}Your parents plied a profitable and highly honoured trade in these parts — forging swords and armour for the Amazons. You, too, have wielded the hammer.",
                "amazonian_artisan", new[] { DefaultSkills.Crafting, DefaultSkills.Crossbow }, _focusToAdd, DefaultCharacterAttributes.Control, _attributeLevelToAdd));
            list.Add(Parent(AmazonianId, "amazonian_parent_noble_option", "{=ama.create.parent.noble}Nobles",
                "{=ama.create.parent.noble.desc}Your mother was an amazonian priestess who seduced a noble lord from foreign lands. Though you never knew your father, you inherited his keen mind and his talent for command.",
                "amazonian_noble", new[] { DefaultSkills.Leadership, DefaultSkills.Steward }, _focusToAdd, DefaultCharacterAttributes.Intelligence, _attributeLevelToAdd));
            list.Add(Parent(AmazonianId, "amazonian_parent_scout_option", "{=ama.create.parent.scout}Scouts",
                "{=ama.create.parent.scout.desc}Your parents were lowborn and penniless folk from the countryside. So they took up the sword to secure a future for you. Before long, your mother proved herself a scout of uncommon skill.",
                "amazonian_scout", new[] { DefaultSkills.Scouting, DefaultSkills.Bow }, _focusToAdd, DefaultCharacterAttributes.Intelligence, _attributeLevelToAdd));

            list.Add(Youth(AmazonianId, "amazonian_youth_commander_option", "{=ama.create.youth.commander}served a Junior Amazon Princess.",
                "{=ama.create.youth.commander.desc}You assisted the Junior Amazon Princess with tasks both small and great. You attended war councils and even gained your first taste of battle. You were remembered as a reliable squire.",
                "amazonian_commander", "act_childhood_grit", new[] { DefaultSkills.Steward, DefaultSkills.Tactics }, _focusToAdd, DefaultCharacterAttributes.Intelligence, _attributeLevelToAdd));
            list.Add(Youth(AmazonianId, "amazonian_youth_infantry_option", "{=ama.create.youth.infantry}fought in fistfights.",
                "{=ama.create.youth.infantry.desc}No brawl went by without your involvement. One day, you had the wit to show up at a tournament, and the Amazons took note of your mettle. The local garrison trained you in the art of close combat.",
                "amazonian_infantry", "act_childhood_grit", new[] { DefaultSkills.OneHanded, DefaultSkills.Polearm }, _focusToAdd, DefaultCharacterAttributes.Vigor, _attributeLevelToAdd));
            list.Add(Youth(AmazonianId, "amazonian_youth_bow_option", "{=ama.create.youth.bows}learned archery.",
                "{=ama.create.youth.bows.desc}The Amazon Sagittarius taught you to shoot a bow. Though you are still far from their level of skill, you have made solid progress. One of the Sagittaris even bought you a bow and arrows.",
                "amazonian_bow", "act_childhood_streets", new[] { DefaultSkills.Bow, DefaultSkills.Athletics }, _focusToAdd, DefaultCharacterAttributes.Endurance, _attributeLevelToAdd));
            list.Add(Youth(AmazonianId, "amazonian_youth_skirmisher_option", "{=ama.create.youth.skirmisher}trained with the Servants.",
                "{=ama.create.youth.skirmisher.desc}You were captivated by the Servants' tales of distant lands, military campaigns, and glorious deeds. You longed so much to prove yourself that the Servants allowed you to train alongside them.",
                "amazonian_skirmisher", "act_childhood_grit", new[] { DefaultSkills.Throwing, DefaultSkills.Athletics }, _focusToAdd, DefaultCharacterAttributes.Control, _attributeLevelToAdd));
            list.Add(Youth(AmazonianId, "amazonian_youth_cavalry_option", "{=ama.create.youth.cavalry}worked in the stables.",
                "{=ama.create.youth.cavalry.desc}You seemed destined to muck out stalls, but one day you saddled a frightened donkey — and soon you were trusted to feed the horses. In time, the local Amazonian Noble's Daughter recognised your talent. She often took you along to patrol the surrounding lands.",
                "amazonian_cavalry", "act_childhood_streets", new[] { DefaultSkills.Riding, DefaultSkills.Polearm }, _focusToAdd, DefaultCharacterAttributes.Vigor, _attributeLevelToAdd));
            list.Add(Youth(AmazonianId, "amazonian_youth_camp_option", "{=ama.create.youth.camp}befriended a priestess.",
                "{=ama.create.youth.camp.desc}You often visited the Temple of the Mother, where you took part in sacred rites, read books, and conversed with the priestesses. One such priestess taught you skills no less important than wielding a sword or loosing arrows.",
                "amazonian_camp", "act_childhood_grit", new[] { DefaultSkills.Roguery, DefaultSkills.Charm }, _focusToAdd, DefaultCharacterAttributes.Cunning, _attributeLevelToAdd));

            return list;
        }

        /// <summary>一条创角选项：文化、所在菜单、文本、 occupation/头衔，以及它带来的技能与属性。</summary>
        private sealed class CreationOption
        {
            internal readonly string CultureId;
            internal readonly string MenuId;
            internal readonly string Id;
            internal readonly string Title;
            internal readonly string Description;
            internal readonly string Key;
            internal readonly string AnimationId;
            internal readonly SkillObject[] Skills;
            internal readonly int Focus;
            internal readonly CharacterAttribute Attribute;
            internal readonly int AttributeLevel;

            internal CreationOption(string cultureId, string menuId, string id, string title, string description, string key,
                string animationId, SkillObject[] skills, int focus, CharacterAttribute attribute, int attributeLevel)
            {
                CultureId = cultureId;
                MenuId = menuId;
                Id = id;
                Title = title;
                Description = description;
                Key = key;
                AnimationId = animationId;
                Skills = skills;
                Focus = focus;
                Attribute = attribute;
                AttributeLevel = attributeLevel;
            }
        }
    }
}
