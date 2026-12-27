#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Whoever stands at a bolt thrower: what their body does there. Two poses of the player, each made of several clips that a number chooses from.

  harpoon_winds   once. harpoonDoes 0: 1.2 s at the crank, a quarter round with each of its four clicks (moves.py), the whole body in it. harpoonDoes 1: 0.7 s, the shot kicks (thrower_shoots), by harpoonTilt
  harpoon_aims    loop, both hands on the grips, by harpoonTilt: the higher it aims, the deeper they go down behind it, lean back into their arms and look up

The grips and the cranks turn with the thrower but don't tilt (thrower.py), so the hands stay where they are however high it aims; the legs, the back and the head go with it. Where a hand has to be, and when, comes from thrower.py
and moves.py: whatever is changed there, this has to be made again.

    KILN_CANDIDATE_ROOT=<Kiln checkout> KILN_GAME_DIR=<game or server folder, only read> python3 art/harpoon/gunner.py [--out DIR] [--names a,b] [--npz FILE]
    ... python3 art/rider_clips.py --also harpoon          # art/poses/harpoon -> models/rider-clips-harpoon.glb and its step in assets/cook.json

Axes: x right, y up, z along the bolt as it lies level; from the player's own place, BEHIND metres behind the axis the thrower turns about."""
import argparse
import json
import math
import os
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path[:0] = [str(HERE), str(ROOT / "art"), str(ROOT / "art" / "anim")]
import moves  # noqa: E402
import thrower  # noqa: E402

import make_rider_pose as base  # noqa: E402
import rider  # noqa: E402

A, TAU, FPS = np.asarray, 2 * math.pi, 60
BEHIND = 1.35                                                  # the player's feet, behind the thrower's middle
HERE_ = A((0, 0, BEHIND))                                      # added to a place of the thrower: seen from the player
IN_FIST = A((.107, .005, -.028))                               # what a hand holds runs through here, in the wrist's own axes (x to the knuckles, z out of its back; y mirrored on the left): the game's own place for a handle
TILTS = (-15, 0, 15, 30, 45, 60, 75, 90)
WINDS, KICKS, AIMS = moves.LONG["winds"], moves.LONG["shoots"], 3.2
CURL = {"grip": .92, "crank": 1.0}
GRIP = [A((.360, 1.075, -.985)), A((.357, 1.275, -.985))]      # the leather of the right grip, from below to above
HANGS = 94.0                                                   # degrees a hand at rest is turned against its elbow
HOLDS = .58                                                    # so far up on it the middle of the fist

ease = lambda x: (lambda c: c * c * (3 - 2 * c))(np.clip(x, 0, 1))
over = lambda t, a, b: ease((np.asarray(t, float) - a) / (b - a))
unit = rider.unit


# ------------------------------------------------------------------------------------------------------------------ one picture
FIELDS = dict(pelvis=(0, .99, -.01), pp=0., py=0., pr=0., cp=0., cy=0., cr=0., hp=0., hy=0., hr=0., slump=0., arch=0., shrug=0., reach_l=4., reach_r=4., foot_l=(-.20, .035, .28), foot_r=(.22, .035, -.36), yaw_l=-8., yaw_r=34., heel_l=0., heel_r=0.,
              knee_l=(-.30, .15, 1.), knee_r=(.55, .10, 1.), elbow_l=(-.75, -.75, -.25), elbow_r=(.75, -.75, -.25))


def fist(place, along, ahead, s):
    """The wrist of a hand round a handle: where, and its axes. along: the handle, towards the thumb; ahead: where the knuckles look."""
    y = -s * unit(A(along, float))
    x = unit(A(ahead, float) - y * np.dot(y, ahead))
    W = np.column_stack([x, y, np.cross(x, y)])
    return A(place) - W @ (IN_FIST * (1, s, 1)), W


def on_grip(s):
    a, b = (p * (s, 1, 1) + HERE_ for p in GRIP)
    return fist(a + (b - a) * HOLDS, b - a, (-s * .34, -.16, 1.), s)


def on_crank(s, turned):
    """turned: the crank's angle; 0 is up, and it goes over the front."""
    a = turned + (math.pi if s < 0 else 0)
    middle = thrower.CRANK * (s, 1, 1) + HERE_
    at = middle + A((s * .100, thrower.ARM * math.cos(a), thrower.ARM * math.sin(a)))
    down = .52 - .30 * math.cos(a) - .30 * math.sin(a)          # over the top the hand lies flat on it, at the bottom it hangs
    return fist(at, (-s, 0, 0), (0, -down, 1.), s)


