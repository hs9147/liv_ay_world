using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Events;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.Kernel.Commands
{
    public enum ActorKind { User = 0, AiAgent = 1, Plugin = 2, Test = 3, System = 4, EntityAgent = 5 }

    public enum CommandPhase { PostSystems = 0, PreSystems = 1 }

    /// <summary>개체 입력의 몸체. 인증된 Scope의 몸체와 실행 시 대조한다.</summary>
    public interface IEntityAgentCommand { EntityId Entity { get; } }
    public interface IEntityTargetCommand { EntityId TargetEntity { get; } }
    public interface IEntityControlState { bool AllowsUser(ActorRef user); }
    public interface ICommandPayloadSnapshot { object SnapshotForLog(); }

    public readonly struct ActorRef
    {
        public readonly ActorKind Kind;
        public readonly string Id;

        public ActorRef(ActorKind kind, string id) { Kind = kind; Id = id; }

        public override string ToString() => $"{Kind}:{Id}";
    }

    /// <summary>호출 주체의 컨텍스트. 권한·예산 집행은 후속 단계에서 이 타입에 얹는다.</summary>
    public sealed class ExecScope
    {
        public ActorRef Actor { get; }
        public string TraceId { get; }
        public EntityId? ControlledEntity { get; private set; }
        public bool IsReplay { get; private set; }

        public ExecScope(ActorRef actor, string traceId)
        {
            Actor = actor;
            TraceId = traceId;
        }

        // 이 팩토리는 신뢰된 앱 호스트의 경계다. 외부 JSON에서 Scope를 역직렬화하지 않는다.
        public static ExecScope ForEntityAgent(string agentId, EntityId entity, string traceId) =>
            new ExecScope(new ActorRef(ActorKind.EntityAgent, agentId), traceId) { ControlledEntity = entity };

        public static ExecScope ForReplay() =>
            new ExecScope(new ActorRef(ActorKind.System, "replay"), "trace-replay") { IsReplay = true };
    }

    public sealed class CommandEnvelope
    {
        public string CommandId = "";
        public string Type = "";
        public ActorRef Source;
        /// <summary>실행된 Tick. CommandBus가 실행 시점에 기록한다.</summary>
        public long Tick;
        public CommandPhase Phase;
        public long Ordinal;
        public object Payload = null!;
    }

    public enum CommandStatus { Success = 0, Rejected = 1 }

    /// <summary>구조화된 오류 코드 (schemas/error-codes.json과 동기 유지).</summary>
    public static class ErrorCodes
    {
        public const string UnknownCommand = "UNKNOWN_COMMAND";
        public const string InvalidArgs = "INVALID_ARGS";
        public const string RegionNotFound = "REGION_NOT_FOUND";
        public const string OutOfBounds = "OUT_OF_BOUNDS";
        public const string TileBlocked = "TILE_BLOCKED";
        public const string EntityNotFound = "ENTITY_NOT_FOUND";
        public const string MissingComponent = "MISSING_COMPONENT";
        public const string TxRequired = "TX_REQUIRED";
        public const string TxNotFound = "TX_NOT_FOUND";
        public const string TxAlreadyActive = "TX_ALREADY_ACTIVE";
        public const string EditModeRequired = "EDIT_MODE_REQUIRED";
        public const string TxBranchOnly = "TX_BRANCH_ONLY";
        /// <summary>분기 발행에 이름이 없거나 부모와 같다 — 세계 둘이 한 정체성을 쓴다.</summary>
        public const string BranchIdRequired = "BRANCH_ID_REQUIRED";
        /// <summary>스냅샷이 아직 지키지 않는 Persistence 값 — 받아 두고 무시하지 않는다.</summary>
        public const string PersistenceUnsupported = "PERSISTENCE_UNSUPPORTED";
        public const string WorldInEditMode = "WORLD_IN_EDIT_MODE";
        public const string ValidationFailed = "VALIDATION_FAILED";
        public const string UnknownTool = "UNKNOWN_TOOL";
        public const string InvalidPlan = "INVALID_PLAN";
        public const string CriteriaUnmet = "CRITERIA_UNMET";
        public const string BudgetExceeded = "BUDGET_EXCEEDED";
        public const string PermissionDenied = "PERMISSION_DENIED";
    }

    public sealed class CommandResult
    {
        public string CommandId = "";
        public CommandStatus Status;
        public string? ErrorCode;
        public string? Message;
        public List<EntityId> CreatedEntities = new List<EntityId>();

        public static CommandResult Ok(string commandId) =>
            new CommandResult { CommandId = commandId, Status = CommandStatus.Success };

        public static CommandResult Fail(string commandId, string errorCode, string message) =>
            new CommandResult
            {
                CommandId = commandId,
                Status = CommandStatus.Rejected,
                ErrorCode = errorCode,
                Message = message,
            };
    }

    public sealed class CommandContext
    {
        public WorldState World { get; }
        public EventBus Events { get; }
        public ExecScope Scope { get; }

        public CommandContext(WorldState world, EventBus events, ExecScope scope)
        {
            World = world;
            Events = events;
            Scope = scope;
        }
    }

    /// <summary>
    /// Command는 상속이 아닌 Descriptor 등록 방식 (D-04) — Plugin이 Kernel 재컴파일 없이 추가한다.
    /// Validate가 null 아닌 오류를 반환하면 Execute는 호출되지 않는다.
    /// </summary>
    public sealed class CommandDescriptor
    {
        public string Type { get; }
        /// <summary>쓰기 Command 여부. ai_agent의 쓰기는 Staging(Transaction)에서만 허용 (D-06).</summary>
        public bool IsWrite { get; }
        public Func<CommandContext, object, (string Code, string Message)?> Validate { get; }
        public Action<CommandContext, object, CommandResult> Execute { get; }

        /// <summary>
        /// 이 Command가 요구하는 Plugin 권한. Plugin 등록 시 Manifest와 대조된다
        /// (Core Command는 비어 있다).
        /// </summary>
        public IReadOnlyList<Plugins.PluginPermission> RequiredPermissions { get; }

        /// <summary>
        /// 이 Command의 payload 타입. <b>Command Log 복원이 쓴다</b> — 로그는 Command
        /// 타입 <i>이름</i>만 담으므로 payload를 만들려면 타입이 있어야 하고, View는
        /// Plugin 타입을 참조할 수 없다(성공 기준 5). Core Command는 View가 코덱을
        /// 직접 들고 있어 비워 둔다; <see cref="Persistence.IPortable"/>을 구현한
        /// payload를 쓰는 Plugin Command가 채운다.
        /// </summary>
        public Type? PayloadType { get; }
        public bool AllowEntityAgent { get; }

        public CommandDescriptor(
            string type,
            Func<CommandContext, object, (string Code, string Message)?> validate,
            Action<CommandContext, object, CommandResult> execute,
            bool isWrite = true,
            IReadOnlyList<Plugins.PluginPermission>? requiredPermissions = null,
            Type? payloadType = null,
            bool allowEntityAgent = false)
        {
            Type = type;
            IsWrite = isWrite;
            Validate = validate;
            Execute = execute;
            RequiredPermissions = requiredPermissions ?? Array.Empty<Plugins.PluginPermission>();
            PayloadType = payloadType;
            AllowEntityAgent = allowEntityAgent;
        }
    }

    public sealed class CommandRegistry
    {
        private readonly Dictionary<string, CommandDescriptor> _descriptors =
            new Dictionary<string, CommandDescriptor>(StringComparer.Ordinal);

        public void Register(CommandDescriptor descriptor)
        {
            if (_descriptors.ContainsKey(descriptor.Type))
                throw new InvalidOperationException($"duplicate command type: {descriptor.Type}");
            _descriptors.Add(descriptor.Type, descriptor);
        }

        public CommandDescriptor? Resolve(string type) =>
            _descriptors.TryGetValue(type, out var d) ? d : null;
    }
}
