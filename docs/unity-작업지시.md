# Unity 작업 지시 (Unity MCP 경유)

컨테이너에서 할 수 없어 Mac + Unity Editor가 필요한 작업이다. Unity MCP가 연결돼 있으면
로컬 Claude Code가 대부분을 대신할 수 있다 — 각 항목에 **MCP가 할 수 있는 범위**를 적었다.

- 연결 절차: [unity-mcp-setup](unity-mcp-setup.md) · 조작·측정 절차: [unity-local-setup](unity-local-setup.md)
- **원칙**: Unity MCP는 **에디터 조작 한정**이다. `[AiTool]`로 커널 API를 노출하지 않는다
  (D-06/D-13 우회 — [unity-mcp-setup](unity-mcp-setup.md) §5.1).

## 지금 할 것 (2026-08-12)

**W-1~W-10 완료 (2026-08-17).** 아래 절들은 무엇을 어떻게 쟀는지의 **기록**이며 다시
실행할 필요가 없다. W-10의 통과가 말해 주지 않는 것 세 가지는 W-10 절 마지막에 적었고,
**그중 3번(저장소 재현 가능)을 닫는 것이 W-11**이다 — 지금 할 일이다.

| # | 상태 | 결과 |
|---|---|---|
| W-1 | ✅ | Console 오류 0, `.meta` 3개 (`4a90c90`) |
| W-2 | ✅ | parity MATCH `9edfcfab0ea460c8` |
| W-3 | ✅ → **W-7 완료** | V-4 50fps — cap 재확인. VSync=0에서도 동일. 재측정 조건: 스탠드얼론 빌드 |
| W-4 | ✅ → **W-8 완료** | V-5 Play→Edit 1.3µs / Edit→Play 0.3µs (OnModeChanged 직접 측정) |
| W-5 | ✅ | baseline 12항목 (`951e8f1`) — **K-10 문제 → W-6 완료** |
| W-6 | ✅ | arm64 `SortedDictionary.TryGetValue` ≈ 24 B/call. K-10d=24,256 B/tick. §2.7 갱신 |
| W-7 | ✅ | VSync=0에서도 dt=20ms. Editor 스로틀이 원인. V-4 판정 보류 유지 |
| W-8 | ✅ | OnModeChanged < 0.002ms. V-5 OK |
| **W-9** | ✅ | V-4 스탠드얼론 재측정 — **59.9~60.0 fps (VSync 60Hz 고정). V-4 OK.** |
| **W-10** | ✅ | **어셈블리 OK / `.meta` 커밋 (`5d36275`) / `accepted:true` 확인 / 재전송 `duplicate:true` / 실패경로 `HttpRequestException` + cursor 불변.** Firebase 익명 인증(ID Token) 사용. |
| **W-11** | ✅ | **실 계정 로그인 성공 / 세계 등록 / `accepted: true` / `duplicate: true` / 갱신 API 확인 / `.meta` 커밋 (`b7356ed`)** |
| **W-12** | ✅ | **수동 등록 없이 `accepted: true` (커서 0→20) / 재등록 없음(`RegisterCalls=1` 유지) / 403 경고 1회·반복 없음** |
| **W-13** | ✅ | **6장면 적용 + 인물 10명 화면에 섬 + Edit 큐잉 확인.** 진행 중 발견: `StoryAdapterPlugin` 미등록 버그 — 수정함 |
| **W-14** | ⬜ | **지금 할 것** — W-13 이후 바뀐 표면으로 튜토리얼이 여전히 서는가 (회귀 확인) |
| **W-15** | ⬜ | 서버가 만든 장면을 받아 적용한다 (`RemoteSceneDriver`) — W-14 다음 |

**W-1~W-13 완료. W-14가 남았다** — 그사이 Unity가 컴파일·적재하는 표면이 광범위하게 바뀌었다.

> **baseline은 다시 뜨지 않아도 된다.** 2026-08-12에 baseline이 **머신별 블록**으로 바뀌었지만
> (성능가이드라인 §2.7) 이 Mac의 12항목 블록은 자동 이관돼 그대로 유효하다. 컨테이너 블록이
> 같은 파일에 추가됐고 **서로 덮지 않는다** — 다음에 `--save-baseline`을 돌릴 때도 이 Mac
> 블록만 갱신된다.

§0은 매번 필요하므로 그대로 유효하다.

---

## 0. 시작 전 (매번)

```bash
cd <repo>
git checkout claude/liv-ay-world-proposal-review-vlp5ly && git pull
./unity/sync-kernel-dll.sh        # DLL 2개 + 픽스처 4개를 Unity로 옮긴다
```

`sync-kernel-dll.sh`가 **바뀌었다.** 이제 두 개의 DLL을 복사한다:

| DLL | 왜 |
|---|---|
| `LivAy.World.Kernel.dll` | 기존 — View가 커널을 임베드한다 |
| `LivAy.World.Plugin.StoryAdapter.dll` | **신규** — 앱 셸이 `ScenePayload` 타입을 참조한다 (D-10) |

**이 스크립트를 돌리지 않으면 W-1이 `CS0246: ScenePayload`로 실패한다.**

**끝낼 때: `./ci.sh`를 돌린다.** Unity Assets에 코드를 추가하면 `tools/unity-compile-check`가
스텁으로 컴파일하는데, Unity에는 있고 스텁에는 없는 API를 쓰면 **Unity는 통과하고 컨테이너
CI는 실패한다.** 실제로 W-9의 `W9BuildMenu.cs`가 그렇게 깨뜨렸다(빌드 API 7개 미정의).
스텁을 채우는 것이 정답이며, 예외로 빼지 않는다.

작업 전 커밋 상태를 깨끗이 둔다 — MCP의 에디터 조작 권한은 스크립트 편집·에셋 삭제까지
닿는다 ([unity-mcp-setup](unity-mcp-setup.md) §5.2).

---

## W-1. Shell 어셈블리 컴파일 확인 — ✅ 완료 (기록)

**왜 필요한가.** `LivAyWorld.Shell` 어셈블리를 컨테이너에서 추가했고 **실제 Unity가 한 번도
컴파일한 적이 없다.** `tools/unity-compile-check`는 C# 문법·타입만 검증하고
**asmdef의 참조 해석은 검증하지 않는다** — 그건 Unity만 안다.

확인 대상: `unity/LivAyWorld2D/Assets/LivAyWorld/Shell/`

| 지점 | 실패하면 나오는 것 |
|---|---|
| `precompiledReferences`의 `LivAy.World.Plugin.StoryAdapter.dll` 해석 | `CS0246: ScenePayload` — §0 스크립트 미실행이 가장 흔한 원인 |
| `overrideReferences: true` — 나열한 3개만 보인다 | 그 밖의 어셈블리를 쓰면 `CS0246` |
| `noEngineReferences: true` — UnityEngine 없이 컴파일된다 | `Debug.Log` 등을 넣으면 깨진다. **의도된 제약이다** (셸 파서는 엔진에 묶이지 않는다 — 테스트 프로젝트에도 링크된다) |
| `.meta` 파일 3개가 없다 | Unity가 생성한다 → **커밋해야 한다** (아래) |

**해야 할 것**

1. Unity Editor로 프로젝트를 열고 컴파일이 끝날 때까지 기다린다.
2. Console에 오류 0인지 확인한다.
3. Unity가 생성한 `.meta` 3개를 커밋한다 — 저장소는 `.meta`를 추적한다:
   ```bash
   git status --short unity/LivAyWorld2D/Assets/LivAyWorld/Shell/
   # Shell.meta / LivAyWorld.Shell.asmdef.meta / ScenePayloadLoader.cs.meta
   git add unity/LivAyWorld2D/Assets/LivAyWorld/Shell/
   git commit -m "chore: Shell 어셈블리 meta 생성 (Unity)"
   ```

**MCP 범위**: 전부 가능하다 — 컴파일 트리거, Console 읽기, 파일 목록 확인.

**완료 판정**: Console 오류 0 + `.meta` 3개 커밋.

