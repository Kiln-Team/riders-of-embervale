# SPDX-License-Identifier: MIT
"""The giant's leather: which hide a place belongs to, how near the next seam is, how near the cut edge. The model (t1.py) and the painter (t1_paint.py) both ask here. A chart is a flat piece in metres: x along it, y across it (0 in its middle).

croup   the back of the glove: x from its cuff to the tail's root, y round the body from the ridge (positive to its left); past the flanks it is laid on mirrored
leg     a finger for a hind leg: x from the hip down, y round it from its outside (positive to the front); both legs wear the same one
tail    the middle finger: x along the tail, y round it
hood    x from the beak back, y round the head from its ridge
sleeve  on the wing's arm: x outwards along it, y back from its leading edge
digit   the empty fingers: x to the tip, y across
tip     a cut-off fingertip: x from the cut to the tip, y across"""
import math

import numpy as np

from croc.armour.shapes import ss, unit

CROUP, LEG, TAIL, HOOD = -.56, 1.03, 1.35, 1.66                                             # where x begins: z of the cuff; how long a leg's finger is; z of the tail's root; z of the beak
ROUND = {"croup": .42, "leg": .20, "tail": .10, "hood": .21}                                # y for each radian round
SIZE = {"croup": (.88, 2.0), "leg": (1.06, 1.36), "tail": (.60, .72), "hood": (.66, 1.12), "sleeve": (1.72, .46), "digit": (.62, .26), "tip": (.36, .34)}
#         x, y, what: "fur" long hair, "pale" bare with spots, "dark" and "raw" bare leather, "quilt" a rag of the quilt
SEEDS = {
    "croup": ((.10, .0, "raw"), (.12, .46, "dark"), (.14, -.44, "fur"), (.42, .22, "raw"), (.40, -.16, "raw"), (.40, .62, "pale"), (.46, -.60, "dark"), (.70, .06, "dark"), (.72, .44, "fur"), (.72, -.40, "quilt"), (.25, .95, "raw"), (.25, -.95, "raw"), (.7, .95, "dark"), (.7, -.95, "raw")),
    "leg": ((.10, .05, "raw"), (.12, .42, "dark"), (.14, -.42, "raw"), (.40, .20, "dark"), (.40, -.22, "pale"), (.42, .58, "raw"), (.42, -.58, "fur"), (.70, .06, "raw"), (.68, .40, "fur"), (.70, -.38, "raw"), (.95, .0, "dark"), (.95, .40, "raw"), (.95, -.42, "quilt")),
    "tail": ((.10, .0, "dark"), (.14, .28, "raw"), (.14, -.28, "raw"), (.34, .10, "raw"), (.36, -.20, "pale"), (.54, .0, "dark")),
    "hood": ((.10, .0, "raw"), (.32, .10, "raw"), (.32, -.10, "raw"), (.56, .0, "dark"), (.16, .27, "dark"), (.16, -.27, "dark"), (.40, .42, "pale"), (.42, -.42, "quilt"), (.52, .26, "raw"), (.52, -.26, "raw")),
    "sleeve": ((.10, .10, "raw"), (.34, .16, "fur"), (.60, .08, "pale"), (.66, .32, "raw"), (.90, .14, "dark"), (1.14, .08, "raw"), (1.18, .30, "fur"), (1.40, .14, "quilt"), (1.62, .10, "raw"), (.30, .38, "dark")),
    "digit": ((.10, .0, "raw"), (.34, .03, "raw"), (.54, .0, "dark")),
    "tip": ((.08, .0, "raw"), (.26, .03, "dark"))}
WAVE = {"hood": .006, "digit": .006, "tip": .006, "tail": .010}
BRAND = ("croup", .365, .535, .66)                                                           # the hunters' sign on the pale hide: which chart, where, how large
END = {"leg": 1.00, "tail": .52}                                                            # where the fingers were cut off


def patch(chart, x, y):
    """(which hide, metres to the seam, the hide on the other side of it)"""
    x, y = np.broadcast_arrays(np.asarray(x, float), np.asarray(y, float))
    k = WAVE.get(chart, .014)
    u, v = x + k * np.sin(y * 17 + 1) + .45 * k * np.sin(y * 41), y + k * np.sin(x * 19) + .45 * k * np.sin(x * 47 + 1)
    if chart == "hood":
        u, v = x + 0 * x, y + 0 * x                                                         # cut with care, the same on both sides
    C = np.array([q[:2] for q in SEEDS[chart]])
    d = np.hypot(u[..., None] - C[:, 0], v[..., None] - C[:, 1])
    o = np.argsort(d, -1)
    i, j = o[..., 0], o[..., 1]
    away = np.hypot(C[i, 0] - C[j, 0], C[i, 1] - C[j, 1])
    e = (np.take_along_axis(d, j[..., None], -1)[..., 0] ** 2 - np.take_along_axis(d, i[..., None], -1)[..., 0] ** 2) / (2 * away)
    return i, e, j


