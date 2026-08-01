using System.Text.Json.Nodes;

namespace LivAy.World.View.Headless.Agent;

public sealed class LlmRequest
{
    public string Module = "";          // "interpreter" | "planner" | "evaluator"
    public string Goal = "";
    public JsonObject Context = new();
}

public sealed class LlmResult
{
    public JsonObject? Json;
    public string? Error;
    public int TokensIn;
    public int TokensOut;
}

public interface ILlmClient
{
    LlmResult Complete(LlmRequest request);
}

/// <summary>
/// 픽스처 기반 결정적 LLM (설계서 §8.4의 MockLlmClient). CI에서 Harness 루프를
/// LLM 없이 검증한다. 실 구현(BackendProxyLlmClient)은 Phase 2 후반 backend 합의 후.
/// </summary>
public sealed class MockLlmClient : ILlmClient
{
    private readonly Dictionary<string, JsonObject> _fixtures;

    /// <summary>fixtures = "{module}:{goal}" → 응답 JSON.</summary>
    public MockLlmClient(Dictionary<string, JsonObject> fixtures)
    {
        _fixtures = fixtures;
    }

    public int CallCount { get; private set; }

    public LlmResult Complete(LlmRequest request)
    {
        CallCount++;
        string key = $"{request.Module}:{request.Goal}";
        if (!_fixtures.TryGetValue(key, out var response))
            return new LlmResult { Error = $"no fixture for {key}" };
        return new LlmResult { Json = (JsonObject)response.DeepClone(), TokensIn = 100, TokensOut = 50 };
    }

    public static MockLlmClient FromFile(string path)
    {
        var doc = (JsonObject)JsonNode.Parse(File.ReadAllBytes(path))!;
        var fixtures = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        foreach (var kv in doc)
            fixtures[kv.Key] = (JsonObject)kv.Value!;
        return new MockLlmClient(fixtures);
    }
}
