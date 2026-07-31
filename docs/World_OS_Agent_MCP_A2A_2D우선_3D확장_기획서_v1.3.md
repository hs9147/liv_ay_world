# World OS
## Agent·MCP·A2A 계층 및 2D 우선/3D 확장 아키텍처 기획서 v1.3

> 전제: Story Engine은 이미 완성되어 있다. 본 문서는 **World OS를 2D로 먼저 구현한 뒤 동일한 World State와 World API를 유지하면서 3D 표현·물리·내비게이션 계층을 추가하는 단계적 제품 및 기술 아키텍처**를 정의한다.


## 핵심 변경 요약

- 내부 요청 처리와 실행 계획은 **World Agent Layer**가 담당한다.
- Agent는 사용자 요청을 해석하고, 필요한 World Query·Command·Simulation·Validation을 조합하는 **하네싱(Harnessing)**을 수행한다.
- World OS의 기능은 내부 Agent에 직접 노출하지 않고 **MCP Tool Layer**를 통해 구조화된 도구로 제공한다.
- 외부 Agent, 서비스, 다른 World OS 인스턴스와의 통신은 **A2A Gateway**를 통해 수행한다.
- MCP는 내부 도구 호출 계약, A2A는 외부 Agent 간 위임·협업 계약으로 역할을 분리한다.
- 모든 실행은 Agent → MCP → World Kernel 순서로 내려가며, 결과는 역순으로 반환된다.

- 1차 제품은 **2D 탑다운 World OS**로 구현한다.
- 3D는 Core 재개발이 아니라 **Unity 3D Dimension Adapter**로 추가한다.
- ECS, Command, Event, Save, Plugin, AI Interface는 2D/3D 공통이다.
- 위치·충돌·내비게이션은 처음부터 차원 독립 인터페이스로 설계한다.
- 2D 콘텐츠의 3D 전환은 자동 고품질 변환이 아니라 **논리 상태 유지 + 공간 승격 + 자산 Profile 교체** 방식이다.
- 2D 제품화 이후 3D 기반 확장, 승격 도구, 3D 제품화 순으로 진행한다.

---


# 1. 목표

## 1.1 제품 목표

사용자와 AI가 동일한 세계를 생성·수정·실행·검증할 수 있는 범용 World OS를 구축한다. 1차 제품은 2D 탑다운으로 구현하고, 코어를 재작성하지 않은 채 3D Adapter와 공간 시스템을 추가할 수 있어야 한다.

핵심 목표는 다음과 같다.

1. AI가 화면을 추측하지 않고 구조화된 World State를 읽을 수 있어야 한다.
2. AI가 임의 코드를 실행하지 않고 제한된 World API로 세계를 조작해야 한다.
3. 모든 변경을 검증·취소·재실행할 수 있어야 한다.
4. 전투, 건설, 농사, 경제, 스토리 같은 기능을 플러그인으로 확장할 수 있어야 한다.
5. 동일한 WorldSpec을 로컬 플레이, 자동 테스트, 서버 실행에 공통으로 사용할 수 있어야 한다.

## 1.2 비목표

초기 버전에서는 다음을 포함하지 않는다.

- 1차 MVP에서의 범용 3D 렌더링
- 실시간 대규모 멀티플레이
- 사용자가 작성한 임의 네이티브 코드 실행
- 완전한 물리 시뮬레이션
- 크리에이터 마켓플레이스
- Story Engine 자체의 재설계
- LLM 기반 NPC 자유대화의 상시 실행

---

# 2. 핵심 설계 원칙

## 2.1 데이터 우선

월드와 엔티티는 에디터 오브젝트가 아니라 직렬화 가능한 데이터가 원본이다.

```text
WorldSpec
  → World State
  → Render View
```

렌더러는 상태의 표현 계층이며, 게임 상태의 원본이 아니다.

## 2.2 명령 기반 변경

AI와 사용자 도구는 월드 상태를 직접 수정하지 않고 Command를 발행한다.

```text
SpawnEntityCommand
MoveEntityCommand
SetComponentCommand
DestroyEntityCommand
EmitEventCommand
```

각 Command는 다음 속성을 가진다.

- 입력 스키마
- 실행 전 검증
- 실행 결과
- 실패 원인
- Undo 정보
- 감사 로그

## 2.3 결정론적 시뮬레이션

동일한 초기 상태, 시드, Command 순서가 주어지면 동일한 결과를 생성한다.

이를 통해 다음이 가능해진다.

- 버그 재현
- 자동 테스트
- 리플레이
- AI 수정 전후 비교
- 서버 권위 모델로의 확장

## 2.4 플러그인 격리

World Kernel은 장르 규칙을 알지 않는다.

- 전투
- 농사
- 제작
- 경제
- 퀘스트
- 스토리
- 차량

위 기능은 모두 Plugin으로 구현한다.

## 2.5 관측 가능성

모든 주요 상태 변화는 조회·추적 가능해야 한다.

- 현재 World State
- 엔티티별 Component
- Command History
- Event History
- 시스템 로그
- 성능 지표
- Validation 결과

---

# 3. 전체 아키텍처

```text
┌─────────────────────────────────────────────────────────────┐
│                     External Ecosystem                      │
│ External Agents / Creator Apps / Other World OS / Services  │
└────────────────────────────┬────────────────────────────────┘
                             │ A2A
┌────────────────────────────▼────────────────────────────────┐
│                        A2A Gateway                          │
│ Discovery │ Authentication │ Delegation │ Task Lifecycle    │
│ Streaming │ Result Contract │ Policy │ Audit                │
└────────────────────────────┬────────────────────────────────┘
                             │ Internal Task Contract
┌────────────────────────────▼────────────────────────────────┐
│                    World Agent Layer                        │
│ Request Interpreter │ Planner │ Harness │ Supervisor         │
│ Context Builder │ Recovery │ Evaluator │ Session Memory      │
└────────────────────────────┬────────────────────────────────┘
                             │ MCP Client
┌────────────────────────────▼────────────────────────────────┐
│                       MCP Tool Layer                        │
│ World Query │ World Command │ Simulation │ Validation        │
│ Transaction │ Asset │ Plugin │ Save/Replay │ Diagnostics      │
└────────────────────────────┬────────────────────────────────┘
                             │ Typed Internal API
┌────────────────────────────▼────────────────────────────────┐
│                         World OS                            │
│ World Kernel │ ECS │ Simulation │ Command │ Query            │
│ Event │ Save/Replay │ Validator │ Plugin Manager             │
│ Spatial Model │ Asset Registry │ Policy Enforcement          │
└───────────────┬────────────────────────┬────────────────────┘
                │                        │
        Presentation API         Spatial/Physics API
                │                        │
┌───────────────▼────────────┐  ┌────────▼───────────────────┐
│     2D Adapter (Phase 1)   │  │    3D Adapter (Phase 2)    │
│ Tilemap / Sprite / 2D UI   │  │ Mesh / Material / 3D UI    │
│ Grid Nav / 2D Collision    │  │ NavMesh / 3D Collision     │
└───────────────┬────────────┘  └────────┬───────────────────┘
                └───────────────┬─────────┘
                                │ Platform Adapter
┌───────────────────────────────▼────────────────────────────┐
│ Unity Client │ Headless │ Dedicated Server │ Web(향후)     │
└────────────────────────────────────────────────────────────┘
```

