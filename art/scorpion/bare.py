# SPDX-License-Identifier: MIT
"""The wild scorpion's model: the finished one without its tack, in all four levels. Shell, legs, bristles, joints and weights are the finished files' own bytes.

  python3 art/scorpion/bare.py [folder]        models/mounts/scorpion: scorpion.glb -> scorpion_bare.glb, scorpion_lod1.glb -> scorpion_bare_lod1.glb ...

The shell under the saddle is whole (out/mounts/scorpion/bare/under.py), so nothing has to be put there."""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit import glb                                                                    # noqa: E402


def without(doc, blob, word="tack"):
    """-> (doc, blob) without the parts whose material has that word in its name, and without their numbers."""
    gone = {i for i, m in enumerate(doc["materials"]) if word in m["name"]}
    assert gone, f"no {word} in it"
    stay = [i for i in range(len(doc["materials"])) if i not in gone]
    for mesh in doc["meshes"]:
        mesh["primitives"] = [dict(p, material=stay.index(p["material"])) for p in mesh["primitives"] if p["material"] not in gone]
    doc["materials"] = [doc["materials"][i] for i in stay]
    used = sorted({i for m in doc["meshes"] for p in m["primitives"] for i in (*p["attributes"].values(), p["indices"])} | {s["inverseBindMatrices"] for s in doc["skins"]})
    out, views, accessors = b"", [], []
    for i in used:
        a = doc["accessors"][i]
        v = doc["bufferViews"][a["bufferView"]]
        out += b"\0" * (-len(out) % 4)
        views.append(dict(v, byteOffset=len(out)))
        accessors.append(dict(a, bufferView=len(views) - 1))
        out += blob[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]]
    for m in doc["meshes"]:
        for p in m["primitives"]:
            p["attributes"], p["indices"] = {k: used.index(i) for k, i in p["attributes"].items()}, used.index(p["indices"])
    for s in doc["skins"]:
        s["inverseBindMatrices"] = used.index(s["inverseBindMatrices"])
    return dict(doc, bufferViews=views, accessors=accessors), out


if __name__ == "__main__":
    home = Path(sys.argv[1] if len(sys.argv) > 1 else Path(__file__).resolve().parents[2] / "models/mounts/scorpion")
    for level in ("", "_lod1", "_lod2", "_lod3"):
        doc, blob = glb.read(home / f"scorpion{level}.glb")
        new, less = without(doc, blob)
        glb.write(home / f"scorpion_bare{level}.glb", new, less)
        print(f"scorpion_bare{level}.glb:", {new["materials"][p["material"]]["name"]: new["accessors"][p["indices"]]["count"] // 3 for m in new["meshes"] for p in m["primitives"]}, f"{(home / f'scorpion_bare{level}.glb').stat().st_size / 1e6:.2f} MB")
