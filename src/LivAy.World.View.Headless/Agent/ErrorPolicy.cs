using System.Text.Json.Nodes;

namespace LivAy.World.View.Headless.Agent;

/// <summary>
/// schemas/error-codes.json의 retryable/replannable을 Harness의 기계적 분기로 사용한다
/// (설계서 §8.3). 코드가 자체 판단하지 않는다 — 스키마가 원본 (D-08).
/// </summary>
public sealed class ErrorPolicy
{
    private readonly Dictionary<string, (bool Retryable, bool Replannable)> _policy =
        new(StringComparer.Ordinal);

    public ErrorPolicy(string schemasDir)
    {
        string path = Path.Combine(schemasDir, "error-codes.json");
        var doc = (JsonObject)JsonNode.Parse(File.ReadAllBytes(path))!;
        foreach (var n in (JsonArray)doc["codes"]!)
        {
            var c = (JsonObject)n!;
            _policy[(string)c["code"]!] = ((bool)c["retryable"]!, (bool)c["replannable"]!);
        }
    }

    public bool IsRetryable(string errorCode) =>
        _policy.TryGetValue(errorCode, out var p) && p.Retryable;

    public bool IsReplannable(string errorCode) =>
        _policy.TryGetValue(errorCode, out var p) && p.Replannable;

    /// <summary>미선언 코드는 알 수 없는 실패로 간주해 즉시 중단한다.</summary>
    public bool IsKnown(string errorCode) => _policy.ContainsKey(errorCode);
}
