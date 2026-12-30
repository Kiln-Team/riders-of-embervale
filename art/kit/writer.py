# SPDX-License-Identifier: MIT
"""Writes the clips of an animal: a .glb of the skeleton and its clips, no mesh, and beside it when each foot lands and what is heard.

The description, "moments": kind of moment -> where in the body it is: `joint`, `at` (a place in the body at rest, or the joint whose place it is; without it the joint's own), `ground`: straight
below on the ground, `feet`: {clip: legs}, in the middle of these feet. "else": all other kinds."""
import numpy as np

from . import clipfile, glb
from .gait import FPS
from .space import at, mat, quat


def parents_of(doc, rig):
    """joint -> its parent joint, or the standing frame of whatever holds the first joint. All hang on `root` (art/model/leg_order.py)."""
    nodes = doc["nodes"]
    parent = {c: i for i, n in enumerate(nodes) for c in n.get("children", [])}
    by = {j: n for n, j in zip(rig.names, rig.joints)}

    def world(i):
        n = nodes[i]
        M = np.eye(4)
        M[:3, :3] = mat(np.array(n.get("rotation", [0, 0, 0, 1]), float)) * np.array(n.get("scale", [1, 1, 1]), float)
        M[:3, 3] = n.get("translation", [0, 0, 0])
        return world(parent[i]) @ M if i in parent else M
    return {n: by[parent[j]] if parent.get(j) in by else world(parent[j]) if j in parent else np.eye(4) for j, n in by.items()}


def tracks(rig, parents, clip):
    """name -> (translations, rotations) in the space of the joint it hangs on, quaternions kept on one side. `root` stands still in every clip, so that the track of a joint on it is its place
    in the body: clips mix as places, and only then the graph converts them to parent-local joints."""
    out = {}
    root = rig.animal["skeleton"]["root"]
    turned = None if np.allclose(rig.rest[root], np.eye(4)) else np.linalg.inv(rig.rest[root])            # the pegasus's root is
    for n in rig.names:
        t, q, last, up = [], [], None, parents[n]
        for f in clip.frames:
            L = f[n] @ rig.rest[n] if n != root else rig.rest[n]
            if n != root and up != root:
                L = np.linalg.inv(f[up] @ rig.rest[up]) @ L
            elif n != root and turned is not None:
                L = turned @ L
            t.append(L[:3, 3])
            x = quat(L[:3, :3])
            if last is not None and np.dot(x, last) < 0:
                x = -x
            q.append(x)
            last = x
        out[n] = (np.array(t, np.float32), np.array(q, np.float32))
    return out | {leg["sole"]: out[leg["joints"][-1][0]] for leg in rig.animal["skeleton"]["legs"] if leg.get("sole")}


def write(model, out, built, rig, made_by="art/kit/make.py"):
    doc, blob = glb.armature_doc(model)
    blob = bytearray(blob)
    nodes = {n.get("name"): i for i, n in enumerate(doc["nodes"])}
    parents = parents_of(doc, rig)
    doc["animations"] = []

    def accessor(a, kind, mm=False):
        while len(blob) % 4:
            blob.append(0)
        doc["bufferViews"].append({"buffer": 0, "byteOffset": len(blob), "byteLength": a.nbytes})
        blob.extend(a.astype("<f4").tobytes())
        acc = {"bufferView": len(doc["bufferViews"]) - 1, "componentType": 5126, "count": len(a), "type": kind}
        if mm:
            acc["min"], acc["max"] = [float(a.min())], [float(a.max())]
        doc["accessors"].append(acc)
        return len(doc["accessors"]) - 1
    times = {}
    for name in sorted(built):
        c = built[name]
        n = len(c.frames)
        if n not in times:
            times[n] = accessor((np.arange(n) / FPS).astype(np.float32).reshape(-1), "SCALAR", True)
        samplers, channels = [], []
        for j, (t, q) in tracks(rig, parents, c).items():
            for path, a, kind in (("translation", t, "VEC3"), ("rotation", q, "VEC4")):
                still = np.abs(a - a[0]).max() < 1e-7
                samplers.append({"input": times[n], "interpolation": "LINEAR", "output": accessor(a, kind)} if not still else
                                {"input": times[n], "interpolation": "LINEAR", "output": accessor(np.repeat(a[:1], n, 0), kind)})
                channels.append({"sampler": len(samplers) - 1, "target": {"node": nodes[j], "path": path}})
        doc["animations"].append({"name": name, "samplers": samplers, "channels": channels})
    doc["buffers"] = [{"byteLength": len(blob)}]
    doc["asset"]["generator"] = made_by
    glb.write(out, doc, bytes(blob))
    return doc


def check(path, built, rig):
    """Read the file back: every joint has to stand where the generator put it, and `root` still."""
    f = clipfile.File(path, rig)
    root = rig.animal["skeleton"]["root"]
    for name, c in built.items():
        some = [len(c.frames) // 3, len(c.frames) // 2]
        for n, W in f.worlds(name, rig.names, only=some).items():
            off = max(np.abs(M - (c.frames[i][n] if n != root else np.eye(4)) @ rig.rest[n]).max() for M, i in zip(W, some))
            assert off < 2e-4, f"{name}: {n} is {off:.4f} off in the file"


def game(p):
    """Model space to the game's axes: x to the horse's right, y up, z forward."""
    return [round(-float(p[0]), 3), round(float(p[1]), 3), round(float(p[2]), 3)]


def place_of(rig, clip, frame, kind):
    """Where a moment of this kind is in the picture `frame` (model space): the description's "moments"."""
    table = rig.animal["moments"]
    q = table.get(kind, table["else"])
    if clip in q.get("feet", {}):
        P = [at(frame[rig.legs[k].parts[-1][0]], rig.legs[k].T) for k in q["feet"][clip]]
        return sum(P[1:], P[0]) / len(P)
    j, where = q.get("joint", table["else"]["joint"]), q.get("at")
    p = at(frame[j], rig.p[j] if where is None else rig.p[where] if isinstance(where, str) else np.array(where, float) * [-1, 1, 1])
    return np.array([p[0], 0, p[2]]) if q.get("ground") else p


def footfalls(built, rig, comment):
    out = {"comment": comment, "clips": {}}
    for name in sorted(built):
        c = built[name]
        e = {"seconds": round(c.seconds, 4), "loop": c.loop}
        if c.stride:
            e["stride"] = round(c.stride, 4)
        if any(c.speed):
            e["groundSpeed"] = {k: v for k, v in (("forward", round(c.speed[1], 3)), ("right", round(-c.speed[0], 3)), ("turnLeftDegrees", round(c.speed[2], 1))) if v}
        for k in rig.legs:
            e[k] = [{"at": s["at"], "strength": round(s["strength"], 2), "pos": game(s["pos"])} for s in c.steps if s["foot"] == k]
        ms = []
        for m in c.moments:
            q = dict(m)
            q["pos"] = game(q["pos"] if "pos" in q else place_of(rig, name, c.frames[min(round(m["at"] * FPS), len(c.frames) - 1)], m["kind"]))
            ms.append(q)
        e["moments"] = sorted(ms, key=lambda q: q["at"])
        out["clips"][name] = e
    return out
