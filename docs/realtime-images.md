# 실시간 장면 이미지

`RemoteSceneDriver`가 서버 장면을 적용하면 media-api에서 이미지를 비동기로 생성하고,
다운로드한 텍스처를 `SceneImageView`에 전달한다. 커널·스냅샷·StateHash는 변경하지 않는다.
현재 적용 범위는 **장면 배경**이다. 개별 캐릭터·소품 스프라이트 자동 생성은 포함하지 않는다.

## 설정

Unity의 `WorldViewRoot`와 같은 GameObject에 있는 `RemoteSceneDriver`에 다음을 지정한다.

- `BaseUrl`: 기존 world-api 주소.
- `SessionId`: 로그인한 사용자가 접근 가능한 실제 게임 세션 ID.
- `MediaBaseUrl`: media-api의 HTTPS origin. `/api/v1`은 붙이지 않는다.
  비워 두면 이미지 생성을 사용하지 않는다.
- `Login`: 기존 `LoginPanel`. 로그인·갱신된 Firebase ID Token을 호출 시점에 읽는다.
  코드에서 `IdTokenProvider`를 연결한 경우 그 공급자를 우선한다.
- `ImageStyle`: 기존 media-api 화풍 값. 기본 `anime`이며 `pixel_art`, `diorama` 등도 가능하다.

`MediaBaseUrl`을 설정하면 같은 오브젝트의 WorldViewRoot.Host와 LoginPanel을 연결하고 이미지 드라이버가 자동으로 붙는다. 상태는
`RemoteSceneDriver.Images.Status`에서 확인할 수 있다. `LoginPanel.Driver`는 기존
이벤트 보고 드라이버 설정이므로 그대로 사용한다.

## 동작과 비용

- `POST /api/v1/game/generate/image`에 `session_id`, `scene_id`, `style`을 보낸다.
  기존 API 가격은 **장면당 2보석**이다. 개발 검증을 위해 운영 유료 호출을 실행하지 않는다.
- 로그인과 장면 적용이 완료된 Play 상태에서 생성한다. 대기 중에도 월드 Tick은 진행한다.
- 한 번의 앱 실행에서 같은 세션·장면의 생성 Task와 URL을 공유한다.
  실패도 기억한다. 타임아웃은 서버 실패를 보장하지 않으므로 자동으로 재생성하지 않는다.
- 다운로드·디코딩 실패는 같은 URL로 10초 후 재시도하며 추가 생성 요청을 보내지 않는다.
- 새 장면으로 넘어가거나 Edit에 진입한 사이 도착한 응답은 화면에 적용하지 않는다.
  생성 결과 URL은 남겨 Play 복귀 시 재사용한다.
- 새 이미지가 준비될 때까지 이전 화면을 유지한다. 배경은 영역을 덮도록 종횡비를 유지해
  확대한다. 이미지 표시 중 바닥 Tilemap은 감추며 장애물과 엔티티 레이어는 유지한다.
- 교체 시 이전 Sprite·Texture를 해제하고, 종료 시 통신을 취소한다.
- Firebase 토큰은 생성 요청에만 넣는다. 이미지 저장소 다운로드에는 전달하지 않는다.

WebP 응답은 [unity.webp 0.3.22](https://github.com/netpyoung/unity.webp/tree/0.3.22)의
네이티브 디코더를 사용한다. PNG/JPEG도 지원한다. 버전은 Packages manifest/lock에 고정한다.

## 검증 및 경계

`./ci.sh`는 이미지 요청의 JSON 계약, 진행·완료·실패 후 중복 요청 방지, 세션 격리,
HTTPS URL 검증을 포함한다. Unity 스텁 컴파일 검증은 네이티브 디코더 실행을 대체하지 않는다.

캐시는 메모리 내에만 있다. 앱 재시작 후에는 같은 장면도 다시 생성할 수 있다.
서버의 기존 생성 API는 요청 시점의 현재 장면을 읽고 세션 배경을 갱신한다.
서버 측 장면 전환과 생성 완료 사이의 원자적 일치는 이 클라이언트만으로 보장할 수 없다.
운영 E2E에는 실제 로그인·세션·media-api 주소와 유료 호출 검증이 필요하다.

2026-10-15 로컬 검증: 전체 CI 통과. Unity 6000.3.20f1 배치 실행에서
공개 WebP 샘플(550×368)의 네이티브 디코딩, Sprite 연결, 바닥 숨김을 확인했다.
실제 유료 생성·장면 전환 중 서버 정합성·화면의 미술 품질은 검증하지 않았다.
