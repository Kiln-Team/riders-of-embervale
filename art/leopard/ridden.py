# SPDX-License-Identifier: MIT
"""A rider to look at in clay films: the mod's own rider (art/anim/rider.py) moves a plain body of our own. Its bones are as long as a grown person's are in any book of anatomy; nothing is read from
the game, so it may be drawn on any machine. What ships is solved on the player's skeleton (make_rider_pose.py)."""
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "art"), str(ROOT / "art/anim"), str(ROOT / "art/leopard")]
import clips as horse  # noqa: E402
import make_rider_pose  # noqa: E402
import rider  # noqa: E402
import rig as R  # noqa: E402
from kit.film.figure import limb  # noqa: E402

CLOTH, SKIN, BOOT, LEATHER = (.10, .15, .22), (.26, .17, .12), (.09, .06, .045), (.17, .10, .06)


def body():
    """The joints the rider's solver knows, as a skeleton at rest whose turns are all none: a limb lies along its own x."""
    n = 102
    t, par = np.zeros((n, 3)), [-1] + [0] * (n - 1)

    def put(j, p, *at):
        t[j], par[j] = at, p
    put(1, 0, 0, .95, 0)
    for (hip, kn, an, to, helper), s in ((rider.LEG[-1], -1), (rider.LEG[1], 1)):
        put(hip, 1, s * .095, -.05, 0), put(kn, hip, .44, 0, 0), put(an, kn, .42, 0, 0), put(to, an, 0, -.075, .135), put(helper, kn, 0, 0, 0)
    for i, j in enumerate(rider.SPINE):
        put(j, rider.SPINE[i - 1] if i else 1, 0, .085 if i else .06, 0)
    put(16, 15, 0, .075, 0), put(17, 16, 0, .09, .015)
    for s in (-1, 1):
        cl, sh, ut, el, ft, ha, helper = rider.ARM[s]
        put(cl, 15, s * .03, .02, .01), put(sh, cl, s * .15, .0, -.01), put(ut, sh, .10, 0, 0), put(el, ut, .19, 0, 0), put(ft, el, .10, 0, 0), put(ha, ft, .16, 0, 0), put(helper, ut, 0, 0, 0)
        for chain in (*rider.FINGERS[s], rider.THUMB[s]):
            for a, j in zip((ha, *chain), chain):
                put(j, a, .03, 0, 0)
    order = sorted(range(1, n), key=lambda j: _deep(par, j))
    assert all(par[j] < j or par[j] in order for j in order)
    return Body([[0, 0, 0, 1.0]] * n, t, par)


def _deep(par, j):
    return 0 if par[j] < 0 else 1 + _deep(par, par[j])


class Body(rider.Body):
    def fk(self, L, t):                                    # the helpers have higher numbers than what hangs on them has, so by depth
        W, P = [None] * self.n, [None] * self.n
        for i in sorted(range(self.n), key=lambda j: _deep(self.par, j)):
            p = self.par[i]
            W[i] = L[i] if p < 0 else W[p] @ L[i]
            P[i] = t[i] if p < 0 else P[p] + W[p] @ t[i]
        return W, P


# from joint to joint: how thick, how much wider than deep, of what
PARTS = [(1, 11, .125, .115, 1.30, CLOTH), (11, 15, .115, .125, 1.40, CLOTH), (16, 17, .055, .05, 1, SKIN)]
for _s in (-1, 1):
    _h, _k, _a, _t, _ = rider.LEG[_s]
    _c, _sh, _ut, _e, _ft, _ha, _ = rider.ARM[_s]
    PARTS += [(_h, _k, .092, .062, 1, CLOTH), (_k, _a, .060, .045, 1, BOOT), (_a, _t, .046, .038, 1, BOOT), (_sh, _e, .058, .044, 1, CLOTH), (_e, _ha, .043, .032, 1, SKIN), (_c, _sh, .07, .066, 1, CLOTH)]


def carried(name, n):
    """Where the game moves the player while they get on or off, a matrix for each picture, x to the animal's left: with the walk of just this clip, as mount.py writes it. None for a rider who sits."""
    ways = rider.ways
    if name.startswith("saddle_up_"):
        s = -1 if name[10] == "l" else 1
        walk = next(w for w in ways.WALKS if w["name"] == name[11:])
        A, D, m = walk["seconds"], walk["metres"], -s
        S = np.array([ways.stand(s)[0], 0, ways.stand(s)[1]])
        course = rider.mount.flat(m * (ways.UP["yaw"] + walk["lead"]))[1]

        def at(t):
            if t < A:
                return S - course * D * (1 - ways.run(t, 0, A, ways.WALK["ramp"], ways.WALK["ramp"])), m * ways.UP["yaw"]
            p, w = ways.climb_place(s, t - A)
            return p, m * ways.UP["yaw"] * (1 - w)
    elif name in ("saddle_down_l", "saddle_down_r"):
        at = ways.Down(-1 if name[-1] == "l" else 1).at
    else:
        return None
    out = np.tile(np.eye(4), (n, 1, 1))
    for i in range(n):
        p, yaw = at(i / 60)
        R_ = rider.Ry(yaw)[:3, :3]
        F = np.diag([-1.0, 1, 1])
        out[i, :3, :3], out[i, :3, 3] = F @ R_ @ F, F @ (np.array(p) - R_ @ ways.SEAT)
    return out


