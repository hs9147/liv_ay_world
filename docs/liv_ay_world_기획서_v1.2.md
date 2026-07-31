# liv_ay_world
## 아키텍처 반영 기획서 v1.1

> 전제: Story Engine은 이미 완성되어 있으며, 본 문서는 Story Engine을 실행할 **순수 2D 샌드박스 런타임**의 제품 및 기술 아키텍처를 정의한다.

---

# 1. 목표

## 1.1 제품 목표

사용자와 AI가 동일한 세계를 생성·수정·실행·검증할 수 있는 범용 2D 샌드박스 런타임을 구축한다.

핵심 목표는 다음과 같다.

1. AI가 화면을 추측하지 않고 구조화된 World State를 읽을 수 있어야 한다.
2. AI가 임의 코드를 실행하지 않고 제한된 Runtime API로 세계를 조작해야 한다.
3. 모든 변경을 검증·취소·재실행할 수 있어야 한다.
4. 전투, 건설, 농사, 경제, 스토리 같은 기능을 플러그인으로 확장할 수 있어야 한다.
5. 동일한 WorldSpec을 로컬 플레이, 자동 테스트, 서버 실행에 공통으로 사용할 수 있어야 한다.

## 1.2 비목표

초기 버전에서는 다음을 포함하지 않는다.

- 범용 3D 렌더링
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
  → Runtime State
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

Core Runtime은 장르 규칙을 알지 않는다.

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
┌───────────────────────────────────────────────┐
│                Application Layer              │
│ Story Plugin / Survival / Farming / Builder   │
└──────────────────────┬────────────────────────┘
                       │ Plugin API
┌──────────────────────▼────────────────────────┐
│                liv_ay_world                │
│                                               │
│  ECS │ World │ Simulation │ Event │ Save      │
│  Command Bus │ Query API │ Validator │ Replay │
└──────────────────────┬────────────────────────┘
                       │ Adapter Interface
┌──────────────────────▼────────────────────────┐
│               Platform Adapters               │
│ Unity 2D │ Godot │ Headless │ Web(향후)       │
└──────────────────────┬────────────────────────┘
                       │
