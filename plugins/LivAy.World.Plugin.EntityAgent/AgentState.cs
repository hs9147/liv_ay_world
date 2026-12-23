using System;
using System.Collections.Generic;
using System.Globalization;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Hashing;
using LivAy.World.Kernel.Persistence;

namespace LivAy.World.Plugin.EntityAgent
{
    /// <summary>E1/E2의 bounded 개체 상태. 정책·권한·기억·진행은 Snapshot/Hash에 포함된다.</summary>
    [ComponentSchema("AgentState", 1)]
    public sealed class AgentState : IPortableComponent, LivAy.World.Kernel.Commands.IEntityControlState,
        LivAy.World.Kernel.View.IVisualStateSource, LivAy.World.Kernel.Simulation.ITraversalBarrier
    {
        public bool IsBarrier=>Role=="gate";
        public bool AllowsTraversal(EntityId actor,long tick)=>Role!="gate" || (ReservedBy==actor.ToString() && ReservedUntilTick>tick);
        public string LogicalId = "";
        public string Role = "dormant";
        public string PolicyVersion = "rules/1";
        public string Controller = "agent";
        public string ControllerId = "";
        public bool AllowsUser(LivAy.World.Kernel.Commands.ActorRef user) =>
            Controller == "player" && ControllerId == user.Id;
        public string GetVisualState(long tick) => Role == "gate"
            ? (ReservedBy.Length != 0 && ReservedUntilTick > tick ? "open" : "closed") : "";
        public long ControlRevision = 0;
        public long LeaseUntilTick = 0;
        public long DecisionRevision = 0;
        public string LastDecisionId = "";
        public string LastFingerprint = "";
        public long NextDecisionTick = 0;
        public long LastDecisionTick = 0;
        public int DecisionInterval = 3;
        public int SenseRadius = 8;
        public string Goal = "idle";
        public string Reason = "";
        public string LastOutcome = "";
        public long OutcomeRevision = 0;
        public int FailureCount = 0;
        public int HomeX = 0;
        public int HomeY = 0;
        public int DestinationX = 0;
        public int DestinationY = 0;
        public string Partner = "";
        public bool GateAllowsPassage = true;
        public string ReservedBy = "";
        public long ReservedUntilTick = 0;
        public long LastObservedRevision = -1;
        public long ActionDeadlineTick = 0;
        public string Action = "Wait";
        public string Memory = "";

        public IComponent Clone() => (AgentState)MemberwiseClone();
        public void HashInto(StateHasher h)
        {
            h.Add(LogicalId);
            h.Add(Role);
            h.Add(PolicyVersion);
            h.Add(Controller);
            h.Add(ControllerId);
            h.Add(ControlRevision);
            h.Add(LeaseUntilTick);
            h.Add(DecisionRevision);
            h.Add(LastDecisionId);
            h.Add(LastFingerprint);
            h.Add(NextDecisionTick);
            h.Add(LastDecisionTick);
            h.Add(DecisionInterval);
            h.Add(SenseRadius);
            h.Add(Goal);
            h.Add(Reason);
            h.Add(LastOutcome);
            h.Add(OutcomeRevision);
            h.Add(FailureCount);
            h.Add(HomeX);
            h.Add(HomeY);
            h.Add(DestinationX);
            h.Add(DestinationY);
            h.Add(Partner);
            h.Add(GateAllowsPassage);
            h.Add(ReservedBy);
            h.Add(ReservedUntilTick);
            h.Add(LastObservedRevision);
            h.Add(ActionDeadlineTick);
            h.Add(Action);
            h.Add(Memory);
        }
        public void WriteFields(IDictionary<string, string> fields)
        {
            fields["LogicalId"] = LogicalId;
            fields["Role"] = Role;
            fields["PolicyVersion"] = PolicyVersion;
            fields["Controller"] = Controller;
            fields["ControllerId"] = ControllerId;
            fields["ControlRevision"] = ControlRevision.ToString(CultureInfo.InvariantCulture);
            fields["LeaseUntilTick"] = LeaseUntilTick.ToString(CultureInfo.InvariantCulture);
            fields["DecisionRevision"] = DecisionRevision.ToString(CultureInfo.InvariantCulture);
            fields["LastDecisionId"] = LastDecisionId;
            fields["LastFingerprint"] = LastFingerprint;
            fields["NextDecisionTick"] = NextDecisionTick.ToString(CultureInfo.InvariantCulture);
            fields["LastDecisionTick"] = LastDecisionTick.ToString(CultureInfo.InvariantCulture);
            fields["DecisionInterval"] = DecisionInterval.ToString(CultureInfo.InvariantCulture);
            fields["SenseRadius"] = SenseRadius.ToString(CultureInfo.InvariantCulture);
            fields["Goal"] = Goal;
            fields["Reason"] = Reason;
            fields["LastOutcome"] = LastOutcome;
            fields["OutcomeRevision"] = OutcomeRevision.ToString(CultureInfo.InvariantCulture);
            fields["FailureCount"] = FailureCount.ToString(CultureInfo.InvariantCulture);
            fields["HomeX"] = HomeX.ToString(CultureInfo.InvariantCulture);
            fields["HomeY"] = HomeY.ToString(CultureInfo.InvariantCulture);
            fields["DestinationX"] = DestinationX.ToString(CultureInfo.InvariantCulture);
            fields["DestinationY"] = DestinationY.ToString(CultureInfo.InvariantCulture);
            fields["Partner"] = Partner;
            fields["GateAllowsPassage"] = (GateAllowsPassage ? "1" : "0");
            fields["ReservedBy"] = ReservedBy;
            fields["ReservedUntilTick"] = ReservedUntilTick.ToString(CultureInfo.InvariantCulture);
            fields["LastObservedRevision"] = LastObservedRevision.ToString(CultureInfo.InvariantCulture);
            fields["ActionDeadlineTick"] = ActionDeadlineTick.ToString(CultureInfo.InvariantCulture);
            fields["Action"] = Action;
            fields["Memory"] = Memory;
        }
        public void ReadFields(IReadOnlyDictionary<string, string> fields)
        {
            LogicalId = fields["LogicalId"];
            Role = fields["Role"];
            PolicyVersion = fields["PolicyVersion"];
            Controller = fields["Controller"];
            ControllerId = fields["ControllerId"];
            ControlRevision = long.Parse(fields["ControlRevision"], CultureInfo.InvariantCulture);
            LeaseUntilTick = long.Parse(fields["LeaseUntilTick"], CultureInfo.InvariantCulture);
            DecisionRevision = long.Parse(fields["DecisionRevision"], CultureInfo.InvariantCulture);
            LastDecisionId = fields["LastDecisionId"];
            LastFingerprint = fields["LastFingerprint"];
            NextDecisionTick = long.Parse(fields["NextDecisionTick"], CultureInfo.InvariantCulture);
            LastDecisionTick = long.Parse(fields["LastDecisionTick"], CultureInfo.InvariantCulture);
            DecisionInterval = int.Parse(fields["DecisionInterval"], CultureInfo.InvariantCulture);
            SenseRadius = int.Parse(fields["SenseRadius"], CultureInfo.InvariantCulture);
            Goal = fields["Goal"];
            Reason = fields["Reason"];
            LastOutcome = fields["LastOutcome"];
            OutcomeRevision = long.Parse(fields["OutcomeRevision"], CultureInfo.InvariantCulture);
            FailureCount = int.Parse(fields["FailureCount"], CultureInfo.InvariantCulture);
            HomeX = int.Parse(fields["HomeX"], CultureInfo.InvariantCulture);
            HomeY = int.Parse(fields["HomeY"], CultureInfo.InvariantCulture);
            DestinationX = int.Parse(fields["DestinationX"], CultureInfo.InvariantCulture);
            DestinationY = int.Parse(fields["DestinationY"], CultureInfo.InvariantCulture);
            Partner = fields["Partner"];
            GateAllowsPassage = fields["GateAllowsPassage"] == "1";
            ReservedBy = fields["ReservedBy"];
            ReservedUntilTick = long.Parse(fields["ReservedUntilTick"], CultureInfo.InvariantCulture);
            LastObservedRevision = long.Parse(fields["LastObservedRevision"], CultureInfo.InvariantCulture);
            ActionDeadlineTick = long.Parse(fields["ActionDeadlineTick"], CultureInfo.InvariantCulture);
            Action = fields["Action"];
            Memory = fields["Memory"];
        }
    }

