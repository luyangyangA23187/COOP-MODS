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
}
