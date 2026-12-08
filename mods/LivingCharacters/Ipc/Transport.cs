using System;
using System.Collections.Generic;
using CoopBridge;
using Common.Messaging;

namespace LivingCharacters.Ipc
{
    /// <summary>卫星是唯一可引用 Common/protobuf-net 的程序集；Msg 拒绝同类型重复订阅，已订阅必须当成功。
    /// WeakDelegate 下静态方法组订阅等于没订阅，必须 KeepAlive；委托须 Delegate.CreateDelegate 到实例方法，DynamicMethod 在 Coop MethodInfo.Invoke 下抛 ArgumentException 且被 MessageBroker 吞。Reset 必须退订。</summary>
    internal static class Transport
    {
        private static readonly object Gate = new object();
        private static readonly HashSet<Type> Subscribed = new HashSet<Type>();
        private static bool _logReady;
        private static Action<string> _info;
        private static Action<string> _error;

        public static void Configure(Action<string> info, Action<string> error)
        {
            _info = info;
            _error = error;
            EnsureLog();
        }

        public static void EnsureLog()
        {
            lock (Gate)
            {
                if (_logReady)
                {
                    return;
                }
                _logReady = true;
            }
            try
            {
                // 卫星和主 DLL 各编了一份 CoopBridge，所以这里要自己 Init 一次；不 Init 的话 Msg 内部的告警会被静默丢弃（Log 在未初始化时是 no-op）。
                Log.Init("LC.ipc", Paths.LogFile("LivingCharacters.ipc.log", "LC"), false);
            }
            catch
            {
                // 日志初始化失败不影响收发
            }
        }

        private static void Info(string message)
        {
            if (_info != null)
            {
                try { _info(message); return; } catch { /* ignore */ }
            }
            Log.Info(message);
        }

        private static void ReportError(string message)
        {
            if (_error != null)
            {
                try { _error(message); return; } catch { /* ignore */ }
            }
            Log.Error(message, null);
        }

        public static bool Subscribe<T>(Action<object, T> handler, string tag) where T : class, IMessage
        {
            if (handler == null)
            {
                return false;
            }

            EnsureLog();

            lock (Gate)
            {
                if (Subscribed.Contains(typeof(T)))
                {
                    return true;
                }
            }

            bool ok = Msg.Subscribe(typeof(T), (source, message) => handler(source, (T)message), tag);

            if (!ok)
            {
                ReportError("订阅 " + typeof(T).Name + " 失败（" + tag + "）");
                return false;
            }

            lock (Gate)
            {
                Subscribed.Add(typeof(T));
            }
            return true;
        }

        /// <summary>Coop SendAll 在 0 个对端时静默丢弃；返回值只代表调用到位。</summary>
        public static bool TrySendToServer(IMessage message)
        {
            EnsureLog();
            return Msg.Send(message);
        }

        public static bool TrySendToAll(IMessage message)
        {
            EnsureLog();
            return Msg.Send(message);
        }

        public static bool TrySendToPeer(object peer, IMessage message)
        {
            EnsureLog();
            return Msg.Send(peer, message);
        }

        public static void Reset()
        {
            try
            {
                Msg.Reset();
            }
            catch (Exception e)
            {
                Log.Warn("Msg.Reset 失败：" + e.GetType().Name + ": " + e.Message);
            }

            lock (Gate)
            {
                Subscribed.Clear();
            }
        }
    }
}
