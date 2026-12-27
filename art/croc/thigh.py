#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""The scales on the crocodile's thighs: python3 art/croc/thigh.py BONES.npz [OUT] (from the repository's root; BONES: every clip's joints, 15 pictures a second, as out/mounts/armour/croc/work/take.py writes them).

On the thigh the scales were soft and smeared round the leg, beside the crisp ones of belly and shin, and every gait pulled them longer still. Here the outside of each thigh is unfolded flat, with the lengths its skin has
on average between standing and the gaits (so that a scale is round when the animal walks, not when it is laid out), and four strips of the flank's own scales are laid on it, each cut to the next where they differ least:
colour, relief and roughness of the flank, the thigh's own colour in the large. At knee, groin and hip the new skin fades into the old. Only the thigh's part of the hide's three pictures changes; the model, its places in
the picture and everything else stay. Run again it lays the same scales on the same places."""
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "art")]
from kit import glb                                                                            # noqa: E402

MODEL, PICTURES = ROOT / "models/mounts/croc/croc.glb", ROOT / "art/full/models/textures/croc"
WHAT = ("albedo", "normal", "orm")
PX, SIZE = .002, 2048                                                                         # metres to a dot of the flat sheet; dots of the picture
GAITS = ("walk", "trot", "trot_fast", "gallop")
FLANK = (-.9, .9, .64, .98)                                                                   # z and y of the strip whose scales are taken
BURIED, KNEE, OUTWARD = 3, .38, .05                                                           # rows of the leg's rim that lie in the body; share of the shin's joints; how far a face looks out
FADE, LARGE = .07, .035 / PX                                                                  # metres; the thigh's own colour in the large
UP = -1                                                                                       # green in the normal picture points against the picture's rows


def pieces(n, edges):
    """The number of the piece each corner belongs to."""
    top = np.arange(n)
    while True:
        low = np.minimum(top[edges[:, 0]], top[edges[:, 1]])
        new = top.copy()
        np.minimum.at(new, edges[:, 0], low)
        np.minimum.at(new, edges[:, 1], low)
        new = new[new]
        if (new == top).all():
            return top
        top = new


def sides(G):
    return np.sort(np.vstack([G[:, [0, 1]], G[:, [1, 2]], G[:, [2, 0]]]), 1)


def blur(a, s):
    r = int(3 * s + 1)
    k = np.exp(-.5 * (np.arange(-r, r + 1) / s) ** 2)
    k /= k.sum()
    for ax in (0, 1):
        b = np.pad(np.asarray(a, float), [(r, r) if i == ax else (0, 0) for i in range(a.ndim)], mode="reflect" if a.shape[ax] > r else "symmetric")
        n, wide = b.shape[ax], [1] * a.ndim
        wide[ax] = -1
        b = np.fft.irfft(np.fft.rfft(b, n, axis=ax) * np.fft.rfft(np.roll(np.pad(k, (0, n - len(k))), -r)).reshape(wide), n, axis=ax)
        a = np.take(b, np.arange(r, r + a.shape[ax]), axis=ax)
    return a


def grab(a, x, y):
    """The picture's values between its dots."""
    h, w = a.shape[:2]
    i, j = np.floor(x).astype(int), np.floor(y).astype(int)
    fx, fy = (x - i)[..., None], (y - j)[..., None]
    g = lambda p, q: a[np.clip(q, 0, h - 1), np.clip(p, 0, w - 1)]
    return (g(i, j) * (1 - fx) + g(i + 1, j) * fx) * (1 - fy) + (g(i, j + 1) * (1 - fx) + g(i + 1, j + 1) * fx) * fy


def dots(q, w, h, edge=.02):
    """The dots of a triangle in a picture and what share each of its corners has in them."""
    (ax, ay), (bx, by), (cx, cy) = q
    d = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax)
    i0, i1, j0, j1 = max(0, int(np.ceil(q[:, 0].min() - .5))), min(w - 1, int(q[:, 0].max() + .5)), max(0, int(np.ceil(q[:, 1].min() - .5))), min(h - 1, int(q[:, 1].max() + .5))
    if abs(d) < 1e-9 or i1 < i0 or j1 < j0:
        return None
    i, j = np.meshgrid(np.arange(i0, i1 + 1), np.arange(j0, j1 + 1))
    u, v = ((cx - bx) * (j - by) - (cy - by) * (i - bx)) / d, ((ax - cx) * (j - cy) - (ay - cy) * (i - cx)) / d
    t = 1 - u - v
    ok = (u >= -edge) & (v >= -edge) & (t >= -edge)
    return i[ok], j[ok], np.stack([u[ok], v[ok], t[ok]], 1)


