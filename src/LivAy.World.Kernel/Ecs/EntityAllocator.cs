using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Hashing;

namespace LivAy.World.Kernel.Ecs
{
    /// <summary>
    /// Entity 슬롯 할당기. 재사용은 FIFO — 순서가 상태의 일부이므로 Snapshot에 포함된다.
    /// </summary>
    public sealed class EntityAllocator
    {
        private readonly List<int> _generations = new List<int>();
        private readonly List<bool> _alive = new List<bool>();
        private readonly Queue<int> _free = new Queue<int>();

        public int AliveCount { get; private set; }

        public EntityId Create()
        {
            int index;
            if (_free.Count > 0)
            {
                index = _free.Dequeue();
            }
            else
            {
                index = _generations.Count;
                _generations.Add(0);
                _alive.Add(false);
            }
            _alive[index] = true;
            AliveCount++;
            return new EntityId(index, _generations[index]);
        }

        public bool IsAlive(EntityId id) =>
            id.Index >= 0 && id.Index < _alive.Count
            && _alive[id.Index] && _generations[id.Index] == id.Generation;

        public void Destroy(EntityId id)
        {
            if (!IsAlive(id))
                throw new InvalidOperationException($"destroy on dead entity: {id}");
            _alive[id.Index] = false;
            _generations[id.Index]++;
            _free.Enqueue(id.Index);
            AliveCount--;
        }

        public IEnumerable<EntityId> OrderedAlive()
        {
            for (int i = 0; i < _alive.Count; i++)
                if (_alive[i])
                    yield return new EntityId(i, _generations[i]);
        }

        public void HashInto(StateHasher h)
        {
            h.Add(_generations.Count);
            for (int i = 0; i < _generations.Count; i++)
            {
                h.Add(_generations[i]);
                h.Add(_alive[i]);
            }
            h.Add(_free.Count);
            foreach (int f in _free)
                h.Add(f);
        }

        // ── Snapshot 지원 ──
        public (int[] Generations, bool[] Alive, int[] FreeQueue) Export() =>
            (_generations.ToArray(), _alive.ToArray(), _free.ToArray());

        public void Import(int[] generations, bool[] alive, int[] freeQueue)
        {
            _generations.Clear(); _alive.Clear(); _free.Clear();
            AliveCount = 0;
            for (int i = 0; i < generations.Length; i++)
            {
                _generations.Add(generations[i]);
                _alive.Add(alive[i]);
                if (alive[i]) AliveCount++;
            }
            foreach (int f in freeQueue)
                _free.Enqueue(f);
        }
    }
}
