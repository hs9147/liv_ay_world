using UnityEngine;

namespace LivAy.World.View.Unity2D
{
    /// <summary>Orthographic 카메라 — 월드 전체가 보이도록 맞추고 방향키/휠로 조작한다.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        public WorldViewRoot Root;
        public float PanSpeed = 12f;
        public float ZoomSpeed = 8f;
        public float MinSize = 3f;
        public float MaxSize = 80f;

        private Camera _camera;
        private bool _modelPresentationConfigured;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _camera.orthographic = true;
            if (Root != null)
            {
                _camera.orthographicSize = Mathf.Max(Root.Width, Root.Height) * 0.55f*Root.CellSize;
                transform.position = new Vector3(
                    Root.Width * 0.5f * ViewSpace.TileSize*Root.CellSize,
                    Root.Height * 0.5f * ViewSpace.TileSize*Root.CellSize,
                    -10f);
            }
        }

        private void Update()
        {
            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");
            if (h != 0f || v != 0f)
                transform.position += new Vector3(h, v, 0f) * (PanSpeed * Time.deltaTime);

            float scroll = Input.mouseScrollDelta.y;
            if (scroll != 0f)
                _camera.orthographicSize = Mathf.Clamp(
                    _camera.orthographicSize - scroll * ZoomSpeed * Time.deltaTime * 10f,
                    MinSize, MaxSize);
        }

        private void Start() => ConfigureModelPresentation();

        public void ConfigureModelPresentation()
        {
            if (_modelPresentationConfigured || Root == null || !Root.ModelsActive) return;
            _modelPresentationConfigured = true;
            var target = new Vector3(Root.Width * .5f*Root.CellSize, Root.Height * .5f*Root.CellSize, -.35f);
            transform.position = target + new Vector3(Root.Width * .75f*Root.CellSize, -Root.Height * .65f*Root.CellSize,
                -Mathf.Max(Root.Width, Root.Height) * .65f*Root.CellSize);
            // 모델 높이는 -Z다. 카메라의 위쪽도 여기에 맞춰 기립한 모델을 표시한다.
            transform.rotation = Quaternion.LookRotation(target - transform.position, new Vector3(0, 0, -1));
            _camera.orthographicSize = Mathf.Max(Root.Width * .38f, Root.Height * .55f)*Root.CellSize;
            var key = new GameObject("Model key light");
            key.transform.SetParent(transform, false);
            key.transform.rotation = Quaternion.Euler(35, -30, 0);
            var light = key.AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.15f;
            light.color = new Color(1f, .92f, .8f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.50f, .56f, .66f);
        }
    }
}
