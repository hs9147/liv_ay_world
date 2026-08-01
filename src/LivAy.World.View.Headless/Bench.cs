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
    private const double BudgetHashMs = 10.0;     // K-8

    public static int Run()
    {
        bool pass = true;

        // ── K-1: Tick 시뮬레이션 (활성 1,000 entity, 512×512, 전원 이동) ──
        {
            var rt = CreateWorld(512, 512, entityCount: 1000, withTargets: true);
            rt.Simulator.RunTicks(10); // warmup
            double ms = MeasureMedian(5, () => rt.Simulator.RunTicks(100)) / 100.0;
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

            double beginMs = MeasureMedian(3, () =>
            {
                var begin = host.Begin();
                if (!begin.Ok) throw new InvalidOperationException($"begin failed: {begin.ErrorCode}");
                host.Rollback(begin.Tx!);
            });
            pass &= Report("K-3 tx.begin(10k)", beginMs, BudgetTxBeginMs);

            double commitMs = MeasureMedian(3, () =>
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

        // ── K-8: StateHash (10k entity) ──
        {
            var rt = CreateWorld(512, 512, entityCount: 10_000, withTargets: false);
            double ms = MeasureMedian(5, () => rt.World.ComputeStateHash());
            pass &= Report("K-8 stateHash(10k)", ms, BudgetHashMs);
        }

        Console.WriteLine(pass ? "bench: PASS" : "bench: FAIL (budget exceeded)");
        return pass ? 0 : 1;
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

    private static double MeasureMedian(int runs, Action action)
    {
        var samples = new List<double>(runs);
        for (int i = 0; i < runs; i++)
        {
            var sw = Stopwatch.StartNew();
            action();
            sw.Stop();
            samples.Add(sw.Elapsed.TotalMilliseconds);
        }
        samples.Sort();
        return samples[runs / 2];
    }

    private static bool Report(string name, double actualMs, double budgetMs)
    {
        bool ok = actualMs <= budgetMs;
        Console.WriteLine($"  {name,-24} {actualMs,8:F3} ms  (budget {budgetMs} ms)  {(ok ? "OK" : "OVER")}");
        return ok;
    }
}