핵심 원칙은 다음과 같다.

1. 외부 통신은 A2A Gateway에서 종료한다.
2. 사용자 요청과 외부 Task는 World Agent가 해석한다.
3. Agent는 World OS를 직접 조작하지 않고 MCP 도구를 조합한다.
4. MCP는 내부 실행 계약이며, 권한·스키마·오류·관측성을 표준화한다.
5. World Kernel은 Agent나 LLM을 알지 않으며 결정론적 World API만 제공한다.
6. 2D와 3D는 동일 World State를 표시하는 Dimension Adapter다.

---

# 3.1 계층별 책임

| 계층 | 핵심 책임 | 비책임 |
|---|---|---|
| A2A Gateway | 외부 Agent 발견, 인증, 작업 위임, 상태 추적, 결과 전달 | World State 직접 변경 |
| World Agent Layer | 요청 해석, 목표 분해, 계획, 도구 선택, 실행 하네싱, 복구 | ECS·저장소 직접 접근 |
| MCP Tool Layer | World 기능을 타입 안전한 Tool로 노출, 권한·스키마·오류 표준화 | 자연어 의도 해석 |
| World Kernel | 결정론적 상태 변경, 시뮬레이션, 검증, 저장 | LLM 호출과 외부 프로토콜 처리 |
| Dimension Adapter | 2D/3D 표현, 입력, 공간 서비스 구현 | 게임의 권위 상태 보유 |

# 3.2 요청 처리 흐름

```text
사용자 또는 외부 Agent 요청
→ A2A Gateway 수신 및 인증
→ World Agent가 의도·목표·제약 해석
→ Context Builder가 필요한 World State 조회
→ Planner가 실행 계획 생성
→ Harness가 MCP Tool 호출 순서 구성
→ Transaction 시작
→ MCP를 통해 Query/Command/Simulation 실행
→ Validator와 Evaluator가 결과 검사
→ 성공 시 Commit, 실패 시 보정 또는 Rollback
→ 결과·근거·변경 요약 반환
```

내부 UI에서 발생한 요청은 A2A Gateway를 우회해 World Agent에 직접 전달할 수 있다. 단, 이후 실행 경로는 동일하게 MCP를 거친다.

---

# 3.3 World Agent Layer

## Agent 역할

### Request Interpreter

자연어 또는 구조화된 Task를 다음 요소로 변환한다.

- 목표
- 대상 World/Region/Entity
- 작업 유형
- 제약 조건
- 성공 기준
- 허용 위험도
- 사용 가능한 Plugin/Tool

### Context Builder

요청에 필요한 최소 World Context만 조회한다.

- World Summary
- 관련 Region
- 관련 Entity와 Component
- 최근 Event
- Plugin Capability
- Validation Warning
- 사용자의 현재 선택 영역

전체 World Dump는 기본적으로 금지한다.

### Planner

목표를 검증 가능한 단계로 분해한다.

```text
목표: 마을 북쪽에 방어 시설을 추가

1. 북쪽 경계와 통로 조회
2. 설치 가능한 타일 탐색
3. 방어 시설 Template 조회
4. 배치 계획 생성
5. Transaction 실행
6. Navigation/Collision Simulation
7. Validation
8. Commit
```

### Harness

Planner의 계획을 실제 실행 가능한 MCP 호출 그래프로 변환한다.

Harness 책임:

- Tool 선택
- 인자 채우기
- 호출 순서 및 의존성
- 병렬 실행 가능성 판단
- Timeout과 Retry
- Transaction 경계
- 중간 결과 저장
- 오류 코드별 복구 분기
- Simulation/Validation 자동 삽입
- 결과 정규화

### Supervisor

장시간 또는 다단계 작업을 감독한다.

- 계획 승인
- 예산 관리
- 무한 루프 방지
- 하위 Agent 호출 관리
- 실패 횟수 제한
- 사람 확인이 필요한 지점 판정

### Evaluator

실행 결과를 성공 기준과 비교한다.

- 구조적 유효성
- 플레이 가능성
- 성능 예산
- 사용자 요청 충족도
- 변경 범위 초과 여부
- 회귀 발생 여부

## Agent 구성 원칙

초기에는 다중 Agent를 과도하게 분리하지 않고 하나의 Supervisor Agent와 역할별 내부 모듈로 구현한다.

```text
World Supervisor Agent
├── Interpreter
├── Context Builder
├── Planner
├── Harness
└── Evaluator
```

복잡도가 증가하면 다음을 독립 Agent로 분리한다.

- World Builder Agent
- Simulation Agent
- Validation Agent
- Asset Agent
- Migration Agent
- Plugin Developer Agent

---

# 3.4 Harness 실행 상태 머신

```text
RECEIVED
→ INTERPRETING
→ CONTEXT_LOADING
→ PLANNING
→ READY
→ EXECUTING
→ SIMULATING
→ VALIDATING
→ COMMITTING
→ COMPLETED
```

오류 경로:

```text
EXECUTING
→ RETRYABLE_ERROR
→ RETRY

EXECUTING
→ RECOVERABLE_ERROR
→ REPLAN

VALIDATING
→ VALIDATION_FAILED
→ ROLLBACK
→ REPLAN

ANY_STATE
→ POLICY_BLOCKED
→ REJECTED
```

모든 상태 전이는 Task Log에 기록한다.

---

# 3.5 MCP Tool Layer

## 목적

MCP는 Agent와 World OS 사이의 내부 도구 계약이다.

MCP Server는 World Kernel, Plugin Manager, Asset Registry, Test Runner의 기능을 제한된 Tool로 노출한다.

## MCP Server 분리

```text
world-core-mcp
├── Query
├── Command
├── Transaction
└── Event

world-simulation-mcp
├── Run
├── Step
├── Replay
└── Compare

world-validation-mcp
├── Validate World
├── Validate Navigation
├── Validate Plugin
└── Regression Test

world-asset-mcp
├── Search Asset
├── Resolve Profile
├── Validate Asset
└── Import Request

world-plugin-mcp
├── List Capability
├── Install
├── Enable
├── Disable
└── Inspect Manifest
```

초기 구현에서는 하나의 프로세스로 배포할 수 있지만 논리적 Namespace는 분리한다.

## Tool 계약 예시

```json
{
  "name": "world.command.spawn_entity",
  "input": {
    "worldId": "world_01",
    "templateId": "building.wall.wood",
    "position": {"x": 20, "y": 10, "z": 0},
    "transactionId": "tx_100"
  },
  "output": {
    "status": "success",
    "entityIds": ["entity_900"],
    "events": ["ENTITY_SPAWNED"]
  }
}
```

## MCP 설계 원칙

