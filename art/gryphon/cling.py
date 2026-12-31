# SPDX-License-Identifier: MIT
"""On the cliff: talons over the lip, hind paws flat on the face, and how it gets there, springs off and climbs over.

The game stands the animal PITCH degrees nose up beside the rock (parts.perches; the path is in src/Perch/PerchPath.cs) and moves its place. So everything here is drawn in two spaces: the trunk in the animal's own, as in every clip;
each foot on a surface of the rock, which lies still in the world while the body moves. `place(t)` takes the animal's space into the world.
World: its place while it holds is the origin; the face of the rock is the plane z = FACE, the top of the rock y = LIP."""
import numpy as np

import air
import gwing
import talons
from kit import act, body, follow
from kit.clip import Clip
from kit.space import Rx, Ry, at, bump, smooth as S
from pegasus import fly, ground
from up import SHUT, after, hold, wings

FPS, D, mix = 60, dict, fly.mix
PITCH, FACE, LIP = 60.0, .35, 1.05
PITCHED, TOUCH, SET, HOLDS = .60, .70, 1.11, 1.7                              # moments of perch_in, as parts.perches has them: upright, the left claw is on, all four are on, it holds still
FORE, HIND = (.28, 1.05, .55), (.30, -.552, .35)                            # where the left talon's middle and the left hind sole stand, in the world


def rigid(R, p=(0, 0, 0)):
    M = np.eye(4)
    M[:3, :3], M[:3, 3] = R, p
    return M


def nose(deg):
    """The animal's space -> the world, nose up."""
    return rigid(Rx(-deg))


def surface(leg, p, normal="up", yaw=0.0):
    """A foot's own ground -> the world: there it stands flat as at rest; here its sole is at p, and lies on the top (up) or on the face (out) of the rock, toes ahead or up."""
    R = np.eye(3) if normal == "up" else np.array([[1.0, 0, 0], [0, 0, 1], [0, -1, 0]])
    R = R @ Ry(yaw * leg.side)
    sole = np.array([leg.F[0], 0, leg.F[2]])
    return rigid(R, np.array([p[0] * leg.side, *p[1:]]) - R @ sole)


def carried(leg, *way):
    """A foot on its way from one place on the rock to another, drawn as a ground of its own that moves: way: (second, y, z of its sole, lean: how far its toes point up, 90 flat on the face, 0 flat on the top, x). It stands before the first and after the last."""
    x, y, z, lean = (act.Curve([(w[0], w[i] if i < len(w) else abs(leg.F[0])) for w in way]) for i in (4, 1, 2, 3))
    sole = np.array([leg.F[0], 0, leg.F[2]])

    def M(t):
        R = Rx(-lean.raw(t)) @ Ry(10 * leg.side * min(max(lean.raw(t) / 90, 0), 1))
        return rigid(R, np.array([x.raw(t) * leg.side, y.raw(t), z.raw(t)]) - R @ sole)
    return M