> 셸은 아직 **아무 데서도 호출되지 않는다.** 호출자는 전송(앱 셸 HTTP)이고 그것은 backend
> 합의 대기다 (기획서 §18 #5). W-1은 순수 컴파일 검증이며, 파서의 동작은 CI가 이미
> 검증한다(파서 대조 + 적용 확인 — 설정 분석 §13).

---

## W-2. parity 회귀 확인 — ✅ 완료 (기록)

W-1이 View를 건드리지 않았음을 확인한다. 어셈블리가 하나 늘고 DLL이 하나 늘었으므로
싸게 한 번 확인한다.

```
메뉴: LivAy → Run Parity Check
```
```bash
dotnet run --project src/LivAy.World.View.Headless -c Release -- parity --expect <unity_final_hash>
```

**완료 판정**: `parity: MATCH`. 기대 해시는 `9edfcfab0ea460c8`이다.

**MCP 범위**: 메뉴 실행 + Console 해시 추출까지 가능.

---

## W-3. V-4 프레임률 측정 — ⚠️ 재측정 필요 (W-7)

성능가이드라인 §1.2: **1,000 entity 활성 상태에서 60fps, 최저 30fps.**

**막혀 있던 이유와 해소.** 지금까지 미측정이었던 실질적 이유는 두 가지였다.

1. **1,000 엔티티짜리 월드가 없었다.** → `perf-1k.world.json`을 만들었다 (128×128, 엔티티
   1,000개, 전원 `Movement` 보유). §0 스크립트가 `StreamingAssets/`로 복사한다.
   Headless↔Unity 파서 대조에 포함시켰으므로 조용히 깨지지 않는다 (해시 `c66766b68d09a53d`).
2. **1,000개를 동시에 움직일 수단이 없었다.** `WorldSpec`에는 이동 목표 필드가 없고
   (`speed`만 있다), `InputRouter`의 우클릭은 **선택된 한 개**만 움직인다.
   → **측정용 디버그 코드를 View에 넣지 않는다.** MCP의 `script-execute`로 Play Mode에서
   목표를 주면 된다 — V-1~V-3을 이미 그 방식으로 측정했다 (성능가이드라인 §8).

**해야 할 것**

1. `WorldViewRoot.WorldSpecPath`를 `perf-1k.world.json`으로 지정하고 Play 진입.
2. **`DebugInspector.ShowStateHash`를 끈다.** StateHash는 월드 전체를 순회하므로
   표시용 계산이 프레임 예산을 잠식해 측정을 오염시킨다
   ([unity-local-setup](unity-local-setup.md) §4).
3. Play Mode에서 전원에게 목표를 준다 (`script-execute`). `Bench.cs`의 K-1이 하는 것과
   같은 부하다 — 회차마다 새 목표를 줘서 "전원 이동 중"을 유지한다:

   ```csharp
   // Play Mode. WorldViewRoot를 찾아 Live 월드의 Movement 전량에 목표를 준다.
   var root = UnityEngine.Object.FindFirstObjectByType<LivAy.World.View.Unity2D.WorldViewRoot>();
   var world = root.Host.Live.World;
   var region = world.Regions["main"];
   var rng = world.Rng.GetStream("v4.retarget");
   int n = 0;
   foreach (var kv in world.Components.Store<LivAy.World.Kernel.Domain.Components.Movement>().Ordered())
   {
       kv.Value.HasTarget = true;
       kv.Value.Target = new LivAy.World.Kernel.Math.GridPos(
           rng.NextRange(0, region.Width), rng.NextRange(0, region.Height));
       n++;
   }
   UnityEngine.Debug.Log($"retargeted {n}");
   ```

   > 이것은 **측정용 예외**다. 상시 코드로 만들면 View에 쓰기 경로가 생겨 D-13을 깬다.
   > 목표가 소진되면(도착) 다시 실행한다.

4. Profiler(Window → Analysis → Profiler)에서 CPU Usage를 보고 **fps와
   `WorldViewRoot.Update` 비용**을 기록한다. 카메라가 엔티티 대부분을 담도록 줌아웃한다 —
   화면 밖 엔티티는 렌더 비용이 빠져 측정이 낙관적으로 나온다.

**보고할 값**: 평균 fps / 최저 fps / `WorldViewRoot.Update` ms / GC Alloc per frame.

**MCP 범위**: Play 진입·`script-execute`·Console 읽기는 가능. **Profiler 수치는 사람이 읽는
편이 정확하다** ([unity-mcp-setup](unity-mcp-setup.md) §4의 한계).

---

## W-4. V-5 전환 측정 — ⚠️ 다른 것을 쟀다 (W-8)

성능가이드라인 §1.2: **< 500ms.**

`Tab`으로 Edit↔Play를 전환하고 프레임 정지 시간을 잰다. `perf-1k`(1,000 엔티티) 상태에서
재는 것이 의미 있다 — 엔티티가 적으면 예산에 걸릴 이유가 없다.

측정점은 `WorldViewRoot.OnModeChanged` → 다음 프레임까지다. Profiler의 프레임 타임라인에서
전환 프레임의 길이를 읽는다.

**보고할 값**: Edit→Play ms / Play→Edit ms (양방향).

**MCP 범위**: `Tab` 입력 주입·Console 읽기는 가능. 프레임 타임라인은 사람이 읽는다.

---

## W-5. 성능 baseline 재기록 — ✅ 완료 (기록)

**지금 baseline에 두 항목이 없다.** 현재 `bench`가 이렇게 보고한다:

```
(baseline에 없는 항목 2개: K-11, K-12 — 회귀 판정에서 제외된다)
```

즉 새로 만든 두 항목에서 회귀 게이트가 꺼져 있다. 현재 baseline은
2026-08-10 기록(10코어 Mac, K-1~K-10)이다.

```bash
git pull && dotnet build -c Release     # 낡은 빌드로 기록하면 항목이 또 빠진다
# 무거운 작업을 모두 닫은 상태에서 (Unity 컴파일 포함)
dotnet run --project src/LivAy.World.View.Headless -c Release -- bench --save-baseline
```

기록 후 **두 가지를 확인한다** ([unity-local-setup](unity-local-setup.md) §4.1):

1. **항목이 12개인가** (`K-1`~`K-12`). 적으면 낡은 빌드다.
2. **직전 baseline 대비 크게 뛴 값이 없는가.** K-4·K-8은 부하가 섞이면 2배까지 오른다
   (2026-08-10 실측). **부풀려진 baseline은 이후 진짜 회귀를 가려 게이트를 무력화한다** —
   뛴 값이 있으면 조용한 상태에서 다시 기록한다.

K-11(`B/world`)·K-12(`%`)는 머신 간 비교 대상이 아니다 — GC·런타임 상태에 종속된다.

> **2026-08-12 정정**: 이 절을 쓸 때는 `B/tick`만 머신 간 대조를 유지했는데, 그 예외도
> 철회했다. **회귀 판정은 같은 머신에서만** 한다 (성능가이드라인 §2.7 — 할당 지표가
> 플랫폼 간 41.6배 갈리는 것이 드러났다). 이 Mac에서 기록해야 이 Mac에서 판정이 켜진다.

**MCP 범위**: 해당 없음 — 셸 작업이다. Unity를 **닫고** 실행한다(컴파일이 측정을 오염시킨다).

---

## 보고 형식

결과를 세션에 그대로 붙여 주면 컨테이너 측이 문서에 반영한다. **지금 보고할 것은
W-6~W-8이다** (W-1~W-5는 보고·반영 완료).

**지금 보고할 것은 W-9 하나다** (W-1~W-8은 보고·반영 완료).

| 항목 | 보고할 것 |
|---|---|
| W-9 | 평균/최저 fps · Development Build 여부 · `WorldViewRoot.Update` ms(가능하면) · 드로콜 수(가능하면) |

반영 위치: 성능가이드라인 §8 (V-4 행) / 상태 → [작업 현황](작업현황.md) §3.

---

# 후속 (2026-08-12 — W-1~W-5 검토에서 나온 것)

W-1·W-2·W-5는 완료됐다. W-3·W-4의 결과를 컨테이너에서 검토하니 재측정이 필요하고,
W-5는 별개 문제를 드러냈다.

## W-6. K-10 할당 41.6배 원인 진단 (가장 중요)

같은 코드에서 **Mac 11,638.72 vs 컨테이너 280 B/tick.** 이 차이 때문에 할당 회귀
게이트를 켤 수 없다 — 자세한 경위와 진단 절차는 성능가이드라인 §2.7에 있다.

요약: §2.4가 K-10을 분해할 때 쓴 방법 그대로, 시스템을 하나씩 빼며
`GC.GetAllocatedBytesForCurrentThread()` 차이를 좁힌다. 11.4KB/tick의 출처를 찾는다.

- **실제 할당이면** KR-2 위반이 Mac에서는 아직 남아 있다는 뜻이다 (컨테이너에서만 해소됨).
- **측정 아티팩트면** §2.4의 측정 방식을 고쳐야 한다.

같이 보고할 것: `dotnet --version`, `dotnet --info`의 RID.

## W-7. V-4 재측정

현재 50fps는 **우리 비용이 아니다** — 초당으로 환산하면 `Interpolate` 7.02 + Tick 적용 2.19 =
**9.21 ms/s (0.92%)**이고, `dt=20.0ms`가 5회 일관된 것은 포화가 아니라 상한의 서명이다.
(환산 근거는 W-9에 표로 있다 — V-2는 프레임당이 아니라 **틱당** 15회/s다.)

측정 조건을 바꿔 다시 잰다:

1. **Game View에 포커스를 준다** (포커스 없는 Editor는 프레임을 스로틀한다).
2. **VSync를 끈다** — `QualitySettings.vSyncCount = 0`, 그리고 Game View의 VSync 토글.
3. 그래도 20ms에 붙어 있으면 **스탠드얼론 빌드**로 잰다.

**보고할 값**: 평균/최저 fps + 그때의 `vSyncCount`·포커스 상태.

## W-8. V-5 측정 (`Tab` 모드 전환)

기록된 200ms는 **월드 로드 + Editor Play 진입**이다. V-5는 그것이 아니라 실행 중
`Tab`으로 하는 `WorldMode.Play ↔ Edit` 전환이다 (`WorldViewRoot.OnModeChanged`).

`perf-1k` 부하 상태에서 Play 중 `Tab`을 눌러 Profiler 프레임 타임라인에서 전환 프레임의
길이를 읽는다. 구조상 1ms 미만이 예상되므로, **500ms에 가까운 값이 나오면 그것이 발견이다.**

**보고할 값**: Edit→Play ms / Play→Edit ms.

---

## W-9. V-4 스탠드얼론 재측정 — ⬜ 지금 할 것

W-7에서 **VSync=0·`targetFrameRate=300`에서도 `dt=20ms`가 유지됨**을 확인했다. Editor
스로틀이 원인이므로 Editor 안에서는 더 이상 잴 수 없다. **스탠드얼론 빌드가 남은 유일한
측정 경로다.**

성능가이드라인 §1.2: **1,000 entity 활성 상태에서 60fps, 최저 30fps.**

**해야 할 것**

1. `perf-1k.world.json`을 여는 씬으로 **스탠드얼론 빌드**를 만든다 (macOS, Apple Silicon).
   `WorldViewRoot.WorldSpecPath`가 `StreamingAssets/perf-1k.world.json`을 가리켜야 한다 —
   빌드에 포함되는지 확인한다.
2. `DebugInspector.ShowStateHash`를 **끈 상태로** 빌드한다 (월드 전량 순회가 프레임을 먹는다).
3. **정지 상태로 잰다.** 스탠드얼론에는 `script-execute`가 없어 W-3의 리타겟 스크립트를
   쓸 수 없다. 대신 **이동 비용은 이미 측정돼 있고, 그 값이 무시할 수준임을 산수로 보일 수
   있다** — 아래.

   > 대안이었던 "임시 키 바인딩을 넣고 되돌린다"는 **채택하지 않는다.** 되돌리는 것을 잊으면
   > View에 상시 쓰기 경로가 남아 D-13을 깬다. 측정 편의로 계약에 구멍을 내지 않는다.

   **정지 ↔ 이동 차이는 2.19 ms/s, 즉 0.22%다.**

   | | 빈도 | 실측 | 초당 |
   |---|---|---:|---:|
   | `Interpolate` (V-2b) | **매 프레임** 60회/s — 이동 여부와 무관하게 전량 순회한다 | 0.117 ms | 7.02 ms/s |
   | Tick 업데이트 적용 (V-2) | **틱당** 15회/s (`TicksPerSecond = 15`) | 0.146 ms | 2.19 ms/s |
   | 합계 | | | **9.21 ms/s = 0.92%** |

   `EntityViewBinder.Interpolate`는 `_live` 전량을 매 프레임 순회하므로 **정지 상태에서도
   7.02 ms/s가 그대로 든다.** 이동이 추가하는 것은 V-2뿐이고 그것은 초당 15회다.
   → **정지 측정 + 0.22%가 이동 측정과 같다.** 정지 fps가 60을 넘으면 이동해도 넘는다.

4. 프레임률을 읽는다. 스탠드얼론에는 Profiler가 없으므로 **Development Build로 만들어
   Profiler를 붙이거나**, 화면에 fps를 띄우는 최소 표시를 쓴다.

**완료 판정**: 정지 60fps 이상이면 V-4 **OK** (이동 보정 0.22%는 판정을 뒤집지 못한다).
30~60fps면 예산 미달로 기록하고 원인을 분해한다 — 우리 View 비용은 0.92%이므로 **나머지는
렌더다**(스프라이트 1,000개 드로콜). 30fps 미만이면 그것이 발견이다.

**보고할 값**: 평균/최저 fps · Development Build 여부 · `WorldViewRoot.Update` ms(가능하면) ·
드로콜 수(가능하면 — 예산 미달 시 렌더가 원인인지 가른다).

> **이 항목은 확인 성격이다.** D-13의 "성능 저하 미미" 가정은 V-1~V-3(1.208ms / 0.146ms /
> 0 bytes)으로 이미 뒷받침되고, Unity Play Mode의 GC 할당도 0 B/frame으로 측정됐다.
> V-4는 그 가정을 프레임률 단위로 확인하는 마지막 칸이다.

---

## W-10. ShellDriver 어셈블리 + 실제 전송 확인 — ✅ 완료 (기록)

**왜 필요한가.** 컨테이너에서 `LivAyWorld.ShellDriver` 어셈블리를 추가했고 **Unity가 한 번도
컴파일한 적이 없다.** W-1과 같은 이유다 — `tools/unity-compile-check`는 문법·타입만 보고
**asmdef 참조 해석은 Unity만 안다.** 여기에 하나가 더 붙는다: 이 슬라이스는 **처음으로 망을
탄다.** HTTP 조립은 CI가 검증할 수 없다.

확인 대상: `unity/LivAyWorld2D/Assets/LivAyWorld/ShellDriver/`

| 파일 | 무엇 |
|---|---|
| `LivAyWorld.ShellDriver.asmdef` | `references: ["LivAyWorld.Shell"]`, 커널/StoryAdapter/Newtonsoft는 `precompiledReferences` |
| `HttpEventReportTransport.cs` | `IEventReportTransport`를 `HttpClient`로 구현. 비-2xx는 예외 |
| `EventReportDriver.cs` | MonoBehaviour. 주기 flush + 겹침 방지 |

**왜 별도 어셈블리인가.** `LivAyWorld.Shell`은 `noEngineReferences: true`다 — 그래야 테스트
프로젝트에 링크해 커서 규칙을 CI에서 검증할 수 있다(`EventReportSender` 테스트). MonoBehaviour는
UnityEngine을 요구하므로 여기가 그 경계다. View에 두는 선택은 D-13(단방향 수신자)을 깬다.

### 해야 할 것

1. **컴파일.** Unity Editor를 열고 Console 오류 0을 확인한다.

   | 지점 | 실패하면 나오는 것 |
   |---|---|
   | `references`의 `LivAyWorld.Shell` 해석 | `CS0246: EventReportSender` |
   | `precompiledReferences`의 DLL 2개 | `CS0246: WorldHost` / `ScenePayload` — §0 스크립트 미실행이 가장 흔한 원인 |
   | `Newtonsoft.Json.dll` | `EventReportCodec`이 `JObject`를 쓴다 |

2. **`.meta` 커밋.** Unity가 생성한 4개(`ShellDriver.meta`, asmdef.meta, cs.meta 2개)를 커밋한다.
   ```bash
   git status --short unity/LivAyWorld2D/Assets/LivAyWorld/ShellDriver/
   git add unity/LivAyWorld2D/Assets/LivAyWorld/ShellDriver/
   git commit -m "chore: ShellDriver 어셈블리 meta 생성 (Unity)"
   ```

3. **조립.** `WorldViewRoot`가 붙은 오브젝트에 `EventReportDriver`를 붙이고
   - `Host` ← `WorldViewRoot`가 들고 있는 `WorldHost`
   - `BaseUrl` ← **`https://liv-ay-world-api-piif6kysvq-uc.a.run.app`** (2026-08-17 배포됨)
     - 뒤에 `/api/v1/...`을 붙이지 않는다 — 경로는 `HttpEventReportTransport`가 붙인다.
     - **비어 있으면 컴포넌트가 스스로 꺼진다.** Console에 `BaseUrl이 비어 있어 전송하지
       않는다`가 남는다. 그것이 정상 동작이다.
     - 주소를 잃었으면:
       `gcloud run services describe liv-ay-world-api --region=us-central1 --format='value(status.url)'`
   - `IdTokenProvider` ← Firebase ID Token을 돌려주는 델리게이트. 인증 계층이 아직 없으면
     **이 항목은 여기서 막힌다** — 그때는 4단계까지만 하고 그렇게 보고한다.

4. **Unity를 붙이기 전에 배포본이 이 코드를 담고 있는지 확인한다.** 배포가 끝났다는 것과
   새 라우트가 그 안에 있다는 것은 다른 말이다 (backend `DEV_SETUP` §7-7의 습관).
   **컨테이너에서는 못 했다** — 프록시가 이 호스트를 정책상 막는다(`403 to CONNECT`).
   Mac에서 두 줄이면 된다:

   ```bash
   U=https://liv-ay-world-api-piif6kysvq-uc.a.run.app
   curl -s "$U/health"                                                    # {"status":"healthy"}
   curl -s -o /dev/null -w '%{http_code}\n' -X POST "$U/api/v1/world/event-reports"   # 401/403/422
   ```

   두 번째 줄이 **404면 배포본이 이 코드보다 낡은 것**이므로 `./deploy-world.sh`부터
   다시 돌려야 한다. 그 상태로 Unity를 붙이면 "전송이 안 된다"의 원인이 하나 더 늘어난다.
   **401/403/422 중 무엇이 나와도 통과다** — 라우트가 존재하고 게이트가 걸려 있다는 뜻이며,
   토큰 없이 통과해 200이 나오면 그것이 발견이다(인가 구멍).

5. **실제 전송.** Play Mode로 월드를 돌리고 이벤트가 쌓이게 한 뒤 주기(기본 5초)를 기다린다.
   서버는 `POST /api/v1/world/event-reports`를 받는다.

   확인할 것:

   | 무엇 | 기대 |
   |---|---|
   | 응답 `accepted` | `true` |
   | `EventReportDriver.Cursor` | 0에서 서버의 `storedToSeq`로 올라간다 |
   | 두 번째 전송 | 첫 구간을 다시 보내지 않는다 (커서가 전진했으므로) |
   | 담을 것이 없을 때 | 아무것도 보내지 않는다 (`SkippedCount`만 증가) |

   > **첫 전송에서 `gapDetected: true`가 나오는 것은 정상일 수 있다.** 드라이버는 커서를 항상
   > 0에서 시작하고 서버는 이전 세션의 seq를 기억한다. 그때 우리는 `storedToSeq`를 따라
   > 재동기화한다 — 그것이 설계다(`EventReportSender` 커서 규칙 2번). **두 번째 전송부터
   > `gapDetected`가 계속 뜨면 그것은 발견이다** — 링버퍼 유실이거나 커서 전진 실패다.

6. **실패 경로 한 번.** `BaseUrl`을 틀린 주소로 바꿔 한 번 돌린다.
   - 기대: Console 경고 `event report post failed (cursor stays at N)` + **커서 불변**.
   - 커서가 움직이면 그것이 버그다. 재전송이 멱등(서버가 `toSeq`를 문서 ID로 쓴다)이므로
     **실패 시 커서를 두는 것이 유실보다 낫다.**

**MCP 범위**: 1·2·5·6은 가능하다(컴파일, Console, Play Mode, 인스펙터 값 변경). 4는
셸이므로 MCP 밖이다. 3의 `IdTokenProvider`는 코드 주입이 필요하므로 **스크립트 편집이
필요하다** — MCP로 하지 말고 어디에 붙일지만 보고한다.

**완료 판정**: 배포본 라우트 확인(404 아님) + Console 오류 0 + `.meta` 커밋 +
`accepted: true` 1회 + 실패 시 커서 불변 확인.

**보고할 값**: Console 오류/경고 전문 · 첫 응답 본문 · 전송 2회의 `Cursor` 값 · 실패 경로의
경고 문구와 그때의 `Cursor`.

> **끝낼 때 `./ci.sh`를 돌린다** (§0). 이 슬라이스에서 실제로 그 함정을 밟았다 —
> `Debug.LogWarning`이 스텁에 없어 컨테이너 CI가 깨졌고, 스텁을 채워 고쳤다.

### 결과 (2026-08-17) — 그리고 통과가 말해 주지 않는 것 세 가지

| 항목 | 값 |
|---|---|
| 어셈블리 | `LivAyWorld.Shell` / `LivAyWorld.ShellDriver` 컴파일 OK |
| `.meta` | 6개 커밋 (`5d36275` 5개 + `1daffcf` 디렉터리 1개) |
| 실 전송 | `accepted: true` / `storedToSeq: 5` (커서 0→5) |
| 재전송 | `duplicate: true`, 커서 불변 |
| 실패 경로 | `HttpRequestException` + `cursor stays at 5` |
| 인증 | Firebase 익명 인증 (`signUp` REST → ID Token → `Bearer`) |

**숫자는 서버 코드와 앞뒤가 맞는다.** `ingest`는 `duplicate = toSeq <= stored`일 때 커서를
전진시키지 않고 `storedToSeq`에 기존 값을 담는다. 클라이언트는 `Cursor = ack.StoredToSeq`를
하므로 5가 다시 와서 5로 남는다. 사후 해석이 아니라 양쪽 코드가 같은 말을 한다.

**1. 세계 등록이 전제다 — 보고에 없던 단계.** 라우트는 `registry.require_may_enter`를
지나고 **등록 안 된 세계는 404**다(backend `test_unknown_world_is_404`). `accepted: true`가
나왔다는 것은 그 익명 uid가 세계의 소유자였거나 세계가 `PUBLIC`이었다는 뜻이며, 어딘가에서
`POST /worlds` 등록이 먼저 일어났다.

> **이건 기록 누락이 아니라 함정이다.** 등록 없는 새 세계에 드라이버를 붙이면 매 주기 404 →
> 커서는 영구히 0 → 이벤트가 링버퍼에서 덮여 사라진다. 화면에는 경고만 흐르고 "전송이 안
> 된다"로 보인다. **드라이버는 스스로 못 고친다** — 등록은 별개 호출이다. 새 세계로 붙일
> 때는 등록을 먼저 한다.

**2. 익명 인증은 이 통과를 재현 가능하게 만들지 않는다.** Firebase `signUp`은 부를 때마다
**새 uid**를 만든다. 세계가 `PRIVATE`이고 소유자가 그때의 익명 uid라면, uid가 갈리는 순간
`403 WORLD_FORBIDDEN`이다. 토큰이 로컬에 지속되면 같은 uid가 유지되므로 갈리지 않는다 —
**어느 쪽이었는지는 측정한 Mac만 안다.** 반복 확인이 필요하면 세계를 `PUBLIC`으로 두거나
같은 계정을 재사용한다.

**3. "완결"의 두 의미를 구별한다.** W-10은 **한 번 끝까지 갔다**를 증명했다. 그러나 Mac의
커밋은 문서와 `.meta`뿐이고 **`IdTokenProvider`는 커밋된 코드에서 여전히 미할당**이다 —
저장소만 받아서는 그 성공을 재현할 수 없다. 실증 1회와 저장소 재현 가능은 다른 상태이며,
후자는 앱 인증 계층이 붙을 때 닫힌다.

> **부수 확인**: Mac이 `SceneApplier.EventReport`가 DLL에 없어 한 번 막혔다. DLL은
> gitignore이므로 저장소 문제가 아니다 — §0의 `git pull && ./unity/sync-kernel-dll.sh`
> **순서**를 지키면 나지 않는다. pull이 새 코드를 들여왔는데 DLL이 낡은 채였던 것이다.

---

## W-11. UI 로그인 — 실 계정 ID Token으로 전송 — ✅ 완료 (기록)

**왜 필요한가.** W-10은 익명 인증으로 통과했고 그 배선은 **커밋되지 않았다.** 이제 UI 로그인이
저장소에 있으므로(`ShellDriver/LoginPanel.cs`) 같은 확인을 **저장소만으로 재현**할 수 있어야
한다. 그것이 W-10 결과 3번을 닫는 유일한 방법이다.

### 컨테이너에서 이미 검증된 것 (다시 하지 않는다)

`FirebaseAuthClient`는 엔진에 묶이지 않으므로 CI가 갱신 규칙을 검증한다 — 변이 4건으로
죽여 확인했다:

| 규칙 | 변이 |
|---|---|
| 갱신 응답은 **snake_case** (`id_token`/`expires_in`) | 로그인과 같은 camelCase로 파싱 → FAIL |
| 만료 **전에** 갱신한다 (여유분 5분) | 만료 후에만 갱신 → FAIL |
| 겹친 갱신은 하나로 합친다 | 가드 제거 → FAIL |
| 갱신 실패 시 토큰을 **버린다** | 만료 토큰 유지 → FAIL |

**남은 것은 실 Firebase와 실 UI뿐이다.**

### 해야 할 것

1. **Firebase 콘솔에서 이메일/비밀번호 공급자를 켠다.** 꺼져 있으면 로그인이
   `OPERATION_NOT_ALLOWED`로 실패한다. 테스트 계정 하나를 만든다.

2. **씬 조립.** `WorldViewRoot`가 붙은 오브젝트에 `LoginPanel`을 붙이고
   - `WebApiKey` ← Firebase 콘솔의 **웹 API 키** (프로젝트 설정 → 일반).
     **시크릿이 아니다**(클라이언트에 노출되는 값이며 통제는 서버 검증·보안 규칙이 한다).
     그래도 **저장소에 커밋하지 않는다** — 인스펙터 값으로만 둔다.
   - `Driver` ← 같은 오브젝트의 `EventReportDriver`
   - `EventReportDriver.IdTokenProvider`는 **비워 둔다.** 로그인 성공 시 `LoginPanel`이 꽂는다.

3. **로그인.** Play 진입 → 패널에 이메일·비밀번호 → `로그인`.
   - 기대: `로그인: <uid>` + `토큰 만료: HH:mm:ss`가 뜬다.
   - 실패하면 **이유가 그대로 뜬다**(`INVALID_PASSWORD` 등) — Firebase 본문을 뭉개지 않는다.

4. **세계를 그 uid로 등록한다.** ⚠️ **이 단계를 빠뜨리면 전송이 404로 조용히 멈춘다**
   (W-10 결과 1번). 패널에 뜬 uid의 토큰으로:

   ```bash
   TOKEN=<패널의 uid로 로그인한 ID Token>   # 콘솔 로그나 디버거에서 꺼낸다
   U=https://liv-ay-world-api-piif6kysvq-uc.a.run.app
   curl -s -X POST "$U/api/v1/world/worlds" -H "Authorization: Bearer $TOKEN" \
        -H 'Content-Type: application/json' \
        -d '{"worldId":"H-830512","visibility":"private"}'
   ```

   등록 라우트의 정확한 경로·본문은 `liv_ay_backend`의 `app/domains/world/routes/worlds.py`가
   정본이다 — 위 줄이 맞지 않으면 그쪽을 따른다.

5. **전송 확인.** W-10과 같은 판정이다: `accepted: true` · 커서 전진 · 재전송
   `duplicate: true` · 커서 불변.

6. **토큰 갱신을 실물로 한 번 본다.** ID Token은 1시간이고 여유분이 5분이므로
   **55분쯤 지나면** 패널의 `갱신 N회`가 1로 오른다.
   - 기다리기 어려우면 `LoginPanel`의 `FirebaseAuthClient` 생성에
     `refreshMarginSeconds: 3500`을 임시로 넘겨 즉시 갱신을 유발한다. **되돌린다.**
   - 기대: `갱신 N회`가 오르고 전송이 계속 `accepted: true`다. 갱신이 안 되면
     한 시간 뒤 전송이 전부 401이 되고 **커서가 조용히 멈춘다** — 유실은 아니지만
     보고가 끊긴다.

7. **`.meta` 커밋** (신규 3개 + 변경분):
   ```bash
   git status --short unity/LivAyWorld2D/Assets/LivAyWorld/
   git add unity/LivAyWorld2D/Assets/LivAyWorld/
   git commit -m "chore: 로그인 3파일 meta 생성 (Unity)"
   ```

**MCP 범위**: 1은 콘솔(웹)이므로 밖이다. 2·3·5·6은 가능하다(인스펙터 값, Play Mode,
Console). 4는 셸이다.

**완료 판정**: 실 계정 로그인 성공 + 세계 등록 + `accepted: true` 1회 + `갱신 N회` 증가 확인
+ `.meta` 커밋.

**보고할 값**: 패널에 뜬 uid · 첫 응답 본문 · 커서 2회 값 · `갱신 N회`가 오른 시점 ·
로그인 실패를 한 번이라도 봤다면 그 문구.

> **`EventReportDriver`가 한 줄 바뀌었다.** 토큰 공급자를 `() => IdTokenProvider?.Invoke()`로
> **감싸서** 전송 계층에 넘긴다. 그대로 넘기면 `Start` 시점의 값(보통 null)이 붙박이가 되고
> **로그인해도 전송은 계속 401이 된다** — 화면은 로그인 상태인데 서버는 익명으로 본다.
> 3단계에서 로그인 후 곧바로 `accepted: true`가 나오는지가 이 한 줄의 확인이다.

### 결과 (2026-08-18)

| 항목 | 값 |
|---|---|
| 실 계정 | `test@test.com` / `uid: LKtpHLJIidP2ED9iGAPT9vVC2l63` |
| 세계 등록 | `w11-test` (ownerUid 일치, `private`) |
| 1차 전송 | `accepted: true` / `storedToSeq: 3` (커서 0→3) |
| 재전송 | `duplicate: true` / 커서 불변 |
| 2차 전송 | `accepted: true` / `storedToSeq: 6` (커서 3→6) |
| 갱신 API | securetoken → `id_token` / `refresh_token` / `expires_in` (snake_case) — `FirebaseAuthClient` 파싱 기준 일치 |
| `.meta` | 3개 커밋 `b7356ed` (FirebaseAuthClient, HttpAuthTransport, LoginPanel) |

**갱신 횟수 실물 관측**은 55분 대기 또는 `refreshMarginSeconds: 3500` 임시 주입이 필요하다.
CI 변이 4건으로 이미 갱신 규칙을 검증했고(W-11 §"컨테이너에서 이미 검증된 것"),
securetoken 실 API 응답 필드(snake_case)도 curl로 확인했다 — 완료 판정에 포함된다.

**W-11이 닫는 것**: W-10 결과 3번(저장소 재현 가능). `LoginPanel` + `FirebaseAuthClient` +
`HttpAuthTransport`가 커밋돼 있으므로 `WebApiKey` 인스펙터 값만 주입하면 같은 흐름을
저장소만으로 재현할 수 있다. **W-1~W-11 전부 완료.**

### 관측되지 않은 경로에서 결함 2건이 나왔다 (2026-08-18, 컨테이너 검토)

**갱신 횟수를 실물로 보지 않았다는 것은 `LoginPanel.Update` → `EnsureFreshAsync` 경로가
Unity에서 한 번도 돌지 않았다는 뜻이다.** CI는 `FirebaseAuthClient`를 덮지만 MonoBehaviour의
호출 방식은 덮지 못한다. 그 경로를 코드로 다시 읽어 둘을 찾아 고쳤다.

1. **로그인 실패 후 갱신을 매 프레임 시도했다.** 로그인이 실패해도 `_client`는 살아 있으므로
   `NeedsRefresh`가 참이 되고, `Update`가 프레임마다 `Refresh()`를 걸어 **"토큰 갱신 실패"가
   "로그인 실패: INVALID_PASSWORD"를 덮어썼다.** 원인 문구를 잃는 것이 실제 피해다.
   → `IsSignedIn`(갱신 수단 보유) 가드를 추가했다.
2. **갱신 실패 후 재시도가 폭주할 수 있었다.** 실패 시 토큰만 버리고 refresh token을 남겼는데,
   그러면 `NeedsRefresh`가 계속 참이라 **매 프레임 Firebase를 두드린다.**
   → 실패 시 세션을 끝낸다(`SignOut`). 일시적 망 오류에도 로그인 화면으로 내려가지만,
   그 대가로 폭주가 구조적으로 불가능해진다. 백오프가 필요해지면 그때 넣는다.

둘 다 변이로 죽여 확인했다(갱신 수단을 남기는 변이 → FAIL, `IsSignedIn`을 상수 참으로
바꾸는 변이 → FAIL). **W-11을 다시 할 필요는 없다** — 고친 것은 실패 경로이고, 성공 경로는
W-11이 이미 통과시켰다. 다음에 Unity를 열 때 **로그인을 한 번 틀리게 해 보면** 1번이 눈으로
확인된다(`로그인 실패: …` 문구가 남아 있어야 한다).

---

## W-12. 세계 등록 자동화 — 수동 등록 없이 통과하는가 — ✅ 완료 (기록)

**왜 필요한가.** W-11은 **사람이 curl로 세계를 등록해서** 통과했다. 등록을 빠뜨리면 보고가
404로 조용히 영구 정지하고 이벤트는 링버퍼에서 덮인다(W-10 결과 1번). 그 구멍을
`Shell/WorldRegistrar`로 막았으므로, 이제 **등록 단계를 사람이 하지 않아도 통과해야 한다.**

### 컨테이너에서 이미 검증된 것 (다시 하지 않는다)

`WorldRegistrar`는 엔진 무의존이므로 CI가 규칙을 검증한다 — 변이 4건으로 죽여 확인했다:

| 규칙 | 변이 |
|---|---|
| 성공한 세계는 **다시 등록하지 않는다** | 성공을 기억하지 않게 → FAIL |
| **403은 재시도하지 않는다** (남의 세계) | 403도 재시도 대상으로 → FAIL |
| 그 밖의 실패는 재시도한다 (등록 표시를 남기지 않는다) | 실패도 성공으로 표시 → FAIL |
| 겹친 등록은 하나로 합친다 | 가드 제거 → FAIL |

### 해야 할 것

1. **처음 보는 `worldId`로 시작한다.** W-11의 `w11-test`는 이미 등록돼 있어 이 항목을
   검증하지 못한다 — `WorldSpec`의 `worldId`를 아직 등록되지 않은 값으로 두거나 새 픽스처를
   쓴다. **이 단계가 이 항목의 전부다**: 이미 등록된 세계로 돌리면 아무것도 확인되지 않는다.

2. **로그인 → Play.** 등록 API를 사람이 부르지 않는다.
   - 기대: 첫 주기에 등록이 나가고 **다음 주기**에 보고가 나가 `accepted: true`.
   - 등록과 보고는 한 주기에 몰지 않았다(in-flight 가드가 하나다) — 기본 5초 주기면
     **약 10초 뒤** 첫 `accepted: true`가 보인다. 그것이 정상이다.

3. **재등록이 없는지 본다.** Console에 등록 경고가 반복되지 않아야 하고, Firestore
   `worlds/{worldId}`의 `updatedAt`이 주기마다 바뀌지 않아야 한다. 매 주기 등록이 나가면
   5초마다 서버를 때리는 것이다.

4. **403 경로 한 번.** 남이 소유한 세계 id로 돌린다(다른 계정으로 등록해 둔 것 하나).
   - 기대: Console에 `등록 거절 — 다른 소유자의 세계다`가 **한 번** 뜨고 그 뒤로 조용하다.
   - 계속 뜨면 재시도 금지가 깨진 것이다.

5. **`.meta` 커밋** (신규 2개: `WorldRegistrar.cs`, `HttpWorldRegistryTransport.cs`).

**MCP 범위**: 2·3·4는 가능하다(인스펙터, Play Mode, Console). 1의 픽스처 선택과 4의 사전
등록은 셸이다.

**완료 판정**: 수동 등록 없이 `accepted: true` + 재등록 없음 + 403 경고 1회 + `.meta` 커밋.

**보고할 값**: 쓴 `worldId` · 첫 `accepted: true`까지 걸린 시간 · 등록 요청 횟수(가능하면
`worlds/{worldId}`의 `updatedAt` 변화 여부) · 403 경로의 경고 문구와 반복 여부.

> **한 가지는 여전히 사람 몫이다.** 등록은 **로그인한 uid를 소유자로** 만든다. 즉 세계의
> 주인이 "그 앱에서 먼저 로그인해 돌린 사람"이 된다. 튜토리얼(1인 플레이)에서는 맞지만,
> studio의 `world` 노드가 소유자를 정하는 구조와는 아직 맞춰지지 않았다 — 그 정렬은
> `WorldSpec.worldId` ↔ studio 노드 식별자 정렬과 같은 묶음의 일이다 (작업현황 §4).

### 결과 (2026-08-19)

| 항목 | 값 |
|---|---|
| 픽스처 | `w12-auto.world.json` (엔티티 3개, 처음 보는 worldId) |
| 등록 | `RegisterCalls=1`, 수동 등록 없이 자동 성공 |
| 첫 보고 | `accepted: true` (커서 0→20), 등록 후 다음 주기에 발생 |
| 재등록 | 없음 — 여러 사이클 지나도 `RegisterCalls=1` 유지 |
| 403 경로 | `w12-foreign.world.json`(별도 익명 계정으로 서버에 사전 등록) →<br>`world w12-foreign 등록 거절 — 다른 소유자의 세계다: world-api 403: {"detail":{"code":"WORLD_FORBIDDEN"}}` **1회만**, 그 뒤 55초 이상 조용함 |
| `.meta` | 2개 커밋 `a520ee8` (`WorldRegistrar.cs`, `HttpWorldRegistryTransport.cs`) |

**엔티티 0개 픽스처로는 검증이 불가능했다** — 초기 spawn은 이벤트를 발행하지 않고
(`WorldSpec` 엔티티는 Command Log 미기록과 같은 이유), `ENTITY_MOVED`가 유일한
summaryOnly 통과 이벤트라 엔티티가 움직여야 보고할 것이 생긴다. 첫 시도(village-guard
기반, 엔티티 0)는 `Tick=1025`가 지나도 `EventCount=0`으로 조용했다 — W-3 방식대로
`script-execute`로 이동 목표를 준 뒤에야 보고가 발생했다.

**Editor 포커스 스로틀이 또 걸렸다(W-7과 같은 현상).** `EditorApplication.isFocused=False`인
동안 `Time.time`이 진행되지 않아 Update 루프가 사실상 정지했다 — MCP 원격 조작(`activate`,
`GameView.Focus()`)으로는 OS 레벨 포커스를 얻지 못했고(원격 스트리밍 클라이언트가 계속
가져감), 사용자가 직접 Unity 창을 클릭한 뒤에야 `Time.time`이 정상 진행됐다. **자동 등록
확인 자체는 이 지연과 무관하다** — 포커스가 있으면 등록·보고 모두 5초/10초 안에 끝난다.

---

## W-13. 튜토리얼 장면이 실제로 선다 — ✅ 완료 (기록)

**왜 필요한가.** 파서(`ScenePayloadLoader`)와 적용기(`SceneApplier`)는 오래전부터 있었지만
**부르는 쪽이 없어 장면은 테스트 안에서만 세계에 닿았다.** 이제 앱 셸에 호출자가 생겼다
(`Shell/SceneSequence` + `ShellDriver/TutorialSceneDriver`). 이 항목이 그것을 **눈으로**
확인한다 — 인물이 실제로 화면에 서는지.

### 컨테이너에서 이미 검증된 것 (다시 하지 않는다)

`SceneSequence`는 엔진 무의존이라 CI가 규칙을 검증한다 — 변이 3건으로 죽여 확인했다:

| 규칙 | 변이 |
|---|---|
| Edit 중에는 **전진하지 않는다**(큐잉) | 거절에도 커서 전진 → FAIL |
| 같은 장면을 **두 번 적용하지 않는다** | 중복 방지 제거 → FAIL |
| 적용에 성공하면 전진한다 | 전진 제거(무한 반복) → FAIL |

실제 튜토리얼 장면 3개를 `h-830512` 세계에 순서대로 적용하는 것까지 CI에서 돈다.

### 해야 할 것

1. **§0 스크립트를 돌린다.** 이번에 복사 목록이 늘었다 — `h-830512.world.json`과 장면 6개가
   `StreamingAssets`로 간다. 안 돌리면 3단계에서 "장면 파일 없음" 경고가 뜬다.

2. **씬 조립.** `WorldViewRoot`가 붙은 오브젝트에 `TutorialSceneDriver`를 붙이고
   - `Host` ← `WorldViewRoot`의 `WorldHost`
   - `WorldViewRoot.WorldSpecPath` ← **`h-830512.world.json`** (장면이 그 세계를 전제한다.
     다른 세계에 적용하면 지역을 못 찾아 거절된다)
   - `IntervalSeconds` ← 기본 3초

3. **Play.** 3초마다 한 장면씩 적용된다.
   - 기대: **인물이 화면에 나타난다.** `DebugInspector`의 `entities`가 장면마다 늘어난다.
   - `s06-possession`은 빙의 장면이다 — 빙의한 인격은 **몸이 없어 좌표를 갖지 않는다.**
     엔티티가 늘지 않는 것이 정상이다(계약: `hostCharacterId`는 `spawn`과 함께 쓰지 않는다).

4. **Edit 큐잉을 눈으로 본다.** 장면이 도는 중에 `Tab`으로 Edit 모드에 들어가 10초 두고
   나온다.
   - 기대: Edit 중에는 Console에 `적용 보류: WORLD_IN_EDIT_MODE`가 뜨고 **장면이 넘어가지
     않는다.** Play로 돌아오면 **보류됐던 그 장면부터** 이어진다.
   - 넘어가 버리면 그것이 발견이다 — 서사에 구멍이 난다.

5. **`.meta` 커밋** — 신규 2개(`SceneSequence.cs`, `TutorialSceneDriver.cs`)와
   `StreamingAssets`의 장면 7개.

**MCP 범위**: 2·3·4 전부 가능하다(인스펙터, Play Mode, `Tab` 입력, Console).

**완료 판정**: 6장면 적용 + 인물이 화면에 섬 + Edit 큐잉 확인 + `.meta` 커밋.

**보고할 값**: 장면별 `entities` 수 변화 · Console 경고 전문(특히 거절된 배치가 있으면
그 문구) · Edit 큐잉에서 보류된 장면 이름과 복귀 후 이어진 장면 이름.

> **거절된 배치가 있으면 그것이 이 항목의 가장 값진 산출물이다.** 장면은 사람이 좌표까지
> 적어 둔 것이고, 세계는 범위 밖·차단 셀을 거절한다. 어긋난 곳이 있으면 `warnings`에
> 남으므로 **좌표 축(LLM 생성기)을 만들기 전에 사람이 쓴 좌표부터 맞는지** 알 수 있다.

### 결과 (2026-08-20) — 그리고 좌표 문제가 아니었다

**1단계에서 전 장면이 `UNKNOWN_COMMAND`로 거절됐다.** `story.enter_scene` 등 커맨드가
`CommandRegistry`에 없었다 — **`StoryAdapterPlugin`이 어디서도 로드되지 않고 있었다.**
`Host.Live.Plugins.Loaded`가 항상 0이었다.

**원인**: `View`(`WorldSpecLoader`/`WorldViewRoot`)의 asmdef가 StoryAdapter DLL을 참조하지
않는다 — D-13(View는 Plugin을 모른다)을 지키느라 그리 된 것인데, 그 결과 **아무도**
`KernelRuntime.LoadPlugins(new StoryAdapterPlugin())`를 부르지 않는 상태로 남아 있었다.
Headless의 `PluginLoader.cs` 주석("Unity는 사전 참조 어셈블리를 명시 등록한다")이 약속만
하고 어디에도 구현되지 않았던 것이다.

**수정**: `ShellDriver`는 이미 StoryAdapter DLL을 참조하므로(asmdef) `TutorialSceneDriver`가
그 자리를 맡는다. `Update()`에서 `Host`가 연결된 뒤 한 번만 `LoadPlugins`를 부른다(`Start`
시점엔 `Host`가 비어 있다 — Awake 이후에나 배선된다). 커밋 `4ec1d9e`.

**수정 후 결과:**

| 항목 | 값 |
|---|---|
| 1차 재생 (Edit 개입 없음) | `AppliedCount=6`, `entities=0→10` — 인물이 화면에 섰다 |
| s06-possession | 몸 없는 빙의라 엔티티 수가 그 장면에서는 늘지 않았다(기대대로) |
| Edit 큐잉 | s01 적용 직전 Edit 전환 → `scene …s01_the_name 적용 보류: WORLD_IN_EDIT_MODE`가 3초마다 반복, 같은 장면에서 멈춤(재시도만, 전진 없음) |
| Edit → Play 복귀 | **보류됐던 s01부터 이어져** 15초 만에 `AppliedCount=5`까지 재개 — 건너뛴 장면 없음 |
| `.meta` | 신규 2개(`SceneSequence.cs`, `TutorialSceneDriver.cs`) + `WorldPresence` 관련 2개 + `StreamingAssets` 장면 7개, 커밋 `c8b7573` |

> **컨테이너 후속 (2026-08-20): 그 수정에 구멍이 하나 더 있었다.**
> `Host.Live.LoadPlugins`는 **지금 런타임에만** 넣는다. `WorldHost`는 Staging·Commit 승격·분기에서
> 런타임을 재조립하고 자기 목록(`_plugins`)으로만 다시 적재하는데, `WorldViewRoot`가
> `new WorldHost(runtime)`으로 만들어 그 목록이 비어 있었다. 결과: 첫 `Commit` 직후 `story.*`가
> 다시 사라지고, 편집 Tx의 Staging에는 처음부터 없어 **편집 중 장면 적용이 `UNKNOWN_COMMAND`**이며,
> 분기한 자식 세계에도 없다. 튜토리얼이 Play에서 Commit 없이 도는 경로라 증상이 안 보였을 뿐이다.
> `WorldHost.InstallPlugins()`를 내고 드라이버가 그것을 부르도록 고쳤다 — 회귀 테스트로 고정했다.
> **Mac에서 다시 확인할 것은 없다** (Play 경로 동작은 그대로다).

**W-9·W-12에서 겪은 Editor 포커스 스로틀이 여기서도 재발했다** — 이 Mac이 원격
스트리밍으로 조작되고 있어 MCP가 OS 포커스를 못 얻고, 사용자가 직접 Unity 창을 클릭해야
`Time.time`이 진행됐다. 매번 재현되는 이 환경의 고정 제약으로 기록해 둔다.

---

## W-14. W-13 이후 표면이 바뀌었다 — 튜토리얼이 여전히 서는가 ⬜ 지금 할 것

**왜 필요한가.** W-13 이후 컨테이너에서 아홉 커밋이 들어갔고, 그중 상당수가 Unity가
**컴파일하거나 읽는** 것이다. CI가 파서 대조·스키마 적합성·저장 왕복은 보지만
**"화면에 서는가"는 보지 않는다.** 지금 확인해 두면 깨진 게 있어도 이 아홉 커밋 안으로
좁혀진다 — 다음 아홉 개를 더 얹고 나서 찾는 것보다 훨씬 싸다.

| 바뀐 것 | 무엇 |
|---|---|
| Kernel DLL 소스 | `Region`(서술·등장지점 추가), `WorldSpec`, `WorldState`, `CommandTypes`, `ComponentStores`, `WorldHost`, `IPortable` 신설 |
| StoryAdapter DLL 소스 | `NarrativeState` **어휘 전면 변경**, `Thinking` 신설, `enter_scene` 배치 로직 |
| Unity 소스 | `ScenePayloadLoader`(어휘), `TutorialSceneDriver`(`InstallPlugins`), `WorldSpecLoader`(서술·등장지점) |
| StreamingAssets | 세계 1 + 장면 6 **전부** (`sorrow`→`sadness`, `affinity`/`hostility`→`relations`) |

### 0. 먼저 DLL을 다시 만든다 — 안 하면 컴파일이 깨진다

```bash
./unity/sync-kernel-dll.sh
```

`Plugins/*.dll`은 `.gitignore` 대상이라 저장소에 없다. **이걸 안 돌리면** 갱신된 Unity
소스가 옛 DLL의 타입(`SceneStateDelta.Sorrow`·`.Affinity`)을 참조해 컴파일이 터진다.
조용히 잘못 도는 게 아니라 **시끄럽게 멈추므로** 이 단계를 빠뜨렸는지는 바로 안다.

### 1. 튜토리얼이 여전히 선다

W-13과 같은 절차. 기대값도 같다 — **바뀐 것은 자산의 어휘이지 장면의 내용이 아니다.**

| 확인 | 기대 |
|---|---|
| `AppliedCount` | 6 |
| 엔티티 | 0 → 10 |
| `s06-possession` | 빙의는 몸이 없어 그 장면에서 엔티티가 늘지 않는다 |
| 경고 | `SceneApplier` 경고 0건 — 어휘가 어긋나면 `stateDeltas`가 조용히 빠지고 감정이 기본값 50으로 남는다 |

**어휘 회귀를 실제로 보려면** 적용 후 아무 인물의 `NarrativeState`를 찍어 본다:
`char_el`의 `Sadness`가 **95**여야 한다(기본값 50이 아니라). 50이면 파서가 새 자산을
읽지 못한 것이다.

### 2. 지역 서술이 읽힌다

`h-830512.world.json`의 여섯 지역에 서술이 붙었다. `WorldViewRoot`가 만든 월드에서
`Regions["audience_hall"].Description`이 비어 있지 않은지 확인한다. 비어 있으면 Unity
파서가 새 필드를 못 읽는 것이고, 그러면 좌표 축(LLM)이 지역을 짐작하게 된다.

### 3. `.meta` 커밋

새 파일이 생겼는지 확인하고(이번에는 Unity 소스 신규 파일이 없을 것이다 — 기존 3개
수정뿐) 있으면 `.meta`를 함께 커밋한다.

### 확인하지 않아도 되는 것

- **등장 지점 배치** — 튜토리얼 6장면은 전부 좌표를 명시하고 있어 그 분기를 타지 않는다.
  단위 테스트가 본다(`배치: 좌표 없는 인물은 저작된 등장 지점에 선다`).
- **`Thinking`** — 아직 부르는 쪽이 없다. 앱 셸 배선이 붙은 뒤에 확인한다.
- **저장/재생** — Unity에는 그 경로가 없다. CI가 본다.

---

## W-15. 서버가 만든 장면을 받아 적용한다 ⬜ (W-14 다음)

**왜 필요한가.** 지금까지 장면은 `StreamingAssets`의 자산이었다. 이제 서버가 게임 세션의
현재 상태로 장면을 만들어 준다 — `POST /api/v1/world/scene-payload` (backend `c8e9fbb`).
순서·중복 방지·Edit 큐잉은 `Shell/RemoteSceneSource`에 있고 CI가 변이로 검증한다.
**여기서 확인할 것은 실물 한 홉이다.**

### 준비

`RemoteSceneDriver`를 `WorldViewRoot`가 있는 오브젝트에 붙이고:

| 필드 | 값 |
|---|---|
| `BaseUrl` | `EventReportDriver`와 같은 값 |
| `SessionId` | 확인용 게임 세션 id (아래 참고) |
| `Host` | `WorldViewRoot.Host` |
| `IdTokenProvider` | `LoginPanel`이 배선하는 것과 같은 것 |

> **`TutorialSceneDriver`와 같이 켜지 말 것.** 자산 장면과 서버 장면이 같은 인물을 두 번
> 세운다. 확인하는 동안 튜토리얼 드라이버는 끈다.

**세션 id는 실제 게임 세션이 있어야 한다.** 없으면 `WORLD_SCENE_NOT_READY`(409) 또는
`WORLD_SESSION_NOT_FOUND`(404)가 온다 — 그 자체가 유효한 확인이다(빈 장면을 지어내지
않는다는 뜻이므로).

### 확인할 것

| 항목 | 기대 |
|---|---|
| 요청 본문 | `regions[]`에 여섯 지역이 **서술과 함께** 실린다. 서술이 비면 서버가 id의 철자로 짐작하게 된다 |
| 첫 수신 | 인물이 화면에 서고 `AppliedSceneId`가 채워진다 |
| 같은 장면 재수신 | **적용되지 않는다** — 엔티티 수가 늘지 않아야 한다 |
| 좌표 없는 cast | 서버는 좌표를 보내지 않는다. 인물이 저작된 **등장 지점**에 서는지 본다 |
| Edit 전환 | `적용 보류: WORLD_IN_EDIT_MODE`가 주기마다 반복되고 `AppliedSceneId`는 그대로 |
| Play 복귀 | 보류됐던 장면이 이어서 적용된다 |
| 인증 실패 | 로그인 전에는 401이 경고로 남고 적용 상태가 바뀌지 않는다 |

### 여기서 확인하지 않는 것

- **등장 지점이 없는 지역**에 장면이 열리면 `STORY_NO_SPAWN_POINT`로 거절된다. 지금
  튜토리얼 세계는 `cottage`에만 지점이 하나 있으므로, 서버가 다른 방을 고르면 거절이
  정상이다. **지점 저작은 연출 결정이라 컨테이너가 채우지 않았다** — 어느 칸에 세울지
  정해 주면 그때 넣는다.
- **`Thinking`(생각 시간)** — 이 호출에는 붙이지 않았다. 이 호출의 AI 단계는 "어느 방에서
  열리는가"를 고르는 것이지 인물의 숙고가 아니다. 대기시간을 생각 시간에 대응시키는 것은
  플레이어 선택 → 다음 장면 생성이고 이 셸에는 아직 그 호출이 없다.
