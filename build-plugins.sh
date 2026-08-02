#!/usr/bin/env bash
# Plugin을 빌드해 artifacts/plugins/ 로 모은다.
# Headless는 이 폴더를 런타임에 스캔한다 — Kernel·Headless 재컴파일 없이
# DLL 추가·삭제만으로 Plugin이 설치·제거된다 (성공 기준 5).
set -euo pipefail

cd "$(dirname "$0")"
OUT="artifacts/plugins"
mkdir -p "$OUT"

for proj in plugins/*/; do
  name="$(basename "$proj")"
  echo "== build $name =="
  dotnet build "$proj" -c Release --nologo -v q
  cp "$proj/bin/Release/netstandard2.1/$name.dll" "$OUT/"
done

echo "== 설치된 Plugin =="
ls -1 "$OUT"
