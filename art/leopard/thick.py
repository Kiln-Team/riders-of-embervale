# SPDX-License-Identifier: MIT
"""How thick the legs are at every joint and at the toes, metres, from the clay: the numbers "thick" of the legs in the description."""
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "art"), str(ROOT / "art/leopard")]
import see  # noqa: E402
from kit import animal, body  # noqa: E402

a = animal.load("leopard")
rig, cast = body.Rig(str(ROOT / a["model"]["file"]), a), see.clay(see.CLAY)
P = np.vstack([p[0] for p in cast.parts])
J, W = np.vstack([p[2] for p in cast.parts]), np.vstack([p[3] for p in cast.parts])
for key in ("lf", "lh"):
    leg = rig.legs[key]
    names = [q[0] for q in leg.parts]
    at = [rig.p[n] for n in names] + [leg.T]
    mine = [cast.names.index(n) for n in names]
    share = sum(np.where(np.isin(J[:, k], mine), W[:, k], 0) for k in range(4))
    row = []
    for i, c in enumerate(at):
        d = at[min(i + 1, len(at) - 1)] - at[max(i - 1, 0)]
        d = d / np.linalg.norm(d)
        q = P[(share > .5) & (np.abs((P - c) @ d) < .025) & (np.linalg.norm(P - c, axis=1) < .35)] - c
        q = q - np.outer(q @ d, d)
        r = np.linalg.norm(q, axis=1)
        row.append((len(r), round(float(np.median(r)), 3) if len(r) else 0, round(float(np.ptp(q[:, 0]) / 2), 3) if len(r) else 0))
    print(key, [n for n in names], "(points, middle radius, half width)", row)
