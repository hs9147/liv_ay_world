// Unity 컴파일은 nullable을 켜지 않는다. 이 파일은 테스트 프로젝트(nullable 켜짐)에도
// 링크되므로 실제 컴파일 조건을 명시해 경고 차이를 없앤다.
#nullable disable

using System;
using System.Text;
using System.Threading.Tasks;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Transactions;
using LivAy.World.Plugin.StoryAdapter;

namespace LivAy.World.Shell.Unity2D
{
    /// <summary>장면 payload 수신. 실 HTTP는 이 뒤에 둔다.</summary>
    public interface IScenePayloadTransport
    {
        /// <summary>
        /// `POST /api/v1/world/scene-payload`. 요청 본문은
        /// <c>{"sessionId": ..., "regions": [{"regionId","description"}]}</c>이고
        /// 응답은 ScenePayload JSON이다.
        /// </summary>
        Task<string> FetchAsync(string requestBody);
    }

    /// <summary>
    /// 서버가 만든 장면을 받아 세계에 적용한다.
    ///
    /// <b><see cref="SceneSequence"/>와 같은 규칙을 따른다.</b> 이미 적용한 장면은 다시
    /// 적용하지 않고(스폰과 상태 변경이 두 번 들어간다), Edit 모드면 전진하지 않고 다음
    /// 기회에 다시 시도한다. 다른 것은 장면이 어디서 오는가뿐이다 — 자산이 아니라 망이다.
    ///
    /// <b>지역 목록을 함께 보낸다.</b> 서버는 지도를 저장하지 않는다 — world의 존재
    /// 이유가 편집 가능성이라 등록 시점에 받아 두면 지형을 고친 순간부터 낡는다. 칸 배치는
    /// 이쪽이 저작된 등장 지점으로 하므로 서버에 필요한 것은 지역 이름과 서술뿐이고,
    /// 그건 매 요청에 실어 보낼 만큼 작다.
    ///
    /// <b>여기에 <c>begin_thinking</c>을 붙이지 않는다.</b> 이 호출의 AI 단계는 "어느
    /// 방에서 열리는가"를 고르는 것이지 인물의 숙고가 아니다. 대기시간을 생각 시간에
    /// 대응시키는 것은 플레이어 선택 → 다음 장면 생성(게임 API의 턴 호출)이고, 이 셸에는
    /// 아직 그 호출이 없다. 자리가 남았다고 끼워 맞추면 인물이 아무 이유 없이 숙고한다.
    /// </summary>
    public sealed class RemoteSceneSource
    {
        private readonly IScenePayloadTransport _transport;
        private readonly Action<string> _warn;
        private Task<bool> _inFlight;

        public RemoteSceneSource(IScenePayloadTransport transport, Action<string> warn = null)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _warn = warn;
        }

        /// <summary>서버 호출 횟수. 한 번에 하나만 도는지 본다.</summary>
        public int FetchCalls { get; private set; }

        /// <summary>마지막으로 적용을 마친 장면. 아직 없으면 null.</summary>
        public string AppliedSceneId { get; private set; }

        /// <summary>
        /// 한 번 받아 적용한다. 이미 도는 호출이 있으면 그것을 돌려준다 — 주기적으로
        /// 불려도 서버를 겹쳐 때리지 않는다.
        /// </summary>
        public Task<bool> PollAsync(WorldHost host, string sessionId, ExecScope scope)
        {
            if (host == null || string.IsNullOrEmpty(sessionId))
                return Task.FromResult(false);
            if (_inFlight != null && !_inFlight.IsCompleted)
                return _inFlight;

            _inFlight = FetchAndApplyAsync(host, sessionId, scope);
            return _inFlight;
        }

        private async Task<bool> FetchAndApplyAsync(WorldHost host, string sessionId, ExecScope scope)
        {
            string json;
            try
            {
                FetchCalls++;
                json = await _transport.FetchAsync(BuildRequest(host, sessionId));
            }
            catch (Exception e)
            {
                // 망 실패는 다음 주기가 다시 시도한다. 적용 상태를 바꾸지 않는다.
                _warn?.Invoke($"장면 수신 실패: {e.Message}");
                return false;
            }

            ScenePayload payload;
            try
            {
                payload = ScenePayloadLoader.Parse(json);
            }
            catch (Exception e)
            {
                _warn?.Invoke($"장면 해석 실패: {e.Message}");
                return false;
            }

            if (payload.SceneId == AppliedSceneId)
                return false;   // 아직 같은 장면이다. 서버가 다음 턴을 만들면 바뀐다.

            var result = SceneApplier.ApplyScene(host, payload, scope);
            if (!result.Applied)
            {
                // Edit 모드는 기다린다 — AppliedSceneId를 전진시키지 않으므로 편집이
                // 끝나면 같은 장면이 다시 시도된다 (SceneSequence와 같은 규칙).
                _warn?.Invoke($"scene {payload.SceneId} 적용 보류: {result.ErrorCode}");
                return false;
            }

            foreach (var w in result.Warnings)
                _warn?.Invoke($"scene {payload.SceneId}: {w}");

            AppliedSceneId = payload.SceneId;
            return true;
        }

        /// <summary>
        /// 요청 본문. 지역 목록은 <b>현재 세계에서</b> 만든다 — 편집으로 지형이 바뀌어도
        /// 다음 요청이 새 목록을 싣는다.
        ///
        /// 순회 순서는 <c>WorldState.Regions</c>가 SortedDictionary라 고정이다. 손으로
        /// 조립하는 이유는 앱 셸이 JSON 라이브러리 선택을 강제받지 않게 하기 위함이고,
        /// 담는 값이 문자열 둘뿐이라 그럴 만하다.
        /// </summary>
        public static string BuildRequest(WorldHost host, string sessionId)
        {
            var sb = new StringBuilder();
            sb.Append("{\"sessionId\":").Append(Quote(sessionId)).Append(",\"regions\":[");
            bool first = true;
            foreach (var kv in host.Live.World.Regions)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append("{\"regionId\":").Append(Quote(kv.Key))
                  .Append(",\"description\":").Append(Quote(kv.Value.Description)).Append('}');
            }
            return sb.Append("]}").ToString();
        }

        private static string Quote(string value)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in value ?? "")
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }
    }
}
