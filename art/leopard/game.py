# SPDX-License-Identifier: MIT
"""The leopard as the game draws it, out of the painted film leopard with its 875,000 strands: a skin lifted to where its coat ends, with the strands that lie there painted on it, and strips of hair
(cards) laid along real strands wherever the coat is long. Colours, spots, rings and the direction of the hair are the film's, strand by strand.

  python3 art/leopard/game.py skin|bake|cards|write|bare|all [--draft]        works in $LEOPARD_OUT/game

skin   lifts, closes the folds a coat covers, makes four levels (Blender) and unfolds the finest (xatlas): the face by itself
bake   models/textures/leopard/coat_*.png and face_*.png (or one of them: bake coat): every texel asks the strands round its own place in space, so no seam can show
cards  the strips and their picture hair_*.png; their tips swing on the fur's own joints (bones.FUR)
write  models/mounts/leopard/leopard.glb and its coarser levels, with saddle.py's tack
bare   leopard_bare.glb and its coarser levels: the wild one, without tack, and with the hair that the tack hides, as a part of its own (hair_back: one part has room for 65,535 corners)

After write or bare the finished files go through two more steps, in this order (each leaves a file alone that has it already):
  python3 art/leopard/mouth.py models/mounts/leopard/*.glb        cuts the lips open and builds the inside of the mouth (its pictures: mouth.py --paint models/textures/leopard)
  python3 art/leopard/cures.py models/mounts/leopard/*.glb        rounds the shoulder blades, sews up the slot under the chin
and after bake: python3 art/leopard/lids.py models/mounts/leopard/leopard_bare.glb models/textures/leopard        fur on the upper lids, which are black all over otherwise"""
import json
import os
import subprocess
import sys
import time
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.spatial import cKDTree

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path[:0] = [str(HERE), str(ROOT / "art"), str(ROOT / "art/kit/film")]
import bones  # noqa: E402
import detail  # noqa: E402
from coat import Coat, ramp, unit  # noqa: E402
from fur import Fur  # noqa: E402
from kit import glb  # noqa: E402

OUT = Path(os.environ.get("LEOPARD_OUT", "out/mounts/leopard"))
G = OUT / "game"
TEX, MOD = ROOT / "models/textures/leopard", ROOT / "models/mounts/leopard"
DRAFT = "--draft" in sys.argv
CORES = 10
T0 = time.time()
#          finest, and the three levels after it
SKIN, LIDS = (31000, 13500, 5800, 2700), (900, 420, 150, 60)
SMALL = {"eye": (900, 420, 160, 80), "iris": (432, 200, 80, 40), "pupil": (240, 120, 60, 30), "rim": (900, 360, 120, 40), "nostril": (280, 140, 60, 30)}
CARDS = (14700, 5600, 1700, 380)
GROW = (1.0, 1.55, 2.5, 4.6)                                             # fewer strips are wider ones


def say(*a):
    print(f"GAME {time.time() - T0:4.0f} s", *a, flush=True)


def normals(P, F):
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    return unit(np.stack([np.bincount(F.ravel(), np.repeat(n[:, k], 3), len(P)) for k in range(3)], 1))


def spread(A, F, rounds, keep=.4, where=None):
    """Evens a value out over the skin."""
    i, j, n = F.ravel(), F[:, [1, 2, 0]].ravel(), len(A)
    i, j = np.r_[i, j], np.r_[j, i]
    count = np.maximum(np.bincount(i, minlength=n), 1)[:, None]
    B = A.reshape(n, -1).astype(float)
    for _ in range(rounds):
        C = keep * B + (1 - keep) * np.stack([np.bincount(i, B[j, k], n) for k in range(B.shape[1])], 1) / count
        B = C if where is None else B + (C - B) * where[:, None]
    return B.reshape(A.shape)


def painted():
    """The film's leopard, standing: the arrays of coat.py, and every strand as it lies."""
    q = np.load(G / "coat.npz", allow_pickle=True)
    f = Fur(q, 0.)
    I = np.tile(np.eye(4)[:3], (len(q["names"]), 1, 1))
    X, n = f.at(I)
    return q, f, X, n


