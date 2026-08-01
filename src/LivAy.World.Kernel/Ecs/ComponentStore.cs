using System;
using System.Collections.Generic;

namespace LivAy.World.Kernel.Ecs
{
    /// <summary>비제네릭 접근 표면 — 해시·직렬화·일괄 제거용.</summary>
    public interface IComponentStore
    {
        Type ComponentType { get; }
        string SchemaName { get; }
        int SchemaVersion { get; }
        int Count { get; }
        bool Has(EntityId id);
        IComponent GetBoxed(EntityId id);
        void SetBoxed(EntityId id, IComponent component);
        bool Remove(EntityId id);
        /// <summary>EntityId 오름차순 고정 순회 (KR-4).</summary>
        IEnumerable<KeyValuePair<EntityId, IComponent>> OrderedBoxed();
        /// <summary>동일 타입의 빈 스토어 (WorldState.Clone용).</summary>
        IComponentStore CreateEmpty();
    }

    public sealed class ComponentStore<T> : IComponentStore where T : class, IComponent
    {
        private readonly SortedDictionary<EntityId, T> _data = new SortedDictionary<EntityId, T>();

        public Type ComponentType => typeof(T);
        public string SchemaName { get; }
        public int SchemaVersion { get; }
        public int Count => _data.Count;

        public ComponentStore()
        {
            var attr = (ComponentSchemaAttribute?)Attribute.GetCustomAttribute(
                typeof(T), typeof(ComponentSchemaAttribute));
            if (attr == null)
                throw new InvalidOperationException(
                    $"{typeof(T).Name}: [ComponentSchema] 특성이 필요합니다.");
            SchemaName = attr.Name;
            SchemaVersion = attr.Version;
        }

        public bool Has(EntityId id) => _data.ContainsKey(id);

        public T Get(EntityId id)
        {
            if (!_data.TryGetValue(id, out var value))
                throw new KeyNotFoundException($"{SchemaName} not on {id}");
            return value;
        }

        public bool TryGet(EntityId id, out T value) => _data.TryGetValue(id, out value!);

        public void Set(EntityId id, T value) => _data[id] = value;

        public bool Remove(EntityId id) => _data.Remove(id);

        public IEnumerable<KeyValuePair<EntityId, T>> Ordered() => _data;

        // IComponentStore
        IComponentStore IComponentStore.CreateEmpty() => new ComponentStore<T>();
        IComponent IComponentStore.GetBoxed(EntityId id) => Get(id);
        void IComponentStore.SetBoxed(EntityId id, IComponent component) => Set(id, (T)component);

        IEnumerable<KeyValuePair<EntityId, IComponent>> IComponentStore.OrderedBoxed()
        {
            foreach (var kv in _data)
                yield return new KeyValuePair<EntityId, IComponent>(kv.Key, kv.Value);
        }
    }
}
