using Common.Messaging;
using ProtoBuf;

namespace CoopSync
{
    /// <summary>必须只用一个类型，避免 Coop SerializableTypeMapper 出现未知 id；业务字段必须放 Payload，protobuf repeated 在部分宿主会炸且主 DLL 不引用 protobuf。</summary>
    [ProtoContract]
    public sealed class SyncEnvelope : IMessage
    {
        [ProtoMember(1)]
        public string Kind;

        [ProtoMember(2)]
        public string RequestId;

        /// <summary>服务端会话代际。0 表示未知；客户端一旦看到非 0 就锁定，变了就说明换了服务器/重开了档。</summary>
        [ProtoMember(3)]
        public int Epoch;

        /// <summary>服务端解析出的请求者身份（英雄 StringId）。客户端填的值只作提示，不作凭据。</summary>
        [ProtoMember(4)]
        public string Actor;

        [ProtoMember(5)]
        public string Target;

        /// <summary>文档版本，单调递增；只应用比本地更新的。</summary>
        [ProtoMember(6)]
        public int Rev;

        [ProtoMember(7)]
        public string DocKey;

        [ProtoMember(8)]
        public string Payload;

        [ProtoMember(9)]
        public bool Ok;

        [ProtoMember(10)]
        public string Reason;
    }
}
