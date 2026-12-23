# liv_ay_world 아키텍처 설계서 v1.0

> 상위 문서: `liv_ay_world_통합기획서_v1.5.md` (1차 확정). 본 문서는 기획서의 3 Plane 구조와 ADR-001~018을 구현 가능한 수준으로 구체화한다. 제품 범위·정책이 충돌하면 기획서가 우선한다.
> 관련 문서: `엔진전략_비교보고_Unity전용_vs_Unreal병행_v1.0.md` — D-13(엔진 전략)의 결정 근거.
> 관련 문서: `성능가이드라인_v1.0.md` — 성능 예산·CI 게이트·코딩 규칙의 정본 (지속 관리).
>
> 대상 독자: Kernel/Agent/View 구현 담당 엔지니어.
>
> 2026-11-06 확장: [개체 Agent 구현](entity-agents.md). 세계 편집 `AiAgent`의 MCP·Staging 제약을 유지하며, `EntityAgent`는 몸체에 결합된 제한 포트로 Play 행동을 제출한다. 권한은 CommandBus에서 다시 검사하고, 명령 로그는 실행 단계·순서를 기록한다. 전체 후속 설계는 [개체별 에이전트 구조 설계](개체별_에이전트_구조설계_v1.0.md)를 참고한다.

---

# 1. 솔루션 구성

## 1.1 프로젝트와 타깃 프레임워크

Unity에 임베드되는 모든 런타임 라이브러리는 **netstandard2.1**을 타깃한다. CLI·테스트만 net8.0을 사용한다.

```text
LivAy.World.sln
├── src/
│   ├── LivAy.World.Kernel/           netstandard2.1   외부 의존성 0
│   ├── LivAy.World.Control/          netstandard2.1   → Kernel(계약만), Protocols.MCP
│   ├── LivAy.World.Protocols.MCP/    netstandard2.1   → Kernel(서비스 인터페이스)
│   ├── LivAy.World.Protocols.A2A/    (스키마 JSON만, 코드 없음 — MVP)
│   ├── LivAy.World.View.Headless/    net8.0           콘솔 러너 + CLI Test Runner
│   └── LivAy.World.View.Unity2D/     Unity asmdef     Unity 프로젝트 내 위치
├── plugins/                             (Movement는 Core 잔류 — 기획서 §14.1 확정)
│   ├── LivAy.World.Plugin.Interaction/  netstandard2.1 → Kernel.PluginSdk
│   └── LivAy.World.Plugin.StoryAdapter/ netstandard2.1 → Kernel.PluginSdk
├── schemas/                          JSON Schema (Phase 0 산출물, 코드와 동기 유지)
└── tests/
    ├── LivAy.World.Kernel.Tests/     net8.0
    ├── LivAy.World.Control.Tests/    net8.0
    └── LivAy.World.Fixtures/         Golden Replay 픽스처 (worldspec + cmdlog + hash)
```

## 1.2 의존 규칙 (컴파일 타임 강제)

```text
View.Unity2D ──▶ Kernel(계약) ◀── View.Headless
Control ──▶ Protocols.MCP ──▶ Kernel(서비스 인터페이스)
Plugins ──▶ Kernel.PluginSdk (Kernel 내부 네임스페이스, 별도 어셈블리 아님)

금지:
- Kernel → 그 외 어떤 프로젝트도 참조 금지 (LLM, HTTP, Unity, JSON 라이브러리 포함)
- Control → Kernel 내부 타입 직접 참조 금지 (서비스 인터페이스와 DTO만)
- Plugins → Control, Protocols, View 참조 금지
- View → Command 발행 외의 상태 변경 경로 금지
```

- Kernel은 **의존성 0**을 유지한다 (결정론·Unity 이식성·테스트 용이성). 직렬화는 §8.4의 어댑터 패턴으로 외부화한다.
- Control의 "Kernel 계약만" 규칙은 어셈블리를 나누지 않고 `InternalsVisibleTo` + 공개 표면 최소화로 강제한다. MCP 우회 호출이 필요한 단위 테스트는 Application Service(§7.1)까지만 접근한다.

## 1.3 Unity 측 배치

```text
UnityProject/
├── Packages/manifest.json            com.unity.nuget.newtonsoft-json 포함
└── Assets/
    ├── LivAyWorld/
    │   ├── Plugins/                  Kernel.dll, Control.dll, Protocols.MCP.dll,
    │   │                             Plugin.*.dll (빌드 산출물 복사)
    │   └── View/                     View.Unity2D 소스 (asmdef)
    └── ...
```

Kernel 계열 DLL은 CI에서 빌드해 Unity 프로젝트로 복사한다(수동 소스 복제 금지). Plugin 어셈블리는 파일 교체만으로 설치·제거된다 — 기획서 성공 기준 5 충족.

---

# 2. Kernel — 핵심 타입

## 2.1 수치 타입 (ADR-015)

```csharp
// 고정소수점. raw = 값 × 1000 (밀리 단위). 기획서 미결 #6의 기본값.
public readonly struct Fx : IEquatable<Fx>, IComparable<Fx>
{
    public readonly long Raw;                  // 1000 = 1.0
    public static Fx FromInt(int v);
    public static Fx FromMilli(long milli);
    // +, -, *, /, 비교 연산자. 곱셈·나눗셈은 long 중간값으로 오버플로 방지.
    // float/double 변환은 ToFloat()(View 전용)만 제공, 암시적 변환 금지.
}

public readonly struct FxVec2 { public readonly Fx X, Y; /* 연산자, ManhattanLen, SqrLen */ }
public readonly struct GridPos { public readonly int X, Y; }   // 권위 그리드 좌표
```