# ------------------------------------------------------------------------------------------------------------------------- the skin
def skin():
    import xatlas
    q, f, X, n = painted()
    c = Coat({k: q[k] for k in q.files}, only=True)
    P = q["clay.P"].astype(float)
    F, neck = detail.zipped(P, q["clay.F"])
    P = spread(P, F, 60, .4, ramp(.055 - abs(P[:, 2] - neck), 0, .035))
    N = normals(P, F)
    # how high the coat stands over every corner
    t = cKDTree(P)
    k = np.flatnonzero((f.stiff > .5))
    k = k[np.random.default_rng(1).random(len(k)) < .5]
    pts, nk = X[k][:, 2:].reshape(-1, 3), np.repeat(n[k], 3, 0)
    at = t.query(pts, workers=CORES)[1]
    h = ((pts - P[at]) * N[at]).sum(1)
    ok = ((nk * N[at]).sum(1) > .2) & (h > 0)
    at, h = at[ok], h[ok]
    o = np.lexsort((h, at))
    at, h = at[o], h[o]
    count = np.bincount(at, minlength=len(P))
    first = np.r_[0, np.cumsum(count)[:-1]]
    top = np.where(count > 3, h[np.minimum(first + (.72 * count).astype(int), len(h) - 1)], 0)
    top = spread(top, F, 16)
    calm = ramp(c.eyed(P), c.er * 1.25, c.er * 2.6) * (1 - .9 * c.soft(c.nose.astype(float), 6)) * (1 - .75 * c.ear) * (1 - .45 * c.paw)
    say("the coat stands over the skin, mm:", (np.percentile(top, (5, 25, 50, 75, 95)) * 1000).round(1))
    up = spread(.80 * top * calm, F, 6)
    Q = P + N * up[:, None]
    hair = Q.copy()                                                      # where the coat really ends: there the picture asks
    # a coat closes over the crease between limb and trunk: hollows come out, hills stay
    big = np.clip(c.body + c.up + c.neck, 0, 1) * (1 - c.face)
    for i in range(90):
        if i % 10 == 0:
            M = normals(Q, F)
        d = spread(Q, F, 1, 0) - Q
        Q += M * (np.maximum((d * M).sum(1), 0) * big)[:, None]
    Q = spread(Q, F, 5, .5, big)
    L = q["lid.P"].astype(float)
    face = np.clip(c.face + c.ear, 0, 1)
    np.savez(G / "thick.npz", **{"skin.P": Q, "skin.F": F, "skin.keep": np.clip(.80 * face * (1 - .35 * ramp(c.eyed(P), .10, .30)) + .66 * c.paw + .25 * c.leg, 0, 1), "skin.goal": np.array([SKIN[0]])},
             **{"lid.P": L, "lid.F": q["lid.F"], "lid.keep": np.zeros(len(L)), "lid.goal": np.array([LIDS[0]])},
             **{f"{p}.{a}": v for p, g in SMALL.items() for a, v in (("P", q[p + ".P"]), ("F", q[p + ".F"]), ("keep", np.zeros(len(q[p + ".P"]))), ("goal", np.array(g)))})
    close = np.clip(c.face + c.ear + c.paw, 0, 1)                          # there the sculpt's own folds count, elsewhere the coat's
    deep = detail.cave(P, F, N, spread, ((3, .0012, .5), (14, .0035, .5), (60, .010, .5))) * close + detail.cave(Q, F, normals(Q, F), spread, ((14, .004, .4), (90, .016, .7))) * (1 - close)
    deep *= 1 - .8 * c.ear
    say("folds: deeper than a third", round(float((deep > .33).mean()), 3))
    np.savez(G / "lift.npz", up=((Q - P) * N).sum(1), Q=Q, off=Q - hair, F=F, deep=deep)
    blender("thin.py", G / "thick.npz", G / "thin.npz")
    z = np.load(G / "thin.npz")
    P0, F0 = np.vstack([z["skin.0.P"], z["lid.0.P"]]), np.vstack([z["skin.0.F"], z["lid.0.F"] + len(z["skin.0.P"])])
    part = np.arange(len(F0)) < len(z["skin.0.F"])
    near = cKDTree(Q).query(P0[F0].mean(1))[1]
    front = (np.clip(c.face + c.ear, 0, 1)[near] > .5) | ~part                 # its own picture: one unit to the right in the common measure
    UV, G0, N0 = np.zeros((len(F0), 3, 2), "f4"), np.zeros_like(F0), normals(P0, F0).astype("f4")
    for shift, m in ((0, ~front), (1, front)):
        a = xatlas.Atlas()
        a.add_mesh(P0.astype("f4"), F0[m].astype("u4"), N0)
        co, po = xatlas.ChartOptions(), xatlas.PackOptions()
        co.max_cost, co.max_iterations = 6.0, 4
        po.resolution, po.padding, po.bilinear, po.create_image = 2048, 5, True, False
        a.generate(co, po)
        vmap, I, uv = a[0]
        say("unfolded:", int(m.sum()), "triangles,", a.chart_count, "pieces,", round(float(a.utilization[0]) if hasattr(a.utilization, "__len__") else float(a.utilization), 2), "used,", len(vmap), "corners")
        UV[m], G0[m] = np.clip(uv[I.astype(int)], 0, 1) + [shift, 0], vmap[I.astype(int)].astype(int)
    P1, F1 = z["skin.0.P"].astype(float), z["skin.0.F"]
    kp = np.load(G / "thick.npz")["skin.keep"][cKDTree(Q).query(P1)[1]]
    np.savez(G / "thick2.npz", **{"skin.P": P1, "skin.F": G0[part], "skin.UV": UV[part], "skin.keep": kp * .8, "skin.goal": np.array(SKIN),
                                  "lid.P": z["lid.0.P"], "lid.F": G0[~part] - len(P1), "lid.UV": UV[~part], "lid.keep": np.zeros(len(z["lid.0.P"])), "lid.goal": np.array(LIDS)})
    blender("thin.py", G / "thick2.npz", G / "levels.npz")
    say("levels made")


def blender(script, *a):
    p = subprocess.run(["blender", "-b", "--factory-startup", "--python-exit-code", "1", "--python", str(HERE / script), "--", *map(str, a)], capture_output=True, text=True)
    print("\n".join(x for x in p.stdout.splitlines() if x.startswith(("THIN", "DREW", "Error", "Trace", "  File"))) + (p.stderr[-2000:] if p.returncode else ""))
    assert p.returncode == 0


# ------------------------------------------------------------------------------------------------------------------------- its picture
def raster(UV, size):
    """For every texel the triangle that owns it (-1: none) and its shares."""
    own, S = np.full((size, size), -1, "i4"), np.zeros((size, size, 2), "f4")
    U = UV * size - .5
    for t in range(len(U)):
        a, b, d = U[t]
        lo, hi = np.floor(U[t].min(0)).astype(int).clip(0, size - 1), np.ceil(U[t].max(0)).astype(int).clip(0, size - 1)
        x, y = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1))
        det = (b[0] - a[0]) * (d[1] - a[1]) - (d[0] - a[0]) * (b[1] - a[1])
        if abs(det) < 1e-9:
            continue
        s = ((x - a[0]) * (d[1] - a[1]) - (d[0] - a[0]) * (y - a[1])) / det
        r = ((b[0] - a[0]) * (y - a[1]) - (x - a[0]) * (b[1] - a[1])) / det
        e = 1e-3
        m = (s > -e) & (r > -e) & (s + r < 1 + e)
        own[y[m], x[m]] = t
        S[y[m], x[m]] = np.stack([s[m], r[m]], 1)
    return own, S


