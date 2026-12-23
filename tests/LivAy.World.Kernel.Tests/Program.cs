using LivAy.World.Kernel.Bootstrap;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.Rng;
using LivAy.World.Kernel.WorldModel;
using LivAy.World.View.Headless;

namespace LivAy.World.Kernel.Tests;

public static partial class Program
{
    private static readonly (string Name, Action Test)[] Tests =
    {
        ("개체 Agent: 자율 통행·거절·독립 목표", EntityAgentsVillage),
        ("마을: 전체 연결·장애물 우회·사용자 이동 재생", TownNavigation),
        ("주민: Liv-Ay 속성·관계·독립 일과·보존·공개 범위", TownPopulationProfiles),
        ("실측 단위: 미터·초 속도·경로·중간 저장", MetricMotionTiming),
        ("상호작용: 거리·주체·소요 시간·효과·거래 보존", VillageInteractionRules),
        ("상호작용: 재고 경합·제어 변경·재생", VillageInteractionReplay),
        ("개체 Agent: 기존 개체 자동 등록·퇴장·등록 재생", EntityAgentsRegistration),
        ("개체 Agent: 주체·몸체·Core 쓰기·제어권 게이트", EntityAgentsPermissions),
        ("개체 Agent: 멱등·세대·epoch·응답 만료", EntityAgentsLifetime),
        ("개체 Agent: 정책 실패 격리·관측 범위·스케줄 예산", EntityAgentsIsolation),
        ("개체 Agent: 수신함 한도·예약 경합·지연 배송", EntityAgentsMessages),
        ("개체 Agent: Snapshot·지속 실행·디스크 재생", EntityAgentsPersistence),
        ("개체 Agent: 공개 스키마·portable 필드 계약", EntityAgentsSchemas),
        ("개체 3D: 논리 문 상태 투영·만료·권위 상태 불변", EntityModelVisualProjection),
        ("명령 로그: Pre/Post 혼합 재생·구버전 호환", EntityAgentsPhasedReplay),
        ("이벤트: payload 완료 관측·링버퍼 초과 전달", EntityAgentsEventObservation),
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
        ("TX: Edit 모드·중첩·플레이어 게이트", TxModeGates),
        ("TX: Agent 쓰기 Staging 강제 (D-06)", TxAgentWriteGate),
        ("TX: Commit — 교체·ChangeSet·이력 승계", TxCommit),
        ("TX: Rollback — Live 무변경", TxRollback),
        ("TX: Validation 실패 시 Commit 거절", TxCommitValidationGate),
        ("Query: 검색 필터·Staging 조회", QueryServiceSearch),
        ("Query: A* 경로 — 벽 우회·결정론", PathfinderAroundWall),
        ("MCP: 기동 대조·Tool 왕복 (D-07/D-08)", McpToolRoundtrip),
        ("Agent: 성공 경로 — Plan→Commit·Trace", AgentHappyPath),
        ("Agent: replannable 오류 → Replan", AgentReplan),
        ("Agent: 성공 기준 미충족 → Rollback", AgentCriteriaRollback),
        ("Agent: Plan 스키마 위반 → Rejected", AgentInvalidPlan),
        ("View: 단방향 푸시 — 로드·Tick·ChangeSet·모드", ViewContractPush),
        ("Parity: 시나리오 재현성·오류 검출", ParityScenarioStability),
        ("WorldSpec: 구성 결정론·오류 검출", WorldSpecBuildDeterminism),
        ("WorldSpec: Headless↔Unity 파서 일치", WorldSpecParserParity),
        ("Lifetime: 만료 제거·순서·결정론", LifetimeExpiry),
        ("Event: 링버퍼 재사용·순서·잔존 payload 없음", EventLogRecycling),
        ("Event: REGION_ENTERED/EXITED 전이 발행", RegionTransitionEvents),
        ("Plugin: 설치 — Component·System·Command·Validator", PluginInstall),
        ("Plugin: Manifest 검증 — 차원·권한·네임스페이스", PluginManifestGates),
        ("Plugin: Transaction 승격 후에도 유지", PluginSurvivesCommit),
        ("Plugin: plugin.json ↔ 코드 Manifest 일치 (D-08)", PluginManifestMatchesJson),
        ("Save: Command Log 불변성 — 사후 변형 차단", CommandLogImmutability),
        ("Save: 디스크 왕복 Replay 일치", SaveReplayRoundtrip),
        ("Save: 변조 감지 — 첫 발산 Tick 보고", SaveReplayTamperDetection),
        ("Validator: Navigation — 고립 구역·도달 불가 엔티티", NavigationValidatorChecks),
        ("Validator: scope 선택·Commit 게이트 비차단", ValidationScopes),
        ("Story: 장면 적용 — cast 배치·재배치·상태·플래그", StorySceneApply),
        ("Story: 검증 — 미등장 캐릭터·범위 밖 값·차단 셀", StoryValidation),
        ("Story: Event 필터 분류", StoryEventFilter),
        ("Story: backend 보고 — 통과 열거·요약 집계·이어받기 커서", StoryEventReport),
        ("Shell: 보고 송신 — 커서 전진·실패 시 재전송·간극 통지", EventReportSending),
        ("Shell: 로그인 — 토큰 갱신 시점·응답 필드·겹침 방지", AuthTokenRefresh),
        ("Shell: 세계 등록 — 한 번만·403은 재시도 금지·실패는 재시도", WorldRegistration),
        ("Shell: 재실 신고 — 이동은 진입 한 번·실패는 상태 불변", WorldPresenceReporting),
        ("계약: 지키지 못하는 Persistence.Save=false를 거절한다", PersistenceNotHonored),
        ("Shell: 튜토리얼 장면 순차 적용 — 중복 방지·Edit 큐잉", SceneSequenceApply),
        ("저작: 서사→좌표 생성기 — LLM 응답을 세계에 대고 검증한다", SceneGeneration),
        ("저작: Vertex 응답 봉투 해석 — 차단·빈 후보·비JSON", VertexEnvelope),
        ("계약: 장면 자산·생성물이 scene-payload 스키마를 지킨다 (D-08)", ScenePayloadSchemaConformance),
        ("Story: temp→real 캐릭터 병합 (backend char_links)", StoryCharacterMerge),
        ("서사: H-830512 [5회차] 장면 재현", NarrativeSceneH830512),
        ("서사: [6~7회차] 다지역 동시 진행·순서", NarrativeMultiRegionH830512),
        ("서사: [12회차] 창조자 개입과 서사의 동시 진행", NarrativeCreatorVsStory),
        ("서사: [8회차] 한 몸에 두 인격 (빙의)", NarrativePossession),
        ("분기: 편집으로 세계가 증가 — 부모 생존·로그 절단 (R-5)", BranchPublish),
        ("분기: 자식은 새 이름과 계보를 갖는다 (R-5 정체성)", BranchIdentity),
        ("Plugin: 앱 셸이 나중에 설치해도 모든 런타임에 남는다", PluginInstalledAfterHost),
        ("생각: AI 대기시간이 Tick으로 재현된다 (성공 기준 6)", ThinkingReplay),
        ("생각: 상한이 끝내고, 늦게 온 응답은 조용하다", ThinkingCap),
        ("배치: 좌표 없는 인물은 저작된 등장 지점에 선다", SpawnPointPlacement),
        ("원격 장면: 서버가 만든 장면을 받아 적용한다 (D-10)", RemoteScene),
        ("실시간 이미지: 중복 과금 방지·실패 보존·세션 격리", SceneImageGeneration),
        ("재생: Plugin 있는 세계가 처음으로 재생된다 (성공 기준 6)", ReplayWithPlugins),
        ("소멸: 하역→부활 왕복·방문자 미복귀 (R-13 둘째 경로)", UnloadRevive),
        ("분기: 한 세계에서 동시 다중 분기 — 편집자끼리 막지 않는다", ConcurrentBranches),
        ("분기: 부모의 원자 교체를 건너서도 분기점 이력 승계", BranchAcrossReplaceCommit),
        ("Story: ScenePayload 파서 대조 — 대조용↔Unity Shell", ScenePayloadParserParity),
        ("Unity: StreamingAssets 사본이 픽스처 원본과 일치", UnityAssetCopiesInSync),
        ("Unity: StreamingAssets 월드 스펙 전량이 파싱·구성된다", StreamingAssetsParse),
        ("TX: Edit 모드 중 Tick 정지 — Live 되감김 차단", EditModeHaltsTick),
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

        // 2. Command: Core 5종의 payload 스키마 존재
        foreach (var type in new[] { CoreCommands.SpawnEntity, CoreCommands.MoveEntity,
                                     CoreCommands.DestroyEntity, CoreCommands.SetGlobal,
                                     CoreCommands.SetComponent })
            True(File.Exists(Path.Combine(schemas, "commands", $"{type}.schema.json")),
                $"missing command schema: {type}");

        // 3. 오류 코드: 상수 전부가 error-codes.json에 존재.
        //    **Plugin의 오류 코드도 본다** — Core의 ErrorCodes만 보던 탓에 StoryErrors·
        //    InteractionErrors는 계약에 없어도 아무도 몰랐다. 사용자에게 나가는 코드라는
        //    점에서 Core 것과 다를 이유가 없다.
        var codesJson = System.Text.Json.Nodes.JsonNode.Parse(
            File.ReadAllBytes(Path.Combine(schemas, "error-codes.json")))!;
        var declared = ((System.Text.Json.Nodes.JsonArray)codesJson["codes"]!)
            .Select(n => (string)n!["code"]!).ToHashSet();
        var constants = new HashSet<string>();
        foreach (var owner in new[]
        {
            typeof(ErrorCodes),
            typeof(LivAy.World.Plugin.EntityAgent.AgentErrors),
            typeof(LivAy.World.Plugin.StoryAdapter.StoryErrors),
            typeof(LivAy.World.Plugin.Interaction.InteractionErrors),
        })
            foreach (var f in owner.GetFields().Where(f => f.IsLiteral))
                constants.Add((string)f.GetRawConstantValue()!);
        True(constants.IsSubsetOf(declared),
            $"undeclared error codes: [{string.Join(",", constants.Except(declared))}]");

        // 3-a. Plugin Component도 계약 파일을 가져야 한다. 게이트 1은 **core 월드**를
        //      훑으므로 Plugin이 등록한 Component는 보이지 않았다 — schemas/story-adapter/
        //      아래 "Plugin Component" 제목을 단 파일 집합과 실제 등록분을 대조한다.
        var pluginWorld = KernelBootstrap.Create(new WorldMeta { WorldId = "gate", Seed = 0 });
        pluginWorld.LoadPlugins(new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin());
        var pluginComponents = pluginWorld.World.Components.Ordered()
            .Select(st => st.SchemaName).Except(registered).ToHashSet();
        var componentSchemaFiles = new HashSet<string>();
        foreach (var f in Directory.GetFiles(Path.Combine(schemas, "story-adapter"), "*.schema.json"))
        {
            var title = (string?)System.Text.Json.Nodes.JsonNode.Parse(
                File.ReadAllBytes(f))!["title"] ?? "";
            if (title.Contains("Plugin Component"))
                componentSchemaFiles.Add(title.Split(' ')[0]);
        }
        True(pluginComponents.SetEquals(componentSchemaFiles),
            $"plugin component schema mismatch — 코드에만[{string.Join(",", pluginComponents.Except(componentSchemaFiles))}] " +
            $"파일에만[{string.Join(",", componentSchemaFiles.Except(pluginComponents))}]");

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

    // ── Transaction (ADR-016) ──

    private static LivAy.World.Kernel.Transactions.WorldHost CreateHost() =>
        new(VerifySlice.CreateSliceRuntime());

    private static ExecScope AgentScope() =>
        new(new ActorRef(ActorKind.AiAgent, "test-agent"), "trace-tx");

    private static CommandEnvelope SpawnCmd(string id, int x, int y) => new()
    {
        CommandId = id,
        Type = CoreCommands.SpawnEntity,
        Source = new ActorRef(ActorKind.AiAgent, "test-agent"),
        Payload = new SpawnEntityPayload
        {
            RegionId = "main",
            Pos = new GridPos(x, y),
            Components = { new Movement() },
        },
    };

    private static void TxModeGates()
    {
        var host = CreateHost();

        // Play 모드에서 begin → EDIT_MODE_REQUIRED
        var denied = host.Begin();
        Eq(ErrorCodes.EditModeRequired, denied.ErrorCode, "begin in play");

        // Edit 전환 후 begin 성공, 중첩 begin → TX_ALREADY_ACTIVE
        host.EnterEditMode();
        var begin = host.Begin();
        True(begin.Ok, "begin in edit");
        Eq(ErrorCodes.TxAlreadyActive, host.Begin().ErrorCode, "nested begin");

        // Edit 중 플레이어 Command → WORLD_IN_EDIT_MODE
        var player = host.SubmitPlayCommand(SpawnCmd("p1", 1, 1),
            new ExecScope(new ActorRef(ActorKind.User, "u"), "trace-p"));
        Eq(ErrorCodes.WorldInEditMode, player.ErrorCode, "player cmd in edit");

        // Tx 활성 중 Play 복귀 거절
        Eq(ErrorCodes.TxAlreadyActive, host.EnterPlayMode().ErrorCode, "play with active tx");

        host.Rollback(begin.Tx!);
        True(host.EnterPlayMode().Ok, "play after rollback");
    }

    /// <summary>
    /// Edit 모드에서 Tick이 Live를 진행시키면 Commit의 원자 교체가 그 진행을 되감는다.
    /// 아무것도 실패하지 않고 흘러간 시간만 사라지는 종류이므로 여기서 고정한다.
    /// </summary>
    private static void EditModeHaltsTick()
    {
        var host = CreateHost();
        var view = new FakeView();
        host.AttachView(view);
        host.SubmitPlayCommand(SpawnCmd("t1", 2, 2),
            new ExecScope(new ActorRef(ActorKind.User, "u"), "trace-halt"));
        host.RunTick();

        long tickBefore = host.Live.World.Tick;
        int pushesBefore = view.Ticks.Count;

        host.EnterEditMode();
        var tx = host.Begin().Tx!;
        host.RunTick();
        host.RunTick();

        Eq(tickBefore, host.Live.World.Tick, "edit 모드 Tick은 Live를 진행시키지 않는다");
        Eq(pushesBefore, view.Ticks.Count, "정지된 Tick은 View에 푸시되지 않는다");

        // Staging은 정상 진행한다 — 멈추는 것은 Live뿐이다 (Fast Simulation)
        tx.Staging.Simulator.RunTicks(2);
        var commit = host.Commit(tx);
        True(commit.Committed, $"commit: {commit.ErrorCode}");
        Eq(tickBefore + 2, host.Live.World.Tick, "커밋 후 Tick은 staging 진행분만 반영한다");
    }

    /// <summary>
    /// "편집으로 세계가 증가한다. 여행 중인 비아토레는 이전 세계에 그대로 있다."
    /// 부모는 편집 중에도 Play를 유지하며 진행하고, 발행 후에도 살아 있어야 한다.
    /// </summary>
    private static void BranchPublish()
    {
        var host = CreateHost();
        var user = new ExecScope(new ActorRef(ActorKind.User, "viatore"), "trace-v");
        var agent = AgentScope();

        // 세계 A — 비아토레가 (2,2)에서 (10,2)로 여행 중. 사용자는 유일한 비아토레다.
        var viatore = host.Live.Bus.Execute(new CommandEnvelope
        {
            CommandId = "v", Type = CoreCommands.SpawnEntity, Source = user.Actor,
            Payload = new SpawnEntityPayload
            {
                RegionId = "main", Pos = new GridPos(2, 2),
                Components =
                {
                    new Movement(),
                    new Ownership
                    {
                        OwnerType = VisitorPresence.PlayerOwnerType, OwnerId = "viatore-hs",
                    },
                },
            },
        }, user).CreatedEntities[0];
        host.Live.Bus.Execute(new CommandEnvelope
        {
            CommandId = "m", Type = CoreCommands.MoveEntity, Source = user.Actor,
            Payload = new MoveEntityPayload { Entity = viatore, Target = new GridPos(10, 2) },
        }, user);
        host.RunTick();
        int parentLogAtBegin = host.Live.Bus.ExecutedLog.Count;

        // 편집은 Edit 모드를 요구하지 않는다 — 부모는 Play를 유지한다
        var begin = host.BeginBranch();
        True(begin.Ok, $"branch begin: {begin.ErrorCode}");
        Eq(LivAy.World.Kernel.Transactions.WorldMode.Play, host.Mode, "부모는 Play를 유지한다");
        var tx = begin.Tx!;

        // 부모는 편집 중에도 진행한다 — 비아토레의 여행이 이어진다
        host.RunTick();
        host.RunTick();
        Eq(3L, host.Live.World.Tick, "편집 중 부모 Tick 진행");
        Eq(new GridPos(5, 2), PosOf(host.Live.World, viatore), "비아토레는 A에서 계속 여행한다");
        // 비아토레는 유일하다 — B에는 애초에 없다 (사본이 아니라 부재)
        True(!tx.Staging.World.Entities.IsAlive(viatore),
            "분기 세계에 비아토레 사본이 없다");

        // 부모에 분기 이후 Command를 하나 더 — 자식 로그에 섞이면 안 된다
        host.Live.Bus.Execute(new CommandEnvelope
        {
            CommandId = "after-branch", Type = CoreCommands.SetGlobal, Source = user.Actor,
            Payload = new SetGlobalPayload { Key = "story.flag.parent_only", Value = "true" },
        }, user);

        // 편집: B에 건물 하나
        tx.Staging.Bus.Execute(SpawnCmd("built", 5, 5), agent);
        ulong branchHash = tx.Staging.World.ComputeStateHash();

        // 원자 교체는 이 Transaction에 허용되지 않는다 — 부모의 진행이 사라진다
        Eq(ErrorCodes.TxBranchOnly, host.Commit(tx).ErrorCode, "분기 Tx에 Commit 거절");

        long parentTick = host.Live.World.Tick;
        ulong parentHash = host.Live.World.ComputeStateHash();
        var pub = host.PublishAsBranch(tx, "authored_village@edit-1");

        True(pub.Published, $"publish: {pub.ErrorCode}");
        True(host.ActiveTx == null, "발행 후 Tx 종료");

        // 부모는 그대로 살아 있다
        Eq(parentTick, host.Live.World.Tick, "부모 Tick 무변경");
        Eq(parentHash, host.Live.World.ComputeStateHash(), "부모 상태 무변경");
        Eq(new GridPos(5, 2), PosOf(host.Live.World, viatore), "비아토레는 A에 그대로 있다");

        // 자식은 별개의 세계다
        var branch = pub.Branch!;
        True(!ReferenceEquals(branch, host), "자식은 별개 Host");
        // 발행이 이름을 바꾸므로 **해시가 부모와 갈린다** — 그것이 정체성이 생겼다는 뜻이다.
        // 편집 자체가 반영됐는지는 스폰된 엔티티로 본다(해시는 이름까지 섞인 값이다).
        True(branch.Live.World.ComputeStateHash() != branchHash,
            "발행하며 이름이 바뀌었으므로 발행 전 해시와 다르다");
        True(branch.Live.World.ComputeStateHash() != parentHash, "부모와도 다르다");
        Eq("authored_village@edit-1", branch.Live.World.Meta.WorldId, "자식은 새 이름");
        Eq(host.Live.World.Meta.WorldId, branch.Live.World.Meta.ParentWorldId, "계보가 부모를 가리킨다");
        True(!branch.Live.World.Entities.IsAlive(viatore), "발행된 세계에도 비아토레가 없다");
        Eq(0, CountPlayerOwned(branch.Live.World), "자식에 플레이어 소유 엔티티 0");
        Eq(1, CountPlayerOwned(host.Live.World), "부모의 비아토레는 그대로 1");
        Eq(LivAy.World.Kernel.Transactions.WorldMode.Play, branch.Mode, "발행된 세계는 Play로 시작한다");
        Eq(pub.ParentSnapshotId, tx.SnapshotIdBefore, "분기점 기록");

        // 로그 절단 — 분기 이후 부모의 Command는 자식 것이 아니다
        var branchLog = branch.Live.Bus.ExecutedLog;
        Eq(parentLogAtBegin + 1, branchLog.Count, "자식 로그 = 분기점까지 + 편집분");
        True(!branchLog.Any(c => c.CommandId == "after-branch"),
            "분기 이후 부모 Command는 자식 로그에 없다");

        // 승계는 복사가 아니라 공유다 — 자식이 살아 있는 동안 부모의 로그는 회수되지
        // 않는다. 서버가 "부모를 지우면 그만큼 회수된다"고 가정하면 안 된다.
        True(ReferenceEquals(host.Live.Bus.ExecutedLog[0], branchLog[0]),
            "자식은 부모의 CommandEnvelope 인스턴스를 공유한다");

        // 자식도 온전한 세계다 — 진행하고, 다시 분기할 수 있다
        branch.RunTick();
        True(branch.Live.World.Tick > 0, "자식 Tick 진행");
        True(branch.BeginBranch().Ok, "자식에서 다시 분기");
    }

    /// <summary>
    /// 소멸은 영구 삭제가 아니라 하역이다 — 되살리면 그때로 돌아간다. 단, 방문자는
    /// 돌아오지 않는다: 비아토레는 그 사이 다른 세계에 있으므로 되살린 사본이 있으면
    /// 같은 존재가 둘이 된다 (R-13).
    /// </summary>
    private static void UnloadRevive()
    {
        string root = Path.Combine(Path.GetTempPath(), $"livay-unload-{Guid.NewGuid():N}");
        try
        {
            // (1) 왕복 충실도 — 방문자 없는 월드는 해시까지 그대로 돌아온다
            var plain = CreateHost();
            var agentScope = AgentScope();
            plain.Live.Bus.Execute(SpawnCmd("w1", 4, 4), new ExecScope(
                new ActorRef(ActorKind.System, "seed"), "trace-seed"));
            plain.RunTick();
            plain.RunTick();
            long tickBefore = plain.Live.World.Tick;
            ulong hashBefore = plain.Live.World.ComputeStateHash();

            string dirA = Path.Combine(root, "a");
            LivAy.World.View.Headless.Persistence.WorldArchive.Unload(plain, dirA);
            plain = null!;   // 소멸 = 참조 해제

            var revived = LivAy.World.View.Headless.Persistence.WorldArchive.Revive(dirA);
            Eq(tickBefore, revived.Live.World.Tick, "부활 후 Tick 일치");
            Eq(hashBefore, revived.Live.World.ComputeStateHash(), "부활 후 StateHash 일치");
            True(revived.EnterPlayMode().Ok, "부활한 월드는 온전히 동작한다");
            revived.RunTick();

            // (2) 방문자는 돌아오지 않는다
            var visited = CreateHost();
            var user = new ExecScope(new ActorRef(ActorKind.User, "viatore"), "trace-v");
            visited.Live.Bus.Execute(SpawnCmd("w2", 6, 6), agentScope);
            var viatore = visited.Live.Bus.Execute(new CommandEnvelope
            {
                CommandId = "vv", Type = CoreCommands.SpawnEntity, Source = user.Actor,
                Payload = new SpawnEntityPayload
                {
                    RegionId = "main", Pos = new GridPos(2, 2),
                    Components =
                    {
                        new Ownership
                        {
                            OwnerType = VisitorPresence.PlayerOwnerType, OwnerId = "viatore-hs",
                        },
                    },
                },
            }, user).CreatedEntities[0];
            visited.RunTick();
            int aliveBefore = visited.Live.World.Entities.AliveCount;

            string dirB = Path.Combine(root, "b");
            LivAy.World.View.Headless.Persistence.WorldArchive.Unload(visited, dirB);

            var back = LivAy.World.View.Headless.Persistence.WorldArchive.Revive(dirB);
            True(!back.Live.World.Entities.IsAlive(viatore), "되살린 세계에 비아토레가 없다");
            Eq(0, CountPlayerOwned(back.Live.World), "플레이어 소유 엔티티 0");
            Eq(aliveBefore - 1, back.Live.World.Entities.AliveCount, "세계의 나머지는 그대로");

            // 기록 자체에는 남아 있다 — 지운 것이 아니라 되살릴 때 데려오지 않는 것이다
            var (_, raw) = LivAy.World.View.Headless.Persistence.SaveStore
                .ReadSnapshot(dirB, "initial");
            Eq(1, CountPlayerOwned(raw), "스냅샷에는 비아토레가 기록돼 있다");

            // (3) 계보가 왕복을 견딘다 — 분기 세계를 내렸다 되살린다.
            // 잃으면 되살아난 자식이 스스로를 뿌리로 등록하고, 서버의 "계보의 잎부터
            // 지운다"가 부모를 먼저 고른다. 자식이 이력을 붙들고 있으므로 내려도
            // 메모리가 돌아오지 않는다 — 하역이 헛돌게 된다.
            var parent = CreateHost();
            var pub = parent.PublishAsBranch(parent.BeginBranch().Tx!, "w-branch");
            True(pub.Published, $"분기 발행: {pub.ErrorCode}");
            string dirC = Path.Combine(root, "c");
            LivAy.World.View.Headless.Persistence.WorldArchive.Unload(pub.Branch!, dirC);

            var revivedBranch = LivAy.World.View.Headless.Persistence.WorldArchive.Revive(dirC);
            Eq("w-branch", revivedBranch.Live.World.Meta.WorldId, "이름을 기억한다");
            Eq(parent.Live.World.Meta.WorldId, revivedBranch.Live.World.Meta.ParentWorldId,
                "부활한 세계가 계보를 기억한다");
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// 편집으로 세계가 증가하므로 편집자 N명은 각자의 자식 세계를 낸다 (R-5). 한 미니스터의
    /// 편집이 다른 미니스터를 막을 이유가 없다 — "편집을 짧게 유지"를 물릴 때 쓴 논거가
    /// 그대로 적용된다.
    /// </summary>
    private static void ConcurrentBranches()
    {
        var host = CreateHost();
        var agent = AgentScope();
        var seed = new ExecScope(new ActorRef(ActorKind.System, "seed"), "trace-seed");

        host.Live.Bus.Execute(SpawnCmd("base", 1, 1), seed);
        host.RunTick();
        int parentLog = host.Live.Bus.ExecutedLog.Count;
        ulong parentHash = host.Live.World.ComputeStateHash();

        // 미니스터 둘이 같은 시점에서 각자 분기를 연다
        var a = host.BeginBranch();
        var b = host.BeginBranch();
        True(a.Ok, $"첫 분기: {a.ErrorCode}");
        True(b.Ok, $"둘째 분기도 열린다 (막히지 않는다): {b.ErrorCode}");
        Eq(2, host.OpenBranchCount, "분기 2개가 동시에 열려 있다");
        Eq(a.Tx!.SnapshotIdBefore, b.Tx!.SnapshotIdBefore, "둘의 분기점이 같다");

        // 각자 다른 편집
        a.Tx!.Staging.Bus.Execute(SpawnCmd("from-a", 5, 5), agent);
        b.Tx!.Staging.Bus.Execute(SpawnCmd("from-b", 7, 7), agent);
        b.Tx!.Staging.Bus.Execute(SpawnCmd("from-b2", 8, 8), agent);

        // 부모는 그 사이에도 진행한다
        host.RunTick();
        host.Live.Bus.Execute(SpawnCmd("parent-after", 2, 2), seed);

        var pa = host.PublishAsBranch(a.Tx!, "authored_village@minister-a");
        True(pa.Published, $"A 발행: {pa.ErrorCode}");
        Eq(1, host.OpenBranchCount, "A만 닫혔다");
        var pb = host.PublishAsBranch(b.Tx!, "authored_village@minister-b");
        True(pb.Published, $"B 발행: {pb.ErrorCode}");
        Eq(0, host.OpenBranchCount, "둘 다 닫혔다");

        // 서로의 편집이 섞이지 않는다
        var wa = pa.Branch!.Live.World;
        var wb = pb.Branch!.Live.World;
        Eq(2, wa.Entities.AliveCount, "A = base + from-a");
        Eq(3, wb.Entities.AliveCount, "B = base + from-b ×2");
        True(!ReferenceEquals(pa.Branch, pb.Branch), "두 세계는 별개다");

        // 로그도 각자 분기점까지 + 자기 편집분
        Eq(parentLog + 1, pa.Branch!.Live.Bus.ExecutedLog.Count, "A 로그");
        Eq(parentLog + 2, pb.Branch!.Live.Bus.ExecutedLog.Count, "B 로그");
        foreach (var log in new[] { pa.Branch!.Live.Bus.ExecutedLog, pb.Branch!.Live.Bus.ExecutedLog })
            True(!log.Any(c => c.CommandId == "parent-after"),
                "분기 이후 부모 Command는 어느 자식에도 없다");

        // 부모는 자기 진행만 반영한다
        True(host.Live.World.ComputeStateHash() != parentHash, "부모는 계속 진행했다");
        Eq(2, host.Live.World.Entities.AliveCount, "부모 = base + parent-after");
    }

    /// <summary>
    /// 교체 Tx가 열려 있어도 분기는 낼 수 있고, 교체가 일어난 뒤 발행해도 자식은
    /// <b>분기 시점</b>의 이력을 승계한다.
    ///
    /// 이것이 성립하는 이유는 <c>Commit</c>이 승격 런타임에 <b>부모 로그를 먼저</b>
    /// import하기 때문이다 — 그래서 앞쪽 <c>ParentLogCutoff</c>개가 보존된다. 이 테스트는
    /// 그 순서를 지킨다: import 순서를 뒤집으면 자식이 부모의 교체 내용을 승계하게 된다.
    /// </summary>
    private static void BranchAcrossReplaceCommit()
    {
        var host = CreateHost();
        var agent = AgentScope();
        var seed = new ExecScope(new ActorRef(ActorKind.System, "seed"), "trace-seed");
        host.Live.Bus.Execute(SpawnCmd("base", 1, 1), seed);
        int parentLog = host.Live.Bus.ExecutedLog.Count;

        var branch = host.BeginBranch();
        True(branch.Ok, $"분기: {branch.ErrorCode}");
        branch.Tx!.Staging.Bus.Execute(SpawnCmd("from-branch", 4, 4), agent);

        // 부모가 원자 교체를 한다 — Live 런타임이 교체된다
        host.EnterEditMode();
        var replace = host.Begin();
        True(replace.Ok, $"분기가 열려 있어도 교체 Tx를 열 수 있다: {replace.ErrorCode}");
        replace.Tx!.Staging.Bus.Execute(SpawnCmd("from-replace", 9, 9), agent);
        True(host.Commit(replace.Tx!).Committed, "교체 커밋");

        // 그 뒤 발행 — 자식은 분기 시점 이력만 승계한다
        var published = host.PublishAsBranch(branch.Tx!, "authored_village@after-replace");
        True(published.Published, $"교체 후에도 발행된다: {published.ErrorCode}");
        var log = published.Branch!.Live.Bus.ExecutedLog;
        Eq(parentLog + 1, log.Count, "자식 로그 = 분기점까지 + 자기 편집분");
        True(!log.Any(c => c.CommandId == "from-replace"),
            "부모의 교체 커밋 내용은 자식 로그에 없다");
        Eq(2, published.Branch!.Live.World.Entities.AliveCount, "자식 = base + from-branch");
    }

    private static GridPos PosOf(WorldState w, EntityId e) =>
        w.Components.Store<GridPosition>().Get(e).Value;

    private static int CountPlayerOwned(WorldState w)
    {
        int n = 0;
        foreach (var kv in w.Components.Store<Ownership>().Ordered())
            if (kv.Value.OwnerType == VisitorPresence.PlayerOwnerType)
                n++;
        return n;
    }

    private static void TxAgentWriteGate()
    {
        var host = CreateHost();
        var scope = AgentScope();

        // Live Bus에 직접 agent 쓰기 → TX_REQUIRED
        Eq(ErrorCodes.TxRequired, host.Live.Bus.Execute(SpawnCmd("a1", 1, 1), scope).ErrorCode,
            "agent write on live");

        // Staging에서는 허용
        host.EnterEditMode();
        var tx = host.Begin().Tx!;
        Eq(CommandStatus.Success, tx.Staging.Bus.Execute(SpawnCmd("a2", 1, 1), scope).Status,
            "agent write on staging");
        host.Rollback(tx);
    }

    private static void TxCommit()
    {
        var host = CreateHost();
        var scope = AgentScope();
        host.EnterEditMode();

        int liveEntitiesBefore = host.Live.World.Entities.AliveCount;
        var tx = host.Begin().Tx!;

        var spawn = tx.Staging.Bus.Execute(SpawnCmd("c1", 3, 3), scope);
        var entity = spawn.CreatedEntities[0];
        tx.Staging.Bus.Execute(new CommandEnvelope
        {
            CommandId = "c2",
            Type = CoreCommands.SetGlobal,
            Source = scope.Actor,
            Payload = new SetGlobalPayload { Key = "story.flag.done", Value = "true" },
        }, scope);
        tx.Staging.Simulator.RunTicks(2);   // Fast Simulation

        ulong stagingHash = tx.Staging.World.ComputeStateHash();
        var commit = host.Commit(tx);

        True(commit.Committed, $"commit: {commit.ErrorCode}");
        Eq(stagingHash, host.Live.World.ComputeStateHash(), "live == staging after commit");
        Eq(liveEntitiesBefore + 1, host.Live.World.Entities.AliveCount, "entity count");
        True(host.ActiveTx == null, "tx cleared");
        True(commit.Changes!.Created.Contains(entity), "changeset created");
        True(commit.Changes.ChangedGlobalKeys.Contains("story.flag.done"), "changeset globals");
        Eq(2, host.Live.Bus.ExecutedLog.Count, "command log 승계 (spawn + set_global)");

        // Commit 후 Live는 다시 비스테이징 — agent 쓰기 차단
        Eq(ErrorCodes.TxRequired, host.Live.Bus.Execute(SpawnCmd("c3", 5, 5), scope).ErrorCode,
            "live after promote is non-staging");
    }

    private static void TxRollback()
    {
        var host = CreateHost();
        var scope = AgentScope();
        host.EnterEditMode();

        ulong before = host.Live.World.ComputeStateHash();
        var tx = host.Begin().Tx!;
        tx.Staging.Bus.Execute(SpawnCmd("r1", 2, 2), scope);
        tx.Staging.Simulator.RunTicks(5);

        True(host.Rollback(tx), "rollback ok");
        Eq(before, host.Live.World.ComputeStateHash(), "live unchanged");
        True(host.ActiveTx == null, "tx cleared");
        True(!host.Rollback(tx), "double rollback rejected");
    }

    private static void TxCommitValidationGate()
    {
        var host = CreateHost();
        var scope = AgentScope();
        host.EnterEditMode();

        ulong before = host.Live.World.ComputeStateHash();
        var tx = host.Begin().Tx!;
        var spawn = tx.Staging.Bus.Execute(SpawnCmd("v1", 2, 2), scope);

        // Command 검증을 우회한 불량 상태 주입: 차단 셀 (10,8) 점유
        tx.Staging.World.Components.Store<GridPosition>()
            .Get(spawn.CreatedEntities[0]).Value = new GridPos(10, 8);

        var commit = host.Commit(tx);
        Eq(ErrorCodes.ValidationFailed, commit.ErrorCode, "commit rejected");
        True(!commit.Committed && commit.Validation != null && !commit.Validation.Passed,
            "validation report attached");
        Eq(ErrorCodes.TileBlocked, commit.Validation!.Issues[0].Code, "issue code");
        Eq(before, host.Live.World.ComputeStateHash(), "live unchanged after rejected commit");

        // Tx는 유지 — Harness가 rollback 결정 (설계서)
        True(host.ActiveTx != null, "tx still active");
        host.Rollback(tx);
    }

    // ── Query / MCP ──

    private static void QueryServiceSearch()
    {
        var host = CreateHost();
        var scope = AgentScope();
        var query = new LivAy.World.Kernel.Services.WorldQueryService(host);

        host.EnterEditMode();
        var tx = host.Begin().Tx!;

        // Staging에 npc 2 + prop 1 생성
        CommandResult SpawnTagged(string id, int x, int y, params string[] tags)
        {
            var payload = new SpawnEntityPayload
            {
                RegionId = "main",
                Pos = new GridPos(x, y),
                Components = { new Tags { Values = new List<string>(tags) } },
            };
            return tx.Staging.Bus.Execute(new CommandEnvelope
            {
                CommandId = id, Type = CoreCommands.SpawnEntity,
                Source = scope.Actor, Payload = payload,
            }, scope);
        }
        SpawnTagged("q1", 1, 1, "npc", "civilian");
        SpawnTagged("q2", 3, 3, "npc", "guard");
        SpawnTagged("q3", 20, 20, "prop");

        // Tx 활성 중 Query는 Staging을 본다
        Eq(3, query.GetSummary().EntityCount, "staging entity count");

        var npc = query.Search(new LivAy.World.Kernel.Services.EntityFilter
        {
            Tags = new List<string> { "npc" },
        }, 0, 50);
        Eq(2, npc.Total, "tag filter");

        // Manhattan: (1,1)=2 포함, (3,3)=6 제외, (20,20)=40 제외
        var near = query.Search(new LivAy.World.Kernel.Services.EntityFilter
        {
            NearPos = new GridPos(0, 0), NearRadius = 5,
        }, 0, 50);
        Eq(1, near.Total, "near filter (manhattan 5)");

        var region = query.GetRegion("main")!;
        Eq(3, region.EntityCount, "region entity count");
        Eq(1, region.BlockedCount, "blocked count");

        // Rollback 후 Live에는 아무것도 없다
        host.Rollback(tx);
        Eq(0, query.GetSummary().EntityCount, "live entity count after rollback");
    }

    private static void PathfinderAroundWall()
    {
        // 수직 벽 (5, 0..8) — (0,4)→(9,4)는 벽 아래(9행)로 우회해야 한다
        var region = new LivAy.World.Kernel.WorldModel.Region("r", 10, 10);
        for (int y = 0; y <= 8; y++)
            region.SetBlocked(new GridPos(5, y), true);

        var path = LivAy.World.Kernel.Spatial.GridPathfinder.FindPath(
            region, new GridPos(0, 4), new GridPos(9, 4));
        True(path.Found, "path found");
        Eq(19, path.Cost, "detour cost (manhattan 9 + 우회 10)");
        foreach (var p in path.Path)
            True(!region.IsBlocked(p), $"path cell blocked: {p}");

        var again = LivAy.World.Kernel.Spatial.GridPathfinder.FindPath(
            region, new GridPos(0, 4), new GridPos(9, 4));
        True(path.Path.SequenceEqual(again.Path), "deterministic path");

        // 완전 봉쇄 → Found=false
        for (int y = 0; y < 10; y++)
            region.SetBlocked(new GridPos(5, y), true);
        True(!LivAy.World.Kernel.Spatial.GridPathfinder.FindPath(
            region, new GridPos(0, 4), new GridPos(9, 4)).Found, "sealed wall");
    }

    private static void McpToolRoundtrip()
    {
        var host = CreateHost();
        var registry = new LivAy.World.View.Headless.Mcp.McpToolRegistry(
            host, Path.Combine(FindRepoRoot(), "schemas"));
        Eq(14, registry.ToolNames.Count, "tool count");

        System.Text.Json.Nodes.JsonObject Call(string tool, string argsJson)
        {
            var args = (System.Text.Json.Nodes.JsonObject)
                System.Text.Json.Nodes.JsonNode.Parse(argsJson)!;
            var result = registry.CallTool(tool, args);
            True(result.Ok, $"{tool}: {result.ErrorCode} {result.Message}");
            return result.Result!;
        }

        // 알 수 없는 Tool / 잘못된 world
        True(!registry.CallTool("world.nuke", new System.Text.Json.Nodes.JsonObject()).Ok,
            "unknown tool rejected");
        True(!registry.CallTool("world.get_summary",
            (System.Text.Json.Nodes.JsonObject)System.Text.Json.Nodes.JsonNode.Parse(
                """{"worldId":"other"}""")!).Ok, "wrong world rejected");

        // begin (Edit 모드 필요 → 먼저 실패 확인)
        True(!registry.CallTool("transaction.begin",
            (System.Text.Json.Nodes.JsonObject)System.Text.Json.Nodes.JsonNode.Parse(
                """{"worldId":"slice"}""")!).Ok, "begin in play rejected");
        host.EnterEditMode();
        var begin = Call("transaction.begin", """{"worldId":"slice"}""");
        string txId = (string)begin["txId"]!;

        // spawn → update(move) → simulation.run → validation.run → commit
        var spawn = Call("world.spawn", $$"""
            {"txId":"{{txId}}","regionId":"main","pos":{"x":2,"y":2},
             "components":[{"schema":"Movement","d":{"speed":1000,"accum":0,"hasTarget":false,"tx":0,"ty":0} },
                           {"schema":"Tags","d":{"values":["npc"] } } ] }
            """);
        Eq("success", (string)spawn["status"]!, "spawn via tool");
        string entityId = (string)spawn["entityIds"]![0]!;

        Eq("success", (string)Call("world.update", $$"""
            {"txId":"{{txId}}","op":{"kind":"move","entityId":"{{entityId}}","target":{"x":6,"y":2} } }
            """)["status"]!, "move via tool");

        var sim = Call("simulation.run", $$"""{"txId":"{{txId}}","ticks":10}""");
        True((int)sim["eventSummary"]!["ENTITY_MOVED"]! == 4, "sim moved 4 steps");

        True((bool)Call("validation.run", $$"""{"txId":"{{txId}}"}""")["passed"]!, "validation passed");

        var commit = Call("transaction.commit", $$"""{"txId":"{{txId}}"}""");
        Eq("committed", (string)commit["status"]!, "commit via tool");

        // 커밋 후 Live 조회 — entity.get 왕복
        var entity = Call("entity.get", $$"""{"worldId":"slice","entityId":"{{entityId}}"}""");
        var gp = (System.Text.Json.Nodes.JsonObject)entity["components"]!["GridPosition"]!;
        Eq(6, (int)gp["x"]!, "entity at target after commit");

        // find_path Tool
        var pathResult = Call("spatial.find_path",
            """{"worldId":"slice","regionId":"main","from":{"x":0,"y":0},"to":{"x":4,"y":4}}""");
        True((bool)pathResult["found"]!, "find_path via tool");
        Eq(8, (int)pathResult["cost"]!, "path cost");
    }

    // ── Agent Harness (설계서 §8) ──

    private static (LivAy.World.View.Headless.Agent.WorldTaskResult Result,
                    LivAy.World.View.Headless.Agent.TaskTrace Trace,
                    LivAy.World.Kernel.Transactions.WorldHost Host)
        RunAgent(string llmFixtures, string taskJson)
    {
        string schemas = Path.Combine(FindRepoRoot(), "schemas");
        var host = CreateHost();   // world "slice", region "main" 32x32, (10,8) 차단
        var tools = new LivAy.World.View.Headless.Mcp.McpToolRegistry(host, schemas);

        var fixtures = new Dictionary<string, System.Text.Json.Nodes.JsonObject>(StringComparer.Ordinal);
        foreach (var kv in (System.Text.Json.Nodes.JsonObject)
                 System.Text.Json.Nodes.JsonNode.Parse(llmFixtures)!)
            fixtures[kv.Key] = (System.Text.Json.Nodes.JsonObject)kv.Value!;

        var agent = new LivAy.World.View.Headless.Agent.WorldAgentService(
            host, tools,
            new LivAy.World.View.Headless.Agent.MockLlmClient(fixtures),
            new LivAy.World.View.Headless.Agent.ErrorPolicy(schemas));

        var task = LivAy.World.View.Headless.Agent.WorldTask.FromJson(
            (System.Text.Json.Nodes.JsonObject)System.Text.Json.Nodes.JsonNode.Parse(taskJson)!);
        var (result, trace) = agent.Execute(task);
        return (result, trace, host);
    }

    private const string SpawnStepArgs =
        """{"regionId":"main","pos":{"x":4,"y":4},"components":[{"schema":"Tags","d":{"values":["npc"]}}]}""";

    private static void AgentHappyPath()
    {
        var (result, trace, host) = RunAgent($$"""
            {
              "interpreter:g": {"goal":"g","operation":"modify_world","riskLevel":"low"},
              "planner:g": {"simTicks":5,"steps":[
                {"tool":"world.spawn","args":{{SpawnStepArgs}} }
              ] }
            }
            """,
            """
            {"taskId":"t1","actor":{"type":"user","id":"u"},"goal":"g","worldId":"slice",
             "successCriteria":["entity_count >= 1","entity_exists_at main:4,4"]}
            """);

        Eq(LivAy.World.View.Headless.Agent.TaskState.Completed, result.Status, "completed");
        True(result.ChangeSetId != null, "changeSetId present");
        Eq(1, host.Live.World.Entities.AliveCount, "committed to live");
        Eq(LivAy.World.Kernel.Transactions.WorldMode.Play, host.Mode, "returned to play mode");

        // Trace: 전이 + Tool + LLM + commit이 하나의 흐름으로 기록 (성공 기준 9)
        True(trace.Count("llm.call") == 2, "interpreter + planner");
        True(trace.Count("tx.commit") == 1, "commit traced");
        True(trace.Count("task.transition") >= 4, "state transitions traced");
        True(trace.TraceId == "trace_t1", "trace id from task");
    }

    private static void AgentReplan()
    {
        // 1차 Plan은 차단 셀 (10,8)에 spawn → TILE_BLOCKED(replannable) → Replan.
        // MockLlm은 동일 키에 같은 응답을 주므로 2차도 실패 → MaxReplans 초과로 Failed.
        var (result, trace, host) = RunAgent("""
            {
              "interpreter:g": {"goal":"g","operation":"modify_world","riskLevel":"low"},
              "planner:g": {"simTicks":1,"steps":[
                {"tool":"world.spawn","args":{"regionId":"main","pos":{"x":10,"y":8}}}
              ]}
            }
            """,
            """
            {"taskId":"t2","actor":{"type":"user","id":"u"},"goal":"g","worldId":"slice"}
            """);

        Eq(LivAy.World.View.Headless.Agent.TaskState.Failed, result.Status, "failed after replans");
        Eq(ErrorCodes.TileBlocked, result.ErrorCode, "replannable error surfaced");
        Eq(0, host.Live.World.Entities.AliveCount, "live untouched");

        // begin 3회(초기 + replan 2회), rollback 3회
        int begins = 0, rollbacks = 0;
        foreach (var e in trace.Entries)
        {
            if ((string)e["type"]! != "tool.call") continue;
            string name = (string)e["name"]!;
            if (name == "transaction.begin") begins++;
            if (name == "transaction.rollback") rollbacks++;
        }
        Eq(3, begins, "begin per attempt");
        Eq(3, rollbacks, "rollback per attempt");
        Eq(4, trace.Count("llm.call"), "interpreter 1 + planner 3");
    }

    private static void AgentCriteriaRollback()
    {
        // spawn 1개는 성공하지만 기준은 2개 요구 → Evaluator 미충족 → Rollback
        var (result, _, host) = RunAgent($$"""
            {
              "interpreter:g": {"goal":"g","operation":"modify_world","riskLevel":"low"},
              "planner:g": {"simTicks":1,"steps":[
                {"tool":"world.spawn","args":{{SpawnStepArgs}} }
              ] }
            }
            """,
            """
            {"taskId":"t3","actor":{"type":"user","id":"u"},"goal":"g","worldId":"slice",
             "successCriteria":["entity_count >= 2"]}
            """);

        Eq(LivAy.World.View.Headless.Agent.TaskState.RolledBack, result.Status, "rolled back");
        Eq("CRITERIA_UNMET", result.ErrorCode, "criteria error code");
        True(result.UnmetCriteria.Contains("entity_count >= 2"), "unmet criterion reported");
        Eq(0, host.Live.World.Entities.AliveCount, "live unchanged");
    }

    private static void AgentInvalidPlan()
    {
        // Plan이 Harness 소유 Tool을 포함 → 스키마 위반으로 거절 (D-11)
        var (result, _, host) = RunAgent("""
            {
              "interpreter:g": {"goal":"g","operation":"modify_world","riskLevel":"low"},
              "planner:g": {"steps":[{"tool":"transaction.commit","args":{}}]}
            }
            """,
            """
            {"taskId":"t4","actor":{"type":"user","id":"u"},"goal":"g","worldId":"slice"}
            """);

        Eq(LivAy.World.View.Headless.Agent.TaskState.Rejected, result.Status, "rejected");
        Eq(ErrorCodes.InvalidPlan, result.ErrorCode, "invalid plan code");
        Eq(LivAy.World.Kernel.Transactions.WorldMode.Play, host.Mode, "never entered edit mode");
    }

    // ── View Contract (설계서 §9.1, D-13) ──

    private sealed class FakeView : LivAy.World.Kernel.View.IViewProjection
    {
        public LivAy.World.Kernel.View.WorldViewSnapshot? Loaded;
        public int LoadCount;
        public List<(long Tick, int EventCount)> Ticks = new();
        public List<LivAy.World.Kernel.View.ChangeSetViewDto> ChangeSets = new();
        public List<int> Modes = new();

        public void OnWorldLoaded(LivAy.World.Kernel.View.WorldViewSnapshot snapshot)
        {
            Loaded = snapshot;
            LoadCount++;
        }
        public void OnTickAdvanced(long tick, IReadOnlyList<LivAy.World.Kernel.View.WorldEventDto> events)
            => Ticks.Add((tick, events.Count));
        public void OnChangeSetApplied(LivAy.World.Kernel.View.ChangeSetViewDto changeSet)
            => ChangeSets.Add(changeSet);
        public void OnModeChanged(int mode) => Modes.Add(mode);
    }

    private static void ViewContractPush()
    {
        var host = CreateHost();
        var view = new FakeView();

        // Attach 시 전량 1회 푸시
        host.AttachView(view);
        True(view.Loaded != null, "world loaded pushed");
        Eq(1, view.Loaded!.Regions.Length, "region in snapshot");
        Eq(32, view.Loaded.Regions[0].Width, "region width");
        Eq(1, CountBlocked(view.Loaded.Regions[0].Collision), "blocked cell in snapshot");
        Eq(0, view.Loaded.Entities.Length, "empty world");
        True(view.Modes.SequenceEqual(new[] { 0 }), "initial mode = play");

        // Play Tick — 플레이어 Command와 이벤트가 푸시된다
        var playScope = new ExecScope(new ActorRef(ActorKind.User, "u"), "trace-view");
        host.SubmitPlayCommand(SpawnCmd("v1", 2, 2), playScope);
        host.RunTick();
        Eq(1, view.Ticks.Count, "tick pushed");
        Eq(1L, view.Ticks[0].Tick, "tick number");
        True(view.Ticks[0].EventCount >= 1, "spawn event pushed");

        host.RunTick();
        Eq(0, view.Ticks[1].EventCount, "quiet tick pushes no events");

        // Edit 전환 → 모드 푸시, Commit → ChangeSet 차분 푸시 (전체 리로드 아님)
        host.EnterEditMode();
        True(view.Modes.SequenceEqual(new[] { 0, 1 }), "edit mode pushed");

        var agent = AgentScope();
        var tx = host.Begin().Tx!;
        tx.Staging.Bus.Execute(SpawnCmd("v2", 5, 5), agent);
        var commit = host.Commit(tx);
        True(commit.Committed, "commit ok");

        Eq(1, view.ChangeSets.Count, "changeset pushed once");
        Eq(1, view.ChangeSets[0].Created.Length, "one created entity");
        Eq(5, view.ChangeSets[0].Created[0].X, "created entity position");
        Eq(1, view.LoadCount, "commit은 차분만 — 전체 리로드 없음");

        host.EnterPlayMode();
        True(view.Modes.SequenceEqual(new[] { 0, 1, 0 }), "play mode pushed");

        // Detach 후에는 푸시 없음
        host.DetachView();
        int before = view.Ticks.Count;
        host.RunTick();
        Eq(before, view.Ticks.Count, "no push after detach");
    }

    /// <summary>
    /// parity 시나리오가 실행마다 동일한 해시를 내는지 확인한다. Unity 대조의 전제이며,
    /// 여기서 흔들리면 Unity 쪽 불일치를 논할 수 없다.
    /// </summary>
    private static void ParityScenarioStability()
    {
        string path = Path.Combine(FindRepoRoot(),
            "tests/LivAy.World.Fixtures/parity/basic.parity.txt");
        string text = File.ReadAllText(path);

        var a = LivAy.World.Kernel.Parity.ParityScenario.Run(text);
        var b = LivAy.World.Kernel.Parity.ParityScenario.Run(text);

        Eq(3, a.Checkpoints.Count, "checkpoint count");
        Eq(a.FinalHash, b.FinalHash, "final hash reproducible");
        for (int i = 0; i < a.Checkpoints.Count; i++)
        {
            Eq(a.Checkpoints[i].Hash, b.Checkpoints[i].Hash, $"checkpoint {i} hash");
            Eq(a.Checkpoints[i].Tick, b.Checkpoints[i].Tick, $"checkpoint {i} tick");
            Eq(3, a.Checkpoints[i].AliveEntities, $"checkpoint {i} entities");
        }
        // 체크포인트마다 상태가 달라야 시나리오가 의미를 갖는다
        True(a.Checkpoints[0].Hash != a.Checkpoints[1].Hash, "checkpoints must differ");

        // 잘못된 시나리오는 행 번호와 함께 거절된다
        try
        {
            LivAy.World.Kernel.Parity.ParityScenario.Run("world w 1\nbogus 1 2\n");
            throw new Exception("unknown directive must throw");
        }
        catch (FormatException e)
        {
            True(e.Message.Contains("2행"), $"line number in error: {e.Message}");
        }
    }

    /// <summary>
    /// WorldSpec → 월드 구성이 Kernel 한 곳에만 있으므로(Headless·Unity 공용),
    /// "같은 Spec이면 같은 State Hash"가 성립하는지와 잘못된 Spec이 어디가 틀렸는지
    /// 알려주며 거절되는지를 확인한다.
    /// </summary>
    private static void WorldSpecBuildDeterminism()
    {
        string json = File.ReadAllText(Path.Combine(FindRepoRoot(),
            "tests/LivAy.World.Fixtures/agent/village-guard.world.json"));

        var a = WorldSpecLoader.Parse(json).Build();
        var b = WorldSpecLoader.Parse(json).Build();
        Eq(a.World.ComputeStateHash(), b.World.ComputeStateHash(), "same spec → same hash");

        var region = a.World.Regions["main"];
        True(region.IsBlocked(new GridPos(8, 8)), "blocked cell applied");
        True(!region.IsBlocked(new GridPos(0, 0)), "unblocked cell untouched");

        WorldSpecEntities();

        // Region 선언 순서는 결과에 섞이지 않는다 (WorldState.Regions가 SortedDictionary)
        var forward = TwoRegionSpec("alpha", "beta").Build().World.ComputeStateHash();
        var reversed = TwoRegionSpec("beta", "alpha").Build().World.ComputeStateHash();
        Eq(forward, reversed, "region declaration order must not affect hash");

        // globals 전달
        var withGlobals = WorldSpecLoader.Parse(
            "{\"worldId\":\"g\",\"seed\":1,\"regions\":[{\"id\":\"r\",\"width\":4,\"height\":4}]," +
            "\"globals\":{\"story.flag.intro\":\"true\"}}").Build();
        Eq("true", withGlobals.World.Globals["story.flag.intro"], "globals carried into world");

        // 범위 밖 blocked 좌표는 어느 region인지와 함께 거절된다
        var bad = new WorldSpec { WorldId = "w", Seed = 1 };
        bad.Regions.Add(new RegionSpec
        {
            Id = "small", Width = 4, Height = 4,
            Blocked = { new GridPos(9, 0) },
        });
        try
        {
            bad.Build();
            throw new Exception("out-of-range blocked must throw");
        }
        catch (ArgumentException e)
        {
            True(e.Message.Contains("small") && e.Message.Contains("9"),
                $"error names region and coordinate: {e.Message}");
        }

        // region id 중복
        var dup = TwoRegionSpec("same", "same");
        try
        {
            dup.Build();
            throw new Exception("duplicate region id must throw");
        }
        catch (ArgumentException e)
        {
            True(e.Message.Contains("중복"), $"duplicate reported: {e.Message}");
        }

        // region 0개
        try
        {
            new WorldSpec { WorldId = "empty", Seed = 1 }.Build();
            throw new Exception("empty regions must throw");
        }
        catch (ArgumentException)
        {
        }
    }

    /// <summary>
    /// REGION_ENTERED는 Story Adapter 이벤트 필터의 최우선 통과 항목이다 —
    /// backend가 "누가 어느 지역에 들어왔는지"를 아는 유일한 경로다.
    /// spawn·재배치 어디서든 빠지지 않고 나가는지, 같은 Region 안 이동에는
    /// 나가지 않는지를 고정한다.
    /// </summary>
    private static void RegionTransitionEvents()
    {
        var rt = VerifySlice.CreateSliceRuntime();
        rt.World.Regions.Add("annex", new Region("annex", 8, 8));
        var scope = new ExecScope(new ActorRef(ActorKind.Test, "t"), "trace-t");

        List<Events.WorldEvent> Since(long seq) =>
            rt.World.Events.All().Where(e => e.Seq > seq).ToList();

        // 1) spawn — ENTITY_SPAWNED 다음에 REGION_ENTERED
        long mark = rt.World.EventSeq;
        var spawn = rt.Bus.Execute(new CommandEnvelope
        {
            CommandId = "s", Type = CoreCommands.SpawnEntity, Source = scope.Actor,
            Payload = new SpawnEntityPayload
            {
                RegionId = "main", Pos = new GridPos(1, 1),
                Components = { new Movement { MilliTilesPerTick = 1000 } },
            },
        }, scope);
        Eq(CommandStatus.Success, spawn.Status, "spawn 성공");
        var id = spawn.CreatedEntities[0];

        var after = Since(mark);
        Eq(2, after.Count, "spawn은 이벤트 2건");
        Eq(LivAy.World.Kernel.Events.CoreEvents.EntitySpawned, after[0].Type, "먼저 ENTITY_SPAWNED");
        Eq(LivAy.World.Kernel.Events.CoreEvents.RegionEntered, after[1].Type, "다음 REGION_ENTERED");
        Eq("main", after[1].GetData("regionId"), "진입 regionId");
        True(after[1].HasPos && after[1].X == 1 && after[1].Y == 1, "진입 좌표");

        // 2) 같은 Region 안 좌표 변경 — 전이가 아니다
        mark = rt.World.EventSeq;
        LivAy.World.Kernel.WorldModel.EntityPlacement.Place(rt.World, rt.Events, id,
            "main", new GridPos(2, 2));
        Eq(0, Since(mark).Count, "같은 Region 재배치는 전이 이벤트 없음");

        // 3) 다른 Region으로 — EXITED 다음 ENTERED
        mark = rt.World.EventSeq;
        LivAy.World.Kernel.WorldModel.EntityPlacement.Place(rt.World, rt.Events, id,
            "annex", new GridPos(3, 4));
        var moved = Since(mark);
        Eq(2, moved.Count, "전이는 이벤트 2건");
        Eq(LivAy.World.Kernel.Events.CoreEvents.RegionExited, moved[0].Type, "먼저 REGION_EXITED");
        Eq("main", moved[0].GetData("regionId"), "떠난 regionId");
        Eq(LivAy.World.Kernel.Events.CoreEvents.RegionEntered, moved[1].Type, "다음 REGION_ENTERED");
        Eq("annex", moved[1].GetData("regionId"), "들어온 regionId");
        Eq("annex", rt.World.Components.Store<GridPosition>().Get(id).RegionId, "상태도 갱신된다");

        // 4) Story 필터가 이 이벤트를 통과시킨다 (계약 연결 확인)
        Eq(LivAy.World.Plugin.StoryAdapter.SceneApplier.Classify(
               LivAy.World.Kernel.Events.CoreEvents.RegionEntered),
           LivAy.World.Plugin.StoryAdapter.SceneApplier.Classify("REGION_ENTERED"),
           "상수와 필터 문자열이 같다");
    }

    /// <summary>
    /// EventLog는 WorldEvent 인스턴스를 재사용한다 (KR-2 — 핫패스 할당 0).
    /// 재사용은 조용한 오염을 만들 수 있으므로 세 가지를 못박는다:
    /// 발행 순서, 용량 초과 시 오래된 것 탈락, <b>재사용 슬롯에 옛 payload 잔존 없음</b>.
    /// </summary>
    private static void EventLogRecycling()
    {
        const int Capacity = 1024;   // WorldState가 만드는 EventLog 용량
        var rt = VerifySlice.CreateSliceRuntime();

        // payload가 있는 이벤트를 먼저 흘려 둔다 — 이 슬롯들이 나중에 재사용된다
        rt.Events.EmitWithData("TEST_DATA", null, ("k", "v"));
        rt.Events.Emit("TEST_POS", null, 7, 9);
        Eq(2, rt.World.Events.Count, "초기 2건");
        var withPos = rt.World.Events.All().Single(e => e.Type == "TEST_POS");
        True(withPos.HasPos && withPos.X == 7 && withPos.Y == 9, "좌표가 정수 필드에 실린다");
        Eq("v", rt.World.Events.All().Single(e => e.Type == "TEST_DATA").GetData("k"), "data 조회");

        // 링을 한 바퀴 넘긴다 — payload 없는 이벤트로만 채운다
        var firstLap = new List<Events.WorldEvent>();
        for (int i = 0; i < Capacity; i++)
        {
            rt.Events.Emit("TEST_PLAIN", null);
            if (i >= Capacity - 8) firstLap.Add(rt.World.Events.All().Last());
        }

        var all = rt.World.Events.All().ToList();
        Eq(Capacity, all.Count, "용량을 넘지 않는다");
        Eq(Capacity, all.Count(e => e.Type == "TEST_PLAIN"), "앞선 2건은 밀려났다");
        for (int i = 1; i < all.Count; i++)
            True(all[i - 1].Seq < all[i].Seq, $"발행 순서 유지 (idx {i})");

        // 핵심: 재사용된 슬롯에 옛 좌표·data가 남아 있지 않다
        True(all.All(e => !e.HasPos), "재사용 슬롯에 좌표 잔존 없음");
        True(all.All(e => e.GetData("k") == null), "재사용 슬롯에 data 잔존 없음");

        // 재사용이 실제로 일어나는지 — 인스턴스 동일성으로 확인한다.
        // 이게 없으면 위 검사들은 풀링이 없어도 통과한다.
        for (int i = 0; i < Capacity; i++)
            rt.Events.Emit("TEST_LAP2", null);
        var secondLap = rt.World.Events.All().ToList();
        int reused = secondLap.Count(e => firstLap.Any(f => ReferenceEquals(e, f)));
        Eq(firstLap.Count, reused, "직전 바퀴의 인스턴스가 재사용된다");
    }

    /// <summary>
    /// LifetimeSystem: 남은 수명이 0이 된 Entity를 제거한다.
    ///
    /// Command는 Tick 시작에 실행되고 System은 그 뒤에 도므로, spawn과 같은 Tick부터
    /// 수명을 센다 — 즉 <c>RemainingTicks = N</c>은 "이 Entity가 살아 있을 Tick 수 N"이다.
    /// 이 경계를 테스트가 고정한다.
    /// </summary>
    private static void LifetimeExpiry()
    {
        var scope = new ExecScope(new ActorRef(ActorKind.Test, "t"), "trace-t");

        EntityId Spawn(Bootstrap.KernelRuntime rt, string id, int x, int? life)
        {
            var payload = new SpawnEntityPayload { RegionId = "main", Pos = new GridPos(x, 0) };
            if (life.HasValue)
                payload.Components.Add(new Lifetime { RemainingTicks = life.Value });
            rt.Simulator.Submit(new CommandEnvelope
            {
                CommandId = id, Type = CoreCommands.SpawnEntity,
                Source = scope.Actor, Payload = payload,
            }, scope);
            return default;   // 실제 EntityId는 RunTick 후 LastTickResults에서 얻는다
        }

        ulong RunOnce()
        {
            var rt = VerifySlice.CreateSliceRuntime();
            Spawn(rt, "a", 0, 3);      // 3틱 생존
            Spawn(rt, "b", 1, 1);      // 이번 틱에 만료
            Spawn(rt, "c", 2, null);   // 대조군 — Lifetime 없음
            Spawn(rt, "d", 3, 0);      // 0으로 spawn — 감소 없이 즉시 만료 (언더플로 금지)
            rt.Simulator.RunTick();

            // b·d는 이번 Tick에 사라지고 a·c만 남는다
            Eq(2, rt.World.Entities.AliveCount, "tick 1 alive");

            // 동시 만료 시 Event는 EntityId 오름차순
            var destroyed = rt.World.Events.All()
                .Where(e => e.Type == LivAy.World.Kernel.Events.CoreEvents.EntityDestroyed && e.Tick == 1)
                .Select(e => e.Source!.Value.Index).ToList();
            Eq(2, destroyed.Count, "tick 1 destroyed events");
            True(destroyed[0] < destroyed[1], $"destroy order ascending: {string.Join(",", destroyed)}");

            rt.Simulator.RunTick();                      // a: 2 → 1
            Eq(2, rt.World.Entities.AliveCount, "tick 2 alive");
            rt.Simulator.RunTick();                      // a: 1 → 0, 제거
            Eq(1, rt.World.Entities.AliveCount, "tick 3 alive — c만 남는다");

            // Lifetime 없는 Entity는 영향받지 않는다
            rt.Simulator.RunTicks(10);
            Eq(1, rt.World.Entities.AliveCount, "no-Lifetime entity survives");

            return rt.World.ComputeStateHash();
        }

        Eq(RunOnce(), RunOnce(), "same input same hash");
    }

    /// <summary>
    /// 같은 WorldSpec JSON이 Headless(System.Text.Json)와 Unity(Newtonsoft)에서
    /// 같은 월드가 되는지 확인한다. 조립 코드는 Kernel 하나뿐이므로 남은 위험은
    /// <b>파싱 단계의 해석 차이</b>다 — 스키마가 seed를 정수와 문자열 둘 다 허용하는
    /// 만큼 실재하는 위험이며, 어긋나면 성공 기준 1이 조용히 깨진다.
    ///
    /// Unity 파서는 UnityEngine에 의존하지 않아 소스 링크만으로 여기서 실행된다.
    /// </summary>
    private static void WorldSpecParserParity()
    {
        string fixture = File.ReadAllText(Path.Combine(FindRepoRoot(),
            "tests/LivAy.World.Fixtures/agent/village-guard.world.json"));
        string authored = File.ReadAllText(Path.Combine(FindRepoRoot(),
            "tests/LivAy.World.Fixtures/world/authored-village.world.json"));
        // Unity V-4 측정용 (StreamingAssets로 복사된다). 측정 픽스처가 조용히
        // 깨지면 측정 자체가 무의미해지므로 대조에 포함한다.
        string perf1k = File.ReadAllText(Path.Combine(FindRepoRoot(),
            "tests/LivAy.World.Fixtures/world/perf-1k.world.json"));

        // ExpectedSeed는 "양쪽이 똑같이 틀려도 통과"를 막는다 — 동등성만으로는 부족하다.
        var cases = new (string Name, string Json, ulong ExpectedSeed)[]
        {
            ("픽스처", fixture, 1234UL),
            ("저작 픽스처 — 엔티티 3개", authored, 4242UL),
            ("V-4 측정 픽스처 — 엔티티 1,000개", perf1k, 20260812UL),
            ("entity 최소 형태 (Component 전부 생략)",
             "{\"worldId\":\"w\",\"seed\":5,\"regions\":[{\"id\":\"r\",\"width\":8,\"height\":8}]," +
             "\"entities\":[{\"regionId\":\"r\",\"pos\":{\"x\":1,\"y\":2}}]}", 5UL),
            ("entity speed 0·빈 tags — 0과 미지정을 구별해야 한다",
             "{\"worldId\":\"w\",\"seed\":5,\"regions\":[{\"id\":\"r\",\"width\":8,\"height\":8}]," +
             "\"entities\":[{\"regionId\":\"r\",\"pos\":{\"x\":1,\"y\":2},\"speed\":0," +
             "\"tags\":[],\"lifetime\":0}]}", 5UL),
            ("seed 정수",
             "{\"worldId\":\"w\",\"seed\":1234,\"regions\":[{\"id\":\"r\",\"width\":8,\"height\":8}]}", 1234UL),
            ("seed 문자열 (스키마 허용)",
             "{\"worldId\":\"w\",\"seed\":\"1234\",\"regions\":[{\"id\":\"r\",\"width\":8,\"height\":8}]}", 1234UL),
            ("seed ulong 상한 — double 경유 시 정밀도가 깨진다",
             "{\"worldId\":\"w\",\"seed\":\"18446744073709551615\"," +
             "\"regions\":[{\"id\":\"r\",\"width\":8,\"height\":8}]}", ulong.MaxValue),
            ("blocked 생략",
             "{\"worldId\":\"w\",\"seed\":1,\"regions\":[{\"id\":\"r\",\"width\":8,\"height\":8}]}", 1UL),
            ("spatialMode 생략",
             "{\"worldId\":\"w\",\"seed\":1,\"regions\":[{\"id\":\"r\",\"width\":4,\"height\":4," +
             "\"blocked\":[[0,0],[3,3]]}]}", 1UL),
            // 서술은 StateHash에 들어가지 않으므로 아래 해시 대조가 잡아 주지 않는다.
            // 한국어를 쓰는 것도 일부러다 — 두 파서는 라이브러리가 달라(System.Text.Json
            // vs Newtonsoft) 비ASCII 처리가 갈릴 수 있는데, 해시가 침묵하는 필드에서
            // 갈리면 아무도 모른다.
            ("region 서술 — 해시에 없는 필드",
             "{\"worldId\":\"w\",\"seed\":7,\"regions\":[" +
             "{\"id\":\"hall\",\"description\":\"왕궁의 알현실\",\"width\":8,\"height\":8}," +
             "{\"id\":\"cottage\",\"width\":4,\"height\":4}]}", 7UL),
            // 등장 지점은 **해시에 들어간다** — 서술과 달리 라벨이 아니라 배치 결과를
            // 정하는 값이다. 순서도 의미를 가지므로(선언 순 배정) 정렬하지 않는다.
            ("spawnPoints — 순서가 의미를 갖는다",
             "{\"worldId\":\"w\",\"seed\":3,\"regions\":[{\"id\":\"r\",\"width\":8,\"height\":8," +
             "\"spawnPoints\":[{\"x\":5,\"y\":1},{\"x\":1,\"y\":5}]}]}", 3UL),
            ("globals·다중 region",
             "{\"worldId\":\"w\",\"seed\":9,\"spatialMode\":\"grid2d\"," +
             "\"regions\":[{\"id\":\"b\",\"width\":4,\"height\":4},{\"id\":\"a\",\"width\":6,\"height\":6}]," +
             "\"globals\":{\"story.flag.intro\":\"true\",\"story.progress.ch1\":\"3\"}}", 9UL),
        };

        foreach (var (name, json, expectedSeed) in cases)
        {
            var headless = WorldSpecLoader.Parse(json);
            var unity = LivAy.World.View.Unity2D.WorldSpecLoader.Parse(json);

            Eq(expectedSeed, headless.Seed, $"[{name}] headless seed 절대값");
            Eq(expectedSeed, unity.Seed, $"[{name}] unity seed 절대값");
            Eq(headless.WorldId, unity.WorldId, $"[{name}] worldId");
            Eq(headless.Mode, unity.Mode, $"[{name}] spatialMode");
            Eq(headless.Regions.Count, unity.Regions.Count, $"[{name}] region count");
            Eq(headless.Globals.Count, unity.Globals.Count, $"[{name}] globals count");
            Eq(headless.Entities.Count, unity.Entities.Count, $"[{name}] entity count");
            for (int i = 0; i < headless.Entities.Count; i++)
            {
                var h = headless.Entities[i];
                var u = unity.Entities[i];
                Eq(h.RegionId, u.RegionId, $"[{name}] entities[{i}].regionId");
                Eq(h.Pos, u.Pos, $"[{name}] entities[{i}].pos");
                Eq(h.Asset, u.Asset, $"[{name}] entities[{i}].asset");
                // 0과 미지정은 다른 뜻이다 — null 여부까지 일치해야 한다
                Eq(h.Speed, u.Speed, $"[{name}] entities[{i}].speed");
                Eq(h.Lifetime, u.Lifetime, $"[{name}] entities[{i}].lifetime");
                Eq(h.Tags?.Count, u.Tags?.Count, $"[{name}] entities[{i}].tags");
            }

            // 서술은 **해시에 들어가지 않는다**(저작 시점 라벨 — Region.Description 참고).
            // 그래서 아래 해시 대조가 이 필드를 봐 주지 않는다 — 여기서 직접 본다.
            for (int i = 0; i < headless.Regions.Count; i++)
            {
                Eq(headless.Regions[i].Description, unity.Regions[i].Description,
                    $"[{name}] regions[{i}].description");
                Eq(string.Join(";", headless.Regions[i].SpawnPoints),
                    string.Join(";", unity.Regions[i].SpawnPoints),
                    $"[{name}] regions[{i}].spawnPoints (순서 포함)");
            }

            // 나머지 필드의 최종 판정은 State Hash다. **해시에 기여하는 것만** 여기서
            // 드러난다 — 새 필드를 해시 밖에 두면 위처럼 따로 대조해야 한다.
            Eq(headless.Build().World.ComputeStateHash(),
               unity.Build().World.ComputeStateHash(),
               $"[{name}] state hash");
        }
    }

    /// <summary>
    /// WorldSpec의 초기 Entity: 선언 순서대로 생성되고(EntityId 결정적), Component가
    /// 지정한 것만 붙고, 잘못된 좌표는 몇 번째 항목인지와 함께 거절된다.
    ///
    /// Command를 거치지 않는다는 점도 확인한다 — 초기 상태를 Command Log에 넣으면
    /// Replay가 스냅샷의 엔티티 위에 같은 엔티티를 또 만든다 (성공 기준 6).
    /// </summary>
    private static void WorldSpecEntities()
    {
        string json = File.ReadAllText(Path.Combine(FindRepoRoot(),
            "tests/LivAy.World.Fixtures/world/authored-village.world.json"));
        var rt = WorldSpecLoader.Parse(json).Build();

        Eq(3, rt.World.Entities.AliveCount, "entity count");
        Eq(0, rt.Bus.ExecutedLog.Count, "초기 Entity는 Command Log에 남지 않는다");

        // 선언 순서 = EntityId 순서
        var ids = rt.World.Components.Store<GridPosition>().Ordered().Select(kv => kv.Key).ToList();
        Eq(3, ids.Count, "positioned entities");
        var first = rt.World.Components.Store<GridPosition>();
        Eq(new GridPos(2, 2), first.Get(ids[0]).Value, "entities[0] 위치");
        Eq(new GridPos(3, 6), first.Get(ids[1]).Value, "entities[1] 위치");
        Eq(new GridPos(20, 20), first.Get(ids[2]).Value, "entities[2] 위치");

        // 지정한 Component만 붙는다 — prop은 speed가 없으므로 Movement가 없다
        Eq(700, rt.World.Components.Store<Movement>().Get(ids[1]).MilliTilesPerTick, "guard speed");
        True(!rt.World.Components.Store<Movement>().TryGet(ids[2], out _), "prop에는 Movement 없음");
        Eq("prop.crate_01", rt.World.Components.Store<VisualRef>().Get(ids[2]).AssetId, "prop asset");
        Eq(2, rt.World.Components.Store<Tags>().Get(ids[0]).Values.Count, "civilian tags");
        True(!rt.World.Components.Store<Lifetime>().TryGet(ids[0], out _), "lifetime 미지정 → 없음");
        Eq("false", rt.World.Globals["story.flag.intro_seen"], "globals");

        // 같은 Spec은 같은 해시
        Eq(rt.World.ComputeStateHash(), WorldSpecLoader.Parse(json).Build().World.ComputeStateHash(),
            "same spec same hash");

        // 잘못된 Entity는 인덱스와 함께 거절된다
        void Rejected(string label, EntitySpec bad, string mustContain)
        {
            var spec = new WorldSpec { WorldId = "w", Seed = 1 };
            spec.Regions.Add(new RegionSpec
            {
                Id = "r", Width = 4, Height = 4,
                Blocked = { new GridPos(1, 1) },
            });
            spec.Entities.Add(new EntitySpec { RegionId = "r", Pos = new GridPos(0, 0) });
            spec.Entities.Add(bad);
            try
            {
                spec.Build();
                throw new Exception($"{label} must throw");
            }
            catch (ArgumentException e)
            {
                True(e.Message.Contains("entities[1]") && e.Message.Contains(mustContain),
                    $"{label}: {e.Message}");
            }
        }

        Rejected("범위 밖", new EntitySpec { RegionId = "r", Pos = new GridPos(9, 0) }, "범위 밖");
        Rejected("차단 타일", new EntitySpec { RegionId = "r", Pos = new GridPos(1, 1) }, "차단");
        Rejected("없는 region", new EntitySpec { RegionId = "nope", Pos = new GridPos(0, 0) }, "region");
    }

    /// <summary>크기를 id에서 파생시켜, 순서를 뒤집어도 (id, 크기) 짝이 유지되게 한다.</summary>
    private static WorldSpec TwoRegionSpec(params string[] ids)
    {
        var spec = new WorldSpec { WorldId = "two", Seed = 7 };
        foreach (var id in ids)
            spec.Regions.Add(new RegionSpec { Id = id, Width = 4 + id.Length, Height = 4 });
        return spec;
    }

    // ── Plugin SDK (성공 기준 5, 설계서 §6.3) ──

    private static LivAy.World.Kernel.Bootstrap.KernelRuntime PluginRuntime()
    {
        var rt = VerifySlice.CreateSliceRuntime();
        rt.LoadPlugins(new LivAy.World.Plugin.Interaction.InteractionPlugin());
        return rt;
    }

    private static void PluginInstall()
    {
        var rt = PluginRuntime();
        var scope = new ExecScope(new ActorRef(ActorKind.Test, "t"), "trace-plugin");

        // Component·Command·Validator·System이 모두 등록됐다
        True(rt.World.Components.HasSchema("Interactable"), "component 등록");
        True(rt.Registry.Resolve("interaction.interact") != null, "command 등록");
        Eq(1, rt.Plugins.Loaded.Count, "manifest 기록");

        // 액터와 상호작용 대상 배치 (거리 1)
        var actor = rt.Bus.Execute(SpawnAt(scope, "pa", 4, 4), scope).CreatedEntities[0];
        var target = rt.Bus.Execute(SpawnAt(scope, "pt", 5, 4), scope).CreatedEntities[0];
        rt.World.Components.Store<LivAy.World.Plugin.Interaction.Interactable>()
            .Set(target, new LivAy.World.Plugin.Interaction.Interactable
            {
                InteractionId = "door", Radius = 1, CooldownTicks = 3,
            });

        CommandResult Interact() => rt.Bus.Execute(new CommandEnvelope
        {
            CommandId = "i1",
            Type = "interaction.interact",
            Source = scope.Actor,
            Payload = new LivAy.World.Plugin.Interaction.InteractPayload
            {
                Actor = actor, Target = target,
            },
        }, scope);

        Eq(CommandStatus.Success, Interact().Status, "상호작용 성공");
        Eq("INTERACTION_ON_COOLDOWN", Interact().ErrorCode, "쿨다운 중 거절");

        // Plugin System이 쿨다운을 감소시킨다 (Core System 이후 실행)
        rt.Simulator.RunTicks(3);
        Eq(CommandStatus.Success, Interact().Status, "쿨다운 경과 후 재상호작용");

        // 거리 초과
        var far = rt.Bus.Execute(SpawnAt(scope, "pf", 20, 20), scope).CreatedEntities[0];
        var result = rt.Bus.Execute(new CommandEnvelope
        {
            CommandId = "i2", Type = "interaction.interact", Source = scope.Actor,
            Payload = new LivAy.World.Plugin.Interaction.InteractPayload
            {
                Actor = far, Target = target,
            },
        }, scope);
        Eq("INTERACTION_OUT_OF_RANGE", result.ErrorCode, "거리 초과 거절");

        // Plugin Validator가 Core Validation에 참여한다
        rt.World.Components.Store<GridPosition>().Get(target).Value = new GridPos(10, 8); // 차단 셀
        var report = rt.Validation.Run(rt.World,
            LivAy.World.Kernel.Validation.ValidationScope.World);
        True(report.Issues.Exists(i => i.ValidatorId == "interaction.placement"),
            "plugin validator 참여");
    }

    private static CommandEnvelope SpawnAt(ExecScope scope, string id, int x, int y) => new()
    {
        CommandId = id,
        Type = CoreCommands.SpawnEntity,
        Source = scope.Actor,
        Payload = new SpawnEntityPayload { RegionId = "main", Pos = new GridPos(x, y) },
    };

    private sealed class BadPlugin : LivAy.World.Kernel.Plugins.IWorldPlugin
    {
        public LivAy.World.Kernel.Plugins.PluginManifest Manifest { get; }
        private readonly Action<LivAy.World.Kernel.Plugins.IPluginRegistrar> _register;

        public BadPlugin(LivAy.World.Kernel.Plugins.PluginManifest manifest,
            Action<LivAy.World.Kernel.Plugins.IPluginRegistrar> register)
        {
            Manifest = manifest;
            _register = register;
        }

        public void Register(LivAy.World.Kernel.Plugins.IPluginRegistrar r) => _register(r);
    }

    private static void PluginManifestGates()
    {
        string Load(LivAy.World.Kernel.Plugins.PluginManifest manifest,
            Action<LivAy.World.Kernel.Plugins.IPluginRegistrar>? register = null)
        {
            var rt = VerifySlice.CreateSliceRuntime();
            try
            {
                rt.LoadPlugins(new BadPlugin(manifest, register ?? (_ => { })));
                return "(no error)";
            }
            catch (LivAy.World.Kernel.Plugins.PluginLoadError e)
            {
                return e.Code;
            }
        }

        var grid2d = LivAy.World.Kernel.WorldModel.SpatialMode.Grid2D;
        var grid3d = LivAy.World.Kernel.WorldModel.SpatialMode.Grid3D;

        // 3D 전용 Plugin을 grid2d 월드에 설치 → 차단
        Eq("PLUGIN_SPATIAL_MODE_UNSUPPORTED", Load(new LivAy.World.Kernel.Plugins.PluginManifest
        {
            Id = "only3d", SupportedSpatialModes = { grid3d },
        }), "차원 비호환 차단");

        // 네트워크 권한 요청 → 차단 (D-10)
        Eq("PLUGIN_PERMISSION_DENIED", Load(new LivAy.World.Kernel.Plugins.PluginManifest
        {
            Id = "netty", SupportedSpatialModes = { grid2d },
            Permissions = { LivAy.World.Kernel.Plugins.PluginPermission.ExternalNetwork },
        }), "external.network 차단");

        // id 형식 위반
        Eq("PLUGIN_MANIFEST_INVALID", Load(new LivAy.World.Kernel.Plugins.PluginManifest
        {
            Id = "Bad-Id", SupportedSpatialModes = { grid2d },
        }), "id 형식 검증");

        // 프리픽스 없는 Command 등록 → 차단
        Eq("PLUGIN_NAMESPACE_VIOLATION", Load(new LivAy.World.Kernel.Plugins.PluginManifest
        {
            Id = "sneaky", SupportedSpatialModes = { grid2d },
            Permissions = { LivAy.World.Kernel.Plugins.PluginPermission.WorldWrite },
        }, r => r.AddCommand(new CommandDescriptor("spawn_entity", (_, _) => null, (_, _, _) => { }))),
            "네임스페이스 위반 차단");

        // 권한 없이 Component 등록 → 차단
        Eq("PLUGIN_PERMISSION_DENIED", Load(new LivAy.World.Kernel.Plugins.PluginManifest
        {
            Id = "nowrite", SupportedSpatialModes = { grid2d },
        }, r => r.AddComponent<LivAy.World.Plugin.Interaction.Interactable>()),
            "권한 없는 등록 차단");
    }

    private static void PluginSurvivesCommit()
    {
        // Staging·승격 런타임이 재조립되어도 Plugin 등록이 유지되어야 한다
        var host = new LivAy.World.Kernel.Transactions.WorldHost(
            VerifySlice.CreateSliceRuntime(),
            new LivAy.World.Plugin.Interaction.InteractionPlugin());
        var agent = AgentScope();

        host.EnterEditMode();
        var tx = host.Begin().Tx!;
        True(tx.Staging.Registry.Resolve("interaction.interact") != null,
            "staging에 plugin command 존재");
        True(tx.Staging.World.Components.HasSchema("Interactable"),
            "staging에 plugin component 존재");

        var spawn = tx.Staging.Bus.Execute(SpawnCmd("ps", 6, 6), agent);
        tx.Staging.World.Components.Store<LivAy.World.Plugin.Interaction.Interactable>()
            .Set(spawn.CreatedEntities[0],
                new LivAy.World.Plugin.Interaction.Interactable { InteractionId = "chest" });

        var commit = host.Commit(tx);
        True(commit.Committed, $"commit: {commit.ErrorCode}");

        True(host.Live.Registry.Resolve("interaction.interact") != null,
            "승격 후 plugin command 유지");
        True(host.Live.World.Components.Store<LivAy.World.Plugin.Interaction.Interactable>()
            .Has(spawn.CreatedEntities[0]), "승격 후 plugin component 데이터 유지");
        Eq(1, host.Live.Plugins.Loaded.Count, "승격 후 manifest 유지");
    }

    /// <summary>
    /// 등록 호출을 받아 적는 <see cref="IPluginRegistrar"/>. Plugin이 <b>실제로 무엇을
    /// 등록하는지</b>를 커널을 고치지 않고 관측한다 — <c>CommandRegistry</c>·
    /// <c>Simulator</c>에는 열거 API가 없고, 게이트 하나 때문에 커널 표면을 넓히지 않는다.
    /// </summary>
    private sealed class RecordingRegistrar : LivAy.World.Kernel.Plugins.IPluginRegistrar
    {
        private readonly LivAy.World.Kernel.WorldModel.WorldState _world =
            KernelBootstrap.CreateCoreWorld(new WorldMeta { WorldId = "gate", Seed = 1 });

        public RecordingRegistrar(string pluginId) => PluginId = pluginId;

        public string PluginId { get; }
        public List<string> Components { get; } = new();
        public List<string> Systems { get; } = new();
        public List<string> Commands { get; } = new();

        public void AddComponent<T>() where T : class, IComponent =>
            Components.Add(((ComponentSchemaAttribute)Attribute.GetCustomAttribute(
                typeof(T), typeof(ComponentSchemaAttribute))!).Name);

        public void AddSystem(LivAy.World.Kernel.Simulation.ISystem system) =>
            Systems.Add(system.Id);

        public void AddCommand(CommandDescriptor descriptor) => Commands.Add(descriptor.Type);

        public void AddValidator(LivAy.World.Kernel.Validation.IValidator validator) { }

        public LivAy.World.Kernel.Rng.RngStream GetRngStream() =>
            _world.Rng.GetStream($"plugin.{PluginId}");

        public LivAy.World.Kernel.Plugins.IPluginState State =>
            throw new NotSupportedException("게이트는 상태를 쓰지 않는다");
    }

    /// <summary>
    /// D-08: plugin.json이 정본, 코드가 이를 따른다.
    ///
    /// <b>전에는 Interaction 하나만, 그것도 id·version·modes·permissions만 봤다.</b>
    /// 정작 자주 바뀌는 것은 commands·components·systems·events 목록인데 아무도 보지
    /// 않아서, Plugin에 무엇을 더해도 정본이 조용히 뒤처졌다.
    /// </summary>
    private static void PluginManifestMatchesJson()
    {
        foreach (var (dir, plugin) in new (string, LivAy.World.Kernel.Plugins.IWorldPlugin)[]
        {
            ("plugins/LivAy.World.Plugin.Interaction",
                new LivAy.World.Plugin.Interaction.InteractionPlugin()),
            ("plugins/LivAy.World.Plugin.StoryAdapter",
                new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin()),
            ("plugins/LivAy.World.Plugin.Village", new LivAy.World.Plugin.Village.VillagePlugin()),
            ("plugins/LivAy.World.Plugin.Town", new LivAy.World.Plugin.Town.TownPlugin()),
            ("plugins/LivAy.World.Plugin.EntityAgent",
                new LivAy.World.Plugin.EntityAgent.EntityAgentPlugin()),
        })
        {
            var json = (System.Text.Json.Nodes.JsonObject)System.Text.Json.Nodes.JsonNode.Parse(
                File.ReadAllBytes(Path.Combine(FindRepoRoot(), dir, "plugin.json")))!;
            var code = plugin.Manifest;
            string who = code.Id;

            Eq((string)json["id"]!, code.Id, "id");
            Eq((string)json["version"]!, code.Version, $"{who}: version");
            Eq((string)json["runtimeVersion"]!, code.RuntimeVersion, $"{who}: runtimeVersion");

            HashSet<string> Arr(string key) =>
                ((System.Text.Json.Nodes.JsonArray)json[key]!).Select(n => (string)n!).ToHashSet();

            var jsonModes = Arr("supportedSpatialModes");
            var codeModes = code.SupportedSpatialModes
                .Select(m => m.ToString().ToLowerInvariant()).ToHashSet();
            True(jsonModes.SetEquals(codeModes),
                $"{who}: spatialModes json[{string.Join(",", jsonModes)}] vs code[{string.Join(",", codeModes)}]");

            var jsonPerms = Arr("permissions")
                .Select(v => v.Replace(".", "")).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var codePerms = code.Permissions.Select(p => p.ToString())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            True(jsonPerms.SetEquals(codePerms),
                $"{who}: permissions json[{string.Join(",", jsonPerms)}] vs code[{string.Join(",", codePerms)}]");

            // 여기부터가 새로 보는 것 — 실제 등록 호출과 대조한다
            var recorded = new RecordingRegistrar(code.Id);
            plugin.Register(recorded);

            foreach (var (key, actual, label) in new (string, List<string>, string)[]
            {
                ("components", recorded.Components, "Component"),
                ("systems", recorded.Systems, "System"),
                ("commands", recorded.Commands, "Command"),
            })
            {
                var declared = Arr(key);
                var registered = actual.ToHashSet();
                True(declared.SetEquals(registered),
                    $"{who}: {label} — json에만[{string.Join(",", declared.Except(registered))}] " +
                    $"코드에만[{string.Join(",", registered.Except(declared))}]");
            }
        }
    }

    // ── Save / Replay (설계서 §6.2, 성공 기준 6) ──

    /// <summary>
    /// Command Log는 발행 시점의 값을 보존해야 한다. spawn payload의 Component
    /// 인스턴스를 그대로 엔티티에 붙이면 이후 System이 그것을 변형해 로그가
    /// 사후에 바뀌고, Replay가 다른 초기 상태에서 출발한다.
    /// </summary>
    private static void CommandLogImmutability()
    {
        var rt = VerifySlice.CreateSliceRuntime();
        var scope = new ExecScope(new ActorRef(ActorKind.Test, "t"), "trace-imm");

        var movement = new Movement { MilliTilesPerTick = 400 };
        var envelope = new CommandEnvelope
        {
            CommandId = "im1",
            Type = CoreCommands.SpawnEntity,
            Source = scope.Actor,
            Payload = new SpawnEntityPayload
            {
                RegionId = "main",
                Pos = new GridPos(1, 1),
                Components = { movement },
            },
        };
        var spawn = rt.Bus.Execute(envelope, scope);
        var entity = spawn.CreatedEntities[0];

        // 월드를 진행시켜 엔티티의 Movement를 변형한다
        rt.Bus.Execute(new CommandEnvelope
        {
            CommandId = "im2", Type = CoreCommands.MoveEntity, Source = scope.Actor,
            Payload = new MoveEntityPayload { Entity = entity, Target = new GridPos(8, 1) },
        }, scope);
        rt.Simulator.RunTicks(5);

        var live = rt.World.Components.Store<Movement>().Get(entity);
        True(live.HasTarget || live.AccumMilli != 0 || live.Target.X == 8,
            "월드 상태가 실제로 변형됐다");

        // 로그에 담긴 payload는 발행 시점 값 그대로여야 한다
        Eq(false, movement.HasTarget, "payload는 이동 목표를 갖지 않는다");
        Eq(0, movement.AccumMilli, "payload는 누적치를 갖지 않는다");
        True(!ReferenceEquals(live, movement), "월드 컴포넌트와 payload는 별개 인스턴스");
    }

    private static string TempSaveDir()
    {
        string dir = Path.Combine(Path.GetTempPath(),
            "livay-save-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static (string Dir, ulong FinalHash) WriteScenarioSave()
    {
        string text = File.ReadAllText(Path.Combine(FindRepoRoot(),
            "tests/LivAy.World.Fixtures/parity/basic.parity.txt"));
        var result = LivAy.World.Kernel.Parity.ParityScenario.Run(text);

        var hashes = new List<(long, ulong)>();
        foreach (var c in result.Checkpoints)
            hashes.Add((c.Tick, c.Hash));

        string dir = TempSaveDir();
        LivAy.World.View.Headless.Persistence.SaveStore.Write(
            dir, result.InitialWorld!, result.Runtime!.Bus.ExecutedLog, hashes);
        return (dir, result.FinalHash);
    }

    private static void SaveReplayRoundtrip()
    {
        var (dir, _) = WriteScenarioSave();
        try
        {
            // 디스크 레이아웃 (설계서 §6.2)
            True(File.Exists(Path.Combine(dir, "snapshots", "initial.snap.gz")), "snapshot 파일");
            True(Directory.GetFiles(Path.Combine(dir, "cmdlog"), "*.json").Length >= 1, "cmdlog 세그먼트");
            True(File.Exists(Path.Combine(dir, "hashes.jsonl")), "hashes.jsonl");

            // 헤더는 본문을 풀지 않고 읽힌다
            var (header, world) = LivAy.World.View.Headless.Persistence.SaveStore
                .ReadSnapshot(dir, "initial");
            Eq("parity_basic", header.WorldId, "헤더 worldId");
            Eq(world.ComputeStateHash().ToString("x16"), header.StateHash, "헤더 해시 일치");

            var report = LivAy.World.View.Headless.Persistence.SaveStore.Replay(dir);
            True(report.Match, $"replay 불일치: tick {report.DivergedAtTick}");
            Eq(3, report.CheckpointsCompared, "체크포인트 3개 대조");
            Eq(6, report.CommandsReplayed, "Command 6개 재생");
            Eq(70L, report.TicksReplayed, "70 tick 재생");
        }
        finally { Directory.Delete(dir, true); }
    }

    private static void SaveReplayTamperDetection()
    {
        var (dir, _) = WriteScenarioSave();
        try
        {
            // 첫 세그먼트의 move 목표를 변조한다 — 첫 체크포인트(tick 10)에서 드러나야 한다
            string segment = Path.Combine(dir, "cmdlog", "0000.json");
            string json = File.ReadAllText(segment);
            True(json.Contains("\"tx\":20"), "변조 대상 존재");
            File.WriteAllText(segment, json.Replace("\"tx\":20", "\"tx\":19"));

            var report = LivAy.World.View.Headless.Persistence.SaveStore.Replay(dir);
            True(!report.Match, "변조가 감지되어야 한다");
            Eq(10L, report.DivergedAtTick, "첫 발산 Tick");
            True(report.SuspectCommands.Count > 0, "발산 구간 Command 보고");
        }
        finally { Directory.Delete(dir, true); }
    }

    // ── Navigation / Runtime Validator (기획서 §6.8) ──

    private static void NavigationValidatorChecks()
    {
        // 12×12 월드를 세로벽으로 완전히 갈라 두 구역을 만든다 (왼쪽 5칸 폭, 오른쪽 6칸 폭)
        var rt = LivAy.World.Kernel.Bootstrap.KernelBootstrap.Create(
            new WorldMeta { WorldId = "nav", Seed = 1 });
        var region = new LivAy.World.Kernel.WorldModel.Region("main", 12, 12);
        for (int y = 0; y < 12; y++)
            region.SetBlocked(new GridPos(5, y), true);
        rt.World.Regions.Add("main", region);

        var scope = new ExecScope(new ActorRef(ActorKind.Test, "t"), "trace-nav");
        var big = rt.Bus.Execute(SpawnAt(scope, "n1", 8, 6), scope).CreatedEntities[0];   // 주 구역(오른쪽)
        var small = rt.Bus.Execute(SpawnAt(scope, "n2", 1, 6), scope).CreatedEntities[0]; // 고립(왼쪽)

        var report = rt.Validation.Run(rt.World,
            LivAy.World.Kernel.Validation.ValidationScope.Navigation);

        True(report.Passed, "Navigation 문제는 Warning이므로 Commit을 막지 않는다");

        var isolated = report.Issues.FindAll(i =>
            i.Code == LivAy.World.Kernel.Validation.NavigationValidator.IsolatedRegionCode);
        Eq(1, isolated.Count, "고립 구역 1건 보고");
        True(isolated[0].Message.Contains("60칸"), $"고립 구역 크기: {isolated[0].Message}");

        var unreachable = report.Issues.FindAll(i =>
            i.Code == LivAy.World.Kernel.Validation.NavigationValidator.UnreachableEntityCode);
        Eq(1, unreachable.Count, "도달 불가 엔티티 1건");
        Eq(small, unreachable[0].Entity, "작은 구역의 엔티티가 보고된다");
        True(!report.Issues.Exists(i => i.Entity == big), "주 구역 엔티티는 보고되지 않는다");

        // 벽을 하나 열면 두 구역이 이어져 경고가 사라진다
        region.SetBlocked(new GridPos(5, 6), false);
        var after = rt.Validation.Run(rt.World,
            LivAy.World.Kernel.Validation.ValidationScope.Navigation);
        Eq(0, after.Issues.Count, "연결 후 경고 없음");

        // 차단 셀 위 엔티티는 갇힘으로 보고 (검증 우회 주입)
        rt.World.Components.Store<GridPosition>().Get(big).Value = new GridPos(5, 0);
        var trapped = rt.Validation.Run(rt.World,
            LivAy.World.Kernel.Validation.ValidationScope.Navigation);
        True(trapped.Issues.Exists(i =>
            i.Code == LivAy.World.Kernel.Validation.NavigationValidator.TrappedEntityCode),
            "차단 셀 위 엔티티 보고");
    }

    private static void ValidationScopes()
    {
        var rt = VerifySlice.CreateSliceRuntime();
        var scope = new ExecScope(new ActorRef(ActorKind.Test, "t"), "trace-scope");
        rt.Bus.Execute(SpawnAt(scope, "s1", 2, 2), scope);

        // scope를 지정하면 해당 Validator만 돈다
        var navOnly = rt.Validation.Run(rt.World,
            LivAy.World.Kernel.Validation.ValidationScope.Navigation);
        True(!navOnly.Issues.Exists(i => i.ValidatorId == "world.grid_refs"),
            "Navigation scope에 World Validator가 섞이지 않는다");

        // 인자를 비우면 전체를 돈다
        Eq(3, rt.Validation.Validators.Count, "Core Validator 3종 등록");
        var all = rt.Validation.Run(rt.World);
        True(all.Passed, "정상 월드는 통과");

        // Runtime Validator는 활성 Entity 목표 초과를 경고한다 (Error 아님)
        var small = new LivAy.World.Kernel.Validation.ValidationService();
        small.Register(new LivAy.World.Kernel.Validation.RuntimeValidator(activeWarnThreshold: 0));
        var budget = small.Run(rt.World);
        True(budget.Passed, "예산 초과는 Warning — Commit을 막지 않는다");
        True(budget.Issues.Exists(i =>
            i.Code == LivAy.World.Kernel.Validation.RuntimeValidator.EntityBudgetCode),
            "예산 경고 보고");
    }

    // ── Story Adapter (성공 기준 4, 설계서 §10) ──

    /// <summary>
    /// 설정 자료(archive_narrative [5회차])의 장면을 <b>데이터로 두고 실제로 돌린다.</b>
    /// 목적은 기능 검증이 아니라 <b>서사가 이 커널 위에서 표현되는가</b>를 확인하는 것이다 —
    /// 표현되지 않는 것이 곧 공백이고, 그 공백은 아래 주석과 docs/설정_대비_런타임_분석.md에
    /// 기록한다.
    ///
    /// 장면: 크루세이드 무리가 남매(엘·로이)와 부모를 결박하고 창조자의 이름을 요구한다.
    /// 아버지가 이름을 말하고 살해당해 끌려간다.
    ///
    /// <b>ScenePayload 파서가 이 테스트에 있는 것 자체가 발견이다.</b> Kernel은 의존성 0,
    /// Plugin은 Kernel만 참조, Headless는 Plugin을 컴파일 타임에 참조하면 안 된다(성공 기준 5).
    /// 따라서 이 저장소에는 ScenePayload JSON을 읽을 수 있는 곳이 없다 — 앱 셸뿐이고
    /// 그것은 기획서 §18 #4 대기다.
    /// </summary>
    private static void NarrativeSceneH830512()
    {
        string root = FindRepoRoot();
        var rt = WorldSpecLoader.Load(Path.Combine(root,
            "tests/LivAy.World.Fixtures/story/h-830512.world.json"));
        rt.LoadPlugins(new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin());

        var scene = LoadScene(Path.Combine(root,
            "tests/LivAy.World.Fixtures/story/s01-the-name.scene.json"));
        var scope = new ExecScope(new ActorRef(ActorKind.Plugin, "app-shell"), "trace-narrative");

        long beforeSeq = rt.World.EventSeq;
        var applied = LivAy.World.Plugin.StoryAdapter.SceneApplier.ApplyScene(rt, scene, scope);
        True(applied.Applied && applied.ErrorCode == null,
            $"장면이 그대로 적용된다: {applied.ErrorCode} {string.Join(";", applied.Warnings)}");

        // ── 서사가 요구하는 상태 ──
        Eq(6, rt.World.Entities.AliveCount, "7인이 등장하고 아버지가 빠져 6인이 남는다");
        var narratives = rt.World.Components.Store<LivAy.World.Plugin.StoryAdapter.NarrativeState>();

        LivAy.World.Plugin.StoryAdapter.NarrativeState Of(string characterId)
        {
            foreach (var kv in narratives.Ordered())
                if (kv.Value.CharacterId == characterId)
                    return kv.Value;
            throw new Exception($"등장하지 않은 인물: {characterId}");
        }

        var el = Of("char_el");
        Eq(95, el.Sadness, "엘의 슬픔");
        Eq(60, el.Anger, "엘의 분노");
        Eq(80, el.Relations["char_captain"].Hostility, "엘의 우두머리에 대한 악의");
        Eq(0, el.Relations["char_captain"].Affection, "악의만 온 상대의 호의는 0에서 시작한다");
        Eq(100, el.Relations["char_father"].Affection, "엘의 아버지에 대한 호의");
        Eq(95, Of("char_roy").Relations["char_captain"].Hostility, "로이의 악의가 더 크다");
        Eq(100, Of("char_mother").Sadness, "어머니의 슬픔은 최대");

        Eq("true", rt.World.Globals["story.flag.name_revealed"], "이름이 알려졌다");
        Eq("1", rt.World.Globals["story.progress.name_revealed"], "사건 진행도");
        Eq("true", rt.World.Globals["story.flag.father_taken"], "아버지가 끌려갔다");

        // ── backend가 받게 될 이벤트 (event-filter.json 규칙) ──
        int passed = 0, blocked = 0;
        foreach (var e in rt.World.Events.All())
        {
            if (e.Seq <= beforeSeq) continue;
            if (LivAy.World.Plugin.StoryAdapter.SceneApplier.Classify(e.Type)
                == LivAy.World.Plugin.StoryAdapter.SceneApplier.EventDisposition.Pass) passed++;
            else blocked++;
        }
        True(passed >= 9, $"REGION_ENTERED 7 + story.* + ENTITY_DESTROYED가 backend로 나간다 (통과 {passed}, 차단 {blocked})");

        // ── 장면의 결말: 아버지가 월드에서 빠진다 ──
        // 떠나기 전에 마지막 감정이 기록되어야 한다 (exits는 stateDeltas 뒤에 적용된다).
        Eq(1, applied.ExitedCharacters.Count, "퇴장 1인");
        True(!narratives.Ordered().Any(kv => kv.Value.CharacterId == "char_father"),
            "아버지는 더 이상 월드에 없다");
        True(narratives.Ordered().Any(kv => kv.Value.CharacterId == "char_el"),
            "남매는 남는다");
        // backend가 이 사실을 받아야 다음 장면에 아버지를 다시 부르지 않는다
        True(rt.World.Events.All().Any(e => e.Seq > beforeSeq
                && e.Type == LivAy.World.Kernel.Events.CoreEvents.EntityDestroyed),
            "ENTITY_DESTROYED가 backend 통과 목록으로 나간다");
    }

    /// <summary>
    /// [6~7회차] — 헤븐·알현실·어머니의 방에서 <b>동시에</b> 일이 벌어지고, 어머니 방
    /// 장면은 순서가 핵심이다(노크 → 버팀 → 입실). 이 두 가지가 현재 계약으로 표현되는지
    /// 재는 것이 목적이다.
    ///
    /// 측정 결과는 docs/설정_대비_런타임_분석.md §6에 기록한다.
    /// </summary>
    private static void NarrativeMultiRegionH830512()
    {
        string root = FindRepoRoot();
        string dir = "tests/LivAy.World.Fixtures/story/";
        var rt = WorldSpecLoader.Load(Path.Combine(root, dir + "h-830512.world.json"));
        rt.LoadPlugins(new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin());
        var scope = new ExecScope(new ActorRef(ActorKind.Plugin, "app-shell"), "trace-narrative");

        void Play(string file)
        {
            var applied = LivAy.World.Plugin.StoryAdapter.SceneApplier.ApplyScene(
                rt, LoadScene(Path.Combine(root, dir + file)), scope);
            True(applied.Applied && applied.ErrorCode == null,
                $"{file}: {applied.ErrorCode} {string.Join(";", applied.Warnings)}");
        }

        string RegionOf(string characterId)
        {
            var narratives = rt.World.Components.Store<LivAy.World.Plugin.StoryAdapter.NarrativeState>();
            foreach (var kv in narratives.Ordered())
                if (kv.Value.CharacterId == characterId)
                    return rt.World.Components.Store<GridPosition>().Get(kv.Key).RegionId;
            return "(없음)";
        }

        Play("s01-the-name.scene.json");        // 오두막 — 아버지 퇴장
        long beforeMove = rt.World.EventSeq;
        Play("s02-audience.scene.json");        // 알현실 — 남매가 옮겨간다

        // G-3 측정: 지역 간 "이동"이 서사에서 무엇인가
        // 서사의 이동은 대개 끌려가거나 초대받는 것 — 경로탐색이 아니라 배치다.
        // 재배치만으로 표현되고 REGION_EXITED/ENTERED가 그대로 나간다.
        Eq("audience_hall", RegionOf("char_roy"), "로이가 알현실로 옮겨졌다");
        Eq("audience_hall", RegionOf("char_el"), "엘도 함께");
        var moves = rt.World.Events.All().Where(e => e.Seq > beforeMove).ToList();
        True(moves.Any(e => e.Type == LivAy.World.Kernel.Events.CoreEvents.RegionExited
                            && e.GetData("regionId") == "cottage"),
            "오두막을 떠난 사실이 발행된다");
        True(moves.Any(e => e.Type == LivAy.World.Kernel.Events.CoreEvents.RegionEntered
                            && e.GetData("regionId") == "audience_hall"),
            "알현실에 들어온 사실이 발행된다");

        Play("s03-mother-room.scene.json");     // 어머니의 방 — 감금
        // 다지역 동시 상태: 어머니와 남매가 서로 다른 곳에 있다
        Eq("mother_room", RegionOf("char_mother"), "어머니는 다른 방에 있다");
        Eq("audience_hall", RegionOf("char_roy"), "남매는 알현실에 그대로");

        // G-4 측정: 장면 안의 순서
        // 노크 → 버팀 → 입실을 s03/s04 두 장면으로 쪼개면 그대로 표현된다.
        long beforePontius = rt.World.EventSeq;
        Play("s04-mother-room-pontius.scene.json");
        Eq("mother_room", RegionOf("char_pontius"), "폰티우스가 방으로 들어온다");
        True(rt.World.Events.All().Any(e => e.Seq > beforePontius
                && e.Type == LivAy.World.Kernel.Events.CoreEvents.RegionEntered
                && e.GetData("regionId") == "mother_room"),
            "입실이 별도 사건으로 발행된다 — 순서는 장면 분할로 표현된다");
        Eq(100, ((LivAy.World.Plugin.StoryAdapter.NarrativeState)
                 FindNarrative(rt, "char_mother")).Anger, "어머니의 분노가 최고조");

        // G-6 측정: 퇴장한 인물의 재등장
        // 아버지는 s01에서 월드를 떠났다. 헤븐에 다시 등장시키면 새 엔티티가 되고
        // 이전 관계·감정은 남아 있지 않다 — World는 퇴장과 함께 잊는다.
        Play("s05-heaven.scene.json");
        Eq("heaven", RegionOf("char_father"), "스티브가 헤븐에 있다");
        var father = (LivAy.World.Plugin.StoryAdapter.NarrativeState)FindNarrative(rt, "char_father");
        Eq(80, father.Joy, "backend가 다시 실어 보낸 값은 반영된다");
        Eq(0, father.Relations.Count,
            "이전 관계는 남아 있지 않다 — 퇴장은 곧 망각이다 (G-6)");

        // 최종 배치 — 9인이 4개 지역에 흩어져 있다.
        // s01 7인(아버지 퇴장 → 6) + s02 왕 + s04 폰티우스 + s05 아버지 재등장(새 엔티티) = 9
        Eq(9, rt.World.Entities.AliveCount, "누적 등장 인물 수");
        Eq("heaven", RegionOf("char_father"), "헤븐");
        Eq("mother_room", RegionOf("char_mother"), "어머니의 방");
        Eq("audience_hall", RegionOf("char_el"), "알현실");
    }

    /// <summary>
    /// [12회차] — 도미너스가 세계에 개입(스마트폰 지급·기능 변경)하는 동안 서사는 계속
    /// 진행된다. <b>두 입력 경로가 한 세계에서 만나는지</b>를 재는 것이 목적이다.
    ///
    /// 창조자 경로 = Edit 모드 + Transaction + Staging (D-06)
    /// 서사 경로   = 앱 셸이 ScenePayload를 Command로 변환해 Live에 직접 발행
    ///
    /// 측정 결과는 docs/설정_대비_런타임_분석.md §7에 기록한다.
    /// </summary>
    private static void NarrativeCreatorVsStory()
    {
        string root = FindRepoRoot();
        string dir = "tests/LivAy.World.Fixtures/story/";
        var rt = WorldSpecLoader.Load(Path.Combine(root, dir + "h-830512.world.json"));
        var plugin = new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin();
        // WorldHost가 플러그인을 로드한다 — Commit 승격 시 재적용을 위해 소유해야 한다
        var host = new LivAy.World.Kernel.Transactions.WorldHost(rt, plugin);
        var shell = new ExecScope(new ActorRef(ActorKind.Plugin, "app-shell"), "trace-shell");
        var creator = new ExecScope(new ActorRef(ActorKind.AiAgent, "dominus"), "trace-creator");

        // 앱 셸의 정식 진입점 — WorldHost를 받는 오버로드가 모드를 검사한다
        LivAy.World.Plugin.StoryAdapter.SceneApplyResult Play(string file) =>
            LivAy.World.Plugin.StoryAdapter.SceneApplier.ApplyScene(
                host, LoadScene(Path.Combine(root, dir + file)), shell);

        string RegionOf(string characterId)
        {
            foreach (var kv in host.Live.World.Components
                         .Store<LivAy.World.Plugin.StoryAdapter.NarrativeState>().Ordered())
                if (kv.Value.CharacterId == characterId)
                    return host.Live.World.Components.Store<GridPosition>().Get(kv.Key).RegionId;
            return "(없음)";
        }

        Play("s01-the-name.scene.json");
        Eq("cottage", RegionOf("char_mother"), "어머니는 오두막에 있다");

        // ── 창조자가 개입한다: Edit 모드 → Staging에서 스마트폰 지급 ──
        host.EnterEditMode();
        var begin = host.Begin();
        True(begin.Ok, $"트랜잭션 시작: {begin.ErrorCode}");

        var phone = begin.Tx!.Staging.Bus.Execute(new CommandEnvelope
        {
            CommandId = "gift_phone",
            Type = CoreCommands.SpawnEntity,
            Source = creator.Actor,
            Payload = new SpawnEntityPayload
            {
                RegionId = "cottage", Pos = new GridPos(1, 1),
                Components =
                {
                    new VisualRef { AssetId = "item.smartphone" },
                    new Tags { Values = { "item", "phone" } },
                    // 소지 관계 — Ownership이 이 자리를 맡는다 (지금까지 소비자가 없던 컴포넌트)
                    new Ownership { OwnerType = "character", OwnerId = "char_el" },
                },
            },
        }, creator);
        Eq(CommandStatus.Success, phone.Status, $"스마트폰 지급: {phone.ErrorCode}");

        // ── 그 사이 서사가 들어오면? ──
        // 예전에는 그대로 Live에 적용됐고, Commit이 Live를 Staging 사본으로 통째 교체하면서
        // 사라졌다. 로그에는 남아 재생 시 커밋된 월드와 갈라졌다 (성공 기준 6 위반).
        var duringEdit = Play("s03-mother-room.scene.json");
        True(!duringEdit.Applied && duringEdit.ErrorCode == ErrorCodes.WorldInEditMode,
            "Edit 모드 중 장면은 거절된다 — 앱 셸이 큐잉해야 한다");
        Eq("cottage", RegionOf("char_mother"), "거절됐으므로 Live는 그대로다");

        var commit = host.Commit(begin.Tx!);
        True(commit.Committed, $"커밋: {commit.ErrorCode}");

        // ── 측정 ──
        var phones = host.Live.World.Components.Store<Ownership>().Ordered().ToList();
        Eq(1, phones.Count, "창조자의 변경은 살아남는다");
        Eq("char_el", phones[0].Value.OwnerId, "소지자가 기록된다");

        // ── 큐잉했던 장면을 Play 복귀 후 적용한다 — 이제 유실되지 않는다 ──
        var back = host.EnterPlayMode();
        True(back.Ok, $"Play 복귀: {back.ErrorCode}");
        var queued = Play("s03-mother-room.scene.json");
        True(queued.Applied, "큐잉했던 장면이 이제 적용된다");
        string motherAfter = RegionOf("char_mother");
        Eq("mother_room", motherAfter, "서사의 변경이 살아남는다");

        // Command Log와 월드 상태가 어긋나는지 — Replay 재현성(성공 기준 6)의 문제다.
        // 같은 Spec에서 새 월드를 만들어 로그를 그대로 재생하고 결과를 비교한다.
        var replay = WorldSpecLoader.Load(Path.Combine(root, dir + "h-830512.world.json"));
        replay.LoadPlugins(new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin());
        foreach (var cmd in host.Live.Bus.ExecutedLog)
            replay.Bus.Execute(cmd, shell);

        string ReplayRegionOf(string characterId)
        {
            foreach (var kv in replay.World.Components
                         .Store<LivAy.World.Plugin.StoryAdapter.NarrativeState>().Ordered())
                if (kv.Value.CharacterId == characterId)
                    return replay.World.Components.Store<GridPosition>().Get(kv.Key).RegionId;
            return "(없음)";
        }

        Eq(motherAfter, ReplayRegionOf("char_mother"),
            "Command Log 재생이 커밋된 월드와 일치한다 (성공 기준 6)");
    }

    /// <summary>
    /// [8회차] — 윤아가 엘의 몸 안에 있고 <b>둘이 각자 감정을 갖는다.</b> 서로 대화도 한다.
    ///
    /// 기존 수단으로는 표현되지 않았다: cast로 따로 등장시키면 몸이 둘이 되고,
    /// charLinks로 병합하면 하나가 되면서 한쪽 상태가 사라진다. 빙의는 둘 다 아니다.
    /// 그래서 cast에 hostCharacterId를 두었다 — 빙의한 인격은 자기 몸(GridPosition)이 없다.
    /// </summary>
    private static void NarrativePossession()
    {
        string root = FindRepoRoot();
        string dir = "tests/LivAy.World.Fixtures/story/";
        var rt = WorldSpecLoader.Load(Path.Combine(root, dir + "h-830512.world.json"));
        rt.LoadPlugins(new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin());
        var scope = new ExecScope(new ActorRef(ActorKind.Plugin, "app-shell"), "trace-possess");

        long before = rt.World.EventSeq;
        var applied = LivAy.World.Plugin.StoryAdapter.SceneApplier.ApplyScene(
            rt, LoadScene(Path.Combine(root, dir + "s06-possession.scene.json")), scope);
        True(applied.Applied && applied.ErrorCode == null,
            $"빙의 장면 적용: {applied.ErrorCode} {string.Join(";", applied.Warnings)}");

        EntityId Entity(string characterId)
        {
            foreach (var kv in rt.World.Components
                         .Store<LivAy.World.Plugin.StoryAdapter.NarrativeState>().Ordered())
                if (kv.Value.CharacterId == characterId)
                    return kv.Key;
            throw new Exception($"등장하지 않은 인물: {characterId}");
        }

        var el = Entity("char_el");
        var yuna = Entity("char_yuna");
        True(!el.Equals(yuna), "두 인격은 서로 다른 엔티티다 — 각자 감정을 갖는다");

        var narratives = rt.World.Components.Store<LivAy.World.Plugin.StoryAdapter.NarrativeState>();
        Eq(100, narratives.Get(el).Sadness, "엘의 슬픔");
        Eq(70, narratives.Get(yuna).Anger, "윤아의 분노는 따로 관리된다");
        Eq(85, narratives.Get(yuna).Relations["char_el"].Affection, "윤아가 엘에게 갖는 마음");

        // 몸은 하나다 — 빙의한 인격에는 GridPosition이 없다
        var positions = rt.World.Components.Store<GridPosition>();
        True(positions.Has(el), "엘은 몸이 있다");
        True(!positions.Has(yuna), "윤아는 몸이 없다 — 위치는 숙주의 것이다");
        Eq("char_el", rt.World.Components.Store<Ownership>().Get(yuna).OwnerId, "숙주가 기록된다");

        // 그 방에 있는 것은 숙주뿐이다 — backend가 받는 REGION_ENTERED도 1건
        int entered = rt.World.Events.All().Count(e => e.Seq > before
            && e.Type == LivAy.World.Kernel.Events.CoreEvents.RegionEntered);
        Eq(1, entered, "REGION_ENTERED는 숙주 것만 나간다");

        // 검증: 숙주 없는 빙의는 거절된다
        var orphan = new LivAy.World.Plugin.StoryAdapter.ScenePayload
        {
            SceneId = "orphan", RegionId = "cottage",
            Cast = { new LivAy.World.Plugin.StoryAdapter.SceneCast
                     { CharacterId = "char_ghost", TemplateId = "t", HostCharacterId = "char_nobody" } },
        };
        var rejected = LivAy.World.Plugin.StoryAdapter.SceneApplier.ApplyScene(rt, orphan, scope);
        Eq(ErrorCodes.EntityNotFound, rejected.ErrorCode, "숙주가 없으면 거절된다");
    }

    private static object FindNarrative(LivAy.World.Kernel.Bootstrap.KernelRuntime rt, string characterId)
    {
        foreach (var kv in rt.World.Components
                     .Store<LivAy.World.Plugin.StoryAdapter.NarrativeState>().Ordered())
            if (kv.Value.CharacterId == characterId)
                return kv.Value;
        throw new Exception($"등장하지 않은 인물: {characterId}");
    }

    /// <summary>
    /// ScenePayload JSON → 객체. <b>테스트 전용 하네스다</b> — 운영 경로가 아니다.
    /// 이 파서가 여기 있는 이유는 위 주석 참고.
    /// </summary>
    /// <summary>
    /// D-1 확정(2026-08-13)에 따른 backend 보고. 통과분은 열거, `summaryOnly`는 개수만,
    /// 차단분은 담기지 않는다. `toSeq`는 다음 전송의 이어받기 커서다
    /// (schemas/story-adapter/event-report.schema.json).
    /// </summary>
    private static void StoryEventReport()
    {
        string root = FindRepoRoot();
        string dir = "tests/LivAy.World.Fixtures/story/";
        var rt = WorldSpecLoader.Load(Path.Combine(root, dir + "h-830512.world.json"));
        rt.LoadPlugins(new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin());
        var scope = new ExecScope(new ActorRef(ActorKind.Plugin, "app-shell"), "trace-report");

        long cursor = rt.World.EventSeq;
        LivAy.World.Plugin.StoryAdapter.SceneApplier.ApplyScene(
            rt,
            LivAy.World.Shell.Unity2D.ScenePayloadLoader.Load(Path.Combine(root, dir + "s01-the-name.scene.json")),
            scope);

        var report = LivAy.World.Plugin.StoryAdapter.SceneApplier.BuildReport(rt.World, cursor);

        Eq("H-830512", report.WorldId, "worldId");
        Eq(cursor, report.FromSeq, "fromSeq = 직전 커서");
        True(report.ToSeq > report.FromSeq, "toSeq가 전진했다");

        // [5회차] 실측과 같은 구성: REGION_ENTERED 7 + story.* + ENTITY_DESTROYED
        int regionEntered = report.Events.Count(e => e.Type == LivAy.World.Kernel.Events.CoreEvents.RegionEntered);
        Eq(7, regionEntered, "7인의 입실이 열거된다");
        True(report.Events.Any(e => e.Type == LivAy.World.Kernel.Events.CoreEvents.EntityDestroyed), "아버지의 퇴장");
        True(report.Events.Any(e => e.Type.StartsWith("story.")), "story.* 통과");
        True(report.Events.All(e => e.Seq > report.FromSeq && e.Seq <= report.ToSeq),
            "모든 항목이 커서 범위 안");
        for (int i = 1; i < report.Events.Count; i++)
            True(report.Events[i].Seq > report.Events[i - 1].Seq, "seq 오름차순");

        // 차단분은 담기지 않는다
        True(report.Events.All(e =>
                LivAy.World.Plugin.StoryAdapter.SceneApplier.Classify(e.Type)
                    == LivAy.World.Plugin.StoryAdapter.SceneApplier.EventDisposition.Pass),
            "통과분만 열거된다");

        // 이어받기 — 같은 커서로 다시 부르면 비어 있다
        var again = LivAy.World.Plugin.StoryAdapter.SceneApplier.BuildReport(rt.World, report.ToSeq);
        Eq(0, again.Events.Count, "이미 보낸 구간은 다시 담기지 않는다");
        Eq(0, again.Summary.Count, "요약도 비어 있다");

        // summaryOnly — ENTITY_MOVED는 개수만, 개별 항목은 열거되지 않는다
        var mover = rt.Bus.Execute(new CommandEnvelope
        {
            CommandId = "mv-spawn", Type = CoreCommands.SpawnEntity, Source = scope.Actor,
            Payload = new SpawnEntityPayload
            {
                RegionId = "cottage", Pos = new GridPos(1, 1),
                Components = { new Movement { MilliTilesPerTick = 1000 } },
            },
        }, scope).CreatedEntities[0];
        rt.Bus.Execute(new CommandEnvelope
        {
            CommandId = "mv", Type = CoreCommands.MoveEntity, Source = scope.Actor,
            Payload = new MoveEntityPayload { Entity = mover, Target = new GridPos(4, 1) },
        }, scope);
        long beforeMoves = rt.World.EventSeq;
        rt.Simulator.RunTicks(3);

        var moved = LivAy.World.Plugin.StoryAdapter.SceneApplier.BuildReport(rt.World, beforeMoves);
        True(moved.Summary.TryGetValue(LivAy.World.Kernel.Events.CoreEvents.EntityMoved, out int movedCount) && movedCount >= 3,
            $"ENTITY_MOVED가 개수로 집계된다 (집계 {movedCount})");
        True(moved.Events.All(e => e.Type != LivAy.World.Kernel.Events.CoreEvents.EntityMoved),
            "ENTITY_MOVED 개별 항목은 열거되지 않는다");
    }

    private static LivAy.World.Plugin.StoryAdapter.ScenePayload LoadScene(string path) =>
        LoadSceneJson(File.ReadAllText(path));

    private static LivAy.World.Plugin.StoryAdapter.ScenePayload LoadSceneJson(string json)
    {
        var root = (System.Text.Json.Nodes.JsonObject)
            System.Text.Json.Nodes.JsonNode.Parse(json)!;
        var payload = new LivAy.World.Plugin.StoryAdapter.ScenePayload
        {
            SceneId = (string)root["sceneId"]!,
            RegionId = (string?)root["regionId"] ?? "",
        };

        foreach (var n in (System.Text.Json.Nodes.JsonArray?)root["charLinks"]
                          ?? new System.Text.Json.Nodes.JsonArray())
        {
            var l = (System.Text.Json.Nodes.JsonObject)n!;
            payload.CharLinks.Add(((string)l["tempCharacterId"]!, (string)l["realCharacterId"]!));
        }

        foreach (var n in (System.Text.Json.Nodes.JsonArray?)root["cast"]
                          ?? new System.Text.Json.Nodes.JsonArray())
        {
            var c = (System.Text.Json.Nodes.JsonObject)n!;
            var cast = new LivAy.World.Plugin.StoryAdapter.SceneCast
            {
                CharacterId = (string)c["characterId"]!,
                TemplateId = (string)c["templateId"]!,
            };
            if (c["spawn"] is System.Text.Json.Nodes.JsonObject sp)
            {
                cast.HasSpawn = true;
                cast.Spawn = new GridPos((int)sp["x"]!, (int)sp["y"]!);
            }
            cast.HostCharacterId = (string?)c["hostCharacterId"] ?? "";
            payload.Cast.Add(cast);
        }

        foreach (var n in (System.Text.Json.Nodes.JsonArray?)root["stateDeltas"]
                          ?? new System.Text.Json.Nodes.JsonArray())
        {
            var d = (System.Text.Json.Nodes.JsonObject)n!;
            var delta = new LivAy.World.Plugin.StoryAdapter.SceneStateDelta
            {
                CharacterId = (string)d["characterId"]!,
            };
            if (d["emotions"] is System.Text.Json.Nodes.JsonObject em)
            {
                delta.Joy = (int?)em["joy"];
                delta.Anger = (int?)em["anger"];
                delta.Sadness = (int?)em["sadness"];
                delta.Pleasure = (int?)em["pleasure"];
            }
            if (d["relations"] is System.Text.Json.Nodes.JsonObject rels)
                foreach (var kv in rels)
                    delta.Relations[kv.Key] = new LivAy.World.Plugin.StoryAdapter.RelationDelta
                    {
                        Affection = (int?)kv.Value!["affection"],
                        Hostility = (int?)kv.Value!["hostility"],
                        Trust = (int?)kv.Value!["trust"],
                        Fear = (int?)kv.Value!["fear"],
                    };
            payload.StateDeltas.Add(delta);
        }

        foreach (var n in (System.Text.Json.Nodes.JsonArray?)root["progress"]
                          ?? new System.Text.Json.Nodes.JsonArray())
        {
            var p = (System.Text.Json.Nodes.JsonObject)n!;
            payload.Progress.Add(((string)p["eventId"]!, (int)p["value"]!));
        }
        foreach (var n in (System.Text.Json.Nodes.JsonArray?)root["flags"]
                          ?? new System.Text.Json.Nodes.JsonArray())
        {
            var f = (System.Text.Json.Nodes.JsonObject)n!;
            payload.Flags.Add(((string)f["flagId"]!, (bool)f["value"]!));
        }
        foreach (var n in (System.Text.Json.Nodes.JsonArray?)root["exits"]
                          ?? new System.Text.Json.Nodes.JsonArray())
            payload.Exits.Add((string)n!);
        return payload;
    }

    /// <summary>
    /// 운영 경로의 장면 파서는 Unity Shell에 있고(Newtonsoft), 대조용은 이 테스트 안에
    /// 있다(System.Text.Json). 라이브러리가 다르므로 해석이 갈릴 수 있어 <b>실물</b>
    /// Newtonsoft로 같은 픽스처를 돌려 결과를 대조한다 — WorldSpec 파서 대조와 같은 이유다.
    ///
    /// Headless에는 짝을 두지 않는다: Plugin을 컴파일 타임에 참조하면 성공 기준 5
    /// ("Kernel 재컴파일 없이 설치·제거")의 실증이 깨진다.
    /// </summary>
    private static void ScenePayloadParserParity()
    {
        string dir = Path.Combine(FindRepoRoot(), "tests/LivAy.World.Fixtures/story/");
        var files = Directory.GetFiles(dir, "*.scene.json");
        Array.Sort(files, StringComparer.Ordinal);
        True(files.Length >= 6, $"장면 픽스처가 있다 ({files.Length}개)");

        foreach (var file in files)
        {
            string name = Path.GetFileName(file);
            var reference = LoadScene(file);
            var unity = LivAy.World.Shell.Unity2D.ScenePayloadLoader.Load(file);
            Eq(Describe(reference), Describe(unity), $"{name}: 두 파서의 결과 일치");
        }

        // 계약 전체가 실제로 읽히는지 — 픽스처에 없는 필드는 대조만으로는 검증되지 않는다
        const string full = @"{
          ""sceneId"": ""s_full"", ""regionId"": ""hall"",
          ""charLinks"": [{""tempCharacterId"":""temp_a"",""realCharacterId"":""char_a""}],
          ""cast"": [
            {""characterId"":""char_a"",""templateId"":""npc.a"",""spawn"":{""x"":3,""y"":4}},
            {""characterId"":""char_g"",""templateId"":""npc.g"",""hostCharacterId"":""char_a""}
          ],
          ""stateDeltas"": [{""characterId"":""char_a"",
            ""emotions"":{""joy"":10,""anger"":20,""sadness"":30,""pleasure"":40},
            ""relations"":{""char_g"":{""affection"":55,""trust"":44},
                           ""char_z"":{""hostility"":66,""fear"":77}}}],
          ""progress"": [{""eventId"":""ev_1"",""value"":2}],
          ""flags"": [{""flagId"":""fl_1"",""value"":true}],
          ""exits"": [""char_z""]
        }";
        Eq(Describe(LoadSceneJson(full)),
            Describe(LivAy.World.Shell.Unity2D.ScenePayloadLoader.Parse(full)),
            "계약 전 필드 일치 (charLinks·spawn·빙의·감정·관계·진행·플래그·퇴장)");

        // 파싱된 장면이 실제로 적용된다 — 파서만 맞고 적용이 안 되면 의미가 없다
        var rt = WorldSpecLoader.Load(Path.Combine(FindRepoRoot(),
            "tests/LivAy.World.Fixtures/story/h-830512.world.json"));
        rt.LoadPlugins(new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin());
        var applied = LivAy.World.Plugin.StoryAdapter.SceneApplier.ApplyScene(
            rt,
            LivAy.World.Shell.Unity2D.ScenePayloadLoader.Load(Path.Combine(dir, "s01-the-name.scene.json")),
            new ExecScope(new ActorRef(ActorKind.Plugin, "app-shell"), "trace-shell"));
        True(applied.Applied && applied.ErrorCode == null,
            $"Shell 파서로 읽은 장면이 적용된다: {applied.ErrorCode}");
        Eq(6, rt.World.Entities.AliveCount, "[5회차] 장면 결과가 같다");
    }

    /// <summary>
    /// StreamingAssets에 있는 **모든** 월드 스펙이 Unity 파서로 열리는가.
    ///
    /// 사본 대조(아래)는 `sync-kernel-dll.sh`가 복사하는 4개만 본다. 그런데 W-12처럼
    /// **Unity 전용 픽스처**가 여기 직접 추가되기도 한다(`w12-auto`·`w12-foreign`) —
    /// 그것들은 원본이 없어 대조 대상이 아니고, 스키마가 바뀌면 **조용히 썩는다.**
    /// 썩은 픽스처로 Mac 항목을 다시 돌리면 아무것도 검증하지 못한 채 통과한다.
    /// 여기서는 소유가 아니라 **열리는지**만 본다.
    /// </summary>
    private static void StreamingAssetsParse()
    {
        string dir = Path.Combine(FindRepoRoot(), "unity/LivAyWorld2D/Assets/StreamingAssets");
        var files = Directory.GetFiles(dir, "*.world.json");
        Array.Sort(files, StringComparer.Ordinal);
        True(files.Length >= 4, $"월드 스펙이 있다 (찾은 수: {files.Length})");

        foreach (var file in files)
        {
            string name = Path.GetFileName(file);
            var world = LivAy.World.View.Unity2D.WorldSpecLoader
                .Parse(File.ReadAllText(file)).Build();
            True(!string.IsNullOrEmpty(world.World.Meta.WorldId), $"{name}: worldId가 있다");
            True(world.World.Regions.Count > 0, $"{name}: 지역이 하나 이상 있다");
        }
    }

    /// <summary>
    /// Unity Assets 아래의 픽스처는 <b>복사본</b>이다 — `unity/sync-kernel-dll.sh`가
    /// "tests/ 아래를 단일 원본으로 두고 Unity Assets로 복사한다"고 선언한다. 그런데 복사본이
    /// 저장소에 커밋돼 있으므로, 원본을 고치고 스크립트를 안 돌리면 <b>두 값이 조용히 갈린다</b>
    /// — Unity는 낡은 픽스처로 돌고 측정·parity가 다른 입력을 본다.
    ///
    /// 사본 쪽에는 CI가 없다(Unity 없이 못 돈다). 그래서 일치 자체를 여기서 고정한다.
    /// </summary>
    private static void UnityAssetCopiesInSync()
    {
        string root = FindRepoRoot();
        // sync-kernel-dll.sh의 복사 목록과 같아야 한다
        var pairs = new (string Source, string Copy)[]
        {
            ("tests/LivAy.World.Fixtures/parity/basic.parity.txt",
             "unity/LivAyWorld2D/Assets/LivAyWorld/Fixtures/basic.parity.txt"),
            ("tests/LivAy.World.Fixtures/agent/village-guard.world.json",
             "unity/LivAyWorld2D/Assets/StreamingAssets/village-guard.world.json"),
            ("tests/LivAy.World.Fixtures/world/authored-village.world.json",
             "unity/LivAyWorld2D/Assets/StreamingAssets/authored-village.world.json"),
            ("tests/LivAy.World.Fixtures/world/perf-1k.world.json",
             "unity/LivAyWorld2D/Assets/StreamingAssets/perf-1k.world.json"),
            // 튜토리얼 자산 — 세계 하나와 장면 6개
            ("tests/LivAy.World.Fixtures/story/h-830512.world.json",
             "unity/LivAyWorld2D/Assets/StreamingAssets/h-830512.world.json"),
            ("tests/LivAy.World.Fixtures/story/s01-the-name.scene.json",
             "unity/LivAyWorld2D/Assets/StreamingAssets/s01-the-name.scene.json"),
            ("tests/LivAy.World.Fixtures/story/s02-audience.scene.json",
             "unity/LivAyWorld2D/Assets/StreamingAssets/s02-audience.scene.json"),
            ("tests/LivAy.World.Fixtures/story/s03-mother-room.scene.json",
             "unity/LivAyWorld2D/Assets/StreamingAssets/s03-mother-room.scene.json"),
            ("tests/LivAy.World.Fixtures/story/s04-mother-room-pontius.scene.json",
             "unity/LivAyWorld2D/Assets/StreamingAssets/s04-mother-room-pontius.scene.json"),
            ("tests/LivAy.World.Fixtures/story/s05-heaven.scene.json",
             "unity/LivAyWorld2D/Assets/StreamingAssets/s05-heaven.scene.json"),
            ("tests/LivAy.World.Fixtures/story/s06-possession.scene.json",
             "unity/LivAyWorld2D/Assets/StreamingAssets/s06-possession.scene.json"),
        };

        foreach (var (source, copy) in pairs)
        {
            string sourcePath = Path.Combine(root, source);
            string copyPath = Path.Combine(root, copy);
            True(File.Exists(sourcePath), $"원본이 있다: {source}");
            True(File.Exists(copyPath),
                $"사본이 있다: {copy} — 없으면 ./unity/sync-kernel-dll.sh");
            Eq(File.ReadAllText(sourcePath), File.ReadAllText(copyPath),
                $"{Path.GetFileName(source)}: 사본이 원본과 일치 — 갈렸으면 ./unity/sync-kernel-dll.sh");
        }
    }

    /// <summary>
    /// 앱 셸 송신의 커서 규칙 (D-1). 전송 수단은 대역으로 갈아 끼운다 — 검증 대상은
    /// 조립이고, 실제 HTTP는 이 뒤에 있다.
    ///
    /// 규칙 둘: <b>성공했을 때만 전진</b>하고, 전진 대상은 우리가 보낸 `toSeq`가 아니라
    /// <b>서버가 돌려준 `storedToSeq`</b>다.
    /// </summary>
    private static void EventReportSending()
    {
        string root = FindRepoRoot();
        string dir = "tests/LivAy.World.Fixtures/story/";
        var rt = WorldSpecLoader.Load(Path.Combine(root, dir + "h-830512.world.json"));
        rt.LoadPlugins(new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin());
        var scope = new ExecScope(new ActorRef(ActorKind.Plugin, "app-shell"), "trace-send");

        var transport = new FakeTransport();
        var warnings = new List<string>();
        var sender = new LivAy.World.Shell.Unity2D.EventReportSender(
            transport, cursor: rt.World.EventSeq, warn: warnings.Add);

        // 담을 것이 없으면 보내지 않는다
        True(sender.FlushAsync(rt.World).GetAwaiter().GetResult(), "빈 구간도 성공으로 본다");
        Eq(0, transport.Posts.Count, "보낼 것이 없으면 전송하지 않는다");
        Eq(1, sender.SkippedCount, "건너뛴 횟수가 센다");

        LivAy.World.Plugin.StoryAdapter.SceneApplier.ApplyScene(
            rt,
            LivAy.World.Shell.Unity2D.ScenePayloadLoader.Load(Path.Combine(root, dir + "s01-the-name.scene.json")),
            scope);

        // 전송 실패 — 커서를 전진시키지 않는다
        long before = sender.Cursor;
        transport.FailNext = true;
        True(!sender.FlushAsync(rt.World).GetAwaiter().GetResult(), "전송 실패는 false");
        Eq(before, sender.Cursor, "실패하면 커서가 그대로 — 다음에 같은 구간을 다시 보낸다");
        True(warnings.Any(w => w.Contains("post failed")), "실패를 알린다");

        // 재전송 성공 — 서버가 돌려준 커서를 따른다.
        // 서버가 한 칸 뒤처진 값을 준 경우로 잡는다(현실적인 발산) — 999처럼 앞선 값을
        // 주면 이후 구간이 비어 다음 단계가 아무것도 보내지 않는다.
        long serverCursor = rt.World.EventSeq - 1;
        transport.NextStoredToSeq = serverCursor;
        True(sender.FlushAsync(rt.World).GetAwaiter().GetResult(), "재전송 성공");
        Eq(serverCursor, sender.Cursor, "우리 toSeq가 아니라 서버의 storedToSeq를 따른다");

        // 보낸 본문이 계약 형태인가 — 통과분 열거 + 요약
        var sent = System.Text.Json.Nodes.JsonNode.Parse(transport.Posts[^1])!.AsObject();
        Eq("H-830512", (string?)sent["worldId"], "worldId");
        True(((System.Text.Json.Nodes.JsonArray)sent["events"]!).Count >= 9,
            "통과 이벤트가 담긴다");
        True(sent["summary"] != null, "summary 필드가 있다");
        True(sent["events"]![0]!["seq"] != null && sent["events"]![0]!["type"] != null,
            "이벤트 항목에 seq·type이 있다");

        // 간극 통지 — 서버가 알려 주면 삼키지 않는다
        rt.Bus.Execute(new CommandEnvelope
        {
            CommandId = "after", Type = CoreCommands.SetGlobal, Source = scope.Actor,
            Payload = new SetGlobalPayload { Key = "story.flag.x", Value = "1" },
        }, scope);
        // story.* 는 통과 대상이 아니므로 REGION_ENTERED가 생기는 장면을 하나 더 적용한다
        LivAy.World.Plugin.StoryAdapter.SceneApplier.ApplyScene(
            rt,
            LivAy.World.Shell.Unity2D.ScenePayloadLoader.Load(Path.Combine(root, dir + "s02-audience.scene.json")),
            scope);
        warnings.Clear();
        transport.NextGapDetected = true;
        long gapCursor = rt.World.EventSeq;
        transport.NextStoredToSeq = gapCursor;
        True(sender.FlushAsync(rt.World).GetAwaiter().GetResult(), "간극이어도 성공은 성공");
        True(warnings.Any(w => w.Contains("gap")), "간극을 알린다 — 서버는 메울 수 없다");
        Eq(gapCursor, sender.Cursor, "간극이어도 커서는 서버 값을 따른다");
    }

    /// <summary>
    /// UI 로그인이 공급하는 ID Token의 수명 관리. **갱신이 이 클래스의 존재 이유다** —
    /// ID Token은 1시간, 보고는 5초 주기이므로 갱신이 없으면 한 시간 뒤 전송이 전부 401이
    /// 되고 커서는 성공에만 전진하므로 조용히 멈춘다.
    ///
    /// 세 가지를 고정한다: 여유분 안에 들어오기 전에는 갱신하지 않는다 / 갱신 응답은
    /// **snake_case**다(로그인 응답과 필드 이름이 다르다) / 겹친 갱신은 하나로 합친다.
    /// </summary>
    private static void AuthTokenRefresh()
    {
        var clock = new FakeClock(DateTimeOffset.Parse("2026-08-17T00:00:00Z"));
        var transport = new FakeAuthTransport();
        var auth = new LivAy.World.Shell.Unity2D.FirebaseAuthClient(
            transport, () => clock.Now, refreshMarginSeconds: 300);

        True(auth.CurrentToken == null, "로그인 전에는 토큰이 없다");
        True(!auth.EnsureFreshAsync().GetAwaiter().GetResult(), "로그인 전 갱신은 false");

        auth.SignInAsync("v@example.com", "pw").GetAwaiter().GetResult();
        Eq("uid-1", auth.Uid, "uid를 받는다 — 세계 등록·소유 판정이 이 값으로 이뤄진다");
        Eq("id-1", auth.CurrentToken, "로그인 응답은 camelCase(idToken)");
        Eq(clock.Now.AddSeconds(3600), auth.ExpiresAt, "expiresIn이 만료 시각이 된다");

        // 여유분 밖 — 갱신하지 않는다
        clock.Now = clock.Now.AddSeconds(3000);   // 남은 600초 > 여유분 300초
        True(!auth.NeedsRefresh, "아직 갱신 대상이 아니다");
        True(auth.EnsureFreshAsync().GetAwaiter().GetResult(), "갱신 없이 true");
        Eq(0, auth.RefreshCount, "부르지 않았다");
        Eq("id-1", auth.CurrentToken, "토큰이 그대로");

        // 여유분 안 — 갱신한다. 응답 필드는 snake_case다.
        clock.Now = clock.Now.AddSeconds(400);    // 남은 200초 < 300초
        True(auth.NeedsRefresh, "갱신 대상이다");
        True(auth.EnsureFreshAsync().GetAwaiter().GetResult(), "갱신 성공");
        Eq(1, auth.RefreshCount, "한 번 갱신했다");
        Eq("id-2", auth.CurrentToken, "갱신 응답은 snake_case(id_token) — 같은 파서를 쓰면 null이 된다");
        Eq(clock.Now.AddSeconds(3600), auth.ExpiresAt, "만료가 밀렸다");
        Eq("refresh-2", transport.LastRefreshTokenSent,
            "갱신에 쓴 refresh token은 로그인 응답에서 받은 것이다");

        // 겹침 방지 — 응답을 붙잡아 두고 두 번 부른다
        clock.Now = clock.Now.AddSeconds(3500);
        var gate = new TaskCompletionSource<bool>();
        transport.Gate = gate;
        var first = auth.EnsureFreshAsync();
        var second = auth.EnsureFreshAsync();
        True(ReferenceEquals(first, second), "겹친 갱신은 같은 작업을 공유한다");
        gate.SetResult(true);
        True(first.GetAwaiter().GetResult(), "갱신 성공");
        Eq(2, auth.RefreshCount, "겹쳐 불렀어도 한 번만 갱신한다");

        // 갱신 실패 — 만료된 토큰도, 갱신 수단도 들고 있지 않는다
        clock.Now = clock.Now.AddSeconds(3500);
        transport.FailRefresh = true;
        int callsBefore = transport.RefreshCalls;
        True(!auth.EnsureFreshAsync().GetAwaiter().GetResult(), "갱신 실패는 false");
        True(auth.CurrentToken == null,
            "실패하면 토큰을 버린다 — 들고 있으면 상태가 거짓말을 하고 전송은 401로 실패한다");
        True(!auth.IsSignedIn, "갱신 수단도 버린다 — 남기면 호출자가 실패한 갱신을 무한 재시도한다");
        True(!auth.EnsureFreshAsync().GetAwaiter().GetResult(), "두 번째 시도도 false");
        Eq(callsBefore + 1, transport.RefreshCalls,
            "재시도로 망을 두드리지 않는다 — 다시 로그인해야 한다");

        // 로그인 실패 직후 — UI가 매 프레임 도는 자리이므로 갱신 대상이 아니어야 한다
        var failed = new LivAy.World.Shell.Unity2D.FirebaseAuthClient(
            new FakeAuthTransport(), () => clock.Now);
        True(!failed.IsSignedIn, "로그인하지 않았으면 갱신 대상이 아니다");
        True(failed.NeedsRefresh, "토큰이 없으니 NeedsRefresh 자체는 참이다 — 가드는 IsSignedIn이다");

        // 로그아웃 — 갱신 수단까지 버린다
        auth.SignInAsync("v@example.com", "pw").GetAwaiter().GetResult();
        auth.SignOut();
        True(auth.CurrentToken == null && auth.Uid == null, "로그아웃하면 아무것도 남지 않는다");
        True(!auth.EnsureFreshAsync().GetAwaiter().GetResult(), "로그아웃 후에는 갱신도 안 된다");
    }

    /// <summary>
    /// 보고 전 세계 등록. **등록을 빠뜨리면 보고가 404로 조용히 영구 정지한다** — 커서는
    /// 성공에만 전진하고 이벤트는 링버퍼에서 덮인다. 서버 등록은 "최초 사용 시점 upsert"로
    /// 설계돼 있었는데 부르는 쪽이 없었다.
    ///
    /// 세 가지를 고정한다: 성공한 세계는 **다시 등록하지 않는다** / **403은 재시도하지
    /// 않는다**(남의 세계이므로 기다려도 안 바뀐다) / 그 밖의 실패는 재시도한다.
    /// </summary>
    /// <summary>
    /// 분기로 생긴 세계는 **부모와 다른 이름**을 갖고 부모를 계보로 가리킨다.
    ///
    /// 이름이 같으면 서버에서 셋이 깨진다: 레지스트리 문서를 공유하고(계보를 적을 자리가
    /// 없다), 보고 커서 문서를 공유하며(서로의 seq를 덮어 한쪽 보고가 버려진다),
    /// 하역 정책의 활동 시각이 두 세계 것으로 섞인다. 발행이 이름을 **요구**하는 이유다.
    /// </summary>
    private static void BranchIdentity()
    {
        var rt = WorldSpecLoader.Load(Path.Combine(FindRepoRoot(),
            "tests/LivAy.World.Fixtures/world/authored-village.world.json"));
        var host = new LivAy.World.Kernel.Transactions.WorldHost(rt);
        string parentId = host.Live.World.Meta.WorldId;

        // 이름 없이는 발행되지 않는다
        var noName = host.BeginBranch();
        var rejected = host.PublishAsBranch(noName.Tx!, "");
        True(!rejected.Published, "이름 없는 발행은 거절된다");
        Eq(ErrorCodes.BranchIdRequired, rejected.ErrorCode, "이유가 분명하다");

        // 부모와 같은 이름도 거절된다 — 그것이 지금까지의 기본 동작이었다
        var same = host.PublishAsBranch(noName.Tx!, parentId);
        True(!same.Published, "부모와 같은 이름은 거절된다");
        Eq(ErrorCodes.BranchIdRequired, same.ErrorCode, "같은 이유다");

        var pub = host.PublishAsBranch(noName.Tx!, "authored_village@v2");
        True(pub.Published, $"발행: {pub.ErrorCode}");

        var child = pub.Branch!.Live.World;
        Eq("authored_village@v2", child.Meta.WorldId, "자식은 새 이름을 갖는다");
        Eq(parentId, child.Meta.ParentWorldId, "자식은 부모를 가리킨다");
        Eq(parentId, host.Live.World.Meta.WorldId, "부모의 이름은 그대로다");
        True(host.Live.World.Meta.ParentWorldId == null, "부모는 계보가 없다 (최초 세계)");

        // 이름이 해시에 들어가므로 두 세계는 이제 다른 해시다 — 대조가 성립한다
        True(child.ComputeStateHash() != host.Live.World.ComputeStateHash(),
            "이름이 다르면 StateHash가 갈린다 — 같으면 두 세계를 구별할 수 없다");

        // 손자: 계보는 한 단계씩 이어진다
        var grand = pub.Branch.BeginBranch();
        var pub2 = pub.Branch.PublishAsBranch(grand.Tx!, "authored_village@v3");
        True(pub2.Published, $"자식에서 다시 분기: {pub2.ErrorCode}");
        Eq("authored_village@v2", pub2.Branch!.Live.World.Meta.ParentWorldId,
            "손자는 자식을 가리킨다 — 뿌리가 아니다");
    }

    /// <summary>
    /// <b>앱 셸이 Host 생성 뒤에 설치한 Plugin이 Commit·분기·Staging에서 살아남는가.</b>
    ///
    /// Unity View는 Plugin 어셈블리를 참조하지 않으므로(D-13) `new WorldHost(runtime)`으로
    /// 만들고, Plugin은 앱 셸(ShellDriver)이 나중에 넣는다. W-13에서 그 자리가 아예
    /// 비어 있어 `story.*`가 전부 UNKNOWN_COMMAND였다.
    ///
    /// 그것을 <c>Host.Live.LoadPlugins</c>로 메우면 **지금 런타임에만** 들어간다.
    /// Commit은 런타임을 재조립하므로(WorldHost §3) 첫 Commit에서 Command가 조용히
    /// 사라지고, Staging·분기 세계에는 처음부터 없다. 세 자리를 전부 확인한다.
    /// </summary>
    private static void PluginInstalledAfterHost()
    {
        const string EnterScene = LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.EnterScene;

        var rt = WorldSpecLoader.Load(Path.Combine(FindRepoRoot(),
            "tests/LivAy.World.Fixtures/world/authored-village.world.json"));
        var host = new LivAy.World.Kernel.Transactions.WorldHost(rt);
        True(host.Live.Registry.Resolve(EnterScene) == null,
            "View가 만든 Host에는 story.*가 없다 — 이것이 W-13의 증상이다");

        host.InstallPlugins(new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin());
        True(host.Live.Registry.Resolve(EnterScene) != null, "설치 직후 Live에 있다");

        // 1) Staging — Tx 안에서 장면을 적용하려면 여기에도 있어야 한다
        host.EnterEditMode();
        var tx = host.Begin();
        True(tx.Ok, $"Tx: {tx.ErrorCode}");
        True(tx.Tx!.Staging.Registry.Resolve(EnterScene) != null,
            "Staging에도 있다 — 없으면 편집 중 장면 적용이 UNKNOWN_COMMAND다");

        // 2) Commit 승격 — 런타임이 재조립되는 자리
        var commit = host.Commit(tx.Tx!);
        True(commit.Committed, $"Commit: {commit.ErrorCode}");
        True(host.Live.Registry.Resolve(EnterScene) != null,
            "Commit 후에도 남는다 — Live에 직접 넣었으면 여기서 사라진다");

        // 3) 분기 세계 — 자식도 같은 Plugin으로 돈다
        var branch = host.BeginBranch();
        var pub = host.PublishAsBranch(branch.Tx!, "authored_village@plugins");
        True(pub.Published, $"분기: {pub.ErrorCode}");
        True(pub.Branch!.Live.Registry.Resolve(EnterScene) != null,
            "자식 세계에도 있다 — 없으면 분기한 세계에서만 서사가 멈춘다");

        // 열린 Tx가 있으면 뒤늦은 설치는 거절된다 — 그 Staging은 이미 조립됐다
        var host2 = new LivAy.World.Kernel.Transactions.WorldHost(
            WorldSpecLoader.Load(Path.Combine(FindRepoRoot(),
                "tests/LivAy.World.Fixtures/world/authored-village.world.json")));
        host2.EnterEditMode();
        var open = host2.Begin();
        True(open.Ok, $"Tx: {open.ErrorCode}");
        try
        {
            host2.InstallPlugins(new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin());
            True(false, "열린 Tx 중 설치가 거절되지 않았다");
        }
        catch (LivAy.World.Kernel.Plugins.PluginLoadError e)
        {
            Eq("PLUGIN_LOAD_AFTER_TX", e.Code, "이유가 분명하다");
        }
    }

    private static LivAy.World.Kernel.Bootstrap.KernelRuntime StoryWorldWithCast(ExecScope scope)
    {
        string root = FindRepoRoot();
        var rt = WorldSpecLoader.Load(Path.Combine(root,
            "tests/LivAy.World.Fixtures/story/h-830512.world.json"));
        rt.LoadPlugins(new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin());
        LivAy.World.Plugin.StoryAdapter.SceneApplier.ApplyScene(rt, LoadScene(Path.Combine(root,
            "tests/LivAy.World.Fixtures/story/s01-the-name.scene.json")), scope);
        return rt;
    }

    /// <summary>
    /// <b>AI 호출 대기시간 = 인물의 생각 시간.</b> 지연은 이 시스템에서 가장 재현 불가능한
    /// 값인데(모델 부하·망·리전), 그것을 세계 상태로 들이면서 결정론이 깨지지 않는가.
    ///
    /// 깨지지 않는다 — 세계에 들어오는 것이 "몇 초"가 아니라 <b>끝 커맨드가 몇 번째 Tick에
    /// 왔나</b>이기 때문이다. CommandEnvelope.Tick이 로그에 남으므로 재생은 같은 Tick에 같은
    /// 커맨드를 다시 실행하고, 그래서 <b>같은 길이의 생각</b>이 재현된다.
    ///
    /// 재생 순서는 SaveStore.Replay와 같게 맞춘다: 해당 Tick의 시스템이 돈 뒤에 그 Tick에서
    /// 발행된 Command가 적용된다.
    /// </summary>
    private static void ThinkingReplay()
    {
        var shell = new ExecScope(new ActorRef(ActorKind.Plugin, "app-shell"), "trace-think");
        var rt = StoryWorldWithCast(shell);
        long sceneLogCount = rt.Bus.ExecutedLog.Count;

        CommandResult Issue(string type, object payload) => rt.Bus.Execute(new CommandEnvelope
        {
            CommandId = "think", Type = type, Source = shell.Actor, Payload = payload,
        }, shell);

        var store = rt.World.Components.Store<LivAy.World.Plugin.StoryAdapter.Thinking>();
        var el = LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin
            .FindCharacter(rt.World, "char_el")!.Value;

        // 매 Tick 해시를 남긴다. 생각 중인 구간에서만 상태가 갈리므로 마지막 해시 하나로는
        // 부족하다 — 생각이 끝난 뒤에는 두 세계가 다시 같아진다.
        var hashByTick = new Dictionary<long, ulong>();
        void Mark() => hashByTick[rt.World.Tick] = rt.World.ComputeStateHash();

        // 호출 시작. 상한 100은 실제 대기(7틱)보다 훨씬 크다 — 상한이 아니라 응답이 끝낸다.
        Mark();
        for (int i = 0; i < 3; i++) { rt.Simulator.RunTick(); Mark(); }
        Eq(CommandStatus.Success, Issue(
            LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.BeginThinking,
            new LivAy.World.Plugin.StoryAdapter.BeginThinkingPayload
            { CharacterId = "char_el", MaxTicks = 100 }).Status, "생각 시작");
        long beganAt = rt.World.Tick;
        True(store.Has(el), "인물이 숙고 중이다");
        Mark();

        Eq(0, store.Get(el).ElapsedTicks, "막 시작했으면 경과는 0이다");

        // 응답이 7틱 뒤에 왔다 — 그 7틱이 곧 생각의 길이다.
        for (int i = 0; i < 7; i++)
        {
            rt.Simulator.RunTick(); Mark();
            Eq((int)(rt.World.Tick - beganAt), store.Get(el).ElapsedTicks,
                "경과가 Tick마다 읽힌다 — 끝을 모르는 채로 얼마나 생각했는지는 이것뿐이다");
        }
        True(store.Has(el), "응답 전에는 계속 생각한다");
        Eq(7, store.Get(el).ElapsedTicks, "응답 직전 경과 7틱");
        Eq(100, store.Get(el).LimitTicks, "상한은 그대로 — 경과와 별개로 남는다");
        Issue(LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.EndThinking,
            new LivAy.World.Plugin.StoryAdapter.EndThinkingPayload { CharacterId = "char_el" });
        long endedAt = rt.World.Tick;
        True(!store.Has(el), "응답이 오면 생각이 끝난다");
        Eq(7L, endedAt - beganAt, "생각의 길이는 Tick으로 잰다");
        Mark();

        for (int i = 0; i < 2; i++) { rt.Simulator.RunTick(); Mark(); }
        long finalTick = rt.World.Tick;
        // 생각이 **세계 상태인가**를 먼저 못박는다. Tick 자체가 해시에 들어가므로
        // (WorldState.ComputeStateHash) Tick별 해시가 다른 것만으로는 아무것도 증명되지
        // 않는다 — 같은 Tick에서 남은 시간만 바꿔 보아야 한다. 여기가 무너지면 아래
        // 재생 대조는 Thinking을 전혀 보지 않는 채로도 통과한다.
        Issue(LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.BeginThinking,
            new LivAy.World.Plugin.StoryAdapter.BeginThinkingPayload
            { CharacterId = "char_roy", MaxTicks = 50 });
        var roy = LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin
            .FindCharacter(rt.World, "char_roy")!.Value;
        ulong withThinking = rt.World.ComputeStateHash();
        store.Get(roy).ElapsedTicks += 1;
        True(withThinking != rt.World.ComputeStateHash(),
            "경과가 StateHash에 들어간다 — 안 들어가면 생각은 세계의 사실이 아니다");
        store.Get(roy).ElapsedTicks -= 1;
        True(withThinking == rt.World.ComputeStateHash(), "되돌리면 같아진다");
        // 상한도 해시에 들어가야 한다. 빠지면 Clone이 그것을 흘려도 D-05의 staging
        // 정합성 검사(해시 동등성)가 통과해 버린다 — 분기한 세계에서만 상한이 0이 된다.
        store.Get(roy).LimitTicks += 1;
        True(withThinking != rt.World.ComputeStateHash(),
            "상한도 StateHash에 들어간다 — 빠지면 Clone 누락을 D-05 검사가 못 잡는다");
        store.Get(roy).LimitTicks -= 1;
        Issue(LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.EndThinking,
            new LivAy.World.Plugin.StoryAdapter.EndThinkingPayload { CharacterId = "char_roy" });
        Mark();

        // ── 재생: 장면 적용분은 StoryWorldWithCast가 이미 재현했으므로 그 뒤의 로그만 돌린다 ──
        var replay = StoryWorldWithCast(shell);
        var byTick = new Dictionary<long, List<CommandEnvelope>>();
        foreach (var cmd in rt.Bus.ExecutedLog.Skip((int)sceneLogCount))
        {
            if (!byTick.TryGetValue(cmd.Tick, out var list))
                byTick[cmd.Tick] = list = new List<CommandEnvelope>();
            list.Add(cmd);
        }
        var replayStore = replay.World.Components.Store<LivAy.World.Plugin.StoryAdapter.Thinking>();
        var replayEl = LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin
            .FindCharacter(replay.World, "char_el")!.Value;

        long replayBegan = -1, replayEnded = -1;
        void ApplyAt(long tick)
        {
            if (byTick.TryGetValue(tick, out var commands))
                foreach (var cmd in commands)
                    replay.Bus.Execute(cmd, shell);
        }
        ApplyAt(replay.World.Tick);
        for (long tick = replay.World.Tick + 1; tick <= finalTick; tick++)
        {
            replay.Simulator.RunTick();
            ApplyAt(tick);
            bool thinking = replayStore.Has(replayEl);
            if (thinking && replayBegan < 0) replayBegan = tick;
            if (!thinking && replayBegan >= 0 && replayEnded < 0) replayEnded = tick;
            True(hashByTick[tick] == replay.World.ComputeStateHash(),
                $"tick {tick} 해시 일치: {hashByTick[tick]:x16} vs {replay.World.ComputeStateHash():x16}");
        }

        Eq(beganAt, replayBegan, "재생이 같은 Tick에 생각을 시작한다");
        Eq(endedAt, replayEnded, "재생이 같은 Tick에 생각을 끝낸다");
        Eq(7L, replayEnded - replayBegan,
            "재생이 같은 길이의 생각을 재현한다 — 벽시계를 상태에 넣었다면 불가능하다");
        True(hashByTick[finalTick] == replay.World.ComputeStateHash(),
            "마지막 StateHash 일치");
    }

    /// <summary>
    /// 응답이 영영 오지 않아도 인물이 멈춰 있으면 안 된다. 상한이 끝내고, 그 뒤에 늦게
    /// 도착한 응답은 <b>거절하지 않는다</b> — 세계가 이미 아는 것을 알려줄 뿐이다.
    /// 반대로 이미 생각 중인데 또 시작하는 것은 앱 셸이 진행 중인 호출을 놓친 것이라 거절한다.
    /// </summary>
    private static void ThinkingCap()
    {
        var shell = new ExecScope(new ActorRef(ActorKind.Plugin, "app-shell"), "trace-cap");
        var rt = StoryWorldWithCast(shell);
        CommandResult Issue(string type, object payload) => rt.Bus.Execute(new CommandEnvelope
        {
            CommandId = "cap", Type = type, Source = shell.Actor, Payload = payload,
        }, shell);

        var store = rt.World.Components.Store<LivAy.World.Plugin.StoryAdapter.Thinking>();
        var el = LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin
            .FindCharacter(rt.World, "char_el")!.Value;

        Eq(ErrorCodes.InvalidArgs, Issue(
            LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.BeginThinking,
            new LivAy.World.Plugin.StoryAdapter.BeginThinkingPayload
            { CharacterId = "char_el", MaxTicks = 0 }).ErrorCode, "상한 0은 거절된다");
        Eq("STORY_UNKNOWN_CHARACTER", Issue(
            LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.BeginThinking,
            new LivAy.World.Plugin.StoryAdapter.BeginThinkingPayload
            { CharacterId = "ghost", MaxTicks = 5 }).ErrorCode, "미등장 캐릭터 거절");

        Issue(LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.BeginThinking,
            new LivAy.World.Plugin.StoryAdapter.BeginThinkingPayload
            { CharacterId = "char_el", MaxTicks = 3 });
        Eq("STORY_ALREADY_THINKING", Issue(
            LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.BeginThinking,
            new LivAy.World.Plugin.StoryAdapter.BeginThinkingPayload
            { CharacterId = "char_el", MaxTicks = 3 }).ErrorCode,
            "이미 생각 중인데 또 시작하면 거절 — 매 프레임 begin을 부르는 버그가 조용하면 안 된다");

        // 생각 중인 세계를 클론해 본다. D-05는 staging 클론의 해시 동등성으로 정합성을
        // 판정하므로, Clone이 이 컴포넌트의 어느 필드든 흘리면 여기서 터진다 — 클론이
        // 실제로 도는 테스트가 없으면 그 검사는 이 컴포넌트를 한 번도 보지 않는다.
        var host = new LivAy.World.Kernel.Transactions.WorldHost(rt);
        host.EnterEditMode();
        var cloneTx = host.Begin();
        True(cloneTx.Ok, $"생각 중인 세계도 클론된다: {cloneTx.ErrorCode}");
        var staged = cloneTx.Tx!.Staging.World.Components
            .Store<LivAy.World.Plugin.StoryAdapter.Thinking>().Get(el);
        Eq(3, staged.LimitTicks, "클론이 상한을 옮긴다");
        Eq(0, staged.ElapsedTicks, "클론이 경과를 옮긴다");

        // **해시 밖에 둔 필드는 여기서 봐야 한다.** D-05의 클론 정합성 검사는 해시
        // 동등성으로 판정하므로 Region.Description처럼 일부러 해시에서 뺀 값은 Clone이
        // 통째로 흘려도 통과한다 — 그러면 분기한 세계에서만 지역 이름이 사라지고,
        // 좌표 축(LLM)이 그 세계에서만 짐작으로 배치하게 된다.
        Eq(rt.World.Regions["audience_hall"].Description,
            cloneTx.Tx!.Staging.World.Regions["audience_hall"].Description,
            "클론이 지역 서술을 옮긴다 — 해시에 없으므로 D-05가 잡아 주지 않는다");
        True(rt.World.Regions["audience_hall"].Description.Length > 0,
            "그 서술이 실제로 비어 있지 않다 — 둘 다 비면 위 대조가 공허하다");
        host.Rollback(cloneTx.Tx!);
        host.EnterPlayMode();

        long before = rt.World.EventSeq;
        long tickBefore = rt.World.Tick;
        rt.Simulator.RunTick(); rt.Simulator.RunTick();
        True(store.Has(el), "상한 전에는 계속 생각한다");
        Eq(2, store.Get(el).ElapsedTicks, "상한 전 경과");
        rt.Simulator.RunTick();
        True(!store.Has(el), "상한에 닿으면 생각이 끝난다 — 응답이 안 와도 멈춰 있지 않는다");
        Eq(3L, rt.World.Tick - tickBefore, "상한 3틱이 정확히 3틱 뒤에 끝낸다");

        var ended = rt.World.Events.All()
            .Where(e => e.Seq > before
                && e.Type == LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.ThinkingEndedEvent)
            .ToList();
        Eq(1, ended.Count, "끝났다는 사실이 이벤트로 나간다 — 앱 셸이 그것을 알아야 한다");
        Eq("char_el", ended[0].GetData("characterId"),
            "누구의 생각이 끝났는지 실려 나간다 — 상한 경로에서는 이것이 유일한 통로다");

        // 뒤늦게 온 응답: 정상적인 경합이므로 거절하지 않는다
        Eq(CommandStatus.Success, Issue(
            LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.EndThinking,
            new LivAy.World.Plugin.StoryAdapter.EndThinkingPayload { CharacterId = "char_el" }).Status,
            "늦게 온 응답은 거절되지 않는다 — 세계가 이미 아는 것을 알려줄 뿐이다");
    }

    /// <summary>
    /// Component도 Command도 없이 <b>System만</b> 가진 Plugin. 코덱 벽에 걸리지 않아
    /// 오늘도 저장되는 유일한 종류이고, 그래서 "Replay가 Plugin을 적재하는가"를 실제로
    /// 검증할 수 있는 유일한 수단이다 — 적재하지 않으면 이 System이 재생에서 돌지 않아
    /// 상태가 갈린다.
    /// </summary>
    private sealed class TickCounterPlugin : LivAy.World.Kernel.Plugins.IWorldPlugin
    {
        public const string Key = "plugin.ticker.count";

        public LivAy.World.Kernel.Plugins.PluginManifest Manifest { get; } =
            new LivAy.World.Kernel.Plugins.PluginManifest
            {
                Id = "ticker",
                Version = "0.1.0",
                RuntimeVersion = "1.x",
                SupportedSpatialModes =
                {
                    LivAy.World.Kernel.WorldModel.SpatialMode.Grid2D,
                    LivAy.World.Kernel.WorldModel.SpatialMode.Grid3D,
                },
                Permissions = { LivAy.World.Kernel.Plugins.PluginPermission.WorldWrite },
            };

        public void Register(LivAy.World.Kernel.Plugins.IPluginRegistrar r) =>
            r.AddSystem(new CounterSystem());

        private sealed class CounterSystem : LivAy.World.Kernel.Simulation.ISystem
        {
            public string Id => "ticker.count";

            public void Update(LivAy.World.Kernel.Simulation.SimContext ctx)
            {
                ctx.World.Globals.TryGetValue(Key, out var current);
                ctx.World.Globals[Key] = (int.Parse(current ?? "0") + 1).ToString();
            }
        }
    }

    /// <summary>
    /// <b>성공 기준 6은 Plugin 있는 세계에서 한 번도 검증된 적이 없었고, 이유가 하나가
    /// 아니었다.</b> <c>SaveStore.Replay</c>가 <c>LoadPlugins</c>를 부르지 않아 Plugin의
    /// System이 재생에서 돌지 않는 것이 첫째인데, 그보다 앞에 벽이 둘 더 있다 —
    /// Headless가 코덱을 전부 소유하고 성공 기준 5 때문에 Plugin을 참조할 수 없어서
    /// <b>Plugin이 정의한 Component도 Command도 저장되지 않는다</b>.
    ///
    /// 이 테스트는 오늘의 경계를 못박는다: 헤더가 Plugin 조합을 싣고 재생이 그것을
    /// 대조하며(고침), 코덱 두 벽은 <b>이름 있는 예외로 멈춘다</b>(아직 열지 않음).
    /// 조용히 빠뜨리면 재생이 다른 세계를 만들어 내고 그것이 "해시 불일치"로만 보인다.
    /// </summary>
    private static void ReplayWithPlugins()
    {
        string root = FindRepoRoot();
        var scope = new ExecScope(new ActorRef(ActorKind.System, "boot"), "trace-rp");
        var rt = WorldSpecLoader.Load(Path.Combine(root,
            "tests/LivAy.World.Fixtures/world/authored-village.world.json"));

        var initial = rt.World.Clone();
        rt.Bus.Execute(new CommandEnvelope
        {
            CommandId = "rp1", Type = CoreCommands.SetGlobal, Source = scope.Actor,
            Payload = new SetGlobalPayload { Key = "rp.k", Value = "v" },
        }, scope);
        for (int i = 0; i < 4; i++) rt.Simulator.RunTick();

        string dir = Path.Combine(Path.GetTempPath(), "livay_replay_plugins");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        LivAy.World.View.Headless.Persistence.SaveStore.Write(dir, initial,
            rt.Bus.ExecutedLog,
            new[] { (rt.World.Tick, rt.World.ComputeStateHash()) },
            new[] { "story" });

        // 헤더가 조합을 싣는다 — 본문을 풀지 않고도 읽힌다
        var (header, _) = LivAy.World.View.Headless.Persistence.SaveStore
            .ReadSnapshot(dir, "initial");
        Eq(1, header.PluginIds.Count, "헤더에 Plugin 조합이 남는다");
        Eq("story", header.PluginIds[0], "어느 Plugin이었는지 이름으로 남는다");

        // 조합이 다르면 재생을 시작하지 않는다 — 세 경우 모두
        var missing = LivAy.World.View.Headless.Persistence.SaveStore.Replay(dir);
        True(!missing.Match, "Plugin 없이 재생하면 실패한다");
        True(missing.SetupError != null && missing.SetupError.Contains("story"),
            $"이유가 이름으로 나온다: {missing.SetupError}");
        Eq(0, missing.CommandsReplayed,
            "재생을 시작조차 하지 않는다 — 갈린 상태를 만들어 두고 해시로 알리지 않는다");

        var wrong = LivAy.World.View.Headless.Persistence.SaveStore.Replay(dir,
            new LivAy.World.Plugin.Interaction.InteractionPlugin());
        True(!wrong.Match && wrong.SetupError != null, "다른 Plugin으로 재생해도 거절된다");

        bool revived = false;
        try { LivAy.World.View.Headless.Persistence.WorldArchive.Revive(dir); }
        catch (InvalidOperationException) { revived = true; }
        True(revived, "Revive도 같은 대조를 한다 — 짝을 이루지 않으면 한쪽으로 새어 나간다");

        // Plugin 없이 저장한 세계는 Plugin 없이 그대로 재생된다 (기존 동작 유지)
        string plain = Path.Combine(Path.GetTempPath(), "livay_replay_plain");
        if (Directory.Exists(plain)) Directory.Delete(plain, true);
        LivAy.World.View.Headless.Persistence.SaveStore.Write(plain, initial,
            rt.Bus.ExecutedLog, new[] { (rt.World.Tick, rt.World.ComputeStateHash()) });
        var ok = LivAy.World.View.Headless.Persistence.SaveStore.Replay(plain);
        True(ok.SetupError == null && ok.Match, $"Plugin 없는 세계는 그대로 재생된다: {ok.SetupError}");

        // ── Plugin을 실제로 적재하는가. System만 가진 Plugin이면 오늘도 저장된다 ──
        string sysDir = Path.Combine(Path.GetTempPath(), "livay_replay_system_plugin");
        if (Directory.Exists(sysDir)) Directory.Delete(sysDir, true);
        var ticked = WorldSpecLoader.Load(Path.Combine(root,
            "tests/LivAy.World.Fixtures/world/authored-village.world.json"));
        var ticker = new TickCounterPlugin();
        ticked.LoadPlugins(ticker);
        var tickedInitial = ticked.World.Clone();
        for (int i = 0; i < 5; i++) ticked.Simulator.RunTick();
        Eq("5", ticked.World.Globals[TickCounterPlugin.Key], "System이 5틱 돌았다");
        LivAy.World.View.Headless.Persistence.SaveStore.Write(sysDir, tickedInitial,
            ticked.Bus.ExecutedLog,
            new[] { (ticked.World.Tick, ticked.World.ComputeStateHash()) },
            new[] { ticker.Manifest.Id });

        var loaded = LivAy.World.View.Headless.Persistence.SaveStore.Replay(
            sysDir, new TickCounterPlugin());
        True(loaded.SetupError == null, $"준비 실패: {loaded.SetupError}");
        True(loaded.Match,
            "Replay가 Plugin을 적재해 그 System이 재생에서도 돈다 — 적재하지 않으면 " +
            $"이 System 몫만큼 상태가 갈린다 (발산 tick {loaded.DivergedAtTick}, " +
            $"{loaded.ExpectedHash:x16} vs {loaded.ActualHash:x16})");
        Directory.Delete(sysDir, true);

        // ── Plugin Component가 실제로 왕복한다 (IPortableComponent) ──
        var withPlugin = WorldSpecLoader.Load(Path.Combine(root,
            "tests/LivAy.World.Fixtures/story/h-830512.world.json"));
        withPlugin.LoadPlugins(new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin());
        LivAy.World.Plugin.StoryAdapter.SceneApplier.ApplyScene(withPlugin,
            LoadScene(Path.Combine(root,
                "tests/LivAy.World.Fixtures/story/s01-the-name.scene.json")), scope);
        var elId = LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin
            .FindCharacter(withPlugin.World, "char_el")!.Value;
        withPlugin.World.Components.Store<LivAy.World.Plugin.StoryAdapter.Thinking>()
            .Set(elId, new LivAy.World.Plugin.StoryAdapter.Thinking
            { CharacterId = "char_el", ElapsedTicks = 4, LimitTicks = 100 });

        ulong before = withPlugin.World.ComputeStateHash();
        LivAy.World.View.Headless.Persistence.SaveStore.WriteSnapshot(
            plain, "with_plugin", withPlugin.World);
        var (_, restored) = LivAy.World.View.Headless.Persistence.SaveStore.ReadSnapshot(
            plain, "with_plugin", new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin());

        True(before == restored.ComputeStateHash(),
            $"Plugin Component가 담긴 세계가 해시까지 왕복한다: " +
            $"{before:x16} vs {restored.ComputeStateHash():x16}");

        // 필드가 실제로 살아 왔는지 — 해시만 보면 둘 다 비었어도 같다
        var restoredNarrative = restored.Components
            .Store<LivAy.World.Plugin.StoryAdapter.NarrativeState>();
        LivAy.World.Plugin.StoryAdapter.NarrativeState Restored(string characterId)
        {
            foreach (var kv in restoredNarrative.Ordered())
                if (kv.Value.CharacterId == characterId)
                    return kv.Value;
            throw new Exception($"복원되지 않은 인물: {characterId}");
        }
        var el = Restored("char_el");
        Eq(95, el.Sadness, "감정이 왕복한다");
        Eq(80, el.Relations["char_captain"].Hostility, "중첩된 관계도 왕복한다");
        Eq(100, el.Relations["char_father"].Affection, "관계는 상대별로 갈린 채 왕복한다");
        Eq(4, restored.Components.Store<LivAy.World.Plugin.StoryAdapter.Thinking>()
            .Ordered().First().Value.ElapsedTicks, "생각의 경과도 왕복한다");

        // 지역 서술은 **해시 밖**이라 위 해시 대조가 봐 주지 않는다 — 따로 본다.
        // 여기가 새면 저장을 한 번 지날 때마다 지역 이름이 사라지고, 좌표 축(LLM)이
        // 부활한 세계에서만 id의 철자로 짐작하게 된다.
        string hallDescription = withPlugin.World.Regions["audience_hall"].Description;
        True(hallDescription.Length > 0, "원본 서술이 비어 있지 않다 — 아니면 아래가 공허하다");
        Eq(hallDescription, restored.Regions["audience_hall"].Description,
            "지역 서술이 스냅샷을 왕복한다");
        // 등장 지점은 해시에 들어가므로 위 해시 대조가 이미 보지만, 순서까지 보진 않는다
        Eq(string.Join(";", withPlugin.World.Regions["cottage"].SpawnPoints),
            string.Join(";", restored.Regions["cottage"].SpawnPoints),
            "등장 지점이 순서까지 스냅샷을 왕복한다");

        // ── 전체 왕복: 스냅샷 + Command Log. 성공 기준 6이 Plugin 세계에서 성립하는가 ──
        string full = Path.Combine(Path.GetTempPath(), "livay_replay_full");
        if (Directory.Exists(full)) Directory.Delete(full, true);
        var live = WorldSpecLoader.Load(Path.Combine(root,
            "tests/LivAy.World.Fixtures/story/h-830512.world.json"));
        var storyPlugin = new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin();
        live.LoadPlugins(storyPlugin);
        var liveInitial = live.World.Clone();

        // story.* 전 종류가 로그에 들어가게 한다 — 한 종류만 되면 나머지는 미검증이다
        LivAy.World.Plugin.StoryAdapter.SceneApplier.ApplyScene(live, LoadScene(Path.Combine(root,
            "tests/LivAy.World.Fixtures/story/s01-the-name.scene.json")), scope);
        // 빙의 장면도 넣는다 — 좌표 없는 cast가 로그를 왕복해야 한다. 왕복에서 좌표가
        // 생기면 몸 없는 인격이 칸을 차지하고, 그것은 계약이 막는 바로 그 상태다.
        LivAy.World.Plugin.StoryAdapter.SceneApplier.ApplyScene(live, LoadScene(Path.Combine(root,
            "tests/LivAy.World.Fixtures/story/s06-possession.scene.json")), scope);
        void Cmd(string type, object payload) => live.Bus.Execute(new CommandEnvelope
        {
            CommandId = $"full_{live.Bus.ExecutedLog.Count}", Type = type,
            Source = scope.Actor, Payload = payload,
        }, scope);
        Cmd(LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.BeginThinking,
            new LivAy.World.Plugin.StoryAdapter.BeginThinkingPayload
            { CharacterId = "char_el", MaxTicks = 50 });
        for (int i2 = 0; i2 < 3; i2++) live.Simulator.RunTick();
        Cmd(LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.EndThinking,
            new LivAy.World.Plugin.StoryAdapter.EndThinkingPayload { CharacterId = "char_el" });
        for (int i2 = 0; i2 < 2; i2++) live.Simulator.RunTick();

        var loggedTypes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in live.Bus.ExecutedLog)
            loggedTypes.Add(c.Type);
        True(loggedTypes.Contains(LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.EnterScene)
            && loggedTypes.Contains(LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.ApplyStateDelta)
            && loggedTypes.Contains(LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.ExitScene)
            && loggedTypes.Contains(LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.BeginThinking),
            $"로그에 story.* 여러 종류가 들어 있다: {string.Join(",", loggedTypes)}");

        LivAy.World.View.Headless.Persistence.SaveStore.Write(full, liveInitial,
            live.Bus.ExecutedLog,
            new[] { (live.World.Tick, live.World.ComputeStateHash()) },
            new[] { storyPlugin.Manifest.Id });

        // 코덱의 일은 하류가 그 필드를 쓰든 말든 **충실한 왕복**이다. 빙의한 인물의
        // "좌표 없음"은 하류가 어차피 무시해서 세계 해시로는 드러나지 않는다 —
        // 로그를 직접 읽어 못박는다. 여기가 새면 계약(spawn과 host를 함께 쓰지 않는다)이
        // 저장을 한 번 지날 때마다 조용히 무너진다.
        var decoded = LivAy.World.View.Headless.Persistence.SaveStore.ReadCommandLog(
            full, live.Registry);
        var possession = decoded.Last(c =>
            c.Type == LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.EnterScene);
        var yuna = ((LivAy.World.Plugin.StoryAdapter.EnterScenePayload)possession.Payload)
            .Cast.First(m => m.CharacterId == "char_yuna");
        True(!yuna.HasSpawn, "빙의한 인물은 좌표 없이 왕복한다 — 생기면 몸 없는 인격이 칸을 차지한다");
        Eq("char_el", yuna.HostCharacterId, "숙주가 왕복한다");

        var round = LivAy.World.View.Headless.Persistence.SaveStore.Replay(
            full, new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin());
        True(round.SetupError == null, $"준비 실패: {round.SetupError}");
        True(round.CommandsReplayed >= loggedTypes.Count,
            $"Plugin Command가 실제로 재생됐다 ({round.CommandsReplayed}건)");
        True(round.Match,
            $"Plugin 세계가 스냅샷+로그까지 전부 왕복한다 — 발산 tick {round.DivergedAtTick}, " +
            $"{round.ExpectedHash:x16} vs {round.ActualHash:x16}, " +
            $"의심 Command: {string.Join(" / ", round.SuspectCommands)}");
        Directory.Delete(full, true);

        Directory.Delete(dir, true);
        Directory.Delete(plain, true);
    }

    /// <summary>
    /// <b>좌표 없는 cast는 조용히 (0,0)에 섰다.</b> <c>member.HasSpawn ? member.Spawn : default</c>
    /// — 전원이 한 칸에 겹치고, 그 칸이 차단돼 있어도 검증이 건너뛴다(HasSpawn=false라
    /// 검사 대상이 아니었다).
    ///
    /// <c>spawnPoints</c>는 스키마에도 픽스처에도 있었지만 <b>아무도 읽지 않았다</b>
    /// (<c>WorldSpec</c>이 "지원 범위는 스키마의 부분집합"이라고 적어 뒀다). 그 자리를
    /// 채우면 런타임 배치에 LLM이 필요 없어진다 — 차단 셀·범위 밖이 원천적으로 불가능하고,
    /// 배치가 결정적이라 재생·분기가 그냥 맞는다.
    /// </summary>
    private static void SpawnPointPlacement()
    {
        var scope = new ExecScope(new ActorRef(ActorKind.Plugin, "app-shell"), "trace-spawn");

        LivAy.World.Kernel.Bootstrap.KernelRuntime Fresh()
        {
            var r = WorldSpecLoader.Load(Path.Combine(FindRepoRoot(),
                "tests/LivAy.World.Fixtures/world/spawn-points.world.json"));
            r.LoadPlugins(new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin());
            return r;
        }

        var rt = Fresh();
        Eq(4, rt.World.Regions["hall"].SpawnPoints.Count,
            "선언된 지점 4개가 읽힌다 — 그중 (2,3)은 차단이라 사용 가능은 3이다");

        CommandResult Enter(LivAy.World.Kernel.Bootstrap.KernelRuntime r,
            params string[] characterIds)
        {
            var payload = new LivAy.World.Plugin.StoryAdapter.EnterScenePayload
            { SceneId = "s", RegionId = "hall" };
            foreach (var id in characterIds)
                payload.Cast.Add(new LivAy.World.Plugin.StoryAdapter.CastMember
                { CharacterId = id, TemplateId = "npc.a" });
            return r.Bus.Execute(new CommandEnvelope
            {
                CommandId = "sp", Type = LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.EnterScene,
                Source = scope.Actor, Payload = payload,
            }, scope);
        }

        GridPos PosOf(LivAy.World.Kernel.Bootstrap.KernelRuntime r, string characterId) =>
            r.World.Components.Store<GridPosition>().Get(
                LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin
                    .FindCharacter(r.World, characterId)!.Value).Value;

        Eq(CommandStatus.Success, Enter(rt, "c_a", "c_b").Status, "좌표 없이 등장한다");
        // 선언 순서대로 받는다 — 정렬하지 않는다. (2,3)은 차단돼 있어 건너뛴다.
        Eq(new GridPos(1, 1), PosOf(rt, "c_a"), "첫 인물은 첫 지점");
        Eq(new GridPos(4, 4), PosOf(rt, "c_b"), "차단된 지점은 건너뛴다");
        True(PosOf(rt, "c_a") != PosOf(rt, "c_b"), "겹치지 않는다 — 전에는 둘 다 (0,0)이었다");

        // 이미 서 있는 칸은 다시 주지 않는다
        var again = Enter(rt, "c_c");
        Eq(CommandStatus.Success, again.Status, $"이어서 등장: {again.ErrorCode}");
        Eq(new GridPos(6, 6), PosOf(rt, "c_c"), "남은 지점을 받는다");

        // 지점이 모자라면 **거절한다** — 조용히 겹쳐 세우지 않는다
        var overflow = Enter(rt, "c_d");
        Eq("STORY_NO_SPAWN_POINT", overflow.ErrorCode,
            "지점이 다 차면 거절 — 전에는 (0,0)에 겹쳐 세웠다");

        // 좌표를 준 인물은 그대로 간다 (지점을 쓰지 않는다)
        var explicitRt = Fresh();
        var withSpawn = new LivAy.World.Plugin.StoryAdapter.EnterScenePayload
        { SceneId = "s", RegionId = "hall" };
        withSpawn.Cast.Add(new LivAy.World.Plugin.StoryAdapter.CastMember
        { CharacterId = "c_x", TemplateId = "npc.a", HasSpawn = true, Spawn = new GridPos(7, 7) });
        Eq(CommandStatus.Success, explicitRt.Bus.Execute(new CommandEnvelope
        {
            CommandId = "sp2", Type = LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.EnterScene,
            Source = scope.Actor, Payload = withSpawn,
        }, scope).Status, "명시 좌표는 그대로");
        Eq(new GridPos(7, 7), PosOf(explicitRt, "c_x"), "저작된 좌표가 지점보다 우선한다");

        // 배치가 결정적이다 — 같은 장면이 같은 자리를 낸다
        var repeat = Fresh();
        Enter(repeat, "c_a", "c_b");
        Eq(new GridPos(1, 1), PosOf(repeat, "c_a"), "재실행이 같은 자리를 낸다");
        Eq(new GridPos(4, 4), PosOf(repeat, "c_b"), "재실행이 같은 자리를 낸다");
    }

    private sealed class FakeScenePayloadTransport : LivAy.World.Shell.Unity2D.IScenePayloadTransport
    {
        private readonly Queue<string> _responses = new();

        public List<string> Requests { get; } = new();
        public Exception FailWith;

        public void Enqueue(string json) => _responses.Enqueue(json);

        public Task<string> FetchAsync(string requestBody)
        {
            Requests.Add(requestBody);
            if (FailWith != null)
                return Task.FromException<string>(FailWith);
            return Task.FromResult(_responses.Count > 0 ? _responses.Dequeue() : "{}");
        }
    }

    /// <summary>
    /// 서버가 만든 장면을 받아 적용한다 — 앱 셸이 망을 전담하는 자리(D-10).
    ///
    /// <b>SceneSequence와 같은 규칙을 지키는지가 요점이다.</b> 같은 장면을 두 번 적용하면
    /// 인물이 둘이 되고 감정이 두 번 덮이며, Edit 모드에서 전진해 버리면 그 장면이 영영
    /// 유실된다. 장면이 자산에서 오느냐 망에서 오느냐만 다르지 규칙은 같아야 한다.
    /// </summary>
    private sealed class FakeSceneImageTransport : LivAy.World.Shell.Unity2D.ISceneImageTransport
    {
        public readonly List<string> Requests = new();
        public TaskCompletionSource<string> Pending = new();
        public Task<string> GenerateAsync(string body)
        {
            Requests.Add(body);
            return Pending.Task;
        }
    }

    private static void SceneImageGeneration()
    {
        var transport = new FakeSceneImageTransport();
        var source = new LivAy.World.Shell.Unity2D.SceneImageSource(transport);
        var first = source.GenerateAsync("session\"1", "scene\n1", "anime");
        var duplicate = source.GenerateAsync("session\"1", "scene\n1", "realistic");
        True(ReferenceEquals(first, duplicate), "진행 중 요청을 공유한다");
        Eq(1, transport.Requests.Count, "중복 유료 요청 없음");
        var sent = System.Text.Json.Nodes.JsonNode.Parse(transport.Requests[0])!;
        Eq("session\"1", (string?)sent["session_id"], "JSON 문자열 이스케이프");
        Eq("scene\n1", (string?)sent["scene_id"], "실제 장면 id 전송");
        Eq("anime", (string?)sent["style"], "첫 요청 화풍 유지");
        transport.Pending.SetResult("{\"image_url\":\"https://example.com/scene.webp\"}");
        Eq("https://example.com/scene.webp", first.GetAwaiter().GetResult(), "생성 URL 해석");
        True(ReferenceEquals(first, source.GenerateAsync("session\"1", "scene\n1", "anime")),
            "다운로드 실패·장면 재방문 시 URL 재사용");
        Eq(1, transport.Requests.Count, "완료 후에도 재과금 없음");

        transport.Pending = new();
        var failed = source.GenerateAsync("session-2", "scene\n1", "anime");
        Eq(2, transport.Requests.Count, "다른 세션의 같은 장면은 분리한다");
        transport.Pending.SetException(new TimeoutException("서버 완료 여부 불명"));
        try { failed.GetAwaiter().GetResult(); throw new Exception("실패가 필요하다"); }
        catch (TimeoutException) { }
        True(ReferenceEquals(failed, source.GenerateAsync("session-2", "scene\n1", "anime")),
            "불명확한 실패도 자동 유료 재시도하지 않는다");
        Eq(2, transport.Requests.Count, "실패 후 추가 요청 없음");

        transport.Pending = new();
        var invalid = source.GenerateAsync("session-2", "scene-2", "anime");
        transport.Pending.SetResult("{\"image_url\":\"http://example.com/insecure.webp\"}");
        bool rejected = false;
        try { invalid.GetAwaiter().GetResult(); }
        catch (FormatException) { rejected = true; }
        True(rejected, "HTTPS가 아닌 이미지 URL 거절");
    }

    private static void RemoteScene()
    {
        string root = FindRepoRoot();
        var scope = new ExecScope(new ActorRef(ActorKind.Plugin, "app-shell"), "trace-remote");

        LivAy.World.Kernel.Transactions.WorldHost NewHost()
        {
            var rt = WorldSpecLoader.Load(Path.Combine(root,
                "tests/LivAy.World.Fixtures/story/h-830512.world.json"));
            return new LivAy.World.Kernel.Transactions.WorldHost(rt,
                new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin());
        }

        string SceneJson(string sceneId) =>
            "{\"sceneId\":\"" + sceneId + "\",\"regionId\":\"cottage\"," +
            "\"cast\":[{\"characterId\":\"char_el\",\"templateId\":\"\"}]," +
            "\"stateDeltas\":[{\"characterId\":\"char_el\"," +
            "\"emotions\":{\"joy\":0,\"anger\":10,\"sadness\":80,\"pleasure\":0}}]}";

        var host = NewHost();
        var transport = new FakeScenePayloadTransport();
        var warnings = new List<string>();
        var source = new LivAy.World.Shell.Unity2D.RemoteSceneSource(transport, warnings.Add);

        // 요청에 지역 목록이 실린다 — 서버가 지도를 저장하지 않으므로 이것이 유일한 근거다
        transport.Enqueue(SceneJson("s_remote_1"));
        True(source.PollAsync(host, "sess-1", scope).GetAwaiter().GetResult(), "첫 장면이 적용된다");
        Eq("s_remote_1", source.AppliedSceneId, "적용한 장면을 기억한다");

        var sent = System.Text.Json.Nodes.JsonNode.Parse(transport.Requests[0])!.AsObject();
        Eq("sess-1", (string?)sent["sessionId"], "세션 id를 보낸다");
        var regions = sent["regions"]!.AsArray();
        True(regions.Count >= 6, $"지역 목록을 함께 보낸다: {regions.Count}개");
        var hall = regions.First(n => (string?)n!["regionId"] == "audience_hall")!;
        True(((string?)hall["description"] ?? "").Contains("알현실"),
            $"지역 서술이 실린다 — 없으면 서버가 id의 철자로 짐작한다: '{(string?)hall["description"]}'");

        // 같은 장면이 다시 와도 적용하지 않는다
        transport.Enqueue(SceneJson("s_remote_1"));
        True(!source.PollAsync(host, "sess-1", scope).GetAwaiter().GetResult(),
            "같은 장면은 다시 적용하지 않는다 — 인물이 둘이 되고 감정이 두 번 덮인다");
        Eq(1, host.Live.World.Entities.AliveCount, "인물이 늘지 않았다");

        // 새 장면은 적용한다
        transport.Enqueue(SceneJson("s_remote_2"));
        True(source.PollAsync(host, "sess-1", scope).GetAwaiter().GetResult(), "새 장면은 적용된다");
        Eq("s_remote_2", source.AppliedSceneId, "전진했다");

        // Edit 모드면 전진하지 않는다 — 편집이 끝나면 같은 장면이 다시 시도된다
        host.EnterEditMode();
        transport.Enqueue(SceneJson("s_remote_3"));
        True(!source.PollAsync(host, "sess-1", scope).GetAwaiter().GetResult(), "Edit 중에는 보류");
        Eq("s_remote_2", source.AppliedSceneId,
            "커서가 전진하지 않는다 — 전진하면 그 장면이 영영 유실된다");
        True(warnings.Exists(w => w.Contains("WORLD_IN_EDIT_MODE")),
            $"이유가 남는다: {string.Join(" / ", warnings)}");

        host.EnterPlayMode();
        transport.Enqueue(SceneJson("s_remote_3"));
        True(source.PollAsync(host, "sess-1", scope).GetAwaiter().GetResult(),
            "Play 복귀 후 보류됐던 장면이 이어진다");
        Eq("s_remote_3", source.AppliedSceneId, "이제 전진했다");

        // 망 실패는 적용 상태를 바꾸지 않는다
        int before = transport.Requests.Count;
        transport.FailWith = new Exception("연결 끊김");
        True(!source.PollAsync(host, "sess-1", scope).GetAwaiter().GetResult(), "실패는 false");
        Eq("s_remote_3", source.AppliedSceneId, "실패해도 적용 상태는 그대로다");
        True(transport.Requests.Count == before + 1, "요청은 나갔다");
        transport.FailWith = null;

        // 해석 실패도 마찬가지 — 삼키지 않고 남긴다
        warnings.Clear();
        transport.Enqueue("이건 JSON이 아니다");
        True(!source.PollAsync(host, "sess-1", scope).GetAwaiter().GetResult(), "해석 실패는 false");
        True(warnings.Count > 0, "이유를 남긴다");

        // 서술에 따옴표·개행이 있어도 요청이 깨지지 않는다
        var quoted = NewHost();
        quoted.Live.World.Regions["cottage"].Description = "따옴표 \" 와 줄바꿈\n이 있는 서술";
        string body = LivAy.World.Shell.Unity2D.RemoteSceneSource.BuildRequest(quoted, "s\"1");
        var reparsed = System.Text.Json.Nodes.JsonNode.Parse(body)!.AsObject();
        Eq("s\"1", (string?)reparsed["sessionId"], "따옴표가 든 세션 id도 살아 넘어간다");
        var cottage = reparsed["regions"]!.AsArray()
            .First(n => (string?)n!["regionId"] == "cottage")!;
        Eq("따옴표 \" 와 줄바꿈\n이 있는 서술", (string?)cottage["description"],
            "서술의 따옴표·개행이 그대로 왕복한다");
    }

    private static void WorldRegistration()
    {
        var transport = new FakeRegistryTransport();
        var warnings = new List<string>();
        var registrar = new LivAy.World.Shell.Unity2D.WorldRegistrar(transport, warn: warnings.Add);

        True(!registrar.IsReady("w1"), "등록 전에는 준비되지 않았다");

        // 성공 — 한 번만 부른다
        True(registrar.EnsureRegisteredAsync("w1").GetAwaiter().GetResult(), "등록 성공");
        True(registrar.IsReady("w1"), "준비됐다");
        Eq(1, registrar.RegisterCalls, "한 번 불렀다");
        True(registrar.EnsureRegisteredAsync("w1").GetAwaiter().GetResult(), "이미 됐으면 true");
        Eq(1, registrar.RegisterCalls, "성공한 세계를 다시 등록하지 않는다 — 5초 주기로 서버를 때리면 안 된다");
        var sent = System.Text.Json.Nodes.JsonNode.Parse(transport.Posts[0])!.AsObject();
        Eq("w1", (string?)sent["worldId"], "worldId를 담는다");
        Eq("private", (string?)sent["visibility"], "기본 공개 범위는 private");
        True(sent["parentWorldId"] == null, "계보가 없으면 필드를 아예 넣지 않는다");


        // 재시도 대상 실패 — 등록 표시를 남기지 않는다
        transport.FailNextStatus = 503;
        True(!registrar.EnsureRegisteredAsync("w2").GetAwaiter().GetResult(), "실패는 false");
        True(!registrar.IsReady("w2"), "실패한 세계는 준비되지 않았다");
        True(warnings.Any(w => w.Contains("재시도")), "재시도할 실패임을 알린다");
        True(registrar.EnsureRegisteredAsync("w2").GetAwaiter().GetResult(), "다음 주기에 다시 시도해 성공");
        Eq(3, registrar.RegisterCalls, "재시도가 실제로 호출됐다");

        // 403 — 남의 세계다. 재시도하지 않는다.
        transport.FailNextStatus = 403;
        True(!registrar.EnsureRegisteredAsync("w3").GetAwaiter().GetResult(), "403은 false");
        True(registrar.IsForbidden("w3"), "거절로 기록한다");
        int callsAfterForbidden = registrar.RegisterCalls;
        True(!registrar.EnsureRegisteredAsync("w3").GetAwaiter().GetResult(), "다시 불러도 false");
        Eq(callsAfterForbidden, registrar.RegisterCalls,
            "403은 재시도하지 않는다 — 기다려도 소유자가 바뀌지 않는다");
        True(warnings.Any(w => w.Contains("다른 소유자")), "이유를 알린다");

        // 겹침 방지
        var gate = new TaskCompletionSource<bool>();
        transport.Gate = gate;
        var first = registrar.EnsureRegisteredAsync("w4");
        var second = registrar.EnsureRegisteredAsync("w4");
        True(ReferenceEquals(first, second), "겹친 등록은 같은 작업을 공유한다");
        gate.SetResult(true);
        True(first.GetAwaiter().GetResult(), "등록 성공");
        Eq(callsAfterForbidden + 1, registrar.RegisterCalls, "겹쳐 불렀어도 한 번만 등록한다");

        // 분기로 생긴 세계는 계보를 함께 보낸다 — 서버가 "계보의 잎부터 지운다"를 계산한다
        True(registrar.EnsureRegisteredAsync("w1-child", "w1").GetAwaiter().GetResult(),
            "자식 등록");
        var childSent = System.Text.Json.Nodes.JsonNode.Parse(transport.Posts[^1])!.AsObject();
        Eq("w1", (string?)childSent["parentWorldId"], "부모를 가리킨다");
    }

    private sealed class FakeRegistryTransport : LivAy.World.Shell.Unity2D.IWorldRegistryTransport
    {
        public List<string> Posts = new();
        public int FailNextStatus;
        public TaskCompletionSource<bool>? Gate;

        public async Task<string> RegisterAsync(string json)
        {
            if (Gate != null)
                await Gate.Task;
            if (FailNextStatus != 0)
            {
                int status = FailNextStatus;
                FailNextStatus = 0;
                throw new LivAy.World.Shell.Unity2D.WorldRegistryException(status, "{}");
            }
            Posts.Add(json);
            return "{\"worldId\":\"w\",\"ownerUid\":\"u1\",\"visibility\":\"private\"}";
        }
    }

    /// <summary>
    /// 재실 신고. **신고하는 쪽이 없어서** 서버의 `world_occupancy` 표가 늘 비어 있었고,
    /// 그 위에 세운 둘이 함께 헛돌았다 — R-13의 구조적 강제와 "재실자가 있는 세계는
    /// 내리지 않는다"는 하역 가드. 비아토레가 안에 있는 세계도 후보로 올라올 수 있었다.
    ///
    /// **이동은 진입 한 번이다.** 서버가 문서 하나를 덮어쓰므로 A를 먼저 비울 이유가
    /// 없다 — 비우고 진입이 실패하면 유일한 존재가 어디에도 없게 된다 (D-3 ①).
    /// </summary>
    private static void WorldPresenceReporting()
    {
        var transport = new FakePresenceTransport();
        var warnings = new List<string>();
        var presence = new LivAy.World.Shell.Unity2D.WorldPresence(transport, warnings.Add);

        True(!presence.IsPresentIn("w1"), "신고 전에는 어디에도 없다");

        True(presence.EnsurePresentAsync("w1").GetAwaiter().GetResult(), "진입 신고");
        Eq("w1", presence.CurrentWorldId, "서버가 아는 세계가 바뀐다");
        Eq(1, presence.EnterCalls, "한 번 불렀다");
        True(presence.EnsurePresentAsync("w1").GetAwaiter().GetResult(), "이미 그 세계면 true");
        Eq(1, presence.EnterCalls, "같은 세계를 다시 신고하지 않는다");

        // 이동 — 진입만 부른다. 퇴장은 부르지 않는다(서버가 한 번의 쓰기로 옮긴다).
        True(presence.EnsurePresentAsync("w2").GetAwaiter().GetResult(), "다른 세계로 이동");
        Eq("w2", presence.CurrentWorldId, "옮겨졌다");
        Eq(2, presence.EnterCalls, "진입 한 번 더");
        Eq(0, transport.Leaves.Count, "이동에는 퇴장을 부르지 않는다 — 먼저 비우면 유일한 존재가 사라진다");

        // 진입 실패 — 상태를 바꾸지 않는다
        transport.FailNext = true;
        True(!presence.EnsurePresentAsync("w3").GetAwaiter().GetResult(), "실패는 false");
        Eq("w2", presence.CurrentWorldId, "실패하면 서버가 아는 세계도 그대로다");
        True(warnings.Any(w => w.Contains("진입 신고 실패")), "실패를 알린다");
        True(presence.EnsurePresentAsync("w3").GetAwaiter().GetResult(), "다음 주기에 다시 시도해 성공");

        // 겹침 방지
        var gate = new TaskCompletionSource<bool>();
        transport.Gate = gate;
        var first = presence.EnsurePresentAsync("w4");
        var second = presence.EnsurePresentAsync("w4");
        True(ReferenceEquals(first, second), "겹친 신고는 같은 작업을 공유한다");
        gate.SetResult(true);
        True(first.GetAwaiter().GetResult(), "신고 성공");

        // 종료 — 자리를 비운다
        int before = presence.EnterCalls;
        True(presence.LeaveAsync().GetAwaiter().GetResult(), "퇴장");
        Eq("w4", transport.Leaves[^1], "마지막에 있던 세계를 비운다");
        True(presence.CurrentWorldId == null, "이제 아무 세계에도 없다");
        Eq(before, presence.EnterCalls, "퇴장이 진입을 부르지 않는다");
        True(presence.LeaveAsync().GetAwaiter().GetResult(), "두 번째 퇴장은 할 일이 없다");
        Eq(1, transport.Leaves.Count, "빈 상태에서는 서버를 부르지 않는다");
    }

    private sealed class FakePresenceTransport : LivAy.World.Shell.Unity2D.IWorldPresenceTransport
    {
        public List<string> Enters = new();
        public List<string> Leaves = new();
        public bool FailNext;
        public TaskCompletionSource<bool>? Gate;

        public async Task<string> EnterAsync(string worldId)
        {
            if (Gate != null)
                await Gate.Task;
            if (FailNext)
            {
                FailNext = false;
                throw new IOException("simulated enter failure");
            }
            Enters.Add(worldId);
            return "{\"worldId\":\"" + worldId + "\",\"leftWorldId\":null}";
        }

        public Task<string> LeaveAsync(string worldId)
        {
            Leaves.Add(worldId);
            return Task.FromResult("{}");
        }
    }

    /// <summary>
    /// `Persistence.Save=false`는 스키마에 있고 `world.spawn`이 받아들이는 값인데
    /// **스냅샷이 그 값을 지키지 않는다.** 받아 두고 무시하면 "저장되지 않는다"고 믿고
    /// 대량으로 만든 엔티티가 전부 스냅샷에 실린다 — 믿음과 동작이 갈리는 자리다.
    ///
    /// 지키지 못할 약속은 받지 않는다. 구현하면 이 거절을 푼다.
    /// </summary>
    private static void PersistenceNotHonored()
    {
        var host = CreateHost();
        var scope = new ExecScope(new ActorRef(ActorKind.System, "seed"), "trace-persist");

        // save=true는 그대로 통한다 — 기본값이므로 기존 세계가 영향받지 않는다
        var ok = host.Live.Bus.Execute(new CommandEnvelope
        {
            CommandId = "p-ok", Type = CoreCommands.SpawnEntity, Source = scope.Actor,
            Payload = new SpawnEntityPayload
            {
                RegionId = "main", Pos = new GridPos(1, 1),
                Components = { new LivAy.World.Kernel.Domain.Components.Persistence { Save = true } },
            },
        }, scope);
        Eq(CommandStatus.Success, ok.Status, $"save=true는 통과: {ok.ErrorCode}");

        var rejected = host.Live.Bus.Execute(new CommandEnvelope
        {
            CommandId = "p-no", Type = CoreCommands.SpawnEntity, Source = scope.Actor,
            Payload = new SpawnEntityPayload
            {
                RegionId = "main", Pos = new GridPos(2, 2),
                Components = { new LivAy.World.Kernel.Domain.Components.Persistence { Save = false } },
            },
        }, scope);
        True(rejected.Status != CommandStatus.Success, "save=false 스폰은 거절된다");
        Eq(ErrorCodes.PersistenceUnsupported, rejected.ErrorCode, "이유가 분명하다");

        // set_component 경로도 같은 게이트를 지난다
        var entity = ok.CreatedEntities[0];
        var setRejected = host.Live.Bus.Execute(new CommandEnvelope
        {
            CommandId = "p-set", Type = CoreCommands.SetComponent, Source = scope.Actor,
            Payload = new SetComponentPayload
            {
                Entity = entity,
                Component = new LivAy.World.Kernel.Domain.Components.Persistence { Save = false },
            },
        }, scope);
        True(setRejected.Status != CommandStatus.Success, "나중에 붙이는 경로도 거절된다");
        Eq(ErrorCodes.PersistenceUnsupported, setRejected.ErrorCode, "같은 이유다");
    }

    /// <summary>
    /// 저작된 장면을 순서대로 적용하는 앱 셸 경로. **파서와 적용기는 있는데 부르는 쪽이
    /// 없었다** — 장면은 테스트 안에서만 세계에 닿았다. 여기가 그 호출자다.
    ///
    /// 셋을 고정한다: **순서대로** / **한 번만**(장면은 스폰과 상태 변경을 담으므로 두 번
    /// 적용하면 인물이 둘이 되고 감정이 두 번 덮인다) / **Edit 중에는 전진하지 않는다**
    /// (커널이 거절하고 앱 셸이 큐잉한다 — 설정 분석 §7).
    /// </summary>
    private static void SceneSequenceApply()
    {
        string root = FindRepoRoot();
        string dir = "tests/LivAy.World.Fixtures/story/";
        var rt = WorldSpecLoader.Load(Path.Combine(root, dir + "h-830512.world.json"));
        rt.LoadPlugins(new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin());
        var host = new LivAy.World.Kernel.Transactions.WorldHost(rt);
        var scope = new ExecScope(new ActorRef(ActorKind.Plugin, "app-shell"), "trace-seq");

        var scenes = new List<LivAy.World.Plugin.StoryAdapter.ScenePayload>();
        foreach (var name in new[] { "s01-the-name", "s02-audience", "s03-mother-room" })
            scenes.Add(LivAy.World.Shell.Unity2D.ScenePayloadLoader.Load(
                Path.Combine(root, dir + name + ".scene.json")));

        var warnings = new List<string>();
        var seq = new LivAy.World.Shell.Unity2D.SceneSequence(scenes, warnings.Add);

        Eq(scenes[0].SceneId, seq.NextSceneId, "첫 장면부터 간다");

        // Edit 모드 — 적용하지 않고 커서도 두지 않는다 (큐잉)
        host.EnterEditMode();
        var held = seq.ApplyNext(host, scope);
        True(held != null && !held.Applied, "Edit 중에는 적용되지 않는다");
        Eq(ErrorCodes.WorldInEditMode, held.ErrorCode, "이유가 분명하다");
        Eq(0, seq.AppliedCount, "적용된 장면 없음");
        Eq(scenes[0].SceneId, seq.NextSceneId, "**커서가 그대로다** — 편집이 끝나면 같은 장면을 다시 시도한다");

        True(host.EnterPlayMode().Ok, "편집 종료");

        var first = seq.ApplyNext(host, scope);
        True(first.Applied, $"첫 장면 적용: {first.ErrorCode}");
        Eq(1, seq.AppliedCount, "하나 적용됐다");
        Eq(scenes[1].SceneId, seq.NextSceneId, "다음으로 전진한다");
        True(first.CommandsIssued > 0, "명령이 실제로 나갔다 — 세계에 닿았다");
        int entitiesAfterFirst = host.Live.World.Entities.AliveCount;
        True(entitiesAfterFirst > 0, "인물이 세계에 섰다");

        // 나머지를 끝까지
        while (!seq.IsComplete)
        {
            var r = seq.ApplyNext(host, scope);
            True(r == null || r.Applied, $"적용 실패: {r?.ErrorCode}");
        }
        Eq(3, seq.AppliedCount, "세 장면 모두 적용");
        True(seq.NextSceneId == null, "남은 장면이 없다");
        True(seq.ApplyNext(host, scope) == null, "끝난 뒤에는 아무 일도 하지 않는다");

        // 같은 sceneId가 두 번 들어오면 건너뛴다 — 두 번 적용하면 인물이 둘이 된다
        var dup = new LivAy.World.Shell.Unity2D.SceneSequence(
            new List<LivAy.World.Plugin.StoryAdapter.ScenePayload> { scenes[0], scenes[0] },
            warnings.Add);
        var rt2 = WorldSpecLoader.Load(Path.Combine(root, dir + "h-830512.world.json"));
        rt2.LoadPlugins(new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin());
        var host2 = new LivAy.World.Kernel.Transactions.WorldHost(rt2);

        True(dup.ApplyNext(host2, scope).Applied, "첫 적용");
        int after = host2.Live.World.Entities.AliveCount;
        dup.ApplyNext(host2, scope);
        Eq(after, host2.Live.World.Entities.AliveCount,
            "두 번째는 건너뛴다 — 다시 적용하면 인물이 둘이 된다");
        Eq(1, dup.AppliedCount, "적용 수는 하나");
        True(warnings.Any(w => w.Contains("중복")), "건너뛴 것을 조용히 넘기지 않는다");
    }

    /// <summary>
    /// 서사 의도 → 좌표. **저작 시점 도구이고 런타임에 없다** — 그래서 재생 때 다시 부를
    /// 일이 없고 결정론이 구조로 지켜진다.
    ///
    /// 핵심은 생성이 아니라 **검증**이다. LLM 응답을 그대로 믿으면 인물이 벽 안에 서거나
    /// 몸 없는 인격이 칸을 차지한다. 저작 시점이므로 **거절하고 사람이 고치게 한다** —
    /// 조용히 옮기면 보고 있는 사람이 문제를 못 본다.
    /// </summary>
    private static void SceneGeneration()
    {
        var world = WorldSpecLoader.Load(Path.Combine(FindRepoRoot(),
            "tests/LivAy.World.Fixtures/world/authored-village.world.json")).World;

        var intent = new LivAy.World.View.Headless.Authoring.SceneGenerator.SceneIntent
        {
            SceneId = "gen-1",
            Goal = "광장에서 마주친다",
            Cast =
            {
                new LivAy.World.View.Headless.Authoring.SceneGenerator.CastIntent
                    { CharacterId = "c_ada", TemplateId = "npc.villager" },
                new LivAy.World.View.Headless.Authoring.SceneGenerator.CastIntent
                    { CharacterId = "c_ghost", TemplateId = "npc.villager",
                      HostCharacterId = "c_ada" },
            },
        };

        // 정상 — 몸 있는 인물만 좌표를 받는다
        var ok = Generate(world, intent, Placement(("c_ada", 2, 2)));
        True(ok.Ok, $"생성: {ok.Error}");
        var payload = ok.Payload!;
        Eq("gen-1", (string?)payload["sceneId"], "sceneId는 의도에서 온다");
        Eq("main", (string?)payload["regionId"], "regionId는 LLM이 정한다");
        var cast = payload["cast"]!.AsArray();
        Eq(2, cast.Count, "두 인물 모두 담긴다");
        Eq(2, (int?)cast[0]!["spawn"]!["x"], "몸 있는 인물은 좌표를 갖는다");
        True(cast[1]!["spawn"] == null, "빙의한 인격은 좌표가 없다");
        Eq("c_ada", (string?)cast[1]!["hostCharacterId"], "대신 숙주를 가리킨다");

        // 차단 셀 — authored-village는 (8,8)~(10,8)이 막혀 있다
        var blocked = Generate(world, intent, Placement(("c_ada", 8, 8)));
        True(!blocked.Ok, "차단된 칸은 거절된다");
        True(blocked.Error!.Contains("차단"), $"이유가 분명하다: {blocked.Error}");

        // 범위 밖
        var oob = Generate(world, intent, Placement(("c_ada", 999, 999)));
        True(!oob.Ok, "범위 밖은 거절된다");
        True(oob.Error!.Contains("범위 밖"), $"이유가 분명하다: {oob.Error}");

        // LLM에 지도가 실제로 실려 가는가. **서술이 없으면 LLM은 id의 철자로 짐작할
        // 수밖에 없다** — 튜토리얼이 도는 것은 id가 우연히 영단어라서이고, backend가
        // 보내는 장소는 자연어(current_site.region/place)라 그 짐작이 곧 깨진다.
        var storyWorld = WorldSpecLoader.Load(Path.Combine(FindRepoRoot(),
            "tests/LivAy.World.Fixtures/story/h-830512.world.json")).World;
        var capture = new CapturingLlmClient(new System.Text.Json.Nodes.JsonObject
        {
            ["regionId"] = "audience_hall",
            ["placements"] = new System.Text.Json.Nodes.JsonArray
            {
                new System.Text.Json.Nodes.JsonObject
                    { ["characterId"] = "c_ada", ["x"] = 2, ["y"] = 2 },
            },
        });
        var seen = LivAy.World.View.Headless.Authoring.SceneGenerator.Generate(
            storyWorld,
            new LivAy.World.View.Headless.Authoring.SceneGenerator.SceneIntent
            {
                SceneId = "gen-2", Goal = "알현실에서 왕을 만난다",
                Cast =
                {
                    new LivAy.World.View.Headless.Authoring.SceneGenerator.CastIntent
                        { CharacterId = "c_ada", TemplateId = "npc.villager" },
                },
            },
            capture);
        True(seen.Ok, $"생성: {seen.Error}");
        var sentRegions = capture.Last!.Context["regions"]!.AsArray();
        var hall = sentRegions.First(n => (string?)n!["regionId"] == "audience_hall")!;
        True(((string?)hall["description"] ?? "").Contains("알현실"),
            $"지역 서술이 LLM에 실려 간다: '{(string?)hall["description"]}'");

        // 빙의한 인격에 좌표를 주면 거절 — 몸 없는 인격이 칸을 차지한다
        var possessed = Generate(world, intent, Placement(("c_ada", 2, 2), ("c_ghost", 3, 3)));
        True(!possessed.Ok, "빙의 인격의 좌표는 거절된다");
        True(possessed.Error!.Contains("빙의"), $"이유가 분명하다: {possessed.Error}");

        // 몸 있는 인물의 좌표 누락 — 조용히 빼지 않는다
        var missing = Generate(world, intent, Placement());
        True(!missing.Ok, "좌표 없는 인물은 거절된다");
        True(missing.Error!.Contains("좌표가 없다"), $"이유가 분명하다: {missing.Error}");

        // 없는 지역
        var badRegion = new System.Text.Json.Nodes.JsonObject
        {
            ["regionId"] = "nowhere",
            ["placements"] = new System.Text.Json.Nodes.JsonArray(),
        };
        var region = Generate(world, intent, badRegion);
        True(!region.Ok, "없는 지역은 거절된다");
        True(region.Error!.Contains("없는 지역"), $"이유가 분명하다: {region.Error}");

        // LLM이 답하지 않으면 — 삼키지 않는다
        var noFixture = LivAy.World.View.Headless.Authoring.SceneGenerator.Generate(
            world, intent,
            new LivAy.World.View.Headless.Agent.MockLlmClient(
                new Dictionary<string, System.Text.Json.Nodes.JsonObject>()));
        True(!noFixture.Ok && noFixture.Error!.Contains("LLM"), "LLM 실패를 그대로 올린다");

        // 생성물이 실제로 적용되는가 — 이 도구의 진짜 판정이다.
        // 만든 JSON을 운영 파서(`Shell/ScenePayloadLoader`)로 읽어 세계에 적용한다.
        var rt = WorldSpecLoader.Load(Path.Combine(FindRepoRoot(),
            "tests/LivAy.World.Fixtures/world/authored-village.world.json"));
        rt.LoadPlugins(new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin());
        var host = new LivAy.World.Kernel.Transactions.WorldHost(rt);
        int before = host.Live.World.Entities.AliveCount;
        int positionedBefore = host.Live.World.Components
            .Store<LivAy.World.Kernel.Domain.Components.GridPosition>().Ordered().Count();

        var parsed = LivAy.World.Shell.Unity2D.ScenePayloadLoader.Parse(
            ok.Payload!.ToJsonString());
        var applyResult = LivAy.World.Plugin.StoryAdapter.SceneApplier.ApplyScene(
            host, parsed, new ExecScope(new ActorRef(ActorKind.Plugin, "app-shell"), "trace-gen"));

        True(applyResult.Applied, $"생성물이 적용된다: {applyResult.ErrorCode}");

        // **빙의한 인격도 엔티티로 존재한다** — 감정·관계가 인격별로 관리되므로.
        // 없는 것은 몸이다: `GridPosition`을 갖지 않는다(계약: spawn과 hostCharacterId를
        // 함께 쓰지 않는다). 그래서 엔티티는 둘 늘고 좌표는 하나만 는다.
        Eq(before + 2, host.Live.World.Entities.AliveCount, "두 인격 모두 존재한다");
        Eq(positionedBefore + 1,
            host.Live.World.Components.Store<LivAy.World.Kernel.Domain.Components.GridPosition>()
                .Ordered().Count(),
            "칸을 차지하는 것은 몸 있는 인물 하나뿐이다");
        Eq(0, applyResult.Warnings.Count,
            $"거절 없이 적용된다: {string.Join(" / ", applyResult.Warnings)}");

        // story_manager 소유 필드는 **만들지 않고 옮긴다.** 지어내면 감정·사건 단계의
        // 두 번째 출처가 생기고, 둘이 갈렸을 때 어느 쪽이 맞는지 판단할 근거가 없다.
        intent.Story = new System.Text.Json.Nodes.JsonObject
        {
            ["flags"] = new System.Text.Json.Nodes.JsonArray
            {
                new System.Text.Json.Nodes.JsonObject
                    { ["flagId"] = "met_elder", ["value"] = true },
            },
        };
        var carried = Generate(world, intent, Placement(("c_ada", 2, 2)));
        True(carried.Ok, $"story 블록이 있어도 생성된다: {carried.Error}");
        Eq("met_elder", (string?)carried.Payload!["flags"]![0]!["flagId"],
            "story 값이 그대로 실린다");

        // 좌표 축이 만드는 필드를 story 블록으로 덮으려 하면 거절한다
        intent.Story = new System.Text.Json.Nodes.JsonObject { ["regionId"] = "elsewhere" };
        var overwrite = Generate(world, intent, Placement(("c_ada", 2, 2)));
        True(!overwrite.Ok, "축이 만드는 필드는 story 블록이 못 덮는다");

        // 계약이 additionalProperties=false다 — 모르는 키가 섞이면 파서 대조가 깨진다
        intent.Story = new System.Text.Json.Nodes.JsonObject { ["mood"] = "dark" };
        var unknown = Generate(world, intent, Placement(("c_ada", 2, 2)));
        True(!unknown.Ok && unknown.Error!.Contains("알 수 없는"),
            $"모르는 필드는 거절된다: {unknown.Error}");
        intent.Story = null;
    }

    /// <summary>
    /// 요청을 붙잡아 두는 LLM. <b>프롬프트에 무엇이 실려 가는지</b>를 보기 위한 것이다 —
    /// 모의 응답만 돌려주는 클라이언트로는 컨텍스트가 비어 있어도 테스트가 통과한다.
    /// </summary>
    private sealed class CapturingLlmClient : LivAy.World.View.Headless.Agent.ILlmClient
    {
        private readonly System.Text.Json.Nodes.JsonObject _response;

        public CapturingLlmClient(System.Text.Json.Nodes.JsonObject response) =>
            _response = response;

        public LivAy.World.View.Headless.Agent.LlmRequest? Last { get; private set; }

        public LivAy.World.View.Headless.Agent.LlmResult Complete(
            LivAy.World.View.Headless.Agent.LlmRequest request)
        {
            Last = request;
            return new LivAy.World.View.Headless.Agent.LlmResult
            {
                Json = (System.Text.Json.Nodes.JsonObject)_response.DeepClone(),
            };
        }
    }

    private static System.Text.Json.Nodes.JsonObject Placement(
        params (string Character, int X, int Y)[] placements)
    {
        var arr = new System.Text.Json.Nodes.JsonArray();
        foreach (var (character, x, y) in placements)
            arr.Add(new System.Text.Json.Nodes.JsonObject
            {
                ["characterId"] = character, ["x"] = x, ["y"] = y,
            });
        return new System.Text.Json.Nodes.JsonObject
        {
            ["regionId"] = "main", ["placements"] = arr,
        };
    }

    private static LivAy.World.View.Headless.Authoring.SceneGenerator.GenerateResult Generate(
        WorldState world,
        LivAy.World.View.Headless.Authoring.SceneGenerator.SceneIntent intent,
        System.Text.Json.Nodes.JsonObject response)
    {
        var llm = new LivAy.World.View.Headless.Agent.MockLlmClient(
            new Dictionary<string, System.Text.Json.Nodes.JsonObject>
            {
                [$"placer:{intent.Goal}"] = response,
            });
        return LivAy.World.View.Headless.Authoring.SceneGenerator.Generate(world, intent, llm);
    }

    /// <summary>
    /// Vertex 호출의 순수 부분. **망 없이 검증되는 것이 여기에 다 있다** — 프롬프트 조립과
    /// 응답 봉투 해석. 실제로 깨지는 곳도 거기다(안전 필터로 후보가 비거나, 모델이 산문을
    /// 섞거나, 봉투 모양이 바뀐다). HTTP는 그 사이의 얇은 층이다.
    ///
    /// 인증은 ADC다 — 저작 도구를 돌리는 사람의 머신에 이미 있으므로 노출될 키가 없다.
    /// D-5의 프록시는 **클라이언트에 자격증명을 두지 않기 위한** 결정이고, 저작 도구는
    /// 클라이언트가 아니다.
    /// </summary>
    private static void VertexEnvelope()
    {
        // 프롬프트 — 지도와 의도가 실리고 JSON만 받도록 강제한다
        var body = LivAy.World.View.Headless.Agent.VertexLlmClient.BuildRequestBody(
            new LivAy.World.View.Headless.Agent.LlmRequest
            {
                Module = "placer",
                Goal = "광장에서 마주친다",
                Context = new System.Text.Json.Nodes.JsonObject
                    { ["regions"] = new System.Text.Json.Nodes.JsonArray() },
            });
        // 직렬화 문자열이 아니라 구조로 본다 — `ToJsonString()`은 한글을 \uXXXX로
        // 이스케이프한다(수신 측이 디코딩하므로 기능은 멀쩡하다).
        var parts = body["contents"]![0]!["parts"]!.AsArray();
        var texts = parts.Select(p => (string?)p!["text"] ?? "").ToList();
        True(texts.Any(t => t.Contains("광장에서 마주친다")), "의도가 프롬프트에 실린다");
        True(texts.Any(t => t.Contains("regions")), "지도가 프롬프트에 실린다");
        True(texts.Any(t => t.Contains("possessed")), "빙의 규칙을 지시에 넣는다");
        Eq("application/json",
            (string?)body["generationConfig"]!["responseMimeType"],
            "JSON만 받는다 — 산문이 섞이면 파싱이 깨진다");

        // 정상 봉투 — candidates[0].content.parts[0].text 안에 JSON이 들어 있다
        var ok = LivAy.World.View.Headless.Agent.VertexLlmClient.ExtractJson(
            """
            {"candidates":[{"content":{"parts":[{"text":"{\"regionId\":\"main\"}"}]}}],
             "usageMetadata":{"promptTokenCount":11,"candidatesTokenCount":7}}
            """);
        True(ok.Json != null, $"봉투에서 JSON을 꺼낸다: {ok.Error}");
        Eq("main", (string?)ok.Json!["regionId"], "내용이 그대로다");
        Eq(11, ok.TokensIn, "토큰 수를 옮긴다");

        // 안전 필터 — 후보가 비고 이유만 온다. 삼키면 "LLM이 이상하다"로만 보인다.
        var blocked = LivAy.World.View.Headless.Agent.VertexLlmClient.ExtractJson(
            """{"candidates":[],"promptFeedback":{"blockReason":"SAFETY"}}""");
        True(blocked.Json == null, "차단은 성공이 아니다");
        True(blocked.Error!.Contains("SAFETY"), $"이유를 그대로 올린다: {blocked.Error}");

        // 후보가 아예 없는 경우
        var empty = LivAy.World.View.Headless.Agent.VertexLlmClient.ExtractJson("""{}""");
        True(empty.Json == null && empty.Error!.Contains("후보"), $"빈 응답: {empty.Error}");

        // 모델이 산문을 냈다
        var prose = LivAy.World.View.Headless.Agent.VertexLlmClient.ExtractJson(
            """{"candidates":[{"content":{"parts":[{"text":"광장에 두 사람을 두겠습니다"}]}}]}""");
        True(prose.Json == null, "JSON이 아니면 성공이 아니다");
        True(prose.Error!.Contains("JSON"), $"이유가 분명하다: {prose.Error}");

        // 봉투 자체가 깨진 경우
        var broken = LivAy.World.View.Headless.Agent.VertexLlmClient.ExtractJson("not json");
        True(broken.Json == null && broken.Error != null, "깨진 응답도 삼키지 않는다");
    }

    /// <summary>
    /// **계약을 인스턴스에 대고 검증한다.** D-08은 `schemas/`가 정본이라고 말하는데,
    /// 지금까지의 정합성 테스트는 **이름 집합**만 봤다 — 파일이 있는지, 코드 상수가
    /// 선언됐는지. 실제 장면이 그 스키마를 지키는지는 아무도 보지 않았다.
    ///
    /// 두 종류를 본다: 사람이 쓴 튜토리얼 자산 6개와 **생성기 산출물**. 후자가 중요하다 —
    /// LLM이 만든 것이 계약을 벗어나면 런타임까지 가서야 드러난다.
    /// </summary>
    private static void ScenePayloadSchemaConformance()
    {
        string root = FindRepoRoot();
        var options = new Json.Schema.EvaluationOptions
        {
            OutputFormat = Json.Schema.OutputFormat.List,
        };
        // `$ref: ../common.schema.json`이 **오프라인에서** 풀려야 한다 — CI는 망을 타지
        // 않는다. $id로 등록해 두면 상대 참조가 그 등록본으로 해결된다.
        Json.Schema.SchemaRegistry.Global.Register(
            Json.Schema.JsonSchema.FromFile(Path.Combine(root, "schemas/common.schema.json")));

        var schema = Json.Schema.JsonSchema.FromFile(
            Path.Combine(root, "schemas/story-adapter/scene-payload.schema.json"));

        // 1. 사람이 쓴 튜토리얼 자산
        var scenes = Directory.GetFiles(
            Path.Combine(root, "tests/LivAy.World.Fixtures/story"), "*.scene.json");
        Array.Sort(scenes, StringComparer.Ordinal);
        True(scenes.Length >= 6, $"튜토리얼 장면이 있다 (찾은 수: {scenes.Length})");
        foreach (var file in scenes)
        {
            var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(file)).RootElement;
            var result = schema.Evaluate(doc, options);
            True(result.IsValid, $"{Path.GetFileName(file)}: 계약 위반 — " +
                string.Join(" / ", (result.Details ?? new List<Json.Schema.EvaluationResults>())
                    .Where(d => !d.IsValid && d.Errors != null)
                    .SelectMany(d => d.Errors!.Select(e => $"{d.InstanceLocation}: {e.Value}"))));
        }

        // 2. 생성기 산출물 — LLM이 만든 것이 계약을 벗어나면 런타임까지 가서야 드러난다
        var world = WorldSpecLoader.Load(Path.Combine(root,
            "tests/LivAy.World.Fixtures/world/authored-village.world.json")).World;
        var intent = new LivAy.World.View.Headless.Authoring.SceneGenerator.SceneIntent
        {
            SceneId = "schema-check",
            Goal = "광장에서 마주친다",
            Cast =
            {
                new LivAy.World.View.Headless.Authoring.SceneGenerator.CastIntent
                    { CharacterId = "c_ada", TemplateId = "npc.villager" },
                new LivAy.World.View.Headless.Authoring.SceneGenerator.CastIntent
                    { CharacterId = "c_ghost", TemplateId = "npc.villager",
                      HostCharacterId = "c_ada" },
            },
            Story = new System.Text.Json.Nodes.JsonObject
            {
                ["flags"] = new System.Text.Json.Nodes.JsonArray
                {
                    new System.Text.Json.Nodes.JsonObject
                        { ["flagId"] = "met_elder", ["value"] = true },
                },
            },
        };
        var generated = Generate(world, intent, Placement(("c_ada", 2, 2)));
        True(generated.Ok, $"생성: {generated.Error}");
        var genResult = schema.Evaluate(
            System.Text.Json.JsonDocument.Parse(generated.Payload!.ToJsonString()).RootElement,
            options);
        True(genResult.IsValid, "생성물이 계약을 지킨다 — " +
            string.Join(" / ", (genResult.Details ?? new List<Json.Schema.EvaluationResults>())
                .Where(d => !d.IsValid && d.Errors != null)
                .SelectMany(d => d.Errors!.Select(e => $"{d.InstanceLocation}: {e.Value}"))));
    }

    private sealed class FakeClock
    {
        public DateTimeOffset Now;
        public FakeClock(DateTimeOffset now) => Now = now;
    }

    private sealed class FakeAuthTransport : LivAy.World.Shell.Unity2D.IAuthTransport
    {
        public bool FailRefresh;
        public TaskCompletionSource<bool>? Gate;
        public string? LastRefreshTokenSent;
        public int RefreshCalls;

        public Task<string> SignInAsync(string email, string password) => Task.FromResult(
            "{\"localId\":\"uid-1\",\"idToken\":\"id-1\",\"refreshToken\":\"refresh-2\",\"expiresIn\":\"3600\"}");

        public async Task<string> RefreshAsync(string refreshToken)
        {
            LastRefreshTokenSent = refreshToken;
            RefreshCalls++;
            // 붙잡아 두는 문(gate)은 지우지 않는다 — 지우면 테스트가 들고 있는 참조와
            // 어긋난다. 이미 열린 문은 다음 호출을 그냥 통과시킨다.
            if (Gate != null)
                await Gate.Task;
            if (FailRefresh)
            {
                FailRefresh = false;
                throw new IOException("simulated refresh failure");
            }
            // 갱신 응답은 snake_case다 (securetoken API).
            return "{\"id_token\":\"id-2\",\"refresh_token\":\"refresh-3\",\"expires_in\":\"3600\"}";
        }
    }

    private sealed class FakeTransport : LivAy.World.Shell.Unity2D.IEventReportTransport
    {
        public List<string> Posts = new();
        public bool FailNext;
        public long NextStoredToSeq = -1;
        public bool NextGapDetected;

        public Task<string> PostAsync(string json)
        {
            if (FailNext)
            {
                FailNext = false;
                throw new IOException("simulated transport failure");
            }
            Posts.Add(json);
            long stored = NextStoredToSeq >= 0
                ? NextStoredToSeq
                : (long)System.Text.Json.Nodes.JsonNode.Parse(json)!["toSeq"]!;
            NextStoredToSeq = -1;
            bool gap = NextGapDetected;
            NextGapDetected = false;
            return Task.FromResult(
                $"{{\"accepted\":true,\"storedToSeq\":{stored},\"gapDetected\":{(gap ? "true" : "false")},\"duplicate\":false}}");
        }
    }

    /// <summary>ScenePayload를 순서까지 드러나는 결정적 문자열로 — 대조 실패 시 어디가 다른지 보인다.</summary>
    private static string Describe(LivAy.World.Plugin.StoryAdapter.ScenePayload p)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append("scene=").Append(p.SceneId).Append(" region=").Append(p.RegionId).Append('\n');
        foreach (var (temp, real) in p.CharLinks)
            sb.Append("link ").Append(temp).Append("->").Append(real).Append('\n');
        foreach (var c in p.Cast)
            sb.Append("cast ").Append(c.CharacterId).Append(' ').Append(c.TemplateId)
              .Append(" host=").Append(c.HostCharacterId)
              .Append(c.HasSpawn ? $" spawn=({c.Spawn.X},{c.Spawn.Y})" : " spawn=-").Append('\n');
        foreach (var d in p.StateDeltas)
        {
            sb.Append("delta ").Append(d.CharacterId)
              .Append(" j=").Append(d.Joy).Append(" a=").Append(d.Anger)
              .Append(" s=").Append(d.Sadness).Append(" p=").Append(d.Pleasure);
            foreach (var kv in d.Relations)
                sb.Append(" rel:").Append(kv.Key)
                  .Append("=(").Append(kv.Value.Affection).Append(',').Append(kv.Value.Hostility)
                  .Append(',').Append(kv.Value.Trust).Append(',').Append(kv.Value.Fear).Append(')');
            sb.Append('\n');
        }
        foreach (var (ev, v) in p.Progress)
            sb.Append("prog ").Append(ev).Append('=').Append(v).Append('\n');
        foreach (var (fl, v) in p.Flags)
            sb.Append("flag ").Append(fl).Append('=').Append(v).Append('\n');
        foreach (var e in p.Exits)
            sb.Append("exit ").Append(e).Append('\n');
        return sb.ToString();
    }

    private static LivAy.World.Kernel.Bootstrap.KernelRuntime StoryRuntime()
    {
        var rt = VerifySlice.CreateSliceRuntime();
        rt.LoadPlugins(new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin());
        return rt;
    }

    private static LivAy.World.Plugin.StoryAdapter.ScenePayload Scene1() => new()
    {
        SceneId = "scene_01",
        RegionId = "main",
        Cast =
        {
            new LivAy.World.Plugin.StoryAdapter.SceneCast
            {
                CharacterId = "hero", TemplateId = "npc.hero",
                HasSpawn = true, Spawn = new GridPos(3, 3),
            },
            new LivAy.World.Plugin.StoryAdapter.SceneCast
            {
                CharacterId = "villager", TemplateId = "npc.villager",
                HasSpawn = true, Spawn = new GridPos(5, 3),
            },
        },
        StateDeltas =
        {
            new LivAy.World.Plugin.StoryAdapter.SceneStateDelta
            {
                CharacterId = "hero",
                Joy = 70, Anger = 10,
                Relations = { ["villager"] = new LivAy.World.Plugin.StoryAdapter.RelationDelta
                    { Affection = 65 } },
            },
        },
        Progress = { ("intro", 3) },
        Flags = { ("met_villager", true) },
    };

    private static void StorySceneApply()
    {
        var rt = StoryRuntime();
        var scope = new ExecScope(new ActorRef(ActorKind.Plugin, "app-shell"), "trace-story");

        var result = LivAy.World.Plugin.StoryAdapter.SceneApplier.ApplyScene(rt, Scene1(), scope);
        True(result.Applied, $"장면 적용: {result.ErrorCode}");
        Eq(0, result.Warnings.Count, string.Join(" / ", result.Warnings));
        Eq(2, result.SpawnedEntities.Count, "cast 2명 생성");
        Eq(4, result.CommandsIssued, "enter_scene + delta + progress + flag");

        // 상태가 Component에 반영된다
        var hero = LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin
            .FindCharacter(rt.World, "hero")!.Value;
        var state = rt.World.Components
            .Store<LivAy.World.Plugin.StoryAdapter.NarrativeState>().Get(hero);
        Eq(70, state.Joy, "감정 반영");
        Eq(10, state.Anger, "감정 반영");
        Eq(50, state.Sadness, "미지정 감정은 기본값 유지");
        Eq(65, state.Relations["villager"].Affection, "관계 반영");
        Eq(0, state.Relations["villager"].Trust, "보내지 않은 축은 0에서 시작한다");

        // 진행도·플래그는 Globals의 story.* 네임스페이스로
        Eq("3", rt.World.Globals["story.progress.intro"], "진행도");
        Eq("true", rt.World.Globals["story.flag.met_villager"], "플래그");

        // 같은 캐릭터로 장면을 다시 적용하면 중복 생성 없이 재배치된다
        var scene2 = Scene1();
        scene2.SceneId = "scene_02";
        scene2.Cast[0].Spawn = new GridPos(7, 7);
        scene2.StateDeltas.Clear();
        scene2.Progress.Clear();
        scene2.Flags.Clear();

        var again = LivAy.World.Plugin.StoryAdapter.SceneApplier.ApplyScene(rt, scene2, scope);
        True(again.Applied, "재적용");
        Eq(0, again.SpawnedEntities.Count, "중복 spawn 없음");
        Eq(2, rt.World.Entities.AliveCount, "엔티티 수 유지");
        Eq(new GridPos(7, 7),
            rt.World.Components.Store<GridPosition>().Get(hero).Value, "재배치됨");
    }

    private static void StoryValidation()
    {
        var rt = StoryRuntime();
        var scope = new ExecScope(new ActorRef(ActorKind.Plugin, "app-shell"), "trace-story");

        CommandResult Issue(string type, object payload) => rt.Bus.Execute(new CommandEnvelope
        {
            CommandId = "sv", Type = type, Source = scope.Actor, Payload = payload,
        }, scope);

        // enter_scene 없이 상태 변경 → 미등장 캐릭터
        Eq("STORY_UNKNOWN_CHARACTER", Issue(
            LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.ApplyStateDelta,
            new LivAy.World.Plugin.StoryAdapter.ApplyStateDeltaPayload
            {
                CharacterId = "ghost", Joy = 50,
            }).ErrorCode, "미등장 캐릭터 거절");

        // 차단 셀 (10,8)에 배치 시도
        Eq(ErrorCodes.TileBlocked, Issue(
            LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.EnterScene,
            new LivAy.World.Plugin.StoryAdapter.EnterScenePayload
            {
                SceneId = "s", RegionId = "main",
                Cast =
                {
                    new LivAy.World.Plugin.StoryAdapter.CastMember
                    {
                        CharacterId = "x", HasSpawn = true, Spawn = new GridPos(10, 8),
                    },
                },
            }).ErrorCode, "차단 셀 배치 거절");

        // 정상 등장 후 범위 밖 값 → backend가 클램핑했더라도 신뢰 경계에서 재확인
        LivAy.World.Plugin.StoryAdapter.SceneApplier.ApplyScene(rt, Scene1(), scope);
        Eq("STORY_VALUE_OUT_OF_RANGE", Issue(
            LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.ApplyStateDelta,
            new LivAy.World.Plugin.StoryAdapter.ApplyStateDeltaPayload
            {
                CharacterId = "hero", Joy = 150,
            }).ErrorCode, "감정 범위 초과 거절");
        Eq("STORY_VALUE_OUT_OF_RANGE", Issue(
            LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.ApplyStateDelta,
            new LivAy.World.Plugin.StoryAdapter.ApplyStateDeltaPayload
            {
                CharacterId = "hero",
                Relations = { ["villager"] = new LivAy.World.Plugin.StoryAdapter.RelationDelta
                    { Affection = -5 } },
            }).ErrorCode, "관계 범위 밖 거절");
        // 새로 들인 두 축도 같은 문을 지난다 — 검증에서 빠뜨리기 쉬운 자리다
        Eq("STORY_VALUE_OUT_OF_RANGE", Issue(
            LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.ApplyStateDelta,
            new LivAy.World.Plugin.StoryAdapter.ApplyStateDeltaPayload
            {
                CharacterId = "hero",
                Relations = { ["villager"] = new LivAy.World.Plugin.StoryAdapter.RelationDelta
                    { Trust = 101 } },
            }).ErrorCode, "신뢰 범위 밖 거절");
        Eq("STORY_VALUE_OUT_OF_RANGE", Issue(
            LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin.ApplyStateDelta,
            new LivAy.World.Plugin.StoryAdapter.ApplyStateDeltaPayload
            {
                CharacterId = "hero",
                Relations = { ["villager"] = new LivAy.World.Plugin.StoryAdapter.RelationDelta
                    { Fear = -1 } },
            }).ErrorCode, "두려움 범위 밖 거절");

        // 실패한 장면은 Applied=false와 오류 코드를 돌려준다
        var bad = LivAy.World.Plugin.StoryAdapter.SceneApplier.ApplyScene(rt,
            new LivAy.World.Plugin.StoryAdapter.ScenePayload
            {
                SceneId = "bad", RegionId = "nowhere",
            }, scope);
        True(!bad.Applied, "존재하지 않는 Region 거절");
        Eq(ErrorCodes.RegionNotFound, bad.ErrorCode, "오류 코드 전달");
    }

    private static void StoryEventFilter()
    {
        Eq(LivAy.World.Plugin.StoryAdapter.SceneApplier.EventDisposition.Pass,
            LivAy.World.Plugin.StoryAdapter.SceneApplier.Classify("REGION_ENTERED"), "통과");
        Eq(LivAy.World.Plugin.StoryAdapter.SceneApplier.EventDisposition.Pass,
            LivAy.World.Plugin.StoryAdapter.SceneApplier.Classify("story.SCENE_ENTERED"), "프리픽스 통과");
        Eq(LivAy.World.Plugin.StoryAdapter.SceneApplier.EventDisposition.Pass,
            LivAy.World.Plugin.StoryAdapter.SceneApplier.Classify("interaction.TRIGGERED"), "플러그인 통과");
        Eq(LivAy.World.Plugin.StoryAdapter.SceneApplier.EventDisposition.SummaryOnly,
            LivAy.World.Plugin.StoryAdapter.SceneApplier.Classify("ENTITY_MOVED"), "요약만");
        Eq(LivAy.World.Plugin.StoryAdapter.SceneApplier.EventDisposition.Block,
            LivAy.World.Plugin.StoryAdapter.SceneApplier.Classify("TICK_STARTED"), "차단");
    }

    /// <summary>
    /// backend는 미상 인물에게 temp_* ID를 주고 나중에 실제 인물로 병합한다
    /// (game_service의 char_links). World가 따라가지 않으면 한 인물에 엔티티가
    /// 둘 남는다.
    /// </summary>
    private static void StoryCharacterMerge()
    {
        var scope = new ExecScope(new ActorRef(ActorKind.Plugin, "app-shell"), "trace-story");

        LivAy.World.Plugin.StoryAdapter.ScenePayload TempScene() => new()
        {
            SceneId = "s_temp", RegionId = "main",
            Cast =
            {
                new LivAy.World.Plugin.StoryAdapter.SceneCast
                {
                    CharacterId = "temp_stranger", TemplateId = "npc.unknown",
                    HasSpawn = true, Spawn = new GridPos(4, 4),
                },
            },
        };

        // 케이스 1: 실제 캐릭터가 아직 없다 → 임시 엔티티를 승계 (위치·상태 보존)
        {
            var rt = StoryRuntime();
            LivAy.World.Plugin.StoryAdapter.SceneApplier.ApplyScene(rt, TempScene(), scope);
            var tempEntity = LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin
                .FindCharacter(rt.World, "temp_stranger")!.Value;

            var merged = new LivAy.World.Plugin.StoryAdapter.ScenePayload
            {
                SceneId = "s_merge", RegionId = "main",
                CharLinks = { ("temp_stranger", "char_abcd1234") },
            };
            var result = LivAy.World.Plugin.StoryAdapter.SceneApplier.ApplyScene(rt, merged, scope);
            Eq(0, result.Warnings.Count, string.Join(" / ", result.Warnings));

            Eq(1, rt.World.Entities.AliveCount, "엔티티가 늘지 않는다");
            Eq(tempEntity, LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin
                .FindCharacter(rt.World, "char_abcd1234"), "동일 엔티티가 승계된다");
            True(LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin
                .FindCharacter(rt.World, "temp_stranger") == null, "임시 매핑 제거");
            Eq("char_abcd1234", rt.World.Components
                .Store<LivAy.World.Plugin.StoryAdapter.NarrativeState>()
                .Get(tempEntity).CharacterId, "NarrativeState의 characterId 갱신");
            Eq(new GridPos(4, 4),
                rt.World.Components.Store<GridPosition>().Get(tempEntity).Value, "위치 보존");
        }

        // 케이스 2: 실제 캐릭터가 이미 있다 → 임시 엔티티 제거
        {
            var rt = StoryRuntime();
            LivAy.World.Plugin.StoryAdapter.SceneApplier.ApplyScene(rt, Scene1(), scope);
            LivAy.World.Plugin.StoryAdapter.SceneApplier.ApplyScene(rt, TempScene(), scope);
            Eq(3, rt.World.Entities.AliveCount, "hero + villager + temp");

            var hero = LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin
                .FindCharacter(rt.World, "hero")!.Value;
            var result = LivAy.World.Plugin.StoryAdapter.SceneApplier.ApplyScene(rt,
                new LivAy.World.Plugin.StoryAdapter.ScenePayload
                {
                    SceneId = "s_merge2", RegionId = "main",
                    CharLinks = { ("temp_stranger", "hero") },
                }, scope);
            Eq(0, result.Warnings.Count, string.Join(" / ", result.Warnings));

            Eq(2, rt.World.Entities.AliveCount, "임시 엔티티 제거됨");
            Eq(hero, LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin
                .FindCharacter(rt.World, "hero"), "실제 캐릭터 유지");
            True(LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin
                .FindCharacter(rt.World, "temp_stranger") == null, "임시 매핑 제거");
        }

        // 케이스 3: 검증 — temp_ 아닌 원본, 미등장 임시 캐릭터
        {
            var rt = StoryRuntime();
            CommandResult Merge(string temp, string real) => rt.Bus.Execute(new CommandEnvelope
            {
                CommandId = "m", Type = LivAy.World.Plugin.StoryAdapter
                    .StoryAdapterPlugin.MergeCharacter,
                Source = scope.Actor,
                Payload = new LivAy.World.Plugin.StoryAdapter.MergeCharacterPayload
                {
                    TempCharacterId = temp, RealCharacterId = real,
                },
            }, scope);

            Eq(ErrorCodes.InvalidArgs, Merge("char_real", "char_other").ErrorCode,
                "temp_ 프리픽스가 아닌 원본 거절");
            Eq("STORY_UNKNOWN_CHARACTER", Merge("temp_ghost", "char_x").ErrorCode,
                "등장하지 않은 임시 캐릭터 거절");
        }
    }

    private static int CountBlocked(byte[] collision)
    {
        int n = 0;
        foreach (var b in collision) if (b != 0) n++;
        return n;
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
