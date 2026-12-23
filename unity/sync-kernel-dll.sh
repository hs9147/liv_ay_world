#!/usr/bin/env bash
# Kernel을 빌드해 Unity 프로젝트의 Plugins 폴더로 복사한다 (설계서 §1.3).
# Unity에 커널 소스를 복제하지 않는다 — 산출물 DLL만 전달한다.
set -euo pipefail

cd "$(dirname "$0")/.."
PLUGINS="unity/LivAyWorld2D/Assets/LivAyWorld/Plugins"

echo "== build kernel (netstandard2.1) =="
dotnet build src/LivAy.World.Kernel -c Release --nologo -v q

SRC="src/LivAy.World.Kernel/bin/Release/netstandard2.1/LivAy.World.Kernel.dll"
if [[ ! -f "$SRC" ]]; then
  echo "빌드 산출물을 찾을 수 없습니다: $SRC" >&2
  exit 1
fi

mkdir -p "$PLUGINS"
cp "$SRC" "$PLUGINS/"
echo "복사 완료: $PLUGINS/LivAy.World.Kernel.dll"

# 앱 셸(Assets/LivAyWorld/Shell)이 ScenePayload 타입을 참조한다 (D-10).
echo "== build story adapter plugin =="
dotnet build plugins/LivAy.World.Plugin.StoryAdapter -c Release --nologo -v q
PLUGIN_SRC="plugins/LivAy.World.Plugin.StoryAdapter/bin/Release/netstandard2.1/LivAy.World.Plugin.StoryAdapter.dll"
if [[ ! -f "$PLUGIN_SRC" ]]; then
  echo "빌드 산출물을 찾을 수 없습니다: $PLUGIN_SRC" >&2
  exit 1
fi
cp "$PLUGIN_SRC" "$PLUGINS/"
echo "복사 완료: $PLUGINS/LivAy.World.Plugin.StoryAdapter.dll"

# 개체별 자율 실행은 View 밖의 ShellDriver에서 조립한다.
dotnet build src/LivAy.World.AgentRuntime -c Release --nologo -v q
cp plugins/LivAy.World.Plugin.EntityAgent/bin/Release/netstandard2.1/LivAy.World.Plugin.EntityAgent.dll "$PLUGINS/"
cp src/LivAy.World.AgentRuntime/bin/Release/netstandard2.1/LivAy.World.AgentRuntime.dll "$PLUGINS/"
cp plugins/LivAy.World.Plugin.Town/bin/Release/netstandard2.1/LivAy.World.Plugin.Town.dll "$PLUGINS/"
cp plugins/LivAy.World.Plugin.Village/bin/Release/netstandard2.1/LivAy.World.Plugin.Village.dll "$PLUGINS/"

# parity 시나리오는 Headless와 Unity가 같은 파일을 써야 의미가 있다 —
# tests/ 아래를 단일 원본으로 두고 Unity Assets로 복사한다.
FIXTURES="unity/LivAyWorld2D/Assets/LivAyWorld/Fixtures"
mkdir -p "$FIXTURES"
cp tests/LivAy.World.Fixtures/parity/basic.parity.txt "$FIXTURES/"
echo "복사 완료: $FIXTURES/basic.parity.txt"

# WorldSpec은 런타임에 읽으므로 StreamingAssets에 둔다 (WorldViewRoot.WorldSpecPath).
STREAMING="unity/LivAyWorld2D/Assets/StreamingAssets"
mkdir -p "$STREAMING"
cp tests/LivAy.World.Fixtures/agent/village-guard.world.json "$STREAMING/"
cp tests/LivAy.World.Fixtures/world/authored-village.world.json "$STREAMING/"
cp tests/LivAy.World.Fixtures/world/perf-1k.world.json "$STREAMING/"
echo "복사 완료: $STREAMING/village-guard.world.json (지형만)"
echo "복사 완료: $STREAMING/authored-village.world.json (엔티티 3개)"
echo "복사 완료: $STREAMING/perf-1k.world.json (엔티티 1,000개 — V-4 측정용)"

# 튜토리얼 자산 — 세계 하나와 장면 6개. **장면은 런타임이 만들지 않고 읽는다**
# (생성은 저작 시점의 별개 일이다). SceneSequence가 이 순서대로 적용한다.
cp tests/LivAy.World.Fixtures/story/h-830512.world.json "$STREAMING/"
cp tests/LivAy.World.Fixtures/story/s0*.scene.json "$STREAMING/"
echo "복사 완료: $STREAMING/h-830512.world.json + 장면 6개 (튜토리얼)"

echo "Unity 에디터가 열려 있다면 자동으로 재임포트됩니다."
