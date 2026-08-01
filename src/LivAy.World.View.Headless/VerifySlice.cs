using LivAy.World.Kernel.Bootstrap;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.View.Headless;

/// <summary>
/// 설계서 §14의 첫 수직 슬라이스 검증:
/// 월드 생성 → spawn/move Command → MovementSystem Tick → StateHash
/// → Snapshot 저장/복원 Hash 일치 → 직렬화된 CommandLog Replay Hash 일치.
/// </summary>
public static class VerifySlice
{
    public static int Run()
    {
        var codec = new JsonSnapshotCodec();
        var scope = new ExecScope(new ActorRef(ActorKind.Test, "slice"), "trace-slice");

        // 1. 월드 생성 (10,8에 벽)
        var rt = CreateSliceRuntime();

        // 2. Tick 1: spawn
        rt.Simulator.Submit(new CommandEnvelope
        {
            CommandId = "c1",
            Type = CoreCommands.SpawnEntity,
            Source = scope.Actor,
            Payload = new SpawnEntityPayload
            {
                RegionId = "main",
                Pos = new GridPos(2, 2),
                Components =
                {
                    new Movement { MilliTilesPerTick = 1000 },
                    new VisualRef { AssetId = "character.test" },
                },
            },
        }, scope);
        rt.Simulator.RunTick();

        var spawn = rt.Simulator.LastTickResults[0];
        Require(spawn.Status == CommandStatus.Success, $"spawn rejected: {spawn.ErrorCode}");
        var entity = spawn.CreatedEntities[0];

        // 3. Tick 2~5: (6,2)로 이동 — 1타일/Tick, Tick 2에 첫 스텝
        rt.Simulator.Submit(new CommandEnvelope
        {
            CommandId = "c2",
            Type = CoreCommands.MoveEntity,
            Source = scope.Actor,
            Payload = new MoveEntityPayload { Entity = entity, Target = new GridPos(6, 2) },
        }, scope);
        rt.Simulator.RunTicks(4);

        var pos = rt.World.Components.Store<GridPosition>().Get(entity).Value;
        Require(pos == new GridPos(6, 2), $"expected (6,2), got {pos}");
        Require(rt.World.Tick == 5, $"expected tick 5, got {rt.World.Tick}");

        ulong liveHash = rt.World.ComputeStateHash();

        // 4. Snapshot 왕복 → Hash 일치
        byte[] snapshot = codec.Encode(rt.World);
        var restored = codec.Decode(snapshot);
        ulong restoredHash = restored.ComputeStateHash();
        Require(liveHash == restoredHash,
            $"snapshot roundtrip hash mismatch: {liveHash:x16} != {restoredHash:x16}");

        // 5. 직렬화된 CommandLog Replay → Hash 일치
        byte[] logBytes = CommandLogCodec.Encode(rt.Bus.ExecutedLog);
        var replayLog = CommandLogCodec.Decode(logBytes);

        var replayRt = CreateSliceRuntime();
        long maxTick = rt.World.Tick;
        for (long t = 1; t <= maxTick; t++)
        {
            foreach (var cmd in replayLog.Where(c => c.Tick == t))
                replayRt.Simulator.Submit(cmd, scope);
            replayRt.Simulator.RunTick();
        }
        ulong replayHash = replayRt.World.ComputeStateHash();
        Require(liveHash == replayHash,
            $"replay hash mismatch: {liveHash:x16} != {replayHash:x16}");

        Console.WriteLine("verify-slice: PASS");
        Console.WriteLine($"  entity {entity} at {pos}, tick {rt.World.Tick}");
        Console.WriteLine($"  stateHash          {liveHash:x16}");
        Console.WriteLine($"  snapshot roundtrip {restoredHash:x16} (일치)");
        Console.WriteLine($"  command replay     {replayHash:x16} (일치)");
        Console.WriteLine($"  snapshot {snapshot.Length:N0} bytes, cmdlog {logBytes.Length:N0} bytes");
        return 0;
    }

    public static KernelRuntime CreateSliceRuntime()
    {
        var rt = KernelBootstrap.Create(new WorldMeta { WorldId = "slice", Seed = 42 });
        var region = new Region("main", 32, 32);
        region.SetBlocked(new GridPos(10, 8), true);
        rt.World.Regions.Add(region.RegionId, region);
        return rt;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException($"verify-slice FAIL: {message}");
    }
}
