using LivAy.World.Kernel.Bootstrap;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.Rng;
using LivAy.World.Kernel.WorldModel;
using LivAy.World.View.Headless;

namespace LivAy.World.Kernel.Tests;

public static class Program
{
    private static readonly (string Name, Action Test)[] Tests =
    {
        ("Fx 산술·비교", FxArithmetic),
        ("Pcg32 결정론·스트림 분리", PcgDeterminism),
        ("EntityAllocator 재사용·세대", AllocatorReuse),
        ("ComponentStore 정렬 순회", StoreOrderedIteration),
        ("spawn 검증 오류 코드", SpawnValidation),
        ("이동 시뮬레이션 결정론", MovementDeterminism),
        ("StateHash 변경 민감도", HashSensitivity),
        ("Snapshot 왕복 Hash 일치", SnapshotRoundtrip),
        ("직렬화 CommandLog Replay Hash 일치", ReplayFromSerializedLog),
        ("스키마-코드 정합성 (D-08)", SchemaCodeConsistency),
    };

    public static int Main()
    {
        int failed = 0;
        foreach (var (name, test) in Tests)
        {
            try
            {
                test();
                Console.WriteLine($"  PASS  {name}");
            }
            catch (Exception e)
            {
                failed++;
                Console.WriteLine($"  FAIL  {name}");
                Console.WriteLine($"        {e.Message}");
            }
        }
        Console.WriteLine(failed == 0
            ? $"tests: {Tests.Length} passed"
            : $"tests: {failed}/{Tests.Length} FAILED");
        return failed == 0 ? 0 : 1;
    }

    // ── assertions ──

    private static void Eq<T>(T expected, T actual, string label)
    {
        if (!Equals(expected, actual))
            throw new Exception($"{label}: expected {expected}, got {actual}");
    }

    private static void True(bool condition, string label)
    {
        if (!condition) throw new Exception(label);
    }

    // ── tests ──

    private static void FxArithmetic()
    {
        Eq(3500L, (Fx.FromInt(2) + Fx.FromMilli(1500)).Raw, "add");
        Eq(3000L, (Fx.FromInt(2) * Fx.FromMilli(1500)).Raw, "mul");
        Eq(750L, (Fx.FromMilli(1500) / Fx.FromInt(2)).Raw, "div");
        True(Fx.FromInt(1) < Fx.FromMilli(1001), "compare");
        Eq(500L, Fx.FromMilli(-500).Abs().Raw, "abs");
    }

    private static void PcgDeterminism()
    {
        var a = Pcg32.Create(42, 1);
        var b = Pcg32.Create(42, 1);
        for (int i = 0; i < 100; i++)
            Eq(a.NextUInt(), b.NextUInt(), $"same seed step {i}");

        var reg1 = new RngRegistry(42);
        var reg2 = new RngRegistry(42);
        Eq(reg1.GetStream("sys.movement").NextUInt(),
           reg2.GetStream("sys.movement").NextUInt(), "same stream same value");
        True(reg1.GetStream("sys.a").NextUInt() != reg1.GetStream("sys.b").NextUInt()
            || reg1.GetStream("sys.a").NextUInt() != reg1.GetStream("sys.b").NextUInt(),
            "distinct streams diverge");

        var range = Pcg32.Create(7, 3);
        for (int i = 0; i < 1000; i++)
        {
            int v = range.NextRange(5, 15);
            True(v >= 5 && v < 15, $"range bounds: {v}");
        }
    }

    private static void AllocatorReuse()
    {
        var alloc = new EntityAllocator();
        var e0 = alloc.Create();
        var e1 = alloc.Create();
        Eq(0, e0.Index, "first index");
        Eq(1, e1.Index, "second index");

        alloc.Destroy(e0);
        True(!alloc.IsAlive(e0), "destroyed not alive");

        var e0b = alloc.Create();
        Eq(0, e0b.Index, "FIFO slot reuse");
        Eq(1, e0b.Generation, "generation bumped");
        True(!alloc.IsAlive(e0), "stale id stays dead");
        True(alloc.IsAlive(e0b), "new id alive");
    }

    private static void StoreOrderedIteration()
    {
        var stores = new ComponentStores();
        var store = stores.Register<Lifetime>();
        store.Set(new EntityId(5, 0), new Lifetime { RemainingTicks = 5 });
        store.Set(new EntityId(1, 0), new Lifetime { RemainingTicks = 1 });
        store.Set(new EntityId(3, 2), new Lifetime { RemainingTicks = 3 });

        var indices = store.Ordered().Select(kv => kv.Key.Index).ToArray();
        True(indices.SequenceEqual(new[] { 1, 3, 5 }), "ascending EntityId order");
    }