def slopes(n):
    """How the skin rises along the picture's columns and rows, from the normal picture."""
    n = n / 127.5 - 1
    z = np.sqrt(np.clip(1 - n[..., 0] ** 2 - n[..., 1] ** 2, .04, 1))
    return np.stack([-n[..., 0] / z, -n[..., 1] / z * UP], -1)


class Hide:
    """The crocodile's skin, without what close_skin.py put behind it."""
    def __init__(s, bones):
        doc, blob = glb.read(MODEL)
        p = next(p for p in doc["meshes"][0]["primitives"] if doc["materials"][p["material"]]["name"] == "hide")
        a = {k: np.asarray(glb.numbers(doc, blob, i, k in ("TEXCOORD_0", "WEIGHTS_0"))) for k, i in p["attributes"].items()}
        s.F = np.asarray(glb.numbers(doc, blob, p["indices"])).reshape(-1, 3).astype(int)[:json.loads(Path(__file__).with_name("folds.json").read_text())[""]["faces"]]
        s.P, s.UV = a["POSITION"].astype(float), a["TEXCOORD_0"].astype(float)
        s.B = np.load(bones)
        s.names = [str(j) for j in s.B["joints"]]
        s.J = np.array([s.names.index(doc["nodes"][j]["name"]) for j in doc["skins"][0]["joints"]])[a["JOINTS_0"].astype(int)]
        s.W = a["WEIGHTS_0"].astype(float)
        s.W /= s.W.sum(1, keepdims=True)
        s.at = np.unique(np.round(s.P / 1e-5).astype("i8"), axis=0, return_inverse=True)[1].ravel()      # corners on one place count as one
        s.G = s.at[s.F]
        s.n = s.at.max() + 1
        s.X = np.zeros((s.n, 3))
        s.X[s.at] = s.P
        top = pieces(s.n, np.unique(sides(s.G), axis=0))[s.G[:, 0]]
        s.big, s.C = np.bincount(top)[top], s.P[s.F].mean(1)

    def flank(s, side, pics):
        """The strip of the flank seen from its side: colour, relief (metres up for a metre along columns and rows), roughness."""
        z0, z1, y0, y1 = FLANK
        w, h = int((z1 - z0) / PX), int((y1 - y0) / PX)
        near, uv, face = np.full((h, w), -9.), np.zeros((h, w, 2)), np.full((h, w), -1)
        p = s.P[s.F]
        q = np.stack([(z1 - p[..., 2]) / PX, (y1 - p[..., 1]) / PX], -1)
        for k in np.flatnonzero((s.big > 4000) & (p[..., 0].max(1) * side > 0 if side > 0 else p[..., 0].min(1) < 0) & (q[..., 0].max(1) >= 0) & (q[..., 0].min(1) <= w) & (q[..., 1].max(1) >= 0) & (q[..., 1].min(1) <= h)):
            if (r := dots(q[k], w, h, 1e-6)) is None:
                continue
            i, j, b = r
            x = b @ p[k, :, 0] * side
            m = x > near[j, i]
            i, j, b = i[m], j[m], b[m]
            near[j, i], uv[j, i], face[j, i] = x[m], b @ s.UV[s.F[k]], k
        assert (face >= 0).all()
        t = s.UV[s.F] * SIZE
        Q, T = (np.stack([v[:, 1] - v[:, 0], v[:, 2] - v[:, 0]], -1) for v in (q, t))
        ok = abs(np.linalg.det(Q)) > 1e-9
        turn = np.zeros((len(p), 2, 2))
        turn[ok] = T[ok] @ np.linalg.inv(Q[ok])
        metre = np.sqrt(np.linalg.norm(np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]), axis=1) / (abs(np.linalg.det(T)) + 1e-12))
        x, y = uv[..., 0] * SIZE - .5, uv[..., 1] * SIZE - .5
        rise = np.einsum("...ab,...a->...b", turn[face], slopes(grab(pics[1], x, y)) * metre[face][..., None]) / PX
        return grab(pics[0], x, y), rise, grab(pics[2], x, y)

    def thigh(s, side):
        """The outside of a thigh as one piece without holes: its faces, places, rim, and the lengths of its sides between standing and the gaits."""
        G, X = s.G, s.X
        leg = (s.big > 2000) & (s.big < 4000) & (s.C[:, 2] < 0) & (s.C[:, 0] * side > 0)
        shin = np.zeros(s.n)
        shin[s.at] = (s.W * np.isin(s.J, [i for i, n in enumerate(s.names) if any(x in n for x in ("lower_leg", "foot", "toe"))])).sum(1)
        N = np.cross(s.P[s.F[:, 1]] - s.P[s.F[:, 0]], s.P[s.F[:, 2]] - s.P[s.F[:, 0]])
        N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-12
        n = np.zeros((s.n, 3))
        for i in range(3):
            np.add.at(n, G[:, i], N)
        out = n / (np.linalg.norm(n, axis=1, keepdims=True) + 1e-12) @ (np.array([side * .93, .3, 0]) / np.linalg.norm([.93, .3]))
        E, c = np.unique(sides(G[leg]), axis=0, return_counts=True)
        row = np.full(s.n, 99)
        row[E[c == 1].ravel()] = 0
        for _ in range(11):
            t = row[E].min(1) + 1
            np.minimum.at(row, E[:, 0], t)
            np.minimum.at(row, E[:, 1], t)
        good = leg & (row[G].min(1) >= BURIED) & (shin[G].mean(1) < KNEE) & (out[G].mean(1) > OUTWARD)

        def split(sel):
            k = np.flatnonzero(sel)
            which = np.unique(sides(G[k]), axis=0, return_inverse=True)[1].ravel()
            o = np.argsort(which, kind="stable")
            m = which[o][1:] == which[o][:-1]
            part = pieces(len(k), np.stack([o[:-1][m] % len(k), o[1:][m] % len(k)], 1))
            return k, part == np.bincount(part).argmax()
        for _ in range(8):                                                                    # the biggest piece, its holes filled, no corner where it only touches itself
            k, main = split(good)
            good[:] = False
            good[k[main]] = True
            k, main = split(leg & ~good)
            good[k[~main]] = True
            E, c = np.unique(sides(G[good]), axis=0, return_counts=True)
            rim = E[c == 1]
            bad = np.flatnonzero(np.bincount(rim.ravel(), minlength=s.n) > 2)
            if not len(bad):
                break
            good |= leg & np.isin(G, bad).any(1)
        k = np.flatnonzero(good)
        V, T = np.unique(G[k], return_inverse=True)
        T, x = T.reshape(-1, 3), X[V]
        next_ = {}
        for a, b in np.searchsorted(V, rim):
            next_.setdefault(a, []).append(b)
            next_.setdefault(b, []).append(a)
        ring, last = [min(next_)], None
        while True:
            a = next(b for b in next_[ring[-1]] if b != last)
            last = ring[-1]
            if a == ring[0]:
                break
            ring.append(a)
        assert len(ring) == len(rim)
        ends = np.stack([T[:, [1, 2]], T[:, [2, 0]], T[:, [0, 1]]], 1)
        long_ = lambda q: np.linalg.norm(q[ends[..., 0]] - q[ends[..., 1]], axis=2)
        w = np.zeros((s.n, len(s.names)))
        for i in range(4):
            np.add.at(w, (s.at, s.J[:, i]), s.W[:, i])
        w = w[V] / w[V].sum(1, keepdims=True)
        gait = []
        for g in GAITS:
            for b in s.B[g][::3].astype(float):
                t = np.tensordot(w, b, 1)
                gait.append(long_(np.einsum("nab,nb->na", t[:, :, :3], x) + t[:, :, 3]) ** 2)
        return k, T, x, np.array(ring), np.sqrt(.45 * long_(x) ** 2 + .55 * np.mean(gait, 0))


