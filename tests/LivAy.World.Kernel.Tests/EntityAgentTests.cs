using LivAy.World.Plugin.Town;
using System.Text.Json.Nodes;
using LivAy.World.AgentRuntime;
using LivAy.World.Kernel.Bootstrap;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.Transactions;
using LivAy.World.Plugin.EntityAgent;
using LivAy.World.View.Headless;
using LivAy.World.View.Headless.Persistence;

namespace LivAy.World.Kernel.Tests;

public static partial class Program
{
    private static EntityId AgentId(WorldHost host, string logicalId) => host.Live.World.Components.Store<AgentState>()
        .Ordered().Single(kv => kv.Value.LogicalId == logicalId).Key;
    private static AgentState Agent(WorldHost host, string id) => host.Live.World.Components.Store<AgentState>().Get(AgentId(host, id));
    private static AgentDecision Decision(WorldHost host, string logicalId, string action = "Wait")
    {
        var s = Agent(host, logicalId);
        return new AgentDecision { Entity = AgentId(host, logicalId), WorldId = host.Live.World.Meta.WorldId,
            DecisionId = logicalId + ":" + (s.DecisionRevision + 1), Revision = s.DecisionRevision + 1,
            ControlRevision = s.ControlRevision, ObservedTick = host.Live.World.Tick,
            ValidUntilTick = host.Live.World.Tick + 30, Action = action, Goal = "test" };
    }
    private static CommandResult ApplyDecision(WorldHost host, AgentDecision d, ExecScope? scope = null) =>
        host.Live.Bus.Execute(new CommandEnvelope { CommandId = d.DecisionId, Type = EntityAgentPlugin.ApplyDecision,
            Source = new ActorRef(ActorKind.EntityAgent, Agent(host, host.Live.World.Components.Store<AgentState>().Get(d.Entity).LogicalId).LogicalId),
            Payload = d }, scope ?? ExecScope.ForEntityAgent(host.Live.World.Components.Store<AgentState>().Get(d.Entity).LogicalId, d.Entity, "test"));

