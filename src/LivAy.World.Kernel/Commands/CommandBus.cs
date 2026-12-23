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
        internal void ImportExecutedLog(IEnumerable<CommandEnvelope> log)
        {
            foreach (var command in log)
            {
                // Staging 로그의 순번은 0부터 시작한다. 기존 부모 항목은 공유하되,
                // 재번호가 필요한 항목만 복사하여 부모의 실행 위치를 바꾸지 않는다.
                if (command.Ordinal == _executedLog.Count) _executedLog.Add(command);
                else _executedLog.Add(new CommandEnvelope { CommandId = command.CommandId,
                    Type = command.Type, Source = command.Source, Tick = command.Tick, Phase = command.Phase,
                    Ordinal = _executedLog.Count, Payload = command.Payload });
            }
        }

        public CommandResult Execute(CommandEnvelope envelope, ExecScope scope,
            CommandPhase phase = CommandPhase.PostSystems)
        {
            var descriptor = _registry.Resolve(envelope.Type);
            if (descriptor == null)
                return CommandResult.Fail(envelope.CommandId, ErrorCodes.UnknownCommand,
                    $"unknown command type: {envelope.Type}");

            if (!scope.IsReplay && (scope.Actor.Kind == ActorKind.EntityAgent
                || envelope.Source.Kind == ActorKind.EntityAgent))
            {
                if (scope.Actor.Kind != ActorKind.EntityAgent
                    || envelope.Source.Kind != scope.Actor.Kind || envelope.Source.Id != scope.Actor.Id
                    || !descriptor.AllowEntityAgent || !scope.ControlledEntity.HasValue
                    || !(envelope.Payload is IEntityAgentCommand input)
                    || input.Entity != scope.ControlledEntity.Value)
                    return CommandResult.Fail(envelope.CommandId, ErrorCodes.PermissionDenied,
                        "개체 주체·몸체·허용 명령이 일치하지 않는다");
            }

            // D-06: Agent 쓰기는 Staging(Transaction) 안에서만
            if (descriptor.IsWrite && scope.Actor.Kind == ActorKind.AiAgent && !_isStaging)
                return CommandResult.Fail(envelope.CommandId, ErrorCodes.TxRequired,
                    "ai_agent의 쓰기 Command는 Transaction(Staging)에서만 실행된다");

            if (!scope.IsReplay && scope.Actor.Kind == ActorKind.User && envelope.Payload is IEntityTargetCommand target)
                foreach (var store in _world.Components.Ordered())
                    if (store.Has(target.TargetEntity) && store.GetBoxed(target.TargetEntity) is IEntityControlState control
                        && !control.AllowsUser(scope.Actor))
                        return CommandResult.Fail(envelope.CommandId, ErrorCodes.PermissionDenied,
                            "현재 이 개체의 사용자 제어권이 없다");

            envelope.Tick = _world.Tick;
            envelope.Phase = phase;
            envelope.Ordinal = _executedLog.Count;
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
            _executedLog.Add(new CommandEnvelope { CommandId = envelope.CommandId, Type = envelope.Type,
                Source = envelope.Source, Tick = envelope.Tick, Phase = envelope.Phase, Ordinal = envelope.Ordinal,
                Payload = envelope.Payload is ICommandPayloadSnapshot snapshot ? snapshot.SnapshotForLog() : envelope.Payload });
            return result;
        }
    }
}