- 권위 판정(이동, 충돌, 경로, 배치)은 `Fx`/`GridPos`만 사용한다. `float`는 Kernel 어셈블리에서 analyzer로 금지한다 (View 변환 함수 예외).
- `SpatialTransform`의 position은 `FxVec2`(+z용 `Fx`, 2D에서는 0), rotation은 밀리도(0~359999) 정수.

## 2.2 RNG (ADR-015)

```csharp
public struct Pcg32          // PCG-XSH-RR. 상태 16바이트, 직렬화 가능.
{
    public ulong State, Inc;
    public uint NextUInt();
    public int NextRange(int minInclusive, int maxExclusive);
}

public sealed class RngRegistry
{
    // 스트림 키 = FNV1a(worldSeed, streamId). streamId 예: "sys.movement", "plugin.combat"
    public Pcg32 GetStream(string streamId);
    // Snapshot에 스트림별 상태 전체 저장/복원
}
```

시스템·플러그인은 반드시 자신의 streamId로만 난수를 얻는다. `System.Random`, `Guid.NewGuid()`는 Kernel에서 금지.

## 2.3 Entity / Component 저장소

성능 목표(활성 1,000)에서 아키타입 ECS는 과설계다. **정렬 사전 기반 SparseSet**으로 시작하고 저장 구조는 내부 구현으로 은닉한다 (ADR-001).

```csharp
public readonly struct EntityId : IEquatable<EntityId>, IComparable<EntityId>
{
    public readonly int Index;       // 재사용 슬롯
    public readonly int Generation;  // 재사용 시 증가 → dangling 참조 검출
    public override string ToString(); // "e{Index}g{Generation}" — 로그·Tool 응답용
}

public interface IComponent { }       // 마커. 구현체는 직렬화 가능한 POCO.

public sealed class ComponentStore<T> where T : class, IComponent
{
    public bool Has(EntityId id);
    public T Get(EntityId id);
    public void Set(EntityId id, T value);
    public void Remove(EntityId id);
    // 순회는 항상 EntityId 오름차순 (결정론)
    public IEnumerable<(EntityId, T)> Ordered();
}
```

Core Component 9종(기획서 §5.1)은 `LivAy.World.Kernel.Domain.Components`에 정의한다. Component 클래스에는 `[ComponentSchema("SpatialTransform", 1)]` 특성으로 이름·스키마 버전을 부여하고, 직렬화·Tool 응답·Template이 이 이름을 공유한다.

## 2.4 WorldState 애그리게이트

```csharp
public sealed class WorldState
{
    public WorldMeta Meta;                       // worldId, spatialMode, seed, 버전
    public long Tick;
    public RngRegistry Rng;
    public EntityAllocator Entities;
    public ComponentStores Components;           // 타입별 스토어 컬렉션
    public RegionTable Regions;                  // Region → Chunk → TileLayer
    public GlobalVars Globals;                   // "story.*" 네임스페이스 포함
    public PluginStates PluginStates;            // pluginId → 직렬화 가능 상태
    public EventLog RecentEvents;                // 링버퍼
    public ulong ComputeStateHash();             // §8.3
}
```

`WorldState`는 순수 데이터 + 해시 계산만 가진다. 변경은 오직 Command 실행 경로(§4)로만 일어나며, public setter를 노출하지 않고 Kernel 내부(`internal`) 변경 API만 둔다.

## 2.5 Tile / Region

```csharp
public sealed class Region
{
    public string RegionId;
    public SpatialMode Mode;                     // MVP: Grid2D만 유효
    public int Width, Height;                    // 타일 단위
    public Chunk[] Chunks;                       // 32×32 고정 (MVP)
    public List<SpawnPoint> SpawnPoints;
    public List<string> AdjacentRegions;
}

// TileLayer는 레이어별 ushort 배열. Ground/Terrain/Collision/Decoration/
// Interaction/Navigation/Overlay 7종 (기획서 §5.4). 판정은 Collision/Navigation/
// Interaction 레이어만 읽고, 나머지는 View 전용으로 Kernel이 해석하지 않는다.
```

---

# 3. Kernel — 공간 서비스

기획서 §5.3의 5개 인터페이스. MVP는 Grid2D 구현 1종만 등록한다.

```csharp
public interface ISpatialQuery
{
    IReadOnlyList<EntityId> FindNear(string regionId, GridPos center, int radius, TagFilter filter);
    TileInfo GetCell(string regionId, GridPos pos);
    bool IsOccupied(string regionId, GridPos pos);
}

public interface INavigationService
{
    PathResult FindPath(string regionId, GridPos from, GridPos to, NavProfile profile);
    bool IsReachable(string regionId, GridPos from, GridPos to);
}

public interface ICollisionService
{
    bool CanOccupy(string regionId, GridPos pos, CollisionShape shape);
    IReadOnlyList<EntityId> OverlapsAt(string regionId, GridPos pos, CollisionShape shape);
}

public interface IRaycastService   // Grid2D: 정수 브레젠험 라인캐스트
{
    RayHit? Cast(string regionId, GridPos from, GridPos to, RayMask mask);
}

public interface IPlacementService
{
    PlacementCheck CanPlace(string regionId, GridPos pos, string templateId);
    GridPos? NearestPlaceable(string regionId, GridPos desired, string templateId, int maxRadius);
}
```

