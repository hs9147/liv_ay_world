using System.Collections.Generic;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Events;
using LivAy.World.Kernel.Math;

namespace LivAy.World.Kernel.Commands
{
    // ── Core Command Payloads ──

    public sealed class SpawnEntityPayload
    {
        public string RegionId = "";
        public GridPos Pos;
        /// <summary>GridPosition 외 추가 Component. GridPosition은 spawn이 직접 부여한다.</summary>
        public List<IComponent> Components = new List<IComponent>();
    }

    public sealed class MoveEntityPayload : IEntityTargetCommand
    {
        public EntityId Entity;
        EntityId IEntityTargetCommand.TargetEntity => Entity;
        public GridPos Target;
    }

    public sealed class DestroyEntityPayload
    {
        public EntityId Entity;
    }

    public sealed class SetGlobalPayload
    {
        public string Key = "";
        public string Value = "";
    }

    public sealed class SetComponentPayload
    {
        public EntityId Entity;
        public IComponent Component = null!;
    }

    /// <summary>Core Command 4종: spawn_entity / move_entity / destroy_entity / set_global.</summary>
    public static class CoreCommands
    {
        public const string SpawnEntity = "spawn_entity";
        public const string MoveEntity = "move_entity";
        public const string DestroyEntity = "destroy_entity";
        public const string SetGlobal = "set_global";
        public const string SetComponent = "set_component";

        public static void Register(CommandRegistry registry)
        {
            registry.Register(new CommandDescriptor(SpawnEntity, ValidateSpawn, ExecuteSpawn));
            registry.Register(new CommandDescriptor(MoveEntity, ValidateMove, ExecuteMove));
            registry.Register(new CommandDescriptor(DestroyEntity, ValidateDestroy, ExecuteDestroy));
            registry.Register(new CommandDescriptor(SetGlobal, ValidateSetGlobal, ExecuteSetGlobal));
            registry.Register(new CommandDescriptor(SetComponent, ValidateSetComponent, ExecuteSetComponent));
        }

        // ── spawn_entity ──

        private static (string, string)? ValidateSpawn(CommandContext ctx, object payload)
        {
            if (!(payload is SpawnEntityPayload p))
                return (ErrorCodes.InvalidArgs, "payload must be SpawnEntityPayload");
            if (!ctx.World.Regions.TryGetValue(p.RegionId, out var region))
                return (ErrorCodes.RegionNotFound, $"region not found: {p.RegionId}");
            if (!region.InBounds(p.Pos))
                return (ErrorCodes.OutOfBounds, $"position {p.Pos} out of bounds in {p.RegionId}");
            if (region.IsBlocked(p.Pos))
                return (ErrorCodes.TileBlocked, $"position {p.Pos} is blocked in {p.RegionId}");
            foreach (var c in p.Components)
            {
                if (c is GridPosition)
                    return (ErrorCodes.InvalidArgs, "GridPosition은 spawn이 직접 부여한다");
                var reject = RejectUnhonoredPersistence(c);
                if (reject != null)
                    return reject;
            }
            return null;
        }

        private static void ExecuteSpawn(CommandContext ctx, object payload, CommandResult result)
        {
            var p = (SpawnEntityPayload)payload;
            var id = ctx.World.Entities.Create();

            // Payload의 인스턴스를 그대로 붙이면 Command Log가 불변이 아니게 된다 —
            // 이후 System이 컴포넌트를 변형하면 로그에 담긴 값도 함께 바뀌어
            // Replay가 다른 초기 상태에서 출발한다 (성공 기준 6 위반).
            foreach (var c in p.Components)
                ctx.World.Components.StoreFor(c).SetBoxed(id, c.Clone());

            result.CreatedEntities.Add(id);
            // 좌표는 ENTITY_MOVED와 같은 자리(X·Y)에 싣는다 — 소비자가 이벤트마다
            // 다른 규약을 알아야 하면 계약이 아니다.
            ctx.Events.EmitWithPositionData(CoreEvents.EntitySpawned, id, p.Pos.X, p.Pos.Y,
                "regionId", p.RegionId);

            // 배치는 EntityPlacement로만 한다 — REGION_ENTERED 발행을 빠뜨리지 않기
            // 위해서다. ENTITY_SPAWNED 뒤에 오는 순서가 읽는 쪽에 자연스럽다.
            WorldModel.EntityPlacement.Place(ctx.World, ctx.Events, id, p.RegionId, p.Pos);
        }

        // ── move_entity ──

        private static (string, string)? ValidateMove(CommandContext ctx, object payload)
        {
            if (!(payload is MoveEntityPayload p))
                return (ErrorCodes.InvalidArgs, "payload must be MoveEntityPayload");
            return ValidateMoveTarget(ctx.World, p.Entity, p.Target);
        }

