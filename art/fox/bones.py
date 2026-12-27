# SPDX-License-Identifier: MIT
"""The fox's skeleton as the kit reads it (mounts/drafts/fox.glb), out of the table of measures its clay is sculpted on (shapes.py).

  python3 art/fox/bones.py            writes the skeleton and prints where hips, shoulders, head and seat are"""
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "art"), str(ROOT / "art/fox")]
import shapes  # noqa: E402
from kit import animal, skeleton  # noqa: E402

BUILD = "e"


def joints():
    r = shapes.body(BUILD).rig
    return {n: (h, t) for n, h, t in zip(r.names, r.head, r.tip) if n != "root"}


def main():
    a, j = animal.load("fox"), joints()
    to = ROOT / a["model"]["file"]
    skeleton.write(str(to), j, a["skeleton"], "fox")
    print(to, len(j), "joints")
    for n in ("pelvis", "spine_003", "spine_006", "neck_001", "head", "seat", "tail_012", "upper_arm_L", "forearm_L", "forefoot_L", "f_toe_L", "thigh_L", "lower_leg_L", "hind_foot_L", "r_toe_L", "ear_L", "eye_L", "jaw"):
        print(f"{n:14}", *(v.round(3) for v in j[n]))


if __name__ == "__main__":
    main()
