using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Events;
using LivAy.World.Kernel.Simulation;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.Kernel.Bootstrap
{
    /// <summary>조립 완료된 커널 런타임 1세트 (월드 1개 소유).</summary>
    public sealed class KernelRuntime
    {
        public WorldState World { get; }
        public EventBus Events { get; }
        public CommandRegistry Registry { get; }
        public CommandBus Bus { get; }
        public Simulator Simulator { get; }

        internal KernelRuntime(WorldState world, EventBus events,
            CommandRegistry registry, CommandBus bus, Simulator simulator)
        {
            World = world;
            Events = events;
            Registry = registry;
            Bus = bus;
            Simulator = simulator;
        }
    }

    /// <summary>커널 조립 루트. Headless와 Unity View가 공유한다.</summary>
    public static class KernelBootstrap
    {
        /// <summary>Core Component 9종을 등록한 빈 WorldState를 만든다 (codec 복원용).</summary>
        public static WorldState CreateCoreWorld(WorldMeta meta)
        {
            var world = new WorldState(meta);
            RegisterCoreComponents(world.Components);
            return world;
        }

        public static KernelRuntime Create(WorldMeta meta) =>
            CreateAround(CreateCoreWorld(meta));

        /// <summary>
        /// 기존 WorldState(예: Snapshot 복원본) 주위에 런타임을 조립한다.
        /// isStaging=true면 ai_agent 쓰기가 허용된다 (Transaction 내부 — D-06).
        /// </summary>
        public static KernelRuntime CreateAround(WorldState world, bool isStaging = false)
        {
            var events = new EventBus(world);
            var registry = new CommandRegistry();
            CoreCommands.Register(registry);
            var bus = new CommandBus(registry, world, events, isStaging);
            var simulator = new Simulator(world, bus, events);
            simulator.AddSystem(new MovementSystem());
            return new KernelRuntime(world, events, registry, bus, simulator);
        }

        public static void RegisterCoreComponents(ComponentStores stores)
        {
            stores.Register<SpatialTransform>();
            stores.Register<GridPosition>();
            stores.Register<VisualRef>();
            stores.Register<CollisionShape>();
            stores.Register<Movement>();
            stores.Register<Tags>();
            stores.Register<Lifetime>();
            stores.Register<Ownership>();
            stores.Register<Domain.Components.Persistence>();
        }
    }
}
