# SPDX-License-Identifier: MIT
"""A keyed clip in which legs leave the ground for a pose of their own and a neck slides back into the body: a turtle that shuts itself up in its shell, a crocodile that lays its legs along its
flanks to roll. As act.Act, and besides:

  drawn   {leg: (curve 0..1, ways[, ways at 0])}: at 1 every bone of the leg lies along its own direction in the frame of what carries it (limb.Leg.aimed); in between each bone turns there the short way,
          so the leg keeps its length and nothing jumps when the foot leaves the ground. With "ways at 0" the leg never stands: it goes over from those, as it hangs in the water
  slides  (curve 0..1, [x, y, z] metres, {joint: share}): joints that move within the trunk, on top of what they do anyway; whatever hangs on the last of them goes all the way with it
  floor   False: there is no ground (in water); else a drawn leg lies on its skin, not in the ground
  roots   {leg: [x, y, z]}: how far the leg's root goes along with `drawn`, metres in the frame of what carries it: a shoulder blade that turns in
"""
import functools
import json

import numpy as np

from . import body as B
from .act import Act
from .animal import MOUNTS
from .limb import spin
from .space import quat, smooth


def hung_on(rig, chain):
    """The joints of a chain and of everything that hangs on it."""
    names, out = {chain}, []
    for c in rig.chains:                                       # the description lists them from the trunk outwards
        if c.name in names or c.on in names:
            names.add(c.name)
            out += [j for b in c.bends for j in b[4]]
    return out


@functools.lru_cache
def thick(rig):
    """{leg: for each of its parts the outermost points of the skin on it, metres from its joint as it stands at rest} (thick.py)."""
    skins = json.loads((MOUNTS / "drafts" / f"{rig.animal['key']}.thick.json").read_text(encoding="utf-8"))
    return {key: [np.array(q, float) * [leg.side, 1, 1] for q in skins[leg.row]] for key, leg in rig.legs.items()}


@functools.lru_cache
def skin_of(rig, begins):
    """[(joint, its place at rest, the outermost points of its skin, metres from there)] of the joints whose names begin so."""
    table = json.loads((MOUNTS / "drafts" / f"{rig.animal['key']}.thick.json").read_text(encoding="utf-8"))["joints"]
    return [(j, rig.p[j], np.array(q, float)) for j, q in table.items() if j.startswith(begins)]


def lowest(rig, out, begins):
    """How high the skin of these joints begins, metres, in a pose."""
    return min(float(((p + q) @ out[j][:3, :3].T)[:, 1].min() + out[j][1, 3]) for j, p, q in skin_of(rig, begins))


def lift(rig, b, begins, above, by, most=12.0):
    """Moves the fields `by` of a body as little as it takes until the skin of these joints is `above` metres high."""
    for _ in range(8):
        y = lowest(rig, B.pose_trunk(rig, b)[0], begins)
        if y > above - .004:
            break
        way = []
        for f in by:
            setattr(b, f, getattr(b, f) + .5)
            way.append((lowest(rig, B.pose_trunk(rig, b)[0], begins) - y) / .5)
            setattr(b, f, getattr(b, f) - .5)
        way = np.array(way)
        step = way * (above - y) / max(float(way @ way), 1e-5)
        step *= min(1.0, most / max(np.abs(step).max(), 1e-9))
        for f, x in zip(by, step):
            setattr(b, f, getattr(b, f) + float(x))


def _up(way, much):
    """The turn, axis and degrees, that raises the end of `way` by `much`."""
    flat = np.array([way[0], 0, way[2]])
    far = max(np.linalg.norm(flat), .05)
    return np.cross(flat / far, [0, 1.0, 0]), float(np.degrees(min(much / far, .5)))


def over(a, b, w, rest):
    """The turn a on its way to b, w of 1. Round the side by which b is nearest to the leg at rest, whatever a is: when it is nearly half a turn, the shorter way changes sides between two pictures."""
    q, first = quat(b @ a.T), quat(b @ rest.T)
    if first[3] < 0:
        first = -first
    if q @ first < 0:
        q = -q
    v = q[:3]
    s = float(np.linalg.norm(v))
    return a if s < 1e-9 else spin(v / s, float(np.degrees(2 * np.arctan2(s, q[3]))) * w) @ a


class Drawn(Act):
    def __init__(self, rig, seconds, trunk, feet=None, extra=None, drawn=None, slides=(), roots=None, floor=True, **kw):
        super().__init__(rig, seconds, trunk, feet, extra, **kw)
        self.drawn, self.slides, self.roots, self.skin = drawn or {}, slides, roots or {}, thick(rig) if floor else None

    def lay(self, out, leg, S, R, w):
        """The leg from S with these turns of its bones; what would go into the ground is lifted: the whole leg from its root, and the foot from the ankle too. The part at the root stays as it is."""
        for n in range(60):                                    # in small steps: in big ones two pictures that are nearly the same end up differently, and the foot hops
            pts = [np.asarray(S, float)]
            for M, v in zip(R, leg.v):
                pts.append(pts[-1] + M @ v)
            if self.skin is None:
                break
            low = []
            for i in range(1, len(R)):
                q = pts[i] + self.skin[leg.key][i] @ R[i].T
                low.append(q[q[:, 1].argmin()])
            i = int(np.argmin([q[1] for q in low]))
            deep = -low[i][1] * w
            if deep < 1e-3:
                break
            deep *= .25 if n < 50 else 1
            if i == len(low) - 1:                              # a point under the ankle rises with the leg, one further off by tipping the foot; from the one to the other bit by bit, or the foot hops
                tip = .6 * smooth(np.hypot(*(low[i] - pts[-1])[[0, 2]]), .05, .15)
                R[-1] = spin(*_up(low[i] - pts[-1], deep * tip)) @ R[-1]
                deep *= 1 - tip
            R = [spin(*_up(low[i] - S, deep)) @ M for M in R]
        leg.place(out, pts, R, pts[-1], R[-1])

    def pose(self, t):
        rig = self.rig
        b = self.body(t)
        out, fr = B.pose_trunk(rig, b)
        for much, way, shares in self.slides:
            if k := much(t):
                move = fr["trunk"][:3, :3] @ np.array(way, float) * k
                for j, x in shares.items():
                    out[j] = out[j].copy()
                    out[j][:3, 3] += move * x
        info = {}
        for key, leg in rig.legs.items():
            h = self.channel(key, t)
            S, n = B.swing_blade(rig, out, fr, leg, h["blade"], h["lift"])
            much, ways, first = (*self.drawn.get(key, (None, None)), None)[:3]
            w = min(max(much(t), 0.0), 1.0) if much else 0.0
            body = fr[leg.carries]
            if key in self.roots and w:
                S = S + body[:3, :3] @ (np.array(self.roots[key], float) * [leg.side, 1, 1]) * w
            info[key] = leg.keyed(out, body, S, n, h, self.heel, self.clear)
            aim = lambda q: leg.aimed(out, S, body, [[a[0] * leg.side, *a[1:]] for a in q])
            if first:
                info[key] = aim(first)
            if not w:
                continue
            stood = [out[p[0]][:3, :3].copy() for p in leg.parts]
            info[key] = aim(ways)
            R = [over(a, out[p[0]][:3, :3], w, body[:3, :3]) for a, p in zip(stood, leg.parts)]
            self.lay(out, leg, S, R, min(w / .3, 1.0))
        B.settle(rig, out, b.breath)
        return out, fr, info
