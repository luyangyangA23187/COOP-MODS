using System;
using CoopBridge;
using CoopBridge.Sync;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace MultipleFix
{
    /// <summary>
    /// 装备权威文档（D 车道）：服务端把某英雄的三套装备整份推给客户端，客户端在游戏线程直接写
    /// `Equipment._itemSlots`，绕开 Coop 在本版本里已经失效的逐槽同步。
    ///
    /// 为什么需要这条独立通道（2026-12-06 实机证据）：
    ///   · Coop 的 `UpdateEquipmentClients` 整包我们已经在服务端构造并发过（`结果=已发送`），
    ///     但客户端下一次整包仍然是空的（服务端 01:11:09/12/16、01:12:18/22 反复拦截同一份缺槽数据）；
    ///   · 客户端 Coop 自己的 `Handle_UpdateEquipmentClients` 拿不到日志证据（客户端 Serilog 为空），
    ///     不能再把「客户端会应用」当作前提；
    ///   · 这条文档由我们自己两端处理：服务端发布、客户端应用，成功失败都落本地日志，可观测。
    ///
    /// 数据形状：heroId + 3 套 × 12 槽的 (物品 StringId, 词缀 StringId)。整份覆盖，
    /// 空字符串表示该槽应为空——服务端 live 装备就是唯一事实。
    /// </summary>
    internal static class EquipmentAuthoritySync
    {
        /// <summary>文档 key（SyncKernel 会再拼模组标签，跨模组不会串）。</summary>
        public const string DocKey = "equip.auth";

        private const int KindCount = 3;
        private const int SlotCount = Equipment.EquipmentSlotLength;

        private static bool _installed;
        private static SyncDoc _pending;

        /// <summary>OnSubModuleLoad 后由 EquipmentProtectionFeature 调一次；两端各自注册自己的角色。</summary>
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
                    _pending = null;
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

        /// <summary>
        /// 服务端发布：把 hero 当前三套装备整份写进文档。没连客户端时 Publish 返回 false 属正常。
        /// </summary>
        public static bool Publish(string heroId, Equipment[] live, string cause)
        {
            if (!Env.IsServer || string.IsNullOrEmpty(heroId) || live == null)
            {
                return false;
            }

            try
            {
                bool published = SyncKernel.Publish(DocKey, delegate(SyncWriter writer)
                {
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
                });

                Log.Info("[equip] 权威装备文档发布：英雄=" + heroId + " 来源=" + (cause ?? "unknown")
                    + " 结果=" + (published ? "已发送" : "失败")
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

        /// <summary>客户端每帧：战役没就绪时暂存的那份在这里补放。</summary>
        public static void Tick()
        {
            if (_pending == null || Campaign.Current == null)
            {
                return;
            }

            SyncDoc pending = _pending;
            _pending = null;
            ApplyDoc(pending);
        }

        private static void ApplyDoc(SyncDoc doc)
        {
            if (doc == null || doc.Body == null)
            {
                return;
            }

            if (Campaign.Current == null)
            {
                _pending = doc;
                Log.Info("[equip] 战役未就绪，权威装备 rev=" + doc.Rev + " 暂存，进战役后应用");
                return;
            }

            try
            {
                ApplyBody(doc);
            }
            catch (Exception e)
            {
                Log.Warn("[equip] 权威装备文档应用失败 rev=" + doc.Rev + "："
                    + e.GetType().Name + ": " + e.Message);
            }
        }

        private static void ApplyBody(SyncDoc doc)
        {
            SyncReader body = doc.Body;
            string heroId = body.Str();
            Hero hero = HeroLookup.Find(heroId);
            if (hero == null || hero.CharacterObject == null)
            {
                Log.Warn("[equip] 客户端应用权威装备：找不到英雄 " + (heroId ?? "<null>")
                    + " rev=" + doc.Rev);
                return;
            }

            CharacterObject character = hero.CharacterObject;
            Equipment[] live =
            {
                character.FirstBattleEquipment,
                character.FirstCivilianEquipment,
                character.FirstStealthEquipment
            };
            MBObjectManager manager = MBObjectManager.Instance;

            int changed = 0;
            int occupied = 0;
            int missing = 0;
            for (int kind = 0; kind < KindCount; kind++)
            {
                EquipmentElement[] slots = live[kind] == null ? null
                    : CoopReflect.Field(live[kind], "_itemSlots") as EquipmentElement[];
                for (int slot = 0; slot < SlotCount; slot++)
                {
                    string itemId = body.Str();
                    string modifierId = body.Str();
                    if (slots == null || slot >= slots.Length)
                    {
                        continue;
                    }

                    ItemObject item = null;
                    if (!string.IsNullOrEmpty(itemId) && manager != null)
                    {
                        item = manager.GetObject<ItemObject>(itemId);
                    }
                    if (!string.IsNullOrEmpty(itemId) && item == null)
                    {
                        missing++;
                        continue;
                    }

                    ItemModifier modifier = null;
                    if (!string.IsNullOrEmpty(modifierId) && manager != null)
                    {
                        modifier = manager.GetObject<ItemModifier>(modifierId);
                    }

                    EquipmentElement next = item == null
                        ? default(EquipmentElement)
                        : new EquipmentElement(item, modifier);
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

            Log.Info("[equip] 客户端已应用权威装备：英雄=" + hero.Name + "(" + heroId + ")"
                + " 占用槽=" + occupied + " 变更=" + changed + " 缺物品=" + missing
                + " rev=" + doc.Rev);
        }
    }
}