    public sealed class AgentMessage
    {
        public string Id = "", Sender = "", Kind = "";
        public long DeliveryTick, ExpiresAtTick;
        public AgentMessage Copy() => (AgentMessage)MemberwiseClone();
    }

    [ComponentSchema("AgentInbox", 1)]
    public sealed class AgentInbox : IPortableComponent
    {
        public const int Capacity = 32;
        public List<AgentMessage> Messages = new List<AgentMessage>();
        public IComponent Clone()
        {
            var clone = new AgentInbox();
            foreach (var message in Messages) clone.Messages.Add(message.Copy());
            return clone;
        }
        public void HashInto(StateHasher h)
        {
            h.Add(Messages.Count);
            foreach (var m in Messages)
            { h.Add(m.Id); h.Add(m.Sender); h.Add(m.Kind); h.Add(m.DeliveryTick); h.Add(m.ExpiresAtTick); }
        }
        public void WriteFields(IDictionary<string, string> fields)
        {
            fields["count"] = Messages.Count.ToString(CultureInfo.InvariantCulture);
            for (int i = 0; i < Messages.Count; i++)
            {
                string k = i.ToString(CultureInfo.InvariantCulture) + ".";
                var m = Messages[i];
                fields[k + "id"] = m.Id; fields[k + "sender"] = m.Sender; fields[k + "kind"] = m.Kind;
                fields[k + "delivery"] = m.DeliveryTick.ToString(CultureInfo.InvariantCulture);
                fields[k + "expires"] = m.ExpiresAtTick.ToString(CultureInfo.InvariantCulture);
            }
        }
        public void ReadFields(IReadOnlyDictionary<string, string> fields)
        {
            int count = int.Parse(fields["count"], CultureInfo.InvariantCulture);
            if (count < 0 || count > Capacity) throw new InvalidOperationException("agent inbox capacity");
            Messages.Clear();
            for (int i = 0; i < count; i++)
            {
                string k = i.ToString(CultureInfo.InvariantCulture) + ".";
                Messages.Add(new AgentMessage { Id = fields[k + "id"], Sender = fields[k + "sender"],
                    Kind = fields[k + "kind"], DeliveryTick = long.Parse(fields[k + "delivery"], CultureInfo.InvariantCulture),
                    ExpiresAtTick = long.Parse(fields[k + "expires"], CultureInfo.InvariantCulture) });
            }
        }
    }
}
