using System.Text.Json.Nodes;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.Services;
using LivAy.World.Kernel.Transactions;
using LivAy.World.Kernel.Validation;

namespace LivAy.World.View.Headless.Mcp;

public sealed class ToolResult
{
    public bool Ok;
    public string? ErrorCode;
    public string? Message;
    public JsonObject? Result;

    public static ToolResult Success(JsonObject result) => new() { Ok = true, Result = result };
    public static ToolResult Error(string code, string message) =>
        new() { Ok = false, ErrorCode = code, Message = message };
}

/// <summary>Tool 인자 오류 → INVALID_ARGS (Tool 계층에서 처리, 설계서 §7.2).</summary>
internal sealed class ToolArgException : Exception
{
    public ToolArgException(string message) : base(message) { }
}

/// <summary>
/// MCP Tool 14개의 인프로세스 레지스트리 (D-07). 각 handler는 Application Service로의
/// 얇은 위임이며 분기·규칙을 갖지 않는다. 기동 시 schemas/mcp-tools/와 대조 —
/// 불일치는 기동 실패 (D-08 승격: 테스트 검사 → 런타임 검사).
/// </summary>
public sealed class McpToolRegistry
{
    private readonly WorldHost _host;
    private readonly WorldQueryService _query;
    private readonly WorldCommandService _commands;
    private readonly SimulationService _simulation;
    private readonly ValidationFacade _validation;
    private readonly Dictionary<string, Func<JsonObject, ToolResult>> _handlers = new(StringComparer.Ordinal);
    private readonly Dictionary<string, JsonObject> _definitions = new(StringComparer.Ordinal);
    private string _traceId = "trace-mcp";

    public McpToolRegistry(WorldHost host, string schemasDir, string agentId = "world_agent")
    {
        _host = host;
        _query = new WorldQueryService(host);
        _commands = new WorldCommandService(host, agentId);
        _simulation = new SimulationService(host, _commands);
        _validation = new ValidationFacade(host, _commands);

        RegisterHandlers();
        VerifyAgainstSchemas(Path.Combine(schemasDir, "mcp-tools"));
    }

    public IReadOnlyCollection<string> ToolNames => _handlers.Keys;

    public JsonObject GetDefinition(string name) => _definitions[name];

    public void SetTraceId(string traceId) => _traceId = traceId;

    public ToolResult CallTool(string name, JsonObject args)
    {
        if (!_handlers.TryGetValue(name, out var handler))
            return ToolResult.Error(ErrorCodes.UnknownTool, $"unknown tool: {name}");
        try
        {
            return handler(args);
        }
        catch (ToolArgException e)
        {
            return ToolResult.Error(ErrorCodes.InvalidArgs, e.Message);
        }
    }

    // ── 기동 대조 (D-08) ──

    private void VerifyAgainstSchemas(string toolsDir)
    {
        if (!Directory.Exists(toolsDir))
            throw new InvalidOperationException($"mcp-tools 스키마 디렉토리 없음: {toolsDir}");

        var fileNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.GetFiles(toolsDir, "*.json"))
        {
            var def = (JsonObject)JsonNode.Parse(File.ReadAllBytes(file))!;
            string name = (string)def["name"]!;
            fileNames.Add(name);
            _definitions[name] = def;
        }

