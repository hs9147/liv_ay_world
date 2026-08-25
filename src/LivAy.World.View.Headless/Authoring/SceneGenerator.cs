using System.Text.Json.Nodes;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.WorldModel;
using LivAy.World.View.Headless.Agent;

namespace LivAy.World.View.Headless.Authoring;

/// <summary>
/// 서사 의도 → 좌표. **저작 시점에 도는 도구이고 런타임에 없다.**
///
/// 런타임 생성이 없으면 "재생 때 다시 부르면 안 된다"를 지킬 일이 없다 — 부를 코드가
/// 애초에 없다. 산출물은 `ScenePayload` 파일이고, 그것을 사람이 검수한 뒤 자산으로 둔다.
///
/// <b>LLM 응답을 믿지 않는다.</b> 지역·범위·차단 셀을 세계에 대고 검증하고, 어긋나면
/// **거절한다 — 조용히 옮기지 않는다.** 저작 시점에는 사람이 보고 있으므로 보정으로
/// 덮으면 그 사람이 문제를 못 본다. 런타임 생성으로 옮겨갈 때 보정 규칙을 넣는다.
///
/// 채우는 것은 셋뿐이다: `regionId` · `cast[].spawn` · `cast[].templateId`.
/// `charLinks`·`stateDeltas`·`progress`·`flags`는 story_manager가 아는 값이므로
/// 여기서 지어내지 않는다 — 같은 사실의 두 번째 출처를 만들지 않는다.
/// </summary>
public static class SceneGenerator
{
    public sealed class CastIntent
    {
        public string CharacterId = "";
        public string TemplateId = "";
        /// <summary>빙의 — 이 인물은 숙주의 몸 안에 있다. **좌표를 갖지 않는다.**</summary>
        public string? HostCharacterId;
    }

    public sealed class SceneIntent
    {
        public string SceneId = "";
        /// <summary>배치를 정할 근거가 되는 서사 한 줄. LLM에 그대로 간다.</summary>
        public string Goal = "";
        public List<CastIntent> Cast = new();

        /// <summary>
        /// story_manager가 아는 값 — `charLinks`·`stateDeltas`·`progress`·`flags`·`exits`.
        /// **생성기는 이것을 만들지 않고 그대로 옮긴다.** 지어내면 감정·사건 단계의 두 번째
        /// 출처가 생기고, 둘이 갈렸을 때 어느 쪽이 맞는지 판단할 근거가 없다.
        /// </summary>
        public JsonObject? Story;
    }

    public sealed class GenerateResult
    {
        public bool Ok;
        public string? Error;
        public JsonObject? Payload;
    }

    /// <summary>
    /// story_manager가 소유하는 필드. 좌표 축이 만드는 셋(`sceneId`·`regionId`·`cast`)은
    /// 여기 없다 — 그것을 story 블록으로 덮어쓰려는 시도는 거절된다.
    /// </summary>
    private static readonly HashSet<string> StoryOwnedFields = new(StringComparer.Ordinal)
        { "charLinks", "stateDeltas", "progress", "flags", "exits" };

