using System.Diagnostics;
using LivAy.World.Kernel.Bootstrap;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.View.Headless;

/// <summary>
/// 성능가이드라인 §2의 CI 게이트. 슬라이스 시점 게이트: K-1, K-2, K-8.
/// 벤치 입력은 시드 고정으로 완전 재현된다.
/// </summary>
public static class Bench
{
    private const double BudgetTickMs = 5.0;      // K-1
    private const double BudgetCommandMs = 1.0;   // K-2
    private const double BudgetTxBeginMs = 100.0; // K-3
    private const double BudgetTxCommitMs = 500.0;// K-4
    private const double BudgetPathMs = 16.0;     // K-5
    private const double BudgetFastSimMs = 3000.0;// K-6
    private const double BudgetSnapshotMs = 2000.0;// K-7
    private const double BudgetHashMs = 10.0;     // K-8
    private const double BudgetSpecLoadMs = 5000.0;// K-9
    private const double BudgetTickAllocBytes = 1024.0; // K-10 (0 목표, 1KB/tick 허용)

    /// <summary>회귀 판정 임계 (성능가이드라인 §2.2).</summary>
    private const double WarnRatio = 1.20;
    private const double FailRatio = 1.50;

    /// <summary>
    /// Unit은 회귀 판정 범위를 가른다 — 시간은 머신에 종속이지만 할당 바이트는
    /// 결정적이라 머신이 달라도 비교할 수 있다 (CompareBaseline 참고).
    /// </summary>
    private static readonly List<(string Id, double Value, double Budget, string Unit)> Results = new();

    public static int Run(bool saveBaseline = false, string? baselinePath = null)
    {
        bool pass = true;
        Results.Clear();

        // ── K-1: Tick 시뮬레이션 (활성 1,000 entity, 512×512, 전원 이동) ──
        {
            var rt = CreateWorld(512, 512, entityCount: 1000, withTargets: true);
            rt.Simulator.RunTicks(10); // warmup
            // 회차마다 전원에게 새 목표를 주어 "1,000 엔티티가 모두 이동 중"인 부하를 유지한다
            var retarget = rt.World.Rng.GetStream("bench.retarget");
            double ms = MeasureMin(7,
                action: () => rt.Simulator.RunTicks(100),
                setup: () =>
                {
                    foreach (var kv in rt.World.Components.Store<Movement>().Ordered())
                    {
                        kv.Value.HasTarget = true;
                        kv.Value.Target = new GridPos(retarget.NextRange(0, 512), retarget.NextRange(0, 512));
                    }
                }) / 100.0;
            pass &= Report("K-1 tick(1k entities)", ms, BudgetTickMs);
        }

        // ── K-2: Command 단건 실행 (검증 포함 spawn) ──
        {
            var rt = CreateWorld(512, 512, entityCount: 0, withTargets: false);
            var scope = new ExecScope(new ActorRef(ActorKind.Test, "bench"), "trace-bench");
            var rng = rt.World.Rng.GetStream("bench.spawn");
            const int n = 1000;
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < n; i++)
            {
                var result = rt.Bus.Execute(new CommandEnvelope
                {
                    CommandId = $"b{i}",
                    Type = CoreCommands.SpawnEntity,
                    Source = scope.Actor,
                    Payload = new SpawnEntityPayload
                    {
                        RegionId = "main",
                        Pos = new GridPos(rng.NextRange(0, 512), rng.NextRange(0, 512)),
                        Components = { new Movement() },
                    },
                }, scope);
                if (result.Status != CommandStatus.Success)
                    throw new InvalidOperationException($"bench spawn rejected: {result.ErrorCode}");
            }
            sw.Stop();
            pass &= Report("K-2 command(spawn)", sw.Elapsed.TotalMilliseconds / n, BudgetCommandMs);
        }

