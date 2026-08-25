using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Bootstrap;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Math;

namespace LivAy.World.Kernel.WorldModel
{
    /// <summary>
    /// WorldSpec 파일(schemas/world-spec.schema.json)의 런타임 표현.
    ///
    /// JSON 파싱 자체는 View 계층이 담당한다 — Kernel은 외부 의존성 0이고(D-01)
    /// Headless와 Unity의 JSON 라이브러리가 다르기 때문이다(D-09).
    /// 그러나 <b>DTO → 월드 구성</b>은 결정론에 직접 영향을 주므로 여기서 한 번만 한다.
    /// ParityScenario와 같은 이유다: 양쪽에 구성 로직을 중복하면 "같은 Spec이면
    /// 같은 월드"라는 전제 자체가 검증 대상이 된다 (성공 기준 1).
    ///
    /// 지원 범위는 스키마의 부분집합이다. <c>adjacentRegions</c>는
    /// Kernel에 대응 상태가 없어 읽지 않는다.
    /// </summary>
    public sealed class WorldSpec
    {
        public string WorldId = "";
        public ulong Seed;
        public SpatialMode Mode = SpatialMode.Grid2D;
        public List<RegionSpec> Regions = new List<RegionSpec>();

        /// <summary>전역 변수 초기값. <c>story.*</c> 네임스페이스를 포함한다.</summary>
        public SortedDictionary<string, string> Globals =
            new SortedDictionary<string, string>(StringComparer.Ordinal);

        /// <summary>초기 Entity. 선언 순서대로 생성되므로 EntityId가 결정적이다.</summary>
        public List<EntitySpec> Entities = new List<EntitySpec>();

        /// <summary>
        /// Spec대로 조립된 런타임을 만든다. 같은 Spec은 항상 같은 State Hash를 낳는다
        /// — Region은 SortedDictionary에 담기므로 선언 순서가 결과에 섞이지 않는다.
        /// </summary>
        public KernelRuntime Build()
        {
            if (string.IsNullOrEmpty(WorldId))
                throw new ArgumentException("worldId는 비어 있을 수 없다");
            if (Regions.Count == 0)
                throw new ArgumentException($"'{WorldId}': region이 최소 1개 필요하다");

            var runtime = KernelBootstrap.Create(new WorldMeta
            {
                WorldId = WorldId,
                Seed = Seed,
                Mode = Mode,
            });

            foreach (var spec in Regions)
            {
                if (string.IsNullOrEmpty(spec.Id))
                    throw new ArgumentException($"'{WorldId}': region id가 비어 있다");
                if (runtime.World.Regions.ContainsKey(spec.Id))
                    throw new ArgumentException($"'{WorldId}': region id 중복 — '{spec.Id}'");

                var region = new Region(spec.Id, spec.Width, spec.Height)
                {
                    Description = spec.Description,
                    SpawnPoints = new List<GridPos>(spec.SpawnPoints),
                };
                foreach (var p in spec.Blocked)
                {
                    if (!region.InBounds(p))
                        throw new ArgumentException(
                            $"'{WorldId}/{spec.Id}': blocked 좌표가 범위 밖 — " +
                            $"({p.X},{p.Y}), 크기 {spec.Width}x{spec.Height}");
                    region.SetBlocked(p, true);
                }
                runtime.World.Regions.Add(region.RegionId, region);
            }

            foreach (var kv in Globals)
                runtime.World.Globals[kv.Key] = kv.Value;

            for (int i = 0; i < Entities.Count; i++)
                SpawnInitial(runtime.World, Entities[i], i);

            return runtime;
        }

        /// <summary>
        /// 초기 Entity 1개를 직접 생성한다. Command를 거치지 않는 이유: 이것은 저작된
        /// <b>초기 상태</b>이지 발생한 사건이 아니다. Command로 넣으면 Command Log에 남아
        /// Replay가 스냅샷의 엔티티 위에 같은 엔티티를 또 만든다 (성공 기준 6 위반).
        /// Region을 Event 없이 얹는 것과 같은 취급이다.
        ///
        /// 검증 규칙은 <c>spawn_entity</c>와 같다 — region 존재·범위·차단.
        /// </summary>
        private void SpawnInitial(WorldState world, EntitySpec spec, int index)
        {
            string where = $"'{WorldId}': entities[{index}]";
            if (!world.Regions.TryGetValue(spec.RegionId, out var region))
                throw new ArgumentException($"{where}: region을 찾을 수 없다 — '{spec.RegionId}'");
            if (!region.InBounds(spec.Pos))
                throw new ArgumentException($"{where}: 좌표가 범위 밖 — ({spec.Pos.X},{spec.Pos.Y}), " +
                    $"'{spec.RegionId}' 크기 {region.Width}x{region.Height}");
            if (region.IsBlocked(spec.Pos))
                throw new ArgumentException($"{where}: 차단된 타일 — ({spec.Pos.X},{spec.Pos.Y})");

            var id = world.Entities.Create();
            world.Components.Store<GridPosition>()
                .Set(id, new GridPosition { RegionId = spec.RegionId, Value = spec.Pos });

            if (spec.Tags != null && spec.Tags.Count > 0)
                world.Components.Store<Tags>().Set(id, new Tags { Values = new List<string>(spec.Tags) });
            if (!string.IsNullOrEmpty(spec.Asset))
                world.Components.Store<VisualRef>().Set(id, new VisualRef { AssetId = spec.Asset! });
            if (spec.Speed.HasValue)
                world.Components.Store<Movement>()
                    .Set(id, new Movement { MilliTilesPerTick = spec.Speed.Value });
            if (spec.Lifetime.HasValue)
                world.Components.Store<Lifetime>()
                    .Set(id, new Lifetime { RemainingTicks = spec.Lifetime.Value });
        }

        /// <summary>스키마의 <c>spatialMode</c> 문자열을 해석한다. 빈 값은 grid2d.</summary>
        public static SpatialMode ParseMode(string? value)
        {
            switch (value)
            {
                case null:
                case "":
                case "grid2d": return SpatialMode.Grid2D;
                case "free2d": return SpatialMode.Free2D;
                case "grid3d": return SpatialMode.Grid3D;
                case "free3d": return SpatialMode.Free3D;
                default: throw new ArgumentException($"알 수 없는 spatialMode — '{value}'");
            }
        }
    }

    public sealed class RegionSpec
    {
        public string Id = "";
        /// <summary>사람이 읽는 이름·서술. <see cref="Region.Description"/> 참고.</summary>
        public string Description = "";
        /// <summary>저작 시점 등장 지점. <see cref="Region.SpawnPoints"/> 참고.</summary>
        public List<GridPos> SpawnPoints = new List<GridPos>();
        public int Width;
        public int Height;
        public List<GridPos> Blocked = new List<GridPos>();
    }

    /// <summary>
    /// 저작 시점의 Entity. Component의 런타임 전용 필드(Movement의 누적·목표 등)는
    /// 담지 않는다 — 초기값은 커널이 부여한다. null·미지정은 "해당 Component 없음"이다.
    /// </summary>
    public sealed class EntitySpec
    {
        public string RegionId = "";
        public GridPos Pos;
        public List<string>? Tags;
        public string? Asset;
        public int? Speed;
        public int? Lifetime;
    }
}
