#!/usr/bin/env python3
"""Verify committed source geometry, resource identity and embedded GLB payloads."""
import hashlib
import json
import math
import struct
from pathlib import Path

source = Path(__file__).resolve().parents[1] / "unity/LivAyWorld2D/Assets/LivAyWorld/Art/AgentModels/Source"
manifest = json.loads((source / "manifest.json").read_text())
assert {m["id"] for m in manifest["models"]} == {"guard", "resident", "gate"}
hashes = set()
for model in manifest["models"]:
    data = json.loads((source / model["mesh"]).read_text())
    assert data["format"] == "livay.mesh/1"
    total = 0
    height = []
    for part in data["parts"]:
        vertices, normals = part["vertices"], part["normals"]
        assert len(vertices) == len(normals) > 0
        assert all(len(v) == 3 and all(math.isfinite(x) for x in v) for v in vertices + normals)
        assert all(abs(sum(x*x for x in n) - 1) < .0001 for n in normals)
        height.extend(v[1] + part["position"][1] for v in vertices)
        for submesh in part["submeshes"]:
            assert submesh["material"] in manifest["materials"]
            indices = submesh["indices"]
            assert len(indices) % 3 == 0 and all(0 <= i < len(vertices) for i in indices)
            total += len(indices) // 3
    assert total == model["triangles"] and total < 6000
    assert min(height) >= -.00001 and .9 < max(height) < 2
    glb = (source / model["glb"]).read_bytes()
    magic, version, length = struct.unpack_from("<III", glb)
    assert magic == 0x46546C67 and version == 2 and length == len(glb)
    json_size, json_type = struct.unpack_from("<II", glb, 12)
    assert json_type == 0x4E4F534A and json_size % 4 == 0
    gltf = json.loads(glb[20:20+json_size])
    assert gltf["asset"]["version"] == "2.0" and len(gltf["nodes"]) == model["parts"]
    assert all("uri" not in buffer for buffer in gltf["buffers"])
    assert not gltf.get("images") and not gltf.get("extensionsRequired")
    binary_size, binary_type = struct.unpack_from("<II", glb, 20+json_size)
    assert binary_type == 0x004E4942 and binary_size % 4 == 0
    assert gltf["buffers"][0]["byteLength"] <= binary_size
    for view in gltf["bufferViews"]:
        assert view["byteOffset"] % 4 == 0 and view["byteOffset"] + view["byteLength"] <= binary_size
    digest = hashlib.sha256(glb).hexdigest()
    assert digest == model["sha256"] and digest not in hashes
    hashes.add(digest)
    print(f'PASS {model["id"]}: {total} triangles, {model["parts"]} parts, {len(glb)} bytes, embedded GLB')
print("agent models: PASS")
