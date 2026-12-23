# 개체 에이전트 실행과 구현 현황

2026-11-06. [전체 설계](개체별_에이전트_구조설계_v1.0.md)의 E1/E2를 실행 가능한 코드로 연결했다. 개체마다 상태·목표·정책·제어권을 두고, 공유 Runtime이 판단을 예약하며 Kernel이 행동을 검증한다. 외부 LLM 없이 실행한다.

경비원·주민·문은 [생성한 3D 모델과 프리팹](entity-models-3d.md)으로 표시한다. 모델 3개와 실제 문짝 개폐·클릭 선택을 Unity Play에서 추가 검증했다.

## 실행

.NET 10 SDK가 필요하다.

```bash
# 경비원 순찰, 주민의 통행 요청, 문의 허가, 주민의 목적지 도착
dotnet run --project tools/entity-agent-demo -c Release

# 문이 거절하고 주민이 재시도하며 경비원이 경보에 반응하는 경로
dotnet run --project tools/entity-agent-demo -c Release -- \
  --deny-passage --out artifacts/entity-agent-denied

# 1,000개체의 공유 실행·스케줄과 재생 확인
dotnet run --project tools/entity-agent-demo -c Release -- \
  --agents 1000 --ticks 60 --out artifacts/entity-agent-1000

# 전체 회귀·성능 게이트·두 가지 자율 데모
./ci.sh
```

데모는 기본 60 Tick을 실행하고 초기 Snapshot, 실행 로그, 매 Tick의 StateHash를 출력 경로에 저장한다. Runtime을 다시 실행하지 않고 로그만 재생하여 `replay: MATCH checkpoints=60`을 확인한다. 실행 파일은 생성한 Plugin/정책 조합과 같은 `agent` Plugin으로 재생한다.

## 현재 동작

- 경비원·주민·문은 서로 다른 목표와 판단 상태를 가진다. 주민의 요청을 문이 직접 수락/거절하며, 거절한 사건을 감지한 경비원이 반응한다.
- `EntityAgentRuntime`이 호스트의 Tick 준비 경계에서 판단한다. 기본 상한은 등록·판단을 합쳐 128건/Tick이다. 카메라·벽시계는 정책에 사용하지 않는다.
- 정책은 복사된 자기 상태, 최대 64개의 범위 내 공개 개체 정보, 배송된 자기 메시지만 받는다. 다른 개체의 목표·기억은 노출하지 않는다.
- 새로 생긴 일반 Entity도 `agent.register` 명령으로 개별 정체성을 얻는다. 정책을 저작하지 않은 개체는 `dormant`로 시작한다. 배경 이미지·타일을 자동 Entity로 만들지는 않는다.
- 초기 역할·목적지·상대는 `AgentVillageScenario`에서 저작한다. 일반 세계에서는 신뢰된 호스트가 `AgentRegistration`으로 프로필을 지정할 수 있다. 인물의 장기 CharacterId와 몸체 수명 연결은 후속 범위다.
- `Wait / MoveTo / SendMessage / Interact`를 지원한다. 현재 Interact는 문이 배송된 통행 요청에 응답하는 동작이다. 문은 8 Tick의 단일 사용 예약을 관리하며, 메시지는 다음 Tick부터 받을 수 있고 수신함은 32건으로 제한한다.
- 문은 이 데모에서 논리적 통행 허가를 관리한다. 물리적 타일 개폐·개체 간 배타 점유·장애물 우회 경로 실행까지 구현한 것은 아니다.

목표·행동·권한·최근 판단 이유·관측 revision은 `AgentState`, 메시지는 `AgentInbox`에 저장한다. 전체 설계의 다중 목표 점수화와 32건 사건 기억은 아직 적용하지 않았다. 정책 주입용 `SetPolicy`를 쓰는 호스트는 복원 시 같은 정책을 다시 조립해야 한다. 기본 데모는 버전이 고정된 `rules/1` 정책을 사용한다.

## 권한과 제어권

`EntityActionPort`는 호스트·epoch·몸체·논리 ID에 결합된다. 입력을 복사하고 사전 검증한 뒤 다음 Tick으로 제출한다. CommandBus는 실행 직전에 Source/Scope, 몸체 세대, 허용 명령, 정책·판단 revision, 제어권, 유효기간과 현재 대상을 다시 검사한다.

개체 Agent는 일반 Core 편집 명령을 실행할 수 없다. 기존 세계 편집 AiAgent의 `TX_REQUIRED` 제약도 유지한다. 같은 판단의 재전송은 상태를 중복 적용하지 않고, 다른 내용을 같은 ID로 보내면 거절한다. 수락된 개체 payload는 로그용 사본으로 남긴다.

사용자는 `agent.transfer_control`로 자기 이름의 기한 있는 `player` lease를 얻은 뒤 개체를 이동시킨다. 다른 소유자의 몸체와 활성 Story lease의 탈취는 거절한다. 자율 제안은 Controller/ControlRevision을 재검사하므로, 입력 제출 후 사용자가 제어권을 얻었어도 옛 제안은 실행되지 않는다. lease가 끝나면 자율 제어로 복귀한다.

Scope를 만드는 API는 신뢰된 같은 프로세스 호스트용이다. 외부 HTTP/MCP 입력에서 Scope를 역직렬화하는 엔드포인트는 추가하지 않았다.

## 저장·재생과 관측

Command Log v2에 `phase`와 `ordinal`을 추가했다. 큐 입력은 PreSystems, 직접 적용은 PostSystems로 기록하고 같은 단계에서 재생한다. 구형 로그는 기존 PostSystems 규칙으로 읽는다. 알 수 없는 버전·단계는 거절한다. 재생 중 수락된 명령이 거절되면 실패로 보고한다.

