// Unity 컴파일은 nullable을 켜지 않는다. 이 파일은 테스트 프로젝트(nullable 켜짐)에도
// 링크되므로 실제 컴파일 조건을 명시해 경고 차이를 없앤다.
#nullable disable

using System;
using System.Threading.Tasks;
using LivAy.World.Kernel.WorldModel;
using LivAy.World.Plugin.StoryAdapter;

namespace LivAy.World.Shell.Unity2D
{
    /// <summary>전송 수단. 실제 HTTP는 이 인터페이스 뒤에 둔다 — 조립을 망 없이 검증한다.</summary>
    public interface IEventReportTransport
    {
        /// <summary>본문을 보내고 응답 본문을 돌려준다. 실패는 예외로 던진다.</summary>
        Task<string> PostAsync(string json);
    }

    /// <summary>
    /// 이벤트 보고를 world-api로 올린다 (D-1). <b>앱 셸의 일이다</b> — Plugin은 network
    /// 권한이 없고(D-10) View는 단방향 수신자다(D-13).
    ///
    /// 커서 규칙이 이 클래스의 핵심이다:
    /// <list type="bullet">
    /// <item>성공했을 때만 커서를 전진시킨다 — 실패하면 다음에 같은 구간을 다시 보낸다.
    /// 서버가 <c>toSeq</c>를 문서 ID로 쓰므로 재전송은 멱등이다.</item>
    /// <item>전진 대상은 우리가 보낸 <c>toSeq</c>가 아니라 <b>서버가 돌려준
    /// <c>storedToSeq</c></b>다. 중복·지연으로 양쪽이 갈렸을 때 서버 값으로 수렴한다.</item>
    /// </list>
    ///
    /// <b>이벤트 링버퍼는 유한하다.</b> 충분히 자주 부르지 않으면 오래된 이벤트가 덮여
    /// 사라지고, 그때 서버가 <c>gapDetected</c>로 알려 준다 — 주기를 줄일 근거다.
    /// </summary>
    public sealed class EventReportSender
    {
        private readonly IEventReportTransport _transport;
        private readonly Action<string> _warn;

        /// <summary>서버가 아는 마지막 seq. 다음 보고는 이 값 초과분만 담는다.</summary>
        public long Cursor { get; private set; }

        /// <summary>보내지 않고 건너뛴 횟수 (담을 것이 없었던 경우).</summary>
        public int SkippedCount { get; private set; }

        public EventReportSender(IEventReportTransport transport, long cursor = 0,
            Action<string> warn = null)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            Cursor = cursor;
            _warn = warn;
        }

        /// <summary>
        /// 커서 이후의 이벤트를 한 번 올린다. 담을 것이 없으면 보내지 않는다.
        /// 성공 시 <c>true</c>. 전송이 실패하면 커서를 그대로 두고 <c>false</c>.
        /// </summary>
        public async Task<bool> FlushAsync(WorldState world)
        {
            var report = SceneApplier.BuildReport(world, Cursor);
            if (report.Events.Count == 0 && report.Summary.Count == 0)
            {
                SkippedCount++;
                return true;
            }

            string response;
            try
            {
                response = await _transport.PostAsync(EventReportCodec.ToJson(report));
            }
            catch (Exception e)
            {
                // 커서를 전진시키지 않는다 — 다음 호출이 같은 구간을 다시 담는다.
                _warn?.Invoke($"event report post failed (cursor stays at {Cursor}): {e.Message}");
                return false;
            }

            var ack = EventReportCodec.ParseAck(response);
            if (!ack.Accepted)
            {
                _warn?.Invoke($"event report rejected (cursor stays at {Cursor})");
                return false;
            }
            if (ack.GapDetected)
            {
                // 서버는 메울 수 없다. 링버퍼가 한 바퀴 돌았거나 전송이 빠졌다는 뜻이다.
                _warn?.Invoke(
                    $"event report gap: server had {ack.StoredToSeq}, we sent from {report.FromSeq}");
            }

            Cursor = ack.StoredToSeq;
            return true;
        }
    }
}
