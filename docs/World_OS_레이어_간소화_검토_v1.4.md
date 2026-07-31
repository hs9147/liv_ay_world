# World OS 레이어 간소화 검토 및 아키텍처 권고안 v1.4

## 1. 검토 결론

현재 v1.3의 기본 방향은 타당하다.

- 외부 Agent 연동은 A2A
- 내부 도구 호출은 MCP
- Agent가 요청 해석과 하네싱 담당
- World Kernel은 결정론적 상태 변경 담당
- 2D와 3D는 동일 World State의 Adapter

다만 구현 관점에서는 다음 부분이 과도하게 계층화되어 있다.

1. **A2A Gateway를 독립 비즈니스 레이어로 표현**
2. **MCP Tool Layer를 World OS와 별도의 실행 계층으로 표현**
3. **Interpreter, Planner, Harness, Supervisor, Evaluator를 각각 독립 Agent 또는 서비스처럼 표현**
4. **World OS 내부의 Query, Command, Validation을 MCP 계층에서 다시 중복 분류**
5. **Unity Adapter, Dimension Adapter, Platform Adapter의 경계가 일부 중복**

따라서 MVP에서는 다음과 같이 단순화한다.

> **Control Plane / World Plane / View Plane의 3개 핵심 계층 + Protocol Adapter**

MCP와 A2A는 시스템의 핵심 레이어가 아니라 각 경계에서 사용하는 통신 어댑터로 취급한다.

---

# 2. 권장 최종 구조

```text
┌──────────────────────────────────────────────────────┐
│                  External Systems                    │
│ Story Engine / External Agent / Creator App / QA     │
└──────────────────────────┬───────────────────────────┘
                           │ A2A Adapter
┌──────────────────────────▼───────────────────────────┐
│                    Control Plane                     │
│                                                      │
│ World Agent Service                                  │
│ ├── Request Interpretation                           │
│ ├── Context Loading                                  │
│ ├── Planning & Harness                               │
│ ├── Execution Supervision                            │
│ └── Result Evaluation                                │
│                                                      │
│ Task / Policy / Permission / Trace / Budget          │
└──────────────────────────┬───────────────────────────┘
                           │ MCP Adapter
┌──────────────────────────▼───────────────────────────┐
│                     World Plane                      │
│                                                      │
│ World Kernel                                         │
│ ├── ECS / World State                                │
│ ├── Command / Query                                  │
│ ├── Simulation / Event                               │
│ ├── Transaction / Validation                         │
│ ├── Save / Snapshot / Replay                         │
│ ├── Plugin Runtime                                   │
│ └── Spatial Services                                 │
└──────────────────────────┬───────────────────────────┘
                           │ View Contract
┌──────────────────────────▼───────────────────────────┐
│                      View Plane                      │
│                                                      │
│ Unity 2D View │ Unity 3D View │ Headless View        │
│ Input / Rendering / Audio / Camera / Debug UI        │
└──────────────────────────────────────────────────────┘
```

---

# 3. 간소화의 핵심

## 3.1 A2A는 레이어가 아니라 외부 어댑터

기존:

```text
External Agent
→ A2A Gateway
→ World Agent
```

권장:

```text
External Agent
→ A2A Adapter
→ World Agent Service
```

A2A Adapter의 책임:

- 외부 Task 수신
- 인증
- Capability 공개
- Task 상태 변환
- Streaming
- 외부 Result 포맷 변환

다음 책임은 A2A Adapter에 넣지 않는다.

- 요청 의미 해석
- World Context 조회
- 실행 계획 생성
- World 변경
- Validation 판단

A2A를 별도 독립 서비스로 배포할 필요는 없다. MVP에서는 World Agent Service의 Inbound Adapter로 구현한다.

---

## 3.2 MCP는 레이어가 아니라 내부 도구 어댑터

기존:

```text
World Agent
→ MCP Tool Layer
→ World Kernel
```

권장:

```text
World Agent
→ MCP Adapter
→ World Service API
→ World Kernel
```

핵심은 MCP Tool 자체가 비즈니스 로직을 가지지 않는 것이다.

MCP Adapter의 책임:

- Tool Schema 노출
- Tool 호출을 World Service API로 변환
- Permission Scope 전달
- Trace ID 전달
- 구조화된 오류 변환

MCP Adapter에 넣지 않는 것:

- World 규칙
- Command 검증 로직
- Transaction 구현
- Simulation 로직
- Plugin 비즈니스 규칙

이 기능들은 World Plane에 한 번만 존재해야 한다.

---

## 3.3 Agent는 하나의 서비스, 내부는 모듈

초기 구조에서는 다음을 별도 Agent로 분리하지 않는다.

- Interpreter Agent
- Planner Agent
- Harness Agent
- Validation Agent
- Recovery Agent

권장 구조:

```text
World Agent Service
├── Interpreter Module
├── Context Module
├── Planner Module
├── Harness Module
├── Policy Module
└── Evaluator Module
```

이유:

- 호출 비용 감소
- 상태 공유 단순화
- 디버깅 용이
- Agent 간 합의 문제 제거
- Trace 단순화
- 테스트 가능성 향상

