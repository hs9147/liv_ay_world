// Unity 컴파일은 nullable을 켜지 않는다. 이 파일은 테스트 프로젝트(nullable 켜짐)에도
// 링크되므로 실제 컴파일 조건을 명시해 경고 차이를 없앤다.
#nullable disable

using System;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace LivAy.World.Shell.Unity2D
{
    /// <summary>Firebase Auth REST 호출. 실 HTTP는 이 뒤에 둔다 — 갱신 규칙을 망 없이 검증한다.</summary>
    public interface IAuthTransport
    {
        /// <summary>이메일·비밀번호 로그인. 응답 본문을 돌려준다. 실패는 예외로 던진다.</summary>
        Task<string> SignInAsync(string email, string password);

        /// <summary>refresh token으로 ID Token 재발급. 실패는 예외로 던진다.</summary>
        Task<string> RefreshAsync(string refreshToken);
    }

    /// <summary>
    /// 앱의 인증 계층. <see cref="HttpEventReportTransport"/>가 요구하는 ID Token을 공급한다
    /// (분산 체제 규칙 3: 각 서비스가 Firebase ID Token을 자체 검증).
    ///
    /// <b>갱신이 이 클래스의 존재 이유다.</b> Firebase ID Token은 1시간이면 만료되고
    /// 이벤트 보고는 기본 5초 주기다 — 갱신이 없으면 첫 한 시간 뒤 모든 전송이 401이 되고,
    /// 커서는 성공에만 전진하므로 조용히 멈춘다.
    ///
    /// <b>두 응답의 필드 이름이 다르다.</b> 로그인(identitytoolkit)은 `idToken`·`refreshToken`·
    /// `expiresIn`이고 갱신(securetoken)은 `id_token`·`refresh_token`·`expires_in`이다.
    /// 같은 파서를 쓰면 갱신 응답에서 토큰이 조용히 null이 된다.
    /// </summary>
    public sealed class FirebaseAuthClient
    {
        private readonly IAuthTransport _transport;
        private readonly Func<DateTimeOffset> _now;
        private readonly TimeSpan _margin;

        private string _refreshToken;
        private DateTimeOffset _expiresAt;
        private Task<bool> _inFlight;

        /// <summary>지금 쓸 수 있는 ID Token. 로그인 전이거나 갱신에 실패하면 null이다.</summary>
        public string CurrentToken { get; private set; }

        /// <summary>로그인한 사용자의 Firebase uid. **세계 등록·소유 판정이 이 값으로 이뤄진다.**</summary>
        public string Uid { get; private set; }

        /// <summary>갱신 호출 횟수. 진단용 — 주기가 과하게 돌고 있지 않은지 본다.</summary>
        public int RefreshCount { get; private set; }

        public DateTimeOffset ExpiresAt => _expiresAt;

        public FirebaseAuthClient(IAuthTransport transport, Func<DateTimeOffset> now = null,
            int refreshMarginSeconds = 300)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _now = now ?? (() => DateTimeOffset.UtcNow);
            _margin = TimeSpan.FromSeconds(refreshMarginSeconds);
        }

        /// <summary>갱신 수단을 들고 있는가. 로그인 실패·갱신 실패 후에는 false다.</summary>
        public bool IsSignedIn => _refreshToken != null;

        /// <summary>남은 수명이 여유분보다 적으면 갱신 대상이다.</summary>
        public bool NeedsRefresh => CurrentToken == null || _now() + _margin >= _expiresAt;

        /// <summary>로그인. 실패는 예외로 올린다 — 화면에 이유를 띄우는 쪽이 판단한다.</summary>
        public async Task SignInAsync(string email, string password)
        {
            var root = JObject.Parse(await _transport.SignInAsync(email, password));
            Uid = (string)root["localId"];
            Adopt(root, "idToken", "refreshToken", "expiresIn");
        }

        /// <summary>
        /// 필요하면 갱신한다. 로그인 전이거나 갱신이 실패하면 <c>false</c>.
        /// <b>앞선 갱신이 끝나지 않았으면 그것을 기다린다</b> — 겹치면 refresh token을
        /// 두 번 쓰고 어느 응답이 최신인지 모호해진다.
        /// </summary>
        public Task<bool> EnsureFreshAsync()
        {
            if (_refreshToken == null)
                return Task.FromResult(false);
            if (_inFlight != null && !_inFlight.IsCompleted)
                return _inFlight;
            if (!NeedsRefresh)
                return Task.FromResult(true);
            _inFlight = RefreshOnceAsync();
            return _inFlight;
        }

        /// <summary>로그아웃 — 토큰과 갱신 수단을 버린다.</summary>
        public void SignOut()
        {
            CurrentToken = null;
            _refreshToken = null;
            Uid = null;
            _expiresAt = default;
        }

        private async Task<bool> RefreshOnceAsync()
        {
            string json;
            try
            {
                json = await _transport.RefreshAsync(_refreshToken);
            }
            catch
            {
                // 만료된 토큰을 들고 있는 것보다 없는 것이 낫다 — 전송은 401로 실패하고
                // 커서는 그대로 남는다(유실 아님). 들고 있으면 상태가 거짓말을 한다.
                //
                // **갱신 수단까지 버린다.** 남겨 두면 `NeedsRefresh`가 계속 참이라
                // 호출자(매 프레임 도는 UI)가 실패한 갱신을 무한히 재시도한다. 세션을
                // 끝내고 다시 로그인하게 하는 쪽이 맞다 — 일시적 망 오류에도 로그인
                // 화면으로 내려가지만, 그 대가로 재시도 폭주가 구조적으로 불가능해진다.
                // 백오프가 필요해지면 그때 넣는다.
                SignOut();
                return false;
            }
            RefreshCount++;
            Adopt(JObject.Parse(json), "id_token", "refresh_token", "expires_in");
            return true;
        }

        private void Adopt(JObject root, string idKey, string refreshKey, string expiresKey)
        {
            CurrentToken = (string)root[idKey];
            // 갱신 응답이 refresh token을 생략하는 경우가 있으므로 있을 때만 바꾼다.
            _refreshToken = (string)root[refreshKey] ?? _refreshToken;
            _expiresAt = _now().AddSeconds(
                int.TryParse((string)root[expiresKey], out int seconds) ? seconds : 3600);
        }
    }
}
