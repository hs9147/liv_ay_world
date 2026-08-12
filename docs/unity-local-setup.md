# Unity 2D View 로컬 실행 가이드

> 대상: Unity **6000.3.20f1** (macOS Apple Silicon LTS)
> 관련: 설계서 §9.1~9.2 (View Contract·Unity View), D-13 (엔진 전략), 성능가이드라인 §1.2 (V-1~V-5)
> 선택: `unity-mcp-setup.md` — AI가 Unity Editor를 직접 조작하게 해 아래 확인 작업을 줄인다

이 저장소는 커널·Headless를 컨테이너에서 개발하고, Unity View는 **로컬 머신에서 실행·확인**하는 분업 구조다. 커널 소스를 Unity 프로젝트에 복제하지 않고 **빌드된 DLL만 전달**한다 (설계서 §1.3).

---

## 1. 최초 1회 설정

```bash
# 저장소 루트에서
git checkout claude/liv-ay-world-proposal-review-vlp5ly

# 1) 커널 빌드 + Unity Plugins로 복사 (.NET 10 SDK 필요)
./unity/sync-kernel-dll.sh
```

산출물: `unity/LivAyWorld2D/Assets/LivAyWorld/Plugins/LivAy.World.Kernel.dll`
(빌드 산출물이므로 커밋 대상이 아니다 — 코드를 수정할 때마다 이 스크립트를 다시 실행한다.)

```
# 2) Unity Hub에서 프로젝트 열기
#    Add → unity/LivAyWorld2D 폴더 선택 → Unity 6000.3.20f1로 열기
```

`ProjectSettings/ProjectVersion.txt`와 `Packages/manifest.json`만 저장소에 있고 나머지 ProjectSettings는 Unity가 최초 실행 시 기본값으로 생성한다.

```
# 3) 데모 씬 생성 (씬 파일은 코드로 생성 — YAML 수작업 관리 회피)
#    메뉴: LivAy → Create Demo Scene
#    → Assets/Scenes/LivAyWorldDemo.unity 생성 후 자동으로 열림
```

```
# 4) Play 버튼
```

> 최초 실행 시 Package Manager가 `manifest.json`의 의존성(Newtonsoft JSON, Unity MCP)을 내려받는다. 설치가 끝나기 전에는 컴파일 오류가 보일 수 있으니 기다린다.

## 1.1 WorldSpec 파일로 월드 열기

기본은 코드로 만든 데모 월드다. 작성된 WorldSpec을 대신 열려면 씬의 **WorldViewRoot → World → WorldSpec Path**에 경로를 넣는다. 상대 경로는 `Assets/StreamingAssets` 기준이다.

```
WorldSpecPath = authored-village.world.json
```

`sync-kernel-dll.sh`가 두 개를 복사한다 — Headless CLI가 쓰는 것과 같은 파일이다.

| 파일 | 내용 |
|---|---|
| `authored-village.world.json` | 지형 + **엔티티 3개** (civilian·guard·prop). `asset` 필드가 있어 Asset Profile 매핑을 확인할 수 있다 |
| `village-guard.world.json` | 지형만 (엔티티 0) |

JSON 파싱만 Unity가 Newtonsoft로 하고, **Spec에서 월드를 조립하는 코드는 Kernel의 `WorldSpec.Build()` 하나**다 (설계서 D-09). Headless와 Unity가 같은 Spec에서 같은 State Hash를 얻는 근거가 여기에 있다.

## 2. 조작

| 입력 | 동작 |
|---|---|
| 좌클릭 | Entity 선택 |
| 우클릭 | 선택된 Entity를 클릭 위치로 이동 (move_entity Command 발행) |
| `Tab` | Play ↔ Edit 모드 전환 |
| 방향키 | 카메라 이동 |
| 마우스 휠 | 줌 |

화면 좌상단 Debug Inspector에 모드·tick·엔티티 수·**StateHash**·최근 이벤트가 표시된다.

## 3. 확인해야 할 것 (Phase 3 검증 항목)

