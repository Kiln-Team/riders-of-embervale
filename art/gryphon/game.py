# SPDX-License-Identifier: MIT
"""The gryphon as the game draws it.

  PY art/gryphon/game.py forms|skin|bake [coat|skin]|write|bare|all [--draft] [--finest] [--coat gold]        PY: a Python with scipy, xatlas, numba, pillow; works in $GRYPHON_OUT/game

forms  the sculpture as finely as it goes (fine.npz) and its feathers in four levels (level0..3.npz): make.py
skin   four levels of the skin under it all (Blender: art/leopard/thin.py), the finest unfolded (xatlas). Two pictures: `coat`, the lion; `skin`, the face and the scaled legs, and small, all that the feathers cover
bake   models/textures/gryphon/{coat,skin}_*.png: every texel asks the hairs, small feathers and scales (paint.py) round its own place in space, so no seam can show
write  models/mounts/gryphon/gryphon.glb and its coarser levels, with tack.py's saddle; the feathers' and the small things' pictures: atlas.py
bare   gryphon_bare.glb and its coarser levels, without it"""
import json
import os
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import numpy as np
from numba import njit
from PIL import Image
from scipy.spatial import cKDTree

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path[:0] = [str(HERE), str(ROOT / "art"), str(ROOT / "art/kit/film")]
import paint  # noqa: E402
import plumage  # noqa: E402
import shape  # noqa: E402
from kit import glb  # noqa: E402
from paint import ramp, srgb, unit  # noqa: E402

OUT = Path(os.environ.get("GRYPHON_OUT", "out/mounts/two/gryphon"))
G, FORGE = OUT / "game", OUT / "work/forge"
TEX, MOD = ROOT / "packs/heights" / "models/textures/gryphon", ROOT / "packs/heights" / "models/mounts/gryphon"
DRAFT, CORES, T0 = "--draft" in sys.argv, int(os.environ.get("CORES", 8)), time.time()
SKIN = (19500, 9000, 4000, 1700)
COAT = sys.argv[sys.argv.index("--coat") + 1] if "--coat" in sys.argv else "gold"
FIRST = "gold"                                                          # its pictures have the plain names; another coat's stand beside them with its own name before


def say(*a):
    print(f"GAME {time.time() - T0:4.0f} s", *a, flush=True)


def normals(P, F):
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    return unit(np.stack([np.bincount(F.ravel(), np.repeat(n[:, k], 3), len(P)) for k in range(3)], 1))


def spread(A, F, rounds, keep=.4):
    i, j, n = F.ravel(), F[:, [1, 2, 0]].ravel(), len(A)
    i, j = np.r_[i, j], np.r_[j, i]
    count = np.maximum(np.bincount(i, minlength=n), 1)[:, None]
    B = A.reshape(n, -1).astype(float)
    for _ in range(rounds):
        B = keep * B + (1 - keep) * np.stack([np.bincount(i, B[j, k], n) for k in range(B.shape[1])], 1) / count
    return B.reshape(A.shape)


def forms():
    py = sys.executable
    G.mkdir(parents=True, exist_ok=True)
    runs = [[py, HERE / "make.py", FORGE, G / "workfine", G / "fine.npz", "--fine", "--no-wings", "--no-plumage"], *([py, HERE / "make.py", FORGE, G / f"work{k}", G / f"level{k}.npz", "--level", str(k)] for k in range(4))]
    with ThreadPoolExecutor(5) as ex:
        list(ex.map(lambda a: subprocess.run(list(map(str, a)), check=True), runs))


