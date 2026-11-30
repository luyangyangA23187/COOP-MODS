using System;
using System.Collections.Generic;
using System.Reflection;
using Common.PacketHandlers;

namespace AffixLoot.Coop
{
    /// <summary>
    /// 诊断探针：用反射调用 Coop 已经加载的 0Harmony，在收包路径上挂三个观测点，
    /// 把结果写进我们自己的日志（专用服务器的 Coop 控制台日志不落盘，看不到）。
    ///
    ///  1) `MessagePacketHandler.HandlePacket` 前缀：解析信封里的 typeId，是我们的一行日志；
    ///  2) 同一方法的终结器：反序列化/发布抛异常时记一行（异常通常被吞掉）；
    ///  3) `SerializableTypeMapper.TryGetType` 后缀：返回 false（不认识的 id）记一行。
    ///
    /// 任何失败都只记日志，不影响游戏；探针本身只读，不改行为。
    /// </summary>
    internal static class CoopProbe
    {
        private static bool _installed;
        private static int _packetCount;
        private static int _ourRequestId = -1;
        private static int _ourResponseId = -1;
        private static Type _harmonyType;
        private static Type _harmonyMethodType;

        public static void Install()
        {
            if (_installed)
            {
                return;
            }
            _installed = true;

            try
            {
                _ourRequestId = StableId(typeof(AffixRequest).FullName);
                _ourResponseId = StableId(typeof(AffixResponse).FullName);
                AffixLoot.NetLog.Write("[probe] 消息 wire id: 请求=" + _ourRequestId + " 响应=" + _ourResponseId);

                _harmonyType = FindType("HarmonyLib.Harmony");
                _harmonyMethodType = FindType("HarmonyLib.HarmonyMethod");
                if (_harmonyType == null || _harmonyMethodType == null)
                {
                    AffixLoot.NetLog.Write("[probe] 没找到 HarmonyLib（0Harmony 未加载），跳过收包探针");
                    return;
                }

                object harmony = Activator.CreateInstance(_harmonyType, new object[] { "AffixLoot.Coop.probe" });

                PatchHandlePacket(harmony);
                PatchPublishEvent(harmony);
                PatchTypeMapper(harmony);
                PatchNetworkSend(harmony);
                PatchNetworkSendAll(harmony);
            }
            catch (Exception e)
            {
                AffixLoot.NetLog.Write("[probe] 安装探针失败: " + Flatten(e));
            }
        }

        private static void PatchHandlePacket(object harmony)
        {
            try
            {
                Type handler = FindType("Common.PacketHandlers.MessagePacketHandler");
                if (handler == null)
                {
                    AffixLoot.NetLog.Write("[probe] 找不到 MessagePacketHandler");
                    return;
                }

                MethodInfo target = FindMethod(handler, "HandlePacket");
                if (target == null)
                {
                    AffixLoot.NetLog.Write("[probe] 找不到 HandlePacket");
                    return;
                }

                MethodInfo prefix = typeof(CoopProbe).GetMethod("HandlePacketPrefix", BindingFlags.Static | BindingFlags.NonPublic);
                MethodInfo finalizer = typeof(CoopProbe).GetMethod("HandlePacketFinalizer", BindingFlags.Static | BindingFlags.NonPublic);

                bool ok = Patch(harmony, target, prefix, null, finalizer);
                AffixLoot.NetLog.Write("[probe] 收包探针 " + (ok ? "已挂上" : "挂载失败") + ": MessagePacketHandler.HandlePacket");
            }
            catch (Exception e)
            {
                AffixLoot.NetLog.Write("[probe] 挂 HandlePacket 失败: " + Flatten(e));
            }
        }