def picture(body, f, hands, curls=(1., 1.), rep=None):
    """f: FIELDS; hands: {side: (wrist, axes)}."""
    p = rider.Pose(body, (0, 0, 0))
    D = [rider.turn(f[a + "p"], f[a + "y"], f[a + "r"]) for a in "pch"]
    p.trunk(A(f["pelvis"], float), *D, f["slump"], f["arch"])
    for s, k in ((-1, "l"), (1, "r")):
        F = rider.Ry(f["yaw_" + k])
        r, e, _ = p.leg(s, A(f["foot_" + k], float), F @ unit(A(f["knee_" + k], float) * (1, 1, 1)), yaw=0, heel=f["heel_" + k], D=F, out=F @ A((s * .10, 0, 1.)), hinge=.6)
        if rep is not None:
            rep["leg"], rep["toe"] = max(rep.get("leg", 0), r), max(rep.get("toe", 0), e)
    for s, k, c in ((-1, "l", curls[0]), (1, "r", curls[1])):
        p.shoulder(s, D[1], droop=2.0, reach=f["reach_" + k], up=f["shrug"])
        at, W = hands[s]
        r, e, tw = p.arm(s, at, D[1] @ unit(A(f["elbow_" + k], float)), W[:, 0], W[:, 2])
        _, _, _, el, ft, ha, _ = rider.ARM[s]                                            # the forearm goes half the way with the hand, counted from how the hand hangs at rest
        q = rider.quat(p.W[el].T @ W)
        whole = (-s * math.degrees(2 * math.atan2(q[0], q[3])) + 90) % 360 - 90
        p.L[ft] = rider.Rx(-s * (whole - HANGS) * .5)
        p.set(ft)
        p.set(ha, W)
        p.fingers(s, c, thumb=1.0)
        if rep is not None:
            rep["arm"], rep["hand"], rep["twist"] = max(rep.get("arm", 0), r), max(rep.get("hand", 0), e), max(rep.get("twist", 0), abs(tw))
            rep.setdefault(f"off_{k}", []).append(e)
    q, t = p.finish()
    if rep is not None:
        turns, places = body.fk(p.L, p.t)
        rep.setdefault("W", []).append(A(turns))
        rep.setdefault("P", []).append(A(places))
    return q, t


def held(body, f, hands, curls, most, soft):
    """An arm is as long as it is: where one would be stretched over `most` of its length the hips go along, no more than they have to, and as softly as `soft` pictures."""
    n, x, k = len(curls), np.arange(-15, 16), int(round(soft))
    w = np.exp(-.5 * (x / max(soft, .01)) ** 2)
    way = unit(A((0, -.25, 1.)))

    def long(i, much):
        q, t = picture(body, {k: v[i] + (way * much if k == "pelvis" else 0) for k, v in f.items()}, {s: hands[s][i] for s in (-1, 1)}, curls[i])
        P = body.fk([rider.mat(a) for a in q], t)[1]
        return max(np.linalg.norm(hands[s][i][0] - P[rider.ARM[s][1]]) / body.reach(s) for s in (-1, 1))
    want = np.zeros(n)
    for i in range(n):
        if long(i, 0) > most:
            much = np.linspace(0, .30, 31)
            far = A([long(i, m) for m in much])
            want[i] = much[np.argmax(far <= most)] if (far <= most).any() else much[far.argmin()]
    wide = np.pad(want, k, mode="edge")
    wide = A([wide[i:i + 2 * k + 1].max() for i in range(n)])
    f["pelvis"] += np.outer(np.convolve(np.pad(wide, 15, mode="edge"), w / w.sum(), "valid"), way)
    return f


def fields(n, **more):
    """All of it for n pictures."""
    out = {k: np.repeat(A(v, float)[None], n, 0) for k, v in FIELDS.items()}
    for k, v in more.items():
        out[k] = np.broadcast_to(A(v, float), out[k].shape).copy()
    return out