    private static void TownPopulationProfiles()
    {
        var h=AgentVillageScenario.CreateHost(town:true);var w=h.Live.World;
        Eq(TownPopulation.EntityCount,w.Entities.AliveCount,"every town object is an entity");
        var profiles=w.Components.Store<ObjectProfile>();
        Eq(TownPopulation.EntityCount,profiles.Ordered().Count(),"all objects have individual profiles");
        Eq(TownPopulation.CharacterCount,profiles.Ordered().Count(p=>p.Value.Get("kind")=="character"),"18 authored people");
        var ids=new HashSet<string>();var names=new HashSet<string>();var initialPositions=new Dictionary<EntityId,GridPos>();
        var profileSchema=Json.Schema.JsonSchema.FromFile(Path.Combine(FindRepoRoot(),"schemas/town/ObjectProfile.schema.json"));
        foreach(var kv in profiles.Ordered())
        {
            True(ids.Add(kv.Value.Get("id")),"unique stable object id");
            var fields=new SortedDictionary<string,string>();kv.Value.WriteFields(fields);
            var json=new JsonObject();foreach(var f in fields) json[f.Key]=f.Value;
            True(profileSchema.Evaluate(System.Text.Json.JsonDocument.Parse(json.ToJsonString()).RootElement).IsValid,"profile matches contract");
            if(kv.Value.Get("kind")!="character") continue;
            True(names.Add(kv.Value.Get("static.name")),"individual names");
            foreach(var field in new[] {"static.personality","static.speech_style","static.job","behavioral.goals","behavioral.values","behavioral.abilities","object.home_id"})
                True(kv.Value.Get(field).Length>0,"Liv-Ay public field "+field);
            var n=w.Components.Store<LivAy.World.Plugin.StoryAdapter.NarrativeState>().Get(kv.Key);
            Eq(kv.Value.Get("static.character_id"),n.CharacterId,"same character identity in profile and story state");
            True(n.Relations.Count>0 && n.Joy>=0 && n.Joy<=100,"bounded emotions and relationships");
            initialPositions[kv.Key]=w.Components.Store<GridPosition>().Get(kv.Key).Value;
        }
        foreach(var kv in profiles.Ordered())
        {
            string owner=kv.Value.Get("object.owner_id");if(owner.Length>0 && owner!="community") True(ids.Contains(owner),"resolved resource owner");
            string home=kv.Value.Get("object.home_id");if(home.Length>0) True(ids.Contains(home),"resolved household");
        }
        var actor=AgentId(h,"local:villager:1");var profile=profiles.Get(actor);
        ulong before=w.ComputeStateHash();var clone=(ObjectProfile)profile.Clone();clone.Attributes["static.name"]="changed";
        Eq(before,w.ComputeStateHash(),"profile clone cannot mutate live attributes");
        profile.Attributes["static.secret"]="private author note";
        var projected=LivAy.World.Kernel.View.ViewProjector.Entity(w,actor)!;
        True(!projected.Properties.ContainsKey("static.secret"),"secrets never projected to View");
        projected.Properties["static.name"]="view only";
        True(profile.Get("static.name")!="view only","View properties detached from world");
        profile.Attributes.Remove("static.secret");
        var codec=new JsonSnapshotCodec(new EntityAgentPlugin(),new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin(),new TownPlugin(),new LivAy.World.Plugin.Village.VillagePlugin());
        var snapshot=codec.Decode(codec.Encode(w));
        Eq(w.ComputeStateHash(),snapshot.ComputeStateHash(),"all profiles and narrative state survive snapshot");
        var initial=w.Clone();var hashes=new List<(long,ulong)>();
        var moved=new HashSet<EntityId>();
        using(var runtime=new EntityAgentRuntime(h))
        {
            for(int i=0;i<600;i++)
            {
                h.RunTick();hashes.Add((w.Tick,w.ComputeStateHash()));
                foreach(var original in initialPositions)
                    if(w.Components.Store<GridPosition>().Get(original.Key).Value!=original.Value) moved.Add(original.Key);
            }
            Eq(0,runtime.PolicyFailures,"all individual routines produce valid decisions");
        }
        foreach(var original in initialPositions)
        {
            var state=w.Components.Store<AgentState>().Get(original.Key);
            if(new GridPos(state.DestinationX,state.DestinationY)!=original.Value)
                True(moved.Contains(original.Key),"commuting residents move during the simulation");
            else True(w.Components.Store<LivAy.World.Plugin.Village.VillageInventory>().Get(original.Key).ServiceCount>0,"home-based worker performs work");
        }
        foreach(var kv in w.Components.Store<GridPosition>().Ordered()) True(!w.GetRegion(kv.Value.RegionId).IsBlocked(kv.Value.Value),"no character or metadata anchor on blocked tile");
        var fresh=AgentVillageScenario.CreateHost(town:true);
        using(var runtime=new EntityAgentRuntime(fresh)) for(int i=0;i<600;i++) fresh.RunTick();
        Eq(w.ComputeStateHash(),fresh.Live.World.ComputeStateHash(),"population generation and schedules deterministic");
        string output=Path.Combine(Path.GetTempPath(),"livay-population-"+Guid.NewGuid().ToString("N"));
        try
        {
            SaveStore.Write(output,initial,h.Live.Bus.ExecutedLog,hashes,new[] {"agent","story","town","village"});
            True(SaveStore.Replay(output,new EntityAgentPlugin(),new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin(),new TownPlugin(),new LivAy.World.Plugin.Village.VillagePlugin()).Match,"all individual routines replay without policy execution");
        }
        finally { if(Directory.Exists(output)) Directory.Delete(output,true); }
    }

