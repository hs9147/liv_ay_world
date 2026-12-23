# liv_ay_world 통합 기획서 v1.5

> **정본 선언**: 본 문서는 다음 세 문서를 통합·대체하는 단일 정본이다.
>
> - `liv_ay_world_기획서_v1.2.md`
> - `World_OS_Agent_MCP_A2A_2D우선_3D확장_기획서_v1.3.md`
> - `World_OS_레이어_간소화_검토_v1.4.md`
>
> 위 문서들과 본 문서가 충돌하는 경우 본 문서를 따른다. 구 문서는 참고용 아카이브로만 유지한다.

> **상태**: 1차 확정 (2026-07-31). §18 미결 사항은 각 Phase 착수 시점에 확정한다.
> 기술 상세 설계는 `liv_ay_world_아키텍처설계서_v1.0.md`가 담당하며, 본 문서와 충돌 시 본 문서(제품·범위)가 우선한다.

---

# 1. 제품 정의

## 1.1 한 줄 정의

사용자와 AI가 동일한 세계를 생성·수정·실행·검증할 수 있는 **2D 우선 샌드박스 월드 런타임**. 코어를 재작성하지 않고 3D 표현 계층을 후속 추가할 수 있도록 공간 모델을 차원 독립적으로 설계한다.

## 1.2 명명 규칙 (통일)

| 항목 | 결정 |
|---|---|
| 제품·저장소명 | `liv_ay_world` |
| 문서 내 통칭 | liv_ay_world (구 문서의 "World OS", "Sandbox"는 모두 이것을 가리킴) |
| 코드 네임스페이스 | `LivAy.World.*` |
| `world` 용어 | **같은 세계관을 가리키는 공통 접두어다** (2026-08-10 확정). studio의 `world` 노드(세계관 설정·용어집)와 본 저장소의 `WorldSpec`(공간 구현)은 **하나의 세계관에 대한 다른 정보 면**이며, 접두어 공유가 그 관계를 드러낸다. 이름을 갈라 링크를 끊지 않는다 |
| `WorldSpec.worldId` | studio `world` 노드의 식별자와 **같은 값**을 담는 자리로 예약. 연계 시점에 studio 값으로 대체·매핑한다 |
| 구현 위치 | 본 저장소 (`liv_ay_world`) — §12 참고 |

`liv_ay_runtime` 저장소는 **보드게임 GameDefinition 실행용**으로 예약되어 있으며 (liv_ay_contract README 참조), liv_ay_world 구현을 두지 않는다.

## 1.3 liv_ay 생태계에서의 위치

```text
liv_ay_backend  (FastAPI / Firestore / Vertex AI)
├── AI Story Manager  ← 본 문서에서 "Story Engine"
└── 재화·인증·콘텐츠 API

liv_ay_contract + liv_ay_runtime   ← 보드게임 제품 라인 (본 제품과 독립)
liv_ay_studio   (웹)               ← 크리에이터 도구 (OSMU 트랜스미디어)

소비 클라이언트 계보 (studio가 저작 → 각 플레이어가 실행)
├── liv_ay_frontend (Flutter)  ← VN 전용
├── liv_ay_universe (Flutter)  ← books·reels·games·community·shop
└── liv_ay_world    (Unity)    ← 본 제품. universe 다음 단계

liv_ay_world (본 제품)
└── Story Manager의 서사를 공간·엔티티가 있는 월드로 실행하는 런타임
```

