# 성능 검토: Unity 네이티브 전면 최적화 시의 성능 차이 분석

> 상위 문서: `엔진전략_비교보고_Unity전용_vs_Unreal병행_v1.0.md` (A안 채택), `liv_ay_world_아키텍처설계서_v1.0.md` (D-13)
> 목적: D-13 채택 시 "성능 저하 미미" 가정을 정량 검증한다. 비교 대상은
> **현 설계(가드레일 유지, 커널 추상화)** vs **Unity 네이티브 전면 최적화(가상 C안: DOTS/Burst ECS, float 연산, Unity Physics2D, DTO 경계 제거)**.
> 수치는 추정치이며 Phase 1 벤치마크와 Phase 3 프로파일링으로 확정한다.

---

# 1. 결론

**목표 규모(활성 Entity 500~1,000, 10~20 TPS, 512×512 타일)에서 두 방식의 체감 성능 차이는 없다.**

- 현 설계의 Tick당 시뮬레이션 비용 추정: **1ms 미만** (Tick 예산 50~100ms의 1~2%).
- C안이 개선하는 것은 이미 병목이 아닌 구간이다. 시뮬레이션 0.5ms를 0.05ms로 줄여도 사용자·AI 루프 어디에도 나타나지 않는다.
- 반면 C안은 결정론(성공 기준 1·6), Headless CI, Staging Transaction, Replay를 파괴한다 — 성능이 아니라 **기능 회귀**가 발생한다.
- 실제 성능 위험 지점(§5)은 전부 커널 내부와 View 내부에 있으며, **가드레일과 무관하게** 최적화 가능하다.

즉, D-13의 "성능 저하 미미" 가정은 분석 수준에서 타당하다. 남는 검증 항목은 §6의 측정 계획 2건이다.

---

# 2. 비교 구도

| | 현 설계 | 가상 C안 (Unity 네이티브 전면) |
|---|---|---|
| ECS | 자체 SparseSet, netstandard2.1 | Unity DOTS + Burst + Jobs |
| 수치 | Fx 고정소수점 (long) | float |
| 충돌·물리 | 커널 Grid 판정 (O(1) occupancy) | Unity Physics2D |
| 경로 | 커널 정수 A* | NavMesh / Jobs A* |
| View 동기화 | ChangeSet/이벤트 DTO 푸시 | MonoBehaviour 직접 상태 보유 |
| 상태 원본 | WorldState (직렬화 가능) | Scene 오브젝트 + Component |

---

# 3. Tick 비용 추정 (활성 1,000 Entity, 최악 케이스 근사)

| 시스템 | 현 설계 추정 | C안 추정 | 차이의 의미 |
|---|---:|---:|---|
| MovementSystem (1,000 정수 갱신) | 0.01~0.05ms | ~0.005ms (Burst) | Tick 예산의 0.1% 미만 — 무의미 |
| CollisionSystem (occupancy 조회) | 0.05~0.1ms | ~0.05ms (broadphase) | Grid 세계에선 O(1) 조회가 이미 최적에 근접 |
| PluginSystems (MVP 3종) | <0.1ms | <0.1ms | 동일 |
| EventDispatch (수백 건) | <0.1ms | <0.1ms | 동일 |
| Runtime Validation (경량) | ~0.1ms | 해당 없음* | *C안은 이 기능 자체가 없어짐 |
| **Tick 합계 (정상 상태)** | **≈0.3~0.5ms** | ≈0.2ms | **양쪽 모두 예산(50ms)의 1% 수준** |

주기 작업 (Tick 외 상각):

| 작업 | 현 설계 추정 | 비고 |
|---|---:|---|
| StateHash (100 Tick마다) | 1~5ms | 증분 해시로 축소 가능 |
| Periodic Snapshot (10k entity, JSON+gzip) | 수십 ms | §5-1 — 최대 비용 항목. C안은 이 기능이 없음 |

DOTS의 이득 구간은 **5만~50만 Entity의 매-프레임 처리**다. 본 제품의 논리 Entity 1,000×15 TPS는 그 규모의 1/1000 이하이며, 이 구간에서 plain C#과 Burst의 차이는 측정은 되지만 체감·예산 어디에도 걸리지 않는다.

---

# 4. 가드레일(D-13) 자체의 비용

D-13이 C안 대비 추가로 지불하는 유일한 상시 비용은 View 동기화 DTO다.

