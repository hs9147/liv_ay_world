#nullable disable

using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace LivAy.World.Shell.Unity2D.Driver
{
    /// <summary>
    /// Firebase Auth REST 실 호출. <see cref="HttpEventReportTransport"/>와 같은 이유로
    /// `HttpClient`를 쓴다 — 스탠드얼론(Mono/IL2CPP)에서 그대로 돌고, WebGL에서는
    /// `UnityWebRequest` 구현으로 갈아 끼운다.
    ///
    /// <b>API 키는 시크릿이 아니다.</b> Firebase 웹 API 키는 클라이언트에 노출되는 값이며
    /// 접근 통제는 서버 측 검증과 보안 규칙이 한다. 그래도 저장소에 박아 두지 않는다 —
    /// <see cref="LoginPanel"/>의 인스펙터 필드로 받는다.
    /// </summary>
    public sealed class HttpAuthTransport : IAuthTransport, IDisposable
    {
        private const string SignInEndpoint =
            "https://identitytoolkit.googleapis.com/v1/accounts:signInWithPassword?key=";
        private const string RefreshEndpoint =
            "https://securetoken.googleapis.com/v1/token?key=";

        private readonly HttpClient _http;
        private readonly string _apiKey;

        public HttpAuthTransport(string apiKey, HttpClient http = null)
        {
            if (string.IsNullOrEmpty(apiKey))
                throw new ArgumentException("Firebase 웹 API 키가 비어 있다", nameof(apiKey));
            _apiKey = apiKey;
            _http = http ?? new HttpClient();
        }

        public Task<string> SignInAsync(string email, string password)
        {
            // 수동 조립이다 — 이메일·비밀번호에 따옴표가 들어가면 깨진다. Newtonsoft로 쓴다.
            string body = new Newtonsoft.Json.Linq.JObject
            {
                ["email"] = email,
                ["password"] = password,
                ["returnSecureToken"] = true,
            }.ToString(Newtonsoft.Json.Formatting.None);

            return PostAsync(SignInEndpoint + _apiKey,
                new StringContent(body, Encoding.UTF8, "application/json"));
        }

        public Task<string> RefreshAsync(string refreshToken)
        {
            // securetoken은 form 인코딩이 문서화된 형태다.
            var form = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("grant_type", "refresh_token"),
                new KeyValuePair<string, string>("refresh_token", refreshToken),
            };
            return PostAsync(RefreshEndpoint + _apiKey, new FormUrlEncodedContent(form));
        }

        private async Task<string> PostAsync(string url, HttpContent content)
        {
            using (content)
            using (var response = await _http.PostAsync(url, content))
            {
                string body = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode)
                {
                    // Firebase는 INVALID_PASSWORD·EMAIL_NOT_FOUND·TOKEN_EXPIRED 같은 이유를
                    // 본문에 담는다. 그대로 올려 화면에 띄운다 — 뭉개면 로그인 실패의
                    // 원인을 알 수 없다.
                    throw new HttpRequestException(
                        $"firebase auth {(int)response.StatusCode}: {body}");
                }
                return body;
            }
        }

        public void Dispose() => _http.Dispose();
    }
}