class Cling(act.Act):
    """grounds: {leg: [(from second, surface or what gives one for a second), ...]}; a foot changes from one to the next while it hangs free. rows: the wings' keys, left and right.
    sky: (state of the flight, its second at t, how much of it at t): what the clip comes out of or goes over into."""

    def __init__(self, rig, seconds, trunk, foot, extra, place, grounds, rows, loop=False, sky=None):
        super().__init__(rig, seconds, trunk, foot, extra, soft=0.0 if loop else .03)
        self.place, self.grounds, self.rows, self.loop, self.sky, self.q = place, grounds, rows, loop, sky, {}

    def surface(self, k, t):
        q = self.grounds[k]
        M = next(M for a, M in reversed(q) if t >= a or a == q[0][0])
        return M(t) if callable(M) else M

    def look(self, t):
        """(the flight's look at t, its trunk with its own rocking put into it, how much of both)"""
        if self.sky is None or self.sky[2](t) <= 0:
            return None, None, 0.0
        if t not in self.q:
            state, when, _ = self.sky
            q = air.settled(self.rig, state, when(t) % fly.STATES[state][1], 0.0, 0.0)
            self.q[t] = q, air.trunk(self.rig, q)
        return *self.q[t], self.sky[2](t)

    def body(self, t):
        b, (_, c, w) = super().body(t), self.look(t)
        if w > 0:
            for f in b.FIELDS:
                setattr(b, f, mix(getattr(b, f), getattr(c, f), w))
        return b

    def channel(self, k, t):
        h, (q, _, w) = super().channel(k, t), self.look(t)
        if w > 0:
            for f in ("fx", "fy", "fz", "r", "curl", "blade"):
                h[f] = mix(h[f], q.legs[k].get(f, 0.0), w)
        return h

    def pose(self, t):
        rig, info = self.rig, {}
        b = self.body(t)
        out, fr = body.pose_trunk(rig, b)
        A = self.place(t)
        for k, leg in rig.legs.items():
            h, Q = self.channel(k, t), np.linalg.inv(self.surface(k, t)) @ A
            s, n = body.swing_blade(rig, out, fr, leg, h["blade"], h["lift"])
            own = {}
            info[k] = leg.keyed(own, Q @ fr[leg.carries], at(Q, s), Q[:3, :3] @ n, h, False, True) | D(roll=max(h["pitch"], 0.0) * (1 - min(max(h["free"], 0), 1)))
            back = np.linalg.inv(Q)
            out.update({j: back @ M for j, M in own.items()})
        body.settle(rig, out, b.breath)
        return out, fr, info

    def clip(self, name, wind, grip, perk=.55):
        n = round(self.seconds * FPS)
        frames, rolls = [], []
        for i in range(n + 1):
            t = i / FPS
            out, _, info = self.pose(t)
            q, _, w = self.look(t)
            own = [gwing.perked(ground.smooth(r, t), perk) for r in self.rows]
            out.update(gwing.pose(*(fly.blend(r, x, w) for r, x in zip(own, (q.L, q.R))) if q else own, body=out[gwing.CARRIER]))
            frames.append(out)
            rolls.append(info)
        if self.loop:
            frames[-1] = {j: M.copy() for j, M in frames[0].items()}
        follow.run(self.rig, frames, self.loop, follow.Style(wind=wind), FPS)
        for key in ("lf", "rf"):
            foot = talons.Foot(self.rig, key)
            joints = [foot.palm, *(j for _, J, *_ in foot.toes for j in J)]
            for i, f in enumerate(frames):
                t = i / FPS
                A = self.place(t)
                g = {j: A @ f[j] for j in joints}                                   # in the world, where the top of the rock is level: the front toes lie on it and don't go in, the hind one hooks over the edge
                foot.lay(g, talons.mixed(grip[key](t)), rolls[i][key]["roll"], LIP if at(g[foot.palm], foot.leg.F)[2] > FACE - .05 else None, hooks=("back",))
                back = np.linalg.inv(A)
                f.update({j: back @ g[j] for j in joints[1:]})
        return Clip(name, frames, self.loop, [])


# ------------------------------------------------------------------------------------------------------------------------- the way of its place (src/Perch/PerchPath.cs, parts.perches)
RELEASE, FLAPS, BACK, UP = .38, .90, 2.3, 5.5
OVER, STAND = 1.6, 1.5                                                      # it stands 1.5 m in from the edge at the end
quintic = lambda x: (lambda u: u * u * u * (u * (6 * u - 15) + 10))(min(max(x, 0.0), 1.0))


def sprung(t):
    goes = max(0.0, t - RELEASE)
    u = goes / (FLAPS - RELEASE)
    return np.array([0, UP * goes * u * (1 - u / 3), -BACK * S(u)])


def climbed(t):
    u = min(max(t / OVER, 0), 1)
    M = nose(PITCH * (1 - quintic(u)))
    M[:3, 3] = [0, (LIP + .14) * quintic(u / .48) - .14 * quintic((u - .8) / .2), (FACE + STAND) * quintic((u - .32) / .62)]
    return M


# ------------------------------------------------------------------------------------------------------------------------- holding on
HANG = D(y=-.47, z=.60, pitch=1., loin=17., chest=-10., neck=-44., head=-6., tail=4., tail_curl=-10.)
HALF = wings(fold=.40, raise_=38., sweep=-34., wrist=4., fan=.98, thumb=6., bend=3., fore_up=4.)
GRIP = D(stand=1)
CLOSED = wings(fold=1., raise_=2.)


