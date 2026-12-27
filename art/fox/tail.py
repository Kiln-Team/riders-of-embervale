#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""tail.py [GAITS] [--write]: how the fox's tail swings in each gait, and how still its head stays. WAVE says how far its middle and its tip go and how much later than its root; this finds the settings that do it, whatever the springs of
"loose" add, and with --write puts them into mounts/drafts/fox.json.

A tail that only follows the hips is a stick: at a trot's pace its springs hardly answer. Two bends, one at the root and one towards the tip, each with its own size and moment, are enough for a wave that runs down it."""
import cmath
import copy
import math
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "art"), str(ROOT / "art" / "leopard")]
import setting  # noqa: E402
from kit import animal, body, clips  # noqa: E402

FILE = ROOT / "mounts/drafts/fox.json"
JOINTS = [f"tail_{i:03d}" for i in range(1, 13)]
MID, TIP = 6, 12
# gait: side to side (metres each way in the middle, how much later than the root as a share of the stride, the same for the tip); up and down likewise, with how many swings a stride
WAVE = dict(walk=dict(side=(.17, .12, .29, .30), up=(.020, .12, .045, .30, 2)), trot=dict(side=(.14, .13, .26, .31), up=(.030, .12, .070, .30, 2)),
            canter=dict(side=(.08, .13, .16, .30), up=(.19, .10, .29, .27, 1)), gallop=dict(side=(.07, .13, .14, .30), up=(.25, .09, .36, .25, 1)))
# how much the head itself still goes to the side (metres), turns, goes up and down and nods (degrees), each way, while the back swings under it; the neck does the rest. In canter and gallop heights.py says the last two.
HEAD = dict(walk=(.060, 2.5, .024, 1.8), trot=(.050, 2.0, .022, 1.5), canter=(.035, 1.5), gallop=(.035, 1.5))