        /// <summary>
        /// 真正决定"消息有没有被处理"的是 `PublishEvent`：裸 `MessagePacket` 和聚合包里的每条消息
        /// 最后都走它。挂在这里才能看到我们的消息到底有没有到对端（聚合包不经过 `HandlePacket`）。
        /// </summary>
        private static void PatchPublishEvent(object harmony)
        {
            try
            {
                Type handler = FindType("Common.PacketHandlers.MessagePacketHandler");
                if (handler == null)
                {
                    AffixLoot.NetLog.Write("[probe] 找不到 MessagePacketHandler（PublishEvent）");
                    return;
                }

                MethodInfo target = FindMethod(handler, "PublishEvent");
                if (target == null)
                {
                    AffixLoot.NetLog.Write("[probe] 找不到 PublishEvent");
                    return;
                }

                MethodInfo prefix = typeof(CoopProbe).GetMethod("PublishEventPrefix", BindingFlags.Static | BindingFlags.NonPublic);
                bool ok = Patch(harmony, target, prefix, null, null);
                AffixLoot.NetLog.Write("[probe] 投递探针 " + (ok ? "已挂上" : "挂载失败") + ": MessagePacketHandler.PublishEvent");
            }
            catch (Exception e)
            {
                AffixLoot.NetLog.Write("[probe] 挂 PublishEvent 失败: " + Flatten(e));
            }
        }

        private static void PatchTypeMapper(object harmony)
        {
            try
            {
                Type mapper = FindType("Common.Serialization.SerializableTypeMapper");
                if (mapper == null)
                {
                    AffixLoot.NetLog.Write("[probe] 找不到 SerializableTypeMapper");
                    return;
                }

                MethodInfo target = FindMethod(mapper, "TryGetType");
                if (target == null)
                {
                    AffixLoot.NetLog.Write("[probe] 找不到 TryGetType");
                    return;
                }

                MethodInfo postfix = typeof(CoopProbe).GetMethod("TryGetTypePostfix", BindingFlags.Static | BindingFlags.NonPublic);
                bool ok = Patch(harmony, target, null, postfix, null);
                AffixLoot.NetLog.Write("[probe] 类型探针 " + (ok ? "已挂上" : "挂载失败") + ": SerializableTypeMapper.TryGetType");
            }
            catch (Exception e)
            {
                AffixLoot.NetLog.Write("[probe] 挂 TryGetType 失败: " + Flatten(e));
            }
        }

        private static bool Patch(object harmony, MethodInfo target, MethodInfo prefix, MethodInfo postfix, MethodInfo finalizer)
        {
            MethodInfo patch = null;
            MethodInfo[] methods = _harmonyType.GetMethods(BindingFlags.Instance | BindingFlags.Public);
            for (int i = 0; i < methods.Length; i++)
            {
                ParameterInfo[] ps = methods[i].GetParameters();
                if (methods[i].Name == "Patch" && ps.Length == 5 && ps[0].ParameterType == typeof(MethodBase))
                {
                    patch = methods[i];
                    break;
                }
            }

            if (patch == null)
            {
                AffixLoot.NetLog.Write("[probe] Harmony.Patch(5 参) 没找到");
                return false;
            }

            object[] args =
            {
                target,
                ToHarmonyMethod(prefix),
                ToHarmonyMethod(postfix),
                null,
                ToHarmonyMethod(finalizer)
            };

            patch.Invoke(harmony, args);
            return true;
        }

        private static object ToHarmonyMethod(MethodInfo method)
        {
            if (method == null)
            {
                return null;
            }

            return Activator.CreateInstance(_harmonyMethodType, new object[] { method });
        }

        private static void PatchNetworkSend(object harmony)
        {
            try
            {
                Type network = FindType("Coop.Core.Common.Network.CoopNetworkBase");
                if (network == null)
                {
                    AffixLoot.NetLog.Write("[probe] 找不到 CoopNetworkBase");
                    return;
                }

                MethodInfo target = null;
                MethodInfo[] methods = network.GetMethods(BindingFlags.Instance | BindingFlags.Public);
                for (int i = 0; i < methods.Length; i++)
                {
                    ParameterInfo[] ps = methods[i].GetParameters();
                    if (methods[i].Name == "Send" && ps.Length == 2 && ps[1].ParameterType == typeof(IPacket))
                    {
                        target = methods[i];
                        break;
                    }
                }

                if (target == null)
                {
                    AffixLoot.NetLog.Write("[probe] 找不到 CoopNetworkBase.Send(NetPeer, IPacket)");
                    return;
                }

                MethodInfo prefix = typeof(CoopProbe).GetMethod("SendPrefix", BindingFlags.Static | BindingFlags.NonPublic);
                bool ok = Patch(harmony, target, prefix, null, null);
                AffixLoot.NetLog.Write("[probe] 发送探针 " + (ok ? "已挂上" : "挂载失败") + ": CoopNetworkBase.Send");
            }
            catch (Exception e)
            {
                AffixLoot.NetLog.Write("[probe] 挂 Send 失败: " + Flatten(e));
            }
        }

