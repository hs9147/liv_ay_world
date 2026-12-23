using System.Text.Json.Nodes;
using LivAy.World.AgentRuntime;
using LivAy.World.Kernel.Bootstrap;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.Simulation;
using LivAy.World.Kernel.Transactions;
using LivAy.World.Plugin.EntityAgent;
using LivAy.World.Plugin.StoryAdapter;
using LivAy.World.Plugin.Town;
using LivAy.World.Plugin.Village;
using LivAy.World.View.Headless;
using LivAy.World.View.Headless.Persistence;

namespace LivAy.World.Kernel.Tests;
public static partial class Program
{
    private static EntityId ObjectId(WorldHost host,string id)
    { True(VillageSimulation.Find(host,id,out var entity),"authored object exists: "+id);return entity; }
    private static void Place(WorldHost host,EntityId id,GridPos at)
    {
        var world=host.Live.World;world.Components.Store<GridPosition>().Get(id).Value=at;
        if(world.Components.Store<Movement>().TryGet(id,out var movement)) { movement.HasTarget=false;movement.AccumMilli=0; }
        if(world.Components.Store<PhysicalMotion>().TryGet(id,out var m))
        { m.PositionMillimetresX=(long)at.X*m.CellMillimetres;m.PositionMillimetresY=(long)at.Y*m.CellMillimetres;m.ProgressMillimetres=0;m.SegmentActive=false; }
        world.Components.Store<SpatialTransform>().Get(id).Position=new FxVec2(Fx.FromInt(at.X),Fx.FromInt(at.Y));
    }
    private static JsonSnapshotCodec VillageCodec()=>new JsonSnapshotCodec(new EntityAgentPlugin(),new StoryAdapterPlugin(),new TownPlugin(),new VillagePlugin());
    private static WorldHost RestoreVillage(LivAy.World.Kernel.WorldModel.WorldState world)=>new WorldHost(KernelBootstrap.CreateAround(world),new EntityAgentPlugin(),new StoryAdapterPlugin(),new TownPlugin(),new VillagePlugin());
    private static void MetricMotionTiming()
    {
        var h=AgentVillageScenario.CreateHost(town:true);var w=h.Live.World;var actor=AgentId(h,"guard");
        var motion=w.Components.Store<PhysicalMotion>().Get(actor);motion.SpeedMillimetresPerSecond=1500;
        var from=w.Components.Store<GridPosition>().Get(actor).Value;long start=motion.PositionMillimetresX;
        w.Components.Store<Movement>().Get(actor).Target=new GridPos(from.X+10,from.Y);w.Components.Store<Movement>().Get(actor).HasTarget=true;
        for(int i=0;i<150;i++) h.RunTick();
        Eq(15000L,motion.TravelledMillimetres,"1.5m/s travels exactly 15m in 10s");
        Eq(start+15000,motion.PositionMillimetresX,"continuous millimetre position");
        Eq(1000,motion.ProgressMillimetres,"mid-cell progress is authoritative");
        var codec=VillageCodec();var resumed=RestoreVillage(codec.Decode(codec.Encode(w)));
        for(int i=0;i<50;i++) { h.RunTick();resumed.RunTick(); }
        Eq(20000L,motion.TravelledMillimetres,"node transitions do not lose distance budget");
        True(!w.Components.Store<Movement>().Get(actor).HasTarget,"20m destination at 13.333 seconds");
        Eq(w.ComputeStateHash(),resumed.Live.World.ComputeStateHash(),"mid-step snapshot resumes exactly");
        var denied=AgentVillageScenario.CreateHost(false,town:true);var walker=AgentId(denied,"guard");
        Place(denied,walker,new GridPos(22,18));
        denied.Live.World.Components.Store<Movement>().Get(walker).Target=new GridPos(23,18);
        denied.Live.World.Components.Store<Movement>().Get(walker).HasTarget=true;
        denied.RunTick();Eq(0L,denied.Live.World.Components.Store<PhysicalMotion>().Get(walker).TravelledMillimetres,"closed gate is not traversable");
        var occupied=AgentVillageScenario.CreateHost(town:true);walker=AgentId(occupied,"guard");
        var gate=AgentId(occupied,"gate");var barrier=occupied.Live.World.Components.Store<AgentState>().Get(gate);
        Place(occupied,walker,new GridPos(23,18));barrier.ReservedBy=walker.ToString();barrier.ReservedUntilTick=1;
        for(int i=0;i<20;i++) occupied.RunTick();
        Eq("open",barrier.GetVisualState(occupied.Live.World.Tick),"gate holds open for the person in its opening");
        Place(occupied,walker,new GridPos(27,18));for(int i=0;i<20;i++) occupied.RunTick();
        Eq("closed",barrier.GetVisualState(occupied.Live.World.Tick),"gate closes after the opening clears");
    }
    private static void VillageInteractionRules()
    {
        var h=AgentVillageScenario.CreateHost(town:true);var w=h.Live.World;var actor=AgentId(h,"guard");var friend=AgentId(h,"resident");var inn=ObjectId(h,"building:9");
        Eq(VillageErrors.OutOfRange,VillageSimulation.Submit(h,actor,inn,"trade").ErrorCode,"far shop rejected using metres");
        var door=w.Components.Store<GridPosition>().Get(inn).Value;Place(h,actor,door);
        var motion=w.Components.Store<PhysicalMotion>().Get(actor);motion.PositionMillimetresX+=2100;
        Eq(VillageErrors.OutOfRange,VillageSimulation.Submit(h,actor,inn,"trade").ErrorCode,"coincident grid anchors cannot bypass physical range");
        Place(h,actor,door);
        var state=w.Components.Store<AgentState>().Get(actor);
        var spoof=new VillageInteraction { Actor=actor,Target=inn,Action="trade",RequestId="spoof",ControlRevision=state.ControlRevision };
        var scope=ExecScope.ForEntityAgent("resident",friend,"forged");
        var descriptor=h.Live.Registry.Resolve(VillagePlugin.Interact)!;
        True(descriptor.Validate(new CommandContext(w,h.Live.Events,scope),spoof).HasValue,"source cannot impersonate another body");
        var wallet=w.Components.Store<VillageInventory>().Get(actor);var shop=w.Components.Store<VillageInventory>().Get(inn);
        int coins=wallet.Coins,bread=wallet.Bread,stock=shop.Bread;
        Eq(CommandStatus.Success,VillageSimulation.Submit(h,actor,inn,"trade").Status,"nearby purchase accepted");h.RunTick();
        Eq(bread,wallet.Bread,"purchase effect waits for completion");
        True(CoreCommands.ValidateMoveTarget(w,actor,new GridPos(34,14)).HasValue,"movement locked during interaction");
        for(int i=0;i<VillagePlugin.DurationTicks("trade");i++) h.RunTick();
        Eq(coins-2,wallet.Coins,"buyer pays coins");Eq(bread+1,wallet.Bread,"buyer receives bread");Eq(stock-1,shop.Bread,"shop inventory decreases");
        True(VillageSimulation.Submit(h,actor,inn,"trade").Status!=CommandStatus.Success,"cooldown enforced");
        var social=AgentVillageScenario.CreateHost(town:true);var a=AgentId(social,"guard");var b=AgentId(social,"resident");
        Place(social,a,new GridPos(24,18));Place(social,b,new GridPos(25,18));
        var n=social.Live.World.Components.Store<NarrativeState>().Get(a);var other=social.Live.World.Components.Store<NarrativeState>().Get(b);int joy=n.Joy;
        Eq(CommandStatus.Success,VillageSimulation.Submit(social,a,b,"greet").Status,"greeting within 2m");
        for(int i=0;i<=VillagePlugin.DurationTicks("greet");i++) social.RunTick();
        Eq(joy+2,n.Joy,"greeting changes emotion");True(n.Relations.ContainsKey(other.CharacterId) && other.Relations.ContainsKey(n.CharacterId),"relationship updated in both directions");
        foreach(var action in new[] {"work","drink","rest","eat"})
        {
            var sample=AgentVillageScenario.CreateHost(town:true);var user=AgentId(sample,"guard");var world=sample.Live.World;
            var target=action=="work" ? ObjectId(sample,"field:grain") : action=="drink" ? ObjectId(sample,"water:pond") : action=="rest" ? ObjectId(sample,"building:6") : user;
            Place(sample,user,world.Components.Store<GridPosition>().Get(target).Value);
            var c=world.Components.Store<VillageCondition>().Get(user);c.Energy=50;c.Hunger=70;c.Thirst=70;
            Eq(CommandStatus.Success,VillageSimulation.Submit(sample,user,target,action).Status,action+" request");
            for(int i=0;i<=VillagePlugin.DurationTicks(action);i++) sample.RunTick();
            Eq("completed",c.LastResult,action+" completes");
            if(action=="work") Eq(1,world.Components.Store<VillageInventory>().Get(user).Grain,"harvest delivers finite grain");
            if(action=="drink") Eq(35,c.Thirst,"water lowers thirst");
            if(action=="rest") Eq(75,c.Energy,"rest restores energy");
            if(action=="eat") Eq(40,c.Hunger,"bread lowers hunger");
        }
    }
    private static void VillageInteractionReplay()
    {
        var h=AgentVillageScenario.CreateHost(town:true);var w=h.Live.World;var a=AgentId(h,"guard");var b=AgentId(h,"resident");var inn=ObjectId(h,"building:9");
        var at=w.Components.Store<GridPosition>().Get(inn).Value;Place(h,a,at);Place(h,b,at);
        var shop=w.Components.Store<VillageInventory>().Get(inn);shop.Bread=1;
        var ia=w.Components.Store<VillageInventory>().Get(a);var ib=w.Components.Store<VillageInventory>().Get(b);
        int totalCoins=shop.Coins+ia.Coins+ib.Coins,totalBread=shop.Bread+ia.Bread+ib.Bread;
        var initial=w.Clone();var hashes=new List<(long,ulong)>();
        VillageSimulation.Submit(h,a,inn,"trade");VillageSimulation.Submit(h,b,inn,"trade");
        WorldHost? resumed=null;
        for(int i=0;i<50;i++)
        {
            if(i==10) { var codec=VillageCodec();resumed=RestoreVillage(codec.Decode(codec.Encode(w))); }
            h.RunTick();if(resumed!=null) resumed.RunTick();hashes.Add((w.Tick,w.ComputeStateHash()));
        }
        Eq(w.ComputeStateHash(),resumed!.Live.World.ComputeStateHash(),"pending interaction snapshot resumes same effects");
        Eq(0,shop.Bread,"one last item sold exactly once");
        Eq(totalCoins,shop.Coins+ia.Coins+ib.Coins,"coin conservation under concurrent purchase");Eq(totalBread,shop.Bread+ia.Bread+ib.Bread,"bread conservation");
        Eq(1,w.Components.Store<VillageCondition>().Get(a).CompletedInteractions+w.Components.Store<VillageCondition>().Get(b).CompletedInteractions,"losing purchaser has no effect");
        string output=Path.Combine(Path.GetTempPath(),"livay-interactions-"+Guid.NewGuid().ToString("N"));
        try
        {
            SaveStore.Write(output,initial,h.Live.Bus.ExecutedLog,hashes,new[] {"agent","story","town","village"});
            True(SaveStore.Replay(output,new EntityAgentPlugin(),new StoryAdapterPlugin(),new TownPlugin(),new VillagePlugin()).Match,"timed effects and contention replay");
        }
        finally { if(Directory.Exists(output)) Directory.Delete(output,true); }
        var cancel=AgentVillageScenario.CreateHost(town:true);a=AgentId(cancel,"guard");inn=ObjectId(cancel,"building:9");
        Place(cancel,a,cancel.Live.World.Components.Store<GridPosition>().Get(inn).Value);
        VillageSimulation.Submit(cancel,a,inn,"trade");cancel.RunTick();cancel.Live.World.Components.Store<AgentState>().Get(a).ControlRevision++;
        for(int i=0;i<40;i++) cancel.RunTick();
        Eq(20,cancel.Live.World.Components.Store<VillageInventory>().Get(a).Coins,"control change cancels stale timed effect");
        var once=AgentVillageScenario.CreateHost(town:true);a=AgentId(once,"guard");inn=ObjectId(once,"building:9");
        Place(once,a,once.Live.World.Components.Store<GridPosition>().Get(inn).Value);
        var request=new VillageInteraction { Actor=a,Target=inn,Action="trade",RequestId="durable-duplicate",ControlRevision=0 };
        var source=ExecScope.ForEntityAgent("guard",a,"duplicate");
        for(int i=0;i<2;i++) once.SubmitPlayCommand(new CommandEnvelope { CommandId=request.RequestId,Type=VillagePlugin.Interact,Source=source.Actor,Payload=request },source);
        for(int i=0;i<120;i++) once.RunTick();
        once.SubmitPlayCommand(new CommandEnvelope { CommandId=request.RequestId,Type=VillagePlugin.Interact,Source=source.Actor,Payload=request },source);once.RunTick();
        Eq(18,once.Live.World.Components.Store<VillageInventory>().Get(a).Coins,"duplicate request never charges twice even after cooldown");
        Eq(1,once.Live.World.Components.Store<VillageCondition>().Get(a).CompletedInteractions,"duplicate request completes once");
        foreach(var portable in new LivAy.World.Kernel.Persistence.IPortable[] {new PhysicalMotion(),new VillageCondition(),new VillageInventory(),new VillageInteraction { Action="greet",RequestId="test" }})
        {
            var f=new SortedDictionary<string,string>();portable.WriteFields(f);var json=new JsonObject();foreach(var kv in f) json[kv.Key]=kv.Value;
            string name=portable is VillageInteraction ? "interaction" : portable.GetType().Name;
            var schema=Json.Schema.JsonSchema.FromFile(Path.Combine(FindRepoRoot(),"schemas/village",name+".schema.json"));
            True(schema.Evaluate(System.Text.Json.JsonDocument.Parse(json.ToJsonString()).RootElement).IsValid,"village portable contract "+name);
        }
    }
}
