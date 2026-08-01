using System.Text.Json.Nodes;

namespace LivAy.World.View.Headless.Agent;

/// <summary>
/// Task 단위 append-only 트레이스 (설계서 §8.5). TraceId가 Task→Tool→Command로
/// 전파되어 하나의 Trace로 연결된다 (성공 기준 9).
/// </summary>
public sealed class TaskTrace
{
    public string TraceId { get; }
    private readonly List<JsonObject> _entries = new();

    public TaskTrace(string traceId) { TraceId = traceId; }

    public IReadOnlyList<JsonObject> Entries => _entries;

    public void Transition(TaskState from, TaskState to, string reason) =>
        _entries.Add(new JsonObject
        {
            ["type"] = "task.transition",
            ["from"] = from.ToString(),
            ["to"] = to.ToString(),
            ["reason"] = reason,
        });

    public void LlmCall(string module, int tokensIn, int tokensOut, string? error) =>
        _entries.Add(new JsonObject
        {
            ["type"] = "llm.call",
            ["module"] = module,
            ["tokensIn"] = tokensIn,
            ["tokensOut"] = tokensOut,
            ["error"] = error,
        });

    public void ToolCall(string name, string status, string? errorCode, string? txId) =>
        _entries.Add(new JsonObject
        {
            ["type"] = "tool.call",
            ["name"] = name,
            ["status"] = status,
            ["errorCode"] = errorCode,
            ["txId"] = txId,
        });

    public void TxCommit(string changeSetId, string snapshotAfter) =>
        _entries.Add(new JsonObject
        {
            ["type"] = "tx.commit",
            ["changeSetId"] = changeSetId,
            ["snapshotAfter"] = snapshotAfter,
        });

    public string ToJsonLines()
    {
        var lines = new List<string>(_entries.Count);
        foreach (var e in _entries)
            lines.Add(e.ToJsonString());
        return string.Join("\n", lines);
    }

    public int Count(string type)
    {
        int n = 0;
        foreach (var e in _entries)
            if ((string)e["type"]! == type)
                n++;
        return n;
    }
}
