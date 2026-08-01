using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Hashing;

namespace LivAy.World.Kernel.Rng
{
    /// <summary>스트림 1개. 시스템·플러그인은 자신의 streamId 스트림만 사용한다 (KR-3).</summary>
    public sealed class RngStream
    {
        private Pcg32 _rng;

        internal RngStream(Pcg32 rng) { _rng = rng; }

        public uint NextUInt() => _rng.NextUInt();
        public int NextRange(int minInclusive, int maxExclusive) => _rng.NextRange(minInclusive, maxExclusive);

        internal Pcg32 Export() => _rng;
        internal void Import(Pcg32 state) { _rng = state; }
    }

    /// <summary>
    /// 스트림 키 = FNV1a(worldSeed, streamId) (ADR-015).
    /// Snapshot에 스트림별 상태 전체를 저장·복원한다.
    /// </summary>
    public sealed class RngRegistry
    {
        private readonly SortedDictionary<string, RngStream> _streams =
            new SortedDictionary<string, RngStream>(StringComparer.Ordinal);

        public ulong WorldSeed { get; }

        public RngRegistry(ulong worldSeed) { WorldSeed = worldSeed; }

        public RngStream GetStream(string streamId)
        {
            if (!_streams.TryGetValue(streamId, out var stream))
            {
                ulong seed = Fnv1a.Hash64(WorldSeed, streamId);
                ulong seq = Fnv1a.Hash64(0x5eed5eedUL, streamId);
                stream = new RngStream(Pcg32.Create(seed, seq));
                _streams.Add(streamId, stream);
            }
            return stream;
        }

        public void HashInto(StateHasher h)
        {
            foreach (var kv in _streams)
            {
                h.Add(kv.Key);
                var s = kv.Value.Export();
                h.Add(s.State);
                h.Add(s.Inc);
            }
        }

        // ── Snapshot 지원 ──
        public IEnumerable<(string Id, ulong State, ulong Inc)> Export()
        {
            foreach (var kv in _streams)
            {
                var s = kv.Value.Export();
                yield return (kv.Key, s.State, s.Inc);
            }
        }

        public void Import(string streamId, ulong state, ulong inc)
        {
            _streams[streamId] = new RngStream(new Pcg32 { State = state, Inc = inc });
        }
    }
}
