using System.Text.Json.Nodes;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Transactions;
using LivAy.World.View.Headless.Mcp;

namespace LivAy.World.View.Headless.Agent;

/// <summary>
/// 단일 World Agent Service (ADR-011). 내부는 모듈이되 별도 서비스가 아니다.
/// Interpreter/Planner/Evaluator만 LLM을 쓰고, Harness는 결정적 실행기다 (D-11).
/// </summary>
public sealed class WorldAgentService
{
    public const int MaxRetriesPerStep = 2;
    public const int MaxReplans = 2;

    private readonly WorldHost _host;
    private readonly McpToolRegistry _tools;
    private readonly ILlmClient _llm;
    private readonly ErrorPolicy _errors;

    public WorldAgentService(WorldHost host, McpToolRegistry tools, ILlmClient llm, ErrorPolicy errors)
    {
        _host = host;
        _tools = tools;
        _llm = llm;
        _errors = errors;
    }

    public (WorldTaskResult Result, TaskTrace Trace) Execute(WorldTask task)
    {
        var trace = new TaskTrace($"trace_{task.TaskId}");
        _tools.SetTraceId(trace.TraceId);

        var state = TaskState.Pending;
        var result = new WorldTaskResult { TaskId = task.TaskId };

        void Move(TaskState to, string reason)
        {
            trace.Transition(state, to, reason);
            state = to;
        }

        // ── Planning: Interpreter → Planner (LLM) ──
        Move(TaskState.Planning, "task accepted");

        var intentResult = _llm.Complete(new LlmRequest { Module = "interpreter", Goal = task.Goal });
        trace.LlmCall("interpreter", intentResult.TokensIn, intentResult.TokensOut, intentResult.Error);
        if (intentResult.Json == null)
            return Reject(result, trace, ref state, ErrorCodes.InvalidPlan,
                intentResult.Error ?? "interpreter failed");

        var (intent, intentError) = Intent.FromJson(intentResult.Json);
        if (intent == null)
            return Reject(result, trace, ref state, ErrorCodes.InvalidPlan, intentError!);

        var criteria = task.SuccessCriteria.Count > 0 ? task.SuccessCriteria : intent.SuccessCriteria;

        var plan = RequestPlan(task, trace, out var planError);
        if (plan == null)
            return Reject(result, trace, ref state, ErrorCodes.InvalidPlan, planError!);

        // ── Executing: Harness 루프 (LLM 없음) ──
        int replans = 0;
        while (true)
        {
            Move(TaskState.Executing, replans == 0 ? "plan ready" : $"replan #{replans}");

            _host.EnterEditMode();
            var begin = CallTool(trace, "transaction.begin", new JsonObject
            {
                ["worldId"] = task.WorldId,
            }, null);
            if (!begin.Ok)
                return Fail(result, trace, ref state, begin.ErrorCode!, "transaction.begin 실패");
            string txId = (string)begin.Result!["txId"]!;

            var (outcome, failureCode) = RunSteps(plan, task, trace, txId);

            if (outcome == StepOutcome.Failed)
            {
                CallTool(trace, "transaction.rollback", new JsonObject { ["txId"] = txId }, txId);
                return Fail(result, trace, ref state, failureCode!, "step 실행 실패");
            }

            if (outcome == StepOutcome.NeedsReplan)
            {
                CallTool(trace, "transaction.rollback", new JsonObject { ["txId"] = txId }, txId);
                if (++replans > MaxReplans)
                    return Fail(result, trace, ref state, failureCode!,
                        $"replan {MaxReplans}회 초과");
                Move(TaskState.Replanning, $"replannable error: {failureCode}");
                plan = RequestPlan(task, trace, out planError);
                if (plan == null)
                    return Reject(result, trace, ref state, ErrorCodes.InvalidPlan, planError!);
                continue;
            }

            // ── Validating: Simulation → Validation → Evaluator ──
            Move(TaskState.Validating, "steps completed");

            var sim = CallTool(trace, "simulation.run", new JsonObject
            {
                ["txId"] = txId,
                ["ticks"] = plan.SimTicks,
            }, txId);
            if (!sim.Ok)
            {
                CallTool(trace, "transaction.rollback", new JsonObject { ["txId"] = txId }, txId);
                return Fail(result, trace, ref state, sim.ErrorCode!, "simulation.run 실패");
            }

            var validation = CallTool(trace, "validation.run", new JsonObject
            {
                ["txId"] = txId,
            }, txId);
            if (!validation.Ok)
            {
                CallTool(trace, "transaction.rollback", new JsonObject { ["txId"] = txId }, txId);
                return Fail(result, trace, ref state, validation.ErrorCode!, "validation.run 실패");
            }

            bool validationPassed = (bool)validation.Result!["passed"]!;
            var unmet = validationPassed
                ? Evaluate(criteria, task, trace)
                : new List<string> { "validation.passed" };

            if (unmet.Count > 0)
            {
                CallTool(trace, "transaction.rollback", new JsonObject { ["txId"] = txId }, txId);
                Move(TaskState.RolledBack, "evaluation failed");
                result.Status = TaskState.RolledBack;
                result.ErrorCode = validationPassed ? "CRITERIA_UNMET" : ErrorCodes.ValidationFailed;
                result.Message = "성공 기준 미충족 — 변경 취소";
                result.UnmetCriteria = unmet;
                return (result, trace);
            }

            var commit = CallTool(trace, "transaction.commit", new JsonObject
            {
                ["txId"] = txId,
            }, txId);
            if (!commit.Ok || (string)commit.Result!["status"]! != "committed")
            {
                string code = commit.Ok
                    ? (string?)commit.Result!["errorCode"] ?? ErrorCodes.ValidationFailed
                    : commit.ErrorCode!;
                CallTool(trace, "transaction.rollback", new JsonObject { ["txId"] = txId }, txId);
                return Fail(result, trace, ref state, code, "commit 거절");
            }

            result.ChangeSetId = (string)commit.Result!["changeSetId"]!;
            result.SnapshotId = (string)commit.Result!["snapshotIdAfter"]!;
            trace.TxCommit(result.ChangeSetId, result.SnapshotId);
            _host.EnterPlayMode();

            Move(TaskState.Completed, "committed");
            result.Status = TaskState.Completed;
            return (result, trace);
        }
    }

