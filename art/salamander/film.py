# SPDX-License-Identifier: MIT
"""The salamander's film in clay: beside our horse on the ground, the blows, the shield, how it lies down on warm stone. Up a rock and over its edge: film_wall.py.

  python3 art/salamander/film.py <shot> <clay.npz> <out.npz>          shots: SHOTS
  python3 art/kit/film/cpu.py <out.npz> <folder> --view side --size 1280 720

Every shot is what the game does: one clip after another with the body's own way, a short blend between two of them, 60 pictures a second."""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit import make  # noqa: E402
from kit.film import beside, sitting  # noqa: E402
from kit.film.scene import stones  # noqa: E402
from salamander import clips as own  # noqa: E402

ROOT, FPS = Path(__file__).resolve().parents[2], 60
TAIL = .45                                                          # seconds the tail takes from one clip to the next: it is long, and comes after the body


def polar(M):
    u, _, v = np.linalg.svd(M)
    return u @ v


def between(rig, names, A, B, w):
    """A joint's place and turn between two clips; w: a share for every joint."""
    p = np.array([[*rig.rest[n][:3, 3], 1.0] if n in rig.rest else [0, 0, 0, 1.0] for n in names])
    out = np.tile(np.eye(4), (len(names), 1, 1))
    out[:, :3, :3] = polar(A[:, :3, :3] * (1 - w)[:, None, None] + B[:, :3, :3] * w[:, None, None])
    at = np.einsum("jab,jb->ja", A, p)[:, :3] * (1 - w)[:, None] + np.einsum("jab,jb->ja", B, p)[:, :3] * w[:, None]
    out[:, :3, 3] = at - np.einsum("jab,jb->ja", out[:, :3, :3], p[:, :3])
    return out


class Animal:
    def __init__(self, key, mesh, clips=None, ridden=True):
        self.rig, self.clips, self.ridden = make.rig_of(key, pack=make.ROOT / "packs/heights"), clips, ridden
        self.parts, self.names = beside.flesh(mesh)
        self.names = self.names + ["seat"]
        self.tail = np.array([n.startswith("tail") for n in self.names])
        self.known, self.M, self.G = {}, [], []

    def clip(self, name):
        if name not in self.known:
            self.known[name] = beside.moves(self.rig, name, self.names, self.clips)
        return self.known[name]

    def play(self, name, seconds, way=None, blend=.15, start=0.0, lay=None):
        """The next clip: way(t) is the body's place in the world while it runs; without one it goes straight on as fast as the clip says."""
        M, (vx, vz, turn), loop = self.clip(name)
        n, m = round(seconds * FPS), len(M) - 1
        first, last = self.G[-1] if self.G else np.eye(4), self.M[-1] if self.M else None
        before = getattr(self, "now", None)
        for k in range(1, n + 1):
            i = k + round(start * FPS)
            pose = M[i % m if loop else min(i, m)]
            if lay:
                pose = lay(k / FPS, pose)
            if before is not None and k / FPS < TAIL:
                old, was, was_loop, was_laid = before
                j = was + k
                A = old[j % (len(old) - 1) if was_loop else min(j, len(old) - 1)]
                if was_laid and lay:                                   # what lies over both goes on
                    A = lay(k / FPS, A)
                s = lambda long: float(np.clip(k / FPS / long, 0, 1)) if long else 1.0
                e = lambda x: x * x * (3 - 2 * x)
                w = np.where(self.tail, e(s(TAIL if blend else 0)), e(s(blend)))
                pose = between(self.rig, self.names, A, pose, w)
            step = np.eye(4)
            step[:3, 3] = np.array([vx, 0, vz]) * k / FPS
            self.M.append(pose)
            self.G.append(way(k / FPS) if way else first @ step)
        self.now = (M, n + round(start * FPS), loop, lay)
        return self

    def world(self):
        return np.array(self.G)[:, None] @ np.array(self.M)


def put(out, name, animal, offset, tint=None):
    """The animal and its rider in the scene -> their bones."""
    B = animal.world()
    for k, (P, F, J, W, colour) in animal.parts.items():
        out |= {f"{name}_{k}.P": P, f"{name}_{k}.F": F, f"{name}_{k}.J": J + offset, f"{name}_{k}.W": W, f"{name}_{k}.colour": np.array(tint or colour)}
    if not animal.ridden:
        return B
    at = np.array(animal.G)[:, :3, 3]
    v = float(np.linalg.norm(at[-1] - at[0]) / max(len(at) - 1, 1) * FPS)
    G, lean = np.array(animal.G), getattr(animal, "lean", None)
    if lean is None:
        figure, R = sitting.rider(B[:, -1], np.zeros(len(B)), v, FPS, animal.rig.animal["seat"], None)
    else:                                                               # on the wall it sits as on the ground, down along the neck
        figure, R = sitting.rider(np.linalg.inv(G) @ B[:, -1], np.zeros(len(B)), 1.0, FPS, animal.rig.animal["seat"], np.c_[lean, 0 * lean])
        R = G[:, None] @ R
    for k, (P, F, b, colour) in figure.items():
        out |= {f"{name}r_{k}.P": P, f"{name}r_{k}.F": F, f"{name}r_{k}.J": np.full((len(P), 1), offset + B.shape[1] + b, "i2"), f"{name}r_{k}.W": np.ones((len(P), 1), "f4"), f"{name}r_{k}.colour": np.array(colour)}
    return np.concatenate([B, R], 1)


