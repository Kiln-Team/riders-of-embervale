# SPDX-License-Identifier: MIT
"""An animal with paws by day in the yard, out of its house (home.py): whole poses of the trunk through time, small steps, and a head that brings a point of its skin to a place.

Two that greet: each brings the right side of its muzzle, then its cheek, to the same spot in the room, `MEETS` high and straight ahead of it. The other one stands turned by half a circle, so that spot is the same for both,
whoever they are: their places stand as far apart as the two spots lie ahead of them together."""
import functools
import math

import numpy as np

from . import body as B, glb, home
from .act import Act, Curve
from .clip import act_clip, drift, flick
from .follow import Style
from .gait import FPS, TAU
from .limb import spin
from .space import at, bump, smooth

FORE, HIND = ("lf", "rf"), ("lh", "rh")
MEETS = 1.40                                                                         # metres


def through(*rows, **own):
    """Keys of the trunk through whole poses at their seconds; own: a field that goes its own way."""
    names = {k for _, p in rows for k in p}
    return {k: [(t, p.get(k, 0.0)) for t, p in rows] for k in names} | own


def mixed(a, b, w, **more):
    return {k: a.get(k, 0.0) + (b.get(k, 0.0) - a.get(k, 0.0)) * w for k in {*a, *b}} | more


def brings(rig, pose, tip, to, by=("z", "neck", "neck_yaw"), most=.02):
    """The pose with the point `tip` of the head (as it stands at rest) at `to`: moved by these three fields."""
    size = np.array([.2 if f in ("x", "y", "z") else 20.0 for f in by])
    to = np.asarray(to, float)

    def off(x):
        return at(B.pose_trunk(rig, rig.Trunk(**(pose | {f: pose.get(f, 0.0) + v for f, v in zip(by, x)})))[1]["head"], np.asarray(tip, float)) - to
    x = np.zeros(3)
    for _ in range(60):
        e = off(x)
        J = np.array([(off(x + d) - e) / 1e-3 for d in np.diag(size) * 1e-3]).T
        x = x + size * np.clip(np.linalg.solve(J.T @ J + 1e-6 * np.eye(3), -J.T @ e), -.3, .3)
    far = float(np.linalg.norm(off(x)))
    if far > most:
        print("   brings: off by", round(far, 3), "with", dict(zip(by, x.round(2))))
    return pose | {f: float(pose.get(f, 0.0) + v) for f, v in zip(by, x)}


@functools.lru_cache
def trunk_skin(path, rig, tail=False):
    """[(joint, the outermost points of its skin at rest)] of everything but legs and tail, or of the tail alone."""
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
    ways = np.random.default_rng(2).normal(size=(220, 3))
    legs = {j for leg in rig.legs.values() for q in leg.parts for j in q} | {leg.sole for leg in rig.legs.values()}
    out = []
    for i, n in enumerate(names):
        q = P[J == i]
        if len(q) and n not in legs and n.startswith("tail") == tail and n != rig.animal["skeleton"]["root"]:
            out.append((n, q[np.unique((q @ ways.T).argmax(0))]))
    return out


def off_ground(rig, frames, skins, deep):
    """Bends the tail up over its first bones, as little as it takes, so that nothing of it is deeper than `deep` metres (below 0) in the ground."""
    skins = {j: q for j, q in skins}
    bones = [b[0] for c in rig.chains if c.name == "tail" for b in c.bends]
    for _ in range(3):
        need = []
        for f in frames:
            root, most = at(f[bones[0]], rig.p[bones[0]]), 0.0
            for j in bones[2:]:
                if j in skins:
                    q = skins[j] @ f[j][:3, :3].T + f[j][:3, 3]
                    i = int(q[:, 1].argmin())
                    most = max(most, (deep - q[i, 1]) / max(float(np.hypot(*(q[i] - root)[[0, 2]])), .25))
            need.append(most)
        need = np.array(need)
        if need.max() < .004:
            break
        wide = np.array([need[max(i - 9, 0):i + 10].max() for i in range(len(need))])
        k = np.exp(-(np.arange(-9, 10) / 4.2) ** 2)
        wide = np.convolve(np.pad(wide, 9, mode="edge"), k / k.sum(), "valid")
        wide *= np.array([smooth(min(i, len(wide) - 1 - i), 0, 15) for i in range(len(wide))])      # at both ends it is as idle has it
        for f, a in zip(frames, wide):
            if a < 1e-4:
                continue
            for n, j in enumerate(bones[:4]):
                p = at(f[j], rig.p[j])
                way = at(f[bones[-1]], rig.p[bones[-1]]) - p
                turn = np.eye(4)
                turn[:3, :3] = spin(np.array([-way[2], 0, way[0]]) / max(np.hypot(way[0], way[2]), 1e-6), math.degrees(min(a, .5)) / 4)
                turn[:3, 3] = p - turn[:3, :3] @ p
                for b in bones[n:]:
                    f[b] = turn @ f[b]
    return frames


