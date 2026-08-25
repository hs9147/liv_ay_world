using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Events;
using LivAy.World.Kernel.Ecs;
using System.Globalization;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.Persistence;
using LivAy.World.Kernel.Plugins;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.Plugin.StoryAdapter
{
    // ── Command Payload (schemas/story-adapter/story-adapter-contract.md §산출물 3) ──

    /// <summary>
    /// 평탄 필드 값 변환. 숫자는 <c>InvariantCulture</c>로 적는다 — 로케일에 따라
    /// 표기가 달라지면 같은 세계가 기계마다 다르게 저장된다.
    /// </summary>
    internal static class PortableFields
    {
        public static string Num(int value) => value.ToString(CultureInfo.InvariantCulture);

        public static int Int(string value) => int.Parse(value, CultureInfo.InvariantCulture);

        /// <summary>null이면 키를 아예 넣지 않는다 — "안 보냈다"와 "0을 보냈다"는 다르다.</summary>
        public static void WriteOptional(IDictionary<string, string> fields, string key, int? value)
        {
            if (value != null)
                fields[key] = Num(value.Value);
        }

        public static int? ReadOptional(IReadOnlyDictionary<string, string> fields, string key) =>
            fields.TryGetValue(key, out var raw) ? Int(raw) : (int?)null;
    }

    public sealed class CastMember
    {
        public string CharacterId = "";
        public string TemplateId = "";
        public bool HasSpawn;
        public GridPos Spawn;

        /// <summary>
        /// 이 인물이 <b>다른 인물의 몸 안에 있다</b>면 그 숙주의 characterId.
        /// 빙의한 인격은 자기 몸이 없으므로 GridPosition을 갖지 않는다 — 위치는
        /// 숙주의 것이고, 감정·관계만 따로 관리된다.
        /// </summary>
        public string HostCharacterId = "";
    }

    public sealed class EnterScenePayload : IPortable
    {
        public string SceneId = "";
        public string RegionId = "";
        public List<CastMember> Cast = new List<CastMember>();

        public void WriteFields(IDictionary<string, string> fields)
        {
            fields["sceneId"] = SceneId;
            fields["regionId"] = RegionId;
            fields["castCount"] = PortableFields.Num(Cast.Count);
            for (int i = 0; i < Cast.Count; i++)
            {
                string k = $"cast.{i}.";
                fields[k + "characterId"] = Cast[i].CharacterId;
                fields[k + "templateId"] = Cast[i].TemplateId;
                fields[k + "hostCharacterId"] = Cast[i].HostCharacterId;
                // 좌표는 있을 때만 적는다 — HasSchema=false와 "(0,0)에 있다"를 가른다.
                if (Cast[i].HasSpawn)
                {
                    fields[k + "x"] = PortableFields.Num(Cast[i].Spawn.X);
                    fields[k + "y"] = PortableFields.Num(Cast[i].Spawn.Y);
                }
            }
        }

        public void ReadFields(IReadOnlyDictionary<string, string> fields)
        {
            SceneId = fields["sceneId"];
            RegionId = fields["regionId"];
            Cast = new List<CastMember>();
            int count = PortableFields.Int(fields["castCount"]);
            for (int i = 0; i < count; i++)
            {
                string k = $"cast.{i}.";
                var member = new CastMember
                {
                    CharacterId = fields[k + "characterId"],
                    TemplateId = fields[k + "templateId"],
                    HostCharacterId = fields[k + "hostCharacterId"],
                };
                if (fields.TryGetValue(k + "x", out var x))
                {
                    member.HasSpawn = true;
                    member.Spawn = new GridPos(PortableFields.Int(x),
                        PortableFields.Int(fields[k + "y"]));
                }
                Cast.Add(member);
            }
        }
    }

    /// <summary>
    /// 지정된 필드만 갱신한다. 값은 backend가 이미 클램핑한 0~100 절대값이지만,
    /// 신뢰 경계를 넘어오므로 Command 검증에서 다시 확인한다 (기획서 §10 이중 방어).
    /// </summary>
    public sealed class ApplyStateDeltaPayload : IPortable
    {
        public string CharacterId = "";
        public int? Joy, Anger, Sadness, Pleasure;
        /// <summary>
        /// 상대 characterId → 바꿀 축만 담은 부분 갱신. backend
        /// <c>relationship_delta[]</c>가 축을 선택적으로 보내는 것과 같은 모양이다.
        /// </summary>
        public SortedDictionary<string, RelationDelta> Relations =
            new SortedDictionary<string, RelationDelta>(StringComparer.Ordinal);

        private const string RelationPrefix = "rel.";

        public void WriteFields(IDictionary<string, string> fields)
        {
            fields["characterId"] = CharacterId;
            PortableFields.WriteOptional(fields, "joy", Joy);
            PortableFields.WriteOptional(fields, "anger", Anger);
            PortableFields.WriteOptional(fields, "sadness", Sadness);
            PortableFields.WriteOptional(fields, "pleasure", Pleasure);
            foreach (var kv in Relations)
            {
                // 상대는 남기고 축은 보낸 것만 — 축이 전부 null인 상대도 보존해야 한다.
                fields[RelationPrefix + kv.Key] = "";
                string k = RelationPrefix + kv.Key + ".";
                PortableFields.WriteOptional(fields, k + "affection", kv.Value.Affection);
                PortableFields.WriteOptional(fields, k + "hostility", kv.Value.Hostility);
                PortableFields.WriteOptional(fields, k + "trust", kv.Value.Trust);
                PortableFields.WriteOptional(fields, k + "fear", kv.Value.Fear);
            }
        }

        public void ReadFields(IReadOnlyDictionary<string, string> fields)
        {
            CharacterId = fields["characterId"];
            Joy = PortableFields.ReadOptional(fields, "joy");
            Anger = PortableFields.ReadOptional(fields, "anger");
            Sadness = PortableFields.ReadOptional(fields, "sadness");
            Pleasure = PortableFields.ReadOptional(fields, "pleasure");
            Relations = new SortedDictionary<string, RelationDelta>(StringComparer.Ordinal);
            foreach (var kv in fields)
            {
                if (!kv.Key.StartsWith(RelationPrefix, StringComparison.Ordinal)
                    || kv.Key.IndexOf('.', RelationPrefix.Length) >= 0)
                    continue;   // 상대 표시 키만 — 축 키는 아래에서 이름으로 읽는다
                string target = kv.Key.Substring(RelationPrefix.Length);
                string k = kv.Key + ".";
                Relations[target] = new RelationDelta
                {
                    Affection = PortableFields.ReadOptional(fields, k + "affection"),
                    Hostility = PortableFields.ReadOptional(fields, k + "hostility"),
                    Trust = PortableFields.ReadOptional(fields, k + "trust"),
                    Fear = PortableFields.ReadOptional(fields, k + "fear"),
                };
            }
        }
    }

    /// <summary>지정된 축만 갱신한다 — null은 "이 축은 건드리지 않는다".</summary>
    public sealed class RelationDelta
    {
        public int? Affection, Hostility, Trust, Fear;
    }

    public sealed class SetProgressPayload : IPortable
    {
        public string EventId = "";
        public int Value;

        public void WriteFields(IDictionary<string, string> fields)
        {
            fields["eventId"] = EventId;
            fields["value"] = PortableFields.Num(Value);
        }

        public void ReadFields(IReadOnlyDictionary<string, string> fields)
        {
            EventId = fields["eventId"];
            Value = PortableFields.Int(fields["value"]);
        }
    }

    public sealed class SetFlagPayload : IPortable
    {
        public string FlagId = "";
        public bool Value;

        public void WriteFields(IDictionary<string, string> fields)
        {
            fields["flagId"] = FlagId;
            fields["value"] = Value ? "1" : "0";
        }

        public void ReadFields(IReadOnlyDictionary<string, string> fields)
        {
            FlagId = fields["flagId"];
            Value = fields["value"] == "1";
        }
    }

    /// <summary>
    /// backend의 char_links(temp→real 병합)에 대응한다. Story Manager는 원래 캐릭터
    /// 목록에 없는 인물에게 "temp_" ID를 주고, 이후 실제 인물로 판명되면 real ID로
    /// 병합한다(game_service의 _merge_char_state). World도 같이 옮기지 않으면
    /// 한 인물에 엔티티가 둘 생기고 temp 쪽이 고아로 남는다.
    /// </summary>
    /// <summary>
    /// 인물이 월드에서 빠진다. <b>죽음인지 단순 퇴장인지의 의미는 backend가 갖는다</b> —
    /// World는 "더 이상 이 세계에 없다"만 표현한다.
    /// </summary>
    public sealed class ExitScenePayload : IPortable
    {
        public string CharacterId = "";

        public void WriteFields(IDictionary<string, string> fields) =>
            fields["characterId"] = CharacterId;

        public void ReadFields(IReadOnlyDictionary<string, string> fields) =>
            CharacterId = fields["characterId"];
    }

    public sealed class MergeCharacterPayload : IPortable
    {
        public string TempCharacterId = "";
        public string RealCharacterId = "";

        public void WriteFields(IDictionary<string, string> fields)
        {
            fields["tempCharacterId"] = TempCharacterId;
            fields["realCharacterId"] = RealCharacterId;
        }

        public void ReadFields(IReadOnlyDictionary<string, string> fields)
        {
            TempCharacterId = fields["tempCharacterId"];
            RealCharacterId = fields["realCharacterId"];
        }
    }

    public sealed class BeginThinkingPayload : IPortable
    {
        public string CharacterId = "";
        /// <summary>생각의 상한 Tick. 응답이 영영 안 와도 인물이 멈춰 있지 않게 한다.</summary>
        public int MaxTicks;

        public void WriteFields(IDictionary<string, string> fields)
        {
            fields["characterId"] = CharacterId;
            fields["maxTicks"] = PortableFields.Num(MaxTicks);
        }

        public void ReadFields(IReadOnlyDictionary<string, string> fields)
        {
            CharacterId = fields["characterId"];
            MaxTicks = PortableFields.Int(fields["maxTicks"]);
        }
    }

    public sealed class EndThinkingPayload : IPortable
    {
        public string CharacterId = "";

        public void WriteFields(IDictionary<string, string> fields) =>
            fields["characterId"] = CharacterId;

        public void ReadFields(IReadOnlyDictionary<string, string> fields) =>
            CharacterId = fields["characterId"];
    }

    public static class StoryErrors
    {
        public const string UnknownCharacter = "STORY_UNKNOWN_CHARACTER";
        public const string ValueOutOfRange = "STORY_VALUE_OUT_OF_RANGE";
        public const string NoSpawnPoint = "STORY_NO_SPAWN_POINT";
        public const string AlreadyThinking = "STORY_ALREADY_THINKING";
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
        public const string MergeCharacter = "story.merge_character";
        public const string ExitScene = "story.exit_scene";
        public const string BeginThinking = "story.begin_thinking";
        public const string EndThinking = "story.end_thinking";
        public const string SceneEnteredEvent = "story.SCENE_ENTERED";
        public const string StateChangedEvent = "story.STATE_CHANGED";
        public const string CharacterMergedEvent = "story.CHARACTER_MERGED";
        public const string ThinkingBeganEvent = "story.THINKING_BEGAN";
        public const string ThinkingEndedEvent = "story.THINKING_ENDED";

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
                PluginPermission.EntityDestroy,
                PluginPermission.EventEmit,
            },
        };

        public void Register(IPluginRegistrar r)
        {
            r.AddComponent<NarrativeState>();
            r.AddComponent<Thinking>();
            r.AddSystem(new ThinkingSystem());

            var write = new[] { PluginPermission.WorldWrite, PluginPermission.EventEmit };
            r.AddCommand(new CommandDescriptor(EnterScene, ValidateEnterScene, ExecuteEnterScene,
                requiredPermissions: new[]
                {
                    PluginPermission.WorldWrite,
                    PluginPermission.EntitySpawn,
                    PluginPermission.EventEmit,
                },
                payloadType: typeof(EnterScenePayload)));
            r.AddCommand(new CommandDescriptor(ApplyStateDelta, ValidateDelta, ExecuteDelta,
                requiredPermissions: write, payloadType: typeof(ApplyStateDeltaPayload)));
            r.AddCommand(new CommandDescriptor(SetProgress, ValidateProgress, ExecuteProgress,
                requiredPermissions: write, payloadType: typeof(SetProgressPayload)));
            r.AddCommand(new CommandDescriptor(SetFlag, ValidateFlag, ExecuteFlag,
                requiredPermissions: write, payloadType: typeof(SetFlagPayload)));
            r.AddCommand(new CommandDescriptor(BeginThinking, ValidateBeginThinking, ExecuteBeginThinking,
                requiredPermissions: write, payloadType: typeof(BeginThinkingPayload)));
            r.AddCommand(new CommandDescriptor(EndThinking, ValidateEndThinking, ExecuteEndThinking,
                requiredPermissions: write, payloadType: typeof(EndThinkingPayload)));
            r.AddCommand(new CommandDescriptor(MergeCharacter, ValidateMerge, ExecuteMerge,
                requiredPermissions: new[]
                {
                    PluginPermission.WorldWrite,
                    PluginPermission.EntityDestroy,
                    PluginPermission.EventEmit,
                },
                payloadType: typeof(MergeCharacterPayload)));
            r.AddCommand(new CommandDescriptor(ExitScene, ValidateExit, ExecuteExit,
                requiredPermissions: new[]
                {
                    PluginPermission.WorldWrite,
                    PluginPermission.EntityDestroy,
                    PluginPermission.EventEmit,
                },
                payloadType: typeof(ExitScenePayload)));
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
            foreach (var m in p.Cast)
            {
                if (m.HostCharacterId.Length == 0)
                    continue;
                if (m.HostCharacterId == m.CharacterId)
                    return (ErrorCodes.InvalidArgs, $"자기 자신에게 빙의할 수 없다: {m.CharacterId}");
                bool hostPresent = FindCharacter(ctx.World, m.HostCharacterId) != null;
                foreach (var other in p.Cast)
                    if (other.CharacterId == m.HostCharacterId && other.HostCharacterId.Length == 0)
                        hostPresent = true;
                if (!hostPresent)
                    return (ErrorCodes.EntityNotFound,
                        $"숙주가 등장하지 않았다: {m.HostCharacterId} (빙의: {m.CharacterId})");
            }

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

            // 좌표를 주지 않은 인물은 저작해 둔 등장 지점에서 자리를 받는다. 모자라면
            // **거절한다** — 전에는 조용히 (0,0)에 세웠고, 그러면 전원이 한 칸에 겹치고
            // 그 칸이 차단돼 있어도 위 검사가 건너뛴다(HasSpawn=false라 검사 대상이 아니다).
            int needed = 0;
            foreach (var member in p.Cast)
                if (!member.HasSpawn && member.HostCharacterId.Length == 0
                    && FindCharacter(ctx.World, member.CharacterId) == null)
                    needed++;
            if (needed > 0 && AvailableSpawnPoints(ctx.World, region, p.RegionId).Count < needed)
                return (StoryErrors.NoSpawnPoint,
                    $"{p.RegionId}: 좌표 없는 인물 {needed}명을 세울 등장 지점이 모자란다 " +
                    $"(사용 가능 {AvailableSpawnPoints(ctx.World, region, p.RegionId).Count})");
            return null;
        }

        private static void ExecuteEnterScene(CommandContext ctx, object payload, CommandResult result)
        {
            var p = (EnterScenePayload)payload;
            var positions = ctx.World.Components.Store<GridPosition>();

            // 좌표를 주지 않은 인물이 받을 자리. Validate가 개수를 이미 확인했다.
            var region = ctx.World.Regions[p.RegionId];
            var autoSpots = AvailableSpawnPoints(ctx.World, region, p.RegionId);
            int autoUsed = 0;

            foreach (var member in p.Cast)
            {
                var existing = FindCharacter(ctx.World, member.CharacterId);
                if (existing != null)
                {
                    // 이미 등장한 캐릭터는 재배치한다 — 중복 spawn을 만들지 않는다.
                    // 직접 GridPosition을 쓰지 않는다: Region이 바뀌면 REGION_ENTERED가
                    // 나가야 하고 그 판단은 EntityPlacement가 한다.
                    if (member.HasSpawn && positions.Has(existing.Value))
                        LivAy.World.Kernel.WorldModel.EntityPlacement.Place(
                            ctx.World, ctx.Events, existing.Value, p.RegionId, member.Spawn);
                    continue;
                }

                var id = ctx.World.Entities.Create();
                if (member.HostCharacterId.Length > 0)
                {
                    // 빙의 — 몸이 없다. GridPosition을 주지 않으므로 View에 그려지지 않고
                    // REGION_ENTERED도 나가지 않는다. 그 방에 있는 것은 숙주이지 이 인격이 아니다.
                    ctx.World.Components.Store<Ownership>()
                        .Set(id, new Ownership { OwnerType = "host", OwnerId = member.HostCharacterId });
                }
                else
                {
                    var spot = member.HasSpawn ? member.Spawn : autoSpots[autoUsed++];
                    LivAy.World.Kernel.WorldModel.EntityPlacement.Place(ctx.World, ctx.Events, id,
                        p.RegionId, spot);
                }
                ctx.World.Components.Store<NarrativeState>()
                    .Set(id, new NarrativeState { CharacterId = member.CharacterId });
                ctx.World.Components.Store<VisualRef>()
                    .Set(id, new VisualRef { AssetId = member.TemplateId });
                ctx.World.Components.Store<Tags>()
                    .Set(id, new Tags { Values = { "story", "character" } });

                BindCharacter(ctx.World, member.CharacterId, id);
                result.CreatedEntities.Add(id);
            }

            ctx.Events.EmitWithData(SceneEnteredEvent, null,
                ("sceneId", p.SceneId),
                ("regionId", p.RegionId),
                ("castCount", p.Cast.Count.ToString()));
        }


        /// <summary>
        /// 아직 비어 있는 등장 지점을 <b>선언 순서대로</b> 돌려준다. 순서가 곧 배정
        /// 순서이므로 정렬하지 않는다 — 같은 장면이 같은 배치를 내야 한다.
        ///
        /// 차단된 지점과 이미 누가 서 있는 칸은 건너뛴다. 저작 시점에 찍은 지점이라
        /// 보통 차단돼 있지 않지만, 편집으로 지형이 바뀌면 그럴 수 있다.
        /// </summary>
        private static List<GridPos> AvailableSpawnPoints(
            LivAy.World.Kernel.WorldModel.WorldState world,
            LivAy.World.Kernel.WorldModel.Region region, string regionId)
        {
            var taken = new HashSet<GridPos>();
            foreach (var kv in world.Components.Store<GridPosition>().Ordered())
                if (kv.Value.RegionId == regionId)
                    taken.Add(kv.Value.Value);

            var free = new List<GridPos>();
            foreach (var spot in region.SpawnPoints)
                if (!region.IsBlocked(spot) && !taken.Contains(spot))
                    free.Add(spot);
            return free;
        }

        // ── story.apply_state_delta ──

        private static (string, string)? ValidateDelta(CommandContext ctx, object payload)
        {
            if (!(payload is ApplyStateDeltaPayload p))
                return (ErrorCodes.InvalidArgs, "payload must be ApplyStateDeltaPayload");
            if (FindCharacter(ctx.World, p.CharacterId) == null)
                return (StoryErrors.UnknownCharacter,
                    $"등장하지 않은 캐릭터: {p.CharacterId} — enter_scene이 선행되어야 한다");

            foreach (var value in new[] { p.Joy, p.Anger, p.Sadness, p.Pleasure })
                if (value != null && (value < NarrativeState.MinValue || value > NarrativeState.MaxValue))
                    return (StoryErrors.ValueOutOfRange, $"감정 값 {value}는 0~100 범위 밖");
            foreach (var kv in p.Relations)
                foreach (var value in new[] { kv.Value.Affection, kv.Value.Hostility,
                                              kv.Value.Trust, kv.Value.Fear })
                    if (value != null && (value < NarrativeState.MinValue || value > NarrativeState.MaxValue))
                        return (StoryErrors.ValueOutOfRange,
                            $"{kv.Key} 관계 값 {value}는 0~100 범위 밖");
            return null;
        }

        private static void ExecuteDelta(CommandContext ctx, object payload, CommandResult result)
        {
            var p = (ApplyStateDeltaPayload)payload;
            var id = FindCharacter(ctx.World, p.CharacterId)!.Value;
            var state = ctx.World.Components.Store<NarrativeState>().Get(id);

            if (p.Joy != null) state.Joy = NarrativeState.Clamp(p.Joy.Value);
            if (p.Anger != null) state.Anger = NarrativeState.Clamp(p.Anger.Value);
            if (p.Sadness != null) state.Sadness = NarrativeState.Clamp(p.Sadness.Value);
            if (p.Pleasure != null) state.Pleasure = NarrativeState.Clamp(p.Pleasure.Value);

            // 없던 상대는 4축 0에서 시작한다 — backend init_char_states와 같다.
            foreach (var kv in p.Relations)
            {
                state.Relations.TryGetValue(kv.Key, out var relation);
                if (kv.Value.Affection != null) relation.Affection = NarrativeState.Clamp(kv.Value.Affection.Value);
                if (kv.Value.Hostility != null) relation.Hostility = NarrativeState.Clamp(kv.Value.Hostility.Value);
                if (kv.Value.Trust != null) relation.Trust = NarrativeState.Clamp(kv.Value.Trust.Value);
                if (kv.Value.Fear != null) relation.Fear = NarrativeState.Clamp(kv.Value.Fear.Value);
                state.Relations[kv.Key] = relation;
            }

            ctx.Events.EmitWithData(StateChangedEvent, id, ("characterId", p.CharacterId));
        }

        // ── story.begin_thinking / story.end_thinking ──

        private static (string, string)? ValidateBeginThinking(CommandContext ctx, object payload)
        {
            if (!(payload is BeginThinkingPayload p))
                return (ErrorCodes.InvalidArgs, "payload must be BeginThinkingPayload");
            var id = FindCharacter(ctx.World, p.CharacterId);
            if (id == null)
                return (StoryErrors.UnknownCharacter, $"등장하지 않은 캐릭터: {p.CharacterId}");
            if (p.MaxTicks < 1)
                return (ErrorCodes.InvalidArgs, $"상한 {p.MaxTicks}는 1 이상이어야 한다");
            // 이미 생각 중인데 또 시작하면 앱 셸이 진행 중인 호출을 놓친 것이다. 조용히
            // 시계를 되감으면 매 프레임 begin을 부르는 버그가 "영원히 생각하는 인물"로만
            // 보인다 — 거절해서 시끄럽게 만든다.
            if (ctx.World.Components.Store<Thinking>().Has(id.Value))
                return (StoryErrors.AlreadyThinking, $"{p.CharacterId}는 이미 생각 중이다");
            return null;
        }

        private static void ExecuteBeginThinking(CommandContext ctx, object payload, CommandResult result)
        {
            var p = (BeginThinkingPayload)payload;
            var id = FindCharacter(ctx.World, p.CharacterId)!.Value;
            ctx.World.Components.Store<Thinking>().Set(id, new Thinking
            {
                CharacterId = p.CharacterId,
                ElapsedTicks = 0,
                LimitTicks = p.MaxTicks,
            });
            ctx.Events.EmitWithData(ThinkingBeganEvent, id, ("characterId", p.CharacterId));
        }

        private static (string, string)? ValidateEndThinking(CommandContext ctx, object payload)
        {
            if (!(payload is EndThinkingPayload p))
                return (ErrorCodes.InvalidArgs, "payload must be EndThinkingPayload");
            if (FindCharacter(ctx.World, p.CharacterId) == null)
                return (StoryErrors.UnknownCharacter, $"등장하지 않은 캐릭터: {p.CharacterId}");
            // 생각 중이 아닌 인물에게 와도 거절하지 않는다. 상한이 먼저 끝냈고 응답이
            // 뒤늦게 온 경우인데, 그건 앱 셸의 버그가 아니라 정상적인 경합이다 —
            // 늦게 온 end는 세계가 이미 아는 것을 알려줄 뿐이다.
            return null;
        }

        private static void ExecuteEndThinking(CommandContext ctx, object payload, CommandResult result)
        {
            var p = (EndThinkingPayload)payload;
            var id = FindCharacter(ctx.World, p.CharacterId)!.Value;
            if (ctx.World.Components.Store<Thinking>().Remove(id))
                ctx.Events.EmitWithData(ThinkingEndedEvent, id, ("characterId", p.CharacterId));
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

        // ── story.merge_character (backend char_links 대응) ──

        private static (string, string)? ValidateMerge(CommandContext ctx, object payload)
        {
            if (!(payload is MergeCharacterPayload p))
                return (ErrorCodes.InvalidArgs, "payload must be MergeCharacterPayload");
            if (!p.TempCharacterId.StartsWith("temp_", StringComparison.Ordinal))
                return (ErrorCodes.InvalidArgs,
                    $"병합 원본은 'temp_' 프리픽스여야 한다: {p.TempCharacterId}");
            if (p.RealCharacterId.Length == 0 || p.RealCharacterId == p.TempCharacterId)
                return (ErrorCodes.InvalidArgs, "병합 대상 ID가 유효하지 않다");
            if (FindCharacter(ctx.World, p.TempCharacterId) == null)
                return (StoryErrors.UnknownCharacter, $"등장하지 않은 임시 캐릭터: {p.TempCharacterId}");
            return null;
        }

        // ── story.exit_scene ──

        private static (string, string)? ValidateExit(CommandContext ctx, object payload)
        {
            if (!(payload is ExitScenePayload p) || string.IsNullOrEmpty(p.CharacterId))
                return (ErrorCodes.InvalidArgs, "payload must be ExitScenePayload");
            if (FindCharacter(ctx.World, p.CharacterId) == null)
                return (ErrorCodes.EntityNotFound, $"등장하지 않은 인물: {p.CharacterId}");
            return null;
        }

        private static void ExecuteExit(CommandContext ctx, object payload, CommandResult result)
        {
            var p = (ExitScenePayload)payload;
            var entity = FindCharacter(ctx.World, p.CharacterId)!.Value;

            ctx.World.Components.RemoveAll(entity);
            ctx.World.Entities.Destroy(entity);
            ctx.World.Globals.Remove(CastKeyPrefix + p.CharacterId);
            // ENTITY_DESTROYED는 event-filter의 통과 목록에 있다 — backend가 이 사실을
            // 받아야 다음 장면에서 이 인물을 다시 등장시키지 않는다.
            ctx.Events.Emit(CoreEvents.EntityDestroyed, entity);
        }

        private static void ExecuteMerge(CommandContext ctx, object payload, CommandResult result)
        {
            var p = (MergeCharacterPayload)payload;
            var tempEntity = FindCharacter(ctx.World, p.TempCharacterId)!.Value;
            var realEntity = FindCharacter(ctx.World, p.RealCharacterId);

            if (realEntity == null)
            {
                // 실제 캐릭터가 아직 World에 없다 — 임시 엔티티를 그대로 승계시킨다.
                // 위치·관계가 보존되므로 화면에서 인물이 사라졌다 나타나지 않는다.
                ctx.World.Components.Store<NarrativeState>()
                    .Get(tempEntity).CharacterId = p.RealCharacterId;
                BindCharacter(ctx.World, p.RealCharacterId, tempEntity);
            }
            else
            {
                // 양쪽이 다 있으면 실제 캐릭터를 남기고 임시 엔티티를 제거한다.
                // 상태 병합의 권위는 backend(_merge_char_state)에 있으므로 여기서
                // 값을 합치지 않는다 — 이어지는 apply_state_delta가 실제 값을 싣고 온다.
                ctx.World.Components.RemoveAll(tempEntity);
                ctx.World.Entities.Destroy(tempEntity);
                ctx.Events.Emit(CoreEvents.EntityDestroyed, tempEntity);
            }

            ctx.World.Globals.Remove(CastKeyPrefix + p.TempCharacterId);
            ctx.Events.EmitWithData(CharacterMergedEvent, null,
                ("tempCharacterId", p.TempCharacterId),
                ("realCharacterId", p.RealCharacterId));
        }
    }
}
