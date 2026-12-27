# SPDX-License-Identifier: MIT
"""What a horse does out of its stride, while its body goes on at speed: the jump, the landing and the hard stops. The game moves the body, so a hoof on the
ground goes back under it at exactly the speed the body has at that moment (kit/stepping.py), or slides along with it where it says so."""
import math

import numpy as np

import rig as R
from act import Act
from follow import Style
from kit import gait as gaits, turning
from kit.stepping import Going
from rig import bump, smooth

G = 9.81
GALLOP = R.HORSE["gaits"]["gallop"]["speed"]


def tidy(keys, gap=.006):
    """In the order of time, and never two at once."""
    out = []
    for k in sorted(keys, key=lambda k: k[0]):
        if not out or k[0] - out[-1][0] >= gap:
            out.append(k)
    return out


def treading(going, p, first, hits, seconds, back=-.34, high=.26):
    """One foreleg of a horse that brakes: it comes from the air at `first`, stands where it lands while the ground goes by, and goes forward again for the next one.
    hits: (time, how far ahead of its place at rest it lands). -> channels."""
    z, y, pitch, r, load, blade = [], [], [], [], [], []
    at0, z0 = hits[0]
    z += [(0.0, first)]
    y += [(0.0, high * .8), (max(at0 - .02, .01), .03), (at0, 0)]
    pitch += [(0.0, 26), (at0, -5), (at0 + .04, 0)]
    r += [(0.0, 1.5), (max(at0 - .02, .01), .2), (at0, 0)]
    blade += [(0.0, 2), (at0, 12)]
    load += [(0.0, p - 12), (at0, p - 8)]
    for i, (on, ahead) in enumerate(hits):
        off = going.when(on, ahead - back)
        last = i == len(hits) - 1
        if not last and (off is None or off > hits[i + 1][0] - .15):
            off = hits[i + 1][0] - .15                                                    # it has to be ahead again in time
        end = seconds if last else off
        for q in np.arange(on, end + 1e-6, 1 / 120):
            z.append((q, ahead - (going.x(q) - going.x(on))))
        weight = 8 + 14 * min(going.v(on) / GALLOP, 1)
        load += [(on + .05, p + weight), (min(on + .16, (on + end) / 2 + .03), p + weight * .55)]
        if last:
            load += [(on + .45, p)]
            break
        nxt, land = hits[i + 1]
        load += [(off, p - 18), (nxt, p - 8)]
        blade += [(off, -9), (nxt, 10)]
        d = nxt - off
        y += [(off, 0), (off + d * .45, high), (nxt - .02, .03), (nxt, 0)]
        pitch += [(off - min(.05, (off - on) * .4), 2), (off, 26), (off + d * .3, 48), (off + d * .75, 8), (nxt, -5), (nxt + .04, 0)]
        r += [(off - .02, 0), (off + d * .4, 1.8), (nxt - .02, .2), (nxt, 0)]
        z.append((off + d * .16, z[-1][1] - .06))
        z.append((nxt - .02, land + .02))
    blade.append((blade[-1][0] + .5, 0))
    return {k: tidy(v) for k, v in dict(z=z, y=y, pitch=pitch, r=r, load=load, blade=blade).items()}