def grounds(rig):
    fore = {k: surface(rig.legs[k], FORE, "up", 6) for k in ("lf", "rf")}
    hind = {k: surface(rig.legs[k], np.array(HIND) + [0, .07 if k == "lh" else -.07, 0], "out", 10) for k in ("lh", "rh")}
    return {**fore, **hind}


def alone(rig):
    return {k: [(0, M)] for k, M in grounds(rig).items()}


def still(t):
    return nose(PITCH)


def keys(**rows):
    """Trunk keys that begin where it holds on, and end there where they say HANG."""
    return {k: [(t, HANG.get(k, 0.0) if v is None else v) for t, v in r] for k, r in rows.items()} | {k: [(0, v)] for k, v in HANG.items() if k not in rows}


def both(f):
    return {"lf": f, "rf": f}


def glance(t, stops, quick=.17):
    """A bird's eye: the head goes to a place in one jerk and stays there. stops: [(second, value), ...]"""
    v = stops[0][1]
    for a, x in stops[1:]:
        v = mix(v, x, S(t, a, a + quick + .0022 * abs(x - v)))
    return v


def perch_in(rig):
    """Out of the hovering: it draws its claws up to the breast and beats against the way it comes; the left one goes up over the rim, open, comes down on it and hooks in, and the whole weight drops into that one leg. The hips swing in under
    it, the right claw follows, the hind paws slap on, and it pulls itself up tight. From the moment a foot touches it never moves again."""
    L, R, LH, RH, T = TOUCH, .98, 1.02, 1.11, HOLDS
    trunk = keys(y=[(0, 0), (.30, .02), (.56, -.04), (L, -.20), (.90, -.47), (1.10, -.56), (1.36, -.45), (T, None)], z=[(0, 0), (.20, -.10), (.44, .06), (.60, .32), (L, .48), (.84, .47), (1.02, .36), (1.36, .62), (T, None)],
                 pitch=[(0, 0), (.44, 5), (L, 8), (.90, -4), (1.14, 4), (1.42, 0), (T, None)], loin=[(0, 4), (.40, 2), (.62, 8), (L, 12), (.92, 28), (1.12, 21), (1.38, 14), (T, None)], chest=[(0, 0), (.30, -4), (.60, 5), (.74, 4), (.94, -8), (1.22, -13), (T, None)],
                 neck=[(0, -8), (.30, -20), (.52, -30), (.72, -34), (.94, -24), (1.22, -52), (1.48, -43), (T, None)], head=[(0, -6), (.50, -17), (.74, -15), (.98, 5), (1.28, -8), (T, None)],
                 tail=[(0, 10), (.50, 26), (.88, -20), (1.18, 13), (T, None)], tail_curl=[(0, 30), (.60, 52), (1.0, -26), (1.34, 8), (T, None)], tail_yaw=[(0, 0), (.66, 12), (1.02, -14), (1.42, 4), (T, 0)])

    def reach(on, frm, high, side, out, wait=0.0):
        """Drawn up to the breast first, clear of the wall; from frm on over the rock's own ground: out and up before the rim, over it in a high arc with the toes open, and down on it from above. out: how far before its place it comes up;
        wait: how long it hangs there, ready."""
        up, k = frm + wait, on - frm - wait                                     # from there on it goes over
        return D(free=[(0, 1), (frm - .16, 1), (frm + .02, 0)], fy=[(0, .10), (.16, .42), (max(frm, .17), .50)], fz=[(0, -.10), (.14, -.30), (max(frm, .15), -.10)],
                 y=[(frm - .16, high - .16), (up, high - .04), (up + .40 * k, high), (up + .72 * k, high * .62), (up + .90 * k, .10), (on, 0)], z=[(frm - .16, -out - .10), (up, -out), (up + .40 * k, -.44 * out), (up + .72 * k, .02), (up + .90 * k, .05), (on, 0)],
                 x=[(0, 0), (up + .4 * k, .05 * side), (on, 0)], pitch=[(0, -12), (up, -34), (up + .45 * k, -30), (up + .80 * k, 6), (on - .02, 10), (on + .06, 0)], curl=[(0, 10), (.18, 34), (max(frm, .19) + .05, 8)], r=[(0, 0), (.18, .3), (max(frm, .19), .1), (on, 0), (on + .12, .12), (on + .5, 0)],
                 blade=[(0, 6), (.20, 2), (on - .22, 20), (on - .04, 17), (on + .06, 15), (on + .20, 24), (1.36, 5), (1.6, 0)], lift=[(0, 0), (on, 0), (on + .20, .045), (1.36, .01), (1.6, 0)], load=[(0, -.35), (on - .01, -.3), (on + .09, 1.6 if side > 0 else 1.2), (1.4, 1.0)])

    def catch(on, low):
        """From below and behind, soles ahead; on with a slap."""
        return D(free=[(0, 1), (.46, 1), (.76, 0)], fy=[(0, .26), (.56, .16)], fz=[(0, -.40), (.56, .0)], y=[(.54, .62), (on - .22, .40), (on - .10, .19), (on - .03, .05), (on, 0)], z=[(.54, -.40 - low), (on - .22, -.24 - low), (on - .08, -.05), (on, 0)],
                 pitch=[(.54, 34), (on - .14, 26), (on - .03, 7), (on + .02, 0)], curl=[(0, 36), (.62, 20)], r=[(0, .1), (.6, .2), (on, 0), (on + .13, .22), (1.5, 0)], load=[(0, -.35), (on, -.2), (on + .08, 1.4), (1.5, .8)])
    foot = D(lf=reach(L, .17, .46, 1, .78), rf=reach(R, .62, .34, -1, .46), lh=catch(LH, 0.), rh=catch(RH, .06))
    rows = {0: wings(raise_=10., sweep=-12., twist=20., bend=11., thumb=16., fan=1.05), .19: wings(raise_=2., sweep=-42., twist=26., bend=14., thumb=16., fan=1.06), .36: wings(fold=.16, raise_=36., sweep=-44., twist=6., fan=.98, wrist=4., bend=-6., fore_up=4.), .56: wings(fold=.05, raise_=59., sweep=-32., twist=8., fan=1.02, thumb=10., bend=-4., fore_up=4.),
            .84: wings(raise_=56., sweep=-20., twist=10., fan=1.08, thumb=16., bend=4., fore_up=4.), 1.04: wings(fold=.04, raise_=26., sweep=-26., twist=16., fan=1.06, thumb=14., bend=13., fore_up=2.), 1.28: wings(fold=.30, raise_=36., sweep=-26., wrist=6., thumb=7., bend=5., fore_up=2.), 1.56: HALF, 9: HALF}
    late = {t if t in (0, 9) else t + .03: r for t, r in rows.items()}
    claw = lambda on: hold([(0, D(open=.3, loose=.6)), (.16, D(loose=.7, fist=.3)), (max(on - .46, .20), D(loose=.6, fist=.3)), (on - .32, D(open=1.15)), (on - .02, D(open=1.15)), (on + .07, D(stand=.75, fist=.38)), (on + .34, D(stand=.75, fist=.34)), (1.5, GRIP)])
    grip = D(lf=claw(L), rf=claw(R))

    def extra(t, b):
        b.jaw += 10 * bump(t, .46, .64, .82, 1.15)
        b.ear_l += 20 * (1 - S(t, .7, 1.3))
        b.ear_r += 20 * (1 - S(t, .75, 1.4))
        hangs = bump(t, L - .04, .84, .94, 1.24)                                             # on the left claw alone: that side goes up, the hips turn in under it
        b.roll += 9.0 * hangs
        b.yaw += -4.0 * hangs
        b.x += .07 * hangs
    return Cling(rig, T, trunk, foot, extra, lambda t: nose(21 + (PITCH - 21) * S(t, 0, PITCHED)), alone(rig), (rows, late), sky=("hover", lambda t: t, lambda t: 1 - S(t, .0, .20))).clip("perch_in", lambda t: 9 * (1 - S(t, .1, .8)), grip)


