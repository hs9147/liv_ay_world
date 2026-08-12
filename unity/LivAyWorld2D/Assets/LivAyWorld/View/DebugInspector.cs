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
        /// <summary>
        /// StateHash 재계산 간격(초). 해시는 월드 전체를 순회하므로(10k 엔티티 기준 ~8ms)
        /// 매 프레임 계산하면 프레임 예산을 잠식한다. 표시용이므로 주기적으로만 갱신한다.
        /// </summary>
        private const float HashRefreshInterval = 0.5f;

        public bool Show = true;
        public bool ShowStateHash = true;
        public InputRouter Router;

        private WorldViewRoot _root;
        private readonly StringBuilder _sb = new StringBuilder();
        private GUIStyle _style;
        private string _hashText = "-";
        private long _hashTick = -1;
        private float _nextHashTime;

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
            RefreshHash(world);

            _sb.Clear();
            _sb.AppendLine($"fps       : {(Time.deltaTime > 0f ? 1f / Time.deltaTime : 0f):F1}  ({Time.deltaTime * 1000f:F2} ms)");
            _sb.AppendLine($"mode      : {_root.Mode}   (Tab 전환)");
            _sb.AppendLine($"tick      : {_root.Tick}   @ {_root.TicksPerSecond} TPS");
            _sb.AppendLine($"entities  : live {world?.Entities.AliveCount ?? 0} / view {_root.VisibleEntityCount}");
            _sb.AppendLine($"stateHash : {_hashText}{(_hashTick >= 0 ? $"  @tick {_hashTick}" : string.Empty)}");
            _sb.AppendLine($"selected  : {_root.SelectedEntityId ?? "-"}");
            if (Router != null)
                _sb.AppendLine($"input     : {Router.LastMessage}");

            GUI.Box(new Rect(8, 8, 460, 132), string.Empty);
            GUI.Label(new Rect(16, 12, 450, 126), _sb.ToString(), _style);

            var events = _root.RecentEvents;
            if (events.Count == 0)
                return;

            _sb.Clear();
            for (int i = Mathf.Max(0, events.Count - 12); i < events.Count; i++)
                _sb.AppendLine(events[i]);

            GUI.Box(new Rect(8, 132, 460, 200), string.Empty);
            GUI.Label(new Rect(16, 136, 450, 194), _sb.ToString(), _style);
        }

        /// <summary>
        /// 주기적으로만 해시를 갱신한다. OnGUI는 프레임당 여러 번(Layout/Repaint)
        /// 호출되므로 시간 기준 스로틀이 필요하다.
        /// 성능 프로파일링(V-1~V-5) 시에는 ShowStateHash를 꺼서 측정을 오염시키지 않는다.
        /// </summary>
        private void RefreshHash(LivAy.World.Kernel.WorldModel.WorldState world)
        {
            if (!ShowStateHash || world == null)
            {
                _hashText = "(off)";
                _hashTick = -1;
                return;
            }
            if (Time.unscaledTime < _nextHashTime)
                return;

            _nextHashTime = Time.unscaledTime + HashRefreshInterval;
            _hashText = world.ComputeStateHash().ToString("x16");
            _hashTick = world.Tick;
        }
    }
}
