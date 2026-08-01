using System;

namespace LivAy.World.Kernel.Math
{
    /// <summary>
    /// 고정소수점 수치 (ADR-015, D-02). raw = 값 × 1000.
    /// 권위 판정은 이 타입과 정수만 사용한다. float 변환은 View 경계 전용.
    /// </summary>
    public readonly struct Fx : IEquatable<Fx>, IComparable<Fx>
    {
        public const long Scale = 1000;

        public readonly long Raw;

        private Fx(long raw) { Raw = raw; }

        public static readonly Fx Zero = new Fx(0);
        public static readonly Fx One = new Fx(Scale);

        public static Fx FromRaw(long raw) => new Fx(raw);
        public static Fx FromInt(int v) => new Fx(v * Scale);
        public static Fx FromMilli(long milli) => new Fx(milli);

        public static Fx operator +(Fx a, Fx b) => new Fx(a.Raw + b.Raw);
        public static Fx operator -(Fx a, Fx b) => new Fx(a.Raw - b.Raw);
        public static Fx operator -(Fx a) => new Fx(-a.Raw);
        public static Fx operator *(Fx a, Fx b) => new Fx(a.Raw * b.Raw / Scale);
        public static Fx operator /(Fx a, Fx b) => new Fx(a.Raw * Scale / b.Raw);

        public static bool operator ==(Fx a, Fx b) => a.Raw == b.Raw;
        public static bool operator !=(Fx a, Fx b) => a.Raw != b.Raw;
        public static bool operator <(Fx a, Fx b) => a.Raw < b.Raw;
        public static bool operator >(Fx a, Fx b) => a.Raw > b.Raw;
        public static bool operator <=(Fx a, Fx b) => a.Raw <= b.Raw;
        public static bool operator >=(Fx a, Fx b) => a.Raw >= b.Raw;

        public Fx Abs() => new Fx(Raw < 0 ? -Raw : Raw);

        /// <summary>View 전용 변환. 권위 로직에서 호출 금지.</summary>
        public float ToFloat() => Raw / (float)Scale;

        public bool Equals(Fx other) => Raw == other.Raw;
        public override bool Equals(object? obj) => obj is Fx f && f.Raw == Raw;
        public override int GetHashCode() => Raw.GetHashCode();
        public int CompareTo(Fx other) => Raw.CompareTo(other.Raw);
        public override string ToString() => $"{Raw / Scale}.{System.Math.Abs(Raw % Scale):D3}";
    }
}