    public static GenerateResult Generate(WorldState world, SceneIntent intent, ILlmClient llm)
    {
        var response = llm.Complete(new LlmRequest
        {
            Module = "placer",
            Goal = intent.Goal,
            Context = BuildContext(world, intent),
        });
        if (response.Json == null)
            return Fail($"LLM 실패: {response.Error}");

        string regionId = (string?)response.Json["regionId"] ?? "";
        if (!world.Regions.TryGetValue(regionId, out var region))
            return Fail($"없는 지역: '{regionId}'");

        var placements = new Dictionary<string, GridPos>(StringComparer.Ordinal);
        foreach (var node in response.Json["placements"]?.AsArray() ?? new JsonArray())
        {
            var p = (JsonObject)node!;
            string characterId = (string?)p["characterId"] ?? "";
            var pos = new GridPos((int)p["x"]!, (int)p["y"]!);
            if (!region.InBounds(pos))
                return Fail($"{characterId}: {pos}는 {regionId} 범위 밖이다");
            if (region.IsBlocked(pos))
                return Fail($"{characterId}: {pos}는 차단된 칸이다");
            placements[characterId] = pos;
        }

        var cast = new JsonArray();
        foreach (var member in intent.Cast)
        {
            bool possessed = !string.IsNullOrEmpty(member.HostCharacterId);
            bool placed = placements.ContainsKey(member.CharacterId);

            // 빙의한 인격은 자기 몸이 없다 — 그 방에 있는 것은 숙주다 (계약: spawn과
            // hostCharacterId를 함께 쓰지 않는다). 좌표를 주면 몸 없는 인격이 칸을 차지한다.
            if (possessed && placed)
                return Fail($"{member.CharacterId}: 빙의한 인격에 좌표를 줬다 (숙주 {member.HostCharacterId})");
            // 몸이 있는데 좌표가 없으면 그 인물은 세계에 서지 못한다. 조용히 빠지는 대신
            // 거절한다 — 서사가 등장시킨 인물이 화면에 없는 것이 더 나쁜 실패다.
            if (!possessed && !placed)
                return Fail($"{member.CharacterId}: 좌표가 없다");

            var entry = new JsonObject
            {
                ["characterId"] = member.CharacterId,
                ["templateId"] = member.TemplateId,
            };
            if (possessed)
                entry["hostCharacterId"] = member.HostCharacterId;
            else
                entry["spawn"] = new JsonObject
                {
                    ["x"] = placements[member.CharacterId].X,
                    ["y"] = placements[member.CharacterId].Y,
                };
            cast.Add(entry);
        }

        var payload = new JsonObject
        {
            ["sceneId"] = intent.SceneId,
            ["regionId"] = regionId,
            ["cast"] = cast,
        };

        // story_manager 소유 필드는 **그대로 옮긴다.** 계약이 additionalProperties=false이므로
        // 모르는 키가 섞이면 파서 대조가 깨진다 — 알려진 것만 통과시키고 나머지는 거절한다.
        foreach (var kv in intent.Story ?? new JsonObject())
        {
            if (!StoryOwnedFields.Contains(kv.Key))
                return Fail($"story 블록에 알 수 없는 필드: '{kv.Key}'");
            payload[kv.Key] = kv.Value?.DeepClone();
        }

        return new GenerateResult { Ok = true, Payload = payload };
    }

    /// <summary>LLM이 배치를 정하려면 지도를 알아야 한다 — 크기와 차단 셀을 준다.</summary>
    private static JsonObject BuildContext(WorldState world, SceneIntent intent)
    {
        var regions = new JsonArray();
        foreach (var kv in world.Regions)
        {
            // 커널에 차단 셀 열거 API를 새로 내지 않는다 — 저작 시점 1회이고 격자는
            // 128×128이 상한이라 훑는 비용이 무의미하다.
            var blocked = new JsonArray();
            for (int y = 0; y < kv.Value.Height; y++)
                for (int x = 0; x < kv.Value.Width; x++)
                    if (kv.Value.IsBlocked(new GridPos(x, y)))
                        blocked.Add(new JsonObject { ["x"] = x, ["y"] = y });
            regions.Add(new JsonObject
            {
                ["regionId"] = kv.Key,
                ["description"] = kv.Value.Description,
                // 서술이 없으면 LLM은 id의 철자로 짐작할 수밖에 없다 — 튜토리얼이
                // 도는 것은 id가 우연히 영단어라서이고 그건 설계가 아니라 운이다.
                // backend는 장소를 자연어로 말하므로(current_site.region/place) 이쪽에도
                // 사람이 읽을 이름이 있어야 둘이 이어진다.
                ["width"] = kv.Value.Width,
                ["height"] = kv.Value.Height,
                ["blocked"] = blocked,
            });
        }

        var cast = new JsonArray();
        foreach (var m in intent.Cast)
            cast.Add(new JsonObject
            {
                ["characterId"] = m.CharacterId,
                ["possessed"] = !string.IsNullOrEmpty(m.HostCharacterId),
            });

        return new JsonObject { ["regions"] = regions, ["cast"] = cast };
    }

    private static GenerateResult Fail(string error) =>
        new GenerateResult { Ok = false, Error = error };
}
