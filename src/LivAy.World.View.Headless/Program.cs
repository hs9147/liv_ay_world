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
                "generate-scene" => RunGenerateScene(args),
                "parity" => RunParity(args),
                "plugins" => ListPlugins(args),
                "save" => RunSave(args),
                "replay" => RunReplay(args),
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

    /// <summary>
    /// 서사 의도 → `ScenePayload` 파일. **저작 시점 도구다** — 런타임은 이 산출물을
    /// 읽기만 한다(`Shell/SceneSequence`). 그래서 재생 때 LLM을 다시 부를 일이 없다.
    ///
    /// 지금은 `--mock-llm`만 받는다. 실 LLM은 backend 프록시 경유로 확정돼 있고(D-5)
    /// 그 규약이 정해지면 같은 자리에 꽂는다 — 생성기는 `ILlmClient`만 안다.
    /// </summary>
    private static int RunGenerateScene(string[] args)
    {
        string? world = null, intent = null, llm = null, outPath = null;
        string? project = Environment.GetEnvironmentVariable("GOOGLE_CLOUD_PROJECT");
        string location = "us-central1", model = "gemini-2.5-flash";
        for (int i = 1; i < args.Length - 1; i++)
        {
            if (args[i] == "--world") world = args[i + 1];
            if (args[i] == "--intent") intent = args[i + 1];
            if (args[i] == "--mock-llm") llm = args[i + 1];
            if (args[i] == "--out") outPath = args[i + 1];
            if (args[i] == "--project") project = args[i + 1];
            if (args[i] == "--location") location = args[i + 1];
            if (args[i] == "--model") model = args[i + 1];
        }
        if (world == null || intent == null || (llm == null && project == null))
        {
            Console.Error.WriteLine(
                "generate-scene: --world, --intent 필요. LLM은 --mock-llm 또는 " +
                "--project(=Vertex AI, ADC 인증) 중 하나");
            return 2;
        }

        var runtime = WorldSpecLoader.Load(world);
        var sceneIntent = Authoring.SceneIntentLoader.Load(intent);

        // Mock을 주면 Mock이 이긴다 — CI는 망을 타지 않는다.
        using var vertex = llm == null
            ? new Agent.VertexLlmClient(project!, location, model)
            : null;
        Agent.ILlmClient client = llm != null
            ? Agent.MockLlmClient.FromFile(llm)
            : vertex!;
        if (llm == null)
            Console.Error.WriteLine($"vertex: {project}/{location}/{model} (ADC)");

        var result = Authoring.SceneGenerator.Generate(runtime.World, sceneIntent, client);

        if (!result.Ok)
        {
            // 저작 시점이므로 보정하지 않고 사람에게 돌려준다 — 조용히 옮기면
            // 보고 있는 사람이 문제를 못 본다.
            Console.Error.WriteLine($"generate-scene 거절: {result.Error}");
            return 1;
        }

        string json = result.Payload!.ToJsonString(
            new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
        if (outPath == null)
        {
            Console.WriteLine(json);
        }
        else
        {
            File.WriteAllText(outPath, json + "\n");
            Console.WriteLine($"생성 완료: {outPath}");
        }
        return 0;
    }

    /// <summary>시나리오를 실행해 Snapshot·CommandLog·해시를 디스크에 저장한다 (설계서 §6.2).</summary>
    private static int RunSave(string[] args)
    {
        string scenario = Path.Combine(FindRepoRoot(),
            "tests/LivAy.World.Fixtures/parity/basic.parity.txt");
        string outDir = Path.Combine(FindRepoRoot(), "artifacts/save");
        for (int i = 1; i < args.Length - 1; i++)
        {
            if (args[i] == "--scenario") scenario = args[i + 1];
            if (args[i] == "--out") outDir = args[i + 1];
        }

        var result = LivAy.World.Kernel.Parity.ParityScenario.Run(File.ReadAllText(scenario));
        var hashes = new List<(long, ulong)>();
        foreach (var c in result.Checkpoints)
            hashes.Add((c.Tick, c.Hash));

        Persistence.SaveStore.Write(outDir, result.InitialWorld!,
            result.Runtime!.Bus.ExecutedLog, hashes);

        Console.WriteLine($"saved → {outDir}");
        Console.WriteLine($"  initial tick {result.InitialWorld!.Tick} " +
            $"hash {result.InitialWorld.ComputeStateHash():x16}");
        Console.WriteLine($"  commands {result.Runtime.Bus.ExecutedLog.Count}, " +
            $"checkpoints {hashes.Count}, final tick {result.FinalTick}");
        return 0;
    }

    /// <summary>저장된 Snapshot + CommandLog를 재생해 해시를 대조한다 (성공 기준 6).</summary>
    private static int RunReplay(string[] args)
    {
        string dir = Path.Combine(FindRepoRoot(), "artifacts/save");
        for (int i = 1; i < args.Length - 1; i++)
            if (args[i] == "--dir") dir = args[i + 1];

        var report = Persistence.SaveStore.Replay(dir);
        Console.WriteLine($"replay {dir}");
        Console.WriteLine($"  initial hash {report.InitialHash:x16}");
        Console.WriteLine($"  ticks {report.TicksReplayed}, commands {report.CommandsReplayed}, " +
            $"checkpoints {report.CheckpointsCompared}");

        if (report.Match)
        {
            Console.WriteLine("replay: MATCH");
            return 0;
        }

        Console.WriteLine($"replay: DIVERGED at tick {report.DivergedAtTick}");
        Console.WriteLine($"  expected {report.ExpectedHash:x16}, got {report.ActualHash:x16}");
        Console.WriteLine("  발산 구간 Command:");
        foreach (var cmd in report.SuspectCommands)
            Console.WriteLine($"    {cmd}");
        return 1;
    }

    /// <summary>plugins/ 폴더에서 발견·로드해 등록 결과를 보고한다 (성공 기준 5).</summary>
    private static int ListPlugins(string[] args)
    {
        string dir = Path.Combine(FindRepoRoot(), "artifacts/plugins");
        for (int i = 1; i < args.Length - 1; i++)
            if (args[i] == "--dir") dir = args[i + 1];

        var plugins = Plugins.PluginLoader.DiscoverFromDirectory(dir);
        Console.WriteLine($"plugin dir: {dir}");
        if (plugins.Count == 0)
        {
            Console.WriteLine("  (없음 — ./build-plugins.sh 로 빌드하세요)");
            return 0;
        }

        var rt = LivAy.World.Kernel.Bootstrap.KernelBootstrap.Create(
            new LivAy.World.Kernel.WorldModel.WorldMeta { WorldId = "plugin_probe", Seed = 1 });
        rt.LoadPlugins(plugins.ToArray());

        foreach (var m in rt.Plugins.Loaded)
        {
            Console.WriteLine($"  {m.Id,-16} v{m.Version}  modes={string.Join(",", m.SupportedSpatialModes)}" +
                $"  perms={m.Permissions.Count}");
            // Plugin이 선언한 Command가 실제로 Registry에 등록됐는지 확인.
            // Headless는 Plugin을 컴파일 타임에 참조하지 않으므로 타입명이 아닌 문자열로 조회한다.
            string probe = $"{m.Id}.interact";
            if (rt.Registry.Resolve(probe) != null)
                Console.WriteLine($"    command 등록 확인: {probe}");
        }
        return 0;
    }

    private static int RunBench(string[] args)
    {
        bool save = Array.IndexOf(args, "--save-baseline") >= 0;
        // 부하 편차가 큰 머신(CI 컨테이너)은 할당 지표만 기록한다 — 성능가이드라인 §2.7
        bool allocOnly = Array.IndexOf(args, "--alloc-only") >= 0;
        string path = Path.Combine(FindRepoRoot(), "bench/baseline.json");
        for (int i = 1; i < args.Length - 1; i++)
            if (args[i] == "--baseline") path = args[i + 1];
        return Bench.Run(save, path, allocOnly);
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
        Console.WriteLine("  bench [--save-baseline [--alloc-only]] [--baseline <path>]");
        Console.WriteLine("                                     성능 게이트 + 회귀 판정 (§2)");
        Console.WriteLine("  run --world <spec.json> [--ticks N]  WorldSpec 실행");
        Console.WriteLine("  agent --world <spec.json> --task <task.json> --mock-llm <fixtures.json>");
        Console.WriteLine("        [--trace out.jsonl]          WorldTask 실행 (Phase 2 CI)");
        Console.WriteLine("  generate-scene --world <spec.json> --intent <intent.json>");
        Console.WriteLine("        (--mock-llm <fixtures.json> | --project <gcp> [--location] [--model])");
        Console.WriteLine("        [--out <scene.json>]        --project는 Vertex AI (ADC 인증)");
        Console.WriteLine("                                     서사 의도 → ScenePayload (저작 시점)");
        Console.WriteLine("  save [--scenario <f>] [--out <dir>]   Snapshot·CommandLog·해시 저장");
        Console.WriteLine("  replay [--dir <dir>]                 재생 대조 (발산 Tick 보고)");
        Console.WriteLine("  plugins [--dir <dir>]                Plugin 발견·로드");
        Console.WriteLine("  parity [--file <scenario.txt>] [--expect <hash>]");
        Console.WriteLine("                                     Headless↔Unity 결정론 대조");
        return 2;
    }
}
