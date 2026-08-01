using System;

namespace LivAy.World.Kernel.Math
{
    /// <summary>권위 그리드 좌표 (정수). 판정의 기본 단위.</summary>
    public readonly struct GridPos : IEquatable<GridPos>
    {
        public readonly int X, Y;

        public GridPos(int x, int y) { X = x; Y = y; }

        public int ManhattanTo(GridPos other) =>
            System.Math.Abs(X - other.X) + System.Math.Abs(Y - other.Y);

        public static bool operator ==(GridPos a, GridPos b) => a.X == b.X && a.Y == b.Y;
        public static bool operator !=(GridPos a, GridPos b) => !(a == b);

        public bool Equals(GridPos other) => this == other;
        public override bool Equals(object? obj) => obj is GridPos p && p == this;
        public override int GetHashCode() => (X, Y).GetHashCode();
        public override string ToString() => $"({X}, {Y})";
    }
}