| 항목 | 추정 |
|---|---|
| Tick당 차분 DTO (1,000 entity 전부 이동, 최악) | 40~80KB 할당 |
| 15 TPS 지속 시 할당률 | ~1MB/s → Unity 증분 GC로 흡수 가능 수준 |
| 풀링 적용 시 (설계서 §9.2 계획대로) | 정상 상태 할당 ≈ 0 |
| Tick당 CPU (DTO 구성+적용) | <1ms 추정 |

→ **Tick 예산의 2% 미만.** 또한 가드레일 2번(단방향 푸시)은 오히려 성능에 유리하다 — View가 매 프레임 커널을 질의하는 패턴(프레임률×조회 비용)을 원천 차단하기 때문이다.

반대 방향의 비용도 기록한다. Fx 고정소수점은 float 대비 곱셈·나눗셈이 약간 느리지만(시프트+정수곱), 덧셈·비교는 동급이며 총량이 §3 수준이라 차이는 마이크로초 단위다. float 채택의 실제 효과는 성능이 아니라 **플랫폼 간 결정론 상실**이다.

---

# 5. 실제 성능 위험 지점과 대응 — 전부 가드레일 무관

성능 작업이 필요해진다면 그 지점은 아래이며, 어느 것도 View Contract를 건드리지 않는다.

| # | 위험 지점 | 증상 조건 | 대응 (커널·View 내부) |
|---|---|---|---|
| 1 | **Staging Snapshot 생성** (transaction.begin) | 10k entity에서 수십~수백 ms | 바이너리 코덱, 버퍼 풀링, dirty-tracking 부분 복사. Agent 작업 시작 시 1회라 UX 허용치도 큼 |
| 2 | **A\* 최악 경로** (512×512 관통 탐색) | 단발 수~수십 ms 스파이크 | Tick당 경로 요청 예산, 계층적 탐색(HPA*), 요청 분할. 결정론 유지 가능 |
| 3 | **View 바인딩 GC** | 프레임 스파이크 | DTO·GameObject 풀링 (설계서 §9.2 기존 계획) |
| 4 | **StateHash** | 대형 월드에서 주기 지연 | 증분 해시 (변경 엔티티만 재해시) |
| 5 | **렌더링** | 스프라이트 수천 개 | View 내부는 가드레일 제약 없음 — Jobs/Burst/인스턴싱 자유 사용 (D-13은 경계만 제약) |

특히 5번: **가드레일은 View 어셈블리 내부의 Unity 최적화를 전혀 막지 않는다.** "Unity 전용 최적화"로 얻을 수 있는 것 중 렌더링·보간·풀링 등 실익이 있는 전부는 현 설계에서 이미 허용된다. C안이 추가로 여는 것은 "권위 상태를 Unity 오브젝트에 두는 것"뿐이고, 그것이 파괴하는 목록이 §6이다.

---

# 6. C안 채택 시 잃는 것 (성능 외 회귀)

| 상실 | 근거 |
|---|---|
| Replay·버그 재현 | float + Unity Physics 비결정론 (성공 기준 6) |
| Headless↔Unity Hash 검증 | 상태 원본이 Scene에 있으면 비교 대상 자체가 소멸 (성공 기준 1) |
| Agent Fast Simulation + Rollback | Staging 사본은 직렬화 가능한 WorldState가 전제 (ADR-016) |
| 렌더러 없는 CI | DOTS Headless는 가능하나 Unity 러너 필요 — 라이선스·속도·결정론 모두 후퇴 |
| 서버 권위 이전 경로 | 기획서 §13.2의 장기 확장 옵션 소멸 |

---

# 7. 측정 계획 (가정의 사후 검증)

| 시점 | 측정 | 통과 기준 |
|---|---|---|
| Phase 1 (Headless) | 1,000 entity Tick 벤치마크, Staging begin/commit 시간, A* 최악 케이스 | Tick <5ms, begin <100ms, A* 스파이크 <16ms |
| Phase 3 (Unity View) | ChangeSet 적용 프레임 비용, GC 할당률(풀링 전/후), 60fps 유지 | View 적용 <2ms/frame, 정상 상태 할당 ≈0 |

기준 미달 시 §5의 대응을 우선 적용하고, 그래도 미달일 때만 D-13 재검토를 연다 (예상 확률 낮음).
