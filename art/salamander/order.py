#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""The last step on the salamander's finished files: its joints hang on each other as its body does, and its clips get small.

  python3 art/salamander/order.py [--check] [FILE.glb ...]

First its legs, for Kiln's foot solver: that is art/kit/leg_order.py, only that the legs come from the draft (packs/heights/mounts/drafts/salamander.json).
Then the rest of it (hangs.py). On rock the graph bends its back, its neck and its tail over every clip (blocks/salamander.animations.json, the layers "bends"), and
each of those layers turns one or two joints: whatever is before a bend of the back, legs and toes and eyes, has to hang on it, or it stays behind. All of it
stays where it was in the model and in every picture of every clip. A file that is done already stays as it is, so it can run after every build."""
import argparse
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "art" / "kit"))
import leg_order as kit  # noqa: E402
from hangs import UP  # noqa: E402

KEY = "salamander"
PACK = ROOT / "packs/heights"


def hang(path, check_only=False):
    """Hangs the joints of this file as UP says. False: they do already."""
    doc, blob = kit.glb.read(path)
    nodes, by = doc["nodes"], {n["name"]: i for i, n in enumerate(doc["nodes"]) if "name" in n}
    was, worlds = kit.compute_worlds(nodes)
    want = {by[joint]: by[on] for joint, on in UP.items()}
    if all(was.get(i) == on for i, on in want.items()):
        return False
    if check_only:
        return True
    now = {**was, **want}
    anims, old = doc.get("animations", []), bytes(blob)
    blob = bytearray(blob)

    def add(x, kind):
        blob.extend(b"\0" * (-len(blob) % 4))
        doc["bufferViews"].append({"buffer": 0, "byteOffset": len(blob), "byteLength": x.nbytes})
        blob.extend(x.tobytes())
        doc["accessors"].append({"bufferView": len(doc["bufferViews"]) - 1, "componentType": kit.glb.CODES[x.dtype.str], "count": len(x), "type": kind})
        return len(doc["accessors"]) - 1

    for clip in anims:
        has = {(c["target"]["node"], c["target"]["path"]): clip["samplers"][c["sampler"]] for c in clip["channels"]}
        grid = max((s["input"] for s in clip["samplers"]), key=lambda a: doc["accessors"][a]["count"])
        t = kit.glb.numbers(doc, old, grid).reshape(-1).astype(float)

        def track(i, what):
            """What a joint does in this clip, against the joint it hung on."""
            if (i, what) not in has:
                return np.repeat(np.array(nodes[i].get(what, kit.REST[what]), float)[None], len(t), 0)
            s = has[i, what]
            x = kit.glb.numbers(doc, old, s["output"])
            x = x / 32767 if x.dtype == np.int16 else x.astype(float)
            return kit.sample_track(kit.glb.numbers(doc, old, s["input"]).reshape(-1).astype(float), x, t, what == "rotation")
        places = {}

        def place(i):
            """Where a joint is in the body, in every picture."""
            if i not in places:
                move, turn = track(i, "translation"), kit.q_to_mat_batch(track(i, "rotation"))
                if i in was:
                    at, on = place(was[i])
                    move, turn = at + np.einsum("nij,nj->ni", on, move), on @ turn
                places[i] = move, turn
            return places[i]
        clip["channels"] = [c for c in clip["channels"] if c["target"]["node"] not in want]
        for i, on in want.items():
            (at, turn), (at_on, turn_on) = place(i), place(on)
            back = np.transpose(turn_on, (0, 2, 1))
            for what, x, kind in (("translation", np.einsum("nij,nj->ni", back, at - at_on), "VEC3"), ("rotation", kit.mat_to_q_batch(back @ turn), "VEC4")):
                clip["samplers"].append({"input": grid, "output": add(x.astype("<f4"), kind), "interpolation": "LINEAR"})
                clip["channels"].append({"sampler": len(clip["samplers"]) - 1, "target": {"node": i, "path": what}})

    for i, on in want.items():
        nodes[was[i]]["children"].remove(i)
        nodes[on].setdefault("children", []).append(i)
        for what in ("translation", "rotation", "scale", "matrix"):
            nodes[i].pop(what, None)
        nodes[i].update(kit.trs(np.linalg.inv(worlds[on]) @ worlds[i]))
    for n in nodes:
        if n.get("children") == []:
            del n["children"]
    after, stands = kit.compute_worlds(nodes)
    assert all(after.get(i) == now.get(i) for i in range(len(nodes))) and all(np.abs(stands[i] - worlds[i]).max() < 1e-5 for i in worlds), path
    doc["buffers"][0]["byteLength"] = len(blob)
    kit.glb.write(path, doc, bytes(blob))
    if anims:
        kit.compact_clips(path)
    return True


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--check", action="store_true")
    ap.add_argument("files", nargs="*", type=Path)
    a = ap.parse_args()
    how = kit.mount_legs(KEY, PACK)
    files = a.files or [*kit.files_for(KEY, PACK), *sorted((PACK / "art/full/models/mounts" / KEY).rglob("*.glb"))]
    n = 0
    for p in files:
        size = p.stat().st_size
        legs = kit.convert_file(p, *how, check_only=a.check)
        if hang(p, a.check) or legs:
            n += 1
            print(f"{p.name}: {'not done yet' if a.check else f'{size / 1e6:.1f} -> {p.stat().st_size / 1e6:.1f} MB'}")
    print(f"{n} of {len(files)} files {'to do' if a.check else 'done now, the others were'}")
    return bool(a.check and n)


if __name__ == "__main__":
    sys.exit(main())
