// Unity 컴파일은 nullable을 켜지 않는다. 이 파일은 테스트 프로젝트(nullable 켜짐)에도
// 링크되므로 실제 컴파일 조건을 명시해 경고 차이를 없앤다.
#nullable disable

using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace LivAy.World.Shell.Unity2D
{
    /// <summary>HTTP 상태를 보존하는 실패. 재시도할 실패와 그렇지 않은 실패를 가른다.</summary>
    public sealed class WorldRegistryException : Exception
    {
        public int StatusCode { get; }

        public WorldRegistryException(int statusCode, string body)
            : base($"world-api {statusCode}: {body}")
            => StatusCode = statusCode;
    }

    /// <summary>세계 등록 호출. 실 HTTP는 이 뒤에 둔다.</summary>
    public interface IWorldRegistryTransport
    {
        /// <summary>`POST /api/v1/world/worlds`. 실패는 <see cref="WorldRegistryException"/>.</summary>
        Task<string> RegisterAsync(string json);
    }

    /// <summary>
    /// 보고를 보내기 전에 세계가 레지스트리에 있게 만든다.
    ///
    /// <b>왜 필요한가.</b> 이벤트 보고 라우트는 `require_may_enter`를 지나므로 레지스트리에
    /// 없는 `worldId`는 **404**다. 커서는 성공에만 전진하니 등록을 빠뜨리면 보고가 조용히
    /// 영구 정지하고 이벤트는 링버퍼에서 덮인다 — 화면에는 경고만 흐른다. 서버 쪽 등록은
    /// "최초 사용 시점의 upsert"로 설계돼 있는데 **부르는 쪽이 없었다.** 그 자리가 여기다.
    ///
    /// <b>403은 재시도하지 않는다.</b> 남이 소유한 세계라는 뜻이고 기다려도 바뀌지 않는다.
    /// 5초 주기로 두드리면 서버만 때린다. 그 밖의 실패는 재시도한다 — 망·배포 중일 수 있다.
    /// </summary>
    public sealed class WorldRegistrar
    {
        private readonly IWorldRegistryTransport _transport;
        private readonly string _visibility;
        private readonly Action<string> _warn;
        private readonly HashSet<string> _ready = new HashSet<string>();
        private readonly HashSet<string> _forbidden = new HashSet<string>();
        private Task<bool> _inFlight;

        /// <summary>등록 호출 횟수. 성공한 세계를 다시 등록하지 않는지 본다.</summary>
        public int RegisterCalls { get; private set; }

        public WorldRegistrar(IWorldRegistryTransport transport, string visibility = "private",
            Action<string> warn = null)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _visibility = visibility;
            _warn = warn;
        }

        /// <summary>이 세계로 보고해도 되는가 (등록이 끝났는가).</summary>
        public bool IsReady(string worldId) => _ready.Contains(worldId);

        /// <summary>거절된 세계인가 — 재시도해도 소용없다.</summary>
        public bool IsForbidden(string worldId) => _forbidden.Contains(worldId);

        /// <summary>
        /// 필요하면 등록한다. 이미 됐으면 호출 없이 <c>true</c>.
        /// <b>앞선 등록이 끝나지 않았으면 그것을 기다린다</b> — 같은 세계를 두 번 등록할
        /// 이유가 없다.
        /// </summary>
        public Task<bool> EnsureRegisteredAsync(string worldId, string parentWorldId = null)
        {
            if (string.IsNullOrEmpty(worldId))
                return Task.FromResult(false);
            if (_ready.Contains(worldId))
                return Task.FromResult(true);
            if (_forbidden.Contains(worldId))
                return Task.FromResult(false);
            if (_inFlight != null && !_inFlight.IsCompleted)
                return _inFlight;
            _inFlight = RegisterOnceAsync(worldId, parentWorldId);
            return _inFlight;
        }

        private async Task<bool> RegisterOnceAsync(string worldId, string parentWorldId)
        {
            RegisterCalls++;
            try
            {
                var body = new Newtonsoft.Json.Linq.JObject
                {
                    ["worldId"] = worldId,
                    ["visibility"] = _visibility,
                };
                // 계보는 있을 때만 보낸다. 분기로 생긴 세계여야 값이 있고, 서버는 그것으로
                // "계보의 잎부터 지운다"를 계산한다 — 자식이 부모의 이력을 공유하므로
                // 부모를 먼저 내려도 메모리가 돌아오지 않는다.
                if (!string.IsNullOrEmpty(parentWorldId))
                    body["parentWorldId"] = parentWorldId;
                await _transport.RegisterAsync(body.ToString(Newtonsoft.Json.Formatting.None));
            }
            catch (WorldRegistryException e) when (e.StatusCode == 403)
            {
                // 남의 세계다. 기다려도 바뀌지 않으므로 두드리지 않는다.
                _forbidden.Add(worldId);
                _warn?.Invoke($"world {worldId} 등록 거절 — 다른 소유자의 세계다: {e.Message}");
                return false;
            }
            catch (Exception e)
            {
                // 재시도 대상. 등록 표시를 남기지 않으므로 다음 주기가 다시 시도한다.
                _warn?.Invoke($"world {worldId} 등록 실패 (다음 주기에 재시도): {e.Message}");
                return false;
            }
            _ready.Add(worldId);
            return true;
        }
    }
}
