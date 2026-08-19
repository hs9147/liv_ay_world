using System.Text.Json.Nodes;

namespace LivAy.World.View.Headless.Authoring;

/// <summary>
/// 서사 의도 파일 → <see cref="SceneGenerator.SceneIntent"/>.
///
/// 의도는 **서사가 아는 것만** 담는다: 장면 이름, 배치 근거 한 줄, 등장인물과 그 인물이
/// 누구 몸에 있는지. 좌표는 여기 없다 — 그것을 만드는 것이 생성기의 일이다.
/// </summary>
public static class SceneIntentLoader
{
    public static SceneGenerator.SceneIntent Load(string path)
    {
        var root = (JsonObject)JsonNode.Parse(File.ReadAllBytes(path))!;
        var intent = new SceneGenerator.SceneIntent
        {
            SceneId = (string?)root["sceneId"] ?? "",
            Goal = (string?)root["goal"] ?? "",
            // story_manager가 준 값. 생성기는 옮기기만 한다.
            Story = root["story"]?.DeepClone()?.AsObject(),
        };
        foreach (var node in root["cast"]?.AsArray() ?? new JsonArray())
        {
            var c = (JsonObject)node!;
            intent.Cast.Add(new SceneGenerator.CastIntent
            {
                CharacterId = (string?)c["characterId"] ?? "",
                TemplateId = (string?)c["templateId"] ?? "",
                HostCharacterId = (string?)c["hostCharacterId"],
            });
        }
        return intent;
    }
}