- Grid2D 구현: A*(정수 비용, 타이브레이크는 (F, Y, X) 사전순 — 결정론), Tile Occupancy 인덱스(Region별 `Dictionary<GridPos, List<EntityId>>`, 리스트는 EntityId 정렬 유지).
- 3D Phase에서는 동일 인터페이스의 Grid3D 구현을 추가 등록한다. 시그니처의 `GridPos`는 3D 시 `GridPos3`를 받는 오버로드를 추가하되 기존 계약은 불변.

---

# 4. Kernel — Command 파이프라인

## 4.1 Command 정의와 레지스트리

Command는 클래스 상속이 아니라 **디스크립터 등록** 방식이다. Plugin이 Kernel 재컴파일 없이 Command를 추가할 수 있어야 하기 때문이다.

```csharp
public sealed class CommandDescriptor
{
    public string Type;                          // "spawn_entity", "combat.apply_damage"
    public string SchemaJson;                    // payload JSON Schema (Phase 0 산출물과 동일)
    public CommandPermission Required;           // world.write, entity.spawn 등
    public Func<CommandContext, CommandPayload, ValidationResult> Validate;
    public Func<CommandContext, CommandPayload, CommandOutcome> Execute;
    // Execute는 UndoRecord를 CommandOutcome에 포함해 반환
}

public sealed class CommandRegistry
{
    public void Register(CommandDescriptor d);   // Core + Plugin이 시작 시 등록
    public CommandDescriptor Resolve(string type);
}
```

Core Command (MVP): `spawn_entity`, `destroy_entity`, `set_component`, `move_entity`, `set_tile`, `emit_event`, `set_global`.

## 4.2 실행 경로

```csharp
public sealed class CommandBus
{
    // 1) 검증: 스키마 → 권한(Scope) → Descriptor.Validate → 예산(Budget)
    // 2) 실행: Descriptor.Execute (WorldState 내부 변경 API 사용)
    // 3) 기록: CommandLog append, UndoRecord 보관, Event 발행
    public CommandResult Execute(CommandEnvelope cmd, ExecScope scope);
}

public sealed class ExecScope        // 호출 주체의 권한·예산·트레이스 컨텍스트
{
    public ActorRef Actor;           // user / ai_agent / plugin / test
    public PermissionSet Permissions;
    public Budget Budget;            // 남은 command 수·entity 수
    public string TraceId;
    public TransactionHandle? Tx;    // null이면 라이브 상태 대상 (Play 모드 입력)
}
```

- 실패는 예외가 아니라 `CommandResult { Status = Rejected, ErrorCode, Message }`로 반환한다. ErrorCode는 `schemas/error-codes.json`에 열거한다 (`TILE_BLOCKED`, `ENTITY_NOT_FOUND`, `PERMISSION_DENIED`, `BUDGET_EXCEEDED`, `TX_REQUIRED`, ...).
- **쓰기 Command의 Tx 규칙**: `ExecScope.Actor`가 `ai_agent`이면 `Tx == null`일 때 `TX_REQUIRED`로 거절한다 (하네싱 정책 강제). 플레이어 입력·Plugin 내부 Command는 Play 모드에서 Tx 없이 Tick 큐로 들어간다.

## 4.3 Tick 루프

```csharp
public sealed class Simulator
{
    // 기획서 §6.1 순서 고정. SystemRegistry는 등록 순서 = 실행 순서.
    // 1 InputSystem      : 입력 큐 → Command 변환
    // 2 CommandSystem    : Tick 큐의 Command를 순서대로 CommandBus.Execute
    // 3 MovementSystem   : Movement + (GridPosition|SpatialTransform)
    // 4 CollisionSystem  : ICollisionService 기반 판정, COLLISION_* 이벤트
    // 5 PluginSystems    : Plugin 등록 순서(манifest 로드 순서 = pluginId 사전순)
    // 6 EventDispatchSystem
    // 7 ValidationSystem : Runtime Validator (경량, 매 Tick)
    // 8 SnapshotSystem   : 주기 Snapshot + StateHash 기록
    public void RunTick(WorldState world);
    public void RunTicks(WorldState world, int count, SimBudget budget);  // Fast Simulation
}
```

Tick 레이트(10~20 TPS)는 View가 소유한다: Headless는 무제한 루프, Unity는 `FixedUpdate` 기반 accumulator. Kernel은 "Tick 1회 실행"만 제공하고 벽시계를 알지 않는다 (`DateTime.Now` 금지).

## 4.4 Event Bus

```csharp
public sealed class EventBus
{
    public void Emit(WorldEvent e);              // 발행 순서 보존 큐
    public void Subscribe(string typePrefix, IEventHandler h);  // "combat.*" 프리픽스 구독
}
```

순환 방지 가드(기획서 §6.5): Tick당 최대 이벤트 수(기본 10,000), 원인 체인 깊이(기본 8), Plugin 핸들러당 처리 시간 예산. 초과 시 `EVENT_BUDGET_EXCEEDED`를 Runtime Validator에 보고하고 해당 체인을 중단한다.

---

# 5. Kernel — Transaction (ADR-016)

## 5.1 상태 소유 구조

```csharp
public sealed class WorldHost      // 프로세스 내 월드 1개의 소유자
{
    public WorldState Live { get; private set; }
    public WorldMode Mode { get; private set; }          // Play | Edit
    public TransactionHandle? ActiveTx { get; private set; }

    public void EnterEditMode();   // Tick 정지. Play 큐의 미처리 입력은 flush 후 전환.
    public void EnterPlayMode();   // ActiveTx 있으면 거절
}
```

