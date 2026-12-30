#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Puts the joints of a model in order for legs that find the ground (feet in blocks/animations.json):

  python3 art/model/leg_order.py models/warhorse.glb models/warhorse_lod1.glb ...

Every joint hangs on `root`, and `root` neither stands off nor turns: what a clip says of a joint is its place in the body. So clips mix as places, not as angles, and a hoof
halfway between two gaits is halfway between two places. Below each leg's first joint come the ones under it: only after the mixing the cooked skeleton hangs them on each other,
and the engine wants a joint after the one it hangs on. The mesh and its weights stay as they are.

Each hoof also gets a second joint, its sole (rig.py, SOLES): the place the clip gives the hoof, whatever the ground does with the leg. How far the two are apart tells how high the
ground is under that hoof (src/HorseSprings.cs).

And the leg's bones lie along their joints' own x axis, from the shoulder or the hip to the joint above the fetlock. That is no matter of taste: the game's solver builds each joint it
turns anew, its x axis towards the next joint. Joints whose bones lie along another axis come out turned by the angle between the two, and the legs stand off sideways. Done twice it
changes nothing."""
import struct
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "anim"))
import glb  # noqa: E402
import rig as R  # noqa: E402

LEGS = [tuple(part[0] for part in leg["joints"]) for leg in R.HORSE["skeleton"]["legs"]]


def hangs_on(names):
    """joint -> the joint it hangs on once the clips are mixed; every other one stays on root."""
    up = {j: a for leg in LEGS for a, j in zip(leg, leg[1:])}
    up.update({f"{j}_001": j for leg in LEGS for j in leg if f"{j}_001" in names})
    return up


def order(names):
    """The joints on root: as they were, with every leg in one piece where its first joint was."""
    up = hangs_on(names)
    out = []

    def take(j):
        out.append(j)
        for c in [n for n in names if up.get(n) == j]:
            take(c)
    for n in names:
        if n not in up:
            take(n)
    return out


def aimed(M, to):
    """The joint M, its x axis along the bone that ends at `to`, turned no further about it than that takes. The game mirrors x (glTF is right-handed), so here the axis points away."""
    x = np.asarray(M[:3, 3] - to, float)
    x /= np.linalg.norm(x)
    if x @ M[:3, 0] > 1 - 1e-9:
        return M
    z = M[:3, 2] - (M[:3, 2] @ x) * x
    assert np.linalg.norm(z) > 0.5, "the leg's bone lies along the joint's z axis, which has to point ahead"
    z /= np.linalg.norm(z)
    out = M.copy()
    out[:3, :3] = np.column_stack([x, np.cross(z, x), z])
    return out


def trs(M):
    s = np.linalg.norm(M[:3, :3], axis=0)
    q = R.quat(M[:3, :3] / s)
    out = {"translation": [float(v) for v in M[:3, 3]], "rotation": [float(v) for v in q]}
    return out if np.abs(s - 1).max() < 1e-5 else dict(out, scale=[float(v) for v in s])


def grow(doc, blob, skin, like, joint):
    """One more joint for the skin, bound where another one is."""
    a = doc["accessors"][skin["inverseBindMatrices"]]
    v = doc["bufferViews"][a["bufferView"]]
    from_, wide = v.get("byteOffset", 0) + a.get("byteOffset", 0), v.get("byteStride", 64)
    all_ = b"".join(bytes(blob[from_ + i * wide:from_ + i * wide + 64]) for i in [*range(a["count"]), skin["joints"].index(like)])
    if v["byteLength"] == a["count"] * 64 and v.get("byteOffset", 0) + v["byteLength"] == len(blob):
        del blob[v.get("byteOffset", 0):]                                              # ours from the last joint: no copy stays behind
    else:
        blob.extend(b"\0" * (-len(blob) % 4))
        doc["bufferViews"].append({"buffer": 0})
        a["bufferView"] = len(doc["bufferViews"]) - 1
        v = doc["bufferViews"][-1]
    v.update(byteOffset=len(blob), byteLength=len(all_))
    v.pop("byteStride", None)
    a.update(byteOffset=0, count=a["count"] + 1)
    blob.extend(all_)
    doc["buffers"][0]["byteLength"] = len(blob)
    skin["joints"].append(joint)


def level(path):
    doc, blob = glb.read(path)
    nodes, blob = doc["nodes"], bytearray(blob)
    parent = {c: i for i, n in enumerate(nodes) for c in n.get("children", [])}
    skin = doc["skins"][0]
    assert len(doc["skins"]) == 1, path
    by = {nodes[j]["name"]: j for j in skin["joints"]}

    def world(i):
        n = nodes[i]
        M = np.eye(4)
        M[:3, :3] = R.mat(np.array(n.get("rotation", [0, 0, 0, 1]), float)) * np.array(n.get("scale", [1, 1, 1]), float)
        M[:3, 3] = n.get("translation", [0, 0, 0])
        return world(parent[i]) @ M if i in parent else M
    at = {n: world(j) for n, j in by.items()}
    root = by["root"]
    assert np.abs(world(parent[root]) - np.eye(4)).max() < 1e-6 if root in parent else True, "the armature itself has to stand at the origin"
    joints = [nodes[c]["name"] for c in nodes[root]["children"] if c in by.values()]
    joints += [n for n in by if n != "root" and n not in joints]
    joints += [sole for sole in R.SOLES.values() if sole not in by]
    done = order(joints)
    before = [nodes[root].get("rotation", [0, 0, 0, 1])[3], joints, any(by.get(n) not in nodes[root]["children"] for n in joints)]
    turned = {j: aimed(at[j], at[to][:3, 3]) for leg in LEGS for j, to in zip(leg[:3], leg[1:])}
    turned = {j: M for j, M in turned.items() if M is not at[j]}
    if before == [1, done, False] and not turned:
        return False
    a = doc["accessors"][skin["inverseBindMatrices"]]
    v = doc["bufferViews"][a["bufferView"]]
    for j, M in turned.items():
        k = v.get("byteOffset", 0) + a.get("byteOffset", 0) + skin["joints"].index(by[j]) * v.get("byteStride", 64)
        back = np.array(struct.unpack_from("<16f", blob, k), float).reshape(4, 4).T
        struct.pack_into("<16f", blob, k, *(np.linalg.inv(M) @ at[j] @ back).T.ravel())       # the mesh stays where it is
        at[j] = M
    for hoof, sole in R.SOLES.items():
        if sole not in by:
            nodes.append({"name": sole})
            by[sole], at[sole] = len(nodes) - 1, at[hoof]
            grow(doc, blob, skin, by[hoof], by[sole])
    for n, j in by.items():
        nodes[j].pop("children", None)
        nodes[j].pop("matrix", None)
        nodes[j].pop("scale", None)
        nodes[j].update(trs(at[n]) if n != "root" else {"translation": [0, 0, 0], "rotation": [0, 0, 0, 1]})
    nodes[root]["children"] = [by[n] for n in done]
    # root's inverse bind matrix: root is the space of the model now
    a = doc["accessors"][skin["inverseBindMatrices"]]
    v = doc["bufferViews"][a["bufferView"]]
    k = v.get("byteOffset", 0) + a.get("byteOffset", 0) + skin["joints"].index(root) * v.get("byteStride", 64)
    struct.pack_into("<16f", blob, k, *np.eye(4).ravel())
    glb.write(path, doc, bytes(blob))
    return True


if __name__ == "__main__":
    for p in sys.argv[1:]:
        print(p, "in order now" if level(p) else "was in order")