def places(name, animal="horse"):
    """[picture][joint] -> places of the rider's joints over a clip, x to the animal's left as in the model, and their turns."""
    b = body()
    if animal == "horse":
        rider.on(rider.HORSE)
        under = horse.build(R.Rig(str(ROOT / "models/warhorse.glb")), sorted({c for c, _ in rider.CLIPS[name][0]}))
    else:
        makers = make_rider_pose.ridden(animal)
        under = {c: makers[c]() for c, _ in rider.CLIPS[name][0]}
    frames, rep, _ = rider.make(b, name, under)
    back, way = np.eye(4), under[rider.CLIPS[name][0][0][0]].speed
    if way[2] and way[1] and len(frames) > 1:              # in a turn the player's own place leans in the game (rider.make): here the rider has to be leant by hand
        v = abs(way[1])
        back[:3, :3] = rider.Rz((1 if way[2] > 0 else -1) * rider.turning.at(rider.ANIMAL["turns"]["lean"], v)).T
        back[1, 3] = -rider.turning.at(rider.ANIMAL["turns"]["sink"], v)
    out, turns, moves = [], [], carried(name, len(frames))
    for i, (q, t) in enumerate(frames):
        if moves is not None:
            back = moves[i]
        t = np.array(t)
        t[0] = 0
        W, P = b.fk([rider.mat(x) for x in q], t)
        out.append((np.array(P) + rider.ATTACH) * [-1, 1, 1] @ back[:3, :3].T + back[:3, 3])
        turns.append(np.array([back[:3, :3] @ rider.S4[:3, :3] @ m @ rider.S4[:3, :3] for m in W]))
    return np.array(out), np.array(turns), rep


def frame(a, b, hint):
    y = (b - a) / np.linalg.norm(b - a)
    x = hint - y * (hint @ y)
    x /= np.linalg.norm(x)
    return np.column_stack([x, y, np.cross(x, y)])


def moves(P, W, meet=None):
    """[{part: move}] for each picture. P, W: places(). meet(part, mesh, colour): what to do with each part once."""
    out = [{} for _ in P]
    side = np.array([1.0, 0, 0])

    def on(key, mesh, colour, of):
        if meet:
            meet(key, mesh, colour)
        for i in range(len(P)):
            M = np.eye(4)
            M[:3, :3], M[:3, 3] = of(i)
            out[i][key] = M
    for a, b, ra, rb, wide, colour in PARTS:
        far = np.linalg.norm(P[0][b] - P[0][a])
        hint = 1 if wide != 1 else 0
        on(f"r{a}-{b}", limb((0, 0, 0), (0, far, 0), ra, rb, wide), colour, lambda i, a=a, b=b, h=hint: (frame(P[i][a], P[i][b], W[i][1 if a == 1 else 15] @ side if h else W[i][1][:, 2] + .01 * side), P[i][a]))
    on("r-head", limb((0, .07, .02), (0, .155, .025), .092, .100), SKIN, lambda i: (W[i][17], P[i][17]))
    return out


def add(cast, P, W):
    """Hangs the figure on a cast (see.py) -> moves()."""
    def meet(key, mesh, colour):
        cast.names.append(key)
        p, f = mesh
        cast.add(p, f, np.full((len(p), 1), len(cast.names) - 1), np.ones((len(p), 1)), colour)
    return moves(P, W, meet)


def saddle(cast, seat, half, joint="seat"):
    """A plain pad where the leopard's own saddle will lie. seat: its lowest point; half: how wide the back is there."""
    n, m, (x0, y0, z0) = 25, 15, seat
    P = []
    for lift in (0, -.045):
        for v in np.linspace(-1, 1, m):
            for u in np.linspace(-1, 1, n):
                a = u * 1.30
                r = half + .035 + lift
                P.append((np.sin(a) * r * 1.12, y0 - r + np.cos(a) * r + lift * .2 + .055 * v * v * (abs(v) > 0) * (1 - abs(u)) - .35 * max(abs(u) - .55, 0) ** 2, z0 + v * (.27 - .06 * abs(u))))
    F = [(k * n * m + j * n + i + a, k * n * m + j * n + i + b, k * n * m + j * n + i + c) for k in (0, 1) for j in range(m - 1) for i in range(n - 1) for a, b, c in ((0, n, 1), (1, n, n + 1))]
    F = [f if f[0] < n * m else f[::-1] for f in F]
    cast.add(P, F, np.full((len(P), 1), cast.names.index(joint)), np.ones((len(P), 1)), LEATHER)
