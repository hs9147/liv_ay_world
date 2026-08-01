namespace LivAy.World.Kernel.Rng
{
    /// <summary>
    /// PCG-XSH-RR 32비트 생성기 (ADR-015). 상태 16바이트, 직렬화 가능.
    /// </summary>
    public struct Pcg32
    {
        private const ulong Multiplier = 6364136223846793005UL;

        public ulong State;
        public ulong Inc;

        public static Pcg32 Create(ulong seed, ulong seq)
        {
            var rng = new Pcg32 { State = 0, Inc = (seq << 1) | 1UL };
            rng.NextUInt();
            rng.State += seed;
            rng.NextUInt();
            return rng;
        }

        public uint NextUInt()
        {
            ulong old = State;
            State = old * Multiplier + Inc;
            uint xorshifted = (uint)(((old >> 18) ^ old) >> 27);
            int rot = (int)(old >> 59);
            return (xorshifted >> rot) | (xorshifted << ((-rot) & 31));
        }

        /// <summary>[minInclusive, maxExclusive) 균등 분포. 편향 제거(threshold rejection).</summary>
        public int NextRange(int minInclusive, int maxExclusive)
        {
            uint bound = (uint)(maxExclusive - minInclusive);
            uint threshold = (uint)(-bound) % bound;
            while (true)
            {
                uint r = NextUInt();
                if (r >= threshold)
                    return minInclusive + (int)(r % bound);
            }
        }
    }
}
