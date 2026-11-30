using Common.Messaging;
using ProtoBuf;

namespace CoopSync
{
    /// <summary>
    /// 同步层的唯一消息类型。三条车道共用它，靠 <see cref="Kind"/> 区分：
    ///   · 命令（C）：客户端 → 服务端，带 RequestId；服务端回执用同一个 RequestId、同一个 Kind。
    ///   · 文档（D）：服务端 → 客户端，带 DocKey + 单调 Rev。
    ///   · 会话（S）：sync.hello（广播当前 Epoch）、sync.resync（客户端报到并报已知 rev）。
    ///
    /// 为什么只有一个类型：Coop 的 SerializableTypeMapper 按类型全名登记 id，
    /// 类型越多越容易踩「收到未知 id」；而且一条通道才可能把请求关联、会话代际、
    /// 归属校验做成一份而不是每个功能各补一套。
    ///
    /// 业务字段一律塞 <see cref="Payload"/>（长度前缀编码，见 CoopBridge.Sync.SyncWriter），
    /// 因为 protobuf 的 repeated 字段在个别宿主上炸过（AGENTS.md §7），
    /// 而且主 DLL 侧不引用 protobuf，只能用 string 这种最稳的类型。
    /// </summary>
    [ProtoContract]
    public sealed class SyncEnvelope : IMessage
    {
        /// <summary>车道/业务键，例如 "equip.set"、"sync.doc"、"sync.hello"。</summary>
        [ProtoMember(1)]
        public string Kind;

        /// <summary>命令的关联 id（客户端生成）；回执原样带回。</summary>
        [ProtoMember(2)]
        public string RequestId;

        /// <summary>服务端会话代际。0 表示未知；客户端一旦看到非 0 就锁定，变了就说明换了服务器/重开了档。</summary>
        [ProtoMember(3)]
        public int Epoch;

        /// <summary>服务端解析出的请求者身份（英雄 StringId）。客户端填的值只作提示，不作凭据。</summary>
        [ProtoMember(4)]
        public string Actor;

        /// <summary>命令的目标对象（英雄 id / 队伍 id / 物品 id 之类），具体语义由 Kind 决定。</summary>
        [ProtoMember(5)]
        public string Target;

        /// <summary>文档版本，单调递增；只应用比本地更新的。</summary>
        [ProtoMember(6)]
        public int Rev;

        /// <summary>文档键，例如 "equip:hero_x"、"spouse:hero_x"、"clan.flags"。</summary>
        [ProtoMember(7)]
        public string DocKey;

        /// <summary>业务负载：长度前缀编码的字符串序列。</summary>
        [ProtoMember(8)]
        public string Payload;

        /// <summary>回执结果。</summary>
        [ProtoMember(9)]
        public bool Ok;

        /// <summary>回执给玩家看的一句话（失败原因）。</summary>
        [ProtoMember(10)]
        public string Reason;
    }
}