def stops(rig, home, pastern, act_clip, stand, ears, want):
    """Pulled up out of a run: it sits down on its hocks and the hind hooves slide along under it, the forelegs tread while there is speed left, and it is up again as it comes to stand.
    How deep it sits is how fast it was."""
    out = {}
    for name, v0, deep, hits_r, hits_l in (("stop", 12.0, 1.0, ((.10, .50), (.40, .46), (.70, .20)), ((.19, .52), (.55, .40))),
                                           ("stop_short", 7.5, .62, ((.09, .44), (.40, .34)), ((.22, .46), (.60, .06)))):
        if name not in want:
            continue
        g = Going(R.HORSE, v0, 3)
        S = g.stands                                                                      # when it stands
        T = round((S + .46) * 60) / 60
        settle = S + .34

        def brake(t, b, deep=deep, S=S):
            ears(b, t, T, 48, 12 * deep * bump(t, 0, .12, S * .6, S + .1), 0)
            b.jaw += 4 * deep * bump(t, .05, .2, S * .6, S)
            # the last of its weight comes through as it stands: once, small, and gone
            k = bump(t, S - .10, S + .05, S + .07, S + .36)
            b.pitch -= 1.5 * deep * k
            b.neck -= 3.5 * deep * k
        d = deep
        keys = dict(y=[(0, -.09), (.20, -.10 - .10 * d), (S * .6, -.09 - .09 * d), (S, -.075 - .02 * d), (settle, -.040)],
                    pitch=[(0, 0), (.20, 5.0 * d), (S * .6, 4.6 * d), (S, 1.0 * d), (settle, 0)], z=[(0, 0), (.22, -.09 * d), (S * .6, -.07 * d), (S, -.01), (settle, 0)],
                    loin=[(0, 3), (.20, 15 * d), (S * .6, 14 * d), (S, 6 * d), (settle, 0)], chest=[(0, 0), (.2, 1.5 * d), (S, 0)],
                    neck=[(0, -9), (.20, 7 * d), (S * .6, 6 * d), (S, 1), (settle, -2)], crest=[(0, 0), (.22, 9 * d), (S * .7, 7 * d), (settle, 0)], head=[(0, 4), (.2, -8 * d), (S * .7, -5 * d), (settle, 0)])

        def slides(k, on, ahead, back0):
            """A hind hoof: comes in under the body, slides on with it, slower and slower, and steps back to its place once the body stands."""
            p, h = pastern(k), home[k]["z"]
            grip = [(q, ahead - .12 * d * smooth(q, on, S)) for q in np.arange(on, S + .001, 1 / 60)]
            end = grip[-1][1]
            back1 = back0 + .24
            return {"z": [(0, ahead * .30), *grip, (back0, end), (back1, h)], "y": [(0, .09), (on - .02, .015), (on, 0), (back0, 0), (back0 + .10, .06), (back1, 0)],
                    "pitch": [(0, 16), (on, -9), (on + .12, -4 * d), (S, 0), (back0 - .02, 2), (back0 + .07, 26), (back1, 0)],
                    "load": [(0, p - 10), (on, p - 8), (on + .12, p + 16 * d + 2), (S * .7, p + 13 * d), (S, p), (back0 + .05, p - 14), (back1, p - 2), (back1 + .07, p + 4), (back1 + .25, p)]}
        hoof = dict(lh=slides("lh", .08, .44 * d + .08, S + .02), rh=slides("rh", .13, .38 * d + .08, S + .12))
        for k, hits in (("rf", hits_r), ("lf", hits_l)):
            hoof[k] = treading(g, pastern(k), -.10 if k == "rf" else -.30, hits, T)
        steps = [("lh", .08, .8), ("rh", .13, .75)] + [(k, t, .9 if t < .5 else .55) for k, hits in (("rf", hits_r), ("lf", hits_l)) for t, _ in hits] + [("lh", S + .26, .3), ("rh", S + .36, .3)]
        out[name] = act_clip(rig, name, Act(rig, T, keys, stand(**hoof), brake, soft=.03, heel=True), False, Style(tail=lambda t: 26 * d * (1 - smooth(t, .1, S))), steps=steps,
                             moments=[dict(kind="skid", at=.10, strength=d), dict(kind="exhale", at=.30, strength=.9 * d), dict(kind="jingle", at=.18, strength=d)], wind=lambda t, g=g: g.v(t) * .6)
        out[name].going = g
    return out


# where the fetlocks are as it comes down: up, forward, from where they stand (in the trunk's frame)
DOWN = dict(lf=(.36, .58), rf=(.20, .48), lh=(.40, .10), rh=(.34, .24))