┌──────────────────────▼────────────────────────┐
│              External Services                │
│ AI Gateway │ Asset Service │ Save Backend     │
└───────────────────────────────────────────────┘
```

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

Runtime State를 화면에 표현한다.

- Sprite Renderer
- Animation
- Camera
- UI
- Audio
- Particle
- Debug Overlay

Presentation Layer는 게임 판정을 수행하지 않는다.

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
| Transform2D | 위치, 방향, 스케일 |
| GridPosition | 타일 좌표 |
| SpriteRef | 표시 자산 참조 |
| Collider2D | 충돌 영역 |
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
  GridPosition + Movement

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
- 크기
- Tile Set
- 활성 상태
- 인접 Region
- Spawn Point
- 환경 변수
- 로딩 정책

## 6.3 Chunk

큰 맵을 분할하기 위한 단위다.

MVP에서는 작은 월드를 전체 로딩할 수 있으나 API는 Chunk 구조를 유지한다.

권장 기본값:

- Chunk 크기: 32×32 또는 64×64 타일
- 활성 영역 밖 Entity는 저주기 시뮬레이션 또는 휴면 처리
- Chunk 저장은 변경분 중심

## 6.4 Tile Layer

권장 레이어:

1. Ground
2. Terrain
3. Collision
4. Decoration
5. Interaction
6. Navigation
7. Overlay

게임 판정용 Tile 데이터와 시각용 Tile을 분리한다.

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
find_near(position, radius)
get_tile(position)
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
  "events": ["DAMAGE_APPLIED", "ENTITY_DIED"]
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

# 11. AI Runtime Interface

## 11.1 역할

AI는 다음 네 가지 인터페이스만 사용한다.

1. Query
2. Command
3. Simulation
4. Validation

## 11.2 AI 작업 루프

```text
목표 수신
→ World Summary 조회
→ 관련 Entity/Region 조회
→ 변경 계획 생성
→ Transaction 실행
→ Fast Simulation
→ Validation
→ Commit 또는 Rollback
→ 결과 보고
```

## 11.3 도구 예시

```text
world.get_summary
world.get_region
entity.search
entity.spawn
entity.update
entity.destroy
navigation.find_path
simulation.run
validation.run
transaction.commit
transaction.rollback
```

## 11.4 안전 제한

- 한 작업당 최대 Command 수
- 생성 Entity 수 제한
- 시간·메모리 예산
- 허용 Plugin 목록
- 파괴 Command의 보호 대상 확인
- 저장 데이터 변경 전 Snapshot
- 외부 네트워크 차단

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

### Runtime Validator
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

# 15. Platform Adapter

## 15.1 Unity 2D Adapter

담당 범위:

- Runtime Entity ↔ View Object 매핑
- Sprite 및 Animation
- 입력 변환
- UI
- Audio
- Tilemap 렌더링
- Addressables 연동

금지 사항:

- 핵심 Domain 상태를 MonoBehaviour에만 저장
- Unity 물리 결과를 권위 상태로 사용
- Scene 오브젝트를 저장 원본으로 사용

## 15.2 Headless Adapter

- 렌더링 없음
- 파일 또는 DB에서 WorldSpec 로드
- 최대 속도 Simulation
- 테스트 결과 JSON 출력
- AI 자동 검증에 사용

## 15.3 향후 Adapter

- Godot
- Web Canvas/WebGPU
- 전용 서버
- Roblox/Minecraft 변환 브리지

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

Runtime 데이터에는 실제 파일 경로 대신 Asset ID를 저장한다.

```text
sprite.characters.villager_01
audio.sfx.door_open
tileset.forest.basic
```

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

Core Runtime을 플랫폼 독립적으로 설계하면 서버 실행으로 이전할 수 있다.

---

# 19. 보안 및 신뢰 경계

## 19.1 신뢰 수준

| 입력 | 신뢰 수준 |
|---|---|
| Core Runtime | 높음 |
| 검증된 공식 Plugin | 중간~높음 |
| 사용자 Plugin | 낮음 |
| AI 생성 Command | 낮음 |
| 외부 WorldSpec | 낮음 |

## 19.2 대응

- 입력 Schema 검증
- 권한 기반 Command
- Plugin Sandbox
- Resource Budget
- Snapshot 후 변경
- 감사 로그
- 콘텐츠 크기 제한
- 파일 경로 직접 접근 금지

---

# 20. 성능 목표

MVP 기준 목표:

| 항목 | 목표 |
|---|---:|
| 활성 Entity | 500~1,000 |
| 전체 저장 Entity | 10,000 |
| 월드 크기 | 512×512 타일 수준 |
| Runtime Tick | 10~20 TPS |
| Command 응답 | 로컬 50ms 이내 |
| Snapshot 저장 | 2초 이내 |
| Headless 테스트 | 실시간 대비 10배 이상 |
| 초기 로딩 | 5초 이내 |

이는 하드웨어와 엔진 구현에 따라 조정한다.

---

# 21. 코드베이스 구조

```text
src/
├── Sandbox.Domain/
│   ├── Entities/
│   ├── Components/
│   ├── Commands/
│   ├── Events/
│   └── World/
├── Sandbox.Runtime/
│   ├── ECS/
│   ├── Simulation/
│   ├── CommandBus/
│   ├── Query/
│   ├── Validation/
│   ├── Save/
│   └── Replay/
├── Sandbox.PluginSDK/
│   ├── Contracts/
│   ├── Permissions/
│   └── Packaging/
├── Sandbox.Adapter.Unity/
├── Sandbox.Adapter.Headless/
├── Sandbox.Tools.Creator/
├── Sandbox.Tools.TestRunner/
├── Plugins/
│   ├── Combat/
│   ├── Inventory/
│   ├── Building/
│   └── StoryAdapter/
└── Tests/
```

---

# 22. MVP 범위

## 22.1 포함

- 2D Grid/Tile World
- Region 및 Chunk 모델
- ECS
- 결정론적 Tick Simulation
- Command Bus
- Query API
- Event Bus
- Snapshot/Replay
- Validator
- Plugin SDK 및 Loader
- Unity 2D Adapter
- Headless Test Runner
- 기본 Creator Inspector
- Story Engine 연결용 Adapter

## 22.2 기본 Plugin

MVP에 포함할 공식 Plugin:

1. Movement
2. Collision
3. Interaction
4. Inventory Lite
5. Combat Lite
6. Building Lite
7. Story Adapter

## 22.3 제외

- 네트워크 멀티플레이
- 사용자 코드 Plugin 실행
- Marketplace
- 차량 및 복잡한 물리
- 실시간 음성
- 무한 절차 생성 월드
- 완전한 모딩 IDE

---

# 23. 개발 단계

## Phase 0: 계약 정의

목표:

- WorldSpec
- Entity/Component 규격
- Command/Event 규격
- Plugin Manifest
- Story Engine Adapter 계약

산출물:

- JSON Schema
- API Contract
- Architecture Decision Record

## Phase 1: Headless Core

구현:

- ECS
- Tick
- Command Bus
- Event Bus
- Query
- Snapshot
- Validator
- CLI Test Runner

완료 조건:

- 렌더러 없이 테스트 월드 실행
- 결정론 테스트 통과
- Save/Load 상태 Hash 일치

## Phase 2: Unity Adapter

구현:

- Tilemap 렌더링
- Entity View
- 입력
- Camera
- Debug Inspector
- Asset Registry

완료 조건:

- Headless와 Unity 실행 결과 일치
- 동일 Command Log 재생 가능

## Phase 3: Plugin SDK

구현:

- Plugin Manifest
- 권한
- 의존성
- Component/System 등록
- Hot Reload 제한 버전

완료 조건:

- Combat Plugin을 Core 수정 없이 설치·제거

## Phase 4: AI Interface

구현:

- Query/Command Tool
- Transaction
- Simulation API
- Validation Report
- AI 작업 로그

완료 조건:

- AI가 테스트 월드에 건물과 NPC 배치
- 자동 Simulation 후 실패 시 Rollback

## Phase 5: Story Engine 통합

구현:

- Story 결과 → Runtime Command 변환
- Story Entity/State Component
- Story Event Adapter
- 저장 상태 동기화

완료 조건:

- 완성된 Story Engine의 결과를 런타임에서 실행
- Story Engine 수정 없이 Adapter만으로 연동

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

## ADR-002: 물리

MVP의 권위 판정은 Grid 및 자체 간단 충돌 시스템이 담당한다.

Unity Physics2D는 시각 보조 또는 비권위 연출에 제한한다.

## ADR-003: 저장

Snapshot + Command Log 혼합 방식을 사용한다.

순수 Event Sourcing은 저장량과 복구 복잡도가 과도할 수 있으므로 채택하지 않는다.

## ADR-004: AI 코드 생성

런타임 중 AI 생성 코드는 실행하지 않는다.

새 기능은 개발 환경에서 코드 생성·테스트·검토 후 공식 Plugin으로 승격한다.

## ADR-005: Story Engine 경계

Story Engine은 Application Plugin이며 Core Runtime에 직접 참조되지 않는다.

```text
Core Runtime ← Story Adapter ← Story Engine
```

---

# 25. 성공 기준

MVP는 다음 조건을 만족하면 성공으로 본다.

1. 동일 WorldSpec과 Seed가 Headless와 Unity에서 동일한 핵심 결과를 생성한다.
2. AI가 Query와 Command만으로 테스트 월드를 수정할 수 있다.
3. 잘못된 변경은 Validator가 차단하고 Transaction Rollback이 가능하다.
4. Story Engine을 Core 변경 없이 Adapter로 연결할 수 있다.
5. Combat 또는 Building Plugin을 Core 재컴파일 없이 교체할 수 있다.
6. Command Log를 재생해 버그를 재현할 수 있다.
7. 500개 이상의 활성 Entity를 목표 Tick에서 처리할 수 있다.

---

# 26. 장기 확장

```text
Application Plugins
├── Story Game
├── Survival
├── Farming
├── Automation
├── City Builder
└── Simulation

Core Runtime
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

최종적으로 liv_ay_world은 특정 게임 하나의 엔진이 아니라, AI와 사람이 공통 API를 통해 세계를 구성하는 **게임 실행 운영체제** 역할을 한다.