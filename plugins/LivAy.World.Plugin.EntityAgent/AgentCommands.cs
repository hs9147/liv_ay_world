using System;
using System.Collections.Generic;
using System.Globalization;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Persistence;

namespace LivAy.World.Plugin.EntityAgent
{
    public sealed class AgentDecision : IPortable, IEntityAgentCommand, ICommandPayloadSnapshot
    {
        public EntityId Entity { get; set; }
        public string DecisionId = "", WorldId = "", PolicyVersion = "rules/1";
        public long Revision, ControlRevision, ObservedTick, ValidUntilTick;
        public long ObservedRevision = -1;
        public string Action = "Wait", Target = "", Goal = "idle", Reason = "", ConsumeMessageId = "";
        public int X, Y;
        public string MessageKind = "";

        public AgentDecision Copy() => (AgentDecision)MemberwiseClone();
        public object SnapshotForLog() => Copy();

        public string Fingerprint()
        {
            var hash = new LivAy.World.Kernel.Hashing.StateHasher();
            hash.Add(Entity.Index); hash.Add(Entity.Generation); hash.Add(DecisionId); hash.Add(WorldId);
            hash.Add(PolicyVersion); hash.Add(Revision); hash.Add(ControlRevision); hash.Add(ObservedTick);
            hash.Add(ValidUntilTick); hash.Add(ObservedRevision); hash.Add(Action); hash.Add(Target);
            hash.Add(Goal); hash.Add(Reason); hash.Add(ConsumeMessageId); hash.Add(MessageKind); hash.Add(X); hash.Add(Y);
            return hash.Hash.ToString("x16", CultureInfo.InvariantCulture);
        }

        public void WriteFields(IDictionary<string, string> f)
        {
            f["entity"] = Entity.ToString(); f["id"] = DecisionId; f["worldId"] = WorldId;
            f["policyVersion"] = PolicyVersion;
            f["revision"] = Revision.ToString(CultureInfo.InvariantCulture);
            f["controlRevision"] = ControlRevision.ToString(CultureInfo.InvariantCulture);
            f["observedTick"] = ObservedTick.ToString(CultureInfo.InvariantCulture);
            f["validUntilTick"] = ValidUntilTick.ToString(CultureInfo.InvariantCulture);
            f["observedRevision"] = ObservedRevision.ToString(CultureInfo.InvariantCulture);
            f["action"] = Action; f["target"] = Target; f["goal"] = Goal; f["reason"] = Reason;
            f["consumeMessageId"] = ConsumeMessageId; f["messageKind"] = MessageKind;
            f["x"] = X.ToString(CultureInfo.InvariantCulture); f["y"] = Y.ToString(CultureInfo.InvariantCulture);
        }

        public void ReadFields(IReadOnlyDictionary<string, string> f)
        {
            if (!EntityId.TryParse(f["entity"], out var entity)) throw new FormatException("entity");
            Entity = entity; DecisionId = f["id"]; WorldId = f["worldId"]; PolicyVersion = f["policyVersion"];
            Revision = long.Parse(f["revision"], CultureInfo.InvariantCulture);
            ControlRevision = long.Parse(f["controlRevision"], CultureInfo.InvariantCulture);
            ObservedTick = long.Parse(f["observedTick"], CultureInfo.InvariantCulture);
            ValidUntilTick = long.Parse(f["validUntilTick"], CultureInfo.InvariantCulture);
            ObservedRevision = long.Parse(f["observedRevision"], CultureInfo.InvariantCulture);
            Action = f["action"]; Target = f["target"]; Goal = f["goal"]; Reason = f["reason"];
            ConsumeMessageId = f["consumeMessageId"]; MessageKind = f["messageKind"];
            X = int.Parse(f["x"], CultureInfo.InvariantCulture); Y = int.Parse(f["y"], CultureInfo.InvariantCulture);
        }
    }

    public sealed class AgentControlChange : IPortable, ICommandPayloadSnapshot
    {
        public EntityId Entity;
        public string Controller = "agent";
        public string ControllerId = "player";
        public long LeaseUntilTick;
        public object SnapshotForLog() => MemberwiseClone();
        public void WriteFields(IDictionary<string, string> f)
        {
            f["entity"] = Entity.ToString(); f["controller"] = Controller;
            f["controllerId"] = ControllerId;
            f["leaseUntilTick"] = LeaseUntilTick.ToString(CultureInfo.InvariantCulture);
        }
        public void ReadFields(IReadOnlyDictionary<string, string> f)
        {
            if (!EntityId.TryParse(f["entity"], out Entity)) throw new FormatException("entity");
            Controller = f["controller"]; LeaseUntilTick = long.Parse(f["leaseUntilTick"], CultureInfo.InvariantCulture);
            ControllerId = f["controllerId"];
        }
    }

    public sealed class AgentRegistration : IPortable, ICommandPayloadSnapshot
    {
        public EntityId Entity;
        public AgentState Profile = new AgentState();
        public object SnapshotForLog() => new AgentRegistration { Entity = Entity, Profile = (AgentState)Profile.Clone() };
        public void WriteFields(IDictionary<string, string> f)
        { Profile.WriteFields(f); f["entity"] = Entity.ToString(); }
        public void ReadFields(IReadOnlyDictionary<string, string> f)
        {
            if (!EntityId.TryParse(f["entity"], out Entity)) throw new FormatException("entity");
            Profile.ReadFields(f);
        }
    }

    public static class AgentErrors
    {
        public const string StaleDecision = "AGENT_STALE_DECISION";
        public const string ControlDenied = "AGENT_CONTROL_DENIED";
        public const string InboxFull = "AGENT_INBOX_FULL";
        public const string OutOfRange = "AGENT_OUT_OF_RANGE";
    }
}