        // ── K-3/K-4: transaction.begin / commit (10k entity, ADR-016) ──
        {
            var rt = CreateWorld(512, 512, entityCount: 10_000, withTargets: false);
            var host = new LivAy.World.Kernel.Transactions.WorldHost(rt);
            host.EnterEditMode();
            var scope = new ExecScope(new ActorRef(ActorKind.AiAgent, "bench"), "trace-bench");

            double beginMs = MeasureMin(5, () =>
            {
                var begin = host.Begin();
                if (!begin.Ok) throw new InvalidOperationException($"begin failed: {begin.ErrorCode}");
                host.Rollback(begin.Tx!);
            });
            pass &= Report("K-3 tx.begin(10k)", beginMs, BudgetTxBeginMs);

            double commitMs = MeasureMin(5, () =>
            {
                var begin = host.Begin();
                begin.Tx!.Staging.Bus.Execute(new CommandEnvelope
                {
                    CommandId = "bc",
                    Type = CoreCommands.SpawnEntity,
                    Source = scope.Actor,
                    Payload = new SpawnEntityPayload
                    {
                        RegionId = "main",
                        Pos = new GridPos(0, 0),
                        Components = { new Movement() },
                    },
                }, scope);
                var commit = host.Commit(begin.Tx!);
                if (!commit.Committed) throw new InvalidOperationException($"commit failed: {commit.ErrorCode}");
            });
            pass &= Report("K-4 tx.commit(10k)", commitMs, BudgetTxCommitMs);
        }

        // ── K-5: A* 최악 케이스 (512×512 대각 관통, 지그재그 벽) ──
        {
            var rt = CreateWorld(512, 512, entityCount: 0, withTargets: false);
            var region = rt.World.Regions["main"];
            // 직선으로 못 가게 만든다 — 벽마다 한 칸씩 통로를 두어 경로는 존재하되
            // 탐색이 격자를 크게 훑도록 강제한다. 빈 격자는 A*의 최악이 아니다.
            for (int x = 16; x < 512; x += 32)
                for (int y = 0; y < 511; y++)
                    region.SetBlocked(new GridPos(x, y), true);

            var path = default(LivAy.World.Kernel.Spatial.PathResult);
            double ms = MeasureMin(5, () => path = LivAy.World.Kernel.Spatial.GridPathfinder
                .FindPath(region, new GridPos(0, 0), new GridPos(511, 511)));
            if (path == null || !path.Found)
                throw new InvalidOperationException(
                    $"bench K-5: 경로를 찾지 못했다 (budgetExhausted={path?.BudgetExhausted})");
            pass &= Report("K-5 a*(512x512 관통)", ms, BudgetPathMs);
        }

        // ── K-6: Fast Simulation 300 Tick (Agent 검증 루프, 1k entity 이동 중) ──
        {
            var rt = CreateWorld(512, 512, entityCount: 1000, withTargets: true);
            rt.Simulator.RunTicks(10); // warmup
            var retarget = rt.World.Rng.GetStream("bench.fastsim");
            double ms = MeasureMin(3,
                action: () => rt.Simulator.RunTicks(300),
                setup: () =>
                {
                    foreach (var kv in rt.World.Components.Store<Movement>().Ordered())
                    {
                        kv.Value.HasTarget = true;
                        kv.Value.Target = new GridPos(retarget.NextRange(0, 512), retarget.NextRange(0, 512));
                    }
                });
            pass &= Report("K-6 fastSim(300 tick)", ms, BudgetFastSimMs);
        }

        // ── K-7: Snapshot 저장 (10k entity, 인코딩 + gzip + 디스크 쓰기) ──
        {
            var rt = CreateWorld(512, 512, entityCount: 10_000, withTargets: false);
            string dir = Path.Combine(Path.GetTempPath(), "livay-bench-snap");
            Directory.CreateDirectory(Path.Combine(dir, "snapshots"));
            int seq = 0;
            double ms = MeasureMin(3, () =>
                Persistence.SaveStore.WriteSnapshot(dir, $"bench_{seq++}", rt.World));
            Directory.Delete(dir, recursive: true);
            pass &= Report("K-7 snapshot(10k)", ms, BudgetSnapshotMs);
        }

        // ── K-8: StateHash (10k entity) ──
        {
            var rt = CreateWorld(512, 512, entityCount: 10_000, withTargets: false);
            double ms = MeasureMin(7, () => rt.World.ComputeStateHash());
            pass &= Report("K-8 stateHash(10k)", ms, BudgetHashMs);
        }