def flat(T, x, ring, le, times=400):
    """Unfolds the piece: each triangle keeps its lengths as well as its neighbours let it."""
    n = len(x)
    a, b, c = le.T
    c = np.minimum(c, (a + b) * .999)
    a = np.minimum(a, (b + c) * .999)
    b = np.minimum(b, (a + c) * .999)
    px = (b * b + c * c - a * a) / (2 * c)
    py = np.sqrt(np.maximum(b * b - px * px, 1e-10))
    R = np.zeros((len(T), 3, 2))
    R[:, 1, 0], R[:, 2, 0], R[:, 2, 1] = c, px, py
    cot = np.maximum(np.stack([b * b + c * c - a * a, a * a + c * c - b * b, a * a + b * b - c * c], 1) / (2 * (c * py)[:, None]), .02)
    pairs, L = [(1, 2, 0), (2, 0, 1), (0, 1, 2)], np.zeros((n, n))
    for i, j, o in pairs:
        w = cot[:, o] / 2
        for u, v, f in ((i, j, -1), (j, i, -1), (i, i, 1), (j, j, 1)):
            np.add.at(L, (T[:, u], T[:, v]), f * w)
    d = np.linalg.norm(x[ring] - x[np.roll(ring, -1)], axis=1)
    turn = 2 * np.pi * np.concatenate([[0], np.cumsum(d)[:-1]]) / d.sum()
    Y, free = np.zeros((n, 2)), np.setdiff1d(np.arange(n), ring)
    Y[ring] = np.stack([np.cos(turn), np.sin(turn)], 1) * np.sqrt((c * py).sum() / 2 / np.pi)
    Y[free] = np.linalg.solve(L[np.ix_(free, free)], -L[np.ix_(free, ring)] @ Y[ring])
    e1, e2 = Y[T[:, 1]] - Y[T[:, 0]], Y[T[:, 2]] - Y[T[:, 0]]
    if np.median(e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]) < 0:
        Y[:, 1] *= -1
    Q = np.linalg.inv(L + 1 / n)
    for _ in range(times):
        S = sum(np.einsum("k,ka,kb->kab", cot[:, o], R[:, i] - R[:, j], Y[T[:, i]] - Y[T[:, j]]) for i, j, o in pairs)
        U, _, Vt = np.linalg.svd(S)
        D = np.ones((len(T), 2))
        D[:, 1] = np.sign(np.linalg.det(U @ Vt))
        turn = np.einsum("kba,kb,kcb->kac", Vt, D, U)
        r = np.zeros((n, 2))
        for i, j, o in pairs:
            v = np.einsum("k,kab,kb->ka", cot[:, o] / 2, turn, R[:, i] - R[:, j])
            np.add.at(r, T[:, i], v)
            np.add.at(r, T[:, j], -v)
        Y = Q @ r
    kept = np.linalg.norm(Y[T[:, [1, 2, 0]]] - Y[T[:, [2, 0, 1]]], axis=2) / le
    print("  unfolded:", len(T), "triangles, lengths kept (5, 50, 95 %)", np.percentile(kept, [5, 50, 95]).round(2))
    return Y


