# 개체용 3D 모델 리소스

2026-11-06. 자율 개체 데모의 경비원·주민·문을 원본 저폴리곤 모델로 생성하고 Unity에 적용했다. 모델은 로컬 절차적 메시 생성기로 저작했으며 서비스 호출·계정 인증 없이 재생성할 수 있다.

## 생성한 리소스

| 논리 Asset ID | 외형 | 삼각형 | 메시 파트 | GLB 크기 |
|---|---|---:|---:|---:|
| `guard` | 철제 투구·청색 갑옷·방패·창·부츠 | 2,374 | 6 | 150,444 B |
| `resident` | 머리카락·녹색 망토·상의·가방·부츠 | 2,024 | 6 | 128,940 B |
| `gate` | 석재 아치·문설주·목재 문짝·철제 띠·손잡이 | 4,080 | 3 | 244,240 B |

원본은 `unity/LivAyWorld2D/Assets/LivAyWorld/Art/AgentModels/Source/`에 있다.

- `*.mesh.json`: 수정 가능한 메시·재질 슬롯·파트 피벗.
- `*.glb`: geometry와 PBR 재질을 내장한 [glTF 2.0 GLB](https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html). 외부 URI·이미지·필수 확장에 의존하지 않는다.
- `*.obj` + `palette.mtl`: 다른 모델링 도구에서 열 수 있는 정적 메시.
- `manifest.json`: 모델별 삼각형 수·파트 수·GLB SHA-256과 색상 팔레트.

Unity 자산은 같은 폴더의 `Generated/Meshes`, `Materials`, `Prefabs`에 보관한다. 논리 ID 매핑은 `Assets/Resources/LivAyAgentModels.asset`이다. 경비원·주민은 팔/다리/머리/몸체가, 문은 문짝 두 개와 문틀이 분리돼 있다. Unity의 보행은 파트 회전으로 표현한다. GLB/OBJ에 휴머노이드 스킨·골격 애니메이션 클립은 포함하지 않았다.

## 재생성과 실행

저장소 루트에서 실행한다. 원본 생성·검사는 Python 표준 라이브러리만 사용한다.

```bash
python3 tools/generate-agent-models.py
python3 tools/verify-agent-models.py
./unity/sync-kernel-dll.sh

# 확장 마을의 Headless 기준 체크포인트
dotnet run --project tools/entity-agent-demo -c Release -- --town --ticks 600 --out artifacts/entity-agent-town

# Unity 자산 생성 → 3종 미리보기 → 실제 Play·모델·개폐·클릭·해시 검증
Unity -batchmode -projectPath "$PWD/unity/LivAyWorld2D" \
  -executeMethod LivAy.World.View.Unity2D.EditorTools.EntityAgentVerification.Run \
  -logFile /tmp/livay-agent-models-unity.log
```

검증기가 Play를 시작하고 종료하므로 `-quit`를 추가하지 않는다. Editor가 열려 있다면 **LivAy → Build Agent 3D Resources**, **Render Agent 3D Previews**, **Create Entity Agent Demo** 메뉴를 사용할 수 있다. 원본 JSON·GLB·OBJ는 다시 생성하면 바이트 단위로 동일하다. Unity 빌더는 기존 Mesh·Material·Prefab 자산을 갱신하여 GUID와 참조를 보존한다.

## 개체 연결과 표현

`WorldViewRoot`가 ModelAssetProfile을 읽고, EntityViewBinder가 Asset ID에 맞는 프리팹을 풀링된 개체 아래에 붙인다. `guard/resident/gate`, 기존 `character.guard_01/character.villager_01`을 매핑한다. guard·gate·resident·civilian·npc 태그도 매핑한다. 프로필에 없는 ID는 기존 스프라이트 프로필을 사용한다. `Prefer3DModels`를 끄면 스프라이트 표현으로 실행할 수 있다.

논리 좌표·이동 판정은 XY 그리드를 사용한다. Y-up 모델의 높이는 View에서 -Z로 바꾸고, 카메라도 이 높이 축을 위쪽으로 사용한다. 방향 전환·보행은 보간된 위치의 변화로 표현하며 권위 상태를 변경하지 않는다. 기울어진 카메라의 이동 입력은 논리 XY 평면에 투영하고, 모델 선택은 메시 Renderer의 Bounds로 판정한다. 선택에 Unity 물리를 사용하지 않는다.

커널의 일반 `IVisualStateSource`가 논리적 `open/closed` 상태만 DTO에 제공한다. Agent Plugin이 통행을 허가하면 두 문짝을 각각 75도 열고, 예약이 만료되면 닫는다. 프리팹이나 Unity 타입을 커널에 넣지 않는다. 이것은 문 개폐의 표현이며, 기존 논리 예약 외의 3D 충돌·물리를 추가한 것은 아니다.

풀에서 다른 모델로 바꿀 때 이전 모델을 즉시 비활성화한 뒤 파기한다. 같은 프레임에 화면을 재적용해도 다른 개체의 모델이 중첩되지 않는다.

## 검증 결과

- Khronos glTF Validator `2.0.0-dev.3.10`: GLB 3개 모두 오류 0·경고 0.
- 원본 geometry: 유한 좌표·단위 법선·인덱스·파트·삼각형·높이 범위·내장 버퍼·해시 검사 통과.
- 별도 임시 폴더에서 원본을 재생성해 전 파일 바이트 일치 확인.
- .NET: 문 상태 투영의 순수성·허가/만료 테스트를 포함한 테스트 83개.
- 실제 Unity 6000.3.20f1 Play: 처음 30 Tick의 실제 프레임에서 보행을 관측한 뒤 60 Tick을 대조했다. 모델 3개, 실제 활성 인스턴스 3개, 문 모델 1개, 75도 문짝 개폐, 모델 Ray 선택, 높이의 기립 투영 검사 통과.
- 60 Tick에서 주민 도착·경비원 순찰·문 허가를 확인하고 Headless/Unity 해시 `f0dc7547d9452567` 일치. 검증 구간 런타임 오류 0건. 시작 시 기존 MCP 연결 거절 로그는 이 구간의 오류 집계와 구별한다.

출력 파일:

```text
artifacts/agent-models/models-contact-sheet.png     3종 미리보기
artifacts/agent-models/{id}-preview.png             개별 모델
artifacts/agent-models/world-3d-tick-60.png          실제 월드 3D 렌더
artifacts/agent-models/glb-validation.json          형식 검사
artifacts/entity-agent-unity/result.json           실제 Play 검증
```

현재 검증은 Editor와 데모 3개체 기준이다. 모바일/IL2CPP 빌드와 1,000개체의 3D 렌더 성능은 별도 검증이 필요하다. [개체 Agent 실행 안내](entity-agents.md)의 대규모 할당·Story 통합 후속 범위도 계속 적용된다.