        public static (string, string)? ValidateMoveTarget(WorldModel.WorldState world, EntityId entity, GridPos target)
        {
            if (!world.Entities.IsAlive(entity))
                return (ErrorCodes.EntityNotFound, $"entity not alive: {entity}");
            foreach(var store in world.Components.Ordered())
                if(typeof(LivAy.World.Kernel.Simulation.IMovementLock).IsAssignableFrom(store.ComponentType) && store.Has(entity)
                    && ((LivAy.World.Kernel.Simulation.IMovementLock)store.GetBoxed(entity)).MovementLocked(world.Tick))
                    return (ErrorCodes.InvalidArgs,"상호작용이 끝난 뒤 이동할 수 있다");
            if (!world.Components.Store<Movement>().Has(entity))
                return (ErrorCodes.MissingComponent, $"Movement not on {entity}");
            if (!world.Components.Store<GridPosition>().TryGet(entity, out var gp))
                return (ErrorCodes.MissingComponent, $"GridPosition not on {entity}");
            if (!world.Regions.TryGetValue(gp.RegionId, out var region))
                return (ErrorCodes.RegionNotFound, "movement region no longer exists");
            if (!region.InBounds(target))
                return (ErrorCodes.OutOfBounds, $"target {target} out of bounds");
            if (region.IsBlocked(target))
                return (ErrorCodes.TileBlocked, $"target {target} is blocked");
            return null;
        }

        private static void ExecuteMove(CommandContext ctx, object payload, CommandResult result)
        {
            var p = (MoveEntityPayload)payload;
            ApplyMoveTarget(ctx.World, p.Entity, p.Target);
        }

        public static void ApplyMoveTarget(WorldModel.WorldState world, EntityId entity, GridPos target)
        {
            var movement = world.Components.Store<Movement>().Get(entity);
            movement.HasTarget = true;
            movement.Target = target;
        }

        // ── destroy_entity ──

        private static (string, string)? ValidateDestroy(CommandContext ctx, object payload)
        {
            if (!(payload is DestroyEntityPayload p))
                return (ErrorCodes.InvalidArgs, "payload must be DestroyEntityPayload");
            if (!ctx.World.Entities.IsAlive(p.Entity))
                return (ErrorCodes.EntityNotFound, $"entity not alive: {p.Entity}");
            return null;
        }

        private static void ExecuteDestroy(CommandContext ctx, object payload, CommandResult result)
        {
            var p = (DestroyEntityPayload)payload;
            ctx.World.Components.RemoveAll(p.Entity);
            ctx.World.Entities.Destroy(p.Entity);
            ctx.Events.Emit(CoreEvents.EntityDestroyed, p.Entity);
        }

        // ── set_global ──

        private static (string, string)? ValidateSetGlobal(CommandContext ctx, object payload)
        {
            if (!(payload is SetGlobalPayload p))
                return (ErrorCodes.InvalidArgs, "payload must be SetGlobalPayload");
            if (string.IsNullOrEmpty(p.Key))
                return (ErrorCodes.InvalidArgs, "key must not be empty");
            return null;
        }

        private static void ExecuteSetGlobal(CommandContext ctx, object payload, CommandResult result)
        {
            var p = (SetGlobalPayload)payload;
            ctx.World.Globals[p.Key] = p.Value;
            ctx.Events.EmitWithData(CoreEvents.PropertyChanged, null, ("key", p.Key));
        }

        // ── set_component ──

        private static (string, string)? ValidateSetComponent(CommandContext ctx, object payload)
        {
            if (!(payload is SetComponentPayload p) || p.Component == null)
                return (ErrorCodes.InvalidArgs, "payload must be SetComponentPayload");
            if (!ctx.World.Entities.IsAlive(p.Entity))
                return (ErrorCodes.EntityNotFound, $"entity not alive: {p.Entity}");
            if (p.Component is GridPosition)
                return (ErrorCodes.InvalidArgs, "GridPosition은 move_entity로만 변경한다");
            var persistenceReject = RejectUnhonoredPersistence(p.Component);
            if (persistenceReject != null)
                return persistenceReject;
            try { ctx.World.Components.StoreFor(p.Component); }
            catch (System.InvalidOperationException)
            {
                return (ErrorCodes.InvalidArgs, $"unregistered component: {p.Component.GetType().Name}");
            }
            return null;
        }

        /// <summary>
        /// `Persistence.Save=false`를 거절한다. **스냅샷이 그 값을 아직 지키지 않는다** —
        /// 받아 두고 무시하면 "저장되지 않는다"고 믿고 대량으로 만든 엔티티가 전부
        /// 스냅샷에 실린다. 지키지 못할 약속을 받지 않는 쪽이 낫다.
        ///
        /// 구현하려면 인코드에서 엔티티를 빼는 것만으로는 부족하다 — Entity 테이블의
        /// alive·free·generation을 함께 손봐야 하고(안 그러면 컴포넌트 없는 유령이 남는다),
        /// 저장 경계를 사이에 둔 해시 대조의 비교 대상 정의도 바뀐다. 요구가 생기면 그때
        /// 그 값을 치른다.
        /// </summary>
        private static (string, string)? RejectUnhonoredPersistence(IComponent c) =>
            c is Domain.Components.Persistence { Save: false }
                ? (ErrorCodes.PersistenceUnsupported,
                   "Persistence.Save=false는 아직 스냅샷이 지키지 않는다 — 받아 두고 무시하지 않는다")
                : ((string, string)?)null;

        private static void ExecuteSetComponent(CommandContext ctx, object payload, CommandResult result)
        {
            var p = (SetComponentPayload)payload;
            // spawn과 같은 이유로 복사해서 붙인다 (Command Log 불변성)
            ctx.World.Components.StoreFor(p.Component).SetBoxed(p.Entity, p.Component.Clone());
            ctx.Events.EmitWithData(CoreEvents.PropertyChanged, p.Entity,
                ("component", ctx.World.Components.StoreFor(p.Component).SchemaName));
        }
    }
}
