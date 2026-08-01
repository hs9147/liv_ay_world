using System.Text.Json.Nodes;

namespace LivAy.World.View.Headless.Agent;

/// <summary>schemas/agent/world-task.schema.json — Task 상태 (설계서 §8.2).</summary>
public enum TaskState
{
    Pending, Planning, Executing, Validating, Completed,
    Retrying, Replanning, RolledBack, Rejected, Failed, Cancelled,
}

public sealed class WorldTask
{
    public string TaskId = "";
    public string ActorKind = "user";
    public string ActorId = "";
    public string Goal = "";
    public string WorldId = "";
    public TaskConstraints Constraints = new();
    public List<string> SuccessCriteria = new();

    public static WorldTask FromJson(JsonObject json)
    {
        var task = new WorldTask
        {
            TaskId = (string)json["taskId"]!,
            Goal = (string)json["goal"]!,
            WorldId = (string)json["worldId"]!,
        };
        if (json["actor"] is JsonObject actor)
        {
            task.ActorKind = (string)actor["type"]!;
            task.ActorId = (string)actor["id"]!;
        }
        if (json["constraints"] is JsonObject c)
        {
            if (c["maxCommands"] is JsonNode n1) task.Constraints.MaxCommands = (int)n1!;
            if (c["maxEntities"] is JsonNode n2) task.Constraints.MaxEntities = (int)n2!;
            if (c["maxToolCalls"] is JsonNode n3) task.Constraints.MaxToolCalls = (int)n3!;
        }
        if (json["successCriteria"] is JsonArray criteria)
            foreach (var n in criteria)
                task.SuccessCriteria.Add((string)n!);
        return task;
    }
}

public sealed class TaskConstraints
{
    public int MaxCommands = 100;
    public int MaxEntities = 100;
    public int MaxToolCalls = 200;
}

public sealed class WorldTaskResult
{
    public string TaskId = "";
    public TaskState Status;
    public string? ChangeSetId;
    public string? SnapshotId;
    public string? ErrorCode;
    public string? Message;
    public List<string> UnmetCriteria = new();

    public JsonObject ToJson()
    {
        var json = new JsonObject
        {
            ["taskId"] = TaskId,
            ["status"] = Status.ToString().ToUpperInvariant(),
        };
        if (ChangeSetId != null) json["changeSetId"] = ChangeSetId;
        if (SnapshotId != null) json["snapshotId"] = SnapshotId;
        if (ErrorCode != null || Message != null)
        {
            json["failure"] = new JsonObject
            {
                ["errorCode"] = ErrorCode,
                ["message"] = Message,
            };
        }
        if (UnmetCriteria.Count > 0)
        {
            var arr = new JsonArray();
            foreach (var c in UnmetCriteria) arr.Add(c);
            json["unmetCriteria"] = arr;
        }
        return json;
    }
}

/// <summary>schemas/agent/plan.schema.json — Planner 출력이자 Harness 입력.</summary>
public sealed class Plan
{
    public List<PlanStep> Steps = new();
    public int SimTicks = 300;

    /// <summary>Plan 금지 Tool (스키마 enum과 동일): 트랜잭션 경계는 Harness가 소유한다 (D-11).</summary>
    public static readonly HashSet<string> HarnessOwnedTools = new(StringComparer.Ordinal)
    {
        "transaction.begin", "transaction.commit", "transaction.rollback",
        "simulation.run", "validation.run",
    };

    public static (Plan? Plan, string? Error) FromJson(JsonObject json)
    {
        if (json["steps"] is not JsonArray steps || steps.Count == 0)
            return (null, "steps must be a non-empty array");

        var plan = new Plan();
        if (json["simTicks"] is JsonNode ticks)
            plan.SimTicks = (int)ticks!;

        foreach (var n in steps)
        {
            if (n is not JsonObject step || step["tool"] is not JsonNode toolNode)
                return (null, "each step requires a tool");
            string tool = (string)toolNode!;
            if (HarnessOwnedTools.Contains(tool))
                return (null, $"Plan에 포함할 수 없는 Tool: {tool} (Harness가 자동 삽입)");
            plan.Steps.Add(new PlanStep
            {
                Tool = tool,
                Args = step["args"] as JsonObject ?? new JsonObject(),
            });
        }
        return (plan, null);
    }
}

public sealed class PlanStep
{
    public string Tool = "";
    public JsonObject Args = new();
}

/// <summary>schemas/agent/intent.schema.json — Interpreter 출력.</summary>
public sealed class Intent
{
    public string Goal = "";
    public string Operation = "modify_world";
    public string RiskLevel = "low";
    public List<string> SuccessCriteria = new();

    public static (Intent? Intent, string? Error) FromJson(JsonObject json)
    {
        if (json["goal"] is not JsonNode goal)
            return (null, "goal required");
        if (json["operation"] is not JsonNode op)
            return (null, "operation required");
        string operation = (string)op!;
        if (operation is not ("modify_world" or "query_world" or "validate_world"))
            return (null, $"unknown operation: {operation}");

        var intent = new Intent
        {
            Goal = (string)goal!,
            Operation = operation,
            RiskLevel = json["riskLevel"] is JsonNode r ? (string)r! : "low",
        };
        if (json["successCriteria"] is JsonArray criteria)
            foreach (var n in criteria)
                intent.SuccessCriteria.Add((string)n!);
        return (intent, null);
    }
}
