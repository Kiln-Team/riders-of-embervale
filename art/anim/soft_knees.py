#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""The forelegs of a startle with knees that give (herd.GIVES): python3 art/anim/soft_knees.py CLIP OUT.npz

It makes the clip twice, as the horse has it and with softer knees, and writes the joints' moves from the bind pose and where the two differ. The wild pegasus takes those from here and all the rest from the
finished clip (art/pegasus/anim/unbroken.py). A program of its own, because the pegasus's scripts work with an older horse's."""
import sys
from pathlib import Path

import numpy as np

import clips
import herd
import rig as R

ROOT = Path(__file__).resolve().parents[2]
LEG = ("breast_", "upper_arm_", "forearm_", "forefoot_", "f_toe_", "f_hoof_")


def main(name, to):
    rig = R.Rig(str(ROOT / "models" / "warhorse.glb"))
    for k, leg in rig.legs.items():
        clips._P[k] = leg.pastern
    old, new = (herd.build(rig, (name,), clips, gives)[name] for gives in (None, herd.GIVES))
    joints = [j for j in old.frames[0] if j.startswith(LEG)]
    a, b = (np.array([[f[j] for j in joints] for f in c.frames]) for c in (old, new))
    assert [(s["foot"], s["at"]) for s in old.steps] == [(s["foot"], s["at"]) for s in new.steps]
    assert all(p[k]["down"] == q[k]["down"] for p, q in zip(old.info, new.info) for k in p), "a hoof stands at another time"
    np.savez(to, names=joints, M=b, other=np.abs(a - b).max((2, 3)) > 1e-9)


if __name__ == "__main__":
    main(*sys.argv[1:])
