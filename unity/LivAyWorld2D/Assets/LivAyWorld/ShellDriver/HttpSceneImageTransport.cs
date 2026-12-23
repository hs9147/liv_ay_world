#nullable disable
using System;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace LivAy.World.Shell.Unity2D.Driver
{
    public sealed class HttpSceneImageTransport : ISceneImageTransport, IDisposable
    {
        private readonly HttpClient _http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
        private readonly CancellationTokenSource _stop = new CancellationTokenSource();
        private readonly string _url;
        private readonly Func<string> _token;

        public HttpSceneImageTransport(string baseUrl, Func<string> token)
        {
            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) || uri.Scheme != "https")
                throw new ArgumentException("media-api HTTPS 주소가 필요하다", nameof(baseUrl));
            _url = baseUrl.TrimEnd('/') + "/api/v1/game/generate/image";
            _token = token;
        }

        public async Task<string> GenerateAsync(string body)
        {
            string token = _token?.Invoke();
            if (string.IsNullOrEmpty(token)) throw new InvalidOperationException("로그인이 필요하다");
            using var request = new HttpRequestMessage(HttpMethod.Post, _url);
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
            request.Headers.Add("Authorization", "Bearer " + token);
            using var response = await _http.SendAsync(request, _stop.Token);
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException($"이미지 생성 실패: HTTP {(int)response.StatusCode}");
            return await response.Content.ReadAsStringAsync();
        }

        public async Task<byte[]> DownloadAsync(string url)
        {
            // 외부 저장소로 Firebase 토큰을 전달하지 않는다.
            using var response = await _http.GetAsync(url, _stop.Token);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsByteArrayAsync();
        }

        public void Dispose()
        {
            _stop.Cancel();
            _http.Dispose();
            _stop.Dispose();
        }
    }
}
