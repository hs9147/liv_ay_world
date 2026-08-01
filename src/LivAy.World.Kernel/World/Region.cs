using System;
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
