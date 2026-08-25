// Unity 컴파일은 nullable을 켜지 않는다. 이 파일은 테스트 프로젝트(nullable 켜짐)에도
// 링크되므로 실제 컴파일 조건을 명시해 경고 차이를 없앤다.
#nullable disable

using System.IO;
using LivAy.World.Kernel.Math;
using LivAy.World.Plugin.StoryAdapter;
using Newtonsoft.Json.Linq;

namespace LivAy.World.Shell.Unity2D
{
    /// <summary>
    /// 장면 JSON → <see cref="ScenePayload"/> (schemas/story-adapter/scene-payload.schema.json).
    ///
    /// <b>왜 View가 아니라 Shell인가.</b> 장면 적용은 월드로 들어가는 <b>입력</b>이고,
    /// View는 단방향 수신자다 (D-13). 그래서 별도 어셈블리에 둔다 — View는 Story를
    /// 알지 않는다.
    ///
    /// <b>왜 Plugin이 아니라 Shell인가.</b> StoryAdapter는 순수 변환 플러그인이고
    /// "ScenePayload 수신과 직렬화는 앱 셸이 담당한다"가 그 프로젝트의 명시된 경계다
    /// (D-10). 파싱 라이브러리 선택은 View·Shell별로 갈리므로(D-09) 플러그인에 넣으면
    /// 두 환경에 서로 다른 JSON 의존성을 강요하게 된다.
    ///
    /// <b>왜 Headless에는 짝이 없는가.</b> Headless는 Plugin을 컴파일 타임에 참조하지
    /// 않는다 (성공 기준 5) — 참조하면 "Kernel 재컴파일 없이 설치·제거"의 실증이 깨진다.
    /// 대조용 System.Text.Json 파서는 테스트 프로젝트에 있고, 두 파서가 같은 픽스처에서
    /// 같은 결과를 내는지 테스트가 고정한다.
    ///
    /// 검증은 <see cref="SceneApplier"/>가 한다 — 이 클래스는 순수 파서다.
    /// </summary>
    public static class ScenePayloadLoader
    {
        public static ScenePayload Load(string path) => Parse(File.ReadAllText(path));

        public static ScenePayload Parse(string json)
        {
            var root = JObject.Parse(json);
            var payload = new ScenePayload
            {
                SceneId = Str(root["sceneId"]),
                RegionId = Str(root["regionId"]),
            };

            // cast 배치보다 먼저 적용되는 항목이므로 순서를 계약대로 유지한다
            foreach (var n in Arr(root["charLinks"]))
                payload.CharLinks.Add((Str(n["tempCharacterId"]), Str(n["realCharacterId"])));

            foreach (var n in Arr(root["cast"]))
            {
                var cast = new SceneCast
                {
                    CharacterId = Str(n["characterId"]),
                    TemplateId = Str(n["templateId"]),
                    HostCharacterId = Str(n["hostCharacterId"]),
                };
                if (n["spawn"] is JObject spawn)
                {
                    cast.HasSpawn = true;
                    cast.Spawn = new GridPos((int)spawn["x"], (int)spawn["y"]);
                }
                payload.Cast.Add(cast);
            }

            foreach (var n in Arr(root["stateDeltas"]))
            {
                var delta = new SceneStateDelta { CharacterId = Str(n["characterId"]) };
                if (n["emotions"] is JObject emotions)
                {
                    delta.Joy = (int?)emotions["joy"];
                    delta.Anger = (int?)emotions["anger"];
                    delta.Sadness = (int?)emotions["sadness"];
                    delta.Pleasure = (int?)emotions["pleasure"];
                }
                if (n["relations"] is JObject relations)
                    foreach (var kv in relations)
                        delta.Relations[kv.Key] = new RelationDelta
                        {
                            Affection = (int?)kv.Value["affection"],
                            Hostility = (int?)kv.Value["hostility"],
                            Trust = (int?)kv.Value["trust"],
                            Fear = (int?)kv.Value["fear"],
                        };
                payload.StateDeltas.Add(delta);
            }

            foreach (var n in Arr(root["progress"]))
                payload.Progress.Add((Str(n["eventId"]), (int)n["value"]));
            foreach (var n in Arr(root["flags"]))
                payload.Flags.Add((Str(n["flagId"]), (bool)n["value"]));
            foreach (var n in Arr(root["exits"]))
                payload.Exits.Add((string)n);

            return payload;
        }

        /// <summary>없는 문자열은 DTO 기본값과 같은 빈 문자열로 — null을 흘리지 않는다.</summary>
        private static string Str(JToken token) => (string)token ?? "";

        private static JArray Arr(JToken token) => token as JArray ?? new JArray();
    }
}