1. **Tick 진행**: Play 모드에서 tick이 15 TPS로 증가하고, 이동 명령을 준 Entity가 격자를 따라 움직인다.
2. **차단 타일**: 중앙 십자벽(붉은 타일)을 통과하지 않고 우회하거나 `MOVE_BLOCKED`로 멈춘다.
3. **Edit 모드 게이트**: `Tab`으로 Edit 전환 후 우클릭 이동 → Inspector에 `거절: WORLD_IN_EDIT_MODE`가 표시되고 tick이 멈춘다 (ADR-016).
4. **StateHash 안정성**: 동일 조작을 반복했을 때 같은 tick에서 같은 해시가 나온다.
5. **풀링**: 반복 생성·제거 시 GC 스파이크가 없다 (V-3).

## 3.1 Headless ↔ Unity 결정론 대조 (Phase 3 완료 조건, 성공 기준 1)

동일한 WorldSpec·Seed·Command 순서를 **양쪽 런타임에서 실행해 State Hash가 일치**하는지 확인한다. 시나리오 파싱·실행은 Kernel의 `ParityScenario`가 전담하므로 Headless와 Unity가 문자 그대로 같은 코드를 돌린다 — 로더 구현 차이가 결과에 섞이지 않는다.

```bash
# 1) Headless 기준 해시 (컨테이너 또는 로컬)
dotnet run --project src/LivAy.World.View.Headless -c Release -- parity
```

```
# 2) Unity에서 같은 시나리오 실행
#    메뉴: LivAy → Run Parity Check
#    → Console에 checkpoint별 해시가 출력된다
```

```bash
# 3) 대조 — Unity 로그의 final hash를 그대로 넣는다
dotnet run --project src/LivAy.World.View.Headless -c Release -- parity --expect <unity_final_hash>
# → parity: MATCH 이면 통과 (불일치 시 종료 코드 1)
```

시나리오 원본은 `tests/LivAy.World.Fixtures/parity/basic.parity.txt` 하나이며, `sync-kernel-dll.sh`가 Unity `Assets/LivAyWorld/Fixtures/`로 복사한다. 시나리오를 수정했다면 스크립트를 다시 실행해야 양쪽이 같은 파일을 본다.

**불일치가 나오면** 어느 checkpoint에서 갈라졌는지 먼저 확인한다. checkpoint 0부터 다르면 월드 구성 단계, 뒤에서 갈라지면 시뮬레이션 단계의 문제다. 로그 전체를 전달해 주면 컨테이너 측에서 원인을 좁힌다.

## 4. 성능 프로파일링 (V-1~V-5)

성능가이드라인 §1.2의 View 예산을 로컬에서 측정한다. Window → Analysis → Profiler:

| ID | 항목 | 예산 | 측정 방법 |
|---|---|---:|---|
| V-1 | ChangeSet 적용 | < 2ms/frame | Edit 모드에서 Agent 커밋 시 프레임 스파이크 |
| V-2 | Tick 이벤트 반영 | < 2ms/frame | Play 중 CPU Usage → WorldViewRoot.Update |
| V-3 | GC 할당 (정상 상태) | ≈ 0 | Profiler → Memory → GC Alloc/frame |
| V-4 | 프레임률 (1,000 엔티티) | 60fps (최저 30) | WorldViewRoot의 Width/Height를 키우고 측정 |
| V-5 | Edit↔Play 전환 | < 500ms | Tab 전환 시 프레임 정지 시간 |

> **측정 전 필수**: DebugInspector의 `ShowStateHash`를 **끈다**. StateHash는 월드 전체를
> 순회하므로(10k 엔티티 기준 약 8ms) 표시용 계산이 프레임 예산을 잠식해 측정값을
> 오염시킨다. 평상시에는 0.5초 간격으로만 갱신하지만, 프로파일링 중에는 아예 꺼야
> 순수한 View 비용을 잰다.

결과는 성능가이드라인 §8 개정 이력에 기록한다 — 이것이 **D-13의 "성능 저하 미미" 가정에 대한 최종 검증**이다.

## 4.1 성능 baseline 기록 (회귀 판정 활성화)

CI의 회귀 판정(+20% 경고 / +50% 실패)은 `bench/baseline.json`이 있어야 동작한다. 개발 컨테이너는 부하 편차가 커서(K-1 ±40%) baseline으로 쓸 수 없으므로 **이 Mac에서 한 번 기록해 커밋한다.**