        private static void PatchNetworkSendAll(object harmony)
        {
            try
            {
                Type network = FindType("Coop.Core.Common.Network.CoopNetworkBase");
                if (network == null)
                {
                    return;
                }

                MethodInfo target = null;
                MethodInfo[] methods = network.GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                for (int i = 0; i < methods.Length; i++)
                {
                    ParameterInfo[] ps = methods[i].GetParameters();
                    if (methods[i].Name == "SendAll" && ps.Length == 2 && ps[1].ParameterType == typeof(IPacket))
                    {
                        target = methods[i];
                        break;
                    }
                }

                if (target == null)
                {
                    AffixLoot.NetLog.Write("[probe] 找不到 SendAll(NetManager, IPacket)");
                    return;
                }

                MethodInfo prefix = typeof(CoopProbe).GetMethod("SendAllPrefix", BindingFlags.Static | BindingFlags.NonPublic);
                bool ok = Patch(harmony, target, prefix, null, null);
                AffixLoot.NetLog.Write("[probe] 广播探针 " + (ok ? "已挂上" : "挂载失败") + ": CoopNetworkBase.SendAll");
            }
            catch (Exception e)
            {
                AffixLoot.NetLog.Write("[probe] 挂 SendAll 失败: " + Flatten(e));
            }
        }

        /// <summary>广播侧：SendAll 有没有被调用、它看到几个已连接对端。</summary>
        private static void SendAllPrefix(object netManager, IPacket packet)
        {
            try
            {
                byte[] data = PayloadBytes(packet);

                int typeId = ReadTypeId(data);
                if (typeId != _ourRequestId && typeId != _ourResponseId)
                {
                    return;
                }

                int peers = -1;
                try
                {
                    PropertyInfo list = netManager == null ? null : netManager.GetType().GetProperty("ConnectedPeerList");
                    object value = list == null ? null : list.GetValue(netManager, null);
                    System.Collections.ICollection collection = value as System.Collections.ICollection;
                    if (collection != null)
                    {
                        peers = collection.Count;
                    }
                }
                catch
                {
                    // ignore
                }

                AffixLoot.NetLog.Write("[probe] SendAll 收到我们的包 typeId=" + typeId + "，已连接对端=" + peers);
            }
            catch (Exception e)
            {
                AffixLoot.NetLog.Write("[probe] SendAll 前缀异常: " + Flatten(e));
            }
        }

        /// <summary>发送侧：包真的进到网络层、且知道发给谁。</summary>
        private static void SendPrefix(object netPeer, IPacket packet)
        {
            try
            {
                byte[] data = PayloadBytes(packet);

                int typeId = ReadTypeId(data);
                if (typeId != _ourRequestId && typeId != _ourResponseId)
                {
                    return;
                }

                string peer = "?";
                try
                {
                    PropertyInfo idProperty = netPeer == null ? null : netPeer.GetType().GetProperty("Id");
                    object id = idProperty == null ? null : idProperty.GetValue(netPeer, null);
                    PropertyInfo address = netPeer == null ? null : netPeer.GetType().GetProperty("Address");
                    object addr = address == null ? null : address.GetValue(netPeer, null);
                    peer = "id=" + id + " addr=" + addr;
                }
                catch
                {
                    // ignore
                }

                AffixLoot.NetLog.Write("[probe] 交给网络层发送 typeId=" + typeId + " 到 " + peer
                    + "（" + (data == null ? 0 : data.Length) + "B）");
            }
            catch (Exception e)
            {
                AffixLoot.NetLog.Write("[probe] 发送前缀异常: " + Flatten(e));
            }
        }

        /// <summary>投递侧：消息被发布到 MessageBroker 时打一行（只看我们自己的类型，避免刷屏）。</summary>
        private static void PublishEventPrefix(object message)
        {
            try
            {
                if (message == null)
                {
                    return;
                }

                string name = message.GetType().FullName ?? string.Empty;
                if (name.IndexOf("AffixLoot.Coop", StringComparison.Ordinal) < 0)
                {
                    return;
                }

                AffixLoot.NetLog.Write("[probe] 已投递给处理器: " + name);
            }
            catch (Exception e)
            {
                AffixLoot.NetLog.Write("[probe] 投递前缀异常: " + Flatten(e));
            }
        }

