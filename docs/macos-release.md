# macOS 로컬 배포·실행

최신 작업본의 개체 에이전트·3D 모델 데모를 첫 장면으로 빌드한다.
`LivAyWorldDemo`도 함께 포함한다. 기존 W-9 성능 측정 빌드와 출력 경로를 구분한다.

```bash
./ci.sh
./unity/sync-kernel-dll.sh
/Volumes/WORK/Unity/6000.3.20f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -quit -projectPath "$PWD/unity/LivAyWorld2D" \
  -executeMethod LivAy.World.View.Unity2D.EditorTools.StandaloneBuild.BuildMacOS \
  -logFile /tmp/livay-world-macos-build.log
```

Editor에서는 **LivAy → Build macOS App**을 사용한다.
출력은 `unity/LivAyWorld2D/Builds/LivAyWorld.app`이다.

설치와 실행:

```bash
mkdir -p "$HOME/Applications"
ditto unity/LivAyWorld2D/Builds/LivAyWorld.app "$HOME/Applications/LivAyWorld.app"
codesign --verify --deep --strict "$HOME/Applications/LivAyWorld.app"
open "$HOME/Applications/LivAyWorld.app"
```

2026-11-07 배포 결과:

- `dc6ee7f` 기반의 기존 미커밋 변경을 포함했다. 원본 작업본을 보존했다.
- ARM64/x86_64 Universal 앱 빌드와 로컬 서명 검증 성공. 사용자 Applications에 설치했다.
- 설치된 실행 파일을 시작하고 PID 생존, Unity 6000.3.20f1 및 Apple M4 Metal 초기화를 확인했다.
  관측한 Player 로그에 런타임 예외가 없었다. 데스크톱 제어 도구 시간 초과로 실제 화면은 자동 확인하지 못했다.
- 테스트 83개, 두 개체 데모, 수직 슬라이스, parity, 저장·재생 및 편집 Agent 검증 통과.
- 전체 CI는 과거 성능 기준 비교에서 실패했다. K-3/K-4의 절대 예산은 통과했으나
  2026-08-12 기록보다 느렸다. 변경 전 HEAD를 임시 폴더에 추출해 실행해도
  K-3 48.156ms / K-4 62.954ms로 동일 기준을 초과했다.
  현재 작업본 재측정은 K-3 44.865ms / K-4 23.606ms였다. 기준값은 변경하지 않았다.
- Unity 빌드 결과는 Succeeded였으나 기존 Editor MCP 연결 실패가 빌드 보고의 오류 수에 포함됐다.
  배포 앱의 런타임 오류와 구분한다.
- 시작 장면은 로컬 개체 데모다. 실제 로그인 세션의 유료 이미지 생성 및 서버 배포는 실행하지 않았다.

검증 기록은 `artifacts/macos-release/release.json`, `Player.log`, `build.log`,
`ci.log`, `bench-retry.log`, `head-bench.log`에 보관한다. PID는 매 실행마다 달라진다.
