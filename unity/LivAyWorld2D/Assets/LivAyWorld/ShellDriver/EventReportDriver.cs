#nullable disable

using System;
using System.Threading.Tasks;
using LivAy.World.Kernel.Transactions;
using UnityEngine;

namespace LivAy.World.Shell.Unity2D.Driver
{
    /// <summary>
    /// <see cref="EventReportSender"/>를 주기적으로 돌리는 앱 셸 드라이버.
    ///
    /// <b>왜 별도 어셈블리인가.</b> `LivAyWorld.Shell`은 `noEngineReferences`로 엔진에
    /// 묶이지 않게 뒀다 — 그래야 테스트 프로젝트에 링크해 커서 규칙을 CI에서 검증할 수
    /// 있다. MonoBehaviour는 UnityEngine을 요구하므로 여기가 그 경계다. View에 두는
    /// 선택은 D-13(단방향 수신자)을 깨므로 배제했다.
    ///
    /// <b>이 컴포넌트는 월드를 읽기만 한다.</b> 보고는 값 복사본이고(`BuildReport`)
    /// 월드에 아무것도 쓰지 않는다.
    /// </summary>
    public sealed class EventReportDriver : MonoBehaviour
    {
        [Tooltip("livay-world-api 베이스 URL. 비우면 전송하지 않는다.")]
        public string BaseUrl = "";

        [Tooltip("전송 주기(초). 짧을수록 이벤트 링버퍼 유실 위험이 준다.")]
        [Range(1f, 60f)] public float IntervalSeconds = 5f;

        /// <summary>보고 대상 월드의 소유자. `WorldViewRoot`가 들고 있는 Host를 넣는다.</summary>
        public WorldHost Host;

        /// <summary>Firebase ID Token 공급자. 앱의 인증 계층이 붙을 자리다.</summary>
        public Func<string> IdTokenProvider;

        private EventReportSender _sender;
        private HttpEventReportTransport _transport;
        private HttpWorldRegistryTransport _registryTransport;
        private WorldRegistrar _registrar;
        private HttpWorldPresenceTransport _presenceTransport;
        private WorldPresence _presence;
        private Task<bool> _inFlight;
        private float _elapsed;

        /// <summary>서버가 아는 마지막 seq. 진단용 표시에 쓴다.</summary>
        public long Cursor => _sender?.Cursor ?? 0;

        private void Start()
        {
            if (string.IsNullOrEmpty(BaseUrl))
            {
                Debug.Log("EventReportDriver: BaseUrl이 비어 있어 전송하지 않는다");
                enabled = false;
                return;
            }
            // 공급자를 **감싸서** 넘긴다. 그대로 넘기면 Start 시점의 값(보통 null)이
            // 붙박이가 되고, 이후 로그인이 꽂아 준 공급자가 반영되지 않는다 —
            // 화면은 로그인 상태인데 전송은 계속 401이 된다.
            _transport = new HttpEventReportTransport(BaseUrl, () => IdTokenProvider?.Invoke());
            _sender = new EventReportSender(_transport, cursor: 0, warn: Debug.LogWarning);
            _registryTransport = new HttpWorldRegistryTransport(
                BaseUrl, () => IdTokenProvider?.Invoke());
            _registrar = new WorldRegistrar(_registryTransport, warn: Debug.LogWarning);
            _presenceTransport = new HttpWorldPresenceTransport(
                BaseUrl, () => IdTokenProvider?.Invoke());
            _presence = new WorldPresence(_presenceTransport, warn: Debug.LogWarning);
        }

        private void OnDestroy()
        {
            // 자리를 비우고 나간다. 남은 재실 기록은 그 세계를 하역 후보에서 빼 놓는다.
            // 강제 종료로 이 경로를 못 타면 서버가 활동 시각으로 걸러 낸다.
            _ = _presence?.LeaveAsync();   // 종료 경로라 기다리지 않는다
            _transport?.Dispose();
            _registryTransport?.Dispose();
            _presenceTransport?.Dispose();
        }

        private void Update()
        {
            if (Host == null || _sender == null)
                return;

            // 앞선 전송이 끝나지 않았으면 새로 시작하지 않는다 — 겹치면 같은 구간을
            // 두 번 보내고 커서가 어느 응답을 따를지 모호해진다.
            if (_inFlight != null)
            {
                if (!_inFlight.IsCompleted)
                    return;
                _inFlight = null;
            }

            _elapsed += Time.deltaTime;
            if (_elapsed < IntervalSeconds)
                return;
            _elapsed = 0f;

            // 등록 → 진입 신고 → 보고. 앞의 둘은 한 주기에 묶는다(in-flight 가드가
            // 하나다). 레지스트리에 없는 세계로 보고하면 404이고, 진입을 신고하지 않으면
            // 서버의 재실 표가 비어 **비아토레가 안에 있는 세계도 하역 후보로 올라온다.**
            var meta = Host.Live.World.Meta;
            if (_presence != null && !_presence.IsPresentIn(meta.WorldId))
            {
                _inFlight = ArriveAsync(meta.WorldId, meta.ParentWorldId);
                return;
            }

            _inFlight = _sender.FlushAsync(Host.Live.World);
        }

        /// <summary>등록과 진입을 한 번에. 등록이 실패하면 진입은 시도하지 않는다.</summary>
        private async Task<bool> ArriveAsync(string worldId, string parentWorldId)
        {
            if (!await _registrar.EnsureRegisteredAsync(worldId, parentWorldId))
                return false;
            return await _presence.EnsurePresentAsync(worldId);
        }
    }
}
