using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Bootstrap;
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
    /// 지원 범위는 스키마의 부분집합이다. <c>spawnPoints</c>·<c>adjacentRegions</c>는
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

                var region = new Region(spec.Id, spec.Width, spec.Height);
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

            return runtime;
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
        public int Width;
        public int Height;
        public List<GridPos> Blocked = new List<GridPos>();
    }
}
