using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TaleWorlds.CampaignSystem;

namespace LivingCharacters
{
    /// <summary>一条待写入的记忆事件（MVP 只用于 Record，不落盘）。</summary>
    public sealed class MemoryEvent
    {
        public string Id;
        public string Kind;
        public string ActorId;
        public string SubjectId;
        public float Valence;
        public float Salience;
        public double Day;
        public string Summary;

        /// <summary>事件里的地点（掠村/易主的聚落 id），给客户端查本地化名字用。</summary>
        public string ObjectId;

        /// <summary>事件里的第三方角色（`kin_executed` 的被处决者 id）。</summary>
        public string VictimId;
    }

    /// <summary>观察者-对象-类型的聚合记录；落盘主体。</summary>
    public sealed class MemoryRecord
    {
        public string ObserverId;
        public string SubjectId;
        public string Kind;
        public float Strength;
        public int Count;
        public double FirstDay;
        public double LastDay;
        public string LastSummary;

        /// <summary>
        /// 事件里出现的**地点**（`raid` 的村子 / `fief` 的城镇）的 StringId。
        /// 只给客户端显示用：服务端拼的句子是英文名，客户端拿 id 自己查本地化名字。
        /// </summary>
        public string ObjectId;

        /// <summary>事件里出现的**第三个人**（`kin_executed` 的被处决者）的 StringId，同上。</summary>
        public string VictimId;
    }

    /// <summary>查询结果；MVP 只算 Affinity。</summary>
    public struct Impression
    {
        public float Affinity;

        public bool IsEmpty
        {
            get { return Math.Abs(Affinity) < 0.0001f; }
        }
    }

    /// <summary>
    /// 服务端权威的成对记忆。只在主线程使用；MVP 不做见证人/传播。
    /// </summary>
    internal sealed class MemoryStore
    {
        public static readonly MemoryStore Instance = new MemoryStore();

        private const float HalfLifeDays = 45f;
        private const int MaxPerObserver = 256;
        private const int MaxPerPair = 48;

        private readonly Dictionary<string, MemoryRecord> _records =
            new Dictionary<string, MemoryRecord>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<MemoryRecord>> _byPair =
            new Dictionary<string, List<MemoryRecord>>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<MemoryRecord>> _byObserver =
            new Dictionary<string, List<MemoryRecord>>(StringComparer.Ordinal);

        public int Count
        {
            get { return _records.Count; }
        }

        public void Record(string kind, Hero observer, Hero subject,
            float valence, float salience, string summary,
            string objectId = null, string victimId = null)
        {
            if (!Config.Current.MemoryEnable || !Config.Current.Enable)
            {
                return;
            }
            if (observer == null || subject == null || observer == subject)
            {
                return;
            }
            if (string.IsNullOrEmpty(SafeId(observer)) || string.IsNullOrEmpty(SafeId(subject)))
            {
                return;
            }
            if (observer.IsDead || subject.IsDead)
            {
                return;
            }
            if (string.IsNullOrEmpty(kind) || Math.Abs(valence * salience) < 0.0001f)
            {
                return;
            }

            string observerId = SafeId(observer);
            string subjectId = SafeId(subject);
            string key = Key(observerId, subjectId, kind);
            double now = NowDays();

            MemoryRecord record;
            if (_records.TryGetValue(key, out record))
            {
                record.Strength = Clamp(Decay(record.Strength, now - record.LastDay)
                    + valence * salience, -1f, 1f);
                record.Count = Math.Min(999, record.Count + 1);
                record.LastDay = now;
                if (!string.IsNullOrEmpty(summary))
                {
                    record.LastSummary = summary;
                }
                if (!string.IsNullOrEmpty(objectId))
                {
                    record.ObjectId = objectId;
                }
                if (!string.IsNullOrEmpty(victimId))
                {
                    record.VictimId = victimId;
                }
            }
            else
            {
                record = new MemoryRecord
                {
                    ObserverId = observerId,
                    SubjectId = subjectId,
                    Kind = kind,
                    Strength = Clamp(valence * salience, -1f, 1f),
                    Count = 1,
                    FirstDay = now,
                    LastDay = now,
                    LastSummary = summary ?? string.Empty,
                    ObjectId = objectId,
                    VictimId = victimId
                };
                _records[key] = record;
                AddIndex(_byPair, PairKey(observerId, subjectId), record);
                AddIndex(_byObserver, observerId, record);
            }

            TrimPair(observerId, subjectId);
            TrimObserver(observerId);
            TrimGlobal();

            if (Config.Current.DebugLog)
            {
                Log.Info("[mem] " + Name(observer) + " -> " + Name(subject)
                    + " " + kind + " v=" + valence.ToString("0.00", CultureInfo.InvariantCulture)
                    + " s=" + salience.ToString("0.00", CultureInfo.InvariantCulture));
            }
        }

