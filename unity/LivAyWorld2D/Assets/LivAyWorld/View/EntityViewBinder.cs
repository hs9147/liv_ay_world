using System.Collections.Generic;
using LivAy.World.Kernel.View;
using UnityEngine;

namespace LivAy.World.View.Unity2D
{
    /// <summary>
    /// EntityId ↔ GameObject 매핑과 풀링 (VR-2). 정상 상태에서 Instantiate/Destroy를
    /// 호출하지 않고 비활성 풀을 재사용한다.
    /// </summary>
    public sealed class EntityViewBinder
    {
        private readonly Transform _root;
        private readonly Dictionary<string, EntityView> _live = new Dictionary<string, EntityView>();
        private readonly Stack<EntityView> _pool = new Stack<EntityView>();
        private AssetProfile _profile;

        public EntityViewBinder(Transform root, AssetProfile profile = null)
        {
            _root = root;
            _profile = profile;
        }

        public void SetProfile(AssetProfile profile) => _profile = profile;

        public int LiveCount => _live.Count;
        public int PooledCount => _pool.Count;

        public void Apply(EntityViewDto dto)
        {
            if (!_live.TryGetValue(dto.Id, out var view))
            {
                view = Rent();
                view.Go.name = $"entity:{dto.Id}";
                _live.Add(dto.Id, view);
            }
            view.Target = ViewSpace.ToScene(dto.X, dto.Y);
            view.Renderer.sprite = SpriteFactory.Resolve(dto.AssetId, dto.Tags, _profile);
            // 신규 배치는 즉시 위치 확정, 이동은 Interpolate가 따라간다
            if (!view.Placed)
            {
                view.Go.transform.localPosition = view.Target;
                view.Placed = true;
            }
        }

        public void Remove(string entityId)
        {
            if (!_live.TryGetValue(entityId, out var view))
                return;
            _live.Remove(entityId);
            view.Go.SetActive(false);
            view.Placed = false;
            _pool.Push(view);
        }

        public void Clear()
        {
            foreach (var kv in _live)
            {
                kv.Value.Go.SetActive(false);
                kv.Value.Placed = false;
                _pool.Push(kv.Value);
            }
            _live.Clear();
        }

        /// <summary>보간 이동. 논리 상태는 이미 확정돼 있고 화면만 따라간다.</summary>
        public void Interpolate(float deltaTime, float speed)
        {
            foreach (var kv in _live)
            {
                var t = kv.Value.Go.transform;
                t.localPosition = Vector3.MoveTowards(t.localPosition, kv.Value.Target, speed * deltaTime);
            }
        }

        public bool TryGetPosition(string entityId, out Vector3 position)
        {
            if (_live.TryGetValue(entityId, out var view))
            {
                position = view.Go.transform.localPosition;
                return true;
            }
            position = default;
            return false;
        }

        /// <summary>화면 좌표에 가장 가까운 Entity (입력 선택용).</summary>
        public string PickNearest(Vector3 scenePos, float maxDistance)
        {
            string best = null;
            float bestSqr = maxDistance * maxDistance;
            foreach (var kv in _live)
            {
                float sqr = (kv.Value.Go.transform.localPosition - scenePos).sqrMagnitude;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    best = kv.Key;
                }
            }
            return best;
        }

        private EntityView Rent()
        {
            if (_pool.Count > 0)
            {
                var pooled = _pool.Pop();
                pooled.Go.SetActive(true);
                return pooled;
            }

            var go = new GameObject("entity");
            go.transform.SetParent(_root, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = 10;
            return new EntityView { Go = go, Renderer = renderer };
        }

        private sealed class EntityView
        {
            public GameObject Go;
            public SpriteRenderer Renderer;
            public Vector3 Target;
            public bool Placed;
        }
    }
}
