using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.ObjectSystem;
using CoopBridge;

namespace AffixLoot
{
    /// <summary>
    /// 附魔台（词缀重构台）。
    ///
    /// 为什么是"重构"而不是卡拉狄亚那种自由组合：
    ///   卡拉狄亚在附魔那一刻 new 一个 ItemModifier，把玩家选的几条属性拼进去。
    ///   我们在 Coop 下不能 new（会被改名、不进 MBObjectManager、反查不到 → 白板），
    ///   所以组合是构建期枚举好的静态条目（al_c_&lt;组&gt;_r&lt;档&gt;_&lt;词缀…&gt;），
    ///   玩家做的是"从表里挑"，而不是"现拼一个"。
    ///
    /// 材料是**真物品**（al_gem_1..8），不是 CampaignBehavior 里的字典。
    /// 这样"扣宝石 / 给宝石 / 换词缀"全都是 ItemRoster 的增删，
    /// 而 ItemRoster 的增删 Coop 本来就会同步——材料层不需要任何自定义网络代码。
    ///
    /// 联机时客户端**不写**物品栏（写了也只有本机生效，下一次 roster 对账就回弹）：
    /// 点确认后只发一条同步命令（EnchantSync），服务端校验归属并一次性提交，
    /// 客户端收到回执才提示结果并刷新界面。单机仍然在本进程里直接调 EnchantLogic。
    /// </summary>
    internal sealed class EnchantBehavior : CampaignBehaviorBase
    {
        private const string WorkshopMenuId = "affix_enchant_workshop";
        private const string EntryOptionId = "affix_enchant_enter";

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
        }

