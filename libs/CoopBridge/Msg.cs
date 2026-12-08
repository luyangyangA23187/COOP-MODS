using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace CoopBridge
{
    /// <summary>Coop MessageBroker 弱引用订阅者，必须用 KeepAlive 强引用钉住委托；Reset() 统一退订。</summary>
    internal static class Msg
    {
        private static readonly object Gate = new object();
        private static readonly List<object> KeepAlive = new List<object>();
        private static readonly List<object[]> Live = new List<object[]>();
        private static bool _reportedSubscribe;
        private static bool _reportedSend;

        public static string LastError { get; private set; }

        public static bool Available
        {
            get { return BrokerType() != null; }
        }

        /// <summary>handler 的 source 在服务端是 NetPeer。</summary>
        public static bool Subscribe(Type messageType, Action<object, object> handler, string tag)
        {
            if (messageType == null || handler == null)
            {
                return false;
            }

            lock (Gate)
            {
                for (int i = 0; i < Live.Count; i++)
                {
                    if ((Type)Live[i][1] == messageType)
                    {
                        return false;
                    }
                }
            }

            try
            {
                Type interfaceType = CoopReflect.FindType("Common.Messaging.IMessage", "Common");
                if (interfaceType == null || !interfaceType.IsAssignableFrom(messageType))
                {
                    Fail(ref _reportedSubscribe, "订阅 " + messageType.Name + " 失败：它不是 Coop 的 IMessage", null);
                    return false;
                }

                EnsureSerializable(messageType);

                object broker = BrokerInstance();
                if (broker == null)
                {
                    Fail(ref _reportedSubscribe, "订阅 " + messageType.Name + " 失败：MessageBroker.Instance 取不到", null);
                    return false;
                }

                object subscription = BuildSubscription(messageType, handler, tag);
                if (subscription == null)
                {
                    return false;
                }

                MethodInfo subscribe = broker.GetType()
                    .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                    .FirstOrDefault(m => m.Name == "Subscribe" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1);
                if (subscribe == null)
                {
                    Fail(ref _reportedSubscribe, "MessageBroker.Subscribe<T> 未找到", null);
                    return false;
                }

                subscribe.MakeGenericMethod(messageType).Invoke(broker, new[] { subscription });

                lock (Gate)
                {
                    KeepAlive.Add(subscription);
                    Live.Add(new[] { broker, (object)messageType, subscription });
                }

                Log.Debug("订阅 " + messageType.Name + " 成功（" + tag + "）");
                return true;
            }
            catch (Exception e)
            {
                Fail(ref _reportedSubscribe, "订阅 " + messageType.Name + " 失败（" + tag + "）", e);
                return false;
            }
        }

        /// <summary>0 个对端时 Coop 静默丢弃，返回值只代表调用到位。</summary>
        public static bool Send(object message)
        {
            if (message == null)
            {
                return false;
            }

            try
            {
                EnsureSerializable(message.GetType());
                if (CoopNet.TrySendAll(message))
                {
                    return true;
                }

                Fail(ref _reportedSend, "发送 " + message.GetType().Name + " 失败：" + (CoopNet.LastError ?? "未知"), null);
                return false;
            }
            catch (Exception e)
            {
                Fail(ref _reportedSend, "发送 " + message.GetType().Name + " 失败", e);
                return false;
            }
        }

        public static bool Send(object peer, object message)
        {
            if (peer == null || message == null)
            {
                return false;
            }

            try
            {
                EnsureSerializable(message.GetType());
                object network = CoopNet.Resolve("Common.Network.INetwork");
                if (network == null)
                {
                    Fail(ref _reportedSend, "单播失败：取不到 INetwork（" + (CoopNet.LastError ?? "?") + "）", null);
                    return false;
                }

                MethodInfo[] methods = network.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance);
                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo m = methods[i];
                    if (m.Name != "Send")
                    {
                        continue;
                    }

                    ParameterInfo[] ps = m.GetParameters();
                    if (ps.Length == 2
                        && ps[0].ParameterType.IsInstanceOfType(peer)
                        && ps[1].ParameterType.IsInstanceOfType(message))
                    {
                        m.Invoke(network, new[] { peer, message });
                        return true;
                    }
                }

                Fail(ref _reportedSend, "INetwork.Send(peer, message) 未找到适配重载", null);
                return false;
            }
            catch (Exception e)
            {
                Fail(ref _reportedSend, "单播 " + message.GetType().Name + " 失败", e);
                return false;
            }
        }

        /// <summary>会话结束/重连：退订全部并清空强引用。</summary>
        public static void Reset()
        {
            List<object[]> snapshot;
            lock (Gate)
            {
                snapshot = new List<object[]>(Live);
                Live.Clear();
                KeepAlive.Clear();
                _reportedSubscribe = false;
                _reportedSend = false;
                LastError = null;
            }

            int done = 0;
            for (int i = 0; i < snapshot.Count; i++)
            {
                object[] entry = snapshot[i];
                try
                {
                    Type messageType = (Type)entry[1];
                    object subscription = entry[2];
                    MethodInfo unsubscribe = entry[0].GetType()
                        .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                        .FirstOrDefault(m => m.Name == "Unsubscribe" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1);
                    if (unsubscribe != null)
                    {
                        unsubscribe.MakeGenericMethod(messageType).Invoke(entry[0], new[] { subscription });
                        done++;
                    }
                }
                catch
                {
                    // 退订失败只说明 broker 已经没了，没有副作用
                }
            }

            Log.Debug("Msg.Reset: 退订 " + done + "/" + snapshot.Count);
        }

        /// <summary>运行时构造 Action&lt;MessagePayload&lt;T&gt;&gt;（不引用 Common，用不了编译期泛型）。</summary>
        private static object BuildSubscription(Type messageType, Action<object, object> handler, string tag)
        {
            Type payloadOpen = CoopReflect.FindType("Common.Messaging.MessagePayload`1", "Common");
            if (payloadOpen == null)
            {
                Fail(ref _reportedSubscribe, "找不到 Common.Messaging.MessagePayload`1", null);
                return null;
            }

            Type closedPayload = payloadOpen.MakeGenericType(messageType);
            Type actionType = typeof(Action<>).MakeGenericType(closedPayload);

            PayloadAdapter adapter = new PayloadAdapter(handler, messageType.Name, tag);

            // 必须用普通方法 + 反变绑定（Action<in T>），不能用表达式树：Coop 的 WeakDelegate.Invoke 走 MethodInfo.Invoke，
            // 而 Expression.Lambda().Compile() 产出的 MethodInfo 对它 Invoke 会抛异常，被 Publish 的 catch 吞掉 → 表现为「发送正常、接收 0 行」。
            MethodInfo deliver = typeof(PayloadAdapter).GetMethod("Deliver");
            try
            {
                Delegate d = Delegate.CreateDelegate(actionType, adapter, deliver, false);
                if (d != null)
                {
                    return d;
                }
            }
            catch (Exception e)
            {
                Fail(ref _reportedSubscribe, "绑定 " + messageType.Name + " 的订阅委托失败", e);
                return null;
            }

            Fail(ref _reportedSubscribe, "绑定 " + messageType.Name + " 的订阅委托失败：反变绑定返回 null", null);
            return null;
        }

        private sealed class PayloadAdapter
        {
            private readonly Action<object, object> _handler;
            private readonly string _message;
            private readonly string _tag;

            public PayloadAdapter(Action<object, object> handler, string message, string tag)
            {
                _handler = handler;
                _message = message;
                _tag = tag;
            }

            public void Deliver(object payload)
            {
                try
                {
                    object message = ReadMember(payload, "What");
                    if (message == null)
                    {
                        return;
                    }

                    _handler(ReadMember(payload, "Who"), message);
                }
                catch (Exception e)
                {
                    Log.Error("处理 " + _message + " 失败（" + _tag + "）", e);
                }
            }
        }

        private static object ReadMember(object instance, string name)
        {
            if (instance == null)
            {
                return null;
            }

            Type t = instance.GetType();
            PropertyInfo p = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (p != null)
            {
                return p.GetValue(instance, null);
            }

            FieldInfo f = t.GetField(name, BindingFlags.Public | BindingFlags.Instance);
            return f == null ? null : f.GetValue(instance);
        }

        private static Type BrokerType()
        {
            return CoopReflect.FindType("Common.Messaging.MessageBroker", "Common");
        }

        private static object BrokerInstance()
        {
            Type t = BrokerType();
            if (t == null)
            {
                return null;
            }

            PropertyInfo p = t.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            if (p != null)
            {
                return p.GetValue(null, null);
            }

            FieldInfo f = t.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
            return f == null ? null : f.GetValue(null);
        }

        private static void EnsureSerializable(Type type)
        {
            try
            {
                Type model = CoopReflect.FindType("ProtoBuf.Meta.RuntimeTypeModel", "protobuf-net");
                if (model == null)
                {
                    return;
                }

                PropertyInfo def = model.GetProperty("Default", BindingFlags.Public | BindingFlags.Static);
                if (def == null)
                {
                    return;
                }

                object instance = def.GetValue(null, null);
                MethodInfo isDefined = model.GetMethod("IsDefined", new[] { typeof(Type) });
                if (isDefined != null && isDefined.Invoke(instance, new object[] { type }) is bool ok && ok)
                {
                    return;
                }

                MethodInfo add = model.GetMethod("Add", new[] { typeof(Type), typeof(bool) });
                if (add != null)
                {
                    add.Invoke(instance, new object[] { type, true });
                }
            }
            catch
            {
                // 序列化登记失败不致命：没有 CompiledModel 时 protobuf 会自己走反射路径
            }
        }

        /// <summary>把 InnerException 链拼成一行：反射调用抛出的只有一句 "Exception has been thrown by the target of an invocation."。</summary>
        private static string Chain(Exception e)
        {
            if (e == null)
            {
                return string.Empty;
            }

            string s = e.GetType().Name + ": " + e.Message;
            Exception inner = e.InnerException;
            int depth = 0;
            while (inner != null && depth < 4)
            {
                s += " <- " + inner.GetType().Name + ": " + inner.Message;
                inner = inner.InnerException;
                depth++;
            }

            return s;
        }

        private static void Fail(ref bool flag, string message, Exception e)
        {
            if (flag)
            {
                return;
            }

            flag = true;
            LastError = message + (e == null ? string.Empty : " :: " + Chain(e));
            Log.Error(message, e);
        }
    }
}
