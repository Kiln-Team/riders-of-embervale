# SPDX-License-Identifier: MIT
"""An animal with paws at home: it lies down, rests, sleeps, gets up. An act (act.py) whose legs go over, each in its own time, from standing on the ground to lying as they are told, bone by bone.

  limbs   {leg: (curve 0..1, [(second, ways), ...])}: at 1 every bone, and last the foot from heel to toe, points along its own direction [left, up, ahead(, twist)]; between two such poses they turn the short way.
          Directions stand in the room, not in the body: a breath doesn't move a paw. What would go into the ground lies on its skin.
  slides  as in drawn.Drawn; roots {leg: (curve, [x, y, z])}: how far the leg's root goes, metres
  lifts   {leg: f(t) -> metres}: how far a foot on its way is held clear of the floor; elbow and knee give, on the side they are on
  holds   {leg: (second, f(t) -> 0 to 1)}: a hand that lies keeps the spot it has at that second, however the body moves over it
  bow     f(t) -> {joint of the trunk: degrees to the left}: a back that curls bone by bone, besides what its chains do"""
import functools

import numpy as np

from . import body as B, glb
from .act import Act
from .drawn import Drawn, _up, over
from .limb import shortest, spin
from .space import smooth


@functools.lru_cache
def skins(path, rig):
    """{leg: for each of its parts the outermost points of the skin on it, metres from its joint as it stands at rest}, out of a model."""
    doc, blob = glb.read(path)
    names = [doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"]]
    P, J = [], []
    for m in doc["meshes"]:
        for p in m["primitives"]:
            a = p["attributes"]
            w = glb.numbers(doc, blob, a["WEIGHTS_0"], True)
            P.append(glb.numbers(doc, blob, a["POSITION"]))
            J.append(glb.numbers(doc, blob, a["JOINTS_0"])[np.arange(len(w)), w.argmax(1)].astype(int))
    P, J = np.concatenate(P).astype(float), np.concatenate(J)
    g = np.random.default_rng(1)
    ways = g.normal(size=(160, 3))
    out = {}
    for key, leg in rig.legs.items():
        out[key] = []
        for i, part in enumerate(leg.parts):
            own = {*part, *([rig.animal["skeleton"]["legs"][[q["key"] for q in rig.animal["skeleton"]["legs"]].index(key)].get("sole")] if i == len(leg.parts) - 1 else [])}
            q = P[np.isin(J, [k for k, n in enumerate(names) if n in own])] - leg.rest[i]
            out[key].append(q[np.unique((q @ ways.T).argmax(0))] if len(q) else np.zeros((1, 3)))
    return out


def turned(a, b, w):
    """Between two ways of a leg."""
    a, b = np.array([[*q, 0.0][:4] for q in a], float), np.array([[*q, 0.0][:4] for q in b], float)
    out = a + (b - a) * w
    for i in range(len(a)):
        x, y = a[i, :3] / np.linalg.norm(a[i, :3]), b[i, :3] / np.linalg.norm(b[i, :3])
        c = float(np.clip(x @ y, -1, 1))
        s = np.arccos(c)
        out[i, :3] = x if s < 1e-6 else (np.sin((1 - w) * s) * x + np.sin(w * s) * y) / np.sin(s)
    return out


def flat(leg, upper, lower, heading, folds=30.0):
    """The ways of a leg whose hand or foot lies flat on the ground, toes pointing `heading` degrees outward; folds: how many degrees its back part leans forward over the toes less than when it stands. The
    lower leg takes a third of the turn that needs, as in life."""
    out = spin(np.array([0, 1.0, 0]), leg.side * heading)
    lean = spin(np.array([1.0, 0, 0]), -folds)
    foot, toes = out @ lean @ leg.v[2], out @ (leg.T - leg.F)
    rows = [[*np.array(upper, float) * [leg.side, 1, 1]], [*np.array(lower, float) * [leg.side, 1, 1]], [*foot / np.linalg.norm(foot)], [*toes / np.linalg.norm(toes)]]

    def far(x, y):
        M, off = np.eye(3), 0.0
        for i, (v, w, turn) in enumerate(zip([*leg.v, leg.T - leg.F], rows, (0, x * .4, x * .6, y))):
            d = np.array(w) / np.linalg.norm(w)
            M = spin(d, leg.side * turn) @ shortest((M @ v) / np.linalg.norm(v), d) @ M
            if i > 1:
                off += np.abs(M - (out @ lean if i == 2 else out)).sum()
        return off
    x = min(range(-180, 181, 6), key=lambda q: min(far(q, y) for y in range(-60, 61, 20)))
    x, y = min(((p, q) for p in range(x - 6, x + 7, 2) for q in range(-90, 91, 6)), key=lambda q: far(*q))
    return [rows[0], [*rows[1], x * .4], [*rows[2], x * .6], [*rows[3], y]]


def raised(leg, S, R, up):
    """The leg with its wrist or hock moved by `up`, metres; hand and foot keep their turn."""
    a, b = R[0] @ leg.v[0], R[1] @ leg.v[1]
    la, lb = np.linalg.norm(a), np.linalg.norm(b)
    to = a + b + up
    d = np.clip(np.linalg.norm(to), abs(la - lb) * 1.02, (la + lb) * .995)
    u = to / np.linalg.norm(to)
    side = a - u * (a @ u)
    side /= np.linalg.norm(side)
    x = (la * la + d * d - lb * lb) / (2 * d)
    e = u * x + side * np.sqrt(max(la * la - x * x, 0.0))
    return [shortest(a / la, e / la) @ R[0], shortest(b / lb, (u * d - e) / lb) @ R[1], *R[2:]]


def clear(a, b, much):
    """How high a foot goes that is under way from second a to b."""
    return lambda t: much * smooth(t, a - .02, a + .28 * (b - a)) * (1 - smooth(t, b - .34 * (b - a), b + .02))


def stays(go, T, last):
    """`holds` for legs that go over from second a to b, {leg: (a, b)}: before that (getting up) or after it (last: lying down) the hand stays where it lies."""
    return {k: (T, lambda t, b=b, a=a: smooth(t, b - .34 * (b - a), b + .02)) if last else (0.0, lambda t, a=a, b=b: 1 - smooth(t, a, a + .6 * (b - a))) for k, (a, b) in go.items()}


class Lies(Drawn):
    def __init__(self, rig, seconds, trunk, feet=None, extra=None, limbs=None, skin=None, bow=None, slides=(), roots=None, lifts=None, holds=None, **kw):
        Act.__init__(self, rig, seconds, trunk, feet, extra, **kw)
        self.limbs, self.skin, self.bow, self.slides, self.roots, self.lifts, self.holds, self.spots = limbs or {}, skin, bow, slides, roots or {}, lifts or {}, holds or {}, {}

    def lay(self, out, leg, S, R, w, up=0.0, hold=None):
        """As drawn.Drawn.lay, but bit by bit from as deep as the leg stood to lying on its skin, w of 1, so that no picture hops."""
        floor = None
        for n in range(60):
            pts = [np.asarray(S, float)]
            for M, v in zip(R, leg.v):
                pts.append(pts[-1] + M @ v)
            low = []
            for i in range(1, len(R)):
                q = pts[i] + self.skin[leg.key][i] @ R[i].T
                low.append(q[q[:, 1].argmin()])
            y = np.array([q[1] for q in low])
            if floor is None:
                floor = np.minimum(y, 0) * (1 - w)
            i = int(np.argmin(y - floor))
            deep = float(floor[i] - y[i])
            if deep < 4e-4:
                break
            deep *= .25 if n < 50 else 1
            if i == len(low) - 1:
                tip = .6 * smooth(np.hypot(*(low[i] - pts[-1])[[0, 2]]), .05, .15)
                R[-1] = spin(*_up(low[i] - pts[-1], deep * tip)) @ R[-1]
                deep *= 1 - tip
            R = [spin(*_up(low[i] - S, deep)) @ M for M in R]
        if up or hold:
            by = np.array([0, up, 0.0])
            if hold:
                by[[0, 2]] = (hold[0] - pts[2])[[0, 2]] * hold[1]
            R = raised(leg, S, R, by)
            pts = [np.asarray(S, float)]
            for M, v in zip(R, leg.v):
                pts.append(pts[-1] + M @ v)
        leg.place(out, pts, R, pts[-1], R[-1])

    def held(self, key, t):
        """Where the wrist is to stay, and how much."""
        if key not in self.holds or not (w := self.holds[key][1](t)):
            return None
        if key not in self.spots:
            keep, self.holds = self.holds, {}
            out = self.pose(keep[key][0])[0]
            self.holds = keep
            leg = self.rig.legs[key]
            M, N = (out[p[0]] for p in leg.parts[:2])
            self.spots[key] = M[:3, :3] @ (leg.S + leg.v[0]) + M[:3, 3] + N[:3, :3] @ leg.v[1]
        return self.spots[key], w

    def ways(self, key, t):
        rows = self.limbs[key][1]
        if t <= rows[0][0]:
            return turned(rows[0][1], rows[0][1], 0)
        for (a, p), (b, q) in zip(rows, rows[1:]):
            if t < b:
                return turned(p, q, smooth(t, a, b))
        return turned(rows[-1][1], rows[-1][1], 0)

    def body(self, t):
        b = super().body(t)
        if self.bow:
            b.turns = self.bow(t)
        return b

    def pose(self, t):
        rig, b = self.rig, self.body(t)
        out, fr = B.pose_trunk(rig, b)
        for much, way, shares in self.slides:                            # as in drawn.Drawn
            if k := much(t):
                move = fr["trunk"][:3, :3] @ np.array(way, float) * k
                for j, x in shares.items():
                    out[j] = out[j].copy()
                    out[j][:3, 3] += move * x
        info = {}
        for key, leg in rig.legs.items():
            h = self.channel(key, t)
            S, n = B.swing_blade(rig, out, fr, leg, h["blade"], h["lift"])
            body = fr[leg.carries]
            if key in self.roots and (r := self.roots[key][0](t)):
                S = S + body[:3, :3] @ (np.array(self.roots[key][1], float) * [leg.side, 1, 1]) * r
            w = min(max(self.limbs[key][0](t), 0.0), 1.0) if key in self.limbs else 0.0
            info[key] = leg.keyed(out, body, S, n, h, self.heel, self.clear)
            if not w:
                continue
            stood = [out[p[0]][:3, :3].copy() for p in leg.parts]
            foot = leg.parts[-1][0]
            slack = out[foot][:3, :3] @ leg.F + out[foot][:3, 3] - S - sum(M @ v for M, v in zip(stood, leg.v))             # deep in a crouch the bones of a standing leg don't quite reach its foot
            ways = self.ways(key, t)
            info[key] = leg.aimed(out, S, body, [[*(body[:3, :3].T @ q[:3]), q[3]] for q in ways])
            self.lay(out, leg, S, [over(a, out[p[0]][:3, :3], w, body[:3, :3]) for a, p in zip(stood, leg.parts)], smooth(w, 0, .5), *([self.lifts[key](t) if key in self.lifts else 0.0, self.held(key, t)] if key in self.lifts or key in self.holds else []))
            out[foot][:3, 3] += slack * (1 - smooth(w))                      # the joints of a part share one matrix
        B.settle(rig, out, b.breath)
        return out, fr, info


# ------------------------------------------------------------------------------------------------------------------- the clips of an animal with paws
class Paws:
    """What a cat or a fox does at home, out of a few poses:
      stand, low, rest, sleep   {field of the trunk: value}; low: it crouches over its paws, on its way down and up
      ways     {"rest" | "sleep": {leg: ways}}
      tail     {"stand" | "rest" | "sleep": (heads, highs)}: how each bone of the tail lies (art/leopard/tame.py, `lies`)
      feet     {leg: metres ahead of its rest where it stands (the first picture of idle)}
      paws     {leg: (out, ahead)} where it stands in the crouch
      loose    f(tail, lids) -> what act_clip takes as `loose`
      drinks   {"drink" | "drink_low" | "eat_trough": the trunk with the mouth there}, spread {the same: {leg: metres}}
      was      the first picture of idle: there its tail hangs as it comes and goes
      asleep   what is told of the animal itself: beats of the tail's tip, laps a second"""
    BREATH = dict(rest=5.0, sleep=6.0)
    ORDER = ("lf", "rf", "rh", "lh")

    def __init__(self, rig, skin, stand, low, rest, sleep, ways, tail, feet, paws, loose, drinks, spread, tip, was, look=1.0, laps=3.0, down=4.2, tailup=2.4, up=(3.0, 1.6)):
        self.__dict__.update({k: v for k, v in locals().items() if k != "self"})

    # -- helpers
    def between(self, *rows):
        """Curves through [(second, {field: value}), ...]"""
        names = {k for _, r in rows for k in r}
        return {k: [(t, r.get(k, 0.0)) for t, r in rows] for k in names}

    def tails(self, *rows):
        """The tail through [(second, name of a pose), ...]: its root goes first, the end comes after."""
        def mix(which):
            def f(t):
                out = []
                for n in range(12):
                    late = .022 * n
                    v = self.tail[rows[0][1]][which][n]
                    for (a, p), (b, q) in zip(rows, rows[1:]):
                        if p != q:
                            room = max(b - a - .26, .1)
                            v += (self.tail[q][which][n] - self.tail[p][which][n]) * smooth(t, a + late, a + late + room)
                    out.append(v)
                return out
            return f
        return mix(0), mix(1)

    def alive(self, b, t, deep=1.0, P=5.0):
        import math
        s = math.sin(2 * math.pi * t / P)
        b.breath += .9 * deep * s
        b.chest += .5 * deep * s
        b.y += .003 * deep * s
        b.neck -= .5 * deep * s

    def act(self, name, T, trunk, extra, limbs, tail, lids=None, loop=False, feet=None, steps=(), moments=(), soft=.05, hangs=None):
        from .clip import act_clip
        from .follow import Style
        a = Lies(self.rig, T, trunk, feet or {}, extra, limbs, self.skin, soft=soft, clear=True)
        first = self.loose(tail, lids)

        def loose(*q):
            frames = first(*q)
            return as_it_stood(self.rig, frames, self.was, *hangs) if hangs else frames
        return act_clip(self.rig, name, a, loop, Style(), steps=steps, moments=moments, loose=loose)

    def lying(self, pose, stir=None):
        return {k: (lambda t: 1.0, [(0, w)] if not stir or k not in stir else [(t, turned(w, stir[k][1], x)) for t, x in stir[k][0]]) for k, w in self.ways[pose].items()}

    def over(self, T, a, b, spans):
        return {k: (lambda t: 1.0, [(spans[k][0], self.ways[a][k]), (spans[k][1], self.ways[b][k])]) for k in self.ways[a]}

    # -- lying
    def rests(self, T=10.0):
        from .clip import flick
        from .space import bump
        look = [(0, 0), (1.3, 0), (2.0, 26), (3.6, 30), (4.3, -4), (5.6, -8), (6.2, -30), (7.6, -26), (8.6, 0), (T, 0)]
        k = self.look
        table = self.between((0, self.rest)) | {"neck_yaw": [(t, self.rest.get("neck_yaw", 0) + v * .55 * k) for t, v in look], "head_yaw": [(t, self.rest.get("head_yaw", 0) + v * .55 * k) for t, v in look]}

        def live(t, b):
            self.alive(b, t, 1.0, 5.0)
            up = bump(t, 1.4, 2.1, 3.6, 4.4) - .6 * bump(t, 4.6, 5.2, 5.7, 6.1) + .7 * bump(t, 6.0, 6.5, 7.5, 8.6)
            b.neck += 3.0 * up
            b.head -= 2.0 * up
            b.head_roll += 5 * bump(t, 2.3, 2.7, 3.3, 3.8) - 4 * bump(t, 6.6, 6.9, 7.3, 7.8)
            b.ear_l_yaw += 22 * bump(t, 1.1, 1.25, 1.9, 2.3) + 14 * bump(t, 8.6, 8.8, 9.2, 9.6)
            b.ear_r_yaw += 24 * bump(t, 5.6, 5.8, 6.5, 6.9)
            b.ear_l += 20 * flick(t, 7.1)
            b.ear_r += 20 * flick(t, 3.0) + 14 * flick(t, 3.35)
            b.jaw += 1.2 * bump(t, 8.8, 9.0, 9.1, 9.4)
        lids = lambda t: max(bump(t, a, a + .10, a + .15, a + .34) for a in (1.15, 4.1, 8.2)) if t > 0 else 0.0
        return self.act("bed_rest", T, table, live, self.lying("rest"), self.tip("rest", T), lids, True, moments=[dict(kind="exhale", at=2.6, strength=.25), dict(kind="exhale", at=7.6, strength=.25)])

    def sleeps(self, T=12.0):
        import math
        from .clip import flick
        from .space import bump
        lf = self.ways["sleep"]["lf"]
        bent = [*lf[:2], [lf[2][0], lf[2][1] + .22, lf[2][2]], [lf[3][0], lf[3][1] + .30, lf[3][2]]]
        stir = {"lf": ([(0, 0), (7.90, 0), (8.02, 1), (8.14, .1), (8.27, .8), (8.42, .1), (8.55, .45), (8.80, 0), (T, 0)], bent)}

        def live(t, b):
            self.alive(b, t, 1.35, 6.0)
            b.ear_l += 24 * flick(t, 4.3) + 14 * flick(t, 8.2)
            b.ear_r += 18 * flick(t, 8.45)
            tw = bump(t, 7.9, 8.0, 8.5, 8.9) * math.sin(2 * math.pi * 5.5 * t)
            b.head_roll += .8 * tw
            b.jaw += 1.0 * abs(tw)
        return self.act("bed_sleep", T, self.between((0, self.sleep)), live, self.lying("sleep", stir), self.tip("sleep", T), lambda t: 1.0, True, moments=[dict(kind="exhale", at=3.0, strength=.35), dict(kind="exhale", at=9.0, strength=.35)])

    def drops(self, T=3.4):
        from .space import bump
        rest, sleep = self.rest, self.sleep
        half = {k: rest.get(k, 0) + (sleep.get(k, 0) - rest.get(k, 0)) * w for k in {*rest, *sleep} for w in [.62 if k.startswith(("loin", "chest", "y", "z", "pitch")) else .40]}
        table = self.between((0, rest), (.45, rest), (1.7, half), (T - .45, {**sleep, "neck": sleep.get("neck", 0) - 1.0}), (T, sleep))

        def live(t, b):
            self.alive(b, t, 1.0, T)
            b.jaw += 15 * self.yawns * bump(t, .5, .95, 1.25, 1.75)                              # a yawn
            b.neck += 9 * self.yawns * bump(t, .45, .95, 1.25, 1.9)
            b.head += 10 * self.yawns * bump(t, .45, .95, 1.25, 1.8)
            b.ear_l += 16 * bump(t, .5, .9, 1.3, 1.8)
            b.ear_r += 16 * bump(t, .5, .9, 1.3, 1.8)
        lids = lambda t: max(.9 * bump(t, .5, .8, 1.3, 1.8), smooth(t, 1.9, T - .35))
        limbs = self.over(T, "rest", "sleep", dict(lf=(1.35, 2.25), rf=(1.6, 2.6), lh=(.95, 2.0), rh=(1.15, 2.2)))
        return self.act("bed_drop", T, table, live, limbs, self.tails((.6, "rest"), (T - .1, "sleep")), lids, moments=[dict(kind="exhale", at=1.3, strength=.5), dict(kind="exhale", at=T - .5, strength=.4)])
    yawns = 1.0

    def wakes(self, T=2.0):
        from .space import bump
        rest, sleep = self.rest, self.sleep
        half = {k: sleep.get(k, 0) + (rest.get(k, 0) - sleep.get(k, 0)) * w for k in {*rest, *sleep} for w in [.70 if k.startswith(("neck", "head")) else .45]}
        table = self.between((0, sleep), (.15, sleep), (.85, half), (T - .2, rest), (T, rest))

        def live(t, b):
            self.alive(b, t, 1.0, T)
            b.ear_l_yaw += 18 * bump(t, .05, .2, .6, 1.1)
            b.ear_r_yaw += 18 * bump(t, .1, .25, .7, 1.2)
            b.head_roll += 6 * bump(t, .4, .7, .9, 1.4)
        limbs = self.over(T, "sleep", "rest", dict(lf=(.35, 1.0), rf=(.55, 1.25), lh=(.75, 1.6), rh=(.6, 1.45)))
        return self.act("bed_wake", T, table, live, limbs, self.tails((.3, "sleep"), (T - .1, "rest")), lambda t: 1 - smooth(t, .05, .45) + .8 * bump(t, .9, 1.0, 1.05, 1.25), moments=[dict(kind="exhale", at=.5, strength=.4)])

    # -- down and up
    def stands_in(self, spans, T, home=None):
        """{leg: channels}: from where it stands in idle to the crouch, a small step each, spans {leg: (up, down)}. home: the other way round."""
        out = {}
        for k, (a, b) in spans.items():
            x, z = self.paws[k]
            x *= self.rig.legs[k].side
            p, q = ((0.0, self.feet[k]), (x, z))
            if home:
                p, q = q, p
            m = (a + b) / 2
            out[k] = {"x": [(0, p[0]), (a, p[0]), (b, q[0])], "z": [(0, p[1]), (a, p[1]), (b, q[1])], "y": [(0, 0), (a, 0), (m, .07), (b, 0)], "pitch": [(0, 0), (a, 0), (a + (b - a) * .3, 20), (b, 0)]}
        return out

    def goes_down(self, T=4.2):
        from .act import Curve
        from .space import bump
        st, low, rest = self.stand, self.low, self.rest
        sniff = {**st, **{k: st.get(k, 0) + (low.get(k, 0) - st.get(k, 0)) * .22 for k in ("y", "pitch")}, "neck": st.get("neck", 0) - 26, "head": st.get("head", 0) + 4}
        near = {k: low.get(k, 0) + (rest.get(k, 0) - low.get(k, 0)) * .75 for k in {*low, *rest}}
        table = self.between((0, st), (.75, sniff), (1.75, low), (2.75, near), (T - .5, {**rest, "y": rest.get("y", 0) - .006}), (T, rest))
        feet = self.stands_in(dict(rh=(.40, .74), lh=(.78, 1.12), lf=(1.02, 1.42), rf=(1.38, 1.76)), T)
        go = dict(lf=(1.75, 2.40), rf=(1.98, 2.70), rh=(2.15, 2.95), lh=(2.40, 3.25))
        limbs = {k: (Curve([(0, 0), (a, 0), (b, 1), (T, 1)]), [(0, self.ways["rest"][k])]) for k, (a, b) in go.items()}

        def live(t, b):
            self.alive(b, t, .8, T / 1.0)
            b.head_yaw += 9 * bump(t, .35, .65, .8, 1.1) - 9 * bump(t, .8, 1.1, 1.3, 1.7)
            b.ear_l_yaw += 12 * bump(t, .3, .6, 1.4, 1.9)
            b.ear_r_yaw += 12 * bump(t, .4, .7, 1.5, 2.0)
        tail = (*self.tails((1.0, "stand"), (T - .15, "rest")), lambda t: smooth(t, .55, 1.7))
        return self.act("bed_down", T, table, live, limbs, tail, None, feet=feet, steps=[("rh", .74, .2), ("lh", 1.12, .2), ("lf", 1.42, .2), ("rf", 1.76, .2)],
                        hangs=(lambda t: 1 - smooth(t, .1, 1.3),), moments=[dict(kind="exhale", at=.7, strength=.35), dict(kind="bodyfall", at=2.6, strength=.25), dict(kind="exhale", at=T - .7, strength=.5)])

    def gets_up(self, T=3.0, name="bed_up"):
        from .act import Curve
        from .space import bump
        q = T / 3.0
        st, low, rest = self.stand, self.low, self.rest
        lift = {k: rest.get(k, 0) + (low.get(k, 0) - rest.get(k, 0)) * .55 for k in {*low, *rest}} | {"neck": rest.get("neck", 0) + 4}
        table = self.between((0, rest), (.12 * q, rest), (.75 * q, lift), (1.25 * q, low), (2.05 * q, {**st, "y": st.get("y", 0) + .015, "loin": st.get("loin", 0) - 5}), (2.6 * q, st), (T, st))
        feet = self.stands_in({k: (a * q, b * q) for k, (a, b) in dict(lf=(1.30, 1.66), rf=(1.64, 2.00), rh=(1.98, 2.32), lh=(2.30, 2.66)).items()}, T, True)
        go = dict(rf=(.15, .80), lf=(.35, 1.05), lh=(.50, 1.20), rh=(.70, 1.45))
        limbs = {k: (Curve([(0, 1), (a * q, 1), (b * q, 0), (T, 0)]), [(0, self.ways["rest"][k])]) for k, (a, b) in go.items()}

        def live(t, b):
            self.alive(b, t, .8, T)
            b.ear_l_yaw += 10 * bump(t, .1, .4, 1.2 * q, 1.8 * q)
            b.ear_r_yaw += 10 * bump(t, .2, .5, 1.3 * q, 1.9 * q)
        tail = (*self.tails((.35 * q, "rest"), (T - .1, "stand")), lambda t: 1 - smooth(t, 1.5 * q, T - .1))
        return self.act(name, T, table, live, limbs, tail, None, feet=feet, steps=[(k, round(b * q, 3), .25) for k, b in (("lf", 1.66), ("rf", 2.00), ("rh", 2.32), ("lh", 2.66))], hangs=(lambda t: smooth(t, 1.5 * q, T - .05),), moments=[dict(kind="exhale", at=round(.6 * q, 2), strength=.4)])

    # -- at the trough, at the water
    def heads(self, name, part):
        import math
        from .clip import flick
        from .space import bump
        there, st = self.drinks[name], self.stand
        eats = name == "eat_trough"
        reach = self.spread.get(name, {})
        T = {"": 10.0 if eats else 9.0, "_in": 1.9, "_out": 2.0}[part]
        feet = {k: {"z": [(0, self.feet[k])]} for k in self.rig.legs}
        steps = []
        for i, (k, d) in enumerate(reach.items()):
            z = self.feet[k]
            if part == "":
                feet[k] = {"z": [(0, z + d)]}
                continue
            a = (.20 if part == "_in" else .95) + .42 * i
            p, q = (z, z + d) if part == "_in" else (z + d, z)
            feet[k] = {"z": [(0, p), (a, p), (a + .36, q)], "y": [(0, 0), (a, 0), (a + .18, .06), (a + .36, 0)], "pitch": [(0, 0), (a, 0), (a + .11, 18), (a + .36, 0)]}
            steps.append((k, round(a + .36, 3), .2))
        if part == "":
            def live(t, b):
                self.alive(b, t, .7, T / 2)
                if eats:
                    up = bump(t, 5.4, 6.0, 8.6, 9.3)
                    b.neck += 7 * up
                    b.head_yaw += 3 * (1 - up) * math.sin(2 * math.pi * t / 2.5)
                    b.jaw += 7 * max(0.0, math.sin(2 * math.pi * t / .5)) * (.5 + .5 * up)
                    b.head_roll += 2.5 * up * math.sin(2 * math.pi * t / 1.0)
                else:
                    s = 1 - bump(t, 5.8, 6.2, 7.5, 8.0)                                         # it laps, looks up once, licks its lips
                    lap = math.sin(2 * math.pi * round(self.laps * T) * t / T)
                    b.jaw += 5.0 * s * max(0.0, lap)
                    b.head += .8 * s * lap
                    b.neck += 6 * (1 - s)
                    b.head += 5 * (1 - s)
                    b.jaw += 5 * (bump(t, 6.4, 6.5, 6.55, 6.75) + bump(t, 6.9, 7.0, 7.05, 7.25))
                b.ear_l_yaw += 20 * bump(t, 2.0, 2.2, 2.9, 3.2)
                b.ear_r_yaw += 20 * bump(t, 4.4, 4.6, 5.2, 5.5)
                b.ear_l += 18 * flick(t, 7.8)
            moments = [dict(kind="exhale", at=6.3, strength=.35)]
            swings = lambda t, n: 2.2 * math.sin(2 * math.pi * t / T * 2 - .25 * n) - 2.2 * math.sin(-.25 * n)
            return self.act(name, T, self.between((0, there)), live, {}, None, None, True, feet=feet, moments=moments, hangs=(lambda t: 1.0, swings))
        a, b_ = (st, there) if part == "_in" else (there, st)
        mid = {k: a.get(k, 0) + (b_.get(k, 0) - a.get(k, 0)) * w for k in {*a, *b_} for w in [.75 if part == "_in" and k in ("y", "pitch", "neck") else .5]}
        table = self.between((0, a), (.12, a), (T * .52, mid), (T - .25, {k: b_.get(k, 0) + (a.get(k, 0) - b_.get(k, 0)) * .02 for k in mid}), (T, b_))

        def live(t, b):
            self.alive(b, t, .7, T)
            if part == "_out":
                b.jaw += 5 * (bump(t, .55, .65, .7, .9) + bump(t, 1.0, 1.1, 1.15, 1.35))
        return self.act(name + part, T, table, live, {}, None, None, feet=feet, steps=steps, hangs=(lambda t: 1.0,), moments=[dict(kind="exhale", at=round(T * .7, 2), strength=.3)])

    def clips(self):
        out = dict(bed_down=lambda: self.goes_down(self.down), bed_rest=self.rests, bed_drop=self.drops, bed_sleep=self.sleeps, bed_wake=self.wakes, bed_up=lambda: self.gets_up(self.up[0]), bed_up_quick=lambda: self.gets_up(self.up[1], "bed_up_quick"))
        return out | {n + p: (lambda n=n, p=p: self.heads(n, p)) for n in self.drinks for p in ("_in", "", "_out")}


def as_it_stood(rig, frames, was, much, sway=None):
    """The tail over the last of the clip goes over into how it hangs in another picture, `was`: much(t) 0..1; sway(t, n): degrees to the left at its nth bone, besides."""
    from .space import Ry, about, mat, quat, slerp
    from .gait import FPS
    bones = [b[0] for c in rig.chains if c.name == "tail" for b in c.bends]
    hold = next(b[0] for c in rig.chains if c.name == "loin" for b in c.bends[-1:]) if "pelvis" not in was else "pelvis"
    for i, f in enumerate(frames):
        w = much(i / FPS)
        if w <= 0:
            continue
        up_a, up_b, up = f[hold], was[hold], f[hold]
        for n, j in enumerate(bones):
            a, b = np.linalg.inv(up_a) @ f[j], np.linalg.inv(up_b) @ was[j]
            up_a, up_b = f[j], was[j]
            M = np.eye(4)
            M[:3, :3] = mat(slerp(quat(a[:3, :3]), quat(b[:3, :3]), w))
            p = rig.p[j]
            M[:3, 3] = p - M[:3, :3] @ p
            up = up @ M @ (about(p, Ry(sway(i / FPS, n))) if sway else np.eye(4))
            f[j] = up
    return frames


def lips(rig, row, point, high, more=None):
    """The trunk with its mouth at a height. row: about how high hips and shoulders are and where it looks (degrees, + up), its bend in the loin; point: the mouth on the head at rest; high: metres.
    The mouth gets there, the rest as near as it goes. -> (fields, how far ahead of the origin the mouth is then)"""
    from .space import D, at
    hind, fore = (next(leg for leg in rig.legs.values() if leg.fore == f) for f in (False, True))
    size = np.array([.1, 10, 10, 10, 10])                          # y, pitch, chest, neck, head

    def body(x):
        return dict(y=x[0], pitch=x[1], loin=row["loin"], chest=x[2], neck=x[3], head=x[4]) | (more or {})

    def miss(x):
        fr = B.pose_trunk(rig, rig.Trunk(**body(x)))[1]
        M = fr["head"]
        look = -np.arctan2(-M[1, 2], M[2, 2]) / D
        return np.array([(at(M, point)[1] - high) * 40, (at(fr[hind.carries], hind.S)[1] - row["hip"]) * 6, (at(fr[fore.carries], fore.S)[1] - row["shoulder"]) * 6, (look - row["look"]) / 25, (x[2] - row.get("chest", 0)) / 15, x[3] / 90, x[4] / 90])
    x, e, damp = np.zeros(5), miss(np.zeros(5)), 1e-2
    for _ in range(80):
        J = np.array([(miss(x + d) - e) / 1e-3 for d in np.diag(size) * 1e-3]).T
        to = x + size * np.linalg.solve(J.T @ J + damp * np.eye(5), -J.T @ e)
        g = miss(to)
        x, e, damp = (to, g, max(damp / 4, 1e-7)) if g @ g < e @ e else (x, e, damp * 5)
    p = at(B.pose_trunk(rig, rig.Trunk(**body(x)))[1]["head"], point)
    assert abs(p[1] - high) < .012, (p, high, body(x))
    return {k: float(v) for k, v in body(x).items()}, float(p[2])


def bows(rig, name, part, there, stand, feet, T, live, reach=None, loose=None, moments=(), mid=.5, step=.06):
    """An animal without a long neck at the trough or the water: "_in", "" (goes round) or "_out" of `name`. there, stand: the trunk with its mouth down and as idle begins; feet {leg: metres ahead as it stands};
    reach {leg: metres further ahead}, a step each, one after the other; live(t, b, much): what goes on, much of 1 down there."""
    from .clip import act_clip
    from .follow import Style
    reach = reach or {}
    ways, steps = {k: {"z": [(0, v)]} for k, v in feet.items()}, []
    for i, (k, d) in enumerate(reach.items()):
        z = feet[k]
        if not part:
            ways[k] = {"z": [(0, z + d)]}
            continue
        a = T * ((.10 if part == "_in" else .42) + .22 * i)
        e = a + min(.42, T * .24)
        p, q = (z, z + d) if part == "_in" else (z + d, z)
        ways[k] = {"z": [(0, p), (a, p), (e, q)], "y": [(0, 0), (a, 0), ((a + e) / 2, step), (e, 0)], "pitch": [(0, 0), (a, 0), (a + (e - a) * .3, 14), (e, 0)]}
        steps.append((k, round(e, 3), .2))
    names = {*there, *stand}
    if not part:
        table, much = {k: [(0, there.get(k, 0))] for k in names}, lambda t: 1.0
    else:
        a, b = (stand, there) if part == "_in" else (there, stand)
        a, b = ({k: q.get(k, 0) for k in names} for q in (a, b))
        table = {k: [(0, a[k]), (T * .06, a[k]), (T * .52, a[k] + (b[k] - a[k]) * mid), (T * .88, b[k] + (a[k] - b[k]) * .02), (T, b[k])] for k in names}
        much = (lambda t: smooth(t, T * .1, T * .9)) if part == "_in" else (lambda t: 1 - smooth(t, T * .1, T * .9))
    act = Act(rig, T, table, ways, lambda t, b: live(t, b, much(t)), soft=.05, clear=True)
    return act_clip(rig, name + part, act, not part, Style(), steps=steps, moments=list(moments), **(dict(loose=loose) if loose else {}))


def write(key, rig, built, path, made_by, extra=None):
    """The clips into a file of their own, read back and checked, with their footfalls beside it."""
    import json
    from pathlib import Path

    from . import make, writer
    for n, c in built.items():
        c.name = n
    model = str(make.animal.root(key) / rig.animal["model"]["file"])
    writer.write(model, str(path), built, rig, made_by=made_by)
    writer.check(str(path), built, rig)
    Path(str(path)[:-10] + ".footfalls.json").write_text(json.dumps(writer.footfalls(built, rig, make.SAYS.replace("art/kit/make.py", made_by)), indent=1) + "\n", encoding="utf-8")
    print("WRITTEN", len(built), "clips,", round(Path(path).stat().st_size / 1e6, 1), "MB", {n: round(c.seconds, 2) for n, c in built.items()})