def leap(rig, act_clip, stand, ears, pastern, home):
    """Out of the stride: the hind legs have pushed and trail behind, the forelegs fold up to the chest, it goes level over the top with its neck out,
    and the forelegs reach for the ground while the hind legs come under. Its first instant is the one in which the game has already lifted the body."""
    T = .80

    def air(t, b):
        ears(b, t, T, 45, -8 + 14 * bump(t, .5, .7, .8, 1.2), 0)
    keys = dict(y=[(0, -.06), (.12, .02), (.36, .05), (.62, .02), (T, -.01)], pitch=[(0, 6), (.11, 13), (.24, 9), (.40, 1.5), (.58, -6), (.72, -9), (T, -9)],
                loin=[(0, 5), (.12, -8), (.32, -4), (.56, 7), (T, 11)], chest=[(0, 0), (.14, 3), (.40, 0), (.66, -3), (T, -3)],
                neck=[(0, -8), (.11, 3), (.36, -13), (.60, -4), (T, 1)], crest=[(0, 0), (.36, 7), (T, 2)], head=[(0, 2), (.11, -3), (.36, 6), (.62, 1), (T, -1)])

    def fore(k, d, down):
        p = pastern(k)
        return {"free": [(0, 1), (T, 1)], "fy": [(0, .16), (.11 + d, .60), (.27 + d, .70), (.46 + d, .50), (.64 + d, down[0] + .06), (T, down[0])],
                "fz": [(0, -.10), (.11 + d, .12), (.27 + d, .30), (.46 + d, .58), (.62 + d, down[1] + .12), (T, down[1])],
                "r": [(0, 1.2), (.11 + d, 1.9), (.30 + d, 1.7), (.50 + d, .9), (.68 + d, .25), (T, .12)], "curl": [(0, 26), (.11 + d, 60), (.30 + d, 54), (.52 + d, 22), (.70 + d, 4), (T, 2)],
                "tuck": [(0, 6), (.25, 12), (.6, 2), (T, 0)], "blade": [(0, -4), (.16, 9), (.42, 14), (T, 15)], "load": [(0, p)], "z": [(0, home[k]["z"])]}

    def hind(k, d, down):
        p = pastern(k)
        return {"free": [(0, 1), (T, 1)], "fy": [(0, .20), (.09 + d, .20), (.22 + d, .34), (.38 + d, .42), (.60 + d, .46), (T, down[0])],
                "fz": [(0, -.48), (.09 + d, -.60), (.22 + d, -.56), (.38 + d, -.30), (.60 + d, .04), (T, down[1])],
                "curl": [(0, 6), (.09 + d, 22), (.24 + d, 46), (.45 + d, 48), (T, 30)], "tuck": [(0, 4), (.25, 14), (T, 4)], "load": [(0, p)], "z": [(0, home[k]["z"])]}
    return act_clip(rig, "leap", Act(rig, T, keys, stand(rf=fore("rf", 0, DOWN["rf"]), lf=fore("lf", .06, DOWN["lf"]), rh=hind("rh", 0, DOWN["rh"]), lh=hind("lh", .03, DOWN["lh"])), air, soft=.03), False,
                    Style(tail=lambda t: 40 - 10 * smooth(t, .4, .8)), moments=[dict(kind="takeoff", at=.02, strength=1.0), dict(kind="exhale", at=.10, strength=.8), dict(kind="jingle", at=.08, strength=.8)], wind=9)


