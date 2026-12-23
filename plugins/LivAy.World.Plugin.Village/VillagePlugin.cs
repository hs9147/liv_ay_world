using System;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Plugins;
using LivAy.World.Kernel.Simulation;
using LivAy.World.Kernel.WorldModel;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Plugin.EntityAgent;
using LivAy.World.Plugin.StoryAdapter;
using LivAy.World.Plugin.Town;

namespace LivAy.World.Plugin.Village
{
    public static class VillageErrors
    {
        public const string OutOfRange="VILLAGE_OUT_OF_RANGE",Busy="VILLAGE_BUSY",Unavailable="VILLAGE_UNAVAILABLE";
    }
    public sealed class VillagePlugin : IWorldPlugin
    {
        public const string Interact="village.interact";
        public const int TickRate=15,CellMillimetres=2000,ReachMillimetres=2000;
        public PluginManifest Manifest { get; }=new PluginManifest {
            Id="village",Version="0.1.0",RuntimeVersion="1.x",Dependencies={"agent","story","town"},
            SupportedSpatialModes={SpatialMode.Grid2D},Permissions={PluginPermission.WorldRead,PluginPermission.WorldWrite,PluginPermission.EventEmit}
        };
        public void Register(IPluginRegistrar r)
        {
            r.AddComponent<PhysicalMotion>();r.AddComponent<VillageCondition>();r.AddComponent<VillageInventory>();
            r.AddSystem(new VillageSystem());
            r.AddCommand(new CommandDescriptor(Interact,Validate,Start,requiredPermissions:new[] {PluginPermission.WorldWrite,PluginPermission.EventEmit},
                payloadType:typeof(VillageInteraction),allowEntityAgent:true));
        }
        public static long DistanceSquared(WorldState world,EntityId actor,EntityId target)
        {
            if(MetricSpace.DistanceSquared(world,actor,target)==long.MaxValue) return long.MaxValue;
            if(MetricSpace.Motion(world,target)!=null) return MetricSpace.DistanceSquared(world,actor,target);
            var motion=MetricSpace.Motion(world,actor);var gp=world.Components.Store<GridPosition>().Get(actor);
            var point=world.Components.Store<VillageCondition>().Get(target);
            long dx=(motion?.PositionMillimetresX ?? (long)gp.Value.X*CellMillimetres)-point.UsePointXMillimetres;
            long dy=(motion?.PositionMillimetresY ?? (long)gp.Value.Y*CellMillimetres)-point.UsePointYMillimetres;
            return dx*dx+dy*dy;
        }
        public static bool InRange(WorldState world,EntityId actor,EntityId target)=>DistanceSquared(world,actor,target)<=(long)ReachMillimetres*ReachMillimetres;
        public static int DurationTicks(string action)=>TickRate*(action=="rest" ? 10 : action=="work" ? 5 : action=="drink" || action=="eat" ? 3 : action=="passage" ? 1 : 2);
        private static (string,string)? Validate(CommandContext ctx,object payload)
        {
            if(!(payload is VillageInteraction p) || string.IsNullOrEmpty(p.RequestId) || p.RequestId.Length>160)
                return (ErrorCodes.InvalidArgs,"interaction request required");
            var w=ctx.World;
            if(!w.Entities.IsAlive(p.Actor) || !w.Entities.IsAlive(p.Target)) return (ErrorCodes.EntityNotFound,"interaction body missing");
            if(!w.Components.Store<AgentState>().TryGet(p.Actor,out var control) || !w.Components.Store<ObjectProfile>().TryGet(p.Actor,out var profile)
                || profile.Get("kind")!="character") return (ErrorCodes.PermissionDenied,"actor is not a character");
            if(!ctx.Scope.IsReplay)
            {
                if(p.ControlRevision!=control.ControlRevision) return (ErrorCodes.PermissionDenied,"control changed");
                if(ctx.Scope.Actor.Kind==ActorKind.EntityAgent)
                { if(ctx.Scope.Actor.Id!=control.LogicalId || control.Controller!="agent") return (ErrorCodes.PermissionDenied,"agent control required"); }
                else if(ctx.Scope.Actor.Kind!=ActorKind.User || !control.AllowsUser(ctx.Scope.Actor)) return (ErrorCodes.PermissionDenied,"player control required");
            }
            var condition=w.Components.Store<VillageCondition>().Get(p.Actor);
            if(condition.LastRequest==p.RequestId) return condition.LastFingerprint==p.Fingerprint() ? null : (ErrorCodes.InvalidArgs,"request id reused");
            if(condition.PendingAction.Length>0 || condition.NextInteractionTick>w.Tick) return (VillageErrors.Busy,"interaction cooldown or busy");
            if(p.Action=="greet" && w.Components.Store<VillageCondition>().TryGet(p.Target,out var other)
                && (other.PendingAction.Length>0 || other.NextInteractionTick>w.Tick)) return (VillageErrors.Busy,"target busy");
            var targetProfile=w.Components.Store<ObjectProfile>().Get(p.Target);
            if(targetProfile.Get("kind")=="building" && int.TryParse(targetProfile.Get("object.capacity"),out int capacity))
            {
                int users=0;foreach(var active in w.Components.Store<VillageCondition>().Ordered())
                    if(active.Value.PendingTarget==p.Target.ToString() && active.Value.PendingAction.Length>0 && active.Value.BusyUntilTick>w.Tick) users++;
                if(users>=capacity) return (VillageErrors.Busy,"facility capacity reached");
            }
            return EffectError(w,p.Actor,p.Target,p.Action);
        }
        public static (string,string)? EffectError(WorldState w,EntityId actor,EntityId target,string action)
        {
            if(!w.Entities.IsAlive(actor) || !w.Entities.IsAlive(target)) return (ErrorCodes.EntityNotFound,"interaction body disappeared");
            if(!InRange(w,actor,target)) return (VillageErrors.OutOfRange,"접근 지점에서 2m 이내로 이동하세요");
            var profiles=w.Components.Store<ObjectProfile>();
            if(!profiles.TryGet(target,out var p) || !w.Components.Store<VillageInventory>().TryGet(actor,out var a)
                || !w.Components.Store<VillageInventory>().TryGet(target,out var b)) return (ErrorCodes.MissingComponent,"village profile/inventory missing");
            string kind=p.Get("kind");var condition=w.Components.Store<VillageCondition>().Get(actor);
            var person=profiles.Get(actor);
            if(action=="rest" && p.Get("object.purpose")=="house" && person.Get("object.home_id")!=p.Get("id") && p.Get("object.owner_id")!=person.Get("id"))
                return (ErrorCodes.PermissionDenied,"거주하는 집에서 쉴 수 있다");
            if(action=="work" && kind=="building" && p.Get("object.owner_id")!="community" && person.Get("object.work_id")!=p.Get("id") && p.Get("object.owner_id")!=person.Get("id"))
                return (ErrorCodes.PermissionDenied,"등록된 일터에서 작업할 수 있다");
            switch(action)
            {
                case "greet":
                    if(actor==target || w.Components.Store<AgentState>().Get(target).Controller=="story" || kind!="character" || !w.Components.Store<NarrativeState>().Has(actor) || !w.Components.Store<NarrativeState>().Has(target))
                        return (ErrorCodes.InvalidArgs,"two different characters required");
                    break;
                case "work":
                    if(kind!="field" && kind!="tree" && kind!="building") return (ErrorCodes.InvalidArgs,"work target required");
                    if(condition.Energy<5 || (kind=="field" && b.Grain<1) || (kind=="tree" && b.Wood<1)) return (VillageErrors.Unavailable,"energy or resource exhausted");
                    break;
                case "rest":if(kind!="building") return (ErrorCodes.InvalidArgs,"rest at a facility");break;
                case "drink":if(kind!="water") return (ErrorCodes.InvalidArgs,"water source required");break;
                case "eat":if(actor!=target || a.Bread<1) return (VillageErrors.Unavailable,"bread required");break;
                case "trade":
                    if(kind!="building" || (p.Get("object.purpose")!="inn" && p.Get("object.purpose")!="barn")) return (ErrorCodes.InvalidArgs,"shop required");
                    bool bread=p.Get("object.purpose")=="inn";
                    if(a.Coins<(bread ? 2 : 1) || (bread ? b.Bread : b.Grain)<1) return (VillageErrors.Unavailable,"stock or coins insufficient");
                    break;
                case "passage":
                    if(kind!="gate" || w.Components.Store<AgentInbox>().Get(target).Messages.Count>=AgentInbox.Capacity) return (VillageErrors.Unavailable,"gate unavailable");break;
                default:return (ErrorCodes.InvalidArgs,"unsupported interaction");
            }
            return null;
        }
        private static void Start(CommandContext ctx,object payload,CommandResult result)
        {
            var p=(VillageInteraction)payload;var w=ctx.World;var c=w.Components.Store<VillageCondition>().Get(p.Actor);
            if(c.LastRequest==p.RequestId) return;
            c.LastRequest=p.RequestId;c.LastFingerprint=p.Fingerprint();c.PendingControlRevision=p.ControlRevision;c.PendingAction=p.Action;c.PendingTarget=p.Target.ToString();
            c.BusyUntilTick=w.Tick+DurationTicks(p.Action);c.NextInteractionTick=c.BusyUntilTick+TickRate*5;c.LastResult="in_progress";
            if(w.Components.Store<Movement>().TryGet(p.Actor,out var movement)) movement.HasTarget=false;
            if(p.Action=="greet")
            {
                var receiver=w.Components.Store<VillageCondition>().Get(p.Target);receiver.PendingAction="greet_receiver";
                receiver.PendingTarget=p.Actor.ToString();receiver.PendingControlRevision=w.Components.Store<AgentState>().Get(p.Target).ControlRevision;receiver.BusyUntilTick=c.BusyUntilTick;receiver.NextInteractionTick=c.NextInteractionTick;
                if(w.Components.Store<Movement>().TryGet(p.Target,out var m)) m.HasTarget=false;
            }
            ctx.Events.Emit(LivAy.World.Kernel.Events.CoreEvents.PropertyChanged,p.Actor);
            ctx.Events.Emit(LivAy.World.Kernel.Events.CoreEvents.PropertyChanged,p.Target);
            ctx.Events.EmitWithData("village.INTERACTION_STARTED",p.Actor,("target",p.Target.ToString()),("action",p.Action));
        }
        internal static void Complete(SimContext ctx,EntityId actor,VillageCondition c)
        {
            var w=ctx.World;string action=c.PendingAction;EntityId.TryParse(c.PendingTarget,out var target);
            var error=c.PendingControlRevision!=w.Components.Store<AgentState>().Get(actor).ControlRevision
                ? (ValueTuple<string,string>?)(ErrorCodes.PermissionDenied,"control changed during interaction") : EffectError(w,actor,target,action);
            if(action=="greet" && (!w.Entities.IsAlive(target) || !w.Components.Store<VillageCondition>().TryGet(target,out var partner)
                || partner.PendingAction!="greet_receiver" || partner.PendingControlRevision!=w.Components.Store<AgentState>().Get(target).ControlRevision))
                error=(ErrorCodes.PermissionDenied,"greeting participant unavailable");
            if(error.HasValue) c.LastResult=error.Value.Item1;
            else
            {
                var a=w.Components.Store<VillageInventory>().Get(actor);var b=w.Components.Store<VillageInventory>().Get(target);
                var profile=w.Components.Store<ObjectProfile>().Get(target);
                switch(action)
                {
                    case "greet":
                        var x=w.Components.Store<NarrativeState>().Get(actor);var y=w.Components.Store<NarrativeState>().Get(target);
                        Improve(x,y.CharacterId);Improve(y,x.CharacterId);x.Joy=NarrativeState.Clamp(x.Joy+2);y.Joy=NarrativeState.Clamp(y.Joy+2);
                        break;
                    case "work":
                        if(profile.Get("kind")=="field") { b.Grain--;a.Grain++; }
                        else if(profile.Get("kind")=="tree") { b.Wood--;a.Wood++; }
                        a.ServiceCount++;b.ServiceCount++;c.Energy=System.Math.Max(0,c.Energy-5);c.Hunger=System.Math.Min(100,c.Hunger+2);break;
                    case "rest":c.Energy=System.Math.Min(100,c.Energy+25);break;
                    case "drink":c.Thirst=System.Math.Max(0,c.Thirst-35);break;
                    case "eat":a.Bread--;c.Hunger=System.Math.Max(0,c.Hunger-30);break;
                    case "trade":
                        bool bread=profile.Get("object.purpose")=="inn";int cost=bread ? 2 : 1;a.Coins-=cost;b.Coins+=cost;
                        if(bread) { b.Bread--;a.Bread++; } else { b.Grain--;a.Grain++; }break;
                    case "passage":
                        w.Components.Store<AgentInbox>().Get(target).Messages.Add(new AgentMessage { Id=c.LastRequest,Sender=actor.ToString(),Kind="pass.request",DeliveryTick=w.Tick+1,ExpiresAtTick=w.Tick+TickRate*5 });break;
                }
                c.CompletedInteractions++;c.LastResult="completed";
                ctx.Events.EmitWithData("village.INTERACTION_COMPLETED",actor,("target",target.ToString()),("action",action));
            }
            if(action=="greet" && w.Entities.IsAlive(target) && w.Components.Store<VillageCondition>().TryGet(target,out var receiver)
                && receiver.PendingAction=="greet_receiver" && receiver.PendingTarget==actor.ToString())
            { receiver.PendingAction="";receiver.PendingTarget="";receiver.LastAction="greet";receiver.LastResult=c.LastResult;if(c.LastResult=="completed") receiver.CompletedInteractions++; }
            c.LastAction=action;c.PendingAction="";c.PendingTarget="";
            ctx.Events.Emit(LivAy.World.Kernel.Events.CoreEvents.PropertyChanged,actor);
            if(w.Entities.IsAlive(target)) ctx.Events.Emit(LivAy.World.Kernel.Events.CoreEvents.PropertyChanged,target);
        }
        private static void Improve(NarrativeState source,string other)
        { source.Relations.TryGetValue(other,out var r);r.Affection=NarrativeState.Clamp(r.Affection+1);r.Trust=NarrativeState.Clamp(r.Trust+1);source.Relations[other]=r; }
    }
    public sealed class VillageSystem : ISystem
    {
        public string Id=>"village.activity";
        public void Update(SimContext ctx)
        {
            var w=ctx.World;
            foreach(var kv in w.Components.Store<VillageCondition>().Ordered())
            {
                var c=kv.Value;
                if(c.PendingAction.Length>0 && (c.BusyUntilTick<=w.Tick || c.PendingControlRevision!=w.Components.Store<AgentState>().Get(kv.Key).ControlRevision))
                {
                    if(c.PendingAction!="greet_receiver") VillagePlugin.Complete(ctx,kv.Key,c);
                    else if(!EntityId.TryParse(c.PendingTarget,out var sender) || !w.Entities.IsAlive(sender)
                        || w.Components.Store<VillageCondition>().Get(sender).PendingAction!="greet") { c.PendingAction="";c.PendingTarget=""; }
                }
                if(w.Components.Store<PhysicalMotion>().TryGet(kv.Key,out var motion))
                {
                    if(w.Tick-c.LastVitalTick>=VillagePlugin.TickRate*60)
                    { c.LastVitalTick=w.Tick;c.Hunger=System.Math.Min(100,c.Hunger+1);c.Thirst=System.Math.Min(100,c.Thirst+2); }
                    long tired=(motion.TravelledMillimetres-c.FatigueDistanceMillimetres)/10000;
                    if(tired>0) { c.Energy=System.Math.Max(0,c.Energy-(int)tired);c.FatigueDistanceMillimetres+=tired*10000; }
                }
            }
        }
    }
}
