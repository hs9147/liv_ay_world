#nullable disable

using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace LivAy.World.Shell.Unity2D.Driver
{
    /// <summary>
    /// 장면 payload 수신 실 HTTP. `POST {baseUrl}/api/v1/world/scene-payload`.
    ///
    /// 본문은 <see cref="RemoteSceneSource.BuildRequest"/>가 만든 그대로 보낸다 — 이쪽은
    /// 문자열을 나르기만 한다. 실패는 예외로 올리고 재시도 판단은 부르는 쪽이 한다
    /// (재실 신고 전송과 같은 규칙).
    /// </summary>
    public sealed class HttpScenePayloadTransport : IScenePayloadTransport, IDisposable
    {
        private readonly HttpClient _http;
        private readonly string _url;
        private readonly Func<string> _idToken;

        public HttpScenePayloadTransport(string baseUrl, Func<string> idToken = null,
            HttpClient http = null)
        {
            if (string.IsNullOrEmpty(baseUrl))
                throw new ArgumentException("baseUrl이 비어 있다", nameof(baseUrl));
            _url = baseUrl.TrimEnd('/') + "/api/v1/world/scene-payload";
            _idToken = idToken;
            _http = http ?? new HttpClient();
        }

        public async Task<string> FetchAsync(string requestBody)
        {
            using var content = new StringContent(requestBody, Encoding.UTF8, "application/json");
            using var request = new HttpRequestMessage(HttpMethod.Post, _url) { Content = content };

            string token = _idToken?.Invoke();
            if (!string.IsNullOrEmpty(token))
                request.Headers.Add("Authorization", "Bearer " + token);

            using var response = await _http.SendAsync(request);
            string body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException($"world-api {(int)response.StatusCode}: {body}");
            return body;
        }

        public void Dispose() => _http.Dispose();
    }
}
