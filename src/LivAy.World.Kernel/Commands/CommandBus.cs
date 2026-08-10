using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Events;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.Kernel.Commands
{
    /// <summary>
    /// 모든 변경 경로의 단일 관문. 실패는 예외가 아니라 Rejected 결과로 반환한다 (§13 예외 정책).
    /// 성공한 Command만 로그에 기록되며, 이 로그가 Replay의 원천이다.
    /// </summary>
    public sealed class CommandBus
    {
        private readonly CommandRegistry _registry;
        private readonly WorldState _world;
        private readonly EventBus _events;
        private readonly bool _isStaging;
        private readonly List<CommandEnvelope> _executedLog = new List<CommandEnvelope>();

        public IReadOnlyList<CommandEnvelope> ExecutedLog => _executedLog;

        public CommandBus(CommandRegistry registry, WorldState world, EventBus events,
            bool isStaging = false)
        {
            _registry = registry;
            _world = world;
            _events = events;
            _isStaging = isStaging;
        }

        /// <summary>Commit 승격 시 이전 런타임의 이력을 승계한다 (Replay 연속성).</summary>
        internal void ImportExecutedLog(IEnumerable<CommandEnvelope> log) =>
            _executedLog.AddRange(log);

        public CommandResult Execute(CommandEnvelope envelope, ExecScope scope)
        {
            var descriptor = _registry.Resolve(envelope.Type);
            if (descriptor == null)
                return CommandResult.Fail(envelope.CommandId, ErrorCodes.UnknownCommand,
                    $"unknown command type: {envelope.Type}");

            // D-06: Agent 쓰기는 Staging(Transaction) 안에서만
            if (descriptor.IsWrite && scope.Actor.Kind == ActorKind.AiAgent && !_isStaging)
                return CommandResult.Fail(envelope.CommandId, ErrorCodes.TxRequired,
                    "ai_agent의 쓰기 Command는 Transaction(Staging)에서만 실행된다");

            envelope.Tick = _world.Tick;
            var ctx = new CommandContext(_world, _events, scope);

            var error = descriptor.Validate(ctx, envelope.Payload);
            if (error != null)
            {
                _events.EmitWithData(CoreEvents.CommandFailed, null,
                    ("commandId", envelope.CommandId),
                    ("errorCode", error.Value.Code));
                return CommandResult.Fail(envelope.CommandId, error.Value.Code, error.Value.Message);
            }

            var result = CommandResult.Ok(envelope.CommandId);
            descriptor.Execute(ctx, envelope.Payload, result);
            _executedLog.Add(envelope);
            return result;
        }
    }
}