- Tool 입력과 출력은 JSON Schema로 고정한다.
- 자연어만 받는 범용 `execute` Tool을 만들지 않는다.
- 읽기 Tool과 쓰기 Tool을 명확히 분리한다.
- 쓰기 Tool은 Transaction ID와 권한 Scope를 요구한다.
- 모든 Tool은 구조화된 오류 코드를 반환한다.
- Tool 호출은 Trace ID와 Agent ID를 기록한다.
- Agent가 접근 가능한 Tool 목록은 Task별로 제한한다.

---

# 3.6 A2A Gateway

## 목적

A2A는 World OS 외부의 Agent·서비스와 작업 단위로 통신하기 위한 경계다.

외부 시스템이 MCP Tool을 직접 호출하지 않도록 한다.

## 외부 Agent 예시

- Story Engine Agent
- 외부 Creator Agent
- Asset Generation Agent
- QA Agent
- 다른 World OS 인스턴스
- 교육·시뮬레이션 서비스
- 배포·빌드 Agent

## A2A Task 모델

```json
{
  "taskId": "task_ext_001",
  "type": "world.modify",
  "goal": "마을 주변에 야간 방어 구조를 추가한다.",
  "worldRef": "world_01",
  "constraints": {
    "maxEntities": 50,
    "allowedPlugins": ["building.core"],
    "preservePaths": true
  },
  "successCriteria": [
    "모든 입구가 방어 범위에 포함됨",
    "NPC 이동 경로가 유지됨"
  ]
}
```

## A2A Gateway 책임

- Agent Card/Capability 공개
- 상대 Agent 식별과 인증
- Task 생성·수락·거절
- 상태 및 진행 이벤트 전달
- 결과 Artifact 전달
- 취소와 Timeout
- 멱등성
- Rate Limit
- 감사 로그
- 외부 입력 안전 검사

## 내부 변환

```text
A2A Task
→ Internal WorldTask
→ World Agent Session
→ MCP Tool Calls
→ World ChangeSet
→ A2A Result
```

## 외부 결과

A2A 결과에는 단순 성공 메시지가 아니라 다음을 포함한다.

- Task 상태
- 적용된 ChangeSet
- 생성·변경·삭제 Entity
- Validation Report
- Replay/Snapshot Reference
- 경고
- 재시도 가능 여부
- 사람이 확인해야 하는 항목

---

# 3.7 MCP와 A2A 역할 구분

| 기준 | MCP | A2A |
|---|---|---|
| 대상 | 내부 Agent ↔ Tool/World OS | 외부 Agent ↔ World OS Agent |
| 단위 | 짧고 구체적인 Tool Call | 장기 실행 가능한 Task |
| 입력 | 엄격한 Tool Schema | 목표·제약·성공 기준 |
| 상태 | 요청/응답 중심 | Task Lifecycle |
| 신뢰 경계 | 내부 또는 제한된 로컬 경계 | 외부 비신뢰 경계 |
| 책임 | 실행 기능 제공 | 위임, 협업, 진행, 결과 |
| 직접 World 변경 | MCP 쓰기 Tool을 통해 가능 | 직접 불가, 내부 Agent에 위임 |

---

# 4. 런타임 계층

## 4.1 Domain Layer

플랫폼에 의존하지 않는 핵심 모델이다.

포함 요소:

- Entity ID
- Component 데이터
- Region
- Tile
- World Clock
- Event
- Command
- Query
- Snapshot

이 계층은 Unity의 `GameObject`, `MonoBehaviour`, `Transform`에 의존하지 않는다.

## 4.2 Simulation Layer

게임 규칙을 일정한 Tick 단위로 실행한다.

```text
Input 수집
→ Command 검증
→ Command 적용
→ System Update
→ Event 발행
→ Validator 실행
→ Snapshot/Log 기록
```

권장 기본 Tick:

- 시뮬레이션: 초당 10~20 Tick
- 렌더링: 프레임률에 독립
- AI 테스트 모드: 가능한 한 빠르게 비실시간 실행

## 4.3 Presentation Layer

World State를 화면에 표현하는 플랫폼·차원별 Adapter 계층이다.

공통 책임:

- View Entity 수명 주기
- Animation 상태 매핑
- Camera
- UI
- Audio
- Particle/VFX
- Debug Overlay
- Asset ID 해석

2D 구현:

- Tilemap
- Sprite Renderer
- 2D Animation
- Orthographic Camera

3D 확장:

- Mesh Renderer
- Material
- Skeletal Animation
- Perspective/Orthographic Camera
- LOD 및 가시성 처리

Presentation Layer는 게임 판정과 권위 상태를 보유하지 않는다. 3D 추가 시에도 World Kernel과 장르 Plugin의 상태 모델은 그대로 유지한다.

## 4.4 Infrastructure Layer

- 저장소
- 네트워크
- AI Gateway
- 파일 시스템
- 로그
- 자산 로딩
- 플러그인 패키지 로딩

---

# 5. ECS 설계

## 5.1 Entity

Entity는 정수 또는 UUID 형태의 식별자만 가진다.

```json
{
  "entityId": "npc_1024"
}
```

## 5.2 Component

Component는 상태 데이터만 보유한다.

초기 Core Component:

| Component | 설명 |
|---|---|
| SpatialTransform | 논리 위치, 회전, 스케일. 2D는 X/Y, 3D는 X/Y/Z를 사용 |
| GridPosition | 논리 그리드 좌표. 2D 타일과 3D 복셀·셀 배치에 공통 사용 |
| VisualRef | Sprite, Mesh, Prefab 등 표현 자산의 논리 참조 |
| CollisionShape | 차원 독립 충돌 형상 정의. Adapter가 2D/3D 형상으로 변환 |
| Movement | 이동 속도와 이동 가능 조건 |
| Tags | 검색 및 규칙용 태그 |
| Lifetime | 임시 객체 수명 |
| Ownership | 생성자·플러그인·플레이어 소유권 |
| Persistence | 저장 대상 여부 |

선택 Plugin Component:

| 플러그인 | Component 예시 |
|---|---|
| Combat | Health, Attack, Defense, StatusEffect |
| Inventory | Inventory, Item, Equipment |
| NPC | Schedule, Memory, Affinity, Faction |
| Building | Placeable, Durability, BuildCost |
| Farming | Crop, Soil, Growth |
| Story | CharacterRole, NarrativeState |

## 5.3 System

System은 특정 Component 조합을 가진 Entity를 처리한다.

예:

```text
MovementSystem:
  SpatialTransform 또는 GridPosition + Movement

CombatSystem:
  Health + Attack

LifetimeSystem:
  Lifetime
```

System의 실행 순서는 명시적으로 고정한다.

```text
1. InputSystem
2. CommandSystem
3. MovementSystem
4. PhysicsSystem
5. PluginSystems
6. EventDispatchSystem
7. ValidationSystem
8. SnapshotSystem
```

---

# 5.4 차원 독립 공간 모델

2D 이후 3D를 추가할 때 가장 큰 재작성 위험은 위치·충돌·이동·자산 참조가 2D 엔진 형식에 고정되는 것이다. 이를 방지하기 위해 Core에는 차원 독립 추상화를 둔다.

## SpatialTransform