    private enum StepOutcome { Ok, NeedsReplan, Failed }

    private (StepOutcome, string?) RunSteps(Plan plan, WorldTask task, TaskTrace trace, string txId)
    {
        int toolCalls = 0;
        foreach (var step in plan.Steps)
        {
            var args = (JsonObject)step.Args.DeepClone();
            // Harness가 경계를 소유한다: 쓰기 Tool엔 txId, 읽기 Tool엔 worldId 주입
            if (step.Tool.StartsWith("world.spawn", StringComparison.Ordinal)
                || step.Tool.StartsWith("world.update", StringComparison.Ordinal)
                || step.Tool.StartsWith("world.destroy", StringComparison.Ordinal))
                args["txId"] = txId;
            else
                args["worldId"] = task.WorldId;

            for (int attempt = 0; ; attempt++)
            {
                if (++toolCalls > task.Constraints.MaxToolCalls)
                    return (StepOutcome.Failed, ErrorCodes.BudgetExceeded);

                var call = CallTool(trace, step.Tool, args, txId);
                string? errorCode = call.Ok
                    ? (string?)call.Result!["errorCode"]     // Command 거절은 Ok=true + errorCode
                    : call.ErrorCode;

                if (errorCode == null)
                    break;

                if (_errors.IsRetryable(errorCode) && attempt < MaxRetriesPerStep)
                    continue;
                if (_errors.IsReplannable(errorCode))
                    return (StepOutcome.NeedsReplan, errorCode);
                return (StepOutcome.Failed, errorCode);
            }
        }
        return (StepOutcome.Ok, null);
    }