    private static void TownNavigation()
    {
        var host=AgentVillageScenario.CreateHost(town:true);
        var initial=host.Live.World.Clone();
        var region=host.Live.World.GetRegion("main");
        Eq(48,region.Width,"town width"); Eq(36,region.Height,"town height");
        var start=new GridPos(24,18);
        var reached=new HashSet<GridPos> { start }; var queue=new Queue<GridPos>(); queue.Enqueue(start);
        while(queue.Count>0)
        {
            var p=queue.Dequeue();
            foreach(var next in new[] {new GridPos(p.X+1,p.Y),new GridPos(p.X-1,p.Y),new GridPos(p.X,p.Y+1),new GridPos(p.X,p.Y-1)})
                if(region.InBounds(next) && !region.IsBlocked(next) && reached.Add(next)) queue.Enqueue(next);
        }
        for(int y=0;y<region.Height;y++) for(int x=0;x<region.Width;x++)
            if(!region.IsBlocked(new GridPos(x,y))) True(reached.Contains(new GridPos(x,y)),"all walkable town cells connected");
        foreach(var b in TownLayout.Buildings)
        {
            True(region.IsBlocked(new GridPos(b.X,b.Y)),"building footprint blocks movement");
            True(reached.Contains(new GridPos(b.X+b.Width/2,b.Y-1)),"building front reachable");
        }
        var hashes=new List<(long,ulong)>();
        using var runtime=new EntityAgentRuntime(host);
        using var navigation=new PlayerNavigation(host);
        void Tick()
        {
            host.RunTick();hashes.Add((host.Live.World.Tick,host.Live.World.ComputeStateHash()));
            foreach(var gp in host.Live.World.Components.Store<GridPosition>().Ordered())
                True(!region.IsBlocked(gp.Value.Value),"no actor enters scenery collision: "+gp.Key+" "+gp.Value.Value);
        }
        for(int i=0;i<600;i++) Tick();
        Eq("arrived",Agent(host,"resident").Goal,"town resident still completes passage");
        Eq("GRANTED",Agent(host,"gate").LastOutcome,"town gate still decides");
        var guard=AgentId(host,"guard");
        for(int wait=0;wait<100 && host.Live.World.Components.Store<LivAy.World.Plugin.Village.VillageCondition>().Get(guard).PendingAction.Length>0;wait++) Tick();
        var revision=Agent(host,"guard").ControlRevision;
        True(navigation.Navigate(guard,new GridPos(10,6)).Status!=CommandStatus.Success,"building destination rejected");
        Eq(revision,Agent(host,"guard").ControlRevision,"bad destination does not acquire control");
        var destination=new GridPos(42,30);
        Eq(CommandStatus.Success,navigation.Navigate(guard,destination).Status,"town route accepted");
        for(int i=0;i<3000 && host.Live.World.Components.Store<GridPosition>().Get(guard).Value!=destination;i++) Tick();
        Eq(destination,host.Live.World.Components.Store<GridPosition>().Get(guard).Value,"guard walks around buildings to far quarter");
        navigation.Navigate(guard,new GridPos(19,15));
        navigation.Navigate(guard,destination); // 현재 칸 클릭으로 취소한 뒤에도 재지정할 수 있다.
        destination=new GridPos(42,10);
        navigation.Navigate(guard,destination); // 같은 Tick의 재클릭은 마지막 목적지로 간다.
        for(int i=0;i<3000 && host.Live.World.Components.Store<GridPosition>().Get(guard).Value!=destination;i++) Tick();
        Eq(destination,host.Live.World.Components.Store<GridPosition>().Get(guard).Value,"rapid retarget keeps the newest route");
        host.EnterEditMode();
        Eq(ErrorCodes.WorldInEditMode,navigation.Navigate(guard,start).ErrorCode,"Edit mode refuses movement");
        host.EnterPlayMode();
        string output=Path.Combine(Path.GetTempPath(),"livay-town-"+Guid.NewGuid().ToString("N"));
        try
        {
            SaveStore.Write(output,initial,host.Live.Bus.ExecutedLog,hashes,new[] {"agent","story","town","village"});
            var replay=SaveStore.Replay(output,new EntityAgentPlugin(),new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin(),new TownPlugin(),new LivAy.World.Plugin.Village.VillagePlugin());
            True(replay.Match,"town navigation replays without planner");
        }
        finally { if(Directory.Exists(output)) Directory.Delete(output,true); }
    }

