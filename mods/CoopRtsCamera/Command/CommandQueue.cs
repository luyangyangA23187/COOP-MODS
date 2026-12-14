using System.Collections.Generic;
using CoopBridge;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;

namespace CoopRtsCamera
{
    /// <summary>队列里的一条指令：移动类带每个编队各自的目标点，避免出队时重算几何。</summary>
    internal sealed class CommandOrder
    {
        internal readonly List<Formation> Targets = new List<Formation>();
        internal readonly List<WorldPosition> Positions = new List<WorldPosition>();
        internal readonly HashSet<Formation> Pending = new HashSet<Formation>();
        internal float Elapsed;

        internal void AddMove(Formation formation, WorldPosition position)
        {
            Targets.Add(formation);
            Positions.Add(position);
            Pending.Add(formation);
        }
    }

    /// <summary>指令队列：队首所有编队到位前不出队，超时或失权就跳过。</summary>
    internal sealed class CommandQueue
    {
        private readonly List<CommandOrder> _orders = new List<CommandOrder>();

        internal int Count { get { return _orders.Count; } }

        internal bool Append(CommandOrder order, int max)
        {
            if (order == null || order.Targets.Count == 0) return false;
            if (_orders.Count >= max)
            {
                Log.Warn("[command] 队列已满（" + max + "），丢弃这条指令");
                return false;
            }

            _orders.Add(order);
            Log.Info("[command] 入队移动指令，队列长度 " + _orders.Count);
            return true;
        }

        internal CommandOrder Peek()
        {
            return _orders.Count > 0 ? _orders[0] : null;
        }

        internal void RemoveFirst()
        {
            if (_orders.Count > 0) _orders.RemoveAt(0);
        }

        internal void Clear()
        {
            _orders.Clear();
        }
    }
}
