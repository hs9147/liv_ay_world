using System.Diagnostics;
using LivAy.World.Kernel.Bootstrap;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Events;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.Simulation;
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
    /// <summary>
    /// K-11~K-13은 "서버 최적화가 월드의 소멸을 주관한다"에 필요한 숫자다. 예산이 아니라
    /// <b>회귀 감시선</b>이다 — 실제 상한은 서버 사이징이 정해져야 나오고, 그때 예산으로
    /// 승격한다. 지금 필요한 것은 "월드 1개가 얼마나 드는가"와 "놓으면 회수되는가"다.
    /// </summary>
    private const double WatchWorldResidentBytes = 4 * 1024 * 1024; // K-11 (1k entity 월드)

    /// <summary>
    /// K-12 게이트. 관리 힙의 단편화·잔여는 몇 %씩 남으므로 빡빡하게 잡으면 오경보가
    /// 난다. 우리가 잡으려는 것은 "월드가 통째로 안 죽는" 경우이고 그것은 100%에
    /// 가깝게 나온다 — 그 사이를 가르는 느슨한 선이면 충분하다.
    /// </summary>
    private const double WatchDropRetainPct = 50.0;

    /// <summary>회귀 판정 임계 (성능가이드라인 §2.2).</summary>
    private const double WarnRatio = 1.20;
    private const double FailRatio = 1.50;

    /// <summary>
    /// 회귀 판정은 <b>같은 머신에서만</b> 한다. 할당 바이트도 예외가 아니다 —
    /// 플랫폼 간에 값이 갈린다 (성능가이드라인 §2.7, CompareBaseline 참고).
    /// </summary>
    private static readonly List<(string Id, double Value, double Budget, string Unit)> Results = new();

    public static int Run(bool saveBaseline = false, string? baselinePath = null,
        bool allocOnly = false)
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

        // ── K-10b: 할당 분해 (§2.7 진단 — 플랫폼 간 41배 원인 추적) ──
        // withTargets:false 월드 사용 — 이벤트 budget 초과를 피하면서
        // SortedDictionary 열거자 박싱(= 플랫폼 차이의 핵심 가설)만 격리한다.
        // 타깃이 없어도 Store<T>.Ordered()의 foreach는 동일하게 실행된다.
        {
            var rt0 = CreateWorld(512, 512, entityCount: 1000, withTargets: false);
            rt0.Simulator.RunTicks(20);
            const int ticks = 200;

            // 1) SimContext 생성만 — Tick 루프 오버헤드
            long b1 = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < ticks; i++) { _ = new SimContext(rt0.World, rt0.Events); }
            long a1 = GC.GetAllocatedBytesForCurrentThread();

            // 2) MovementSystem.Update (타깃 없음 → 이벤트 0, 열거자 박싱만)
            var ctx0 = new SimContext(rt0.World, rt0.Events);
            var movSys = new MovementSystem();
            long b2 = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < ticks; i++) movSys.Update(ctx0);
            long a2 = GC.GetAllocatedBytesForCurrentThread();

            // 3) LifetimeSystem.Update (Lifetime 컴포넌트 없음 → 이벤트 0, 열거자 박싱만)
            var lifeSys = new LifetimeSystem();
            long b3 = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < ticks; i++) lifeSys.Update(ctx0);
            long a3 = GC.GetAllocatedBytesForCurrentThread();

            Console.WriteLine("  K-10b 분해 (플랫폼 차이 진단, 타깃·수명 없음 — 이벤트 제외):");
            Console.WriteLine($"    SimContext 생성/tick:        {(a1 - b1) / (double)ticks,9:F2} B/tick");
            Console.WriteLine($"    MovementSystem(타깃無)/tick: {(a2 - b2) / (double)ticks,9:F2} B/tick");
            Console.WriteLine($"    LifetimeSystem(수명無)/tick: {(a3 - b3) / (double)ticks,9:F2} B/tick");
            Console.WriteLine($"    합계:                        {(a1 - b1 + a2 - b2 + a3 - b3) / (double)ticks,9:F2} B/tick");
        }

        // ── K-10c: 이벤트 발행 격리 (§2.7 진단 — 타깃 있는 경우의 추가 할당 원인) ──
        // MovementSystem만 있는 Simulator를 직접 구성해 ENTITY_MOVED 1000건/tick이
        // 일으키는 할당을 격리한다. ResetTickBudget이 RunTick() 안에서 호출되므로
        // 이벤트 budget 초과 없이 올바르게 측정된다.
        {
            var world = KernelBootstrap.CreateCoreWorld(new WorldMeta { WorldId = "k10c", Seed = 7 });
            world.Regions.Add("main", new Region("main", 512, 512));
            var events2 = new EventBus(world);
            var registry2 = new CommandRegistry();
            CoreCommands.Register(registry2);
            var bus2 = new CommandBus(registry2, world, events2, false);
            var rng2 = world.Rng.GetStream("k10c.setup");
            var posStore2 = world.Components.Store<GridPosition>();
            var movStore2 = world.Components.Store<Movement>();
            for (int i = 0; i < 1000; i++)
            {
                var id2 = world.Entities.Create();
                posStore2.Set(id2, new GridPosition
                {
                    RegionId = "main",
                    Value = new GridPos(rng2.NextRange(0, 512), rng2.NextRange(0, 512)),
                });
                movStore2.Set(id2, new Movement
                {
                    MilliTilesPerTick = 1000,
                    HasTarget = true,
                    Target = new GridPos(rng2.NextRange(0, 512), rng2.NextRange(0, 512)),
                });
            }
            var simMov = new Simulator(world, bus2, events2);
            simMov.AddSystem(new MovementSystem());
            simMov.RunTicks(20);   // 링버퍼 워밍업

            const int ticks2 = 200;
            long bMov = GC.GetAllocatedBytesForCurrentThread();
            simMov.RunTicks(ticks2);
            long aMov = GC.GetAllocatedBytesForCurrentThread();

            Console.WriteLine("  K-10c 이벤트 격리 (MovementSystem만, 타깃 있음):");
            Console.WriteLine($"    MovementSystem+이벤트/tick:  {(aMov - bMov) / (double)ticks2,9:F2} B/tick");
            Console.WriteLine($"    (K-10b MovementSystem만 248, 차이={((aMov - bMov) / (double)ticks2 - 248):F2} B = 이벤트 비용)");
        }

        // ── K-10d: TryGet 1000회 격리 (§2.7 — positions.TryGet vs Events.Emit 가설 분리) ──
        // 타깃 있음 + GridPosition 없음 → TryGet false → continue, 이벤트 발행 없음.
        // K-10b와 K-10c의 차이가 TryGet인지 Emit인지 확인한다.
        {
            var worldD = KernelBootstrap.CreateCoreWorld(new WorldMeta { WorldId = "k10d", Seed = 7 });
            worldD.Regions.Add("main", new Region("main", 512, 512));
            var eventsD = new EventBus(worldD);
            var registryD = new CommandRegistry();
            CoreCommands.Register(registryD);
            var busD = new CommandBus(registryD, worldD, eventsD, false);
            var rngD = worldD.Rng.GetStream("k10d.setup");
            var movStoreD = worldD.Components.Store<Movement>();
            // GridPosition 등록은 했지만 엔티티에 추가하지 않는다 → TryGet=false
            for (int i = 0; i < 1000; i++)
            {
                var idD = worldD.Entities.Create();
                movStoreD.Set(idD, new Movement
                {
                    MilliTilesPerTick = 1000,
                    HasTarget = true,
                    Target = new GridPos(rngD.NextRange(0, 512), rngD.NextRange(0, 512)),
                });
            }
            var simD = new Simulator(worldD, busD, eventsD);
            simD.AddSystem(new MovementSystem());
            simD.RunTicks(20);

            const int ticksD = 200;
            long bD = GC.GetAllocatedBytesForCurrentThread();
            simD.RunTicks(ticksD);
            long aD = GC.GetAllocatedBytesForCurrentThread();

            Console.WriteLine("  K-10d TryGet 격리 (타깃 있음, GridPosition 없음 → Emit 없음):");
            Console.WriteLine($"    Movement+TryGet×1000/tick:  {(aD - bD) / (double)ticksD,9:F2} B/tick");
            Console.WriteLine($"    (248 대비 증분={((aD - bD) / (double)ticksD - 248):F2} B = TryGet 비용)");
        }

        // ── K-11~K-13: 월드의 상주 비용과 소멸 (서버 최적화가 소멸을 주관한다) ──
        {
            const int worlds = 16;

            long baseline = Retained();
            var live = new List<KernelRuntime>(worlds);
            for (int i = 0; i < worlds; i++)
            {
                var rt = CreateWorld(128, 128, entityCount: 1000, withTargets: true);
                rt.Simulator.RunTicks(2);   // 지연 성장분(이벤트 링 등)을 실제 크기로 만든다
                live.Add(rt);
            }
            long resident = Retained();
            double perWorld = (resident - baseline) / (double)worlds;
            ReportOnly($"K-11 worldResident(1k×{worlds})", perWorld,
                WatchWorldResidentBytes, unit: "B/world");

            // 소멸 = 참조를 놓는 것. 실제로 회수되는가.
            live.Clear();
            long afterDrop = Retained();
            double retainPct = resident > baseline
                ? (afterDrop - baseline) * 100.0 / (resident - baseline)
                : 0.0;
            pass &= Report("K-12 dropRetain", System.Math.Max(0.0, retainPct),
                WatchDropRetainPct, unit: "%");
            // 부모를 소멸시켜도 자식이 살아 있으면 부모의 Command Log는 함께 남는다 —
            // 자식이 같은 CommandEnvelope 인스턴스를 승계하기 때문이다. 크기는 로그
            // 길이에 비례한다. 테스트가 그 공유를 사실로 고정한다 (GC 총량은 자식 자체의
            // 비용과 섞여 이 질문의 계측기가 못 된다).
        }

        if (!pass)
        {
            Console.WriteLine("bench: FAIL (budget exceeded)");
            return 1;
        }

        if (saveBaseline)
        {
            int written = SaveBaseline(baselinePath!, allocOnly);
            Console.WriteLine($"bench: baseline 기록 → {baselinePath} " +
                $"({MachineId()}, {written}개 항목{(allocOnly ? ", 할당 지표만" : "")})");
            return 0;
        }

        pass = CompareBaseline(baselinePath!);
        Console.WriteLine(pass ? "bench: PASS" : "bench: FAIL (회귀)");
        return pass ? 0 : 1;
    }

    // ── baseline (성능가이드라인 §2.2) ──

    /// <summary>
    /// 현재 머신의 블록만 쓰고 <b>다른 머신의 블록은 보존한다</b>. 기록한 항목 수를 돌려준다.
    ///
    /// <paramref name="allocOnly"/>는 <b>부하 편차가 큰 머신</b>(CI 컨테이너 등)을 위한 것이다.
    /// 시간 지표는 그런 머신에서 baseline으로 쓰면 상시 오경보가 나지만(K-1 ±40%), 할당
    /// 지표는 결정적이라 그대로 쓸 수 있다. 시간 항목을 아예 기록하지 않으면 대조 단계가
    /// "baseline 없음(신규 항목)"으로 조용히 건너뛴다 — 별도 분기가 필요 없다.
    /// </summary>
    private static int SaveBaseline(string path, bool allocOnly)
    {
        var doc = ReadBaselineDoc(path) ?? new System.Text.Json.Nodes.JsonObject();
        doc["description"] = "성능 baseline. 회귀 판정 기준값 (성능가이드라인 §2.2). " +
            "머신별 블록 — 판정은 같은 머신에서만 (§2.7). 갱신은 PR에서 사유와 함께.";
        doc["warnRatio"] = WarnRatio;
        doc["failRatio"] = FailRatio;

        if (doc["machines"] is not System.Text.Json.Nodes.JsonObject machines)
        {
            machines = new System.Text.Json.Nodes.JsonObject();
            doc["machines"] = machines;
        }

        var entries = new System.Text.Json.Nodes.JsonObject();
        foreach (var r in Results)
        {
            if (allocOnly && r.Unit == "ms")
                continue;
            entries[r.Id] = System.Math.Round(r.Value, 4);
        }

        machines[MachineId()] = new System.Text.Json.Nodes.JsonObject
        {
            ["recordedOn"] = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"),
            ["scope"] = allocOnly ? "alloc" : "full",
            ["entries"] = entries,
        };

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, doc.ToJsonString(
            new System.Text.Json.JsonSerializerOptions { WriteIndented = true }) + "\n");
        return entries.Count;
    }

    /// <summary>
    /// baseline 문서를 읽고, 구 형식(머신 1개: 최상단 <c>machine</c>+<c>entries</c>)이면
    /// 머신별 형식으로 옮긴다. 기록된 값을 잃지 않는 것이 목적이다.
    /// </summary>
    private static System.Text.Json.Nodes.JsonObject? ReadBaselineDoc(string path)
    {
        if (!File.Exists(path))
            return null;
        var doc = (System.Text.Json.Nodes.JsonObject)
            System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllBytes(path))!;

        if (doc["machines"] == null && doc["machine"] is System.Text.Json.Nodes.JsonNode legacy)
        {
            var moved = new System.Text.Json.Nodes.JsonObject
            {
                [(string)legacy!] = new System.Text.Json.Nodes.JsonObject
                {
                    ["recordedOn"] = doc["recordedOn"]?.DeepClone() ?? "",
                    ["scope"] = "full",
                    ["entries"] = doc["entries"]?.DeepClone()
                                  ?? new System.Text.Json.Nodes.JsonObject(),
                },
            };
            doc.Remove("machine");
            doc.Remove("recordedOn");
            doc.Remove("entries");
            doc["machines"] = moved;
        }
        return doc;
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
        var doc = ReadBaselineDoc(path);
        if (doc == null)
        {
            Console.WriteLine($"  (baseline 없음 — 절대 예산만 검사. 기록: bench --save-baseline)");
            return true;
        }

        string machine = MachineId();
        var machines = doc["machines"] as System.Text.Json.Nodes.JsonObject;
        if (machines?[machine] is not System.Text.Json.Nodes.JsonObject block)
        {
            // 다른 머신의 값으로 판정하지 않는다 — 시간은 하드웨어에 종속이고 할당도
            // 플랫폼 간에 갈린다 (§2.7: arm64 11,638 vs x64 280 B/tick). 잘못된 통과보다
            // 판정하지 않는 편이 낫다.
            var known = new List<string>();
            foreach (var kv in machines ?? new System.Text.Json.Nodes.JsonObject())
                known.Add(kv.Key);
            Console.WriteLine($"  (이 머신 baseline 없음 — 절대 예산만 검사. 현재: {machine})");
            Console.WriteLine($"   기록된 머신: {(known.Count > 0 ? string.Join(" · ", known) : "없음")}");
            Console.WriteLine($"   이 머신에서 판정하려면: bench --save-baseline" +
                " (부하 편차가 큰 머신이면 --alloc-only)");
            return true;
        }

        var entries = (System.Text.Json.Nodes.JsonObject)block["entries"]!;
        string scope = (string?)block["scope"] ?? "full";
        Console.WriteLine($"  baseline: {(string?)block["recordedOn"]} / {machine} / {scope}");

        // baseline에 없는 항목을 먼저 알린다. 벤치를 추가한 뒤 낡은 빌드로 기록했거나,
        // alloc 범위 기록이라 시간 항목이 애초에 없는 것이다 — 후자는 정상이다.
        var missing = new List<string>();
        foreach (var r in Results)
            if (entries[r.Id] == null && !(scope == "alloc" && r.Unit == "ms"))
                missing.Add(r.Id);
        if (missing.Count > 0)
        {
            Console.WriteLine($"  (baseline에 없는 항목 {missing.Count}개: {string.Join(", ", missing)}" +
                " — 회귀 판정에서 제외된다)");
            Console.WriteLine("   벤치를 추가한 뒤라면 최신 빌드로 bench --save-baseline을 다시 돌린다.");
        }

        bool pass = true;
        foreach (var r in Results)
        {
            if (entries[r.Id] is not System.Text.Json.Nodes.JsonNode node)
                continue;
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

    /// <summary>
    /// 벤치용 월드를 <b>Command를 거치지 않고</b> 직접 만든다 (WorldSpec 초기 Entity와
    /// 같은 방식). Command로 10,000개를 한 Tick에 spawn하면 Event 예산
    /// (<see cref="LivAy.World.Kernel.Events.EventBus.MaxEventsPerTick"/>)에 걸린다 —
    /// 대량 초기 적재는 사건의 연쇄가 아니라 초기 상태 구성이므로 Event를 내지 않는
    /// 편이 맞고, 그래야 측정하려는 비용(Clone·Commit·Hash)만 남는다.
    ///
    /// Command 실행 비용은 K-2가 따로 잰다.
    /// </summary>
    /// <summary>
    /// 완전 수집 후 상주 바이트. 관리 힙 측정이므로 절대값은 런타임·GC 모드에 종속이다 —
    /// 그래서 K-11~K-13은 머신 간 비교 대상이 아니다 (CompareBaseline 허용 목록).
    /// </summary>
    private static long Retained()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        return GC.GetTotalMemory(forceFullCollection: true);
    }

    private static KernelRuntime CreateWorld(int width, int height, int entityCount, bool withTargets)
    {
        var rt = KernelBootstrap.Create(new WorldMeta { WorldId = "bench", Seed = 7 });
        rt.World.Regions.Add("main", new Region("main", width, height));
        var rng = rt.World.Rng.GetStream("bench.setup");
        var positions = rt.World.Components.Store<GridPosition>();
        var movements = rt.World.Components.Store<Movement>();
        var visuals = rt.World.Components.Store<VisualRef>();
        var tags = rt.World.Components.Store<Tags>();

        for (int i = 0; i < entityCount; i++)
        {
            var id = rt.World.Entities.Create();
            positions.Set(id, new GridPosition
            {
                RegionId = "main",
                Value = new GridPos(rng.NextRange(0, width), rng.NextRange(0, height)),
            });
            var movement = new Movement { MilliTilesPerTick = 1000 };
            if (withTargets)
            {
                movement.HasTarget = true;
                movement.Target = new GridPos(rng.NextRange(0, width), rng.NextRange(0, height));
            }
            movements.Set(id, movement);
            visuals.Set(id, new VisualRef { AssetId = "bench.dummy" });
            tags.Set(id, new Tags { Values = { "bench" } });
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
