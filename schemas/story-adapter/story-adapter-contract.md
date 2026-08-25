# Story Adapter 계약 v1.0 (Phase 0 산출물)

> 기획서 §9.3의 산출물 4종. backend(AI Story Manager) 측 합의 대상 — 합의 완료 시 이 문서에 서명 기록.
> 데이터 흐름과 책임 경계는 설계서 §10을 따른다: **네트워크는 앱 셸 전담, StoryAdapter Plugin은 순수 변환기 (D-10).**

## 산출물 1: API 계약

| 방향 | 인터페이스 | 스키마 |
|---|---|---|
| backend → 앱 셸 | 기존 Story Manager 장면 응답 (HTTP) | backend 소유 (변경 없음) |
| 앱 셸 → StoryAdapter | `ApplyScene(ScenePayload)` 인프로세스 호출 | [scene-payload.schema.json](scene-payload.schema.json) |
| StoryAdapter → 앱 셸 | `SceneApplyResult` 반환 | [scene-apply-result.schema.json](scene-apply-result.schema.json) |
| 앱 셸 → backend | 필터된 World Event 요약 (HTTP) | [event-filter.json](event-filter.json) 규칙 적용 |

앱 셸은 backend의 기존 장면 응답에서 ScenePayload를 구성한다. backend API 자체는 수정하지 않는다 (성공 기준 4).

## 산출물 2: NarrativeState Component

[narrative-state.schema.json](narrative-state.schema.json) — 감정(희/노/애/락 = `joy`/`anger`/`sadness`/`pleasure`, 0~100), 관계(`relations`: 상대 characterId → 호의/악의/신뢰/두려움 = `affection`/`hostility`/`trust`/`fear`, 0~100). Story Manager 상태 모델(story-manager-spec §1.5)의 World 측 사본이며, 원본 소유권은 backend에 있다.

**어휘는 backend를 따른다 (2026-08-25).** `sadness`는 `story_manager._EMO_EN_KO`, 관계 4축은 `content.CharacterRelationship`에서 왔다. world가 이름을 따로 지으면 어댑터마다 매핑표를 다시 쓰게 된다. 관계를 축별 맵 둘이 아니라 **상대별 레코드 하나**로 두는 이유는 축이 늘어서가 아니다 — 축마다 맵을 두면 "호의만 있고 신뢰는 없는 상대"가 표현 가능한데 backend `init_char_states`는 그런 값을 낼 수 없다. 낼 수 없는 상태를 담을 수 있는 자료구조는 언젠가 그 상태로 채워진다.

## 산출물 2-b: Thinking Component (2026-08-25)

[thinking.schema.json](thinking.schema.json) — 이 인물이 지금 숙고 중이라는 사실. backend의 AI 호출이 도는 동안 붙어 있고, **AI 호출 대기시간이 곧 인물의 생각 시간이다.**

지연이 세계에 들어오는 단위는 초가 아니라 **Tick**이다. 커널에는 실시간이 없고, 앱 셸이 호출 시작에 `story.begin_thinking`, 응답 도착에 `story.end_thinking`을 발행하면 그 사이 Tick 수가 생각의 길이가 된다. `CommandEnvelope.Tick`이 로그에 남으므로 Replay가 같은 길이의 생각을 재현한다.

- `elapsedTicks`는 **경과**다(위로 센다). 아래로 세면 상한을 따로 들어야 경과를 알 수 있는데, 보고 싶은 것은 경과다.
- `limitTicks`는 **안전망이지 예정된 끝이 아니다.** 둘의 비를 진행률로 그리면 타임아웃에 가까워진 것이 "거의 다 생각했다"로 보인다. 진행률은 끝을 아는 것(`Interactable` 쿨다운, `Movement` 목표)만 갖는다.
- 상한을 넘으면 생각이 **끝난다**. 실패였는지 완료였는지 World는 말하지 않는다 — `exits`와 같은 규칙이다.
- 생각하는 동안에도 세계는 돈다(Tick 정지 없음). 다인 세계에서 한 사람 때문에 세계가 서면 안 된다(R-13).
- 중복 `begin`은 거절(`STORY_ALREADY_THINKING`), 늦게 온 `end`는 통과(상한이 먼저 끝낸 뒤 응답이 온 정상적인 경합).

