using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.Spatial;
using LivAy.World.Kernel.Transactions;
using LivAy.World.Kernel.Validation;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.Kernel.Services
{
    // Application Service (설계서 §7.1) — Control Plane과 테스트의 공식 진입점.
    // MCP Adapter는 이 표면의 프로토콜 표현일 뿐이다 (ADR-012).
    // 조회 대상: Transaction 활성 중에는 Staging(Agent가 자기 편집을 봄), 아니면 Live.

    public enum DetailLevel { Summary = 0, Standard = 1, Full = 2 }

    public sealed class WorldSummary
    {
        public string WorldId = "";
        public long Tick;
        public string SpatialMode = "";
        public int RegionCount;
        public int EntityCount;
        public string StateHash = "";
        public List<string> Warnings = new List<string>();
    }

    public sealed class RegionView
    {
        public string RegionId = "";
        public int Width;
        public int Height;
        public int EntityCount;
        public int BlockedCount;
    }

    public sealed class EntityHit
    {
        public string Id = "";
        public string RegionId = "";
        public GridPos Pos;
        public List<string> Tags = new List<string>();
    }

    public sealed class EntitySearchResult
    {
        public int Total;
        public List<EntityHit> Entities = new List<EntityHit>();
    }

    public sealed class EntityFilter
    {
        public List<string>? Tags;
        public string? RegionId;
        public GridPos? NearPos;
        public int NearRadius;              // Manhattan 거리
        public string? HasComponent;
    }

    public sealed class EntityView
    {
        public string Id = "";
        /// <summary>SchemaName → Component. 직렬화는 프로토콜 계층 소관.</summary>
        public SortedDictionary<string, IComponent> Components =
            new SortedDictionary<string, IComponent>(StringComparer.Ordinal);
    }

    public sealed class SimReport
    {
        public int TicksRun;
        public long FinalTick;
        public string StateHash = "";
        /// <summary>이벤트 타입 → 발생 수. 링버퍼 초과 시 부분 집계일 수 있다.</summary>
        public SortedDictionary<string, int> EventSummary =
            new SortedDictionary<string, int>(StringComparer.Ordinal);
    }

    public sealed class WorldQueryService
    {
        private readonly WorldHost _host;

        public WorldQueryService(WorldHost host) { _host = host; }

        private WorldState World => _host.ActiveTx?.Staging.World ?? _host.Live.World;

        public WorldSummary GetSummary()
        {
            var w = World;
            return new WorldSummary
            {
                WorldId = w.Meta.WorldId,
                Tick = w.Tick,
                SpatialMode = SpatialModeName(w.Meta.Mode),
                RegionCount = w.Regions.Count,
                EntityCount = w.Entities.AliveCount,
                StateHash = $"{w.ComputeStateHash():x16}",
            };
        }

        public RegionView? GetRegion(string regionId)
        {
            var w = World;
            if (!w.Regions.TryGetValue(regionId, out var region))
                return null;

            int entityCount = 0;
            foreach (var kv in w.Components.Store<GridPosition>().Ordered())
                if (kv.Value.RegionId == regionId)
                    entityCount++;

            int blocked = 0;
            var collision = region.ExportCollision();
            for (int i = 0; i < collision.Length; i++)
                if (collision[i] != 0)
                    blocked++;

            return new RegionView
            {
                RegionId = regionId,
                Width = region.Width,
                Height = region.Height,
                EntityCount = entityCount,
                BlockedCount = blocked,
            };
        }

        public EntitySearchResult Search(EntityFilter filter, int offset, int limit)
        {
            var w = World;
            var result = new EntitySearchResult();
            var positions = w.Components.Store<GridPosition>();
            var tags = w.Components.Store<Tags>();

            foreach (var id in w.Entities.OrderedAlive())
            {
                if (!positions.TryGet(id, out var gp))
                    continue;
                if (filter.RegionId != null && gp.RegionId != filter.RegionId)
                    continue;
                if (filter.NearPos != null
                    && gp.Value.ManhattanTo(filter.NearPos.Value) > filter.NearRadius)
                    continue;
                if (filter.HasComponent != null
                    && (!w.Components.HasSchema(filter.HasComponent)
                        || !w.Components.StoreByName(filter.HasComponent).Has(id)))
                    continue;
                if (filter.Tags != null && filter.Tags.Count > 0)
                {
                    if (!tags.TryGet(id, out var t))
                        continue;
                    bool all = true;
                    foreach (var required in filter.Tags)
                        if (!t.Values.Contains(required)) { all = false; break; }
                    if (!all)
                        continue;
                }

                result.Total++;
                if (result.Total > offset && result.Entities.Count < limit)
                {
                    var hit = new EntityHit { Id = id.ToString(), RegionId = gp.RegionId, Pos = gp.Value };
                    if (tags.TryGet(id, out var hitTags))
                        hit.Tags.AddRange(hitTags.Values);
                    result.Entities.Add(hit);
                }
            }
            return result;
        }

        public EntityView? Get(string entityIdText)
        {
            if (!EntityId.TryParse(entityIdText, out var id) || !World.Entities.IsAlive(id))
                return null;
            var view = new EntityView { Id = entityIdText };
            foreach (var store in World.Components.Ordered())
                if (store.Has(id))
                    view.Components[store.SchemaName] = store.GetBoxed(id);
            return view;
        }

        public PathResult FindPath(string regionId, GridPos from, GridPos to)
        {
            var w = World;
            return w.Regions.TryGetValue(regionId, out var region)
                ? GridPathfinder.FindPath(region, from, to)
                : new PathResult();
        }

        public ValidationReport GetLastValidationReport() =>
            _host.Validation.LastReport ?? new ValidationReport();

        private static string SpatialModeName(SpatialMode mode) => mode switch
        {
            SpatialMode.Grid2D => "grid2d",
            SpatialMode.Free2D => "free2d",
            SpatialMode.Grid3D => "grid3d",
            _ => "free3d",
        };
    }

    public sealed class WorldCommandService
    {
        private readonly WorldHost _host;
        private readonly ActorRef _agent;
        private int _cmdCounter;

        public WorldCommandService(WorldHost host, string agentId)
        {
            _host = host;
            _agent = new ActorRef(ActorKind.AiAgent, agentId);
        }

        public (bool Ok, string? TxId, string? ErrorCode) BeginTransaction()
        {
            var begin = _host.Begin();
            return begin.Ok ? (true, begin.Tx!.TxId, null) : (false, null, begin.ErrorCode);
        }

        public CommandResult Spawn(string txId, string regionId, GridPos pos,
            List<IComponent> components, string traceId)
        {
            var tx = Resolve(txId);
            if (tx == null)
                return CommandResult.Fail(NextId(), ErrorCodes.TxNotFound, $"unknown tx: {txId}");
            return Execute(tx, CoreCommands.SpawnEntity, new SpawnEntityPayload
            {
                RegionId = regionId, Pos = pos, Components = components,
            }, traceId);
        }

        public CommandResult Move(string txId, string entityId, GridPos target, string traceId)
        {
            var tx = Resolve(txId);
            if (tx == null)
                return CommandResult.Fail(NextId(), ErrorCodes.TxNotFound, $"unknown tx: {txId}");
            if (!EntityId.TryParse(entityId, out var id))
                return CommandResult.Fail(NextId(), ErrorCodes.InvalidArgs, $"bad entity id: {entityId}");
            return Execute(tx, CoreCommands.MoveEntity,
                new MoveEntityPayload { Entity = id, Target = target }, traceId);
        }

        public CommandResult SetComponent(string txId, string entityId, IComponent component, string traceId)
        {
            var tx = Resolve(txId);
            if (tx == null)
                return CommandResult.Fail(NextId(), ErrorCodes.TxNotFound, $"unknown tx: {txId}");
            if (!EntityId.TryParse(entityId, out var id))
                return CommandResult.Fail(NextId(), ErrorCodes.InvalidArgs, $"bad entity id: {entityId}");
            return Execute(tx, CoreCommands.SetComponent,
                new SetComponentPayload { Entity = id, Component = component }, traceId);
        }

        public CommandResult SetGlobal(string txId, string key, string value, string traceId)
        {
            var tx = Resolve(txId);
            if (tx == null)
                return CommandResult.Fail(NextId(), ErrorCodes.TxNotFound, $"unknown tx: {txId}");
            return Execute(tx, CoreCommands.SetGlobal,
                new SetGlobalPayload { Key = key, Value = value }, traceId);
        }

        public CommandResult Destroy(string txId, string entityId, string traceId)
        {
            var tx = Resolve(txId);
            if (tx == null)
                return CommandResult.Fail(NextId(), ErrorCodes.TxNotFound, $"unknown tx: {txId}");
            if (!EntityId.TryParse(entityId, out var id))
                return CommandResult.Fail(NextId(), ErrorCodes.InvalidArgs, $"bad entity id: {entityId}");
            return Execute(tx, CoreCommands.DestroyEntity,
                new DestroyEntityPayload { Entity = id }, traceId);
        }

        public CommitResult Commit(string txId)
        {
            var tx = Resolve(txId);
            if (tx == null)
                return new CommitResult { Committed = false, ErrorCode = ErrorCodes.TxNotFound };
            return _host.Commit(tx);
        }

        public bool Rollback(string txId)
        {
            var tx = Resolve(txId);
            return tx != null && _host.Rollback(tx);
        }

        internal TransactionHandle? Resolve(string txId) =>
            _host.ActiveTx != null && _host.ActiveTx.TxId == txId ? _host.ActiveTx : null;

        private CommandResult Execute(TransactionHandle tx, string type, object payload, string traceId)
        {
            var scope = new ExecScope(_agent, traceId);
            return tx.Staging.Bus.Execute(new CommandEnvelope
            {
                CommandId = NextId(),
                Type = type,
                Source = _agent,
                Payload = payload,
            }, scope);
        }

        private string NextId() => $"svc_{++_cmdCounter}";
    }

    public sealed class SimulationService
    {
        private readonly WorldHost _host;
        private readonly WorldCommandService _commands;

        public SimulationService(WorldHost host, WorldCommandService commands)
        {
            _host = host;
            _commands = commands;
        }

        public (SimReport? Report, string? ErrorCode) Run(string txId, int ticks)
        {
            var tx = _commands.Resolve(txId);
            if (tx == null)
                return (null, ErrorCodes.TxNotFound);

            var world = tx.Staging.World;
            long startSeq = world.EventSeq;
            tx.Staging.Simulator.RunTicks(ticks);

            var report = new SimReport
            {
                TicksRun = ticks,
                FinalTick = world.Tick,
                StateHash = $"{world.ComputeStateHash():x16}",
            };
            foreach (var e in world.Events.All())
            {
                if (e.Seq <= startSeq)
                    continue;
                report.EventSummary.TryGetValue(e.Type, out var count);
                report.EventSummary[e.Type] = count + 1;
            }
            return (report, null);
        }
    }

    public sealed class ValidationFacade
    {
        private readonly WorldHost _host;
        private readonly WorldCommandService _commands;

        public ValidationFacade(WorldHost host, WorldCommandService commands)
        {
            _host = host;
            _commands = commands;
        }

        public (ValidationReport? Report, string? ErrorCode) Run(string txId)
        {
            var tx = _commands.Resolve(txId);
            if (tx == null)
                return (null, ErrorCodes.TxNotFound);
            return (_host.Validation.Run(tx.Staging.World,
                ValidationScope.World, ValidationScope.Navigation), null);
        }
    }
}