    private static void EntityAgentsVillage()
    {
        var host = AgentVillageScenario.CreateHost();
        using (var runtime = new EntityAgentRuntime(host))
            for (int i = 0; i < 60; i++) host.RunTick();
        Eq("arrived", Agent(host, "resident").Goal, "resident completes independent goal");
        Eq("f0dc7547d9452567",host.Live.World.ComputeStateHash().ToString("x16"),"legacy agent world hashes preserved without town profile plugin");
        Eq("GRANTED", Agent(host, "gate").LastOutcome, "gate decides passage");
        True(Agent(host, "guard").DecisionRevision > 2, "guard keeps patrolling");
        True(Agent(host, "guard").Goal.StartsWith("patrol_"), "guard has own goal");

        var denied = AgentVillageScenario.CreateHost(false);
        int alerts = 0, denials = 0;
        denied.Live.Events.Published += e =>
        {
            if (e.GetData("reason") == "GATE_ALERT") alerts++;
            if (e.Type == "agent.PASSAGE_DECIDED" && e.GetData("outcome") == "DENIED") denials++;
        };
        using (var runtime = new EntityAgentRuntime(denied))
            for (int i = 0; i < 60; i++) denied.RunTick();
        Eq("DENIED", Agent(denied, "gate").LastOutcome, "gate rejects under its own policy");
        True(Agent(denied, "resident").Goal != "arrived", "denied resident does not cross");
        True(alerts > 0, "guard observes public gate incident");
        True(alerts <= denials, "idle gate decisions do not generate new incidents");
    }

    private static void EntityAgentsPermissions()
    {
        var h = AgentVillageScenario.CreateHost();
        var guard = AgentId(h, "guard"); var resident = AgentId(h, "resident");
        var d = Decision(h, "resident");
        Eq(ErrorCodes.PermissionDenied, ApplyDecision(h, d, ExecScope.ForEntityAgent("resident", guard, "x")).ErrorCode,
            "scope cannot control another body");
        var scope = ExecScope.ForEntityAgent("guard", guard, "x");
        var player = new ActorRef(ActorKind.User, "player");
        Eq(ErrorCodes.PermissionDenied, h.Live.Bus.Execute(new CommandEnvelope { CommandId = "no-lease",
            Type = CoreCommands.MoveEntity, Source = player, Payload = new MoveEntityPayload { Entity = guard, Target = new GridPos(2, 1) } },
            new ExecScope(player, "test")).ErrorCode, "player cannot overwrite autonomous movement without lease");
        var core = new CommandEnvelope { CommandId = "escape", Type = CoreCommands.SetGlobal,
            Source = scope.Actor, Payload = new SetGlobalPayload { Key = "x", Value = "bad" } };
        Eq(ErrorCodes.PermissionDenied, h.Live.Bus.Execute(core, scope).ErrorCode, "core writes blocked");
        var forged = new CommandEnvelope { CommandId = "forged", Type = EntityAgentPlugin.ApplyDecision,
            Source = new ActorRef(ActorKind.EntityAgent, "resident"), Payload = d };
        Eq(ErrorCodes.PermissionDenied, h.Live.Bus.Execute(forged, scope).ErrorCode, "Source spoof blocked");
        var unbound = new ExecScope(new ActorRef(ActorKind.EntityAgent, "resident"), "unbound");
        Eq(ErrorCodes.PermissionDenied, h.Live.Bus.Execute(forged, unbound).ErrorCode, "unbound scope blocked");
        d = Decision(h, "resident", "MoveTo"); d.X = 4; d.Y = 4;
        new EntityActionPort(h, resident, "resident").Submit(d);
        var user = new ExecScope(new ActorRef(ActorKind.User, "player"), "control");
        h.Live.Bus.Execute(new CommandEnvelope { CommandId = "lease", Type = EntityAgentPlugin.TransferControl,
            Source = user.Actor, Payload = new AgentControlChange { Entity = resident, Controller = "player", LeaseUntilTick = 3 } }, user);
        h.RunTick();
        Eq(AgentErrors.ControlDenied, h.Live.Simulator.LastTickResults[0].ErrorCode, "recheck control after enqueue");
        h.RunTick(); h.RunTick();
        Eq("agent", Agent(h, "resident").Controller, "lease returns control");
        Eq(2L, Agent(h, "resident").ControlRevision, "both transitions invalidate decisions");
    }

