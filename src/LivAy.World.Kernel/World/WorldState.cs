using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Events;
using LivAy.World.Kernel.Hashing;
using LivAy.World.Kernel.Rng;

namespace LivAy.World.Kernel.WorldModel
{
    /// <summary>
    /// 권위 상태 애그리게이트. 변경은 Command 실행 경로로만 일어난다.
    /// Event 이력은 파생 로그이므로 StateHash에서 제외한다.
    /// </summary>
    public sealed class WorldState
    {
        public WorldMeta Meta { get; }
        public long Tick { get; internal set; }
        public long EventSeq { get; internal set; }

        public RngRegistry Rng { get; }
        public EntityAllocator Entities { get; } = new EntityAllocator();
        public ComponentStores Components { get; } = new ComponentStores();

        public SortedDictionary<string, Region> Regions { get; } =
            new SortedDictionary<string, Region>(StringComparer.Ordinal);

        /// <summary>전역 변수. "story.*" 네임스페이스 포함 (기획서 §9.2).</summary>
        public SortedDictionary<string, string> Globals { get; } =
            new SortedDictionary<string, string>(StringComparer.Ordinal);

        public EventLog Events { get; } = new EventLog(1024);

        public WorldState(WorldMeta meta)
        {
            Meta = meta;
            Rng = new RngRegistry(meta.Seed);
        }

        /// <summary>Snapshot 복원 전용. Codec 외 호출 금지.</summary>
        public void RestoreCounters(long tick, long eventSeq)
        {
            Tick = tick;
            EventSeq = eventSeq;
        }

        public Region GetRegion(string regionId)
        {
            if (!Regions.TryGetValue(regionId, out var region))
                throw new KeyNotFoundException($"region not found: {regionId}");
            return region;
        }

        public ulong ComputeStateHash()
        {
            var h = new StateHasher();

            h.Add(Meta.WorldId);
            h.Add((int)Meta.Mode);
            h.Add(Meta.Seed);
            h.Add(Meta.SchemaVersion);
            h.Add(Tick);

            Rng.HashInto(h);
            Entities.HashInto(h);

            foreach (var store in Components.Ordered())
            {
                h.Add(store.SchemaName);
                h.Add(store.SchemaVersion);
                foreach (var kv in store.OrderedBoxed())
                {
                    h.Add(kv.Key.Index);
                    h.Add(kv.Key.Generation);
                    kv.Value.HashInto(h);
                }
            }

            foreach (var kv in Regions)
                kv.Value.HashInto(h);

            foreach (var kv in Globals)
            {
                h.Add(kv.Key);
                h.Add(kv.Value);
            }

            return h.Hash;
        }
    }
}
