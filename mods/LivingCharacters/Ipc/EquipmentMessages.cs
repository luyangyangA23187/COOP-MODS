using Common.Messaging;
using ProtoBuf;

namespace LivingCharacters.Ipc
{
    /// <summary>
    /// 客户端 → 服务端：把某个英雄的三套装备（战斗 / 民用 / 潜行）整体覆盖过去。
    ///
    /// 为什么需要它：Coop 原生的装备同步走 `CompleteTrade`（`InventoryLogic.DoneLogic` 前置里拼
    /// `CharacterIdEquipmentsData`，服务端按这份数据写英雄装备再广播回来）。某些英雄那份数据会
    /// 丢（例如名单里的 `CharacterObject` 与 `Hero` 不是同一个对象时，`AddHeroEquipmentData` 会
    /// 静默跳过），表现就是：界面里能穿上，点完成就回滚，服务端永远没有这件装备。
    ///
    /// 这条通道不依赖那条路：客户端在点完成时把自己这边的三套装备**原样**发过来，服务端按
    /// 「和自己的当前装备做差集」应用，差集同时用来修正队伍物品栏（多的减掉、少的补回）。
    ///
    /// 字段仍然只用 string（protobuf 的 repeated 在个别宿主上炸过，见 AGENTS.md §3.6），
    /// 具体编码见 `EquipmentSpec`。
    /// </summary>
    [ProtoContract]
    public sealed class EquipmentRequest : IMessage
    {
        [ProtoMember(1)]
        public string HeroId;

        [ProtoMember(2)]
        public string Spec;
    }

    /// <summary>服务端 → 请求方：应用结果（失败时 <see cref="Reason"/> 是给玩家看的一句话）。</summary>
    [ProtoContract]
    public sealed class EquipmentResponse : IMessage
    {
        [ProtoMember(1)]
        public string HeroId;

        [ProtoMember(2)]
        public bool Ok;

        [ProtoMember(3)]
        public string Reason;
    }

    /// <summary>
    /// 服务端 → **所有**客户端：某个英雄的装备已被覆盖，请本地套用。
    ///
    /// 必须自己广播：装备槽（`Equipment._itemSlots`）不是 Coop 自动同步的字段（它只同步
    /// `Equipment._equipmentType` 这个枚举），所以服务端写完不广播的话，除了请求者没人看得到。
    /// </summary>
    [ProtoContract]
    public sealed class EquipmentApplied : IMessage
    {
        [ProtoMember(1)]
        public string HeroId;

        [ProtoMember(2)]
        public string Spec;
    }
}
