# SPDX-License-Identifier: MIT
"""The skeleton of the lean leopard as the kit reads it (mounts/drafts/leopard.glb), out of the clay that was sculpted on it. Its paws get two joints more, for the outer and the inner toes.

  python3 art/leopard/bones.py <clay.npz>"""
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "art"))
from kit import animal, skeleton  # noqa: E402

# where the outer and the inner toe begin, on the left side: beside the middle of the paw, how high, how far ahead
TOES = {"f_toe": (.238, .06, .905), "r_toe": (.243, .06, -1.055)}

# what the long hair swings on: joint -> (where it hangs, far above the hair, so that a small turn moves it all alike), (the middle of that hair, how far it reaches, how much of a tip goes with it)
FUR = {"fur_belly_f": ((0, 1.55, .30), (0, .86, .34), (.34, .30, .52), .85), "fur_belly_r": ((0, 1.55, -.42), (0, .92, -.42), (.34, .32, .50), .85),
       "fur_bib": ((0, 1.85, 1.10), (0, 1.12, 1.16), (.36, .46, .36), .80), "fur_ruff": ((0, 2.05, 1.52), (0, 1.40, 1.55), (.40, .42, .34), .60),
       "fur_breech_L": ((.17, 1.75, -1.08), (.18, 1.12, -1.18), (.26, .46, .34), .75), "fur_breech_R": ((-.17, 1.75, -1.08), (-.18, 1.12, -1.18), (.26, .46, .34), .75),
       "fur_elbow_L": ((.24, 1.35, .74), (.24, .80, .62), (.18, .32, .24), .75), "fur_elbow_R": ((-.24, 1.35, .74), (-.24, .80, .62), (.18, .32, .24), .75)}


def toes():
    """{joint: (place, where its bone ends)}"""
    out = {}
    for paw, (x, y, z) in TOES.items():
        for way, off in (("out", .07), ("in", -.07)):
            for s, k in (("L", 1), ("R", -1)):
                at = np.array([k * (x + off), y, z])
                out[f"{paw}_{way}_{s}"] = at, at + [0, 0, .12]
    return out


def main():
    z = np.load(sys.argv[1])
    joints = {str(n): (h, t) for n, h, t in zip(z["names"], z["head"], z["tip"]) if str(n) != "root"} | toes() | {n: (np.array(at, float), np.array(mid, float)) for n, (at, mid, _, _) in FUR.items()}
    a = animal.load("leopard")
    to = ROOT / a["model"]["file"]
    skeleton.write(str(to), joints, a["skeleton"], "leopard")
    print(to, len(joints), "joints")


if __name__ == "__main__":
    main()