    private static void SpawnValidation()
    {
        var rt = VerifySlice.CreateSliceRuntime();
        var scope = new ExecScope(new ActorRef(ActorKind.Test, "t"), "trace-t");

        CommandResult Exec(string region, GridPos pos) => rt.Bus.Execute(new CommandEnvelope
        {
            CommandId = "x",
            Type = CoreCommands.SpawnEntity,
            Source = scope.Actor,
            Payload = new SpawnEntityPayload { RegionId = region, Pos = pos },
        }, scope);

        Eq(ErrorCodes.RegionNotFound, Exec("nowhere", new GridPos(1, 1)).ErrorCode, "region");
        Eq(ErrorCodes.OutOfBounds, Exec("main", new GridPos(99, 1)).ErrorCode, "bounds");
        Eq(ErrorCodes.TileBlocked, Exec("main", new GridPos(10, 8)).ErrorCode, "blocked");
        Eq(CommandStatus.Success, Exec("main", new GridPos(1, 1)).Status, "valid spawn");
        Eq(0, rt.Bus.ExecutedLog.Count(c => c.CommandId == "x" && c.Type == CoreCommands.SpawnEntity) - 1,
            "only success logged");
    }

    private static void MovementDeterminism()
    {
        ulong RunOnce()
        {
            var rt = VerifySlice.CreateSliceRuntime();
            var scope = new ExecScope(new ActorRef(ActorKind.Test, "t"), "trace-t");
            rt.Simulator.Submit(new CommandEnvelope
            {
                CommandId = "s",
                Type = CoreCommands.SpawnEntity,
                Source = scope.Actor,
                Payload = new SpawnEntityPayload
                {
                    RegionId = "main",
                    Pos = new GridPos(0, 0),
                    Components = { new Movement { MilliTilesPerTick = 700 } },
                },
            }, scope);
            rt.Simulator.RunTick();
            var entity = rt.Simulator.LastTickResults[0].CreatedEntities[0];
            rt.Simulator.Submit(new CommandEnvelope
            {
                CommandId = "m",
                Type = CoreCommands.MoveEntity,
                Source = scope.Actor,
                Payload = new MoveEntityPayload { Entity = entity, Target = new GridPos(12, 9) },
            }, scope);
            rt.Simulator.RunTicks(40);
            return rt.World.ComputeStateHash();
        }

        Eq(RunOnce(), RunOnce(), "same input same hash");
    }

    private static void HashSensitivity()
    {
        var rt = VerifySlice.CreateSliceRuntime();
        var scope = new ExecScope(new ActorRef(ActorKind.Test, "t"), "trace-t");
        var result = rt.Bus.Execute(new CommandEnvelope
        {
            CommandId = "s",
            Type = CoreCommands.SpawnEntity,
            Source = scope.Actor,
            Payload = new SpawnEntityPayload
            {
                RegionId = "main",
                Pos = new GridPos(1, 1),
                Components = { new Lifetime { RemainingTicks = 10 } },
            },
        }, scope);
        var entity = result.CreatedEntities[0];

        ulong before = rt.World.ComputeStateHash();
        rt.World.Components.Store<Lifetime>().Get(entity).RemainingTicks = 11;
        ulong after = rt.World.ComputeStateHash();
        True(before != after, "component change must change hash");
    }

    private static void SnapshotRoundtrip()
    {
        var codec = new JsonSnapshotCodec();
        var rt = VerifySlice.CreateSliceRuntime();
        var scope = new ExecScope(new ActorRef(ActorKind.Test, "t"), "trace-t");

        // 상태를 다양하게 채운다: entity + 전 Component 종류 + global + rng 소비
        rt.World.Rng.GetStream("test.stream").NextUInt();
        rt.Bus.Execute(new CommandEnvelope
        {
            CommandId = "g",
            Type = CoreCommands.SetGlobal,
            Source = scope.Actor,
            Payload = new SetGlobalPayload { Key = "story.flag.intro", Value = "true" },
        }, scope);
        rt.Bus.Execute(new CommandEnvelope
        {
            CommandId = "s",
            Type = CoreCommands.SpawnEntity,
            Source = scope.Actor,
            Payload = new SpawnEntityPayload
            {
                RegionId = "main",
                Pos = new GridPos(4, 4),
                Components =
                {
                    new SpatialTransform { Position = new FxVec2(Fx.FromInt(4), Fx.FromInt(4)) },
                    new VisualRef { AssetId = "npc.villager" },
                    new CollisionShape { Kind = CollisionKind.Circle, Width = Fx.FromMilli(800) },
                    new Movement { MilliTilesPerTick = 500, AccumMilli = 250 },
                    new Tags { Values = { "npc", "test" } },
                    new Lifetime { RemainingTicks = 99 },
                    new Ownership { OwnerType = "plugin", OwnerId = "story" },
                    new Domain.Components.Persistence { Save = true },
                },
            },
        }, scope);
        rt.Simulator.RunTicks(3);

        ulong live = rt.World.ComputeStateHash();
        var restored = codec.Decode(codec.Encode(rt.World));
        Eq(live, restored.ComputeStateHash(), "roundtrip hash");
        Eq(rt.World.Tick, restored.Tick, "tick restored");
        Eq(rt.World.Entities.AliveCount, restored.Entities.AliveCount, "entity count");
    }