```json
{
  "position": {"x": 12, "y": 8, "z": 0},
  "rotation": {"x": 0, "y": 0, "z": 0, "w": 1},
  "scale": {"x": 1, "y": 1, "z": 1}
}
```

2D에서는 `z=0`을 기본값으로 사용하고 회전은 주로 Z축만 사용한다. 3D에서는 전체 좌표와 Quaternion을 사용한다.

## Spatial Mode

World 또는 Region은 공간 모드를 선언한다.

```json
{
  "spatialMode": "grid2d"
}
```

지원 예정 값:

- `grid2d`: 2D 타일 기반
- `free2d`: 자유 좌표 기반 2D
- `grid3d`: 복셀·셀 기반 3D
- `free3d`: 자유 좌표 기반 3D

초기 MVP는 `grid2d`만 구현하지만 스키마는 처음부터 위 값을 수용한다.

## Dimension Capability

Plugin은 지원 차원을 Manifest에 명시한다.

```json
{
  "supportedSpatialModes": ["grid2d", "grid3d"]
}
```

지원하지 않는 Plugin을 3D World에 설치하면 Plugin Manager가 차단하거나 대체 Adapter를 요구한다.

---

# 6. World 아키텍처

## 6.1 World 구조

```text
World
├── Metadata
├── Regions
│   ├── Region A
│   │   ├── Chunks
│   │   ├── Tiles
│   │   └── Entities
│   └── Region B
├── Global Variables
├── Event History
└── Plugin States
```

## 6.2 Region

Region은 독립적인 공간 단위다.

속성:

- Region ID
- Spatial Mode
- 크기 및 Bounding Volume
- Tile/Cell Set
- 높이 또는 Elevation 정책
- 활성 상태
- 인접 Region
- Spawn Point
- 환경 변수
- 로딩 정책
- Presentation Profile

## 6.3 Chunk

큰 맵을 분할하기 위한 단위다.

MVP에서는 작은 월드를 전체 로딩할 수 있으나 API는 Chunk 구조를 유지한다.

권장 기본값:

- Chunk 크기: 32×32 또는 64×64 타일
- 활성 영역 밖 Entity는 저주기 시뮬레이션 또는 휴면 처리
- Chunk 저장은 변경분 중심

## 6.4 Tile / Cell Layer

2D 권장 레이어:

1. Ground
2. Terrain
3. Collision
4. Decoration
5. Interaction
6. Navigation
7. Overlay

3D 확장 시 대응 구조:

- Surface/Volume Cell
- Height/Elevation
- Occupancy
- Collision Volume
- Navigation Surface
- Decoration Anchor
- Interaction Volume

게임 판정용 공간 데이터와 시각용 Tile·Mesh 데이터를 분리한다. 2D Tile을 곧바로 3D Mesh로 간주하지 않고, 논리 Cell과 Presentation Asset을 별도로 유지한다.

---

# 6.5 공간 서비스 추상화

World Kernel은 다음 인터페이스에만 의존한다.

```text
ISpatialQuery
INavigationService
ICollisionService
IRaycastService
IPlacementService
```

2D 구현:

- Grid A*
- 2D Line Cast
- Tile Occupancy
- 단순 AABB/Circle 충돌

3D 구현:

- NavMesh 또는 3D Grid
- 3D Raycast
- Volume Occupancy
- Capsule/Box/Mesh 충돌

`move_to`, `find_path`, `can_place` 같은 World Command와 Query의 계약은 2D/3D에서 동일하게 유지한다.

---

# 7. Command Bus

## 7.1 목적

모든 변경 경로를 하나로 통일한다.

```text
Player Input
Creator Tool
AI Agent
Automated Test
Plugin

→ Command Bus
```

## 7.2 Command 형식

```json
{
  "commandId": "cmd_0001",
  "type": "spawn_entity",
  "source": {
    "type": "ai_agent",
    "id": "builder_agent"
  },
  "tick": 120,
  "payload": {
    "templateId": "npc.villager",
    "regionId": "village",
    "position": {"x": 12, "y": 8}
  }
}
```

## 7.3 Command 처리 결과

```json
{
  "commandId": "cmd_0001",
  "status": "success",
  "createdEntityIds": ["entity_2048"],
  "events": ["ENTITY_SPAWNED"],
  "undoToken": "undo_0001"
}
```

실패 예:

```json
{
  "commandId": "cmd_0001",
  "status": "rejected",
  "errorCode": "TILE_BLOCKED",
  "message": "지정 위치에 통과 불가능한 타일이 존재합니다."
}
```

## 7.4 트랜잭션

여러 Command를 하나의 트랜잭션으로 묶을 수 있어야 한다.

```text
BeginTransaction
  Spawn Building
  Spawn Door
  Spawn NPC
  Connect Navigation
Validate
Commit / Rollback
```

AI의 대규모 월드 수정은 트랜잭션 단위로 처리한다.

---

# 8. Query API

## 8.1 원칙

AI가 전체 월드 덤프를 매번 읽지 않도록 목적별 조회 API를 제공한다.

## 8.2 기본 Query

```text
get_world_summary()
get_region(regionId)
get_entities(filter)
get_entity(entityId)
find_by_tag(tags)
find_near(position, radius, spatialFilter)
get_spatial_cell(position)
find_path(start, end)
get_recent_events(filter)
get_command_history(filter)
get_validation_report()
```

## 8.3 공간 Query 예시

```json
{
  "query": "find_near",
  "regionId": "forest",
  "position": {"x": 20, "y": 15},
  "radius": 8,
  "filter": {
    "tags": ["enemy"]
  }
}
```

## 8.4 요약 수준

대규모 월드 대응을 위해 세 가지 상세 수준을 제공한다.

- Summary: 수량, 상태, 경고 중심
- Standard: 주요 Component
- Full: 모든 Component와 이벤트 이력

---

# 9. Event Bus

## 9.1 Event 구조

Event는 이미 발생한 사실을 표현한다.

```json
{
  "eventId": "evt_5001",
  "type": "ENTITY_ENTERED_REGION",
  "tick": 220,
  "sourceEntityId": "player_1",
  "payload": {
    "regionId": "mine"
  }
}
```

## 9.2 Core Event

- WORLD_LOADED
- TICK_STARTED
- ENTITY_SPAWNED
- ENTITY_DESTROYED
- ENTITY_MOVED
- REGION_ENTERED
- REGION_EXITED
- COLLISION_STARTED
- COLLISION_ENDED
- PROPERTY_CHANGED
- COMMAND_FAILED
- VALIDATION_FAILED
- SNAPSHOT_CREATED

Plugin은 자체 Event Namespace를 사용한다.

```text
combat.DAMAGE_APPLIED
building.STRUCTURE_PLACED
story.SCENE_STARTED
farming.CROP_GROWN
```

## 9.3 Event 순환 방지

- Tick당 최대 Event 수 제한
- 동일 Event 재귀 깊이 제한
- Plugin별 처리 시간 제한
- Event 원인 체인 기록

---

# 10. 플러그인 아키텍처

## 10.1 Plugin 구성

```text
plugin.json
components/
systems/
commands/
queries/
validators/
templates/
assets/
tests/
```

