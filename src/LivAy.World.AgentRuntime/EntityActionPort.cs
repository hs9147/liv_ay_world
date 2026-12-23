using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Transactions;
using LivAy.World.Plugin.EntityAgent;

namespace LivAy.World.AgentRuntime
{
    /// <summary>신뢰된 호스트가 개체에 바인딩한다. 출력 JSON에서 Scope를 만들지 않는다.</summary>
    public sealed class EntityActionPort
    {
        private readonly WorldHost _host;
        private readonly EntityId _entity;
        private readonly string _epoch;
        private readonly ExecScope _scope;
        public EntityActionPort(WorldHost host, EntityId entity, string logicalId)
        {
            _host = host; _entity = entity; _epoch = host.WorldEpoch;
            _scope = ExecScope.ForEntityAgent(logicalId, entity, "entity:" + logicalId);
        }

        public CommandResult Submit(AgentDecision decision)
        {
            if (_host.WorldEpoch != _epoch || decision.WorldId != _host.Live.World.Meta.WorldId
                || decision.Entity != _entity || !_host.Live.World.Entities.IsAlive(_entity))
                return CommandResult.Fail(decision.DecisionId, AgentErrors.StaleDecision, "body/world epoch changed");
            var copy = decision.Copy();
            var descriptor = _host.Live.Registry.Resolve(EntityAgentPlugin.ApplyDecision)!;
            var error = descriptor.Validate(new CommandContext(_host.Live.World, _host.Live.Events, _scope), copy);
            if (error.HasValue)
                return CommandResult.Fail(copy.DecisionId, error.Value.Code, error.Value.Message);
            return _host.SubmitPlayCommand(new CommandEnvelope
            {
                CommandId = decision.DecisionId, Type = EntityAgentPlugin.ApplyDecision,
                Source = _scope.Actor, Payload = copy,
            }, _scope);
        }
    }
}
