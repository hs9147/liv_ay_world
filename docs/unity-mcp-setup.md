# Unity MCP 설치 가이드 (로컬 Mac)

> 대상: Unity **6000.3.20f1** (macOS Apple Silicon), 로컬 Claude Code
> 목적: AI 에이전트가 Unity Editor를 직접 조작·조회하게 해서, 현재의 "코드 커밋 → 사람이 Unity에서 확인 → 결과 회신" 왕복을 줄인다.
> 확인 시점: 2026-08-04 (아래 버전·경로는 이 시점 기준이며, 설치 전 각 저장소에서 재확인 권장)

---

## 0. 먼저 알아둘 두 가지

**① 이 컨테이너의 에이전트는 이 MCP에 연결할 수 없다.**
개발 세션의 MCP 서버 목록은 세션 시작 시 고정되고, 컨테이너에서 사용자의 Mac으로 들어오는 연결도 없다. Unity MCP는 **사용자 Mac의 Claude Code / Claude Desktop**이 쓰는 것이다. 즉 분업 구조는 유지되되, 사용자 쪽 확인 작업이 자동화된다.

**② 이 문서의 "Unity MCP"는 우리 프로젝트의 MCP Adapter와 무관하다.**

| | Unity MCP (이 문서) | liv_ay_world MCP Adapter |
|---|---|---|
| 목적 | AI가 **Unity Editor**를 조작 (씬·에셋·스크립트·플레이 모드) | AI Agent가 **World State**를 조작 (설계서 §7.2) |
| Tool | 수십 개 (에디터 조작) | 14개 (world.spawn, transaction.commit 등) |
| 소유 | 서드파티 또는 Unity | 본 저장소 |

이름만 같고 계층이 다르다. 둘의 경계는 §5에서 원칙으로 못박는다.

---

## 1. 선택지 비교

| | **IvanMurzak**<br>Unity-MCP | **CoplayDev**<br>unity-mcp | **Unity 공식**<br>`com.unity.ai.assistant` |
|---|---|---|---|
| 서버 구현 | **C#/.NET** (플랫폼별 바이너리) | Python | relay 바이너리 (외부 프로세스) |
| 외부 툴체인 | 없음 (CLI 설치에만 Node — OpenUPM으로 우회 가능) | **Python 3.10+ / uv** | 없음 |
| 전송 | stdio / streamableHttp | 에디터 내부 HTTP | stdio |
| Tool 수 | 70+ | 86 | 19 |
| 최신 버전 | **0.87.0 (2026-08-03)** | v10.0.0 (2026-06-30) | Unity 릴리스 주기 |
| 릴리스 빈도 | 주 단위 | 월 단위 | — |
| 라이선스 | Apache 2.0 | MIT | Unity |
| 연결 승인 게이트 | auth mode `none`/`oauth`/`token` | 없음 | **있음** (Pending Connections) |
| 런타임(빌드된 게임) | 가능 | 불가 | 불가 |
| 커스텀 Tool | `[AiToolType]`/`[AiTool]` | 불가 | 불가 |

> **Tool 수치는 비교 가능한 숫자가 아니다.** 셋 다 각자 다른 기준으로 센 값(벤더 자체 집계 포함)이므로 "대략의 폭"으로만 읽는다.

**권장: IvanMurzak/Unity-MCP.**

판단 근거는 두 가지다.

1. **relay 좀비 문제와 Python 의존성을 동시에 피한다.** Unity 공식은 relay 바이너리가 에디터 종료 후에도 살아남아 `Library/` 하위 파일에 락을 거는 사례가 보고된다 — 우리는 `sync-kernel-dll.sh` → 재임포트를 반복하므로 이 마찰이 잦다. CoplayDev는 에디터 내부 HTTP 서버라 이 문제가 없지만 대신 Python 툴체인을 얹어야 한다. IvanMurzak은 서버가 C#/.NET 바이너리라 양쪽 비용을 모두 내지 않는다.
2. **유지보수가 가장 활발하다.** 0.85.0 → 0.87.0이 15일이다.

**남는 리스크는 세 가지다.** ① 1.0 이전 버전대 — 태그 고정으로 완화한다(§2.1). ② 사실상 단일 메인테이너 — 프로젝트가 멈추면 §3의 대안으로 이동해야 한다. ①②는 빌드 파이프라인에 영향을 주지 않는 로컬 편의 도구이므로 감수 가능한 수준으로 본다. ③ **에디터가 기본으로 내주는 설정이 벤더 클라우드(`ai-game.dev`) 경유일 수 있다** — 반드시 로컬 모드로 바꿔서 붙인다(§2.4). 이건 설정으로 해소되는 문제이지 구현의 결함은 아니다.