## 10.2 Manifest 예시

```json
{
  "id": "combat.core",
  "version": "0.1.0",
  "runtimeVersion": "1.x",
  "dependencies": [],
  "components": ["Health", "Attack", "Defense"],
  "systems": ["DamageSystem", "DeathSystem"],
  "commands": ["apply_damage"],
  "events": ["DAMAGE_APPLIED", "ENTITY_DIED"],
  "supportedSpatialModes": ["grid2d", "grid3d"]
}
```

## 10.3 Plugin 권한

플러그인별 권한을 명시한다.

- world.read
- world.write
- entity.spawn
- entity.destroy
- event.emit
- asset.load
- persistence.write
- external.network

MVP에서는 외부 네트워크 권한을 기본 금지한다.

## 10.4 Plugin 수명 주기

```text
Discover
→ Validate Manifest
→ Resolve Dependencies
→ Load Components
→ Register Systems
→ Initialize State
→ Run
→ Suspend
→ Unload
```

Hot Reload 시 State Migration 함수가 필요하다.

---

# 11. Agent Runtime Interface

## 11.1 원칙

World OS에 대한 모든 AI 작업은 World Agent Layer가 소유한다.

외부 LLM 또는 Agent는 World Kernel을 직접 호출하지 않는다.

```text
External Agent
→ A2A Gateway
→ World Agent
→ MCP Client
→ MCP Server
→ World Kernel
```

내부 Agent도 동일하게 MCP Tool을 사용한다.

## 11.2 작업 단위

World Agent의 작업 단위는 `WorldTask`다.

```json
{
  "taskId": "task_001",
  "actor": {
    "type": "user",
    "id": "user_01"
  },
  "intent": "modify_world",
  "goal": "강 주변에 다리를 추가한다.",
  "worldId": "world_01",
  "constraints": {
    "maxCommands": 100,
    "allowDestruction": false
  },
  "successCriteria": [
    "강 양쪽이 연결됨",
    "NPC가 다리를 건널 수 있음"
  ]
}
```

## 11.3 표준 Harness 루프

```text
interpret(task)
context = gather_context(task)
plan = create_plan(task, context)

transaction = begin_transaction()

for step in plan:
    result = call_mcp_tool(step)
    if retryable(result):
        retry(step)
    if replan_required(result):
        rollback(transaction)
        plan = revise_plan()
        restart()

simulation = run_simulation()
validation = run_validation()

if evaluation_passed:
    commit(transaction)
else:
    rollback(transaction)
```

## 11.4 하네싱 정책

- 모든 쓰기 작업은 Transaction 안에서 실행
- 변경 전 Snapshot 생성
- Command 수와 Entity 수 예산 적용
- 중요한 단계 후 중간 Validation
- 오류 코드 기반 Retry만 허용
- 동일 실패 반복 시 Replan
- 최대 Replan 횟수 초과 시 중단
- 파괴적 변경은 별도 Policy Check
- 결과에는 ChangeSet과 Validation Report 포함

## 11.5 Agent Memory

### Session Memory

현재 Task의 계획, 호출 결과, 실패와 복구 기록을 저장한다.

### World Working Memory

현재 작업에 필요한 World Summary와 Entity 참조를 보관한다.

### Long-Term Operational Memory

반복 실패 패턴, Tool 사용 규칙, Plugin별 제약을 저장할 수 있다.

단, World의 게임 상태 자체는 Agent Memory가 아니라 World State에 저장한다.

## 11.6 안전 제한

- Task별 Tool Allowlist
- Agent별 Permission Scope
- 최대 Token/Tool/시간 예산
- Transaction Timeout
- 생성·삭제 Entity 한도
- 보호 Region/Entity
- Save 및 Plugin 변경의 별도 승인
- A2A 발신자별 Rate Limit
- MCP Tool 호출 전체 Audit

---

# 12. 저장, Snapshot, Replay

## 12.1 저장 모델

혼합 방식을 사용한다.

```text
Periodic Snapshot
+
Command/Event Log
```

## 12.2 Snapshot

Snapshot 포함 대상:

- World Metadata
- Region State
- Entity/Component State
- Plugin State
- Random Seed
- Runtime Version
- Plugin Version

## 12.3 Event Sourcing 적용 범위

모든 프레임을 저장하지 않는다.

기록 대상:

- A2A Task 및 Internal WorldTask
- Agent Plan과 Harness 상태 전이
- MCP Tool Call과 구조화된 결과
- 사용자 및 AI Command
- 의미 있는 Domain Event
- 저장 가능한 상태 변경
- Plugin 설치 및 버전 변경
- Validation 실패

## 12.4 Replay

```text
Snapshot 불러오기
→ Command Log 순서대로 재실행
→ Hash 비교
→ 결과 검증
```

매 Tick 또는 일정 Tick마다 World State Hash를 기록하여 결정론을 검사한다.

---

# 13. Validator 아키텍처

## 13.1 Validator 종류

### Schema Validator
데이터 형식 검사

### World Validator
- Tile 범위
- 잘못된 참조
- 중복 Entity ID
- 누락된 Template

### Navigation Validator
- Spawn 위치 접근 가능성
- 고립 구역
- 충돌 타일 오류

### World Validator
- 무한 Event
- 과도한 Entity 생성
- System 오류
- 성능 예산 초과

### Plugin Validator
- 의존성
- 권한
- 버전 호환
- Component 충돌

## 13.2 Validation 수준

- Error: 실행 또는 저장 차단
- Warning: 실행 가능하지만 경고
- Info: 최적화 또는 품질 제안

## 13.3 자동 복구

안전한 범위에서만 자동 복구한다.

예:

- 막힌 Spawn 위치를 가장 가까운 이동 가능 타일로 이동
- 누락된 선택 속성에 기본값 적용
- 중복 ID 재발급

의미 변경이 큰 복구는 AI 또는 사용자 확인이 필요하다.

---

# 14. Simulation 및 Test Runner

## 14.1 실행 모드

### Interactive
사용자 플레이용 실시간 실행

### Headless
렌더링 없이 테스트

### Fast Forward
시간 배속 실행

### Step
한 Tick씩 실행

### Replay
저장된 Command 재생

## 14.2 테스트 유형

- Component 단위 테스트
- System 단위 테스트
- Command 계약 테스트
- Plugin 통합 테스트
- WorldSpec 로딩 테스트
- Determinism 테스트
- Save/Load 회귀 테스트
- 성능 예산 테스트

## 14.3 Scenario Test 예시

```yaml
name: npc_crosses_bridge
world: test_world_bridge
steps:
  - spawn:
      template: npc.basic
      at: [2, 4]
  - command:
      type: move_to
      target: [18, 4]
  - simulate:
      ticks: 300
assert:
  - entity_position:
      entity: last_spawned
      near: [18, 4]
      tolerance: 1
  - no_errors: true
```

---

# 15. Platform 및 Dimension Adapter

## 15.1 Unity 공통 Adapter

공통 책임:

- World Entity ↔ View Object 매핑
- 입력을 World Command로 변환
- UI, Audio, Asset Registry
- View Pooling
- 디버그 도구
- Headless 결과와 상태 Hash 비교

