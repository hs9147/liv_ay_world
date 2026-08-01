# liv_ay_world

사용자와 AI가 동일한 세계를 생성·수정·실행·검증하는 2D 우선 샌드박스 월드 런타임.

## 문서

| 문서 | 역할 |
|---|---|
| [통합 기획서 v1.5](docs/liv_ay_world_통합기획서_v1.5.md) | 제품·범위·ADR 정본 (1차 확정) |
| [아키텍처 설계서 v1.0](docs/liv_ay_world_아키텍처설계서_v1.0.md) | 기술 설계 정본 (D-01~D-13) |
| [성능 가이드라인 v1.0](docs/성능가이드라인_v1.0.md) | 성능 예산·CI 게이트·코딩 규칙 (지속 관리) |
| [엔진 전략 비교 보고](docs/엔진전략_비교보고_Unity전용_vs_Unreal병행_v1.0.md) | D-13 결정 근거 |

## 빌드·실행

.NET 8 SDK 필요. Kernel은 netstandard2.1(Unity 임베드용), 외부 의존성 0.

```bash
dotnet build -c Release

# 수직 슬라이스 검증 (spawn → move → tick → hash → snapshot/replay 일치)
dotnet run --project src/LivAy.World.View.Headless -c Release -- verify-slice

# 성능 게이트 (성능가이드라인 §2: K-1/K-2/K-8)
dotnet run --project src/LivAy.World.View.Headless -c Release -- bench

# 테스트
dotnet run --project tests/LivAy.World.Kernel.Tests -c Release
```

## 구조

```text
schemas/                        Phase 0 계약 정본 — WorldSpec·Component·Command·Event,
                                MCP Tool 14개, WorldTask/Intent/Plan, Story Adapter, A2A(예약)
src/LivAy.World.Kernel/         권위 커널 (ECS, Command, Simulation, 결정론) — 의존성 0
src/LivAy.World.View.Headless/  CLI: verify-slice / bench / run (Snapshot·CommandLog 코덱 포함)
tests/                          자체 하네스 테스트 (스키마-코드 정합성 검사 포함, NuGet 비의존)
docs/                           기획·설계·성능 문서
```
