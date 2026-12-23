using LivAy.World.Plugin.Town;
using System.Collections.Generic;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Math;
using LivAy.World.Plugin.EntityAgent;

namespace LivAy.World.AgentRuntime
{
    public sealed class PerceivedEntity
    {
        public EntityId Entity;
        public string RegionId = "", Role = "", Outcome = "";
        public GridPos Position;
        public long PublicRevision;
        public long DistanceSquaredMillimetres;
    }

    /// <summary>자기 상태와 감지 범위 내의 공개 정보만 포함한다.</summary>
    public sealed class AgentObservation
    {
        public EntityId Entity;
        public string WorldId = "";
        public long Tick;
        public AgentState Self = null!;
        public GridPos Position;
        public bool Moving;
        public bool MetricMovement;
        public int CellMillimetres=1000;
        public ObjectProfile? Profile;
        public GridPos RoutineDestination, RoutineStep;
        public bool HasRoutineStep;
        public string RoutineGoal="";
        public List<PerceivedEntity> Nearby = new List<PerceivedEntity>();
        public List<AgentMessage> Messages = new List<AgentMessage>();
    }

    public interface IAgentPolicy { AgentDecision Decide(AgentObservation observation); }

    /// <summary>인물과 사물 모두 동일 계약으로 독립적으로 판단한다.</summary>
    public sealed class VillagePolicy : IAgentPolicy
    {
        public AgentDecision Decide(AgentObservation o)
        {
            var s = o.Self;
            var d = new AgentDecision { Action = "Wait", Goal = s.Goal, Reason = "IDLE",
                ObservedRevision = s.LastObservedRevision };
            if (s.Role == "gate")
            {
                foreach (var m in o.Messages)
                    if (m.Kind == "pass.request")
                    {
                        d.Action = "Interact"; d.Target = m.Sender; d.ConsumeMessageId = m.Id;
                        d.Goal = "manage_passage"; d.Reason = "PASSAGE_REQUEST";
                        return d;
                    }
                d.Goal = "watch_gate";
            }
            else if (s.Role == "resident")
            {
                if (s.Partner.Length==0 && o.Profile!=null)
                {
                    d.Goal=o.RoutineGoal;
                    d.Reason=o.Position==o.RoutineDestination ? "AT_ROUTINE_DESTINATION" : "ROUTE_BLOCKED";
                    if(o.HasRoutineStep) { d.Action="MoveTo";d.X=o.RoutineStep.X;d.Y=o.RoutineStep.Y;d.Reason="DAILY_ROUTINE"; }
                    return d;
                }
                var destination = new GridPos(s.DestinationX, s.DestinationY);
                if (o.Position == destination) { d.Goal = "arrived"; d.Reason = "DESTINATION_REACHED"; return d; }
                foreach (var m in o.Messages)
                {
                    if (m.Sender != s.Partner) continue;
                    d.ConsumeMessageId = m.Id;
                    if (m.Kind == "pass.granted")
                    { d.Action = "MoveTo"; d.X = destination.X; d.Y = destination.Y; d.Goal = "cross_gate"; d.Reason = "PASSAGE_GRANTED"; return d; }
                    if (m.Kind == "pass.denied")
                    { d.Goal = "retry_passage"; d.Reason = "PASSAGE_DENIED"; return d; }
                }
                if (s.Goal == "cross_gate") return Move(d, destination, "cross_gate");
                foreach (var other in o.Nearby)
                    if (other.Entity.ToString() == s.Partner && other.Role == "gate")
                    {
                        if (o.MetricMovement ? other.DistanceSquaredMillimetres<=(long)o.CellMillimetres*o.CellMillimetres : o.Position.ManhattanTo(other.Position) <= 1)
                        {
                            // 요청은 받은 응답/만료를 기다린 뒤 다시 보낸다.
                            if (s.Goal == "await_passage" && o.Tick < s.ActionDeadlineTick) return d;
                            d.Action = "SendMessage"; d.Target = s.Partner; d.MessageKind = "pass.request";
                            d.Goal = "await_passage"; d.Reason = "REQUEST_PASSAGE"; return d;
                        }
                        var approach=other.Position;
                        if(o.MetricMovement)
                            approach=o.Position.X!=other.Position.X ? new GridPos(other.Position.X+(o.Position.X<other.Position.X ? -1:1),other.Position.Y)
                                : new GridPos(other.Position.X,other.Position.Y+(o.Position.Y<other.Position.Y ? -1:1));
                        return Move(d, approach, "approach_gate");
                    }
                d.Reason = "GATE_NOT_OBSERVED";
            }
            else if (s.Role == "guard")
            {
                foreach (var other in o.Nearby)
                    if (other.Role == "gate" && other.Outcome == "DENIED"
                        && other.PublicRevision != s.LastObservedRevision)
                    {
                        d.Goal = "investigate_gate"; d.Reason = "GATE_ALERT";
                        d.ObservedRevision = other.PublicRevision; return d;
                    }
                var home = new GridPos(s.HomeX, s.HomeY);
                var away = new GridPos(s.DestinationX, s.DestinationY);
                return Move(d, o.Position == away || (s.Goal == "patrol_home" && o.Position != home)
                    ? home : away, o.Position == away || (s.Goal == "patrol_home" && o.Position != home)
                    ? "patrol_home" : "patrol_out");
            }
            return d;
        }

        private static AgentDecision Move(AgentDecision d, GridPos pos, string goal)
        { d.Action = "MoveTo"; d.X = pos.X; d.Y = pos.Y; d.Goal = goal; d.Reason = "FOLLOW_GOAL"; return d; }
    }
}
