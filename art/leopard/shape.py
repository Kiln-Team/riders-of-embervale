# SPDX-License-Identifier: MIT
"""The body of a gait by what one sees in a film of the real cat: how high hips, shoulders and head are and how round the back is, picture by picture. This works out the body's keys for it and
writes them into the description; what else stands in its `body` (sideways waves, the tail) stays.

  python3 art/leopard/shape.py gallop        print what comes out and write it
  python3 art/leopard/shape.py gallop --look only print what stands there now: legs, seat, heights"""
import subprocess
import sys
import types
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "art"), str(ROOT / "art/leopard")]
import json  # noqa: E402

import setting  # noqa: E402
from kit import animal, body, gait  # noqa: E402
from kit.space import D, at  # noqa: E402

KEYS = 12                                              # so many a stride of what is worked out
# Every line is told like a wave of the description (gait.py): [middle, [how much, when, times a stride], ...] or {phase: value}. Metres; degrees: loin + is tucked under, chest + is hollow, look + is
# nose up. hip, shoulder: the middle between left and right. What stands in "also" goes into the body as it is; the neck is worked out so that the head keeps its height, its line and its aim
# while everything behind it moves.
WAYS = {
    # stalking: the hind paw lands at 0, the fore paw of its side at .18
    "walk": dict(hip=[1.19, [.012, .08, 2]], shoulder=[.975, [.012, .36, 2]], loin=[17, [4, .05, 2]], chest=[-6, [2, .30, 2]], head=[1.17], look=[-1],
                 also=dict(loin_yaw=[[-19, .03]], loin_roll=[[13, .31]], chest_yaw=[[14, .17]], chest_roll=[[-6, .45]], x=[[.045, .33]], tail=[13, [2, .3, 2], [4, .05]], tail_curl=[-6, [52, .30], [16, .80, 2]], tail_yaw=[[40, .35]])),
    # a low lope: hind, hind, fore, fore, never off the ground
    "trot": dict(hip=[1.19, [.085, .74], [-.035, .97]], shoulder=[1.00, [.085, .24], [-.035, .97]], loin=[15, [27, .97]], chest=[-4, [8, .38]], head=[1.33, [.012, .4]], look=[0],
                 also=dict(loin_yaw=[[-8, .08]], loin_roll=[[7, .30]], chest_yaw=[[7, .55]], chest_roll=[[-5, .70]], x=[[.022, .3]], tail=[24, [8, .2]], tail_curl=[-8, [75, .40]], tail_yaw=[[17, .35]])),
    "canter": dict(hip={0: 1.09, .1: 1.10, .2: 1.17, .3: 1.27, .4: 1.35, .5: 1.41, .6: 1.42, .7: 1.36, .8: 1.24, .9: 1.13}, shoulder={0: 1.07, .1: 1.17, .2: 1.26, .3: 1.29, .4: 1.24, .5: 1.14, .6: 1.03, .7: .98, .8: .98, .9: 1.01},
                   loin={0: 54, .1: 34, .2: 8, .3: -13, .4: -22, .5: -18, .6: 0, .7: 26, .8: 48, .9: 58}, chest={0: -13, .1: -7, .2: 0, .3: 7, .4: 10, .5: 7, .6: 0, .7: -8, .8: -14, .9: -15}, head=[1.45, [.035, .38]], look=[0],
                   also=dict(loin_yaw=[[-6, .08]], loin_roll=[[5, .3]], chest_yaw=[[5, .55]], chest_roll=[[-4, .7]], tail=[26, [10, .08]], tail_curl=[-6, [80, .35]], tail_yaw=[[10, .4]])),
    # the back is the engine: rolled up in the air at .92, long and flat in the air at .42
    "gallop": dict(hip={0: 1.05, .1: 1.02, .2: 1.08, .3: 1.22, .4: 1.37, .5: 1.47, .6: 1.50, .7: 1.45, .8: 1.32, .9: 1.15}, shoulder={0: 1.09, .1: 1.23, .2: 1.34, .3: 1.37, .4: 1.31, .5: 1.18, .6: 1.02, .7: .94, .8: .93, .9: .98},
                   loin={0: 76, .1: 46, .2: 9, .3: -19, .4: -33, .5: -32, .6: -12, .7: 28, .8: 69, .9: 87}, chest={0: -13, .1: -7, .2: 1, .3: 9, .4: 14, .5: 13, .6: 8, .7: 1, .8: -8, .9: -14}, head=[1.45, [.10, .37]], look=[0],
                   also=dict(loin_yaw=[[-5, .1]], chest_yaw=[[4, .55]], loin_roll=[[4, .2]], chest_roll=[[-4, .7]], tail=[32, [12, .02]], tail_curl=[-4, [95, .30]], tail_yaw=[[9, .4]])),
}


def places(rig, b):
    out, fr = body.pose_trunk(rig, b)
    hip, sh = (at(fr[leg.carries], leg.S) for leg in (rig.legs["lh"], rig.legs["lf"]))
    M = fr["head"]
    return hip, sh, at(fr["neck"], rig.p["head"]), np.arctan2(-M[1, 2], M[2, 2]) / D * -1, at(out["seat"], rig.p["seat"])