def bleed(A, have, times):
    A, have = A.copy(), have.copy()
    for _ in range(times):
        for ax, by in ((0, 1), (0, -1), (1, 1), (1, -1)):
            at = np.nonzero(~have & np.roll(have, by, ax))
            of = tuple((k - by) % A.shape[ax] if i == ax else k for i, k in enumerate(at))
            A[at], have[at] = A[of], True
    return A


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c < .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)


def save(name, a):
    TEX.mkdir(parents=True, exist_ok=True)
    Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype("u1")).save(TEX / name)


def tangents(P, F, UV, N):
    """The picture's own directions at every corner of every triangle, evened over the corners that share place and picture."""
    e1, e2 = P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]
    d1, d2 = UV[:, 1] - UV[:, 0], UV[:, 2] - UV[:, 0]
    det = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]
    r = np.where(abs(det) < 1e-12, 0, 1 / np.where(abs(det) < 1e-12, 1, det))[:, None]
    T = (e1 * d2[:, 1:] - e2 * d1[:, 1:]) * r
    hand = np.sign(det)
    key = np.unique(np.c_[F.ravel(), np.round(UV.reshape(-1, 2) * 16384).astype(int)], axis=0, return_inverse=True)[1].ravel()
    A = unit(T).repeat(3, 0)
    S = np.stack([np.bincount(key, A[:, k]) for k in range(3)], 1)[key]
    n = N[F].reshape(-1, 3)
    S = unit(S - n * (S * n).sum(1, keepdims=True))
    return S.reshape(-1, 3, 3), hand


def curve(X, n):
    """Strands told at five places -> at n, evenly along them: places, ways, shares."""
    from fur import STEPS
    t = (np.arange(n) + .5) / n
    k = np.clip(np.searchsorted(STEPS, t) - 1, 0, 3)
    w = ((t - STEPS[k]) / (STEPS[k + 1] - STEPS[k]))[None, :, None]
    return X[:, k] * (1 - w) + X[:, k + 1] * w, unit(X[:, k + 1] - X[:, k]), t


