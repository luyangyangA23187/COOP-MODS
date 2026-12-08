using Common.Messaging;
using ProtoBuf;

namespace LivingCharacters.Ipc
{
    /// <summary>
    /// 客户端 → 服务端：把某个英雄的**全部**记忆（不限于本机观察到的）发过来。
    /// 类型全名参与 Coop 的 wire id 哈希（`SerializableTypeMapper`），所以双端必须是同名同命名空间。
    /// </summary>
    [ProtoContract]
    public sealed class HeroEventsRequest : IMessage
    {
        [ProtoMember(1)]
        public string HeroId;
    }

    /// <summary>服务端 → 客户端：该英雄的记忆行（服务端已经排好版，客户端只负责显示）。</summary>
    [ProtoContract]
    public sealed class HeroEventsResponse : IMessage
    {
        [ProtoMember(1)]
        public string HeroId;

        [ProtoMember(2)]
        public string[] Lines;

        /// <summary>服务端一共命中多少条（客户端可能只展示前 N 条）。</summary>
        [ProtoMember(3)]
        public int Total;
    }

    /// <summary>客户端 → 服务端：请求本战役的性格世界状态；不含任何逐英雄数据。</summary>
    [ProtoContract]
    public sealed class PersonalitySeedRequest : IMessage
    {
        [ProtoMember(1)]
        public int Protocol;
    }

    /// <summary>服务端 → 客户端：旧档模式或新档世界种子。Seed 为 16 位十六进制。</summary>
    [ProtoContract]
    public sealed class PersonalitySeedResponse : IMessage
    {
        [ProtoMember(1)]
        public int Mode;

        [ProtoMember(2)]
        public string Seed;

        [ProtoMember(3)]
        public int Version;
    }

    /// <summary>
    /// 服务端 → 全服客户端：一条已经发生的性格行为。
    /// 只传类型与对象 StringId；名字和史诗文案由客户端按本地语言解析，不能在专用服务器上拼死。
    /// </summary>
    [ProtoContract]
    public sealed class CharacterActionBroadcast : IMessage
    {
        [ProtoMember(1)]
        public string Kind;

        [ProtoMember(2)]
        public string ActorId;

        [ProtoMember(3)]
        public string TargetId;

        /// <summary>背刺时额外记录被加入的一方；其他行为通常为空。</summary>
        [ProtoMember(4)]
        public string ExtraId;

        /// <summary>回防故土等行为的聚落 StringId。</summary>
        [ProtoMember(5)]
        public string PlaceId;
    }
}
