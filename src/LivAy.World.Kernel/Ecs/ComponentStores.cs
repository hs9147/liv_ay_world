using System;
using System.Collections.Generic;

namespace LivAy.World.Kernel.Ecs
{
    /// <summary>
    /// 타입별 스토어 컬렉션. 해시·직렬화 순회는 SchemaName 사전순으로 고정한다.
    /// </summary>
    public sealed class ComponentStores
    {
        private readonly SortedDictionary<string, IComponentStore> _byName =
            new SortedDictionary<string, IComponentStore>(StringComparer.Ordinal);
        private readonly Dictionary<Type, IComponentStore> _byType =
            new Dictionary<Type, IComponentStore>();

        public ComponentStore<T> Register<T>() where T : class, IComponent
        {
            var store = new ComponentStore<T>();
            AddExisting(store);
            return store;
        }

        /// <summary>
        /// 이미 등록돼 있으면 기존 스토어를 돌려준다. Plugin이 Staging·승격 런타임에
        /// 재등록될 때 쓰인다 — 복제된 World는 Plugin Component를 이미 갖고 있다.
        /// </summary>
        public ComponentStore<T> RegisterIfAbsent<T>() where T : class, IComponent
        {
            if (_byType.TryGetValue(typeof(T), out var existing))
                return (ComponentStore<T>)existing;
            return Register<T>();
        }

        /// <summary>
        /// 타입을 런타임에 받아 등록한다. <b>Snapshot 복원이 쓴다</b> — 복원은 저장본에
        /// 적힌 스키마 이름으로 시작하므로 제네릭 인자를 컴파일 타임에 알 수 없고,
        /// Plugin Component는 View가 타입을 참조할 수도 없다(성공 기준 5).
        /// </summary>
        public void RegisterIfAbsent(Type componentType)
        {
            if (_byType.ContainsKey(componentType))
                return;
            if (!typeof(IComponent).IsAssignableFrom(componentType))
                throw new InvalidOperationException(
                    $"IComponent가 아니다: {componentType.Name}");
            AddExisting((IComponentStore)Activator.CreateInstance(
                typeof(ComponentStore<>).MakeGenericType(componentType))!);
        }

        /// <summary>WorldState.Clone이 복제 스토어를 등록할 때 사용.</summary>
        internal void AddExisting(IComponentStore store)
        {
            if (_byName.ContainsKey(store.SchemaName))
                throw new InvalidOperationException($"duplicate component schema: {store.SchemaName}");
            _byName.Add(store.SchemaName, store);
            _byType.Add(store.ComponentType, store);
        }

        public ComponentStore<T> Store<T>() where T : class, IComponent
        {
            if (!_byType.TryGetValue(typeof(T), out var store))
                throw new InvalidOperationException($"unregistered component: {typeof(T).Name}");
            return (ComponentStore<T>)store;
        }

        public IComponentStore StoreByName(string schemaName)
        {
            if (!_byName.TryGetValue(schemaName, out var store))
                throw new InvalidOperationException($"unregistered component schema: {schemaName}");
            return store;
        }

        public bool HasSchema(string schemaName) => _byName.ContainsKey(schemaName);

        public IComponentStore StoreFor(IComponent component)
        {
            if (!_byType.TryGetValue(component.GetType(), out var store))
                throw new InvalidOperationException($"unregistered component: {component.GetType().Name}");
            return store;
        }

        /// <summary>SchemaName 사전순 고정 순회.</summary>
        public IEnumerable<IComponentStore> Ordered() => _byName.Values;

        public void RemoveAll(EntityId id)
        {
            foreach (var store in _byName.Values)
                store.Remove(id);
        }
    }
}
