using System;
using System.Collections.Generic;
using CoopBridge;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace AffixLoot
{
    /// <summary>
    /// 编队旗子光环 —— 只给「扛大旗的那个士兵所在的编队」加成（2026-12-06 16:59 用户口径：做到大旗手身上）。
    ///
    /// 只看编队里扛大旗（`RYB_malfoy_banner_*`）的那一个士兵手里那面旗，只取一面、只算一份，天然不叠加。
    /// 小旗（`RYB_small_*`）不参与：一个编队上百面，全加起来会直接顶到封顶，也会让「谁给的加成」说不清。
    ///
    /// 大旗的 modifier 由 CBI 造旗时通过 `BannerAffixBridge` 从编队成员身上那面附魔旗注入（用户 m05796 授权），
    /// 所以这里能读到词缀；敌方编队的旗没有词缀，光环为空。
    ///
    /// 两条硬约束（2026-12-06 17:28 实机教训）：
    ///   1. **键一律用 int，不用 Formation 本身**。`Formation.GetHashCode()` 读 `Team.TeamIndex`，而编队在
    ///      部署/合并期间会被重建、`Team` 也可能已经析构；用对象当 Dictionary/HashSet 的键会踩到坏状态
    ///      （实机抓到 `HashSet`1.AddIfNotPresent` 抛 `IndexOutOfRangeException`，栈顶就在本类的 `Logged.Add`）→ 整个光环白算。
    ///   2. **先写缓存、再打日志**，并且全部在 `Gate` 锁里。日志失败绝不能把算好的加成一起丢掉；
    ///      Coop 的会话线程会在我们算加成的时候重开 mission（`Invalidate` 只置标志，由 `Get` 在锁内应用）。
    /// </summary>
    internal static class FormationBannerAffixes
    {
        private sealed class Entry
        {
            public Formation Formation;
            public FormationBonus Bonus;
            public float Expiry;
        }

        /// <summary>部署阶段编队还没拿到大旗，这段时间的空结果不落日志（否则一局永远只记一次「光环=空」）。</summary>
        private const float LogWarmupSeconds = 8f;

        private const float CacheSeconds = 0.5f;

        /// <summary>
        /// 引擎只在「需要用某个编队的数值」时才来问我们（射击、挨打、换装、每帧刷状态），
        /// 没被问到的编队一次都不会算，日志里当然也没有行 —— 实测骑兵编队进图 22 秒都没被问过，
        /// 而同一局的弓兵编队 1.2 秒就有光环行了。所以这里每 <see cref="SweepSeconds"/> 秒主动把
        /// 场上所有编队算一遍，只写日志 + 预热缓存，加成语义不变（真正取值时还是走模型里的 Get）。
        /// </summary>
        private const float SweepSeconds = 10f;

        /// <summary>刚进图那几秒大旗还在陆续插上，密集扫几次，之后按 <see cref="SweepSeconds"/> 的节奏。</summary>
        private const float SweepBurstSeconds = 4f;
        private static readonly object Gate = new object();
        private static readonly FormationBonus Empty = new FormationBonus();
        private static readonly Dictionary<int, Entry> Cache = new Dictionary<int, Entry>();

        /// <summary>
        /// 每个编队最近一次落过日志的「结果签名」。
        /// 只在签名变化时记 —— 部署期先算到「光环=空」也不会把插旗之后的「有加成」吞掉
        /// （2026-12-06 17:39 实机：9 面大旗在 17:39:40.1 才插上，而编队在 17:39:40.02 已经记过「编队内没有大旗」，之后再也不出声）。
        /// </summary>
        private static readonly Dictionary<int, string> LastLog = new Dictionary<int, string>();

        /// <summary>
        /// 已经算出过非空光环的编队：光环钉在编队上，旗手阵亡/旗子落地都不再掉，直到编队覆灭。
        /// 用户口径 2026-12-06 18:18：「光环挂到编队覆灭为止」。
        /// </summary>
        private static readonly Dictionary<int, FormationBonus> Locked = new Dictionary<int, FormationBonus>();
        private static float _lastSweep = -1f;
        private static bool _sweeping;
        private static Mission _mission;
        private static bool _reset;
        private static bool _errorLogged;

        /// <summary>可以跨线程调用：只置标志，清理由 `Get` 在锁内完成。</summary>
        public static void Invalidate()
        {
            lock (Gate)
            {
                _reset = true;
            }
        }

        /// <summary>这个士兵所在编队的旗子光环；编队里没有带词缀的旗就返回全 0。</summary>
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
                    // 一局只报一次，别在 UpdateAgentStats 里刷几十万行。
                    if (!_errorLogged)
                    {
                        _errorLogged = true;
                        Log.Error("[banner-affix] 扫描编队旗子失败: " + e);
                    }
                    return Empty;
                }

                // 先落缓存：后面不管日志闹什么毛病，本次查询都能拿到正确加成。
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

        /// <summary>
        /// 主动遍历场上所有编队算一次光环：被引擎问到的编队本来就会算，不会被问到的（站着不动的骑兵）
        /// 靠这里才在日志里留下证据。<see cref="Compute"/> 不读缓存、也不写缓存，只走 LastLog 去重。
        /// </summary>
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
                            // 单个编队出问题不影响别的编队。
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
        /// 非空光环一旦算出来就钉在编队上：之后大旗手阵亡、旗子落地、编队里再也找不到带词缀的旗，
        /// 都继续返回锁定值，直到编队覆灭（<see cref="Locked"/> 在编队人数归零时清掉）。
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

        /// <summary>编队稳定键：队序号 ×64 + 兵种序号。不用 Formation 自身的 GetHashCode（它读 Team，可能已析构）。</summary>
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

        /// <summary>
        /// 结果签名：来源 + 每一项数值。空结果也按 note 区分（「没大旗」和「旗没词缀」是两件事）。
        /// 数值一变（换了旗手、换了词缀档位）就再记一行，便于实机确认光环真的在变。
        /// </summary>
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

            // 一局里每个编队只记一次，用来实机确认光环真的算出来了（不刷屏）。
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

        /// <summary>找编队里扛大旗的那个士兵，取他那面旗的词缀。</summary>
        private static FormationBonus Compute(Formation formation, out string note)
        {
            Agent bearer = null;
            int banners = 0;
            FormationBonus found = new FormationBonus();
            formation.ApplyActionOnEachUnit(delegate(Agent unit)
            {
                if (bearer != null || unit == null || !unit.IsActive())
                {
                    return;
                }
                FormationBonus bonus = new FormationBonus();
                int large = AccumulateLargeUnit(unit, bonus);
                if (large == 0)
                {
                    return;
                }
                bearer = unit;
                banners = large;
                found = bonus;
            });

            if (bearer == null)
            {
                note = "编队内没有大旗";
                return new FormationBonus();
            }
            if (found.IsEmpty)
            {
                note = "大旗手#" + bearer.Index + " 旗无词缀(" + banners + "面)";
                return new FormationBonus();
            }
            note = "来源=大旗手#" + bearer.Index + "(" + AgentName(bearer) + ")";
            return found;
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
                // 名字拿不到不影响光环计算。
            }
            return "?";
        }

        /// <summary>扫某个人自己的武器槽，只认大旗（`RYB_malfoy_banner_*`），返回找到的大旗数量，命中的词缀加进 total。</summary>
        private static int AccumulateLargeUnit(Agent agent, FormationBonus total)
        {
            MissionEquipment equipment = agent.Equipment;
            if (equipment == null)
            {
                return 0;
            }

            int banners = 0;
            // MissionEquipment 只有 5 个武器槽（反编译 MissionEquipment.cs:147 `_weaponSlots = new MissionWeapon[5]`），
            // 12 槽的 NumEquipmentSetSlots 是完整装备集（含护甲/马），越界会抛 IndexOutOfRange。
            for (int i = 0; i < (int)EquipmentIndex.NumAllWeaponSlots; i++)
            {
                MissionWeapon weapon = equipment[(EquipmentIndex)i];
                if (weapon.IsEmpty || weapon.Item == null)
                {
                    continue;
                }
                if (!IsLargeBanner(weapon.Item))
                {
                    continue;
                }
                banners++;

                List<AffixDefinition> defs;
                RarityTier rarity;
                if (!AffixCatalog.TryIdentifyAll(weapon.ItemModifier, out defs, out rarity) || defs == null)
                {
                    continue;
                }
                for (int j = 0; j < defs.Count; j++)
                {
                    if (defs[j] != null)
                    {
                        total.Add(defs[j].FormationAt(rarity));
                    }
                }
            }
            return banners;
        }

        /// <summary>大旗 = CBI 的 `RYB_malfoy_banner_*`（见 BannerBearerBehavior.cs:1499-1503 的 IsLargeBanner）。</summary>
        private static bool IsLargeBanner(ItemObject item)
        {
            return item != null
                && item.IsBannerItem
                && item.StringId != null
                && item.StringId.StartsWith("RYB_malfoy_banner_", StringComparison.Ordinal);
        }
    }
}