# ------------------------------------------------------------------------------------------------------------------ aiming
# how they stand for each height it aims at: degrees; pelvis; back; head; the heel behind
STANCE = [  # tilt  pelvis x, y, z          pp   cp   cr   hp    hr  hy    slump  heel_r shrug
    (-15, (-.075, .945, -.070, 6, 15, 7, 20, 9, 3, 2, 14, 3)),
    (0, (-.050, .915, -.065, 5, 13, 3.5, 6, 5, 3, 3, 16, 3)),
    (15, (-.045, .865, -.060, 4, 9, 2.5, -8, 4, 3, 4, 20, 2)),
    (30, (-.045, .795, -.055, 2, 4, 2, -21, 4, 3, 5, 26, 1)),
    (45, (-.050, .720, -.050, -1, -2, 1.5, -34, 3, 3, 5, 33, 0)),
    (60, (-.050, .655, -.045, -4, -8, 1.5, -46, 3, 3, 4, 40, -1)),
    (75, (-.050, .610, -.040, -7, -13, 1, -56, 2, 2, 3, 45, -2)),
    (90, (-.050, .585, -.035, -9, -17, 1, -64, 1, 1, 2, 48, -2)),
]


def stance(tilt, n):
    x = np.repeat(A([np.interp(tilt, TILTS, column) for column in A([b for _, b in STANCE]).T])[None], n, 0)
    high = np.clip(tilt / 90, 0, 1)
    return fields(n, pelvis=x[:, :3], pp=x[:, 3], cp=x[:, 4], cr=x[:, 5], hp=x[:, 6], hr=x[:, 7], hy=x[:, 8], slump=x[:, 9], heel_r=x[:, 10], shrug=x[:, 11], py=9., cy=4., reach_l=8 + 4 * high, reach_r=10 + 4 * high)


def aims(tilt):
    """They keep still behind it; what moves is their breath, and the weight that never quite rests."""
    n = round(AIMS * FPS) + 1
    t = np.arange(n) / FPS
    f, w, v = stance(tilt, n), rider.wander(AIMS, 5), rider.wander(AIMS, 9)
    b = np.sin(TAU * 2 * t / AIMS)
    f["pelvis"] += np.outer(w(t), (.007, .002, .005)) + np.outer(b, (0, .0022, 0))
    f["cp"] += -1.1 * b + .7 * v(t)
    f["arch"] += 1.6 * b
    f["shrug"] += 1.7 * np.sin(TAU * 2 * t / AIMS - .5)
    f["cy"] += 1.2 * w(t - .1)
    f["hp"] += .8 * b + .6 * v(t - .2)
    f["hy"] += 1.4 * w(t - .3)
    f["heel_r"] += 1.5 * w(t)
    return t, f, {s: [on_grip(s)] * n for s in (-1, 1)}, A([[CURL["grip"]] * 2] * n)


def kicks(tilt):
    """The shot: everything that was bent goes off at once, and the frame jumps back into their hands."""
    n = round(KICKS * FPS) + 1
    t = np.arange(n) / FPS
    f = stance(tilt, n)
    hit = lambda late, up, fade: np.where(t > late, (1 - np.exp(-np.maximum(t - late, 0) / up)) * np.exp(-np.maximum(t - late, 0) / fade), 0) * (1 - over(t, .48, KICKS))
    peak = lambda late, up, fade: hit(late, up, fade) / max(hit(late, up, fade).max(), 1e-9)
    a, r = math.radians(max(tilt, 0)), peak(0, .030, .12)                                # hands, then shoulders, then hips, then the head
    m = 1 - .55 * math.sin(a) ** 2                                                       # the steeper it stands, the shorter their arms are
    chest, hips, nods, whips = m * peak(.012, .025, .13), m * peak(.030, .040, .17), peak(.018, .022, .07), peak(.10, .05, .12)
    f["pelvis"] += np.outer(hips, (-.012, -.034 - .012 * math.sin(a), -.046 * math.cos(a) - .010))
    f["pp"] += -6.0 * hips
    f["cp"] += -9.0 * chest + 4.0 * whips
    f["cy"] += 8.0 * chest
    f["slump"] += 11.0 * chest
    f["hp"] += 13.0 * nods - 9.0 * whips
    f["hy"] += -2.0 * nods
    f["shrug"] += 7.0 * peak(0, .015, .10)
    for k in "lr":
        f["reach_" + k] += -7.0 * r
        f["elbow_" + k] += np.outer(r, ((-.20 if k == "l" else .20), .35, 0))
    f["heel_r"] += -9.0 * hips
    f["heel_l"] += -9.0 * peak(.03, .04, .10)                                            # the toes in front come up
    jolt = {s: [(at + A((0, .014 * r[i], -.030 * r[i])), W) for i, (at, W) in enumerate([on_grip(s)] * n)] for s in (-1, 1)}
    return t, f, jolt, A([[CURL["grip"]] * 2] * n)


