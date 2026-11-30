using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Common;
using Common.Messaging;
using Common.Network;
using CoopBridge;
using LiteNetLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace AffixLoot.Coop
{
    internal static class AffixOp
    {
        public const int Disenchant = 1;
        public const int Upgrade = 2;
        public const int Enchant = 3;
        /// <summary>一键分解：服务器自己扫背包，消息里不带物品清单。</summary>
        public const int DisenchantAll = 4;
    }

    /// <summary>客户端 → 服务端：请服务端替我做一次附魔台操作。</summary>
    [ProtoBuf.ProtoContract]
    public sealed class AffixRequest : IMessage
    {
        [ProtoBuf.ProtoMember(1)] public int Op;
        [ProtoBuf.ProtoMember(2)] public string HeroId;
        /// <summary>分解：编码成 "物品id|modifierId;物品id|modifierId;…"（刻意不用数组，见 README 的网络说明）。</summary>
        [ProtoBuf.ProtoMember(3)] public string Items;
        [ProtoBuf.ProtoMember(5)] public string TargetItemId;
        [ProtoBuf.ProtoMember(6)] public string TargetModifierId;
        [ProtoBuf.ProtoMember(7)] public string NewModifierId;
        [ProtoBuf.ProtoMember(8)] public int Level;
    }

    /// <summary>服务端 → 客户端：操作结果（只发给发起人）。</summary>
    [ProtoBuf.ProtoContract]
    public sealed class AffixResponse : IMessage
    {
        [ProtoBuf.ProtoMember(1)] public bool Ok;
        [ProtoBuf.ProtoMember(2)] public string Text;
    }

    /// <summary>
    /// 主 DLL（零 Coop 依赖）通过反射调用这里的入口。
    ///
    /// 网络层统一走 `libs\CoopBridge` 的 `Msg`：订阅/广播/单播只有那一份实现，
    /// 弱引用保活、protobuf 类型登记、重连后重建容器都在那里处理。
    /// 本文件只保留「谁会收到什么」的业务判断 —— 尤其是**发起人身份校验**：
    /// 客户端发来的 `HeroId` 只是一个字符串，不能拿它当身份（谁都能填别人的）。
    /// </summary>
    public static class CoopBridge
    {
        private static readonly object Sync = new object();

        /// <summary>
        /// 订阅处理器**必须是实例方法**。Coop 的 `MessageBroker` 用
        /// `new WeakReference(delegate.Target)` 存订阅者（`Common/Messaging/WeakDelegate.cs`），
        /// 静态方法组的 `Delegate.Target` 是 null → `IsAlive == false` → `Publish` 第一行
        /// 就把它当"死订阅"删掉。`Msg` 内部已经用 KeepAlive 钉死委托，这里再用静态字段
        /// 拿住处理器实例，双保险。
        /// </summary>
        private static readonly Handlers Subscriber = new Handlers();

        private static bool _subscribed;
        private static bool _resolveWarned;
        private static string _lastNetworkIdentity;

        public static void Initialize()
        {
            lock (Sync)
            {
                if (_subscribed)
                {
                    return;
                }
                _subscribed = true;
            }

            try
            {
                // 先保证两端的序列化映射表里一定有我们的类型（见 TypeRegistration.cs 的说明）
                TypeRegistration.Register();
                CoopProbe.Install();

                bool okRequest = Msg.Subscribe(typeof(AffixRequest), Subscriber.OnRequest, "AffixLoot.Request");
                bool okResponse = Msg.Subscribe(typeof(AffixResponse), Subscriber.OnResponse, "AffixLoot.Response");

                AffixLoot.NetLog.Write("[net] 附魔台请求通道" + (okRequest && okResponse ? "已就绪" : "订阅不完整")
                    + "（客户端发请求 / 服务端执行）；request=" + okRequest + " response=" + okResponse
                    + " broker=" + Msg.Available);
            }
            catch (Exception e)
            {
                AffixLoot.NetLog.Write("[net] 订阅附魔消息失败: " + e.Message);
            }
        }

        // ── 客户端 → 服务端 ───────────────────────────────────────────────
        public static bool Send(int op, string heroId, string items, string targetItemId,
            string targetModifierId, string newModifierId, int level)
        {
            try
            {
                INetwork network = Resolve();
                if (network == null)
                {
                    AffixLoot.NetLog.Write("[net] 找不到 Coop 的 INetwork，附魔请求发不出去");
                    return false;
                }

                AffixRequest request = new AffixRequest();
                request.Op = op;
                request.HeroId = heroId;
                request.Items = items;
                request.TargetItemId = targetItemId;
                request.TargetModifierId = targetModifierId;
                request.NewModifierId = newModifierId;
                request.Level = level;

                // 先数对端：Coop 的 SendAll 在"0 个已连接对端"时是**静默丢弃**的（不抛异常、不返回失败），
                // 所以不能把"没抛异常"当成"发出去了"。
                int peers = PeerCount(network);
                AffixLoot.NetLog.Write("[net] 发送 op=" + op + " 对端=" + peers
                    + " 网络对象=" + Describe(network));

                if (peers == 0)
                {
                    AffixLoot.NetLog.Write("[net] 没法发送：网络层没有已连接对端（还没连上/正在重连）");
                    return false;
                }

                // 客户端上 SendAll 只有一个对端（服务端），Coop 自己的请求也是这么发的
                return Msg.Send(request);
            }
            catch (Exception e)
            {
                AffixLoot.NetLog.Write("[net] 发送附魔请求失败: " + e.Message);
                return false;
            }
        }

        // ── 服务端处理 ─────────────────────────────────────────────────────
        private sealed class Handlers
        {
            public void OnResponse(object source, object message)
            {
                try
                {
                    AffixResponse response = message as AffixResponse;
                    if (response == null || string.IsNullOrEmpty(response.Text))
                    {
                        return;
                    }

                    AffixLoot.NetLog.Write("[enchant] 服务端回执: " + (response.Ok ? "成功 " : "失败 ") + response.Text);

                    // 这条回调跑在网络 Poller 线程上，弹提示必须回到游戏线程
                    string text = response.Text;
                    bool ok = response.Ok;
                    GameThread.RunSafe(() => AffixLoot.AffixLootApi.ToClient(text, ok), false, "AffixLoot.EnchantReply");
                }
                catch (Exception e)
                {
                    AffixLoot.NetLog.Write("[net] 处理附魔回执失败: " + e.Message);
                }
            }

            public void OnRequest(object source, object message)
            {
                AffixRequest request = message as AffixRequest;
                if (request == null)
                {
                    return;
                }

                AffixLoot.NetLog.Write("[net] 收到附魔请求: op=" + request.Op + " 声明队伍=" + request.HeroId
                    + " 来源=" + SafePeerId(source as NetPeer) + " 服务端=" + Env.IsServer);

                // 网络线程收包 → 物品栏必须在游戏线程上改
                try
                {
                    object who = source;
                    GameThread.RunSafe(() => HandleOnGameThread(request, who), false, "AffixLoot.EnchantRequest");
                }
                catch (Exception e)
                {
                    AffixLoot.NetLog.Write("[net] 附魔请求排队失败: " + e.Message);
                }
            }
        }

        private static void HandleOnGameThread(AffixRequest request, object who)
        {
            NetPeer peer = who as NetPeer;
            string text;
            bool ok = false;

            try
            {
                if (!Env.IsServer)
                {
                    AffixLoot.NetLog.Write("[net] 非服务端收到附魔请求，忽略");
                    return;
                }

                // ── 身份：对端 → Coop 玩家 → HeroId，声明值只能用来比对，不能当凭据 ──
                if (peer == null)
                {
                    AffixLoot.NetLog.Write("[net] 附魔请求没有来源对端，忽略（不回执、不广播）");
                    return;
                }

                string playerHeroId = ResolvePlayerHeroId(peer);
                if (string.IsNullOrEmpty(playerHeroId))
                {
                    Reject(peer, request, "服务端没法确认你的玩家身份（Coop 玩家表里没有这个连接）。");
                    return;
                }

                if (!string.IsNullOrEmpty(request.HeroId)
                    && !string.Equals(request.HeroId, playerHeroId, StringComparison.Ordinal))
                {
                    Reject(peer, request, "只能操作自己的队伍（请求里的玩家与你登录的玩家不一致）。");
                    return;
                }

                Hero hero = FindHero(playerHeroId);
                MobileParty party = hero == null ? null : hero.PartyBelongedTo;

                if (party == null)
                {
                    text = "找不到你的队伍。";
                }
                else if (!AffixLoot.AffixLootApi.IsPlayerParty(party.Party))
                {
                    text = "只能给自己的队伍操作。";
                }
                else if (!OwnsRequestedItems(party, hero, request, out text))
                {
                    // text 里是具体哪一件不在你名下，直接回给客户端
                }
                else
                {
                    ItemRoster roster = party.ItemRoster;
                    switch (request.Op)
                    {
                        case AffixOp.Disenchant:
                        {
                            List<EquipmentElement> elements = BuildElements(request.Items);
                            string done;
                            string error;
                            ok = AffixLoot.AffixLootApi.TryDisenchant(roster, elements,
                                AffixLoot.AffixLootApi.EnchantDisenchantYield, out done, out error);
                            text = ok ? done : error;
                            break;
                        }
                        case AffixOp.DisenchantAll:
                        {
                            // 服务端自己扫背包：调用方几百件也不用把清单发过来
                            string done;
                            string error;
                            ok = AffixLoot.AffixLootApi.TryDisenchantAll(roster,
                                AffixLoot.AffixLootApi.EnchantDisenchantYield, out done, out error);
                            text = ok ? done : error;
                            break;
                        }
                        case AffixOp.Upgrade:
                        {
                            string done;
                            string error;
                            ok = AffixLoot.AffixLootApi.TryUpgrade(roster, request.Level,
                                AffixLoot.AffixLootApi.EnchantUpgradeRatio, out done, out error);
                            text = ok ? done : error;
                            break;
                        }
                        case AffixOp.Enchant:
                        {
                            string done;
                            string error;
                            ok = AffixLoot.AffixLootApi.Enchant(roster, request.TargetItemId, request.TargetModifierId,
                                request.NewModifierId, request.Level, AffixLoot.AffixLootApi.EnchantCostGems,
                                out done, out error);
                            text = ok ? done : error;
                            break;
                        }
                        default:
                            text = "未知操作。";
                            break;
                    }

                    AffixLoot.NetLog.Write("[enchant] 服务端执行: op=" + request.Op + " 队伍=" + SafeName(party)
                        + " 玩家=" + playerHeroId + " ok=" + ok + " " + text);
                }
            }
            catch (Exception e)
            {
                ok = false;
                text = "服务端执行失败：" + e.Message;
                AffixLoot.NetLog.Write("[net] 附魔请求处理异常: " + e);
            }

            Reply(peer, ok, text);
        }

        /// <summary>拒绝一个请求：记日志 + 只回给发起人。</summary>
        private static void Reject(NetPeer peer, AffixRequest request, string reason)
        {
            AffixLoot.NetLog.Write("[net] 拒绝附魔请求: op=" + request.Op + " 对端=" + SafePeerId(peer)
                + " 声明队伍=" + request.HeroId + " 原因=" + reason);
            Reply(peer, false, reason);
        }

        /// <summary>物品归属校验：请求里点名的装备必须在这个玩家的背包或装备槽里。</summary>
        private static bool OwnsRequestedItems(MobileParty party, Hero hero, AffixRequest request, out string error)
        {
            error = null;

            try
            {
                if (request.Op == AffixOp.Disenchant)
                {
                    List<EquipmentElement> elements = BuildElements(request.Items);
                    if (elements.Count == 0)
                    {
                        error = "没有可分解的装备。";
                        return false;
                    }

                    for (int i = 0; i < elements.Count; i++)
                    {
                        if (!Owns(party, hero, elements[i]))
                        {
                            error = "背包里没有「" + SafeElementName(elements[i]) + "」（不在你名下）。";
                            return false;
                        }
                    }
                }
                else if (request.Op == AffixOp.Enchant)
                {
                    EquipmentElement target = BuildElement(request.TargetItemId, request.TargetModifierId);
                    if (target.Item == null)
                    {
                        error = "找不到要附魔的装备。";
                        return false;
                    }

                    if (!Owns(party, hero, target))
                    {
                        error = "背包里没有「" + SafeElementName(target) + "」（不在你名下）。";
                        return false;
                    }
                }

                return true;
            }
            catch (Exception e)
            {
                error = "校验物品归属失败：" + e.Message;
                return false;
            }
        }

        private static bool Owns(MobileParty party, Hero hero, EquipmentElement target)
        {
            if (target.Item == null)
            {
                return false;
            }

            try
            {
                if (party != null && party.ItemRoster != null && party.ItemRoster.FindIndexOfElement(target) >= 0)
                {
                    return true;
                }
            }
            catch
            {
                // 落到装备槽检查
            }

            if (hero == null)
            {
                return false;
            }

            return InEquipment(hero.BattleEquipment, target) || InEquipment(hero.CivilianEquipment, target);
        }

        private static bool InEquipment(Equipment equipment, EquipmentElement target)
        {
            if (equipment == null)
            {
                return false;
            }

            try
            {
                for (int i = 0; i < 12; i++)
                {
                    EquipmentElement slot = equipment.GetEquipmentFromSlot((EquipmentIndex)i);
                    if (slot.Item == null || slot.Item != target.Item)
                    {
                        continue;
                    }

                    string a = slot.ItemModifier == null ? null : slot.ItemModifier.StringId;
                    string b = target.ItemModifier == null ? null : target.ItemModifier.StringId;
                    if (string.Equals(a, b, StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }
            catch
            {
                // ignore
            }

            return false;
        }

        /// <summary>
        /// 对端 → 玩家 HeroId。Coop 的 `IPlayerManager.TryGetPlayer(NetPeer, out Player)` 是唯一的
        /// 身份来源；接口可能被显式实现，所以按"参数个数 + 第一个参数能吃 NetPeer + 第二个是 out"匹配，
        /// 再用 `CoopReflect.Property` 读 `HeroId`（同样兼容显式实现）。
        /// </summary>
        private static string ResolvePlayerHeroId(NetPeer peer)
        {
            if (peer == null)
            {
                return null;
            }

            try
            {
                object manager = CoopNet.Resolve("GameInterface.Services.Players.IPlayerManager");
                if (manager == null)
                {
                    Log.Once(ref _resolveWarned, "warn", "[net] 取不到 Coop 的 IPlayerManager，没法校验请求者身份");
                    return null;
                }

                MethodInfo tryGetPlayer = null;
                MethodInfo[] methods = manager.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo m = methods[i];
                    if (m.Name != "TryGetPlayer" && !m.Name.EndsWith(".TryGetPlayer", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    ParameterInfo[] ps = m.GetParameters();
                    if (ps.Length != 2 || !ps[1].ParameterType.IsByRef)
                    {
                        continue;
                    }

                    if (!ps[0].ParameterType.IsInstanceOfType(peer))
                    {
                        continue;
                    }

                    tryGetPlayer = m;
                    break;
                }

                if (tryGetPlayer == null)
                {
                    Log.Once(ref _resolveWarned, "warn", "[net] IPlayerManager 上没有 TryGetPlayer(NetPeer, out Player)");
                    return null;
                }

                object[] args = new object[] { peer, null };
                object result = CoopReflect.InvokeMethod(tryGetPlayer, manager, args);
                if (!(result is bool) || !(bool)result || args[1] == null)
                {
                    return null;
                }

                return CoopReflect.Property(args[1], "HeroId") as string;
            }
            catch (Exception e)
            {
                AffixLoot.NetLog.Write("[net] 解析请求者身份失败: " + e.Message);
                return null;
            }
        }

        private static void Reply(NetPeer peer, bool ok, string text)
        {
            if (peer == null)
            {
                AffixLoot.NetLog.Write("[net] 回执没有发起人对端，丢弃 ok=" + ok + " " + text);
                return;
            }

            try
            {
                AffixResponse response = new AffixResponse();
                response.Ok = ok;
                response.Text = text;

                AffixLoot.NetLog.Write("[net] 回执发给 id=" + SafePeerId(peer) + " ok=" + ok);
                if (!Msg.Send(peer, response))
                {
                    AffixLoot.NetLog.Write("[net] 回执发送失败: " + (Msg.LastError ?? "未知"));
                }
            }
            catch (Exception e)
            {
                AffixLoot.NetLog.Write("[net] 回执发送失败: " + e.Message);
            }
        }

        private static string SafePeerId(NetPeer peer)
        {
            if (peer == null)
            {
                return "?";
            }

            try
            {
                return peer.Id.ToString();
            }
            catch
            {
                return "?";
            }
        }

        private static EquipmentElement BuildElement(string itemId, string modifierId)
        {
            try
            {
                MBObjectManager manager = MBObjectManager.Instance;
                if (manager == null || string.IsNullOrEmpty(itemId))
                {
                    return EquipmentElement.Invalid;
                }

                ItemObject item = manager.GetObject<ItemObject>(itemId);
                if (item == null)
                {
                    return EquipmentElement.Invalid;
                }

                ItemModifier modifier = string.IsNullOrEmpty(modifierId)
                    ? null
                    : manager.GetObject<ItemModifier>(modifierId);
                return new EquipmentElement(item, modifier);
            }
            catch
            {
                return EquipmentElement.Invalid;
            }
        }

        private static List<EquipmentElement> BuildElements(string items)
        {
            List<EquipmentElement> elements = new List<EquipmentElement>();
            if (string.IsNullOrEmpty(items))
            {
                return elements;
            }

            string[] entries = items.Split(';');
            for (int i = 0; i < entries.Length; i++)
            {
                string entry = entries[i];
                if (string.IsNullOrEmpty(entry))
                {
                    continue;
                }

                string itemId = entry;
                string modifierId = null;
                int bar = entry.IndexOf('|');
                if (bar >= 0)
                {
                    itemId = entry.Substring(0, bar);
                    modifierId = entry.Substring(bar + 1);
                }

                EquipmentElement element = BuildElement(itemId, modifierId);
                if (element.Item != null)
                {
                    elements.Add(element);
                }
            }

            return elements;
        }

        private static Hero FindHero(string heroId)
        {
            if (string.IsNullOrEmpty(heroId))
            {
                return null;
            }

            try
            {
                MBObjectManager manager = MBObjectManager.Instance;
                Hero hero = manager == null ? null : manager.GetObject<Hero>(heroId);
                if (hero != null)
                {
                    return hero;
                }
            }
            catch
            {
                // 落到下面的遍历
            }

            try
            {
                foreach (Hero hero in Hero.AllAliveHeroes)
                {
                    if (hero != null && string.Equals(hero.StringId, heroId, StringComparison.Ordinal))
                    {
                        return hero;
                    }
                }
            }
            catch
            {
                // ignore
            }

            return null;
        }

        private static string SafeName(MobileParty party)
        {
            try
            {
                return party == null ? "?" : party.Name.ToString();
            }
            catch
            {
                return "?";
            }
        }

        private static string SafeElementName(EquipmentElement element)
        {
            try
            {
                return element.GetModifiedItemName().ToString();
            }
            catch
            {
                try
                {
                    return element.Item == null ? "?" : element.Item.StringId;
                }
                catch
                {
                    return "?";
                }
            }
        }

        // ── 反射拿 Coop 的 INetwork（只用来数对端）───────────────────────────
        /// <summary>
        /// 每次都重新解一次：Coop 的容器是**每个会话重建**的
        /// （`CoopartiveMultiplayerExperience` 里 `builder.Build()` + `SetContainer`，退出时
        /// `Container.Clear()`），重连之后旧的 `CoopClient` 是个已经 Stop 掉的死对象，
        /// 缓存住它就等于永远往垃圾桶里发消息。`ContainerProvider` 自己按 scope 缓存，
        /// 这里重解只是字典查表，很便宜。
        /// </summary>
        private static INetwork Resolve()
        {
            try
            {
                Type provider = FindType("GameInterface.ContainerProvider");
                if (provider == null)
                {
                    return null;
                }

                MethodInfo tryResolve = null;
                MethodInfo[] methods = provider.GetMethods(BindingFlags.Public | BindingFlags.Static);
                for (int i = 0; i < methods.Length; i++)
                {
                    if (methods[i].Name == "TryResolve" && methods[i].IsGenericMethodDefinition)
                    {
                        tryResolve = methods[i];
                        break;
                    }
                }

                if (tryResolve == null)
                {
                    return null;
                }

                object[] args = new object[] { null };
                object result = tryResolve.MakeGenericMethod(typeof(INetwork)).Invoke(null, args);
                INetwork network = result is bool && (bool)result ? args[0] as INetwork : null;

                if (network == null)
                {
                    Log.Once(ref _resolveWarned, "warn", "[net] Coop 容器里还没有 INetwork（还没连上服务器？）");
                    return null;
                }

                string identity = Describe(network);
                if (_lastNetworkIdentity != null && _lastNetworkIdentity != identity)
                {
                    AffixLoot.NetLog.Write("[net] 网络对象换了（重连过）：" + _lastNetworkIdentity + " → " + identity);
                }
                _lastNetworkIdentity = identity;
                return network;
            }
            catch (Exception e)
            {
                Log.Once(ref _resolveWarned, "warn", "[net] 反射取 INetwork 失败: " + e.Message);
            }

            return null;
        }

        private static string Describe(INetwork network)
        {
            try
            {
                return network.GetType().FullName + "#" + network.GetHashCode();
            }
            catch
            {
                return "?";
            }
        }

        /// <summary>数一下 `NetManager` 里已连接的对端。返回 -1 表示读不到（按"不知道"处理，照发）。</summary>
        private static int PeerCount(INetwork network)
        {
            try
            {
                object manager = GetMember(network, "netManager");
                if (manager == null)
                {
                    return -1;
                }

                ICollection peers = GetMember(manager, "ConnectedPeerList") as ICollection;
                return peers == null ? -1 : peers.Count;
            }
            catch
            {
                return -1;
            }
        }

        private static object GetMember(object target, string name)
        {
            try
            {
                Type type = target.GetType();
                for (Type current = type; current != null; current = current.BaseType)
                {
                    FieldInfo field = current.GetField(name,
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (field != null)
                    {
                        return field.GetValue(target);
                    }
                }

                PropertyInfo property = type.GetProperty(name,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                return property == null ? null : property.GetValue(target, null);
            }
            catch
            {
                return null;
            }
        }

        private static Type FindType(string fullName)
        {
            try
            {
                Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < all.Length; i++)
                {
                    Assembly a = all[i];
                    if (a == null)
                    {
                        continue;
                    }

                    Type type = a.GetType(fullName, false);
                    if (type != null)
                    {
                        return type;
                    }
                }
            }
            catch
            {
                // ignore
            }

            return null;
        }
    }
}