```bash
# 반드시 최신 코드로 — 벤치 항목이 추가됐는데 낡은 빌드로 기록하면 그 항목이 baseline에 빠진다
git pull && dotnet build -c Release

# 다른 무거운 작업이 없는 상태에서 (Xcode·브라우저·Unity 컴파일 등을 닫는다)
dotnet run --project src/LivAy.World.View.Headless -c Release -- bench --save-baseline
git add bench/baseline.json && git commit -m "chore: 성능 baseline 기록 (macOS)"
```

> **2026-08-12 개정**: baseline이 **머신별 블록**으로 바뀌었다 (성능가이드라인 §2.7).
> `--save-baseline`은 **이 Mac 블록만 갱신하고 다른 머신 블록(CI 컨테이너)은 보존한다.**
> 부하 편차가 큰 머신은 `--alloc-only`로 할당 지표만 기록한다 — 이 Mac은 조용한 환경이므로
> 플래그 없이 전 항목을 기록한다.

기록 후 **두 가지를 확인한다.**

1. **항목 수가 12개인가** (`K-1`~`K-12`). 적으면 낡은 빌드로 기록한 것이다. `bench`를 그냥 돌리면 `baseline에 없는 항목 N개: ...`로 알려준다.
2. **직전 baseline 대비 크게 뛴 값이 없는가.** 부하가 섞이면 min 추정으로도 2배까지 오른다(2026-08-10 실측: K-4 21.9→42.7ms, K-8 1.59→3.35ms). **부풀려진 baseline은 이후 진짜 회귀를 가려 게이트를 무력화한다** — 뛴 값이 있으면 조용한 상태에서 다시 기록한다.

이후 `bench`는 이 값과 대조한다. 기능 추가로 비용이 정당하게 늘었다면 PR에서 사유와 함께 baseline을 갱신한다 — 침묵 회귀 금지 (성능가이드라인 §2.2).

## 5. 코드 수정 흐름

- **커널 수정** → 컨테이너에서 작업 → `./unity/sync-kernel-dll.sh` → Unity가 자동 재임포트
- **View 수정** → `unity/LivAyWorld2D/Assets/LivAyWorld/View/*.cs` 직접 편집
  → 커밋 전 컨테이너에서 컴파일 검증:
  ```bash
  dotnet build tools/unity-compile-check -c Release
  ```
  이 프로젝트는 Unity API 스텁(`tools/unity-compile-check/UnityStubs.cs`)을 써서
  Unity 없이 View 코드의 문법·타입 오류를 잡는다. 스텁에 없는 Unity API를 쓰면
  컴파일이 실패하므로, 그때 스텁에 해당 시그니처를 추가한다.

## 6. 알려진 제약 (MVP 범위)

- **아트 자산 없음**: 스프라이트는 런타임에 절차적으로 생성한 색상 사각형이다. 논리 Asset ID(`VisualRef`)는 계약에 실려 오지만 실제 Asset Profile 해석(Addressables 연동)은 후속 구현이다.
- **Spec 엔티티는 저작 데이터다**: `entities[]`는 초기 상태이므로 Event를 발행하지 않고 Command Log에도 남지 않는다 (Region과 같은 취급). 런타임에 생기는 엔티티는 여전히 Command로 들어온다. Spec에 담을 수 있는 Component는 Tags·VisualRef·Movement·Lifetime 4종이며, 확장은 `schemas/world-spec.schema.json` 개정 절차를 탄다.
- **입력은 레거시 Input Manager 사용**: 동작하지 않으면 Edit → Project Settings → Player → Active Input Handling을 `Both`로 설정한다.
- **Unity 물리 미사용**: 충돌 판정은 전부 커널의 Grid 판정이다 (ADR-002). Tilemap에 Collider를 붙이지 않는다.

## 7. 문제가 생기면

| 증상 | 원인·조치 |
|---|---|
| `LivAy.World.Kernel` 타입을 찾을 수 없음 | `sync-kernel-dll.sh` 미실행. 실행 후 Unity에서 Assets → Reimport All |
| 씬이 비어 있음 | LivAy → Create Demo Scene 실행 안 함 |
| 클릭이 반응하지 않음 | Active Input Handling을 `Both`로 (§6) |
| tick이 0에서 멈춤 | Edit 모드일 수 있음 — `Tab`으로 Play 전환 |

에러 로그를 그대로 전달해 주면 컨테이너 측에서 수정해 커밋한다.
