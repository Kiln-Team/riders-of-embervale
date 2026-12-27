# SPDX-License-Identifier: MIT
"""The skeleton of a film's animal as the kit's draft: every joint of the clip stands where the painted mesh has it, so the mesh and its weights fit without a change.

  python3 art/croc/bones.py <key> <animal.npz>          writes the file that mounts/drafts/<key>.json names"""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit import animal, skeleton  # noqa: E402

key, src = sys.argv[1:3]
q, d = np.load(src), animal.load(key)
joints = {str(n): (np.array(h), np.array(t)) for n, h, t in zip(q["names"], q["head"], q["tip"])}
for n, (h, t) in joints.items():
    if np.linalg.norm(t - h) < 1e-4:
        joints[n] = h, h + np.array([0, .05, 0])
for leg in d["skeleton"]["legs"]:                                  # a leg's bone ends where the next joint is, the foot's at its toes
    chain = [p[0] for p in leg["joints"]]
    for a, b in zip(chain, chain[1:]):
        joints[a] = joints[a][0], joints[b][0]
    f = joints[chain[-1]][0]
    joints[chain[-1]] = f, np.array([f[0], .02, leg["toe"]])
out = animal.MOUNTS.parent / d["model"]["file"]
skeleton.write(out, joints, d["skeleton"], key)
print(out, len(joints), "joints")