**연결 승인 게이트를 중요하게 본다면 Unity 공식(§3.1)이 답이다.** 어떤 클라이언트가 에디터를 조작할 수 있는지 사용자가 명시적으로 통제하는 구현은 셋 중 공식뿐이다. 그 경우 위 relay 락 문제를 감수한다.

---

## 2. IvanMurzak/Unity-MCP 설치

### 2.1 사전 확인

- **프로젝트 경로 전체에 공백이 없어야 한다.** 저장소 이름(`liv_ay_world/unity/LivAyWorld2D`)에는 없지만, 클론 위치 상위 경로(`~/Documents/My Projects/...` 같은)에 공백이 있으면 서버가 뜨지 않는다.
- 버전은 **태그로 고정**한다. 주 단위로 릴리스되므로 `main`을 따라가면 에디터를 열 때마다 도구 목록이 바뀐다.

### 2.2 패키지 설치

OpenUPM 경로를 권장한다 (Node 불필요):

```bash
cd unity/LivAyWorld2D
openupm add com.ivanmurzak.unity.mcp
```

설치 후 `Packages/manifest.json`에서 버전을 확인하고 고정한다.

> **이 저장소의 결정 (2026-08-02)**: `Packages/manifest.json`에 `com.ivanmurzak.unity.mcp: 0.87.0`으로 **버전을 고정해 커밋**한다. 반면 플러그인이 자동 설치하는 NuGet 의존성(`Assets/Plugins/NuGet/`, 18MB — Roslyn 포함)은 **gitignore 대상**이다. manifest의 고정 버전으로 재설치하면 동일하게 복원되므로 저장소에 담을 이유가 없다.
>
> 즉 **새로 클론한 뒤 Unity로 프로젝트를 열면 NuGet DLL이 자동 복원된다.** 복원 전에는 컴파일 오류가 날 수 있으니 Package Manager가 설치를 마칠 때까지 기다린다.

대안: 릴리스 페이지의 `.unitypackage`를 내려받아 임포트하거나, CLI를 쓴다.

```bash
npm install -g unity-mcp-cli
unity-mcp-cli install-plugin ./unity/LivAyWorld2D
```

### 2.3 서버 확인

Unity Editor에서 **Window ▸ AI Game Developer**.

이 창에서 서버 상태와 클라이언트 연결용 원본 JSON을 보여준다. 서버 바이너리는 프로젝트의 `Library/mcp-server/<플랫폼>/` 아래에 생성된다 — macOS Apple Silicon은 `osx-arm64`다.

> `Library/`는 Unity가 재생성하는 캐시 디렉터리이자 gitignore 대상이다. **Library를 지우면 서버 바이너리도 사라지므로 재설정이 필요하다.** 경로를 손으로 적기 전에 위 창이 표시하는 실제 경로를 그대로 복사하는 것이 안전하다.

### 2.4 Claude Code 연결 — **호스트가 `localhost`인지 확인한다**

에디터가 내주는 JSON은 두 모드 모두 `type: "http"` 에 `/p/<프로젝트ID>` 경로를 쓴다. **차이는 호스트 하나뿐이다.**

```json
// 로컬 (권장) — 연결이 이 머신 밖으로 나가지 않는다
{ "mcpServers": { "ai-game-developer": {
  "type": "http", "url": "http://localhost:<port>/p/<프로젝트ID>" } } }

// 클라우드 중계 (권장하지 않음)
{ "mcpServers": { "ai-game-developer": {
  "type": "http", "url": "https://ai-game.dev/mcp/p/<프로젝트ID>" } } }
```

**포트는 프로젝트마다 배정된다** (8080 고정이 아니다). 창이 표시하는 값을 그대로 쓰고 손으로 적지 않는다.

**클라우드 중계를 쓰지 않는 이유.** Unity 플러그인과 Claude Code가 각각 `ai-game.dev`로 아웃바운드 연결하고 서비스가 둘을 중계하는 구조로 보인다. MCP Tool이 읽고 쓰는 대상(씬 구성, 스크립트 소스, Console 로그)이 제3자 서버를 경유한다는 뜻이다. 게다가 **저장소 자체 문서(wiki Configuration, docs/mcp-server.md)는 로컬 3종만 기술하며 이 모드를 설명하지 않는다** — 데이터 취급 범위를 문서로 확인할 수 없다. 우리 용도는 parity 로그 회수·컴파일 오류 회수·Play 확인이라 전부 로컬에서 끝나므로 중계가 주는 이득도 없다.

