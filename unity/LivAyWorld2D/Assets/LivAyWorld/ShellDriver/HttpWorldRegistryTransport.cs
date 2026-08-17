#nullable disable

using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace LivAy.World.Shell.Unity2D.Driver
{
    /// <summary>
    /// 세계 등록 실 HTTP. `POST {baseUrl}/api/v1/world/worlds`.
    ///
    /// <b>상태 코드를 보존해 던진다</b> — <see cref="WorldRegistrar"/>가 403(남의 세계)과
    /// 그 밖의 실패(망·배포 중)를 갈라야 하고, 갈리지 않으면 5초마다 서버를 때린다.
    /// </summary>
    public sealed class HttpWorldRegistryTransport : IWorldRegistryTransport, IDisposable
    {
        private readonly HttpClient _http;
        private readonly string _url;
        private readonly Func<string> _idToken;

        public HttpWorldRegistryTransport(string baseUrl, Func<string> idToken = null,
            HttpClient http = null)
        {
            if (string.IsNullOrEmpty(baseUrl))
                throw new ArgumentException("baseUrl이 비어 있다", nameof(baseUrl));
            _url = baseUrl.TrimEnd('/') + "/api/v1/world/worlds";
            _idToken = idToken;
            _http = http ?? new HttpClient();
        }

        public async Task<string> RegisterAsync(string json)
        {
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var request = new HttpRequestMessage(HttpMethod.Post, _url) { Content = content };

            string token = _idToken?.Invoke();
            if (!string.IsNullOrEmpty(token))
                request.Headers.Add("Authorization", "Bearer " + token);

            using var response = await _http.SendAsync(request);
            string body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
                throw new WorldRegistryException((int)response.StatusCode, body);
            return body;
        }

        public void Dispose() => _http.Dispose();
    }
}
