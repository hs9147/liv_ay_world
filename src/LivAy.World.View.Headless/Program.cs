namespace LivAy.World.View.Headless;

/// <summary>livay-world-cli — Headless View (설계서 §9.3).</summary>
public static class Program
{
    public static int Main(string[] args)
    {
        try
        {
            return args.Length == 0 ? Usage() : args[0] switch
            {
                "verify-slice" => VerifySlice.Run(),
                "bench" => RunBench(args),
                "run" => RunWorld(args),
                "agent" => RunAgent(args),
                "parity" => RunParity(args),
                _ => Usage(),
            };
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"error: {e.Message}");
            return 2;
        }
    }

    private static int RunWorld(string[] args)
    {
        string? worldPath = null;
        int ticks = 100;
        for (int i = 1; i < args.Length - 1; i++)
        {
            if (args[i] == "--world") worldPath = args[i + 1];
            if (args[i] == "--ticks") ticks = int.Parse(args[i + 1]);
        }
        if (worldPath == null)
        {
            Console.Error.WriteLine("run: --world <spec.json> 필요");
            return 2;
        }

        var rt = WorldSpecLoader.Load(worldPath);
        rt.Simulator.RunTicks(ticks);
        Console.WriteLine($"world {rt.World.Meta.WorldId}: tick {rt.World.Tick}, " +
            $"entities {rt.World.Entities.AliveCount}, hash {rt.World.ComputeStateHash():x16}");
        return 0;
    }

    private static int RunAgent(string[] args)
    {
        string? world = null, task = null, llm = null, trace = null;
        string schemas = Path.Combine(FindRepoRoot(), "schemas");
        for (int i = 1; i < args.Length - 1; i++)
        {
            if (args[i] == "--world") world = args[i + 1];
            if (args[i] == "--task") task = args[i + 1];
            if (args[i] == "--mock-llm") llm = args[i + 1];
            if (args[i] == "--trace") trace = args[i + 1];
            if (args[i] == "--schemas") schemas = args[i + 1];
        }
        if (world == null || task == null || llm == null)
        {
            Console.Error.WriteLine("agent: --world, --task, --mock-llm 필요");
            return 2;
        }
        return Agent.AgentRunner.Run(world, task, llm, schemas, trace);
    }

    private static int RunBench(string[] args)
    {
        bool save = Array.IndexOf(args, "--save-baseline") >= 0;
        string path = Path.Combine(FindRepoRoot(), "bench/baseline.json");
        for (int i = 1; i < args.Length - 1; i++)
            if (args[i] == "--baseline") path = args[i + 1];
        return Bench.Run(save, path);
    }

    private static int RunParity(string[] args)
    {
        string file = Path.Combine(FindRepoRoot(),
            "tests/LivAy.World.Fixtures/parity/basic.parity.txt");
        string? expected = null;
        for (int i = 1; i < args.Length - 1; i++)
        {
            if (args[i] == "--file") file = args[i + 1];
            if (args[i] == "--expect") expected = args[i + 1];
        }

        var result = LivAy.World.Kernel.Parity.ParityScenario.Run(File.ReadAllText(file));
        Console.WriteLine(LivAy.World.Kernel.Parity.ParityScenario.Format(result));

        if (expected == null)
            return 0;

        string actual = result.FinalHash.ToString("x16");
        bool match = string.Equals(actual, expected.Trim(), StringComparison.OrdinalIgnoreCase);
        Console.WriteLine(match
            ? "parity: MATCH"
            : $"parity: MISMATCH (expected {expected.Trim()}, got {actual})");
        return match ? 0 : 1;
    }

    internal static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "schemas")))
            dir = dir.Parent;
        if (dir == null)
            throw new InvalidOperationException("repo root (schemas/) not found");
        return dir.FullName;
    }

    private static int Usage()
    {
        Console.WriteLine("livay-world-cli <command>");
        Console.WriteLine("  verify-slice                       수직 슬라이스 검증 (설계서 §14)");
        Console.WriteLine("  bench [--save-baseline] [--baseline <path>]");
        Console.WriteLine("                                     성능 게이트 + 회귀 판정 (§2)");
        Console.WriteLine("  run --world <spec.json> [--ticks N]  WorldSpec 실행");
        Console.WriteLine("  agent --world <spec.json> --task <task.json> --mock-llm <fixtures.json>");
        Console.WriteLine("        [--trace out.jsonl]          WorldTask 실행 (Phase 2 CI)");
        Console.WriteLine("  parity [--file <scenario.txt>] [--expect <hash>]");
        Console.WriteLine("                                     Headless↔Unity 결정론 대조");
        return 2;
    }
}
