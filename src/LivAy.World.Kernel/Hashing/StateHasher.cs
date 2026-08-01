using System.Runtime.CompilerServices;

namespace LivAy.World.Kernel.Hashing
{
    public static class Fnv1a
    {
        public const ulong OffsetBasis = 14695981039346656037UL;
        public const ulong Prime = 1099511628211UL;

        public static ulong Hash64(ulong seed, string text)
        {
            ulong h = OffsetBasis ^ seed;
            for (int i = 0; i < text.Length; i++)
            {
                h ^= text[i];
                h *= Prime;
            }
            return h;
        }
    }

    /// <summary>
    /// FNV-1a 64비트 누적 해셔 (ADR-015). WorldState 결정론 검증에 사용.
    /// 입력 순서가 결과를 결정하므로 호출측은 정렬된 순회를 보장해야 한다.
    /// 핫패스(K-8): 멀티바이트 입력은 로컬 누적 후 1회 필드 쓰기.
    /// </summary>
    public sealed class StateHasher
    {
        private ulong _h = Fnv1a.OffsetBasis;

        public ulong Hash => _h;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(byte v)
        {
            _h = (_h ^ v) * Fnv1a.Prime;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(ulong v)
        {
            ulong h = _h;
            h = (h ^ (byte)v) * Fnv1a.Prime;
            h = (h ^ (byte)(v >> 8)) * Fnv1a.Prime;
            h = (h ^ (byte)(v >> 16)) * Fnv1a.Prime;
            h = (h ^ (byte)(v >> 24)) * Fnv1a.Prime;
            h = (h ^ (byte)(v >> 32)) * Fnv1a.Prime;
            h = (h ^ (byte)(v >> 40)) * Fnv1a.Prime;
            h = (h ^ (byte)(v >> 48)) * Fnv1a.Prime;
            h = (h ^ (byte)(v >> 56)) * Fnv1a.Prime;
            _h = h;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(long v) => Add((ulong)v);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(int v)
        {
            ulong h = _h;
            uint u = (uint)v;
            h = (h ^ (byte)u) * Fnv1a.Prime;
            h = (h ^ (byte)(u >> 8)) * Fnv1a.Prime;
            h = (h ^ (byte)(u >> 16)) * Fnv1a.Prime;
            h = (h ^ (byte)(u >> 24)) * Fnv1a.Prime;
            _h = h;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(bool v) => Add(v ? (byte)1 : (byte)0);

        public void Add(string? v)
        {
            if (v == null) { Add((byte)0xFF); return; }
            Add(v.Length);
            ulong h = _h;
            for (int i = 0; i < v.Length; i++)
            {
                char c = v[i];
                h = (h ^ (byte)c) * Fnv1a.Prime;
                h = (h ^ (byte)(c >> 8)) * Fnv1a.Prime;
            }
            _h = h;
        }

        public void Add(byte[] bytes)
        {
            Add(bytes.Length);
            ulong h = _h;
            for (int i = 0; i < bytes.Length; i++)
                h = (h ^ bytes[i]) * Fnv1a.Prime;
            _h = h;
        }
    }
}
