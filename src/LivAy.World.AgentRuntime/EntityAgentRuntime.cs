using LivAy.World.Plugin.Town;
using LivAy.World.Plugin.Village;
using LivAy.World.Kernel.Simulation;
using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Bootstrap;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Transactions;
using LivAy.World.Plugin.EntityAgent;

namespace LivAy.World.AgentRuntime
{
    /// <summary>1개의 호스트에 연결한 공유 실행기. 판단의 가변 상태는 모두 AgentState에 저장한다.</summary>
    public sealed class EntityAgentRuntime : IDisposable
    {
        private readonly WorldHost _host;
        private readonly Dictionary<string, IAgentPolicy> _policies = new Dictionary<string, IAgentPolicy>(StringComparer.Ordinal);
        private readonly IAgentPolicy _default = new VillagePolicy();
        private readonly List<EntityId> _due = new List<EntityId>();
        private readonly Dictionary<(string, int, int), List<PerceivedEntity>> _index =
            new Dictionary<(string, int, int), List<PerceivedEntity>>();
        private readonly Dictionary<EntityId, PerceivedEntity> _entities = new Dictionary<EntityId, PerceivedEntity>();
        public const int MaxObservedEntities = 64;
        public int MaxDecisionsPerTick { get; }
        public int LastDecisions { get; private set; }
        public int PolicyFailures { get; private set; }
        private bool _disposed;

        public EntityAgentRuntime(WorldHost host, int maxDecisionsPerTick = 128)
        {
            if (maxDecisionsPerTick < 1) throw new ArgumentOutOfRangeException(nameof(maxDecisionsPerTick));
            _host = host; MaxDecisionsPerTick = maxDecisionsPerTick;
            bool installed = false;
            foreach (var p in host.Live.Plugins.Loaded) if (p.Id == "agent") installed = true;
            if (!installed) host.InstallPlugins(new EntityAgentPlugin());
            host.PreparingTick += Prepare;
        }

        public void SetPolicy(string logicalId, IAgentPolicy policy) => _policies[logicalId] = policy;

        private void Prepare(WorldHost host)
        {
            LastDecisions = 0; _due.Clear();
            var rt = host.Live; var states = rt.World.Components.Store<AgentState>();
            int registrations = 0;
            foreach (var entity in rt.World.Entities.OrderedAlive())
            {
                if (states.Has(entity)) continue;
                if (registrations >= MaxDecisionsPerTick) break;
                registrations++;
                // 정책을 저작하지 않은 기존 개체도 정체성을 가지며, 휴면으로 시작한다.
                var source = new ActorRef(ActorKind.System, "entity-agent-host");
                host.SubmitPlayCommand(new CommandEnvelope { CommandId = "register:" + entity,
                    Type = EntityAgentPlugin.RegisterAgent, Source = source,
                    Payload = new AgentRegistration { Entity = entity,
                        Profile = new AgentState { LogicalId = "entity:" + entity, Role = "dormant" } } },
                    new ExecScope(source, "entity-registration"));
            }
            foreach (var kv in states.Ordered())
            {
                var s = kv.Value;
                if (s.Controller != "agent" || s.Role == "dormant" || s.NextDecisionTick > rt.World.Tick) continue;
                if(rt.World.Components.HasSchema("VillageCondition") && rt.World.Components.Store<VillageCondition>().Get(kv.Key).PendingAction.Length>0) continue;
                if (s.Action == "MoveTo" && rt.World.Components.Store<Movement>().TryGet(kv.Key, out var movement)
                    && movement.HasTarget) continue;
                _due.Add(kv.Key);
            }
            _due.Sort((a, b) =>
            {
                var x = states.Get(a); var y = states.Get(b);
                int c = x.NextDecisionTick.CompareTo(y.NextDecisionTick);
                return c != 0 ? c : a.CompareTo(b);
            });
            if (_due.Count == 0) return;
            BuildIndex(rt);
            for (int i = 0; i < _due.Count && LastDecisions + registrations < MaxDecisionsPerTick; i++)
            {
                var id = _due[i]; var s = states.Get(id);
                AgentDecision decision;
                try
                {
                    var observation = Observe(rt, id);
                    if(rt.World.Components.HasSchema("VillageCondition") && VillageSimulation.Autonomous(host,id,observation)) { LastDecisions++;continue; }
                    decision = (_policies.TryGetValue(s.LogicalId, out var policy) ? policy : _default).Decide(observation);
                    if (decision == null) throw new InvalidOperationException("empty policy output");
                }
                catch (Exception)
                {
                    PolicyFailures++;
                    decision = new AgentDecision { Action = "Wait", Goal = s.Goal, Reason = "POLICY_FAILED" };
                }
                decision.Entity = id; decision.WorldId = rt.World.Meta.WorldId; decision.PolicyVersion = s.PolicyVersion;
                decision.Revision = s.DecisionRevision + 1; decision.ControlRevision = s.ControlRevision;
                decision.ObservedTick = rt.World.Tick; decision.ValidUntilTick = rt.World.Tick + 30;
                decision.DecisionId = rt.World.Meta.WorldId + ":" + s.LogicalId + ":" + decision.Revision;
                var port = new EntityActionPort(host, id, s.LogicalId);
                var submitted = port.Submit(decision);
                if (submitted.Status == LivAy.World.Kernel.Commands.CommandStatus.Rejected)
                {
                    PolicyFailures++;
                    var fallback = new AgentDecision { Entity = id, WorldId = decision.WorldId,
                        PolicyVersion = s.PolicyVersion, DecisionId = decision.DecisionId, Revision = decision.Revision,
                        ControlRevision = s.ControlRevision, ObservedTick = rt.World.Tick, ValidUntilTick = rt.World.Tick + 30,
                        Action = "Wait", Goal = "idle", Reason = "POLICY_FAILED" };
                    port.Submit(fallback);
                }
                LastDecisions++;
            }
        }