**소비 계보에서의 위치 (2026-08-10 확정, §18 #4)**: liv_ay_world는 **독립 Unity 앱**이며 universe에 임베드되지 않는다. universe와 나누는 기준은 장르가 아니라 **편집 가능성**이다 — universe는 읽고·보고·플레이하는 앱이고, liv_ay_world는 그 안에서 세계를 **수정·검증·커밋**한다(Edit 모드·Transaction·Validation·Agent). 궁극적으로 studio가 프리뷰(WebGL)로 연계하지만 지금은 독립적으로 구축한다.

- Story Engine(= backend AI Story Manager)은 **완성된 외부 시스템**으로 취급하며 재설계하지 않는다.
- liv_ay_world는 liv_ay_contract에 **의존하지 않는다**. 두 제품 라인의 계약은 별개다.

## 1.4 제품 목표

1. AI가 화면을 추측하지 않고 구조화된 World State를 읽을 수 있다.
2. AI가 임의 코드를 실행하지 않고 제한된 World API로만 세계를 조작한다.
3. 모든 변경을 검증·취소·재실행할 수 있다.
4. 전투, 건설, 농사, 경제, 스토리 같은 기능을 플러그인으로 확장할 수 있다.
5. 동일한 WorldSpec을 로컬 플레이, 자동 테스트, 서버 실행에 공통으로 사용할 수 있다.

## 1.5 비목표 (MVP)

- 범용 3D 렌더링 (후속 Phase)
- 실시간 대규모 멀티플레이
- 사용자가 작성한 임의 네이티브 코드 실행
- 완전한 물리 시뮬레이션
- 크리에이터 마켓플레이스
- Story Engine 자체의 재설계
- LLM 기반 NPC 자유대화의 상시 실행
- **외부 A2A Gateway 구현** (스키마만 정의, §8.3)

---

# 2. 핵심 설계 원칙

## 2.1 데이터 우선

월드와 엔티티는 에디터 오브젝트가 아니라 직렬화 가능한 데이터가 원본이다.

```text
WorldSpec → World State → Render View
```

렌더러는 상태의 표현 계층이며 게임 상태의 원본이 아니다.

## 2.2 명령 기반 변경

AI와 사용자 도구는 월드 상태를 직접 수정하지 않고 Command를 발행한다. 각 Command는 입력 스키마, 실행 전 검증, 실행 결과, 실패 원인, Undo 정보, 감사 로그를 가진다.

## 2.3 결정론적 시뮬레이션

동일한 초기 상태, 시드, Command 순서는 동일한 결과를 생성한다. 구현 전략은 ADR-015에서 강제한다 (정수 그리드 권위 로직, 시스템별 RNG 스트림, 고정 순회 순서).

## 2.4 플러그인 격리

World Kernel은 장르 규칙(전투·농사·경제·스토리 등)을 알지 않는다. 장르 기능은 모두 Plugin으로 구현한다.

## 2.5 관측 가능성

World State, Component, Command/Event History, 시스템 로그, 성능 지표, Validation 결과는 모두 조회·추적 가능해야 한다.

---

# 3. 전체 아키텍처 — 3 Plane + Protocol Adapter

```text
┌──────────────────────────────────────────────────────┐
│                  External Systems                    │
│  Story Engine(backend) / Creator App / QA / (외부AI) │
└──────────────────────────┬───────────────────────────┘
                           │ Inbound Adapter (MVP: Story/HTTP,
                           │  후속: A2A)
┌──────────────────────────▼───────────────────────────┐
│                    Control Plane                     │
│  World Agent Service                                 │
│  ├── Interpreter / Context / Planner                 │
│  ├── Harness / Evaluator                             │
│  Task / Policy / Permission / Trace / Budget         │
└──────────────────────────┬───────────────────────────┘
                           │ MCP Adapter
┌──────────────────────────▼───────────────────────────┐
│                     World Plane                      │
│  World Kernel                                        │
│  ├── ECS / World State / Command / Query             │
│  ├── Simulation / Event / Transaction / Validation   │
│  ├── Save / Snapshot / Replay                        │
│  ├── Plugin Runtime / Spatial Services               │
└──────────────────────────┬───────────────────────────┘
                           │ View Contract
┌──────────────────────────▼───────────────────────────┐
│                      View Plane                      │
│  Unity 2D View │ Headless View │ (후속: Unity 3D)    │
└──────────────────────────────────────────────────────┘
```

원칙 (v1.4 채택):

1. 핵심 계층은 **Control / World / View 3개 Plane**뿐이다.
2. MCP와 A2A는 레이어가 아니라 **각 경계의 Protocol Adapter**다.
3. Agent의 하위 역할(Interpreter, Planner, Harness, Evaluator)은 별도 Agent·서비스가 아니라 **단일 World Agent Service의 내부 모듈**이다.
4. World Kernel은 자연어·LLM·Plan을 인식하지 않으며 결정론적 World API만 제공한다.
5. 2D/3D는 별도 Plane이 아니라 View Plane의 구현체다.
6. MVP는 **단일 프로세스 모듈러 모놀리스**로 배포한다 (View 제외 구성은 Headless).

## 3.1 계층별 책임

| 계층 | 핵심 책임 | 비책임 |
|---|---|---|
| Control Plane | 요청 해석, 목표 분해, 계획, 하네싱, 평가, 정책·예산·감사 | ECS·저장소 직접 접근 |
| World Plane | 결정론적 상태 변경, 시뮬레이션, 검증, 저장, 플러그인 실행 | LLM 호출, 외부 프로토콜 |
| View Plane | 표현, 입력 변환, 카메라·오디오·UI | 권위 상태 보유, 게임 판정 |

---

# 4. Control Plane

## 4.1 World Agent Service

단일 서비스, 내부 모듈 구성:

```text
World Agent Service
├── Interpreter   : 요청 → 목표·제약·성공 기준
├── Context       : 필요한 최소 World State 조회 (전체 덤프 금지)
├── Planner       : 목표 → 검증 가능한 단계
├── Harness       : 단계 → MCP Tool 호출 그래프, Retry/Replan, Transaction 경계
└── Evaluator     : 결과를 성공 기준과 비교
```

다중 Agent 분리는 다음 조건이 실제로 발생할 때만 도입한다: 독립적인 장시간 작업, 상이한 권한, 별도 실행 환경, 실패 격리 필수, 병렬화 효과 명확.

## 4.2 WorldTask

작업 단위. 내부 요청과 (후속) 외부 A2A 요청이 모두 이 형태로 수렴한다.

```json
{
  "taskId": "task_001",
  "actor": {"type": "user", "id": "user_01"},
  "goal": "마을 북쪽에 방어벽을 추가한다.",
  "worldId": "world_01",
  "constraints": {"preserveNavigation": true, "maxEntities": 30},
  "successCriteria": ["모든 북쪽 입구가 방어 범위에 포함됨", "NPC 이동 경로 유지"]
}
```

결과:

```json
{
  "status": "completed",
  "changeSetId": "changes_101",
  "validation": {"passed": true},
  "snapshotId": "snapshot_220"
}
```

## 4.3 Task 상태 머신

```text
PENDING → PLANNING → EXECUTING → VALIDATING → COMPLETED
```

예외 상태: `RETRYING / REPLANNING / ROLLED_BACK / REJECTED / FAILED / CANCELLED`

`INTERPRETING`, `CONTEXT_LOADING`, `SIMULATING`, `COMMITTING`은 최상위 상태가 아니라 Step/Trace Event로 기록한다.

## 4.4 하네싱 정책

- 모든 쓰기 작업은 Transaction 안에서 실행 (§6.4)
- 변경 전 Snapshot 생성
- Command 수·Entity 수 예산 적용
- 오류 코드 기반 Retry만 허용, 동일 실패 반복 시 Replan, 최대 횟수 초과 시 중단
- 파괴적 변경은 별도 Policy Check
- 결과에 ChangeSet과 Validation Report 포함

## 4.5 안전 제한

- Task별 Tool Allowlist, Agent별 Permission Scope
- 최대 Token/Tool/시간 예산, Transaction Timeout
- 생성·삭제 Entity 한도, 보호 Region/Entity
- MCP Tool 호출 전체 Audit (Trace ID + Agent ID)

---

# 5. World Plane — ECS와 공간 모델

## 5.1 Entity / Component

Entity는 식별자만 가진다. Component는 상태 데이터만 보유한다.

**Core Component (확정 명명 — v1.3 명명을 정본으로 채택):**

| Component | 설명 |
|---|---|
| SpatialTransform | 논리 위치·회전·스케일. 2D는 X/Y(+z=0), 3D는 X/Y/Z |
| GridPosition | 논리 그리드 좌표 (정수) |
| VisualRef | Sprite/Mesh/Prefab의 논리 자산 참조 |
| CollisionShape | 차원 독립 충돌 형상. Adapter가 2D/3D 형상으로 변환 |
| Movement | 이동 속도와 이동 가능 조건 |
| Tags | 검색·규칙용 태그 |
| Lifetime | 임시 객체 수명 |
| Ownership | 생성자·플러그인·플레이어 소유권 |
| Persistence | 저장 대상 여부 |

구 명명(`Transform2D`, `SpriteRef`, `Collider2D`)은 폐기한다. Template 예시를 포함한 모든 스키마·예시는 위 명명을 사용한다.

## 5.2 System

System은 특정 Component 조합을 가진 Entity를 처리하며, 실행 순서는 명시적으로 고정한다:

```text
1. InputSystem  2. CommandSystem  3. MovementSystem  4. LifetimeSystem
5. CollisionSystem  6. PluginSystems  7. EventDispatchSystem
8. ValidationSystem  9. SnapshotSystem
```

> **LifetimeSystem 위치 (2026-08-04 확정)**: Movement 다음, Plugin 이전이다. Movement 뒤에 두면 마지막 Tick에 이동을 마친 뒤 사라지므로 "이동했는데 없어진" 대신 "이동하고 없어진"이 된다. Plugin 이전인 이유는 Core Entity의 생사를 Plugin이 관찰하기 전에 확정하기 위해서다. 동시 만료 시 제거·Event 순서는 EntityId 오름차순으로 고정한다 (결정론).

## 5.3 차원 독립 공간 모델

- World/Region은 `spatialMode`를 선언한다: `grid2d`(MVP 구현) / `free2d` / `grid3d` / `free3d` (스키마만 예약).
- Plugin Manifest는 `supportedSpatialModes`를 명시하고, Plugin Manager가 비호환 설치를 차단한다.
- World Kernel은 공간 서비스 인터페이스에만 의존한다:

```text
ISpatialQuery / INavigationService / ICollisionService
IRaycastService / IPlacementService
```

2D 구현: Grid A*, Tile Occupancy, AABB/Circle 충돌. 3D 구현(후속): NavMesh 또는 3D Grid, Volume Occupancy.

## 5.4 World 구조

```text
World
├── Metadata
├── Regions (각: Chunks / Tiles / Entities, spatialMode, Spawn Point, 인접 Region)
├── Global Variables
├── Event History
└── Plugin States
```

- Chunk: 32×32 또는 64×64 타일. MVP는 전체 로딩 가능하되 API는 Chunk 구조 유지.
- Tile Layer(2D): Ground / Terrain / Collision / Decoration / Interaction / Navigation / Overlay. 판정용 데이터와 시각용 데이터를 분리한다.

---

# 6. World Plane — 실행 모델

## 6.1 Simulation Tick

```text
Input 수집 → Command 검증 → Command 적용 → System Update
→ Event 발행 → Validator 실행 → Snapshot/Log 기록
```

- 시뮬레이션: 초당 10~20 Tick. 렌더링은 프레임률 독립.
- AI 테스트 모드: 비실시간 최대 속도 실행.

## 6.2 Command Bus

모든 변경 경로(Player Input / Creator Tool / AI Agent / Test / Plugin)는 Command Bus 하나로 통일한다.

```json
{
  "commandId": "cmd_0001",
  "type": "spawn_entity",
  "source": {"type": "ai_agent", "id": "world_agent"},
  "tick": 120,
  "payload": {"templateId": "npc.villager", "regionId": "village", "position": {"x": 12, "y": 8}}
}
```

결과는 `success`(생성 ID, 이벤트, undoToken) 또는 `rejected`(errorCode, message)의 구조화된 형태로 반환한다.

## 6.3 Query API

전체 월드 덤프 대신 목적별 조회를 제공한다. 상세 수준: Summary / Standard / Full.

```text
get_world_summary()      get_region(regionId)      get_entities(filter)
get_entity(entityId)     find_by_tag(tags)         find_near(position, radius)
get_spatial_cell(pos)    find_path(start, end)     get_recent_events(filter)
get_command_history(f)   get_validation_report()
```

## 6.4 Transaction 의미론 (신규 확정 — ADR-016)

**월드는 두 모드를 가진다:**

- **Play 모드**: Tick이 진행되고 플레이어 입력이 처리된다. 세계 편집 `AiAgent`는 **읽기 전용**. 개체 `EntityAgent`는 인증된 몸체의 허용된 행동만 제출한다 ([구현 범위](entity-agents.md), 2026-11-06).
- **Edit 모드**: Tick이 일시정지된다. Agent 쓰기 Transaction은 Edit 모드에서만 실행된다.

**Transaction 구현은 Staging Snapshot 방식이다:**

```text
transaction.begin
→ 현재 World State의 Staging 사본 생성 (Snapshot 기반)
→ 모든 쓰기 Command는 Staging에 적용
→ simulation.run은 Staging 위에서 실행 (검증용 Fast Simulation)
→ validation.run은 Staging을 검사
→ commit: Staging을 권위 상태로 원자 교체 + ChangeSet 발행
→ rollback: Staging 폐기, 권위 상태 무변경
```

- Transaction 중 도착한 플레이어 Command는 **거절**한다 (MVP는 단일 사용자 크리에이터 플로우이므로 UI가 Edit 모드를 표시).
- 중첩 Transaction은 지원하지 않는다.
- Commit 시 View Plane에는 ChangeSet 기반 차분 이벤트를 전달한다.

## 6.5 Event Bus

Event는 이미 발생한 사실을 표현한다. Core Event(WORLD_LOADED, ENTITY_SPAWNED, ENTITY_MOVED, REGION_ENTERED, COMMAND_FAILED, VALIDATION_FAILED, SNAPSHOT_CREATED 등)와 Plugin Namespace Event(`combat.DAMAGE_APPLIED` 등)로 구분한다.

순환 방지: Tick당 최대 Event 수, 재귀 깊이 제한, Plugin별 처리 시간 제한, 원인 체인 기록.

## 6.6 결정론 전략 (신규 확정 — ADR-015)

1. **권위 로직은 정수 연산만 사용한다.** 위치·판정은 정수 그리드(`GridPosition`)와 고정소수점(예: 1/1000 단위)으로 계산한다. `SpatialTransform`의 부동소수점 값은 표현(View)용이며 권위 판정에 사용하지 않는다.
2. **RNG는 시드 기반 PCG를 시스템별 독립 스트림으로 분리한다.** 스트림 키 = (worldSeed, systemId). Plugin도 자체 스트림을 발급받는다.
3. **모든 순회는 순서가 고정된다.** Entity 순회는 ID 정렬 순, Event 처리는 발행 순.
4. **State Hash**: N Tick마다 권위 상태의 해시를 기록하고, Replay·Headless/Unity 비교 검증에 사용한다.
5. Unity 물리·렌더링 결과는 권위 상태에 유입되지 않는다 (View Contract에서 차단).

## 6.7 저장 / Snapshot / Replay

- 저장 모델: **Periodic Snapshot + Command/Event Log** 혼합 (순수 Event Sourcing 미채택 — ADR-003).
- Snapshot 포함: World Metadata, Region/Entity/Component/Plugin State, Random Seed(스트림별), Runtime/Plugin Version.
- 기록 대상: WorldTask, Agent Plan/상태 전이, MCP Tool Call, 사용자·AI Command, Domain Event, Plugin 설치·버전 변경, Validation 실패.
- Replay: Snapshot 로드 → Command Log 재실행 → State Hash 비교.

## 6.8 Validator

| 종류 | 검사 대상 |
|---|---|
| Schema Validator | 데이터 형식 |
| World Validator | Tile 범위, 잘못된 참조, 중복 ID, 누락 Template |
| Navigation Validator | Spawn 접근성, 고립 구역, 충돌 타일 오류 |
| Runtime Validator | 무한 Event, 과도한 Entity 생성, System 오류, 성능 예산 초과 |
| Plugin Validator | 의존성, 권한, 버전 호환, Component 충돌 |

수준: Error(차단) / Warning / Info. 자동 복구는 안전한 범위(막힌 Spawn 이동, 기본값 적용, 중복 ID 재발급)만 수행하고, 의미 변경이 큰 복구는 확인을 요구한다.

## 6.9 Plugin 아키텍처

- 구성: `plugin.json` + components / systems / commands / queries / validators / templates / assets / tests
- Manifest: id, version, runtimeVersion, dependencies, 제공 요소 목록, `supportedSpatialModes`
- 권한: world.read/write, entity.spawn/destroy, event.emit, asset.load, persistence.write (external.network은 기본 금지)
- 수명 주기: Discover → Validate → Resolve → Load → Register → Initialize → Run → Suspend → Unload
- **MVP 제외**: Hot Reload와 State Migration은 후속 Phase로 미룬다.
- MVP의 Plugin은 공식(1st-party) C# 어셈블리만 허용한다. 사용자 코드 실행은 비목표.

---

# 7. View Plane

## 7.1 View Contract

- View는 권위 상태를 보유하지 않는다: `Input → World Command`, `World State → View Projection`.
- 핵심 Domain 상태를 MonoBehaviour에만 저장하는 것, Unity Scene을 저장 원본으로 쓰는 것, Unity 물리 결과를 권위 상태로 쓰는 것을 금지한다.
- 2D/3D 전용 타입을 Kernel 공개 계약에 노출하지 않는다.

## 7.2 Unity 2D View (MVP)

Tilemap 렌더링, Sprite/2D Animation, Orthographic Camera, 입력 변환, UI, Audio, Debug Inspector, 2D Asset Profile.

## 7.3 Headless View (MVP)

렌더링 없음. WorldSpec 로드, 최대 속도 Simulation, 결과 JSON 출력, 결정론 참조 구현. AI 자동 검증과 CI에 사용한다.

## 7.4 Unity 3D View (후속)

Mesh/Material, Skeletal Animation, NavMesh, LOD/Streaming. World Command·Query·Event·Save 계약을 변경하지 않고 추가한다. 2D→3D 전환 원칙은 §16(ADR-005)과 v1.3 §24.1의 Migration 원칙을 따른다.

---

# 8. Protocol Adapter

## 8.1 MCP Adapter (내부, MVP 포함)

MCP는 유일한 내부 API가 아니라 **Agent용 프로토콜 어댑터**다.

```text
World Agent → MCP Adapter → Application Service → World Kernel
Unit Test   →               Application Service → World Kernel   (MCP 우회 허용)
```

- World Plane은 프로토콜 비종속 내부 인터페이스를 제공한다: `IWorldQueryService / IWorldCommandService / ISimulationService / IValidationService / ISnapshotService / IPluginService`
- MCP Adapter 책임: Tool Schema 노출, 호출 변환, Permission Scope·Trace ID 전달, 구조화된 오류 변환.
- MCP Adapter에 넣지 않는 것: World 규칙, Command 검증, Transaction 구현, Simulation 로직 (World Plane에 한 번만 존재).
- 설계 원칙: 입출력 JSON Schema 고정, 범용 `execute` Tool 금지, 읽기/쓰기 Tool 분리, 쓰기 Tool은 Transaction ID + Permission Scope 필수, 구조화된 오류 코드, Task별 Tool Allowlist.
- MCP 서버는 다중 프로세스로 분리하지 않는다 (단일 프로세스 내 Namespace 분리).

## 8.2 MVP Tool Set (14개)

```text
[Query]                       [Command]
world.get_summary             transaction.begin
world.get_region              world.spawn
entity.search                 world.update
entity.get                    world.destroy
spatial.find_path             simulation.run
validation.get_last_report    validation.run
                              transaction.commit
                              transaction.rollback
```

Asset, Plugin, Save, Replay Tool은 후속 확장. 과세분화된 Tool보다 안정적인 중간 수준 Tool을 우선한다.

## 8.3 A2A (외부, MVP에서 구현 제외)

- MVP에서는 A2A Gateway를 **구현하지 않는다**. 현재 외부 Agent가 실존하지 않고, Story Engine 연동은 내부 Inbound Adapter(§9)로 충분하다.
- 단, 외부 요청이 `WorldTask`로 수렴하는 구조(§4.2)를 유지하여 후속 A2A 도입 시 Control Plane 변경이 없도록 한다.
- 후속 도입 시 원칙: A2A는 Inbound Adapter이며 실행 계획·World 규칙을 가지지 않는다. 외부에 MCP Tool을 직접 공개하지 않는다.

---

# 9. Story Engine 연동 (Story Adapter)

## 9.1 경계 정의

Story Engine = `liv_ay_backend`의 AI Story Manager (FastAPI, Vertex AI 기반, 완성됨).

```text
Story Manager (backend)          liv_ay_world
─────────────────────            ─────────────────────
장면/캐릭터/대화/선택지    ──▶    Story Adapter Plugin ──▶ World Command
상태 변화 (감정/관계/사건) ──▶    NarrativeState Component 갱신
                          ◀──    World Event (REGION_ENTERED 등) → 스토리 컨텍스트
```

- Story Engine은 World Kernel을 직접 참조하지 않는다. 연동은 Story Adapter Plugin이 담당한다 (ADR-006).
- 통신: HTTP/JSON (backend가 Python, world가 C#이므로 프로세스 경계를 전제).
- **결정론 요구는 World Kernel 내부에만 적용된다.** Story Engine의 LLM 출력은 비결정론적이며, World에는 Command로만 유입되므로 Command Log 재생 시 결정론이 보존된다.

## 9.2 매핑 개요

| Story Manager 개념 | World 개념 |
|---|---|
| 장면(Scene) 전환 | Region 전환 Command / REGION_ENTERED Event |
| 등장 캐릭터 | `npc.*` Template 기반 Entity + `CharacterRole` Component |
| 상태 — 감정(희로애락 0–100), 관계(호의/악의) | `NarrativeState` Component (Story Adapter 소유) |
| 사건 진행도·플래그 | World Global Variables (`story.*` namespace) |
| 유저 선택 결과 | WorldTask 또는 개별 Command로 변환 |

## 9.3 Phase 0 산출물 (필수)

구체 매핑 스키마는 Phase 0에서 다음 산출물로 확정한다:

1. Story Adapter API 계약 (backend ↔ world 요청·응답 JSON Schema)
2. `NarrativeState` Component 스키마
3. 장면 → Command 변환 규칙 표
4. World Event → 스토리 컨텍스트 필터 규칙

---

# 10. 보안 및 신뢰 경계

| 입력·계층 | 신뢰 수준 |
|---|---|
| World Kernel | 높음 |
| 공식 World Agent | 중간~높음 |
| 검증된 공식 Plugin | 중간~높음 |
| Agent 생성 Plan/Command | 낮음 |
| Story Engine 유입 데이터 | 낮음 (콘텐츠는 유저·LLM 생성물) |
| 외부 WorldSpec | 낮음 |

대응: 입력 Schema 검증, 권한 기반 Command, Resource Budget, 변경 전 Snapshot, 감사 로그, 콘텐츠 크기 제한, 파일 경로 직접 접근 금지, LLM API 키는 서버 측 보관 (§13).

---

# 11. 성능 목표 (2D MVP)

| 항목 | 목표 |
|---|---:|
| 활성 Entity | 500~1,000 |
| 전체 저장 Entity | 10,000 |
| 월드 크기 | 512×512 타일 |
| Simulation Tick | 10~20 TPS |
| Command 응답 (로컬) | 50ms 이내 |
| Snapshot 저장 | 2초 이내 |
| Headless 테스트 속도 | 실시간 대비 10배 이상 |
| 초기 로딩 | 5초 이내 |

3D 확장 목표는 해당 Phase 착수 시 v1.3 §20.2를 기준으로 재확정한다.

---

# 12. 코드베이스 구조

구현은 본 저장소(`liv_ay_world`)의 `src/`에 둔다.

```text
src/
├── LivAy.World.Control/          # Control Plane
│   ├── Agent/                    # Interpreter/Context/Planner/Harness/Evaluator 모듈
│   ├── Tasks/                    # WorldTask, 상태 머신
│   ├── Policy/  Security/  Trace/
│
├── LivAy.World.Protocols/
│   ├── MCP/                      # MCP Adapter (MVP)
│   └── A2A/                      # 스키마만 (후속 구현)
│
├── LivAy.World.Kernel/           # World Plane
│   ├── Domain/                   # Entity/Component/Command/Event/World 모델
│   ├── ECS/  Commands/  Queries/  Simulation/  Events/
│   ├── Validation/  Persistence/  Spatial/  Plugins/
│
├── LivAy.World.View.Unity2D/
├── LivAy.World.View.Headless/
│
├── Plugins/
│   ├── Movement/
│   ├── Interaction/
│   └── StoryAdapter/
│
└── Tests/
```

구 문서의 `Sandbox.*`, `WorldOS.*` 네임스페이스와 다중 MCP 서버 프로젝트(`WorldOS.MCP.CoreServer` 등)는 폐기한다.

---

# 13. 배포 구성

## 13.1 MVP

```text
[크리에이터 데스크톱]                     [클라우드]
Unity 2D Client                          liv_ay_backend (기존)
└── Embedded liv_ay_world                ├── AI Story Manager
    ├── World Plane                      ├── LLM 호출 (Vertex AI) + API 키 보관
    ├── View Plane (Unity 2D)            └── 인증·재화·저장
    └── Control Plane (Harness 실행)
                     │
                     └── LLM 호출은 backend 경유 (키를 클라이언트에 두지 않음)
```

- **LLM API 키는 클라이언트에 내장하지 않는다.** Control Plane의 LLM 호출(Interpreter/Planner)은 backend의 프록시 엔드포인트를 경유한다. Harness의 Tool 실행 루프는 로컬에서 돈다.
- Headless 구성: Unity View만 제외하고 동일 (CI·자동 검증용).

## 13.1-b world API 분리 (2026-08-13 확정, ADR-019)

위 그림의 "backend" 한 덩어리는 실제로 **배포 단위 4개**다 —
`liv_ay_backend`의 [서버 분산 체제](../../liv_ay_studio/docs/server-decomposition-plan-v1.0.md)가
`livay-app-api` · `livay-studio-api` · `livay-media-api` · `livay-export-workers`로 확정해 뒀다.
**world는 그 다섯째가 된다.**

```
liv_ay_backend/app/
├── domains/world/            ← 신규 도메인
└── entrypoints/world_api.py  ← 신규 조립 → Dockerfile.world → livay-world-api
```

**분리는 배포 분리이지 저장소 분리가 아니다.** studio가 그렇게 했다 — 코드는 모노레포에
두고 entrypoint가 라우터를 조립해 컨테이너를 따로 빌드한다(모듈러 모놀리스).

### 왜 필요했나 — 주인 없는 책임이 있었다

§8의 Control Plane은 `WorldAgentService`(에이전트 루프)**뿐**이다. 이번에 확정된 것들이
요구하는 계층은 그것이 아니고, 아키텍처에 정의돼 있지 않았다:

| 책임 | 근거 |
|---|---|
| 세계 목록·메타데이터, 분기 계보 | R-5 분기 발행 — 자식 세계의 소유·목록화는 호출자 소관 |
| 소유·위임 (도미너스/미니스터) | R-1, 멀티플레이 |
| 하역·부활 트리거 | "서버 최적화가 월드의 소멸을 주관한다" — **서버를 전제한다** |
| 이동 허용 판단, 순서 강제 | D-3 ①②③ (커널은 월드 1개만 안다) |
| 동시 활성 월드 예산 | K-11 |

특히 소멸과 멀티플레이는 **§13.1 MVP 배치가 상정하지 않은 서버를 요구한다** — 클라이언트가
자기 자신의 소멸을 "서버 최적화"로 주관할 수 없다. §13.2의 분리 조건("다수 World Server
인스턴스")이 이미 충족된 셈이다.

### 이 저장소가 지켜야 하는 것 (backend 규칙에서 따라온다)

| 규칙 | 이쪽에 미치는 영향 |
|---|---|
| **서비스 간 동기 HTTP 금지** (공유 데이터 계층·Cloud Tasks 경유) | Event 보고는 **Unity 앱 셸 → `livay-world-api`** 한 홉이 우리 계약이다. world-api → story_manager는 backend 내부 문제이고 Firestore/Cloud Tasks를 탄다 |
| **도메인 간 직접 import 금지** | `domains/world/`는 `domains/game/story_manager`를 부를 수 없다. 위와 같은 결론 |
| **인증은 각 서비스 자체 검증** (Firebase ID Token) | 인증 게이트웨이가 필요 없다 — world-api가 직접 검증한다 |
| 데이터 계층 비분리 (Firestore 단일 원천) | 세계 목록·계보를 world 전용 DB에 두지 않는다 |

## 13.2 후속 분리 조건

Agent 부하와 Simulation 부하의 독립 확장 필요, 외부 A2A 트래픽 증가, 물리적 보안 경계 필요, 다수 World Server 인스턴스 — 이 조건이 확인될 때만 서비스 분리를 검토한다 (Agent Service / World Server / Asset Service). MVP 범위가 아니다.

---

# 14. MVP 범위

## 14.1 포함

- `grid2d` World, Region/Chunk 모델
- 차원 독립 ECS (SpatialTransform, 정수 그리드 권위 로직)
- 결정론적 Tick Simulation + State Hash
- Command Bus, Query API, Event Bus
- Transaction (Staging Snapshot 방식, Edit/Play 모드)
- Snapshot / Replay
- Validator (Schema/World/Navigation/Runtime/Plugin)
- Plugin SDK 및 Loader (Hot Reload 제외)
- 단일 World Agent Service (Interpreter/Context/Planner/Harness/Evaluator 모듈)
- MCP Adapter + Tool 14개
- Unity 2D View, Headless View
- 기본 Creator Inspector
- Story Adapter Plugin (backend 연동)
- 공식 Plugin 2종: **Interaction / StoryAdapter**

> **Movement는 Core다 (2026-08-02 확정)**: v1.5 초안은 §5.2에서 MovementSystem을 Core System 고정 순서에 넣으면서 여기서는 공식 Plugin으로도 적었다. 이 모순을 **Core 유지**로 정리한다.
>
> 근거: ① 위치·이동은 커널의 근본 개념이고 §5.2의 System 실행 순서에 이미 고정돼 있다. ② Plugin으로 옮기면 네임스페이스 규칙상 `move_entity`가 `movement.move_entity`가 되어 CommandLog 포맷과 이미 실증된 parity 해시가 바뀌고, 저장된 save 데이터를 재생할 수 없게 된다. ③ Plugin SDK의 실효성은 Interaction·StoryAdapter 두 플러그인으로 이미 증명됐으므로 Movement 이관으로 추가로 얻는 것이 없다.

## 14.2 제외 (구 문서 대비 변경점 포함)

- ~~A2A Gateway 구현~~ → WorldTask 스키마만 (§8.3)
- ~~기본 Plugin 7종~~ → 3종으로 축소. Combat/Building/Inventory Lite는 코어 가설 검증 후 추가
- ~~Plugin Hot Reload~~ → 후속
- ~~다중 MCP 서버 프로세스~~ → 단일 프로세스
- ~~독립 Interpreter/Planner/Validation Agent~~ → 단일 서비스 내 모듈
- 네트워크 멀티플레이, 사용자 코드 Plugin, Marketplace, 복잡한 물리, 무한 절차 생성, 모딩 IDE

---

# 15. 개발 단계

> 일정은 **엔지니어 1~2인 전담 가정의 추정치**이며 확정 전 재검토가 필요하다 (§18).

## Phase 0: 계약 정의 — 약 3주

- WorldSpec, SpatialTransform/spatialMode, Entity/Component/Command/Event JSON Schema
- Plugin Manifest (+ supportedSpatialModes)
- WorldTask Schema, Task 상태 머신
- MCP Tool 14개의 JSON Schema
- **Story Adapter 계약 (§9.3의 산출물 4종)**
- ADR 확정 (§16)

완료 조건: 스키마에 3D 확장 필드가 존재하되 2D 구현이 복잡성을 부담하지 않음. Unity 타입이 Core 계약에 없음. Story Adapter 계약에 대해 backend 측 합의 완료.

## Phase 1: Headless Kernel — 약 8주

ECS, Tick, Command/Event Bus, Query, Transaction(Staging), Snapshot/Replay, Validator, 공간 서비스(2D), CLI Test Runner.

완료 조건: 렌더러 없이 `grid2d` 월드 실행. 결정론 테스트 통과(State Hash 일치). Save/Load Hash 일치. Staging Transaction의 Commit/Rollback 동작.

## Phase 2: Agent Harness + MCP — 약 6주

MCP Adapter, Application Service, World Agent Service(모듈 5종), Trace/Audit, backend LLM 프록시 연동.

완료 조건: 자연어 요청 → WorldTask → Plan 변환. Agent가 MCP Tool만으로 Headless 월드 수정. Simulation·Validation·Commit/Rollback 자동 수행. 실패 시 Retry/Replan 동작.

## Phase 3: Unity 2D View — 약 6주

Tilemap, Sprite View, 입력, Camera, Debug Inspector, 2D Asset Profile.

완료 조건: Headless와 Unity 2D의 State Hash 일치. 동일 Command Log 재생 가능. Edit/Play 모드 UI.

> **진행 상황 (2026-08-02)**: State Hash 일치 **실증** (`parity`, final `9edfcfab0ea460c8`). Edit/Play 모드 UI 동작 확인. 남은 것: V-1~V-5 성능 프로파일링, 2D Asset Profile(현재는 절차적 스프라이트).

## Phase 4: Story Engine 통합 + 제품화 — 약 6주

Story Adapter Plugin, NarrativeState, backend 연동, Movement/Interaction Plugin, Creator Inspector, 성능 최적화.

완료 조건: Story Manager의 장면 진행이 2D 월드에서 실행됨. backend 수정 없이 Adapter만으로 연동. 활성 Entity 500 목표 달성.

## Phase 5+ (후속, 착수 시 재기획)

2D 제품 고도화(Combat/Building/Inventory Plugin, Save Backend) → A2A Gateway → 3D 기반 확장 → 2D→3D 승격 도구 → 3D 제품화. 3D 관련 원칙은 v1.3 §15.5, §24.1~24.2를 기준으로 한다.

---

# 16. ADR 통합

구 문서의 ADR을 통합·재번호한다. 본 목록이 정본이다.

| ADR | 결정 | 출처 |
|---|---|---|
| ADR-001 | Unity DOTS 비종속 경량 Custom ECS 사용 | v1.2/1.3 유지 |
| ADR-002 | 권위 판정은 Grid + 자체 충돌 서비스. Unity 물리는 비권위 연출 전용 | v1.2/1.3 유지 |
| ADR-003 | 저장은 Snapshot + Command Log 혼합. 순수 Event Sourcing 미채택 | v1.2/1.3 유지 |
| ADR-004 | 런타임 중 AI 생성 코드 실행 금지. 공식 Plugin 승격 절차로만 기능 추가 | v1.2/1.3 유지 |
| ADR-005 | 2D/3D는 동일 Kernel의 View 구현체. 계약 공통, 공간 데이터·Profile만 확장 | v1.3 유지 |
| ADR-006 | Story Engine은 backend의 완성된 외부 시스템. Story Adapter Plugin으로만 연동 | v1.3 수정 |
| ADR-007 | 세계 편집 Agent↔World는 MCP. 개체 Agent는 권위 Application Service의 제한된 EntityActionPort 사용 | 2026-11-06 개체 실행 범위 확장 |
| ADR-008 | 외부 Agent 통신은 A2A로 하되 **MVP에서는 스키마만 정의, 구현 연기** | v1.3 수정 |
| ADR-009 | 요청 해석·계획·하네싱·평가는 Control Plane 책임. Kernel은 자연어·LLM 비인식 | v1.3 유지 |
| ADR-010 | 핵심 계층은 Control/World/View 3개 Plane. MCP/A2A는 Protocol Adapter | v1.4 채택 |
| ADR-011 | 세계 편집은 단일 World Agent Service의 내부 모듈. 세계 안 개체는 독립 상태·정책을 가지며 Runtime 공유 | 2026-11-06 개체 실행 범위 확장 |
| ADR-012 | Kernel과 Application Service는 MCP 비종속. 테스트는 MCP 우회 직접 호출 허용 | v1.4 채택 |
| ADR-013 | (A2A 도입 시) A2A는 Inbound Adapter이며 실행 계획·World 규칙을 갖지 않음 | v1.4 채택 |
| ADR-014 | 논리 계층 분리 + 단일 프로세스 모듈러 모놀리스 배포 | v1.4 채택 |
| **ADR-015** | **결정론 전략**: 정수 그리드/고정소수점 권위 로직, 시스템별 시드 RNG 스트림, 고정 순회 순서, State Hash 검증 | 신규 (§6.6) |
| **ADR-016** | **Transaction 의미론**: Edit/Play 모드 분리, Staging Snapshot 기반 Commit/Rollback, Transaction 중 플레이어 Command 거절, 중첩 미지원 | 신규 (§6.4) |
| **ADR-017** | **구현 언어·위치**: C#/.NET (Kernel·Control·Headless) + Unity(View). 구현은 `liv_ay_world` 저장소. `liv_ay_runtime`은 보드게임 라인 전용 | 신규 (§1.2) |
| **ADR-018** | **LLM 호출 경로**: API 키는 backend 보관. Control Plane의 LLM 호출은 backend 프록시 경유 | 신규 (§13.1) |
| **ADR-019** | **world API는 배포 단위로 분리**: `liv_ay_backend` 모노레포에 `domains/world/` + `entrypoints/world_api.py`를 두고 **`livay-world-api`** 컨테이너로 배포한다 (studio-api 선례). 저장소는 나누지 않는다 | 신규 (§13.1, 2026-08-13) |

---

# 17. 성공 기준

MVP는 다음을 만족하면 성공으로 본다. 실증된 항목은 검증 수단을 함께 기록한다.

| # | 기준 | 상태 | 검증 수단 |
|---|---|---|---|
| 1 | 동일 WorldSpec·Seed가 Headless와 Unity 2D에서 동일한 State Hash를 생성 | **실증 (2026-08-02)** | `parity` 시나리오 — 양쪽 final hash `9edfcfab0ea460c8` 일치 |
| 2 | AI가 Query와 Command만으로 테스트 월드를 수정 | 실증 (Mock LLM) | `agent` CLI, Agent 테스트 4종 |
| 3 | 잘못된 변경은 Validator가 차단하고 Transaction Rollback 가능 | 실증 | TX 테스트 5종 (Validation 실패 시 Commit 거절) |
| 4 | Story Manager를 backend 수정 없이 Story Adapter로 연결 | **부분 실증 (양방향 조립 완료)** | 수신: StoryAdapter Plugin + 운영 파서(`Shell/ScenePayloadLoader`). 송신: `Shell/EventReportSender` — 커서·재전송·간극 통지, 전송 수단 주입으로 망 없이 검증. 받는 쪽은 `livay-world-api`에 구현됨(ADR-019). 남은 것은 **Unity 측 배선**(MonoBehaviour 드라이버 + 실 HTTP 전송)이며 Unity에서만 확인된다 |
| 5 | 공식 Plugin을 Kernel 재컴파일 없이 설치·제거 | **실증** | `plugins` CLI — `artifacts/plugins/`의 DLL을 런타임 발견·로드 (Interaction·StoryAdapter 2종). Headless는 Plugin을 컴파일 타임에 참조하지 않는다. Plugin 테스트 4종 |
| 6 | Command Log를 재생해 버그를 재현 | **실증 (디스크 왕복)** | `save`/`replay` — Snapshot+CommandLog 디스크 저장 후 재생, 해시 대조. 변조 시 첫 발산 Tick과 구간 Command 보고 |
| 7 | 500개 이상의 활성 Entity를 목표 Tick에서 처리 | 실증 (Headless 1,000) | 벤치 K-1 (Unity 측 V-4 측정은 미완) |
| 8 | World Agent가 Kernel 직접 참조 없이 MCP Tool만으로 수행 | 실증 | Agent Harness — Tool 14개 경유 |
| 9 | WorldTask ID·Agent Session·MCP Tool Call·World Command가 하나의 Trace로 연결 | 실증 | `--trace` 출력 (task.transition / llm.call / tool.call / tx.commit) |

---

# 18. 미결 사항 (확정 전 결정 필요)

| # | 항목 | 옵션 / 비고 |
|---|---|---|
| 1 | Phase별 일정·인력의 현실성 | §15 추정은 1~2인 가정. 실제 투입 인력 확정 후 재산정 |
| ~~2~~ | ~~Unity 에디션·버전~~ | **확정 (2026-08-02)**: Unity 6000.3.20f1 (macOS Apple Silicon LTS). 실행·parity 대조 완료. 라이선스 비용만 별도 확인 |
| 3 | Control Plane의 LLM 모델·예산 | backend의 기존 예산 캡 체계와 통합 여부 |
| ~~4~~ | ~~크리에이터 제품 형태~~ | **확정 (2026-08-10)**: `liv_ay_world`는 **독립 Unity 앱**이며 `universe`·`runtime`과 독립적으로 구축한다. 소비 플레이어 계보에서 **universe 다음** 단계이고, 궁극적으로 studio가 프리뷰로 연계한다. universe와 분리하는 이유는 복잡도 — 구체적으로는 **편집 가능성**(Edit 모드·Transaction·Validation·Agent)이다. 데스크톱 단독도, universe 임베드도 아니다. 근거·잔여 미결: [제품형태 논의](제품형태_논의_§18-4.md) |
| 5 | Story Adapter 계약의 backend 측 오너 | Plugin 구현·검증 완료. 남은 것은 앱 셸 HTTP 연동 주체(#4와 연동)와 Event 수신 엔드포인트 신설 여부 |
| ~~6~~ | ~~고정소수점 정밀도~~ | **확정 (2026-08-02)**: 1/1000 단위 (`Fx`). 구현·결정론 검증 완료 |
| 7 | 3D Phase 착수 판단 기준 | 2D 제품 지표(사용률·콘텐츠 수) 기준 정의 |

---

# 부록: 구 문서 대비 주요 변경 이력

| 변경 | 근거 |
|---|---|
| 3 Plane + Protocol Adapter 구조 확정 | v1.4 권고 채택 |
| A2A 구현을 MVP에서 제외 | 외부 Agent 부재, 검토 의견 |
| 기본 Plugin 7종 → 3종 | 코어 가설(AI의 월드 수정·검증) 검증에 필수인 것만 유지 |
| Component 명명 통일 (SpatialTransform 등) | v1.2/v1.3 간 충돌 해소 |
| 결정론 전략 ADR-015 신설 | Hash 일치 목표의 구현 전제 명시 |
| Transaction×Tick 의미론 ADR-016 신설 | 기존 문서의 미정의 공백 해소 |
| 구현 언어·저장소 ADR-017 신설 | liv_ay_contract(TS)와의 관계, liv_ay_runtime 용도 충돌 해소 |
| LLM 키 경로 ADR-018 신설 | 단일 프로세스 배포 권고와 키 보안의 충돌 해소 |
| Story Engine 실체 명시 (backend AI Story Manager) | 생태계 실상 반영 |
| Phase 축소 재편 (0→4 + 후속) | 범위 축소 반영 |