금지 사항:

- 핵심 Domain 상태를 `MonoBehaviour`에만 저장
- Unity Scene 오브젝트를 저장 원본으로 사용
- Unity 물리 결과를 검증 없이 권위 상태로 확정
- 2D 또는 3D 전용 타입을 World Kernel 공개 계약에 노출

## 15.2 Unity 2D Adapter — 1차 구현

담당 범위:

- Tilemap 렌더링
- Sprite 및 2D Animation
- Orthographic Camera
- 2D Collision Adapter
- Grid Navigation
- 2D Asset Profile
- 2D Creator Inspector

2D MVP는 World OS의 기능 검증과 AI 작업 루프 검증을 목적으로 한다.

## 15.3 Unity 3D Adapter — 후속 구현

담당 범위:

- Mesh, Material, Prefab 렌더링
- Skeletal Animation
- Perspective Camera
- 3D Collision/Physics Adapter
- NavMesh 또는 3D Grid Navigation
- LOD, Occlusion, Streaming
- 3D Placement 및 Surface Alignment
- 3D Creator Inspector

3D Adapter는 기존 World Command, World Query, Event, Save 계약을 변경하지 않고 구현한다.

## 15.4 Headless Adapter

- 렌더링 없음
- WorldSpec 로드
- 공간 서비스의 결정론적 참조 구현 사용
- 최대 속도 Simulation
- 테스트 결과 JSON 출력
- 2D와 3D World의 공통 자동 검증에 사용

## 15.5 동일 World의 2D/3D 표현

모든 2D World를 자동으로 고품질 3D로 변환하는 것은 목표가 아니다. 대신 세 가지 수준을 지원한다.

1. **동일 논리 세계, 별도 표현 자산**  
   동일 Entity와 Command를 사용하되 2D Sprite와 3D Mesh를 각각 매핑한다.

2. **규칙 기반 공간 승격**  
   2D 타일의 높이·층·재질 메타데이터로 기본 3D 공간을 생성한다.

3. **3D 전용 World 확장**  
   높이, 볼륨, 수직 이동 등 3D 고유 정보를 추가한다. 이 경우에도 기존 2D 필드는 유지하며 Migration으로 확장한다.

---

# 16. Asset 및 Template 시스템

## 16.1 Template

Entity 생성은 Template 기반을 원칙으로 한다.

```json
{
  "templateId": "npc.villager",
  "components": {
    "Movement": {"speed": 2},
    "Collider2D": {"shape": "box", "size": [0.8, 0.8]},
    "Tags": ["npc", "civilian"]
  }
}
```

## 16.2 상속

```text
npc.base
  └── npc.villager
      └── npc.blacksmith
```

다중 상속 대신 단일 상속 + Component 조합을 권장한다.

## 16.3 Asset Reference

World 데이터에는 실제 파일 경로 대신 논리 Asset ID를 저장한다.

```text
character.villager_01
audio.sfx.door_open
environment.forest.basic
```

Asset Registry는 차원별 Profile을 해석한다.

```json
{
  "assetId": "character.villager_01",
  "profiles": {
    "2d": {"sprite": "sprite.characters.villager_01"},
    "3d": {"prefab": "prefab.characters.villager_01"}
  }
}
```

3D 자산이 없을 경우 Placeholder, Billboard 또는 단순 Primitive로 대체할 수 있다.

---

# 17. 데이터 포맷

## 17.1 주요 포맷

- WorldSpec
- RegionSpec
- EntityTemplate
- PluginManifest
- SaveSnapshot
- CommandLog
- ValidationReport

## 17.2 버전 필드

모든 영구 데이터는 명시적 버전을 가진다.

```json
{
  "schema": "world-spec",
  "version": "1.0.0"
}
```

## 17.3 Migration

```text
v1.0 → v1.1
v1.1 → v2.0
```

각 버전 간 순차 Migration을 지원한다.

---

# 18. 배포 및 실행 구성

## 18.1 로컬 개발

```text
Editor
+ Local Runtime
+ Local AI Mock
+ Test Runner
```

## 18.2 단일 사용자 제품

```text
Desktop Client
+ Embedded Runtime
+ Remote AI Gateway
+ Cloud Save
```

## 18.3 향후 서버 권위 구조

```text
Client Presentation
        │ Command
        ▼
Authoritative Runtime Server
        │ Snapshot/Event
        ▼
Clients
```

World Kernel을 플랫폼 독립적으로 설계하면 서버 실행으로 이전할 수 있다.

---

# 19. 보안 및 신뢰 경계

## 19.1 신뢰 수준

| 입력·계층 | 신뢰 수준 |
|---|---|
| World Kernel | 높음 |
| 검증된 MCP Server | 높음 |
| 공식 World Agent | 중간~높음 |
| 검증된 공식 Plugin | 중간~높음 |
| 외부 A2A Agent | 낮음 |
| 사용자 Plugin | 낮음 |
| Agent 생성 Plan/Command | 낮음 |
| 외부 WorldSpec | 낮음 |

## 19.2 대응

- A2A Gateway 외부 입력 검증
- MCP Tool Schema 검증
- Agent별 Tool Allowlist
- 권한 기반 Command
- Plugin Sandbox
- Resource Budget
- Snapshot 후 변경
- 감사 로그
- 콘텐츠 크기 제한
- 파일 경로 직접 접근 금지

---

# 20. 성능 목표

## 20.1 2D MVP 목표

| 항목 | 목표 |
|---|---:|
| 활성 Entity | 500~1,000 |
| 전체 저장 Entity | 10,000 |
| 월드 크기 | 512×512 타일 수준 |
| World Simulation Tick | 10~20 TPS |
| Command 응답 | 로컬 50ms 이내 |
| Snapshot 저장 | 2초 이내 |
| Headless 테스트 | 실시간 대비 10배 이상 |
| 초기 로딩 | 5초 이내 |

## 20.2 3D 확장 목표

| 항목 | 초기 목표 |
|---|---:|
| 활성 논리 Entity | 500 이상 |
| 동시 가시 View Entity | 100~300 |
| World Simulation Tick | 10~20 TPS 유지 |
| 3D 렌더링 | 타깃 기기 30/60 FPS 프로파일 |
| Region Streaming | 이동 중 프레임 중단 최소화 |
| LOD/가시성 | 자동 Profile 적용 |
| Headless 결과 | 2D/3D Adapter와 핵심 State Hash 일치 |

3D에서는 논리 Entity 수와 화면에 생성되는 View Entity 수를 분리해 관리한다.

---

# 21. 코드베이스 구조