## 5.2 Transaction 수명

```csharp
public sealed class TransactionManager
{
    // Edit 모드에서만 허용. 중첩 시 TX_ALREADY_ACTIVE.
    // Staging = 커널 딥 클론(IComponent.Clone) + begin 시 StateHash 동등성 검증.
    // (D-05 개정: 직렬화 왕복은 10k entity에서 735ms로 K-3 예산 초과 — 클론은 77ms.
    //  클론 정합성은 해시 검증이 런타임에 보증한다.)
    public TransactionHandle Begin(WorldHost host);

    // ChangeSet은 Live↔Staging의 정렬 순회 diff로 계산한다 (D-05 개정:
    // 이벤트 링버퍼가 유한하여 로그 유래 방식은 장기 Simulation에서 변경 누락 위험).
    public ChangeSet BuildChangeSet(TransactionHandle tx);

    // Commit: (1) Staging에 대해 Validation 최종 실행 (Error 있으면 거절)
    //         (2) Live 참조를 Staging으로 원자 교체
    //         (3) ChangeSet 발행 → View / CommandLog / Trace
    public CommitResult Commit(TransactionHandle tx);

    public void Rollback(TransactionHandle tx);  // Staging 폐기. Live 무변경.
}

public sealed class ChangeSet
{
    public string ChangeSetId;
    public List<EntityChange> Created, Updated, Destroyed;   // EntityId + Component 차분
    public List<TileChange> Tiles;
    public List<string> GlobalKeys;              // 변경된 GlobalVars 키
    public string SnapshotIdBefore, SnapshotIdAfter;
}
```

- `simulation.run`(Fast Simulation)과 `validation.run`은 항상 `tx.Staging`을 대상으로 실행된다.
- Commit 후 View에는 전체 리로드가 아니라 ChangeSet 차분 이벤트를 전달한다 (§9.1).
- Undo(플레이어용 단일 Command 취소)와 Transaction Rollback은 별개 메커니즘이다. UndoRecord는 Play 모드 크리에이터 편의 기능으로 후속 구현하며, MVP의 되돌리기는 Transaction/Snapshot 단위로 한다.

---

# 6. Kernel — Validation / Persistence / Plugin

## 6.1 Validation

```csharp
public interface IValidator
{
    string Id { get; }                            // "world.refs", "nav.reachability"
    ValidationScope Scope;                        // Schema|World|Navigation|Runtime|Plugin
    IEnumerable<ValidationIssue> Run(WorldState w, ValidationRequest req);
}

public sealed class ValidationService
{
    public ValidationReport Run(WorldState w, ValidationScope scopes);
    public ValidationReport LastReport { get; }   // validation.get_last_report 응답
}
```

- Issue = { validatorId, severity(Error|Warning|Info), code, message, 대상(EntityId/GridPos/RegionId), autoFixApplied }.
- 자동 복구는 기획서 §6.8 화이트리스트 3종만: 각 복구는 별도 Command로 실행되어 로그에 남는다.
- ValidationSystem(매 Tick)은 Runtime scope만 돌리고, Transaction Commit 시 World+Navigation scope 전체를 돌린다.

## 6.2 Persistence

```text
save/
├── {worldId}/
│   ├── snapshots/{snapshotId}.snap.gz     # 헤더(JSON) + 본문(JSON, gzip)
│   ├── cmdlog/{segment}.jsonl             # CommandEnvelope append-only, 세그먼트 롤링
│   └── hashes.jsonl                       # {tick, stateHash} — N=100 Tick마다
```

```csharp
public interface ISnapshotCodec               // Kernel 의존성 0 유지를 위한 추상화
{
    byte[] Encode(WorldState w);
    WorldState Decode(byte[] data);
}
// 구현: NewtonsoftSnapshotCodec (View.Headless / View.Unity2D 측 어셈블리에 위치,
// Newtonsoft.Json 사용). Kernel은 인터페이스만 안다.
```

- Snapshot 헤더: schemaVersion, runtimeVersion, pluginId+version 목록, tick, stateHash, RNG 스트림 상태.
- Replayer: snapshot 로드 → cmdlog 순차 재실행 → hashes.jsonl과 대조. 불일치 시 첫 발산 Tick을 보고한다.
- Migration: `schemas/`의 schemaVersion별 마이그레이터 체인 (MVP는 v1 단일, 골격만).

## 6.3 Plugin Runtime

```csharp
public interface IWorldPlugin
{
    PluginManifest Manifest { get; }
    void Register(IPluginRegistrar r);            // 시작 시 1회
}

public interface IPluginRegistrar
{
    void AddComponent<T>() where T : class, IComponent;
    void AddSystem(ISystem system, PluginSystemOrder order);
    void AddCommand(CommandDescriptor d);         // type은 "{pluginId}." 프리픽스 강제
    void AddValidator(IValidator v);
    void AddTemplate(EntityTemplate t);
    Pcg32 GetRngStream();                         // "plugin.{pluginId}" 스트림
    IPluginStateAccessor State { get; }           // PluginStates[pluginId] 접근
}
```

- 로딩: `plugins/` 폴더의 `plugin.json`(Manifest)을 pluginId 사전순으로 발견 → `supportedSpatialModes` 검사 → 어셈블리 로드(`Assembly.Load`, Unity에서는 사전 포함된 asmdef) → `IWorldPlugin` 구현체 인스턴스화 → Register.
- 권한 집행 지점: `AddCommand`로 등록된 Execute가 WorldState 변경 API를 호출할 때 Manifest 권한과 대조한다. Manifest에 없는 권한의 API는 `PLUGIN_PERMISSION_DENIED`.
- Hot Reload 없음(MVP): 교체는 프로세스 재시작.