def kinds(chart):
    return np.array([q[2] for q in SEEDS[chart]])


def seams(chart, step):
    """Places on the seams with the way across: ((x, y), (dx, dy), one side, the other)"""
    C, out = np.array([q[:2] for q in SEEDS[chart]]), []
    for i in range(len(C)):
        for j in range(i + 1, len(C)):
            m, n = (C[i] + C[j]) / 2, C[j] - C[i]
            n = n / np.linalg.norm(n)
            p = m + np.array([-n[1], n[0]]) * np.arange(-.6, .6, step)[:, None]
            for _ in range(4):
                a, e, c = patch(chart, p[:, 0], p[:, 1])
                on = ((a == i) & (c == j)) | ((a == j) & (c == i))
                p = p + n * (np.where(a == i, 1, -1) * e * on)[:, None] * .9
            a, e, c = patch(chart, p[:, 0], p[:, 1])
            on = (((a == i) & (c == j)) | ((a == j) & (c == i))) & (e < .012)
            out += [(q, n, i, j) for q in p[on]]
    return out


def ragged(t, k=1.):
    """How a torn edge runs."""
    return k * (.014 * np.sin(t * 13 + 1) + .009 * np.sin(t * 31 + .4) + .005 * np.sin(t * 71))


# ------------------------------------------------------------------------------------------------ the hood's openings (x, y as above)
EYE = (.143, .250)                                                                          # the middle of the eye
LOW = [(.03, .325), (.14, .330), (.21, .345), (.255, .385), (.31, .435), (.40, .440), (.50, .385), (.58, .290), (.64, .20)]      # its lower edge: over the corner of the mouth, behind it down to the cheek, up to the nape


def eyehole(x, y):
    """metres outside the hole it scratched for its eye (negative: in it)"""
    a, b = np.asarray(x, float) - EYE[0], np.abs(np.asarray(y, float)) - EYE[1]
    t = np.arctan2(b, a)
    r = np.hypot(a / np.where(a < 0, 2.6, 1.30), b)                                           # to the front it tore right through the edge
    return r - (.050 + .005 * np.sin(5 * t + 1) + .003 * np.sin(9 * t) + .010 * np.maximum(np.cos(t - .15), 0) ** 6)


def hood_edge(x, y):
    """metres inside its outer edge"""
    x, y = np.asarray(x, float), np.abs(np.asarray(y, float))
    q = np.array(LOW)
    front = x - (.056 + .10 * np.clip(y, 0, .4) ** 2 + (.040 + .012 * np.sin(y * 150)) * ss(.27, .29, y))
    rear = .612 - .45 * y ** 2 - x
    return np.minimum(np.minimum(front, rear), np.interp(x, q[:, 0], q[:, 1]) - y)


# ------------------------------------------------------------------------------------------------ cutting
def cut(V, F, val, *more):
    """The part of a net where val > 0, cut clean along val = 0. more: other rows that belong to the corners. -> V, F, more..., the edges along the cut (a, b)"""
    val = np.where(np.abs(val) < 1e-6, 1e-6, val)
    s = val[F] > 0
    n = s.sum(1)
    new, rows, edges, at = list(F[n == 3]), [], [], {}

    def mid(a, b):
        k = (min(a, b), max(a, b))
        if k not in at:
            at[k] = len(V) + len(rows)
            rows.append((a, b, val[a] / (val[a] - val[b])))
        return at[k]
    for f, q in zip(F[(n == 1) | (n == 2)], s[(n == 1) | (n == 2)]):
        if q.sum() == 1:
            i = int(np.argmax(q))
            a, b, c = f[i], f[(i + 1) % 3], f[(i + 2) % 3]
            p, r = mid(a, b), mid(a, c)
            new.append((a, p, r)), edges.append((p, r))
        else:
            i = int(np.argmin(q))
            a, b, c = f[i], f[(i + 1) % 3], f[(i + 2) % 3]
            p, r = mid(b, a), mid(c, a)
            new += [(b, c, r), (b, r, p)]
            edges.append((r, p))
    new = np.array(new, int).reshape(-1, 3)
    out = []
    for A in (V, *more):
        A = np.asarray(A, float)
        if rows:
            a, b, t = (np.array(q) for q in zip(*rows))
            t = t.reshape((-1,) + (1,) * (A.ndim - 1))
            A = np.concatenate([A, A[a.astype(int)] * (1 - t) + A[b.astype(int)] * t])
        out.append(A)
    used, back = np.unique(new, return_inverse=True)
    to = np.full(len(out[0]), -1)
    to[used] = np.arange(len(used))
    edges = [(to[a], to[b]) for a, b in edges if to[a] >= 0 and to[b] >= 0]
    return (out[0][used], back.reshape(-1, 3), *[A[used] for A in out[1:]], edges)