> **프로젝트 ID를 커밋하지 않는다.** 같은 ID가 클라우드 URL에도 그대로 쓰이므로, 로컬 설정만 쓰더라도 ID가 노출되면 `ai-game.dev` 측 엔드포인트가 함께 드러난다. 문서·커밋 메시지·PR 본문 어디에도 넣지 않는다. 노출되었다면 재페어링해 새 ID를 발급받는다.
>
> 플러그인은 이 설정을 `.mcp.json`에 쓴다 — **버전에 따라 위치가 바뀐다** (0.86은 `Packages/`, 0.87은 프로젝트 루트). 두 경로 모두 **gitignore 대상**이다. 업그레이드 후 이 파일이 `git status`에 새로 뜨면 커밋하지 말고 무시 규칙을 확인한다.

**나머지 확인 사항**

- 로컬 HTTP 서버에는 기본적으로 인증이 없다(`--authorization none`). **같은 머신의 다른 프로세스가 에디터를 조작할 수 있다**는 뜻이므로, 신뢰할 수 없는 프로그램을 돌리는 머신에서는 `--token`을 건다.
- 현재 모드는 `UserSettings/AI-Game-Developer-Config.json`에서 확인한다.
- `ai-game.dev` OAuth 로그인은 클라우드 기능용이며 **로컬 사용에 필요 없다.** 자격증명은 `~/.ai-game-dev/credentials.json`에 저장된다.
- stdio를 선호한다면 바이너리를 직접 등록하는 경로도 있다 — 다만 위 HTTP 설정이 플러그인이 실제로 생성하는 형태다.

  ```bash
  claude mcp add ai-game-developer --scope user -- \
    <unityProjectPath>/Library/mcp-server/osx-arm64/gamedev-mcp-server \
    --port <port> --client-transport stdio
  ```

### 2.5 동작 확인

Unity를 켜 둔 상태에서 로컬 Claude Code에 이렇게 물어본다:

```
Unity에서 현재 열린 씬 이름과 루트 GameObject 목록을 알려줘
```

`LivAyWorldDemo` 씬과 `Main Camera` / `Grid` / `WorldViewRoot`가 나오면 연결된 것이다.

---

## 3. 대안

### 3.1 Unity 공식 (`com.unity.ai.assistant`)

연결 승인 게이트가 필요할 때. Unity 6(6000.0)+ 요구이므로 6000.3.20f1은 지원 범위 안이다.

1. **Window → Package Manager → Unity Registry** → `AI Assistant` 설치
2. **Edit → Project Settings → AI → Unity MCP Server** — Unity Bridge가 **Running**(초록)인지, 포트(기본 8080)가 충돌하지 않는지 확인
3. relay 바이너리는 첫 실행 시 `~/.unity/relay/`에 자동 설치된다. 수동 등록:

```bash
claude mcp add unity --scope user -- \
  ~/.unity/relay/relay_mac_arm64.app/Contents/MacOS/relay_mac_arm64 --mcp
```

`--mcp` 플래그는 **필수**다(relay에 다른 동작 모드가 있다). Intel Mac이면 `relay_mac_x64`.

4. **Project Settings → AI → Unity MCP Server → Pending Connections**에서 클라이언트를 확인하고 **Allow**. 거부는 Revoke Access.

**주의**: 에디터를 닫은 뒤 relay 프로세스가 남아 `Library/`에 락을 거는 사례가 있다. 프로젝트가 열리지 않으면 `pkill -f relay_mac_arm64`로 확인한다.

### 3.2 CoplayDev/unity-mcp

Tool 폭이 가장 넓고 Roslyn 기반 스크립트 검증을 포함한다. Python 툴체인을 이미 쓰고 있다면 비용이 낮다.

```bash
brew install uv    # Python 3.10+ / uv 필요
```

Unity Package Manager → Add package from git URL:

```
https://github.com/CoplayDev/unity-mcp.git?path=/MCPForUnity#v10.0.0
```

(또는 `openupm add com.coplaydev.unity-mcp`) → **Window → MCP for Unity → Configure All Detected Clients**

**주의**: CoplayDev issue #557 — Unity 공식 AI Assistant 패키지와 함께 설치하면 DLL 참조가 충돌한다. **§3.1과 병행하지 않는다.**

---

## 4. 이 프로젝트에서 실제로 유용한 용도

현재 왕복 구조에서 사용자 쪽 부담을 줄이는 지점:

| 작업 | 지금 | Unity MCP 도입 후 |
|---|---|---|
| `docs/unity-local-setup.md` §3의 5개 확인 항목 | 수동 실행·육안 확인 | Claude Code가 Play 진입, Console 로그 확인, 결과 요약 |
| 컴파일 오류 회신 | 오류 복사 → 세션에 붙여넣기 | 로컬 Claude Code가 Console을 직접 읽음 |
| parity 대조 (§3.1) | 메뉴 실행 → 해시 복사 | 메뉴 실행·로그 추출 자동화 |
| V-1~V-5 프로파일링 | 수동 | 부분 자동화 (Profiler 접근 범위에 따라) |

**한계**: 프레임률·GC 같은 성능 지표는 Profiler를 열어 사람이 보는 편이 여전히 정확하다. MCP는 "실행하고 로그 읽기"까지를 자동화한다고 보는 게 현실적이다.

---

## 5. 원칙과 주의

### 5.1 Unity MCP로 World State를 조작하지 않는다 (D-06 / D-13)

IvanMurzak 구현은 `[AiToolType]`/`[AiTool]` 어트리뷰트로 **임의의 C# 메서드를 Tool로 노출**할 수 있고, 빌드된 게임 런타임에서도 동작한다. 우리 Unity View는 `LivAy.World.Kernel.dll`을 임베드하므로 커널 API를 한 줄로 AI에게 열 수 있다 — **기술적으로 가능하지만 하지 않는다.**

- World State에 대한 정당한 AI 쓰기 경로는 **MCP Adapter 14종 하나뿐**이며, `TX_REQUIRED` 게이트가 여기에 걸려 있다 (D-06).
- View는 **단방향 수신자**다 (D-13, 설계서 §9.1). View 계층에 쓰기 경로가 생기면 Transaction·Validation·StateHash 대조를 모두 우회한다.

즉 Unity MCP의 용도는 **에디터 조작 한정**이다. 커스텀 Tool과 런타임 지원은 이 프로젝트에서 사용하지 않는 기능으로 둔다.

### 5.2 그 밖의 주의

- **에디터 조작 권한은 강력하다.** 스크립트 편집·에셋 삭제·씬 변경이 가능하므로, 작업 전 커밋 상태를 깨끗이 유지한다. 승인 게이트가 없는 구현(§2, §3.2)은 특히 그렇다.
- **연결이 로컬에서 끝나는지 확인한다.** MCP Tool이 읽는 범위는 씬·스크립트 소스·Console 로그 전부다. 클라우드 중계 모드면 이것이 제3자 서버를 지나간다 — §2.4 참고.
- **프로젝트 ID·토큰을 커밋하지 않는다.** `/p/<프로젝트ID>`의 ID는 로컬 URL과 클라우드 URL에 동일하게 쓰인다. 저장소에 들어가면 안 된다.
- **CI에는 넣지 않는다.** `ci.sh`는 Unity 없이 도는 것이 설계 의도다(`tools/unity-compile-check`). MCP는 로컬 개발 편의 도구이지 빌드 파이프라인 구성요소가 아니다.
- **버전 고정.** 어느 구현이든 `#main`을 따라가지 말고 태그로 고정한다.
- **두 개를 동시에 설치하지 않는다.** §3.2의 DLL 충돌 외에도 포트·클라이언트 설정이 겹친다.

---

## 참고

- [IvanMurzak/Unity-MCP (GitHub)](https://github.com/IvanMurzak/Unity-MCP) · [릴리스](https://github.com/IvanMurzak/Unity-MCP/releases)
- [CoplayDev/unity-mcp (GitHub)](https://github.com/CoplayDev/unity-mcp) · [OpenUPM](https://openupm.com/packages/com.coplaydev.unity-mcp/)
- [Get started with Unity MCP — Unity Assistant 문서](https://docs.unity3d.com/Packages/com.unity.ai.assistant@2.16/manual/integration/unity-mcp-get-started.html)
- [AI client integration with Unity (MCP) — Unity Assistant 문서](https://docs.unity3d.com/Packages/com.unity.ai.assistant@2.7/manual/integration/unity-mcp-overview.html)
- [Unity MCP Server: Connect Claude Code, Cursor, and other AI Agents (Unity Blog)](https://unity.com/blog/unity-ai-mcp-how-to-get-started)
- [Comparing Coplay and Unity MCP (Coplay 블로그 — Tool 수 출처)](https://coplay.dev/blog/comparing-coplay-and-unity-mcp)