```text
src/
├── WorldOS.A2A.Gateway/
│   ├── Protocol/
│   ├── Discovery/
│   ├── Authentication/
│   ├── TaskLifecycle/
│   └── Audit/
├── WorldOS.Agent/
│   ├── Interpreter/
│   ├── Context/
│   ├── Planner/
│   ├── Harness/
│   ├── Supervisor/
│   └── Evaluator/
├── WorldOS.MCP/
│   ├── Client/
│   ├── CoreServer/
│   ├── SimulationServer/
│   ├── ValidationServer/
│   ├── AssetServer/
│   └── PluginServer/
├── WorldOS.Domain/
│   ├── Entities/
│   ├── Components/
│   ├── Commands/
│   ├── Events/
│   └── World/
├── WorldOS.Kernel/
│   ├── ECS/
│   ├── Simulation/
│   ├── CommandBus/
│   ├── Query/
│   ├── Validation/
│   ├── Save/
│   └── Replay/
├── WorldOS.PluginSDK/
│   ├── Contracts/
│   ├── Permissions/
│   └── Packaging/
├── WorldOS.Adapter.Unity.Common/
├── WorldOS.Adapter.Headless/
├── WorldOS.Tools.Creator/
├── WorldOS.Tools.TestRunner/
├── WorldOS.Adapter.Unity2D/
├── WorldOS.Adapter.Unity3D/
├── Plugins/
│   ├── Combat/
│   ├── Inventory/
│   ├── Building/
│   └── StoryAdapter/
└── Tests/
```

---

# 22. 제품 범위

## 22.1 2D MVP 포함

- `grid2d` World
- Region 및 Chunk 모델
- 차원 독립 ECS와 SpatialTransform
- 결정론적 Tick Simulation
- World Command Bus
- World Query API
- Event Bus
- Snapshot/Replay
- World Validator
- Plugin SDK 및 Loader
- Unity 2D Adapter
- Headless Test Runner
- 기본 Creator Inspector
- Story Engine Adapter
- World Supervisor Agent
- Request Interpreter / Planner / Harness / Evaluator
- MCP Core·Simulation·Validation Tool Server
- 내부 WorldTask 상태 머신
- A2A Gateway 기본 Task 수신·상태·결과 계약

## 22.2 2D 기본 Plugin

1. Movement
2. Collision
3. Interaction
4. Inventory Lite
5. Combat Lite
6. Building Lite
7. Story Adapter

## 22.3 3D 확장 포함

- `grid3d` 및 제한적 `free3d`
- Unity 3D Presentation Adapter
- 3D Collision/Physics Adapter
- NavMesh 또는 3D Navigation Adapter
- Height, Surface, Volume 데이터
- 3D Asset Profile
- LOD, Visibility, Region Streaming
- 3D Creator Inspector
- 2D World → 기본 3D 승격 도구
- 2D/3D Plugin Capability 검사

## 22.4 공통 제외

- 초기 대규모 멀티플레이
- 런타임 사용자 코드 실행
- Marketplace
- 사실적 범용 물리 시뮬레이터
- 무한 절차 생성 월드
- 완전한 모딩 IDE
- 모든 2D 콘텐츠의 자동 고품질 3D 변환

---

# 23. 개발 단계

## Phase 0: 차원 독립 계약 정의

목표:

- WorldSpec
- SpatialTransform
- Spatial Mode
- Entity/Component 규격
- World Command/Event 규격
- Plugin Manifest와 Dimension Capability
- Story Engine Adapter 계약

완료 조건:

- 스키마에 3D 확장 필드가 존재하되 2D 구현이 불필요한 복잡성을 부담하지 않음
- Unity 2D/3D 타입이 Core 계약에 포함되지 않음

## Phase 0.5: Agent·MCP·A2A 계약 정의

목표:

- WorldTask Schema
- Agent Plan/Step Schema
- Harness State Machine
- MCP Tool Namespace와 JSON Schema
- Tool Permission Scope
- A2A Task/Result Contract
- Trace/Audit 규격

완료 조건:

- 동일 WorldTask가 Mock MCP와 실제 MCP에서 동일한 Plan 구조로 실행 가능
- 외부 A2A Task가 내부 WorldTask로 손실 없이 변환됨
- World Agent가 World Kernel 타입을 직접 참조하지 않음

## Phase 1: Headless World Kernel

구현:

- ECS
- Tick
- Command Bus
- Event Bus
- Query
- Snapshot
- Validator
- 차원 독립 공간 인터페이스
- CLI Test Runner

완료 조건:

- 렌더러 없이 `grid2d` 테스트 월드 실행
- 결정론 테스트 통과
- Save/Load 상태 Hash 일치

## Phase 1.5: MCP 및 World Agent Harness

구현:

- Core MCP Server
- Simulation MCP Server
- Validation MCP Server
- MCP Client
- World Supervisor Agent
- Interpreter
- Context Builder
- Planner
- Harness
- Evaluator
- Transaction 자동화
- Trace/Audit

완료 조건:

- 자연어 요청을 WorldTask와 Plan으로 변환
- Agent가 MCP Tool만으로 Headless World 수정
- Simulation·Validation·Commit/Rollback 자동 수행
- 실패 시 Retry/Replan 정책 동작

## Phase 2: Unity 2D Adapter

구현:

- Tilemap
- Sprite View
- 2D 입력
- Orthographic Camera
- Grid Navigation
- 2D Collision
- Debug Inspector
- 2D Asset Profile

완료 조건:

- Headless와 Unity 2D 결과 일치
- 동일 Command Log 재생 가능
- Story Engine 콘텐츠를 2D에서 실행 가능

## Phase 2.5: A2A Gateway

구현:

- Agent Capability 공개
- 외부 Task 수신
- 인증·권한·Rate Limit
- Task 상태와 Streaming Event
- 취소·Timeout·멱등성
- ChangeSet/Validation 결과 반환

완료 조건:

- 외부 Story Engine Agent가 A2A로 World 변경 Task 위임
- 외부 Agent가 내부 MCP Tool을 직접 호출할 수 없음
- Task 전체 Trace가 A2A→Agent→MCP→Command까지 연결됨

## Phase 3: 2D 제품화

구현:

- Creator Tool
- 공식 Plugin
- Save Backend
- AI World Tool
- 성능 최적화
- 콘텐츠 제작 파이프라인

완료 조건:

- 2D World OS가 독립 제품으로 사용 가능
- 500개 이상 활성 Entity 목표 달성
- AI가 Query/Command로 월드를 생성·수정·검증

## Phase 4: 3D 기반 확장

구현:

- Spatial Mode `grid3d`
- Height/Surface/Volume
- 3D Collision Adapter
- 3D Navigation Adapter
- Unity 3D View
- 3D Asset Profile
- 3D Placement
- Streaming/LOD

완료 조건:

- Core World Command와 Save Format의 Breaking Change 없음
- 동일 테스트 Scenario가 2D/3D에서 의미상 동일한 결과 생성
- 2D 전용 Plugin의 호환 여부가 명확히 판정됨

## Phase 5: 2D → 3D 승격 도구

구현:

- Tile → Surface/Volume 규칙
- Elevation Metadata
- 2D Asset ID → 3D Asset Profile 매핑
- 수동 보정 Editor
- Migration Report
- Navigation/Collision 재검증

완료 조건:

- 샘플 2D 월드를 기본 3D 월드로 승격 가능
- 변환 불가능 요소를 자동 추측하지 않고 명시적 경고로 보고
- 원본 2D World와 변환된 3D World를 독립 버전으로 관리