class Fine:
    """The sculpture as finely as it goes: places, directions, joints; and for any place near it where that was drawn (shape.settled taken back)."""

    def __init__(self):
        z = np.load(G / "fine.npz", allow_pickle=True)
        self.names = [str(n) for n in z["names"]]
        self.P, self.F, self.D = z["clay.P"].astype(float), z["clay.F"], z["clay.D"].astype(float)
        self.J, self.w = z["clay.J"].astype(int), z["clay.W"].astype(float)
        self.N = normals(self.P, self.F)
        self.S = paint.shares(self.J, self.w, self.names)
        M = shape.settled(shape.body().rig)
        self.B = np.linalg.inv(np.einsum("nk,nkab->nab", self.w, M[self.J]))
        self.t = cKDTree(self.P)

    def full(self):
        W = np.zeros((len(self.P), len(self.names)), "f4")
        np.add.at(W, (np.arange(len(W))[:, None], self.J), self.w)
        return W

    def near(self, A, M, k=8):
        """-> the nearest corners that look the same way, and their shares."""
        d, j = self.t.query(A, k=k, workers=CORES)
        w = 1 / (d + .0015) ** 2 * np.clip((self.N[j] * M[:, None]).sum(2) + .15, 1e-4, 1)
        return j, w / w.sum(1, keepdims=True), d[:, 0]

    def drawn(self, A, j, w):
        Q = np.einsum("nkab,nb->nka", self.B[j][..., :3, :], np.c_[A, np.ones(len(A))])
        return (Q * w[..., None]).sum(1)


def blender(script, *a):
    p = subprocess.run(["blender", "-b", "-t", "6", "--factory-startup", "--python-exit-code", "1", "--python", str(script), "--", *map(str, a)], capture_output=True, text=True)
    print("\n".join(x for x in p.stdout.splitlines() if x.startswith(("THIN", "DREW", "Error", "Trace", "  File"))) + (p.stderr[-2000:] if p.returncode else ""))
    assert p.returncode == 0


def skin():
    import xatlas
    f = Fine()
    R = paint.Regions(f.D, f.S)
    under = np.clip(1 - R.lion - R.front, 0, 1)
    X_ = np.c_[abs(f.D[:, 0]), f.D[:, 1:]]
    lids = ramp(.075 - np.linalg.norm(X_ - shape.EYE, axis=1), 0, .02)
    mouth = ramp(plumage.bald(f.D)[1], -.03, 0)
    keep = np.clip(1.2 * lids + .9 * mouth + .30 * R.tailed + .22 * R.lion + 1. * R.head * (f.D[:, 1] > 2.2) * (f.D[:, 2] > 1.2) + .55 * f.S[:, 0] * R.scale + .85 * R.toe + .55 * R.paw + .45 * R.hind, 0, 1) * (1 - .9 * under)
    thin = ROOT / "art/leopard/thin.py"
    np.savez(G / "thick.npz", **{"skin.P": f.P, "skin.F": f.F, "skin.keep": keep, "skin.goal": np.array([SKIN[0]])})
    blender(thin, G / "thick.npz", G / "thin.npz")
    z = np.load(G / "thin.npz")
    P, F = z["skin.0.P"].astype(float), z["skin.0.F"]
    N = normals(P, F).astype("f4")
    i = f.t.query(P[F].mean(1))[1]
    lion, front = R.lion[i] > .5, (R.front[i] > .3) & (R.lion[i] <= .5)
    UV, C = np.zeros((len(F), 3, 2), "f4"), np.zeros_like(F)
    for shift, sets in ((0, [(lion, 1.)]), (1, [(front, 1.), (~lion & ~front, .36)])):
        a = xatlas.Atlas()
        for m, k in sets:
            a.add_mesh((P * k).astype("f4"), F[m].astype("u4"), N)
        co, po = xatlas.ChartOptions(), xatlas.PackOptions()
        co.max_cost, co.max_iterations = 6.0, 4
        po.resolution, po.padding, po.bilinear, po.create_image = 2048, 5, True, False
        a.generate(co, po)
        for q, (m, _) in enumerate(sets):
            vmap, I, uv = a[q]
            UV[m], C[m] = np.clip(uv[I.astype(int)], 0, 1) + [shift, 0], vmap[I.astype(int)].astype(int)
        say("unfolded", [int(m.sum()) for m, _ in sets], "triangles,", a.chart_count, "pieces")
    kp = keep[f.t.query(P)[1]]
    np.savez(G / "thick2.npz", **{"skin.P": P, "skin.F": C, "skin.UV": UV, "skin.keep": kp * .8, "skin.goal": np.array(SKIN)})
    blender(thin, G / "thick2.npz", G / "levels.npz")
    mended()
    say("levels made")


