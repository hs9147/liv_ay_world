using System.Collections.Generic;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Events;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.Kernel.Simulation
{
    public sealed class SimContext
    {
        public WorldState World { get; }
        public EventBus Events { get; }

        public SimContext(WorldState world, EventBus events)
        {
            World = world;
            Events = events;
        }
    }

    public interface ISystem
    {
        string Id { get; }
        void Update(SimContext ctx);
    }

    /// <summary>
    /// Tick 루프. 시스템 등록 순서 = 실행 순서 (기획서 §6.1의 고정 순서).
    /// 벽시계를 알지 않는다 — Tick 레이트는 View가 소유한다.
    /// </summary>
    public sealed class Simulator
    {
        private readonly WorldState _world;
        private readonly CommandBus _bus;
        private readonly EventBus _events;
        private readonly List<ISystem> _systems = new List<ISystem>();
        private readonly Queue<(CommandEnvelope Cmd, ExecScope Scope)> _tickQueue =
            new Queue<(CommandEnvelope, ExecScope)>();
        private readonly List<CommandResult> _lastTickResults = new List<CommandResult>();

        public IReadOnlyList<CommandResult> LastTickResults => _lastTickResults;
        public int PendingCommandCount => _tickQueue.Count;

        public Simulator(WorldState world, CommandBus bus, EventBus events)
        {
            _world = world;
            _bus = bus;
            _events = events;
        }

        public void AddSystem(ISystem system) => _systems.Add(system);

        /// <summary>다음 Tick에 실행할 Command를 큐잉한다 (Play 모드 입력 경로).</summary>
        public void Submit(CommandEnvelope cmd, ExecScope scope) => _tickQueue.Enqueue((cmd, scope));

        public void RunTick()
        {
            _world.Tick++;
            _events.ResetTickBudget();
            _lastTickResults.Clear();

            // 입력 봉인: 실행 중 제출된 입력은 다음 Tick으로 넘긴다.
            int sealedCount = _tickQueue.Count;
            while (sealedCount-- > 0)
            {
                var (cmd, scope) = _tickQueue.Dequeue();
                _lastTickResults.Add(_bus.Execute(cmd, scope, CommandPhase.PreSystems));
            }

            var ctx = new SimContext(_world, _events);
            for (int i = 0; i < _systems.Count; i++)
                _systems[i].Update(ctx);
        }

        public void RunTicks(int count)
        {
            for (int i = 0; i < count; i++)
                RunTick();
        }
    }
}
