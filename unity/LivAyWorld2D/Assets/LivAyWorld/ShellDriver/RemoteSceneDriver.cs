#nullable disable

using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Transactions;
using UnityEngine;

namespace LivAy.World.Shell.Unity2D.Driver
{
    /// <summary>
    /// 서버가 만든 장면을 주기적으로 받아 세계에 적용한다.
    ///
    /// <see cref="TutorialSceneDriver"/>가 StreamingAssets에서 읽는 자리를 망으로 바꾼
    /// 것이고, 나머지는 같다 — 순서·중복 방지·Edit 큐잉은 <see cref="RemoteSceneSource"/>에
    /// 있고 그쪽은 엔진에 묶이지 않아 CI가 규칙을 검증한다. 여기는 **주기를 세고 넘기는
    /// 일**만 한다.
    ///
    /// 둘을 같은 세계에 동시에 붙이지 않는다 — 튜토리얼 자산과 서버 장면이 같은 인물을
    /// 두 번 세운다.
    /// </summary>
    public sealed class RemoteSceneDriver : MonoBehaviour
    {
        [Tooltip("world-api 주소. EventReportDriver와 같은 값을 쓴다.")]
        public string BaseUrl = "";

        [Tooltip("게임 세션 id. 이 세션의 현재 장면을 받는다.")]
        public string SessionId = "";

        [Tooltip("media-api HTTPS 주소. 입력하면 장면당 2보석으로 이미지를 자동 생성한다.")]
        public string MediaBaseUrl = "";
        public string ImageStyle = "anime";
        public LoginPanel Login;
        public RealtimeSceneImageDriver Images { get; private set; }

        [Tooltip("조회 주기(초).")]
        [Range(1f, 60f)] public float IntervalSeconds = 5f;

        /// <summary>적용 대상 월드. `WorldViewRoot`가 들고 있는 Host를 넣는다.</summary>
        public WorldHost Host;

        /// <summary>ID Token 공급자. `LoginPanel`이 배선한다.</summary>
        public System.Func<string> IdTokenProvider;

        private RemoteSceneSource _source;
        private HttpScenePayloadTransport _transport;
        private float _elapsed;
        private bool _pluginsLoaded;

        /// <summary>마지막으로 적용한 장면. 진단용 표시에 쓴다.</summary>
        public string AppliedSceneId => _source?.AppliedSceneId;

        private void Start()
        {
            Host ??= GetComponent<LivAy.World.View.Unity2D.WorldViewRoot>()?.Host;
            Login ??= GetComponent<LoginPanel>();
            if (string.IsNullOrEmpty(BaseUrl) || string.IsNullOrEmpty(SessionId))
            {
                Debug.Log("RemoteSceneDriver: BaseUrl 또는 SessionId가 비어 꺼진다");
                enabled = false;
                return;
            }
            // 토큰은 늦게 들어온다 — 지금 값을 굳히지 않고 부를 때 읽는다
            // (EventReportDriver가 같은 이유로 늦은 배선을 쓴다).
            System.Func<string> token = () => IdTokenProvider?.Invoke() ?? Login?.CurrentToken;
            _transport = new HttpScenePayloadTransport(BaseUrl, token);
            _source = new RemoteSceneSource(_transport, Debug.LogWarning);
            if (!string.IsNullOrWhiteSpace(MediaBaseUrl))
            {
                Images = gameObject.AddComponent<RealtimeSceneImageDriver>();
                try { Images.Initialize(this, MediaBaseUrl, token); }
                catch (System.Exception e)
                {
                    Debug.LogWarning("실시간 이미지 초기화 실패: " + e.Message);
                    Destroy(Images);
                    Images = null;
                }
            }
        }

        private void Update()
        {
            if (Host == null || _source == null)
                return;

            // story.* Command는 StoryAdapterPlugin이 등록해야 존재한다. View는 Plugin을
            // 참조하지 않으므로(D-13) 여기서 늦게 설치한다 — Host에 넣어야 Commit이
            // 런타임을 재조립해도 살아남는다 (WorldHost.InstallPlugins 참조).
            if (!_pluginsLoaded)
            {
                bool storyInstalled = false;
                foreach (var plugin in Host.Live.Plugins.Loaded)
                    if (plugin.Id == "story") storyInstalled = true;
                if (!storyInstalled)
                    Host.InstallPlugins(new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin());
                _pluginsLoaded = true;
            }

            _elapsed += Time.deltaTime;
            if (_elapsed < IntervalSeconds)
                return;
            _elapsed = 0f;

            var scope = new ExecScope(new ActorRef(ActorKind.Plugin, "app-shell"),
                $"remote-scene-{SessionId}");
            _source.PollAsync(Host, SessionId, scope);
        }

        private void OnDestroy() => _transport?.Dispose();
    }
}
