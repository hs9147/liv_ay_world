# 마을 주민과 개별 객체 속성

2026-11-07. 신규 주민 16명을 생성했다. 기존 경비원 윤철·여행 상인 소율을 포함해
인물 18명, 통행문 1개, 건물 12채, 나무 24그루, 연못·밭 각 1개로 총 57개 객체다.
모든 객체가 고유 ID와 저장 가능한 프로필을 가진다.

## Liv-Ay 참조

`liv_ay_backend/app/models/content.py`의 `CharacterStatic`, `CharacterBehavioral`,
`CharacterRelationship`을 참고했다. 실제 운영 인물을 가져온 것이 아니라 로컬에서
새로 저작한 주민이며 출처는 `local-authored/livay-model-reference`로 구분한다.

| 구분 | 적용 속성 |
|---|---|
| `static` | 이름, 소개, 나이, 성별, 종족, 직업, 성격, 말투, 외모, 특기 |
| `behavioral` | 배경, 목표, 계획, 할 일, 가치관, 제한, 욕망, 능력, 트라우마 |
| 서사 상태 | 기존 Story `NarrativeState`의 기쁨·분노·슬픔·즐거움, 상대별 호의·적대·신뢰·두려움 |
| 생활 | 거처 ID, 일터 좌표, 일과 주기·위상, 판단 주기, 감지 범위, 이동 속도 |
| 사물 | 이름, 종류, 소유 ID, 용도, 재질, 상태, 정원, 선택 범위 |

감정·관계는 기존 Story 컴포넌트를 사용하며 별도 사본을 추가하지 않는다.
`static.secret`, `static.hidden`, `static.forbidden`은 저장할 수 있어도 공개 View와
속성 패널, 내보내기에서는 제외한다. 비공개 필드는 이번 생성 데이터에 채우지 않았다.
사물의 소유 ID는 이 마을의 저작 정보이며 인증·접근 권한의 대체물이 아니다.

## 생성한 주민

| 이름 | 직업 | 나이 | 이름 | 직업 | 나이 |
|---|---|---:|---|---|---:|
| 지윤 | 농부 | 33 | 태석 | 농부 | 41 |
| 하린 | 약초사 | 29 | 도현 | 대장장이 | 46 |
| 서연 | 여관 주인 | 38 | 민호 | 요리사 | 25 |
| 유진 | 상인 | 31 | 준서 | 목수 | 36 |
| 수아 | 재봉사 | 27 | 현우 | 교사 | 52 |
| 은채 | 제빵사 | 44 | 시우 | 심부름꾼 | 23 |
| 나래 | 목축인 | 35 | 건우 | 벌목꾼 | 40 |
| 다은 | 마을 원로 | 60 | 정우 | 도공 | 32 |

주민들은 서로 다른 집·일터·일과를 따라 A*로 이동하고, 의복 색상도 개별 적용한다.
직업 행동은 [실제 단위 이동과 상호작용](village-simulation.md)으로 확장했다.
밭·나무 채집과 게임 재화 거래를 포함하며, 시설 작업은 완료 건수를 기록한다.
성격 자연어에 따른 AI 추론 및 운영 서버 상태 동기화는 포함하지 않는다.
감정과 관계의 시작값도 신규 주민을 위한 저작 값이다.

## 앱과 데이터

주민·건물·나무·연못·밭을 좌클릭하면 오른쪽 패널에서 기본 정보, 목표·생활,
감정·관계를 확인한다. 인물은 우클릭으로 임시 조종할 수 있고 고정 사물은 이동하지 않는다.

프로필은 선택형 `town` 플러그인의 `ObjectProfile`로 보관한다.
프로필을 사용하지 않는 기존 Agent 세계는 플러그인을 추가하지 않으므로 이전
60 Tick 해시 `f0dc7547d9452567`이 유지된다. 새 주민이 있는 세계는 `agent`, `story`,
`town` 플러그인과 함께 저장·복원한다.

```bash
dotnet run --project tests/LivAy.World.Kernel.Tests -c Release
dotnet run --project tools/entity-agent-demo -c Release -- --town --ticks 600 --out artifacts/entity-agent-town
./unity/sync-kernel-dll.sh
```

`artifacts/entity-agent-town/characters.json`은 Liv-Ay 형식의 인물 18명,
`objects.json`은 전체 57개 객체의 공개 속성을 담는다. 인물·관계 내보내기는 실제 backend의
Pydantic `Character`·`CharacterRelationship` 모델로 검증했다. 운영 데이터는 변경하지 않았다.

검증에는 프로필 스키마, 고유 ID·이름, 소유·거처 참조, 독립 복사, 비공개 필드 제외,
Snapshot 왕복, 600 Tick의 일과·전원 이동·결정론·로그 재생을 포함한다.
실제 Unity 검증은 57개 프로필, 인물·문 모델 19개, 주민 속성 표시, 건물 Ray 선택,
Headless 해시 대조와 기존 마을 우회 이동을 확인한다.