def breathing(t, T, b, much=1.0):
    p = 2 * np.pi * t / T
    b.breath += .011 * np.sin(p) * much
    b.y += .006 * np.sin(p - .5) * much
    b.chest += .7 * np.sin(p - .3) * much
    b.neck -= .5 * np.sin(p - .7) * much


def perch(rig):
    """It has it: the wings close, one after the other, while it looks down the rock behind it and up again."""
    def extra(t, b):
        breathing(t, 2.0, b)
        b.head_yaw += glance(t, [(0, 0), (.45, 38), (1.55, 14), (2.35, -30), (3.35, 0)])
        b.neck_yaw += .9 * glance(t - .03, [(0, 0), (.45, 40), (1.55, 10), (2.35, -26), (3.35, 0)], .26)
        b.head += glance(t, [(0, 0), (.45, -20), (1.55, 4), (2.35, -9), (3.35, 0)])
        b.neck += .5 * glance(t, [(0, 0), (.45, -14), (1.55, 4), (3.35, 0)], .3)
        b.head_roll += glance(t, [(0, 0), (.95, 11), (1.55, 0), (2.75, -9), (3.35, 0)])
        b.roll += 1.6 * bump(t, 1.2, 1.9, 2.4, 3.3)
        b.x += .025 * bump(t, 1.2, 1.9, 2.4, 3.3)
        b.tail_yaw += 13 * np.sin(2 * np.pi * t / 2.0) * bump(t, .1, 1.0, 3.0, 3.95)
        b.tail_curl += 12 * np.sin(2 * np.pi * (t / 2.0 - .2)) * bump(t, .1, 1.0, 3.0, 3.95)
        b.ear_l += 14 * bump(t, .4, .6, 1.3, 1.7)
        b.ear_r += 12 * bump(t, 2.3, 2.5, 3.0, 3.4)
        b.jaw += 3 * bump(t, 1.6, 1.8, 2.1, 2.4)
    rows = lambda d: {0: HALF, .50 + d: fly.blend(HALF, wings(fold=.34, raise_=43., sweep=-36., bend=5., fan=1.), 1.), 1.30 + d: wings(fold=.62, raise_=30., sweep=-24., wrist=6., thumb=4., fan=.95), 1.95 + d: wings(fold=.90, raise_=12., sweep=-8., wrist=2.),
                      2.35 + d: wings(fold=1., raise_=5., sweep=-1.), 2.62 + d: wings(fold=.94, raise_=9., sweep=-4.), 2.95 + d: CLOSED, 9: CLOSED}
    foot = D(rf=D(blade=[(0, 0), (1.5, 3), (3.5, 0)]))
    return Cling(rig, 4.0, keys(), foot, extra, still, alone(rig), (rows(0), rows(.10))).clip("perch", lambda t: 2.5, both(lambda t: GRIP))