---

# 7. Application Service와 MCP Adapter

## 7.1 Application Service (ADR-012)

Kernel 위의 파사드. **여기가 Control Plane과 테스트의 공식 진입점**이며, MCP는 이 표면의 프로토콜 표현일 뿐이다.

```csharp
public interface IWorldQueryService
{
    WorldSummary GetSummary(string worldId, DetailLevel level);
    RegionView GetRegion(string worldId, string regionId, DetailLevel level);
    EntitySearchResult Search(string worldId, EntityFilter filter, Paging paging);
    EntityView Get(string worldId, string entityId, DetailLevel level);
    PathResult FindPath(string worldId, string regionId, GridPos from, GridPos to);
}

public interface IWorldCommandService
{
    TxToken BeginTransaction(string worldId, ExecScope scope);
    CommandResult Spawn(TxToken tx, SpawnRequest req);
    CommandResult Update(TxToken tx, UpdateRequest req);      // set_component/move/set_tile 포괄
    CommandResult Destroy(TxToken tx, DestroyRequest req);
    CommitResult Commit(TxToken tx);
    void Rollback(TxToken tx);
}

public interface ISimulationService
{
    SimReport Run(TxToken tx, int ticks, SimBudget budget);   // Staging 대상 Fast Simulation
}

public interface IValidationService
{
    ValidationReport Run(TxToken tx, ValidationScope scopes);
    ValidationReport GetLastReport(string worldId);
}

public interface ISnapshotService { /* Save/Load/List — Tool 미노출(MVP), 내부·테스트용 */ }
public interface IPluginService  { /* 설치 목록·Capability 조회 — Tool 미노출(MVP) */ }
```

- 모든 메서드는 `ExecScope`(또는 이를 캡슐한 `TxToken`)를 받아 권한·예산·Trace를 일괄 처리한다.
- 응답 DTO는 Kernel 내부 타입을 노출하지 않는다 (EntityId는 문자열 표현으로).

## 7.2 MCP Adapter

```csharp
public sealed class McpToolRegistry
{
    // Tool 14개 = 기획서 §8.2. 각 Tool은 {name, inputSchema, outputSchema, handler}.
    // handler는 Application Service 메서드 1개로의 얇은 위임 (분기·규칙 금지).
    public IReadOnlyList<ToolDefinition> ListTools(PermissionSet allowlist);
    public ToolResult CallTool(string name, JsonDoc args, ExecScope scope);
}
```

> **구현 편차 (2026-08-02 확정)**: §1.1은 MCP Adapter를 별도 `Protocols.MCP` 프로젝트로 두지만,
> 현재 구현은 `View.Headless/Mcp/`에 있다. JSON 라이브러리 선택(Unity=Newtonsoft vs
> Headless=System.Text.Json)이 얽혀 있어, 지금 분리하면 중복 코덱만 생긴다.
> Unity View는 Agent를 호출하지 않으므로 **Unity가 MCP를 필요로 할 때까지 현 위치를 유지**한다.
> 그 시점에 직렬화 전략과 함께 한 번에 옮긴다.

- **인프로세스 우선**: MVP의 Agent Harness는 같은 프로세스이므로 `McpToolRegistry`를 직접 호출한다. 단, Tool 정의·입출력은 MCP 스펙의 JSON 형태를 유지해, 후속에 stdio JSON-RPC 서버(`McpStdioServer`, Headless 전용 개발 도구)를 씌울 때 계약 변경이 없게 한다.
- Tool 이름·스키마는 `schemas/mcp-tools/*.json`이 원본이고, 코드 생성이 아니라 시작 시 로드·대조(불일치 시 기동 실패)로 동기화한다.
- 오류 전달: CommandResult의 ErrorCode를 `ToolResult.isError + content[0].code`로 매핑. 스키마 위반은 Tool 레이어에서 `INVALID_ARGS`.

---

# 8. Control Plane

## 8.1 구성

```csharp
public sealed class WorldAgentService
{
    private readonly IInterpreter _interpreter;   // LLM 사용
    private readonly IContextLoader _context;     // Query Tool 사용 (읽기 전용)
    private readonly IPlanner _planner;           // LLM 사용
    private readonly IHarness _harness;           // Tool 실행 루프 (LLM 미사용)
    private readonly IEvaluator _evaluator;       // 규칙 + 선택적 LLM
    public Task<WorldTaskResult> ExecuteAsync(WorldTask task, CancellationToken ct);
}
```

- 모듈은 인터페이스로 분리하되 별도 서비스·프로세스로 만들지 않는다 (ADR-011).
- Harness는 결정적 실행기다: Plan(JSON)을 받아 Tool을 순차 호출하고, 오류 코드에 따라 Retry/Replan을 기계적으로 판단한다. LLM 호출은 Interpreter/Planner/Evaluator에만 있다.

## 8.2 WorldTask 상태 머신

```csharp
public enum TaskState { Pending, Planning, Executing, Validating, Completed,
                        Retrying, Replanning, RolledBack, Rejected, Failed, Cancelled }
```

전이는 `TaskRecord.Transition(to, reason)` 한 곳에서만 일어나며 허용 전이 표를 벗어나면 예외. 모든 전이는 Trace(§8.5)에 기록된다. `INTERPRETING`/`CONTEXT_LOADING` 등은 Planning 상태 내부의 Step 이벤트다 (기획서 §4.3).