    private static void EntityAgentsLifetime()
    {
        var h = AgentVillageScenario.CreateHost();
        var d = Decision(h, "guard");
        Eq(CommandStatus.Success, ApplyDecision(h, d).Status, "accept");
        ulong accepted = h.Live.World.ComputeStateHash();
        Eq(CommandStatus.Success, ApplyDecision(h, d.Copy()).Status, "same request returns success");
        Eq(accepted, h.Live.World.ComputeStateHash(), "duplicate has no effect");
        var changed = d.Copy(); changed.Goal = "changed";
        Eq(ErrorCodes.InvalidArgs, ApplyDecision(h, changed).ErrorCode, "id content conflict");
        var logged = (AgentDecision)h.Live.Bus.ExecutedLog[0].Payload;
        d.Reason = "changed_after_accept";
        True(logged.Reason != d.Reason, "accepted payload snapshot is immutable from caller");
        var expired = Decision(h, "guard"); expired.ValidUntilTick = -1;
        Eq(AgentErrors.StaleDecision, ApplyDecision(h, expired).ErrorCode, "expired response rejected");

        var id = AgentId(h, "guard"); var oldPort = new EntityActionPort(h, id, "guard");
        var pending = Decision(h, "guard");
        h.EnterEditMode(); var tx = h.Begin().Tx!;
        True(h.Commit(tx).Committed, "commit with agent state"); h.EnterPlayMode();
        Eq(AgentErrors.StaleDecision, oldPort.Submit(pending).ErrorCode, "old epoch rejected");
        var oldBodyPort = new EntityActionPort(h, id, "guard");
        h.Live.World.Components.RemoveAll(id); h.Live.World.Entities.Destroy(id);
        var replacement = AgentVillageScenario.AddAgent(h, "replacement", "guard", new GridPos(1, 1), new GridPos(2, 1));
        Eq(id.Index, replacement.Index, "slot reused");
        True(id.Generation != replacement.Generation, "generation changes");
        Eq(AgentErrors.StaleDecision, oldBodyPort.Submit(pending).ErrorCode, "old generation rejected");
    }

    private sealed class BrokenAgentPolicy : IAgentPolicy
    { public AgentDecision Decide(AgentObservation o) => throw new InvalidOperationException("fixture failure"); }
    private sealed class InvalidAgentPolicy : IAgentPolicy
    { public AgentDecision Decide(AgentObservation o) => new AgentDecision { Action = "invented_action" }; }
    private sealed class RecordingAgentPolicy : IAgentPolicy
    {
        public AgentObservation? Last;
        public AgentDecision Decide(AgentObservation o) { Last = o; o.Self.Memory = "cannot mutate world"; return new AgentDecision(); }
    }
    private static void EntityAgentsIsolation()
    {
        var h = AgentVillageScenario.CreateHost();
        using (var runtime = new EntityAgentRuntime(h))
        {
            runtime.SetPolicy("guard", new BrokenAgentPolicy());
            runtime.SetPolicy("gate", new InvalidAgentPolicy());
            h.RunTick();
            True(Agent(h, "gate").FailureCount > 0, "invalid output falls back rather than blocking scheduler");
            runtime.SetPolicy("gate", new VillagePolicy());
            for (int i = 0; i < 50; i++) h.RunTick();
            True(runtime.PolicyFailures > 0 && Agent(h, "guard").FailureCount > 0, "isolated failure recorded");
            Eq("arrived", Agent(h, "resident").Goal, "other agent still succeeds");
        }
        var bounded = AgentVillageScenario.CreateHost();
        var capture = new RecordingAgentPolicy();
        Agent(bounded, "guard").SenseRadius = 1;
        using (var runtime = new EntityAgentRuntime(bounded, 1))
        {
            runtime.SetPolicy("guard", capture);
            for (int i = 0; i < 6; i++) { bounded.RunTick(); True(runtime.LastDecisions <= 1, "budget"); }
            True(capture.Last != null && capture.Last.Nearby.Count == 0, "no out-of-range entities exposed");
            True(Agent(bounded, "guard").Memory != "cannot mutate world", "projection copy protects self state");
            True(Agent(bounded, "gate").DecisionRevision > 0 && Agent(bounded, "resident").DecisionRevision > 0, "no starvation");
        }
    }