def turned(strip, first, wide, left, down):
    """A piece of a strip, mirrored or upside down, so that nobody sees it is the same one twice."""
    c, g, o = (x[:, first:first + wide] for x in strip)
    if left:
        c, g, o = c[:, ::-1], g[:, ::-1] * [-1, 1], o[:, ::-1]
    if down:
        c, g, o = c[::-1], g[::-1] * [1, -1], o[::-1]
    return c, g, o


def sewn(strips, over=26):
    """Strips one under the other, each pair cut along the line where they differ least."""
    A = strips[0]
    for B in strips[1:]:
        h, w = A[0].shape[:2]
        x, y = (np.dstack([c / 40, g * 3, o / 80]) for c, g, o in (A, B))
        way = ((x[h - over:] - y[:over]) ** 2).sum(2)
        for i in range(1, w):
            q = np.pad(way[:, i - 1], 1, constant_values=1e9)
            way[:, i] += np.minimum(np.minimum(q[:-2], q[1:-1]), q[2:])
        cut = np.empty(w, int)
        cut[-1] = way[:, -1].argmin()
        for i in range(w - 2, -1, -1):
            lo = max(0, cut[i + 1] - 1)
            cut[i] = lo + way[lo:cut[i + 1] + 2, i].argmin()
        f = np.clip((np.arange(over)[:, None] - cut[None] + 1.5) / 3, 0, 1)[..., None]
        A = tuple(np.vstack([a[:h - over], a[h - over:] * (1 - f) + b[:over] * f, b[over:]]) for a, b in zip(A, B))
    crisp = lambda a, k: a + k * (a - blur(a, 1.6))                                           # laid over twice it went a little soft
    return crisp(A[0], .9), crisp(A[1], .9), crisp(A[2], .6)


