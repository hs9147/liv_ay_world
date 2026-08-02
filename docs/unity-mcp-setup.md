# Unity MCP 설치 가이드 (로컬 Mac)

> 대상: Unity **6000.3.20f1** (macOS Apple Silicon), 로컬 Claude Code
> 목적: AI 에이전트가 Unity Editor를 직접 조작·조회하게 해서, 현재의 "코드 커밋 → 사람이 Unity에서 확인 → 결과 회신" 왕복을 줄인다.
> 확인 시점: 2026-08-02 (아래 버전·경로는 이 시점 기준이며, 설치 전 각 저장소에서 재확인 권장)

---

## 0. 먼저 알아둘 두 가지

**① 이 컨테이너의 에이전트는 이 MCP에 연결할 수 없다.**
개발 세션의 MCP 서버 목록은 세션 시작 시 고정되고, 컨테이너에서 사용자의 Mac으로 들어오는 연결도 없다. Unity MCP는 **사용자 Mac의 Claude Code / Claude Desktop**이 쓰는 것이다. 즉 분업 구조는 유지되되, 사용자 쪽 확인 작업이 자동화된다.

**② 이 문서의 "Unity MCP"는 우리 프로젝트의 MCP Adapter와 무관하다.**

| | Unity MCP (이 문서) | liv_ay_world MCP Adapter |
|---|---|---|
| 목적 | AI가 **Unity Editor**를 조작 (씬·에셋·스크립트·플레이 모드) | AI Agent가 **World State**를 조작 (설계서 §7.2) |
| Tool | 47개 내외 (에디터 조작) | 14개 (world.spawn, transaction.commit 등) |
| 소유 | 서드파티 또는 Unity | 본 저장소 |

이름만 같고 계층이 다르다. 둘 다 설치해도 충돌하지 않는다.

---

## 1. 선택지 비교

| | **A. Unity 공식** (`com.unity.ai.assistant`) | **B. CoplayDev/unity-mcp** |
|---|---|---|
| Unity 요구 | Unity 6 (6000.0)+ → **6000.3.20f1 충족** | 2021.3 LTS ~ 6.x |
| 외부 의존성 | 없음 (relay 바이너리 자동 설치) | **Python 3.10+ / uv 필요** |
| 연결 승인 | Project Settings에서 클라이언트별 **명시 승인** | 자동 구성 |
| Tool 수 | 에디터 기본 조작 | 47개 (더 넓음) |
| 유지보수 | Unity 1st-party | 서드파티 (v10.0.0, 2026-06-30) |

**권장: A (Unity 공식).** 6.3을 쓰고 있어 지원 범위 안이고, Python 툴체인을 추가로 얹지 않아도 되며, 연결 승인 단계가 있어 에디터를 무단 조작당할 위험이 낮다. Tool이 부족하다고 느껴지면 그때 B를 병행한다.

---

## 2. A안 — Unity 공식 MCP 설치

### 2.1 패키지 설치

Unity Editor에서 **Window → Package Manager → Unity Registry** → `AI Assistant` (`com.unity.ai.assistant`) 설치.

> 이 프로젝트(`unity/LivAyWorld2D`)에 넣을지, 별도 프로젝트에만 넣을지는 선택이다. 우리 저장소의 `Packages/manifest.json`에 추가하면 팀 전체가 같은 구성을 갖게 되지만, MCP가 필요 없는 CI 환경에도 딸려간다. **개인 도구로 쓸 거라면 manifest에 커밋하지 않는 편을 권한다.**

### 2.2 브리지 확인

**Edit → Project Settings → AI → Unity MCP Server**

- **Unity Bridge**가 **Running**(초록)인지 확인. 에디터 로드 시 자동 시작된다.
- 포트 기본값은 **8080**. 다른 서비스와 충돌하면 여기서 8090 등으로 변경한다.

relay 바이너리는 에디터가 처음 뜰 때 `~/.unity/relay/`에 자동 설치된다.

### 2.3 Claude Code 연결

에디터에서 자동 구성을 제공하지만, 수동으로 붙이려면 relay 바이너리를 stdio MCP 서버로 등록한다. **macOS Apple Silicon 경로**:

```
~/.unity/relay/relay_mac_arm64.app/Contents/MacOS/relay_mac_arm64
```

JSON 설정 형식 (Unity 문서에 제시된 형태):

```json
{
  "mcpServers": {
    "unity-mcp": {
      "command": "~/.unity/relay/relay_mac_arm64.app/Contents/MacOS/relay_mac_arm64",
      "args": ["--mcp"]
    }
  }
}
```

