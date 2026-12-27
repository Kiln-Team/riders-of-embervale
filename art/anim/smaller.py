#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""The same clips in less room. The files of clips travel in the package, because Kiln cooks them on every player's PC. art/anim/armour_joints.py ends with this: it is the last thing that
happens to a file of clips, for the joint script needs a number for every joint in every frame.

  python3 art/anim/smaller.py models/warhorse-clips.glb ...        a finished file; a second time changes nothing

A joint that stands still for a whole clip keeps one key, and none where it stands as in the skeleton: the cook makes the same bytes of it. Turns become 16-bit numbers, places go in steps
of 1/131072 m. That is not the same to the byte any more, but as close to the generators' numbers as before: the cook itself rounds more than this."""
import sys

import numpy as np

import glb

REST = {"translation": (0, 0, 0), "rotation": (0, 0, 0, 1), "scale": (1, 1, 1)}
STEPS = 131072      # to the metre: such numbers end in noughts, and pack well


def smaller(path):
    doc, blob = glb.read(path)
    out, views, accessors, seen, moved = bytearray(), [], [], {}, {}

    def put(x, kind, **more):
        """An accessor of these numbers; the same numbers once."""
        key = (x.tobytes(), x.dtype.str, kind, tuple(sorted(more)))
        if key not in seen:
            out.extend(b"\0" * (-len(out) % 4))
            views.append({"buffer": 0, "byteOffset": len(out), "byteLength": x.nbytes})
            out.extend(x.tobytes())
            accessors.append({"bufferView": len(views) - 1, "componentType": glb.CODES[x.dtype.str], "count": len(x), "type": kind, **more})
            seen[key] = len(accessors) - 1
        return seen[key]

    def move(i):
        """Whatever is no clip stays as it is."""
        if i not in moved:
            a = doc["accessors"][i]
            moved[i] = put(glb.numbers(doc, blob, i), a["type"], **{k: a[k] for k in ("min", "max", "normalized") if k in a})
        return moved[i]

    if doc.get("meshes"):
        raise ValueError(f"{path} holds a mesh: this is for files of clips")
    for s in doc.get("skins", []):
        s["inverseBindMatrices"] = move(s["inverseBindMatrices"])
    for clip in doc["animations"]:
        samplers, channels, had, longest = [], [], {}, 0
        end = max(len(glb.numbers(doc, blob, s["input"])) for s in clip["samplers"])
        for c in clip["channels"]:
            s, to = clip["samplers"][c["sampler"]], c["target"]
            assert s.get("interpolation", "LINEAR") == "LINEAR", (clip["name"], to)
            t, was, what = glb.numbers(doc, blob, s["input"]), glb.numbers(doc, blob, s["output"]), to["path"]
            x, more = was, {}
            if what == "rotation":
                if x.dtype.str != "<i2":
                    x = np.round(np.clip(x / np.linalg.norm(x, axis=1, keepdims=True), -1, 1) * 32767).astype("<i2")
                more["normalized"] = True
            elif what == "translation":
                x = (np.round(x.astype(np.float64) * STEPS) / STEPS).astype("<f4")
            if (x == x[0]).all():
                rest = np.array(doc["nodes"][to["node"]].get(what, REST[what]), np.float64)
                if (was == rest.astype(np.float32)).all() or ((x[0] / 32767 == rest) if more else (x[0] == rest.astype(np.float32))).all():
                    continue
                t, x = t[:1], x[:1]
            longest = max(longest, len(t))
            pair = put(t, "SCALAR", min=[float(t[0, 0])], max=[float(t[-1, 0])]), put(x, "VEC4" if more else "VEC3", **more)
            if pair not in had:
                had[pair] = len(samplers)
                samplers.append({"input": pair[0], "output": pair[1]})
            channels.append({"sampler": had[pair], "target": to})
        assert longest == end, f"{clip['name']}: nothing moves to its end, so its length would be lost"
        clip["samplers"], clip["channels"] = samplers, channels
    doc["accessors"], doc["bufferViews"] = accessors, views
    doc["asset"].get("extras", {}).pop("armourJoints", None)        # where they begin in the numbers (art/anim/armour_joints.py): no longer true
    if not doc["asset"].get("extras", True):
        del doc["asset"]["extras"]
    glb.write(path, doc, bytes(out))


if __name__ == "__main__":
    for path in sys.argv[1:]:
        smaller(path)
