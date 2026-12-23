using System;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.Plugins;
using LivAy.World.Kernel.Simulation;
using LivAy.World.Kernel.Validation;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.Plugin.EntityAgent
{
    public sealed class EntityAgentPlugin : IWorldPlugin
    {
        public const string ApplyDecision = "agent.apply_decision";
        public const string TransferControl = "agent.transfer_control";
        public const string RegisterAgent = "agent.register";
        public PluginManifest Manifest { get; } = new PluginManifest
        {
            Id = "agent", Version = "0.1.0", RuntimeVersion = "1.x",
            SupportedSpatialModes = { SpatialMode.Grid2D },
            Permissions = { PluginPermission.WorldRead, PluginPermission.WorldWrite, PluginPermission.EventEmit },
        };

        public void Register(IPluginRegistrar r)
        {
            r.AddComponent<AgentState>(); r.AddComponent<AgentInbox>();
            r.AddSystem(new AgentLifecycleSystem());
            r.AddValidator(new AgentValidator());
            var permissions = new[] { PluginPermission.WorldWrite, PluginPermission.EventEmit };
            r.AddCommand(new CommandDescriptor(ApplyDecision, ValidateDecision, ExecuteDecision,
                requiredPermissions: permissions, payloadType: typeof(AgentDecision), allowEntityAgent: true));
            r.AddCommand(new CommandDescriptor(TransferControl, ValidateControl, ExecuteControl,
                requiredPermissions: permissions, payloadType: typeof(AgentControlChange)));
            r.AddCommand(new CommandDescriptor(RegisterAgent, ValidateRegistration, (ctx, payload, result) =>
            {
                var p = (AgentRegistration)payload;
                ctx.World.Components.Store<AgentState>().Set(p.Entity, (AgentState)p.Profile.Clone());
                ctx.World.Components.Store<AgentInbox>().Set(p.Entity, new AgentInbox());
                ctx.Events.Emit("agent.REGISTERED", p.Entity);
            }, requiredPermissions: permissions, payloadType: typeof(AgentRegistration)));
        }

        private static (string, string)? ValidateRegistration(CommandContext ctx, object payload)
        {
            if (!(payload is AgentRegistration p) || !ctx.World.Entities.IsAlive(p.Entity))
                return (ErrorCodes.EntityNotFound, "registration body not found");
            var states = ctx.World.Components.Store<AgentState>();
            if (states.Has(p.Entity)) return (ErrorCodes.InvalidArgs, "body already registered");
            if (!AgentValidator.ValidProfile(p.Profile)) return (ErrorCodes.InvalidArgs, "invalid agent profile");
            foreach (var kv in states.Ordered())
                if (kv.Value.LogicalId == p.Profile.LogicalId) return (ErrorCodes.InvalidArgs, "duplicate agent identity");
            return null;
        }

        private static (string, string)? ValidateDecision(CommandContext ctx, object payload)
        {
            if (!(payload is AgentDecision d)) return (ErrorCodes.InvalidArgs, "AgentDecision required");
            var w = ctx.World;
            if (!w.Entities.IsAlive(d.Entity)) return (ErrorCodes.EntityNotFound, "agent body no longer alive");
            if (!w.Components.Store<AgentState>().TryGet(d.Entity, out var s)
                || !w.Components.Store<AgentInbox>().TryGet(d.Entity, out var inbox))
                return (ErrorCodes.MissingComponent, "AgentState/AgentInbox required");
            if (d.WorldId != w.Meta.WorldId || d.PolicyVersion != s.PolicyVersion)
                return (AgentErrors.StaleDecision, "world/policy changed");
            if (!ctx.Scope.IsReplay && (ctx.Scope.Actor.Kind != ActorKind.EntityAgent
                || ctx.Scope.Actor.Id != s.LogicalId))
                return (ErrorCodes.PermissionDenied, "agent identity mismatch");
            if (d.DecisionId == null || d.Goal == null || d.Reason == null || d.MessageKind == null
                || d.ConsumeMessageId == null || d.Target == null)
                return (ErrorCodes.InvalidArgs, "null decision field");
            if (d.DecisionId.Length == 0 || d.DecisionId.Length > 160 || d.Goal.Length > 64
                || d.Reason.Length > 64 || d.MessageKind.Length > 32)
                return (ErrorCodes.InvalidArgs, "bounded decision fields required");
            if (d.DecisionId == s.LastDecisionId && d.Revision == s.DecisionRevision)
                return d.Fingerprint() == s.LastFingerprint ? null
                    : (ErrorCodes.InvalidArgs, "decision id reused with different content");
            if (s.Controller != "agent" || d.ControlRevision != s.ControlRevision)
                return (AgentErrors.ControlDenied, "agent does not control this body");
            if (d.Revision != s.DecisionRevision + 1 || d.ObservedTick > w.Tick
                || d.ValidUntilTick < w.Tick || d.ValidUntilTick - d.ObservedTick > 60
                || d.ObservedTick < s.LastDecisionTick)
                return (AgentErrors.StaleDecision, "decision revision/time expired");
            if (d.ConsumeMessageId.Length != 0 && !inbox.Messages.Exists(m => m.Id == d.ConsumeMessageId
                && m.DeliveryTick <= w.Tick && m.ExpiresAtTick > w.Tick))
                return (AgentErrors.StaleDecision, "message no longer available");
            if (d.Action == "Wait") return null;
            if (d.Action == "MoveTo")
                return CoreCommands.ValidateMoveTarget(w, d.Entity, new GridPos(d.X, d.Y));
            if (d.Action != "SendMessage" && d.Action != "Interact")
                return (ErrorCodes.InvalidArgs, "unsupported action");
            if (!EntityId.TryParse(d.Target, out var target) || !w.Entities.IsAlive(target))
                return (ErrorCodes.EntityNotFound, "message/interaction target missing");
            if (!w.Components.Store<AgentInbox>().TryGet(target, out var receiver)
                || !w.Components.Store<AgentState>().TryGet(target, out _))
                return (ErrorCodes.MissingComponent, "target is not an agent");
            var positions = w.Components.Store<GridPosition>();
            if (!positions.TryGet(d.Entity, out var a) || !positions.TryGet(target, out var b)
                || a.RegionId != b.RegionId || (MetricSpace.Motion(w,d.Entity)!=null || MetricSpace.Motion(w,target)!=null ? !MetricSpace.InRange(w,d.Entity,target,s.SenseRadius*MetricSpace.CellMillimetres(w)) : a.Value.ManhattanTo(b.Value) > s.SenseRadius))
                return (AgentErrors.OutOfRange, "target outside perception range");
            if (receiver.Messages.Count >= AgentInbox.Capacity)
                return (AgentErrors.InboxFull, "receiver inbox is full");
            if (d.Action == "SendMessage")
            {
                if (d.MessageKind != "pass.request" && d.MessageKind != "alert")
                    return (ErrorCodes.InvalidArgs, "message kind not allowed");
                if (d.MessageKind == "pass.request" && (MetricSpace.Motion(w,d.Entity)!=null || MetricSpace.Motion(w,target)!=null ? !MetricSpace.InRange(w,d.Entity,target,MetricSpace.CellMillimetres(w)) : a.Value.ManhattanTo(b.Value) > 1))
                    return (AgentErrors.OutOfRange, "approach gate before requesting passage");
            }
            else
            {
                if (s.Role != "gate" || !inbox.Messages.Exists(m => m.Id == d.ConsumeMessageId
                    && m.Sender == d.Target && m.Kind == "pass.request" && m.DeliveryTick <= w.Tick
                    && m.ExpiresAtTick > w.Tick) || (MetricSpace.Motion(w,d.Entity)!=null || MetricSpace.Motion(w,target)!=null ? !MetricSpace.InRange(w,d.Entity,target,MetricSpace.CellMillimetres(w)) : a.Value.ManhattanTo(b.Value) > 1))
                    return (ErrorCodes.InvalidArgs, "gate may only answer an adjacent delivered request");
            }
            return null;
        }

        private static void ExecuteDecision(CommandContext ctx, object payload, CommandResult result)
        {
            var d = (AgentDecision)payload;
            var w = ctx.World; var s = w.Components.Store<AgentState>().Get(d.Entity);
            if (d.DecisionId == s.LastDecisionId) return; // durable idempotency
            var inbox = w.Components.Store<AgentInbox>().Get(d.Entity);
            if (d.ConsumeMessageId.Length != 0) inbox.Messages.RemoveAll(m => m.Id == d.ConsumeMessageId);
            s.DecisionRevision = d.Revision; s.LastDecisionId = d.DecisionId; s.LastFingerprint = d.Fingerprint();
            s.LastDecisionTick = w.Tick; s.NextDecisionTick = w.Tick + s.DecisionInterval;
            if (s.Goal != d.Goal || d.Action != "Wait")
                s.ActionDeadlineTick = w.Tick + (d.Goal == "await_passage" ? 15 : 60);
            s.Goal = d.Goal; s.Reason = d.Reason; s.Action = d.Action; s.Memory = d.Reason;
            s.LastObservedRevision = d.ObservedRevision;
            if (d.Reason == "POLICY_FAILED") s.FailureCount++;
            if (d.Action == "MoveTo")
            {
                if(MetricSpace.Motion(w,d.Entity)!=null) s.ActionDeadlineTick=w.Tick+MetricSpace.TravelTicks(w,d.Entity,new GridPos(d.X,d.Y));
                CoreCommands.ApplyMoveTarget(w, d.Entity, new GridPos(d.X, d.Y));
            }
            else if (d.Action == "Wait")
            {
                if (w.Components.Store<Movement>().TryGet(d.Entity, out var movement))
                { movement.HasTarget = false; movement.AccumMilli = 0; }
            }
            else
            {
                EntityId.TryParse(d.Target, out var target);
                string kind = d.MessageKind;
                if (d.Action == "Interact")
                {
                    bool occupied=EntityId.TryParse(s.ReservedBy,out var occupant) && w.Entities.IsAlive(occupant)
                        && MetricSpace.Motion(w,occupant)!=null && MetricSpace.InRange(w,d.Entity,occupant,MetricSpace.CellMillimetres(w));
                    bool grant = s.GateAllowsPassage && ((s.ReservedUntilTick <= w.Tick && !occupied) || s.ReservedBy == d.Target);
                    kind = grant ? "pass.granted" : "pass.denied";
                    s.LastOutcome = grant ? "GRANTED" : "DENIED";
                    s.OutcomeRevision++;
                    if (grant) { s.ReservedBy = d.Target; s.ReservedUntilTick = w.Tick + (MetricSpace.Motion(w,target)?.TickRate*5 ?? 8); }
                    ctx.Events.EmitWithData("agent.PASSAGE_DECIDED", d.Entity,
                        ("target", d.Target), ("outcome", s.LastOutcome));
                    ctx.Events.Emit(LivAy.World.Kernel.Events.CoreEvents.PropertyChanged, d.Entity);
                }
                w.Components.Store<AgentInbox>().Get(target).Messages.Add(new AgentMessage
                {
                    Id = w.Meta.WorldId + ":" + d.Entity + ":" + d.Revision + ":message",
                    Sender = d.Entity.ToString(), Kind = kind,
                    DeliveryTick = w.Tick + 1, ExpiresAtTick = w.Tick + 30,
                });
                ctx.Events.EmitWithData("agent.MESSAGE_SENT", d.Entity, ("target", d.Target), ("kind", kind));
            }
            ctx.Events.EmitWithData("agent.DECIDED", d.Entity, ("goal", d.Goal), ("reason", d.Reason));
        }

        private static (string, string)? ValidateControl(CommandContext ctx, object payload)
        {
            if (!(payload is AgentControlChange p) || (p.Controller != "agent" && p.Controller != "player"
                && p.Controller != "story" && p.Controller != "disabled"))
                return (ErrorCodes.InvalidArgs, "invalid controller");
            if (!ctx.World.Entities.IsAlive(p.Entity) || !ctx.World.Components.Store<AgentState>().Has(p.Entity))
                return (ErrorCodes.EntityNotFound, "agent not found");
            if (!ctx.Scope.IsReplay && ctx.Scope.Actor.Kind == ActorKind.User)
            {
                if (p.Controller != "player" || p.ControllerId != ctx.Scope.Actor.Id)
                    return (ErrorCodes.PermissionDenied, "users may only request their own player lease");
                if (ctx.World.Components.Store<Ownership>().TryGet(p.Entity, out var owner)
                    && owner.OwnerId.Length != 0 && owner.OwnerId != ctx.Scope.Actor.Id)
                    return (ErrorCodes.PermissionDenied, "body belongs to another user");
                if (ctx.World.Components.Store<AgentState>().Get(p.Entity).Controller == "story")
                    return (AgentErrors.ControlDenied, "story lease must finish before player control");
            }
            if (p.Controller != "agent" && p.Controller != "disabled" && p.LeaseUntilTick <= ctx.World.Tick)
                return (ErrorCodes.InvalidArgs, "player/story lease must expire in the future");
            return null;
        }

        private static void ExecuteControl(CommandContext ctx, object payload, CommandResult result)
        {
            var p = (AgentControlChange)payload; var s = ctx.World.Components.Store<AgentState>().Get(p.Entity);
            s.Controller = p.Controller; s.LeaseUntilTick = p.LeaseUntilTick; s.ControlRevision++;
            s.ControllerId = p.ControllerId;
            s.Action = "Wait"; s.NextDecisionTick = ctx.World.Tick;
            if (ctx.World.Components.Store<Movement>().TryGet(p.Entity, out var m))
            { m.HasTarget = false; m.AccumMilli = 0; }
            ctx.Events.Emit("agent.CONTROL_CHANGED", p.Entity);
        }
    }

    public sealed class AgentLifecycleSystem : ISystem
    {
        public string Id => "agent.lifecycle";
        public void Update(SimContext ctx)
        {
            var movements = ctx.World.Components.Store<Movement>();
            foreach (var kv in ctx.World.Components.Store<AgentState>().Ordered())
            {
                var s = kv.Value;
                if ((s.Controller == "player" || s.Controller == "story") && s.LeaseUntilTick <= ctx.World.Tick)
                {
                    s.Controller = "agent"; s.ControllerId = ""; s.ControlRevision++; s.NextDecisionTick = ctx.World.Tick;
                    if (movements.TryGet(kv.Key, out var old)) { old.HasTarget = false; old.AccumMilli = 0; }
                    ctx.Events.Emit("agent.CONTROL_CHANGED", kv.Key);
                }
                if (s.ReservedBy.Length != 0 && s.ReservedUntilTick <= ctx.World.Tick)
                {
                    if(EntityId.TryParse(s.ReservedBy,out var occupant) && ctx.World.Entities.IsAlive(occupant)
                        && MetricSpace.Motion(ctx.World,occupant)!=null && MetricSpace.InRange(ctx.World,kv.Key,occupant,MetricSpace.CellMillimetres(ctx.World)))
                    { s.ReservedUntilTick=ctx.World.Tick+MetricSpace.Motion(ctx.World,occupant)!.TickRate; }
                    else { s.ReservedBy = ""; s.ReservedUntilTick = 0; }
                    ctx.Events.Emit(LivAy.World.Kernel.Events.CoreEvents.PropertyChanged, kv.Key);
                }
                if (s.Action == "MoveTo" && movements.TryGet(kv.Key, out var m))
                {
                    if (!m.HasTarget || s.ActionDeadlineTick <= ctx.World.Tick)
                    {
                        s.Action = "Wait"; s.NextDecisionTick = ctx.World.Tick;
                        m.HasTarget = false; m.AccumMilli = 0;
                        ctx.Events.Emit("agent.ACTION_ENDED", kv.Key);
                    }
                }
            }
            foreach (var kv in ctx.World.Components.Store<AgentInbox>().Ordered())
            {
                var messages = kv.Value.Messages;
                for (int i = messages.Count - 1; i >= 0; i--)
                    if (messages[i].ExpiresAtTick <= ctx.World.Tick) messages.RemoveAt(i);
            }
        }
    }

    public sealed class AgentValidator : IValidator
    {
        public string Id => "agent.state";
        public ValidationScope Scope => ValidationScope.World;
        public static bool ValidProfile(AgentState s) => !string.IsNullOrEmpty(s.LogicalId) && s.LogicalId.Length <= 100
            && s.DecisionInterval >= 1 && s.DecisionInterval <= 150 && s.SenseRadius >= 0 && s.SenseRadius <= 32
            && s.PolicyVersion == "rules/1" && (s.Controller == "agent" || s.Controller == "player"
                || s.Controller == "story" || s.Controller == "disabled")
            && (s.Role == "dormant" || s.Role == "guard" || s.Role == "resident" || s.Role == "gate");
        public void Run(WorldState world, ValidationReport report)
        {
            var ids = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in world.Components.Store<AgentState>().Ordered())
            {
                var s = kv.Value;
                if (!ValidProfile(s) || !ids.Add(s.LogicalId) || !world.Components.Store<AgentInbox>().Has(kv.Key))
                    report.Issues.Add(new ValidationIssue { ValidatorId = Id, Severity = IssueSeverity.Error,
                        Code = ErrorCodes.InvalidArgs, Message = "invalid/duplicate agent profile", Entity = kv.Key });
            }
        }
    }
}