Claude Code CLI로 등록한다면 (위 설정과 동등한 형태):

```bash
claude mcp add unity --scope user -- \
  ~/.unity/relay/relay_mac_arm64.app/Contents/MacOS/relay_mac_arm64 --mcp
```

- `--mcp` 플래그는 **필수**다. relay에는 다른 동작 모드가 있고, 이 플래그가 MCP 서버 모드를 지정한다.
- Intel Mac이라면 `relay_mac_x64.app/Contents/MacOS/relay_mac_x64`.

### 2.4 연결 승인

Claude Code가 처음 붙으면 Unity가 자동으로 허용하지 않는다.

**Edit → Project Settings → AI → Unity MCP Server → Pending Connections**에서 클라이언트 정보를 확인하고 **Allow**를 누른다. (거부하려면 Revoke Access.)

이 승인 단계가 있는 것이 공식 구현을 권하는 이유 중 하나다 — 어떤 클라이언트가 에디터를 조작할 수 있는지 사용자가 통제한다.

### 2.5 동작 확인

Unity를 켜 둔 상태에서 로컬 Claude Code에 이렇게 물어본다:

```
Unity에서 현재 열린 씬 이름과 루트 GameObject 목록을 알려줘
```

`LivAyWorldDemo` 씬과 `Main Camera` / `Grid` / `WorldViewRoot`가 나오면 연결된 것이다.

---

## 3. B안 — CoplayDev/unity-mcp (대안)

Tool이 더 필요하거나 공식 구현이 맞지 않을 때.

```
# 1) 사전 준비: Python 3.10+ 와 uv
brew install uv

# 2) Unity Package Manager → Add package from git URL
https://github.com/CoplayDev/unity-mcp.git?path=/MCPForUnity#v10.0.0
#   (또는) openupm add com.coplaydev.unity-mcp

# 3) 클라이언트 자동 구성
#    Window → MCP for Unity → Configure All Detected Clients
```

`#main` 대신 **`#v10.0.0`처럼 태그로 고정**하는 것을 권한다 — main을 따라가면 에디터를 열 때마다 도구가 바뀔 수 있다.

---

## 4. 이 프로젝트에서 실제로 유용한 용도

현재 왕복 구조에서 사용자 쪽 부담을 줄이는 지점:

| 작업 | 지금 | Unity MCP 도입 후 |
|---|---|---|
| `docs/unity-local-setup.md` §3의 5개 확인 항목 | 수동 실행·육안 확인 | Claude Code가 Play 진입, Console 로그 확인, 결과 요약 |
| 컴파일 오류 회신 | 오류 복사 → 세션에 붙여넣기 | 로컬 Claude Code가 Console을 직접 읽음 |
| parity 대조 | 메뉴 실행 → 해시 복사 | 메뉴 실행·로그 추출 자동화 |
| V-1~V-5 프로파일링 | 수동 | 부분 자동화 (Profiler 접근 범위에 따라) |

**한계**: 프레임률·GC 같은 성능 지표는 Profiler를 열어 사람이 보는 편이 여전히 정확하다. MCP는 "실행하고 로그 읽기"까지를 자동화한다고 보는 게 현실적이다.

---

## 5. 주의

- **에디터 조작 권한은 강력하다.** 스크립트 편집·에셋 삭제·씬 변경이 가능하므로, 신뢰하는 클라이언트만 승인하고 작업 전 커밋 상태를 깨끗이 유지한다.
- **CI에는 넣지 않는다.** 우리 `ci.sh`는 Unity 없이 도는 것이 설계 의도다(`tools/unity-compile-check`). MCP는 로컬 개발 편의 도구이지 빌드 파이프라인 구성요소가 아니다.
- **버전 고정.** Unity 패키지든 서드파티든 `#main`을 따라가지 말고 태그로 고정한다.

---

## 참고

- [CoplayDev/unity-mcp (GitHub)](https://github.com/CoplayDev/unity-mcp)
- [Get started with Unity MCP — Unity Assistant 문서](https://docs.unity3d.com/Packages/com.unity.ai.assistant@2.16/manual/integration/unity-mcp-get-started.html)
- [AI client integration with Unity (MCP) — Unity Assistant 문서](https://docs.unity3d.com/Packages/com.unity.ai.assistant@2.7/manual/integration/unity-mcp-overview.html)
- [Unity MCP Server: Connect Claude Code, Cursor, and other AI Agents (Unity Blog)](https://unity.com/blog/unity-ai-mcp-how-to-get-started)
- [CoderGamester/mcp-unity (또 다른 서드파티 구현)](https://github.com/codergamester/mcp-unity)
