# SPDX-License-Identifier: MIT
"""The player on a wild crocodile, without a saddle: on its back while it chews, flat down on it, one fist round the stump behind its right shoulder, the other hooked over the plates across from it,
the knees clamped in behind its forelegs. It slides into the water backwards and rolls. What the rider does is told in the animal's own space: art/anim/rider.py takes a roll out before
it asks, and turns the rider with the animal afterwards, so whoever holds on goes round with it.

Space: x to the right, y up, z ahead, as in rider.py. A lean of 1 is the whole body out over the right flank, -1 over the left one. art/croc/rider.py adds these to its own."""
import functools
import math
import types

import numpy as np

HIPS = np.array([0, 1.392, .215])                            # the pelvis joint of somebody who lies on the bare back: the plates' tops are at 1.27
HOLD = {-1: np.array([-.285, 1.205, 1.055]), 1: np.array([.350, 1.205, 1.085])}       # the wrists: over the plates on the left, behind and outside of the stump on the right
FOOT = {-1: np.array([-.690, .825, .160]), 1: np.array([.690, .825, .160])}         # the toe joints, on the flanks
KNEE = np.array([.34, .31, .89])                             # which way the knees point: out and ahead, into the corner behind the forelegs
SITS = np.array([0, 1.402, .300])                            # the pelvis of somebody who sits up on it
ROOT, ARM = np.array([.183, .444, -.045]), .515             # an arm's root from the pelvis, in the chest's frame, and how far its wrist gets before the arm pulls
LEG = .800                                                  # from the hip joint to the toe joint of a leg that is still a little bent
SPLIT, ROUND = .75, (.82, 1.98)                              # when a roll that is held parts from one that isn't; from when to when it goes round (art/croc/tame.py)
WAY = ((0, 0, .968, .50, 0), (.16, .10, .985, .49, 0), (.34, .48, .93, .44, 4), (.55, .93, .76, .36, 18), (.80, 1.30, .54, .28, 40), (1.10, 1.56, .35, .22, 60), (1.50, 1.74, .22, .18, 72), (2.0, 1.82, .16, .16, 75), (2.62, 1.84, .15, .16, 75))
#      the player's own place when the water takes them off: seconds, out to the side, up, ahead, degrees turned towards the animal. Not mounts/croc.json's "fall", which ends on the ground


