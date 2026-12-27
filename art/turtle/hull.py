# SPDX-License-Identifier: MIT
"""What of the bogback hangs under the shell: belly, the loose collar the head goes into, four pillars of legs with feet and claws, the tail. Joints and measures of the accepted outline; muscles, folds and scales new.
hull.py FOLDER STEP OUT.npz [keep]"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE), os.path.join(os.path.dirname(HERE), "kit", "film")]
import bogback  # noqa: E402
import reptile  # noqa: E402
from beast import S7, Clay, V  # noqa: E402
from hide import Hide, bell, heal, ip, on_line, rows  # noqa: E402
from shell import STEP, waves  # noqa: E402

A = np.asarray
unit = lambda v: A(v, float) / (np.linalg.norm(v) + 1e-12)  # noqa: E731
TRUNK = [(-1.40, 1.02, .52, .40), (-.95, 1.22, .42, .74), (-.35, 1.26, .38, .84), (.20, 1.26, .40, .66), (.60, 1.28, .44, .46), (.92, 1.22, .48, .44), (1.06, 1.14, .54, .36)]
FORE = (["shoulder_L", "upper_arm_L"], ["forearm_L", "forefoot_L"], ["forefoot_L", "f_toe_L"])
HIND = (["pelvis_hip_L", "thigh_L"], ["lower_leg_L", "hind_foot_L"], ["hind_foot_L", "r_toe_L"])
SKIN, COLLAR, TAIL, LEG, FOOT, BELLY, CLAW = 1, 2, 3, 4, 5, 6, 7


def way(P, t):
    """The curve through P (as the clay lays it, near enough) at t from 0 to 1."""
    P = A(P, float)
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]
    return np.stack([np.interp(np.asarray(t) * s[-1], s, P[:, k]) for k in range(3)], -1)


def body():
    r, q = bogback.rig()
    c = Clay(r)
    c.q, b = q, q["bone"]
    c.axis = lambda p: V(0, .8, p[2])
    g = np.random.default_rng(17)
    X = A(TRUNK)
    mid = (X[:, 1] + X[:, 2]) / 2
    c.add(np.c_[0 * mid, mid, X[:, 0]], X[:, 3], X[:, 1] - mid, mid - X[:, 2], on=S7, k=0, e=2.2, n=34, label=SKIN)
    c.cut([(0, .93, .05), (0, .93, .8), (0, .93, 1.4)], [.32, .33, .35], [.25, .26, .28], [.27, .28, .29], on="spine_006", k=.05, n=12)
    # the belly's plate: a flat slab of bone and horn, its edge stands out of the skin; two seams across, one along
    pz = np.linspace(-1.05, .72, 9)
    plo = np.interp(pz, X[:, 0], X[:, 2])
    c.add(np.c_[0 * pz, plo + .035, pz], np.interp(pz, (-1.05, -.8, -.3, .3, .6, .72), (.20, .40, .58, .50, .36, .20)), .050, .052, on=S7, k=.012, e=2.8, n=40, label=BELLY)
    for z0 in (-.62, -.12, .34):
        c.crease([V(x_, float(np.interp(z0, pz, plo)) - .012 + .05 * (x_ > .4), z0 + .05 * np.sin(4 * x_)) for x_ in np.linspace(0, .47, 9)], .018, .012, on=S7, n=30)
    # the collar: fold behind fold, none a clean ring
    w = np.linspace(0, 2 * np.pi, 36)
    for i, (z, a, h, t) in enumerate(((.97, .375, .305, .080), (1.05, .350, .285, .058), (1.115, .325, .262, .062), (1.175, .295, .238, .046), (1.225, .262, .212, .048))):
        u = np.where(w > np.pi, 2 * np.pi - w, w)
        m = 1 + .05 * np.sin(2.3 * u + 1.7 * i) + .035 * np.sin(5.1 * u + i)
        c.add(np.c_[a * np.sin(w) * m, .93 + h * np.cos(w) * m - .012 * i * (1 - np.cos(w)), z - .022 * np.cos(w) + .018 * np.sin(3 * u + 2 * i)], t * (1 + .22 * np.sin(3.7 * u + 2.1 * i)), on="collar", k=.014, label=COLLAR)
    tail = reptile.rope(c, r.tail, "pelvis", [(0, *q["tail_r"][0][1:])] + [(.06 + .94 * t, *v) for t, *v in q["tail_r"]], .16, 60, into=(0, -.02, -.02))
    s, e, wr, p, t = [V(*x) for x in q["fore"]]
    h, n, a, f, u_ = [V(*x) for x in q["hind"]]
    limb = reptile.limb
    up1, lo1 = [V(s[0] * .5, 1.05, s[2]), s, (s + e) / 2, e], [e, (e * 2 + wr) / 3, wr, p + V(0, .05, 0)]
    up2, lo2 = [V(h[0] * .5, 1.0, h[2] - .05), h, (h + n) / 2, n], [n, (n * 2 + a) / 3, a, f + V(0, .05, 0)]
    limb(c, up1, A([.12, .145, .125, .098]) * b, A([.13, .16, .135, .105]) * b, A([.13, .16, .130, .100]) * b, FORE[0], .06, 16)
    limb(c, lo1, A([.098, .118, .076, .100]) * b, A([.108, .112, .076, .094]) * b, A([.100, .122, .076, .086]) * b, FORE[1], .06, 18)
    limb(c, up2, A([.17, .20, .155, .108]) * b, A([.19, .22, .175, .125]) * b, A([.19, .21, .155, .108]) * b, HIND[0], .10, 16)
    limb(c, lo2, A([.106, .108, .070, .094]) * b, A([.116, .096, .072, .088]) * b, A([.106, .142, .078, .086]) * b, HIND[1], .06, 18)
    # what lies under the skin: the shoulder's muscle, the calf, the heel of the hand, knuckles
    put = lambda P, rad, on, k=.05, n=14, label=LEG, **kw: c.add([V(*x) for x in P], rad, on=on, k=k, n=n if len(P) > 1 else 0, label=label, **kw)  # noqa: E731
    put([s + V(.07, .04, .05), (s + e) / 2 + V(.09, .02, .05), e + V(.05, .03, .06)], [.10, .11, .07], FORE[0], .06)
    put([e + V(.08, -.02, -.02), (e + wr) / 2 + V(.09, .02, -.01), wr + V(.05, .05, -.02)], [.08, .085, .05], FORE[1], .05)
    put([n + V(.08, 0, -.02), (n + a) / 2 + V(.05, .03, -.08), a + V(.02, .06, -.06)], [.09, .10, .05], HIND[1], .06)
    # elbow and knee: the bone stands out under tight skin, behind on the foreleg, in front on the hind leg, a hollow below it
    put([e + V(-.01, .07, -.06), e + V(.03, .02, -.150)], [.105, .072], ["upper_arm_L", "forearm_L"], .055, 10)
    put([e + V(.10, .03, -.02)], .080, ["upper_arm_L", "forearm_L"], .05)
    c.crease([e + V(-.06, -.12, -.15), e + V(.06, -.13, -.17), e + V(.15, -.11, -.08), e + V(.17, -.07, .05)], .050, .030, on=FORE[1], n=24)
    put([n + V(-.04, .05, .08), n + V(.03, .00, .150)], [.105, .080], HIND[0], .04, 10)
    put([n + V(.09, .02, .05)], .085, HIND[0], .04)
    c.crease([n + V(-.10, -.12, .14), n + V(.03, -.13, .17), n + V(.14, -.12, .09), n + V(.16, -.09, -.04)], .050, .030, on=HIND[1], n=24)
    for a_, t_, on, turn in ((p, t, FORE[2], (-52, -26, 0, 27, 56)), (f, u_, HIND[2], (-48, -23, 2, 28))):
        d = t_ - a_
        ln, yaw = np.linalg.norm(d[[0, 2]]), np.arctan2(d[0], d[2])
        put([a_ + V(0, .02, -.07), a_ + V(0, .03, .05)], [(.165, .085, .10), (.150, .070, .08)] if False else [.125, .115], on, .06, label=FOOT)
        for i, w_ in enumerate(np.radians(turn)):
            L = ln * (.72, .92, 1., .94, .78)[i]
            o = V(np.sin(yaw + w_), 0, np.cos(yaw + w_))
            k1, k2, k3 = a_ + o * .07 + V(0, .015, 0), a_ + o * L * .52 + V(0, .030, 0), a_ + o * L * .80 + V(0, -.015, 0)
            put([k1, k2, k3], [.066, .058, .046], on, .022, 12, FOOT)
            put([k2 + V(0, .022, 0)], .040, on, .02, label=FOOT)                                           # a knuckle
            q_ = [k3 - o * .02 + V(0, .012, 0), k3 + o * .055 + V(0, .012, 0), k3 + o * .125 + V(0, -.022, 0), k3 + o * .165 + V(0, -.062, 0)]
            put(q_, [.032, .029, .019, .004], on, .006, 20, CLAW)
            c.crease([k3 + o * .012 + V(np.cos(yaw + w_) * .05 * v, .045 * np.sqrt(max(0, 1 - v * v)), -np.sin(yaw + w_) * .05 * v) for v in np.linspace(-1, 1, 9)], .010, .008, on=on, n=20)   # the skin ends round the claw
    # folds: where the leg bends, where it goes under the shell, over the wrist; long sagging ones on the belly and between leg and neck
    def round_(C, t0, rad, on, a0, a1, w_, d_, slope=0.):
        o = way(C, t0)
        ax = unit(way(C, min(t0 + .05, 1)) - way(C, max(t0 - .05, 0)))
        x = unit(np.cross(ax, V(0, 0, 1.) if abs(ax[2]) < .8 else V(1., 0, 0)))
        y = np.cross(ax, x)
        L = [o + (x * np.cos(v) + y * np.sin(v)) * rad + ax * (slope * np.sin(v + a0) + .010 * np.sin(5 * v + 9 * t0)) for v in np.linspace(a0, a1, 16)]
        k = np.sin(np.linspace(.15, np.pi - .15, 16)) ** .5
        c.crease(L, w_ * k, d_, on=on, n=40, e=k)
    for C, on, L in ((up1, FORE[0], ((.52, .24), (.62, .22), (.72, .21), (.82, .20), (.90, .19), (.98, .18))), (lo1, FORE[1], ((.05, .18), (.13, .18), (.66, .15), (.74, .15), (.82, .15), (.90, .155), (.97, .16))),
                     (up2, HIND[0], ((.45, .30), (.56, .28), (.68, .24), (.80, .22), (.92, .20))), (lo2, HIND[1], ((.05, .19), (.14, .20), (.64, .14), (.72, .14), (.80, .14), (.90, .145)))):
        for t0, rad in L:
            a0 = g.uniform(0, 2 * np.pi)
            round_(C, t0 + g.uniform(-.015, .015), rad, on, a0, a0 + g.uniform(2.0, 4.6), g.uniform(.024, .040), g.uniform(.016, .028), g.uniform(-.03, .03))
    for i in range(7):                                              # belly
        z, h0 = g.uniform(-1.15, .75), g.uniform(-.15, .50)
        long_ = g.uniform(.7, 1.3)
        at_ = lambda v: [np.interp(z + (v - .5) * long_, X[:, 0], X[:, j]) for j in (3, 2, 1)]  # noqa: E731, B023
        side_ = lambda v: float(np.clip(h0 + .05 * np.sin(6 * v + i) - .06 * np.sin(np.pi * v), .04, .9))  # noqa: E731, B023      how high on the flank, 0 below, 1 above
        L = [V(at_(v)[0] * np.sqrt(max(.02, 1 - abs(2 * side_(v) - 1) ** 2.2)), at_(v)[1] + (at_(v)[2] - at_(v)[1]) * side_(v), z + (v - .5) * long_) for v in np.linspace(0, 1, 12)]
        c.crease(L, g.uniform(.030, .046), g.uniform(.010, .017), on=S7, n=44)
    # the flank hangs in long folds from behind the foreleg to the groin, a roll of skin over each; short pleats where the legs come out
    at_ = lambda z: [np.interp(z, X[:, 0], X[:, j]) for j in (3, 2, 1)]  # noqa: E731
    skin_ = lambda z, h0, f=1.: V(at_(z)[0] * np.sqrt(max(.02, 1 - abs(2 * h0 - 1) ** 2.2)) * f, at_(z)[1] + (at_(z)[2] - at_(z)[1]) * h0, z)  # noqa: E731
    for h0, z0, z1, w_, d_, sag in ((.10, .60, -.92, .032, .026, .02), (.19, .52, -1.05, .028, .022, .04)):
        v = np.linspace(0, 1, 18)
        high = h0 + .035 * np.sin(5 * v + 20 * h0) - sag * np.sin(np.pi * v) + .012 * np.sin(17 * v + 9 * h0)
        k = np.sin(np.pi * np.clip(v * .94 + .03, 0, 1)) ** .45
        c.crease([skin_(z0 + (z1 - z0) * a, b_) for a, b_ in zip(v, high)], w_ * k, d_, on=S7, n=60, e=k)
        c.add([skin_(z0 + (z1 - z0) * a, b_ + .062) for a, b_ in zip(v, high)], .058 * k + .004, on=S7, k=0, e=1, op="B", amp=.019, n=60, label=SKIN)
    for z0, lean in ((.44, .10), (.35, .16), (.26, .20), (-.86, -.14), (-.95, -.12), (-1.04, -.08)):
        v = np.linspace(0, 1, 10)
        c.crease([skin_(z0 - lean * a + .02 * np.sin(6 * a + 9 * z0), .20 + .52 * a) for a in v], .024, .022, on=S7, n=34)
    for i in range(6):                                              # from the collar down to the foreleg
        x = .20 + .055 * i
        c.crease([V(x, .62 - .01 * i, 1.06 - .035 * i), V(x + .07, .74, 1.06 - .05 * i), V(x + .13, .90, 1.00 - .05 * i), V(x + .16, 1.05, .92 - .05 * i)], g.uniform(.026, .042), g.uniform(.020, .032), on=["spine_006", "shoulder_L"], n=24)
    # what the shell can't hold: rolls of skin that press out under its edge along the flank, over the shoulder and over the hip, and hang there
    def roll(P_, rad, on, seed, k=.016, n_=56, thin=.8):
        P_ = A(P_, float)
        v = np.linspace(0, 1, 26)
        L = way(P_, v)
        for _ in range(3):
            L[1:-1] = (L[:-2] + 2 * L[1:-1] + L[2:]) / 4
        L[:, 1] += .011 * np.sin(9 * v + seed) + .007 * np.sin(23 * v + 2 * seed)
        k_ = np.clip(np.sin(np.pi * np.clip(v * .98 + .01, 0, 1)), 0, 1) ** .85 * (1.12 + .16 * np.sin(7 * v + 2.3 * seed) + .10 * np.sin(17 * v + seed))
        c.add(L, rad * thin * k_ + .003, rad * k_ + .003, rad * k_ * 1.1 + .003, on=on, k=k, n=n_, label=SKIN)
    sk = lambda z, y, out: V(at_(z)[0] * np.sqrt(max(.05, 1 - abs(2 * (y - at_(z)[1]) / (at_(z)[2] - at_(z)[1]) - 1) ** 2.2)) + out, y, z)  # noqa: E731
    roll([sk(.62, .97, .06), sk(.40, .95, .050), sk(.10, .925, .040), sk(-.25, .905, .035), sk(-.55, .91, .045), sk(-.78, .93, .06)], .100, S7, 1)
    roll([sk(.52, .82, .02), sk(.25, .78, .010), sk(-.05, .745, .005), sk(-.35, .74, .005), sk(-.62, .77, .02), sk(-.80, .80, .03)], .084, S7, 2)
    roll([sk(.44, .66, .0), sk(.15, .62, -.012), sk(-.15, .595, -.012), sk(-.48, .61, -.005), sk(-.74, .66, .0)], .066, S7, 3)
    def cuff(C, t0, rad, th, on, a0, a1, seed, lean=0.):
        """A roll of skin pushed together round a limb: it lies on the limb and moves with it."""
        o, ax = way(C, t0), unit(way(C, min(t0 + .08, 1)) - way(C, max(t0 - .08, 0)))
        x_ = unit(V(0, 1., 0) - ax * ax[1])                              # up, across the limb
        y_ = np.cross(ax, x_)
        v = np.linspace(0, 1, 22)
        a = np.radians(a0 + (a1 - a0) * v)
        L = [o + (x_ * np.cos(q) + y_ * np.sin(q)) * rad * (1 + .05 * np.sin(3 * q + seed)) + ax * (.016 * np.sin(2.3 * q + seed) + .008 * np.sin(6 * q + 2 * seed) + lean * np.sin(q)) for q in a]
        k_ = np.sin(np.pi * np.clip(v * .96 + .02, 0, 1)) ** .7 * (1 + .18 * np.sin(5 * v + seed))
        c.add(L, th * .8 * k_ + .003, th * k_ + .003, on=on, k=.022, n=44, up=o - V(0, 9, 0), label=SKIN)
    cuff(up1, .34, .215, .070, FORE[0], -150, 120, 1)
    cuff(up1, .56, .205, .056, FORE[0], -110, 165, 2, .02)
    cuff(up1, .76, .185, .040, FORE[0], -160, 60, 3, -.02)
    # the skin between arm and flank: a web that hangs from the elbow back to the ribs
    c.add([V(.62, .87, .70), V(.70, .80, .52), V(.72, .72, .30), V(.70, .66, .05)], [.10, .080, .055, .020], [.12, .11, .075, .03], [.12, .11, .075, .03], on=S7, k=.09, n=22, label=SKIN)
    roll([V(.55, .84, -.48), V(.88, .97, -.66), V(1.00, 1.00, -.90), V(.94, .98, -1.18), V(.52, .96, -1.42)], .076, HIND[0], 6)
    roll([V(.58, .70, -.48), V(.93, .86, -.66), V(1.04, .90, -.90), V(.97, .87, -1.16), V(.55, .82, -1.40)], .058, HIND[0], 7, k=.012)
    c.LINES = dict(up1=up1, lo1=lo1, up2=up2, lo2=lo2, tail=[r.at("pelvis")] + [r.at(x) for x in r.tail] + [r.tip[r.i(r.tail[-1])]], feet=((p, t), (f, u_)))
    return c


def make(folder, step=.006, keep=False, cell=.011, pose=None):
    """pose: the joints' movement [joint, 3, 4] when the head is out: the arms are turned there, and the skin is cut on them as they stand then."""
    c = body()
    r = c.rig
    h = Hide(folder + "/hull", c)
    ball = lambda p, rad, fade, size: "at " + " ".join(f"{v:.4f}" for v in (*p, rad, fade, size))  # noqa: E731
    F_ = c.LINES["feet"]
    h.net(cell, ["base .0085 .026 .4 .3"] + [ball((a + b) / 2 + V(0, -.02, .02), .22, .10, .0085) for a, b in F_] + ["at 0 .9 1.05 .40 .20 .009", ball((c.LINES["lo1"][0] + c.LINES["lo1"][2]) / 2, .34, .15, .0075), ball((c.LINES["lo2"][0] + c.LINES["lo2"][2]) / 2, .30, .15, .0085), "at .65 .72 -.2 .75 .3 .0105"], ((-.02, -.2, -4.3), (1.4, 1.5, 1.7)), keep=keep)
    P, N, lab = h.P, h.N, h.lab
    lip = STEP(np.abs(P[:, 0]), .10, .15) * STEP(-np.abs(P[:, 0]), -.52, -.42) * STEP(P[:, 2], .98, 1.08) * STEP(P[:, 1], .70, .78) * STEP(-P[:, 1], -.98, -.88)          # the opening for the head: no fold ends there like a step; the scene looks straight at it as the shell comes up
    P += (h.even(P, 40) - P) * lip[:, None]
    f_ = np.cross(P[h.F[:, 1]] - P[h.F[:, 0]], P[h.F[:, 2]] - P[h.F[:, 0]])
    N[:] = rows(np.stack([np.bincount(h.F.ravel(), np.repeat(f_[:, j], 3), len(P)) for j in range(3)], 1))
    x, y, z = P.T
    near = lab.argmin(1) if lab.shape[1] <= 8 else np.where(lab.min(1)[:, None] == lab, 1, 0).argmax(1)
    claw = lab[:, CLAW] < .0025
    leg = (near == LEG) | (near == FOOT) | claw
    d = {}
    for k in ("up1", "lo1", "up2", "lo2", "tail"):
        d[k] = on_line(P, c.LINES[k])
    fore = z > .2
    lim = np.where(fore, np.minimum(d["up1"][1], d["lo1"][1]), np.minimum(d["up2"][1], d["lo2"][1]))
    down = np.where(fore, np.where(d["lo1"][1] < d["up1"][1], d["lo1"][0], -.2), np.where(d["lo2"][1] < d["up2"][1], d["lo2"][0], -.2))                    # along the lower leg from elbow or knee, m
    onto = np.where(fore[:, None], np.where((d["lo1"][1] < d["up1"][1])[:, None], d["lo1"][2], d["up1"][2]), np.where((d["lo2"][1] < d["up2"][1])[:, None], d["lo2"][2], d["up2"][2]))
    v = P - onto
    front = rows(v) @ unit(V(.50, 0, .87))                            # 1 on the outer front edge of a leg
    # ---- how the skin lies
    tail = near == TAIL
    h.flow[:] = V(0, -.6, -1)
    h.flow[leg] = V(0, -1, .05)
    h.flow[near == FOOT] = V(.2, -.5, 1)
    h.flow[tail] = V(0, -.2, -1)
    pick = waves(P, .30, 12)
    size = .0135 + .0055 * pick
    size = np.where(near == SKIN, .0112 + .0060 * pick, size)
    size = np.where(near == COLLAR, .0095 + .0035 * pick, size)
    hard = STEP(front, .45, .90) * STEP(down, -.06, .08) * leg * np.where(fore, 1., .35)        # where the big scales are: the front edge of the forelegs
    size = np.where(leg, .0120 + .020 * hard + .002 * pick, size)
    size = np.where(near == FOOT, np.where(N[:, 1] > .2, .0165, .010), size)
    size = np.where(tail, ip(-z, (1.3, .017), (2.4, .020), (3.9, .010)), size)
    ang = np.arctan2(v[:, 0], v[:, 2])
    ln = np.where(leg, y, z)
    h.put(slice(None), SIZE=np.maximum(size, .006), LONG=1.2, DOME=.36, OVER=.12, KEEL=0, RING=.0040, RINGW=.040, ROW=.0036, ROWW=.034, S=ln + .02 * waves(P, .2, 5), T=np.where(leg, ang * .16, y), MICRO=.0014)
    h.put(leg, OVER=.55 * hard, KEEL=.75 * hard, DOME=.42 - .12 * hard, LONG=1.15 + .25 * hard, RING=.0036 * (1 - .6 * hard), RINGW=.030)
    h.put(tail, OVER=.35, KEEL=.5, DOME=.4)
    mouth = (np.abs(x) < .50) & (z > 1.0) & (y > .66) & ~leg
    h.put(mouth, DOME=.62, OVER=.16, SIZE=np.maximum(.0105 + .0045 * pick, .008), RING=.0030)
    h.put(near == FOOT, OVER=.30, KEEL=.2, DOME=.55, RING=.0018)
    h.put(near == BELLY, SIZE=.03, DOME=0, OVER=0, KEEL=0, RING=.0026, RINGW=.022, ROW=.0016, S=np.abs(x) * .8 + .12 * np.sin(5 * z), T=z, MICRO=.0009)
    h.put(claw, SIZE=.03, DOME=0, OVER=0, KEEL=0, RING=.0006, RINGW=.010, ROW=.0014, ROWW=.007, S=np.linalg.norm(P - A([F_[0][0] if f else F_[1][0] for f in fore]), axis=1), T=y * 1.0, MICRO=.0004)
    h.settle((claw | (near == BELLY)).astype(float))
    # ---- pointed scales in rows down the outer front of the legs, as a snapping turtle has; a crest on the tail
    pl = np.where(leg & ~claw & (near != FOOT))[0]
    for k, C, n_, w0 in (("lo1", c.LINES["lo1"], 7, .044), ("lo2", c.LINES["lo2"], 5, .024)):
        for i, a in enumerate(np.linspace(.10, .88, n_)):
            o = way(C, a)
            for j, turn in enumerate((-34, -8, 18, 44)):
                if h.rng.uniform() < .22:
                    continue
                w_ = np.radians(turn + (17 if i % 2 else 0) + h.rng.uniform(-6, 6))
                dr = V(np.sin(w_ + .52), 0, np.cos(w_ + .52))
                q = P[pl] - o - V(0, h.rng.uniform(-.012, .012), 0)
                s_ = (rows(q) @ dr - 2 * np.abs(q[:, 1]) - .0).argmax()
                wd = w0 * ip(a, (.08, .50), (.55, .85), (.8, 1.05)) * h.rng.uniform(.70, 1.12) * (1 - .35 * abs(j - 1.5) / 1.5) * (1.0 if k[:2] == "lo" else .85)
                h.plate(P[pl][s_], wd, wd * h.rng.uniform(.75, 1.0), over=.80, keel=1.0, dome=.34, lift=.012 + .20 * wd, depth=.010, fw=V(0, -1, 0) + .35 * dr, only=np.arange(len(P)) == pl[s_])
    warts = np.where(((near == COLLAR) | ((near == SKIN) & (z > .55)) | (leg & (front < .1) & (y > .35))) & (N[:, 1] < .7))[0]                     # pointed warts on collar, shoulder and the backs of the legs
    for i in h.rng.choice(warts, 90, replace=False):
        wd = h.rng.uniform(.011, .024)
        h.plate(P[i], wd, wd * 1.1, over=0, dome=h.rng.uniform(.8, 1.4), depth=.003, lift=.003, only=np.arange(len(P)) == i)
    m = np.abs(x) < .02
    for zz in np.arange(-1.75, -3.8, -.135):
        i = np.where(m & (N[:, 1] > .5) & tail)[0]
        if len(i):
            i = i[np.abs(z[i] - zz).argmin()]
            wd = ip(-zz, (1.7, .050), (2.6, .046), (3.8, .018))
            h.plate(P[i], wd, wd * 1.25, over=.8, keel=1.0, dome=.6, lift=.035 * wd / .05, depth=.006, fw=V(0, .25, -1), only=np.arange(len(P)) == i, mid=True)
    hidden = ((y > 1.02) & (z < .85) & (x < .62)) | ((near == SKIN) & (y > 1.0) & (z < .55) & (z > -1.1))                    # under the shell: nobody ever sees it
    fine = np.where(hidden, step * 4, np.where(z < -1.5, step * 1.8, step)) * np.where(claw, .8, 1)
    L_ = c.LINES                                                    # armpit and groin: the skin there stretches
    far_ = lambda p, a, b: 1 - STEP(np.linalg.norm(P - p, axis=1), a, b)  # noqa: E731
    h.tie(c, np.maximum(far_(L_["up1"][3] + V(-.08, .06, -.20), .16, .42), far_(L_["up2"][3] + V(-.08, .04, .16), .14, .34)) * (np.abs(y - .9) < .5))
    Q, F = h.make(fine, left=2.5, pose=pose)
    Q, _ = heal(Q, F)
    J, W = h.weigh(c)
    if pose is not None:
        Q = h.back(Q, J, W, pose)
    i = h.src[h.WF[h.tri]]
    mix = lambda v: np.einsum("ij,ij->i", A(v, float)[i], h.bar)  # noqa: E731
    return {"clay.P": Q, "clay.F": F, "clay.J": J, "clay.W": W, "clay.det": h.det, "clay.claw": mix(claw), "clay.hard": mix(hard), "clay.collar": mix(near == COLLAR), "clay.leg": mix(leg)}, h, c


if __name__ == "__main__":
    out, h_, c_ = make(sys.argv[1], float(sys.argv[2]), "keep" in sys.argv, float(os.environ.get("CELL", ".011")), np.load(os.path.join(os.path.dirname(os.path.abspath(__file__)), "stands.npy")))
    np.savez(sys.argv[3], **out)