def mended():
    """Where thinning went over the edge of a piece of the picture, a coarse triangle shows what lies between two pieces. It gets a small spot of the nearest right place instead."""
    z = dict(np.load(G / "levels.npz"))
    P0, F0, U0 = z["skin.0.P"].astype(float), z["skin.0.F"], z["skin.0.UV"].astype(float)
    size, page = 1024, U0[..., 0].mean(1) > 1
    own = [raster(np.where(page[:, None, None] == k, U0 - [k, 0], -9.), size) for k in (0, 1)]
    g = np.array([(a, b, 6 - a - b) for a in range(7) for b in range(7 - a)]) / 6
    n0 = np.cross(P0[F0[:, 1]] - P0[F0[:, 0]], P0[F0[:, 2]] - P0[F0[:, 0]])
    mid, tree = P0[F0].mean(1), [None, None]
    of = [np.flatnonzero(page == k) for k in (0, 1)]
    tree = [cKDTree(mid[q]) for q in of]

    def off(U, X, k):
        """How far the places a triangle's picture shows are from its own, at most (9: shows nothing)."""
        Q = np.einsum("gk,tkd->tgd", g, U - [k, 0])
        i = np.clip((Q * size).astype(int), 0, size - 1)
        t, s = own[k][0][i[..., 1], i[..., 0]], own[k][1][i[..., 1], i[..., 0]].astype(float)
        w = np.stack([1 - s.sum(-1), s[..., 0], s[..., 1]], -1)
        d = np.linalg.norm((P0[F0[t]] * w[..., None]).sum(2) - np.einsum("gk,tkd->tgd", g, X), axis=-1)
        return np.where(t < 0, 9, d)
    for level in (1, 2, 3):
        P, F, U = z[f"skin.{level}.P"].astype(float), z[f"skin.{level}.F"], z[f"skin.{level}.UV"].astype(float)
        X, many = P[F], 0
        n = np.cross(X[:, 1] - X[:, 0], X[:, 2] - X[:, 0])
        size_ = np.linalg.norm(X - X.mean(1, keepdims=True), axis=2).max(1)
        for k in (0, 1):
            mine = np.flatnonzero((U[..., 0].mean(1) > 1) == k)
            bad = mine[(off(U[mine], X[mine], k) > np.maximum(.05, .6 * size_[mine])[:, None]).mean(1) > .08]
            many += len(bad)
            for t in bad:
                c = X[t].mean(0)
                near = of[k][tree[k].query(c, k=24)[1]]
                same = near[(n0[near] @ n[t]) > 0]
                j = same[0] if len(same) else near[0]
                A, u = P0[F0[j]], U0[j]
                E = np.linalg.pinv(np.stack([A[1] - A[0], A[2] - A[0]]).T)
                way = ((E @ (X[t] - c).T).T @ np.stack([u[1] - u[0], u[2] - u[0]]))
                for part in (1, .6, .35, .2, .1, .05):
                    V = u.mean(0) + way * part
                    if (off(V[None], X[t][None], k) < 9).all():
                        break
                U[t] = V
        z[f"skin.{level}.UV"] = U.astype("f4")
        say("level", level, "mended", many, "of", len(F))
    np.savez(G / "levels.npz", **z)


# ------------------------------------------------------------------------------------------------------------------------- pictures
@njit(cache=True)
def _raster(U, size, own, S):
    for t in range(len(U)):
        ax, ay, bx, by, dx, dy = U[t, 0, 0], U[t, 0, 1], U[t, 1, 0], U[t, 1, 1], U[t, 2, 0], U[t, 2, 1]
        det = (bx - ax) * (dy - ay) - (dx - ax) * (by - ay)
        if abs(det) < 1e-9:
            continue
        for y in range(max(0, int(np.floor(min(ay, by, dy)))), min(size - 1, int(np.ceil(max(ay, by, dy)))) + 1):
            for x in range(max(0, int(np.floor(min(ax, bx, dx)))), min(size - 1, int(np.ceil(max(ax, bx, dx)))) + 1):
                s = ((x - ax) * (dy - ay) - (dx - ax) * (y - ay)) / det
                r = ((bx - ax) * (y - ay) - (x - ax) * (by - ay)) / det
                if s > -1e-3 and r > -1e-3 and s + r < 1.001:
                    own[y, x], S[y, x, 0], S[y, x, 1] = t, s, r


