# SPDX-License-Identifier: MIT
"""The salamander on a rock in clay, put together as the game does it: the states of its graph with their fades, and the layers over them by the numbers that the code tells (salamander.code.json).

  python3 art/salamander/film_wall.py <shot> <clay.npz> <out.npz>          shots: SHOTS
  python3 art/kit/film/cpu.py <out.npz> <folder> --view side eyes          side; eyes: from behind, as high as a player's camera"""
import json
import math
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit.film import scene  # noqa: E402
from salamander import film  # noqa: E402

ROOT, FPS, own = film.ROOT, film.FPS, film.own
CODE = json.loads((ROOT / "packs/heights/mounts/drafts/salamander.code.json").read_text(encoding="utf-8"))
MOVES = next(m for m in CODE["moves"].values() if "layers" in m)
CLINGS = CODE["parts"]["clings"]
NEW = "tail_ahead" in CLINGS                                     # the number says which pose; before that it said how much of one
UP = 1.8


def nlerp(A, B, w):
    """Turns [joint, 3, 3] so far from A to B, evenly."""
    R = np.swapaxes(A, 1, 2) @ B
    c = np.clip((np.trace(R, axis1=1, axis2=2) - 1) / 2, -1, 1)
    a, v = np.arccos(c), np.stack([R[:, 2, 1] - R[:, 1, 2], R[:, 0, 2] - R[:, 2, 0], R[:, 1, 0] - R[:, 0, 1]], 1)
    n = np.linalg.norm(v, axis=1)
    v = v / np.maximum(n, 1e-9)[:, None]
    a = np.where(n < 1e-9, 0, a) * w
    K = np.zeros_like(R)
    K[:, 0, 1], K[:, 0, 2], K[:, 1, 0], K[:, 1, 2], K[:, 2, 0], K[:, 2, 1] = -v[:, 2], v[:, 1], v[:, 2], -v[:, 0], -v[:, 1], v[:, 0]
    return A @ (np.eye(3) + np.sin(a)[:, None, None] * K + (1 - np.cos(a))[:, None, None] * K @ K)


class Graph:
    """rows: (state, seconds, way(t) -> 4x4, numbers(t) -> {lands, gait, slope, turn}, the second its clip begins at)."""

    def __init__(self, animal, rows):
        self.a, self.names = animal, animal.names
        tail = [b[0] for b in next(c for c in animal.rig.chains if c.name == "tail").bends]
        self.tail = [self.names.index(j) for j in tail]
        self.hold = [self.names.index("pelvis"), *self.tail[:-1]]
        P = np.array([[*animal.rig.rest[n][:3, 3], 1.0] if n in animal.rig.rest else [0, 0, 0, 1.0] for n in self.names])
        self.P = P
        before, G, M = None, [], []
        for state, seconds, way, numbers, start in rows:
            n, fade = round(seconds * FPS), MOVES["states"].get(state, {}).get("blendIn", .3)
            for k in range(1, n + 1):
                t, x = k / FPS, numbers(k / FPS)
                w = min(t / fade, 1) if fade else 1.0
                base, over = self.base(state, start + t, x), [self.over(layer, state, start + t, x) for layer in MOVES["layers"]]
                if before and w < 1:                              # what was before plays on while it fades
                    s0, t0, numbers0, n0 = before
                    x0 = {**x, **{k_: v for k_, v in numbers0(n0).items() if k_ != "lands"}} if NEW else x
                    base = self.between(self.base(s0, t0 + t, x0), base, w)
                    over = [nlerp(self.over(layer, s0, t0 + t, x0), o, w) for layer, o in zip(MOVES["layers"], over)]
                M.append(self.laid(base, over)), G.append(way(t))
            before = state, start + seconds, numbers, seconds
        animal.G, animal.M = G, M

    def item(self, item, t, x, loop, mix):
        if isinstance(item, str) or "clip" in item:
            M, _, loops = self.a.clip(item if isinstance(item, str) else item["clip"])
            i, m = round(t * FPS), len(M) - 1
            return M[i % m if loop and loops else min(i, m)]
        b = item["blend"]
        at = sorted((float(v), c) for v, c in b["clips"].items())
        v = min(max(x.get(b["input"], 0.0), at[0][0]), at[-1][0])
        j = max(i for i, (u, _) in enumerate(at) if u <= v)
        if j == len(at) - 1 or v == at[j][0]:
            return self.item(at[j][1], t, x, loop, mix)
        w = (v - at[j][0]) / (at[j + 1][0] - at[j][0])
        A, B = (self.item(at[i][1], t, x, loop, mix) for i in (j, j + 1))
        return mix(A, B, w)

    def base(self, state, t, x):
        return self.item(MOVES["states"].get(state, state), t, x, True, self.between)

    def between(self, A, B, w):
        """Two pictures mixed; in the tail joint by joint against the one before, as the engine does it: where they are far from each other the difference is seen at its tip."""
        out = film.between(self.a.rig, self.names, A, B, np.full(len(self.names), w))
        turns = lambda M: np.swapaxes(M[self.hold, :3, :3], 1, 2) @ M[self.tail, :3, :3]
        both = nlerp(turns(A), turns(B), w)
        for k, i in enumerate(self.tail):
            p = self.hold[k]
            at = (out[i] @ self.P[i])[:3] if k == 0 else (out[p] @ self.P[i])[:3]
            out[i, :3, :3] = out[p, :3, :3] @ both[k]
            out[i, :3, 3] = at - out[i, :3, :3] @ self.P[i, :3]
        return out

    def over(self, layer, state, t, x):
        """What a layer turns each joint of the tail by, against the one before it."""
        it = layer["states"].get(state if state in layer["states"] else "goes" if state in ("walk", "trot") else state)
        if it is None:
            return np.tile(np.eye(3), (len(self.tail), 1, 1))
        turns = lambda M: np.swapaxes(M[self.hold, :3, :3], 1, 2) @ M[self.tail, :3, :3]
        return self.mixed(it, t, x, it.get("loop", True), turns)

    def mixed(self, item, t, x, loop, turns):
        if isinstance(item, str) or "clip" in item:
            return turns(self.item(item, t, x, loop, None))
        b = item["blend"]
        at = sorted((float(v), c) for v, c in b["clips"].items())
        v = min(max(x.get(b["input"], 0.0), at[0][0]), at[-1][0])
        j = max(i for i, (u, _) in enumerate(at) if u <= v)
        if j == len(at) - 1 or v == at[j][0]:
            return self.mixed(at[j][1], t, x, loop, turns)
        w = (v - at[j][0]) / (at[j + 1][0] - at[j][0])
        return nlerp(*(self.mixed(at[i][1], t, x, loop, turns) for i in (j, j + 1)), w)

    def laid(self, M, over):
        out, place = M.copy(), lambda T, i: (T @ self.P[i])[:3]
        for k, i in enumerate(self.tail):
            p = self.hold[k]
            R = M[p, :3, :3].T @ M[i, :3, :3]
            for o in over:
                R = R @ o[k]
            at = place(out[p] @ np.linalg.inv(M[p]) @ M[i], i)
            out[i, :3, :3] = out[p, :3, :3] @ R
            out[i, :3, 3] = at - out[i, :3, :3] @ self.P[i, :3]
        return out