        // ── K-9: WorldSpec 초기 로딩 (파싱 + 월드 조립, 10k entity) ──
        {
            string json = BuildLargeSpecJson(width: 512, height: 512, entityCount: 10_000);
            double ms = MeasureMin(3, () => WorldSpecLoader.Parse(json).Build());
            pass &= Report("K-9 specLoad(10k)", ms, BudgetSpecLoadMs);
        }

        // ── K-10: Tick 루프 내 힙 할당 (정상 상태) ──
        {
            var rt = CreateWorld(512, 512, entityCount: 1000, withTargets: true);
            rt.Simulator.RunTicks(20);  // 워밍업으로 1회성 할당(스토어 성장 등)을 배제한다
            const int ticks = 200;
            long before = GC.GetAllocatedBytesForCurrentThread();
            rt.Simulator.RunTicks(ticks);
            long after = GC.GetAllocatedBytesForCurrentThread();
            // 성능가이드라인 §1.1에서 K-10의 측정 수단은 "벤치마크 리포트"다 — 절대
            // 예산으로 빌드를 막지 않는다. 현재 설계로는 이벤트를 내보내는 만큼
            // 할당이 늘어 1KB/tick을 만족할 수 없다 (§8 참고). 회귀 판정은 적용된다:
            // 같은 머신에서 이 값이 뛰면 tick 경로에 새 할당이 들어온 것이다.
            ReportOnly("K-10 tickAlloc", (after - before) / (double)ticks,
                BudgetTickAllocBytes, unit: "B/tick");
        }

        if (!pass)
        {
            Console.WriteLine("bench: FAIL (budget exceeded)");
            return 1;
        }

        if (saveBaseline)
        {
            SaveBaseline(baselinePath!);
            Console.WriteLine($"bench: baseline 기록 → {baselinePath}");
            return 0;
        }

