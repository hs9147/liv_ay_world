using System.Collections.Generic;
using System.Globalization;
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
        private readonly ModelAssetProfile _models;
        public float CellSize { get; set; }

        public EntityViewBinder(Transform root, AssetProfile profile = null, ModelAssetProfile models = null,float cellSize=1f)
        {
            _root = root;
            _profile = profile;
            _models = models;
            CellSize=cellSize;
        }

        public void SetProfile(AssetProfile profile) => _profile = profile;

        public int LiveCount => _live.Count;
        public int PooledCount => _pool.Count;
        public bool HasModelProfile => _models != null;
        public int ModelCount
        {
            get { int count = 0; foreach (var view in _live.Values) if (view.Model != null) count++; return count; }
        }

        public void Apply(EntityViewDto dto)
        {
            if (!_live.TryGetValue(dto.Id, out var view))
            {
                view = Rent();
                view.Go.name = $"entity:{dto.Id}";
                _live.Add(dto.Id, view);
            }
            bool bindMotion = !view.Placed;
            bool hidden=dto.Properties.TryGetValue("appearance.hidden",out var hide) && hide=="true";
            view.HasBounds=false;
            if(hidden)
            {
                if(view.ModelMount!=null) { view.ModelMount.SetActive(false);Object.Destroy(view.ModelMount); }
                view.ModelMount=null;view.Model=null;view.ModelPrefab=null;view.Motion=null;view.MeshRenderers=null;
                view.Renderer.enabled=false;
                view.PickBounds=new Bounds(new Vector3(Number(dto,"bounds.x")*CellSize,Number(dto,"bounds.y")*CellSize,-Number(dto,"bounds.height")/2),
                    new Vector3(Number(dto,"bounds.width")*CellSize,Number(dto,"bounds.depth")*CellSize,Number(dto,"bounds.height")));
                view.HasBounds=true;
            }
            else
            if (_models != null && _models.TryResolve(dto.AssetId, dto.Tags, out var model))
            {
                view.Renderer.enabled = false;
                if (view.ModelPrefab != model.Prefab || view.Model == null)
                {
                    if (view.ModelMount != null) { view.ModelMount.SetActive(false); Object.Destroy(view.ModelMount); }
                    view.ModelMount = new GameObject("model-mount");
                    view.ModelMount.transform.SetParent(view.Go.transform, false);
                    view.Model = Object.Instantiate(model.Prefab, view.ModelMount.transform, false);
                    view.ModelPrefab = model.Prefab;
                    view.MeshRenderers = view.Model.GetComponentsInChildren<MeshRenderer>();
                    view.Motion = view.Model.GetComponent<ModelViewMotion>();
                    bindMotion = true;
                }
                // 논리 XY 평면에서 높이는 -Z(카메라 쪽), 모델 원본은 Y-up이다.
                view.ModelMount.transform.localRotation = Quaternion.Euler(-90, 0, 0) * Quaternion.Euler(model.EulerOffset);
                view.ModelMount.transform.localPosition = model.PositionOffset;
                view.ModelMount.transform.localScale = model.Scale.sqrMagnitude > 0 ? model.Scale : Vector3.one;
                if(dto.Properties.TryGetValue("appearance.tint",out var hex) && ColorUtility.TryParseHtmlString(hex,out var tint))
                    foreach(var renderer in view.MeshRenderers)
                    {
                        if(renderer.gameObject.name!="Body" && renderer.gameObject.name!="ArmL" && renderer.gameObject.name!="ArmR") continue;
                        var block=new MaterialPropertyBlock();block.SetColor("_Color",tint);renderer.SetPropertyBlock(block);
                    }
            }
            else
            {
                if (view.ModelMount != null) { view.ModelMount.SetActive(false); Object.Destroy(view.ModelMount); }
                view.ModelMount = null; view.Model = null; view.ModelPrefab = null; view.Motion = null;
                view.MeshRenderers = null;
                view.Renderer.enabled = true;
                view.Renderer.sprite = SpriteFactory.Resolve(dto.AssetId, dto.Tags, _profile);
            }
            view.Target = dto.MetricPosition ? new Vector3(dto.PositionMillimetresX/1000f,dto.PositionMillimetresY/1000f,0)
                : ViewSpace.ToScene(dto.X,dto.Y)*CellSize;
            view.MetricSpeed=dto.MetricPosition ? dto.SpeedMillimetresPerSecond/1000f : 0;
            // 신규 배치는 즉시 위치 확정, 이동은 Interpolate가 따라간다
            if (!view.Placed)
            {
                view.Go.transform.localPosition = view.Target;
                view.Placed = true;
            }
            if (view.Motion != null)
            {
                if (bindMotion) view.Motion.Bind(view.Go.transform);
                view.Motion.ApplyState(dto.VisualState);
            }
        }

        private static float Number(EntityViewDto dto,string key)
        {
            return dto.Properties.TryGetValue(key,out var value) && float.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out var n) ? n : 0;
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
                t.localPosition = Vector3.MoveTowards(t.localPosition, kv.Value.Target, (kv.Value.MetricSpeed>0 ? kv.Value.MetricSpeed : speed) * deltaTime);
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

        public string PickRay(Ray ray)
        {
            string best = null;
            float nearest = float.PositiveInfinity;
            foreach (var kv in _live)
            {
                if(kv.Value.HasBounds && kv.Value.PickBounds.IntersectRay(ray,out float staticDistance)
                    && staticDistance>=0 && staticDistance<nearest) { nearest=staticDistance;best=kv.Key; }
                if (kv.Value.MeshRenderers == null) continue;
                foreach (var renderer in kv.Value.MeshRenderers)
                    if (renderer.enabled && renderer.bounds.IntersectRay(ray, out float distance)
                        && distance >= 0 && distance < nearest)
                    { nearest = distance; best = kv.Key; }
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
            public GameObject ModelMount, Model, ModelPrefab;
            public ModelViewMotion Motion;
            public MeshRenderer[] MeshRenderers;
            public Vector3 Target;
            public bool Placed, HasBounds;
            public Bounds PickBounds;
            public float MetricSpeed;
        }
    }
}
