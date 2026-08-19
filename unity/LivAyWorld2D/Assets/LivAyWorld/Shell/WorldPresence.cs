// Unity 컴파일은 nullable을 켜지 않는다. 이 파일은 테스트 프로젝트(nullable 켜짐)에도
// 링크되므로 실제 컴파일 조건을 명시해 경고 차이를 없앤다.
#nullable disable

using System;
using System.Threading.Tasks;

namespace LivAy.World.Shell.Unity2D
{
    /// <summary>재실 신고 호출. 실 HTTP는 이 뒤에 둔다.</summary>
    public interface IWorldPresenceTransport
    {
        /// <summary>`POST /api/v1/world/worlds/{worldId}/enter`.</summary>
        Task<string> EnterAsync(string worldId);

        /// <summary>`POST /api/v1/world/worlds/{worldId}/leave`.</summary>
        Task<string> LeaveAsync(string worldId);
    }

    /// <summary>
    /// 지금 어느 세계에 있는지를 서버에 알린다.
    ///
    /// <b>왜 필요한가.</b> 서버는 `world_occupancy/{uid}`로 R-13(비아토레는 유일하다)을
    /// 저장 구조로 강제하고, 하역 정책은 "재실자가 있는 세계는 내리지 않는다"를 그 위에
    /// 세운다. 그런데 **진입을 신고하는 쪽이 없었다** — 표가 늘 비어 있으니 그 두 장치가
    /// 모두 헛돌았고, 비아토레가 안에 있는 세계도 하역 후보로 올라올 수 있었다.
    ///
    /// <b>이동은 진입 한 번이다.</b> 서버가 문서 하나를 덮어쓰므로 "B에 들어가면 A에서
    /// 빠진다"가 한 번의 쓰기로 성립한다 (D-3 ①). 클라이언트가 A를 먼저 비우면 진입이
    /// 실패했을 때 유일한 존재가 어디에도 없게 된다 — 그래서 `Leave`는 이동이 아니라
    /// **종료**에만 쓴다.
    /// </summary>
    public sealed class WorldPresence
    {
        private readonly IWorldPresenceTransport _transport;
        private readonly Action<string> _warn;
        private Task<bool> _inFlight;

        /// <summary>서버가 아는 현재 세계. 아직 신고하지 않았으면 null.</summary>
        public string CurrentWorldId { get; private set; }

        /// <summary>진입 호출 횟수. 같은 세계를 다시 신고하지 않는지 본다.</summary>
        public int EnterCalls { get; private set; }

        public WorldPresence(IWorldPresenceTransport transport, Action<string> warn = null)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _warn = warn;
        }

        public bool IsPresentIn(string worldId) =>
            !string.IsNullOrEmpty(worldId) && CurrentWorldId == worldId;

        /// <summary>
        /// 필요하면 진입을 신고한다. 이미 그 세계면 호출하지 않는다.
        /// 실패하면 <c>false</c>이고 신고 상태를 바꾸지 않는다 — 다음 주기가 다시 시도한다.
        /// </summary>
        public Task<bool> EnsurePresentAsync(string worldId)
        {
            if (string.IsNullOrEmpty(worldId))
                return Task.FromResult(false);
            if (CurrentWorldId == worldId)
                return Task.FromResult(true);
            if (_inFlight != null && !_inFlight.IsCompleted)
                return _inFlight;
            _inFlight = EnterOnceAsync(worldId);
            return _inFlight;
        }

        /// <summary>종료할 때 자리를 비운다. 실패해도 되돌릴 것이 없다(이미 나가는 중이다).</summary>
        public async Task<bool> LeaveAsync()
        {
            string worldId = CurrentWorldId;
            if (string.IsNullOrEmpty(worldId))
                return true;
            try
            {
                await _transport.LeaveAsync(worldId);
            }
            catch (Exception e)
            {
                // 남은 재실 기록은 그 세계를 하역 후보에서 계속 빼 놓는다. 서버가 활동
                // 시각으로 낡은 기록을 걸러 내므로 영구 고정은 아니다.
                _warn?.Invoke($"world {worldId} 퇴장 신고 실패 (재실 기록이 남는다): {e.Message}");
                return false;
            }
            CurrentWorldId = null;
            return true;
        }

        private async Task<bool> EnterOnceAsync(string worldId)
        {
            EnterCalls++;
            try
            {
                await _transport.EnterAsync(worldId);
            }
            catch (Exception e)
            {
                _warn?.Invoke($"world {worldId} 진입 신고 실패 (다음 주기에 재시도): {e.Message}");
                return false;
            }
            CurrentWorldId = worldId;
            return true;
        }
    }
}
