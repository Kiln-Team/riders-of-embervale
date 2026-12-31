# SPDX-License-Identifier: MIT
"""The skeleton of the salamander as the kit's draft, and how thick its limbs are, both out of the clay: every joint stands where the clay has it, so mesh and weights fit without a change.

  python3 art/salamander/bones.py <animal.npz>          writes mounts/drafts/salamander.glb and salamander.thick.json (for legs that lie on the ground, kit/drawn.py)"""
import json
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit import animal, make, skeleton  # noqa: E402

KEY = "salamander"
WAYS = np.array([[x, y, z] for x in (-1, 0, 1) for y in (-1, 0, 1) for z in (-1, 0, 1) if (x, y, z) != (0, 0, 0)], float)


def bones(q, d):
    joints = {str(n): (np.array(h, float), np.array(t, float)) for n, h, t in zip(q["names"], q["head"], q["tip"])}
    for leg in d["skeleton"]["legs"]:                                  # a leg's bone ends where the next joint is, the foot's at its toes
        chain = [p[0] for p in leg["joints"]]
        for a, b in zip(chain, chain[1:]):
            joints[a] = joints[a][0], joints[b][0]
        f = joints[chain[-1]][0]
        joints[chain[-1]] = f, np.array([f[0], .02, leg["toe"]])
    out = animal.MOUNTS.parent / d["model"]["file"]
    skeleton.write(out, joints, d["skeleton"], KEY)
    print(out, len(joints), "joints")


def thick(q):
    """As kit/thick.py, out of the clay instead of the painted model."""
    rig = make.rig_of(KEY, pack=make.ROOT / "packs/heights")
    names, V, J, W = np.array([str(n) for n in q["names"]]), q["clay.P"].astype(float), q["clay.J"].astype(int), q["clay.W"]
    top = names[J[np.arange(len(J)), W.argmax(1)]]
    near = {n: q_["of"][-1][0] for n, q_ in rig.animal["skeleton"]["between"].items()}                  # skin between two bones counts for the lower one, a toe for its foot
    top = np.array([near.get(n.replace("_pad", "_toe"), n) for n in top])
    outer = lambda p: np.round(p[np.unique((p @ WAYS.T).argmax(0))], 3).tolist() if len(p) else [[0, 0, 0]]  # noqa: E731
    out = {leg.row: [outer(V[np.isin(top, part)] - joint) for joint, part in zip(leg.rest, leg.parts)] for leg in rig.legs.values() if leg.side > 0}
    chained = {j for c in rig.chains for b in c.bends for j in b[4]}
    joints = {j: outer(V[top == j] - rig.p[j]) for j in rig.names if j in chained and (top == j).any()}
    to = animal.MOUNTS / "drafts" / f"{KEY}.thick.json"
    to.write_text("{" + ",\n".join(f'"{r}": [' + ",\n ".join(json.dumps(p) for p in v) + "]" for r, v in out.items()) + ',\n"joints": {' + ",\n ".join(f'"{j}": {json.dumps(p)}' for j, p in joints.items()) + "}}\n", encoding="utf-8")
    print(to, {r: [len(p) for p in v] for r, v in out.items()}, len(joints), "joints")


if __name__ == "__main__":
    animal.use(make.ROOT / "packs/heights")
    clay = np.load(sys.argv[1])
    bones(clay, animal.load(KEY))
    thick(clay)
