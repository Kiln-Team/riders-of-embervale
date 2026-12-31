# SPDX-License-Identifier: MIT
"""python3 art/gryphon/under.py MODEL.npz: writes art/gryphon/under.json, the points of its skin that can touch the ground when it lies: the underside of the trunk, all of the legs below elbow and knee, the head with its throat, and the talons, joint by joint. up.py, death.py and talons.py keep them out of the ground."""
import json
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
TRUNK = ("spine_001", "spine_002", "spine_003", "spine_004", "spine_005", "spine_006", "pelvis", "neck_001")
HEAD = ("neck_003", "neck_004", "head", "jaw")
LEGS = dict(f=("forearm", "forefoot", "f_toe"), h=("lower_leg", "hind_foot", "r_toe", "r_toe_out", "r_toe_in"))


def far(P, most=48):
    """The points that are the furthest out in some direction: nothing of the part lies beyond them."""
    n = np.random.default_rng(3).normal(size=(most, 3))
    return [[round(float(x), 4) for x in P[i]] for i in np.unique((P @ n.T).argmax(0))]


if __name__ == "__main__":
    z = np.load(sys.argv[1], allow_pickle=True)
    names = np.array([str(n) for n in z["names"]])
    P, J = z["clay.P"].astype(float), names[z["clay.J"][np.arange(len(z["clay.P"])), z["clay.W"].argmax(1)]]
    trunk = {j: far(P[(J == j) & (P[:, 1] < 1.75)]) for j in TRUNK if ((J == j) & (P[:, 1] < 1.75)).any()}
    head = {j: far(P[J == j], 90) for j in HEAD if (J == j).any()}
    legs = {f"{a}{b}": {f"{n}_{a.upper()}": far(P[J == f"{n}_{a.upper()}"]) for n in LEGS[b] if (J == f"{n}_{a.upper()}").any()} for a in "lr" for b in "fh"}
    A, K = (np.concatenate(q) for q in zip(*((z[f"{a}.P"].astype(float), names[z[f"{a}.J"][np.arange(len(z[f"{a}.P"])), z[f"{a}.W"].argmax(1)]]) for a in {f.split(".")[0] for f in z.files if f.endswith(".W")})))
    claws = {j: far(A[K == j], 24) for j in map(str, names) if j.startswith(("talon_", "r_toe"))}                    # with their horn, which is a part of its own
    (HERE / "under.json").write_text(json.dumps(dict(trunk=trunk, legs=legs, head=head, claws=claws), separators=(",", ":")) + "\n")
    print({j: round(min(p[1] for p in q), 3) for j, q in trunk.items()}, {k: list(q) for k, q in legs.items()})
