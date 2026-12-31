# SPDX-License-Identifier: MIT
"""art/kit/thick.py KEY: how thick the left legs are, for a leg that lies on the ground (drawn.py): of every part the outermost points of its skin, metres from its joint as it stands at rest; and
the same of every joint of a chain, neck, head, jaw, tail ("joints"). Writes
KEY.thick.json beside the animal's description; again whenever its model or its skeleton changes."""
import argparse
import json
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit import glb, make  # noqa: E402
from kit import animal  # noqa: E402

WAYS = np.array([[x, y, z] for x in (-1, 0, 1) for y in (-1, 0, 1) for z in (-1, 0, 1) if (x, y, z) != (0, 0, 0)], float)


def main(key):
    rig = make.rig_of(key)
    doc, blob = glb.read(animal.root(key) / f"models/mounts/{key}/{key}.glb")
    names, V, top = np.array([doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"]]), [], []
    for p in doc["meshes"][0]["primitives"]:
        g = lambda k, r=False: glb.numbers(doc, blob, p["attributes"][k], r)
        V.append(g("POSITION").astype(float))
        J = g("JOINTS_0").astype(int)
        top.append(names[J[np.arange(len(J)), g("WEIGHTS_0", True).argmax(1)]])
    V, top, out = np.vstack(V), np.concatenate(top), {}
    outer = lambda q: np.round(q[np.unique((q @ WAYS.T).argmax(0))], 3).tolist() if len(q) else [[0, 0, 0]]
    for leg in rig.legs.values():
        if leg.side > 0:
            out[leg.row] = [outer(V[np.isin(top, part)] - joint) for joint, part in zip(leg.rest, leg.parts)]
    chained = {j for c in rig.chains for b in c.bends for j in b[4]}
    joints = {j: outer(V[top == j] - rig.p[j]) for j in rig.names if j in chained and (top == j).any()}
    to = animal.MOUNTS / "drafts" / f"{key}.thick.json"
    to.write_text("{" + ",\n".join(f'"{r}": [' + ",\n ".join(json.dumps(q) for q in v) + "]" for r, v in out.items()) + ',\n"joints": {' + ",\n ".join(f'"{j}": {json.dumps(q)}' for j, q in joints.items()) + "}}\n", encoding="utf-8")
    print(to, {r: [len(q) for q in v] for r, v in out.items()}, len(joints), "joints")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("key")
    parser.add_argument("--pack", type=Path)
    args = parser.parse_args()
    animal.use(args.pack)
    main(args.key)
