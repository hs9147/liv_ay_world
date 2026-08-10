using System.Collections.Generic;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Hashing;
using LivAy.World.Kernel.Plugins;
using LivAy.World.Kernel.Simulation;
using LivAy.World.Kernel.Validation;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.Plugin.Interaction
{
    /// <summary>상호작용 대상. 거리·쿨다운 판정은 커널 Command 검증에서 이뤄진다.</summary>
    [ComponentSchema("Interactable", 1)]
    public sealed class Interactable : IComponent
    {
        public string InteractionId = "";
        /// <summary>상호작용 가능 최대 Manhattan 거리(타일).</summary>
        public int Radius = 1;
        public int CooldownTicks;
        public int RemainingCooldown;

        public void HashInto(StateHasher h)
        {
            h.Add(InteractionId);
            h.Add(Radius);
            h.Add(CooldownTicks);
            h.Add(RemainingCooldown);
        }

        public IComponent Clone() => new Interactable
        {
            InteractionId = InteractionId,
            Radius = Radius,
            CooldownTicks = CooldownTicks,
            RemainingCooldown = RemainingCooldown,
        };
    }

    public sealed class InteractPayload
    {
        public EntityId Actor;
        public EntityId Target;
    }

    /// <summary>쿨다운 감소. Plugin System은 Core System 이후에 실행된다.</summary>
    public sealed class CooldownSystem : ISystem
    {
        public string Id => "interaction.cooldown";

        public void Update(SimContext ctx)
        {
            foreach (var kv in ctx.World.Components.Store<Interactable>().Ordered())
                if (kv.Value.RemainingCooldown > 0)
                    kv.Value.RemainingCooldown--;
        }
    }

    /// <summary>Interactable이 차단 셀 위에 있으면 접근 불가이므로 경고한다.</summary>
    public sealed class PlacementValidator : IValidator
    {
        public string Id => "interaction.placement";
        public ValidationScope Scope => ValidationScope.World;

        public void Run(WorldState world, ValidationReport report)
        {
            var positions = world.Components.Store<GridPosition>();
            foreach (var kv in world.Components.Store<Interactable>().Ordered())
            {
                if (!positions.TryGet(kv.Key, out var gp))
                    continue;
                if (!world.Regions.TryGetValue(gp.RegionId, out var region))
                    continue;
                if (region.IsBlocked(gp.Value))
                    report.Issues.Add(new ValidationIssue
                    {
                        ValidatorId = Id,
                        Severity = IssueSeverity.Warning,
                        Code = InteractionErrors.Unreachable,
                        Message = $"{kv.Key}: 차단 셀 {gp.Value}의 Interactable — 접근 불가",
                        Entity = kv.Key,
                        RegionId = gp.RegionId,
                    });
            }
        }
    }

    public static class InteractionErrors
    {
        public const string OutOfRange = "INTERACTION_OUT_OF_RANGE";
        public const string OnCooldown = "INTERACTION_ON_COOLDOWN";
        public const string Unreachable = "INTERACTION_UNREACHABLE";
    }

    /// <summary>
    /// 공식 Plugin — Kernel 재컴파일 없이 Component·System·Command·Validator를 추가한다
    /// (성공 기준 5). 네트워크 권한 없음 (D-10).
    /// </summary>
    public sealed class InteractionPlugin : IWorldPlugin
    {
        public const string PluginId = "interaction";
        public const string InteractCommand = "interaction.interact";
        public const string TriggeredEvent = "interaction.TRIGGERED";

        public PluginManifest Manifest { get; } = new PluginManifest
        {
            Id = PluginId,
            Version = "0.1.0",
            RuntimeVersion = "1.x",
            SupportedSpatialModes = { SpatialMode.Grid2D, SpatialMode.Grid3D },
            Permissions =
            {
                PluginPermission.WorldRead,
                PluginPermission.WorldWrite,
                PluginPermission.EventEmit,
            },
        };

        public void Register(IPluginRegistrar r)
        {
            r.AddComponent<Interactable>();
            r.AddSystem(new CooldownSystem());
            r.AddValidator(new PlacementValidator());
            r.AddCommand(new CommandDescriptor(
                InteractCommand, Validate, Execute,
                requiredPermissions: new[]
                {
                    PluginPermission.WorldWrite,
                    PluginPermission.EventEmit,
                }));
        }

        private static (string, string)? Validate(CommandContext ctx, object payload)
        {
            if (!(payload is InteractPayload p))
                return (ErrorCodes.InvalidArgs, "payload must be InteractPayload");
            if (!ctx.World.Entities.IsAlive(p.Actor) || !ctx.World.Entities.IsAlive(p.Target))
                return (ErrorCodes.EntityNotFound, "actor 또는 target이 없다");

            if (!ctx.World.Components.Store<Interactable>().TryGet(p.Target, out var target))
                return (ErrorCodes.MissingComponent, $"Interactable not on {p.Target}");

            // 순서: 존재 → 능력 → 공간 → 시간.
            // 거리 초과는 호출자의 실수(replannable — 접근 후 재시도)이고 쿨다운은
            // 타이밍 문제(retryable — 대기 후 재시도)다. 더 근본적인 쪽을 먼저 보고한다.
            var positions = ctx.World.Components.Store<GridPosition>();
            if (!positions.TryGet(p.Actor, out var actorPos)
                || !positions.TryGet(p.Target, out var targetPos))
                return (ErrorCodes.MissingComponent, "GridPosition이 필요하다");
            if (actorPos.RegionId != targetPos.RegionId)
                return (InteractionErrors.OutOfRange, "다른 Region의 대상");
            if (actorPos.Value.ManhattanTo(targetPos.Value) > target.Radius)
                return (InteractionErrors.OutOfRange,
                    $"거리 {actorPos.Value.ManhattanTo(targetPos.Value)} > 반경 {target.Radius}");

            if (target.RemainingCooldown > 0)
                return (InteractionErrors.OnCooldown,
                    $"쿨다운 {target.RemainingCooldown} tick 남음");

            return null;
        }

        private static void Execute(CommandContext ctx, object payload, CommandResult result)
        {
            var p = (InteractPayload)payload;
            var target = ctx.World.Components.Store<Interactable>().Get(p.Target);
            target.RemainingCooldown = target.CooldownTicks;

            ctx.Events.EmitWithData(TriggeredEvent, p.Actor,
                ("target", p.Target.ToString()),
                ("interactionId", target.InteractionId));
        }
    }
}
