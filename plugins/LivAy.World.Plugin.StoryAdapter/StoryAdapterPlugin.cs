using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.Plugins;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.Plugin.StoryAdapter
{
    // ── Command Payload (schemas/story-adapter/story-adapter-contract.md §산출물 3) ──

    public sealed class CastMember
    {
        public string CharacterId = "";
        public string TemplateId = "";
        public bool HasSpawn;
        public GridPos Spawn;
    }

    public sealed class EnterScenePayload
    {
        public string SceneId = "";
        public string RegionId = "";
        public List<CastMember> Cast = new List<CastMember>();
    }

    /// <summary>
    /// 지정된 필드만 갱신한다. 값은 backend가 이미 클램핑한 0~100 절대값이지만,
    /// 신뢰 경계를 넘어오므로 Command 검증에서 다시 확인한다 (기획서 §10 이중 방어).
    /// </summary>
    public sealed class ApplyStateDeltaPayload
    {
        public string CharacterId = "";
        public int? Joy, Anger, Sorrow, Pleasure;
        public SortedDictionary<string, int> Affinity =
            new SortedDictionary<string, int>(StringComparer.Ordinal);
        public SortedDictionary<string, int> Hostility =
            new SortedDictionary<string, int>(StringComparer.Ordinal);
    }

    public sealed class SetProgressPayload
    {
        public string EventId = "";
        public int Value;
    }

    public sealed class SetFlagPayload
    {
        public string FlagId = "";
        public bool Value;
    }

    public static class StoryErrors
    {
        public const string UnknownCharacter = "STORY_UNKNOWN_CHARACTER";
        public const string ValueOutOfRange = "STORY_VALUE_OUT_OF_RANGE";
    }

    /// <summary>
    /// Story Manager(backend)의 장면 결과를 World Command로 옮기는 순수 변환기 (설계서 §10).
    /// 네트워크 권한이 없다 — ScenePayload 수신과 Event 요약 송신은 앱 셸이 담당한다 (D-10).
    /// </summary>
    public sealed class StoryAdapterPlugin : IWorldPlugin
    {
        public const string PluginId = "story";
        public const string EnterScene = "story.enter_scene";
        public const string ApplyStateDelta = "story.apply_state_delta";
        public const string SetProgress = "story.set_progress";
        public const string SetFlag = "story.set_flag";
        public const string SceneEnteredEvent = "story.SCENE_ENTERED";
        public const string StateChangedEvent = "story.STATE_CHANGED";

        /// <summary>characterId → EntityId 매핑. Globals에 두어 Snapshot·Clone을 함께 탄다.</summary>
        private const string CastKeyPrefix = "plugin.story.char.";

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
                PluginPermission.EntitySpawn,
                PluginPermission.EventEmit,
            },
        };

        public void Register(IPluginRegistrar r)
        {
            r.AddComponent<NarrativeState>();

            var write = new[] { PluginPermission.WorldWrite, PluginPermission.EventEmit };
            r.AddCommand(new CommandDescriptor(EnterScene, ValidateEnterScene, ExecuteEnterScene,
                requiredPermissions: new[]
                {
                    PluginPermission.WorldWrite,
                    PluginPermission.EntitySpawn,
                    PluginPermission.EventEmit,
                }));
            r.AddCommand(new CommandDescriptor(ApplyStateDelta, ValidateDelta, ExecuteDelta,
                requiredPermissions: write));
            r.AddCommand(new CommandDescriptor(SetProgress, ValidateProgress, ExecuteProgress,
                requiredPermissions: write));
            r.AddCommand(new CommandDescriptor(SetFlag, ValidateFlag, ExecuteFlag,
                requiredPermissions: write));
        }

        // ── characterId ↔ EntityId ──

        public static EntityId? FindCharacter(WorldState world, string characterId)
        {
            if (!world.Globals.TryGetValue(CastKeyPrefix + characterId, out var text))
                return null;
            return EntityId.TryParse(text, out var id) && world.Entities.IsAlive(id)
                ? id
                : (EntityId?)null;
        }

        private static void BindCharacter(WorldState world, string characterId, EntityId id) =>
            world.Globals[CastKeyPrefix + characterId] = id.ToString();

        // ── story.enter_scene ──

        private static (string, string)? ValidateEnterScene(CommandContext ctx, object payload)
        {
            if (!(payload is EnterScenePayload p) || p.SceneId.Length == 0)
                return (ErrorCodes.InvalidArgs, "payload must be EnterScenePayload with sceneId");
            if (!ctx.World.Regions.TryGetValue(p.RegionId, out var region))
                return (ErrorCodes.RegionNotFound, $"region not found: {p.RegionId}");

            foreach (var member in p.Cast)
            {
                if (member.CharacterId.Length == 0)
                    return (ErrorCodes.InvalidArgs, "cast의 characterId가 비었다");
                if (!member.HasSpawn)
                    continue;
                if (!region.InBounds(member.Spawn))
                    return (ErrorCodes.OutOfBounds, $"{member.CharacterId}: {member.Spawn} 경계 밖");
                if (region.IsBlocked(member.Spawn))
                    return (ErrorCodes.TileBlocked, $"{member.CharacterId}: {member.Spawn} 차단됨");
            }
            return null;
        }

        private static void ExecuteEnterScene(CommandContext ctx, object payload, CommandResult result)
        {
            var p = (EnterScenePayload)payload;
            var positions = ctx.World.Components.Store<GridPosition>();

            foreach (var member in p.Cast)
            {
                var existing = FindCharacter(ctx.World, member.CharacterId);
                if (existing != null)
                {
                    // 이미 등장한 캐릭터는 재배치한다 — 중복 spawn을 만들지 않는다
                    if (member.HasSpawn && positions.TryGet(existing.Value, out var gp))
                    {
                        gp.RegionId = p.RegionId;
                        gp.Value = member.Spawn;
                    }
                    continue;
                }

                var id = ctx.World.Entities.Create();
                positions.Set(id, new GridPosition
                {
                    RegionId = p.RegionId,
                    Value = member.HasSpawn ? member.Spawn : default,
                });
                ctx.World.Components.Store<NarrativeState>()
                    .Set(id, new NarrativeState { CharacterId = member.CharacterId });
                ctx.World.Components.Store<VisualRef>()
                    .Set(id, new VisualRef { AssetId = member.TemplateId });
                ctx.World.Components.Store<Tags>()
                    .Set(id, new Tags { Values = { "story", "character" } });

                BindCharacter(ctx.World, member.CharacterId, id);
                result.CreatedEntities.Add(id);
            }

            ctx.Events.Emit(SceneEnteredEvent, null,
                ("sceneId", p.SceneId),
                ("regionId", p.RegionId),
                ("castCount", p.Cast.Count.ToString()));
        }

        // ── story.apply_state_delta ──

        private static (string, string)? ValidateDelta(CommandContext ctx, object payload)
        {
            if (!(payload is ApplyStateDeltaPayload p))
                return (ErrorCodes.InvalidArgs, "payload must be ApplyStateDeltaPayload");
            if (FindCharacter(ctx.World, p.CharacterId) == null)
                return (StoryErrors.UnknownCharacter,
                    $"등장하지 않은 캐릭터: {p.CharacterId} — enter_scene이 선행되어야 한다");

            foreach (var value in new[] { p.Joy, p.Anger, p.Sorrow, p.Pleasure })
                if (value != null && (value < NarrativeState.MinValue || value > NarrativeState.MaxValue))
                    return (StoryErrors.ValueOutOfRange, $"감정 값 {value}는 0~100 범위 밖");
            foreach (var map in new[] { p.Affinity, p.Hostility })
                foreach (var kv in map)
                    if (kv.Value < NarrativeState.MinValue || kv.Value > NarrativeState.MaxValue)
                        return (StoryErrors.ValueOutOfRange,
                            $"{kv.Key} 관계 값 {kv.Value}는 0~100 범위 밖");
            return null;
        }

        private static void ExecuteDelta(CommandContext ctx, object payload, CommandResult result)
        {
            var p = (ApplyStateDeltaPayload)payload;
            var id = FindCharacter(ctx.World, p.CharacterId)!.Value;
            var state = ctx.World.Components.Store<NarrativeState>().Get(id);

            if (p.Joy != null) state.Joy = NarrativeState.Clamp(p.Joy.Value);
            if (p.Anger != null) state.Anger = NarrativeState.Clamp(p.Anger.Value);
            if (p.Sorrow != null) state.Sorrow = NarrativeState.Clamp(p.Sorrow.Value);
            if (p.Pleasure != null) state.Pleasure = NarrativeState.Clamp(p.Pleasure.Value);

            foreach (var kv in p.Affinity)
                state.Affinity[kv.Key] = NarrativeState.Clamp(kv.Value);
            foreach (var kv in p.Hostility)
                state.Hostility[kv.Key] = NarrativeState.Clamp(kv.Value);

            ctx.Events.Emit(StateChangedEvent, id, ("characterId", p.CharacterId));
        }

        // ── story.set_progress / story.set_flag ──

        private static (string, string)? ValidateProgress(CommandContext ctx, object payload)
        {
            if (!(payload is SetProgressPayload p) || p.EventId.Length == 0)
                return (ErrorCodes.InvalidArgs, "payload must be SetProgressPayload with eventId");
            if (p.Value < 0)
                return (StoryErrors.ValueOutOfRange, $"진행도 {p.Value}는 음수일 수 없다");
            return null;
        }

        private static void ExecuteProgress(CommandContext ctx, object payload, CommandResult result)
        {
            var p = (SetProgressPayload)payload;
            ctx.World.Globals[$"story.progress.{p.EventId}"] = p.Value.ToString();
        }

        private static (string, string)? ValidateFlag(CommandContext ctx, object payload) =>
            payload is SetFlagPayload p && p.FlagId.Length > 0
                ? null
                : (ErrorCodes.InvalidArgs, "payload must be SetFlagPayload with flagId");

        private static void ExecuteFlag(CommandContext ctx, object payload, CommandResult result)
        {
            var p = (SetFlagPayload)payload;
            ctx.World.Globals[$"story.flag.{p.FlagId}"] = p.Value ? "true" : "false";
        }
    }
}