def lay(s, side, pics, new, done, wide=620):
    k, T, x, ring, le = s.thigh(side)
    Y = flat(T, x, ring, le)
    a, b = Y[ring], Y[np.roll(ring, -1)]
    d = b - a
    t = np.clip(((Y[:, None] - a) * d).sum(2) / (d * d).sum(1), 0, 1)
    share = np.clip(np.sqrt(((Y[:, None] - a - t[..., None] * d) ** 2).sum(2)).min(1) / FADE, 0, 1)
    share = share * share * (3 - 2 * share)                                                   # 0 at the rim of the piece, 1 from FADE on
    mine, other = s.flank(side, pics), s.flank(-side, pics)
    col, rise, orm = sewn([turned(other, 280, wide, 0, 0), turned(mine, 0, wide, 0, 0), turned(other, 0, wide, 1, 0), turned(mine, 280, wide, 1, 1)])
    h = len(col)
    S = (Y - (Y.max(0) + Y.min(0)) / 2) / PX + [wide / 2, h / 2]
    at = s.UV[s.F[k]] * SIZE - .5
    own, there = np.zeros((h, wide, 6)), np.zeros((h, wide, 1))
    for f, t in zip(T, at):
        if (r := dots(S[f], wide, h)) is not None:
            i, j, b = r
            p = b @ t
            own[j, i], there[j, i] = np.hstack([grab(pics[0], *p.T), grab(pics[2], *p.T)]), 1
    own = blur(own, LARGE) / np.maximum(blur(there, LARGE), 1e-3)
    soft = lambda r: np.where(r > 1, 1 + .45 * np.tanh((r - 1) / .45), 1 - .62 * np.tanh((1 - r) / .62))
    col, orm = np.clip(own[..., :3] * soft(col / np.maximum(blur(col, LARGE), 1)), 0, 255), np.clip(orm - blur(orm, LARGE) + own[..., 3:], 0, 255)
    for f, t in zip(T, at):
        if (r := dots(t, SIZE, SIZE)) is None:
            continue
        i, j, b = r
        p, w = b @ S[f], (b @ share[f])[:, None]
        new[0][j, i], new[2][j, i] = pics[0][j, i] * (1 - w) + grab(col, *p.T) * w, pics[2][j, i] * (1 - w) + grab(orm, *p.T) * w
        e = np.stack([t[1] - t[0], t[2] - t[0]], 1)
        metre = np.sqrt(np.linalg.norm(np.cross(x[f][1] - x[f][0], x[f][2] - x[f][0])) / abs(np.linalg.det(e)))
        up = grab(rise, *p.T) @ (np.stack([S[f][1] - S[f][0], S[f][2] - S[f][0]], 1) * PX @ np.linalg.inv(e)) / metre
        up = slopes(pics[1][j, i]) * (1 - w) + up * w
        n = np.stack([-up[:, 0], -up[:, 1] * UP], 1) / np.sqrt(1 + (up ** 2).sum(1, keepdims=True))
        z = pics[1][j, i].copy()
        z[:, :2] = (n + 1) * 127.5
        new[1][j, i] = np.where(w > 0, z, pics[1][j, i])
        done[j, i] |= w[:, 0] > 0


def main(bones, out):
    s = Hide(bones)
    pics = [np.asarray(Image.open(PICTURES / f"hide_{x}.png").convert("RGB")).astype(float) for x in WHAT]
    new, done, used = [p.copy() for p in pics], np.zeros((SIZE, SIZE), bool), np.zeros((SIZE, SIZE), bool)
    for side in (1, -1):
        lay(s, side, pics, new, done)
    for f in s.F:
        if (r := dots(s.UV[f] * SIZE - .5, SIZE, SIZE)) is not None:
            used[r[1], r[0]] = True
    for _ in range(8):                                                                        # round each island its last dots run on
        for way in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            m = np.roll(done, way, (0, 1)) & ~done & ~used
            for a in new:
                a[m] = np.roll(a, way, (0, 1))[m]
            done |= m
    for x, a, b in zip(WHAT, new, pics):
        a = np.clip(a + .5, 0, 255).astype("u1")
        Image.fromarray(a).save(Path(out) / f"hide_{x}.png", optimize=True)
        print(f"  hide_{x}: {(a != b).any(2).mean():.1%} of the dots are new")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2] if len(sys.argv) > 2 else PICTURES)