        pass = CompareBaseline(baselinePath!);
        Console.WriteLine(pass ? "bench: PASS" : "bench: FAIL (회귀)");
        return pass ? 0 : 1;
    }

    // ── baseline (성능가이드라인 §2.2) ──

    private static void SaveBaseline(string path)
    {
        var entries = new System.Text.Json.Nodes.JsonObject();
        foreach (var r in Results)
            entries[r.Id] = System.Math.Round(r.Value, 4);

        var doc = new System.Text.Json.Nodes.JsonObject
        {
            ["description"] = "성능 baseline. 회귀 판정 기준값 (성능가이드라인 §2.2). " +
                "갱신은 PR에서 사유와 함께 — 침묵 회귀 금지.",
            ["recordedOn"] = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"),
            ["machine"] = MachineId(),
            ["warnRatio"] = WarnRatio,
            ["failRatio"] = FailRatio,
            ["entries"] = entries,
        };

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, doc.ToJsonString(
            new System.Text.Json.JsonSerializerOptions { WriteIndented = true }) + "\n");
    }

    /// <summary>
    /// 측정 머신 식별자. baseline 회귀 판정은 <b>같은 머신에서만</b> 의미가 있으므로
    /// 기록·대조 양쪽이 같은 값을 써야 한다.
    ///
    /// 플랫폼+코어 수라는 거친 지문이다 — 플랫폼과 코어 수가 같은 다른 머신은 구별하지
    /// 못한다. 그래도 "모든 머신을 같다고 보는" 것보다는 정확하고, 실제로 갈리는 경우
    /// (10코어 Mac ↔ 4코어 컨테이너)를 잡는다.
    /// </summary>
    private static string MachineId() =>
        $"{Environment.OSVersion.Platform} / {Environment.ProcessorCount} cores";

    /// <summary>
    /// baseline이 없으면 검사를 건너뛴다(최초 실행). 있으면 +20% 경고 / +50% 실패.
    /// baseline보다 빨라진 것은 보고만 하고 통과시킨다.
    /// 측정 머신이 다르면 비교 자체가 무의미하므로 판정을 건너뛴다.
    /// </summary>
    private static bool CompareBaseline(string path)
    {
        if (!File.Exists(path))
        {
            Console.WriteLine($"  (baseline 없음 — 절대 예산만 검사. 기록: bench --save-baseline)");
            return true;
        }

        var doc = (System.Text.Json.Nodes.JsonObject)
            System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllBytes(path))!;
        var entries = (System.Text.Json.Nodes.JsonObject)doc["entries"]!;
        string recordedMachine = (string)doc["machine"]!;
        Console.WriteLine($"  baseline: {(string)doc["recordedOn"]!} / {recordedMachine}");

        // baseline에 없는 항목을 머신 일치 여부와 무관하게 먼저 알린다.
        // "어떤 항목이 baseline에 빠져 있는가"는 머신과 상관없는 정보이고,
        // 대개 벤치를 추가한 뒤 낡은 빌드로 --save-baseline을 돌렸다는 뜻이다.
        var missing = new List<string>();
        foreach (var r in Results)
            if (entries[r.Id] == null)
                missing.Add(r.Id);
        if (missing.Count > 0)
        {
            Console.WriteLine($"  (baseline에 없는 항목 {missing.Count}개: {string.Join(", ", missing)}" +
                " — 회귀 판정에서 제외된다)");
            Console.WriteLine("   벤치를 추가한 뒤라면 최신 빌드로 bench --save-baseline을 다시 돌린다.");
        }

        // 머신이 다르면 시간 지표는 하드웨어 차이를 재므로 건너뛴다. 그러나 할당
        // 바이트는 결정적이어서(Mac 330880 vs 컨테이너 330880.16, 비율 1.0000005)
        // 머신과 무관하게 비교할 수 있다 — 할당 회귀는 어디서 돌려도 잡는다.
        string machine = MachineId();
        bool sameMachine = recordedMachine == machine;
        if (!sameMachine)
        {
            Console.WriteLine($"  (측정 머신 불일치 — 시간 지표 회귀 판정 건너뜀. 현재: {machine})");
            Console.WriteLine($"   시간 baseline은 같은 머신에서만 의미가 있다. " +
                "이 머신에서 판정하려면 bench --save-baseline으로 따로 기록한다.");
            Console.WriteLine("   할당 지표(B/tick)는 결정적이므로 계속 대조한다.");
        }

        bool pass = true;
        foreach (var r in Results)
        {
            if (!sameMachine && r.Unit == "ms")
                continue;
            if (entries[r.Id] is not System.Text.Json.Nodes.JsonNode node)
            {
                Console.WriteLine($"  {r.Id,-24} baseline 없음 (신규 항목)");
                continue;
            }
            double baseValue = (double)node!;
            double ratio = baseValue > 0 ? r.Value / baseValue : 1.0;
            string verdict =
                ratio >= FailRatio ? "REGRESSION" :
                ratio >= WarnRatio ? "warn" :
                "ok";
            if (ratio >= FailRatio)
                pass = false;
            if (verdict != "ok")
                Console.WriteLine($"  {r.Id,-24} {r.Value,9:F3} {r.Unit} vs base {baseValue,9:F3} {r.Unit} " +
                    $"({(ratio - 1) * 100:+0.0;-0.0}%)  {verdict}");
        }
        return pass;
    }

    private static KernelRuntime CreateWorld(int width, int height, int entityCount, bool withTargets)
    {
        var rt = KernelBootstrap.Create(new WorldMeta { WorldId = "bench", Seed = 7 });
        rt.World.Regions.Add("main", new Region("main", width, height));
        var scope = new ExecScope(new ActorRef(ActorKind.Test, "bench"), "trace-bench");
        var rng = rt.World.Rng.GetStream("bench.setup");

        for (int i = 0; i < entityCount; i++)
        {
            var payload = new SpawnEntityPayload
            {
                RegionId = "main",
                Pos = new GridPos(rng.NextRange(0, width), rng.NextRange(0, height)),
                Components =
                {
                    new Movement { MilliTilesPerTick = 1000 },
                    new VisualRef { AssetId = "bench.dummy" },
                    new Tags { Values = { "bench" } },
                },
            };
            var result = rt.Bus.Execute(new CommandEnvelope
            {
                CommandId = $"s{i}",
                Type = CoreCommands.SpawnEntity,
                Source = scope.Actor,
                Payload = payload,
            }, scope);
            if (result.Status != CommandStatus.Success)
                throw new InvalidOperationException($"bench setup spawn rejected: {result.ErrorCode}");

            if (withTargets)
            {
                var entity = result.CreatedEntities[0];
                rt.Bus.Execute(new CommandEnvelope
                {
                    CommandId = $"m{i}",
                    Type = CoreCommands.MoveEntity,
                    Source = scope.Actor,
                    Payload = new MoveEntityPayload
                    {
                        Entity = entity,
                        Target = new GridPos(rng.NextRange(0, width), rng.NextRange(0, height)),
                    },
                }, scope);
            }
        }
        return rt;
    }

    /// <summary>
    /// N회 측정의 **최솟값**을 코드 비용의 추정치로 쓴다 (성능가이드라인 §2.2).
    ///
    /// 중앙값을 쓰면 공유 러너의 외부 부하가 그대로 섞여 같은 바이너리가
    /// 4ms~12ms로 흔들린다(실측). 외부 간섭은 실행 시간을 늘리기만 하고 줄이지
    /// 않으므로, 최솟값이 "이 코드가 이 머신에서 낼 수 있는 시간"의 안정적
    /// 하한이다. 진짜 성능 회귀는 하한도 함께 올리므로 검출력은 유지된다.
    /// </summary>
    /// <param name="setup">
    /// 각 회차 전에 동일한 부하를 복원한다(측정 대상 아님). 이게 없으면 반복 실행 중
    /// 작업이 소진되어(예: 엔티티가 목표에 도달해 이동이 멈춤) 최솟값이 "일 없는 회차"를
    /// 집어 측정이 무의미해진다 — 실제로 K-1이 0.78ms → 0.03ms로 왜곡됐다.
    /// </param>
    private static double MeasureMin(int runs, Action action, Action? setup = null)
    {
        double best = double.MaxValue;
        for (int i = 0; i < runs; i++)
        {
            setup?.Invoke();
            var sw = Stopwatch.StartNew();
            action();
            sw.Stop();
            double ms = sw.Elapsed.TotalMilliseconds;
            if (ms < best)
                best = ms;
        }
        return best;
    }

    /// <summary>게이트 없이 값만 보고한다. Results에는 넣으므로 회귀 판정은 적용된다.</summary>
    private static void ReportOnly(string name, double actual, double budget, string unit = "ms")
    {
        Results.Add((name.Split(' ')[0], actual, budget, unit));
        Console.WriteLine($"  {name,-24} {actual,9:F3} {unit}  " +
            $"(참고 예산 {budget} {unit})  리포트");
    }

    private static bool Report(string name, double actual, double budget, string unit = "ms")
    {
        bool ok = actual <= budget;
        Results.Add((name.Split(' ')[0], actual, budget, unit));   // "K-1 tick(...)" → "K-1"
        Console.WriteLine($"  {name,-24} {actual,9:F3} {unit}  (budget {budget} {unit})  {(ok ? "OK" : "OVER")}");
        return ok;
    }

    /// <summary>
    /// K-9용 대형 WorldSpec JSON. 실제 파일을 쓰지 않는 이유: 측정 대상은 파싱과
    /// 월드 조립이고, 수 MB 파일 읽기는 디스크 상태에 따라 흔들려 신호를 흐린다.
    /// 좌표는 시드 없이 격자로 배치해 회차 간 완전 재현된다.
    /// </summary>
    private static string BuildLargeSpecJson(int width, int height, int entityCount)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append("{\"worldId\":\"bench_spec\",\"seed\":7,\"regions\":[{\"id\":\"main\"")
          .Append(",\"width\":").Append(width).Append(",\"height\":").Append(height)
          .Append("}],\"entities\":[");
        for (int i = 0; i < entityCount; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append("{\"regionId\":\"main\",\"pos\":{\"x\":").Append(i % width)
              .Append(",\"y\":").Append(i / width).Append("},\"asset\":\"a")
              .Append(i % 32).Append("\",\"speed\":").Append(500 + (i % 5) * 100).Append('}');
        }
        return sb.Append("]}").ToString();
    }
}