## 산출물 3: 장면 → Command 변환 규칙

| ScenePayload 요소 | 변환 | 비고 |
|---|---|---|
| `regionId` + `cast[]` | `story.enter_scene` → Region 확인 + cast별 spawn(신규) 또는 재배치(기존 characterId) | characterId→EntityId 매핑은 StoryAdapter Plugin State에 보관 |
| `stateDeltas[]` | `story.apply_state_delta` → NarrativeState 갱신 | 0~100 클램핑은 Command Validate에서 재확인 (backend도 클램핑하지만 이중 방어) |
| `progress[]` | `story.set_progress` → `Globals["story.progress.{eventId}"]` | 정수 문자열로 저장 |
| `flags[]` | `story.set_flag` → `Globals["story.flag.{flagId}"]` | "true"/"false" |
| `charLinks[]` (temp→real 병합) | `story.merge_character` → 매핑 이전 또는 임시 엔티티 제거 | **cast 배치보다 먼저** 적용한다 |
| `exits[]` (인물 퇴장) | `story.exit_scene` → 엔티티 제거 + 매핑 해제 + `ENTITY_DESTROYED` | **가장 마지막**에 적용한다 — 떠나는 인물도 이 장면의 `stateDeltas`를 먼저 받아야 마지막 감정이 기록된다 |
| 선택지 제시 | 변환 없음 | UI 소관 (앱 셸). **선택 스키마는 world에 오지 않는다** — backend가 소비하고 World에 오는 것은 선택의 *결과*(`stateDeltas`·`progress`)다 |
| AI 호출 대기 | `story.begin_thinking` / `story.end_thinking` → `Thinking` | ScenePayload가 아니라 **앱 셸이 호출 전후로** 발행한다 (산출물 2-b) |
| 유저 선택 결과 | 소규모: Command 열 / 공간 변경 수반: WorldTask 승격 | 승격 기준: Region·Tile 변경 또는 Entity 5개 초과 생성 |

`story.*` Command 8종은 StoryAdapter Plugin이 등록한다 (Manifest의 commands, `story.` 프리픽스 강제) — 위 6종 + `story.begin_thinking` · `story.end_thinking`.

**Plugin이 정의한 Component·Command payload는 스스로 저장된다** (2026-08-25). 코덱은 View에 있고 View는 성공 기준 5 때문에 Plugin을 참조할 수 없어, `Kernel.Persistence.IPortable`(평탄 문자열 필드)을 구현하고 `CommandDescriptor.PayloadType`으로 복원용 타입을 선언한다. 이것이 열리기 전까지 Plugin 있는 세계는 저장 자체가 되지 않았고, 따라서 **성공 기준 6이 Plugin 세계에서 검증된 적이 없었다.**

### Edit 모드 중에는 장면을 적용하지 않는다 (2026-08-10 확정)

앱 셸은 **`SceneApplier.ApplyScene(WorldHost, …)`** 를 쓴다. Edit 모드면 `WORLD_IN_EDIT_MODE`로 거절되므로 **장면을 큐잉했다가 Play 복귀 후 적용한다.**

이유는 유실이다. Edit 모드에서 `Commit`은 Live를 Staging 사본으로 통째 교체하므로, 트랜잭션이 열린 뒤 Live에 적용된 장면은 사라지면서 **Command Log에는 남는다** — 로그를 재생하면 커밋된 월드와 다른 월드가 나온다(성공 기준 6 위반). 실측으로 확인했다: 어머니가 커밋 후 `cottage`, 로그 재생은 `mother_room`이었다.

