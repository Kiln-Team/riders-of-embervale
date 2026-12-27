# SPDX-License-Identifier: MIT
"""The leopard's coat after the promo film: the same 875,000 strands as in game.py, but drawn as fur and not as shingles. The animal under it, its joints, tack and mouth are the finished files' own and stay.
It starts from the animal with its first coat (the part hair, levels as delivered on 12-23): git show f79afb5d:models/mounts/leopard/leopard.glb and its seven sisters, and the coat's pictures there. Its own work isn't what it reads.

  python3 art/leopard/pelt.py layers [how many] [size]        works in $LEOPARD_OUT/game and $PELT_OUT

layers  thin copies of the coat's skin, each a little farther out: every one shows only the strands that pass at its height, in their own colours (layer_1.png ... : colour and alpha)"""
import os
import sys
import time
from multiprocessing import get_context
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.spatial import cKDTree

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path[:0] = [str(HERE), str(ROOT / "art"), str(ROOT / "art/kit/film")]
from coat import DARK, SMOKE, Coat, ramp, unit  # noqa: E402
from fur import STEPS, Fur  # noqa: E402
from game import bleed, normals, raster, spread, srgb  # noqa: E402
from kit import glb  # noqa: E402

G = Path(os.environ.get("LEOPARD_OUT", "out/mounts/leopard")) / "game"
OUT = Path(os.environ.get("PELT_OUT", "out/mounts/leopard/fur"))
MODEL = ROOT / "models/mounts/leopard"
CORES = int(os.environ.get("CORES", len(os.sched_getaffinity(0))))
T0 = time.time()
WIND = (-.3, 0, float(os.environ.get("BLOWN", 6.)))                       # metres a second along her back, from the tail to the head: hair that lies back is lifted by it and looks full
DEEP = .50                                                                # how light the skin's own picture is where fur stands over it
THICK = np.array([.8, 1., .92, .62, .10])                                 # of a strand, along it (fur.py)


def say(*a):
    print(f"PELT {time.time() - T0:4.0f} s", *a, flush=True)


def parts_of(path):
    """A finished file's parts: P N UV F J W by name."""
    doc, blob = glb.read(path)
    out = {}
    for p in doc["meshes"][0]["primitives"]:
        a = {k: glb.numbers(doc, blob, i, k == "WEIGHTS_0") for k, i in p["attributes"].items()}
        out[doc["materials"][p["material"]]["name"]] = dict(P=a["POSITION"].astype(float), N=a["NORMAL"].astype(float), UV=a["TEXCOORD_0"].astype(float), J=a["JOINTS_0"].astype(int), W=a["WEIGHTS_0"].astype(float), F=glb.numbers(doc, blob, p["indices"]).reshape(-1, 3).astype(int))
    return out


def planned(c):
    """Where the marks of trunk, haunches and shoulders lie, after the promo's still: place on the skin, size, how much longer than wide, and whether it is a rosette (0; .5 on the hips, with a heavier rim, because it is seen from farther away) or a solid one (1). On back and flank few and large rosettes, a hand or two across, with quiet ground between them;
    on the spine itself two loose rows of small spots; on the thighs and shoulders big dark blots, some of them run together."""
    r, P, VN = np.random.default_rng(4), c.P, c.VN
    out = P - np.c_[np.zeros(len(P)), np.full(len(P), 1.20), P[:, 2]]
    outward = (unit(out) * VN).sum(1) > .25
    turn = np.arctan2(P[:, 0], P[:, 1] - 1.20)
    k = np.flatnonzero((c.body + c.tail > .5) & (P[:, 2] > -1.46) & outward & (c.bib < .35) & (c.low < .5))
    t = cKDTree(np.c_[.42 * turn[k], P[k, 2]])
    S, R, L, M = [], [], [], []
    for row, (at, step, lo, hi, long, solid) in enumerate(((.050, .205, .021, .031, 1.9, 1), (.270, .400, .112, .136, 1.2, 0), (.625, .400, .108, .132, 1.15, 0))):
        for side in (-1, 1):
            z = np.arange(.90 - step * ((row + (side > 0)) % 2) / 2, -1.40, -step)
            z = z + r.uniform(-.045, .045, len(z)) * (1 if row else .8)
            x = side * at + r.uniform(-.040, .040, len(z)) * (1 if row else .5)
            d, j = t.query(np.c_[x, z])
            j = k[j[d < .04]]
            S.append(j), R.append(r.uniform(lo, hi, len(j))), L.append(np.full(len(j), long)), M.append(np.full(len(j), solid))
    top = (P[:, 2] < -.48) & (VN[:, 1] > .32) & (P[:, 1] > .72)          # the top of the haunches, which the rider always sees: rosettes there too, no filled blots
    hip = c.scatter(top & (c.up + c.body > .5) & (c.tail < .3) & (P[:, 2] < -.52) & (abs(P[:, 0]) > .095), .245, 12)
    S, R, L, M = ([np.concatenate(v)] for v in (S, R, L, M))
    stay = (M[0] == 1) | (P[S[0], 2] > -.48)
    S, R, L, M = ([v[0][stay]] for v in (S, R, L, M))
    S0, R0 = S[0], R[0]
    Rh = r.uniform(.096, .120, len(hip))
    d, j = cKDTree(P[S0]).query(P[hip])
    ok = d > R0[j] + .75 * Rh
    S.append(hip[ok]), R.append(Rh[ok]), L.append(r.uniform(1.0, 1.25, ok.sum())), M.append(np.full(ok.sum(), .5))
    S0, R0 = np.concatenate(S), np.concatenate(R)
    e = c.scatter(~top & (c.up > .5) & (P[:, 1] > .66) & (abs(P[:, 0]) > .10) & (np.sign(P[:, 0]) * VN[:, 0] > .1) & (c.bib < .45), .150, 31)
    R1 = r.uniform(.047, .075, len(e))
    d, j = cKDTree(P[S0]).query(P[e])
    ok = d > R0[j] + .75 * R1
    say("on the hips", len(hip), "rosettes, left out", int((~ok).sum()), "blots")
    S.append(e[ok]), R.append(R1[ok]), L.append(r.uniform(1.0, 1.35, ok.sum())), M.append(np.ones(ok.sum()))
    return tuple(np.concatenate(v) for v in (S, R, L, M))


def along(c, X, N):
    """Places on the tail: how far from its root, how far round it (0 is above), its whole length."""
    i = [k for k, n in enumerate(c.names) if n.startswith("tail")]
    H = np.concatenate([c.head[i], c.tip[i[-1:]]])
    a, v = H[:-1], np.diff(H, axis=0)
    l2 = (v ** 2).sum(1)
    u = np.clip(((X[:, None] - a) * v).sum(-1) / l2, 0, 1)
    d = np.linalg.norm(X[:, None] - a - u[..., None] * v, axis=-1)
    j, k = d.argmin(1), np.arange(len(X))
    lens = np.sqrt(l2)
    t = unit(v[j])
    up = unit(np.array([0, 1., 0]) - t * t[:, 1:2])
    o = X - a[j] - u[k, j][:, None] * v[j]
    return np.r_[0, np.cumsum(lens)][j] + u[k, j] * lens[j], np.arctan2((o * np.cross(up, t)).sum(1), (o * up).sum(1)), lens.sum()


def crown(c):
    """The head's ground a breath smokier, so that it belongs to the body: forehead and cheeks, not the muzzle and the chin."""
    chin = ramp(-c.hd(c.P)[:, 1], .10, .18)
    return 1 - (np.clip(c.face, 0, 1) * (1 - ramp(c.P[:, 2], 1.92, 2.08)) * (1 - .8 * chin))[:, None] * (1 - np.array([.85, .832, .780]))