## 8.3 Harness 루프

```text
ExecuteAsync(task):
  record = TaskRecord(task)                       [Pending]
  intent = interpreter.Run(task)                  [Planning]
  ctx    = contextLoader.Load(intent)             # Query Tool만, 예산 내
  plan   = planner.Run(intent, ctx)               # Plan { steps[], budget, riskLevel }

  tx = tool("transaction.begin")                  [Executing]
  for step in plan.steps:
      res = tool(step.tool, step.args + {tx})
      if res.error in RETRYABLE:                  [Retrying]
          retry step (최대 N=2, 동일 오류 반복 시 승격)
      elif res.error in REPLANNABLE:              [Replanning]
          tool("transaction.rollback"); plan = planner.Revise(...)
          if replanCount > MAX(2): → [Failed]
          else: restart loop (새 tx)
      elif res.error: → rollback → [Failed]

  sim = tool("simulation.run", {tx, ticks: plan.simTicks})     [Validating]
  val = tool("validation.run", {tx})
  verdict = evaluator.Run(task.successCriteria, sim, val, changeSetPreview)
  if verdict.pass: tool("transaction.commit") → [Completed]
  else:            tool("transaction.rollback") → [RolledBack] (+ verdict 사유)
```

- RETRYABLE / REPLANNABLE 분류는 `schemas/error-codes.json`의 오류 코드 속성으로 정의한다 (예: `TILE_BLOCKED` → replannable, `TX_TIMEOUT` → retryable).
- 예산: Task별 {maxToolCalls, maxCommands, maxEntities, maxLlmTokens, wallClockTimeout}. 초과 시 rollback 후 `Failed(BUDGET_EXCEEDED)`.

## 8.4 LLM 클라이언트 (ADR-018)

```csharp
public interface ILlmClient
{
    Task<LlmResult> CompleteAsync(LlmRequest req, CancellationToken ct);
}
// 구현 1: BackendProxyLlmClient — liv_ay_backend의 프록시 엔드포인트 호출.
//         Firebase ID Token 인증, 예산 캡은 backend가 집행 (기존 체계 재사용).
// 구현 2: MockLlmClient — 픽스처 기반 결정적 응답. Control 테스트 전용.
```