`KernelRuntime`을 직접 받는 오버로드는 **Staging 안에서** 장면을 적용할 때만 쓴다.

### 장면의 단위 — 한 장소 × 한 순간 (2026-08-10 확정)

**`ScenePayload` 하나는 한 지역(`regionId`)의 한 순간이다.** 다음 두 가지는 장면을 나눠 보내는 것으로 표현한다. 별도 기능이 아니다 — [6~7회차] 장면 4개로 실증했다.

| 서사가 요구하는 것 | 표현 |
|---|---|
| 여러 장소에서 **동시에** 벌어지는 일 (헤븐·알현실·어머니의 방) | 장소별로 장면을 나눠 보낸다. 인물의 지역은 각자 유지된다 |
| 한 장소 안의 **순서** (노크 → 버팀 → 입실) | 장면을 순간별로 나눠 보낸다. 입실이 별도 `REGION_ENTERED`로 발행된다 |

인물을 다른 장소로 옮기는 데 필요한 것은 **다음 장면의 `regionId`뿐이다.** 이동 경로를 계산하지 않는다 — 서사의 이동은 끌려가거나 초대받는 것이지 걸어가는 것이 아니다. 지역이 바뀌면 `REGION_EXITED` → `REGION_ENTERED`가 자동으로 나간다.

### 빙의 — 한 몸에 두 인격 (2026-08-10 추가)

`cast[]`의 `hostCharacterId`로 표현한다. **빙의한 인격은 자기 몸(GridPosition)이 없다.**

| | 숙주 (엘) | 빙의한 인격 (윤아) |
|---|---|---|
| Entity | 별개 | 별개 — 감정·관계를 따로 갖는다 |
| GridPosition | 있다 | **없다** |
| `Ownership` | — | `{type: "host", id: "char_el"}` |
| `REGION_ENTERED` | 나간다 | **나가지 않는다** — 그 방에 있는 것은 숙주다 |

`charLinks`(temp→real 병합)와 다르다. 병합은 둘을 **하나로 만들고** 한쪽 상태를 버리지만, 빙의는 **둘을 유지**한다. 숙주가 등장하지 않은 상태의 빙의는 `ENTITY_NOT_FOUND`로 거절된다.

### 인물의 퇴장 (2026-08-10 추가)

World는 **"더 이상 이 세계에 없다"만 표현한다.** 죽음인지 단순 퇴장인지 잠시 자리를 비운 것인지의 의미는 backend가 갖는다 — World에 `죽음` 상태를 두면 스토리 상태의 권위가 둘로 갈린다.

backend는 `ENTITY_DESTROYED`를 event-filter 통과 목록으로 받는다. **이 사실을 받지 못하면 다음 장면 `cast`에 그 인물을 다시 실어 보내 유령이 되살아난다.** 단방향(월드→스토리 피드백 없음)으로 정할 경우 이 사실은 backend가 이미 알고 있어야 한다는 전제가 붙는다 — 아래 미결 #2와 연결된다.

### characterId 체계 (2026-08-02 확인 완료)

backend `content_service._new_char_id()`가 `char_{uuid4().hex[:8]}`로 생성한다 — **콘텐츠 범위가 아니라 전역 생성**이므로 World 측 매핑 키에 contentId를 넣을 필요가 없다. 현재 구현(전역 유일 가정)이 이에 부합한다.

단, backend는 원래 캐릭터 목록에 없는 인물에게 **`temp_` 프리픽스 ID**를 부여하고, 이후 실제 인물로 판명되면 `char_links`로 병합한다(`game_service`의 `_merge_char_state`). World가 따라가지 않으면 한 인물에 엔티티가 둘 생기고 임시 쪽이 고아로 남으므로, `story.merge_character`로 대응한다.