    /// <summary>
    /// 성공 기준 평가. MVP는 규칙 기반만 지원한다 — "entity_count >= N",
    /// "entity_exists_at region:x,y", "path_exists region:x1,y1:x2,y2".
    /// 자연어 기준은 Evaluator LLM으로 후속 확장 (설계서 §8.1).
    /// </summary>
    private List<string> Evaluate(List<string> criteria, WorldTask task, TaskTrace trace)
    {
        var unmet = new List<string>();
        foreach (var criterion in criteria)
        {
            var parts = criterion.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            bool met;
            switch (parts[0])
            {
                case "entity_count":
                {
                    var summary = CallTool(trace, "world.get_summary",
                        new JsonObject { ["worldId"] = task.WorldId }, null);
                    int count = (int)summary.Result!["entityCount"]!;
                    met = Compare(count, parts[1], int.Parse(parts[2]));
                    break;
                }
                case "entity_exists_at":
                {
                    var loc = parts[1].Split(':');
                    var xy = loc[1].Split(',');
                    var search = CallTool(trace, "entity.search", new JsonObject
                    {
                        ["worldId"] = task.WorldId,
                        ["filter"] = new JsonObject
                        {
                            ["regionId"] = loc[0],
                            ["near"] = new JsonObject
                            {
                                ["pos"] = new JsonObject
                                {
                                    ["x"] = int.Parse(xy[0]),
                                    ["y"] = int.Parse(xy[1]),
                                },
                                ["radius"] = 0,
                            },
                        },
                    }, null);
                    met = (int)search.Result!["total"]! > 0;
                    break;
                }
                case "path_exists":
                {
                    var loc = parts[1].Split(':');
                    var from = loc[1].Split(',');
                    var to = loc[2].Split(',');
                    var path = CallTool(trace, "spatial.find_path", new JsonObject
                    {
                        ["worldId"] = task.WorldId,
                        ["regionId"] = loc[0],
                        ["from"] = new JsonObject { ["x"] = int.Parse(from[0]), ["y"] = int.Parse(from[1]) },
                        ["to"] = new JsonObject { ["x"] = int.Parse(to[0]), ["y"] = int.Parse(to[1]) },
                    }, null);
                    met = (bool)path.Result!["found"]!;
                    break;
                }
                default:
                    // 해석 불가 기준은 미충족으로 보고한다 (조용한 통과 금지)
                    met = false;
                    break;
            }
            if (!met)
                unmet.Add(criterion);
        }
        return unmet;
    }

    private static bool Compare(int actual, string op, int expected) => op switch
    {
        ">=" => actual >= expected,
        "<=" => actual <= expected,
        "==" => actual == expected,
        ">" => actual > expected,
        "<" => actual < expected,
        _ => false,
    };

    private Plan? RequestPlan(WorldTask task, TaskTrace trace, out string? error)
    {
        var planResult = _llm.Complete(new LlmRequest { Module = "planner", Goal = task.Goal });
        trace.LlmCall("planner", planResult.TokensIn, planResult.TokensOut, planResult.Error);
        if (planResult.Json == null)
        {
            error = planResult.Error ?? "planner failed";
            return null;
        }
        var (plan, planError) = Plan.FromJson(planResult.Json);
        error = planError;
        return plan;
    }

    private ToolResult CallTool(TaskTrace trace, string name, JsonObject args, string? txId)
    {
        var result = _tools.CallTool(name, args);
        string? errorCode = result.Ok ? (string?)result.Result?["errorCode"] : result.ErrorCode;
        trace.ToolCall(name, errorCode == null ? "ok" : "error", errorCode, txId);
        return result;
    }

    private (WorldTaskResult, TaskTrace) Reject(WorldTaskResult result, TaskTrace trace,
        ref TaskState state, string code, string message)
    {
        trace.Transition(state, TaskState.Rejected, code);
        state = TaskState.Rejected;
        result.Status = TaskState.Rejected;
        result.ErrorCode = code;
        result.Message = message;
        return (result, trace);
    }

    private (WorldTaskResult, TaskTrace) Fail(WorldTaskResult result, TaskTrace trace,
        ref TaskState state, string code, string message)
    {
        trace.Transition(state, TaskState.Failed, code);
        state = TaskState.Failed;
        result.Status = TaskState.Failed;
        result.ErrorCode = code;
        result.Message = message;
        return (result, trace);
    }
}
