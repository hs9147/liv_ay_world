#!/usr/bin/env bash
# CI 파이프라인 (설계서 §9.3): 빌드 → 테스트 → 슬라이스 → 성능 게이트 → Agent 스위트.
# 성능 예산 초과는 빌드 실패로 처리한다 (성능가이드라인 §2).
set -euo pipefail

cd "$(dirname "$0")"
CLI="src/LivAy.World.View.Headless"
FIXTURES="tests/LivAy.World.Fixtures/agent"

echo "== build =="
python3 tools/verify-agent-models.py
dotnet build -c Release --nologo -v q

echo "== unity view compile check (Unity API 스텁) =="
dotnet build tools/unity-compile-check -c Release --nologo -v q

echo "== plugins (DLL 드롭 설치) =="
./build-plugins.sh > /dev/null
dotnet run --project "$CLI" -c Release --no-build -- plugins

echo "== tests =="
dotnet run --project tests/LivAy.World.Kernel.Tests -c Release --no-build

echo "== verify-slice =="
dotnet run --project "$CLI" -c Release --no-build -- verify-slice

echo "== entity agents (rules + save/replay) =="
dotnet run --project tools/entity-agent-demo -c Release --no-build -- --out artifacts/entity-agent-demo
dotnet run --project tools/entity-agent-demo -c Release --no-build -- --deny-passage --out artifacts/entity-agent-denied
dotnet run --project tools/entity-agent-demo -c Release --no-build -- --town --ticks 600 --out artifacts/entity-agent-town

echo "== bench (성능 게이트) =="
dotnet run --project "$CLI" -c Release --no-build -- bench

echo "== parity (Headless 기준 해시) =="
dotnet run --project "$CLI" -c Release --no-build -- parity

echo "== save / replay (디스크 왕복) =="
dotnet run --project "$CLI" -c Release --no-build -- save
dotnet run --project "$CLI" -c Release --no-build -- replay

echo "== agent (mock LLM) =="
dotnet run --project "$CLI" -c Release --no-build -- agent \
  --world "$FIXTURES/village-guard.world.json" \
  --task "$FIXTURES/village-guard.task.json" \
  --mock-llm "$FIXTURES/village-guard.llm.json"

echo "== CI PASS =="