- 실제 캐릭터가 World에 아직 없으면 → 임시 엔티티를 그대로 승계 (위치·관계 보존, 화면 깜빡임 없음)
- 이미 있으면 → 임시 엔티티를 제거. 상태 병합의 권위는 backend에 있으므로 값을 여기서 합치지 않는다

## 산출물 4: Event 필터 규칙

[event-filter.json](event-filter.json) — `REGION_ENTERED`, `ENTITY_DESTROYED`, `story.*`, `interaction.*`만 통과, `ENTITY_MOVED`는 집계 요약만, 나머지 차단. 필터링 주체는 앱 셸 (Plugin은 network 권한 없음).

### 산출물 4-b: Event 보고 페이로드 (2026-08-13, D-1 확정)

[event-report.schema.json](event-report.schema.json) — 필터를 적용한 결과를 담는 형태다.

| 필드 | 뜻 |
|---|---|
| `fromSeq` / `toSeq` | **이어받기 커서.** `fromSeq` 초과 ~ `toSeq` 이하. 다음 전송의 `fromSeq`가 이번 `toSeq`다 |
| `events[]` | `pass` 통과분을 seq 오름차순으로 **열거** |
| `summary{}` | `summaryOnly`의 **타입별 개수만**. 개별 항목은 보내지 않는다 — `ENTITY_MOVED`는 Tick마다 대량 발생한다 |

`block`은 담기지 않는다.

투영은 `SceneApplier.BuildReport(world, afterSeq)`가 한다 — 순수 변환이고 **값 복사본**이다
(`WorldEvent`는 링버퍼가 인스턴스를 재사용하므로 참조를 들고 나가면 덮인다). 직렬화·전송은
앱 셸 소관이다 (D-09/D-10).

**유실 주의**: 이벤트 링버퍼가 한 바퀴 돌면 오래된 항목이 사라진다. 앱 셸이 충분히 자주
불러야 하며, 그 주기는 전송 규약과 함께 정한다.

### 산출물 4-c: 재등장 인물의 상태 (2026-08-13, D-2 확정)

**backend가 재등장 시 전체 상태를 다시 보낸다.** World는 퇴장과 함께 잊는다 —
`exit_scene`이 매핑까지 지우므로 재등장 인물은 새 엔티티이고 이전 감정·관계가 없다.

이것이 맞는 동작이다: 상태의 권위는 backend에 있고, World가 떠난 인물의 상태를 붙들면
**권위가 둘로 갈린다.** World 쪽 구현 변경은 없다.

> **backend가 확인할 것**: 인물의 과거 상태를 실제로 보관하는가. 보관하지 않는다면 이
> 결정이 성립하지 않으므로 어디에 둘지를 다시 정해야 한다.

## 미결 (backend 합의 필요)

1. 앱 셸의 ScenePayload 구성 책임 위치 — Flutter(liv_ay_frontend)인지 Unity 앱 셸인지 (기획서 미결 #4와 연동)
2. ~~Event 요약의 backend 수신 엔드포인트 신설 여부~~ — **확정 (2026-08-13, D-1)**: HTTP POST로 요약을 보낸다. 페이로드 계약은 [event-report.json](event-report.schema.json), 투영 구현은 `SceneApplier.BuildReport`. **backend가 만들 것은 이 스키마를 받는 엔드포인트 1개다.** 남은 것은 URL·인증 규약뿐.
   **여기에 딸린 질문**: 퇴장했던 인물이 다시 등장할 때 backend가 전체 상태를 다시 보내는가. World는 `exit_scene`과 함께 그 인물을 잊으므로(관계·감정 미보존), 보내지 않으면 인물이 백지 상태로 돌아온다. 상태의 권위가 backend에 있다는 원칙상 이것이 맞는 동작이지만, 재등장이 잦은 서사라면 backend 측 부담이 된다
3. ~~characterId 체계가 콘텐츠 간 유일한지~~ → **해소 (2026-08-02)**: 전역 유일. 위 "characterId 체계" 참고
