using System;

namespace LivAy.World.Kernel.Math
{
    public readonly struct FxVec2 : IEquatable<FxVec2>
    {
        public readonly Fx X, Y;

        public FxVec2(Fx x, Fx y) { X = x; Y = y; }

        public static readonly FxVec2 Zero = new FxVec2(Fx.Zero, Fx.Zero);
        public static readonly FxVec2 One = new FxVec2(Fx.One, Fx.One);

        public static FxVec2 operator +(FxVec2 a, FxVec2 b) => new FxVec2(a.X + b.X, a.Y + b.Y);
        public static FxVec2 operator -(FxVec2 a, FxVec2 b) => new FxVec2(a.X - b.X, a.Y - b.Y);

        public Fx ManhattanLength() => X.Abs() + Y.Abs();

        public bool Equals(FxVec2 other) => X == other.X && Y == other.Y;
        public override bool Equals(object? obj) => obj is FxVec2 v && Equals(v);
        public override int GetHashCode() => (X.Raw, Y.Raw).GetHashCode();
        public override string ToString() => $"({X}, {Y})";
    }
}
