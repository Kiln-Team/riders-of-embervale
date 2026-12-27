# SPDX-License-Identifier: MIT
"""The fox as the game draws it: light.py's thin fox (its picture taken from the painted strands, strips of hair laid along real ones) on the skeleton, with its saddle, in four levels.

  python3 art/fox/game.py LIGHT CLAY.npz [--coat red] [--sizes 2048,2048,2048]        LIGHT: the folder light.py wrote into; CLAY: rideclay.py's clay on its joints

writes models/mounts/fox/fox.glb, fox_lod1 to 3.glb and models/textures/fox/*.png. Parts, one draw each: coat (the body's skin), face (head and ears), hair (the strips), eye (eyes, nose, mouth, claws,
whiskers out of one small picture), cloth and leather (saddle.py).

A second coat (--coat arctic) is the same animal in other colours: only models/textures/fox/arctic_{coat,face,hair,eye}_albedo.png are written, models and all other pictures stay the red one's."""
import argparse
import json
import os
import subprocess
import sys
import tempfile
import time
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt, gaussian_filter, minimum_filter
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path[:0] = [str(ROOT / "art"), str(HERE)]
import saddle  # noqa: E402
from kit import glb  # noqa: E402

TEX, MOD = ROOT / "models/textures/fox", ROOT / "models/mounts/fox"
T0 = time.time()
#                finest, and the three levels after it
SKIN = {"hide": (14000, 8600, 4600, 1900), "pelt": (8800, 5200, 2600, 1100)}
STRIPS, STEPS, GROW = (1.0, .55, .29, .10), (4, 3, 2, 2), (1.0, 1.28, 1.7, 2.6)          # share of the strips, most steps along one, and fewer strips are wider ones
SMALL = {  # triangles, and where in the small picture: x0, y0, x1, y1 (the iris has a round of its own)
    "eye": ((420, 200, 0, 0), (.52, .02, .73, .23)), "iris": ((560, 420, 200, 60), None), "limbal": ((300, 220, 0, 0), (.77, .02, .98, .23)), "pupil": ((240, 200, 90, 24), (.52, .27, .73, .48)),
    "liner": ((700, 300, 80, 0), (.77, .27, .98, .48)), "lowliner": ((400, 160, 40, 0), (.77, .27, .98, .48)), "spark": ((40, 20, 0, 0), (.02, .77, .23, .98)), "nose": ((1500, 620, 200, 60), (.02, .52, .23, .73)),
    "gum": ((300, 120, 0, 0), (.27, .52, .48, .73)), "tongue": ((300, 120, 0, 0), (.52, .52, .73, .73)), "tooth": ((300, 100, 0, 0), (.77, .52, .98, .73)), "claw": ((900, 320, 100, 0), (.27, .77, .48, .98)), "pad": ((900, 300, 100, 40), (.52, .77, .73, .98))}
LIFT = {"limbal": (0, .0005, 0, 0), "pupil": (.0005, .0009, .0022, .0045), "spark": (.0009, .0016, 0, 0)}          # metres: with fewer triangles the iris would come through what lies on it
PAINT = {"lowliner": (.012, .008, .007), "eye": (.060, .040, .022), "limbal": (.055, .022, .004), "pupil": (.004, .003, .002), "liner": (.012, .008, .007), "spark": (.9, .9, .9), "nose": (.020, .017, .016), "gum": (.16, .055, .055), "tongue": (.30, .15, .14), "tooth": (.66, .62, .52), "claw": (.050, .042, .037), "pad": (.060, .048, .043)}
ROUGH = {"lowliner": .40, "eye": .08, "limbal": .10, "pupil": .06, "liner": .40, "spark": .3, "nose": .42, "gum": .35, "tongue": .45, "tooth": .30, "claw": .45, "pad": .62}


def say(*a):
    print(f"GAME {time.time() - T0:4.0f} s", *a, flush=True)


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


def ramp(x, lo, hi):
    t = np.clip((x - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def normals(P, F):
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    return unit(np.stack([np.bincount(F.ravel(), np.repeat(n[:, k], 3), len(P)) for k in range(3)], 1))


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c < .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)


def save(name, a):
    TEX.mkdir(parents=True, exist_ok=True)
    Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype("u1")).save(TEX / name, optimize=False, compress_level=6)


def sized(a, h, w):
    """Another size, by areas."""
    if a.shape[:2] == (h, w):
        return a
    return np.stack([np.asarray(Image.fromarray(a[..., k].astype("f4"), "F").resize((w, h), Image.BOX if a.shape[0] % h == 0 else Image.LANCZOS)) for k in range(a.shape[2])], -1)


# ------------------------------------------------------------------------------------------------------------------------- weights
class Weights:
    """Whatever stands near the clay's skin goes with it."""

    def __init__(self, clay, order):
        z = np.load(clay, allow_pickle=True)
        self.order, self.names = order, [str(n) for n in z["names"]]
        parts = ("clay", "earbowl", "pad")
        self.P = np.concatenate([z[k + ".P"] for k in parts]).astype(float)
        self.N = np.concatenate([normals(z[k + ".P"].astype(float), z[k + ".F"]) for k in parts])
        J, W = (np.concatenate([z[f"{k}.{v}"] for k in parts]) for v in "JW")
        self.D = np.zeros((len(self.P), len(order)), "f4")
        to = np.array([order.index(n) if n in order else 0 for n in self.names])
        for i in range(J.shape[1]):
            np.add.at(self.D, (np.arange(len(self.P)), to[J[:, i]]), W[:, i])
        self.t = cKDTree(self.P)

    def near(self, P, N=None, k=10):
        d, j = self.t.query(filled(np.asarray(P, float), back=True), k=k, workers=4)
        w = 1 / (d + .004)
        if N is not None:                                                # a lip isn't the other lip, a thigh not the belly
            w = w * (.02 + np.clip((self.N[j] * N[:, None]).sum(-1), 0, 1))
        return (self.D[j] * (w / w.sum(1, keepdims=True))[..., None]).sum(1)

    def whole(self, name, n):
        D = np.zeros((n, len(self.order)), "f4")
        D[:, self.order.index(name)] = 1
        return D


# How wide the hind end is, slice by slice (z; half width; top; bottom), and how wide it ought to be: the clay has a waist where the tail begins, and the brush looked tied on. A fox's fur covers that.
ROOT_Z = (-1.75, -1.6, -1.5, -1.4, -1.3, -1.2, -1.1, -1.0, -.92, -.85)
ROOT_IS = dict(w=(.444, .425, .395, .349, .263, .181, .233, .311, .345, .36), top=(1.69, 1.727, 1.741, 1.737, 1.718, 1.706, 1.728, 1.778, 1.79, 1.815), low=(.69, .745, .81, .874, 1.056, 1.285, 1.25, 1.131, 1.04, .98))
ROOT_BE = dict(w=(.444, .425, .402, .372, .338, .312, .308, .322, .345, .36), top=(1.69, 1.727, 1.745, 1.753, 1.758, 1.763, 1.770, 1.782, 1.79, 1.815), low=(.69, .745, .81, .885, .975, 1.055, 1.10, 1.09, 1.04, .98))
ROOT_AT = ((-1.75, -1.567, -1.433, -1.29, -1.136, -.98, -.85), (1.26, 1.362, 1.45, 1.52, 1.563, 1.60, 1.62))          # the tail's joints


def filled(P, back=False):
    """Places at the root of the tail, out to where the fur would be; back: from there to where the clay is."""
    a, b = (ROOT_BE, ROOT_IS) if back else (ROOT_IS, ROOT_BE)
    on = lambda t: np.interp(P[:, 2], ROOT_Z, t)
    w, top, low, y0 = on(a["w"]), on(a["top"]), on(a["low"]), np.interp(P[:, 2], *ROOT_AT)
    k = np.clip((P[:, 1] - low + .16) / .11, 0, 1)                       # what hangs lower are the legs
    k = k * k * (3 - 2 * k) * ((P[:, 2] > ROOT_Z[0]) & (P[:, 2] < ROOT_Z[-1]))
    y = P[:, 1] - y0
    up = (on(b["top"]) - top) * np.clip(y / (top - y0), 0, 1) + (on(b["low"]) - low) * np.clip(-y / (y0 - low), 0, 1)
    return P + np.stack([(on(b["w"]) - w) * np.clip(P[:, 0] / w, -1, 1), up, 0 * y], 1) * k[:, None]


