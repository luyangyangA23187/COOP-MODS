using System;
using System.Collections.Generic;
using CoopBridge;
using Common.Messaging;

namespace LivingCharacters.Ipc
{
    /// <summary>
    /// 卫星程序集里的收发层：**只做**「转调 CoopBridge.Msg」。
    ///
    /// 2026-11-30 重构：原来这里是一份自写的反射门面（CoopIpc），自己做
    /// `Type.GetType + ContainerProvider.TryResolve + INetwork.SendAll`，和
    /// `AffixLoot.Coop` 各存一份；而且 `Subscribe` 没有配对的 `Unsubscribe`——
    /// 重连后同一条消息会被投递两次（旧订阅还在 broker 里）。
    /// 现在统一走 CoopBridge：
    ///   · 弱引用坑由 Msg 内部的 KeepAlive 兜住（静态方法组订阅等于没订阅）；
    ///   · 同一 messageType 重复订阅直接拒绝（Msg 自己去重），这里再把「已订过」当成功；
    ///   · 会话重建时 <see cref="Reset"/> → 统一 `Unsubscribe`。
    ///
    /// 收发全部走 <see cref="Msg"/>：订阅委托由中间层用 Delegate.CreateDelegate 绑到实例方法
    /// （Coop 的 WeakDelegate 用 MethodInfo.Invoke 调用，表达式树编译出来的 DynamicMethod
    /// 会在那里抛 ArgumentException 并被 MessageBroker 吞掉——2026-11-30 在中间层修掉了）。
    ///
    /// 这个文件属于卫星程序集（唯一可以引用 Common.dll / protobuf-net 的地方）。
    /// </summary>
    internal static class Transport
    {
        private static readonly object Gate = new object();
        private static readonly HashSet<Type> Subscribed = new HashSet<Type>();
        private static bool _logReady;
        private static Action<string> _info;
        private static Action<string> _error;

        /// <summary>接收主 DLL 传进来的日志出口（IpcBridge 反射调用时注入），并初始化卫星自己的日志文件。</summary>
        public static void Configure(Action<string> info, Action<string> error)
        {
            _info = info;
            _error = error;
            EnsureLog();
        }

        /// <summary>第一次收发前初始化卫星自己的日志（独立文件，避免和主 DLL 抢同一个句柄）。</summary>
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
                // 卫星和主 DLL 各编了一份 CoopBridge，所以这里要自己 Init 一次；
                // 不 Init 的话 Msg 内部的告警会被静默丢弃（Log 在未初始化时是 no-op）。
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
                try { _info(message); return; } catch { }
            }
            Log.Info(message);
        }

        private static void ReportError(string message)
        {
            if (_error != null)
            {
                try { _error(message); return; } catch { }
            }
            Log.Error(message, null);
        }

        /// <summary>
        /// 订阅。返回 false 只代表「这次没订上」；已经订过的类型由 <see cref="Subscribed"/> 判成功，
        /// 免得各 Bridge 的 `_installed` 标记和 Msg 的去重互相打架。
        /// </summary>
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

        /// <summary>客户端→服务端。Coop 的 `SendAll` 在 0 个对端时是静默丢弃，返回值只代表「调用到位」。</summary>
        public static bool TrySendToServer(IMessage message)
        {
            EnsureLog();
            return Msg.Send(message);
        }

        /// <summary>服务端→所有客户端。</summary>
        public static bool TrySendToAll(IMessage message)
        {
            EnsureLog();
            return Msg.Send(message);
        }

        /// <summary>服务端→指定客户端（peer 就是 handler 收到的 source）。</summary>
        public static bool TrySendToPeer(object peer, IMessage message)
        {
            EnsureLog();
            return Msg.Send(peer, message);
        }

        /// <summary>会话重建：退订全部 + 允许重新订阅。各 Bridge 自己再清队列/缓存。</summary>
        public static void Reset()
        {
            try
            {
                // 统一退订（Msg 内部 Unsubscribe<T> 全部订阅 + 清强引用表）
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
