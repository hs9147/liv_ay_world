#nullable disable

using System;
using System.Threading.Tasks;
using UnityEngine;

namespace LivAy.World.Shell.Unity2D.Driver
{
    /// <summary>
    /// UI 로그인. <see cref="EventReportDriver"/>에 ID Token 공급자를 꽂아 주는 것이 일이다.
    ///
    /// IMGUI(`OnGUI`)를 쓰는 이유는 `DebugInspector`와 같다 — 씬 에셋(Canvas·프리팹) 없이
    /// 코드만으로 서고, 그래서 컨테이너 CI가 컴파일까지 검증할 수 있다.
    ///
    /// <b>이 컴포넌트는 월드를 건드리지 않는다.</b> 인증은 앱 셸의 일이고(D-10) View는
    /// 단방향 수신자다(D-13).
    /// </summary>
    public sealed class LoginPanel : MonoBehaviour
    {
        [Tooltip("Firebase 웹 API 키. 시크릿이 아니지만 저장소에 박지 않는다.")]
        public string WebApiKey = "";

        [Tooltip("로그인 성공 시 토큰 공급자를 꽂을 대상.")]
        public EventReportDriver Driver;

        public bool Show = true;

        private FirebaseAuthClient _client;
        private HttpAuthTransport _transport;
        private Task _pending;
        private string _email = "";
        private string _password = "";
        private string _status = "로그인이 필요하다";

        /// <summary>로그인한 uid. **세계 등록·소유 판정이 이 값으로 이뤄진다.**</summary>
        public string Uid => _client?.Uid;
        public string CurrentToken => _client?.CurrentToken;

        private void OnDestroy() => _transport?.Dispose();

        private void Update()
        {
            if (_client == null || _pending != null)
            {
                if (_pending != null && _pending.IsCompleted)
                    _pending = null;
                return;
            }
            // 만료 전에 갱신한다 — ID Token은 1시간이고 보고는 5초 주기다.
            // **로그인해 있을 때만** 시도한다. 로그인 실패 직후에도 `_client`는 살아
            // 있으므로 이 가드가 없으면 매 프레임 갱신을 시도해 실패 문구가 로그인 실패
            // 이유를 덮어쓴다.
            if (_client.IsSignedIn && _client.NeedsRefresh)
                _pending = Refresh();
        }

        private void OnGUI()
        {
            if (!Show)
                return;

            var box = new Rect(8, 150, 460, _client?.CurrentToken != null ? 84 : 108);
            GUI.Box(box, string.Empty);

            if (_client?.CurrentToken != null)
            {
                GUI.Label(new Rect(16, 156, 440, 20), $"로그인: {_client.Uid}");
                GUI.Label(new Rect(16, 176, 440, 20),
                    $"토큰 만료: {_client.ExpiresAt:HH:mm:ss}  갱신 {_client.RefreshCount}회");
                GUI.Label(new Rect(16, 196, 440, 20), _status);
                if (GUI.Button(new Rect(16, 214, 100, 20), "로그아웃"))
                {
                    _client.SignOut();
                    _status = "로그아웃했다";
                }
                return;
            }

            GUI.Label(new Rect(16, 156, 100, 20), "이메일");
            _email = GUI.TextField(new Rect(116, 156, 340, 20), _email);
            GUI.Label(new Rect(16, 180, 100, 20), "비밀번호");
            _password = GUI.PasswordField(new Rect(116, 180, 340, 20), _password, '*');
            GUI.Label(new Rect(16, 228, 440, 20), _status);

            bool busy = _pending != null;
            if (GUI.Button(new Rect(16, 204, 100, 20), busy ? "..." : "로그인") && !busy)
                _pending = SignIn();
        }

        private async Task SignIn()
        {
            if (string.IsNullOrEmpty(WebApiKey))
            {
                _status = "WebApiKey가 비어 있다";
                return;
            }
            try
            {
                _transport ??= new HttpAuthTransport(WebApiKey);
                _client ??= new FirebaseAuthClient(_transport);
                await _client.SignInAsync(_email, _password);
                _password = "";
                _status = "로그인 성공";
                // 드라이버는 Start에서 공급자를 감싸 두므로 지금 꽂아도 반영된다.
                if (Driver != null)
                    Driver.IdTokenProvider = () => _client.CurrentToken;
            }
            catch (Exception e)
            {
                _status = $"로그인 실패: {e.Message}";
            }
        }

        private async Task Refresh()
        {
            bool ok = await _client.EnsureFreshAsync();
            _status = ok ? "토큰 갱신" : "토큰 갱신 실패 — 다시 로그인해야 한다";
        }
    }
}