class Coming:
    """The first half stride after a jump: the gait `g` from the phase on in which its off fore lands, with the body and every leg coming into it from the air."""
    START = .285

    def __init__(self, rig, g, deep=1.0):
        self.rig, self.g, self.deep = rig, g, deep
        # from when to when each leg goes over from hanging to the gait, seconds; the off fore is on the ground from the start
        lands = (g.feet["lf"].on - self.START) * g.T
        self.join = dict(rf=(-1, 0), lf=(0, lands), rh=(.04, .30), lh=(.10, .46))

    def body(self, t):
        b = self.g.trunk((self.START + t / self.g.T) % 1.0)
        w = smooth(t, 0, .34)
        for k, v in dict(y=-.03, pitch=-8.0, loin=11, chest=-3, neck=1, crest=2, head=-1, yaw=0, roll=0, loin_roll=0, loin_yaw=0, neck_yaw=0).items():
            if self.g.turn and k in ("yaw", "roll", "loin_yaw", "neck_yaw"):              # out of a turn into the same one
                continue
            setattr(b, k, v + (getattr(b, k) - v) * w)
        k = self.deep * bump(t, 0, .12, .14, .46)                                         # the shoulders take the fall
        b.y -= .085 * k
        b.pitch -= 1.2 * k
        b.neck -= 6.0 * self.deep * bump(t, .03, .15, .18, .46)
        b.head += 4.0 * self.deep * bump(t, .03, .15, .18, .46)
        b.breath = math.cos(2 * math.pi * (self.START + t / self.g.T - .93))
        return b

    def pose(self, t):
        g, rig = self.g, self.rig
        ph = (self.START + t / g.T) % 1.0
        b = self.body(t)
        out, fr = R.pose_trunk(rig, b)
        info = {}
        for k, leg in rig.legs.items():
            S, n = R.swing_blade(rig, out, fr, leg, g.steps[k].blade(ph), g.steps[k].hike(ph))
            a, e = self.join[k]
            w = smooth(t, a, e)
            pts, basis, C, hoof, inf = g.steps[k].at(ph, S, n)
            if w < 1:
                # between the leg as it hung in the air and the leg of the gait, solved anew so that no bone changes its length
                up, on = DOWN[k]
                frame = fr[leg.carries]
                hung = R.at(frame, leg.F + np.array([0, up, on]))
                F = hung * (1 - w) + pts[3] * w
                v = F - S
                L = np.linalg.norm(v)
                if L > .985 * leg.reach:
                    F = S + v * (.985 * leg.reach / L)
                fold = (.12 if leg.fore else 0) * (1 - w) + inf.get("r", 0.0) * w
                joints, basis2, ang, d, s = leg.solve(S, F, n, r=max(fold, 0.0))
                n3, fwd, up3 = basis2
                bend = leg.fetlock - (2 if leg.fore else 30)
                swing = ang[2] + bend
                pitch = leg.pastern - swing + (0 if leg.fore else 4)
                lean = np.column_stack([n3, up3, fwd]) @ R.Rx(pitch)
                hoof = R.mat(R.slerp(R.quat(lean), R.quat(hoof), w))
                q = R.direction(swing) * leg.low
                Ca = F + fwd * q[0] + up3 * q[1] - n3 * leg.out
                C = Ca * (1 - w) + (F + (C - pts[3])) * w
                pts, basis, inf = joints, basis2, dict(down=False, stretch=d, ang=ang, bend=s)
            leg.place(out, pts, basis, C, hoof)
            info[k] = inf
        R.settle(rig, out, b.breath)
        return out, fr, info


# clip: (ground speed, duty of the canter it lands in)
LANDINGS = {"land_run": (7.5, .30), "land_run_slow": (5.4, .36), "land_run_fast": (12.0, .195)}
LANDS_IN = (1.0 - Coming.START)                                                           # of the stride: then the off hind lands, and any gait may take over at its own start


def landing(rig, name, Clip, fps, ears, follow):
    """`name`: one of LANDINGS, "_off" for the right lead, and "_left" or "_right" when it lands in a turn."""
    off, side = "_off" in name, 1 if name.endswith("_left") else -1 if name.endswith("_right") else 0
    v, duty = LANDINGS[name.replace("_off", "").removesuffix("_left").removesuffix("_right")]
    base = gaits.gait(rig, "canter")
    g = base if v == base.v else gaits.gait(rig, "canter", v, duty, base)
    if side:
        g = turning.round_a_turn(g, "canter", -side if off else side)
    c = Coming(rig, g, 1.0)
    n = round(g.T * fps)
    frames, info = [], []
    for i in range(n + 1):
        t = i / fps
        b = c.body(t)
        ears(b, t, 4, 47, 4, 0)
        out, _, inf = c.pose(t)
        if off:
            out, inf = turning.mirror(rig, out), {turning.other(k): x for k, x in inf.items()}
        frames.append(out)
        info.append(inf)
    follow.run(rig, frames, False, Style(tail=30), fps, base.v)
    steps = []
    for k, on in (("rf", c.START), ("lf", g.feet["lf"].on), ("rh", 1.0), ("lh", 1.0 + g.feet["lh"].on)):
        at = (on - c.START) * g.T
        if at < g.T:
            where = g.ground(k, 0.0)
            steps.append(dict(foot=turning.other(k) if off else k, at=round(at, 4), strength=1.0 if k[1] == "f" else .8, pos=where * [-1, 1, 1] if off else where))
    clip = Clip(name, frames, False, info, (0, v, -g.turn if off else g.turn), g.T, steps, [dict(kind="landing", at=0.0, strength=1.0), dict(kind="exhale", at=.12, strength=.9), dict(kind="jingle", at=.03, strength=1.0)])
    return clip
