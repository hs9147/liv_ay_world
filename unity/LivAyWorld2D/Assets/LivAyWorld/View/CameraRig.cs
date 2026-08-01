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
        public float MaxSize = 40f;

        private Camera _camera;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _camera.orthographic = true;
            if (Root != null)
            {
                _camera.orthographicSize = Mathf.Max(Root.Width, Root.Height) * 0.55f;
                transform.position = new Vector3(
                    Root.Width * 0.5f * ViewSpace.TileSize,
                    Root.Height * 0.5f * ViewSpace.TileSize,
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
    }
}