- backend 프록시 계약(요청·응답·오류·한도)은 Phase 0 산출물로 backend 팀과 합의한다 (기획서 미결 #3·#5와 연동).
- Interpreter/Planner의 프롬프트와 출력 스키마(Intent JSON, Plan JSON)는 `schemas/agent/`에 두고 버전 관리한다. LLM 출력은 스키마 검증 실패 시 1회 재요청 후 `Rejected(INVALID_PLAN)`.

## 8.5 Trace / Audit

```text
trace/{taskId}.jsonl   # append-only
  {type: "task.transition", from, to, reason, ts}
  {type: "llm.call", module, model, tokensIn, tokensOut, latencyMs}   # 프롬프트 본문은 별도 저장
  {type: "tool.call", name, argsHash, status, errorCode, latencyMs, txId}
  {type: "tx.commit", changeSetId, snapshotBefore, snapshotAfter}
```

TraceId는 WorldTask 생성 시 발급되어 ExecScope → CommandEnvelope → Event까지 전파된다 — 기획서 성공 기준 9의 구현.

---

# 9. View Plane

## 9.1 View Contract

```csharp
public interface IViewProjection      // Kernel → View 단방향
{
    void OnWorldLoaded(WorldSnapshotView snapshot);
    void OnTickAdvanced(long tick, IReadOnlyList<WorldEvent> events);   // Play 모드
    void OnChangeSetApplied(ChangeSet changeSet);                        // Edit Commit 시
    void OnModeChanged(WorldMode mode);
}

public interface IInputSink           // View → Kernel 단방향
{
    void SubmitCommand(CommandEnvelope cmd);      // Play: Tick 큐 / Edit: 거절 응답
}
```

View가 아는 Kernel 타입은 이 두 인터페이스와 DTO뿐이다. ChangeSet 차분 적용이 실패하면 View는 스스로 보정하지 않고 전체 리로드(`OnWorldLoaded`)를 요청한다 — View 상태는 언제든 버려도 되는 캐시다.

**엔진 독립성 가드레일 (D-13)** — 인프로세스 DTO 전달의 성능 비용이 미미하다는 가정 하에 채택하며, Phase 3(Unity 2D View)에서 프로파일링으로 검증한다:

1. View Contract를 통과하는 모든 타입은 **직렬화 가능한 DTO**다. 콜백 객체·델리게이트·Kernel 내부 참조를 계약에 추가하지 않는다.
2. **View→Kernel 질의를 추가하지 않는다.** View에 필요한 정보는 ChangeSet/Tick 이벤트에 실어 단방향 푸시로 해결한다.
3. **Unity 전용 개념**(Addressables 키, GameObject 경로 등)을 WorldSpec·Component·Template·View Contract DTO에 넣지 않는다. Asset은 논리 ID + Profile로만 참조한다.

위 3건은 View/Kernel 경계를 건드리는 PR의 리뷰 체크 항목이다. 가정이 깨지는 경우(DTO 변환이 프레임 예산을 침범)에도 가드레일을 폐기하지 않고 DTO 풀링·차분 축소로 대응한다 — 계약 형태가 병목이 될 규모(활성 1,000 Entity)가 아니다.

## 9.2 Unity 2D View 구조

```text
LivAyWorld.View (asmdef)
├── WorldViewRoot        : MonoBehaviour. WorldHost 수명 관리, FixedUpdate → RunTick
├── EntityViewBinder     : EntityId ↔ GameObject 풀. VisualRef → Addressables 로드
├── TilemapSync          : TileLayer(Ground/Decoration/Overlay) → Unity Tilemap
├── InputRouter          : 입력 → CommandEnvelope (IInputSink)
├── CameraRig            : Orthographic, 논리 좌표(Fx → float 변환은 여기서만)
├── ModeController       : Edit/Play 전환 UI, Edit 중 입력 차단 표시
└── DebugInspector       : Entity/Component 조회, Validation Report, Trace 뷰어
```

- `Fx → float` 변환은 View 어셈블리에만 존재한다 (Kernel 밖).
- Unity 물리는 사용하지 않는다. 충돌 판정은 Kernel의 ICollisionService 결과를 소비만 한다 (ADR-002).

## 9.3 Headless View

```text
livay-world-cli
  run       --world <spec> --ticks N --tps max        # 시뮬레이션 실행, 결과 JSON
  replay    --world <id> --from <snapshotId>          # Replay + Hash 대조
  scenario  --file <scenario.yaml>                    # 기획서 §14.3 형식의 시나리오 테스트
  bench     --suite core --json out.json              # 성능가이드라인 §2의 CI 게이트
  agent     --task <task.json> [--mock-llm fixtures]  # WorldTask 실행 (CI용)
  mcp-serve --stdio                                   # 개발용 MCP 서버 (후속)
```

CI 파이프라인: Kernel 테스트 → Golden Replay(픽스처 hash 대조) → scenario 스위트 → mock-llm agent 스위트.

---

# 10. Story Adapter 설계

## 10.1 데이터 흐름 (프로세스 경계 포함)

```text
liv_ay_backend (Story Manager)
      │  ① 장면 결과 ScenePayload (HTTP 응답 — 앱 셸이 수신)
      ▼
Unity 앱 셸 (View 밖 애플리케이션 계층, 네트워크 담당)
      │  ② StoryAdapter.ApplyScene(payload)  — 인프로세스 호출
      ▼
StoryAdapter Plugin (network 권한 없음 — 기획서 §6.9 준수)
      │  ③ ScenePayload → WorldTask 또는 Command 열 변환
      ▼
Control Plane / CommandBus
      │  ④ World Event 중 story 관련 필터
      ▼
Unity 앱 셸  ── ⑤ 스토리 컨텍스트로 요약해 backend에 전달 ──▶ liv_ay_backend
```

네트워크는 항상 앱 셸이 담당한다. Plugin은 순수 변환기다.

## 10.2 Plugin 등록 요소

```csharp
// Component
[ComponentSchema("NarrativeState", 1)]
public sealed class NarrativeState : IComponent
{
    public Dictionary<string,int> Emotions;    // 희/노/애/락 0~100
    public Dictionary<string,int> Affinity;    // 상대 캐릭터 ID → 호의 0~100
    public Dictionary<string,int> Hostility;   // 상대 캐릭터 ID → 악의 0~100
}

// Commands (story.* 프리픽스)
story.enter_scene        { sceneId, regionId, cast: [{characterId, templateId, spawn}] }
story.apply_state_delta  { characterId, emotions?, affinity?, hostility? }
story.set_progress       { eventId, progress } → Globals["story.progress.{eventId}"]
story.set_flag           { flagId, value }     → Globals["story.flag.{flagId}"]

// Event 필터 (④): REGION_ENTERED, ENTITY_DESTROYED, story.*, INTERACTION 계열만
// 스토리 컨텍스트로 통과. 필터 규칙은 schemas/story-adapter/event-filter.json.
```

## 10.3 변환 규칙 (Phase 0에서 표로 확정)

| ScenePayload 요소 | 변환 |
|---|---|
| 장면 전환 | `story.enter_scene` → Region 전환 + cast Entity spawn/재배치 |
| 상태 변화 (감정/관계) | `story.apply_state_delta` (클램핑 0~100은 Command Validate에서) |
| 사건 진행/플래그 | `story.set_progress` / `story.set_flag` |
| 선택지 제시 | World 변경 없음 — 앱 셸 UI 소관 |
| 유저 선택 결과 | 소규모: Command 열 / 공간 변경 수반: WorldTask로 승격 |

---

# 11. 주요 시퀀스

## 11.1 Agent 월드 수정 (성공 경로)

```text
User(Creator UI) → WorldAgentService: WorldTask(goal, constraints, criteria)
  → WorldHost.EnterEditMode()                     # Tick 정지
  → Interpreter/Context/Planner (LLM via backend proxy)
  → MCP: transaction.begin                        # Staging 사본 생성
  → MCP: world.spawn ×N, world.update ×M          # Staging에 적용
  → MCP: simulation.run(ticks=300)                # Staging 위 Fast Simulation
  → MCP: validation.run                           # World+Navigation scope
  → Evaluator: successCriteria 대조
  → MCP: transaction.commit                       # Validation 재확인 → Live 교체
  → View.OnChangeSetApplied(changeSet)            # 차분 반영
  → WorldHost.EnterPlayMode()                     # 사용자 확인 후
  ← WorldTaskResult { completed, changeSetId, validation, snapshotId }
```

## 11.2 Replay 검증 (CI)

```text
cli replay --world w01 --from snap_100
  → SnapshotCodec.Decode(snap_100)
  → cmdlog segment 순차 로드
  → 각 Command를 기록된 tick에 재실행 (RunTick 사이 삽입)
  → 100 Tick마다 ComputeStateHash() ↔ hashes.jsonl 대조
  → 불일치: 첫 발산 tick, 해당 구간 Command 목록 출력 → 실패
```

---

# 12. 스키마 관리 (Phase 0 산출물의 배치)

```text
schemas/
├── world-spec.schema.json            # WorldSpec/RegionSpec/EntityTemplate
├── components/*.schema.json          # Core 9종 + Plugin Component
├── commands/*.schema.json            # Command payload별
├── events/*.schema.json
├── error-codes.json                  # code, retryable, replannable, message
├── mcp-tools/*.json                  # Tool 14개 정의 (코드와 기동 시 대조)
├── agent/intent.schema.json, plan.schema.json, world-task.schema.json
├── story-adapter/scene-payload.schema.json, event-filter.json
└── a2a/world-task-inbound.schema.json   # 스키마만 (ADR-008)
```

원칙: **스키마가 원본, 코드는 이를 로드·검증**한다. 코드와 스키마 불일치는 기동 실패로 처리해 드리프트를 차단한다. 스키마 변경은 `schemaVersion` 증가 + 마이그레이터 추가를 요구한다.

---

# 13. 횡단 관심사

| 관심사 | 정책 |
|---|---|
| 로깅 | Kernel은 `IKernelLog` 추상만. View/CLI가 구현 주입. 구조화(JSON) 로그 |
| 시간 | Kernel에 벽시계 금지. Tick이 유일한 시간. 타임스탬프는 경계(Trace/저장)에서만 |
| 예외 | Kernel 경계 밖으로 예외 전파 금지 — Result 타입. 예외 = 버그(fail fast) |
| 스레딩 | WorldState는 단일 스레드 소유(WorldHost). Agent의 LLM 대기는 async지만 Tool 호출은 WorldHost 스레드로 마샬링 |
| 설정 | `world-host.config.json`: tick rate, snapshot 주기, 예산 기본값, plugin 목록 |
| 다국어 | Kernel 메시지는 코드만. 사용자 문구는 View에서 error-codes 매핑 |
| 성능 | 예산·CI 게이트·핫패스 코딩 규칙은 `성능가이드라인_v1.0.md`가 정본. 벤치 없는 최적화 PR, 게이트 없는 기능 PR 반려 |

---

# 14. 구현 순서와 수직 슬라이스

Phase 1 내부의 첫 마일스톤(약 2주 차 목표)은 다음의 **엔드투엔드 최소 슬라이스**다:

```text
WorldSpec 로드 → grid2d 월드 생성 → spawn_entity/move_entity Command
→ MovementSystem 3 Tick → StateHash → Snapshot 저장/로드 → Hash 일치 확인
```

이후 폭을 넓힌다: Transaction → Validation → Query 전체 → MCP Adapter → (Phase 2) Harness. 각 단계의 완료 조건은 기획서 §15를 따른다.

---

# 15. 본 설계서의 결정 요약

| # | 결정 | 근거 |
|---|---|---|
| D-01 | 런타임 라이브러리 전부 netstandard2.1, Kernel 의존성 0 | Unity 임베드 + 결정론 통제 |
| D-02 | Fx = long 기반 1/1000 고정소수점, Kernel에서 float 금지 | ADR-015 구체화 |
| D-03 | ECS는 SparseSet 사전 기반, 아키타입 미채택 | 성능 목표 대비 과설계 회피 |
| D-04 | Command는 상속이 아닌 Descriptor 등록 | Plugin의 무재컴파일 확장 |
| D-05 | Staging = 커널 딥 클론 + StateHash 동등성 검증 (개정: 직렬화 왕복은 K-3 측정 735ms로 예산 초과 → 클론 77ms). ChangeSet = 정렬 순회 diff (개정: 로그 유래는 이벤트 링버퍼 유한으로 누락 위험) | ADR-016 구체화, 성능가이드라인 §6 절차 적용 |
| D-06 | Agent 쓰기 Command는 Tx 필수 (TX_REQUIRED) | 하네싱 정책의 커널 수준 강제 |
| D-07 | MCP는 인프로세스 우선, 와이어 계약만 MCP 형태 유지 | ADR-014 + 후속 분리 여지 |
| D-08 | 스키마 파일이 원본, 코드 기동 시 대조 | 문서-코드 드리프트 차단 |
| D-09 | 직렬화는 ISnapshotCodec으로 외부화 (Newtonsoft 구현) | Kernel 무의존 + Unity 호환 |
| D-10 | 네트워크는 앱 셸 전담, StoryAdapter는 순수 변환 Plugin | Plugin 권한 모델 준수 |
| D-11 | Harness는 LLM 없는 결정적 실행기 | 디버깅 가능성, 비용, Trace 단순화 |
| D-12 | WorldState 단일 스레드 소유 + 마샬링 | 결정론과 락 복잡도 회피 |
| D-13 | View 엔진은 Unity 단일. 엔진 독립성은 §9.1 가드레일 3건(직렬화 가능 DTO, 단방향 푸시, Unity 개념의 계약 유입 금지)으로 보존. 제2 엔진(Unreal 등)은 재평가 트리거 발생 시 커널 프로세스 분리(B-1)로 추가 | 엔진전략 비교보고 v1.0 §8 채택. 성능 비용 미미 가정은 Phase 3에서 측정 검증 |