def perch_look(rig):
    """Closed wings, a bird's quick looks: down along the face, out over the land, up; one talon opens and takes hold again; the tail swings below."""
    T = 6.0

    def extra(t, b):
        breathing(t, 2.0, b)
        b.head_yaw += glance(t, [(0, 0), (.55, -34), (1.45, -48), (2.25, 6), (3.10, 40), (4.30, 26), (5.35, 0)])
        b.neck_yaw += glance(t - .03, [(0, 0), (.55, -24), (1.45, -44), (2.25, 4), (3.10, 40), (4.30, 18), (5.35, 0)], .27)
        b.head += glance(t, [(0, 0), (.55, 3), (1.45, -24), (2.25, 13), (3.10, -6), (4.30, -26), (5.35, 0)])
        b.neck += glance(t, [(0, 0), (1.45, -9), (2.25, 6), (4.30, -8), (5.35, 0)], .3)
        b.head_roll += glance(t, [(0, 0), (.95, -12), (1.45, 0), (2.65, 10), (3.10, 0), (4.70, 14), (5.35, 0)])
        b.x += -.022 * bump(t, 3.5, 4.0, 4.5, 5.1)
        b.roll += -1.4 * bump(t, 3.5, 4.0, 4.5, 5.1)
        b.y += .02 * bump(t, 1.9, 2.4, 2.9, 3.5)
        b.tail_yaw += 15 * np.sin(2 * np.pi * t / 3.0) + 4 * np.sin(2 * np.pi * t / 1.5 + .8) - 4 * np.sin(.8)
        b.tail_curl += 12 * (np.sin(2 * np.pi * (t / 3.0 - .22)) - np.sin(-2 * np.pi * .22))
        b.ear_l += 16 * bump(t, 3.0, 3.2, 3.9, 4.3) + 8 * bump(t, 1.4, 1.55, 1.9, 2.2)
        b.ear_r += 16 * bump(t, .5, .7, 1.3, 1.7)
    grip = D(lf=lambda t: GRIP, rf=hold([(0, GRIP), (3.72, GRIP), (3.92, D(open=1)), (4.12, D(open=1)), (4.30, GRIP), (T, GRIP)]))
    foot = D(rf=D(y=[(0, 0), (3.76, 0), (3.98, .035), (4.22, 0), (T, 0)], load=[(0, 0)]))
    rows = {0: CLOSED, .9: CLOSED, 2.4: wings(fold=.97, raise_=4.), 3.6: CLOSED, 4.0: wings(fold=.95, raise_=7., sweep=-2.), 4.6: CLOSED, 9: CLOSED}
    return Cling(rig, T, keys(), foot, extra, still, alone(rig), (rows, {0: CLOSED, 4.1: CLOSED, 4.35: wings(fold=.95, raise_=6.), 4.9: CLOSED, 9: CLOSED}), loop=True).clip("perch_look", 2.5, grip)