def lines(edges, least=6):
    """The cut edges, hung together to lines (closed ones end where they begin)."""
    nxt = {}
    for a, b in edges:
        nxt.setdefault(a, []).append(b), nxt.setdefault(b, []).append(a)
    seen, out = set(), []
    for start in sorted(nxt, key=lambda q: len(nxt[q])):
        if start in seen:
            continue
        line, at = [start], start
        seen.add(start)
        while True:
            to = [q for q in nxt[at] if q not in seen]
            if not to:
                break
            at = to[0]
            seen.add(at), line.append(at)
        if start in nxt[at] and len(line) > 2:
            line.append(start)
        if len(line) >= least:
            out.append(np.array(line))
    return out


def normals(V, F):
    c = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
    N = np.zeros_like(V)
    for k in range(3):
        np.add.at(N, F[:, k], c)
    return unit(N)


def grid(nu, nv):
    """A net of nu by nv places: u and v from 0 to 1, triangles."""
    u, v = np.meshgrid(np.linspace(0, 1, nu + 1), np.linspace(0, 1, nv + 1), indexing="ij")
    i = np.arange((nu + 1) * (nv + 1)).reshape(nu + 1, nv + 1)
    a, b, c, d = i[:-1, :-1].ravel(), i[1:, :-1].ravel(), i[1:, 1:].ravel(), i[:-1, 1:].ravel()
    return u.ravel(), v.ravel(), np.vstack([np.column_stack([a, b, c]), np.column_stack([a, c, d])])


def fold(y, half):
    """Past the edge of a chart it is laid on mirrored."""
    y = np.asarray(y, float)
    return np.where(y > half, 2 * half - y, np.where(y < -half, -2 * half - y, y))


def uv(chart, x, y):
    w, h = SIZE[chart]
    return np.stack([np.clip(np.asarray(x) / w, 0, 1), np.clip(.5 + np.asarray(y) / h, 0, 1)], -1) if chart != "sleeve" else np.stack([np.clip(np.asarray(x) / w, 0, 1), np.clip(np.asarray(y) / h, 0, 1)], -1)


# ------------------------------------------------------------------------------------------------ the glove, cut out of the animal's own skin
class Leg:
    """Places along a hind leg from the hip over the knee to the hock, and round it."""

    def __init__(s, at, k, e):
        s.a, s.b, s.c, s.e = at[f"thigh_{k}"], at[f"lower_leg_{k}"], at[f"hind_foot_{k}"], e
        s.L = float(np.linalg.norm(s.b - s.a))
        s.t1, s.t2 = unit(s.b - s.a), unit(s.c - s.b)

    def __call__(s, P):
        P = np.asarray(P, float)
        h1, h2 = (P - s.a) @ s.t1, (P - s.b) @ s.t2
        w = ss(-.10, .10, (h1 - s.L + h2) / 2)[..., None]
        t = unit(s.t1 * (1 - w) + s.t2 * w)
        d1, d2 = P - s.a - s.t1 * h1[..., None], P - s.b - s.t2 * h2[..., None]
        d = d1 * (1 - w) + d2 * w
        o = np.array([s.e, 0, 0.]) - t * (t[..., :1] * s.e)
        o = unit(o)
        q = np.cross(t, o) * -s.e
        q = q * np.where((q[..., 2:] > 0), 1, -1)                                            # to the front
        w = w[..., 0]
        return h1 * (1 - w) + (s.L + h2) * w, np.arctan2((d * q).sum(-1), (d * o).sum(-1)), np.linalg.norm(d, axis=-1)
