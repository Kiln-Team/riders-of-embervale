#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""The skin over the lower jaw goes with the jaw, in every finished model of the horse:

  python3 art/model/jaw.py models/wild.glb models/wild_lod1.glb ...

The teeth and gums of the lower jaw hang on its joint, but the skin over them hung on it by 0.4 to 0.75 only: with the mouth open the gums came out through the skin behind the lips. A
horse's lower jaw is one bone from the chin to below the ear, so all skin under the line of the teeth goes with it, and the cheek above that line gives.

It goes by the place on the head, which is the same on every body, whatever the horse wears and at every level, and it changes nothing but which joints a point follows: with the mouth
closed the horse looks as before, to the byte. What was laid on the skin and goes with it (the nose band) goes on doing so; the bit, the reins and the plates of the head stay as they are.
Done twice it changes nothing. The order with leg_order.py and the armours' joints does not matter; tests: test_jaw.py."""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "anim"))
import glb  # noqa: E402

SKULL = ("skull", "skull_L", "skull_R", "head", "eye_L", "eye_R", "nose_L", "nose_R")    # these move as one: rig.py
JAW = ("jaw_001", "jaw")                                                                 # and these two
NOSE = 2.117                                                                             # the tip of the nose, metres before the middle of the horse
# metres behind the tip of the nose, and there: how high the line of the teeth lies; how far below it the skin goes with the jaw altogether, and how far above it not at all. In front of
# the corner of the mouth (0.14) only the chin: the lips part as they always did, and the upper one hangs over the lower
LINE = np.array([(.04, 2.100, .060, -.040), (.07, 2.105, .035, -.018), (.10, 2.122, .040, -.025), (.14, 2.155, .045, -.010), (.18, 2.190, .020, .045), (.24, 2.235, .020, .060), (.30, 2.265, .020, .080), (.40, 2.290, .020, .100), (.60, 2.320, .020, .100)])
ENDS = (.48, .62)                                                                        # and here, below the ear, the throat begins
KIND = {5121: "<u1", 5123: "<u2", 5125: "<u4", 5126: "<f4"}


def ease(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def goes(P):
    """How much of the skin at these places goes with the jaw, 0 to 1."""
    back = NOSE - P[:, 2]
    line, under, over = (np.interp(back, LINE[:, 0], LINE[:, k]) for k in (1, 2, 3))
    return ease(line + over, line - under, P[:, 1]) * ease(ENDS[1], ENDS[0], back) * (back > 0)


def view(doc, blob, i):
    a = doc["accessors"][i]
    v = doc["bufferViews"][a["bufferView"]]
    n = {"VEC3": 3, "VEC4": 4}[a["type"]]
    if v.get("byteStride"):
        raise ValueError("the points lie between others")
    return np.frombuffer(blob, KIND[a["componentType"]], a["count"] * n, v.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(-1, n)


def mend(P, J, W, names, skin):
    """New (J, W): joints and weights (sum 1) of points that follow the jaw as goes() says, never less than before. skin: this is the horse's own skin, not something on it."""
    J, W = J.copy(), W.copy()
    skull, jaw = np.isin(J, [names.index(n) for n in SKULL]) & (W > 0), np.isin(J, [names.index(n) for n in JAW]) & (W > 0)
    s, w = (W * skull).sum(1), (W * jaw).sum(1)
    want = goes(P) * (s + w)
    on = (s > 0) & (want > w + 2e-3)
    if not skin:                                       # on the skin and going with it: it has something of the jaw and of the skull's own joints ("head" alone is a rein)
        on &= (w > 0) & ((W * (skull & (J != names.index("head")))).sum(1) > 0)
    for i in np.nonzero(on)[0]:
        if not jaw[i].any():                           # no joint of the jaw yet: a free place, or the least of the skull's, whose others take over its weight
            free = np.nonzero(W[i] <= 0)[0]
            at = free[0] if len(free) else min(np.nonzero(skull[i])[0], key=lambda k: W[i, k])
            skull[i, at] = False
            if not skull[i].any():                     # it was the only one: all four are taken, the jaw comes in place of the least of the others, if that is next to nothing
                skull[i, at] = True
                continue
            J[i, at], W[i, at], jaw[i, at] = names.index(JAW[0]), 0, True
        W[i, skull[i]] *= (s[i] + w[i] - want[i]) / W[i, skull[i]].sum()
        k = np.nonzero(jaw[i])[0]
        W[i, k] = W[i, k] * want[i] / w[i] if w[i] > 0 else want[i] / len(k)
    return J, W, on


def whole(W, top):
    """Weights as whole numbers that add up to `top` exactly."""
    R = np.floor(W / W.sum(1, keepdims=True) * top).astype(np.int64)
    R[np.arange(len(R)), W.argmax(1)] += top - R.sum(1)
    return R


def level(path):
    """Mends one file in place; how many points it changed."""
    doc, blob = glb.read(path)
    out = bytearray(blob)
    names = [doc["nodes"][i]["name"] for i in doc["skins"][0]["joints"]] if doc.get("skins") and doc.get("meshes") else []
    if "jaw" not in names:                             # the horn, the clips
        return 0
    changed = 0
    for mesh in doc["meshes"]:
        for part in mesh["primitives"]:
            a = part["attributes"]
            kind = doc["materials"][part["material"]]["name"]
            if kind in ("WH_Mouth", "WH_Eye", "WH_Hoof") or "WEIGHTS_0" not in a:
                continue
            P, J, raw = (view(doc, blob, a[k]) for k in ("POSITION", "JOINTS_0", "WEIGHTS_0"))
            top = {"<u1": 255, "<u2": 65535}.get(raw.dtype.str.replace("|", "<"), 1)
            W = raw / raw.sum(1, keepdims=True, dtype=float)
            j, w, on = mend(P.astype(float), J, W, names, kind == "WH_Coat")
            if on.any():
                j, w = np.where(on[:, None], j, J).astype(J.dtype), np.where(on[:, None], w if top == 1 else whole(w, top), raw).astype(raw.dtype)
                for k, new in (("JOINTS_0", j), ("WEIGHTS_0", w)):
                    acc = doc["accessors"][a[k]]
                    at = doc["bufferViews"][acc["bufferView"]].get("byteOffset", 0) + acc.get("byteOffset", 0)
                    out[at:at + new.nbytes] = new.tobytes()
                changed += int(on.sum())
    if changed:
        data = Path(path).read_bytes()
        n = len(data) - len(blob)
        if data[n:] != blob:
            raise ValueError(f"{path}: something stands behind the mesh")
        Path(path).write_bytes(data[:n] + bytes(out))
    return changed


if __name__ == "__main__":
    for p in sys.argv[1:]:
        n = level(p)
        print(p, f"{n} points go with the jaw now" if n else "stays as it is")
