using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.Kernel.Events
{
    /// <summary>
    /// 발행 순서 보존 이벤트 버스. Tick당 발행 한도로 순환을 차단한다 (기획서 §6.5).
    /// </summary>
    public sealed class EventBus
    {
        public const int MaxEventsPerTick = 10_000;

        private readonly WorldState _world;
        private int _tickCount;

        public EventBus(WorldState world) { _world = world; }

        internal void ResetTickBudget() => _tickCount = 0;

        public WorldEvent Emit(string type, EntityId? source = null,
            params (string Key, string Value)[] data)
        {
            _tickCount++;
            if (_tickCount > MaxEventsPerTick)
                throw new InvalidOperationException(
                    $"EVENT_BUDGET_EXCEEDED: tick {_world.Tick}에서 {MaxEventsPerTick} 초과");

            var e = new WorldEvent
            {
                Seq = ++_world.EventSeq,
                Type = type,
                Tick = _world.Tick,
                Source = source,
            };
            foreach (var (key, value) in data)
                e.Data[key] = value;

            _world.Events.Append(e);
            return e;
        }
    }

    /// <summary>최근 이벤트 링버퍼. 파생 로그이므로 StateHash 대상이 아니다.</summary>
    public sealed class EventLog
    {
        private readonly Queue<WorldEvent> _buffer;
        private readonly int _capacity;

        public EventLog(int capacity)
        {
            _capacity = capacity;
            _buffer = new Queue<WorldEvent>(capacity);
        }

        public int Count => _buffer.Count;

        public void Append(WorldEvent e)
        {
            if (_buffer.Count == _capacity)
                _buffer.Dequeue();
            _buffer.Enqueue(e);
        }

        public IEnumerable<WorldEvent> All() => _buffer;
    }
}