def marks():
    """Every strand's colour (marks.npz). The ground is the promo leopard's own: the colour of a pale hair of the film's that grew at that place, smokier and warmer on the back, on top of the tail, on shoulders and haunches. Legs, paws and
    neck have the film's marks as well; trunk, haunches, shoulders and tail have new ones, laid out for the rider, who sees her from behind and above. Face and ears keep their own finer drawing."""
    g, z = Groom(True), np.load(G / "film.npz", allow_pickle=True)
    f, c, rng = g.f, g.c, np.random.default_rng(9)
    ok = z["fur.stiff"] > .5
    R, N, C = z["fur.root"][ok], z["fur.n"][ok], z["fur.colour"][ok].astype(float)
    X, n, at = f.root.astype(float), f.n.astype(float), lambda m: m[g.near]
    pale = C.mean(1) > .24

    def taken(R, N, C, more):
        d, j = cKDTree(np.c_[R, .06 * N]).query(np.c_[X, .06 * n], k=8, workers=CORES)
        t = np.argmax(-(d / (d[:, :1] + .004)) ** 2 + rng.gumbel(size=d.shape) + more * (C[j].mean(-1) < .20), 1)
        return C[j[np.arange(len(j)), t]]
    ground, new = taken(R[pale], N[pale], C[pale], 0), taken(R, N, C, .6)
    new = np.where(new.mean(1, keepdims=True) < .20, .72 * new, new)
    wob = lambda s, a: a * (np.sin(X @ np.array([61., 23, 37]) * s + 1) + np.sin(X @ np.array([-29., 53, 41]) * s) + np.sin(X @ np.array([17., -47, 59]) * s + 2)) / 3  # noqa: E731
    body, up, tail, neck, bib = (at(getattr(c, k)) for k in ("body", "up", "tail", "neck", "bib"))
    s, phi, whole = along(c, X, n)
    above = np.where(tail > .5, np.cos(phi), n[:, 1])
    back = ramp(above + wob(.25, .30), .10, .80) * np.clip(body + .9 * up + tail + .5 * neck, 0, 1)
    flank = at(spread(np.clip(c.up + .30 * c.leg, 0, 1).astype(float), g.QF, 60)) * (1 - back)          # no edge towards legs and neck
    top = ramp(above + wob(.25, .22), .42, .90) * at(spread(np.clip(c.body + c.tail + .7 * c.up, 0, 1).astype(float), g.QF, 60))
    tint = (1 - back[:, None] * (1 - np.array([.89, .872, .820]))) * (1 - top[:, None] * (1 - np.array([.76, .742, .692]))) * (1 - flank[:, None] * (1 - np.array([.66, .644, .588])))
    ground = ground * (1 - (1 - tint) * (1 - bib)[:, None]) * (1 - bib[:, None] * (1 - np.array([1.05, .995, .89])))
    # trunk, haunches, shoulders
    S, Rs, L, mid = planned(c)
    dark, smoke, hips = (np.zeros(len(X), bool) for _ in range(3))
    dd, ii = cKDTree(c.P[S]).query(X, k=5, workers=CORES)
    r2 = np.random.default_rng(8)
    gaps, wide = r2.uniform(0, 6.28, len(S))[:, None] + np.array([0, 2.1, 4.2]) + r2.uniform(-.5, .5, (len(S), 3)), r2.uniform(.05, .36, (len(S), 3)) * np.where(mid == .5, .62, 1.)[:, None]          # where a rosette's rim is broken
    heavy = r2.uniform(0, 6.28, len(S))                                   # and where it is thickest
    for m in range(5):
        j = ii[:, m]
        v = X - c.P[S[j]]
        a, b = (v * c.way[S[j]]).sum(1), (v * np.cross(c.VN[S[j]], c.way[S[j]])).sum(1)
        rho = np.hypot(a / L[j], b) / Rs[j] + wob(.9, .20) + wob(2.2, .13) + rng.normal(0, .04, len(X))
        th = np.arctan2(b, a) + wob(2., .25)
        here = ((n * c.VN[S[j]]).sum(1) > .2) & (dd[:, m] < .22)
        broken = (abs((th[:, None] - gaps[j] + np.pi) % (2 * np.pi) - np.pi) < wide[j]).any(1)
        rim = (rho < 1) & (rho > np.where(mid[j] == .5, .47, .54) - .15 * np.cos(th - heavy[j])) & ~broken
        dark |= here & np.where(mid[j] == 1, rho < 1, rim)
        smoke |= here & (mid[j] < 1) & (rho < .92)
        hips |= here & (mid[j] == .5) & (rho < .92)
    trunk = rng.random(len(X)) < ramp(body + up, .35, .65)
    nape = (at(spread(c.neck.astype(float), g.QF, 40)) * (1 - bib) * ramp(above, -.35, .55))[:, None] * (new.mean(1, keepdims=True) > .22)
    new = new * (1 - nape * (1 - np.array([.84, .822, .765])))
    legs = at(spread(np.clip(c.leg + .7 * c.paw + .4 * c.neck, 0, 1).astype(float), g.QF, 30))[:, None] * (new.mean(1, keepdims=True) > .22)
    new = new * (1 - legs * (1 - np.array([.84, .822, .760])))          # as cream as the body
    dark &= rng.random(len(X)) < .97
    painted = np.where(dark[:, None], np.where((rng.random(len(X)) < .05)[:, None], SMOKE, DARK), np.where((smoke & (rng.random(len(X)) < .20))[:, None], 1.4 * SMOKE, ground * np.where(hips[:, None], (.68, .685, .695), np.where(smoke[:, None], (.76, .765, .775), 1.))))
    # the tail: ten or so ragged blotches on each side, those of the left shifted against those of the right; some meet over the top, wider toward the tip, which is dark
    r3, rings = np.random.default_rng(6), np.zeros(len(X), bool)
    for side in (-1, 1):
        p = .13 if side > 0 else .21
        while p < whole - .36:
            u = p / whole
            w, mid_, ext = r3.uniform(.050, .070) * (1 + .40 * u), side * r3.uniform(.72, 1.12), r3.uniform(.70, 1.10)
            tilt = side * r3.uniform(-.030, .045)
            q = np.hypot((s - p - tilt * (phi - mid_)) / w, ((phi - mid_ + np.pi) % (2 * np.pi) - np.pi) / ext) + wob(1.1, .22) + wob(2.6, .14) + rng.normal(0, .05, len(X))
            rings |= q < 1
            p += r3.uniform(.215, .345)
    rings &= rng.random(len(X)) < .98
    rings |= s > whole - .27 - .10 * ramp(abs(phi), 1.3, 2.5) + wob(1.1, .035) + rng.normal(0, .012, len(X))
    ring = np.where(rings[:, None], np.where((rng.random(len(X)) < .05)[:, None], SMOKE, DARK), ground)
    colour = np.where((rng.random(len(X)) < ramp(tail, .3, .7))[:, None], ring, np.where(trunk[:, None], painted, new))
    colour = np.where(((bib > .30) & (colour.mean(1) < .22) & (rng.random(len(X)) < ramp(bib, .25, .5)))[:, None], ground, colour)          # the bib has none
    own = (rng.random(len(X)) < np.maximum(ramp(at(c.face), .30, .60), ramp(at(c.ear), .2, .5))) | (f.stiff < .5)
    pale_ = f.colour.mean(1, keepdims=True) > .22
    colour = np.where(own[:, None], f.colour * np.where(pale_, at(crown(c)), 1), colour)
    say(len(S), "marks on the trunk;", "dark hairs:", {k: round(float((colour[m].mean(1) < .10).mean()), 3) for k, m in (("back", (n[:, 1] > .6) & (body > .6)), ("flank", (abs(n[:, 1]) < .35) & (body > .6)), ("haunch and shoulder", up > .6), ("tail", tail > .6), ("bib", bib > .6), ("legs", at(c.leg) > .6))})
    np.savez(OUT / "marks.npz", colour=colour.astype("f2"))


def coat():
    """The skin's own picture anew, with these colours: game.py's bake, on a copy of the groom."""
    import game
    q = dict(np.load(G / "coat.npz", allow_pickle=True))
    q["fur.colour"] = np.load(G / "marks.npz")["colour"].astype("f4")
    np.savez(OUT / "coat.npz", **q)
    np.savez(OUT / "levels.npz", **np.load(G / "levels.npz")), np.savez(OUT / "lift.npz", **np.load(G / "lift.npz"))
    game.G, game.TEX, game.CORES = OUT, OUT, CORES
    game.bake("coat")
    [(OUT / f"{k}.npz").unlink() for k in ("coat", "levels", "lift")]