    private static void ReplayFromSerializedLog()
    {
        // verify-slice 전체가 이 시나리오를 검증한다 — 여기서는 종료 코드로 재확인
        Eq(0, VerifySlice.Run(), "verify-slice exit code");
    }

    /// <summary>
    /// D-08: 스키마가 원본, 코드는 대조. 등록된 Component·Command·오류 코드가
    /// schemas/의 계약 파일과 일치하지 않으면 실패한다. (MCP Adapter 구현 시
    /// 이 검사는 기동 시 대조로 승격된다 — 설계서 §7.2.)
    /// </summary>
    private static void SchemaCodeConsistency()
    {
        string root = FindRepoRoot();
        string schemas = Path.Combine(root, "schemas");

        // 1. Component: 등록 스키마 이름 집합 == components/*.schema.json 파일 집합
        var world = KernelBootstrap.CreateCoreWorld(new WorldMeta { WorldId = "x", Seed = 0 });
        var registered = world.Components.Ordered().Select(s => s.SchemaName).ToHashSet();
        var files = Directory.GetFiles(Path.Combine(schemas, "components"), "*.schema.json")
            .Select(f => Path.GetFileName(f).Replace(".schema.json", "")).ToHashSet();
        True(registered.SetEquals(files),
            $"component schema mismatch — code: [{string.Join(",", registered.Except(files))}] " +
            $"files: [{string.Join(",", files.Except(registered))}]");

        // 2. Command: Core 4종의 payload 스키마 존재
        foreach (var type in new[] { CoreCommands.SpawnEntity, CoreCommands.MoveEntity,
                                     CoreCommands.DestroyEntity, CoreCommands.SetGlobal })
            True(File.Exists(Path.Combine(schemas, "commands", $"{type}.schema.json")),
                $"missing command schema: {type}");

        // 3. 오류 코드: ErrorCodes 상수 전부가 error-codes.json에 존재
        var codesJson = System.Text.Json.Nodes.JsonNode.Parse(
            File.ReadAllBytes(Path.Combine(schemas, "error-codes.json")))!;
        var declared = ((System.Text.Json.Nodes.JsonArray)codesJson["codes"]!)
            .Select(n => (string)n!["code"]!).ToHashSet();
        var constants = typeof(ErrorCodes).GetFields()
            .Where(f => f.IsLiteral)
            .Select(f => (string)f.GetRawConstantValue()!).ToHashSet();
        True(constants.IsSubsetOf(declared),
            $"undeclared error codes: [{string.Join(",", constants.Except(declared))}]");

        // 4. MCP Tool: 14개, 이름 일치 (기획서 §8.2)
        var expectedTools = new[]
        {
            "world.get_summary", "world.get_region", "entity.search", "entity.get",
            "spatial.find_path", "validation.get_last_report",
            "transaction.begin", "world.spawn", "world.update", "world.destroy",
            "simulation.run", "validation.run", "transaction.commit", "transaction.rollback",
        }.ToHashSet();
        var toolFiles = Directory.GetFiles(Path.Combine(schemas, "mcp-tools"), "*.json")
            .Select(f => Path.GetFileName(f).Replace(".json", "")).ToHashSet();
        True(expectedTools.SetEquals(toolFiles),
            $"tool contract mismatch — expected-only: [{string.Join(",", expectedTools.Except(toolFiles))}] " +
            $"file-only: [{string.Join(",", toolFiles.Except(expectedTools))}]");

        // 5. 전체 JSON 파싱 가능
        foreach (var f in Directory.GetFiles(schemas, "*.json", SearchOption.AllDirectories))
            True(System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllBytes(f)) != null, $"unparsable: {f}");
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "schemas")))
            dir = dir.Parent;
        True(dir != null, "repo root (schemas/) not found from test base directory");
        return dir!.FullName;
    }
}
