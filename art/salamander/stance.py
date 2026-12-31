# SPDX-License-Identifier: MIT
"""The salamander as our picture of it stands: head first down a rock, the head raised, one front foot far ahead, the tail in a curve. For see.py --pose, never a clip.

  python3 art/salamander/stance.py <out.npz>"""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit import make  # noqa: E402
from salamander import clips as own  # noqa: E402

FEET = {"rf": (.40, -.06, -8), "lf": (.02, .10, 6), "lh": (.12, .14, 4), "rh": (-.24, .04, 14)}          # ahead, outward, turned
BODY = dict(y=-.08, chest=8.0, neck=9.0, head=2.0, neck_yaw=9.0, head_yaw=9.0, chest_yaw=5.0, loin_yaw=-9.0, tail=3.0, tail_yaw=-34.0, tail_curl=-26.0)
rig = make.rig_of("salamander", pack=make.ROOT / "packs/heights")
c = own.on_stone(rig, "stance", 1.0, [(0, BODY), (1.0, BODY)], own.lies(FEET), {k: [(0, v), (1, v)] for k, v in {"lf": -26, "rf": -12, "lh": -34, "rh": -26}.items()})
names = list(c.frames[-1])
np.savez(sys.argv[1], names=names, M=np.array([c.frames[-1][n] for n in names]))
