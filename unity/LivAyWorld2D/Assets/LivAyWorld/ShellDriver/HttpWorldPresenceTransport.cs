#nullable disable

using System;
using System.Net.Http;
using System.Threading.Tasks;

namespace LivAy.World.Shell.Unity2D.Driver
{
    /// <summary>
    /// 재실 신고 실 HTTP. `POST {baseUrl}/api/v1/world/worlds/{worldId}/enter`(·`/leave`).
    ///
    /// 등록과 달리 403을 따로 가르지 않는다 — 진입 허용 판정은 등록에서 이미 한 번
    /// 걸러졌고, 여기서 거절되면 그 세계로는 보고도 못 한다. 실패는 다음 주기에 다시
    /// 시도하면 된다.
    /// </summary>
    public sealed class HttpWorldPresenceTransport : IWorldPresenceTransport, IDisposable
    {
        private readonly HttpClient _http;
        private readonly string _baseUrl;
        private readonly Func<string> _idToken;

        public HttpWorldPresenceTransport(string baseUrl, Func<string> idToken = null,
            HttpClient http = null)
        {
            if (string.IsNullOrEmpty(baseUrl))
                throw new ArgumentException("baseUrl이 비어 있다", nameof(baseUrl));
            _baseUrl = baseUrl.TrimEnd('/');
            _idToken = idToken;
            _http = http ?? new HttpClient();
        }

        public Task<string> EnterAsync(string worldId) => PostAsync(worldId, "enter");

        public Task<string> LeaveAsync(string worldId) => PostAsync(worldId, "leave");

        private async Task<string> PostAsync(string worldId, string action)
        {
            string url = $"{_baseUrl}/api/v1/world/worlds/{Uri.EscapeDataString(worldId)}/{action}";
            using var request = new HttpRequestMessage(HttpMethod.Post, url);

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
