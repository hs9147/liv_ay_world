# liv_ay_world

사용자와 AI가 동일한 세계를 생성·수정·실행·검증하는 2D 우선 샌드박스 월드 런타임.

## 문서

| 문서 | 역할 |
|---|---|
| [작업 현황](docs/작업현황.md) | **여기부터 읽는다** — 현재 상태·다음 할 일·지켜야 할 경계 |
| [설정 대비 런타임 분석](docs/설정_대비_런타임_분석.md) | 세계관 설정 자료가 요구하는 모델과 커널의 대조 |
| [미결 결정요청서](docs/미결_결정요청서.md) | **결정 요청서** — 남은 미결 D-1~D-5. 설명·선택지·권고 |
| [제품 형태 논의 §18 #4](docs/제품형태_논의_§18-4.md) | 결정 요청서 (종결) — 앱 셸·저장소 배치. Q1~Q4 확정 |
| [통합 기획서 v1.5](docs/liv_ay_world_통합기획서_v1.5.md) | 제품·범위·ADR 정본 (1차 확정) |
| [아키텍처 설계서 v1.0](docs/liv_ay_world_아키텍처설계서_v1.0.md) | 기술 설계 정본 (D-01~D-13) |
| [개체별 에이전트 구조 설계 v1.0](docs/개체별_에이전트_구조설계_v1.0.md) | 개체별 목표·기억·판단·행동, 권한·제어권·재생 확장 설계 |
| [개체 에이전트 실행](docs/entity-agents.md) | 자율 경비원·주민·문 데모, 저장·재생, Unity 연결과 구현 범위 |
| [개체 3D 모델](docs/entity-models-3d.md) | 경비원·주민·문 모델 리소스, 프리팹 매핑·보행·개폐·실제 Unity 검증 |
| [이동 가능한 마을](docs/village-background.md) | 48×36 지도, 마을 배경·충돌 일치, 장애물 우회 이동 |
| [마을 주민·객체 속성](docs/town-population.md) | 인물 18명, 전체 57개 객체의 Liv-Ay 참조 속성·일과·선택 패널 |
| [거리·속도·상호작용](docs/village-simulation.md) | 96×72m 마을, m/s 보행, 접근 거리·시간·재고를 검사하는 객체 행동 |
| [성능 가이드라인 v1.0](docs/성능가이드라인_v1.0.md) | 성능 예산·CI 게이트·코딩 규칙 (지속 관리) |
| [엔진 전략 비교 보고](docs/엔진전략_비교보고_Unity전용_vs_Unreal병행_v1.0.md) | D-13 결정 근거 |
| [실시간 장면 이미지](docs/realtime-images.md) | media-api 생성·다운로드·Unity 배경 적용 설정 |
| [Unity 로컬 실행](docs/unity-local-setup.md) | Unity View 설치·조작·검증 절차 |
| [Unity MCP 설치](docs/unity-mcp-setup.md) | AI가 Unity Editor를 조작하게 하는 선택적 도구 |
| [Unity 작업 지시](docs/unity-작업지시.md) | **Mac에서 할 일** — W-1~W-5 (Shell 컴파일·V-4·V-5·baseline) |

## 빌드·실행

.NET 10 SDK 필요. Kernel과 개체 Agent 라이브러리는 netstandard2.1(Unity 임베드용).

```bash
dotnet build -c Release

# 개체별 자율 실행: 경비원 순찰·주민 통행 요청·문의 판단 → 저장/Replay 검증
dotnet run --project tools/entity-agent-demo -c Release

# 수직 슬라이스 검증 (spawn → move → tick → hash → snapshot/replay 일치)
dotnet run --project src/LivAy.World.View.Headless -c Release -- verify-slice

# 성능 게이트 (성능가이드라인 §2: K-1/K-2/K-3/K-4/K-8)
dotnet run --project src/LivAy.World.View.Headless -c Release -- bench

# WorldTask 실행 (자연어 목표 → Plan → Tool → Commit, Mock LLM)
dotnet run --project src/LivAy.World.View.Headless -c Release -- agent \
  --world tests/LivAy.World.Fixtures/agent/village-guard.world.json \
  --task  tests/LivAy.World.Fixtures/agent/village-guard.task.json \
  --mock-llm tests/LivAy.World.Fixtures/agent/village-guard.llm.json

# 테스트
dotnet run --project tests/LivAy.World.Kernel.Tests -c Release

# 전체 CI (빌드 → 테스트 → 슬라이스 → 성능 게이트 → Agent)
./ci.sh
```

## 구조

```text
schemas/                        Phase 0 계약 정본 — WorldSpec·Component·Command·Event,
                                MCP Tool 14개, WorldTask/Intent/Plan, Story Adapter, A2A(예약)
unity/LivAyWorld2D/             Unity 2D View (로컬 실행 — docs/unity-local-setup.md)
tools/unity-compile-check/      Unity 없이 View 코드 컴파일 검증 (스텁 기반)
src/LivAy.World.Kernel/         권위 커널 — ECS, Command, Transaction, Validation,
                                공간 서비스, Application Service. 외부 의존성 0
src/LivAy.World.View.Headless/  CLI + MCP Tool 14개 + Agent Harness + 코덱
tests/                          자체 하네스 테스트 + Agent 픽스처 (NuGet 비의존)
docs/                           기획·설계·성능 문서
```