Staging 로그를 Live로 승계할 때 실행 순번을 정렬하고 부모 로그를 변형하지 않는다. 같은 저장 위치에 짧은 실행을 다시 기록하면 예전 뒷 세그먼트를 제거하여 잘못 섞여 재생되지 않게 한다.

EventBus의 `Published`는 payload 완성 뒤 링버퍼 덮어쓰기 전에 동기 전달한다. 관측자는 값을 복사하고 재사용 이벤트를 보관하면 안 된다. 관측자 실패는 `ObserverFailures`로 집계하며 다른 관측자와 명령 기록을 중단하지 않는다. 관측 중 재귀 발행은 금지한다. 현재 기본 정책은 공간 Projection과 AgentInbox를 사용하며 이벤트 링버퍼를 판단의 원본으로 사용하지 않는다.

## Unity 연결

```bash
./unity/sync-kernel-dll.sh
```

Unity에서 **LivAy → Create Entity Agent Demo**를 실행하고 Play한다. 기존 씬과 별도인 `LivAyEntityAgents.unity`가 만들어진다. ShellDriver가 Runtime을 연결하고, 화면에 개체별 제어권·목표·행동·이유를 표시한다. 우클릭 이동은 먼저 30 Tick의 사용자 제어권을 요청한다. 문이 거절하는 경로는 Play 전 `EntityAgentDriver.AllowPassage`를 끈다.

일반 씬에서도 WorldViewRoot가 있는 오브젝트에 EntityAgentDriver를 붙일 수 있다. `DemoVillage`를 켜면 로컬 시연 세계로 교체하므로 원격 장면 Driver와 함께 사용하지 않는다. WorldViewRoot는 Plugin 타입을 참조하지 않으며 조립은 ShellDriver가 담당한다. RemoteSceneDriver는 Plugin 전체 개수가 아니라 Story ID를 확인하여 설치한다.

Unity 6000.3.20f1의 **실제 Editor Play**에서도 검증했다. `EntityAgentVerification.Run`이 생성된 씬의 ShellDriver·Runtime·View를 실행하고, 60 Tick에서 Headless 체크포인트와 비교한다. 두 해시는 `f0dc7547d9452567`으로 일치했고, 주민 도착·문 허가·경비원 순찰과 화면의 3개 Entity를 확인했다. 카메라 렌더도 PNG로 저장해 실제 내용을 확인했다.

재현 명령(위 Headless 기본 데모와 DLL 동기화 후, 해당 프로젝트가 다른 Editor에 열려 있지 않을 때):

```bash
Unity -batchmode -projectPath "$PWD/unity/LivAyWorld2D" \
  -executeMethod LivAy.World.View.Unity2D.EditorTools.EntityAgentVerification.Run \
  -logFile /tmp/livay-entity-unity.log
```

검증기가 종료 코드를 반환하므로 `-quit`를 추가하지 않는다. 결과는 `artifacts/entity-agent-unity/result.json`, `tick-60.png`에 기록된다. 검증 구간의 런타임 오류는 0건이었다. Editor 시작 단계에는 기존 MCP 패키지의 연결 거절 로그가 있었으므로 전체 시작 로그가 깨끗했다는 의미는 아니다. IL2CPP 빌드·실시간 프레임률·GC 프로파일은 아직 검증하지 않았다.

## 검증과 남은 범위

전체 CI는 기존 편집 Agent·슬라이스·저장/재생·커널 성능 게이트와 자율 데모를 검사한다. 신규 검증에는 권한 위조, 입력 후 제어권 변경, epoch/세대/유효기간, 중복 ID, 잘못된 정책 출력과 예외의 격리, 수신함 한도, 예약 경합, 복원 후 연속 실행, Pre/Post 혼합 재생, 1,024건을 넘는 사건 관측, 스키마 대조가 포함된다.

1,000개체의 60 Tick 저장·재생도 별도로 측정했다. 성능 값은 해당 실행 환경의 참고 측정이며, 기존 K-1/K-10 게이트와 다른 **Host + 공유 Runtime 전체 비용**이다. 마지막 수치는 아래 실행 기록을 따른다. 전체 판단 경로는 아직 큰 객체 할당이 있어 설계상의 정상 상태 할당 목표를 달성하지 못했다. 현재 코드는 E1/E2 수직 슬라이스로 사용하고, 1,000개체 제품 성능 충족으로 선언하지 않는다.

실행 기록(2026-11-06, 현재 개발 머신, cold start 포함·해시/저장 제외):

| 실행 | 확인 결과 |
|---|---|
| 전체 CI | 테스트 83개, 기존 커널 성능 게이트, 편집 Agent, 두 자율 데모 통과 |
| 허가 데모 | 60 Tick, 39개 명령, 매 Tick 재생 일치, 정책 실패 0건 |
| 거절 데모 | 60 Tick, 41개 명령, 매 Tick 재생 일치, 정책 실패 0건 |
| 1,000개체 | 60 Tick, 7,680개 명령, 매 Tick 재생 일치. Host+Runtime p50 3.773ms / p95 7.184ms, 평균 할당 1,211,722 B/Tick |
| 실제 Unity Play | Headless와 60 Tick 해시 일치, 3개 Entity 투영, 카메라 렌더 확인 |

후속 범위는 관측/판단 버퍼 재사용과 할당 최적화, Story CharacterId/charLinks/빙의·재배치 제어권 연결, 장기 기억과 복합 목표, Unity 성능·IL2CPP 검증이다. 외부 판단 provider와 backend API·인증·비용 계약도 아직 연결하지 않았다.
