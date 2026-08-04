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
        public Validation.ValidationService Validation { get; }
        public Plugins.PluginManager Plugins { get; }

        internal KernelRuntime(WorldState world, EventBus events,
            CommandRegistry registry, CommandBus bus, Simulator simulator,
            Validation.ValidationService validation, Plugins.PluginManager plugins)
        {
            World = world;
            Events = events;
            Registry = registry;
            Bus = bus;
            Simulator = simulator;
            Validation = validation;
            Plugins = plugins;
        }

        /// <summary>
        /// Plugin 설치. Kernel 재컴파일 없이 Component·System·Command·Validator를
        /// 추가한다 (성공 기준 5). System은 PluginSystems 구간(Core 이후)에 붙는다.
        /// </summary>
        public void LoadPlugins(params Plugins.IWorldPlugin[] plugins)
        {
            var host = new Plugins.PluginHost(World, Registry, Validation,
                system => Simulator.AddSystem(system));
            Plugins.LoadAll(plugins, host);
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
            simulator.AddSystem(new LifetimeSystem());
            var validation = new Validation.ValidationService();
            validation.Register(new Validation.WorldValidator());
            validation.Register(new Validation.NavigationValidator());
            validation.Register(new Validation.RuntimeValidator());
            return new KernelRuntime(world, events, registry, bus, simulator,
                validation, new Plugins.PluginManager());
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