class Groom:
    """Every strand as it lies on the standing animal, and what the skin says about each place."""

    def __init__(self, plain=False):
        q = self.q = np.load(G / "coat.npz", allow_pickle=True)
        self.f = Fur(q, 0.)
        if (G / "marks.npz").exists() and not plain:                                   # the promo's own marks and tones
            self.f.colour = np.load(G / "marks.npz")["colour"].astype("f4")
        I = np.tile(np.eye(4)[:3], (len(q["names"]), 1, 1))
        self.X, self.n = self.f.at(I)
        self.blown = self.f.at(I, .7, WIND)[0]                           # as the film's wind from behind lifts it
        self.c = Coat({k: q[k] for k in q.files}, only=True)
        self.near = cKDTree(self.c.P).query(self.f.root, workers=CORES)[1]
        full = (np.clip(np.maximum(self.c.bib, np.maximum(self.c.neck, self.c.cheek)), 0, 1)[self.near] * (1 - ramp(self.n[:, 1], -.1, .45)))[:, None, None]          # ruff and bib stand out farther
        self.blown = self.blown * (1 - full) + self.f.at(I, .7, 1.7 * np.array(WIND))[0] * full
        z = np.load(G / "lift.npz")
        self.Q, self.QF = z["Q"], z["F"]
        self.QN = normals(self.Q, self.QF)
        self.tQ = cKDTree(self.Q)
        say(len(self.X), "strands read")

    def hollow(self):
        """How light each place of the lifted skin is with the animal itself in the way: under the jaw, between the legs, behind the elbow."""
        r, F = np.random.default_rng(2), self.QF
        a = np.cross(self.Q[F[:, 1]] - self.Q[F[:, 0]], self.Q[F[:, 2]] - self.Q[F[:, 0]])
        area = np.linalg.norm(a, axis=1) / 2
        k = r.choice(len(F), 7000, p=area / area.sum())
        at, up, each = self.Q[F[k]].mean(1), unit(a[k]), area.sum() / len(k)
        d, j = cKDTree(at).query(self.Q, k=260, distance_upper_bound=.42, workers=CORES)
        far, j = ~np.isfinite(d), np.minimum(j, len(k) - 1)
        out = np.zeros(len(self.Q))
        for i in range(0, len(out), 20000):
            w = slice(i, i + 20000)
            v = at[j[w]] - self.Q[w][:, None]
            l = np.maximum(np.linalg.norm(v, axis=-1), .02)
            u = v / l[..., None]
            out[w] = (~far[w] * each * np.maximum((u * self.QN[w][:, None]).sum(-1), 0) * np.maximum(-(u * up[j[w]]).sum(-1), 0) / (np.pi * l ** 2 + each)).sum(1)
        return 1 - .62 * np.clip(spread(out, F, 12), 0, 1)

    def height(self, X=None):
        """How far the strands stand out over the lifted skin, for every place of it: as high as nine of ten go."""
        k = np.flatnonzero(self.f.stiff > .5)
        k = k[np.random.default_rng(1).random(len(k)) < .6]
        p, nk = (self.X if X is None else X)[k][:, 2:].reshape(-1, 3), np.repeat(self.n[k], 3, 0)
        at = self.tQ.query(p, workers=CORES)[1]
        h = ((p - self.Q[at]) * self.QN[at]).sum(1)
        ok = (nk * self.QN[at]).sum(1) > .2
        at, h = at[ok], h[ok]
        o = np.lexsort((h, at))
        at, h = at[o], h[o]
        count = np.bincount(at, minlength=len(self.Q))
        first = np.r_[0, np.cumsum(count)[:-1]]
        top = np.where(count > 3, h[np.minimum(first + (.94 * count).astype(int), len(h) - 1)], 0)
        return spread(np.maximum(top, 0), self.QF, 24)


def told(X, long, stiff):
    """Strands as rows of places, none farther from the next than 4 mm. -> places, ways, share along the strand, whose."""
    Y, D, H, W = [], [], [], []
    for lo, hi, m in ((0, .03, 7), (.03, .06, 14), (.06, .10, 24), (.10, 9, 38)):
        k = np.flatnonzero((long >= lo) & (long < hi) & (stiff > .3))
        t = (np.arange(m) + .5) / m
        i = np.clip(np.searchsorted(STEPS, t) - 1, 0, 3)
        w = ((t - STEPS[i]) / (STEPS[i + 1] - STEPS[i]))[None, :, None]
        Y.append((X[k][:, i] * (1 - w) + X[k][:, i + 1] * w).reshape(-1, 3).astype("f4"))
        D.append(unit(X[k][:, i + 1] - X[k][:, i]).reshape(-1, 3).astype("f4"))
        H.append(np.tile(t, len(k)).astype("f4")), W.append(np.repeat(k, m).astype("i4"))
    return np.concatenate(Y), np.concatenate(D), np.concatenate(H), np.concatenate(W)


def shine(t):
    """A strand is dark at its root and light from its middle on, as in the film."""
    return .58 + .48 * ramp(t, 0, .60)


def one_piece(i):
    """Which strands pass at these texels of a layer: colour, alpha."""
    A, M, reach = S["A"][i], S["M"][i], S["reach"][i]
    d, j = S["tree"].query(A, k=16, distance_upper_bound=.012)
    gone = ~np.isfinite(d)
    j = np.where(gone, 0, j)
    v = S["Y"][j] - A[:, None]
    high = (v * M[:, None]).sum(-1)
    side = v - M[:, None] * high[..., None]
    D = S["D"][j]
    D = unit(D - M[:, None] * (D * M[:, None]).sum(-1, keepdims=True))
    along = (side * D).sum(-1)
    off = np.linalg.norm(side - D * along[..., None], axis=-1)
    w = S["W"][j]
    r = S["wide"][w] * .5 * np.interp(S["H"][j], STEPS, THICK) * S["bold"]
    tx = S["tx"]
    a = np.clip((r + tx / 2 - off) / np.minimum(tx, 2 * r + 1e-5), 0, 1) * np.minimum(2 * r / tx, 1)
    a = a * (1 - ramp(np.abs(along), .0030, .0052)) * (1 - ramp(np.abs(high) - reach[:, None], 0, .0012)) * ~gone
    k = (a + 1e-4 * np.exp(-off / .003)) * np.exp(np.clip(high, -.01, .01) / .004) * ~gone
    C = (S["colour"][w] * (shine(S["H"][j]) * k)[..., None]).sum(1) / np.maximum(k.sum(1), 1e-12)[:, None]
    return i.start, C.astype("f4"), (1 - np.prod(1 - .999 * a, 1) ** .7).astype("f4"), k.sum(1) > 1e-9


