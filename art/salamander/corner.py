# SPDX-License-Identifier: MIT
"""At the front corner of each eye the levels fold the thin rim of the socket over itself: a black squiggle of a centimetre in the skin. Here the points of that crumple slide between their neighbours until it lies flat, and the
pictures are evened out where its splinters lay in them (their light was baked for the folds).

  <python with scipy> art/salamander/corner.py <work with lod0.npz ...> <pictures of a coat> [...]          after limbs.py and paint.py, before files.sh. Once, on fresh files: a second time the shape stays, but the pictures lose a
little more of their grain there."""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

AT, FAR = np.array([.350, .967, 2.008]), .0135                  # the crumple's middle on its left side, and how far it reaches, metres
Image.MAX_IMAGE_PIXELS = None


def turns(P, F):
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    N = np.zeros_like(P)
    for k in range(3):
        np.add.at(N, F[:, k], n)
    return N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12), n


def folds(X, G, near):
    """How many triangles there look another way than the skin round them."""
    N, n = turns(X, G)
    long = np.maximum(np.linalg.norm(n, axis=1), 1e-15)
    return int(((n / long[:, None] * N[G].mean(1)).sum(1) < .5)[near[G].any(1)].sum())


def mend(file):
    """-> the triangles that lay in the crumple, as places in the head's picture"""
    q = dict(np.load(file))
    P, N, F = q["head.P"].astype(float), q["head.N"].astype(float), q["head.F"].reshape(-1, 3).astype(int)
    _, one, w = np.unique(P.round(5), axis=0, return_index=True, return_inverse=True)                   # the pictures' seams hold together
    w = w.ravel()
    X, G = P[one].copy(), w[F]
    free = np.linalg.norm(np.abs(X * [1, 0, 0]) + X * [0, 1, 1] - AT, axis=1) < FAR
    part = connected_components(coo_matrix((np.ones(2 * len(G)), (np.r_[G[:, 0], G[:, 1]], np.r_[G[:, 1], G[:, 2]])), (len(X),) * 2), False)[1]
    free &= part == np.bincount(part).argmax()                                                          # the skin alone: lids and eyeballs pass close by
    e = np.unique(np.sort(np.concatenate([G[:, k] for k in ([0, 1], [1, 2], [2, 0])]), 1), axis=0)
    e = e[e[:, 0] != e[:, 1]]
    e = np.concatenate([e, e[:, ::-1]])
    e = e[free[e[:, 0]]]
    many = np.maximum(np.bincount(e[:, 0], minlength=len(X)), 1)[:, None]
    before = folds(X, G, free)
    for _ in range(400):
        S = np.zeros_like(X)
        np.add.at(S, e[:, 0], X[e[:, 1]])
        X = np.where(free[:, None], S / many, X)
    new = turns(X, G)[0]
    m = free[w]
    q["head.P"][m] = X[w][m]
    q["head.N"][m] = new[w][m]
    T = q["head.T"].astype(float)
    t = T[m, :3] - new[w][m] * (T[m, :3] * new[w][m]).sum(1, keepdims=True)                              # its tangents lie on it again
    q["head.T"][m, :3] = t / np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-9)
    np.savez(file, **q)
    print(f"{Path(file).stem}: {free.sum()} points moved, at most {1000 * np.linalg.norm(X - P[one], axis=1).max():.1f} mm; triangles turned away from those round them: {before} before, {folds(X, G, free)} now")
    return q["head.uv"].astype(float)[F[m[F].any(1)]]


def even(folder, where):
    size = Image.open(folder / "head_normal.png").size
    im = Image.new("L", size, 0)
    d = ImageDraw.Draw(im)
    for t in where:
        d.polygon([(u * size[0], (1 - v) * size[1]) for u, v in t], fill=255, outline=255)
    hole = ndimage.binary_dilation(np.asarray(im) > 0, iterations=max(2, size[0] // 1024))
    parts, n = ndimage.label(ndimage.binary_dilation(hole, iterations=8))
    for what in ("albedo", "normal", "orm"):
        path = folder / f"head_{what}.png"
        a = np.asarray(Image.open(path).convert("RGB")).copy()
        for y, x in ndimage.find_objects(parts):
            y, x = slice(max(y.start - 24, 0), y.stop + 24), slice(max(x.start - 24, 0), x.stop + 24)
            h, c = hole[y, x], a[y, x].astype(float)
            if what == "normal":
                c[h] = (128, 128, 255)
                soft = ndimage.gaussian_filter(c, (2, 2, 0))
                c = np.where(ndimage.binary_dilation(h, iterations=2)[..., None], soft, c)
            else:
                k = np.where(h, 0., 1.)
                for s in (4, 8, 16, 32):                                                               # from what lies round it, near things first
                    g = ndimage.gaussian_filter(k, s)
                    v = ndimage.gaussian_filter(c * k[..., None], (s, s, 0)) / np.maximum(g, 1e-9)[..., None]
                    ok = h & (k == 0) & (g > .02)
                    c[ok], k = v[ok], np.where(ok, 1., k)
            a[y, x] = np.clip(np.rint(c), 0, 255)
        Image.fromarray(a).save(path)
    print(f"{folder.name}: {hole.mean():.4%} of the head's pictures in {n} places")


if __name__ == "__main__":
    work = Path(sys.argv[1])
    where = np.concatenate([mend(work / f"lod{k}.npz") for k in range(4)])
    for folder in sys.argv[2:]:
        even(Path(folder), where)
