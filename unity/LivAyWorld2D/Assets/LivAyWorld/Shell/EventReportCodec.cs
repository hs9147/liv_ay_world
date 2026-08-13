// Unity 컴파일은 nullable을 켜지 않는다. 이 파일은 테스트 프로젝트(nullable 켜짐)에도
// 링크되므로 실제 컴파일 조건을 명시해 경고 차이를 없앤다.
#nullable disable

using LivAy.World.Plugin.StoryAdapter;
using Newtonsoft.Json.Linq;

namespace LivAy.World.Shell.Unity2D
{
    /// <summary>
    /// <see cref="SceneApplier.EventReport"/> → 전송 JSON
    /// (schemas/story-adapter/event-report.schema.json).
    ///
    /// 직렬화가 앱 셸에 있는 이유는 <see cref="ScenePayloadLoader"/>와 같다 — Plugin은
    /// 순수 변환이고 JSON 의존성을 갖지 않는다 (D-09/D-10).
    /// </summary>
    public static class EventReportCodec
    {
        public static string ToJson(SceneApplier.EventReport report)
        {
            var events = new JArray();
            foreach (var e in report.Events)
            {
                var item = new JObject
                {
                    ["seq"] = e.Seq,
                    ["tick"] = e.Tick,
                    ["type"] = e.Type,
                };
                // 스키마가 null을 허용하지만 없는 값은 아예 넣지 않는다 — 없음과
                // "null이라고 보냄"을 구별할 이유가 없고 페이로드가 작아진다.
                if (e.Entity != null)
                    item["entity"] = e.Entity;
                if (e.X.HasValue)
                    item["x"] = e.X.Value;
                if (e.Y.HasValue)
                    item["y"] = e.Y.Value;
                if (e.Data != null && e.Data.Count > 0)
                {
                    var data = new JObject();
                    foreach (var kv in e.Data)
                        data[kv.Key] = kv.Value;
                    item["data"] = data;
                }
                events.Add(item);
            }

            var summary = new JObject();
            foreach (var kv in report.Summary)
                summary[kv.Key] = kv.Value;

            return new JObject
            {
                ["worldId"] = report.WorldId,
                ["fromSeq"] = report.FromSeq,
                ["toSeq"] = report.ToSeq,
                ["events"] = events,
                ["summary"] = summary,
            }.ToString(Newtonsoft.Json.Formatting.None);
        }

        /// <summary>
        /// world-api 응답 파싱. `storedToSeq`가 **서버의 커서**이며 클라이언트는 그것을
        /// 따른다 — 중복·지연 전송에서도 양쪽이 같은 값으로 수렴한다.
        /// </summary>
        public static EventReportAck ParseAck(string json)
        {
            var root = JObject.Parse(json);
            return new EventReportAck
            {
                Accepted = (bool?)root["accepted"] ?? false,
                StoredToSeq = (long?)root["storedToSeq"] ?? 0,
                GapDetected = (bool?)root["gapDetected"] ?? false,
                Duplicate = (bool?)root["duplicate"] ?? false,
            };
        }
    }

    public sealed class EventReportAck
    {
        public bool Accepted;
        public long StoredToSeq;
        /// <summary>서버 커서보다 앞서 시작한 보고 — 그 사이 구간이 유실됐다.</summary>
        public bool GapDetected;
        public bool Duplicate;
    }
}