다중 Agent는 다음 조건에서만 도입한다.

- 독립적인 장시간 작업
- 서로 다른 권한 필요
- 별도 모델 또는 별도 실행 환경 필요
- 실패 격리가 필수
- 작업 병렬화의 효과가 명확

예:

- Asset Generation Agent
- Plugin Development Agent
- Large-Scale Migration Agent
- External QA Agent

---

# 4. 3개 핵심 계층

## 4.1 Control Plane

사용자·외부 Agent의 목표를 실행 가능한 World 작업으로 변환한다.

포함:

- World Agent Service
- WorldTask
- Session
- Plan
- Harness
- Policy
- Permission
- Budget
- Trace
- Audit

핵심 입력:

```json
{
  "goal": "마을 북쪽에 방어벽을 추가한다.",
  "worldId": "world_01",
  "constraints": {
    "preserveNavigation": true,
    "maxEntities": 30
  },
  "successCriteria": [
    "모든 북쪽 입구가 방어 범위에 포함됨",
    "NPC 이동 경로 유지"
  ]
}
```

핵심 출력:

```json
{
  "status": "completed",
  "changeSetId": "changes_101",
  "validation": {
    "passed": true
  },
  "snapshotId": "snapshot_220"
}
```

## 4.2 World Plane

World의 권위 상태와 실행 규칙을 소유한다.

포함:

- ECS
- World State
- World Command
- World Query
- Transaction
- Simulation
- Event
- Validator
- Save
- Snapshot
- Replay
- Plugin Runtime
- Spatial Service

Control Plane과 View Plane은 World State를 직접 변경하지 못한다.

모든 변경은 다음 경로를 사용한다.

```text
World Command
→ Command Validation
→ Transaction
→ System Update
→ Event
→ State Commit
```

## 4.3 View Plane

World State의 표현과 사용자 입력을 담당한다.

포함:

- Unity 2D
- Unity 3D
- Headless
- Camera
- Audio
- Animation
- UI
- Input Mapping
- Debug Inspector

View Plane은 World의 권위 상태를 보유하지 않는다.

```text
Input
→ World Command

World State
→ View Projection
```

2D와 3D는 별도 Plane이 아니라 View Plane의 구현체다.

---

# 5. 프로토콜과 내부 API 구분

## 5.1 내부 표준 계약

World Plane은 프로토콜에 종속되지 않는 내부 인터페이스를 제공한다.

```text
IWorldQueryService
IWorldCommandService
ISimulationService
IValidationService
ISnapshotService
IPluginService
```

## 5.2 MCP Adapter

내부 Agent가 위 인터페이스를 Tool 형태로 호출하게 한다.

```text
MCP Tool
→ Application Service
→ World Kernel
```

MCP 없이 직접 호출하는 테스트 코드도 허용한다.

```text
Unit Test
→ Application Service
→ World Kernel
```

즉, MCP는 유일한 내부 API가 아니라 Agent용 프로토콜 어댑터다.

## 5.3 A2A Adapter

외부 Task를 Control Plane의 WorldTask로 변환한다.

```text
A2A Task
→ WorldTask
→ Agent Session
```

외부 시스템에 MCP Tool을 직접 공개하지 않는다.

---

# 6. 요청 실행 단순 흐름

```text
1. 요청 수신
2. WorldTask 생성
3. 요청 해석
4. 필요한 Context 조회
5. Plan 생성
6. Transaction 시작
7. MCP Tool 호출
8. Simulation 및 Validation
9. Commit 또는 Rollback
10. Result 반환
```

상세 상태 머신은 다음 정도로 줄인다.

```text
PENDING
→ PLANNING
→ EXECUTING
→ VALIDATING
→ COMPLETED
```

예외 상태:

```text
RETRYING
REPLANNING
ROLLED_BACK
REJECTED
FAILED
CANCELLED
```

`INTERPRETING`, `CONTEXT_LOADING`, `SIMULATING`, `COMMITTING`은 별도 최상위 상태가 아니라 Step 또는 Trace Event로 기록한다.

---

# 7. 간소화된 코드베이스

```text
src/
├── WorldOS.Control/
│   ├── Agent/
│   │   ├── Interpreter/
│   │   ├── Context/
│   │   ├── Planner/
│   │   ├── Harness/
│   │   └── Evaluator/
│   ├── Tasks/
│   ├── Policy/
│   ├── Security/
│   └── Trace/
│
├── WorldOS.Protocols/
│   ├── A2A/
│   └── MCP/
│
├── WorldOS.World/
│   ├── Domain/
│   ├── ECS/
│   ├── Commands/
│   ├── Queries/
│   ├── Simulation/
│   ├── Events/
│   ├── Validation/
│   ├── Persistence/
│   ├── Plugins/
│   └── Spatial/
│
├── WorldOS.View.Unity2D/
├── WorldOS.View.Unity3D/
├── WorldOS.View.Headless/
│
├── Plugins/
│   ├── Movement/
│   ├── Interaction/
│   ├── Inventory/
│   ├── Combat/
│   ├── Building/
│   └── StoryAdapter/
│
└── Tests/
```