def perch_spring(rig):
    """It gathers under the lip, wings going up, lets go, and the hind legs throw it back and up off the rock; the first stroke catches it."""
    trunk = keys(y=[(0, None), (.27, -.60), (.40, -.14), (.56, .04), (.9, 0)], z=[(0, None), (.27, .38), (.40, .62), (.60, .16), (.9, 0)], pitch=[(0, None), (.26, -3), (.42, 12), (.62, 7), (.9, 0)], loin=[(0, None), (.26, 27), (.42, 2), (.60, -7), (.9, 0)],
                 chest=[(0, None), (.26, -13), (.44, 5), (.9, 0)], neck=[(0, None), (.25, -58), (.44, -20), (.9, -12)], head=[(0, None), (.25, 8), (.46, -14), (.9, -4)], tail=[(0, None), (.26, 20), (.48, -16), (.9, 10)], tail_curl=[(0, None), (.30, -30), (.60, 40), (.9, 30)])

    def lets(a, fy, fz):
        return D(pitch=[(0, 0), (a - .07, 0), (a, 22)], load=[(0, 0), (a - .1, 1.0), (a, -.35)], free=[(0, 0), (a, 0), (a + .11, 1)], fy=[(a, .12), (a + .22, fy), (.9, fy - .1)], fz=[(a, .22), (a + .22, fz + .16), (.9, fz)], curl=[(a, 0), (a + .20, 46), (.9, 26)], r=[(a - .06, 0), (a + .14, .5), (.7, .1), (.9, 0)], blade=[(0, 0), (.24, -5), (a + .24, 10)])

    def pushes(off, fy, fz, late=0.0):
        """late: so much longer it stays stretched out behind before its hock folds: the last one on the rock."""
        return D(pitch=[(0, 0), (.24, 0), (off, 44), (off + .12, 30)], load=[(0, 0), (.24, 1.4), (off, -.35)], free=[(0, 0), (off, 0), (off + .10, 1)], fy=[(off, -.02), (off + .14, -.03 - .5 * late), (off + .40 + late, fy)], fz=[(off, .24), (off + .14, -.06 - 2.4 * late), (off + .40 + late, fz)], curl=[(off, 0), (off + .14, 48 - 260 * late), (off + .24 + late, 52), (off + .42 + late, 38)])
    foot = D(lf=lets(.33, .56, .26), rf=lets(.35, .62, .14), lh=pushes(.41, .30, -.86, .11), rh=pushes(.365, .24, -.62))
    rows = {0: CLOSED, .13: wings(fold=.78, raise_=18., sweep=-10.), .28: wings(fold=.26, raise_=48., sweep=-12., wrist=6., thumb=6.), .42: wings(raise_=57., sweep=-3., fore_up=3., fan=1.05, bend=-6., thumb=9.), .58: wings(raise_=8., sweep=-14., twist=-6., fan=1.10, bend=20., thumb=6., trail=5.),
            .75: wings(raise_=-37., sweep=-9., twist=-4., fan=1.04, bend=15., trail=6.), .90: wings(fold=.14, raise_=-22., sweep=2., wrist=9., bend=-4., fan=.97), 9: wings()}
    grip = D(lf=hold([(0, GRIP), (.22, D(stand=1, fist=.15)), (.34, D(open=1)), (.48, D(fist=.6, loose=.4)), (1.2, D(loose=.8, fist=.2))]), rf=hold([(0, GRIP), (.24, D(stand=1, fist=.15)), (.36, D(open=1)), (.50, D(fist=.7, loose=.3)), (1.2, D(loose=.7, fist=.3))]))

    def extra(t, b):
        b.ear_l += 22 * bump(t, .05, .25, .8, 1.2)
        b.ear_r += 22 * bump(t, .07, .27, .8, 1.2)
        b.jaw += 12 * bump(t, .28, .40, .52, .80)
    place = lambda t: rigid(nose(PITCH + (20 - PITCH) * S(t, RELEASE, FLAPS))[:3, :3], sprung(t))
    return Cling(rig, 1.2, trunk, foot, extra, place, alone(rig), (rows, {(t if t in (0, 9) else t + .012): r for t, r in rows.items()}), sky=("flap", lambda t: t - FLAPS, lambda t: S(t, .62, .92))).clip("perch_spring", lambda t: 8 * S(t, .38, .9), grip)