def bake(which="coat"):
    q, f, X, n = painted()
    z = np.load(G / "levels.npz")
    P, F = np.vstack([z["skin.0.P"], z["lid.0.P"]]).astype(float), np.vstack([z["skin.0.F"], z["lid.0.F"] + len(z["skin.0.P"])])
    UV = np.vstack([z["skin.0.UV"], z["lid.0.UV"]]).astype(float)
    lid = np.arange(len(F)) >= len(z["skin.0.F"])
    mine = (UV[..., 0].mean(1) > 1) == (which == "face")
    N = normals(P, F)
    F, lid, UV = F[mine], lid[mine], UV[mine] - [which == "face", 0]
    size = 2048 if DRAFT else 4096
    own, S = raster(UV, size)
    yy, xx = np.nonzero(own >= 0)
    t, s = own[yy, xx], S[yy, xx]
    w = np.c_[1 - s.sum(1), s][..., None]
    T, hand = tangents(P, F, UV, N)
    A, M, U = (P[F[t]] * w).sum(1), unit((N[F[t]] * w).sum(1)), unit((T[t] * w).sum(1))
    say(which, len(t), "texels,", round(float(1000 * np.sqrt(np.linalg.norm(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), axis=1).sum() / 2 / len(t))), 2), "mm each")
    # strands told so finely that no gap opens between two of their places; short ones with fewer
    Y, D, H, W = [], [], [], []
    for lo, hi, m in ((0, .03, 7), (.03, .06, 14), (.06, .10, 24), (.10, 9, 38)):
        k = np.flatnonzero((f.long >= lo) & (f.long < hi) & (f.stiff > .3) | (f.stiff < .01) & (lo == 0))
        p, d, h = curve(X[k], m)
        Y.append(p.reshape(-1, 3).astype("f4")), D.append(d.reshape(-1, 3).astype("f4")), H.append(np.tile(h, len(k)).astype("f4")), W.append(np.repeat(k, m).astype("i4"))
    Y, D, H, W = np.concatenate(Y), np.concatenate(D), np.concatenate(H), np.concatenate(W)
    tree = cKDTree(Y, leafsize=24, balanced_tree=False, compact_nodes=False)
    say(len(Y), "places on strands")
    C, V = np.zeros((len(t), 3), "f4"), np.zeros((len(t), 3), "f4")
    bare_C, bare_t = np.vstack([q["clay.paint"], q["lid.paint"]]), cKDTree(np.vstack([np.load(G / "lift.npz")["Q"] - np.load(G / "lift.npz")["off"], q["lid.P"]]))
    nose = np.r_[q["clay.nose"], np.zeros(len(q["lid.P"]))]
    R, E = np.zeros(len(t), "f4"), np.zeros(len(t), "f4")
    lift = np.load(G / "lift.npz")
    d, j = cKDTree(lift["Q"]).query(A, k=4, workers=CORES)
    k = 1 / (d + 1e-3)
    k = k / k.sum(1, keepdims=True) * ~lid[t][:, None]
    A = A - (lift["off"][j] * k[..., None]).sum(1)
    E = (lift["deep"][j] * k).sum(1)
    for a in range(0, len(t), 400000):
        i = slice(a, a + 400000)
        d, j = tree.query(A[i], k=18, workers=CORES)
        v = Y[j] - A[i][:, None]
        high = (v * M[i][:, None]).sum(-1)
        side = v - M[i][:, None] * high[..., None]
        along = (side * D[j]).sum(-1)
        off = side - D[j] * along[..., None]                             # from the texel over to the hair, square to it
        far = np.linalg.norm(off, axis=-1) / np.maximum(f.wide[W[j]] * .62, .0007)
        inside = (n[W[j]] * M[i][:, None]).sum(-1) < .0
        score = np.clip(high, -.012, .010) / .010 - .85 * far ** 2 - .10 * np.abs(along) / .004 - 5 * inside
        o = np.argsort(-score, 1)[:, :3]
        g = np.take_along_axis(score, o, 1)
        g = np.exp(np.clip((g - g[:, :1]) * 5, -12, 0))
        g /= g.sum(1, keepdims=True)
        pick = lambda B: np.take_along_axis(B, o.reshape(o.shape + (1,) * (B.ndim - 2)), 1)  # noqa: E731
        e, h, dd, oo, hh = pick(W[j]), pick(H[j]), pick(D[j]), pick(off), pick(high)
        light = .60 + .46 * ramp(h, .0, .60)
        deep = 1 - .34 * ramp(-hh, .0015, .011)
        C[i] = (f.colour[e] * (light * deep * g)[..., None]).sum(1)
        m = M[i][:, None] - dd * (dd * M[i][:, None]).sum(-1, keepdims=True)          # square to the hair ...
        m = unit(m) - .55 * oo / np.maximum(f.wide[e] * .5, .0007)[..., None]          # ... and round it
        V[i] = unit((m * g[..., None]).sum(1) + .75 * M[i])
        # the nose and the skin nothing grows on
        b, jb = bare_t.query(A[i], k=4, workers=CORES)
        wb = 1 / (b + 2e-4)
        wb /= wb.sum(1, keepdims=True)
        bare = np.maximum((nose[jb] * wb).sum(1), ramp(d[:, 0], .005, .010))[:, None]
        C[i] = C[i] * (1 - bare) + (bare_C[jb] * wb[..., None]).sum(1) * bare * 1.4
        V[i] = unit(V[i] * (1 - bare) + M[i] * bare)
        R[i] = (nose[jb] * wb).sum(1)
    say("asked")
    B = np.cross(M, U) * hand[t][:, None]
    L = np.stack([(V * U).sum(1), (V * B).sum(1), (V * M).sum(1)], 1)
    have = own >= 0
    pics = []
    for v in (C * (1 - .42 * E ** 1.3)[:, None], L, np.stack([R, E], 1)):
        a = np.zeros((size, size, v.shape[1]), "f4")
        a[yy, xx] = v
        a = bleed(a, have, 14)
        pics.append(a.reshape(size // 2, 2, size // 2, 2, -1).mean((1, 3)))
    # v runs down in a picture and in glTF's own measure; the green of a normal picture runs up
    save(f"{which}_albedo.png", srgb(pics[0]))
    m = unit(pics[1])
    save(f"{which}_normal.png", m * [1, -1, 1] * .5 + .5)
    wet = pics[2][..., 0]
    light = pics[0].mean(-1)
    save(f"{which}_orm.png", np.stack([1 - .75 * pics[2][..., 1], .78 - .36 * wet + .06 * ramp(light, .05, .5), np.zeros_like(wet)], -1))
    say(which, "painted", TEX)


# ------------------------------------------------------------------------------------------------------------------------- weights
def joints():
    doc, blob = glb.read(ROOT / "mounts/drafts/leopard.glb")
    s = doc["skins"][0]["joints"]
    return doc, blob, [doc["nodes"][i]["name"] for i in s]


class Weights:
    """Whatever stands near the skin goes with it: weights of the lifted skin's corners by joint."""

    def __init__(self, order):
        z, k = np.load(OUT / "clay/fine.npz", allow_pickle=True), np.load(G / "coat.npz", allow_pickle=True)
        assert len(z["clay.P"]) == len(k["clay.P"])
        names = [str(n) for n in z["names"]]
        self.order, self.D = order, np.zeros((len(k["clay.P"]), len(order)), "f4")
        to = np.array([order.index(n) for n in names])
        for i in range(z["clay.J"].shape[1]):
            np.add.at(self.D, (np.arange(len(self.D)), to[z["clay.J"][:, i]]), z["clay.W"][:, i])
        self.t = cKDTree(np.load(G / "lift.npz")["Q"])
        self.old = np.array([order.index(str(n)) for n in k["names"]])

    def near(self, P, k=6):
        d, j = self.t.query(P, k=k, workers=CORES)
        w = 1 / (d + .002)
        return ((self.D[j] * (w / w.sum(1, keepdims=True))[..., None]).sum(1))


def four(D):
    """-> joints, weights as whole numbers of 65535, four a corner."""
    J = np.argsort(-D, 1, kind="stable")[:, :4]
    W = np.take_along_axis(D, J, 1).astype(float)
    W = np.maximum(W, 0) / np.maximum(W.sum(1, keepdims=True), 1e-9)
    I = np.floor(W * 65535 + .5).astype(int)
    I[:, 0] += 65535 - I.sum(1)
    return np.where(I > 0, J, 0).astype("u1"), I.astype("u2")


def swings(P, tipness, order, D):
    """The tips of long hair go with the fur's own joints: share by place."""
    side = np.where(P[:, 0] > 0, 1, -1)
    D = D.copy()
    for name, (at, mid, r, much) in bones.FUR.items():
        s = 1 if name.endswith("_L") else -1 if name.endswith("_R") else 0
        d = np.linalg.norm((P - np.array(mid)) / np.array(r), axis=1)
        k = much * tipness * (1 - ramp(d, .55, 1.0)) * (1 if s == 0 else side == s)
        D *= (1 - k)[:, None]
        D[:, order.index(name)] += k
    return D


# ------------------------------------------------------------------------------------------------------------------------- strips of hair
COLS, ROWS = 14, 4
KINDS = COLS * ROWS // 2


def cards():
    q, f, X, n = painted()
    rng = np.random.default_rng(7)
    c = Coat({k: q[k] for k in q.files}, only=True)
    near = cKDTree(c.P).query(f.root, workers=CORES)[1]
    lead = np.unique(f.lead[f.stiff > .5])
    lead = lead[(f.stiff[lead] > .5) & (f.long[lead] > np.where(c.ear[near[lead]] > .5, .016, np.where((c.leg + c.paw)[near[lead]] > .5, .026, .040)))]
    g = lambda m: m[near[lead]]  # noqa: E731
    fine = np.clip(1 - g(c.paw) * .45, 0, 1) * (1 - ramp(g(c.face), .3, .7) * (1 - .95 * ramp(g(c.cheek), .25, .6)))
    want = (ramp(f.long[lead], .038, .085) * .9 + .12 + .22 * g(c.leg + c.paw)) * fine * (1 + 1.2 * g(c.neck) + 1.0 * g(c.tail) + .8 * g(c.bib) + 2.2 * ramp(g(c.cheek), .2, .6))
    want = np.where(g(c.ear) > .5, .8, want)
    under = ((c.VN[near[lead]][:, 1] < -.2) & (g(c.body) > .5))
    want *= 1 + .7 * under
    # by turns the one farthest from all others: even cover, denser where wanted
    order = np.argsort(rng.random(len(lead)) ** (1 / np.maximum(want, 1e-6)))[::-1]
    lead = lead[order[:CARDS[0]]]
    P0, D0, L0, nn = X[lead], None, f.long[lead], n[lead]
    # what each strip is made of: the strands round the middle of it
    roots = cKDTree(f.root)
    mid = f.root[lead]
    ring = roots.query(mid, k=70, workers=CORES)[1]
    col = f.colour[ring] ** .45
    feat = np.c_[col.mean(1), col.std(1).mean(1) * .8]
    seed = feat[rng.choice(len(feat), KINDS, replace=False)]
    for _ in range(40):
        kind = cKDTree(seed).query(feat)[1]
        seed = np.array([feat[kind == k].mean(0) if (kind == k).any() else feat[rng.integers(len(feat))] for k in range(KINDS)])
    kind = cKDTree(seed).query(feat)[1]
    say(len(lead), "strips,", KINDS, "kinds, fewest", np.bincount(kind, minlength=KINDS).min())
    strips(q, f, ring, kind, rng)
    # their shape: along the real strand from where it leaves the skin's picture, a little farther out than it ends
    long = L0
    seg = np.where(long > np.sort(long)[-3100], 2, 1)                       # as many corners as one material may have
    side = unit(np.cross(nn, unit(P0[:, 4] - P0[:, 0])))
    side = unit(side + .35 * rng.normal(size=(len(lead), 1)) * nn)
    wide = np.where(g(c.ear) > .5, .0085, np.clip(.013 + .20 * long, .015, .044)) * rng.uniform(.85, 1.2, len(lead))
    np.savez(G / "cards.npz", X=P0, n=nn, side=side, wide=wide, long=long, seg=seg, kind=kind * 2 + rng.integers(0, 2, len(lead)), J=f.J[lead], W=f.W[lead], near=near[lead], tail=c.tail[near[lead]])


def strips(q, f, ring, kind, rng):
    """hair_*.png: COLS x ROWS strips, root at the top. Every hair in one has the colour of a real strand of its kind."""
    size, SS = 2048, 2 if not DRAFT else 1
    w, h = size * SS // COLS, size * SS // ROWS
    col, al, hi = np.zeros((h * ROWS, w * COLS, 3), "f4"), np.zeros((h * ROWS, w * COLS), "f4"), np.zeros((h * ROWS, w * COLS), "f4")
    lean = np.zeros_like(al)
    t = np.linspace(0, 1, h * 2)
    for v in range(COLS * ROWS):
        members = np.flatnonzero(kind == v // 2)
        pool = f.colour[ring[members]].reshape(-1, 3) if len(members) else np.full((1, 3), .5)
        x0, y0 = (v % COLS) * w, (v // COLS) * h
        clumps = 6 + 2 * (v % 2)
        cc, cl = rng.uniform(.16, .84, clumps), rng.uniform(.82, 1., clumps)
        count = 230
        for k in range(count):
            r = np.clip(rng.normal(.5, .20), .05, .95)
            b = int(np.argmin(np.abs(cc - r) + rng.normal(0, .06, clumps)))
            s = abs(r - .5) * 2
            ln = np.clip(cl[b] * (1 - .50 * s ** 1.6) * (.40 + .60 * rng.random() ** .8), .2, .985)
            x = (r + (cc[b] - r) * .42 * t ** 1.4 + .022 * np.sin(rng.uniform(0, 6.28) + t * 5) * t + rng.normal(0, .035) * t).clip(.02, .98)
            thick = SS * rng.uniform(1.5, 2.7) * (1 - .70 * t ** 1.6)
            px, py = x * (w - 1), t * ln * (h - 1)
            colour = pool[rng.integers(len(pool))]
            shade = (.66 + .40 * ramp(t, 0, .6)) * rng.uniform(.90, 1.05) * (.80 + .20 * k / count)
            begin = rng.uniform(0, .26) + .16 * s
            m0 = ramp(t * ln, begin, begin + .05)
            for o in range(-int(np.ceil(thick[0])), int(np.ceil(thick[0])) + 1):
                d = np.abs(o + np.floor(px) + .5 - px)
                cover = np.clip(thick / 2 + .5 - d, 0, 1) * m0
                m = cover > .02
                X_, Y_ = (np.floor(px[m]) + o).astype(int), py[m].astype(int)
                ok = (X_ >= 0) & (X_ < w)
                X_, Y_, a = X_[ok] + x0, Y_[ok] + y0, cover[m][ok]
                a0 = al[Y_, X_]
                k0 = (a / np.maximum(a + a0 * (1 - a), 1e-6))[:, None]
                col[Y_, X_] = col[Y_, X_] * (1 - k0) + colour * shade[m][ok][:, None] * k0
                al[Y_, X_] = a + a0 * (1 - a)
                hi[Y_, X_] = hi[Y_, X_] * (1 - a) + (k / count) * a
                lean[Y_, X_] = lean[Y_, X_] * (1 - a) + a * (np.clip((o + np.floor(px[m][ok]) + .5 - px[m][ok]) / np.maximum(thick[m][ok] / 2, .5), -1, 1))
        # it thins out at both ends
    y = np.tile(np.linspace(0, 1, h), ROWS)[:, None]
    al = al * (1 - ramp(y, .93, 1.0))
    have = al > .02
    small = lambda a: a.reshape(a.shape[0] // SS, SS, a.shape[1] // SS, SS, -1).mean((1, 3))  # noqa: E731
    col, al2, lean = small(bleed(col, have, 40)), small(al)[..., 0], small(bleed(lean, have, 8))[..., 0]
    pad = lambda a: np.pad(a, [(0, size - a.shape[0]), (0, size - a.shape[1])] + [(0, 0)] * (a.ndim - 2), mode="edge")  # noqa: E731
    col, al2, lean = pad(col), pad(al2), pad(lean)
    save("hair_albedo.png", np.concatenate([srgb(col), al2[..., None]], -1))
    m = unit(np.stack([lean * .55, np.zeros_like(lean), np.ones_like(lean)], -1))
    save("hair_normal.png", m * .5 + .5)
    y = np.tile(np.linspace(0, 1, size // ROWS), ROWS)
    y = np.pad(y, (0, size - len(y)), mode="edge")[:, None]
    save("hair_orm.png", np.stack([.62 + .38 * ramp(y, 0, .5) * np.ones((size, size)), np.full((size, size), .80), np.zeros((size, size))], -1))
    say("strips painted")


def laid(level, order, w8, under=None):
    """The strips of one level as a mesh. under: None, she wears the tack; for the bare one True, the strips it would hide, or False, all others."""
    z = np.load(G / "cards.npz")
    import saddle
    k = np.arange(CARDS[level])
    k = k[saddle.covered(z["X"][k][:, 0].astype(float)) == bool(under)]    # nothing stands through the blanket and the girths
    X, n, side, wide, long, seg, kind = (z[a][k] for a in ("X", "n", "side", "wide", "long", "seg", "kind"))
    keeps = saddle.pressed(X.astype(float)) if under is None else np.ones(len(k), "f4")
    X, long = X[:, :1] + (X - X[:, :1]) * keeps[:, None, None], long * keeps
    if level:
        seg = np.where((long > .11) & (level < 2), 2, 1)
    lift = np.load(G / "lift.npz")["up"][z["near"][k]]
    from fur import STEPS
    P, N, U, F, tip, base = [], [], [], [], [], 0
    for m in (1, 2, 3):
        i = np.flatnonzero(seg == m)
        if not len(i):
            continue
        s = np.linspace(.12, 1.12, m + 1)
        a = np.clip(np.searchsorted(STEPS, s) - 1, 0, 3)
        u = ((s - STEPS[a]) / (STEPS[a + 1] - STEPS[a]))[None, :, None]
        C = X[i][:, a] * (1 - u) + X[i][:, a + 1] * u
        # out to the lifted skin at the root, a little off it at the tip
        h = ((C - X[i][:, :1]) * n[i][:, None]).sum(-1)
        need = lift[i][:, None] * np.linspace(.85, 1.0, m + 1) + np.linspace(-.02, .085, m + 1)[None] * long[i][:, None]
        C += n[i][:, None] * np.maximum(need - h, 0)[..., None]
        b = (wide[i] * GROW[level])[:, None, None] * np.linspace(1.0, .80, m + 1)[None, :, None] * side[i][:, None] / 2
        V = np.stack([C - b, C + b], 2).reshape(len(i), -1, 3)
        x0, y0 = (kind[i] % COLS) / COLS, (kind[i] // COLS) / ROWS
        px = 2048 // COLS / 2048
        uu = np.stack([x0 * COLS * px + .002, x0 * COLS * px + px - .002], 1)
        vv = y0[:, None] + np.linspace(.004, .996, m + 1)[None] / ROWS
        P.append(V.reshape(-1, 3))
        N.append(np.repeat(n[i], 2 * (m + 1), 0))
        U.append(np.stack([np.tile(uu, (1, m + 1)), np.repeat(vv, 2, 1)], -1).reshape(-1, 2))
        q = np.concatenate([[(2 * r, 2 * r + 2, 2 * r + 1), (2 * r + 1, 2 * r + 2, 2 * r + 3)] for r in range(m)])
        F.append((q[None] + (np.arange(len(i)) * 2 * (m + 1))[:, None, None]).reshape(-1, 3) + base)
        tip.append(np.tile(np.repeat(np.linspace(0, 1, m + 1), 2), len(i)) * np.repeat(ramp(long[i], .05, .12), 2 * (m + 1)))
        base += len(P[-1])
    P, N, U, F, tip = map(np.concatenate, (P, N, U, F, tip))
    roots = np.concatenate([np.repeat(X[seg == m][:, 0], 2 * (m + 1), 0) for m in (1, 2, 3)])
    D = swings(P, tip, order, w8.near(roots, 3))
    return dict(P=P, N=unit(N), UV=U, F=F, D=D)


# ------------------------------------------------------------------------------------------------------------------------- eyes
def eyes(level, order, w8):
    """Ball, iris, pupil, the wet edge of the lids and the nostrils: one small picture."""
    z, q = np.load(G / "thin.npz"), np.load(G / "coat.npz", allow_pickle=True)
    names = [str(n) for n in q["names"]]
    out = []
    I = q["iris.P"].astype(float)
    for p in SMALL:
        P, F = z[f"{p}.{level}.P"].astype(float), z[f"{p}.{level}.F"]
        if not len(F):
            continue
        j = cKDTree(q[p + ".P"]).query(P)[1]
        D = np.zeros((len(P), len(order)), "f4")
        for k in range(q[p + ".J"].shape[1]):
            np.add.at(D, (np.arange(len(P)), [order.index(names[a]) for a in q[p + ".J"][j, k]]), q[p + ".W"][j, k])
        U = np.tile({"eye": (.80, .20), "pupil": (.80, .50), "rim": (.80, .80), "nostril": (.20, .80), "iris": (.25, .25)}[p], (len(P), 1)).astype(float)
        if p == "iris":
            for s in (1, -1):
                m, i = P[:, 0] * s > 0, I[:, 0] * s > 0
                c = I[i].mean(0)
                r = np.linalg.norm(I[i] - c, axis=1).max()
                up = np.array([0, 1., 0])
                f = unit(np.linalg.svd(I[i] - c, full_matrices=False)[2][2])
                side = unit(np.cross(up, f))
                up = np.cross(f, side)
                v = (P[m] - c) / r
                U[m] = np.stack([.25 + .235 * v @ side, .25 - .235 * v @ up], 1)
        out.append(dict(P=P, F=F, N=normals(P, F), UV=U, D=D))
    if level < 2:
        X, long = detail.whiskers(q, painted()[2])
        for x, l in zip(X, long):
            x = x if level == 0 else x[[0, 2, 4]]
            P, F, u = detail.tube(x, np.interp(np.linspace(0, 1, len(x)), (0, .3, 1), (.0019, .0016, .0004)), 3)
            D = np.zeros((len(P), len(order)), "f4")
            D[:, order.index("head")] = 1
            out.append(dict(P=P, F=F, N=normals(P, F), UV=np.tile((.40, .59), (len(P), 1)), D=D))
        for P, F, u in detail.claws(level == 0):
            out.append(dict(P=P, F=F, N=normals(P, F), UV=np.stack([np.full(len(P), .40), .73 + .22 * u], 1), D=w8.near(P)))
    return joined(out)


def eye_picture():
    n = 512
    a = np.zeros((n, n, 3), "f4")
    a[:, n // 2:] = (.055, .045, .035)
    a[int(.35 * n):int(.65 * n), n // 2:] = .003
    a[int(.65 * n):, n // 2:] = (.014, .011, .010)
    a[n // 2:, :n // 2] = (.008, .006, .006)
    a[n // 2:int(.69 * n), int(.31 * n):n // 2] = (.60, .58, .53)                    # whiskers
    v = np.linspace(0, 1, n - int(.69 * n))[:, None, None]
    a[int(.69 * n):, int(.31 * n):n // 2] = np.array([.030, .024, .019]) * (1 - ramp(v, .35, .95)) + np.array([.17, .13, .09]) * ramp(v, .35, .95)          # claws: horn, dark at the root
    y, x = np.mgrid[:n // 2, :n // 2] / n - .25 + .5 / n
    r, w = np.hypot(x, y) / .235, np.arctan2(y, x)
    rng = np.random.default_rng(3)
    rays = sum(np.sin(k * w + rng.uniform(0, 6.28) + 2.5 * r * rng.normal()) * rng.uniform(.4, 1) for k in (17, 23, 31, 43, 59)) / 3
    c = np.array([.40, .36, .105]) * (1 - ramp(r, .30, .75))[..., None] + np.array([.300, .330, .120]) * ramp(r, .30, .75)[..., None]
    c = c * (1 + .24 * rays)[..., None]
    c = c * (1 - ramp(r, .78, .97))[..., None] + np.array([.018, .018, .014]) * ramp(r, .78, .97)[..., None]
    a[:n // 2, :n // 2] = c * (.55 + .5 * ramp(y, -.20, -.02))[..., None]          # the upper lid shades it
    save("eye_albedo.png", srgb(a))


# ------------------------------------------------------------------------------------------------------------------------- the files
def joined(parts):
    parts = [p for p in parts if len(p["F"])]
    at = np.cumsum([0] + [len(p["P"]) for p in parts])
    return {k: np.concatenate([p[k] + (a if k == "F" else 0) for p, a in zip(parts, at)]) for k in ("P", "N", "UV", "F", "D")}


def split(P, F, UV, N, D):
    """One corner for every place with its own spot in the picture."""
    key = np.c_[F.ravel(), np.round(UV.reshape(-1, 2) * 65536).astype(int)]
    _, i, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
    v = F.ravel()[i]
    return dict(P=P[v], N=N[v], UV=UV.reshape(-1, 2)[i], D=D[v], F=inv.reshape(-1, 3))


def faced(m):
    """What has the face's picture as a part of its own."""
    front, out = m["UV"][m["F"], 0].mean(1) > 1, {}
    for name, pick in (("coat", ~front), ("face", front)):
        use, F = np.unique(m["F"][pick], return_inverse=True)
        out[name] = {k: m[k][use] for k in ("P", "N", "UV", "D")} | {"F": F.reshape(-1, 3)}
        out[name]["UV"] = np.clip(out[name]["UV"] - [name == "face", 0], 0, 1)
    return out


def write(bare=False):
    import fold
    import saddle
    doc0, blob0, order = joints()
    w8, z = Weights(order), np.load(G / "levels.npz")
    eye_picture()
    MOD.mkdir(parents=True, exist_ok=True)
    thick = np.load(G / "lift.npz")["Q"]
    Fq = np.load(G / "lift.npz")["F"]
    Nq, tq = normals(thick, Fq), cKDTree(thick)
    for level in range(4):
        P, F, U = z[f"skin.{level}.P"].astype(float), z[f"skin.{level}.F"], z[f"skin.{level}.UV"].astype(float)
        d, j = tq.query(P, k=4)
        Np = unit((Nq[j] * (1 / (d + .001))[..., None]).sum(1))          # the thick skin's directions, or the triangles show in the light
        coat = [split(P, F, U, np.where(((Np * normals(P, F)).sum(1) > .5)[:, None], Np, normals(P, F)), w8.near(P))]
        L, LF, LU = z[f"lid.{level}.P"].astype(float), z[f"lid.{level}.F"], z[f"lid.{level}.UV"].astype(float)
        if len(LF):
            c = np.load(G / "coat.npz", allow_pickle=True)
            i = cKDTree(c["lid.P"]).query(L)[1]
            D, names = np.zeros((len(L), len(order)), "f4"), [str(n) for n in c["names"]]
            for k in range(c["lid.J"].shape[1]):
                np.add.at(D, (np.arange(len(L)), [order.index(names[a]) for a in c["lid.J"][i, k]]), c["lid.W"][i, k])
            coat.append(split(L, LF, LU, normals(L, LF), D))
        parts = {**faced(joined(coat)), "eye": eyes(level, order, w8), "hair": laid(level, order, w8, False if bare else None), **({"hair_back": laid(level, order, w8, True)} if bare else saddle.parts(level, order))}
        if fold.MANY[level]:
            parts["hair"] = joined([parts["hair"], fold.tufts(level, parts["coat"], parts["hair"], order, TEX, COLS, ROWS, GROW, saddle.covered)])
        one(MOD / ("leopard" + "_bare" * bare + (f"_lod{level}" if level else "") + ".glb"), doc0, blob0, parts)
        say("level", level, {k: len(p["F"]) for k, p in parts.items()}, "together", sum(len(p["F"]) for p in parts.values()), "most corners", max(len(p["P"]) for p in parts.values()))


def bare():
    write(True)


def one(path, doc0, blob0, parts):
    doc = json.loads(json.dumps({k: doc0[k] for k in ("asset", "scene", "scenes", "nodes", "skins")}))
    a = doc0["accessors"][doc0["skins"][0]["inverseBindMatrices"]]
    v = doc0["bufferViews"][a["bufferView"]]
    blob = bytearray(blob0[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]])
    doc["bufferViews"], doc["accessors"] = [{"buffer": 0, "byteOffset": 0, "byteLength": len(blob)}], [{"bufferView": 0, "componentType": 5126, "count": a["count"], "type": "MAT4"}]
    doc["skins"][0]["inverseBindMatrices"] = 0
    doc["asset"]["generator"] = "art/leopard/game.py"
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
        assert np.isfinite(P).all() and np.isfinite(p["N"]).all() and len(P) <= 65535, name
        at = {"POSITION": put(P, "VEC3", 5126, 34962, min=P.min(0).tolist(), max=P.max(0).tolist()), "NORMAL": put(unit(p["N"]).astype("<f4"), "VEC3", 5126, 34962), "TEXCOORD_0": put(p["UV"].astype("<f4"), "VEC2", 5126, 34962),
              "JOINTS_0": put(J, "VEC4", 5121, 34962), "WEIGHTS_0": put(W.astype("<u2"), "VEC4", 5123, 34962, normalized=True)}
        m = {"name": name, "pbrMetallicRoughness": {"metallicFactor": 0, "roughnessFactor": .6}}
        if name.startswith("hair"):
            m |= {"alphaMode": "MASK", "doubleSided": True}
        elif name in ("leather", "cloth", "metal"):
            m["doubleSided"] = True
        prims.append({"attributes": at, "indices": put(p["F"].astype("<u2" if len(P) < 65536 else "<u4").reshape(-1), "SCALAR", 5123, 34963), "material": len(doc["materials"]), "mode": 4})
        doc["materials"].append(m)
    doc["meshes"] = [{"name": "Leopard", "primitives": prims}]
    doc["nodes"].append({"name": "Leopard", "mesh": 0, "skin": 0})
    doc["scenes"][0]["nodes"] = [*doc["scenes"][0]["nodes"], len(doc["nodes"]) - 1]
    glb.write(path, doc, bytes(blob))


if __name__ == "__main__":
    for step in ("skin", "bake", "cards", "write", "bare"):
        if sys.argv[1] in (step, "all"):
            for which in ([w for w in ("coat", "face") if w in sys.argv[2:]] or ("coat", "face")) if step == "bake" else (None,):
                globals()[step](*([which] if which else []))