    private static void EntityAgentsRegistration()
    {
        var host = CreateHost(); var initial = host.Live.World.Clone();
        var source = new ActorRef(ActorKind.Test, "author");
        var entity = host.Live.Bus.Execute(new CommandEnvelope { CommandId = "new-body", Type = CoreCommands.SpawnEntity,
            Source = source, Payload = new SpawnEntityPayload { RegionId = "main", Pos = new GridPos(1, 1),
                Components = { new Lifetime { RemainingTicks = 3 } } } }, new ExecScope(source, "author")).CreatedEntities[0];
        var hashes = new List<(long, ulong)>();
        using (var runtime = new EntityAgentRuntime(host))
        {
            host.RunTick(); hashes.Add((1, host.Live.World.ComputeStateHash()));
            Eq("dormant", host.Live.World.Components.Store<AgentState>().Get(entity).Role, "unconfigured entity is individually registered");
            host.RunTick(); hashes.Add((2, host.Live.World.ComputeStateHash()));
            host.RunTick(); hashes.Add((3, host.Live.World.ComputeStateHash()));
            True(!host.Live.World.Components.Store<AgentState>().Has(entity), "body expiration removes agent");
        }
        string dir = Path.Combine(Path.GetTempPath(), "livay-enroll-" + Guid.NewGuid().ToString("N"));
        try
        {
            SaveStore.Write(dir, initial, host.Live.Bus.ExecutedLog, hashes, new[] { "agent" });
            True(SaveStore.Replay(dir, new EntityAgentPlugin()).Match, "automatic enrollment is replayable input");
        }
        finally { Directory.Delete(dir, true); }
    }

    private static void EntityAgentsMessages()
    {
        var h = AgentVillageScenario.CreateHost();
        var w = h.Live.World; var resident = AgentId(h, "resident"); var gate = AgentId(h, "gate");
        w.Components.Store<GridPosition>().Get(resident).Value = new GridPos(4, 4);
        var d = Decision(h, "resident", "SendMessage"); d.Target = gate.ToString(); d.MessageKind = "pass.request";
        Eq(CommandStatus.Success, ApplyDecision(h, d).Status, "message accepted");
        var inbox = w.Components.Store<AgentInbox>().Get(gate);
        Eq(1L, inbox.Messages[0].DeliveryTick, "delivery deferred one tick");
        var reply = Decision(h, "gate", "Interact"); reply.Target = resident.ToString(); reply.ConsumeMessageId = inbox.Messages[0].Id;
        Eq(AgentErrors.StaleDecision, ApplyDecision(h, reply).ErrorCode, "cannot consume before delivery");
        h.RunTick(); reply = Decision(h, "gate", "Interact"); reply.Target = resident.ToString(); reply.ConsumeMessageId = inbox.Messages[0].Id;
        Eq(CommandStatus.Success, ApplyDecision(h, reply).Status, "delivered request answered");
        Eq(resident.ToString(), Agent(h, "gate").ReservedBy, "reservation owner");
        var other = AgentVillageScenario.AddAgent(h, "other", "resident", new GridPos(5, 3), new GridPos(8, 3));
        var request2 = Decision(h, "other", "SendMessage"); request2.Target = gate.ToString(); request2.MessageKind = "pass.request";
        ApplyDecision(h, request2); h.RunTick();
        reply = Decision(h, "gate", "Interact"); reply.Target = other.ToString(); reply.ConsumeMessageId = inbox.Messages[0].Id;
        Eq(CommandStatus.Success, ApplyDecision(h, reply).Status, "competing request decided");
        Eq("DENIED", Agent(h, "gate").LastOutcome, "one resource has one reservation");
        Eq(resident.ToString(), Agent(h, "gate").ReservedBy, "first reservation preserved");
        while (inbox.Messages.Count < AgentInbox.Capacity) inbox.Messages.Add(new AgentMessage { Id = "full" + inbox.Messages.Count, ExpiresAtTick = 100 });
        var full = Decision(h, "resident", "SendMessage"); full.Target = gate.ToString(); full.MessageKind = "pass.request";
        Eq(AgentErrors.InboxFull, ApplyDecision(h, full).ErrorCode, "bounded inbox rejects without mutation");
    }

