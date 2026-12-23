#nullable disable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace LivAy.World.Shell.Unity2D
{
    public interface ISceneImageTransport
    {
        Task<string> GenerateAsync(string requestBody);
    }

    /// <summary>유료 생성은 세션·장면별 한 번만. 다운로드 재시도는 생성과 분리한다.</summary>
    public sealed class SceneImageSource
    {
        private readonly ISceneImageTransport _transport;
        private readonly Dictionary<string, Task<string>> _requests = new Dictionary<string, Task<string>>();

        public SceneImageSource(ISceneImageTransport transport) =>
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));

        public Task<string> GenerateAsync(string sessionId, string sceneId, string style)
        {
            if (string.IsNullOrWhiteSpace(sessionId) || string.IsNullOrWhiteSpace(sceneId))
                throw new ArgumentException("세션과 장면이 필요하다");
            string key = new JArray(sessionId, sceneId).ToString(Newtonsoft.Json.Formatting.None);
            if (_requests.TryGetValue(key, out var existing)) return existing;
            // 실패도 보관한다. 타임아웃은 서버 생성 실패를 뜻하지 않으므로 재과금하지 않는다.
            var request = GenerateCoreAsync(sessionId, sceneId, style);
            _requests.Add(key, request);
            return request;
        }

        private async Task<string> GenerateCoreAsync(string sessionId, string sceneId, string style)
        {
            string body = new JObject {
                ["session_id"] = sessionId, ["scene_id"] = sceneId, ["style"] = style
            }.ToString(Newtonsoft.Json.Formatting.None);
            string response = await _transport.GenerateAsync(body);
            string url = (string)JObject.Parse(response)["image_url"];
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https")
                throw new FormatException("이미지 응답에 HTTPS image_url이 없다");
            return url;
        }
    }
}