        // ── 补丁体（只读观测）──────────────────────────────────────────────
        private static void HandlePacketPrefix(IPacket packet)
        {
            try
            {
                _packetCount++;

                byte[] data = PayloadBytes(packet);

                if (_packetCount % 200 == 0)
                {
                    AffixLoot.NetLog.Write("[probe] 收包计数=" + _packetCount + "（探针在正常工作）");
                }

                int typeId = ReadTypeId(data);
                if (typeId == _ourRequestId)
                {
                    AffixLoot.NetLog.Write("[probe] 收到我们的附魔请求包 (typeId=" + typeId + ", data=" + (data == null ? 0 : data.Length) + "B)");
                }
                else if (typeId == _ourResponseId)
                {
                    AffixLoot.NetLog.Write("[probe] 收到附魔回执包 (typeId=" + typeId + ")");
                }
            }
            catch (Exception e)
            {
                AffixLoot.NetLog.Write("[probe] 前缀异常: " + Flatten(e));
            }
        }

        private static Exception HandlePacketFinalizer(Exception __exception)
        {
            if (__exception != null)
            {
                AffixLoot.NetLog.Write("[probe] HandlePacket 抛异常（包会被丢）: " + Flatten(__exception));
            }
            return __exception;
        }

        private static void TryGetTypePostfix(int id, bool __result)
        {
            if (!__result)
            {
                AffixLoot.NetLog.Write("[probe] 不认识的序列化类型 id=" + id + "（这个包会被丢掉）");
            }
        }

        /// <summary>
        /// 取 `MessagePacket.Data`。注意它是**公开只读字段**（不是属性）——之前用
        /// `GetProperty("Data")` 取，永远拿到 null，于是所有探针都读不到 typeId、
        /// 一律静默返回，看起来就像"包里从来没出现我们的消息"。
        /// </summary>
        private static byte[] PayloadBytes(IPacket packet)
        {
            if (packet == null)
            {
                return null;
            }

            try
            {
                Type type = packet.GetType();

                FieldInfo field = type.GetField("Data", BindingFlags.Instance | BindingFlags.Public);
                if (field != null)
                {
                    return field.GetValue(packet) as byte[];
                }

                PropertyInfo property = type.GetProperty("Data", BindingFlags.Instance | BindingFlags.Public);
                return property == null ? null : property.GetValue(packet, null) as byte[];
            }
            catch
            {
                return null;
            }
        }

        private static int ReadTypeId(byte[] data)
        {
            if (data == null || data.Length < 2)
            {
                return -1;
            }

            int index = 0;
            int tag = ReadVarint(data, ref index);
            if (tag != 8)
            {
                return -1;
            }

            return ReadVarint(data, ref index);
        }

        private static int ReadVarint(byte[] data, ref int index)
        {
            int value = 0;
            int shift = 0;
            while (index < data.Length && shift <= 28)
            {
                byte b = data[index++];
                value |= (b & 0x7F) << shift;
                if ((b & 0x80) == 0)
                {
                    return value;
                }
                shift += 7;
            }

            return -1;
        }

        private static MethodInfo FindMethod(Type type, string name)
        {
            MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            for (int i = 0; i < methods.Length; i++)
            {
                if (methods[i].Name == name)
                {
                    return methods[i];
                }
            }
            return null;
        }

        private static Type FindType(string fullName)
        {
            Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < all.Length; i++)
            {
                Type type = all[i] == null ? null : all[i].GetType(fullName, false);
                if (type != null)
                {
                    return type;
                }
            }
            return null;
        }

        private static string Flatten(Exception e)
        {
            string s = e.GetType().Name + ": " + e.Message;
            for (Exception inner = e.InnerException; inner != null; inner = inner.InnerException)
            {
                s += " | inner " + inner.GetType().Name + ": " + inner.Message;
            }
            return s;
        }

        private static int StableId(string fullName)
        {
            const uint prime = 16777619;
            uint hash = 2166136261;

            foreach (char c in fullName)
            {
                hash = (hash ^ (byte)c) * prime;
                hash = (hash ^ (byte)(c >> 8)) * prime;
            }

            return (int)(hash & 0x7FFFFFFF);
        }
    }
}
