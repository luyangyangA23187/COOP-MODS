using Common.Messaging;
using ProtoBuf;

namespace LivingCharacters.Ipc
{
    /// <summary>类型全名参与 Coop SerializableTypeMapper 的 wire id 哈希；双端名称和命名空间必须一致。</summary>
    [ProtoContract]
    public sealed class HeroEventsRequest : IMessage
    {
        [ProtoMember(1)]
        public string HeroId;
    }

    [ProtoContract]
    public sealed class HeroEventsResponse : IMessage
    {
        [ProtoMember(1)]
        public string HeroId;

        [ProtoMember(2)]
        public string[] Lines;

        [ProtoMember(3)]
        public int Total;
    }

    [ProtoContract]
    public sealed class PersonalitySeedRequest : IMessage
    {
        [ProtoMember(1)]
        public int Protocol;
    }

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

    /// <summary>行为消息只传 StringId；专用服务器不能拼死名字与本地语言文案。</summary>
    [ProtoContract]
    public sealed class CharacterActionBroadcast : IMessage
    {
        [ProtoMember(1)]
        public string Kind;

        [ProtoMember(2)]
        public string ActorId;

        [ProtoMember(3)]
        public string TargetId;

        [ProtoMember(4)]
        public string ExtraId;

        [ProtoMember(5)]
        public string PlaceId;
    }
}