def still(gait):
    """The neck's and head's settings with which the head does what HEAD says."""
    a, w = animal.load("fox"), HEAD[gait]
    rig = body.Rig(a["model"]["file"], a)
    B = copy.deepcopy(a["gaits"][gait]["body"])
    pairs = [("neck_yaw", "head_yaw", 1), ("neck", "head", 2)][:len(w) // 2]
    c = np.zeros((2, 2), complex)

    def look(c):
        b = copy.deepcopy(a)
        for (k0, k1, h), v in zip(pairs, c):
            for k, x in zip((k0, k1), v):
                b["gaits"][gait]["body"][k] = [t for t in B.get(k, []) if not isinstance(t, list)] + [term(x, h)]
        F = clips.of(body.Rig(a["model"]["file"], b))[gait]().frames[:a["gaits"][gait]["frames"]]
        m = len(F)
        turn = lambda h: np.exp(-2j * np.pi * h * np.arange(m) / m) * 2 / m          # noqa: E731
        P = np.array([f["head"] @ np.r_[rig.p["head"] + [0, 0, .35], 1] for f in F])
        yaw, pitch = np.degrees([math.atan2(f["head"][0, 2], f["head"][2, 2]) for f in F]), np.degrees([math.asin(max(-1, min(1, f["head"][1, 2]))) for f in F])
        chest = np.array([f["spine_006"] @ np.r_[rig.p["spine_006"], 1] for f in F])
        return b, [np.array([turn(1) @ P[:, 0], turn(1) @ yaw]), np.array([turn(2) @ P[:, 1], turn(2) @ pitch])], (turn(1) @ np.degrees([math.atan2(f["spine_006"][0, 2], f["spine_006"][2, 2]) for f in F]), turn(2) @ chest[:, 1])
    for step in range(2):
        _, now, ref = look(c)
        for q in range(len(pairs)):
            M = np.zeros((2, 2), complex)
            for i in range(2):
                d = c.copy()
                d[q, i] += 5.0
                M[:, i] = (look(d)[1][q] - now[q]) / 5
            to = cmath.exp(1j * (cmath.phase(ref[q]) - 2 * math.pi * .15))
            c[q] += np.linalg.solve(M, np.array(w[2 * q:2 * q + 2]) * to - now[q])
    b, now, _ = look(c)
    got = {k: b["gaits"][gait]["body"][k] for p_ in pairs for k in p_[:2]}
    print(gait, "head side cm / turns", [round(100 * abs(now[0][0]), 1), round(abs(now[0][1]), 1)], "up cm / nods", [round(100 * abs(now[1][0]), 1), round(abs(now[1][1]), 1)], got, flush=True)
    return gait, got


def swing(a, gait):
    """-> phasors: the tail's joints to the side, and up; the back up"""
    rig = body.Rig(a["model"]["file"], a)
    n = a["gaits"][gait]["frames"]
    F = clips.of(rig)[gait]().frames[:n]
    tip = np.r_[a["loose"]["tail"]["tip"], 1]
    P = np.array([[f[j] @ np.r_[rig.p[j], 1] for j in JOINTS] + [f[JOINTS[-1]] @ tip] for f in F])[..., :3]
    S = np.array([f["seat"] @ np.array([0, 1.8, 0, 1]) for f in F])[:, 1]
    turn = lambda h: np.exp(-2j * np.pi * h * np.arange(n) / n) * 2 / n          # noqa: E731
    times = WAVE[gait]["up"][4]
    return turn(1) @ P[..., 0], turn(times) @ P[..., 1], turn(times) @ S, P


def term(c, times=1):
    """A phasor as the gait's file has it: [size, moment, times]"""
    return [round(float(abs(c)), 2), round((-cmath.phase(c) / (2 * math.pi)) % 1 / times, 3)] + ([times] if times != 1 else [])


def solve(gait):
    a = animal.load("fox")
    B = a["gaits"][gait]["body"]
    w = WAVE[gait]
    times = w["up"][4]
    stays = B.get("tail", [0])[0], (B.get("tail_curl") or [0])[0] if not isinstance((B.get("tail_curl") or [0])[0], list) else 0
    c = np.zeros((2, 2), complex)          # [side, up][root's bend, tip's bend]

    def with_(c):
        b = copy.deepcopy(a)
        q = b["gaits"][gait]["body"]
        for k, v in zip(("tail_yaw", "tail_curl_yaw"), c[0]):
            q[k] = [term(v)]
        for k, v, s in zip(("tail", "tail_curl"), c[1], stays):
            q[k] = [s, term(v, times)]
        return b
    for step in range(3):
        x0, u0, seat, P = swing(with_(c), gait)
        root = cmath.phase(x0[0]), cmath.phase(u0[0]) if abs(u0[0]) > .05 else cmath.phase(seat)
        goal = np.array([[m * cmath.exp(1j * (r - 2 * math.pi * lm)), t * cmath.exp(1j * (r - 2 * math.pi * lt))] for r, (m, lm, t, lt) in zip(root, (w["side"], w["up"][:4]))])
        now = np.array([[x0[MID], x0[TIP]], [u0[MID], u0[TIP]]])
        M = np.zeros((2, 2, 2), complex)
        for i in range(2):
            d = np.zeros((2, 2), complex)
            d[:, i] = 6.0
            x, u, _, _ = swing(with_(c + d), gait)
            M[0, :, i], M[1, :, i] = (x[[MID, TIP]] - x0[[MID, TIP]]) / 6, (u[[MID, TIP]] - u0[[MID, TIP]]) / 6
        c = c + np.array([np.linalg.solve(M[k], goal[k] - now[k]) for k in range(2)])
    b = with_(c)
    x, u, _, P = swing(b, gait)
    late = lambda z: [round(float((cmath.phase(z[0]) - cmath.phase(v)) / 2 / math.pi) % 1, 2) for v in z[::3]]          # noqa: E731
    print(f"{gait}: side cm {[round(100 * abs(v)) for v in x[::3]]} late {late(x)} | up cm {[round(100 * abs(v)) for v in u[::3]]} late {late(u)} | lowest {P[:, TIP, 1].min():.2f} m", {k: b["gaits"][gait]["body"][k] for k in ("tail_yaw", "tail_curl_yaw", "tail", "tail_curl")}, flush=True)
    return gait, {k: b["gaits"][gait]["body"][k] for k in ("tail_yaw", "tail_curl_yaw", "tail", "tail_curl")}


if __name__ == "__main__":
    from concurrent.futures import ProcessPoolExecutor
    import json
    with ProcessPoolExecutor(4) as ex:
        which = [x for x in sys.argv[1:] if x[0] != "-"] or list(WAVE)
        done = dict(ex.map(solve, which))
        for g, q in ex.map(still, which):
            done[g].update(q)
    if "--write" in sys.argv:
        d = json.load(open(FILE))
        for g, q in done.items():
            d["gaits"][g]["body"].update(q)
        setting.write(FILE, setting.text(d) + "\n")
