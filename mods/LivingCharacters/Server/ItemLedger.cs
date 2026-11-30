using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace LivingCharacters
{
    /// <summary>
    /// 「物品账本」：把玩家部队的物品栏与英雄装备导出成文本；也能按一份清单把物品补回去。
    ///
    /// 为什么需要它（2026-11-29）：Coop 有几条**静默**路径会把英雄装备/部队物品吞掉
    /// （`Hero.ResetEquipments`、`UpdateEquipmentWithData` 整包覆写、`TakeGained` 把刚穿上的槽
    /// 写成 `EquipmentElement.Invalid`），掉的东西既不进背包也不留日志，事后没法「撤销」。
    /// 想在不回档的前提下还回去，唯一靠得住的办法是：
    ///   · 拿一份**更早的存档**（`<档名>.backup1.sav` / `.backup2.sav` 是自动轮转的上一代/上上代），
    ///     在测试服里加载后导出当时的物品清单；
    ///   · 和现在这份存档的清单做差；
    ///   · 把差出来的物品按清单加回活着的世界（服务端权威，Coop 的 `ItemRosterPatch` 会广播给所有人）。
    ///
    /// 触发方式全走文件，不需要控制台命令，服务器跑着也能用：
    ///   · 每次进入战役（读档 / 新局）自动导出 `item-dump-<yyyyMMdd-HHmmss>.txt`（只保留最近 6 份）；
    ///   · `item-dump.request` 存在 → 立刻再导一份（运行中也能用，处理完删标记）；
    ///   · `item-restore.txt` 存在 → 按里面的 `ITEM` 行把物品加到对应部队，处理完改名 `.done-<时长>`。
    ///
    /// 目录：`CoopData\LivingCharacters\`（可用环境变量 `LC_LEDGER_DIR` 改，测试服分流用）。
    ///
    /// 文件格式（TAB 分隔，UTF-8）：
    /// <code>
    /// PARTY   partyId                     total
    /// ITEM    partyId   itemId   modifierId    count
    /// HERO    heroId    name
    /// SLOT    heroId    kind  slot  itemId  modifierId
    /// </code>
    /// `modifierId` 为空表示没有词缀；`count` 是件数。恢复只认 `ITEM` 行，其余是给人看的。
    /// </summary>
    internal static class ItemLedger
    {
        private const int TickIntervalMs = 3000;
        private static int _lastTick;
        private static bool _announced;

        private static MethodInfo _isPlayerParty;
        private static int _probeAttempts;

        /// <summary>账本目录（`CoopData\LivingCharacters`，测试服可用 `LC_LEDGER_DIR` 改）。</summary>
        public static string Dir
        {
            get
            {
                try
                {
                    string env = Environment.GetEnvironmentVariable("LC_LEDGER_DIR");
                    if (!string.IsNullOrEmpty(env))
                    {
                        return env;
                    }
                    string data = Config.ResolveCoopDataDir();
                    return string.IsNullOrEmpty(data) ? null : Path.Combine(data, "LivingCharacters");
                }
                catch
                {
                    return null;
                }
            }
        }

        /// <summary>服务端每帧（`IpcBridge.TickServer`）调用，内部节流；只处理文件标记，不依赖 IPC。</summary>
        public static void Tick()
        {
            string dir = Dir;
            if (string.IsNullOrEmpty(dir))
            {
                return;
            }

            int now = Environment.TickCount;
            if (unchecked(now - _lastTick) < TickIntervalMs)
            {
                return;
            }
            _lastTick = now;

            try
            {
                if (!_announced)
                {
                    _announced = true;
                    Log.Info("[ledger] 物品账本目录：" + dir);
                }

                // 战役没加载好就别动标记：`OnApplicationTick` 从菜单就开始跑，
                // 这时候 `MobileParty.All` 还是空的（实测会把请求标记吃掉、导出 0 行）。
                bool ready;
                try
                {
                    ready = Campaign.Current != null && MobileParty.All != null && MobileParty.All.Count > 0;
                }
                catch
                {
                    ready = false;
                }
                if (!ready)
                {
                    return;
                }

                string request = Path.Combine(dir, "item-dump.request");
                if (File.Exists(request))
                {
                    File.Delete(request);
                    Dump("运行中请求");
                }

                // 诊断用：把**所有**有东西的部队都导出来（没有玩家连接时认不出玩家部队，只能这样找）。
                string allRequest = Path.Combine(dir, "item-dump-all.request");
                if (File.Exists(allRequest))
                {
                    File.Delete(allRequest);
                    Dump("运行中请求（全部部队）", true);
                }

                string restore = Path.Combine(dir, "item-restore.txt");
                if (File.Exists(restore))
                {
                    Restore(restore);
                }
            }
            catch (Exception e)
            {
                Log.Warn("[ledger] 处理账本文件失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>进入战役时导出一份（读档/新局都会走）。失败只记日志。</summary>
        public static void DumpOnSessionStart()
        {
            try
            {
                Dump("进入战役");
            }
            catch (Exception e)
            {
                Log.Warn("[ledger] 自动导出失败：" + e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>把玩家部队的物品栏 + 成员英雄的三套装备写成一份文本。</summary>
        public static string Dump(string reason)
        {
            return Dump(reason, false);
        }

        /// <summary>`all=true`：不分玩家/AI，把所有「有东西」的部队都导出来（诊断/测试服没有玩家连接时用）。</summary>
        public static string Dump(string reason, bool all)
        {
            string dir = Dir;
            if (string.IsNullOrEmpty(dir))
            {
                Log.Warn("[ledger] 没有账本目录，跳过导出");
                return null;
            }
            Directory.CreateDirectory(dir);

            StringBuilder builder = new StringBuilder(1 << 16);
            builder.Append("# LivingCharacters 物品账本\n");
            builder.Append("# 时间\t").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append('\n');
            builder.Append("# 原因\t").Append(reason).Append('\n');

            int parties = 0;
            int items = 0;
            int heroes = 0;
            int slots = 0;

            List<MobileParty> targets = CollectParties(all);

            for (int t = 0; t < targets.Count; t++)
            {
                MobileParty party = targets[t];
                if (party == null)
                {
                    continue;
                }

                string partyId = SafeId(party);
                if (string.IsNullOrEmpty(partyId))
                {
                    continue;
                }

                ItemRoster roster = null;
                try
                {
                    roster = party.Party == null ? null : party.Party.ItemRoster;
                }
                catch
                {
                    // ignore
                }

                parties++;
                builder.Append("PARTY\t").Append(partyId).Append('\t')
                    .Append(roster == null ? 0 : roster.Count).Append('\t')
                    .Append(LeaderName(party)).Append('\t')
                    .Append(MemberCount(party).ToString(CultureInfo.InvariantCulture)).Append('\n');

                if (roster != null)
                {
                    foreach (ItemRosterElement element in roster)
                    {
                        EquipmentElement equipment = element.EquipmentElement;
                        if (equipment.Item == null || element.Amount <= 0)
                        {
                            continue;
                        }
                        builder.Append("ITEM\t").Append(partyId).Append('\t')
                            .Append(equipment.Item.StringId).Append('\t')
                            .Append(ModifierId(equipment.ItemModifier)).Append('\t')
                            .Append(element.Amount.ToString(CultureInfo.InvariantCulture)).Append('\n');
                        items++;
                    }
                }

                // 成员英雄的装备（被吞的最常见就是英雄手上的东西）
                TroopRoster members = null;
                try
                {
                    members = party.MemberRoster;
                }
                catch
                {
                    // ignore
                }
                if (members == null)
                {
                    continue;
                }

                for (int i = 0; i < members.Count; i++)
                {
                    CharacterObject character = members.GetElementCopyAtIndex(i).Character;
                    if (character == null || !character.IsHero)
                    {
                        continue;
                    }
                    Hero hero = character.HeroObject;
                    if (hero == null || string.IsNullOrEmpty(hero.StringId))
                    {
                        continue;
                    }

                    heroes++;
                    builder.Append("HERO\t").Append(hero.StringId).Append('\t').Append(Name(hero)).Append('\n');

                    Equipment[] sets =
                    {
                        hero.BattleEquipment, hero.CivilianEquipment, hero.StealthEquipment
                    };
                    for (int kind = 0; kind < sets.Length; kind++)
                    {
                        Equipment equipment = sets[kind];
                        if (equipment == null)
                        {
                            continue;
                        }
                        for (int slot = 0; slot < Equipment.EquipmentSlotLength; slot++)
                        {
                            EquipmentElement element = equipment.GetEquipmentFromSlot((EquipmentIndex)slot);
                            if (element.Item == null)
                            {
                                continue;
                            }
                            builder.Append("SLOT\t").Append(hero.StringId).Append('\t')
                                .Append(kind.ToString(CultureInfo.InvariantCulture)).Append('\t')
                                .Append(slot.ToString(CultureInfo.InvariantCulture)).Append('\t')
                                .Append(element.Item.StringId).Append('\t')
                                .Append(ModifierId(element.ItemModifier)).Append('\n');
                            slots++;
                        }
                    }
                }
            }

            string path = Path.Combine(dir, "item-dump-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".txt");
            File.WriteAllText(path, builder.ToString(), new UTF8Encoding(false));
            PruneDumps(dir);

            Log.Info("[ledger] 已导出物品账本（" + reason + "）：部队=" + parties
                + " 物品行=" + items + " 英雄=" + heroes + " 装备槽=" + slots + " -> " + path);
            return path;
        }

        /// <summary>
        /// 按清单把物品加回部队（服务端权威，Coop 会广播 roster 增量）。
        /// 只认 `ITEM` 行；`count` 为负数会走 `AddToCounts` 的扣减（一般用不到，留着对称）。
        /// </summary>
        private static void Restore(string path)
        {
            string[] lines;
            try
            {
                lines = File.ReadAllLines(path);
            }
            catch (Exception e)
            {
                Log.Warn("[ledger] 读不了恢复清单：" + e.Message);
                return;
            }

            int ok = 0;
            int skip = 0;
            int added = 0;
            List<string> touchedHeroes = new List<string>();

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrEmpty(line) || line[0] == '#')
                {
                    continue;
                }

                string[] fields = line.Split('\t');
                if (fields.Length < 2)
                {
                    continue;
                }

                // 直接补到英雄装备槽：EQUIP  heroId  kind  slot  itemId  modifierId
                if (fields[0] == "EQUIP")
                {
                    if (fields.Length < 5)
                    {
                        Log.Warn("[ledger] 跳过格式不对的 EQUIP 行：" + line);
                        skip++;
                        continue;
                    }

                    string heroId = fields[1];
                    int kind;
                    int slot;
                    if (!int.TryParse(fields[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out kind)
                        || !int.TryParse(fields[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out slot))
                    {
                        skip++;
                        continue;
                    }

                    Hero equipHero = HeroLookup.Find(heroId);
                    if (equipHero == null || equipHero.IsDead)
                    {
                        Log.Warn("[ledger] 找不到英雄 " + heroId + "（或已死亡），跳过");
                        skip++;
                        continue;
                    }

                    ItemObject equipItem = Resolve<ItemObject>(fields[4]);
                    if (equipItem == null)
                    {
                        Log.Warn("[ledger] 找不到物品 " + fields[4] + "，跳过");
                        skip++;
                        continue;
                    }

                    string equipModifierId = fields.Length > 5 ? fields[5] : string.Empty;
                    ItemModifier equipModifier = string.IsNullOrEmpty(equipModifierId)
                        ? null
                        : Resolve<ItemModifier>(equipModifierId);
                    if (!string.IsNullOrEmpty(equipModifierId) && equipModifier == null)
                    {
                        Log.Warn("[ledger] 词缀 " + equipModifierId + " 查不到，按无词缀装备");
                    }

                    Equipment[] sets =
                    {
                        equipHero.BattleEquipment, equipHero.CivilianEquipment, equipHero.StealthEquipment
                    };
                    if (kind < 0 || kind >= sets.Length || sets[kind] == null
                        || slot < 0 || slot >= Equipment.EquipmentSlotLength)
                    {
                        skip++;
                        continue;
                    }

                    try
                    {
                        sets[kind].AddEquipmentToSlotWithoutAgent((EquipmentIndex)slot, new EquipmentElement(equipItem, equipModifier));
                        ok++;
                        if (!touchedHeroes.Contains(heroId))
                        {
                            touchedHeroes.Add(heroId);
                        }
                    }
                    catch (Exception e)
                    {
                        Log.Warn("[ledger] 给 " + heroId + " 装备 " + fields[4] + " 失败：" + e.GetType().Name + ": " + e.Message);
                        skip++;
                    }
                    continue;
                }

                if (fields[0] != "ITEM")
                {
                    continue;
                }
                if (fields.Length < 5)
                {
                    Log.Warn("[ledger] 跳过格式不对的行：" + line);
                    skip++;
                    continue;
                }

                string partyId = fields[1];
                string itemId = fields[2];
                string modifierId = fields[3];
                int count;
                if (!int.TryParse(fields[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out count) || count == 0)
                {
                    skip++;
                    continue;
                }

                MobileParty party = FindParty(partyId);
                if (party == null || party.Party == null)
                {
                    Log.Warn("[ledger] 找不到部队 " + partyId + "，跳过 " + itemId);
                    skip++;
                    continue;
                }

                ItemObject item = Resolve<ItemObject>(itemId);
                if (item == null)
                {
                    Log.Warn("[ledger] 找不到物品 " + itemId + "（模组没装 / id 变了），跳过");
                    skip++;
                    continue;
                }

                ItemModifier modifier = string.IsNullOrEmpty(modifierId) ? null : Resolve<ItemModifier>(modifierId);
                if (!string.IsNullOrEmpty(modifierId) && modifier == null)
                {
                    // 词缀查不到就退回无词缀版本，至少东西还在（并在日志里说清楚）。
                    Log.Warn("[ledger] 物品 " + itemId + " 的词缀 " + modifierId + " 查不到，按无词缀恢复");
                }

                try
                {
                    party.Party.ItemRoster.AddToCounts(new EquipmentElement(item, modifier), count);
                    ok++;
                    if (count > 0)
                    {
                        added += count;
                    }
                }
                catch (Exception e)
                {
                    Log.Warn("[ledger] 加回 " + itemId + " 失败：" + e.GetType().Name + ": " + e.Message);
                    skip++;
                }
            }

            Log.Info("[ledger] 物品已恢复：行=" + ok + " 件数=" + added + " 跳过=" + skip);

            // 刚补过装备的英雄要重新建档：不然服务端审计（`EquipmentServer.Remembered`）会在 3 秒内
            // 把它当成"外部改动"，把我们刚补的东西又按旧记录还原回去。
            // 同时上保护期：客户端手里可能还是旧的空装备，它一关界面就会把"空"推上来擦掉，
            // 保护期内这种"变少"的请求直接拒绝（等客户端重连/刷新后自动解除）。
            for (int i = 0; i < touchedHeroes.Count; i++)
            {
                EquipmentServer.Acknowledge(touchedHeroes[i]);
                EquipmentServer.Protect(touchedHeroes[i], 1800);
            }

            try
            {
                string done = path + ".done-" + DateTime.Now.ToString("HHmmss", CultureInfo.InvariantCulture);
                File.Move(path, done);
                Log.Info("[ledger] 清单已归档：" + done);
            }
            catch (Exception e)
            {
                Log.Warn("[ledger] 归档恢复清单失败：" + e.Message);
            }
        }

        // ── 解析 ─────────────────────────────────────────────────────────

        /// <summary>
        /// 要导出哪些部队：优先「真人玩家的」。
        /// 兜底很关键：**专用服务器上没有任何玩家连接时**（测试服、或玩家还没进来），
        /// Coop 的 `IsPlayerParty` 一律为 false，会一条都导不出来。这时退回
        /// 「有主的部队，最多 80 支」，至少能靠日志里的名字认出是哪一支。
        /// </summary>
        private static List<MobileParty> CollectParties(bool all)
        {
            List<MobileParty> players = new List<MobileParty>();
            try
            {
                foreach (MobileParty party in MobileParty.All)
                {
                    if (party == null)
                    {
                        continue;
                    }
                    if (all)
                    {
                        // 诊断模式：只要有点东西就导（空地/无人物品的驻军跳过，免得几 MB 全是空行）。
                        if (ItemCount(party) > 0 || MemberCount(party) > 0)
                        {
                            players.Add(party);
                        }
                        if (players.Count >= 400)
                        {
                            Log.Warn("[ledger] 全部部队模式已到 400 支上限，后面的不再导出");
                            break;
                        }
                        continue;
                    }
                    if (IsPlayerParty(party))
                    {
                        players.Add(party);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("[ledger] 枚举部队失败：" + e.GetType().Name + ": " + e.Message);
            }

            if (players.Count > 0 || all)
            {
                return players;
            }

            Log.Warn("[ledger] 没认出玩家部队（可能没有任何玩家连接），退回导出「有主的部队」最多 80 支");
            List<MobileParty> fallback = new List<MobileParty>();
            try
            {
                foreach (MobileParty party in MobileParty.All)
                {
                    if (party == null)
                    {
                        continue;
                    }
                    try
                    {
                        if (party.Owner == null && party.LeaderHero == null)
                        {
                            continue;
                        }
                    }
                    catch
                    {
                        continue;
                    }
                    fallback.Add(party);
                    if (fallback.Count >= 80)
                    {
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("[ledger] 退回枚举失败：" + e.GetType().Name + ": " + e.Message);
            }
            return fallback;
        }

        private static int MemberCount(MobileParty party)
        {
            try
            {
                TroopRoster roster = party.MemberRoster;
                return roster == null ? 0 : roster.Count;
            }
            catch
            {
                return 0;
            }
        }

        private static int ItemCount(MobileParty party)
        {
            try
            {
                ItemRoster roster = party.Party == null ? null : party.Party.ItemRoster;
                return roster == null ? 0 : roster.Count;
            }
            catch
            {
                return 0;
            }
        }

        private static string LeaderName(MobileParty party)        {
            try
            {
                Hero leader = party.LeaderHero;
                if (leader == null)
                {
                    return "?";
                }
                return leader.Name == null ? leader.StringId : leader.Name.ToString();
            }
            catch
            {
                return "?";
            }
        }

        private static T Resolve<T>(string id) where T : MBObjectBase
        {
            try
            {
                MBObjectManager manager = MBObjectManager.Instance;
                return manager == null ? null : manager.GetObject<T>(id);
            }
            catch
            {
                return null;
            }
        }

        private static MobileParty FindParty(string partyId)
        {
            if (string.IsNullOrEmpty(partyId))
            {
                return null;
            }

            try
            {
                foreach (MobileParty party in MobileParty.All)
                {
                    if (party != null && party.StringId == partyId)
                    {
                        return party;
                    }
                }
            }
            catch
            {
                // ignore
            }

            // 有的部队 StringId 是 `Created_N`，按 id 查对象管理器兜一手。
            return Resolve<MobileParty>(partyId);
        }

        private static string SafeId(MobileParty party)
        {
            try
            {
                return party.StringId;
            }
            catch
            {
                return null;
            }
        }

        private static string ModifierId(ItemModifier modifier)
        {
            if (modifier == null)
            {
                return string.Empty;
            }
            try
            {
                return modifier.StringId ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string Name(Hero hero)
        {
            try
            {
                return hero.Name == null ? hero.StringId : hero.Name.ToString();
            }
            catch
            {
                return "?";
            }
        }

        /// <summary>
        /// 这支部队是不是「真人玩家的」。
        /// 专用服务器上 `Hero.MainHero` 不是任何客户端玩家（AGENTS §6-4），所以优先用 Coop 的
        /// `MobilePartyExtensions.IsPlayerParty`；解析不到就退回本地启发式。
        /// </summary>
        private static bool IsPlayerParty(MobileParty party)
        {
            MethodInfo probe = ResolvePlayerPartyProbe();
            if (probe != null)
            {
                try
                {
                    return (bool)probe.Invoke(null, new object[] { party });
                }
                catch
                {
                    // 落到本地启发式
                }
            }

            try
            {
                Hero leader = party.LeaderHero;
                if (leader == null)
                {
                    return false;
                }

                CharacterObject character = leader.CharacterObject;
                if (character != null && character.IsPlayerCharacter)
                {
                    return true;
                }
                return Hero.MainHero != null && leader == Hero.MainHero;
            }
            catch
            {
                return false;
            }
        }

        private static MethodInfo ResolvePlayerPartyProbe()
        {
            if (_isPlayerParty != null)
            {
                return _isPlayerParty;
            }
            if (_probeAttempts >= 5)
            {
                return null;
            }
            _probeAttempts++;

            try
            {
                Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < all.Length; i++)
                {
                    Assembly assembly = all[i];
                    if (assembly == null || assembly.IsDynamic)
                    {
                        continue;
                    }
                    Type type = assembly.GetType(
                        "GameInterface.Services.MobileParties.Extensions.MobilePartyExtensions", false);
                    if (type == null)
                    {
                        continue;
                    }
                    MethodInfo method = type.GetMethod("IsPlayerParty", BindingFlags.Public | BindingFlags.Static,
                        null, new[] { typeof(MobileParty) }, null);
                    if (method != null && method.ReturnType == typeof(bool))
                    {
                        _isPlayerParty = method;
                        return method;
                    }
                }
            }
            catch
            {
                // ignore
            }
            return null;
        }

        /// <summary>只留最近 6 份导出（一次也就几十 KB，别把目录堆满）。</summary>
        private static void PruneDumps(string dir)
        {
            try
            {
                string[] files = Directory.GetFiles(dir, "item-dump-*.txt");
                if (files.Length <= 6)
                {
                    return;
                }
                Array.Sort(files, StringComparer.Ordinal);
                for (int i = 0; i < files.Length - 6; i++)
                {
                    File.Delete(files[i]);
                }
            }
            catch
            {
                // ignore
            }
        }
    }
}