def clips(r):
    """{name: (its clips, part, loop)}. r: the module rider.py."""
    along, smooth_all, TAU = r.along, r.smooth_all, r.TAU

    def rows(M, v):
        return np.einsum("nab,nb->na", M[:, :3, :3], v) + M[:, :3, 3]

    def told(M):
        """Turns -> pitch, yaw, roll of rider.turn: of the two ways to say it the one with less yaw, so that somebody who lies head down has a pitch over 90."""
        p, y, q = r.bareback.angles(M)
        wrap = lambda a: (a + 180) % 360 - 180
        P, Y, Q = 180 - p, wrap(y + 180), wrap(q + 180)
        far = np.abs(y) + np.abs(q) > np.abs(Y) + np.abs(Q)
        return np.where(far, wrap(P), p), np.where(far, Y, y), np.where(far, Q, q)

    def turns(sc, part):
        return np.array([r.turn(*x) for x in zip(*(getattr(sc, part + k) for k in "pyr"))])

    def trunk(sc, **parts):
        """p, c, h: how pelvis, chest and head are turned."""
        for part, M in parts.items():
            for k, a in zip("pyr", told(M)):
                setattr(sc, part + k, a)

    def lain(st, heading, tipped, pitch):
        """Somebody who lies: where the head points (to the right), how far they are tipped over to the right about their own length, how far forward. rider.turn's yaw and roll are one and the same there."""
        return st.M[:, :3, :3] @ np.array([r.Ry(a) @ r.Rz(-b) @ r.Rx(c) for a, b, c in zip(*np.broadcast_arrays(heading, tipped, pitch, np.zeros(st.n))[:3])])

    def low(st, lean=0.0, lift=0.0, slide=0.0, on=0.0, look=36.0, turned=0.0, pp=84.0, cp=94.0, flung=0.0, tight=1.0, nod=0.0):
        """Flat on its back. All of them numbers or one number for each picture. lean: -1 .. 1, the body's own work: the hips far out over a flank, the shoulders at the holds, as sailors
        hang out of a boat; flung: -1 .. 1, the same way, but the water does it: hips and legs go
        first and the shoulders last. lift, slide, on: metres the hips are up, to the right, ahead. look: how far the face is turned down; turned: to the right; nod: tipped that way."""
        n = st.n
        lean, lift, slide, on, look, turned, pp, cp, flung, tight, nod = (np.zeros(n) + v for v in (lean, lift, slide, on, look, turned, pp, cp, flung, tight, nod))
        sc = r.Score(st)
        a, b = np.abs(lean), np.abs(flung)
        off = np.stack([slide + .430 * lean + .150 * flung, lift - .040 * a + .045 * b, on + .200 * a + .010 * b], 1)
        sc.pelvis = rows(st.M, HIPS + off)
        trunk(sc, p=lain(st, -32 * lean - 17 * flung, 26 * lean + 12 * flung, pp - 6 * a - 4 * b), c=lain(st, -40 * lean - 25 * flung, 34 * lean + 6 * flung, cp - 6 * a - 5 * b),
              h=lain(st, turned - 8 * lean - 6 * flung, 24 * lean - 8 * flung + nod, look))
        sc.shrug += 6 + 4 * tight
        sc.reach += 10
        sc.slump += 2
        grip = lambda s: np.einsum("nab,b->na", st.withers[:, :3, :3], HOLD[s]) + st.withers[:, :3, 3]
        sc.hand = {s: grip(s) for s in (-1, 1)}
        sc.palm = {-1: np.zeros(n), 1: np.zeros(n) + .28}   # the right fist stands on the stump, the left one lies over the plates
        sc.fist = np.zeros(n) + .72
        sc.elbow = {s: np.stack([s * (.95 - .30 * s * lean), -.12 + .30 * s * lean, -.30 + 0 * a], 1) for s in (-1, 1)}
        sc.facing = sc.thighs = st.M[:, :3, :3]
        sc.hinge, sc.supple, sc.give = True, .05, 0.0
        for s in (-1, 1):
            out, over = np.clip(s * lean, 0, 1), np.clip(-s * lean, 0, 1)      # the leg on the side one leans to goes out and down as a weight; the other one's knee comes up over the back and hooks on
            far, near = np.clip(s * flung, 0, 1), np.clip(-s * flung, 0, 1)
            sc.free[s] = np.ones(n)
            toe = np.stack([s * (.400 * out - .330 * over + .170 * far + .020 * near), -.060 * out + .430 * over + .45 * over * (1 - over) + .110 * far + .120 * near, -.060 * out + .020 * over - .240 * far - .110 * near], 1)
            sc.toe[s] = rows(st.M, FOOT[s] + toe)
            sc.bare[s] = np.stack([s * (KNEE[0] - .25 * out), KNEE[1] + .20 * out + .55 * over + .30 * near, KNEE[2] + .10 * over], 1)
            sc.tip[s] = -50 - 14 * out - 8 * far
        return pulled(sc)

    def pulled(sc):
        """Fists that don't let go: where the body would be further off than an arm is long, the arms draw it back to them. And no leg is stretched until it is straight."""
        chest, hips = turns(sc, "c"), turns(sc, "p")
        for _ in range(6):
            back = np.zeros_like(sc.pelvis)
            for s in (-1, 1):
                d = sc.hand[s] - sc.pelvis - chest @ (ROOT * [s, 1, 1])
                far = np.linalg.norm(d, axis=1)
                back += d * (.012 * np.logaddexp(0, (far - ARM) / .012) / far)[:, None]
            sc.pelvis = sc.pelvis + .7 * back * [1, 0, 1]      # along the back, not down into it
        for s in (-1, 1):
            d = sc.toe[s] - sc.pelvis - hips @ np.array([s * .095, -.05, 0])
            far = np.linalg.norm(d, axis=1)
            sc.toe[s] = sc.toe[s] - d * (.02 * np.logaddexp(0, (far - LEG) / .02) / far)[:, None]
        return sc

    def tremble(t, n, k=0.0):
        """Muscles at their end: small, quick, never quite even."""
        return .6 * np.sin(TAU * 7.3 * t + k) + .4 * np.sin(TAU * 10.9 * t + 1.7 + 2 * k)

    def quiet(st, stride, T=None):
        """On its back while it still chews: as flat as one can, the face beside the plates, watching the head in front."""
        t = st.t
        b = np.sin(TAU * t / 2.1)
        sc = low(st, look=30, cp=92 - 1.2 * b, tight=.6, turned=-10 + 3 * np.sin(TAU * t / 4.2))
        sc.arch += 1.2 * b
        return sc

    def holds(st, stride, lean=0.0):
        """Between two rolls, the breath held: the fists take a new hold, one after the other, the face goes from one side of its neck to the other: which way will it go?"""
        t, T = st.t, st.t[-1]
        a, b = np.sin(TAU * t / T), np.sin(TAU * 2 * t / T + .6)
        busy = 1 - abs(lean)
        sc = low(st, lean + .035 * a + .02 * abs(lean) * np.sin(TAU * 3 * t / T), lift=.012 + .008 * b, look=36 + 3 * b, turned=busy * 20 * np.tanh(1.8 * a), pp=83 + 1.5 * b, cp=93 + 1.5 * a)
        sc.shrug += 2 * b
        for s, at in ((-1, .30), (1, 1.45)):
            w = np.array([r.bump(v, at, at + .11, at + .15, at + .32) for v in t]) * busy
            sc.hand[s] = sc.hand[s] + np.outer(w, [s * .012, .034, -.020])
        for s in (-1, 1):                                    # the water lifts the feet, the knees stay
            sc.toe[s] = sc.toe[s] + np.outer(.022 * np.sin(TAU * t / T + 1.2 * s), [s * .8, .5, 0])
        return sc

    def comes(t):
        """How much of the pause's own small life is left in a clip that begins and ends in it."""
        T = t[-1]
        return 1 - smooth_all(t, 0, .30) * (1 - smooth_all(t, T - .34, T))

    def from_the_pause(st, stride, sc, lean=0.0, till=None):
        """sc, but the first and the last picture are the first one of the pause: every roll begins and ends there."""
        return mixed(holds(st, stride, lean), sc, 1 - comes(st.t) if till is None else till)

    def mixed(a, b, w):
        """a where w is 0, b where it is 1, with everything a free rider has (rider.between leaves the legs' own things alone)."""
        M = {k: np.array([r.rmix(x, y, v) for x, y, v in zip(turns(a, k), turns(b, k), np.asarray(w, float))]) for k in "pch"}
        out = r.between(a, b, w)
        trunk(out, **M)
        K = np.asarray(w, float)[:, None]
        full = lambda v: np.broadcast_to(v, (len(w), 3))
        for s in (-1, 1):
            out.bare[s] = full(a.bare[s]) * (1 - K) + full(b.bare[s]) * K
            out.tip[s] = a.tip[s] * (1 - w) + b.tip[s] * w
            out.own[s] = a.own[s] * (1 - w) + b.own[s] * w
            out.free[s] = np.ones(len(w))
            pa, pb = (np.zeros(len(w)) if q.palm is None else q.palm[s] for q in (a, b))
            out.palm = {**(out.palm or {}), s: pa * (1 - w) + pb * w}
        return out

    def rolled(side, to=0):
        """It goes round to `side` (-1 left) and the rider with it. The water drags whoever is on top the other way: the hips go first, then the legs; as it stops they are thrown over to the side it
        turned to, and pull themselves back. to: they lean, -1 left, 1 right, all along: too late, or the wrong way."""
        def part(st, stride):
            t = st.t
            sees = smooth_all(t, .14, .34) * (1 - smooth_all(t, .78, 1.0))
            drag = along(t, (0, 0), (.80, 0), (1.04, .85), (1.38, 1.0), (1.68, .62), (1.98, -.42), (2.16, -.22), (2.40, 0))
            press = smooth_all(t, .55, .85) * (1 - smooth_all(t, 1.90, 2.30))
            lag = along(t, (0, 0), (.88, 0), (1.16, .8), (1.50, 1.0), (1.80, .5), (2.06, -.35), (2.40, 0))
            hold = to * (1 - .55 * press)
            sc = low(st, hold + .05 * tremble(t, st.n) * press * abs(to), lift=.035 * np.abs(drag), look=36 + 18 * press, turned=side * 24 * sees * (1 - abs(to)) - side * 16 * lag, flung=-side * drag, cp=94 + 3 * press)
            sc.shrug += 6 * press
            for s in (-1, 1):                                # the legs come last
                sc.toe[s] = sc.toe[s] + np.outer(-side * (lag - drag), [.16, 0, -.05])
            return from_the_pause(st, stride, sc, to)
        return part

    def fought(side):
        """It wants to go round to `side`; the rider throws the whole body out over the other flank, as far as the arms are long, and hangs there. It stays standing on its side, the rider works
        at it, jerk by jerk, and it has to go back; they come back over the middle with it."""
        w = -side

        def part(st, stride):
            t = st.t
            lean = along(t, (0, 0), (.16, 0), (.34, .42), (.52, .92), (.70, 1.0), (.90, .94), (1.06, 1.04), (1.16, .96), (1.24, 1.10), (1.36, .99), (1.46, 1.13), (1.58, 1.08), (1.76, .80), (1.98, .22), (2.12, -.07), (2.40, 0))
            work = smooth_all(t, .72, .98) * (1 - smooth_all(t, 1.52, 1.74))
            jerk = sum(np.array([r.bump(v, a, a + .07, a + .10, a + .24) for v in t]) for a in (.98, 1.18, 1.38))
            sc = low(st, w * (lean + .018 * tremble(t, st.n) * work), lift=.02 * jerk, look=36 + 10 * work - 8 * jerk, turned=w * 10 * work, on=-.02 * work, cp=94 - 3 * jerk, nod=1.2 * tremble(t, st.n, .5) * work)
            sc.shrug += 5 * work + 3 * jerk
            sc.toe[w] = sc.toe[w] + np.outer(jerk, [w * .05, .07, .04]) + np.outer(.012 * tremble(t, st.n, 1.0) * work, [0, 1, 0])      # the free leg pushes down on the water with every jerk
            return from_the_pause(st, stride, sc)
        return part

    def goes_in(st, stride):
        """It drops the meat, throws its head round and hisses: the rider sees teeth and makes themselves small. It pushes off backwards: the hips are left ahead, the arms fold; it stops in the water,
        and they are pulled long. A last breath as the water comes over the back, and down."""
        t = st.t
        fright = np.array([r.bump(v, .20, .34, .50, .74) for v in t])
        shoved = along(t, (0, 0), (.55, 0), (.76, 1.0), (.98, .55), (1.18, -.35), (1.42, -.85), (1.62, -.35), (2.0, 0))
        gulp = np.array([r.bump(v, 1.12, 1.34, 1.44, 1.66) for v in t])
        under = smooth_all(t, 1.42, 1.70)
        sc = low(st, .16 * np.sin(TAU * 1.6 * (t - .55)) * smooth_all(t, .55, .8) * (1 - smooth_all(t, 1.3, 1.9)), lift=.045 * np.clip(shoved, 0, 1) + .012 * under, on=.075 * shoved,
                 look=30 - 20 * fright - 34 * gulp + 8 * under, turned=-10 * (1 - fright) * (1 - under), pp=84 - 5 * np.clip(shoved, 0, 1), cp=92 - 7 * fright - 9 * np.clip(shoved, 0, 1) - 13 * gulp + 2 * under)
        sc.shrug += 5 * fright + 3 * under
        for s in (-1, 1):
            sc.toe[s] = sc.toe[s] + np.outer(np.clip(shoved, 0, 1), [s * .05, .06, -.05]) + np.outer(np.clip(-shoved, 0, 1), [s * .02, .05, .05])
        a = mixed(quiet(st, stride), sc, smooth_all(t, .05, .30))
        return mixed(a, holds(st, stride), smooth_all(t, 1.72, 2.0))

    def sits(st, stride):
        """On the bare back, upright, in water to the hips: wet, worn out, pleased. The hands lie on the thighs, the knees hang wide."""
        T, t = st.t[-1], st.t
        sc = r.Score(st)
        q = st.soft(st.roll, .06, .06)
        sc.pelvis = st.at(SITS)
        sc.pp += -3 + .8 * st.pitch
        sc.pr += .8 * st.roll
        sc.cp += 27 + .3 * st.pitch
        sc.cr += -.5 * q
        sc.hp += 10
        sc.slump += 8
        w = r.wander(T, 23, (1, 2))(t)
        sc.pelvis[:, 0] += .010 * w
        sc.cr += 3.0 * w
        sc.hr -= 1.6 * w
        sc.hy += 16 * np.tanh(2 * r.wander(T, 29, (1, 2))(t))
        for s in (-1, 1):
            sc.on[s] = np.zeros(st.n)
            sc.hand[s] = st.at([s * .250, 1.420, .520])
            sc.elbow[s] = np.array([s * .80, -.35, -.55])
            sc.free[s] = np.ones(st.n)
            sc.toe[s] = st.at([s * .775, .845, .420]) + np.outer(.012 * np.sin(TAU * 3 * t / T + s), [s, 0, 1])
            sc.bare[s] = np.array([s * .85, .50, 1.0])
            sc.tip[s] = np.zeros(st.n) - 26
        sc.palm = {s: np.zeros(st.n) for s in (-1, 1)}
        sc.fist = np.zeros(st.n) + .22
        sc.facing = sc.thighs = st.M[:, :3, :3]
        sc.hinge, sc.supple, sc.give = True, .05, 0.0
        r.alive(sc, T, max(round(T / 2.6), 1), 1.8, .3, 31)
        return sc

    def wins(st, stride):
        """One last try, a weak one: the rider only has to lay the weight against it. The air goes out of the animal, it sinks: is that all? Up they come. The rider pushes off the plates, the head comes out of
        the water first and goes back, the mouth takes all the air there is; and it goes out again, long, the shoulders with it."""
        t = st.t
        weak = np.array([r.bump(v, .42, .72, .92, 1.30) for v in t])
        asks = np.array([r.bump(v, 1.15, 1.50, 1.95, 2.45) for v in t])
        rises = smooth_all(t, 2.30, 3.05)
        sc = low(st, .38 * weak, look=36 - 16 * asks - 22 * rises, turned=14 * asks * np.sin(TAU * (t - 1.2) / 1.1), cp=93 - 9 * asks - 17 * rises, pp=83 - 7 * rises, lift=.012 + .02 * rises)
        sc = mixed(holds(st, stride), sc, smooth_all(t, .05, .40))
        up = smooth_all(t, 2.92, 3.52)
        out = mixed(sc, sits(st, stride), up)
        gasp = np.array([r.bump(v, 2.98, 3.30, 3.42, 3.78) for v in t])
        sigh = np.array([r.bump(v, 3.52, 3.82, 3.90, 4.20) for v in t])
        for k, back, down in (("h", 44, 18), ("c", 21, 13)):
            trunk(out, **{k: turns(out, k) @ np.array([r.Rx(-back * a + down * b) for a, b in zip(gasp, sigh)])})
        out.arch = out.arch + 12 * gasp
        out.shrug = out.shrug + 9 * gasp - 5 * sigh
        out.slump = out.slump + 13 * sigh
        for s in (-1, 1):                                    # the hands walk back over the plates, one after the other
            hop = np.array([r.bump(v, 2.92, 3.14, 3.20, 3.44) for v in t]) if s < 0 else np.array([r.bump(v, 3.08, 3.32, 3.38, 3.60) for v in t])
            out.hand[s] = out.hand[s] + np.outer(hop, [0, .055, 0])
        return out

    def climbs(s, walk):
        """Beside it, low; the hands go ahead onto the back, both feet push off, the belly slides over the edge, the far leg comes over behind, low, and down: flat, and still. The walk to it is the one of
        art/anim/mount.py. Written for the left."""
        near, far, m = s, -s, -s                             # x to the left is negative, as for the left; m mirrors it

        def lies(st, stride, T=None):
            return quiet(st, stride)
        step = r.mount.up(s, walk, types.SimpleNamespace(sit=lies, near=((.32, -.80, .30, .16), (.95, -.72, .9, .3)), hands=((0, 2, .5),) * 4))

        def part(st, stride):
            c = st.t - walk["seconds"]
            at = lambda v: int(np.argmin(np.abs(c - v)))
            sc, end = step(st, stride), quiet(st, stride)
            i, j = at(-.02), at(1.2)
            sinks = st.M[j, 1, 3]                            # how much lower its back is while it lies there and chews: the ways below are written on one that stands
            Y = lambda *k: [(q[0], m * q[1], q[2] + sinks, q[3]) for q in k]
            go = smooth_all(c, -.08, .08)
            G = go[:, None]
            P = along(c, (-.1, *sc.pelvis[i]), (0, *(sc.pelvis[i] + [-m * .03, -.03, 0])), *Y((.14, -.95, 1.095, .345), (.28, -.76, 1.215, .315), (.42, -.555, 1.375, .27), (.56, -.36, 1.455, .225), (.72, -.165, 1.465, .20), (.88, -.045, 1.435, .20)),
                      (1.06, *end.pelvis[j]), (9, *end.pelvis[j]))
            late = smooth_all(c, 1.0, 1.2)[:, None]
            sc.pelvis = (sc.pelvis * (1 - G) + P * G) * (1 - late) + end.pelvis * late
            yaw = abs(float(sc.py[i]))

            def angle(name, *keys, side=1.0):
                a, b = getattr(sc, name), getattr(end, name)
                k = along(c, (-.1, a[i] * side), *keys, (1.06, b[j] * side), (9, b[j] * side)) * side
                setattr(sc, name, (a * (1 - go) + k * go) * (1 - late[:, 0]) + b * late[:, 0])
            angle("pp", (.10, 26), (.26, 38), (.44, 58), (.62, 73), (.84, 82))
            angle("cp", (.10, 42), (.26, 52), (.44, 66), (.62, 81), (.84, 90))
            angle("hp", (.10, 12), (.26, 8), (.44, 14), (.62, 26), (.84, 30))
            angle("py", (.10, yaw), (.26, yaw * .85), (.44, yaw * .60), (.62, yaw * .34), (.84, 4), side=m)
            angle("cy", (.10, yaw * .9), (.26, yaw * .72), (.44, yaw * .44), (.62, yaw * .20), (.84, 0), side=m)
            angle("hy", (.10, yaw * .8), (.26, yaw * .5), (.44, yaw * .2), (.62, 0), (.84, -4), side=m)
            angle("pr", (.10, 0), (.30, 0), (.50, 15), (.66, 13), (.86, 2), side=m)
            angle("cr", (.10, 0), (.30, 3), (.50, 9), (.66, 6), (.86, 0), side=m)
            angle("hr", (.10, 0), (.44, 0), (.84, 0), side=m)
            for f in ("slump", "arch", "shrug", "reach"):
                setattr(sc, f, getattr(sc, f) * (1 - go) + getattr(end, f) * go)
            # the feet: both push off, the near one last; it trails up the flank, the far one comes round behind and over
            lift = {near: .15, far: .12}
            ways = {near: ((.34, -.93, .52, .16), (.50, -.89, .86, -.06), (.66, -.84, 1.00, -.02), (.84, -.79, .93, .14)),
                    far: ((.26, -1.02, .62, -.02), (.40, -.90, 1.14, -.10), (.54, -.46, 1.53, -.16), (.68, .06, 1.60, -.15), (.82, .48, 1.36, -.03), (.94, .70, 1.04, .12))}
            for f in (near, far):
                was = sc.toe[f].copy()
                stood = was[at(0)]                           # where it stands when the walk is over
                e = end.toe[f][j]
                path = along(c, (lift[f], *stood), *Y(*ways[f]), (1.08, *e), (9, *e))
                w = (c > lift[f])[:, None]
                sc.toe[f] = np.where(w, path, np.where((c > -.02)[:, None], stood, was))
                sc.toe[f] = sc.toe[f] * (1 - late) + end.toe[f] * late
                tip = sc.tip[f][at(.02)]
                sc.tip[f] = np.where(c > .02, along(c, (.02, tip), (lift[f], -44), (.45, -52), (.75, -58), (1.08, end.tip[f][j]), (9, end.tip[f][j])), sc.tip[f])
                sc.free[f] = np.ones(st.n)
                pole = np.broadcast_to(sc.bare[f], (st.n, 3)) / np.linalg.norm(np.broadcast_to(sc.bare[f], (st.n, 3)), axis=1)[:, None]
                bend = along(c, (-.1, f * .35, .20, 1.0), (.06, f * .95, .10, .40), (.40, f * 1.0, .20, .45), (.70, f * 1.0, .40, .65), (1.06, *end.bare[f][j]), (9, *end.bare[f][j]))
                sc.bare[f] = pole * (1 - G) + bend / np.linalg.norm(bend, axis=1)[:, None] * G
            # the hands: the near one straight to its hold, the far one flat onto the back; when the hips are over it goes on to its own
            for f, t0, t1 in ((near, -.12, .40), (far, -.10, .28)):          # the near one gets as far as its hold only as the feet push off
                lands = end.hand[f][j] if f == near else np.array([m * -.06, 1.345 + sinks, .60])
                before = np.array([m * (-.62 if f == near else -.60), 1.40 + sinks, .84 if f == near else .55])
                a = smooth_all(c, t0 - .06, t1 - .08)[:, None]
                b = smooth_all(c, t0 + .06, t1)[:, None]
                was = np.where((c > t0 - .06)[:, None], sc.hand[f][at(t0 - .06)], sc.hand[f])
                path = (was * (1 - a) + before * a) * (1 - b) + lands * b
                if f == far:
                    g = smooth_all(c, .54, .84)
                    path = path * (1 - g)[:, None] + end.hand[f] * g[:, None] + np.outer(np.sin(math.pi * g), [0, .10, 0])
                sc.hand[f] = path * (1 - late) + end.hand[f] * late
                sc.on[f] = np.ones(st.n)
                sc.own[f] = 1 - smooth_all(c, .10, .60)
                sc.elbow[f] = np.broadcast_to(sc.elbow[f], (st.n, 3)) * (1 - smooth_all(c, -.12, .30))[:, None] + end.elbow[f] * smooth_all(c, -.12, .30)[:, None]
            # as soon as the near fist holds, it draws the body in: the chest never gets further from it than an arm is long
            chest, w = turns(sc, "c"), smooth_all(c, .06, .30) * (1 - late[:, 0])
            for _ in range(8):
                d = sc.hand[near] - sc.pelvis - chest @ (ROOT * [near, 1, 1])
                far_ = np.linalg.norm(d, axis=1)
                sc.pelvis = sc.pelvis + .7 * d * (w * .02 * np.logaddexp(0, (far_ - ARM + .01) / .02) / far_)[:, None] * [1, 0, 1]
            for f in (near, far):                            # and on its way there no hand stretches further than its arm goes
                d = sc.hand[f] - sc.pelvis - chest @ (ROOT * [f, 1, 1])
                far_ = np.linalg.norm(d, axis=1)
                sc.hand[f] = sc.hand[f] - d * (smooth_all(c, -.30, -.20) * (1 - smooth_all(c, .26, .40)) * .012 * np.logaddexp(0, (far_ - ARM - .01) / .012) / far_)[:, None]
            sc.palm = {f: end.palm[f] * smooth_all(c, .5, .9) for f in (-1, 1)}
            k = smooth_all(c, .02, .24)
            sc.fist = .50 * (1 - k) + (.20 + .52 * smooth_all(c, .30, .95)) * k
            sc.facing = sc.thighs = np.array([r.rmix(r.turn(0, y), M[:3, :3], w) for y, M, w in zip(sc.py, st.M, smooth_all(c, .6, 1.1))])
            sc.hinge, sc.supple, sc.lets_go, sc.give = True, .05, None, 0.0
            return sc
        part.stays = True
        return part

    def taken(s):
        """The water takes them off to one side. One fist slips, the body swings out over the flank, the other one tears loose; over they go, slower and slower, arms and legs spread; they find out where up is, turn
        to the animal and stay there, treading water. Written for the left."""
        near, far, m = s, -s, -s
        C = [r.Curve([(k[0], k[i]) for k in WAY]) for i in range(1, 5)]
        X = lambda *k: [(q[0], m * q[1], *q[2:]) for q in k]

        def part(st, stride):
            t = st.t
            sc = holds(st, stride)
            here = np.array([[-m * C[0](v), C[1](v), C[2](v)] for v in t])
            yaw = np.array([m * C[3](v) for v in t])
            sc.place = (here, yaw)
            k = lambda *q: [(a, b, m * c_, m * d) for a, b, c_, d in q]
            # turns: seconds, turn to the side, over the flank, forward. On the belly, over the near side onto the back with the head still ahead; the legs sink, that brings the face round to the tail, and from
            # there it turns to the animal
            over = [(v, r.Ry(m * a) @ r.Rz(m * b) @ r.Rx(c_)) for v, a, b, c_ in ((0, 0, 0, sc.pp[0]), (.14, 0, 20, 80), (.32, -5, 72, 76), (.55, -9, 142, 78), (.82, 172, 0, -62), (1.12, 146, 0, -34), (1.45, 108, 0, 4), (1.80, 82, 0, 16), (2.30, 75, 0, 9), (9, 75, 0, 8))]
            Dp = r.bareback.turned(t, [(v, *(float(x[0]) for x in r.bareback.angles(M[None]))) for v, M in over], .05)
            Rc = r.bareback.turned(t, k((0, sc.cp[0] - sc.pp[0], 0, 0), (.18, 4, 8, -10), (.40, -10, 14, -20), (.66, -16, 10, -14), (.95, 10, 4, 6), (1.30, 24, 0, 6), (1.70, 12, 0, 0), (2.2, 4, 0, 0), (9, 4, 0, 0)), .05)
            Rh = r.bareback.turned(t, k((0, sc.hp[0] - sc.cp[0], 0, 0), (.20, -36, 0, 10), (.45, -14, -10, 14), (.75, 14, -12, 8), (1.10, 24, 0, 0), (1.45, 6, 10, 0), (1.75, -20, -6, 0), (2.10, -14, 4, 0), (2.4, -12, 0, 0), (9, -12, 0, 0)), .06)
            Dc = Dp @ Rc
            Dh = Dc @ Rh
            (sc.pp, sc.py, sc.pr), (sc.cp, sc.cy, sc.cr), (sc.hp, sc.hy, sc.hr) = (r.bareback.angles(D) for D in (Dp, Dc, Dh))
            up = along(t, (0, 0), (.4, .10), (.9, .55), (1.5, .95), (2.0, 1.0), (9, 1.0))
            float_ = .018 * np.sin(TAU * (t - 1.5) / 1.12) * smooth_all(t, 1.5, 2.0)
            P = along(t, *X((0, *(sc.pelvis[0] * [m, 1, 1])), (.14, -.13, 1.485, .22), (.32, -.57, 1.535, .25), (.55, -1.02, 1.40, .27), (.80, -1.28, 1.24, .25), (1.10, -1.55, 1.15, .22), (1.50, -1.74, 1.13, .19), (2.0, -1.82, 1.12, .17), (9, -1.84, 1.12, .16)))
            sc.pelvis = P + np.outer(float_, [0, 1, 0])
            loose = smooth_all(t, .10, .50)
            sc.slump = 2 + 8 * np.array([r.bump(v, .75, 1.10, 1.30, 1.7) for v in t])
            sc.shrug, sc.reach, sc.arch = sc.shrug * (1 - loose) + 2 * loose, sc.reach * (1 - loose) + 4 * loose, 10 * np.array([r.bump(v, .25, .50, .60, .95) for v in t])
            # in the pelvis's own frame: the legs trail and scissor, then tread, one after the other
            beat = TAU * (t - 1.30) / 1.12
            tread = smooth_all(t, 1.15, 1.75)
            for f, ph in ((near, 0.0), (far, math.pi)):
                own = along(t, (0, *(Dp[0].T @ (sc.toe[f][0] - sc.pelvis[0]) * [f, 1, 1])), *(((.11, .62, -.40, .02), (.22, .60, -.27, -.16)) if f == near else ((.22, .34, -.72, -.10),)), (.45, .28, -.80, -.20 if f == near else .12), (.75, .24, -.72, .22 if f == near else -.18), (1.05, .22, -.52, .30), (1.35, .20, -.66, .16), (9, .20, -.66, .16))
                kick = np.stack([.03 * np.sin(beat + ph + .8), .075 * np.sin(beat + ph + 1.5), .20 * np.sin(beat + ph)], 1)
                own = own * (1 - tread)[:, None] + (np.array([.18, -.76, .02]) + kick) * tread[:, None]
                sc.toe[f] = sc.pelvis + np.einsum("nab,nb->na", Dp, own * [f, 1, 1])
                sc.free[f] = np.ones(st.n)
                a = smooth_all(t, .05, .30)[:, None]
                side_ = along(t, *(((0, f, .3, .1), (.38, f, .3, .1), (.80, f * .3, .12, 1.0), (9, f * .3, .12, 1.0)) if f == near else ((0, f * .3, .12, 1.0), (9, f * .3, .12, 1.0))))      # the near knee goes outward, away from the flank, until the body is clear
                sc.bare[f] = sc.bare[f] / np.linalg.norm(sc.bare[f], axis=1)[:, None] * (1 - a) + side_ * a
                sc.tip[f] = sc.tip[f] * (1 - loose) + (-44 + 16 * np.sin(beat + ph + 2.2) * tread) * loose
            a = smooth_all(t, .02, .30)
            sc.facing = np.array([r.rmix(M[:3, :3], D, w) for M, D, w in zip(st.M, Dp, a)])
            sc.thighs = sc.facing
            # the arms, from the chest: the far fist slips first, the near one holds the whole body for a moment; both are flung wide, come in, and scull
            for f, off in ((far, .04), (near, .17)):
                root = sc.pelvis + np.einsum("nab,b->na", Dc, [f * .18, .45, 0])
                free = along(t, (0, .30, .20, .30), (off + .10, .20, .46, .14), (.55, .40, .34, -.06), (.80, .50, .10, .02), (1.10, .40, -.14, .30), (1.40, .42, -.10, .26), (9, .42, -.10, .26))
                scull = np.stack([.42 + .10 * np.sin(beat * 1.0), -.16 + .035 * np.sin(2 * beat + .5), .24 + .07 * np.cos(beat)], 1)
                free = free * (1 - tread)[:, None] + scull * tread[:, None]
                free = root + np.einsum("nab,nb->na", Dc, free * [f, 1, 1])
                w = smooth_all(t, off, off + .20)
                sc.hand[f] = sc.hand[f] * (1 - w)[:, None] + free * w[:, None]
                sc.own[f] = w
                sc.on[f] = np.ones(st.n)
                sc.palm[f] = sc.palm[f] * (1 - w)
                sc.elbow[f] = np.broadcast_to(sc.elbow[f], (st.n, 3)) * (1 - w)[:, None] + np.array([f * .55, -.55, -.62]) * w[:, None]
            sc.fist = .72 - .52 * smooth_all(t, .15, .45)
            sc.supple = .07
            return sc
        part.stays = True
        return part

    for f in (goes_in, wins):
        f.stays = True
    out = {"bare_in": ((("buck_in", 1),), goes_in, False), "bare_set": ((("buck_set", 1),), holds, True), "bare_won": ((("buck_won", 1),), wins, False), "bare_sit": ((("tread", 1),), sits, True)}
    for n, side in (("left", -1), ("right", 1)):
        out[f"bare_{n}"] = ((f"buck_{n}", 1),), rolled(side), False
        out[f"bare_{n}_held"] = ((f"buck_{n}_held", 1),), fought(side), False
        out[f"bare_set_to_{n}"] = (("buck_set", 1),), functools.partial(holds, lean=side), True
        for q, to in (("left", -1), ("right", 1)):
            out[f"bare_{n}_to_{q}"] = ((f"buck_{n}", 1),), rolled(side, to), False
        out[f"bare_off_{n[0]}"] = (("buck_set", 1),), taken(side), False
        for w in (w for w in r.ways.WALKS if "round" not in w):
            out[f"bare_on_{n[0]}{w['name']}"] = (("meat", 1),), climbs(side, w), False
    return out