        public void Record(MemoryEvent e, Hero observer, Hero subject)
        {
            if (e == null)
            {
                return;
            }
            // 2026-11-27 评审：这个重载会把 `ObjectId` / `VictimId` 丢掉（地点与第三方角色静默消失），
            // 也不按 `e.Id` 去重（同一事件回放两次会 Count++ 两次）。目前全仓没有调用者，
            // 保留一个「会丢字段」的入口迟早被误用，所以直接把字段一起传下去。
            Record(e.Kind, observer, subject, e.Valence, e.Salience, e.Summary,
                e.ObjectId, e.VictimId);
        }

        /// <summary>
        /// 观察者对对象的**负面**积累（0~1）：只算负记录、只取衰减后的绝对值，
        /// 不和好感混在一起（`GetImpression` 是平均值，恩怨会被好事冲淡，这里不会）。
        /// 对应原版 `LogEntry.AsReasonForEnmity` / PM 的 `HasHarmRecord` 那个概念。
        /// </summary>
        public float GetHarm(Hero observer, Hero subject)
        {
            if (observer == null || subject == null || observer == subject)
            {
                return 0f;
            }

            string key = PairKey(SafeId(observer), SafeId(subject));
            List<MemoryRecord> list;
            if (!_byPair.TryGetValue(key, out list) || list.Count == 0)
            {
                return 0f;
            }

            double now = NowDays();
            float sum = 0f;
            for (int i = 0; i < list.Count; i++)
            {
                MemoryRecord r = list[i];
                if (r == null || r.Strength >= 0f)
                {
                    continue;
                }
                float decayed = Decay(r.Strength, now - r.LastDay);
                if (decayed < 0f)
                {
                    sum += decayed;
                }
            }
            if (sum < -1f)
            {
                sum = -1f;
            }
            return -sum;
        }

        /// <summary>恩怨是否够深（默认 0.15 ≈ 一次小败 / 一次掠村）。</summary>
        public bool HasHarm(Hero observer, Hero subject, float minMagnitude = 0.15f)
        {
            return GetHarm(observer, subject) >= minMagnitude;
        }

        /// <summary>
        /// 观察者对对象的**正面**积累（0~1）：只算正记录、只取衰减后的值。
        /// 对应 PM `NPCRevenueSystem.HasHelpRecord`「这人帮过我」——第三方介入里
        /// 「报恩增援 / 背刺倒戈」两个分支全靠它（`GetImpression` 是平均值，一次大恩会被别的记录冲淡）。
        /// </summary>
        public float GetGratitude(Hero observer, Hero subject)
        {
            if (observer == null || subject == null || observer == subject)
            {
                return 0f;
            }

            List<MemoryRecord> list;
            if (!_byPair.TryGetValue(PairKey(SafeId(observer), SafeId(subject)), out list) || list.Count == 0)
            {
                return 0f;
            }

            double now = NowDays();
            float sum = 0f;
            for (int i = 0; i < list.Count; i++)
            {
                MemoryRecord r = list[i];
                if (r == null || r.Strength <= 0f)
                {
                    continue;
                }
                float decayed = Decay(r.Strength, now - r.LastDay);
                if (decayed > 0f)
                {
                    sum += decayed;
                }
            }
            return sum > 1f ? 1f : sum;
        }

        /// <summary>对方是否真的帮过我（默认 0.15 ≈ 一次释放 / 一次赠城）。</summary>
        public bool HasHelp(Hero observer, Hero subject, float minMagnitude = 0.15f)
        {
            return GetGratitude(observer, subject) >= minMagnitude;
        }

