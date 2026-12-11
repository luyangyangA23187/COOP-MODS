using System;
using System.Collections.Generic;
using CoopBridge;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace AffixLoot
{
    /// <summary>
    /// 键一律用 int：Formation.GetHashCode() 读 Team.TeamIndex，编队重建或 Team 析构时用 Formation 当键会踩坏状态。
    /// 必须先写缓存再打日志并全部持有 Gate；Coop 会话线程可并发重开 mission，Invalidate 只能置标志，由 Get 在锁内清理。
    /// </summary>
    internal static class FormationBannerAffixes
    {
        private sealed class Entry
        {
            public Formation Formation;
            public FormationBonus Bonus;
            public float Expiry;
        }

        private const float LogWarmupSeconds = 8f;

        private const float CacheSeconds = 0.5f;

        /// <summary>引擎只在计算编队数值时查询，未被查询的编队也必须按 SweepSeconds 主动预热缓存。</summary>
        private const float SweepSeconds = 10f;

        private const float SweepBurstSeconds = 4f;
        private static readonly object Gate = new object();
        private static readonly FormationBonus Empty = new FormationBonus();
        private static readonly Dictionary<int, Entry> Cache = new Dictionary<int, Entry>();

        private static readonly Dictionary<int, string> LastLog = new Dictionary<int, string>();

        private static readonly Dictionary<int, FormationBonus> Locked = new Dictionary<int, FormationBonus>();
        private static float _lastSweep = -1f;
        private static bool _sweeping;
        private static Mission _mission;
        private static bool _reset;
        private static bool _errorLogged;

        public static void Invalidate()
        {
            lock (Gate)
            {
                _reset = true;
            }
        }

        public static FormationBonus GetForAgent(Agent agent)
        {
            if (agent == null)
            {
                return Empty;
            }
            return Get(agent.Formation);
        }

        public static FormationBonus Get(Formation formation)
        {
            if (formation == null)
            {
                return Empty;
            }

            Mission mission = Mission.Current;
            if (mission == null)
            {
                return Empty;
            }

            lock (Gate)
            {
                if (_reset || !ReferenceEquals(mission, _mission))
                {
                    Cache.Clear();
                    LastLog.Clear();
                    Locked.Clear();
                    _mission = mission;
                    _reset = false;
                    _errorLogged = false;
                    _lastSweep = -1f;
                }

                float now = mission.CurrentTime;
                int key = KeyOf(formation);
                SweepIfDue(mission, now);

                Entry entry;
                if (Cache.TryGetValue(key, out entry) && ReferenceEquals(entry.Formation, formation) && entry.Expiry > now)
                {
                    return entry.Bonus;
                }

                FormationBonus total;
                string note;
                try
                {
                    total = Compute(formation, out note).Capped();
                    total = ApplyLock(key, total, ref note);
                }
                catch (Exception e)
                {
                    if (!_errorLogged)
                    {
                        _errorLogged = true;
                        Log.Error("[banner-affix] 扫描编队旗子失败: " + e);
                    }
                    return Empty;
                }

                entry = new Entry();
                entry.Formation = formation;
                entry.Bonus = total;
                entry.Expiry = now + CacheSeconds;
                Cache[key] = entry;

                string signature = Signature(total, note);
                string lastSignature;
                bool changed = !LastLog.TryGetValue(key, out lastSignature) || lastSignature != signature;
                if (changed && (!total.IsEmpty || now >= LogWarmupSeconds))
                {
                    LastLog[key] = signature;
                    try
                    {
                        LogComputed(formation, total, note);
                    }
                    catch (Exception e)
                    {
                        if (!_errorLogged)
                        {
                            _errorLogged = true;
                            Log.Error("[banner-affix] 写光环日志失败: " + e);
                        }
                    }
                }

                return total;
            }
        }

        private static void SweepIfDue(Mission mission, float now)
        {
            if (_sweeping)
            {
                return;
            }

            float interval = now < SweepBurstSeconds ? 1f : SweepSeconds;
            if (_lastSweep >= 0f && now - _lastSweep < interval)
            {
                return;
            }
            _lastSweep = now;
            _sweeping = true;
            try
            {
                foreach (Team team in mission.Teams)
                {
                    if (team == null)
                    {
                        continue;
                    }
                    foreach (Formation formation in team.FormationsIncludingEmpty)
                    {
                        if (formation == null)
                        {
                            continue;
                        }
                        if (formation.CountOfUnits <= 0)
                        {
                            // 编队覆灭 → 光环随之解除；这个坑位之后就算再填人，也要重新扛旗才算。
                            Locked.Remove(KeyOf(formation));
                            continue;
                        }
                        try
                        {
                            FormationBonus total;
                            string note;
                            int key = KeyOf(formation);
                            total = Compute(formation, out note).Capped();
                            total = ApplyLock(key, total, ref note);
                            string signature = Signature(total, note);
                            string last;
                            if (LastLog.TryGetValue(key, out last) && last == signature)
                            {
                                continue;
                            }
                            LastLog[key] = signature;
                            LogComputed(formation, total, note);
                        }
                        catch (Exception)
                        {
                            // ignore
                        }
                    }
                }
            }
            catch (Exception e)
            {
                if (!_errorLogged)
                {
                    _errorLogged = true;
                    Log.Error("[banner-affix] 光环快照失败: " + e);
                }
            }
            finally
            {
                _sweeping = false;
            }
        }

        /// <summary>
        /// 非空光环一旦算出来就钉在编队上：之后大旗手阵亡、旗子落地、找不到带词缀的旗，都继续返回锁定值，直到编队覆灭。
        /// </summary>
        private static FormationBonus ApplyLock(int key, FormationBonus total, ref string note)
        {
            FormationBonus locked;
            if (!total.IsEmpty)
            {
                Locked[key] = total;
                return total;
            }
            if (Locked.TryGetValue(key, out locked))
            {
                note = string.IsNullOrEmpty(note) ? "光环已锁定（到编队覆灭为止）" : note + "；光环已锁定（到编队覆灭为止）";
                return locked;
            }
            return total;
        }

        private static int KeyOf(Formation formation)
        {
            int team = -1;
            try
            {
                Team owner = formation.Team;
                if (owner != null)
                {
                    team = owner.TeamIndex;
                }
            }
            catch (Exception)
            {
                // 编队正在销毁时拿不到 Team，退化成 -1，不影响加成计算。
            }
            return team * 64 + (int)formation.FormationIndex;
        }

        private static string Signature(FormationBonus total, string note)
        {
            if (total.IsEmpty)
            {
                return "empty|" + note;
            }

            return note
                + "|" + total.MoveSpeed.ToString("0.###")
                + "|" + total.ArrowAmount.ToString("0.#")
                + "|" + total.BoltAmount.ToString("0.#")
                + "|" + total.ThrowingAmount.ToString("0.#")
                + "|" + total.RangedDamage.ToString("0.###")
                + "|" + total.DamageTaken.ToString("0.###")
                + "|" + total.Health.ToString("0.#")
                + "|" + total.BowSkill.ToString("0.#")
                + "|" + total.CrossbowSkill.ToString("0.#")
                + "|" + total.TwoHandedSkill.ToString("0.#")
                + "|" + total.OneHandedSkill.ToString("0.#")
                + "|" + total.PolearmSkill.ToString("0.#")
                + "|" + total.ThrowingSkill.ToString("0.#")
                + "|" + total.RidingSkill.ToString("0.#");
        }

        private static void LogComputed(Formation formation, FormationBonus total, string note)
        {
            int units = 0;
            try
            {
                units = formation.CountOfUnits;
            }
            catch (Exception)
            {
                // 编队正在销毁，人数当 0。
            }

            if (total.IsEmpty)
            {
                Log.Info("[banner-affix] 编队 " + formation.FormationIndex + " 光环=空 " + note
                    + " 编队人数=" + units);
                return;
            }

            Log.Info("[banner-affix] 编队光环 编队=" + formation.FormationIndex + " " + note
                + " speed=" + total.MoveSpeed.ToString("0.###")
                + " arrows=" + total.ArrowAmount.ToString("0.#")
                + " bolts=" + total.BoltAmount.ToString("0.#")
                + " throwing=" + total.ThrowingAmount.ToString("0.#")
                + " ranged=" + total.RangedDamage.ToString("0.###")
                + " taken=" + total.DamageTaken.ToString("0.###")
                + " health=" + total.Health.ToString("0.#")
                + " bow=" + total.BowSkill.ToString("0.#")
                + " crossbow=" + total.CrossbowSkill.ToString("0.#")
                + " 2h=" + total.TwoHandedSkill.ToString("0.#")
                + " 1h=" + total.OneHandedSkill.ToString("0.#")
                + " polearm=" + total.PolearmSkill.ToString("0.#")
                + " throwingSkill=" + total.ThrowingSkill.ToString("0.#")
                + " riding=" + total.RidingSkill.ToString("0.#")
                + " 编队人数=" + units);
        }

        /// <summary>
        /// 原版语义：编队旗只从队长自己的旗帜槽来（GeneralsAndCaptainsAssignmentLogic:262 拿 captain.FormationBanner 设编队旗），
        /// 普通成员背的旗不参与；且英雄 spawn 前旗就被清出装备（Mission.cs:4253），战役侧是唯一还带 ItemModifier 的副本。
        /// </summary>
        private static FormationBonus Compute(Formation formation, out string note)
        {
            Agent captain = formation.Captain;
            if (captain == null)
            {
                note = "编队无队长";
                return new FormationBonus();
            }

            EquipmentElement element;
            string slot;
            if (!TryReadCaptainBanner(captain, out element, out slot))
            {
                note = "队长#" + captain.Index + "(" + AgentName(captain) + ") 未装备旗";
                return new FormationBonus();
            }

            List<AffixDefinition> defs;
            RarityTier rarity;
            if (element.ItemModifier == null
                || !AffixCatalog.TryIdentifyAll(element.ItemModifier, out defs, out rarity)
                || defs == null
                || defs.Count == 0)
            {
                note = "队长#" + captain.Index + "(" + AgentName(captain) + ") 的旗无词缀";
                return new FormationBonus();
            }

            FormationBonus total = new FormationBonus();
            for (int i = 0; i < defs.Count; i++)
            {
                if (defs[i] != null)
                {
                    total.Add(defs[i].FormationAt(rarity));
                }
            }
            if (total.IsEmpty)
            {
                note = "队长#" + captain.Index + "(" + AgentName(captain) + ") 的旗无编队词缀";
                return new FormationBonus();
            }

            note = "来源=队长#" + captain.Index + "(" + AgentName(captain) + " " + slot + ")";
            return total;
        }

        /// <summary>
        /// 英雄读战役侧：vanilla 在 spawn 前把旗从 equipment 清掉（Mission.cs:4253），对英雄 Agent.SpawnEquipment 恒为空，
        /// 只有 Hero.BattleEquipment 还留着 ItemModifier。非英雄队长（Coop 里少见）才走 SpawnEquipment 兜底。
        /// </summary>
        private static bool TryReadCaptainBanner(Agent captain, out EquipmentElement element, out string slot)
        {
            element = default(EquipmentElement);
            slot = null;

            Hero hero = HeroOf(captain);
            if (hero != null)
            {
                try
                {
                    Equipment equipment = hero.BattleEquipment;
                    if (equipment != null && IsBannerSlot(equipment[EquipmentIndex.ExtraWeaponSlot]))
                    {
                        element = equipment[EquipmentIndex.ExtraWeaponSlot];
                        slot = "战役装备";
                        return true;
                    }
                }
                catch (Exception)
                {
                    // ignore
                }
            }

            try
            {
                Equipment spawn = captain.SpawnEquipment;
                if (spawn != null && IsBannerSlot(spawn[EquipmentIndex.ExtraWeaponSlot]))
                {
                    element = spawn[EquipmentIndex.ExtraWeaponSlot];
                    slot = "生成装备";
                    return true;
                }
            }
            catch (Exception)
            {
                // ignore
            }

            return false;
        }

        private static Hero HeroOf(Agent agent)
        {
            try
            {
                CharacterObject character = agent.Character as CharacterObject;
                return character == null ? null : character.HeroObject;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>vanilla 判旗条件（Mission.cs:4250）：IsBannerItem 且带 BannerComponent。</summary>
        private static bool IsBannerSlot(EquipmentElement element)
        {
            ItemObject item = element.Item;
            return item != null && item.IsBannerItem && item.BannerComponent != null;
        }

        private static string AgentName(Agent agent)
        {
            try
            {
                if (agent.Character != null && agent.Character.Name != null)
                {
                    return agent.Character.Name.ToString();
                }
            }
            catch (Exception)
            {
                            // ignore
            }
            return "?";
        }
    }
}