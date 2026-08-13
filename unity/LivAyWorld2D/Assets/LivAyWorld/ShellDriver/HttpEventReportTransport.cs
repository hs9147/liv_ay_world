#nullable disable

using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace LivAy.World.Shell.Unity2D.Driver
{
    /// <summary>
    /// 실 HTTP 전송. `livay-world-api`의 `POST /api/v1/world/event-reports`로 보낸다.
    ///
    /// `HttpClient`를 쓰는 이유: <see cref="EventReportSender"/>가 `Task` 기반이고
    /// 스탠드얼론(Mono/IL2CPP)에서 그대로 동작한다. **WebGL에서는 쓸 수 없다** —
    /// studio가 WebGL 프리뷰로 연계하는 시점에 `UnityWebRequest` 구현을 하나 더 두고
    /// 같은 인터페이스로 갈아 끼운다.
    ///
    /// 인증은 Firebase ID Token이다 (분산 체제 규칙 3: 각 서비스가 자체 검증).
    /// 토큰 공급자를 주입받는다 — 앱의 인증 계층이 아직 없으므로 그 자리를 비워 둔다.
    /// </summary>
    public sealed class HttpEventReportTransport : IEventReportTransport, IDisposable
    {
        private readonly HttpClient _http;
        private readonly string _url;
        private readonly Func<string> _idToken;

        public HttpEventReportTransport(string baseUrl, Func<string> idToken = null,
            HttpClient http = null)
        {
            if (string.IsNullOrEmpty(baseUrl))
                throw new ArgumentException("baseUrl이 비어 있다", nameof(baseUrl));
            _url = baseUrl.TrimEnd('/') + "/api/v1/world/event-reports";
            _idToken = idToken;
            _http = http ?? new HttpClient();
        }

        public async Task<string> PostAsync(string json)
        {
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var request = new HttpRequestMessage(HttpMethod.Post, _url) { Content = content };

            string token = _idToken?.Invoke();
            if (!string.IsNullOrEmpty(token))
                request.Headers.Add("Authorization", "Bearer " + token);

            using var response = await _http.SendAsync(request);
            string body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
            {
                // 커서를 전진시키지 않도록 예외로 올린다 — 재전송은 서버에서 멱등이다.
                throw new HttpRequestException(
                    $"world-api {(int)response.StatusCode}: {body}");
            }
            return body;
        }

        public void Dispose() => _http.Dispose();
    }
}
