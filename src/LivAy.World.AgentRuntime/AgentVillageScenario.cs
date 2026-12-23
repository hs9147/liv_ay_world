using LivAy.World.Plugin.Town;
using LivAy.World.Kernel.Bootstrap;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.Transactions;
using LivAy.World.Kernel.WorldModel;
using LivAy.World.Plugin.EntityAgent;
using LivAy.World.Plugin.StoryAdapter;

namespace LivAy.World.AgentRuntime
{
    /// <summary>외부 서비스 없이 반복 가능한 경비원·주민·문 수직 슬라이스.</summary>
    public static class AgentVillageScenario
    {
        public static WorldHost CreateHost(bool allowPassage = true, bool town = false)
        {
            var rt = KernelBootstrap.Create(new WorldMeta { WorldId = "agent_village", Seed = 1234 });
            rt.World.Regions.Add("main", town ? TownLayout.CreateRegion() : new Region("main", 12, 8));
            int ox=town ? TownLayout.OffsetX : 0, oy=town ? TownLayout.OffsetY : 0;
            var host = town ? new WorldHost(rt,new EntityAgentPlugin(),new StoryAdapterPlugin(),new TownPlugin(),new LivAy.World.Plugin.Village.VillagePlugin()) : new WorldHost(rt,new EntityAgentPlugin());
            AddAgent(host, "guard", "guard", new GridPos(1+ox, 1+oy), new GridPos(8+ox, 1+oy));
            var resident = AddAgent(host, "resident", "resident", new GridPos(1+ox, 4+oy), new GridPos(9+ox, 4+oy));
            var gate = AddAgent(host, "gate", "gate", new GridPos(5+ox, 4+oy), new GridPos(5+ox, 4+oy));
            rt.World.Components.Store<AgentState>().Get(resident).Partner = gate.ToString();
            rt.World.Components.Store<AgentState>().Get(gate).GateAllowsPassage = allowPassage;
            if (town) { TownPopulation.Populate(host); VillageSimulation.Configure(host); }
            return host;
        }

        // 초기 저작 데이터다. 실행 중 세계 수정은 Command 경로를 사용한다.
        public static EntityId AddAgent(WorldHost host, string logicalId, string role, GridPos position, GridPos destination)
        {
            var w = host.Live.World;
            var entity = w.Entities.Create();
            w.Components.Store<GridPosition>().Set(entity, new GridPosition { RegionId = "main", Value = position });
            w.Components.Store<SpatialTransform>().Set(entity, new SpatialTransform
            { Position = new FxVec2(Fx.FromInt(position.X), Fx.FromInt(position.Y)) });
            w.Components.Store<VisualRef>().Set(entity, new VisualRef { AssetId = role });
            var tags = new Tags(); tags.Values.Add(role);
            w.Components.Store<Tags>().Set(entity, tags);
            if (role != "gate" && role != "dormant") w.Components.Store<Movement>().Set(entity, new Movement());
            w.Components.Store<AgentState>().Set(entity, new AgentState
            {
                LogicalId = logicalId, Role = role, HomeX = position.X, HomeY = position.Y,
                DestinationX = destination.X, DestinationY = destination.Y,
            });
            w.Components.Store<AgentInbox>().Set(entity, new AgentInbox());
            return entity;
        }
    }
}