        public override void SyncData(IDataStore dataStore)
        {
            // 材料是物品，不需要存 behaviour 数据；这里刻意什么都不存。
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                AddMenus(starter);
            }
            catch (Exception e)
            {
                Log.Error("[enchant] 注册附魔台菜单失败: " + e.Message);
            }
        }

        private static void AddMenus(CampaignGameStarter starter)
        {
            string intro = "附魔台\n\n"
                + "把带词缀的装备拆成宝石；把同档宝石按 3 合 1 升档；消耗宝石给装备打上"
                + "组合词缀（档位越高，能选的词缀条数越多）。";

            EnchantBehavior self = Active;
            if (self == null)
            {
                Log.Error("[enchant] 没有可用的 EnchantBehavior 实例，跳过注册");
                return;
            }

            starter.AddGameMenu(WorkshopMenuId, intro, null);
            starter.AddGameMenuOption(WorkshopMenuId, "affix_enchant_disenchant", "分解词缀装备",
                delegate(MenuCallbackArgs args) { args.optionLeaveType = GameMenuOption.LeaveType.Submenu; return true; },
                delegate(MenuCallbackArgs args) { self.ShowDisenchant(); }, false, 0, false, null);
            starter.AddGameMenuOption(WorkshopMenuId, "affix_enchant_disenchant_all", "一键分解全部",
                delegate(MenuCallbackArgs args) { args.optionLeaveType = GameMenuOption.LeaveType.Submenu; return true; },
                delegate(MenuCallbackArgs args) { self.ShowDisenchantAll(); }, false, 1, false, null);
            starter.AddGameMenuOption(WorkshopMenuId, "affix_enchant_upgrade", "合成宝石",
                delegate(MenuCallbackArgs args) { args.optionLeaveType = GameMenuOption.LeaveType.Submenu; return true; },
                delegate(MenuCallbackArgs args) { self.ShowUpgrade(); }, false, 2, false, null);
            starter.AddGameMenuOption(WorkshopMenuId, "affix_enchant_apply", "附魔装备",
                delegate(MenuCallbackArgs args) { args.optionLeaveType = GameMenuOption.LeaveType.Submenu; return true; },
                delegate(MenuCallbackArgs args) { self.ShowEnchant(); }, false, 3, false, null);
            starter.AddGameMenuOption(WorkshopMenuId, "affix_enchant_leave", "离开",
                delegate(MenuCallbackArgs args) { args.optionLeaveType = GameMenuOption.LeaveType.Leave; return true; },
                delegate(MenuCallbackArgs args) { GameMenu.SwitchToMenu(BackMenuId()); }, true, -1, false, null);

            AddEntry(starter, "town");
            AddEntry(starter, "castle");

            Log.Info("[enchant] 附魔台菜单已注册（town/castle → " + WorkshopMenuId + "）");
        }

        /// <summary>当前战役里的实例（AddBehavior 时就记下来，菜单闭包直接用它）。</summary>
        private static EnchantBehavior _active;

        private static EnchantBehavior Active
        {
            get
            {
                if (_active != null)
                {
                    return _active;
                }
                try
                {
                    _active = Campaign.Current == null ? null : Campaign.Current.GetCampaignBehavior<EnchantBehavior>();
                }
                catch
                {
                    _active = null;
                }
                return _active;
            }
        }

        public EnchantBehavior()
        {
            _active = this;
        }

        private static void AddEntry(CampaignGameStarter starter, string sourceMenuId)
        {
            try
            {
                starter.AddGameMenuOption(sourceMenuId, sourceMenuId + "_" + EntryOptionId, "去附魔台",
                    delegate(MenuCallbackArgs args) { args.optionLeaveType = GameMenuOption.LeaveType.Submenu; return true; },
                    delegate(MenuCallbackArgs args) { EnterWorkshop(); }, false, 7, false, null);
            }
            catch (Exception e)
            {
                Log.Warn("[enchant] 给 " + sourceMenuId + " 加附魔台入口失败: " + e.Message);
            }
        }

        /// <summary>
        /// 进附魔台。联机下**可以进**——操作会发到服务端执行（见 Net\AffixNet.cs），
        /// 客户端不再直接改物品栏（那样 Coop 不会同步，会复制/回滚）。
        /// </summary>
        private static void EnterWorkshop()
        {
            Log.Info("[enchant] 点了「去附魔台」（联机=" + PlayerScope.CoopAvailable + "）");
            GameMenu.SwitchToMenu(WorkshopMenuId);
        }

        private static string BackMenuId()
        {
            Settlement settlement = Settlement.CurrentSettlement;
            return settlement != null && settlement.IsCastle ? "castle" : "town";
        }

        // ── 分解 ───────────────────────────────────────────────────────────
        private void ShowDisenchant()
        {
            try
            {
                MobileParty party = LocalParty();
                if (party == null)
                {
                    Message("找不到你的队伍。", Colors.Red);
                    return;
                }

                ItemRoster roster = party.ItemRoster;
                List<InquiryElement> elements = new List<InquiryElement>();
                // 以前这里写死 `elements.Count < 60`，背包里词缀装备一多就只显示前 60 件——
                // 看起来像"东西没给我列全"。现在整包都列（列表本身能滚 + 能搜）。
                for (int i = 0; i < roster.Count; i++)
                {
                    ItemRosterElement entry = roster.GetElementCopyAtIndex(i);
                    if (entry.Amount <= 0)
                    {
                        continue;
                    }

                    RarityTier rarity = EnchantLogic.RarityOf(entry.EquipmentElement.ItemModifier);
                    if (rarity == null)
                    {
                        continue;
                    }

                    EquipmentElement element = entry.EquipmentElement;
                    int yield = Math.Max(1, AffixLootSubModule.Cfg.EnchantDisenchantYield);
                    string title = ItemName(element) + " ×" + entry.Amount;
                    // 悬停预览：基础物品 + 词缀 + 数值（见 Core\ItemPreview.cs）
                    string hint = ItemPreview.Build(element,
                        "拆成：" + rarity.Name + "宝石 ×" + yield + "（本次只拆 1 件）");
                    elements.Add(new InquiryElement(element, title, ItemPreview.Icon(element.Item), true, hint));
                }

                if (elements.Count == 0)
                {
                    Message("背包里没有可分解的词缀装备。", Colors.Yellow);
                    return;
                }

                MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                    "分解词缀装备",
                    "选中的装备会被拆成对应档位的宝石（每件 1 颗）。要一次拆光全部，用上一层的「一键分解全部」。",
                    elements, true, 1, elements.Count, "分解", "取消",
                    delegate(List<InquiryElement> selected) { DoDisenchant(selected); }, null, string.Empty, true), true, false);
                Log.Info("[enchant] 分解列表：列出 " + elements.Count + " 种词缀装备（整包扫描，" + roster.Count + " 个格子）");
            }
            catch (Exception e)
            {
                Log.Error("[enchant] 打开分解界面失败: " + e.Message);
            }
        }

        private void DoDisenchant(List<InquiryElement> selected)
        {
            try
            {
                MobileParty party = LocalParty();
                if (party == null || selected == null)
                {
                    return;
                }

                List<EquipmentElement> elements = new List<EquipmentElement>();
                for (int i = 0; i < selected.Count; i++)
                {
                    object id = selected[i].Identifier;
                    if (id is EquipmentElement)
                    {
                        elements.Add((EquipmentElement)id);
                    }
                }

                if (elements.Count == 0)
                {
                    Message("没有分解任何装备。", Colors.Yellow);
                    return;
                }

                if (PlayerScope.CoopAvailable)
                {
                    SendDisenchant(elements);
                    return;
                }

                string text;
                string error;
                if (!EnchantLogic.TryDisenchant(party.ItemRoster, elements,
                        Math.Max(1, AffixLootSubModule.Cfg.EnchantDisenchantYield), out text, out error))
                {
                    Message(error, Colors.Yellow);
                    return;
                }

                Message(text, Colors.Cyan);
                Log.Info("[enchant] " + text);
            }
            catch (Exception e)
            {
                Log.Error("[enchant] 分解失败: " + e.Message);
            }
        }

        // ── 一键分解（全部）───────────────────────────────────────────────
        // 原版多选弹窗只有一个底部按钮（另一个是右上角那个 X），塞不下并排的两个按钮；
        // 所以「一键」做成附魔台菜单里紧接着「分解词缀装备」的第二项：点一下 + 确认 = 全拆。
        private void ShowDisenchantAll()
        {
            try
            {
                MobileParty party = LocalParty();
                if (party == null)
                {
                    Message("找不到你的队伍。", Colors.Red);
                    return;
                }

                int count = EnchantLogic.CountDisenchantable(party.ItemRoster);
                if (count <= 0)
                {
                    Message("背包里没有可分解的词缀装备。", Colors.Yellow);
                    return;
                }

                int yield = Math.Max(1, AffixLootSubModule.Cfg.EnchantDisenchantYield);
                Log.Info("[enchant] 一键分解：确认框，共 " + count + " 件");

                InformationManager.ShowInquiry(new InquiryData(
                    "一键分解全部",
                    "背包里一共有 " + count + " 件带词缀的装备（叠放的按件数算，每件给 " + yield + " 颗同档宝石）。\n"
                    + "全部拆成宝石？拆掉的装备找不回来。",
                    true, true, "全部拆掉", "取消",
                    delegate { ConfirmDisenchantAll(); }, null, string.Empty));
            }
            catch (Exception e)
            {
                Log.Error("[enchant] 打开一键分解确认框失败: " + e.Message);
            }
        }

        private void ConfirmDisenchantAll()
        {
            try
            {
                MobileParty party = LocalParty();
                if (party == null)
                {
                    Message("找不到你的队伍。", Colors.Red);
                    return;
                }

                if (PlayerScope.CoopAvailable)
                {
                    SendDisenchantAll();
                    return;
                }

                string text;
                string error;
                if (!EnchantLogic.TryDisenchantAll(party.ItemRoster,
                        Math.Max(1, AffixLootSubModule.Cfg.EnchantDisenchantYield), out text, out error))
                {
                    Message(error, Colors.Yellow);
                    return;
                }

                Message(text, Colors.Cyan);
                Log.Info("[enchant] " + text);
            }
            catch (Exception e)
            {
                Log.Error("[enchant] 一键分解失败: " + e.Message);
            }
        }

        // ── 联机：把操作发给服务端执行（客户端改物品栏不会同步）────────────
        // 走同步内核的 C 命令（EnchantSync）：客户端只发、**不改本地**，
        // 服务端校验归属后一次性提交，回执（见 OnServerReply）到了才刷新界面。

        private void SendDisenchant(List<EquipmentElement> elements)
        {
            int count = 0;
            for (int i = 0; i < elements.Count; i++)
            {
                if (elements[i].Item != null)
                {
                    count++;
                }
            }

            if (count == 0)
            {
                Message("没有分解任何装备。", Colors.Yellow);
                return;
            }

            Log.Info("[enchant] 准备发送分解请求: " + count + " 件（联机）");
            if (EnchantSync.RequestDisenchant(elements))
            {
                Message("已提交到服务器：" + count + " 件装备，等服务器回执。", Colors.Cyan);
            }
        }

        private void SendDisenchantAll()
        {
            // 不带物品清单：服务端自己扫背包（几百件也不会把消息撑大）
            Log.Info("[enchant] 准备发送一键分解请求（联机）");
            if (EnchantSync.RequestDisenchantAll())
            {
                Message("已提交到服务器：把背包里所有词缀装备都拆了，等服务器回执。", Colors.Cyan);
            }
        }

        private void SendUpgrade(int level, int times, RarityTier from, RarityTier to)
        {
            // 只发档位：能合成几颗、扣多少颗，都由服务端按它自己的配置和物品栏算（客户端算的不作数）。
            Log.Info("[enchant] 准备发送合成请求: 档位=" + level + "（联机）");
            if (EnchantSync.RequestUpgrade(level))
            {
                Message("已提交到服务器：合成 " + from.Name + "宝石（预计 " + times + " 颗" + to.Name + "宝石），"
                    + "等服务器回执。", Colors.Cyan);
            }
        }

        // ── 合成宝石 ───────────────────────────────────────────────────────
        private void ShowUpgrade()
        {
            try
            {
                MobileParty party = LocalParty();
                if (party == null)
                {
                    Message("找不到你的队伍。", Colors.Red);
                    return;
                }

                int ratio = Math.Max(2, AffixLootSubModule.Cfg.EnchantUpgradeRatio);
                List<InquiryElement> elements = new List<InquiryElement>();
                for (int level = 1; level < RarityTable.Count; level++)
                {
                    int have = EnchantLogic.CountGems(party.ItemRoster, level);
                    if (have < ratio)
                    {
                        continue;
                    }
                    RarityTier from = RarityTable.Get(level);
                    RarityTier to = RarityTable.Get(level + 1);
                    if (from == null || to == null)
                    {
                        continue;
                    }
                    int times = have / ratio;
                    string title = from.Name + "宝石 ×" + have + " → " + to.Name + "宝石 ×" + times;
                    string hint = "消耗 " + (times * ratio) + " 颗" + from.Name + "宝石，剩 " + (have - times * ratio) + " 颗";
                    elements.Add(new InquiryElement(level, title, null, true, hint));
                }

                if (elements.Count == 0)
                {
                    Message("没有能合成的宝石（每 " + ratio + " 颗同档合 1 颗高一档）。", Colors.Yellow);
                    return;
                }

                MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                    "合成宝石",
                    "每 " + ratio + " 颗同档宝石合成 1 颗高一档；一次把所有够数的都合掉。",
                    elements, true, 1, 1, "合成", "取消",
                    delegate(List<InquiryElement> selected) { DoUpgrade(selected, ratio); }, null, string.Empty, false), true, false);
            }
            catch (Exception e)
            {
                Log.Error("[enchant] 打开合成界面失败: " + e.Message);
            }
        }

        private void DoUpgrade(List<InquiryElement> selected, int ratio)
        {
            try
            {
                if (selected == null || selected.Count == 0)
                {
                    return;
                }

                MobileParty party = LocalParty();
                if (party == null)
                {
                    return;
                }

                object id = selected[0].Identifier;
                if (!(id is int))
                {
                    return;
                }

                int level = (int)id;
                RarityTier from = RarityTable.Get(level);
                RarityTier to = RarityTable.Get(level + 1);
                if (from == null || to == null)
                {
                    return;
                }

                ItemRoster roster = party.ItemRoster;
                int have = EnchantLogic.CountGems(roster, level);
                int times = have / ratio;
                if (times <= 0)
                {
                    Message("宝石数量不够了。", Colors.Yellow);
                    return;
                }

                // 联机：客户端只发请求，真正的扣/给由服务端用同一个 EnchantLogic.TryUpgrade 做
                if (PlayerScope.CoopAvailable)
                {
                    SendUpgrade(level, times, from, to);
                    return;
                }

                // 单机：与联机服务端走同一段代码（先校验再提交，不会只扣不给）
                string text;
                string error;
                if (!EnchantLogic.TryUpgrade(roster, level, ratio, out text, out error))
                {
                    Message(error, Colors.Yellow);
                    return;
                }

                Message(text, Colors.Cyan);
                Log.Info("[enchant] 合成宝石 " + text);
            }
            catch (Exception e)
            {
                Log.Error("[enchant] 合成失败: " + e.Message);
            }
        }

        // ── 附魔 ───────────────────────────────────────────────────────────
        private void ShowEnchant()
        {
            try
            {
                MobileParty party = LocalParty();
                if (party == null)
                {
                    Message("找不到你的队伍。", Colors.Red);
                    return;
                }

                ItemRoster roster = party.ItemRoster;
                List<InquiryElement> elements = new List<InquiryElement>();
                // 同分解列表：以前也写死 60 条，背包一满就"只显示一部分"。现在整包都列。
                for (int i = 0; i < roster.Count; i++)
                {
                    ItemRosterElement entry = roster.GetElementCopyAtIndex(i);
                    if (entry.Amount <= 0)
                    {
                        continue;
                    }

                    EquipmentElement element = entry.EquipmentElement;
                    string group;
                    List<AffixDefinition> pool;
                    if (!AffixCatalog.TryGetPool(element.Item, out group, out pool))
                    {
                        continue;
                    }

                    string title = ItemName(element) + " ×" + entry.Amount;
                    string hint = ItemPreview.Build(element,
                        "可附魔词缀 " + pool.Count + " 条（物品组 " + group + "）");
                    elements.Add(new InquiryElement(element, title, ItemPreview.Icon(element.Item), true, hint));
                }

                if (elements.Count == 0)
                {
                    Message("背包里没有可以附魔的装备。", Colors.Yellow);
                    return;
                }

                MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                    "选择装备",
                    "选一件要附魔的装备（已有词缀的会被覆盖）。",
                    elements, true, 1, 1, "下一步", "取消",
                    delegate(List<InquiryElement> selected) { PickGem(selected); }, null, string.Empty, true), true, false);
                Log.Info("[enchant] 附魔选装备：列出 " + elements.Count + " 种（整包扫描，" + roster.Count + " 个格子）");
            }
            catch (Exception e)
            {
                Log.Error("[enchant] 打开附魔界面失败: " + e.Message);
            }
        }

        private void PickGem(List<InquiryElement> selected)
        {
            try
            {
                if (selected == null || selected.Count == 0 || !(selected[0].Identifier is EquipmentElement))
                {
                    return;
                }

                EquipmentElement target = (EquipmentElement)selected[0].Identifier;
                MobileParty party = LocalParty();
                if (party == null)
                {
                    return;
                }

                string group;
                List<AffixDefinition> pool;
                if (!AffixCatalog.TryGetPool(target.Item, out group, out pool))
                {
                    Message("这件物品不能附魔。", Colors.Yellow);
                    return;
                }

                int cost = Math.Max(1, AffixLootSubModule.Cfg.EnchantCostGems);
                List<InquiryElement> elements = new List<InquiryElement>();
                for (int level = 1; level <= RarityTable.Count; level++)
                {
                    int have = EnchantLogic.CountGems(party.ItemRoster, level);
                    if (have < cost)
                    {
                        continue;
                    }

                    RarityTier rarity = RarityTable.Get(level);
                    if (rarity == null)
                    {
                        continue;
                    }

                    int k = Math.Min(rarity.Pick, pool.Count);
                    string title = rarity.Name + "附魔（选 " + k + " 条词缀）";
                    string hint = "消耗 " + cost + " 颗" + rarity.Name + "宝石，现有 " + have + " 颗"
                        + "\n档位倍率 ×" + rarity.Scale.ToString("0.0", CultureInfo.InvariantCulture)
                        + "，售价 ×" + rarity.Price.ToString("0.0", CultureInfo.InvariantCulture);
                    elements.Add(new InquiryElement(level, title, ItemPreview.Icon(EnchantLogic.GemItem(level)), true, hint));
                }

                if (elements.Count == 0)
                {
                    Message("没有可用的宝石（附魔需要 " + cost + " 颗同档宝石，先去拆装备）。", Colors.Yellow);
                    return;
                }

                MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                    "选择宝石",
                    "宝石档位决定这一次能叠几条词缀、以及数值倍率。",
                    elements, true, 1, 1, "下一步", "取消",
                    delegate(List<InquiryElement> chosen)
                    {
                        if (chosen != null && chosen.Count > 0 && chosen[0].Identifier is int)
                        {
                            PickAffixes(target, (int)chosen[0].Identifier);
                        }
                    }, null, string.Empty, false), true, false);
            }
            catch (Exception e)
            {
                Log.Error("[enchant] 选择宝石失败: " + e.Message);
            }
        }

        private void PickAffixes(EquipmentElement target, int level)
        {
            try
            {
                string group;
                List<AffixDefinition> pool;
                if (!AffixCatalog.TryGetPool(target.Item, out group, out pool))
                {
                    return;
                }

                RarityTier rarity = RarityTable.Get(level);
                if (rarity == null)
                {
                    return;
                }

                int k = Math.Min(rarity.Pick, pool.Count);
                List<InquiryElement> elements = new List<InquiryElement>();
                for (int i = 0; i < pool.Count; i++)
                {
                    AffixDefinition def = pool[i];
                    elements.Add(new InquiryElement(def, def.Name, null, true, DescribeAffix(def, rarity)));
                }

                MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                    rarity.Name + "附魔 · 选 " + k + " 条词缀",
                    "数值已经按档位算好（组合表是构建期生成的），选完直接生效。",
                    elements, true, k, k, "附魔", "取消",
                    delegate(List<InquiryElement> chosen) { ApplyEnchant(target, level, chosen); }, null, string.Empty, false), true, false);
            }
            catch (Exception e)
            {
                Log.Error("[enchant] 选择词缀失败: " + e.Message);
            }
        }

        private void ApplyEnchant(EquipmentElement target, int level, List<InquiryElement> chosen)
        {
            try
            {
                if (chosen == null || chosen.Count == 0)
                {
                    return;
                }

                MobileParty party = LocalParty();
                if (party == null)
                {
                    return;
                }

                RarityTier rarity = RarityTable.Get(level);
                if (rarity == null)
                {
                    return;
                }

                List<AffixDefinition> defs = new List<AffixDefinition>();
                for (int i = 0; i < chosen.Count; i++)
                {
                    if (chosen[i].Identifier is AffixDefinition)
                    {
                        defs.Add((AffixDefinition)chosen[i].Identifier);
                    }
                }
                if (defs.Count == 0)
                {
                    return;
                }

                if (PlayerScope.CoopAvailable)
                {
                    SendEnchant(target, defs, level, rarity);
                    return;
                }

                ItemRoster roster = party.ItemRoster;
                int cost = Math.Max(1, AffixLootSubModule.Cfg.EnchantCostGems);

                // 单机与联机服务端走同一个 EnchantLogic.Enchant：它自己会校验档位一致、
                // 每条词缀都适合这个装备组、装备还在背包、宝石够，然后一次性提交。
                string group = AffixCatalog.ResolveGroup(target.Item);
                ItemModifier modifier = AffixCatalog.GetComboModifier(defs, level, group);
                if (modifier == null)
                {
                    Message("附魔失败：组合表里没有这一条（模块版本对不上？）。", Colors.Red);
                    return;
                }

                string text;
                string error;
                if (!EnchantLogic.Enchant(roster, target.Item.StringId,
                        target.ItemModifier == null ? null : target.ItemModifier.StringId,
                        modifier.StringId, level, cost, out text, out error))
                {
                    Message(error, Colors.Yellow);
                    return;
                }

                Message(text, Colors.Cyan);
                Log.Info("[enchant] 附魔 " + target.Item.StringId + " → " + modifier.StringId
                    + "（消耗 " + rarity.Name + "宝石 ×" + cost + "）");
            }
            catch (Exception e)
            {
                Log.Error("[enchant] 附魔失败: " + e.Message);
            }
        }

        private void SendEnchant(EquipmentElement target, List<AffixDefinition> defs, int level, RarityTier rarity)
        {
            string group = AffixCatalog.ResolveGroup(target.Item);
            ItemModifier modifier = AffixCatalog.GetComboModifier(defs, level, group);
            if (modifier == null)
            {
                Message("附魔失败：组合表里没有这一条（模块版本对不上？）。", Colors.Red);
                return;
            }

            string targetItemId = target.Item == null ? null : target.Item.StringId;
            string targetModifierId = target.ItemModifier == null ? string.Empty : target.ItemModifier.StringId;

            Log.Info("[enchant] 准备发送附魔请求: " + targetItemId + " → " + modifier.StringId + " 档位=" + level + "（联机）");
            if (EnchantSync.RequestEnchant(targetItemId, targetModifierId, modifier.StringId, level))
            {
                StringBuilder names = new StringBuilder();
                for (int i = 0; i < defs.Count; i++)
                {
                    if (i > 0) { names.Append('·'); }
                    names.Append(defs[i].Name);
                }
                Message("已提交到服务器：" + (rarity == null ? "?" : rarity.Name) + "：" + names + "，等服务器回执。", Colors.Cyan);
            }
        }

        // ── 小工具 ─────────────────────────────────────────────────────────
        private static MobileParty LocalParty()
        {
            try
            {
                MobileParty party = MobileParty.MainParty;
                if (party != null && party.ItemRoster != null)
                {
                    return party;
                }
            }
            catch
            {
                // 专用服务器上 MainParty 可能为 null
            }

            try
            {
                Hero hero = Hero.MainHero;
                return hero == null ? null : hero.PartyBelongedTo;
            }
            catch
            {
                return null;
            }
        }

        private static string ItemName(EquipmentElement element)
        {
            try
            {
                return element.GetModifiedItemName().ToString();
            }
            catch
            {
                try
                {
                    return element.Item == null ? "?" : element.Item.Name.ToString();
                }
                catch
                {
                    return "?";
                }
            }
        }

        private static string DescribeAffix(AffixDefinition def, RarityTier rarity)
        {
            try
            {
                List<string> lines = def.BuildTooltipLines(rarity);
                if (lines.Count == 0)
                {
                    return def.Name;
                }

                // 多行：每条数值一行，悬停时看得清（单行拼「，」在提示框里会糊成一片）
                StringBuilder sb = new StringBuilder();
                sb.Append("【").Append(rarity == null ? "词缀" : rarity.Name).Append("】").Append(def.Name);
                for (int i = 0; i < lines.Count; i++)
                {
                    sb.Append(Environment.NewLine).Append("  ").Append(lines[i]);
                }
                return sb.ToString();
            }
            catch
            {
                return def.Name;
            }
        }

        private static void Message(string text, Color color)
        {
            try
            {
                InformationManager.DisplayMessage(new InformationMessage(text, color));
            }
            catch
            {
                Log.Info("[enchant] " + text);
            }
        }

        /// <summary>
        /// 服务端回执（游戏线程，由同步内核派发）：成功显示服务端摘要，失败显示原因。
        /// 只做"提示 + 刷新"，不在这里改物品栏 —— 物品栏的权威变更已经在服务端提交过了。
        /// </summary>
        internal static void OnServerReply(string text, bool ok)
        {
            try
            {
                if (string.IsNullOrEmpty(text))
                {
                    text = ok ? "已生效。" : "服务器没有给出原因，请重试。";
                }

                Message(text, ok ? Colors.Cyan : Colors.Yellow);
                Log.Info("[enchant] 服务端回执: ok=" + ok + " " + text);
            }
            catch (Exception e)
            {
                Log.Warn("[enchant] 显示回执失败: " + e.Message);
            }

            if (ok)
            {
                RefreshAfterApply();
            }
        }

        /// <summary>回执成功后刷新：宝石计数缓存失效 + 重进附魔台菜单（菜单选项是按数量算的可选状态）。</summary>
        private static void RefreshAfterApply()
        {
            try
            {
                AffixTotals.Invalidate();
                PlayerScope.Refresh();
            }
            catch (Exception e)
            {
                Log.Warn("[enchant] 刷新缓存失败: " + e.Message);
            }

            try
            {
                var context = Campaign.Current == null ? null : Campaign.Current.CurrentMenuContext;
                if (context != null && context.GameMenu != null && context.GameMenu.StringId == WorkshopMenuId)
                {
                    // 没有"刷新当前菜单"的公开 API，只能重进一次：选项文案里的宝石数量才会更新。
                    GameMenu.SwitchToMenu(WorkshopMenuId);
                }
            }
            catch (Exception e)
            {
                Log.Warn("[enchant] 刷新附魔台菜单失败: " + e.Message);
            }
        }
    }
}
