using System.Text;
using UnityEngine;

namespace LivAy.World.View.Unity2D
{
    /// <summary>
    /// 상태·이벤트·모드 표시 (설계서 §9.2의 Debug Inspector). 읽기는 전부
    /// 커널이 밀어준 값과 요약 조회만 사용한다.
    /// </summary>
    [RequireComponent(typeof(WorldViewRoot))]
    public sealed class DebugInspector : MonoBehaviour
    {
        public bool Show = true;
        public InputRouter Router;

        private WorldViewRoot _root;
        private readonly StringBuilder _sb = new StringBuilder();
        private GUIStyle _style;

        private void Awake()
        {
            _root = GetComponent<WorldViewRoot>();
            if (Router == null)
                Router = GetComponent<InputRouter>();
        }

        private void OnGUI()
        {
            if (!Show || _root == null)
                return;

            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 13, richText = false };

            var world = _root.Host?.Live.World;
            _sb.Clear();
            _sb.AppendLine($"mode      : {_root.Mode}   (Tab 전환)");
            _sb.AppendLine($"tick      : {_root.Tick}   @ {_root.TicksPerSecond} TPS");
            _sb.AppendLine($"entities  : live {world?.Entities.AliveCount ?? 0} / view {_root.VisibleEntityCount}");
            _sb.AppendLine($"stateHash : {(world != null ? world.ComputeStateHash().ToString("x16") : "-")}");
            _sb.AppendLine($"selected  : {_root.SelectedEntityId ?? "-"}");
            if (Router != null)
                _sb.AppendLine($"input     : {Router.LastMessage}");

            GUI.Box(new Rect(8, 8, 460, 116), string.Empty);
            GUI.Label(new Rect(16, 12, 450, 110), _sb.ToString(), _style);

            var events = _root.RecentEvents;
            if (events.Count == 0)
                return;

            _sb.Clear();
            for (int i = Mathf.Max(0, events.Count - 12); i < events.Count; i++)
                _sb.AppendLine(events[i]);

            GUI.Box(new Rect(8, 132, 460, 200), string.Empty);
            GUI.Label(new Rect(16, 136, 450, 194), _sb.ToString(), _style);
        }
    }
}
