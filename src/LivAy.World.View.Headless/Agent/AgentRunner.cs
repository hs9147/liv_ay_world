using System.Text.Json.Nodes;
using LivAy.World.Kernel.Transactions;
using LivAy.World.View.Headless.Mcp;

namespace LivAy.World.View.Headless.Agent;

/// <summary>CLI `agent` 명령 — WorldTask 1건을 Mock LLM으로 실행한다 (CI용, 설계서 §9.3).</summary>
public static class AgentRunner
{
    public static int Run(string worldSpecPath, string taskPath, string llmFixturePath,
        string schemasDir, string? tracePath)
    {
        var rt = WorldSpecLoader.Load(worldSpecPath);
        var host = new WorldHost(rt);
        var tools = new McpToolRegistry(host, schemasDir);
        var llm = MockLlmClient.FromFile(llmFixturePath);
        var errors = new ErrorPolicy(schemasDir);

        var task = WorldTask.FromJson((JsonObject)JsonNode.Parse(File.ReadAllBytes(taskPath))!);
        var agent = new WorldAgentService(host, tools, llm, errors);
        var (result, trace) = agent.Execute(task);

        Console.WriteLine(result.ToJson().ToJsonString());
        Console.WriteLine($"  tool calls: {trace.Count("tool.call")}, llm calls: {trace.Count("llm.call")}");
        Console.WriteLine($"  world: tick {host.Live.World.Tick}, " +
            $"entities {host.Live.World.Entities.AliveCount}, " +
            $"hash {host.Live.World.ComputeStateHash():x16}");

        if (tracePath != null)
        {
            File.WriteAllText(tracePath, trace.ToJsonLines());
            Console.WriteLine($"  trace → {tracePath}");
        }

        return result.Status == TaskState.Completed ? 0 : 1;
    }
}
