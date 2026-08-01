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
        private readonly List<CommandEnvelope> _executedLog = new List<CommandEnvelope>();

        public IReadOnlyList<CommandEnvelope> ExecutedLog => _executedLog;

        public CommandBus(CommandRegistry registry, WorldState world, EventBus events)
        {
            _registry = registry;
            _world = world;
            _events = events;
        }

        public CommandResult Execute(CommandEnvelope envelope, ExecScope scope)
        {
            var descriptor = _registry.Resolve(envelope.Type);
            if (descriptor == null)
                return CommandResult.Fail(envelope.CommandId, ErrorCodes.UnknownCommand,
                    $"unknown command type: {envelope.Type}");

            envelope.Tick = _world.Tick;
            var ctx = new CommandContext(_world, _events, scope);

            var error = descriptor.Validate(ctx, envelope.Payload);
            if (error != null)
            {
                _events.Emit(CoreEvents.CommandFailed, null,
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