def layers(many=1, size=2048, level=0):
    """The coat's layers, and one over the face (short hair, never near the eyes, the nose and the lips); how dark the skin itself is under them goes with the skin's corners (coat.C, face.C)."""
    g = Groom()
    import saddle
    c, high, dim = g.c, g.height(), g.hollow()
    say("light in the hollows:", np.percentile(dim, (1, 10, 50)).round(2))
    old, out = parts_of(MODEL / f"leopard{f'_lod{level}' if level else ''}.glb"), {}
    front = ramp(c.eyed(c.P), c.er * 1.25, c.er * 1.8) * (1 - c.nose) * ramp(cKDTree(c.lips).query(c.P)[0], .006, .016) * (1 - ramp(c.ear, .5, .9))
    for part, n, sheet in (("coat", many, size), ("face", 1, size // 2)):
        free = 1 - np.clip(c.nose + c.ear, 0, 1) if part == "coat" else front
        body = np.flatnonzero(c.face[g.near] < .7) if part == "coat" else np.flatnonzero((c.face[g.near] > .15) & (g.f.stiff > .5))
        one_skin(g, part, old[part], n, sheet, free, high, body, saddle.covered, out, dim)
    np.savez(OUT / "layers.npz", **out)


def skin_of(level):
    """The skin of a farther level: coat and face as coarse.py made them."""
    z = np.load(G / "skins.npz")
    return {p: {k: z[f"{level}.{p}.{k}"] for k in ("P", "N", "UV", "J", "W", "F")} for p in ("coat", "face")}


def far():
    """The coarser levels' share of the coat: one layer on the second, the same picture; how light the skin is on all (layers_lod1.npz ...)."""
    import saddle
    near, z = parts_of(MODEL / "leopard.glb"), np.load(OUT / "layers.npz")
    for level in (1, 2, 3):
        old, out = skin_of(level), {}
        for part in ("coat", "face"):
            m = old[part]
            d, j = cKDTree(near[part]["P"]).query(m["P"], k=3)
            w = 1 / (d + .002)
            w /= w.sum(1, keepdims=True)
            on = lambda a: (a[j] * w[..., None]).sum(1)  # noqa: E731
            name = max((k[:-2] for k in z.files if k.startswith("layer") and k.endswith(".P") and ("face" in k) == (part == "face")), key=str)
            c, dim, tint = on(z[f"{part}.C"].astype(float)), on(z[f"{part}.dim"][:, None].astype(float)), on(z[f"{part}.tint"].astype(float))
            lit = np.repeat(sunny(m["N"][:, 1] * (m["P"][:, 2] > -1.25))[:, None], 3, 1) if part == "coat" else 1
            out[f"{part}.C"] = c if level == 1 else np.where(c < .985 * dim * tint, FAR * lit, 1.) * dim * tint
            if level == 1 and part == "coat":
                H = np.linalg.norm(on(z[f"{name}.P"].astype(float) - near[part]["P"]), axis=1)
                hid = saddle.covered(m["P"])[m["F"]].all(1)
                n = unit(on(z[f"{name}.N"].astype(float)))
                keep = H[m["F"]].max(1) > .001
                out |= {f"{name}.{a}": v for a, v in dict(P=m["P"] + n * H[:, None], N=n, UV=m["UV"], J=m["J"], W=m["W"], F=m["F"][keep & ~hid], back=m["F"][keep & hid]).items()}
        np.savez(OUT / f"layers_lod{level}.npz", **out)


def one_skin(g, part, m, many, size, free, high, body, covered, out, dim):
    global S
    P, F, UV, J, W = (m[k] for k in ("P", "F", "UV", "J", "W"))
    d, j = g.tQ.query(P, k=6, workers=CORES)
    w = 1 / (d + .002)
    w /= w.sum(1, keepdims=True)
    N = unit((g.QN[j] * w[..., None]).sum(1))
    H = (high[j] * w).sum(1)
    free = (free[j] * w).sum(1)
    H = np.clip(H, .0025, .040) * free
    hid = covered(P)
    say(part, "strands over the skin, mm:", (np.percentile(H, (5, 25, 50, 75, 95)) * 1000).round(1), "; under the tack", round(float(hid.mean()), 3))
    keep = H[F].max(1) > .001
    own, sh = raster(UV[F[keep]], size)
    yy, xx = np.nonzero(own >= 0)
    t, s = own[yy, xx], sh[yy, xx]
    T, b = F[keep][t], np.c_[1 - s.sum(1), s][..., None]
    dim, soft = (dim[j] * w).sum(1), (g.c.bib[j] * w).sum(1)
    sun = ((dim * sunny(N[:, 1] * (1 - (g.c.tail[j] * w).sum(1))))[T] * b[..., 0]).sum(1)
    A0, M, HH = (P[T] * b).sum(1), unit((N[T] * b).sum(1)), (H[T] * b[..., 0]).sum(1)
    area = np.linalg.norm(np.cross(P[F[keep][:, 1]] - P[F[keep][:, 0]], P[F[keep][:, 2]] - P[F[keep][:, 0]]), axis=1).sum() / 2
    tx = float(np.sqrt(area / len(t)))
    say(int(keep.sum()), "triangles a layer,", len(t), "texels of", round(1000 * tx, 2), "mm")
    Y, D, Ht, Wh = told(g.X[body], g.f.long[body], g.f.stiff[body])
    S = dict(Y=Y, D=D, H=Ht, W=Wh, wide=g.f.wide[body], colour=g.f.colour[body], tx=tx, bold=.85, M=M.astype("f4"))
    S["tree"] = cKDTree(Y, leafsize=24, balanced_tree=False, compact_nodes=False)
    say(len(Y), "places on", len(body), "strands")
    share = np.linspace(.30, .85, many) if many > 1 else np.array([.80 if part == "coat" else .55])
    clear = np.ones((size, size), "f4")
    tones = np.linspace(.70, .92, many) if many > 1 else np.array([.90 if part == "coat" else 1.])
    for k in range(many):
        S["A"], S["reach"] = (A0 + M * (HH * share[k])[:, None]).astype("f4"), (.30 * HH + .0004).astype("f4")
        C, a, got = np.zeros((len(t), 3), "f4"), np.zeros(len(t), "f4"), np.zeros(len(t), bool)
        with get_context("fork").Pool(CORES) as pool:
            for i, *r in pool.imap_unordered(one_piece, [slice(i, i + 60000) for i in range(0, len(t), 60000)]):
                C[i:i + len(r[0])], a[i:i + len(r[0])], got[i:i + len(r[0])] = r
        im, al, have = np.zeros((size, size, 3), "f4"), np.zeros((size, size), "f4"), np.zeros((size, size), bool)
        C *= tones[k] * sun[:, None]                                                     # what lies deeper gets less light
        im[yy, xx], al[yy, xx], have[yy, xx] = C, a * ramp(HH, .0004, .0012), got
        clear *= 1 - al
        im = bleed(im, have, 24)
        name = f"layer_{k + 1}" if part == "coat" else "layer_face"
        Image.fromarray((np.clip(np.concatenate([srgb(im), al[..., None]], -1), 0, 1) * 255 + .5).astype("u1")).save(OUT / f"{name}.png")
        out |= {f"{name}.{a_}": v for a_, v in (("P", P + N * (H * share[k])[:, None]), ("N", N), ("UV", UV), ("J", J), ("W", W), ("F", F[keep & ~hid[F].all(1)]), ("back", F[keep & hid[F].all(1)]))}
        say(name, "covers", round(float(a.mean()), 3), "mean colour", (C * a[:, None]).sum(0) / a.sum())
    r, U = max(size // 170, 3), np.clip((UV * size).astype(int), 0, size - 1)
    on, over = np.zeros((size, size), "f4"), np.zeros((size, size), "f4")
    on[yy, xx], over[yy, xx] = 1, 1 - clear[yy, xx]
    box = lambda a: np.pad(a, ((r + 1, r), (r + 1, r))).cumsum(0).cumsum(1)  # noqa: E731
    mean = lambda a: (lambda b: b[2 * r + 1:, 2 * r + 1:] - b[:-2 * r - 1, 2 * r + 1:] - b[2 * r + 1:, :-2 * r - 1] + b[:-2 * r - 1, :-2 * r - 1])(box(a.astype(float)))  # noqa: E731
    seen = (mean(over) / np.maximum(mean(on), 1))[U[:, 1], U[:, 0]]
    seen = spread(seen, F, 3)
    out[f"{part}.C"] = np.repeat((dim * (1 - (1 - (DEEP + .30 * soft if part == "coat" else .72)) * ramp(seen, .30, .75) * ramp(H, .0005, .0025)))[:, None], 3, 1).astype("f4")
    tint = (crown(g.c)[j] * w[..., None]).sum(1) if part == "face" else np.ones((len(P), 3))          # the face's picture stays as it is; its corners bring the smoke
    out[f"{part}.C"] = (out[f"{part}.C"] * tint).astype("f4")
    out[f"{part}.dim"] = dim.astype("f4")
    out[f"{part}.tint"] = tint.astype("f4")
    say(part, "its own skin's light under them", np.percentile(out[f"{part}.C"][:, 0], (5, 50, 95)).round(2))


# ------------------------------------------------------------------------------------------------------------------------- strips of hair
COLS, ROWS = 16, 4                                                        # of the strips' picture; every other row hangs upside down, so that thin ends meet thin ends and roots roots
DENSE, WISPY, MIXED, SHORT = range(0, 22), range(22, 38), range(38, 56), range(56, 64)
EVEN = .85                                                                # how light the picture is on average: the corners' colours make up for it
#        the part of the body: how far the strips stand from each other, how wide they are (share of that)
GAPS = dict(body=(.0245, 1.12), neck=(.0165, 1.20), bib=(.0150, 1.25), cheek=(.0135, 1.20), limb=(.0180, 1.08), paw=(.0190, 1.0), tail=(.0150, 1.25), ear=(.0100, .95), belly=(.0165, 1.25))


def picture(size=2048, SS=2):
    """pelt_albedo.png: grey strands of many lengths, thin at their ends, none reaching the edge of its field; the colour comes from the corners of the model. pelt_normal.png, pelt_orm.png."""
    rng = np.random.default_rng(12)
    w, h = size * SS // COLS, size * SS // ROWS
    val, al, lean = np.full((h * ROWS, w * COLS), EVEN, "f4"), np.zeros((h * ROWS, w * COLS), "f4"), np.zeros((h * ROWS, w * COLS), "f4")
    t = np.linspace(0, 1, h * 2)
    for v in range(COLS * ROWS):
        count, locks, dark, wide = (44, 4, 0, (2.1, 3.6)) if v in DENSE else (20, 3, 0, (2.0, 3.4)) if v in WISPY else (44, 4, (.36, .58, .80)[(v - 38) // 6], (2.1, 3.6)) if v in MIXED else (52, 7, 0, (2.6, 4.0))
        x0, y0 = (v % COLS) * w, (v // COLS) * h
        mid, ends = np.sort(rng.uniform(.20, .80, locks)), rng.uniform(.74, .97, locks)
        mid = .5 * mid + .5 * np.linspace(.22, .78, locks)
        for k in range(count):
            r = float(np.clip(rng.normal(.5, .20), .10, .90))
            b = int(np.argmin(np.abs(mid - r) + rng.normal(0, .05, locks)))
            ln = float(np.clip(ends[b] * (1 - .45 * (2 * abs(r - .5)) ** 1.7) * (.45 + .55 * rng.random() ** .7), .25, .975))
            x = r + (mid[b] - r) * (.62 if v not in SHORT else .30) * t ** 1.5 + .018 * np.sin(rng.uniform(0, 6.28) + t * 4.5) * t + rng.normal(0, .030) * t ** 1.3
            thick = SS * rng.uniform(*wide) * (1 - .82 * t ** 1.8) * (.75 + .25 * ramp(t, 0, .15))
            px, py = x.clip(.03, .97) * (w - 1), t * ln * (h - 1)
            v0 = rng.uniform(.10, .17) if dark and rng.random() < dark else rng.uniform(.80, 1.0)
            tone = v0 * (.88 + .12 * k / count)
            m0 = ramp(t * ln, rng.uniform(.0, .06), rng.uniform(.10, .20))
            for o in range(-int(np.ceil(thick.max() / 2)) - 1, int(np.ceil(thick.max() / 2)) + 2):
                at = np.floor(px) + o
                d = at + .5 - px
                cover = np.clip(thick / 2 + .5 - np.abs(d), 0, 1) * np.minimum(thick, 1) * m0
                m = (cover > .01) & (at >= 0) & (at < w)
                X_, Y_, a = at[m].astype(int) + x0, py[m].astype(int), cover[m]
                Y_ = y0 + (Y_ if v // COLS % 2 == 0 else h - 1 - Y_)
                a0 = al[Y_, X_]
                k0 = a / np.maximum(a + a0 * (1 - a), 1e-6)
                val[Y_, X_] = val[Y_, X_] * (1 - k0) + tone * k0
                lean[Y_, X_] = lean[Y_, X_] * (1 - k0) + np.clip(d[m] / np.maximum(thick[m] / 2, .5), -1, 1) * k0
                al[Y_, X_] = np.maximum(a0, a)
    have = al > .02
    val, lean = bleed(val[..., None], have, 60)[..., 0], bleed(lean[..., None], have, 10)[..., 0]
    small = lambda a: a.reshape(size, SS, size, SS).mean((1, 3))  # noqa: E731
    val, al, lean = small(val), small(al), small(lean)
    im = lambda a: Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype("u1"))  # noqa: E731
    im(np.concatenate([srgb(np.repeat(val[..., None], 3, 2)), al[..., None]], -1)).save(OUT / "pelt_albedo.png")
    im(unit(np.stack([lean * .9, 0 * lean, np.ones_like(lean)], -1)) * .5 + .5).save(OUT / "pelt_normal.png")
    im(np.broadcast_to(np.array([1., .80, 0.]), (64, 64, 3))).save(OUT / "pelt_orm.png")
    say("strips painted: covers", [round(float(np.mean([al[r * size // 4:(r + 1) * size // 4, c * size // 16:(c + 1) * size // 16].mean() for r, c in (divmod(v, 16) for v in k)])), 2) for k in (DENSE, WISPY, MIXED, SHORT)])


def apart(P, gap, first):
    """Of places P those that stand at least `gap` apart, the ones with the highest `first` before the others."""
    free, took = np.ones(len(P), bool), np.zeros(len(P), bool)
    for _ in range(14):
        k = np.flatnonzero(free)
        if not len(k):
            break
        if len(k) == 1:
            took[k] = True
            break
        d, j = cKDTree(P[k]).query(P[k], k=min(40, len(k)), distance_upper_bound=float(gap.max()), workers=CORES)
        near = np.isfinite(d) & (d < np.minimum(gap[k][:, None], np.where(np.isfinite(d), gap[k][np.minimum(j, len(k) - 1)], 0)))
        j = np.minimum(j, len(k) - 1)
        best = (np.where(near, first[k][j], -1).max(1) <= first[k])
        took[k[best]] = True
        gone = np.zeros(len(k), bool)
        gone[j[best][near[best]]] = True
        free[k[gone | best]] = False
    return np.flatnonzero(took)


def crease(g, rng, high, each=.018):
    """The fold between belly and thigh closes over its own hair (fold.py), and a stretched leg draws it out bare: short strips that lie on the skin there and go with it, corner by corner. The same where the skin closes over the hair elsewhere (elbows)."""
    import fold
    m = parts_of(MODEL / "leopard.glb")["coat"]
    P, N, F = m["P"], m["N"], m["F"]
    mid = P[F].mean(1)
    far = (((mid * np.array([1, 1, 1]) - np.array(fold.WHERE[0]) * np.c_[np.sign(mid[:, 0]), np.ones((len(mid), 2))]) / np.array(fold.WHERE[1])) ** 2).sum(1)
    area = np.linalg.norm(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), axis=1) / 2
    c, near = g.c, cKDTree(g.Q).query(mid, workers=CORES)[1]
    under = (high[near] < .005) & (np.maximum(np.maximum(c.nose, c.ear), np.maximum(np.maximum(c.paw, c.leg), c.face))[near] < .2) & (c.long[near] > .045)
    say("flat hair on cm2:", round(1e4 * area[far < 1].sum()), "in the fold,", round(1e4 * area[under & (far >= 1)].sum()), "elsewhere, round", (mid[under & (far >= 1)] * np.array([1, 1, 1])).mean(0).round(2) if (under & (far >= 1)).any() else "")
    area = area * (under | (far < 1))
    t = rng.choice(len(F), int(area.sum() / each ** 2), p=area / area.sum())
    b = rng.dirichlet((1, 1, 1), len(t))[..., None]
    at, up = (P[F[t]] * b).sum(1), unit((N[F[t]] * b).sum(1))
    f = g.f
    d, j = cKDTree(f.root).query(at, k=24, workers=CORES)
    way = unit((g.X[j][:, :, 3] - g.X[j][:, :, 0]).mean(1))
    way = unit(way - up * (way * up).sum(1, keepdims=True))
    long, r = rng.uniform(.045, .075, len(t)), np.r_[0, STEPS[1:]]
    C = at[:, None] + way[:, None] * (long[:, None] * r)[..., None]
    e, i = cKDTree(P).query(C.reshape(-1, 3), k=3)
    w = 1 / (e + .002)
    w /= w.sum(1, keepdims=True)
    S, SN = (P[i] * w[..., None]).sum(1), unit((N[i] * w[..., None]).sum(1))          # down onto the skin
    C = (C.reshape(-1, 3) + SN * ((S - C.reshape(-1, 3)) * SN).sum(1, keepdims=True)).reshape(C.shape)
    light = f.colour[j].mean(-1)
    dark = (light[:, :12] < .20).mean(1) > .5
    pick = (light < .20) == dark[:, None]
    col = np.where(pick[..., None], f.colour[j], 0).sum(1) / np.maximum(pick.sum(1), 1)[:, None]
    k = len(t)
    return dict(C=C, n=up, long=long, wide=rng.uniform(.018, .026, k), col=np.repeat(col[:, None], 2, 1), end=np.repeat(col[:, None], 2, 1), kind=rng.integers(0, 22, k), tier=rng.uniform(.4, 1, k), region=np.full(k, 7), roll=rng.normal(0, .12, k), out=np.zeros(k, bool), lock=1 - .2 * rng.random(k), fold=np.ones(k, bool))


def strips(scale=100):
    """Which strands lead a strip, its shape in five places, its two colours, its field of the picture -> strips.npz. scale: percent of the distance between them."""
    g = Groom()
    c, f, X, n, rng, high = g.c, g.f, g.blown, g.n, np.random.default_rng(5), g.height(g.blown)
    chin = ramp(-c.hd(c.P)[:, 1], .13, .20) * c.face * ramp(c.hd(c.P)[:, 2], .15, .3)          # under the jaw
    at = lambda m: m[g.near]  # noqa: E731
    face = at(c.face)
    region = np.select([at(c.ear) > .5, face > .5, at(c.tail) > .5, at(c.paw) > .5, at(c.leg) > .5, at(c.bib) > .4, at(c.neck) > .5, at(c.low) > .35], range(8), 8)
    order = ("ear", "cheek", "tail", "paw", "limb", "bib", "neck", "belly", "body")
    gap, wide = (np.array([GAPS[k][i] for k in order])[region] for i in (0, 1))
    gap = gap * scale / 100
    ok = (f.stiff > .5) & np.where(region == 1, ((at(c.cheek) > .12) | (at(chin) > .25) | (f.long > .017)) & (c.eyed(f.root) > 2.2 * c.er), np.where(region == 0, f.long > .015, f.long > .022)) & (at(c.nose.astype(float)) < .1)
    k = np.flatnonzero(ok)
    k = k[rng.random(len(k)) < np.clip(9. / (gap[k] ** 2 * 60000), .02, 1)]
    k = k[apart(f.root[k].astype(float), gap[k], rng.random(len(k)) + .5 * ramp(f.long[k] / np.maximum(at(c.long)[k], 1e-3), .8, 1.2))]
    say("strips:", len(k), {o: int((region[k] == i).sum()) for i, o in enumerate(order)})
    # where no strip passes, one more: the strand whose middle comes nearest
    can = np.flatnonzero((f.stiff > .5) & (f.long > .012) & (c.eyed(f.root) > 1.7 * c.er) & (at(c.nose.astype(float)) < .1) & ((face < .5) | (at(c.cheek) > .08) | (at(chin) > .08) | (f.long > .017)))
    tc, want = cKDTree(X[can][:, 2]), np.flatnonzero(high > .007)
    for turn in range(3):
        L = X[k]
        d = cKDTree(np.concatenate([L[:, 1], L[:, 2], L[:, 3], .5 * (L[:, 1] + L[:, 2]), .5 * (L[:, 2] + L[:, 3])])).query(g.Q[want], workers=CORES)[0]
        bald = want[d > .0140]
        e, j = tc.query(g.Q[bald], workers=CORES)
        new = np.unique(can[j[e < .016]])
        new = np.setdiff1d(new, k)
        if not len(new):
            break
        new = new[apart(X[new][:, 2].astype(float), np.full(len(new), .017), rng.random(len(new)) + 2 * f.long[new])]
        k = np.r_[k, new]
        say("bare places", len(bald), "of", len(want), "more strips", len(new), {o: int((region[new] == i).sum()) for i, o in enumerate(order)})
    # shape: the middle of the dozen strands around it
    tree = cKDTree(f.root)
    j = tree.query(f.root[k], k=14, workers=CORES)[1]
    same = ((n[j] * n[k][:, None]).sum(-1) > .5) & (region[j] == region[k][:, None])
    w = (same * np.exp(-((f.long[j] / f.long[k][:, None] - 1) / .35) ** 2))[..., None, None]
    C = X[k][:, :1] + .35 * (X[k] - X[k][:, :1]) + .65 * ((X[j] - X[j][:, :, :1]) * w).sum(1) / np.maximum(w.sum(1), 1e-9)
    # the bib hangs down and back, and is longer; then every strip leans to the middle of its lock
    b = (at(c.bib) * (1 - ramp(face, .2, .6)))[k][:, None, None]
    down = np.array([0, -.80, -.42]) + .10 * n[k]
    down = unit(down - n[k] * np.minimum((down * n[k]).sum(1, keepdims=True), 0))
    t = np.r_[0, STEPS[1:]][None, :, None]
    ln = np.linalg.norm(C[:, 4] - C[:, 0], axis=1)[:, None, None]
    C = C[:, :1] + (1 + .28 * b) * ((1 - .55 * b) * (C - C[:, :1]) + .55 * b * ln * t * down[:, None])
    apart_, strong = (np.array(v)[region[k]] for v in ((.03, .046, .052, .03, .045, .078, .070, .070, .056), (0, .32, .26, .1, .20, .52, .42, .42, .28)))
    lead = apart(C[:, 0].astype(float), apart_, rng.random(len(k)))
    d, j = cKDTree(C[lead][:, 0]).query(C[:, 0], workers=CORES)
    j = lead[j]
    near = (d < 1.3 * apart_) & (region[k][j] == region[k]) & ((n[k] * n[k][j]).sum(1) > .5)
    pull = (near * strong * rng.uniform(.6, 1.25, len(k)))[:, None, None] * t ** 1.2
    C = C + pull * ((C[j] - C[j][:, :1]) + C[j][:, :1] - C)
    lock = rng.uniform(.80, 1.06, len(k))[j]
    say("locks:", len(lead))
    # its two colours: of hairs that grow under its left and under its right half; a few of them, not all, so that the edge of a spot stays ragged
    way = unit(C[:, 4] - C[:, 0])
    side = unit(np.cross(n[k], way))
    W_ = gap[k] * wide[k] * rng.uniform(.85, 1.25, len(k))

    def taste(P0):
        j = tree.query(P0, k=60, workers=CORES)[1]
        v = f.root[j] - P0[:, None]
        l, a = (v * side[:, None]).sum(-1), (v * way[:, None]).sum(-1)
        light = f.colour[j].mean(-1)
        dark = light < .20
        col, share = np.zeros((len(k), 2, 3), "f4"), np.zeros((len(k), 2))
        for s, sg in enumerate((-1, 1)):
            q = -((l - sg * W_[:, None] * .27) / (W_[:, None] * .30)) ** 2 / 2 - (a / .010) ** 2 / 2 + 1.0 * rng.gumbel(size=l.shape)
            t = np.argsort(-q, 1)[:, :9]
            d = np.take_along_axis(dark, t, 1)
            share[:, s] = d.mean(1) ** .75
            cc = f.colour[j[np.arange(len(k))[:, None], t]]
            m = d.mean(1) > .36
            pick = np.where((d == m[:, None])[..., None], cc, 0)             # what most of them are, not a grey between
            col[:, s] = pick.sum(1) / np.maximum((d == m[:, None]).sum(1), 1)[:, None]
        return j, light, dark, col, share
    j, light, dark, col, share = taste(f.root[k])
    p = share.mean(1)
    mixed = (p > .13) & (p < .84) & ((share > .5).all(1) == (share > .5).any(1))
    lightest = np.where(dark[..., None], 0, f.colour[j]).sum(1) / np.maximum((~dark).sum(1), 1)[:, None]
    col = np.where(mixed[:, None, None], lightest[:, None], col)
    u = rng.random(len(k))                                                # low ones and high ones
    kind = np.where(mixed, 38 + 6 * np.clip(((p - .13) / .71 * 3).astype(int), 0, 2) + rng.integers(0, 6, len(k)), np.where(np.isin(region[k], (0, 3)), rng.integers(56, 64, len(k)), np.where(u > .62, rng.integers(22, 38, len(k)), rng.integers(0, 22, len(k)))))
    # a long strip that grows beside a mark lies across it: the ends of two in three have the colour of the hairs that end there too, the others keep their own, and the edge stays ragged
    reach = np.clip(np.linalg.norm(C[:, 4] - C[:, 0], axis=1) - .05, 0, .07)
    over = (reach > .012) & ~np.isin(region[k], (0, 1, 5)) & (rng.random(len(k)) < .68)
    end = np.where((over & ~mixed)[:, None, None], taste(f.root[k] + way * reach[:, None])[3], np.nan)
    say("mixed", round(float(mixed.mean()), 3), "dark", round(float((p >= .84).mean()), 3), "mean colour", col.mean((0, 1)).round(3))
    # on the outline of belly, bib, ruff, breech, elbows and tail a third of them stand out, longer and light to their ends
    out = (rng.random(len(k)) < np.array([0, .32, .30, 0, .24, .34, .36, .24, .14])[region[k]]) & (f.long[k] > .045)
    u = np.where(out, 1.25, u)
    kind = np.where(out & ~mixed & (rng.random(len(k)) < .6), rng.integers(22, 38, len(k)), kind)
    C = np.where(out[:, None, None], C[:, :1] + 1.12 * (C - C[:, :1]), C)
    pale = np.where(dark, -1, light)                                      # and those are of the lightest hairs there
    top = np.argsort(-pale, 1)[:, :8]
    bright = f.colour[np.take_along_axis(j, top, 1)].mean(1)
    col = np.where((out & ~mixed & (p < .3))[:, None, None], bright[:, None], col)
    z = dict(C=C, n=n[k], long=f.long[k], wide=W_, col=col, end=np.where(np.isnan(end) | (out & (p < .3))[:, None, None], col, end), kind=kind, tier=u, region=region[k], roll=rng.normal(0, .30, len(k)), out=out, lock=(1 - .24 * rng.random(len(k)) ** 1.3) * lock, fold=np.zeros(len(k), bool))
    q = crease(g, rng, high)
    say("in the fold", len(q["C"]))
    np.savez(OUT / "strips.npz", names=np.array(order), **{a: np.concatenate([v, q[a]]).astype("f4" if v.dtype.kind == "f" else v.dtype) for a, v in z.items()})


ORDER = None


FAR = .80                                                                 # the bare painted skin beside the skin with hair over it
#        by level: how much farther apart the strips stand, how many pieces long they may be, which parts of the body have any
LESS = {1: (1.24, 3, range(9)), 2: (2.9, 1, (1, 2, 4, 5, 6, 7, 8)), 3: (6., 1, (1, 2, 5, 6, 7))}
GAIN = np.array([1., 1.12, 1.62, 1.02, 1.05, 1.36, 1.06, 1.12, 1.04])          # ear cheek tail paw limb bib neck belly body


ROOTS = np.array([.72, .56, .66, .45, .42, .72, .48, .56, .34])            # how light a strip is at its root


def sunny(up):
    """Her back takes more light than any other place and shades itself more: a little darker than her sides."""
    return 1.05 - .07 * ramp(up, 0, .80)


def hung(bare=0, level=0):
    """The strips of strips.npz as parts of a model: P N UV C F J W, no part with more corners than one may have -> hung.npz."""
    from game import four, swings
    g = Groom()
    z = {k: v for k, v in np.load(OUT / "strips.npz").items()}
    high, dim = g.height(g.blown), g.hollow()
    dim = dim[g.tQ.query(z["C"][:, 0])[1]]
    doc, _ = glb.read(MODEL / "leopard.glb")
    order = [doc["nodes"][i]["name"] for i in doc["skins"][0]["joints"]]
    old = parts_of(MODEL / "leopard.glb")
    SP, SJ, SW = (np.concatenate([old[p][a] for p in ("coat", "face")]) for a in ("P", "J", "W"))
    import saddle
    C, long = z["C"].astype(float), z["long"].astype(float)
    free = np.ones(len(C), bool) if bare else ~saddle.covered(C[:, 0])
    keeps = np.ones(len(C)) if bare else saddle.pressed(C)
    C, long = C[:, :1] + (C - C[:, :1]) * keeps[:, None, None], long * keeps
    seg = np.where(long > .125, 4, np.where(long > .058, 3, 2))
    if level:
        more, most, where = LESS[level]
        gap = np.array([GAPS[str(k)][0] for k in z["names"]])[z["region"]]
        k = np.flatnonzero(free & np.isin(z["region"], list(where)) & ~(z["fold"] & (level > 1)))
        k = k[apart(C[k][:, 0], gap[k] * more, np.random.default_rng(3).random(len(k)) + .5 * z["out"][k] + .4 * np.minimum(z["tier"][k], 1))]
        free = np.isin(np.arange(len(C)), k)
        z["wide"] = z["wide"] * more ** .9
        seg = np.minimum(seg if level == 1 else 1, most)
    rows = {k: [] for k in ("P", "N", "UV", "C", "tip", "root", "F", "region")}
    base = 0
    for m in (1, 2, 3, 4):
        i = np.flatnonzero((seg == m) & free)
        if not len(i):
            continue
        s = np.linspace(.10, 1.06, m + 1)
        a = np.clip(np.searchsorted(STEPS, s) - 1, 0, 3)
        u = ((s - STEPS[a]) / (STEPS[a + 1] - STEPS[a]))[None, :, None]
        c = C[i][:, a] * (1 - u) + C[i][:, a + 1] * u
        d, j = g.tQ.query(c.reshape(-1, 3), k=5, workers=CORES)
        w = 1 / (d + .002)
        w /= w.sum(1, keepdims=True)
        N = unit((g.QN[j] * w[..., None]).sum(1)).reshape(c.shape)
        own = (((c.reshape(-1, 3)[:, None] - g.Q[j]) * g.QN[j]).sum(-1) * w).sum(1).reshape(c.shape[:2])
        H = (high[j] * w).sum(1).reshape(c.shape[:2])
        r = np.linspace(0, 1, m + 1)[None]
        goal = -.004 * (1 - r) ** 2 + H * (.62 + .78 * z["tier"][i][:, None]) * r ** .55 * np.where(z["region"][i] == 7, .82, 1)[:, None] + .06 * long[i][:, None] * r ** 2 * z["tier"][i][:, None]
        h = np.clip(own, goal * .85 - .001, goal * 1.40 + .001)
        h[:, 0] = np.minimum(h[:, 0], -.003)
        h = np.where(z["fold"][i][:, None], .002 + .010 * r + .008 * r * z["tier"][i][:, None], h)          # flat on the skin
        c = c + N * (h - own)[..., None]
        way = unit(np.gradient(c, axis=1))
        side = unit(np.cross(N, way))
        roll = (z["roll"][i][:, None] * (.4 + .6 * r))[..., None]
        flat = unit(side * np.cos(roll) + np.cross(way, side) * np.sin(roll))
        b = (z["wide"][i][:, None] * np.interp(r[0], (0, .3, 1), (.80, 1., .92)))[..., None] * flat / 2
        V = np.stack([c - b, c + b], 2)
        NN = unit(np.stack([N - .50 * side, N + .50 * side], 2))
        kind = z["kind"][i]
        x0, y0 = (kind % COLS) / COLS, kind // COLS
        uu = np.stack([x0 + .0012, x0 + 1 / COLS - .0012], 1)
        flip = np.random.default_rng(m).random(len(i)) < .5
        uu = np.where(flip[:, None], uu[:, ::-1], uu)
        q = np.linspace(.004, .996, m + 1)[None]
        vv = (y0[:, None] + np.where((y0 % 2 == 0)[:, None], q, 1 - q)) / ROWS
        tier = np.minimum(z["tier"][i], 1)[:, None]
        root = ROOTS[z["region"][i]][:, None]
        tone = (root + (1.02 - root) * ramp(r, .0, .68)) * (.70 + .34 * tier) * z["lock"][i][:, None] * GAIN[z["region"][i]][:, None]          # dark at the root, low locks in the shade of the high ones, none quite like the next
        tone = tone * (dim[i] * sunny(z["n"][i][:, 1] * (z["region"][i] != 2)))[:, None]
        tone = np.where(z["out"][i][:, None], (.86 + .22 * ramp(r, 0, .5)) * (.35 + .65 * dim[i])[:, None], tone)
        rows["P"].append(V.reshape(-1, 3)), rows["N"].append(NN.reshape(-1, 3))
        rows["UV"].append(np.stack([np.broadcast_to(uu[:, None], (len(i), m + 1, 2)), np.broadcast_to(vv[..., None], (len(i), m + 1, 2))], -1).reshape(-1, 2))
        q = ramp(r, .30, .85)[..., None, None]
        rows["C"].append(np.clip((z["col"][i][:, None] * (1 - q) + z["end"][i][:, None] * q) * tone[..., None, None] / EVEN, 3 / 255, 1).reshape(-1, 3))
        rows["tip"].append(np.broadcast_to((r * (ramp(long[i], .05, .12) * ~z["fold"][i])[:, None])[..., None], (len(i), m + 1, 2)).reshape(-1))
        rows["root"].append(np.where(z["fold"][i][:, None, None], c, C[i][:, :1]).repeat(2, 1).reshape(-1, 3))
        # both triangles look outwards: what one sees from outside is their front
        k = np.concatenate([[(2 * p, 2 * p + 1, 2 * p + 2), (2 * p + 1, 2 * p + 3, 2 * p + 2)] for p in range(m)])
        rows["F"].append((k[None] + (np.arange(len(i)) * 2 * (m + 1))[:, None, None]).reshape(-1, 3) + base)
        rows["region"].append(np.repeat(z["region"][i], 2 * (m + 1)))
        base += len(i) * 2 * (m + 1)
    R = {k: np.concatenate(v) for k, v in rows.items()}
    a, b, c = (R["P"][R["F"][:, k]] for k in range(3))
    turned = (np.cross(b - a, c - a) * R["N"][R["F"][:, 0]]).sum(1) < 0
    R["F"][turned] = R["F"][turned][:, ::-1]
    d, j = cKDTree(SP).query(R["root"], k=3, workers=CORES)
    w = 1 / (d + .002)
    w /= w.sum(1, keepdims=True)
    D = np.zeros((len(R["P"]), len(order)), "f4")
    for a in range(3):
        for b in range(4):
            np.add.at(D, (np.arange(len(D)), SJ[j[:, a], b]), w[:, a] * SW[j[:, a], b])
    J, W = four(swings(R["P"], R["tip"], order, D))
    # by region, and never more than 65,000 corners in one
    group = np.array([0, 0, 4, 1, 1, 0, 0, 2, 2])[R["region"]]                # head and ruff, legs, trunk, tail
    out, at = {}, 0
    for p in np.unique(group):
        F = R["F"][group[R["F"][:, 0]] == p]
        while len(F):
            use, first = np.unique(F, return_index=True)
            take = len(F)
            if len(use) > 60000:
                seen = np.unique(F.ravel(), return_index=True)[1]
                new = np.zeros(F.size, int)
                new[seen] = 1
                take = int(np.searchsorted(np.cumsum(new.reshape(-1, 3).sum(1)), 60000 - 8))
                while take < len(F) and F[take].min() <= F[:take].max():      # not through the middle of a strip
                    take -= 1
            part, F = F[:take], F[take:]
            use, f_ = np.unique(part, return_inverse=True)
            at += 1
            out |= {f"fur_{at}.{k}": R[k][use].astype("f4") for k in ("P", "N", "UV", "C")} | {f"fur_{at}.F": f_.reshape(-1, 3), f"fur_{at}.J": J[use], f"fur_{at}.W": W[use].astype("f4") / 65535}
            say("part", at, len(part), "triangles", len(use), "corners")
    np.savez(OUT / f"hung{'_bare' * bare}{f'_lod{level}' if level else ''}.npz", **out)
    say("together", sum(len(v) for k, v in out.items() if k.endswith(".F")), "triangles")


# ------------------------------------------------------------------------------------------------------------------------- the files
def model(src, dst, more, tint, skin):
    """A finished file with its hair taken out and these parts put in: {name: P N UV F J W and, if it has one, C}. tint: the colour of the corners of parts that stay. skin: parts in the place of those of the same name."""
    doc, blob = glb.read(src)
    old = {doc["materials"][p["material"]]["name"]: p for p in doc["meshes"][0]["primitives"]}
    new = {k: doc[k] for k in ("asset", "scene", "scenes", "nodes", "skins")} | {"bufferViews": [], "accessors": [], "materials": []}
    out = bytearray()

    def put(raw, kind, code, count, target=None, **also):
        while len(out) % 4:
            out.append(0)
        new["bufferViews"].append({"buffer": 0, "byteOffset": len(out), "byteLength": len(raw)} | ({"target": target} if target else {}))
        new["accessors"].append({"bufferView": len(new["bufferViews"]) - 1, "componentType": code, "count": count, "type": kind, **also})
        out.extend(raw)
        return len(new["accessors"]) - 1

    def again(i, target=None):                                            # byte for byte as it was
        a = doc["accessors"][i]
        v = doc["bufferViews"][a["bufferView"]]
        size = {5121: 1, 5123: 2, 5125: 4, 5126: 4}[a["componentType"]] * {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}[a["type"]]
        assert v.get("byteStride", size) == size
        o = v.get("byteOffset", 0) + a.get("byteOffset", 0)
        return put(bytes(blob[o:o + size * a["count"]]), a["type"], a["componentType"], a["count"], target, **{k: a[k] for k in ("min", "max", "normalized") if k in a})

    def colour(C):
        c = np.c_[np.clip(C, 0, 1), np.ones(len(C))]
        return put((c * 255 + .5).astype("u1").tobytes(), "VEC4", 5121, len(c), 34962, normalized=True)
    new["skins"][0]["inverseBindMatrices"] = again(doc["skins"][0]["inverseBindMatrices"])
    prims = []
    for name, p in old.items():
        if name.startswith("hair") or name in skin:
            continue
        at = {k: again(i, 34962) for k, i in p["attributes"].items()}
        if name in tint:
            at["COLOR_0"] = colour(tint[name])
        prims.append({"attributes": at, "indices": again(p["indices"], 34963), "material": len(new["materials"]), "mode": 4})
        new["materials"].append(doc["materials"][p["material"]])
    for name, p in ({k: v | {"C": tint[k]} for k, v in skin.items()} | more).items():
        P, w = p["P"].astype("<f4"), np.round(p["W"] * 65535)
        w[np.arange(len(w)), w.argmax(1)] += 65535 - w.sum(1)
        assert len(P) <= 65535 and np.isfinite(P).all() and np.isfinite(p["N"]).all() and p["F"].max() < len(P), name
        at = {"POSITION": put(P.tobytes(), "VEC3", 5126, len(P), 34962, min=P.min(0).tolist(), max=P.max(0).tolist()), "NORMAL": put(unit(p["N"]).astype("<f4").tobytes(), "VEC3", 5126, len(P), 34962),
              "TEXCOORD_0": put(p["UV"].astype("<f4").tobytes(), "VEC2", 5126, len(P), 34962), "JOINTS_0": put(p["J"].astype("u1").tobytes(), "VEC4", 5121, len(P), 34962), "WEIGHTS_0": put(w.astype("<u2").tobytes(), "VEC4", 5123, len(P), 34962, normalized=True)}
        if "C" in p:
            at["COLOR_0"] = colour(p["C"])
        prims.append({"attributes": at, "indices": put(p["F"].astype("<u2").tobytes(), "SCALAR", 5123, p["F"].size, 34963), "material": len(new["materials"]), "mode": 4})
        new["materials"].append(doc["materials"][old[name]["material"]] if name in skin else {"name": name, "pbrMetallicRoughness": {"metallicFactor": 0, "roughnessFactor": .8}, "alphaMode": "MASK", "doubleSided": name.startswith("fur")})
    new["asset"]["generator"] = "art/leopard/pelt.py"
    new["meshes"] = [doc["meshes"][0] | {"primitives": prims}]
    glb.write(dst, new, bytes(out))
    F = {m["name"]: new["accessors"][p["indices"]]["count"] // 3 for m, p in zip(new["materials"], prims)}
    say(Path(dst).name, round(Path(dst).stat().st_size / 1e6, 2), "MB", sum(F.values()), "triangles", sum(new["accessors"][p["attributes"]["POSITION"]]["count"] for p in prims), "corners", len(prims), "parts", F)


def trimmed(p):
    use, f = np.unique(p["F"], return_inverse=True)
    return {k: v[use] for k, v in p.items() if k != "F"} | {"F": f.reshape(-1, 3)}


def files(bare=0):
    """leopard.glb or leopard_bare.glb and their coarser levels with the new coat, in $PELT_OUT."""
    for level in range(4):
        tail = f"_lod{level}" if level else ""
        z, h = np.load(OUT / f"layers{tail}.npz"), np.load(OUT / f"hung{'_bare' * bare}{tail}.npz")
        more = {}
        for n in sorted({k.split(".")[0] for k in h.files}):
            more[n] = {k: h[f"{n}.{k}"] for k in ("P", "N", "UV", "C", "F", "J", "W")}
        for n in sorted({k.split(".")[0] for k in z.files if k.startswith("layer")}):
            p = {k: z[f"{n}.{k}"] for k in ("P", "N", "UV", "F", "J", "W")}
            if bare:
                p["F"] = np.concatenate([p["F"], z[f"{n}.back"]])
            more[n] = trimmed(p)
        name = f"leopard{'_bare' * bare}{tail}.glb"
        model(MODEL / name, OUT / name, more, {k: z[f"{k}.C"] for k in ("coat", "face")}, skin_of(level) if level else {})


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    a = sys.argv[1:]
    globals()[a[0]](*map(int, a[1:]))