def raster(UV, size):
    """For every texel the triangle that owns it (-1: none) and its shares."""
    own, S = np.full((size, size), -1, "i4"), np.zeros((size, size, 2), "f4")
    _raster(UV * size - .5, size, own, S)
    return own, S


def bleed(A, have, times):
    A, have = A.copy(), have.copy()
    for _ in range(times):
        for ax, by in ((0, 1), (0, -1), (1, 1), (1, -1)):
            at = np.nonzero(~have & np.roll(have, by, ax))
            of = tuple((k - by) % A.shape[ax] if i == ax else k for i, k in enumerate(at))
            A[at], have[at] = A[of], True
    return A


def save(name, a, colour=False):
    TEX.mkdir(parents=True, exist_ok=True)
    if colour:
        a = np.concatenate([srgb(a[..., :3]), a[..., 3:]], -1)
        name = name if COAT == FIRST else f"{COAT}_{name}"
    elif COAT != FIRST:
        return                                                          # shape and gloss are the first coat's
    Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype("u1")).save(TEX / name)


def tangents(P, F, UV, N):
    """The picture's own directions at every corner of every triangle, evened over the corners that share place and picture."""
    e1, e2 = P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]
    d1, d2 = UV[:, 1] - UV[:, 0], UV[:, 2] - UV[:, 0]
    det = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]
    r = np.where(abs(det) < 1e-12, 0, 1 / np.where(abs(det) < 1e-12, 1, det))[:, None]
    T = unit((e1 * d2[:, 1:] - e2 * d1[:, 1:]) * r).repeat(3, 0)
    key = np.unique(np.c_[F.ravel(), np.round(UV.reshape(-1, 2) * 16384).astype(int)], axis=0, return_inverse=True)[1].ravel()
    S = np.stack([np.bincount(key, T[:, k]) for k in range(3)], 1)[key]
    n = N[F].reshape(-1, 3)
    return unit(S - n * (S * n).sum(1, keepdims=True)).reshape(-1, 3, 3), np.sign(det)


def curve(X, n):
    """Strands told at five even places -> at n: places, ways, shares."""
    t = (np.arange(n) + .5) / n
    k = np.clip((t * 4).astype(int), 0, 3)
    w = (t * 4 - k)[None, :, None]
    return X[:, k] * (1 - w) + X[:, k + 1] * w, unit(X[:, k + 1] - X[:, k]), t


def strands(which, f, R, C):
    """What grows on the skin that this picture shows."""
    rng = np.random.default_rng(4)
    k = .35 if DRAFT else 1
    if which == "coat":
        return paint.fur(C, f.P, f.F, f.N, f.D, R, int(480000 * k), rng)
    body = np.clip(1 - R.scale - R.cere, 0, 1)
    face = body * R.head * ramp(f.D[:, 1], 2.24, 2.28) * ramp(f.D[:, 2], 1.18, 1.24) * (1 - R.lids)
    small = paint.down(C, f.P, f.F, f.N, f.D, face * ramp(1.42 - f.D[:, 2], -.03, .05), .0085, (.028, .0066), 14, rng, .84, .45, .09)
    tiny = paint.down(C, f.P, f.F, f.N, f.D, face * ramp(f.D[:, 2], 1.36, 1.42), .0052, (.017, .0040), 9, rng, .92, .45, .09)
    big = paint.down(C, f.P, f.F, f.N, f.D, body * (R.lion < .9) * (face < .5), .030, (.075, .022), 22, rng, .62, 1., .09)
    lion = paint.fur(C, f.P, f.F, f.N, f.D, R, int(60000 * k), rng)
    return {a: np.concatenate([q[a] for q in (small, tiny, big, lion)]) for a in small}