# ------------------------------------------------------------------------------------------------------------------- the ways
def level(x, z, turned=0.0):
    M = np.eye(4)
    M[:3, :3], M[:3, 3] = own.Ry(turned), (x, 0, z)
    return M


def on_rock(high, lean, faces=0.0, side=0.0):
    """Its place so many metres up along a rock that leans back, and its head so many degrees round from straight up."""
    a = math.radians(lean)
    M = np.eye(4)
    M[:3, :3] = own.Rx(-90 + lean) @ own.Ry(faces)
    M[:3, 3] = side, high * math.cos(a), high * math.sin(a)
    return M


def lands(far, up=1.0):
    """The number, with its place so many metres from the ground along the rock."""
    if up <= .05:
        return 0.0
    row = np.array(CLINGS["tail_along"], float)
    return float(np.interp(far / up, *row.T)) if NEW else float(np.interp(far, *row.T)) * up


def hangs(M):
    """The number while its body tips over an edge or up at a rock it flies at: its tail hangs down from the hips and does not go straight back."""
    return lands(M[1, 3] + own.TIPS[0] * M[1, 1] + own.TIPS[1] * (1 - M[1, 2])) if NEW else lands(M[1, 3], M[1, 2])


def goes_in(lean=0.0):
    """climb_in, as WallClimb.Join moves it."""
    way = own.Way(own.INTO, lambda a, b: (0, b, -a))
    long, a = own.INTO[0][1], math.radians(lean)

    def at(t):
        z, y, pitch = (c(t) for c in way.curves)
        M = np.eye(4)
        M[:3, :3], M[:3, 3] = own.Rx(-pitch * (1 - lean / 90)), (0, y * math.cos(a), -long + (long + own.INTO[-1][2] * math.sin(a)) * (1 - z / long))
        return M
    return at


def none(t):
    return {}


def climbs(lean, rows, begins):
    """rows: (state, seconds, metres a second up, degrees a second round): on from climb_in."""
    high, faces, out = begins, 0.0, []
    for state, seconds, v, w in rows:
        h = lambda t, high=high, v=v: high + v * t
        f = lambda t, faces=faces, w=w: faces + w * t
        x = lambda t, h=h, f=f, v=v: dict(lands=lands(h(t), math.cos(math.radians(f(t)))), gait=min(max((abs(v) - UP) / 1.2, 0), 1), slope=min(max(lean / 40, 0), 1) if NEW else 0)
        out.append((state, seconds, lambda t, h=h, f=f: on_rock(h(t), lean, f(t)), x, 0.0))
        high, faces = h(seconds), f(seconds)
    return out, high, faces


