using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Bootstrap;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.Kernel.Parity
{
    /// <summary>
    /// Headless와 Unity가 동일 입력을 실행하기 위한 최소 시나리오 포맷 (성공 기준 1).
    ///
    /// JSON을 쓰지 않는 이유: Kernel은 외부 의존성 0이고(D-01) Unity에는
    /// System.Text.Json이 없다. 양쪽에 파서를 중복 구현하면 "같은 입력"이라는
    /// 전제 자체가 검증 대상이 되므로, 공백 구분 텍스트를 Kernel에서 한 번만 파싱한다.
    ///
    /// 문법 (한 줄에 하나, '#'은 주석):
    ///   world   &lt;worldId&gt; &lt;seed&gt;
    ///   region  &lt;regionId&gt; &lt;width&gt; &lt;height&gt;
    ///   block   &lt;x&gt; &lt;y&gt;
    ///   spawn   &lt;regionId&gt; &lt;x&gt; &lt;y&gt; [speed=N] [tags=a,b]
    ///   move    @&lt;spawnIndex&gt; &lt;x&gt; &lt;y&gt;
    ///   tick    &lt;count&gt;
    ///   checkpoint
    /// </summary>
    public static class ParityScenario
    {
        public sealed class Checkpoint
        {
            public int Index;
            public long Tick;
            public ulong Hash;
            public int AliveEntities;
        }

        public sealed class Result
        {
            public string WorldId = "";
            public List<Checkpoint> Checkpoints = new List<Checkpoint>();
            /// <summary>마지막 체크포인트 이후 상태까지 포함한 최종 해시.</summary>
            public ulong FinalHash;
            public long FinalTick;

            /// <summary>실행이 끝난 런타임 — Command Log 접근용 (save).</summary>
            public KernelRuntime? Runtime;

            /// <summary>
            /// 첫 Command 직전의 월드 사본. Replay 시작점이다 — 여기에 Command Log를
            /// 재생하면 FinalHash가 재현되어야 한다 (성공 기준 6).
            /// </summary>
            public WorldState? InitialWorld;
        }

        public static Result Run(string scenarioText)
        {
            KernelRuntime? runtime = null;
            var spawned = new List<EntityId>();
            var result = new Result();
            var scope = new ExecScope(new ActorRef(ActorKind.System, "parity"), "trace-parity");
            int lineNo = 0;

            foreach (var rawLine in scenarioText.Split('\n'))
            {
                lineNo++;
                string line = Strip(rawLine);
                if (line.Length == 0)
                    continue;

                var t = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                switch (t[0])
                {
                    case "world":
                        Require(runtime == null, lineNo, "world는 한 번만 선언한다");
                        Require(t.Length == 3, lineNo, "world <worldId> <seed>");
                        runtime = KernelBootstrap.Create(new WorldMeta
                        {
                            WorldId = t[1],
                            Seed = ulong.Parse(t[2]),
                        });
                        result.WorldId = t[1];
                        break;

                    case "region":
                    {
                        var rt = Ready(runtime, lineNo);
                        Require(t.Length == 4, lineNo, "region <regionId> <width> <height>");
                        rt.World.Regions.Add(t[1],
                            new Region(t[1], int.Parse(t[2]), int.Parse(t[3])));
                        break;
                    }

                    case "block":
                    {
                        var rt = Ready(runtime, lineNo);
                        Require(t.Length == 3, lineNo, "block <x> <y>");
                        Require(rt.World.Regions.Count > 0, lineNo, "block보다 region이 먼저 와야 한다");
                        LastRegion(rt).SetBlocked(new GridPos(int.Parse(t[1]), int.Parse(t[2])), true);
                        break;
                    }

                    case "spawn":
                    {
                        var rt = Ready(runtime, lineNo);
                        result.InitialWorld ??= rt.World.Clone();
                        Require(t.Length >= 4, lineNo, "spawn <regionId> <x> <y> [speed=N] [tags=a,b]");
                        var payload = new SpawnEntityPayload
                        {
                            RegionId = t[1],
                            Pos = new GridPos(int.Parse(t[2]), int.Parse(t[3])),
                        };
                        var movement = new Movement();
                        for (int i = 4; i < t.Length; i++)
                        {
                            if (t[i].StartsWith("speed=", StringComparison.Ordinal))
                                movement.MilliTilesPerTick = int.Parse(t[i].Substring(6));
                            else if (t[i].StartsWith("tags=", StringComparison.Ordinal))
                                payload.Components.Add(new Tags
                                {
                                    Values = new List<string>(t[i].Substring(5)
                                        .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)),
                                });
                            else
                                throw Error(lineNo, $"알 수 없는 spawn 옵션: {t[i]}");
                        }
                        payload.Components.Add(movement);

                        var spawn = Execute(rt, scope, CoreCommands.SpawnEntity, payload, lineNo);
                        spawned.Add(spawn.CreatedEntities[0]);
                        break;
                    }

                    case "move":
                    {
                        var rt = Ready(runtime, lineNo);
                        result.InitialWorld ??= rt.World.Clone();
                        Require(t.Length == 4, lineNo, "move @<spawnIndex> <x> <y>");
                        Require(t[1].Length > 1 && t[1][0] == '@', lineNo, "대상은 @인덱스 형식");
                        int index = int.Parse(t[1].Substring(1));
                        Require(index >= 0 && index < spawned.Count, lineNo, $"spawn @{index} 없음");
                        Execute(rt, scope, CoreCommands.MoveEntity, new MoveEntityPayload
                        {
                            Entity = spawned[index],
                            Target = new GridPos(int.Parse(t[2]), int.Parse(t[3])),
                        }, lineNo);
                        break;
                    }

                    case "tick":
                    {
                        var rt = Ready(runtime, lineNo);
                        Require(t.Length == 2, lineNo, "tick <count>");
                        rt.Simulator.RunTicks(int.Parse(t[1]));
                        break;
                    }

                    case "checkpoint":
                    {
                        var rt = Ready(runtime, lineNo);
                        result.Checkpoints.Add(new Checkpoint
                        {
                            Index = result.Checkpoints.Count,
                            Tick = rt.World.Tick,
                            Hash = rt.World.ComputeStateHash(),
                            AliveEntities = rt.World.Entities.AliveCount,
                        });
                        break;
                    }

                    default:
                        throw Error(lineNo, $"알 수 없는 지시어: {t[0]}");
                }
            }

            var final = Ready(runtime, lineNo);
            result.Runtime = final;
            result.InitialWorld ??= final.World.Clone();
            result.FinalHash = final.World.ComputeStateHash();
            result.FinalTick = final.World.Tick;
            return result;
        }

        /// <summary>사람이 읽고 비교하기 쉬운 한 줄 요약 (Headless·Unity 출력 공통).</summary>
        public static string Format(Result result)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("world=").Append(result.WorldId).Append('\n');
            foreach (var c in result.Checkpoints)
                sb.Append("  checkpoint ").Append(c.Index)
                  .Append(" tick=").Append(c.Tick)
                  .Append(" entities=").Append(c.AliveEntities)
                  .Append(" hash=").Append(c.Hash.ToString("x16")).Append('\n');
            sb.Append("  final      tick=").Append(result.FinalTick)
              .Append(" hash=").Append(result.FinalHash.ToString("x16"));
            return sb.ToString();
        }

        private static string Strip(string line)
        {
            int comment = line.IndexOf('#');
            if (comment >= 0)
                line = line.Substring(0, comment);
            return line.Trim();
        }

        private static KernelRuntime Ready(KernelRuntime? runtime, int lineNo)
        {
            if (runtime == null)
                throw Error(lineNo, "world 선언이 먼저 와야 한다");
            return runtime;
        }

        private static Region LastRegion(KernelRuntime runtime)
        {
            Region? last = null;
            foreach (var kv in runtime.World.Regions)
                last = kv.Value;
            return last!;
        }

        private static CommandResult Execute(KernelRuntime runtime, ExecScope scope,
            string type, object payload, int lineNo)
        {
            var result = runtime.Bus.Execute(new CommandEnvelope
            {
                CommandId = $"parity_{lineNo}",
                Type = type,
                Source = scope.Actor,
                Payload = payload,
            }, scope);
            if (result.Status != CommandStatus.Success)
                throw Error(lineNo, $"{type} 거절: {result.ErrorCode} — {result.Message}");
            return result;
        }

        private static void Require(bool condition, int lineNo, string message)
        {
            if (!condition)
                throw Error(lineNo, message);
        }

        private static Exception Error(int lineNo, string message) =>
            new FormatException($"parity 시나리오 {lineNo}행: {message}");
    }
}