        private void BuildIndex(KernelRuntime rt)
        {
            _index.Clear(); _entities.Clear();
            var states = rt.World.Components.Store<AgentState>();
            foreach (var kv in rt.World.Components.Store<GridPosition>().Ordered())
            {
                var gp = kv.Value;
                var key = (gp.RegionId, gp.Value.X / 4, gp.Value.Y / 4);
                if (!_index.TryGetValue(key, out var list)) _index[key] = list = new List<PerceivedEntity>();
                var view = new PerceivedEntity { Entity = kv.Key, RegionId = gp.RegionId, Position = gp.Value };
                if (states.TryGet(kv.Key, out var s))
                { view.Role = s.Role; view.Outcome = s.LastOutcome; view.PublicRevision = s.OutcomeRevision; }
                list.Add(view);
                _entities[kv.Key] = view;
            }
        }

        private AgentObservation Observe(KernelRuntime rt, EntityId id)
        {
            var s = rt.World.Components.Store<AgentState>().Get(id);
            var gp = rt.World.Components.Store<GridPosition>().Get(id);
            var o = new AgentObservation { Entity = id, WorldId = rt.World.Meta.WorldId, Tick = rt.World.Tick,
                Self = (AgentState)s.Clone(), Position = gp.Value,MetricMovement=MetricSpace.Motion(rt.World,id)!=null,CellMillimetres=MetricSpace.Motion(rt.World,id)?.CellMillimetres ?? 1000 };
            if(rt.World.Components.HasSchema("ObjectProfile") && rt.World.Components.Store<ObjectProfile>().TryGet(id,out var profile))
            {
                o.Profile=(ObjectProfile)profile.Clone();
                if(s.Role=="resident" && s.Partner.Length==0)
                {
                    int.TryParse(profile.Get("routine.period"),out int period);period=Math.Max(60,Math.Min(3600,period));
                    int.TryParse(profile.Get("routine.phase"),out int phase);
                    if(int.TryParse(profile.Get("routine.period_seconds"),out int seconds))
                    { period=System.Math.Max(60,System.Math.Min(3600,seconds))*VillagePlugin.TickRate;int.TryParse(profile.Get("routine.phase_seconds"),out phase);phase*=VillagePlugin.TickRate; }
                    bool work=((rt.World.Tick+(long)phase)%period+period)%period<period/2;
                    o.RoutineDestination=work ? new LivAy.World.Kernel.Math.GridPos(s.DestinationX,s.DestinationY)
                        : new LivAy.World.Kernel.Math.GridPos(s.HomeX,s.HomeY);
                    o.RoutineGoal=work ? "work" : "rest";
                    if(rt.World.Components.HasSchema("VillageCondition"))
                    {
                        var condition=rt.World.Components.Store<VillageCondition>().Get(id);
                        string need=condition.Thirst>=40 ? "water:pond" : condition.Hunger>=50 && rt.World.Components.Store<VillageInventory>().Get(id).Bread==0 ? "building:9" : condition.Energy<35 ? profile.Get("object.home_id") : "";
                        if(need.Length>0 && VillageSimulation.Find(_host,need,out var facility))
                        { o.RoutineDestination=rt.World.Components.Store<GridPosition>().Get(facility).Value;o.RoutineGoal=condition.Thirst>=40 ? "drink" : condition.Energy<35 ? "rest" : "shop"; }
                    }
                    var path=LivAy.World.Kernel.Spatial.GridPathfinder.FindPath(rt.World.GetRegion(gp.RegionId),gp.Value,o.RoutineDestination);
                    if(path.Found && (path.Path.Count>1 || (MetricSpace.Motion(rt.World,id)?.ProgressMillimetres ?? 0)>0)) { o.HasRoutineStep=true;o.RoutineStep=o.MetricMovement ? o.RoutineDestination : path.Path[1]; }
                }
            }
            int radius = System.Math.Min(32, System.Math.Max(0, s.SenseRadius));
            bool hasPartner = EntityId.TryParse(s.Partner, out var partner);
            if (hasPartner && _entities.TryGetValue(partner, out var known)
                && known.RegionId == gp.RegionId && (o.MetricMovement ? MetricSpace.InRange(rt.World,id,partner,radius*o.CellMillimetres) : known.Position.ManhattanTo(gp.Value) <= radius))
                o.Nearby.Add(CopyView(known));
            for (int x = System.Math.Max(0, gp.Value.X - radius) / 4;
                x <= (gp.Value.X + radius) / 4 && o.Nearby.Count < MaxObservedEntities; x++)
                for (int y = System.Math.Max(0, gp.Value.Y - radius) / 4;
                    y <= (gp.Value.Y + radius) / 4 && o.Nearby.Count < MaxObservedEntities; y++)
                    if (_index.TryGetValue((gp.RegionId, x, y), out var list))
                        foreach (var neighbor in list)
                        {
                            if (o.Nearby.Count >= MaxObservedEntities) break;
                            if (neighbor.Entity != id && (!hasPartner || neighbor.Entity != partner)
                                && (o.MetricMovement ? MetricSpace.InRange(rt.World,id,neighbor.Entity,radius*o.CellMillimetres) : gp.Value.ManhattanTo(neighbor.Position) <= radius))
                                o.Nearby.Add(CopyView(neighbor));
                        }
            if(o.MetricMovement) foreach(var neighbor in o.Nearby) neighbor.DistanceSquaredMillimetres=MetricSpace.DistanceSquared(rt.World,id,neighbor.Entity);
            o.Nearby.Sort((a, b) => a.Entity.CompareTo(b.Entity));
            foreach (var m in rt.World.Components.Store<AgentInbox>().Get(id).Messages)
                if (m.DeliveryTick <= rt.World.Tick && m.ExpiresAtTick > rt.World.Tick) o.Messages.Add(m.Copy());
            return o;
        }

        private static PerceivedEntity CopyView(PerceivedEntity e) => new PerceivedEntity
        { Entity = e.Entity, RegionId = e.RegionId, Position = e.Position, Role = e.Role,
            Outcome = e.Outcome, PublicRevision = e.PublicRevision };

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true; _host.PreparingTick -= Prepare; _index.Clear(); _entities.Clear();
        }
    }
}
