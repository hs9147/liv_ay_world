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

[narrative-state.schema.json](narrative-state.schema.json) — 감정(희/노/애/락 = joy/anger/sorrow/pleasure, 0~100), 관계(호의/악의, 상대 characterId 키). Story Manager 상태 모델(story-manager-spec §1.5)의 World 측 사본이며, 원본 소유권은 backend에 있다.

## 산출물 3: 장면 → Command 변환 규칙

| ScenePayload 요소 | 변환 | 비고 |
|---|---|---|
| `regionId` + `cast[]` | `story.enter_scene` → Region 확인 + cast별 spawn(신규) 또는 재배치(기존 characterId) | characterId→EntityId 매핑은 StoryAdapter Plugin State에 보관 |
| `stateDeltas[]` | `story.apply_state_delta` → NarrativeState 갱신 | 0~100 클램핑은 Command Validate에서 재확인 (backend도 클램핑하지만 이중 방어) |
| `progress[]` | `story.set_progress` → `Globals["story.progress.{eventId}"]` | 정수 문자열로 저장 |
| `flags[]` | `story.set_flag` → `Globals["story.flag.{flagId}"]` | "true"/"false" |
| 선택지 제시 | 변환 없음 | UI 소관 (앱 셸) |
| 유저 선택 결과 | 소규모: Command 열 / 공간 변경 수반: WorldTask 승격 | 승격 기준: Region·Tile 변경 또는 Entity 5개 초과 생성 |

`story.*` Command 4종은 StoryAdapter Plugin이 등록한다 (Manifest의 commands, `story.` 프리픽스 강제).

## 산출물 4: Event 필터 규칙

[event-filter.json](event-filter.json) — `REGION_ENTERED`, `ENTITY_DESTROYED`, `story.*`, `interaction.*`만 통과, `ENTITY_MOVED`는 집계 요약만, 나머지 차단. 필터링 주체는 앱 셸 (Plugin은 network 권한 없음).

## 미결 (backend 합의 필요)

1. 앱 셸의 ScenePayload 구성 책임 위치 — Flutter(liv_ay_frontend)인지 Unity 앱 셸인지 (기획서 미결 #4와 연동)
2. Event 요약의 backend 수신 엔드포인트 신설 여부
3. characterId 체계가 콘텐츠 간 유일한지 (contents_public 스키마 확인 필요)