기존의 다음 프로젝트는 통합한다.

```text
WorldOS.A2A.Gateway
WorldOS.MCP.Client
WorldOS.MCP.CoreServer
WorldOS.MCP.SimulationServer
WorldOS.MCP.ValidationServer
WorldOS.MCP.AssetServer
WorldOS.MCP.PluginServer
```

통합 후:

```text
WorldOS.Protocols.A2A
WorldOS.Protocols.MCP
```

MVP에서는 MCP 서버를 여러 프로세스로 분리하지 않는다.

---

# 8. 배포 단위

## 8.1 MVP 권장 배포

```text
World OS Application
├── Control Plane
├── MCP Adapter
├── A2A Adapter
├── World Plane
└── Unity 2D View
```

단일 프로세스 또는 단일 애플리케이션으로 시작한다.

Headless 실행:

```text
World OS Headless
├── Control Plane
├── MCP Adapter
├── A2A Adapter
└── World Plane
```

## 8.2 후속 분리 조건

다음 조건이 발생할 때만 서비스 분리를 검토한다.

- Agent 실행 부하와 Simulation 부하의 독립 확장이 필요
- 외부 A2A 트래픽이 크게 증가
- 보안 경계를 물리적으로 분리해야 함
- World Server가 다수 인스턴스로 확장
- MCP Tool Server를 다른 제품에서도 재사용
- 장시간 Agent Task가 클라이언트 실행을 방해

분리 가능 구조:

```text
Agent Service
A2A Edge
World Server
Asset Service
```

하지만 이는 MVP 범위가 아니다.

---

# 9. 제거 또는 축소 권고

## 제거

- 독립 A2A Gateway 서비스
- MCP 기능별 다중 서버 프로세스
- 초기 다중 Agent 구조
- Platform Adapter와 Dimension Adapter의 이중 계층
- Agent 전용 별도 Validation 로직

## 축소

- Agent 상태 머신
- Plugin 권한 체계
- Tool Namespace 수
- 장기 Agent Memory
- 외부 Agent Discovery
- 실시간 Streaming Task 이벤트

## 유지

- Control Plane과 World Plane 분리
- Agent → MCP → World API 경로
- 외부 A2A 경계
- Transaction과 Rollback
- Validation과 Replay
- 결정론적 Simulation
- 2D/3D View 분리
- Plugin 구조
- Trace와 Audit

---

# 10. MVP Tool Set

초기 MCP Tool은 10~15개로 제한한다.

## Query

```text
world.get_summary
world.get_region
entity.search
entity.get
spatial.find_path
validation.get_last_report
```

## Command

```text
transaction.begin
world.spawn
world.update
world.destroy
simulation.run
validation.run
transaction.commit
transaction.rollback
```

Asset, Plugin, Save, Replay 관련 Tool은 후속으로 확장한다.

너무 세분화된 Tool보다 안정적인 중간 수준 Tool을 우선한다.

---

# 11. 권장 ADR 업데이트

## ADR-010: 세 개의 핵심 Plane

World OS는 Control Plane, World Plane, View Plane의 세 계층으로 구성한다.

MCP와 A2A는 별도 비즈니스 계층이 아니라 Protocol Adapter다.

## ADR-011: 단일 World Agent Service

MVP에서는 요청 해석, 계획, 하네싱, 평가를 하나의 World Agent Service 내부 모듈로 구현한다.

## ADR-012: MCP 비종속 World API

World Kernel과 Application Service는 MCP에 의존하지 않는다.

MCP Adapter가 내부 World API를 Tool로 노출한다.

## ADR-013: A2A Inbound Adapter

A2A는 외부 요청을 WorldTask로 변환하는 Inbound Adapter다.

A2A Adapter는 실행 계획이나 World 규칙을 가지지 않는다.

## ADR-014: 단일 프로세스 우선

논리 계층은 분리하되 MVP에서는 단일 프로세스·모듈러 모놀리스로 배포한다.

성능, 보안, 확장 요구가 확인된 후 물리적 서비스로 분리한다.

---

# 12. 최종 권고

현재 v1.3의 다섯 개 주요 레이어:

```text
A2A Gateway
World Agent
MCP Tool Layer
World OS
Dimension Adapter
```

이를 다음 세 개로 축소한다.

```text
Control Plane
World Plane
View Plane
```

프로토콜은 각 경계에 붙는다.

```text
External
  │ A2A
Control Plane
  │ MCP
World Plane
  │ View Contract
View Plane
```

이 구조는 다음 장점을 가진다.

- 책임이 명확함
- 중복 Validator·Policy 방지
- 테스트 단순화
- 초기 구현량 감소
- 단일 프로세스 배포 가능
- 향후 서비스 분리 가능
- MCP/A2A 프로토콜 교체에도 Core 유지
- 2D 이후 3D 확장 구조 유지

따라서 **논리적으로는 3개 Plane, 구현상으로는 모듈러 모놀리스, 통신상으로는 외부 A2A·내부 MCP**를 최종 권고안으로 채택한다.
