using System;
using System.Collections.Generic;
using CoopBridge;
using CoopBridge.Sync;

namespace CoopBattleImmersion
{
    internal sealed class SmallBannerEntry
    {
        internal string AgentId;
        internal string ItemId;
        internal string BannerCode;
        internal string ModifierId;

        internal string Encode()
        {
            return new SyncWriter().Add(AgentId).Add(ItemId).Add(BannerCode).Add(ModifierId).Encode();
        }

        internal static SmallBannerEntry Decode(string payload)
        {
            SyncReader reader = SyncReader.Parse(payload);
            SmallBannerEntry entry = new SmallBannerEntry
            {
                AgentId = reader.Str(),
                ItemId = reader.Str(),
                BannerCode = reader.Str(),
                ModifierId = reader.Str(),
            };
            Guid id;
            if (reader.Malformed || !reader.AtEnd || !Guid.TryParse(entry.AgentId, out id) || id == Guid.Empty
                || entry.ItemId == null
                || (!entry.ItemId.StartsWith("RYB_small_", StringComparison.Ordinal)
                    && !entry.ItemId.StartsWith("RYB_malfoy_banner_", StringComparison.Ordinal))
                || entry.ItemId.Length > 128 || (entry.BannerCode != null && entry.BannerCode.Length > 32767)
                || (entry.ModifierId != null && entry.ModifierId.Length > 128))
            {
                return null;
            }
            return entry;
        }
    }

    internal sealed class SmallBannerPlan
    {
        internal string InstanceId;
        internal readonly List<SmallBannerEntry> Entries = new List<SmallBannerEntry>();

        internal string Encode()
        {
            List<string> entries = new List<string>();
            for (int i = 0; i < Entries.Count; i++)
            {
                entries.Add(Entries[i].Encode());
            }
            return new SyncWriter().Add(InstanceId).AddList(entries).Encode();
        }

        internal static SmallBannerPlan Decode(string payload)
        {
            SyncReader reader = SyncReader.Parse(payload);
            SmallBannerPlan plan = new SmallBannerPlan { InstanceId = reader.Str() };
            List<string> entries = reader.StrList();
            if (reader.Malformed || !reader.AtEnd || string.IsNullOrEmpty(plan.InstanceId)
                || plan.InstanceId.Length > 128 || entries.Count > 2048)
            {
                return null;
            }

            for (int i = 0; i < entries.Count; i++)
            {
                SmallBannerEntry entry = SmallBannerEntry.Decode(entries[i]);
                if (entry == null)
                {
                    return null;
                }
                plan.Entries.Add(entry);
            }
            return plan;
        }
    }

    /// <summary>host 只选一次目标，服务端保存并广播；各端必须按 Coop Agent GUID 应用，不能用本机 Agent.Index。</summary>
    internal static class SmallBannerSync
    {
        internal const string RequestKind = "cbi.small-banner.plan";
        internal const string DocKey = "cbi.small-banners";
        private const int MaxBattles = 8;

        private static readonly Dictionary<string, SmallBannerPlan> Plans =
            new Dictionary<string, SmallBannerPlan>(StringComparer.Ordinal);
        private static readonly List<string> BattleOrder = new List<string>();

        private static bool _installed;

        internal static void Install()
        {
            if (_installed)
            {
                return;
            }
            _installed = true;

            Session.OnReset("CoopBattleImmersion.small-banners", delegate
            {
                Plans.Clear();
                BattleOrder.Clear();
            });

            if (Env.IsServer)
            {
                SyncKernel.On(RequestKind, HandleRequest);
            }
            else
            {
                SyncKernel.OnDoc(DocKey, ApplyDoc);
            }
        }