class Light(dict):
    """What light.py left, with the root of the tail filled out."""

    def __init__(self, z):
        super().__init__({k: z[k] for k in z.files})
        self.files = list(self)
        P, F, N = self["hide.P"].astype(float), self["hide.F"], self["hide.N"].astype(float)
        Q = filled(P)
        moved = np.linalg.norm(Q - P, axis=1) > .001
        M = np.where(moved[:, None], unit(unit(normals(Q, F)) - unit(normals(P, F)) + N), N)
        self |= {"hide.P": Q.astype("f4"), "hide.N": M.astype("f4")}
        t = cKDTree(P)
        for g in ("cards", "cards2"):
            C = self[g + ".P"].astype(float).reshape(-1, 2, 3)
            c = C.mean(1)
            d = filled(c) - c
            turn = np.where(np.linalg.norm(d, axis=1, keepdims=True) > .001, (M - N)[t.query(c, workers=4)[1]], 0)
            n = self[g + ".N"].astype(float).reshape(-1, 2, 3)
            self |= {g + ".P": (C + d[:, None]).reshape(-1, 3).astype("f4"), g + ".N": np.where(np.linalg.norm(n, axis=-1, keepdims=True) < .5, n, unit(n + turn[:, None])).reshape(-1, 3).astype("f4")}
        self.tucked()
        self.flatter()
        self.two_halves()
        self.behind_cheeks()
        self.hairline()
        self.muzzle()
        self.lined()
        say("root of the tail filled: places moved", int(moved.sum()), "by at most", round(float(np.linalg.norm(Q - P, axis=1).max()), 3))


    def moved(self, k, Q):
        """Part k goes to Q; its directions turn with it."""
        P, F, N = self[k + ".P"].astype(float), self[k + ".F"], self[k + ".N"].astype(float)
        far = np.linalg.norm(Q - P, axis=1)
        turned = unit(unit(normals(Q, F)) - unit(normals(P, F)) + N)
        self |= {k + ".P": Q.astype("f4"), k + ".N": np.where((far > .0005)[:, None], turned, N).astype("f4")}
        return far

    def hairs(self):
        """Every group of strips of hair but the ears' rims: name, slice, strips, steps."""
        for g in ("cards", "cards2"):
            o = 0
            for i, (n, st) in enumerate(self[g + ".n"]):
                if not (g == "cards2" and i == 1):
                    yield g, slice(o, o + n * st * 2), n, st
                o += n * st * 2

    def spread_out(self, k, faces, n, rng):
        P, F = self[k + ".P"].astype(float), self[k + ".F"][faces]
        t = P[F]
        a = np.linalg.norm(np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]), axis=1)
        i = rng.choice(len(F), n, p=a / a.sum())
        b = rng.random((n, 2))
        b = np.where(b.sum(1, keepdims=True) > 1, 1 - b, b)
        return t[i, 0] + b[:, :1] * (t[i, 1] - t[i, 0]) + b[:, 1:] * (t[i, 2] - t[i, 0])

    def two_halves(self, good=-1):
        """Thinning folded the skin at one eye: a dark splinter at its corner, pale ones on its lid. The head gets its clean half twice, cut at the middle and mirrored, so there is no edge of a patch anywhere. The mirrored half uses the same spots of the picture.
        The ears stay as they are."""
        P, F, N, U = self["pelt.P"].astype(float), self["pelt.F"], self["pelt.N"].astype(float), self["pelt.UV"].astype(float)
        ear = self.ear[F].any(1)
        T, M, V = P[F[~ear]] * (good, 1, 1), N[F[~ear]] * (good, 1, 1), U[~ear]          # the clean half on the +x side
        x = T[..., 0]
        got = [(T[(x >= 0).all(1)], M[(x >= 0).all(1)], V[(x >= 0).all(1)])]
        for many in (1, 2):          # corners on the clean side
            i = np.flatnonzero((x >= 0).sum(1) == many)
            odd = np.argmax((x[i] >= 0) == (many == 1), 1)          # the corner that is alone on its side comes first
            o = (odd[:, None] + np.arange(3)) % 3
            t, m, v = (np.take_along_axis(q[i], o[..., None], 1) for q in (T, M, V))
            k = [(t[:, 0, 0] / (t[:, 0, 0] - t[:, c, 0]))[:, None] for c in (1, 2)]
            cut = [[q[:, 0] + (q[:, c] - q[:, 0]) * k[c - 1] for c in (1, 2)] for q in (t, m, v)]
            for c in (0, 1):
                cut[0][c][:, 0] = cut[1][c][:, 0] = 0
            if many == 1:
                got.append(tuple(np.stack([q[:, 0], *c], 1) for q, c in zip((t, m, v), cut)))
            else:
                got += [tuple(np.stack([c[0], q[:, 1], q[:, 2]], 1) for q, c in zip((t, m, v), cut)), tuple(np.stack([c[0], q[:, 2], c[1]], 1) for q, c in zip((t, m, v), cut))]
        T, M, V = (np.concatenate(q) for q in zip(*got))
        fair = np.linalg.norm(np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]), axis=1) > 1e-9
        T, M, V = T[fair], unit(M[fair]), V[fair]
        T, M, V = np.concatenate([T * (good, 1, 1), T[:, ::-1] * (-good, 1, 1)]), np.concatenate([M * (good, 1, 1), M[:, ::-1] * (-good, 1, 1)]), np.concatenate([V, V[:, ::-1]])
        one, at, back = np.unique(np.c_[np.round(T.reshape(-1, 3) * 1e5), np.round(M.reshape(-1, 3) * 50)].astype(int), axis=0, return_index=True, return_inverse=True)
        old, inv = np.unique(F[ear], return_inverse=True)
        self |= {"pelt.P": np.concatenate([P[old], T.reshape(-1, 3)[at]]).astype("f4"), "pelt.N": np.concatenate([N[old], M.reshape(-1, 3)[at]]).astype("f4"),
                 "pelt.F": np.concatenate([inv.reshape(-1, 3), back.reshape(-1, 3) + len(old)]).astype(F.dtype), "pelt.UV": np.concatenate([U[ear], V]).astype("f4")}
        self.ear = np.arange(len(self["pelt.P"])) < len(old)
        body = cKDTree(self["hide.P"])
        head = cKDTree(self["pelt.P"][~self.ear])

        def pick(g, i, r):
            c = r[:, 0].mean(1)
            on = (head.query(c)[0] < body.query(c)[0]) & (c[:, 2] > 1.14) if not (g == "cards2" and i == 1) else np.zeros(len(c), bool)
            on &= (np.abs(c[:, 0]) > .02) | (c[:, 1] > 1.7)          # along the middle of the throat two mirrored strips would lie across each other
            return ~(on & (c[:, 0] * good < 0)), on & (c[:, 0] * good > 0)
        say("the clean half twice: triangles", len(F), "->", len(self["pelt.F"]), "strips out and in", *self.choose(pick))

    def slits(self, tell=False):
        """The open edges of the head's skin, edge by edge the same way round: lists of places."""
        P, F = self["pelt.P"].astype(float), self["pelt.F"][~self.ear[self["pelt.F"]].any(1)]
        _, first, w = np.unique(np.round(P * 1e5).astype(int), axis=0, return_index=True, return_inverse=True)
        f = w.ravel()[F]
        E = np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]])
        E = E[E[:, 0] != E[:, 1]]
        U, c = np.unique(np.sort(E, 1), axis=0, return_counts=True)
        e = U[c == 1]
        _, piece = connected_components(coo_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), shape=(len(first),) * 2), False)
        out = [e[piece[e[:, 0]] == k] for k in np.unique(piece[e[:, 0]])]
        if tell:
            for e in sorted(out, key=lambda e: -len(e))[:14]:
                X = P[first[e.ravel()]]
                say("open edge:", len(e), "from", np.round(X.min(0), 3), "to", np.round(X.max(0), 3), "ends", int((np.bincount(np.unique(e, return_inverse=True)[1].ravel()) != 2).sum()))
        return out, first

    def behind_cheeks(self, y0=1.72, slope=.50, z0=.95, z1=1.72):
        """The bushy cheek broke off behind into a notch as deep as a hand, with a dark hole in the hair. Seen round the neck's middle line, the skin now comes down from the cheek to the neck at `slope`.
        Only at the sides: the outline from the side stays."""
        rng = np.random.default_rng(3)
        head = ~self.ear[self["pelt.F"]].any(1)
        S = np.concatenate([self.spread_out("pelt", head, 500000, rng), self.spread_out("hide", self["hide.P"][self["hide.F"]][..., 2].max(1) > .8, 300000, rng)])
        nt, nz = 120, 104
        at = lambda X: ((np.arctan2(X[:, 0], X[:, 1] - y0) / (2 * np.pi) + .5) * nt, (X[:, 2] - z0) / (z1 - z0) * nz)
        far = lambda X: np.hypot(X[:, 0], X[:, 1] - y0)
        a, b = at(S)
        ok = (b >= 0) & (b < nz)
        R = np.zeros((nt, nz))
        np.maximum.at(R, (a[ok].astype(int) % nt, b[ok].astype(int)), far(S)[ok])
        _, idx = distance_transform_edt(R == 0, return_indices=True)
        R = gaussian_filter(R[tuple(idx)], (1.0, .8), mode=("wrap", "nearest"))
        dz = (z1 - z0) / nz
        zs = z0 + (np.arange(nz) + .5) * dz
        B = R.copy()
        for j in range(nz - 2, -1, -1):
            B[:, j] = np.maximum(R[:, j], B[:, j + 1] - slope * dz)
        B = np.maximum(R, gaussian_filter(B, (1.6, 3.0), mode=("wrap", "nearest")))
        th = (np.arange(nt) + .5) / nt * 2 * np.pi - np.pi
        side = ramp(np.abs(np.sin(th)), .28, .60)[:, None] * ramp(zs, .97, 1.10)[None] * ramp(1.62 - zs, 0, .08)[None]
        more = (B - R) * side
        self.grid = (at, far, R + more, side > 0, nt, nz)
        self.under = (th, zs, minimum_filter(R + more, 3, mode=("wrap", "nearest")) - .006, side > 0, y0)

        def new(X, over=None, under=0.):
            """Skin: what lies deeper than the new skin comes up to it, the pocket under the cheek too, `under` below it. over (hair): how far above the new skin at least."""
            a, b = at(X)
            a, b = a - .5, np.clip(b - .5, 0, nz - 1.001)
            i, j = np.floor(a).astype(int), np.floor(b).astype(int)
            u, v = a - i, b - j
            on = lambda G: (G[i % nt, j] * (1 - u) + G[(i + 1) % nt, j] * u) * (1 - v) + (G[i % nt, j + 1] * (1 - u) + G[(i + 1) % nt, j + 1] * u) * v
            r, w, skin = far(X), on(side) * ((X[:, 2] > z0) & (X[:, 2] < z1)), on(R + more)
            deep = skin - r
            go = (.92 * deep - under) * ramp(deep, .010, .030) if over is None else np.maximum(deep + over, 0)
            k = (r + w * go) / np.maximum(r, 1e-6)
            return np.stack([X[:, 0] * k, y0 + (X[:, 1] - y0) * k, X[:, 2]], 1)
        P = self["pelt.P"].astype(float)
        H = self["hide.P"].astype(float)
        self.was = {"pelt": P, "hide": H}
        got = [self.moved("pelt", np.where(self.ear[:, None], P, new(P, under=.005))).max(), self.moved("hide", new(self["hide.P"].astype(float))).max()]
        gone = []
        for k, was in (("pelt", P), ("hide", H)):          # the fold behind the cheek, pressed flat, is three skins on each other: the middle one looks inwards. Without it every place still has one that looks out
            Q, F, N = self[k + ".P"].astype(float), self[k + ".F"], self[k + ".N"].astype(float)
            far_, out = np.linalg.norm(Q - was, axis=1), unit(Q * (1, 1, 0) - (0, y0, 0))
            n = np.cross(Q[F[:, 1]] - Q[F[:, 0]], Q[F[:, 2]] - Q[F[:, 0]])
            back = (far_[F].max(1) > .012) & ((n * out[F].mean(1)).sum(1) < 0) & (k == "pelt")
            if k == "pelt":
                self.folded = F[back], self[k + ".UV"][back]          # the coarser levels are thinned with them: a skin with holes in it tears
            w = ramp(far_, .008, .030)[:, None]
            self |= {k + ".F": F[~back], k + ".UV": self[k + ".UV"][~back], k + ".N": unit(N * (1 - w) + unit(out - (0, 0, slope)) * w).astype("f4")}
            gone.append(int(back.sum()))
        # the head's skin ends in an open edge just inside the body's: it goes on a little further, or one sees between the two
        P, F = self["pelt.P"].astype(float), self["pelt.F"]
        _, w = np.unique(np.round(P * 1e5).astype(int), axis=0, return_inverse=True)
        w = w.ravel()
        U, c = np.unique(np.sort(np.concatenate([w[F][:, [0, 1]], w[F][:, [1, 2]], w[F][:, [2, 0]]]), 1), axis=0, return_counts=True)
        end = np.isin(w, U[c == 1]) & ~self.ear & (P[:, 2] < 1.32)
        Q = P.copy()
        Q[end] = Q[end] * (.985, 1, 1) + (0, 0, -.035)
        self |= {"pelt.P": Q.astype("f4")}
        # and where a triangle was the only one, the hole is closed, or it shows as a dark spot
        self.inside = []
        loops, first = self.slits()
        P, add = self["pelt.P"].astype(float), []
        for e in loops:
            X = P[first[e]]          # [edges, 2, 3]
            c = X.mean((0, 1))
            if 8 <= len(e) <= 24 and abs(c[0]) > .25 and 1.1 < c[2] < 1.55:
                add.append(np.concatenate([X, np.broadcast_to(c, (len(e), 1, 3))], 1))
        if add:
            T = np.concatenate(add)
            out = unit(T.reshape(-1, 3) * (1, 1, 0) - (0, y0, 0) - (0, 0, slope * .3))
            flip = (np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]) * out.reshape(-1, 3, 3).mean(1)).sum(1) < 0
            new_ = np.arange(len(T) * 3).reshape(-1, 3)
            self.inside = [self.coloured(T.reshape(-1, 3), np.where(flip[:, None], new_[:, ::-1], new_), out)]
            say("holes closed:", len(add), "triangles", len(T))
        P, F = self["pelt.P"].astype(float), self["pelt.F"]
        # hair: whoever stood in the notch is combed anew, the way its neighbours outside lie
        all_ = [(g, k, n, st, self[g + ".P"][k].astype(float).reshape(n, st, 2, 3)) for g, k, n, st in self.hairs()]
        went = [np.linalg.norm(new(r.reshape(-1, 3), -.003).reshape(r.shape) - r, axis=-1).max((1, 2)) for *_, r in all_]
        roots, ways, still = (np.concatenate(v) for v in zip(*((r[:, 0].mean(1), unit(r[:, -1].mean(1) - r[:, 0].mean(1)), m < .008) for (*_, r), m in zip(all_, went))))
        still &= (roots[:, 2] > .8) & (np.abs(roots[:, 0]) > .12)
        calm = cKDTree(roots[still])
        both = np.concatenate([self.spread_out("pelt", ~self.ear[F].any(1), 300000, rng), self.spread_out("hide", self["hide.P"][self["hide.F"]][..., 2].max(1) > .6, 200000, rng)])
        skin = cKDTree(both)
        n_ = 0
        for (g, k, n, st, r), m in zip(all_, went):
            own = np.flatnonzero(m > .012)
            step = np.arange(st) / (st - 1)
            c = r[own].mean(2)
            root = new(c[:, 0], 0.)
            d, j = calm.query(root, k=24, workers=4)
            way = unit((ways[still][j] * (1 / (d + .02))[..., None]).sum(1))
            out = unit(root * (1, 1, 0) - (0, y0, 0))
            way = unit(way - out * (way * out).sum(1, keepdims=True))
            long = np.clip(np.linalg.norm(c[:, -1] - c[:, 0], axis=1), .10, .24)
            line = root[:, None] + way[:, None] * (long[:, None] * step[None])[..., None]
            a, b = at(line.reshape(-1, 3))
            L = line.reshape(-1, 3)
            near = both[skin.query(L, k=8, workers=4)[1]]
            high = np.sort(np.hypot(near[..., 0], near[..., 1] - y0), 1)[:, -4:].mean(1)          # the outer one of the two skins
            k_ = (high + np.tile(-.010 + .024 * step ** .8, len(own))) / np.maximum(far(L), 1e-6)
            L = np.stack([L[:, 0] * k_, y0 + (L[:, 1] - y0) * k_, L[:, 2]], 1).reshape(len(own), st, 3)
            half = np.linalg.norm(r[own][:, :, 1] - r[own][:, :, 0], axis=-1) / 2
            across = unit(np.cross(way, out))          # this way round the strip looks outwards
            r[own] = L[:, :, None] + across[:, None, None] * (half[..., None] * np.array([-1, 1]))[..., None]
            C, M = self[g + ".P"].astype(float), self[g + ".N"].astype(float)
            C[k] = r.reshape(-1, 3)
            q_ = M[k].reshape(n, st, 2, 3)
            q_[own] = out[:, None, None]
            M[k] = q_.reshape(-1, 3)
            self |= {g + ".P": C.astype("f4"), g + ".N": M.astype("f4")}
            n_ += len(own)
        say("behind the cheeks filled up: head and body by at most", np.round(got, 3), "m, strips combed anew", n_, "edge", int(end.sum()), "triangles folded back, gone", gone)

    def hairline(self, soft=.20, forward=.05):
        """Where the face ends, a first row of strips stood off the skin, and from the front one looked under it: a dark crack from the ear down to the mouth. The strips nearest to the bare face now have their roots in the skin and its light on them,
        and begin sooner or later; a hand's breadth further back they are as before."""
        rng = np.random.default_rng(8)
        S0 = self.spread_out("pelt", ~self.ear[self["pelt.F"]].any(1), 60000, rng)

        def face():
            """The bare face: where no strip begins."""
            roots = np.concatenate([self[g + ".P"][k].reshape(n, st, 2, 3)[:, 0].mean(1) for g, k, n, st in self.hairs()])
            S = S0[(S0[:, 2] > 1.40) & (cKDTree(roots).query(S0, workers=4)[0] > .035)]
            bare = S[cKDTree(S).query_ball_point(S, .05, return_length=True, workers=4) > 25]          # a face, not a hole between two strips
            E = cKDTree(bare).query_pairs(.03, output_type="ndarray")
            _, piece = connected_components(coo_matrix((np.ones(len(E)), (E[:, 0], E[:, 1])), shape=(len(bare),) * 2), False)
            return cKDTree(bare[piece == piece[bare[:, 2].argmax()]]), roots
        t, roots = face()
        on, onN = (np.concatenate([self[k + v].astype(float)[~self.ear] if k == "pelt" else self[k + v].astype(float) for k in ("pelt", "hide")]) for v in (".P", ".N"))
        fine = self.spread_out("pelt", ~self.ear[self["pelt.F"]].any(1), 200000, rng)
        d, j = cKDTree(on).query(fine, k=3, workers=4)
        q = (1 / (d + .004)) / (1 / (d + .004)).sum(1, keepdims=True)
        fineN, skin = unit((onN[j] * q[..., None]).sum(1)), cKDTree(fine)

        def pick(g, i, r):
            """Towards the bare face the strips thin out, so that they end in no line. The ears' rims lose theirs where they come down to the head."""
            c = r[:, 0].mean(1)
            if g == "cards2" and i == 1:
                return skin.query(c)[0] > .06 + .04 * rng.random(len(c)), np.zeros(len(c), bool)
            m = fineN[skin.query(c, k=8, workers=4)[1]].mean(1)
            ahead = (m[:, 2] > .20) & (c[:, 1] > 1.50) & (t.query(c, workers=4)[0] < .02 + .07 * rng.random(len(c)))
            under = (m[:, 1] < -.55) & (c[:, 1] > 1.47) & (c[:, 1] < 1.62) & (np.abs(c[:, 0]) > .14)          # in the crease under the jowl nothing but dark holes came of them
            return ~((c[:, 2] > 1.30) & (ahead | under)), np.zeros(len(c), bool)
        X = fine[(fine[:, 2] > 1.30) & (np.abs(fine[:, 0]) < .6)]
        wide = np.zeros(72)
        slot = lambda c: (np.arctan2(c[:, 0], c[:, 1] - 1.72) / (2 * np.pi) * 72).astype(int) % 72
        np.maximum.at(wide, slot(X), np.hypot(X[:, 0], X[:, 1] - 1.72))          # the outline from the front, as seen from the neck's middle

        def rim(c):
            return np.hypot(c[:, 0], c[:, 1] - 1.72) / wide[slot(c)]
        out_ = self.choose(pick)[0]
        t, roots = face()
        self.bare = t
        n_ = 0
        for g, k, n, st in self.hairs():
            C = self[g + ".P"].astype(float)
            r = C[k].reshape(n, st, 2, 3)
            c = r.mean(2)
            near = t.query(c[:, 0], workers=4)[0]
            own = np.flatnonzero((c[:, 0, 2] > 1.24) & (near < .50) & (c[:, 0, 1] > 1.50))
            w = ramp(near[own], .02, soft)          # 0 at the bare face, 1 further back
            way = unit(c[own, -1] - c[own, 0])
            short = 1 - .35 * (1 - w) * rng.random(len(own))
            go = -way * ((1 - w) * forward * rng.random(len(own)))[:, None]
            m = c[own, :1] + (c[own] - c[own, :1]) * short[:, None, None] + go[:, None]
            d, j = skin.query(m.reshape(-1, 3), k=6, workers=4)
            q = (1 / (d + .003)) / (1 / (d + .003)).sum(1, keepdims=True)
            sN = unit((fineN[j] * q[..., None]).sum(1))
            h = ((m.reshape(-1, 3)[:, None] - fine[j]) * sN[:, None]).sum(-1)
            h = (h * q).sum(1).reshape(len(own), st)
            s_ = np.arange(st) / (st - 1)
            v = np.interp(np.arange(st), (.9, 2.2) if st == 4 else (1, 3), (0, 1))          # the picture on a strip is empty at both ends: here hair is first seen (0), and here last (1)
            near_ = np.where(np.arange(st) == 0, -.008, -.002 + .006 * v)          # at the face the hair one sees comes out of the skin, not the empty root
            want = near_[None] * (1 - w[:, None]) + np.maximum(h, -.002 + .014 * v[None]) * w[:, None]          # further back as before, but none lies under the skin: the jowls looked shaved
            m = m + (sN.reshape(len(own), st, 3) * (want - h)[..., None])
            a = c[own, 0]          # at the cheeks' outline the tips stand out over the edge
            puff = .024 * ramp(rim(a), .66, .86) * ramp(a[:, 1], 1.50, 1.56) * ramp(2.0 - a[:, 1], 0, .08) * ramp(np.abs(a[:, 0]), .18, .28) * (.45 + .55 * rng.random(len(own)))
            m = m + unit(a * (1, 1, 0) - (0, 1.72, 0))[:, None] * (puff[:, None] * v[None] ** 1.5)[..., None]
            half = r[own] - c[own][:, :, None]          # the strip's width lies flat on the skin too
            nn = sN.reshape(len(own), st, 1, 3)
            half = half - nn * (half * nn).sum(-1, keepdims=True) * ((1 - w)[:, None] * (1 - s_[None]))[..., None, None]
            r[own] = m[:, :, None] + half
            C[k] = r.reshape(-1, 3)
            M = self[g + ".N"].astype(float)
            q_ = M[k].reshape(n, st, 2, 3)
            f_ = ((1 - w)[:, None] * (1 - .4 * v[None]))[..., None, None]
            q_[own] = unit(q_[own] * (1 - f_) + nn * f_ + 1e-9)
            M[k] = q_.reshape(-1, 3)
            self |= {g + ".P": C.astype("f4"), g + ".N": M.astype("f4")}
            n_ += len(own)
        low = [int(((np.abs(q[:, 0]) > .28) & (q[:, 1] > 1.52) & (q[:, 1] < 1.76) & (q[:, 2] > 1.28)).sum()) for q in (roots,)]
        say("hairline: strips on the jowls", low, "out", out_, "laid down", n_, "of", len(roots), "bare places", t.n)

    def coloured(self, X, F, N):
        """Triangles of our own behind the skin, each in the colour of the fur beside it."""
        P, G, U = self["pelt.P"].astype(float), self["pelt.F"], self["pelt.UV"]
        plain = np.flatnonzero(~self.ear[G].any(1))
        t = plain[cKDTree(P[G[plain]].mean(1)).query(X[F].mean(1))[1]]
        return X, F, np.repeat(U[t].mean(1, keepdims=True), 3, 1).astype(float), N

    def lined(self, step=3):
        """Under the jowl the skin has slits, and one looked into the empty head. A coarse lining lies just below, every triangle in the colour of the fur beside it."""
        th, zs, R, there, y0 = self.under
        th, zs, R, there = th[::step], zs[::step], R[::step, ::step], there[::step, ::step]
        a, b = R.shape
        X = np.stack([np.sin(th)[:, None] * R, y0 + np.cos(th)[:, None] * R, np.broadcast_to(zs, R.shape)], -1).reshape(-1, 3)
        i, j = (v.ravel() for v in np.meshgrid(np.arange(a), np.arange(b - 1), indexing="ij"))
        at = lambda i, j: (i % a) * b + j
        q = np.stack([at(i, j), at(i + 1, j), at(i + 1, j + 1), at(i, j + 1)], 1)[(there[i, j] | there[(i + 1) % a, j])]
        F = np.concatenate([q[:, [0, 1, 2]], q[:, [0, 2, 3]]])
        out = unit(X * (1, 1, 0) - (0, y0, 0))
        n = np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]])
        F = np.where(((n * out[F].mean(1)).sum(1) < 0)[:, None], F[:, ::-1], F)
        self.inside.append(self.coloured(X, F, out))
        # that alone was a dent in the shade where a piece of skin is missing: there it lies level with the skin around
        at, far, want, there, nt, nz = self.grid
        th, zs = self.under[:2]
        rng, top = np.random.default_rng(4), np.zeros((nt, nz))
        for k, n in (("pelt", 500000), ("hide", 400000)):
            P, G = self[k + ".P"].astype(float), self[k + ".F"]
            c = P[G].mean(1)
            looks = ((np.cross(P[G[:, 1]] - P[G[:, 0]], P[G[:, 2]] - P[G[:, 0]]) * (c * (1, 1, 0) - (0, y0, 0))).sum(1) > 0) & (c[:, 2] > .85) & (c[:, 2] < 1.8)
            if k == "pelt":
                looks &= ~self.ear[G].any(1)
            S = self.spread_out(k, looks, n, rng)
            a, b = at(S)
            ok = (b >= 0) & (b < nz)
            np.maximum.at(top, (a[ok].astype(int) % nt, b[ok].astype(int)), far(S)[ok])
        hole = there & (top < want - .012)
        fine = ~hole & (top > 0)
        level, w = np.where(fine, top, 0), fine.astype(float)
        soft = lambda a: gaussian_filter(a, (1.5, 3), mode=("wrap", "nearest"))
        r = np.where(hole, soft(level) / np.maximum(soft(w), 1e-4), top) - .003
        r = np.where(soft(w) > .02, r, want - .01)
        X = np.stack([np.sin(th)[:, None] * r, y0 + np.cos(th)[:, None] * r, np.broadcast_to(zs, r.shape)], -1).reshape(-1, 3)
        i, j = (v.ravel() for v in np.meshgrid(np.arange(nt), np.arange(nz - 1), indexing="ij"))
        at_ = lambda i, j: (i % nt) * nz + j
        q = np.stack([at_(i, j), at_(i + 1, j), at_(i + 1, j + 1), at_(i, j + 1)], 1)
        q = q[hole.ravel()[q].any(1) & (top.ravel()[q] > 0).any(1)]
        G = np.concatenate([q[:, [0, 1, 2]], q[:, [0, 2, 3]]])
        out = unit(X * (1, 1, 0) - (0, y0, 0))
        n = np.cross(X[G[:, 1]] - X[G[:, 0]], X[G[:, 2]] - X[G[:, 0]])
        G = np.where(((n * out[G].mean(1)).sum(1) < 0)[:, None], G[:, ::-1], G)
        used, G = np.unique(G, return_inverse=True)
        if len(used):
            self.inside.append(self.coloured(X[used], G.reshape(-1, 3), out[used]))
        say("lining under the jowls: triangles", len(F), "level with the skin where a piece is missing: cells", int(hole.sum()), "triangles", len(q) * 2)

    def choose(self, pick):
        """The strips of hair anew: pick(name, group, strips' places [strips, steps, 2, 3]) says which stay and which of them come mirrored as well."""
        lost = more = 0
        for g in ("cards", "cards2"):
            P, N, F, U = (self[g + v] for v in (".P", ".N", ".F", ".UV"))
            v, to, got = 0, 0, []
            for i, (n, st) in enumerate(self[g + ".n"]):
                k, q = slice(v, v + n * st * 2), (st - 1) * 2
                mine = np.flatnonzero((F[:, 0] >= k.start) & (F[:, 0] < k.stop))
                mine = mine[np.argsort((F[mine, 0] - v) // (st * 2), kind="stable")]
                own = np.arange(n)[:, None, None] * st * 2 + v
                p, m, f, u = P[k].reshape(n, st, 2, 3), N[k].reshape(n, st, 2, 3), F[mine].reshape(n, q, 3) - own, U[mine].reshape(n, q, 3, 2)
                stay, twin = pick(g, i, p.astype(float))
                p = np.concatenate([p[stay], p[twin][:, :, ::-1] * np.float32((-1, 1, 1))])          # the two sides change places, so that it still looks outwards
                m = np.concatenate([m[stay], m[twin][:, :, ::-1] * np.float32((-1, 1, 1))])
                f, u = np.concatenate([f[stay], f[twin]]), np.concatenate([u[stay], u[twin]])
                lost, more = lost + int((~stay).sum()), more + int(twin.sum())
                got.append((p.reshape(-1, 3), m.reshape(-1, 3), (f + np.arange(len(p))[:, None, None] * st * 2 + to).reshape(-1, 3), u.reshape(-1, 3, 2), (len(p), st)))
                v, to = v + n * st * 2, to + len(p) * st * 2
            p, m, f, u, c = zip(*got)
            self |= {g + ".P": np.concatenate(p), g + ".N": np.concatenate(m), g + ".F": np.concatenate(f).astype(F.dtype), g + ".UV": np.concatenate(u), g + ".n": np.array(c, self[g + ".n"].dtype)}
        return lost, more

    def muzzle(self):
        """From the front the muzzle was a box: nearly as wide at the nose as at the corners of the mouth, with upright sides. It narrows towards the nose and rounds off above and below. Only sideways: the profile stays."""
        zs = (1.84, 1.90, 2.00, 2.08, 2.14, 2.22)
        wide, less, mid = (.24, .188, .142, .128, .119, .11), (0, .05, .15, .27, .38, .42), (1.74, 1.71, 1.645, 1.61, 1.60, 1.59)

        def by(X):
            w, a, m = (np.interp(X[:, 2], zs, v) for v in (wide, less, mid))
            x = np.minimum(np.abs(X[:, 0]) / w, 1.05)
            t = np.minimum(((X[:, 1] - m) / .085) ** 2, 1)
            return -np.sign(X[:, 0]) * w * a * (.35 + .65 * t) * x ** 3
        P = self["pelt.P"].astype(float)
        far = self.moved("pelt", P + np.stack([by(P) * ~self.ear, 0 * P[:, 0], 0 * P[:, 0]], 1))
        for k in ("liner", "lowliner", "gum", "tooth", "tongue"):
            if k + ".P" in self:
                Q = self[k + ".P"].astype(float)
                Q[:, 0] += by(Q)
                self |= {k + ".P": Q.astype("f4")}
        X = self["hair.X"].astype(float)
        X[..., 0] += by(X[:, 0])[:, None]
        self |= {"hair.X": X.astype("f4")}
        for g, k, n, st in self.hairs():
            C = self[g + ".P"].astype(float)
            r = C[k].reshape(n, st, 2, 3)
            r[..., 0] += by(r[:, 0].mean(1))[:, None, None]
            C[k] = r.reshape(-1, 3)
            self |= {g + ".P": C.astype("f4")}
        say("muzzle rounded: skin moved sideways by at most", round(float(far.max()), 3))

    def flatter(self, body=.42, head=.30, longer=1.4):
        """Strips of hair that stand off throw a shadow on the next ones, and a coat full of short ones looks like scales or feathers. On body and cheeks they lie closer, on the body the short ones are longer too;
        the tail keeps its bush, and the outline everywhere some of it."""
        on, onN = (np.concatenate([self[k + v].astype(float) for k in ("hide", "pelt")]) for v in (".P", ".N"))
        t, high, long = cKDTree(on), [], []
        for g in ("cards", "cards2"):
            C, o = self[g + ".P"].astype(float), 0
            for i, (n, st) in enumerate(self[g + ".n"]):
                k = slice(o, o + n * st * 2)
                o += n * st * 2
                if g == "cards2" and i == 1:                             # the ears' rims
                    continue
                X = C[k]
                d, j = t.query(X, k=4, workers=4)
                q = (1 / (d + .004)) / (1 / (d + .004)).sum(1, keepdims=True)
                m = unit((onN[j] * q[..., None]).sum(1))
                h = (((X[:, None] - on[j]) * onN[j]).sum(-1) * q).sum(1)
                share = np.interp(X[:, 2], (-1.25, -.95, .7, 1.0, 1.2, 1.4), (0, body, body, head, head, .8)) * np.clip((2.10 - X[:, 1]) / .1, 0, 1)
                want = h - np.maximum(h - .006, 0) * share
                r = X.reshape(n, st, 2, 3)
                c = r[:, :1].mean(2, keepdims=True)
                far = np.linalg.norm(r[:, -1].mean(1) - c[:, 0, 0], axis=1)
                grow = 1 + (longer - 1) * np.interp(c[:, 0, 0, 2], (-1.0, -.85, .75, .95), (0, 1, 1, 0)) * np.interp(far, (.16, .26), (1, 0)) * np.interp(c[:, 0, 0, 1], (.55, .75), (0, 1))
                went = c + (r - c) * grow[:, None, None, None]
                Y = (r + np.repeat((went - r).mean(2, keepdims=True), 2, 2)).reshape(-1, 3)          # longer, not wider
                own = np.repeat(grow > 1.02, st * 2)
                d, j = t.query(Y[own], k=4, workers=4)
                q = (1 / (d + .004)) / (1 / (d + .004)).sum(1, keepdims=True)
                m2 = unit((onN[j] * q[..., None]).sum(1))
                h2 = (((Y[own][:, None] - on[j]) * onN[j]).sum(-1) * q).sum(1)
                step = np.tile(np.repeat(np.arange(st) / (st - 1), 2), n)[own]
                C[k] = X - m * (h - want)[:, None]
                Y[own] += m2 * (np.maximum(want[own], .002 + .009 * step) - h2)[:, None]          # as high over the skin there as it was before
                C[k] = np.where(own[:, None], Y, C[k])
                long.append((int((grow > 1.02).sum()), n, round(float(np.median(far)), 3)))
                high.append(np.round(np.percentile(h[(X[:, 2] > -.9) & (X[:, 2] < .7)], [10, 50, 90, 99]) * 1000).tolist() if ((X[:, 2] > -.9) & (X[:, 2] < .7)).any() else None)
            self[g + ".P"] = C.astype("f4")
        say("strips on the body stood off, mm (10, 50, 90, 99 of 100):", high, "made longer, of how many, how long in the middle:", long)

    def tucked(self, deep=.018, soft=.075):
        """The ears end in an open edge that stood off the head like the rim of a cup. It goes into the head's fur, and the ear's foot bends after it, its strips of hair too."""
        P, F, N = self["pelt.P"].astype(float), self["pelt.F"], self["pelt.N"].astype(float)
        _, w = np.unique(np.round(P * 1e5).astype(int), axis=0, return_inverse=True)
        w = w.ravel()
        E = np.sort(np.concatenate([w[F][:, [0, 1]], w[F][:, [1, 2]], w[F][:, [2, 0]]]), 1)
        U, c = np.unique(E, axis=0, return_counts=True)
        _, piece = connected_components(coo_matrix((np.ones(len(U)), (U[:, 0], U[:, 1])), shape=(w.max() + 1,) * 2), False)
        piece, edge = piece[w], np.isin(w, U[c == 1])
        ears = [k for k in np.unique(piece) if P[piece == k, 1].max() > 2.3 and P[piece == k, 2].min() > 1.2]
        if len(ears) != 2:
            sys.exit(f"the ears aren't pieces of their own: {len(ears)}")
        ear = np.isin(piece, ears)
        on, onN = np.concatenate([P[~ear], self["hide.P"].astype(float)]), np.concatenate([N[~ear], self["hide.N"].astype(float)])
        L = P[ear & edge]
        d, j = cKDTree(on).query(L, k=4, workers=4)
        q = (1 / (d + .003)) / (1 / (d + .003)).sum(1, keepdims=True)
        out = (((L[:, None] - on[j]) * onN[j]).sum(-1) * q).sum(1)
        go = -unit((onN[j] * q[..., None]).sum(1)) * np.clip(out + deep, 0, .09)[:, None]
        t = cKDTree(L)

        def bent(X):
            d, j = t.query(X, k=6, workers=4)
            q = 1 / (d + .004)
            w = np.clip(1 - d[:, 0] / soft, 0, 1)
            return (go[j] * (q / q.sum(1, keepdims=True))[..., None]).sum(1) * (w * w * (3 - 2 * w))[:, None]
        Q = P.copy()
        Q[ear] += bent(P[ear])
        near = cKDTree(P[ear])
        moved = 0
        for g in ("cards", "cards2"):
            C, o = self[g + ".P"].astype(float), 0
            for n, st in self[g + ".n"]:
                k = slice(o, o + n * st * 2)
                r = C[k].reshape(n, st * 2, 3)
                own = near.query(r[:, :2].mean(1), workers=4)[0] < .022
                own &= cKDTree(on).query(r[:, :2].mean(1), workers=4)[0] > near.query(r[:, :2].mean(1), workers=4)[0]
                r[own] += bent(r[own][:, :2].mean(1))[:, None]
                C[k], o, moved = r.reshape(-1, 3), o + n * st * 2, moved + int(own.sum())
            self[g + ".P"] = C.astype("f4")
        self.ear = ear
        a, b = unit(normals(P, F)), unit(normals(Q, F))
        self |= {"pelt.P": Q.astype("f4"), "pelt.N": np.where((np.linalg.norm(Q - P, axis=1) > .001)[:, None], unit(b - a + N), N).astype("f4")}
        say("the ears' feet tucked in: stood off by", np.round([out.min(), np.median(out), out.max()], 3), "strips gone along", moved)


def four(D):
    """-> joints, weights as whole numbers of 65535, four a corner."""
    J = np.argsort(-D, 1, kind="stable")[:, :4]
    W = np.take_along_axis(D, J, 1).astype(float)
    W = np.where(W < .012, 0, W)
    W = W / np.maximum(W.sum(1, keepdims=True), 1e-9)
    I = np.floor(W * 65535 + .5).astype(int)
    I[:, 0] += 65535 - I.sum(1)
    return np.where(I > 0, J, 0).astype("u1"), I.astype("u2")


# ------------------------------------------------------------------------------------------------------------------------- the levels
def thinned(parts):
    """{name: (P, F, UV or None, keep, goals)} -> the arrays of the leopard's thin.py, which does it in Blender."""
    with tempfile.TemporaryDirectory(dir="/dev/shm") as tmp:
        z = {}
        for k, (P, F, UV, keep, goals) in parts.items():
            z |= {f"{k}.P": P, f"{k}.F": F, f"{k}.keep": keep, f"{k}.goal": np.array(goals)}
            if UV is not None:
                z[f"{k}.UV"] = UV
        np.savez(f"{tmp}/a.npz", **z)
        p = subprocess.run(["blender", "-b", "--factory-startup", "--python-exit-code", "1", "--python", str(ROOT / "art/leopard/thin.py"), "--", f"{tmp}/a.npz", f"{tmp}/b.npz"], capture_output=True, text=True)
        if p.returncode:
            sys.exit(p.stdout[-1500:] + p.stderr[-2500:])
        q = np.load(f"{tmp}/b.npz")
        return {k: q[k] for k in q.files}


def split(P, F, UV, N, D):
    """One corner for every place with its own spot in the picture."""
    key = np.c_[F.ravel(), np.round(UV.reshape(-1, 2) * 65536).astype(int)]
    _, i, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
    v = F.ravel()[i]
    return dict(P=P[v], N=N[v], UV=UV.reshape(-1, 2)[i], D=D[v], F=inv.reshape(-1, 3))


def joined(parts):
    parts = [p for p in parts if len(p["F"])]
    at = np.cumsum([0] + [len(p["P"]) for p in parts])
    return {k: np.concatenate([p[k] + (a if k == "F" else 0) for p, a in zip(parts, at)]) for k in ("P", "N", "UV", "F", "D")}


def strips(z):
    """All strips of hair, group by group: places [strips, steps, 2, 3], ways, spots in the picture."""
    out = []
    for g in ("cards", "cards2"):
        P, N, F, U = z[g + ".P"].astype(float), z[g + ".N"].astype(float), z[g + ".F"], z[g + ".UV"].astype(float)
        UV = np.zeros((len(P), 2))
        UV[F.ravel()] = U.reshape(-1, 2)
        o = 0
        for i, (n, st) in enumerate(z[g + ".n"]):
            k = slice(o, o + n * st * 2)
            out.append(dict(P=P[k].reshape(n, st, 2, 3), N=N[k].reshape(n, st, 2, 3), UV=UV[k].reshape(n, st, 2, 2), rim=g == "cards2" and i == 1))
            o += n * st * 2
        assert o == len(P)
    return out


class Sunk:
    """The skin goes back a little under the strips of hair. Where a big flat triangle of it came up through them there were pale flakes with straight edges on cheek and tail."""

    def __init__(self, groups, bare):
        C = np.concatenate([q["P"].mean(2)[:, 1:].reshape(-1, 3) for q in groups if not q["rim"]])
        self.t, self.bare = cKDTree(C), bare          # bare: where the face has no strips

    def __call__(self, P, N, most):
        n = self.t.query_ball_point(P, .07, return_length=True, workers=4)
        k = np.clip((n - 5) / 20, 0, 1) * np.clip((2.10 - P[:, 1]) / .08, 0, 1) * np.interp(P[:, 1], (.80, 1.15), (.15, 1))          # not the ears and hardly the legs: too thin
        k = k * ramp(self.bare.query(P, workers=4)[0], .03, .17)          # at the edge of the face it stays up: gone down there, it left the first strips hanging over a gap, a dark line from the ear to the mouth
        tail = np.interp(P[:, 2], (-1.35, -1.05), (1, 0))                                # long hair, fewer strips, and more of it standing off
        return P - N * (most * np.maximum(k, tail) * (1 + .9 * tail))[:, None]


def laid(level, groups, w8, bare):
    parts = []
    for q in groups:
        n, st = q["P"].shape[:2]
        mid = q["P"].mean((1, 2))
        k = np.flatnonzero(~bare(mid))
        rng = np.random.default_rng(5)
        tail = q["P"][:, 0, 0, 2] < -1.0                                 # the bushy tail keeps more of them: it is all outline
        share = np.where(tail, min(1, STRIPS[level] * 1.25), STRIPS[level]) * (0 if q["rim"] and level == 3 else 1)
        k = k[rng.random(n)[k] < share[k]] if level else k
        if level == 3:                                                   # so few on the body are spots; at breast and tail they make the outline
            k = k[((mid[k, 2] < -1.15) | (mid[k, 2] > .75)) & (mid[k, 1] > .95)]
        if not len(k):
            continue
        rows = np.unique(np.round(np.linspace(0, st - 1, min(st, STEPS[level]))).astype(int))
        P, N, UV = q["P"][k][:, rows], q["N"][k][:, rows], q["UV"][k][:, rows]
        c = P.mean(2, keepdims=True)
        P = c + (P - c) * GROW[level]
        off = np.linalg.norm(N, axis=-1, keepdims=True) < .5                 # a corner without a direction takes the one of the skin under it
        print("strips' corners without a direction:", int(off.sum()), "of", off.size)
        N = np.where(off, w8.N[w8.t.query(P.reshape(-1, 3))[1]].reshape(N.shape), N)
        m = len(rows)
        if not q["rim"]:                                                     # twisted or turned inwards, a strip is a black spot
            twist = 0
            for i in range(1, m):
                x = ((P[:, i, 1] - P[:, i, 0]) * (P[:, i - 1, 1] - P[:, i - 1, 0])).sum(1) < 0
                P[x, i], N[x, i], twist = P[x, i][:, ::-1], N[x, i][:, ::-1], twist + int(x.sum())
            side = unit((np.cross(P[:, :-1, 1] - P[:, :-1, 0], P[:, 1:, 0] - P[:, :-1, 0]) + np.cross(P[:, 1:, 1] - P[:, :-1, 1], P[:, 1:, 0] - P[:, 1:, 1])).sum(1))
            skin = w8.N[w8.t.query(P.mean((1, 2)))[1]]
            wrong = (side * skin).sum(1) < -.3
            P[wrong], N[wrong] = P[wrong][:, :, ::-1], skin[wrong][:, None, None]
            print("strips that looked inwards:", int(wrong.sum()), "twisted:", twist, "of", len(k))
        root = np.repeat(w8.near(q["P"][k][:, 0].mean(1), unit(N[:, 0].mean(1)), 6)[:, None], m, 1)
        flow = w8.near(P.mean(2).reshape(-1, 3), unit(N.mean(2).reshape(-1, 3)), 6).reshape(len(k), m, -1)
        bend = tail[k][:, None, None] * np.linspace(0, 1, m)[None, :, None]          # long hair of the tail bends with the next joints
        D = np.repeat(root * (1 - bend) + flow * bend, 2, 1).reshape(-1, root.shape[-1])
        i = np.arange(len(k) * m * 2).reshape(len(k), m, 2)
        a, b, d, e = i[:, :-1, 0], i[:, :-1, 1], i[:, 1:, 1], i[:, 1:, 0]
        F = np.concatenate([np.stack([a, b, d], -1).reshape(-1, 3), np.stack([a, d, e], -1).reshape(-1, 3)])
        parts.append(dict(P=P.reshape(-1, 3), N=unit(N.reshape(-1, 3)), UV=UV.reshape(-1, 2), F=F, D=D))
    return joined(parts)


def small(level, L, z, w8):
    """Eyes, nose, mouth, claws, pads and whiskers: one small picture."""
    out = []
    for k, (_, box) in SMALL.items():
        if f"{k}.{level}.P" not in L or not len(L[f"{k}.{level}.F"]) or not SMALL[k][0][level]:
            continue
        P, F = L[f"{k}.{level}.P"].astype(float), L[f"{k}.{level}.F"]
        if k in LIFT:
            for s in (1, -1):
                I = z["iris.P"][z["iris.P"][:, 0] * s > 0].astype(float)
                f = unit(np.linalg.svd(I - I.mean(0), full_matrices=False)[2][2])
                P[P[:, 0] * s > 0] += f * np.sign(f[0] * s) * LIFT[k][level]
        if k == "iris":
            U = np.zeros((len(P), 2))
            for s in (1, -1):
                m, i = P[:, 0] * s > 0, z["iris.P"][:, 0] * s > 0
                I = z["iris.P"][i].astype(float)
                c = I.mean(0)
                r = np.linalg.norm(I - c, axis=1).max()
                f = unit(np.linalg.svd(I - c, full_matrices=False)[2][2])
                f = f * np.sign(f[0] * s)
                side = unit(np.cross([0, 1., 0], f))
                up = np.cross(f, side)
                v = (P[m] - c) / r
                U[m] = np.stack([.25 + .235 * v @ side, .25 - .235 * v @ up], 1)
        else:
            x = (P - P.min(0)) / np.maximum(np.ptp(P, 0), 1e-6)
            U = np.stack([box[0] + (box[2] - box[0]) * x[:, 2], box[1] + (box[3] - box[1]) * (1 - x[:, 1])], 1)
        N = normals(P, F)
        N = np.where(np.linalg.norm(N, axis=1, keepdims=True) < .5, unit(P - P.mean(0) + (0, 1e-4, 0)), N)          # a corner whose triangles have no size left
        if k in ("claw", "pad"):
            D = w8.near(P, None, 4)
            toes = [i for i, n in enumerate(w8.order) if "_toe_" in n or "foot" in n]          # a claw is hard: it goes with its foot alone
            T = np.zeros_like(D)
            T[:, toes] = D[:, toes]
            D = np.where(T.sum(1, keepdims=True) > .1, T, D)
        elif k in ("tongue", "lowliner") or k == "gum":
            low = P[:, 1] < np.median(P[:, 1]) if k == "gum" else np.ones(len(P), bool)
            D = np.where(low[:, None], w8.whole("jaw", len(P)), w8.whole("head", len(P))) if k != "lowliner" else w8.whole("head", len(P))
        else:
            D = w8.whole("head", len(P))
        out.append(dict(P=P, F=F, N=N, UV=U, D=D))
    if level < 2 and "hair.X" in z:                                      # whiskers: thin flat strips, seen from the side
        X = z["hair.X"].astype(float)
        X = X[np.argsort(-np.linalg.norm(X[:, -1] - X[:, 0], axis=1))][: 28 if level == 0 else 14]
        T = unit(X[:, -1] - X[:, 0])
        w = unit(np.cross(T, np.tile([1., 0, 0], (len(X), 1)) * np.sign(X[:, :1, 0])))
        r = np.array([1, .9, .75, .5, .1])[: X.shape[1]] * (.0011 if level == 0 else .0019)
        V = np.stack([X - w[:, None] * r[None, :, None], X + w[:, None] * r[None, :, None]], 2)
        n, m = len(X), X.shape[1]
        i = np.arange(n * m * 2).reshape(n, m, 2)
        a, b, d, e = i[:, :-1, 0], i[:, :-1, 1], i[:, 1:, 1], i[:, 1:, 0]
        F = np.concatenate([np.stack(q, -1).reshape(-1, 3) for q in ((a, b, d), (a, d, e), (b, a, d), (d, a, e))])
        N = np.repeat(unit(np.tile([1., .3, 0], (n, 1)) * np.sign(X[:, 0, :1] * [1, 1, 1]) * [1, 0, 1] + [0, .5, 0]), m * 2, 0)
        out.append(dict(P=V.reshape(-1, 3), F=F, N=N, UV=np.tile([.375, .875], (n * m * 2, 1)), D=w8.whole("head", n * m * 2)))
    return joined(out)


WARM = np.array([1.10, .97, .78])                                       # the red of the painted fox under the same sun: a little more of it than flat pictures give


def evened(a, cell=64, much=.55, all_of_it=False, share=1.):
    """The red of the coat under its strips: pale single hairs and dark clumps read as bald, dirty spots where few strips are left, and as scales where many are. Each spot goes most of the way to the red around it.
    Where white or black begins nothing changes. a: linear colours. all_of_it: a coat of one kind of hair (white): every place but the dark ones, `share` of the way, so that the cold tone of its depth stays."""
    h, w = a.shape[:2]
    box = lambda x: x.reshape(h // cell, cell, w // cell, cell, -1).mean((1, 3))
    big = lambda x: np.stack([np.asarray(Image.fromarray(x[..., i].astype("f4"), "F").resize((w, h), Image.BILINEAR)) for i in range(x.shape[-1])], -1)
    lum, ratio = a.mean(-1), a[..., 0] / np.maximum(a[..., 2], .002)
    there = (np.ptp(a, -1) > .004) | (lum > .5) | (lum < .04)            # not the empty ground between the pieces
    is_red = ((lum > .10) if all_of_it else (ratio > 2.6) & (lum > .015)) & there
    n, r, white = (np.maximum(box(x[..., None].astype("f4")), 1e-4) for x in (there, is_red, there & (lum > .4) & (ratio < 1.7)))
    on = np.clip((r / n - .5) / .2, 0, 1) * (share if all_of_it else np.clip(1.6 - 8 * white / n, 0, 1)) * (n > .15)
    M = np.where(r > .05, box(a * is_red[..., None]) / r, a[is_red].mean(0))
    M, on = big(M), big(on) * there[..., None]
    new = M * np.clip(lum[..., None] / np.maximum(M.mean(-1, keepdims=True), .002), .25, 3) ** (1 - much)
    return a + (new * (1 if all_of_it else WARM) - a) * on


def places(P, F, UV, n):
    """[row, column, 3]: which place of the skin every spot of its picture shows; NaN where none."""
    out = np.full((n, n, 3), np.nan, "f4")
    for t, uv in zip(P[F], UV.reshape(-1, 3, 2) * n - .5):
        lo, hi = np.floor(uv.min(0)).astype(int).clip(0, n - 1), np.ceil(uv.max(0)).astype(int).clip(0, n - 1)
        x, y = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1))
        (a, b), (c, d) = uv[1] - uv[0], uv[2] - uv[0]
        det = a * d - b * c
        if abs(det) < 1e-9:
            continue
        u, v = ((x - uv[0, 0]) * d - (y - uv[0, 1]) * c) / det, ((y - uv[0, 1]) * a - (x - uv[0, 0]) * b) / det
        on = (u > -.25) & (v > -.25) & (u + v < 1.25)
        out[y[on], x[on]] = t[0] + u[on][:, None] * (t[1] - t[0]) + v[on][:, None] * (t[2] - t[0])
    return out


def rimmed(a, z, dark=(.018, .014, .012), reach=.0065, wider=.0015, below=.11):
    """The dark lids are painted on the head's skin, and here and there a spot of them has the fur's colour: under white fur they look like splinters. Near the eyes the dark grows by `reach` (metres on the animal, not in the picture)
    and shrinks back by as much: what lay between dark and dark stays dark. Counting neighbours doesn't do, for behind the lid lies more skin with fur on it. wider: so much more lid all round. below: what is darker than this is lid."""
    h = a.shape[0]
    X = places(z["pelt.P"].astype(float), z["pelt.F"], z["pelt.UV"].astype(float), h)
    on = np.flatnonzero(~np.isnan(X[..., 0]))
    on = on[cKDTree(z["eye.P"]).query(X.reshape(-1, 3)[on])[0] < .06]
    P, C = X.reshape(-1, 3)[on], a.reshape(-1, 3)[on]
    was = C.mean(-1) < below
    i = np.flatnonzero(was)
    E = cKDTree(P[i]).query_pairs(.0032, output_type="ndarray")
    _, piece = connected_components(coo_matrix((np.ones(len(E)), (E[:, 0], E[:, 1])), shape=(len(i),) * 2), False)
    size = np.bincount(piece)
    lost = i[size[piece] < .10 * size.max()]          # dots that hang on nothing are fur
    fur = np.flatnonzero(~was & (cKDTree(P[was]).query(P)[0] > .006))
    a = a.copy()
    a.reshape(-1, 3)[on[lost]] = C[lost] = C[fur][cKDTree(P[fur]).query(P[lost], k=12)[1]].mean(1)
    was[lost] = False
    grown = cKDTree(P[was]).query(P)[0] < reach
    closed = was | (cKDTree(P[~grown]).query(P)[0] > reach)
    lid = 1 - ramp(cKDTree(P[closed]).query(P)[0], wider, wider + .0025)
    say("lids:", len(on), "spots of the head's picture near the eyes, dots gone", len(lost), "of", len(size), "pieces, dark", int(was.sum()), "->", int((lid > .5).sum()))
    b = a.reshape(-1, 3).copy()
    b[on] = C * (1 - lid[:, None]) + np.minimum(C, dark) * lid[:, None]
    full = np.zeros(h * h)          # the gaps between the pieces of the picture show at the pieces' edges: beside a lid they are lid too
    full[on] = lid
    away, (r, c) = distance_transform_edt(np.isnan(X[..., 0]), return_indices=True)
    gap = ((away > 0) & (away < 7)).ravel()
    near = (r * h + c).ravel()[gap]
    b[gap] = np.where(full[near, None] > .5, b[near], b[gap])
    return b.reshape(a.shape)


def brushed(a, P, F, UV, wide=.045):
    """The tail's skin takes the mean colour of the skin around it, over the seams of the picture: there the two sides were painted with other hairs, and under the strips one saw torn, straight-edged pieces."""
    h = a.shape[0]
    X = places(P, F, UV, h // 2)
    _, (r, c) = distance_transform_edt(np.isnan(X[..., 0]), return_indices=True)          # the empty ground takes the colour of the nearest piece: a coarse triangle that crosses a seam shows it
    big = lambda q, o: np.minimum(np.kron(q, np.ones((2, 2), int)) * 2 + np.tile(o, (h // 2, h // 2)), h - 1)
    a = a[big(r, np.array([[0, 0], [1, 1]])), big(c, np.array([[0, 1], [0, 1]]))]
    k = np.nan_to_num(np.interp(X[..., 2], (-1.35, -1.15), (1, 0)), nan=0)
    y, x = np.nonzero(k > 0)
    half = a.reshape(h // 2, 2, h // 2, 2, -1).mean((1, 3))
    some = np.random.default_rng(2).choice(len(y), min(60000, len(y)), replace=False)
    d, j = cKDTree(X[y[some], x[some]]).query(X[y, x], k=48, workers=4)
    w = np.exp(-(d / wide) ** 2 * 2)
    M = half.copy()
    M[y, x] = (half[y[some], x[some]][j] * w[..., None]).sum(1) / w.sum(1, keepdims=True)
    up = lambda q: np.stack([np.asarray(Image.fromarray(q[..., i].astype("f4"), "F").resize((h, h), Image.BILINEAR)) for i in range(q.shape[-1])], -1)
    k = up(k[..., None])
    M = up(M)
    return a * (1 - k) + M * (.82 + .18 * np.clip(a.mean(-1, keepdims=True) / np.maximum(M.mean(-1, keepdims=True), .002), .4, 1.6)) * k


def even_strips(col, al, keep=.28, tones=False):
    """Strips of hair: every column of the picture is one hair, and goes most of the way to its own colour from root to tip; where nothing is drawn too, so no dark seam shows. The root fades in slowly, hair by hair: no edge where a strip begins. tones: not only how light, also which colour a hair is may change from root to tip (white fur: cold below, ivory above)."""
    h, w = al.shape[:2]
    a = al.reshape(h, w)
    k = np.ones(5) / 5
    run = lambda x: np.convolve(np.pad(x, 2, mode="edge"), k, "valid")
    M = np.stack([run((col[..., i] * a ** 2).sum(0)) / np.maximum(run((a ** 2).sum(0)), 1e-3) for i in range(3)], -1)[None]
    light = M.mean(-1)
    broad = np.stack([np.convolve(np.pad(M[0, :, i], 40, mode="edge"), np.ones(81) / 81, "valid") for i in range(3)], -1)[None]          # nor is one strip much lighter than the next: that looked like patches
    like = np.clip(2 - np.abs(np.log(np.maximum(broad.mean(-1), 1e-4) / np.maximum(light, 1e-4))) / .35, 0, 1)
    M = M + (broad - M) * (.6 * like)[..., None]
    r = np.clip(col / np.maximum(M, 1e-3) if tones else col.mean(-1, keepdims=True) / np.maximum(M.mean(-1, keepdims=True), 1e-3), .2, 4) ** keep
    c = M * (1 + (r - 1) * np.clip((a[..., None] - .05) / .25, 0, 1))
    c = np.where(M[..., :1] / np.maximum(M[..., 2:], .002) > 2.6, c * WARM, c)
    rng = np.random.default_rng(11)
    begin = .07 + .24 * np.convolve(rng.random(w + 2), np.ones(3) / 3, "valid") ** 1.2
    t = (np.arange(h) / h)[:, None]
    f = np.clip((t - begin[None]) / .11, 0, 1)
    end = 1.0 - .34 * np.convolve(rng.random(w + 2), np.ones(3) / 3, "valid") ** 1.1          # nor one where it ends: every hair as long as it likes
    g = np.clip((end[None] - t) / .12, 0, 1)
    return c, (a * f * f * (3 - 2 * f) * g * g * (3 - 2 * g))[..., None]


def small_picture(iris, n=512, first=""):
    a, rough = np.zeros((n, n, 3), "f4"), np.full((n, n), .5, "f4")
    for k, (_, box) in SMALL.items():
        if box:
            s = tuple(slice(max(int((box[i] - .02) * n), 0), int((box[i + 2] + .02) * n)) for i in (1, 0))
            a[s], rough[s] = PAINT[k], ROUGH[k]
    y, x = np.mgrid[:n // 2, :n // 2] / n - .25 + .5 / n
    r, w = np.hypot(x, y) / .235, np.arctan2(y, x)
    # the film's own iris (draw.py): lighter round the pupil and below, fine rays, a dark rim
    c = np.array([.262, .104, .020]) + (np.array([.105, .038, .009]) - np.array([.262, .104, .020])) * np.clip((r - .42) / .43, 0, 1)[..., None]
    c = c * (.86 + .16 * np.sin(w * 31 + 2 * np.sin(w * 7)) * np.clip((r - .3) / .3, 0, 1))[..., None] * (1 + .45 * np.clip(y / .235, 0, 1))[..., None]
    a[:n // 2, :n // 2] = c * iris * (1 - .88 * np.clip((r - .80) / .13, 0, 1))[..., None]
    rough[:n // 2, :n // 2] = .08
    rng = np.random.default_rng(2)
    g = saddle.noise(n, n, 4, rng)          # the nose is grained like fine leather
    H = np.zeros((n, n))
    s = (slice(int(.50 * n), int(.75 * n)), slice(0, int(.25 * n)))
    H[s] = g[s]
    save(first + "eye_albedo.png", srgb(a))
    if first:
        return
    save("eye_normal.png", saddle.bump(H, .35))
    save("eye_orm.png", np.stack([np.ones((n, n)), rough, np.zeros((n, n))], -1))


# ------------------------------------------------------------------------------------------------------------------------- the files
def put_together(path, doc0, blob0, parts):
    doc = json.loads(json.dumps({k: doc0[k] for k in ("asset", "scene", "scenes", "nodes", "skins")}))
    a = doc0["accessors"][doc0["skins"][0]["inverseBindMatrices"]]
    v = doc0["bufferViews"][a["bufferView"]]
    blob = bytearray(blob0[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]])
    doc["bufferViews"], doc["accessors"] = [{"buffer": 0, "byteOffset": 0, "byteLength": len(blob)}], [{"bufferView": 0, "componentType": 5126, "count": a["count"], "type": "MAT4"}]
    doc["skins"][0]["inverseBindMatrices"] = 0
    doc["asset"]["generator"] = "art/fox/game.py"
    prims, doc["materials"] = [], []

    def put(x, kind, code, target, **more):
        while len(blob) % 4:
            blob.append(0)
        doc["bufferViews"].append({"buffer": 0, "byteOffset": len(blob), "byteLength": x.nbytes, "target": target})
        doc["accessors"].append({"bufferView": len(doc["bufferViews"]) - 1, "componentType": code, "count": len(x) if kind != "SCALAR" else x.size, "type": kind, **more})
        blob.extend(x.tobytes())
        return len(doc["accessors"]) - 1
    for name, p in parts.items():
        J, W = four(p["D"])
        P = p["P"].astype("<f4")
        assert np.isfinite(P).all() and np.isfinite(p["N"]).all() and np.isfinite(p["UV"]).all() and len(P) <= 65535, (name, len(P))
        assert (np.linalg.norm(p["N"], axis=1) > .5).all(), name
        at = {"POSITION": put(P, "VEC3", 5126, 34962, min=P.min(0).tolist(), max=P.max(0).tolist()), "NORMAL": put(unit(p["N"]).astype("<f4"), "VEC3", 5126, 34962), "TEXCOORD_0": put(p["UV"].astype("<f4"), "VEC2", 5126, 34962),
              "JOINTS_0": put(J, "VEC4", 5121, 34962), "WEIGHTS_0": put(W.astype("<u2"), "VEC4", 5123, 34962, normalized=True)}
        m = {"name": name, "pbrMetallicRoughness": {"metallicFactor": 0, "roughnessFactor": .6}}
        if name == "hair":
            m |= {"alphaMode": "MASK", "doubleSided": True}
        elif name in ("leather", "cloth"):
            m["doubleSided"] = True
        prims.append({"attributes": at, "indices": put(p["F"].astype("<u2").reshape(-1), "SCALAR", 5123, 34963), "material": len(doc["materials"]), "mode": 4})
        doc["materials"].append(m)
    doc["meshes"] = [{"name": "Fox", "primitives": prims}]
    doc["nodes"].append({"name": "Fox", "mesh": 0, "skin": 0})
    doc["scenes"][0]["nodes"] = [*doc["scenes"][0]["nodes"], len(doc["nodes"]) - 1]
    path.parent.mkdir(parents=True, exist_ok=True)
    glb.write(path, doc, bytes(blob))


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("light", type=Path)
    ap.add_argument("clay", type=Path, nargs="?")
    ap.add_argument("--coat", default="red")
    ap.add_argument("--no-pictures", action="store_true")
    o = ap.parse_args()
    z, dye = Light(np.load(o.light / "light.npz")), np.load(o.light / f"light.{o.coat}.npz")
    doc0, blob0 = glb.read(ROOT / "mounts/drafts/fox.glb")
    order = [doc0["nodes"][i]["name"] for i in doc0["skins"][0]["joints"]]
    red_one = o.coat == "red"
    w8 = Weights(o.clay, order) if red_one else None          # other coats are only pictures
    for a, b in ((np.concatenate([z["hide.P"], z["pelt.P"]]), w8.P),) if red_one else ():
        assert np.abs(a.max(0) - b.max(0)).max() < .35 and np.abs(a.min(0) - b.min(0)).max() < .35, ("the clay stands elsewhere", a.min(0), a.max(0), b.min(0), b.max(0))
    first = "" if red_one else o.coat + "_"
    if not o.no_pictures:
        for k, name in (("hide", "coat"), ("pelt", "face")):
            size = 2048
            a = sized(dye[k + ".tex"][..., :3].astype("f4"), size, size)
            if k == "hide":
                a = brushed(evened(a) if red_one else evened(a, much=.35, all_of_it=True, share=.6), z["hide.P"].astype(float), z["hide.F"], z["hide.UV"].astype(float))
            else:
                red = np.clip((a[..., :1] / np.maximum(a[..., 2:], .002) - 2.2) / 1.2, 0, 1) * (a.mean(-1, keepdims=True) > .03)
                a = a * (1 + (np.array([1.05, .94, .76]) - 1) * red)          # the face as warm as the coat beside it
                a = rimmed(a, z, below=.028 if red_one else .11)
            save(f"{first}{name}_albedo.png", srgb(a))
            if first:
                continue
            m = unit(sized(z[k + ".nrm"].astype("f4") * 2 - 1, size, size))
            save(f"{name}_normal.png", unit(m * [.6, -.6, 1] if k == "hide" else m * [1, -1, 1]) * .5 + .5)          # the green of a normal picture runs up, the rows run down
        t = dye["cards.tex"].astype("f4")
        h, w = 1024, 2048 if t.shape[1] > t.shape[0] else 1024
        al = sized(t[..., 3:], h, w)
        col = sized(t[..., :3], h, w)
        col, al = even_strips(col, al, tones=not red_one)
        save(first + "hair_albedo.png", np.concatenate([srgb(col), np.clip(al * 1.06, 0, 1)], -1))
        iris = np.asarray(dye["iris"], float).ravel()[:3] if "iris" in dye.files else 1
        if first:
            small_picture(iris, first=first)
            return say("the colours of", o.coat, "there", TEX)
        m = unit(sized(z["cards.nrm"].astype("f4") * 2 - 1, h, w))
        save("hair_normal.png", unit(m * [.5, -.5, 1]) * .5 + .5)
        small_picture(iris)
        for k, a in saddle.pictures().items():
            save(k + ".png", srgb(a) if k.endswith("albedo") else a)
        say("pictures there", TEX)
    assert red_one, "the models are the red coat's"
    want = {}
    for k, goals in SKIN.items():
        P, F, UV = z.was[k], z[k + ".F"], z[k + ".UV"]          # thinned as it was before the notch was filled (skins pressed flat on each other tear when thinned); the move comes after it
        # finer at eyes, mouth and paws; the head's skin: finer the nearer to the nose
        keep = np.clip(1 - (P[:, 1] - .12) / .25, 0, .8) if k == "hide" else np.clip((P[:, 2] - 1.35) / .6, 0, .75)
        if k == "pelt":
            F, UV = np.concatenate([F, z.folded[0]]), np.concatenate([UV, z.folded[1]])
        want[k] = (P, F, UV, keep, goals)
    for k, (goals, _) in SMALL.items():
        if k + ".P" in z.files:
            want[k] = (z[k + ".P"], z[k + ".F"], None, np.zeros(len(z[k + ".P"])), [max(g, 8) for g in goals])
    L = thinned(want)
    for k in SKIN:
        tree, step = cKDTree(z.was[k]), z[k + ".P"] - z.was[k]
        for level in range(4):
            P, F = L[f"{k}.{level}.P"].astype(float), L[f"{k}.{level}.F"]
            d, j = tree.query(P, k=4)
            w = 1 / (d + 1e-4) ** 2
            go = (step[j] * (w / w.sum(1, keepdims=True))[..., None]).sum(1)
            P = P + go
            L[f"{k}.{level}.P"] = P.astype("f4")
            if not level:          # the fold, pressed flat: its middle skin looks inwards
                back = (np.linalg.norm(go, axis=1)[F].max(1) > .012) & ((np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]) * (P[F].mean(1) * (1, 1, 0) - (0, 1.72, 0))).sum(1) < 0)
                L |= {f"{k}.0.F": F[~back], f"{k}.0.UV": L[f"{k}.0.UV"][~back]}
                say(k, "folded back at the finest level, gone:", int(back.sum()))
    L |= {"pelt.0" + v: z["pelt" + v] for v in (".P", ".F", ".UV")}          # the head is as it is at the finest level, without the fold behind the cheek
    say("levels made")
    groups = strips({k: z[k] for k in z.files if k.startswith("cards")})
    sunk = Sunk(groups, z.bare)
    fineN = {k: (cKDTree(z[k + ".P"]), z[k + ".N"].astype(float)) for k in SKIN}
    for level in range(4):
        parts = {}
        for k, name in (("hide", "coat"), ("pelt", "face")):
            P, F, UV = L[f"{k}.{level}.P"].astype(float), L[f"{k}.{level}.F"], L[f"{k}.{level}.UV"].astype(float)
            d, j = fineN[k][0].query(P, k=4)
            own = normals(P, F)
            N = unit((fineN[k][1][j] * (1 / (d + .001))[..., None]).sum(1))
            N = np.where(((N * own).sum(1) > .4)[:, None], N, own)
            Q = sunk(P, N, (.014 if k == "hide" else .009) * (1, .9, .35, 0)[level])
            if level > 1:                                                # under the saddle always: big triangles came up through the cloth
                under = saddle.covered(P)
                if level == 3:                                           # and every triangle that only reaches across: its corners lie outside
                    w = np.array([(i, j, 6 - i - j) for i in range(7) for j in range(7 - i)]) / 6
                    under[F[saddle.covered(np.einsum("sk,fkc->fsc", w, P[F]).reshape(-1, 3)).reshape(len(F), -1).any(1)].ravel()] = True
                Q = np.where(under[:, None], P - N * (.022, .052)[level - 2], Q)
            parts[name] = split(Q, F, UV, N, w8.near(P, N))
            if k == "pelt" and not level:
                parts[name] = joined([parts[name]] + [split(X, G, U, M, w8.near(X, M)) for X, G, U, M in z.inside])
        parts["hair"] = laid(level, groups, w8, saddle.covered)
        parts["eye"] = small(level, L, z, w8)
        for k, q in saddle.parts(z["hide.P"].astype(float), z["hide.F"], level).items():
            s = q.pop("seat")[:, None]
            parts[k] = q | {"D": (w8.near(q["P"], None, 8) * (1 - s) + w8.whole("seat", len(s)) * s).astype("f4")}
        put_together(MOD / ("fox.glb" if not level else f"fox_lod{level}.glb"), doc0, blob0, parts)
        say("level", level, {k: len(p["F"]) for k, p in parts.items()}, "together", sum(len(p["F"]) for p in parts.values()), "most corners", max(len(p["P"]) for p in parts.values()))


if __name__ == "__main__":
    main()
