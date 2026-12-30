#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""size.py [--check] [MOD]: the dragon in the size she has in the game, the last step before every cook.

Everybody models, moves and measures her at the size she was made in: models/dragon*.glb, models/dragon-flight.json. The game has her at DragonNumbers.MadeAt times that (src/Dragon/DragonNumbers.cs, the only place with
the number). This script reads it there and writes, for the cook alone:
  models/sized/     both bodies with their LODs, both in the Stolen Night (dragon_night*, from models/mounts/dragon/armour), and every file of clips for her skeleton
  blocks/dragon.bodies.json, assets/cook.json     what she collides with and how far she is drawn, from size.json beside this script
The net on her (dragon_net*, dragon_b_net*) lies in models/sized too, but art/trap/carried.py makes it, of her sized bodies and its own simulation: this script keeps those files and says so when
they are of another size or another body than hers is now.
Not her rider's clips: people stay as big as they are. Not models/dragon-flight.json either: the code multiplies its metres as it reads them (DragonTables).
Every length takes the same factor: places of joints and vertices, the binding matrices, the ways joints go in a clip. Turns, weights, directions and times stay bit by bit.
Each file it writes says in asset.extras which size it has and of which file it was made (dragonSize, dragonOf: its sha256), so that a file is made again only when the artist's or the number changed;
--check says which ones are old and writes nothing. A test looks at the same marks (DragonFilesTests).
After it: art/dragon/targets.py for what can be hit of her, then the whole cook."""
import hashlib, json, re, struct, sys
from pathlib import Path
import numpy as np

HERE = Path(__file__).resolve().parent
MODELS = [b + l for b in ("dragon", "dragon_b") for l in ("", "_lod1", "_lod2", "_lod3")]
WORN = {f"dragon_night{l}": f"mounts/dragon/armour/night{l}" for b in ("", "_b") for l in (b, b + "_lod1", b + "_lod2", b + "_lod3")}      # what is made for it, and of which file (art/dragon/armour/join.py)
CLIPS = ["dragon-clips", "dragon-ground-clips", "dragon-ride-clips", "dragon-aim-clips", "dragon-stand-fire-clips", "dragon-fight-clips", "dragon-storm-clips", "dragon-stalk-clips", "dragon-net-clips", "dragon-finish-clips", "dragon-rage-clips", "dragon-chain-clips", "dragon-tug-clips", "dragon-feel-clips", "dragon-care-clips", "dragon-yard-clips"]
NETTED = {f"{b}_net{half}{l}": b + l for b in ("dragon", "dragon_b") for half in ("", "_half") for l in ("", "_lod1", "_lod2", "_lod3")}      # the net on her (art/trap/carried.py), and of which of her bodies
WIDE = {5120: 1, 5121: 1, 5122: 2, 5123: 2, 5125: 4, 5126: 4}
MANY = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


def made_at(mod):
    found = re.findall(r"const float MadeAt = ([0-9.]+)f;", (mod / "src/Dragon/DragonNumbers.cs").read_text())
    assert len(found) == 1 and 0.3 < float(found[0]) < 2, f"DragonNumbers.MadeAt: {found}"
    return float(found[0])


def load(raw, path):
    magic, version, whole = struct.unpack_from("<4sII", raw)
    assert magic == b"glTF" and version == 2 and whole == len(raw), f"{path}: no glb"
    n, kind = struct.unpack_from("<I4s", raw, 12); assert kind == b"JSON"
    m, kind = struct.unpack_from("<I4s", raw, 20 + n); assert kind == b"BIN\0"
    return json.loads(raw[20:20 + n]), bytearray(raw[28 + n:28 + n + m])


def head(path):
    with path.open("rb") as f:
        start = f.read(20); return json.loads(f.read(struct.unpack_from("<I", start, 12)[0]))


def save(path, g, data):
    text = json.dumps(g, separators=(",", ":"), ensure_ascii=False).encode(); text += b" " * (-len(text) % 4); data = bytes(data) + b"\0" * (-len(data) % 4)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(struct.pack("<4sII", b"glTF", 2, 28 + len(text) + len(data)) + struct.pack("<I4s", len(text), b"JSON") + text + struct.pack("<I4s", len(data), b"BIN\0") + data)


def words(g, i):
    """Where an accessor lies: its first byte, bytes from one element to the next, bytes of one, how many."""
    a = g["accessors"][i]; v = g["bufferViews"][a["bufferView"]]; size = WIDE[a["componentType"]] * MANY[a["type"]]
    assert "sparse" not in a, "a sparse accessor"
    return v.get("byteOffset", 0) + a.get("byteOffset", 0), v.get("byteStride", size), size, a["count"]


def lengths(g):
    """Which accessors are lengths, and which of their numbers."""
    out = {}
    def add(i, columns):
        a = g["accessors"][i]; assert a["componentType"] == 5126 and out.get(i, columns) == columns, f"accessor {i}"
        out[i] = columns
    for mesh in g.get("meshes", []):
        for part in mesh["primitives"]:
            for one in [part["attributes"], *part.get("targets", [])]:
                if "POSITION" in one: add(one["POSITION"], (0, 1, 2))
    for skin in g.get("skins", []):
        if "inverseBindMatrices" in skin: add(skin["inverseBindMatrices"], (12, 13, 14))
    for clip in g.get("animations", []):
        for c in clip["channels"]:
            if c["target"]["path"] == "translation": add(clip["samplers"][c["sampler"]]["output"], (0, 1, 2))
    return out


def resize(g, data, by):
    for node in g["nodes"]:
        assert "matrix" not in node, node.get("name")
        if "translation" in node: node["translation"] = [n * by for n in node["translation"]]
    mine = lengths(g)
    # Clips share stretches of the file: each number is multiplied once, and none that something else reads as well.
    long, other = np.zeros(len(data) // 4 + 1, bool), np.zeros(len(data) // 4 + 1, bool)
    for i in range(len(g["accessors"])):
        at, step, wide, count = words(g, i); columns = mine.get(i)
        if columns is None:
            for k in [0] if step == wide else range(count): other[(at + k * step) // 4:(at + k * step + (count * wide if step == wide else wide) + 3) // 4] = True
            continue
        assert at % 4 == 0 and step % 4 == 0
        base = at // 4 + np.arange(count) * (step // 4)
        for c in range(wide // 4): (long if c in columns else other)[base + c] = True
    numbers = np.frombuffer(data, "<f4", len(data) // 4).copy(); both = (long & other)[:len(numbers)]
    assert (numbers[both] == 0).all(), f"{int(both.sum())} numbers are a length and something else"       # a stretch of zeros may serve as both
    pick = long[:len(numbers)] & ~both; numbers[pick] = (numbers[pick].astype(np.float64) * by).astype(np.float32); data[:len(numbers) * 4] = numbers.tobytes()
    for i, columns in mine.items():
        a = g["accessors"][i]
        for end in ("min", "max"):
            if end in a: a[end] = [float(np.float32(n * by)) if c in columns else n for c, n in enumerate(a[end])]
    return int(pick.sum())


def times(x, by):
    if isinstance(x, dict): return {k: times(v, by) for k, v in x.items()}
    if isinstance(x, list): return [times(v, by) for v in x]
    return x if isinstance(x, str) else round(x * by, 4)


def main():
    args = [a for a in sys.argv[1:] if a != "--check"]; check = "--check" in sys.argv; mod = Path(args[0]).resolve() if args else HERE.parents[1]; by = made_at(mod); old = []
    marked = lambda raw: dict(dragonSize=by, dragonOf=hashlib.sha256(raw).hexdigest())
    for name in MODELS + [*WORN] + CLIPS:
        came, goes = mod / "models" / f"{WORN.get(name, name)}.glb", mod / "models/sized" / f"{name}.glb"; raw = came.read_bytes(); mark = marked(raw)
        if goes.exists() and head(goes)["asset"].get("extras") == mark: continue
        old.append(goes.relative_to(mod))
        if check: continue
        g, data = load(raw, came); assert "extras" not in g["asset"], f"{came} has a size already: only the artist's own file has every digit"
        n = resize(g, data, by); g["asset"]["extras"] = mark
        for picture in g.get("images", []): picture["uri"] = "../" + picture["uri"]
        save(goes, g, data); print(f"{name}: {n} lengths times {by:g}")
    # Whatever is there of a file the artist has no more.
    for path in sorted((mod / "models/sized").glob("*")):
        if path.stem not in MODELS + [*WORN] + CLIPS + [*NETTED]: old.append(path.relative_to(mod)); check or path.unlink()
    behind = [f"models/sized/{name}.glb" for name, of in NETTED.items() if not (net := mod / "models/sized" / f"{name}.glb").exists() or head(net)["asset"].get("extras") != marked((mod / "models" / f"{of}.glb").read_bytes())]
    lines = json.loads((HERE / "size.json").read_text()); new = {}
    path = mod / "blocks/dragon.bodies.json"; doc = json.loads(path.read_text()); [b.update(times(lines["body"], by)) for b in doc["bodies"].values()]; new[path] = doc
    path = mod / "assets/cook.json"; doc = json.loads(path.read_text()); models = [s for s in doc["steps"] if s.get("tool") == "modelcook" and s.get("skeleton") == "dragon"]; assert len(models) in (8, 10), len(models)      # her two bodies, calm, raging and with the net on her whole or half torn, and both in their armor
    for s in models: s.update(gltf=f"../models/sized/{Path(s['gltf']).name}", lods=[f"../models/sized/{Path(f).name}" for f in s["lods"]], bounds=times(lines["box"], by))
    new[path] = doc
    for path, doc in new.items():
        text = json.dumps(doc, indent=2, ensure_ascii=False) + "\n"
        if path.read_text() != text: old.append(path.relative_to(mod)); check or path.write_text(text)
    if check and old: sys.exit("not up to date, art/dragon/size.py makes them again: " + ", ".join(map(str, old)))
    if behind: sys.exit("not up to date, art/trap/carried.py her <work> makes them again: " + ", ".join(behind))
    print(f"at {by:g}:", "nothing was old" if not old else f"{len(old)} made again")


if __name__ == "__main__": main()
