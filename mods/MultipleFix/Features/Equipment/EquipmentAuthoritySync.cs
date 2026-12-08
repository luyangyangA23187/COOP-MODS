using System;
using System.Collections.Generic;
using CoopBridge;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace MultipleFix
{
    /// <summary>Coop 原生 UpdateEquipmentClients 整包可能发送后仍未被客户端应用，equip.auth 必须独立兜底并直接写 Equipment._itemSlots。
    /// 文档携带全部保留英雄的完整快照；本机解析不到的物品或词缀必须保留原槽。</summary>
    internal static class EquipmentAuthoritySync
    {
        public const string DocKey = "equip.auth";

        private const int KindCount = 3;
        private const int SlotCount = Equipment.EquipmentSlotLength;
        private const int MaxHeroes = 64;

        private static readonly Dictionary<string, string> Snapshots =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly List<string> HeroOrder = new List<string>();

        private static bool _installed;

        private sealed class DecodedHero
        {
            public string HeroId;
            public EquipmentElement[][] Sets;
            public bool[] Resolved;
            public int Missing;
        }

        public static void Install()
        {
            if (_installed)
            {
                return;
            }
            _installed = true;
            try
            {
                Session.OnReset("MultipleFix.equip.auth", delegate
                {
                    Snapshots.Clear();
                    HeroOrder.Clear();
                });

                if (Env.IsServer)
                {
                    Log.Info("[equip] 服务端：权威装备文档只发布不应用（doc=" + DocKey + "）");
                    return;
                }

                SyncKernel.OnDoc(DocKey, ApplyDoc);
                Log.Info("[equip] 客户端：已注册权威装备应用入口 doc=" + DocKey);
            }
            catch (Exception e)
            {
                Log.Error("[equip] 权威装备文档注册失败", e);
            }
        }

        public static bool Publish(string heroId, Equipment[] live, string cause)
        {
            if (!Env.IsServer || string.IsNullOrEmpty(heroId) || live == null)
            {
                return false;
            }

            try
            {
                StoreSnapshot(heroId, EncodeSnapshot(heroId, live));
                bool published = SyncKernel.Publish(DocKey, WriteSnapshots);
                Log.Info("[equip] 权威装备文档发布：英雄=" + heroId + " 来源=" + (cause ?? "unknown")
                    + " 结果=" + (published ? "已发送" : "失败") + " heroes=" + Snapshots.Count
                    + " rev=" + SyncKernel.LastRev(DocKey));
                return published;
            }
            catch (Exception e)
            {
                Log.Warn("[equip] 权威装备文档发布失败：英雄=" + heroId + " "
                    + e.GetType().Name + ": " + e.Message);
                return false;
            }
        }

        private static string EncodeSnapshot(string heroId, Equipment[] live)
        {
            SyncWriter writer = new SyncWriter();
            writer.Add(heroId);
            for (int kind = 0; kind < KindCount; kind++)
            {
                EquipmentElement[] slots = live[kind] == null ? null
                    : CoopReflect.Field(live[kind], "_itemSlots") as EquipmentElement[];
                for (int slot = 0; slot < SlotCount; slot++)
                {
                    EquipmentElement element = slots != null && slot < slots.Length
                        ? slots[slot]
                        : default(EquipmentElement);
                    writer.Add(element.Item == null ? string.Empty : (element.Item.StringId ?? string.Empty));
                    writer.Add(element.ItemModifier == null ? string.Empty
                        : (element.ItemModifier.StringId ?? string.Empty));
                }
            }
            return writer.Encode();
        }

        private static void StoreSnapshot(string heroId, string payload)
        {
            Snapshots[heroId] = payload;
            HeroOrder.Remove(heroId);
            HeroOrder.Add(heroId);
            while (HeroOrder.Count > MaxHeroes)
            {
                string oldest = HeroOrder[0];
                HeroOrder.RemoveAt(0);
                Snapshots.Remove(oldest);
            }
        }

        private static void WriteSnapshots(SyncWriter writer)
        {
            List<string> encoded = new List<string>(HeroOrder.Count);
            for (int i = 0; i < HeroOrder.Count; i++)
            {
                string payload;
                if (Snapshots.TryGetValue(HeroOrder[i], out payload))
                {
                    encoded.Add(payload);
                }
            }
            writer.AddList(encoded);
        }

        private static SyncDocResult ApplyDoc(SyncDoc doc)
        {
            if (doc == null || doc.Body == null)
            {
                return SyncDocResult.Rejected;
            }
            if (Campaign.Current == null || MBObjectManager.Instance == null)
            {
                Log.Info("[equip] 战役或物品表未就绪，权威装备 rev=" + doc.Rev + " 暂缓应用");
                return SyncDocResult.Deferred;
            }

            try
            {
                List<DecodedHero> decoded;
                string error;
                if (!TryDecodeDocument(doc.Body, out decoded, out error))
                {
                    Log.Warn("[equip] 客户端拒绝权威装备文档 rev=" + doc.Rev + "：" + error);
                    return SyncDocResult.Rejected;
                }

                int missingHeroes = 0;
                int changed = 0;
                int occupied = 0;
                int missing = 0;
                for (int i = 0; i < decoded.Count; i++)
                {
                    DecodedHero snapshot = decoded[i];
                    Hero hero = HeroLookup.Find(snapshot.HeroId);
                    if (hero == null || hero.CharacterObject == null)
                    {
                        missingHeroes++;
                        Log.Warn("[equip] 客户端暂缓权威装备：找不到英雄 " + snapshot.HeroId
                            + " rev=" + doc.Rev);
                        continue;
                    }

                    ApplyHero(hero, snapshot, ref changed, ref occupied);
                    missing += snapshot.Missing;
                }

                Log.Info("[equip] 客户端处理权威装备：rev=" + doc.Rev + " heroes=" + decoded.Count
                    + " 占用槽=" + occupied + " 变更=" + changed + " 缺英雄=" + missingHeroes
                    + " 缺物品/词缀=" + missing + " result=" + (missingHeroes == 0 ? "applied" : "deferred"));
                return missingHeroes == 0 ? SyncDocResult.Applied : SyncDocResult.Deferred;
            }
            catch (Exception e)
            {
                Log.Warn("[equip] 权威装备文档应用失败 rev=" + doc.Rev + "："
                    + e.GetType().Name + ": " + e.Message);
                return SyncDocResult.Deferred;
            }
        }

        private static bool TryDecodeDocument(SyncReader body, out List<DecodedHero> decoded, out string error)
        {
            decoded = new List<DecodedHero>();
            error = null;
            if (body == null)
            {
                error = "正文为空";
                return false;
            }

            List<string> encoded = body.StrList();
            if (body.Malformed || !body.AtEnd || encoded.Count > MaxHeroes)
            {
                error = "英雄快照列表形状不完整或超过上限";
                return false;
            }

            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < encoded.Count; i++)
            {
                DecodedHero snapshot = new DecodedHero();
                if (!TryDecodePayload(SyncReader.Parse(encoded[i]), out snapshot.HeroId,
                        out snapshot.Sets, out snapshot.Resolved, out snapshot.Missing))
                {
                    error = "第 " + (i + 1) + " 个英雄快照形状不完整";
                    return false;
                }
                if (!seen.Add(snapshot.HeroId))
                {
                    error = "英雄快照重复：" + snapshot.HeroId;
                    return false;
                }
                decoded.Add(snapshot);
            }
            return true;
        }

        private static void ApplyHero(Hero hero, DecodedHero snapshot, ref int changed, ref int occupied)
        {
            CharacterObject character = hero.CharacterObject;
            Equipment[] live =
            {
                character.FirstBattleEquipment,
                character.FirstCivilianEquipment,
                character.FirstStealthEquipment
            };

            for (int kind = 0; kind < KindCount; kind++)
            {
                EquipmentElement[] slots = live[kind] == null ? null
                    : CoopReflect.Field(live[kind], "_itemSlots") as EquipmentElement[];
                for (int slot = 0; slot < SlotCount; slot++)
                {
                    if (slots == null || slot >= slots.Length)
                    {
                        continue;
                    }

                    int index = kind * SlotCount + slot;
                    if (!snapshot.Resolved[index])
                    {
                        if (slots[slot].Item != null)
                        {
                            occupied++;
                        }
                        continue;
                    }

                    EquipmentElement next = snapshot.Sets[kind][slot];
                    if (!EquipmentSpec.SameElement(slots[slot], next))
                    {
                        slots[slot] = next;
                        changed++;
                    }
                    if (next.Item != null)
                    {
                        occupied++;
                    }
                }
            }

            if (hero.PartyBelongedTo != null)
            {
                hero.PartyBelongedTo.Party.SetVisualAsDirty();
            }
        }

        internal static bool TryDecodePayload(SyncReader body, out string heroId,
            out EquipmentElement[][] parsed, out bool[] resolved, out int missing)
        {
            heroId = null;
            parsed = null;
            resolved = null;
            missing = 0;
            if (body == null)
            {
                return false;
            }

            const int count = KindCount * SlotCount;
            string[] itemIds = new string[count];
            string[] modifierIds = new string[count];
            heroId = body.Str(null);
            if (heroId == null)
            {
                return false;
            }
            for (int i = 0; i < count; i++)
            {
                itemIds[i] = body.Str(null);
                modifierIds[i] = body.Str(null);
                if (itemIds[i] == null || modifierIds[i] == null)
                {
                    return false;
                }
            }
            if (body.Malformed || !body.AtEnd || string.IsNullOrEmpty(heroId))
            {
                return false;
            }

            parsed = new EquipmentElement[KindCount][];
            for (int kind = 0; kind < KindCount; kind++)
            {
                parsed[kind] = new EquipmentElement[SlotCount];
            }
            resolved = new bool[count];
            MBObjectManager manager = MBObjectManager.Instance;
            for (int kind = 0; kind < KindCount; kind++)
            {
                for (int slot = 0; slot < SlotCount; slot++)
                {
                    int index = kind * SlotCount + slot;
                    string itemId = itemIds[index];
                    string modifierId = modifierIds[index];
                    if (string.IsNullOrEmpty(itemId))
                    {
                        if (!string.IsNullOrEmpty(modifierId))
                        {
                            return false;
                        }
                        resolved[index] = true;
                        continue;
                    }

                    ItemObject item = manager == null ? null : manager.GetObject<ItemObject>(itemId);
                    if (item == null)
                    {
                        missing++;
                        continue;
                    }
                    ItemModifier modifier = string.IsNullOrEmpty(modifierId) || manager == null
                        ? null
                        : manager.GetObject<ItemModifier>(modifierId);
                    if (!string.IsNullOrEmpty(modifierId) && modifier == null)
                    {
                        missing++;
                        continue;
                    }

                    parsed[kind][slot] = new EquipmentElement(item, modifier);
                    resolved[index] = true;
                }
            }
            return true;
        }
    }
}