def perch_over(rig):
    """Up and over: the talons press down, the hind legs run up the face and come over the edge under the belly, and it stands."""
    st, own = rig.animal["stand"]["body"], grounds(rig)
    trunk = keys(y=[(0, None), (.16, -.56), (.34, -.62), (.55, -.76), (.78, -.60), (1.0, -.30), (1.25, -.13), (1.6, st["y"])], z=[(0, None), (.16, .54), (.42, .66), (.75, .58), (1.0, .34), (1.3, .08), (1.6, 0)], pitch=[(0, None), (.30, -6), (.70, -14), (1.0, -5), (1.3, -2), (1.6, 0)],
                 loin=[(0, None), (.16, 23), (.46, 2), (.80, 20), (1.05, 22), (1.35, 7), (1.6, st["loin"])], chest=[(0, None), (.40, -6), (.80, -3), (1.2, -5), (1.6, st["chest"])], neck=[(0, None), (.16, -54), (.55, -37), (1.0, -20), (1.35, -4), (1.6, st["neck"])],
                 head=[(0, None), (.55, -4), (1.0, 2), (1.6, st["head"])], tail=[(0, None), (.40, -14), (.80, 22), (1.2, -8), (1.6, st["tail"])], tail_curl=[(0, None), (.45, 24), (.85, -20), (1.6, st["tail_curl"])], tail_yaw=[(0, 0), (.5, 12), (1.0, -12), (1.6, 0)])

    A, B, C, E = (.50, .78), (.66, .94), (1.00, 1.28), (1.18, 1.46)                    # the talons: left, right, left, right
    up_l, up_r, on_l, on_r = (.22, .42), (.31, .51), (.60, .92), (.94, 1.24)            # the hind paws: two steps up the face; then the right one pushes while the left goes over the edge, and follows once that one stands

    def steps(*moves):
        """What the leg itself does about its steps: rolls off over the toes, folds, gives as it lands."""
        ch = D(pitch=[(0, 0)], r=[(0, 0)], load=[(0, .8)], blade=[(0, 0)])
        for a, b, lift, fold in moves:
            d = b - a
            for k, v in D(pitch=[(a - .10, 0), (a, lift), (a + .35 * d, 0)], r=[(a - .04, 0), (a + .45 * d, fold), (b - .02, 0), (b + .10, .16), (b + .15, .10)], load=[(a - .06, .9), (a + .03, -.35), (b - .01, -.35), (b + .07, 1.2)], blade=[(a, -3), (a + .6 * d, 12), (b, 9), (b + .10, 3)]).items():
                ch[k] += v
        return ch
    foot = D(lf=steps((*A, 24, .25), (*C, 24, .25)), rf=steps((*B, 24, .25), (*E, 22, .25)), lh=steps((*up_l, 26, .2), (*on_l, 40, .25)), rh=steps((*up_r, 26, .2), (*on_r, 46, .25)))
    for k in ("lh", "rh"):
        del foot[k]["blade"]

    def over_top(k, z0, moves, x0):
        """The talons ahead over the top: hanging loose, a little open as they come down."""
        x, way = abs(rig.legs[k].F[0]), []
        for i, (a, b, z1, high) in enumerate(moves):
            d = b - a
            way += [(a, LIP, z0, 0, x0 if i == 0 else x), (a + .30 * d, LIP + .72 * high, z0 + .22 * (z1 - z0), -44, x), (a + .58 * d, LIP + high, z0 + .66 * (z1 - z0), -30, x), (b - .12 * d, LIP + .22 * high, z1 + .02, -4, x), (b, LIP, z1, 0, x)]
            z0 = z1
        return carried(rig.legs[k], *way)
    ends = {k: FACE + STAND + rig.legs[k].F[2] + rig.animal["stand"]["feet"].get(k, 0.0) for k in rig.legs}
    xh = abs(rig.legs["lh"].F[0])
    low = {k: HIND[1] + (.07 if k == "lh" else -.07) for k in ("lh", "rh")}

    def over_edge(k, one, two, y, peak):
        """A hind paw: up the face to y, and later off it, up behind the edge, over it with room to spare, and down on top."""
        (a, b), (c, e), z = one, two, ends[k]
        d, f = b - a, e - c
        return carried(rig.legs[k], (a, low[k], FACE, 90, HIND[0]), (a + .5 * d, (low[k] + y) / 2 + .03, FACE - .17, 92, HIND[0] + .02), (b, y, FACE, 90, HIND[0]), (c, y, FACE, 90, HIND[0]), (c + .24 * f, y + .24, FACE - .22, 84, xh + .07), (c + .50 * f, LIP + .80 * peak, FACE - .17, 58, xh + .10),
                       (c + .66 * f, LIP + peak, FACE + .06, 34, xh + .08), (c + .85 * f, LIP + .55 * peak, mix(FACE, z, .72), 10, xh + .03), (e, LIP, z, 0, xh))
    where = D(lf=[(0, own["lf"]), (A[0], over_top("lf", FORE[2], ((*A, 1.45, .36), (*C, ends["lf"], .30)), FORE[0]))], rf=[(0, own["rf"]), (B[0], over_top("rf", FORE[2], ((*B, 1.90, .40), (*E, ends["rf"], .26)), FORE[0]))],
              lh=[(0, own["lh"]), (up_l[0], over_edge("lh", up_l, on_l, LIP - .50, .34))], rh=[(0, own["rh"]), (up_r[0], over_edge("rh", up_r, on_r, LIP - .36, .27))])
    rows = {0: CLOSED, .24: wings(fold=.70, raise_=22., sweep=-12.), .52: wings(fold=.42, raise_=42., sweep=-20., wrist=5., thumb=5., bend=4.), .86: wings(fold=.40, raise_=22., sweep=-10., thumb=5., bend=5.), 1.12: wings(fold=.66, raise_=16., sweep=-6.), 1.42: wings(fold=.95, raise_=3.), 1.6: SHUT, 9: SHUT}

    def toes(*steps):
        k = [(0, GRIP)]
        for a, b in steps:
            k += [(a - .10, GRIP), (a, D(flat=1)), (a + .10, D(hang=1)), (b - .11, D(open=1)), (b, D(open=1)), (b + .10, GRIP)]
        return hold(k)

    def extra(t, b):
        b.jaw += 7 * bump(t, .12, .30, .45, .8)
        b.ear_l += 18 * bump(t, .05, .25, .8, 1.3)
        b.ear_r += 18 * bump(t, .08, .28, .9, 1.4)
    return Cling(rig, OVER, trunk, foot, extra, climbed, where, (rows, {(t if t in (0, 9) else t + .02): r for t, r in rows.items()})).clip("perch_over", 3.0, D(lf=toes(A, C), rf=toes(B, E)), perk=.8)


CLIPS = D(perch_in=perch_in, perch=perch, perch_look=perch_look, perch_spring=perch_spring, perch_over=perch_over)
