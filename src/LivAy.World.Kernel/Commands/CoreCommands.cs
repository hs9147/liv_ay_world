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

    public sealed class MoveEntityPayload
    {
        public EntityId Entity;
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

    /// <summary>Core Command 4종: spawn_entity / move_entity / destroy_entity / set_global.</summary>
    public static class CoreCommands
    {
        public const string SpawnEntity = "spawn_entity";
        public const string MoveEntity = "move_entity";
        public const string DestroyEntity = "destroy_entity";
        public const string SetGlobal = "set_global";

        public static void Register(CommandRegistry registry)
        {
            registry.Register(new CommandDescriptor(SpawnEntity, ValidateSpawn, ExecuteSpawn));
            registry.Register(new CommandDescriptor(MoveEntity, ValidateMove, ExecuteMove));
            registry.Register(new CommandDescriptor(DestroyEntity, ValidateDestroy, ExecuteDestroy));
            registry.Register(new CommandDescriptor(SetGlobal, ValidateSetGlobal, ExecuteSetGlobal));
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
                if (c is GridPosition)
                    return (ErrorCodes.InvalidArgs, "GridPosition은 spawn이 직접 부여한다");
            return null;
        }

        private static void ExecuteSpawn(CommandContext ctx, object payload, CommandResult result)
        {
            var p = (SpawnEntityPayload)payload;
            var id = ctx.World.Entities.Create();

            ctx.World.Components.Store<GridPosition>()
                .Set(id, new GridPosition { RegionId = p.RegionId, Value = p.Pos });
            foreach (var c in p.Components)
                ctx.World.Components.StoreFor(c).SetBoxed(id, c);

            result.CreatedEntities.Add(id);
            ctx.Events.Emit(CoreEvents.EntitySpawned, id,
                ("regionId", p.RegionId),
                ("x", p.Pos.X.ToString()),
                ("y", p.Pos.Y.ToString()));
        }

        // ── move_entity ──

        private static (string, string)? ValidateMove(CommandContext ctx, object payload)
        {
            if (!(payload is MoveEntityPayload p))
                return (ErrorCodes.InvalidArgs, "payload must be MoveEntityPayload");
            if (!ctx.World.Entities.IsAlive(p.Entity))
                return (ErrorCodes.EntityNotFound, $"entity not alive: {p.Entity}");
            if (!ctx.World.Components.Store<Movement>().Has(p.Entity))
                return (ErrorCodes.MissingComponent, $"Movement not on {p.Entity}");
            if (!ctx.World.Components.Store<GridPosition>().TryGet(p.Entity, out var gp))
                return (ErrorCodes.MissingComponent, $"GridPosition not on {p.Entity}");
            var region = ctx.World.GetRegion(gp.RegionId);
            if (!region.InBounds(p.Target))
                return (ErrorCodes.OutOfBounds, $"target {p.Target} out of bounds");
            if (region.IsBlocked(p.Target))
                return (ErrorCodes.TileBlocked, $"target {p.Target} is blocked");
            return null;
        }

        private static void ExecuteMove(CommandContext ctx, object payload, CommandResult result)
        {
            var p = (MoveEntityPayload)payload;
            var movement = ctx.World.Components.Store<Movement>().Get(p.Entity);
            movement.HasTarget = true;
            movement.Target = p.Target;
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
            ctx.Events.Emit(CoreEvents.PropertyChanged, null, ("key", p.Key));
        }
    }
}
