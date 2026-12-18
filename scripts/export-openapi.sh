#!/usr/bin/env bash
# Regenerates docs/openapi.json from the running API (docs/openapi.json used to hold only 3 of ~28 endpoints).
set -euo pipefail
cd "$(dirname "$0")/.."
docker compose up -d --build --wait
curl -fsS http://localhost:5087/openapi/v1.json -o docs/openapi.json
python3 - <<'PY'
import json
d = json.load(open("docs/openapi.json"))
ops = sum(len(v) for v in d["paths"].values())
print(f"{len(d['paths'])} paths, {ops} operations")
assert ops >= 20, "the brief requires at least 20 documented endpoints"
PY