## Phase 6: 3D 제품화

구현:

- `free3d` 제한 지원
- 고급 Camera
- Animation Controller
- Occlusion/LOD
- 3D 제작 도구
- 3D Plugin 확장

완료 조건:

- 3D가 별도 프로토타입이 아니라 World OS의 정식 Adapter로 운영
- Headless Test와 Replay가 3D에서도 동일하게 사용됨

---

# 24. 주요 기술 의사결정

## ADR-001: Unity ECS 사용 여부

초기에는 Unity DOTS에 직접 종속되지 않는 경량 Custom ECS를 권장한다.

이유:

- Headless 이식성
- 데이터 포맷 통제
- 결정론 구현 용이
- Unity 버전 종속성 감소

향후 성능 요구에 따라 내부 저장 구조를 최적화한다.

## ADR-002: 물리와 충돌

2D MVP의 권위 판정은 Grid 및 자체 단순 충돌 서비스가 담당한다.

3D 추가 시 Unity Physics 3D를 직접 Core 규칙으로 사용하지 않고 `ICollisionService` Adapter 뒤에 둔다. 복잡한 RigidBody 상호작용이 필요한 Plugin은 비결정론 가능성을 명시하고 별도의 Simulation Profile을 사용한다.

## ADR-003: 저장

Snapshot + Command Log 혼합 방식을 사용한다.

순수 Event Sourcing은 저장량과 복구 복잡도가 과도할 수 있으므로 채택하지 않는다.

## ADR-004: AI 코드 생성

런타임 중 AI 생성 코드는 실행하지 않는다.

새 기능은 개발 환경에서 코드 생성·테스트·검토 후 공식 Plugin으로 승격한다.

## ADR-005: 2D와 3D의 관계

2D와 3D는 별도 Core가 아니라 동일 World OS의 Dimension Adapter다.

WorldSpec, Command, Event, Save, Plugin 계약은 공통으로 유지하며 공간 데이터와 표현 Profile만 확장한다.

## ADR-006: Story Engine 경계

Story Engine은 Application Plugin이며 World Kernel에 직접 참조되지 않는다.

```text
World Kernel ← Story Adapter ← Story Engine
```

---

## ADR-007: 내부 도구 프로토콜

World Agent와 World OS의 도구 연결은 MCP를 사용한다.

World Agent가 World Kernel 클래스를 직접 참조하거나 임의 SQL·파일·엔진 API를 호출하는 것을 금지한다.

## ADR-008: 외부 Agent 통신

외부 Agent와 서비스의 작업 위임은 A2A Gateway를 사용한다.

외부 시스템에는 MCP Endpoint를 공개하지 않는다. A2A Task는 내부 WorldTask로 변환된 뒤 공식 World Agent가 실행한다.

## ADR-009: 요청 해석과 하네싱

요청 해석, 계획, Tool 선택, Retry, Simulation, Validation, Commit/Rollback은 World Agent Layer의 책임이다.

World Kernel은 자연어, LLM, Plan을 인식하지 않는다.

# 24.1 2D 이후 3D 전환 시 Migration 원칙

1. 2D 월드 파일을 제자리에서 파괴적으로 변경하지 않는다.
2. 3D 변환은 새 World Version 또는 Branch를 생성한다.
3. 모든 Entity ID와 논리 상태는 가능한 한 유지한다.
4. 위치는 `(x, y)`에서 `(x, y, 0)`으로 승격한다.
5. 높이·층·표면 방향처럼 2D에 없는 정보는 규칙 또는 사용자 입력으로 보충한다.
6. Sprite와 Mesh는 동일 Asset ID의 다른 Profile로 연결한다.
7. 변환 후 Navigation, Collision, Placement, Quest/Story Reachability를 재검증한다.
8. 자동 변환 신뢰도가 낮은 요소는 Placeholder와 Warning으로 남긴다.

## 24.2 주요 추가 위험

| 위험 | 영향 | 대응 |
|---|---|---|
| 2D 좌표에 Core가 고정 | 3D 전환 시 대규모 재작성 | SpatialTransform과 Spatial Service를 Phase 0부터 도입 |
| 2D Plugin의 3D 오작동 | 콘텐츠 호환성 저하 | Plugin Dimension Capability와 호환성 테스트 |
| 3D 물리 비결정론 | Replay와 AI 테스트 불일치 | 권위 규칙과 표현 물리 분리, Profile별 결정론 등급 |
| 3D 자산 제작량 증가 | 일정·비용 증가 | Asset Profile, Placeholder, 모듈형 Kit 활용 |
| 수직 이동과 카메라 문제 | 기존 WorldSpec 표현 한계 | Elevation, Surface, Volume 스키마 추가 |
| 2D 자동 3D 변환 기대 과다 | 품질 불만 | 기본 승격과 고품질 리메이크를 명확히 구분 |

---

# 25. 성공 기준

MVP는 다음 조건을 만족하면 성공으로 본다.

1. 동일 WorldSpec과 Seed가 Headless와 Unity 2D에서 동일한 핵심 결과를 생성하고, 3D 추가 후에도 논리 결과가 유지된다.
2. AI가 Query와 Command만으로 테스트 월드를 수정할 수 있다.
3. 잘못된 변경은 Validator가 차단하고 Transaction Rollback이 가능하다.
4. Story Engine을 Core 변경 없이 Adapter로 연결할 수 있다.
5. Combat 또는 Building Plugin을 World Kernel 재컴파일 없이 교체할 수 있고 지원 Spatial Mode가 검증된다.
6. Command Log를 재생해 버그를 재현할 수 있다.
7. 2D에서 500개 이상의 활성 Entity를 목표 Tick에서 처리하고, 3D에서는 논리 Entity와 View Entity를 분리해 성능 목표를 달성한다.
8. World Agent가 World Kernel 직접 참조 없이 MCP Tool만으로 요청 해석부터 Commit/Rollback까지 수행한다.
9. 외부 Agent가 A2A Task로 작업을 위임하고 상태·ChangeSet·Validation 결과를 받을 수 있다.
10. A2A Task ID, Agent Session, MCP Tool Call, World Command가 하나의 Trace로 연결된다.

---

# 26. 장기 확장

```text
External Agents
├── Story Engine Agent
├── Creator Agent
├── QA Agent
└── Other World OS

A2A Gateway
└── World Agent Layer
    ├── Interpreter
    ├── Planner
    ├── Harness
    └── Evaluator

MCP Tool Layer
├── Core
├── Simulation
├── Validation
├── Asset
└── Plugin

Application Plugins
├── Story Game
├── Survival
├── Farming
├── Automation
├── City Builder
└── Simulation

World Kernel
├── ECS
├── World
├── Command/Event
├── Save/Replay
├── Validator
└── AI Interface

Adapters
├── Unity
├── Godot
├── Headless Server
└── Web
```

최종적으로 World OS는 특정 차원이나 게임 하나에 종속된 엔진이 아니라, AI와 사람이 공통 World API를 통해 2D와 3D 세계를 구성·시뮬레이션·검증하는 **세계 실행 운영체제** 역할을 한다.
