using System;
using LivAy.World.Kernel.Simulation;
using System.Collections.Generic;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.Spatial;
using LivAy.World.Kernel.Transactions;
using LivAy.World.Plugin.EntityAgent;

namespace LivAy.World.AgentRuntime
{
    /// <summary>A* 경로를 인접 칸 Move 명령으로 제출한다. 로그만으로도 재생할 수 있다.</summary>
    public sealed class PlayerNavigation : IDisposable
    {
        private readonly WorldHost _host;
        private readonly Dictionary<EntityId, Route> _routes = new Dictionary<EntityId, Route>();
        private readonly Dictionary<EntityId,(long Tick,long Revision,string Epoch)> _controls = new Dictionary<EntityId,(long,long,string)>();
        private int _sequence;
        private readonly ExecScope _scope = new ExecScope(new ActorRef(ActorKind.User,"player"),"town-navigation");
        private sealed class Route
        {
            public List<GridPos> Path = new List<GridPos>();
            public int Next = 2;
            public long Revision;
            public long RequestedAt;
            public string Epoch = "", Region = "";
        }
        public PlayerNavigation(WorldHost host) { _host=host; host.PreparingTick += Advance; }
        public CommandResult Navigate(EntityId entity, GridPos target)
        {
            if(_host.Mode != WorldMode.Play)
                return CommandResult.Fail("navigate",ErrorCodes.WorldInEditMode,"Play 모드에서 이동한다");
            var w=_host.Live.World;
            if(!w.Entities.IsAlive(entity) || !w.Components.Store<GridPosition>().TryGet(entity,out var pos)
                || !w.Components.Store<Movement>().TryGet(entity,out var movement)
                || !w.Components.Store<AgentState>().TryGet(entity,out var state) || movement.MilliTilesPerTick<=0)
                return CommandResult.Fail("navigate",ErrorCodes.InvalidArgs,"이동 가능한 개체를 선택한다");
            if(state.Controller=="story" || (w.Components.Store<Ownership>().TryGet(entity,out var owner)
                && owner.OwnerId!="player"))
                return CommandResult.Fail("navigate",ErrorCodes.PermissionDenied,"다른 주체의 개체를 이동할 수 없다");
            var validation=CoreCommands.ValidateMoveTarget(w,entity,target);
            if(validation.HasValue) return CommandResult.Fail("navigate",validation.Value.Item1,validation.Value.Item2);
            var path=GridPathfinder.FindPath(w.GetRegion(pos.RegionId),pos.Value,target);
            if(!path.Found) return CommandResult.Fail("navigate",ErrorCodes.InvalidArgs,"도달 가능한 빈 칸을 선택한다");
            if(path.Path.Count==1)
            {
                bool active=_routes.Remove(entity) || state.Controller=="player";
                return active ? Step(entity,target) : CommandResult.Ok("navigate");
            }
            long revision=state.ControlRevision+1;
            if(_controls.TryGetValue(entity,out var pending) && pending.Tick==w.Tick && pending.Epoch==_host.WorldEpoch)
                revision=pending.Revision+1;
            var metric=MetricSpace.Motion(w,entity);
            var control=_host.SubmitPlayCommand(new CommandEnvelope {
                CommandId="nav-control-" + ++_sequence,Type=EntityAgentPlugin.TransferControl,Source=_scope.Actor,
                Payload=new AgentControlChange { Entity=entity,Controller="player",ControllerId="player",
                    LeaseUntilTick=w.Tick+(metric!=null ? MetricSpace.TravelTicks(w,entity,target)+metric.TickRate*10L : Math.Max(30,path.Path.Count*((1000L+movement.MilliTilesPerTick-1)/movement.MilliTilesPerTick+1)+5)) }
            },_scope);
            if(control.Status!=CommandStatus.Success) return control;
            _controls[entity]=(w.Tick,revision,_host.WorldEpoch);
            if(metric!=null) { _routes.Remove(entity);return Step(entity,target); }
            _routes[entity]=new Route { Path=path.Path,Revision=revision,RequestedAt=w.Tick,
                Epoch=_host.WorldEpoch,Region=pos.RegionId };
            return Step(entity,path.Path[1]);
        }
        private CommandResult Step(EntityId id,GridPos next) => _host.SubmitPlayCommand(new CommandEnvelope {
            CommandId="nav-move-" + ++_sequence,Type=CoreCommands.MoveEntity,Source=_scope.Actor,
            Payload=new MoveEntityPayload { Entity=id,Target=next }
        },_scope);
        private void Advance(WorldHost host)
        {
            // 사본은 삭제 안전성을 위해 경로가 있을 때만 만든다. 경로 계획은 클릭 시 한 번 한다.
            if(_routes.Count==0) return;
            foreach(var kv in new List<KeyValuePair<EntityId,Route>>(_routes))
            {
                var r=kv.Value; var w=host.Live.World;
                if(r.Epoch!=host.WorldEpoch || !w.Entities.IsAlive(kv.Key)) { _routes.Remove(kv.Key); continue; }
                if(w.Tick==r.RequestedAt) continue; // 제어권과 첫 이동은 아직 큐에 있다.
                if(!w.Components.Store<AgentState>().TryGet(kv.Key,out var state) || state.Controller!="player"
                    || state.ControllerId!="player" || state.ControlRevision!=r.Revision
                    || !w.Components.Store<GridPosition>().TryGet(kv.Key,out var pos) || pos.RegionId!=r.Region)
                { _routes.Remove(kv.Key); continue; }
                if(pos.Value!=r.Path[r.Next-1]) continue;
                if(r.Next>=r.Path.Count) { _routes.Remove(kv.Key); continue; }
                var next=r.Path[r.Next];
                if(w.GetRegion(r.Region).IsBlocked(next)) { _routes.Remove(kv.Key); continue; }
                if(Step(kv.Key,next).Status==CommandStatus.Success) r.Next++;
            }
        }
        public void Dispose() { _host.PreparingTick-=Advance; _routes.Clear(); _controls.Clear(); }
    }
}