        var registered = new HashSet<string>(_handlers.Keys, StringComparer.Ordinal);
        if (!registered.SetEquals(fileNames))
            throw new InvalidOperationException(
                "Tool 계약 불일치 — 코드 전용: [" + string.Join(",", registered.Except(fileNames)) +
                "] 스키마 전용: [" + string.Join(",", fileNames.Except(registered)) + "]");
    }

    // ── Handlers ──

    private void RegisterHandlers()
    {
        // Query 6
        _handlers["world.get_summary"] = args =>
        {
            RequireWorld(args);
            var s = _query.GetSummary();
            return ToolResult.Success(new JsonObject
            {
                ["worldId"] = s.WorldId, ["tick"] = s.Tick, ["spatialMode"] = s.SpatialMode,
                ["regionCount"] = s.RegionCount, ["entityCount"] = s.EntityCount,
                ["warnings"] = new JsonArray(), ["stateHash"] = s.StateHash,
            });
        };

        _handlers["world.get_region"] = args =>
        {
            RequireWorld(args);
            var view = _query.GetRegion(Str(args, "regionId"));
            if (view == null)
                return ToolResult.Error(ErrorCodes.RegionNotFound, "region not found");
            return ToolResult.Success(new JsonObject
            {
                ["regionId"] = view.RegionId, ["width"] = view.Width, ["height"] = view.Height,
                ["entityCount"] = view.EntityCount, ["blockedCount"] = view.BlockedCount,
                ["spawnPoints"] = new JsonArray(),
            });
        };

        _handlers["entity.search"] = args =>
        {
            RequireWorld(args);
            var filter = new EntityFilter();
            if (args["filter"] is JsonObject f)
            {
                if (f["tags"] is JsonArray tags)
                    filter.Tags = tags.Select(t => (string)t!).ToList();
                if (f["regionId"] is JsonNode region)
                    filter.RegionId = (string)region!;
                if (f["hasComponent"] is JsonNode has)
                    filter.HasComponent = (string)has!;
                if (f["near"] is JsonObject near)
                {
                    filter.NearPos = Pos(near, "pos");
                    filter.NearRadius = Int(near, "radius");
                }
            }
            int offset = args["offset"] != null ? (int)args["offset"]! : 0;
            int limit = args["limit"] != null ? (int)args["limit"]! : 50;

            var result = _query.Search(filter, offset, limit);
            var entities = new JsonArray();
            foreach (var hit in result.Entities)
            {
                var tags = new JsonArray();
                foreach (var t in hit.Tags) tags.Add(t);
                entities.Add(new JsonObject
                {
                    ["id"] = hit.Id, ["region"] = hit.RegionId,
                    ["pos"] = PosJson(hit.Pos), ["tags"] = tags,
                });
            }
            return ToolResult.Success(new JsonObject
            {
                ["total"] = result.Total, ["entities"] = entities,
            });
        };

        _handlers["entity.get"] = args =>
        {
            RequireWorld(args);
            var view = _query.Get(Str(args, "entityId"));
            if (view == null)
                return ToolResult.Error(ErrorCodes.EntityNotFound, "entity not alive");
            var components = new JsonObject();
            foreach (var kv in view.Components)
                components[kv.Key] = ComponentJsonCodecs.Write(kv.Key, kv.Value);
            return ToolResult.Success(new JsonObject { ["id"] = view.Id, ["components"] = components });
        };

        _handlers["spatial.find_path"] = args =>
        {
            RequireWorld(args);
            var path = _query.FindPath(Str(args, "regionId"), Pos(args, "from"), Pos(args, "to"));
            var cells = new JsonArray();
            foreach (var p in path.Path) cells.Add(PosJson(p));
            return ToolResult.Success(new JsonObject
            {
                ["found"] = path.Found, ["path"] = cells, ["cost"] = path.Cost,
            });
        };

        _handlers["validation.get_last_report"] = args =>
        {
            RequireWorld(args);
            return ToolResult.Success(ReportJson(_query.GetLastValidationReport()));
        };

        // Command 8
        _handlers["transaction.begin"] = args =>
        {
            RequireWorld(args);
            var (ok, txId, errorCode) = _commands.BeginTransaction();
            if (!ok)
                return ToolResult.Error(errorCode!, "transaction.begin 거절");
            return ToolResult.Success(new JsonObject
            {
                ["txId"] = txId, ["snapshotIdBefore"] = _host.ActiveTx!.SnapshotIdBefore,
            });
        };

        _handlers["world.spawn"] = args =>
        {
            var components = new List<LivAy.World.Kernel.Ecs.IComponent>();
            if (args["components"] is JsonArray array)
            {
                foreach (var n in array)
                {
                    var entry = (JsonObject)n!;
                    string schema = Str(entry, "schema");
                    try
                    {
                        components.Add(ComponentJsonCodecs.Read(schema, (JsonObject)entry["d"]!));
                    }
                    catch (KeyNotFoundException)
                    {
                        throw new ToolArgException($"unknown component schema: {schema}");
                    }
                }
            }
            var result = _commands.Spawn(Str(args, "txId"), Str(args, "regionId"),
                Pos(args, "pos"), components, _traceId);
            return CommandResultJson(result);
        };

        _handlers["world.update"] = args =>
        {
            string txId = Str(args, "txId");
            if (!(args["op"] is JsonObject op))
                throw new ToolArgException("op required");
            var result = Str(op, "kind") switch
            {
                "move" => _commands.Move(txId, Str(op, "entityId"), Pos(op, "target"), _traceId),
                "set_component" => _commands.SetComponent(txId, Str(op, "entityId"),
                    ReadComponent(Str(op, "schema"), op), _traceId),
                "set_global" => _commands.SetGlobal(txId, Str(op, "key"), Str(op, "value"), _traceId),
                var kind => throw new ToolArgException($"unknown op kind: {kind}"),
            };
            return CommandResultJson(result);
        };

        _handlers["world.destroy"] = args =>
            CommandResultJson(_commands.Destroy(Str(args, "txId"), Str(args, "entityId"), _traceId));

        _handlers["simulation.run"] = args =>
        {
            var (report, errorCode) = _simulation.Run(Str(args, "txId"), Int(args, "ticks"));
            if (report == null)
                return ToolResult.Error(errorCode!, "simulation.run 거절");
            var summary = new JsonObject();
            foreach (var kv in report.EventSummary)
                summary[kv.Key] = kv.Value;
            return ToolResult.Success(new JsonObject
            {
                ["ticksRun"] = report.TicksRun, ["finalTick"] = report.FinalTick,
                ["stateHash"] = report.StateHash, ["eventSummary"] = summary,
            });
        };

        _handlers["validation.run"] = args =>
        {
            var (report, errorCode) = _validation.Run(Str(args, "txId"));
            return report == null
                ? ToolResult.Error(errorCode!, "validation.run 거절")
                : ToolResult.Success(ReportJson(report));
        };

        _handlers["transaction.commit"] = args =>
        {
            var commit = _commands.Commit(Str(args, "txId"));
            var json = new JsonObject
            {
                ["status"] = commit.Committed ? "committed" : "rejected",
            };
            if (commit.Committed)
            {
                json["changeSetId"] = commit.Changes!.ChangeSetId;
                json["snapshotIdAfter"] = commit.Changes.SnapshotIdAfter;
            }
            else
                json["errorCode"] = commit.ErrorCode;
            if (commit.Validation != null)
                json["validation"] = ReportJson(commit.Validation);
            return ToolResult.Success(json);
        };

        _handlers["transaction.rollback"] = args =>
            ToolResult.Success(new JsonObject
            {
                ["rolledBack"] = _commands.Rollback(Str(args, "txId")),
            });
    }

    // ── helpers ──

    private void RequireWorld(JsonObject args)
    {
        string worldId = Str(args, "worldId");
        string actual = (_host.ActiveTx?.Staging.World ?? _host.Live.World).Meta.WorldId;
        if (worldId != actual)
            throw new ToolArgException($"unknown world: {worldId}");
    }

    private static LivAy.World.Kernel.Ecs.IComponent ReadComponent(string schema, JsonObject op)
    {
        try
        {
            return ComponentJsonCodecs.Read(schema, (JsonObject)op["data"]!);
        }
        catch (KeyNotFoundException)
        {
            throw new ToolArgException($"unknown component schema: {schema}");
        }
    }

    private static ToolResult CommandResultJson(CommandResult result)
    {
        var json = new JsonObject
        {
            ["status"] = result.Status == CommandStatus.Success ? "success" : "rejected",
        };
        if (result.CreatedEntities.Count > 0)
        {
            var ids = new JsonArray();
            foreach (var id in result.CreatedEntities) ids.Add(id.ToString());
            json["entityIds"] = ids;
        }
        if (result.ErrorCode != null) json["errorCode"] = result.ErrorCode;
        if (result.Message != null) json["message"] = result.Message;
        return ToolResult.Success(json);
    }

    private static JsonObject ReportJson(ValidationReport report)
    {
        var issues = new JsonArray();
        foreach (var issue in report.Issues)
        {
            var target = new JsonObject();
            if (issue.Entity != null) target["entityId"] = issue.Entity.ToString();
            if (issue.RegionId != null) target["regionId"] = issue.RegionId;
            issues.Add(new JsonObject
            {
                ["validatorId"] = issue.ValidatorId,
                ["severity"] = issue.Severity switch
                {
                    IssueSeverity.Error => "error",
                    IssueSeverity.Warning => "warning",
                    _ => "info",
                },
                ["code"] = issue.Code,
                ["message"] = issue.Message,
                ["target"] = target,
            });
        }
        return new JsonObject { ["passed"] = report.Passed, ["issues"] = issues };
    }

    private static string Str(JsonObject args, string key) =>
        args[key] is JsonNode n ? (string)n! : throw new ToolArgException($"{key} required");

    private static int Int(JsonObject args, string key) =>
        args[key] is JsonNode n ? (int)n! : throw new ToolArgException($"{key} required");

    private static GridPos Pos(JsonObject args, string key) =>
        args[key] is JsonObject p
            ? new GridPos(Int(p, "x"), Int(p, "y"))
            : throw new ToolArgException($"{key} required");

    private static JsonObject PosJson(GridPos p) => new() { ["x"] = p.X, ["y"] = p.Y };
}