def solve(rig, w):
    """-> {field: [value at each phase]}, for an animal that holds itself straight (clips.py)."""
    got = {k: [] for k in ("y", "pitch", "loin", "chest", "neck", "head")}
    for i in range(len(w["at"])):
        want = np.array([w[k][i] for k in ("hip", "shoulder", "head")] + [w["look"][i] / 50])
        x = np.zeros(4)                                                  # y, pitch, neck, head

        def miss(x):
            b = rig.Trunk(y=x[0], pitch=x[1] * 10, neck=x[2] * 10, head=x[3] * 10, loin=w["loin"][i], chest=w["chest"][i])
            h, s, k, look, _ = places(rig, b)
            return np.array([h[1], s[1], k[1], look / 50]) - want
        for _ in range(12):
            e = miss(x)
            J = np.array([(miss(x + d) - e) / 1e-4 for d in np.eye(4) * 1e-4]).T
            x = x - np.linalg.solve(J, e)
        for k, v in zip(("y", "pitch", "loin", "chest", "neck", "head"), (x[0], x[1] * 10, w["loin"][i], w["chest"][i], x[2] * 10, x[3] * 10)):
            got[k].append(round(float(v), 3 if k == "y" else 1))
    return got


GOES = .45                                             # of what the shoulders do to the side the head does this much
FREE = ("y", "pitch", "neck", "head", "neck_yaw", "head_yaw", "head_roll")
UNIT = np.array([.1, 10, 10, 10, 10, 10, 10])


def carried(rig, w):
    """The keys of a gait's body: {field: [value at each of KEYS phases]} for what is worked out, and the rest as terms."""
    terms = {k: [{"keys": sorted([p, v] for p, v in q.items())}] if isinstance(q, dict) else q for k, q in w.items() if k != "also"}
    got, x = {k: [] for k in FREE}, np.zeros(len(FREE))
    line = types.SimpleNamespace
    for i in range(KEYS):
        ph = i / KEYS
        want = line(**dict.fromkeys(terms, 0.0))
        gait.add_waves(want, ph, terms)
        base = rig.Trunk()
        gait.add_waves(base, ph, w["also"])
        base.loin, base.chest = want.loin, want.chest

        def miss(x):
            b = rig.Trunk(**{k: getattr(base, k) for k in base.FIELDS})
            for k, v, u in zip(FREE, x, UNIT):
                setattr(b, k, getattr(b, k) + v * u)
            _, fr = body.pose_trunk(rig, b)
            hip, sh = (sum(at(fr[rig.legs[k].carries], rig.legs[k].S)[1] for k in q) / 2 for q in (("lh", "rh"), ("lf", "rf")))
            M, p, free = fr["head"], at(fr["neck"], rig.p["head"]), at(fr["chest"], rig.p["head"])
            return np.array([hip - want.hip, sh - want.shoulder, p[1] - want.head, np.arctan2(M[1, 2], M[2, 2]) - want.look * D, p[0] - GOES * free[0], np.arctan2(M[0, 2], M[2, 2]), np.arctan2(M[1, 0], M[1, 1])])
        for _ in range(15):
            e = miss(x)
            J = np.array([(miss(x + d) - e) / 1e-4 for d in np.eye(len(FREE)) * 1e-4]).T
            x = x - np.linalg.solve(J, e)
        assert np.abs(miss(x)).max() < 1e-6, (ph, miss(x))
        for k, v, u in zip(FREE, x, UNIT):
            got[k].append(round(float(v * u), 4 if k == "y" else 1))
    return {k: [{"keys": [[round(i / KEYS, 4), v] for i, v in enumerate(q)]}] for k, q in got.items()} | {k: terms[k] for k in ("loin", "chest")} | w["also"]


def look(rig, name, n=20):
    g = gait.gait(rig, name)
    seat = []
    for i in range(n):
        ph = i / n
        b = g.trunk(ph)
        h, s, k, nod, st = places(rig, b)
        seat.append(st)
        row = f"{ph:.2f} hip {h[1]:.2f} shoulder {s[1]:.2f} head {k[1]:.2f} look {nod:4.0f} seat {st[1]:.2f}"
        for leg in ("lf", "rf", "lh", "rh"):
            q = g.steps[leg]
            S, ax = q.hang(ph)
            pts, _, F, foot, inf = q.at(ph, S, ax)
            d = pts[-1] - S
            row += f" | {leg}{'_' if inf['down'] else ' '} {d[2]:5.2f} {pts[-1][1]:.2f} {inf['stretch']:.2f}"
        print(row)
    seat = np.array(seat)
    print("seat moves (cm): up and down", round(float(np.ptp(seat[:, 1])) * 100, 1), "forward and back", round(float(np.ptp(seat[:, 2])) * 100, 1))


def main():
    name = sys.argv[1]
    a = animal.load("leopard")
    rig = body.Rig(str(ROOT / a["model"]["file"]), a)
    if "--look" not in sys.argv:
        d = json.loads(setting.FILE.read_text())
        q = d["gaits"][name]
        q["body"] = carried(rig, WAYS[name])
        for k in FREE:
            print(k, [v for _, v in q["body"][k][0]["keys"]])
        q["drop"] = q["bounce"] = 0.0
        q.pop("shape", None)
        setting.write(setting.FILE, setting.text(d) + "\n")
        return subprocess.run([sys.executable, "-B", __file__, name, "--look"], check=True)          # animal.py keeps what it has read
    look(rig, name)


if __name__ == "__main__":
    main()