    private static void EntityAgentsPersistence()
    {
        var h = AgentVillageScenario.CreateHost(); var initial = h.Live.World.Clone();
        var hashes = new List<(long, ulong)>();
        using (var runtime = new EntityAgentRuntime(h))
            for (int i = 0; i < 35; i++) { h.RunTick(); hashes.Add((h.Live.World.Tick, h.Live.World.ComputeStateHash())); }
        var codec = new JsonSnapshotCodec(new EntityAgentPlugin());
        var restoredWorld = codec.Decode(codec.Encode(h.Live.World));
        Eq(h.Live.World.ComputeStateHash(), restoredWorld.ComputeStateHash(), "all agent/inbox fields roundtrip");
        var restored = new WorldHost(KernelBootstrap.CreateAround(restoredWorld), new EntityAgentPlugin());
        using (var a = new EntityAgentRuntime(h))
        using (var b = new EntityAgentRuntime(restored))
            for (int i = 0; i < 10; i++) { h.RunTick(); restored.RunTick(); Eq(h.Live.World.ComputeStateHash(), restored.Live.World.ComputeStateHash(), "continued world equality"); hashes.Add((h.Live.World.Tick, h.Live.World.ComputeStateHash())); }
        string dir = Path.Combine(Path.GetTempPath(), "livay-agent-" + Guid.NewGuid().ToString("N"));
        try
        {
            SaveStore.Write(dir, initial, h.Live.Bus.ExecutedLog.Concat(h.Live.Bus.ExecutedLog)
                .Concat(h.Live.Bus.ExecutedLog).ToList(), hashes, new[] { "agent" });
            SaveStore.Write(dir, initial, h.Live.Bus.ExecutedLog, hashes, new[] { "agent" });
            Eq(h.Live.Bus.ExecutedLog.Count, SaveStore.ReadCommandLog(dir, h.Live.Registry).Count,
                "shorter overwrite removes old tail segments");
            var replay = SaveStore.Replay(dir, new EntityAgentPlugin());
            True(replay.Match, $"agent replay divergence {replay.DivergedAtTick}: {replay.SetupError}");
            Eq(45, replay.CheckpointsCompared, "every tick checked without running policy");
        }
        finally { Directory.Delete(dir, true); }
    }

    private static void EntityAgentsPhasedReplay()
    {
        var h = AgentVillageScenario.CreateHost(); var initial = h.Live.World.Clone();
        var d = Decision(h, "guard", "MoveTo"); d.X = 4; d.Y = 1;
        new EntityActionPort(h, d.Entity, "guard").Submit(d); h.RunTick();
        Eq(new GridPos(2, 1), h.Live.World.Components.Store<GridPosition>().Get(d.Entity).Value, "pre-system move affects same tick");
        var source = new ActorRef(ActorKind.Test, "post");
        h.Live.Bus.Execute(new CommandEnvelope { CommandId = "post", Type = CoreCommands.MoveEntity, Source = source,
            Payload = new MoveEntityPayload { Entity = d.Entity, Target = new GridPos(3, 2) } }, new ExecScope(source, "post"));
        var hashes = new List<(long, ulong)> { (h.Live.World.Tick, h.Live.World.ComputeStateHash()) };
        h.RunTick(); hashes.Add((h.Live.World.Tick, h.Live.World.ComputeStateHash()));
        string dir = Path.Combine(Path.GetTempPath(), "livay-phases-" + Guid.NewGuid().ToString("N"));
        try
        {
            SaveStore.Write(dir, initial, h.Live.Bus.ExecutedLog, hashes, new[] { "agent" });
            True(SaveStore.Replay(dir, new EntityAgentPlugin()).Match, "mixed phases replay");
            var array = (JsonArray)JsonNode.Parse(CommandLogCodec.Encode(h.Live.Bus.ExecutedLog))!;
            foreach (var node in array) { var c = (JsonObject)node!; c.Remove("phase"); c.Remove("ordinal"); c.Remove("logVersion"); }
            True(CommandLogCodec.Decode(System.Text.Encoding.UTF8.GetBytes(array.ToJsonString()), h.Live.Registry)
                .All(c => c.Phase == CommandPhase.PostSystems), "v1 defaults to legacy post-system ordering");
        }
        finally { Directory.Delete(dir, true); }
    }