def comes(animal, lean):
    v, T = animal.clip("trot")[1][1], (len(animal.clip("trot")[0]) - 1) / FPS / 4
    z = goes_in(lean)(0)[2, 3]
    return [("trot", .40, lambda t: level(0, z - v * (.40 - t)), none, 2 * T - .40), ("climb_in", 1.0, goes_in(lean), lambda t: dict(slope=min(lean / 40, 1) if NEW else 0), 0.0)]


def leaves(animal, high, start):
    """Head first down onto the ground: over the corner at the foot, and away from the rock."""
    walk = animal.clip("walk")[1][1]
    out = []
    if NEW:                                                      # climb_in again, with rock and ground changed over
        way = goes_in()

        def down(t):
            z, y, pitch = (c(t) for c in own.Way(own.INTO, lambda a, b: (0, b, -a)).curves)
            M = np.eye(4)
            M[:3, :3], M[:3, 3] = own.Ry(180) @ own.Rx(90 - pitch), (0, z, -y)
            return M
        out.append(("climb_in", 1.0, down, lambda t: dict(slope=0), 0.0))
        gone = own.INTO[-1][2]
    else:                                                        # WallCorner.At, and climb_over with it
        half, clear, T = CLINGS["half_length"], CLINGS["clearance"], 2 * CLINGS["half_length"] / UP

        def down(t):
            s = min(t / T, 1)
            s = s * s * (3 - 2 * s)
            a = math.radians(90 * (1 - s))
            M = np.eye(4)
            M[:3, :3], M[:3, 3] = own.Ry(180) @ own.Rx(math.degrees(a)), (0, clear + half * math.sin(a), -clear - half * math.cos(a))
            return M
        out += [("climb_over", T, down, none, 0.0), ("climb_over", .56, lambda t: down(T) @ level(0, UP * t), none, T)]
        gone = clear + half + UP * .56
    out.append(("walk", 2.2, lambda t: level(0, -gone - walk * t, 180), lambda t: dict(lands=lands(gone + walk * t) if NEW else 0), 0.0))
    return out


def up(v, seconds, lean=0.0):
    def shot(a):
        more, *_ = climbs(lean, [("climb", seconds, v, 0)], own.INTO[-1][2])
        return comes(a, lean) + more, lean
    return shot


def turns(a):
    """Goes up a little, stops, turns round where its tail still lies, comes down head first and walks off."""
    more, high, faces = climbs(0, [("climb", .55, UP, 0), ("climb_idle", .6, 0, 0), ("climb_turn_left", 2.0, 0, 90)], own.INTO[-1][2])
    edge = own.INTO[0][1] if NEW else CLINGS["half_length"]
    if high > edge:
        down, high, faces = climbs(0, [("climb", (high - edge) / UP, -UP, 0)], high)
        down = [(s, t, (lambda w: lambda q: w(q) @ level(0, 0, 180))(way), none, b) for s, t, way, _, b in down]
        more += down
    return comes(a, 0) + more + leaves(a, high, 0), 0


def runs(a):
    """From standing into a gallop."""
    v = a.clip("gallop")[1][1]
    return [("idle", .4, lambda t: level(0, 0), none, 0.0), ("gallop", 1.0, lambda t: level(0, v * (t - .15 * (1 - math.exp(-t / .15)))), none, 0.0)], None


def jumps(a):
    """Off the ground, down again, and stands."""
    rise = 5.0
    off, air = .0, 2 * rise / 9.81
    way = lambda t: level(0, 2.0 * t) + np.pad(np.array([[max(rise * (t - off) - 4.905 * (t - off) ** 2, 0) if t > off else 0]]), ((1, 2), (3, 0)))
    n = (len(a.clip("jump")[0]) - 1) / FPS
    n = min(n, off + air)
    rest = off + air - n
    return [("idle", .3, lambda t: level(0, 0), none, 0.0), ("jump", n, way, none, 0.0), *([("fall", rest, lambda t: way(n + t), none, 0.0)] if rest > .02 else []), ("land", .75, lambda t: level(0, 2.0 * (off + air)), none, 0.0)], None