# ------------------------------------------------------------------------------------------------------------------ the crank
OFF = 1.090                                                    # the last click is done: the hands go to the grips


def winds():
    """Four heaves, one for each click, and heavier with each: the bow bends. One hand goes over the top as the other comes up from below, so the shoulders turn with them and the hips against that."""
    n = round(WINDS * FPS) + 1
    t = np.arange(n) / FPS
    turned = lambda x: moves.state("winds", float(np.clip(x, 0, WINDS)))["crank_r"][1]
    angle = lambda x: (lambda R: math.atan2(R[2, 1], R[1, 1]))(turned(x))
    crank = np.unwrap([angle(x) for x in np.minimum(t, WINDS - 1e-4)])
    soft = lambda x, d: np.interp(np.clip(t + d, 0, WINDS), t, x)
    go = lambda d: soft(crank, d)                                                        # the body leads the hands
    f = fields(n, pelvis=(.000, .815, -.030), pp=0., cp=-6., hp=5., slump=5., heel_r=20., shrug=2., py=0., foot_l=(-.21, .035, .22), foot_r=(.23, .035, -.34), yaw_r=26., elbow_l=(-.80, -.35, -.55), elbow_r=(.80, -.35, -.55))
    lead = go(.035)
    far, high = np.sin(lead), np.cos(lead)                                               # of the right hand: how far ahead, how high; the left one has the other
    hard = .85 + .35 * t / WINDS
    q = (t % moves.CLICK) / moves.CLICK
    heave = np.exp(-.5 * ((q - .36) / .17) ** 2) + np.exp(-.5 * ((q + .64) / .17) ** 2)   # the weight falls into each pull ...
    draws = np.exp(-.5 * ((q - .93) / .13) ** 2) + np.exp(-.5 * ((q + .07) / .13) ** 2)   # ... and is drawn up again before the next
    done = over(t, OFF - .04, WINDS)
    heave, draws = heave * hard * (1 - done), draws * hard * (1 - done) * over(t, -.05, .10)
    f["pelvis"] += np.outer(heave, (0, -.088, .004)) + np.outer(draws, (0, .044, -.016)) + np.outer(high * (1 - done), (.026, 0, 0)) + np.outer(far * (1 - done), (0, 0, .014))
    f["py"] += -9 * far * (1 - done)
    f["pr"] += 4.0 * high * (1 - done)
    f["pp"] += 7 * heave - 4 * draws
    f["cy"] += -27 * far * (1 - done)
    f["cr"] += 11 * high * (1 - done)
    f["cp"] += 5.0 * heave - 6 * draws
    f["slump"] += 6 * heave
    late = np.interp(np.clip(t - .05, 0, WINDS), t, heave)
    f["hp"] += 2 * late - 3 * draws - 13 * over(t, .86, WINDS)                           # with the last click they look up
    f["hy"] += -10 * far * (1 - done)
    f["hr"] += 6 * high * (1 - done)
    f["reach_l"] += 14 - 15 * far * (1 - done)
    f["reach_r"] += 14 + 15 * far * (1 - done)
    f["heel_r"] += 12 * heave - 6 * draws
    f["heel_l"] += 2 * heave
    to = stance(20, n)                                                                   # and it goes over into aiming
    w = .72 * over(t, OFF - .08, WINDS + .10)
    for k in f:
        f[k] = f[k] * (1 - (w[:, None] if f[k].ndim == 2 else w)) + to[k] * (w[:, None] if f[k].ndim == 2 else w)
    hands, curl = {-1: [], 1: []}, np.full((n, 2), CURL["crank"])
    for s in (-1, 1):
        for i, x in enumerate(t):
            at, W = on_crank(s, crank[i])
            g = float(over(x, OFF, WINDS + .035))
            if g > 0:
                at2, W2 = on_grip(s)
                at, W = at * (1 - g) + at2 * g + A((s * .050, .015, -.055)) * math.sin(math.pi * g), rider.rmix(W, W2, g)
                curl[i, 0 if s < 0 else 1] = 1 - .30 * math.sin(math.pi * min(g * 1.15, 1))
            hands[s].append((at, W))
    return t, f, hands, curl


