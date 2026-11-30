using Common.Messaging;
using ProtoBuf;

namespace LivingCharacters.Ipc
{
    /// <summary>
    /// 客户端 → 服务端：把「改外观」的结果交给服务端应用。
    ///
    /// 为什么必须绕一圈：Coop 的 hero 同步是**服务端权威**的——`Hero.StaticBodyProperties` /
    /// `Weight` / `Build` 三个属性的 setter 上了自动同步前缀（服务端一改就广播，客户端一改
    /// 只会在 Coop 客户端日志里留一条 "Client updated managed ..." 然后不广播）。所以客户端
    /// 不能自己写，只能发这条消息让服务端写。
    ///
    /// 字段刻意**不用数组**（protobuf repeated 在个别宿主上炸过，见 AGENTS.md §3.6），
    /// 8 个 key 拆成 8 个标量。类型全名参与 Coop 的 wire id 哈希，双端必须同名同命名空间。
    /// </summary>
    [ProtoContract]
    public sealed class AppearanceRequest : IMessage
    {
        [ProtoMember(1)]
        public string HeroId;

        [ProtoMember(2)] public ulong Key1;
        [ProtoMember(3)] public ulong Key2;
        [ProtoMember(4)] public ulong Key3;
        [ProtoMember(5)] public ulong Key4;
        [ProtoMember(6)] public ulong Key5;
        [ProtoMember(7)] public ulong Key6;
        [ProtoMember(8)] public ulong Key7;
        [ProtoMember(9)] public ulong Key8;

        [ProtoMember(10)] public float Weight;
        [ProtoMember(11)] public float Build;
    }

    /// <summary>服务端 → 请求方：应用结果。失败时 <see cref="Reason"/> 是要给玩家看的一句话。</summary>
    [ProtoContract]
    public sealed class AppearanceResponse : IMessage
    {
        [ProtoMember(1)]
        public string HeroId;

        [ProtoMember(2)]
        public bool Ok;

        [ProtoMember(3)]
        public string Reason;
    }
}
