# 이동 가능한 마을 배경

2026-11-07. 개체 데모를 12×8칸에서 **48×36칸** 마을로 확장했다.
주택 8채, 여관, 대장간, 마을회관, 헛간과 농경지·연못·나무·목책·골목길·광장을 배치했다.
기존 경비원·주민·문은 중앙 광장으로 함께 옮겨 통행·순찰 동작을 유지한다.
이후 [주민·객체 속성](town-population.md)을 추가하여 인물 18명과 전체 57개 객체를 배치했다.

`TownLayout`이 건물·나무·연못·경계의 좌표 원본이다. 커널 충돌 지도와 Unity 배경 빌더가
같은 배치를 사용한다. 건물과 연못을 통과하지 못하며, 농작물과 잔디 위는 걸을 수 있다.
건물은 외부 배경이며 실내 진입은 포함하지 않는다. 배경은 기존 3D 모델에 맞춘 로컬
절차적 메시이고 외부 이미지 생성 비용이 없다. 재질별 16개 메시로 미리 굽는다.

## 조작

- 좌클릭: 경비원 또는 주민 선택. 문은 고정 개체다.
- 우클릭: 목적지까지 A* 경로 이동. 건물·연못·지도 밖의 목적지는 거절한다.
- 방향키: 카메라 이동. 휠: 확대·축소. Tab: 편집·실행 전환.

길찾기는 앱 측 `PlayerNavigation`이 담당하고 인접 칸의 기존 이동 Command만 제출한다.
경로 길이에 맞는 임시 사용자 제어권을 얻고, 만료되면 기존 자율 행동으로 돌아간다.
빠르게 목적지를 바꾸면 마지막 경로를 따른다. 편집 중에는 움직이지 않고,
호스트 epoch나 제어권이 바뀌면 오래된 경로를 중단한다. 이동 명령이 로그에 남으므로
재생할 때 경로 계획기를 다시 실행할 필요가 없다.

## 빌드·검증

```bash
dotnet run --project tests/LivAy.World.Kernel.Tests -c Release
dotnet run --project tools/entity-agent-demo -c Release -- --town --out artifacts/entity-agent-town
./unity/sync-kernel-dll.sh
/Volumes/WORK/Unity/6000.3.20f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -projectPath "$PWD/unity/LivAyWorld2D" \
  -executeMethod LivAy.World.View.Unity2D.EditorTools.EntityAgentVerification.Run \
  -logFile /tmp/livay-town-unity.log
```

Editor 메뉴 **LivAy → Build Village Background**로 배경을 다시 굽고,
**Create Entity Agent Demo**로 확장 마을 씬을 만든다. **Build macOS App**은 이 둘을
자동 반영한다. 기존 작은 Headless 시나리오는 `--town` 없이 계속 사용할 수 있다.

테스트는 모든 빈 칸의 연결성, 건물 앞 접근, 차단 목적지 거절, 먼 지점 도착,
같은 Tick의 재지정, 편집 모드 거절 및 이동 로그 재생을 검사한다.
실제 Unity 검증은 Headless 60 Tick 해시 대조와 3D 보행·문 개폐·선택 외에
기울어진 카메라의 지면 좌표 변환 및 (42,30)까지의 사용자 이동을 검사한다.

전경은 `artifacts/agent-models/world-3d-tick-60.png`, Unity 결과는
`artifacts/entity-agent-unity/result.json` 및 `navigation.json`에 기록한다.

2026-11-07 검증: 테스트 84개 통과. 실제 Unity에서 60 Tick 해시
`f0bb4c40b496bf4a`가 Headless와 일치했고, 보행·문 개폐·선택을 유지했다.
사용자 이동 입력 배선을 거쳐 (42,30)까지 34 Tick에 도착했으며 검증 구간 오류는 0건이었다.
통행 거절 시나리오도 60개 체크포인트 재생이 일치했다.
macOS 앱을 재빌드하여 `~/Applications/LivAyWorld.app`에 반영했다.

전체 CI의 과거 성능 기준 비교는 미통과다. 이번 실행은 K-3/K-8, 재측정은 K-3/K-4/K-8이
기준을 초과했으나 절대 예산은 통과했다. 이전 배포에서 변경 전 HEAD도 K-3/K-4 초과가
재현됐으며 기준을 완화하지 않았다. 기능 테스트 통과와 전체 CI 통과를 구분한다.