tilt_of = lambda name: (lambda w: -float(w[3:]) if w[:3] == "low" else float(w))(name.split("_")[-1])
word = lambda tilt: f"low{-tilt}" if tilt < 0 else str(tilt)
CLIPS = {"harpoon_winds": (winds, False)} | {f"harpoon_aims_{word(a)}": (lambda a=a: aims(a), True) for a in TILTS} | {f"harpoon_kicks_{word(a)}": (lambda a=a: kicks(a), False) for a in TILTS}


def made(body, name):
    """-> frames as the pose file takes them, and what to look at."""
    t, f, hands, curls = CLIPS[name][0]()
    kind = name.split("_")[1]
    if kind != "winds":                                                                  # the same place for the hips in both, once for all of the clip: one goes round, the other goes over into it
        still = stance(tilt_of(name), 1)
        f["pelvis"] += held(body, {k: v.copy() for k, v in still.items()}, {s: [on_grip(s)] for s in (-1, 1)}, curls[:1], .90, 0)["pelvis"][0] - still["pelvis"][0]
    if kind != "aims":
        f = held(body, f, hands, curls, .98, 1.6)
    rep = {}
    return [picture(body, {k: v[i] for k, v in f.items()}, {s: hands[s][i] for s in (-1, 1)}, curls[i], rep) for i in range(len(t))], rep


def one(job):
    from kfc import anim
    name, out, default, parents, key = job
    body = rider.Body(default[0], default[1], parents)
    frames, rep = made(body, name)
    ones = [tuple(s) for s in default[2]]
    for turn, place in ((.00007, .00004), (.00004, .00003), (.00002, .00002)):
        data = anim.build(anim.encode([(q.tolist(), t.tolist(), ones) for q, t in frames], default, key, fps=FPS, loop=CLIPS[name][1], rot_tol=turn, pos_tol=place))
        back = anim.parse(data)
        mm = deg = 0.0
        for i in range(0, len(frames), 3):
            q, t, _ = anim.sample_frame(back, float(i), default)
            a, b = body.fk([rider.mat(A(x) / np.linalg.norm(x)) for x in q], A(t)), body.fk([rider.mat(x) for x in frames[i][0]], frames[i][1])
            mm = max(mm, 1000 * np.abs(A(a[1]) - A(b[1])).max())
            deg = max(deg, max(math.degrees(2 * math.asin(min(1.0, np.linalg.norm(x - y) / math.sqrt(8)))) for x, y in zip(a[0], b[0])))
        if deg < .1 and mm < .5:
            break
    assert deg < .1 and mm < .5, f"{name}: the file is {deg:.3f} degrees / {mm:.2f} mm off"
    W, P = A(rep["W"]), A(rep["P"])
    seam = 1000 * np.abs(P[0] - P[-1]).max()
    step = np.degrees(2 * np.arcsin(np.clip(np.linalg.norm(W[1:] - W[:-1], axis=(2, 3)) / math.sqrt(8), 0, 1)))
    Path(out).mkdir(parents=True, exist_ok=True)
    (Path(out) / f"clip_rider_{name}.bin").write_bytes(data)
    X = np.tile(np.eye(4), (*W.shape[:2], 1, 1))
    X[..., :3, :3], X[..., :3, 3] = W, P
    return X.astype("f4"), dict(name=name, guid=base.guid(name), seconds=round((len(frames) - 1) / FPS, 3), loop=CLIPS[name][1], bytes=len(data), errorMm=round(mm, 2), seamMm=round(seam, 2), handOffMm=round(rep["hand"] * 1000, 1), toeOffMm=round(rep["toe"] * 1000, 1),
                                arm=round(rep["arm"], 3), leg=round(rep["leg"], 3), twist=round(rep["twist"]), mostTurn=[round(float(step.max()), 1), int(step.max(0).argmax()), round(float(step.max(1).argmax() / FPS), 2)])


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=str(base.WHOLE / "harpoon"))
    ap.add_argument("--names")
    ap.add_argument("--npz")
    ap.add_argument("--workers", type=int, default=3)
    a = ap.parse_args()
    default, parents, key = base.skeleton(os.environ.get("KILN_GAME_DIR") or sys.exit("Set KILN_GAME_DIR to the game's or the server's folder (it is only read)."))
    with ProcessPoolExecutor(a.workers) as ex:
        done = list(ex.map(one, [(n, a.out, default, parents, key) for n in (a.names.split(",") if a.names else CLIPS)]))
    for _, r in done:
        print(json.dumps(r))
    if a.npz:
        np.savez(a.npz, **{r["name"]: X for X, r in done})


if __name__ == "__main__":
    main()