class Lies(home.Lies):
    """As home.Lies, and its trunk lies on its skin, however it is turned: settled(t), 0 to 1, says how much."""
    settled = trunk = None

    def fit(self, skins, settled, deep=-.012):
        n = round(self.seconds * FPS)
        low = []
        for i in range(n + 1):
            b = super().body(i / FPS)
            out = B.pose_trunk(self.rig, b)[0]
            low.append(min(float((q @ out[j][1, :3]).min() + out[j][1, 3]) for j, q in skins if j in out))
        k = np.exp(-(np.arange(-6, 7) / 3.0) ** 2)
        off = np.convolve(np.pad(deep - np.array(low), 6, mode="edge"), k / k.sum(), "valid")
        self.settled = lambda t: settled(t) * float(np.interp(t * FPS, range(n + 1), off))
        return self

    def body(self, t):
        b = super().body(t)
        if self.settled:
            b.y += self.settled(t)
        return b


class Yard:
    """h: the animal's house; look: what is its own
      nose, cheek   points of its skin at rest: beside the nose, and under the ear, at its right side
      meets, beside how far ahead of its place and to its left the spot is where it touches another one, metres"""

    def __init__(self, h, model, nose, cheek, meets, tail_up=0.0, curl=0.0, beside=.10):
        self.h, self.rig, self.model, self.nose, self.cheek, self.meets, self.tail_up, self.curl = h, h.rig, model, np.array(nose), np.array(cheek), meets, tail_up, curl
        self.st, self.beside = dict(h.stand), beside

    # -- helpers
    def at(self, **row):
        """A pose of the trunk by its heights, with the tail as it stands."""
        return self.h.puts(row) | {k: v for k, v in self.st.items() if k.startswith("tail")}

    def feet(self):
        return {k: {"z": [(0, self.h.feet[k])]} for k in self.rig.legs}

    @staticmethod
    def step(feet, k, a, b, z=None, x=None, high=.07, tip=20):
        """A small step to z and x, metres from where the paw is at rest."""
        q, m = feet[k], (a + b) / 2
        for n, v in (("z", z), ("x", x)):
            was = q.setdefault(n, [(0, 0.0)])[-1][1]
            q[n] += [(a, was), (b, was if v is None else v)]
        q.setdefault("y", [(0, 0)]).extend([(a, 0), (m, high), (b, 0)])
        q.setdefault("pitch", [(0, 0)]).extend([(a, 0), (a + (b - a) * .3, tip), (b, 0)])

    def hangs(self, T, a=.28, b=.6):
        """How much the tail hangs as idle has it: all of it at both ends."""
        return lambda t: max(1 - smooth(t, 0, a), smooth(t, T - b, T))

    def clip(self, name, T, table, feet, live, lids=None, steps=(), moments=(), tail=None, limbs=None, hangs=None, settled=None, much=None, soft=.05, deep=-.03, **kw):
        a = Lies(self.rig, T, table, feet, live, limbs or {}, self.h.skin, soft=soft, clear=True, **kw)
        if settled:
            a.fit(trunk_skin(self.model, self.rig), settled)
        first = self.h.loose((*tail, much) if tail and much else tail, lids)

        def loose(*q):
            return off_ground(self.rig, home.as_it_stood(self.rig, first(*q), self.h.was, hangs or self.hangs(T)), trunk_skin(self.model, self.rig, True), deep)
        return act_clip(self.rig, name, a, False, Style(), steps=steps, moments=moments, loose=loose)

    def ears(self, b, l=0.0, r=0.0, yl=0.0, yr=0.0):
        b.ear_l += l
        b.ear_r += r
        b.ear_l_yaw += yl
        b.ear_r_yaw += yr

    # -- with another one
    def greet(self, T=4.8, rubs=1.0, low=0.0, wag=0.0):
        """Steps up, smells, muzzle to muzzle, and lays its cheek along the other's; rubs: how far the head goes along there; low: how small it makes itself, metres; wag: degrees."""
        st, rig, H = self.st, self.rig, self.h.stood
        spot = np.array([self.beside, MEETS, self.meets])
        row = dict(hip=H["hip"] - .03 - low * .5, shoulder=H["shoulder"] - .06 - low, loin=H["loin"] + 3, chest=H["chest"] + 2, head=MEETS + .18, look=2)
        base = self.at(**row)
        smell = brings(rig, base | dict(head_yaw=-3, head_roll=0), self.nose, spot + [.03, .03, -.10])
        touch = brings(rig, base | dict(head_yaw=-5, head_roll=-3), self.nose, spot)
        mid = self.nose + (self.cheek - self.nose) * rubs
        along = brings(rig, base | dict(head_yaw=-10, head_roll=-11 * rubs), mid, spot + [0, .02, 0])
        back = brings(rig, base | dict(head_yaw=-3, head_roll=8 * rubs, head=base["head"] + 5), self.nose + (self.cheek - self.nose) * .25, spot + [0, -.05, 0])
        again = brings(rig, base | dict(head_yaw=-9, head_roll=-16 * rubs, head=base["head"] + 7), mid, spot + [0, .06, 0])
        near = mixed(st, smell, .55)
        table = through((0, st), (.30, mixed(st, near, .3)), (.95, smell), (1.25, mixed(smell, touch, .35)), (1.55, touch), (2.15, along), (2.62, back), (3.20, again), (3.75, mixed(again, st, .45)), (4.35, mixed(again, st, .96)), (T, st))
        for f, v in (("tail", self.tail_up), ("tail_curl", self.curl)):
            table[f] = [(0, st.get(f, 0)), (.25, st.get(f, 0)), (1.0, v), (3.5, v * .9), (T - .2, st.get(f, 0)), (T, st.get(f, 0))]
        feet, z = self.feet(), self.h.feet
        self.step(feet, "lf", .28, .66, z["lf"] + .24)
        self.step(feet, "rh", .58, .92, z["rh"] + .12, high=.05)
        self.step(feet, "lf", 3.52, 3.86, z["lf"])
        self.step(feet, "rh", 3.86, 4.18, z["rh"], high=.05)

        def live(t, b):
            sniff = bump(t, .75, .95, 1.45, 1.65)
            b.breath += .8 * math.sin(TAU * t / 2.4) + 1.3 * sniff * math.sin(TAU * t / .27)
            b.head += .7 * sniff * math.sin(TAU * t / .27)
            keen, soft = bump(t, .05, .30, 1.2, 1.7), bump(t, 1.4, 2.0, 3.2, 3.8)
            self.ears(b, -12 * keen + 16 * soft, -12 * keen + 20 * soft, 10 * soft, 12 * soft)
            w = bump(t, .4, 1.0, 3.4, 4.3)
            b.tail_yaw += wag * w * math.sin(TAU * t * 2.1)
            b.tail_curl_yaw = getattr(b, "tail_curl_yaw", 0) + .8 * wag * w * math.sin(TAU * t * 2.1 - 1)
            b.loin_yaw += .16 * wag * w * math.sin(TAU * t * 2.1 - .3) + 2.0 * soft * math.sin(TAU * t / 1.3)
            if not wag:
                b.tail_yaw += 7 * w * math.sin(TAU * t / 1.7)
                b.tail_curl += 18 * w * math.sin(TAU * t / 1.2)
        lids = lambda t: max(.92 * bump(t, 1.62, 1.95, 2.30, 2.55), bump(t, 2.70, 3.0, 3.35, 3.75))
        return self.clip("greet", T, table, feet, live, lids, steps=[("lf", .66, .2), ("rh", .92, .15), ("lf", 3.86, .2), ("rh", 4.18, .15)], moments=[dict(kind="exhale", at=1.3, strength=.3), dict(kind="exhale", at=2.4, strength=.35)])

    # -- by itself
    def stretch(self, T=7.1, deep=.5, out=.62, hind=.55, lifts=.32, yawns=26, tail=40):
        """First the fore paws far out and the breast down between them; then the weight goes over the fore paws, the back hollow, and each hind leg is stretched out behind, one after the other."""
        st, H, z = self.st, self.h.stood, self.h.feet
        h, s, k = H["hip"], H["shoulder"], H["head"]
        down = self.at(hip=h + .10, shoulder=s * deep, loin=-10, chest=11, head=s * deep + .42, look=12, z=-.26)
        lowest = self.at(hip=h + .12, shoulder=s * deep - .02, loin=-15, chest=14, head=s * deep + .50, look=24, z=-.30)
        over = self.at(hip=h - .02, shoulder=s - .02, loin=-9, chest=4, head=k + .10, look=10, z=.26)
        reach = self.at(hip=h - .10, shoulder=s + .01, loin=-13, chest=6, head=k + .17, look=16, z=.32)
        table = through((0, st), (.35, mixed(st, down, .22)), (1.15, down), (1.65, lowest), (2.25, lowest), (2.95, mixed(down, over, .60)), (3.40, over), (4.0, reach), (4.55, over | dict(roll=2)), (5.15, reach), (5.85, mixed(over, st, .5)), (6.6, st), (T, st),
                        tail=[(0, st["tail"]), (.6, 14), (1.6, tail), (2.4, tail * .95), (3.4, 16), (5.4, 12), (T - .2, st["tail"]), (T, st["tail"])], jaw=[(0, 0), (1.5, 0), (1.95, yawns), (2.25, yawns * 1.12), (2.6, 0), (T, 0)],
                        x=[(0, st.get("x", 0)), (3.2, 0), (3.40, -.05), (4.30, -.05), (4.60, .05), (5.45, .05), (5.9, 0), (T, st.get("x", 0))])
        feet = self.feet()
        self.step(feet, "lf", .14, .50, z["lf"] + out, high=.09)
        self.step(feet, "rf", .46, .84, z["rf"] + out + .10, high=.09)
        self.step(feet, "rf", 2.42, 2.78, z["rf"] + .16, high=.09)
        self.step(feet, "lf", 2.70, 3.08, z["lf"] + .20, high=.09)
        for q, a, side in (("lh", 3.38, 1), ("rh", 4.55, -1)):                                  # off the ground, long behind it, a shiver, and down where it stood
            o = z[q]
            feet[q]["z"] += [(a, o), (a + .40, -hind * .9), (a + .75, -hind), (a + 1.16, o + .02)]
            feet[q]["y"] = [(0, 0), (a, 0), (a + .16, .14), (a + .42, lifts * .92), (a + .75, lifts), (a + 1.0, .10), (a + 1.16, 0)]
            feet[q]["pitch"] = [(0, 0), (a, 0), (a + .16, 34), (a + .42, 80), (a + .75, 84), (a + 1.16, 0)]
        self.step(feet, "lf", 5.86, 6.18, z["lf"], high=.06)
        self.step(feet, "rf", 6.16, 6.48, z["rf"], high=.06)

        def live(t, b):
            w = bump(t, 1.2, 1.6, 2.2, 2.6)
            b.x += .004 * w * math.sin(TAU * 7 * t)
            b.loin_yaw += 6 * bump(t, 1.0, 1.6, 2.1, 2.7) * math.sin(TAU * (t - 1.2) / 1.6)
            b.breath += .8 * math.sin(TAU * t / 2.4)
            self.ears(b, 28 * bump(t, 1.45, 1.9, 2.3, 2.7), 28 * bump(t, 1.5, 1.95, 2.3, 2.75))
            b.head_roll += 6 * bump(t, 1.6, 2.1, 2.3, 2.8) - 4 * bump(t, 3.6, 3.95, 4.6, 5.2)
            b.neck_yaw += 6 * bump(t, 3.4, 3.8, 4.4, 4.7) - 6 * bump(t, 4.5, 4.9, 5.4, 5.9)
            b.tail_yaw += 9 * math.sin(TAU * t / 2.1) * bump(t, .3, 1.0, 5.6, 6.5)
        return self.clip("stretch", T, table, feet, live, lambda t: bump(t, 1.62, 1.98, 2.28, 2.66),
                         steps=[("lf", .50, .3), ("rf", .84, .3), ("rf", 2.78, .3), ("lf", 3.08, .3), ("lh", 4.54, .25), ("rh", 5.71, .25), ("lf", 6.18, .15), ("rf", 6.48, .15)], moments=[dict(kind="exhale", at=2.1, strength=.8), dict(kind="exhale", at=4.0, strength=.3)])


def aims(rig, key, S, ways, to, rounds=60):
    """The ways of a leg changed as little as it takes until its foot, that hangs from S, ends at `to`."""
    leg = rig.legs[key]
    long = [np.linalg.norm(v) for v in (*leg.v, leg.T - leg.F)]
    W = np.array([np.array(w[:3], float) / np.linalg.norm(w[:3]) for w in ways])
    for _ in range(rounds):
        e = np.asarray(to) - S - sum(w * n for w, n in zip(W, long))
        W = np.array([(w + e * .35 * n / sum(long)) for w, n in zip(W, long)])
        W /= np.linalg.norm(W, axis=1)[:, None]
    if np.linalg.norm(e) > .02:
        print("   aims: off by", np.round(e, 3))
    return [list(map(float, w)) for w in W]


def build(one, names, model, key, jobs=5):
    """{name: clip}, each made in a process of its own."""
    from concurrent.futures import ProcessPoolExecutor
    with ProcessPoolExecutor(jobs) as ex:
        return dict(zip(names, ex.map(one, [(model, n) for n in names])))
