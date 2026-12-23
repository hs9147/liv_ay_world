using System;
using System.Globalization;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Simulation;
using LivAy.World.Kernel.Transactions;
using LivAy.World.Plugin.EntityAgent;
using LivAy.World.Plugin.Town;
using LivAy.World.Plugin.Village;

namespace LivAy.World.AgentRuntime
{
    public static class VillageSimulation
    {
        public static void Configure(WorldHost host)
        {
            var w=host.Live.World;
            string[] jobs={"field:grain","field:grain","building:10","building:8","building:9","building:9","building:11","building:8","building:4","building:10","building:11","building:11","building:11","tree:14","building:10","building:11"};
            foreach(var kv in w.Components.Store<ObjectProfile>().Ordered())
            {
                var p=kv.Value;var inventory=new VillageInventory { Coins=0,Bread=0 };
                var anchor=w.Components.Store<GridPosition>().Get(kv.Key).Value;
                var condition=new VillageCondition { UsePointXMillimetres=(long)anchor.X*VillagePlugin.CellMillimetres,UsePointYMillimetres=(long)anchor.Y*VillagePlugin.CellMillimetres };
                if(p.Get("kind")=="tree" || p.Get("kind")=="building")
                {
                    condition.UsePointXMillimetres=(long)(decimal.Parse(p.Get("bounds.x"),CultureInfo.InvariantCulture)*VillagePlugin.CellMillimetres);
                    condition.UsePointYMillimetres=p.Get("kind")=="tree" ? (long)(decimal.Parse(p.Get("bounds.y"),CultureInfo.InvariantCulture)*VillagePlugin.CellMillimetres)
                        : (long)anchor.Y*VillagePlugin.CellMillimetres+VillagePlugin.CellMillimetres/2;
                }
                if(p.Get("kind")=="water")
                {
                    long nearest=long.MaxValue;
                    for(int y=0;y<TownLayout.Height;y++) for(int x=0;x<TownLayout.Width;x++) if(TownLayout.IsWater(x,y))
                    {
                        long xx=Math.Max((long)x*VillagePlugin.CellMillimetres-VillagePlugin.CellMillimetres/2,Math.Min((long)anchor.X*VillagePlugin.CellMillimetres,(long)x*VillagePlugin.CellMillimetres+VillagePlugin.CellMillimetres/2));
                        long yy=Math.Max((long)y*VillagePlugin.CellMillimetres-VillagePlugin.CellMillimetres/2,Math.Min((long)anchor.Y*VillagePlugin.CellMillimetres,(long)y*VillagePlugin.CellMillimetres+VillagePlugin.CellMillimetres/2));
                        long dx=(long)anchor.X*VillagePlugin.CellMillimetres-xx,dy=(long)anchor.Y*VillagePlugin.CellMillimetres-yy;
                        if(dx*dx+dy*dy<nearest) { nearest=dx*dx+dy*dy;condition.UsePointXMillimetres=xx;condition.UsePointYMillimetres=yy; }
                    }
                }
                p.Attributes["object.access"]=p.Get("object.purpose")=="house" ? "residents" : "public";
                w.Components.Store<VillageCondition>().Set(kv.Key,condition);
                if(p.Get("kind")=="character")
                {
                    inventory.Coins=20;inventory.Bread=2;
                    int speed=p.Get("static.job")=="심부름꾼" ? 1600 : int.Parse(p.Get("static.age"))>=55 ? 1200 : 1300+(int.Parse(p.Get("static.age"))%3)*100;
                    var gp=w.Components.Store<GridPosition>().Get(kv.Key);
                    w.Components.Store<PhysicalMotion>().Set(kv.Key,new PhysicalMotion { SpeedMillimetresPerSecond=speed,
                        PositionMillimetresX=(long)gp.Value.X*VillagePlugin.CellMillimetres,PositionMillimetresY=(long)gp.Value.Y*VillagePlugin.CellMillimetres });
                    p.Attributes["object.walk_speed_mps"]=(speed/1000m).ToString(CultureInfo.InvariantCulture);
                    p.Attributes["routine.period_seconds"]=p.Get("routine.period","360");
                    int.TryParse(p.Get("routine.phase"),out int phase);p.Attributes["routine.phase_seconds"]=(phase/19*7).ToString(CultureInfo.InvariantCulture);
                    if(p.Get("id").StartsWith("local:villager:",StringComparison.Ordinal))
                        p.Attributes["object.work_id"]=jobs[int.Parse(p.Get("id").Substring("local:villager:".Length))-1];
                }
                else
                {
                    inventory.Coins=100;
                    if(p.Get("kind")=="field" || p.Get("object.purpose")=="barn") inventory.Grain=40;
                    if(p.Get("kind")=="tree") inventory.Wood=10;
                    if(p.Get("object.purpose")=="inn") inventory.Bread=24;
                }
                w.Components.Store<VillageInventory>().Set(kv.Key,inventory);
            }
            foreach(var kv in w.Components.Store<ObjectProfile>().Ordered())
                if(kv.Value.Get("object.work_id").Length>0 && Find(host,kv.Value.Get("object.work_id"),out var work))
                {
                    var gp=w.Components.Store<GridPosition>().Get(work);var state=w.Components.Store<AgentState>().Get(kv.Key);
                    state.DestinationX=gp.Value.X;state.DestinationY=gp.Value.Y;
                }
        }
        public static bool Find(WorldHost host,string logicalId,out EntityId entity)
        {
            foreach(var kv in host.Live.World.Components.Store<ObjectProfile>().Ordered())
                if(kv.Value.Get("id")==logicalId) { entity=kv.Key;return true; }
            entity=default;return false;
        }
        public static CommandResult Submit(WorldHost host,EntityId actor,EntityId target,string action,bool player=false)
        {
            var w=host.Live.World;
            if(host.Mode!=WorldMode.Play) return CommandResult.Fail("interact",ErrorCodes.WorldInEditMode,"Play 모드에서 상호작용한다");
            if(!w.Entities.IsAlive(actor) || !w.Entities.IsAlive(target) || !w.Components.HasSchema("VillageCondition"))
                return CommandResult.Fail("interact",ErrorCodes.EntityNotFound,"마을 개체를 선택하세요");
            var state=w.Components.Store<AgentState>().Get(actor);var condition=w.Components.Store<VillageCondition>().Get(actor);
            var payload=new VillageInteraction { Actor=actor,Target=target,Action=action,ControlRevision=state.ControlRevision,
                RequestId="use:"+actor+":"+w.Tick+":"+condition.CompletedInteractions+":"+target+":"+action };
            if(player)
            {
                if(condition.PendingAction.Length>0 || condition.NextInteractionTick>w.Tick) return CommandResult.Fail("interact",VillageErrors.Busy,"진행 중인 행동과 대기시간이 끝난 뒤 시도하세요");
                var rule=VillagePlugin.EffectError(w,actor,target,action);
                if(rule.HasValue) return CommandResult.Fail("interact",rule.Value.Item1,rule.Value.Item2);
                if(w.Components.Store<Ownership>().TryGet(actor,out var owner) && owner.OwnerId!="player") return CommandResult.Fail("interact",ErrorCodes.PermissionDenied,"다른 주체의 개체다");
                if(!VillagePlugin.InRange(w,actor,target))
                    return CommandResult.Fail("interact",VillageErrors.OutOfRange,"접근 지점에서 2m 이내로 이동하세요");
                if(state.Controller=="story") return CommandResult.Fail("interact",ErrorCodes.PermissionDenied,"서사 제어 중이다");
                var user=new ActorRef(ActorKind.User,"player");var userScope=new ExecScope(user,"village-user");
                host.SubmitPlayCommand(new CommandEnvelope { CommandId="interaction-control:"+payload.RequestId,Type=EntityAgentPlugin.TransferControl,
                    Source=user,Payload=new AgentControlChange { Entity=actor,Controller="player",ControllerId="player",
                        LeaseUntilTick=w.Tick+VillagePlugin.DurationTicks(action)+VillagePlugin.TickRate*15 } },userScope);
                payload.ControlRevision++;
                return host.SubmitPlayCommand(new CommandEnvelope { CommandId=payload.RequestId,Type=VillagePlugin.Interact,Source=user,Payload=payload },userScope);
            }
            var scope=ExecScope.ForEntityAgent(state.LogicalId,actor,"village-agent");
            var descriptor=host.Live.Registry.Resolve(VillagePlugin.Interact)!;
            var error=descriptor.Validate(new CommandContext(w,host.Live.Events,scope),payload);
            if(error.HasValue) return CommandResult.Fail(payload.RequestId,error.Value.Code,error.Value.Message);
            return host.SubmitPlayCommand(new CommandEnvelope { CommandId=payload.RequestId,Type=VillagePlugin.Interact,Source=scope.Actor,Payload=payload },scope);
        }
        public static bool Autonomous(WorldHost host,EntityId actor,AgentObservation observation)
        {
            var w=host.Live.World;var c=w.Components.Store<VillageCondition>().Get(actor);
            if(c.PendingAction.Length>0 || c.NextInteractionTick>w.Tick || observation.Profile==null) return false;
            string desired=observation.RoutineGoal=="rest" ? observation.Profile.Get("object.home_id") : observation.RoutineGoal=="drink" ? "water:pond" : observation.RoutineGoal=="shop" ? "building:9" : observation.Profile.Get("object.work_id");
            if(c.Hunger>=50 && w.Components.Store<VillageInventory>().Get(actor).Bread>0)
                return Submit(host,actor,actor,"eat").Status==CommandStatus.Success;
            if(Find(host,desired,out var place) && VillagePlugin.InRange(w,actor,place))
            {
                string action=observation.RoutineGoal=="drink" ? "drink" : observation.RoutineGoal=="shop" ? "trade" : observation.RoutineGoal=="rest" ? "rest" : "work";
                if(action!="rest" || c.Energy<95) if(Submit(host,actor,place,action).Status==CommandStatus.Success) return true;
            }
            foreach(var other in observation.Nearby)
                if(w.Components.Store<ObjectProfile>().TryGet(other.Entity,out var profile) && profile.Get("kind")=="character"
                    && w.Components.Store<AgentState>().Get(other.Entity).Controller=="agent"
                    && VillagePlugin.InRange(w,actor,other.Entity))
                    if(Submit(host,actor,other.Entity,"greet").Status==CommandStatus.Success) return true;
            return false;
        }
    }
}
