#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""The wild one's model: the finished model without its saddle, KEY_bare.glb and its coarser levels beside KEY.glb.

    python3 art/kit/model/untack.py KEY...

Which of its materials are the saddle's stands in mounts/drafts/KEY.code.json as "tack": ["wood", "leather"]. Every other part keeps its bytes, so the two models can't differ anywhere else. For a saddle that lies over a whole back;
an animal whose tack has cut into its hair needs hands (art/leopard/game.py bare). Run it again after every change of the model, the rounded one."""
import argparse
import json
import struct
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]


def split(data):
    size, = struct.unpack_from("<I", data, 12)
    return json.loads(data[20:20 + size]), data[28 + size:]


def used(doc):
    """Every accessor that something still asks for, with who asks: (the thing, its key)."""
    for mesh in doc["meshes"]:
        for part in mesh["primitives"]:
            yield part, "indices"
            for name in part["attributes"]:
                yield part["attributes"], name
            for target in part.get("targets", []):
                for name in target:
                    yield target, name
    for skin in doc.get("skins", []):
        if "inverseBindMatrices" in skin:
            yield skin, "inverseBindMatrices"
    for clip in doc.get("animations", []):
        for sampler in clip["samplers"]:
            yield from ((sampler, "input"), (sampler, "output"))


def bare(data, tack):
    doc, blob = split(data)
    gone = {i for i, m in enumerate(doc["materials"]) if m["name"] in tack}
    if len(gone) != len(tack):
        raise SystemExit(f"it has {[m['name'] for m in doc['materials']]}, and its tack is {tack}")
    kept = [i for i in range(len(doc["materials"])) if i not in gone]
    doc["materials"] = [doc["materials"][i] for i in kept]
    for mesh in doc["meshes"]:
        mesh["primitives"] = [{**p, "material": kept.index(p["material"])} for p in mesh["primitives"] if p["material"] not in gone]
    accessors, views, out, seen, places = [], [], bytearray(), {}, {}
    for thing, key in used(doc):
        old = thing[key]
        if old not in seen:
            made = dict(doc["accessors"][old])
            if "bufferView" in made:
                view = made["bufferView"]
                if view not in places:
                    v = doc["bufferViews"][view]
                    out += b"\0" * (-len(out) % 4)
                    places[view] = len(views)
                    views.append({**v, "byteOffset": len(out)})
                    out += blob[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]]
                made["bufferView"] = places[view]
            seen[old] = len(accessors)
            accessors.append(made)
        thing[key] = seen[old]
    out += b"\0" * (-len(out) % 4)
    doc.update(accessors=accessors, bufferViews=views, buffers=[{"byteLength": len(out)}])
    for name in ("images", "textures", "samplers"):
        if doc.get(name):
            raise SystemExit(f"it has {name} of its own: nobody here moves those")
    text = json.dumps(doc, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    return struct.pack("<4sII", b"glTF", 2, 28 + len(text) + len(out)) + struct.pack("<I4s", len(text), b"JSON") + text + struct.pack("<I4s", len(out), b"BIN\0") + bytes(out)


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--pack", type=Path, default=ROOT)
    ap.add_argument("keys", nargs="+")
    args = ap.parse_args()
    for key in args.keys:
        tack = json.loads((args.pack / "mounts" / "drafts" / f"{key}.code.json").read_text(encoding="utf-8"))["tack"]
        home = args.pack / "models" / "mounts" / key
        for level in ("", "_lod1", "_lod2", "_lod3"):
            whole = home / f"{key}{level}.glb"
            if not whole.exists():
                continue
            made = bare(whole.read_bytes(), tack)
            (home / f"{key}_bare{level}.glb").write_bytes(made)
            parts = [p for m in split(made)[0]["meshes"] for p in m["primitives"]]
            doc = split(made)[0]
            print(f"{key}_bare{level}: {sum(doc['accessors'][p['indices']]['count'] for p in parts) // 3} triangles, {len(made)} of {whole.stat().st_size} bytes")


if __name__ == "__main__":
    main()