        internal static bool Send(SmallBannerPlan plan, Action<bool, string> onReply = null)
        {
            if (plan == null || string.IsNullOrEmpty(plan.InstanceId) || plan.Entries.Count == 0)
            {
                if (onReply != null)
                {
                    onReply(true, null);
                }
                return true;
            }

            string payload = plan.Encode();
            return SyncKernel.Send(RequestKind, null, delegate(SyncWriter writer)
            {
                writer.Add(payload);
            }, delegate(bool ok, string reason)
            {
                if (!ok)
                {
                    Log.Warn("[banner-sync] 小旗计划未确认：instance=" + plan.InstanceId + ", reason=" + reason);
                }
                if (onReply != null)
                {
                    onReply(ok, reason);
                }
            });
        }

        internal static int GetPlan(string instanceId, out SmallBannerPlan plan)
        {
            plan = null;
            if (string.IsNullOrEmpty(instanceId))
            {
                return 0;
            }

            SmallBannerPlan found;
            if (!Plans.TryGetValue(instanceId, out found))
            {
                return 0;
            }
            plan = found;
            return SyncKernel.LastRev(DocKey);
        }

        private static void HandleRequest(SyncRequest request)
        {
            if (string.IsNullOrEmpty(request.Actor))
            {
                request.Reply(false, "无法确认请求玩家");
                return;
            }

            SmallBannerPlan plan = SmallBannerPlan.Decode(request.Body.Str());
            if (plan == null || !request.Body.AtEnd || plan.Entries.Count == 0)
            {
                request.Reply(false, "小旗计划格式无效");
                return;
            }

            Store(plan);
            PublishAll();
            request.Reply(true);
            Log.Info("[banner-sync] 服务端保存小旗计划：instance=" + plan.InstanceId
                + ", actor=" + request.Actor + ", entries=" + plan.Entries.Count);
        }

        private static void PublishAll()
        {
            List<string> encoded = new List<string>();
            for (int i = 0; i < BattleOrder.Count; i++)
            {
                SmallBannerPlan plan;
                if (Plans.TryGetValue(BattleOrder[i], out plan))
                {
                    encoded.Add(plan.Encode());
                }
            }

            SyncKernel.Publish(DocKey, delegate(SyncWriter writer)
            {
                writer.AddList(encoded);
            });
        }

        private static SyncDocResult ApplyDoc(SyncDoc doc)
        {
            List<string> encoded = doc.Body.StrList();
            if (doc.Body.Malformed || !doc.Body.AtEnd || encoded.Count > MaxBattles)
            {
                Log.Warn("[banner-sync] 小旗文档格式无效，rev=" + doc.Rev);
                return SyncDocResult.Rejected;
            }

            Dictionary<string, SmallBannerPlan> received =
                new Dictionary<string, SmallBannerPlan>(StringComparer.Ordinal);
            for (int i = 0; i < encoded.Count; i++)
            {
                SmallBannerPlan plan = SmallBannerPlan.Decode(encoded[i]);
                if (plan == null || received.ContainsKey(plan.InstanceId))
                {
                    Log.Warn("[banner-sync] 小旗文档含无效或重复战斗，rev=" + doc.Rev);
                    return SyncDocResult.Rejected;
                }
                received.Add(plan.InstanceId, plan);
            }

            Plans.Clear();
            BattleOrder.Clear();
            foreach (KeyValuePair<string, SmallBannerPlan> pair in received)
            {
                Plans.Add(pair.Key, pair.Value);
                BattleOrder.Add(pair.Key);
            }
            Log.Info("[banner-sync] 已接收旗帜文档：rev=" + doc.Rev + ", battles=" + Plans.Count);
            return SyncDocResult.Applied;
        }

        private static void Store(SmallBannerPlan plan)
        {
            if (!Plans.ContainsKey(plan.InstanceId))
            {
                BattleOrder.Add(plan.InstanceId);
            }
            Plans[plan.InstanceId] = plan;

            while (BattleOrder.Count > MaxBattles)
            {
                string oldest = BattleOrder[0];
                BattleOrder.RemoveAt(0);
                Plans.Remove(oldest);
            }
        }
    }
}