def rock(high, far=9.0, wide=1.9):
    """A block of stone with its face at z 0, small flat stones on it, so that one sees a foot that slides."""
    rng, P, F = np.random.default_rng(3), [], []

    def sheet(f, nu, nv):
        k = len(P)
        P.extend(f(i / nu, j / nv) for i in range(nu + 1) for j in range(nv + 1))
        for i in range(nu):
            for j in range(nv):
                q = k + i * (nv + 1) + j
                F.extend([(q, q + 1, q + nv + 2), (q, q + nv + 2, q + nv + 1)])
    sheet(lambda u, v: (-wide + 2 * wide * u, -.3 + (high + .3) * v, 0), 1, 1), sheet(lambda u, v: (-wide + 2 * wide * u, high, far * v), 1, 1)
    sheet(lambda u, v: (-wide, -.3 + (high + .3) * u, far * v), 1, 1), sheet(lambda u, v: (wide, -.3 + (high + .3) * u, far * v), 1, 1)
    for on_top in (False, True):
        for _ in range(200):
            x, y, r = rng.uniform(-wide, wide), rng.uniform(.05, far if on_top else high), rng.uniform(.02, .055)
            put_ = (lambda a, b, h: (a, high + h, b)) if on_top else (lambda a, b, h: (a, b, -h))
            k = len(P)
            P.extend(put_(x + r * np.cos(e * np.pi / 3), y + r * np.sin(e * np.pi / 3), .004) for e in range(6))
            P.append(put_(x, y, .012))
            F.extend((k + e, k + (e + 1) % 6, k + 6) for e in range(6))
    return np.array(P, "f4"), np.array(F, "i4")


def camera(at, ahead, off, high, look, angle):
    d = np.radians(ahead)
    n = len(at)
    look = np.array(look, float)
    return np.c_[at + look * [1, 0, 1] + [np.sin(d) * off, high, np.cos(d) * off], at + look, np.full(n, angle), np.zeros(n)].astype("f4")


def together(clay, sal, horse, seconds, behind, view):
    """Both at their own speed: the horse comes from behind and goes by."""
    a = Animal("salamander", clay).play(sal, seconds)
    b = Animal("horse", ROOT / "models/warhorse.glb", ROOT / "models/warhorse-clips.glb")
    b.G.append(np.block([[np.eye(3), np.array([[-2.7], [0], [behind]])], [np.zeros((1, 3)), 1]]))
    first = b.G.pop()
    b.play(horse, seconds)
    b.G = [first @ g for g in b.G]
    at = np.array(a.G)[:, :3, 3]
    return [a, b], at, camera(at, *view), None


def ground(clay, plan, view, ridden=True):
    a = Animal("salamander", clay, ridden=ridden)
    for row in plan:
        a.play(*row[:2], **(row[2] if len(row) > 2 else {}))
    at = np.array(a.G)[:, :3, 3]
    return [a], at, camera(at, *view), None


SHOTS = {
    "walk": lambda c: together(c, "walk", "walk", 1.8, -.9, (52, 12.0, 2.3, (-1.1, 1.0, -.9), 36)),
    "gallop": lambda c: together(c, "gallop_fast", "gallop", 1.8, -2.6, (62, 12.5, 2.0, (-1.1, 1.0, -.6), 36)),
    "above": lambda c: ground(c, [("gallop_fast", .8)], (90, .6, 11.0, (0, 0, -.8), 36)),
    "bite": lambda c: ground(c, [("bite", .9)], (40, 9.5, 2.3, (0, .7, -.3), 36)),
    "tail": lambda c: ground(c, [("tail", 1.1)], (142, 11.0, 3.4, (0, .5, -1.2), 40)),
    "shield": lambda c: ground(c, [("shield_in", .5), ("shield", .3, dict(blend=0)), ("shield_out", .5, dict(blend=0))], (62, 10.0, 2.0, (0, .8, -.8), 38)),
    "vent": lambda c: ground(c, [("updraft_in", .7), ("updraft", .3, dict(blend=0)), ("updraft_out", .7, dict(blend=0))], (118, 10.5, 2.3, (0, .8, -1.0), 40)),
    "cool": lambda c: ground(c, [("cool_in", 1.6), ("cool_rest", .4, dict(blend=0)), ("cool_watch", .9, dict(blend=.45)), ("cool_low", 1.2, dict(blend=.2))], (42, 9.0, 2.9, (0, .45, -.6), 38), False),
}


def main():
    shot, clay, out = sys.argv[1:4]
    animals, at, cam, block = SHOTS[shot](clay)
    z, bones, n = {}, [], 0
    for i, a in enumerate(animals):
        bones.append(put(z, "ab"[i], a, n))
        n += bones[-1].shape[1]
    way = np.c_[at[:, 0], at[:, 2], np.zeros(len(at))]
    P, F = stones(way, np.random.default_rng(4), 500)
    if block:
        keep = [f for f in F if not (P[f][:, 2].max() > -.2 and np.abs(P[f][:, 0]).min() < 2.2)]
        F = np.vstack([np.array(keep).reshape(-1, 3), block[1] + len(P)])
        P = np.vstack([P, block[0]])
    np.savez(out, bones=np.concatenate(bones, 1)[:, :, :3].astype("f4"), side=cam, eyes=cam, fps=FPS, way=np.c_[way, np.zeros((len(at), 2))].astype("f4"), **{"stones.P": P.astype("f4"), "stones.F": F.astype("i4")}, **z)
    print(shot, len(at), "pictures")


if __name__ == "__main__":
    main()
