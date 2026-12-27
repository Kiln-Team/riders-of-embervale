# SPDX-License-Identifier: MIT
"""Writes a skeleton as a .glb out of a list of joints: where each stands and where its bone ends. That is all the kit needs to make an animal walk; the mesh can come later.

    skeleton.write("models/leopard.glb", {"pelvis": ((0, 1.32, -.85), (0, 1.32, -.60)), ...}, animal["skeleton"])

Every joint hangs on `root`, so two gaits mix as places and a foot halfway between them is halfway between two places. Only the joints of the chains in `hang` hang on each other,
the tail above all: a pose laid over it (the tail down, under a gate) then goes with the body.
A leg's joints point their -x axis along the bone, as the game's foot solver wants it; all others stand as the world does. Each foot gets its second joint, the sole."""
import struct

import numpy as np

from . import glb
from .space import quat, unit


def aimed(d):
    """Axes with -x along d and z ahead, or up where the bone itself goes ahead."""
    x = -unit(np.asarray(d, float))
    z = np.array([0, 0, 1.0]) if abs(x[2]) < .85 else np.array([0, 1.0, 0])
    z = unit(z - x * (z @ x))
    return np.column_stack([x, np.cross(z, x), z])


def write(path, joints, skeleton, name="skeleton"):
    """joints: name -> (where it stands, where its bone ends); the x of the glTF, + to the animal's left."""
    root = skeleton["root"]
    legs = {part[0]: leg for leg in skeleton["legs"] for part in leg["joints"]}
    soles = {leg["sole"]: leg["joints"][-1][0] for leg in skeleton["legs"] if leg.get("sole")}
    hangs = {b: a for c in skeleton.get("hang", []) for a, b in zip([q["at"] for q in skeleton["chains"][c]["bends"]], [q["at"] for q in skeleton["chains"][c]["bends"]][1:])}
    place = {n: tuple(np.asarray(p, float) for p in v) for n, v in joints.items() if n != root}
    place |= {s: place[j] for s, j in soles.items()}
    names = [root, *place]
    nodes = [{"name": root}]
    bind = [np.eye(4)]
    for n, (p, tip) in place.items():
        M = np.eye(4)
        M[:3, :3], M[:3, 3] = aimed(tip - p) if n in legs else np.eye(3), p
        bind.append(np.linalg.inv(M))
        nodes.append({"name": n, "translation": [float(v) for v in p - (place[hangs[n]][0] if n in hangs else 0)], "rotation": [float(v) for v in quat(M[:3, :3])]})
    for i, n in enumerate(names[1:], 1):
        nodes[names.index(hangs.get(n, root))].setdefault("children", []).append(i)
    data = b"".join(struct.pack("<16f", *M.T.flatten()) for M in bind)
    doc = {"asset": {"version": "2.0", "generator": "art/kit/skeleton.py"}, "scene": 0, "scenes": [{"nodes": [0]}], "nodes": nodes,
           "skins": [{"name": name, "joints": list(range(len(nodes))), "skeleton": 0, "inverseBindMatrices": 0}],
           "accessors": [{"bufferView": 0, "componentType": 5126, "count": len(nodes), "type": "MAT4"}], "bufferViews": [{"buffer": 0, "byteOffset": 0, "byteLength": len(data)}]}
    glb.write(path, doc, data)