def lets_go(a):
    """Shoves itself off the rock high up, and lands."""
    push, turn, flat, end = CLINGS["off"]
    high = 5.0

    def way(t):
        s = min(max((t - turn) / (flat - turn), 0), 1)
        s, q = s * s * (3 - 2 * s), max(t - push, 0)
        M = np.eye(4)
        M[:3, :3] = own.Ry(180 * s) @ own.Rx(-90 * (1 - s))
        M[:3, 3] = 0, max(high, 0) + CLINGS["push"] * q - 4.905 * q * q, -CLINGS["push"] * q
        return M
    return [("climb_idle", .4, lambda t: on_rock(max(high, 0), 0), none, 0.0), ("climb_off", end, way, none, 0.0), ("fall", .3, lambda t: way(end + t), none, 0.0)], 0


def catches(a):
    """Flies at the rock and holds on to it."""
    pitch, touch, end = CLINGS["air_in"]
    ease = lambda x: min(x, 1) ** 2 * (3 - 2 * min(x, 1))

    def way(t):
        M = np.eye(4)
        s = ease(t / touch)
        M[:3, :3], M[:3, 3] = own.Rx(-90 * ease(t / pitch)), (0, 2.6 + .5 * s, -2.4 * (1 - s))
        return M
    return [("fall", .3, lambda t: level(0, -2.4 - 5 * (.3 - t)) + np.pad(np.array([[2.6]]), ((1, 2), (3, 0))), none, 0.0), ("climb_in_air", end, way, lambda t: dict(slope=0, lands=hangs(way(t)) if NEW else 0), 0.0), ("climb_idle", 1.0, lambda t: on_rock(3.1, 0), lambda t: dict(lands=lands(3.1)), 0.0)], 0


def ledge(a, top=3.0):
    """Up onto a low one: its tail still lies on the ground as it goes over the edge."""
    over = own.Way(own.OVER, lambda p, q: (0, p, q))
    seconds = (top - 1.0 - own.INTO[-1][2]) / UP
    more, high, _ = climbs(0, [("climb", seconds, UP, 0)], own.INTO[-1][2])

    def way(t):
        M = over.at(t)
        M[1, 3] += top
        return M

    def x(t):
        M = way(t)
        return dict(lands=hangs(M), slope=0)
    end, v = way(1.3), a.clip("walk")[1][1]
    return comes(a, 0) + more + [("climb_over", 1.3, way, x, 0.0), ("walk", .8, lambda t: end @ level(0, v * t), none, 0.0)], 0


SHOTS = {"ledge": ledge, "runs": runs, "jumps": jumps, "off": lets_go, "air": catches, "up": up(1.8, 2.3), "fast": up(3.0, 1.5), "leans": up(1.8, 2.3, 30), "steep": up(1.8, 2.3, 15), "stops": lambda a: (comes(a, 0) + climbs(0, [("climb", .75, UP, 0), ("climb_idle", 1.3, 0, 0), ("climb", 1.6, UP, 0)], own.INTO[-1][2])[0], 0), "turns": turns}


def main():
    shot, clay, out = sys.argv[1:4]
    a = film.Animal("salamander", clay)
    rows, lean = SHOTS[shot](a)
    Graph(a, rows)
    B = np.array(a.G)
    at = B[:, :3, 3]
    lift = np.degrees(np.arcsin(np.clip(B[:, 1, 2], -1, 1)))
    soft = lambda x, n: np.convolve(np.pad(x, n, "edge"), np.hanning(2 * n + 1) / np.hanning(2 * n + 1).sum(), "valid")
    a.lean = soft(np.interp(lift, [-90, 0, 90], [-30, 0, 38]), 9)
    z = {}
    bones = film.put(z, "a", a, 0)
    P, F = film.rock(3.0 if shot == "ledge" else 9.0)
    P = P.copy()
    if lean is None:                                                    # no rock: far away behind it
        P[:, 2] += 300
    P[:, 2] += P[:, 1] * math.tan(math.radians(lean or 0))
    way = np.c_[at[:, 0], at[:, 2], np.zeros(len(at))]
    S, G = scene.stones(way, np.random.default_rng(4), 500)
    keep = [f for f in G if not (S[f][:, 2].max() > -.2 and np.abs(S[f][:, 0]).min() < 2.2)]
    F, P = np.vstack([np.array(keep).reshape(-1, 3), F + len(S)]), np.vstack([S, P])
    quiet = np.array([soft(c, 24) for c in at.T]).T
    side = film.camera(quiet * [1, .55, .35] + [0, .1, -.5], 112, 12.5, 1.2, (0, .75, -.8), 40)
    eyes = film.camera(quiet * [1, .6, .5] + [0, 0, 0], 158, 9.0, 2.6, (0, .5, -.4), 46)
    np.savez(out, bones=bones[:, :, :3].astype("f4"), side=side, eyes=eyes, fps=FPS, way=np.c_[way, np.zeros((len(at), 2))].astype("f4"), **{"stones.P": P.astype("f4"), "stones.F": F.astype("i4")}, **z)
    print(shot, len(at), "pictures")


if __name__ == "__main__":
    main()