        /// <summary>有没有某一类记录（给「复仇誓言只发一次」用）。</summary>
        public bool HasKind(Hero observer, Hero subject, string kind)
        {
            if (observer == null || subject == null || string.IsNullOrEmpty(kind))
            {
                return false;
            }
            List<MemoryRecord> list;
            if (!_byPair.TryGetValue(PairKey(SafeId(observer), SafeId(subject)), out list))
            {
                return false;
            }
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && string.Equals(list[i].Kind, kind, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>谁对谁恨得最深（给「领主解释为何敌对」用）。返回 harm 值，找不到返回 0。</summary>
        public float GetStrongerHarm(Hero a, Hero b, out bool aHatesB)
        {
            float ab = GetHarm(a, b);
            float ba = GetHarm(b, a);
            aHatesB = ab >= ba;
            return aHatesB ? ab : ba;
        }

        public Impression GetImpression(Hero observer, Hero subject)
        {            Impression result;
            result.Affinity = 0f;
            if (observer == null || subject == null || observer == subject)
            {
                return result;
            }

            string key = PairKey(SafeId(observer), SafeId(subject));
            List<MemoryRecord> list;
            if (!_byPair.TryGetValue(key, out list) || list.Count == 0)
            {
                return result;
            }

            double now = NowDays();
            float sum = 0f;
            float weightSum = 0f;
            for (int i = 0; i < list.Count; i++)
            {
                MemoryRecord r = list[i];
                float decayed = Decay(r.Strength, now - r.LastDay);
                float w = AffinityWeight(r.Kind);
                sum += decayed * w;
                weightSum += w;
            }
            if (weightSum <= 0f)
            {
                return result;
            }
            // 2026-11-27 评审修正（D5）：PM `PersonalityMemorySystem.GetAffinity`（`:163-178`）是
            // `sum / max(1, 权重和 * 0.35)`，**不是算术平均**。原来的 `sum / n` 让「1 条」与
            // 「3 条同向」给出同一个数（0.28），而 PM 里 3 条 0.28 的恩情是 0.80——
            // 重复事件在 PM 里是累积的。所有吃 affinity 的门槛（结盟 ≥0.12、投靠、增援、
            // 攻击偏向）都因此被系统性压到 1/3 左右。
            // 另外 PM 不过滤「衰减到很小」的条目（它全加），所以这里也去掉 0.02 阈值，
            // 保持分子分母口径一致。
            result.Affinity = Clamp(sum / Math.Max(1f, weightSum * 0.35f), -1f, 1f);
            return result;
        }

        /// <summary>
        /// 好感计算里的单条权重。PM `PersonalityMemorySystem.cs:170`：
        /// `背叛` 与 `亲属遇害` 记 1.5 倍，其余 1.0。
        /// 我们这边对应的 kind 是 `tp_betray`（第三方倒戈背刺）与 `kin_executed`（亲属被处决）。
        /// </summary>
        private static float AffinityWeight(string kind)
        {
            return (kind == "tp_betray" || kind == "kin_executed") ? 1.5f : 1f;
        }

        /// <summary>百科/调试用：取与 hero 和 local 相关、按最近时间排序的记录。</summary>
        public List<MemoryRecord> GetRecent(Hero hero, Hero local, int max)
        {
            List<MemoryRecord> result = new List<MemoryRecord>();
            if (hero == null)
            {
                return result;
            }
            string heroId = SafeId(hero);
            string localId = local == null ? null : SafeId(local);
            if (string.IsNullOrEmpty(heroId))
            {
                return result;
            }

            foreach (MemoryRecord r in _records.Values)
            {
                bool heroIsObserver = r.ObserverId == heroId;
                bool heroIsSubject = r.SubjectId == heroId;
                if (!heroIsObserver && !heroIsSubject)
                {
                    continue;
                }
                if (!string.IsNullOrEmpty(localId))
                {
                    bool localIsOther = heroIsObserver
                        ? r.SubjectId == localId
                        : r.ObserverId == localId;
                    if (!localIsOther)
                    {
                        continue;
                    }
                }
                result.Add(r);
                if (result.Count > 512)
                {
                    break;
                }
            }

            result.Sort(delegate(MemoryRecord a, MemoryRecord b)
            {
                return b.LastDay.CompareTo(a.LastDay);
            });
            if (result.Count > max)
            {
                result.RemoveRange(max, result.Count - max);
            }
            return result;
        }

        public string Export()
        {
            StringBuilder sb = new StringBuilder(_records.Count * 48);
            foreach (MemoryRecord r in _records.Values)
            {
                sb.Append(r.ObserverId).Append('|')
                  .Append(r.SubjectId).Append('|')
                  .Append(r.Kind).Append('|')
                  .Append(r.Strength.ToString("R", CultureInfo.InvariantCulture)).Append('|')
                  .Append(r.Count.ToString(CultureInfo.InvariantCulture)).Append('|')
                  .Append(r.LastDay.ToString("R", CultureInfo.InvariantCulture)).Append('|')
                  .Append(Clean(r.LastSummary)).Append('|')
                  // 8/9 两列是 2026-11-26 加的（地点 / 第三人），老存档读到 7 列就按空处理。
                  .Append(Clean(r.ObjectId)).Append('|')
                  .Append(Clean(r.VictimId)).Append('\n');
            }
            return sb.ToString();
        }

        public void Import(string blob)
        {
            Clear();
            if (string.IsNullOrEmpty(blob))
            {
                return;
            }

            string[] lines = blob.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrEmpty(line))
                {
                    continue;
                }
                string[] parts = line.Split('|');
                if (parts.Length < 7)
                {
                    continue;
                }

                float strength;
                int count;
                double lastDay;
                if (!float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out strength)) continue;
                if (!int.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out count)) continue;
                if (!double.TryParse(parts[5], NumberStyles.Float, CultureInfo.InvariantCulture, out lastDay)) continue;

