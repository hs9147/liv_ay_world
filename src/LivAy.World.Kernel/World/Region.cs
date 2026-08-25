using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Hashing;
using LivAy.World.Kernel.Math;

namespace LivAy.World.Kernel.WorldModel
{
    /// <summary>
    /// 독립 공간 단위. 프레임 단계에서는 Collision 레이어만 구현한다.
    /// (7레이어 전체와 Chunk 분할은 기획서 §5.4에 따라 후속 확장.)
    /// </summary>
    public sealed class Region
    {
        public string RegionId { get; }
        public int Width { get; }
        public int Height { get; }

        /// <summary>
        /// 사람이 읽는 이 지역의 이름·서술. <b>StateHash에 넣지 않는다</b> —
        /// <c>WorldMeta.ParentWorldId</c>와 같은 성격이다. 저작 시점 라벨이라 고쳐도
        /// 세계의 물리는 바뀌지 않는데, 해시에 넣으면 오타 수정 한 번에 리플레이가 깨진다.
        /// (<c>WorldId</c>는 반대로 넣는다 — 그것이 없으면 두 세계를 구별할 수 없다.)
        ///
        /// <b>왜 필요한가.</b> backend는 장소를 자연어로 말한다
        /// (<c>current_site{region, place}</c>, <c>location_keyword</c>, <c>Background.description</c>).
        /// 그것을 <c>regionId</c>로 옮기려면 세계 쪽에도 사람이 읽을 이름이 있어야 한다 —
        /// 지금까지 튜토리얼이 도는 것은 픽스처 id가 우연히 영단어(<c>cottage</c>·<c>hall</c>)라
        /// LLM이 짐작할 수 있었기 때문이고, 그건 설계가 아니라 운이다.
        /// </summary>
        public string Description = "";

        /// <summary>
        /// 저작 시점에 찍어 둔 등장 지점. <b>런타임 배치가 여기서 나온다</b> — 좌표를
        /// 주지 않은 인물은 이 목록에서 결정적으로 자리를 받는다.
        ///
        /// <b>해시에 들어간다.</b> <see cref="Description"/>과 달리 이것은 라벨이 아니라
        /// 배치 결과를 정하는 값이다 — 바뀌면 같은 장면이 다른 세계를 만든다.
        ///
        /// 순서가 의미를 갖는다(선언 순으로 배정). 그래서 정렬하지 않는다.
        /// </summary>
        public List<GridPos> SpawnPoints = new List<GridPos>();

        private readonly byte[] _collision;   // 0 = 통과 가능, 1 = 차단

        public Region(string regionId, int width, int height)
        {
            if (width <= 0 || height <= 0)
                throw new ArgumentOutOfRangeException(nameof(width), "region size must be positive");
            RegionId = regionId;
            Width = width;
            Height = height;
            _collision = new byte[width * height];
        }

        public bool InBounds(GridPos p) => p.X >= 0 && p.X < Width && p.Y >= 0 && p.Y < Height;

        public bool IsBlocked(GridPos p) => _collision[p.Y * Width + p.X] != 0;

        public void SetBlocked(GridPos p, bool blocked)
        {
            if (!InBounds(p)) throw new ArgumentOutOfRangeException(nameof(p));
            _collision[p.Y * Width + p.X] = blocked ? (byte)1 : (byte)0;
        }

        public void HashInto(StateHasher h)
        {
            h.Add(RegionId);
            h.Add(Width); h.Add(Height);
            h.Add(_collision);
            h.Add(SpawnPoints.Count);
            foreach (var p in SpawnPoints) { h.Add(p.X); h.Add(p.Y); }
        }

        // ── Snapshot 지원 ──
        public byte[] ExportCollision() => (byte[])_collision.Clone();

        public void ImportCollision(byte[] data)
        {
            if (data.Length != _collision.Length)
                throw new ArgumentException("collision layer size mismatch");
            Array.Copy(data, _collision, data.Length);
        }
    }
}