def bake(which):
    C = paint.COATS[COAT]
    f = Fine()
    R = paint.Regions(f.D, f.S)
    z = np.load(G / "levels.npz")
    P, F, UV = z["skin.0.P"].astype(float), z["skin.0.F"], z["skin.0.UV"].astype(float)
    N = normals(P, F)
    mine = (UV[..., 0].mean(1) > 1) == (which == "skin")
    F, UV = F[mine], UV[mine] - [which == "skin", 0]
    size = 2048 if DRAFT else 4096
    own, S = raster(UV, size)
    yy, xx = np.nonzero(own >= 0)
    t, s = own[yy, xx], S[yy, xx]
    w = np.c_[1 - s.sum(1), s][..., None]
    T, hand = tangents(P, F, UV, N)
    A0, M0, U0 = (P[F[t]] * w).sum(1), unit((N[F[t]] * w).sum(1)), unit((T[t] * w).sum(1))
    say(which, len(t), "texels of", round(float(1000 * np.sqrt(np.linalg.norm(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), axis=1).sum() / 2 / len(t))), 2), "mm")
    q = strands(which, f, R, C)
    say(len(q["X"]), "hairs and barbs")
    Y, D, H, W = [], [], [], []
    for lo, hi, m in ((0, .008, 4), (.008, .02, 7), (.02, .045, 13), (.045, 9, 24)):
        k = np.flatnonzero((q["long"] >= lo) & (q["long"] < hi))
        p, d, h = curve(q["X"][k], m)
        Y.append(p.reshape(-1, 3).astype("f4")), D.append(d.reshape(-1, 3).astype("f4")), H.append(np.tile(h, len(k)).astype("f4")), W.append(np.repeat(k, m).astype("i4"))
    Y, D, H, W = map(np.concatenate, (Y, D, H, W))
    tree = cKDTree(Y, leafsize=24, balanced_tree=False, compact_nodes=False)
    say(len(Y), "places on them")
    hollow = sum(k * ramp(((spread(f.P, f.F, n) - f.P) * f.N).sum(1), 0, deep) for n, deep, k in ((6, .0010, .5), (40, .0045, .5), (160, .014, .4)))
    hollow = hollow * (1 - .9 * shape.flank(f.D))                                                      # the fold before the thigh opens when the leg goes back: no shadow may be painted into it
    lead = R.scales() if which == "skin" else None
    Cs, V, E, Ro = np.zeros((len(t), 3), "f4"), np.zeros((len(t), 3), "f4"), np.zeros(len(t), "f4"), np.full(len(t), .84, "f4")
    chunk = 250000

    def part(a):
        i = slice(a, a + chunk)
        A, M = A0[i], M0[i]
        j, w, _ = f.near(A, M)
        up = ((f.P[j] - A[:, None]) * f.N[j]).sum(2)
        M = unit((f.N[j] * w[..., None]).sum(1))
        A = A + M * np.clip((up * w).sum(1), -.02, .02)[:, None]
        E[i] = (hollow[j] * w).sum(1)
        d, j2 = tree.query(A, k=18, workers=1)
        v = Y[j2] - A[:, None]
        high = (v * M[:, None]).sum(-1)
        side = v - M[:, None] * high[..., None]
        along = (side * D[j2]).sum(-1)
        off = side - D[j2] * along[..., None]
        wide = q["wide"][W[j2]]
        far = np.linalg.norm(off, axis=-1) / np.maximum(wide * .62, .0006)
        inside = (q["n"][W[j2]] * M[:, None]).sum(-1) < .1
        score = np.clip(high, -.012, .012) / .010 - .85 * far ** 2 - .10 * np.abs(along) / .004 - 5 * inside
        o = np.argsort(-score, 1)[:, :3]
        g = np.take_along_axis(score, o, 1)
        g = np.exp(np.clip((g - g[:, :1]) * 5, -12, 0))
        g /= g.sum(1, keepdims=True)
        pick = lambda B: np.take_along_axis(B, o.reshape(o.shape + (1,) * (B.ndim - 2)), 1)  # noqa: E731
        e, h, dd, oo = pick(W[j2]), pick(H[j2]), pick(D[j2]), pick(off)
        light = .58 + .46 * ramp(h, .0, .60) if which == "skin" else .56 + .54 * ramp(h, .0, .70)
        c = (q["colour"][e] * (light * g)[..., None]).sum(1)
        m = unit(M[:, None] - dd * (dd * M[:, None]).sum(-1, keepdims=True)) - (.55 if which == "skin" else .95) * oo / np.maximum(q["wide"][e] * .5, .0007)[..., None]
        n = unit((m * g[..., None]).sum(1) + (.75 if which == "skin" else .38) * M)
        r = np.full(len(A), .84)
        if which == "skin":
            Dr = f.drawn(A, j, w)
            c, n, r = R.at(Dr, (f.S[j] * w[..., None]).sum(1)).skins(C, lead, Dr, c, n, r, M, d[:, 0], E[i])
        Cs[i], V[i], Ro[i] = c, n, r
    with ThreadPoolExecutor(CORES) as ex:
        list(ex.map(part, range(0, len(t), chunk)))
    say("asked")
    B = np.cross(M0, U0) * hand[t][:, None]
    L = np.stack([(V * U0).sum(1), (V * B).sum(1), (V * M0).sum(1)], 1)
    L[:, 2] = np.maximum(L[:, 2], .15)
    have, pics = own >= 0, []
    for v in (Cs * (1 - .45 * np.clip(E, 0, 1) ** 1.2)[:, None], L, np.stack([1 - .6 * np.clip(E, 0, 1), Ro], 1)):
        a = np.zeros((size, size, v.shape[1]), "f4")
        a[yy, xx] = v
        a = bleed(a, have, 14)
        pics.append(a.reshape(size // 2, 2, size // 2, 2, -1).mean((1, 3)))
    save(f"{which}_albedo.png", pics[0], True)
    save(f"{which}_normal.png", unit(pics[1]) * [1, -1, 1] * .5 + .5)                          # v runs down in a picture; the green of a normal picture runs up
    save(f"{which}_orm.png", np.stack([pics[2][..., 0], pics[2][..., 1], 0 * pics[2][..., 0]], -1))
    say(which, "painted")


# ------------------------------------------------------------------------------------------------------------------------- the files
def joints():
    doc, blob = glb.read(ROOT / "packs/heights" / "mounts/drafts/gryphon.glb")
    return doc, blob, [doc["nodes"][i]["name"] for i in doc["skins"][0]["joints"]]


def weighed(J, w, names, order):
    """Shares by joint as the model's own skeleton counts them -> [n, joints]."""
    W = np.zeros((len(J), len(order)), "f4")
    to = np.array([order.index(n) for n in names])
    np.add.at(W, (np.arange(len(J))[:, None], to[J.astype(int)]), w)
    return W


def four(D):
    J = np.argsort(-D, 1, kind="stable")[:, :4]
    W = np.maximum(np.take_along_axis(D, J, 1).astype(float), 0)
    I = np.floor(W / np.maximum(W.sum(1, keepdims=True), 1e-9) * 65535 + .5).astype(int)
    I[:, 0] += 65535 - I.sum(1)
    return np.where(I > 0, J, 0).astype("u1"), I.astype("u2")


def joined(parts):
    parts = [p for p in parts if len(p["F"])]
    at = np.cumsum([0] + [len(p["P"]) for p in parts])
    return {k: np.concatenate([p[k] + (a if k == "F" else 0) for p, a in zip(parts, at)]) for k in parts[0]}


def split(P, F, UV, N, D):
    """One corner for every place with its own spot in the picture."""
    key = np.c_[F.ravel(), np.round(UV.reshape(-1, 2) * 65536).astype(int)]
    _, i, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
    v = F.ravel()[i]
    return dict(P=P[v], N=N[v], UV=UV.reshape(-1, 2)[i], D=D[v], F=inv.reshape(-1, 3))


def write(bare=False):
    sys.modules.setdefault("game", sys.modules[__name__])                      # the parts' own script asks this one
    import atlas
    doc0, blob0, order = joints()
    f, z = Fine(), np.load(G / "levels.npz")
    Wf, C = weighed(f.J, f.w, f.names, order), paint.COATS[COAT]
    MOD.mkdir(parents=True, exist_ok=True)
    for level in range(1 if "--finest" in sys.argv else 4):
        P, F, U = z[f"skin.{level}.P"].astype(float), z[f"skin.{level}.F"], z[f"skin.{level}.UV"].astype(float)
        N = normals(P, F)
        j, w, _ = f.near(P, N)
        Np = unit((f.N[j] * w[..., None]).sum(1))                       # the sculpture's own directions, or the triangles show in the light
        N = np.where((((Np * N).sum(1) > .5) | (np.linalg.norm(N, axis=1) < .5))[:, None], Np, N)          # none of its own: a fold between two scales, paper-thin, whose two sides cancel each other
        m = split(P, F, U, N, (Wf[j] * w[..., None]).sum(1))
        parts, front = {}, m["UV"][m["F"], 0].mean(1) > 1
        for name, pick in (("coat", ~front), ("skin", front)):
            use, I = np.unique(m["F"][pick], return_inverse=True)
            parts[name] = {k: m[k][use] for k in ("P", "N", "UV", "D")} | {"F": I.reshape(-1, 3)}
            parts[name]["UV"] = np.clip(parts[name]["UV"] - [name == "skin", 0], 0, 1)
        parts |= atlas.parts(level, C, order, np.load(G / f"level{level}.npz", allow_pickle=True), bare, parts["coat"])
        one(MOD / ("gryphon" + f"-{COAT}" * (COAT != FIRST) + "_bare" * bare + (f"_lod{level}" if level else "") + ".glb"), doc0, blob0, parts)
        say("level", level, {k: len(p["F"]) for k, p in parts.items()}, "together", sum(len(p["F"]) for p in parts.values()), "most corners", max(len(p["P"]) for p in parts.values()))


def one(path, doc0, blob0, parts):
    doc = json.loads(json.dumps({k: doc0[k] for k in ("asset", "scene", "scenes", "nodes", "skins")}))
    a = doc0["accessors"][doc0["skins"][0]["inverseBindMatrices"]]
    v = doc0["bufferViews"][a["bufferView"]]
    blob = bytearray(blob0[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]])
    doc["bufferViews"], doc["accessors"] = [{"buffer": 0, "byteOffset": 0, "byteLength": len(blob)}], [{"bufferView": 0, "componentType": 5126, "count": a["count"], "type": "MAT4"}]
    doc["skins"][0]["inverseBindMatrices"] = 0
    doc["asset"]["generator"] = "art/gryphon/game.py"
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
        if "C" in p:
            c = np.c_[np.clip(p["C"], 0, 1), np.ones(len(P))]
            at["COLOR_0"] = put((c * 65535 + .5).astype("<u2"), "VEC4", 5123, 34962, normalized=True)
        m = {"name": name, "pbrMetallicRoughness": {"metallicFactor": 0, "roughnessFactor": .8}}
        if name in ("plume", "feather"):
            m |= {"alphaMode": "MASK", "doubleSided": True}
        elif name in ("leather", "cloth", "metal"):
            m["doubleSided"] = True
        prims.append({"attributes": at, "indices": put(p["F"].astype("<u2").reshape(-1), "SCALAR", 5123, 34963), "material": len(doc["materials"]), "mode": 4})
        doc["materials"].append(m)
    doc["meshes"] = [{"name": "Gryphon", "primitives": prims}]
    doc["nodes"].append({"name": "Gryphon", "mesh": 0, "skin": 0})
    doc["scenes"][0]["nodes"] = [*doc["scenes"][0]["nodes"], len(doc["nodes"]) - 1]
    glb.write(path, doc, bytes(blob))


if __name__ == "__main__":
    for step in ("forms", "skin", "bake", "write", "bare"):
        if sys.argv[1] in (step, "all"):
            if step == "bake":
                for which in [w for w in ("coat", "skin") if w in sys.argv[2:]] or ("coat", "skin"):
                    bake(which)
            elif step == "bare":
                write(True)
            else:
                globals()[step]()
