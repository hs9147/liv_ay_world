using LivAy.World.Kernel.Commands;
using UnityEngine;

namespace LivAy.World.View.Unity2D
{
    /// <summary>
    /// 입력 → World Command 변환 (설계서 §9.2). View는 상태를 바꾸지 않고
    /// Command만 발행한다. Edit 모드 중 플레이어 Command는 커널이 거절한다
    /// (WORLD_IN_EDIT_MODE) — 여기서 선제 차단하지 않고 결과를 표시한다.
    /// </summary>
    [RequireComponent(typeof(WorldViewRoot))]
    public sealed class InputRouter : MonoBehaviour
    {
        public Camera ViewCamera;

        private WorldViewRoot _root;

        public string LastMessage { get; private set; } = "좌클릭: 선택 / 우클릭: 이동 / Tab: Edit·Play 전환";

        private void Awake()
        {
            _root = GetComponent<WorldViewRoot>();
            if (ViewCamera == null)
                ViewCamera = Camera.main;
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                _root.ToggleMode();
                LastMessage = $"모드: {_root.Mode}";
                return;
            }

            if (ViewCamera == null || (_root.PointerOverOverlay?.Invoke() ?? false))
                return;

            if (Input.GetMouseButtonDown(0))
            {
                var scene = ScenePoint();
                string picked = _root.PickAtRay(ViewCamera.ScreenPointToRay(Input.mousePosition), scene);
                _root.Select(picked);
                LastMessage = picked != null ? $"선택: {picked}" : "선택 해제";
            }
            else if (Input.GetMouseButtonDown(1))
            {
                if (_root.SelectedEntityId == null)
                {
                    LastMessage = "먼저 좌클릭으로 Entity를 선택하세요";
                    return;
                }
                var target = ViewSpace.ToGrid(ScenePoint(),_root.CellSize);
                var result = _root.SubmitMove(_root.SelectedEntityId, target);
                LastMessage = result.Status == CommandStatus.Success
                    ? $"이동 명령: {_root.SelectedEntityId} → ({target.x},{target.y})"
                    : $"거절: {result.ErrorCode} — {result.Message}";
            }
        }

        private Vector3 ScenePoint()
        {
            // 기울어진 카메라에서도 입력은 논리 XY 평면에 투영한다.
            var ray = ViewCamera.ScreenPointToRay(Input.mousePosition);
            var ground = new Plane(Vector3.forward, Vector3.zero);
            return ground.Raycast(ray, out float distance) ? ray.GetPoint(distance) : Vector3.zero;
        }
    }
}
