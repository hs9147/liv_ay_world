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
echo "Unity 에디터가 열려 있다면 자동으로 재임포트됩니다."
