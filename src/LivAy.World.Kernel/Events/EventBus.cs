using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.Kernel.Events
{
    /// <summary>
    /// 발행 순서 보존 이벤트 버스. Tick당 발행 한도로 순환을 차단한다 (기획서 §6.5).
    ///
    /// <b>핫패스에서 할당하지 않는다 (KR-2).</b> 1,000 엔티티가 이동하면 Tick당
    /// 이벤트가 1,000건 나오므로, 이벤트 1건의 할당이 그대로 Tick 예산(K-10)을
    /// 잡아먹는다. 그래서 ① 좌표는 문자열 맵이 아니라 정수 필드로 싣고
    /// ② <c>params</c> 오버로드를 핫패스에서 쓰지 않고 ③ <see cref="WorldEvent"/>
    /// 인스턴스를 링버퍼에서 재사용한다.
    /// </summary>
    public sealed class EventBus
    {
        public const int MaxEventsPerTick = 10_000;

        private readonly WorldState _world;
        private int _tickCount;
        /// <summary>payload 완성 직후 동기 전달. 수신자는 값만 복사하고 재사용 객체를 보관하지 않는다.</summary>
        private Action<WorldEvent>[] _observers = Array.Empty<Action<WorldEvent>>();
        private bool _publishing;
        public int ObserverFailures { get; private set; }
        public event Action<WorldEvent> Published
        {
            add
            {
                var next = new Action<WorldEvent>[_observers.Length + 1];
                Array.Copy(_observers, next, _observers.Length);
                next[next.Length - 1] = value; _observers = next;
            }
            remove
            {
                int index = Array.LastIndexOf(_observers, value);
                if (index < 0) return;
                var next = new Action<WorldEvent>[_observers.Length - 1];
                Array.Copy(_observers, 0, next, 0, index);
                Array.Copy(_observers, index + 1, next, index, next.Length - index);
                _observers = next;
            }
        }

        private void Publish(WorldEvent e)
        {
            _publishing = true;
            try
            {
                foreach (var observer in _observers)
                    try { observer(e); } catch (Exception) { ObserverFailures++; }
            }
            finally { _publishing = false; }
        }

        public EventBus(WorldState world) { _world = world; }

        internal void ResetTickBudget() => _tickCount = 0;

        /// <summary>payload 없는 이벤트. 할당 0.</summary>
        public WorldEvent Emit(string type, EntityId? source = null)
        {
            var e = Begin(type, source);
            Publish(e);
            return e;
        }

        /// <summary>
        /// 좌표를 싣는 이벤트 (ENTITY_MOVED·MOVE_BLOCKED 등). 할당 0 —
        /// <c>int.ToString()</c>도 딕셔너리도 만들지 않는다.
        /// </summary>
        public WorldEvent Emit(string type, EntityId? source, int x, int y)
        {
            var e = Begin(type, source);
            e.X = x;
            e.Y = y;
            e.HasPos = true;
            Publish(e);
            return e;
        }

        /// <summary>
        /// 문자열 payload를 싣는 이벤트. <c>params</c> 배열과 딕셔너리를 만들므로
        /// <b>Tick마다 엔티티 수만큼 발행되는 경로에서는 쓰지 않는다</b> (KR-2).
        /// Command 처리·Plugin처럼 발행 빈도가 낮은 곳 전용이다.
        /// </summary>
        public WorldEvent EmitWithData(string type, EntityId? source,
            params (string Key, string Value)[] data)
        {
            var e = Begin(type, source);
            for (int i = 0; i < data.Length; i++)
                e.SetData(data[i].Key, data[i].Value);
            Publish(e);
            return e;
        }

        public WorldEvent EmitWithPositionData(string type, EntityId source, int x, int y,
            string key, string value)
        {
            var e = Begin(type, source);
            e.X = x; e.Y = y; e.HasPos = true;
            e.SetData(key, value);
            Publish(e);
            return e;
        }

        /// <summary>
        /// 링버퍼에서 슬롯을 받아 공통 필드를 채운다.
        /// 반환된 인스턴스는 <b>재사용된다</b> — 버퍼가 한 바퀴 돌면 값이 덮이므로
        /// Tick 경계를 넘겨 보관하지 않는다. (현재 소비자는 모두 Tick 내에서
        /// 읽어 DTO로 복사한다 — <c>WorldHost.RunTick</c>.)
        /// </summary>
        private WorldEvent Begin(string type, EntityId? source)
        {
            if (_publishing) throw new InvalidOperationException("Event observers cannot emit recursively");
            _tickCount++;
            if (_tickCount > MaxEventsPerTick)
                throw new InvalidOperationException(
                    $"EVENT_BUDGET_EXCEEDED: tick {_world.Tick}에서 {MaxEventsPerTick} 초과");

            var e = _world.Events.Next();
            e.Reset(++_world.EventSeq, type, _world.Tick, source);
            return e;
        }
    }

    /// <summary>
    /// 최근 이벤트 링버퍼. 파생 로그이므로 StateHash 대상이 아니다.
    ///
    /// 인스턴스를 재사용한다 (KR-2). 버퍼가 다 차기 전에는 필요한 만큼만 만들고,
    /// 찬 뒤에는 가장 오래된 것을 덮어쓴다 — 용량만큼 미리 만들지 않으므로
    /// 이벤트를 거의 쓰지 않는 월드(Staging 사본 등)가 비용을 물지 않는다.
    /// </summary>
    public sealed class EventLog
    {
        private readonly WorldEvent[] _buffer;
        private int _count;      // 아직 한 바퀴 돌지 않았을 때의 유효 개수
        private int _head;       // 다음에 쓸 위치

        public EventLog(int capacity)
        {
            _buffer = new WorldEvent[capacity];
        }

        public int Count => _count;

        /// <summary>다음 슬롯. 비어 있으면 만들고, 찼으면 가장 오래된 것을 재사용한다.</summary>
        internal WorldEvent Next()
        {
            var e = _buffer[_head] ??= new WorldEvent();
            _head = (_head + 1) % _buffer.Length;
            if (_count < _buffer.Length)
                _count++;
            return e;
        }

        /// <summary>발행 순서대로 순회한다 (오래된 것 → 최신).</summary>
        public IEnumerable<WorldEvent> All()
        {
            int start = _count < _buffer.Length ? 0 : _head;
            for (int i = 0; i < _count; i++)
                yield return _buffer[(start + i) % _buffer.Length];
        }
    }
}