    private static void EntityAgentsEventObservation()
    {
        var h = AgentVillageScenario.CreateHost(); int observed = 0; bool complete = true;
        h.Live.Events.Published += e => { observed++; complete &= e.GetData("regionId") == "main" && e.HasPos; };
        for (int i = 0; i < 2050; i++) h.Live.Events.EmitWithPositionData("test", AgentId(h, "guard"), i, 0, "regionId", "main");
        Eq(2050, observed, "sink sees all events before ring overwrites");
        True(complete, "payload complete at publication");
        Eq(1024, h.Live.World.Events.Count, "debug ring remains bounded");
        h.Live.Events.Published += _ => throw new InvalidOperationException("broken observer");
        int afterFailure = 0;
        h.Live.Events.Published += _ => afterFailure++;
        h.Live.Events.Emit("probe");
        Eq(1, h.Live.Events.ObserverFailures, "observer failure diagnosed without aborting world");
        Eq(1, afterFailure, "remaining observers still receive event");
    }

    private static void EntityAgentsSchemas()
    {
        var state = new AgentState { LogicalId = "test" };
        var inbox = new AgentInbox();
        inbox.Messages.Add(new AgentMessage { Id = "m1", Sender = "e1g0", Kind = "alert", DeliveryTick = 1, ExpiresAtTick = 2 });
        foreach (var (name, portable) in new (string, LivAy.World.Kernel.Persistence.IPortable)[]
        { ("AgentState", state), ("AgentInbox", inbox), ("decision", new AgentDecision()) })
        {
            var fields = new SortedDictionary<string, string>(); portable.WriteFields(fields);
            var json = new JsonObject(); foreach (var f in fields) json[f.Key] = f.Value;
            var schema = Json.Schema.JsonSchema.FromFile(Path.Combine(FindRepoRoot(), "schemas/entity-agent", name + ".schema.json"));
            True(schema.Evaluate(System.Text.Json.JsonDocument.Parse(json.ToJsonString()).RootElement).IsValid,
                name + " wire schema matches serialized fields");
            json["invented"] = "unknown";
            True(!schema.Evaluate(System.Text.Json.JsonDocument.Parse(json.ToJsonString()).RootElement).IsValid,
                name + " rejects unknown fields");
        }
    }

    private static void EntityModelVisualProjection()
    {
        var h = AgentVillageScenario.CreateHost();
        var gate = AgentId(h, "gate"); var resident = AgentId(h, "resident");
        Eq("closed", LivAy.World.Kernel.View.ViewProjector.Entity(h.Live.World, gate)!.VisualState, "initial model state");
        h.Live.World.Components.Store<GridPosition>().Get(resident).Value = new GridPos(4, 4);
        var request = Decision(h, "resident", "SendMessage"); request.Target = gate.ToString(); request.MessageKind = "pass.request";
        ApplyDecision(h, request); h.RunTick();
        var reply = Decision(h, "gate", "Interact"); reply.Target = resident.ToString();
        reply.ConsumeMessageId = h.Live.World.Components.Store<AgentInbox>().Get(gate).Messages[0].Id;
        ApplyDecision(h, reply);
        ulong before = h.Live.World.ComputeStateHash();
        Eq("open", LivAy.World.Kernel.View.ViewProjector.Entity(h.Live.World, gate)!.VisualState, "grant projects open state");
        Eq(before, h.Live.World.ComputeStateHash(), "presentation query cannot change authoritative state");
        h.Live.Simulator.RunTicks(8);
        Eq("closed", LivAy.World.Kernel.View.ViewProjector.Entity(h.Live.World, gate)!.VisualState, "expired reservation closes model");
        True(h.Live.World.Events.All().Any(e => e.Type == "PROPERTY_CHANGED" && e.Source == gate), "view notified of appearance change");
    }
}