                MemoryRecord r = new MemoryRecord
                {
                    ObserverId = parts[0],
                    SubjectId = parts[1],
                    Kind = parts[2],
                    Strength = Clamp(strength, -1f, 1f),
                    Count = count,
                    FirstDay = lastDay,
                    LastDay = lastDay,
                    LastSummary = parts[6],
                    ObjectId = parts.Length > 7 ? parts[7] : null,
                    VictimId = parts.Length > 8 ? parts[8] : null
                };
                _records[Key(r.ObserverId, r.SubjectId, r.Kind)] = r;
                AddIndex(_byPair, PairKey(r.ObserverId, r.SubjectId), r);
                AddIndex(_byObserver, r.ObserverId, r);
            }
        }

        public void Clear()
        {
            _records.Clear();
            _byPair.Clear();
            _byObserver.Clear();
        }

        private void TrimPair(string observerId, string subjectId)
        {
            string key = PairKey(observerId, subjectId);
            List<MemoryRecord> list;
            if (!_byPair.TryGetValue(key, out list) || list.Count <= MaxPerPair)
            {
                return;
            }
            RemoveWeakest(list, list.Count - MaxPerPair);
        }

        private void TrimObserver(string observerId)
        {
            List<MemoryRecord> list;
            if (!_byObserver.TryGetValue(observerId, out list) || list.Count <= MaxPerObserver)
            {
                return;
            }
            RemoveWeakest(list, list.Count - MaxPerObserver);
        }

        private void TrimGlobal()
        {
            int max = Math.Max(100, Config.Current.MaxRecords);
            if (_records.Count <= max)
            {
                return;
            }
            List<MemoryRecord> all = new List<MemoryRecord>(_records.Values);
            all.Sort(CompareStrength);
            int remove = _records.Count - max;
            for (int i = 0; i < remove && i < all.Count; i++)
            {
                Remove(all[i]);
            }
        }

        private void RemoveWeakest(List<MemoryRecord> list, int count)
        {
            list.Sort(CompareStrength);
            for (int i = 0; i < count && i < list.Count; i++)
            {
                Remove(list[i]);
            }
        }

        private void Remove(MemoryRecord r)
        {
            if (r == null)
            {
                return;
            }
            _records.Remove(Key(r.ObserverId, r.SubjectId, r.Kind));
            RemoveIndex(_byPair, PairKey(r.ObserverId, r.SubjectId), r);
            RemoveIndex(_byObserver, r.ObserverId, r);
        }

        private static int CompareStrength(MemoryRecord a, MemoryRecord b)
        {
            return Math.Abs(a.Strength).CompareTo(Math.Abs(b.Strength));
        }

        private static void AddIndex(Dictionary<string, List<MemoryRecord>> index,
            string key, MemoryRecord record)
        {
            List<MemoryRecord> list;
            if (!index.TryGetValue(key, out list))
            {
                list = new List<MemoryRecord>();
                index[key] = list;
            }
            list.Add(record);
        }

        private static void RemoveIndex(Dictionary<string, List<MemoryRecord>> index,
            string key, MemoryRecord record)
        {
            List<MemoryRecord> list;
            if (!index.TryGetValue(key, out list))
            {
                return;
            }
            list.Remove(record);
            if (list.Count == 0)
            {
                index.Remove(key);
            }
        }

        private static float Decay(float strength, double days)
        {
            if (days <= 0)
            {
                return strength;
            }
            return (float)(strength * Math.Pow(0.5, days / HalfLifeDays));
        }

        private static double NowDays()
        {
            try
            {
                return CampaignTime.Now.ToDays;
            }
            catch
            {
                return 0.0;
            }
        }

        private static string Key(string observer, string subject, string kind)
        {
            return observer + "|" + subject + "|" + kind;
        }

        private static string PairKey(string observer, string subject)
        {
            return observer + "|" + subject;
        }

        private static string SafeId(Hero hero)
        {
            try
            {
                return hero.StringId ?? string.Empty;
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
                return hero.Name == null ? SafeId(hero) : hero.Name.ToString();
            }
            catch
            {
                return SafeId(hero);
            }
        }

        private static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return string.Empty;
            }
            return s.Replace('|', '/').Replace('\n', ' ').Replace('\r', ' ');
        }

        private static float Clamp(float v, float min, float max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }
}
