# SPDX-License-Identifier: MIT
"""Opens the leopard's mouth, in the finished model of every level, with tack and without:

  python3 art/leopard/mouth.py models/mounts/leopard/leopard.glb models/mounts/leopard/leopard_lod1.glb ...
  python3 art/leopard/mouth.py --paint models/textures/leopard

Her skin was closed over the lips. This cuts it in the groove where the upper lip meets the chin: there her own share of the jaw is LINE all along. Everything under the cut goes with the jaw, everything
over it stays, and round the corner of the mouth the skin gives, evenly on both sides. Behind the cut: black lips, gums, palate, tongue, teeth and a dark throat, a part of its own (`mouth`) with a picture
of its own. No corner of hers is moved: with the mouth shut she is what she was. A file that has a mouth already is left alone.

Everything in head lengths, as in face.py: x to her left, y up, z towards the nose."""
import json
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit import glb  # noqa: E402

HEAD, SIZE = np.array([0, 1.68, 1.46]), .7588
UP, AHEAD = np.array([0, .9655, .2603]), np.array([0, -.2603, .9655])
LINE, CORNER = .38, .47                                        # the share of the jaw where the lips meet; how far ahead the corner of the mouth lies
GIVE = .20                                                     # so far round the corner the skin shares the pull
#          columns along the lips, rows, sides of a long tooth, its pieces, front teeth, corners of a cheek tooth's edge, rings of the tongue
LEVELS = [dict(cols=40, thin=False, long=(8, 6), front=True, cheek=2, tongue=11), dict(cols=20, thin=True, long=(5, 3), front=False, cheek=1, tongue=6),
          dict(cols=10, thin=True, long=(3, 1), front=False, cheek=0, tongue=3), dict(cols=6, thin=True, long=None, front=False, cheek=0, tongue=0)]


def ramp(x, a, b):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def to_head(P):
    q = P - HEAD
    return np.stack([q[:, 0], q @ UP, q @ AHEAD], 1) / SIZE


def from_head(h):
    h = np.asarray(h, float)
    return HEAD + SIZE * (h[..., :1] * np.array([1., 0, 0]) + h[..., 1:2] * UP + h[..., 2:3] * AHEAD)


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def places(P):
    """One number for every place, however many corners lie there."""
    return np.unique(np.round(P, 5), axis=0, return_inverse=True)[1].ravel()


def normals(P, F, w=None):
    w = np.arange(len(P)) if w is None else w
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    s = np.stack([np.bincount(w[F].ravel(), np.repeat(n[:, k], 3), w.max() + 1) for k in range(3)], 1)
    return unit(s[w])


def faced(P, F, hard=()):
    """Normals of the inside. Corners in one place are smoothed together, but only if their own sides look the same way: as long as the mouth is shut, the lining over the lips and the one under them lie in one place, and together they would come to nothing. hard: corners that keep their own."""
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    own = np.stack([np.bincount(F.ravel(), np.repeat(n[:, k], 3), len(P)) for k in range(3)], 1)
    w, out = places(P), own.copy()
    w[list(hard)] = w.max() + 1 + np.arange(len(hard))
    order = np.argsort(w, kind="stable")
    for q in np.split(order, np.flatnonzero(np.diff(w[order])) + 1):
        if len(q) > 1:
            out[q] = (own[q] @ own[q].T > 0) @ own[q]
    return unit(out)


# ---------------------------------------------------------------------------------------------------------------- the cut
def cut(V, F, c, ahead):
    """V: {name: values per corner}, c: over (+) or under (-) the lips, ahead: which corners lie ahead of the corner of the mouth. -> V, F, side of every triangle (0: behind the corner), which corners lie on the cut."""
    n, new, add = len(c), {}, {k: [] for k in V}
    w = places(V["P"])
    free = ahead[F].all(1)
    split = set()
    for f in F[free]:
        for i in range(3):
            a, b = f[i], f[(i + 1) % 3]
            if c[a] * c[b] < 0:
                split.add((min(w[a], w[b]), max(w[a], w[b])))

    def on(a, b):
        a, b = min(a, b), max(a, b)
        if (a, b) not in new:
            t = c[a] / (c[a] - c[b])
            for k, v in V.items():
                add[k].append(v[a] * (1 - t) + v[b] * t)
            new[a, b] = n + len(new)
        return new[a, b]
    out, side = [], []
    for f, go in zip(F, free):
        ring = []
        for i in range(3):
            a, b = f[i], f[(i + 1) % 3]
            ring.append((a, c[a]))
            if c[a] * c[b] < 0 and (min(w[a], w[b]), max(w[a], w[b])) in split:
                ring.append((on(a, b), 0.))
        if not go:                                             # behind the corner the skin stays whole, but it knows the last point of the cut
            k = next((i for i, (a, _) in enumerate(ring) if a >= n), 0)
            q = [a for a, _ in ring[k:] + ring[:k]]
            for i in range(1, len(q) - 1):
                out.append((q[0], q[i], q[i + 1])), side.append(0)
            continue
        flat = all(x == 0 for _, x in ring)
        for s in (1, -1):
            q = [a for a, x in ring if x * s >= 0]
            if len(q) > 2 and (any(x * s > 0 for _, x in ring) or flat and s > 0):
                for i in range(1, len(q) - 1):
                    out.append((q[0], q[i], q[i + 1])), side.append(s)
    V = {k: np.concatenate([v, np.array(add[k]).reshape(-1, *v.shape[1:])]) if add[k] else v for k, v in V.items()}
    return V, np.array(out), np.array(side), np.concatenate([c == 0, np.ones(len(new), bool)])


def chain(P, F, on):
    """The open edge of one side, from the right corner of the mouth round the front to the left one."""
    w = places(P)
    first = np.full(w.max() + 1, -1)
    mine = np.unique(F)[::-1]
    first[w[mine]] = mine
    e = np.sort(np.concatenate([w[F[:, [i, (i + 1) % 3]]] for i in range(3)]), 1)
    k, many = np.unique(e, axis=0, return_counts=True)
    ow = np.zeros(w.max() + 1, bool)
    ow[w[on]] = True
    to = {}
    for a, b in k[(many == 1) & ow[k].all(1)]:
        to.setdefault(a, []).append(b), to.setdefault(b, []).append(a)
    best = []
    for a in to:
        if len(to[a]) == 1:
            way, seen = [a], {a}
            while nxt := [b for b in to[way[-1]] if b not in seen]:
                way.append(nxt[0]), seen.add(nxt[0])
            if len(way) > len(best):
                best = way
    q = first[np.array(best)]
    return q if P[q[0], 0] < P[q[-1], 0] else q[::-1]


def given(h, F, key, old, side, tips):
    """The jaw's new share: none over the lips, all under them, and near the corners (`tips`) whatever makes the pull even (each place takes the middle of its neighbours')."""
    n = key.max() + 1
    at, w0, s = np.zeros((n, 3)), np.zeros(n), np.zeros(n)
    at[key], w0[key], s[key] = h, old, side
    a = ramp(at[:, 2], CORNER, CORNER + .10)
    full = np.maximum(w0, .985)
    w = np.where(s > 0, w0 * (1 - a), np.where(s < 0, w0 + (full - w0) * a, w0))
    free = np.minimum(*(np.linalg.norm(at - t, axis=1) for t in tips)) < GIVE
    # points far ahead on the lips are held, or the corner would give all along them
    free &= ~((at[:, 2] > CORNER + .16) & (s != 0))
    e = np.unique(np.sort(np.concatenate([key[F[:, [i, (i + 1) % 3]]] for i in range(3)]), 1), axis=0)
    e = e[e[:, 0] != e[:, 1]]
    i, j = np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]]
    m = free[i]
    i, j = i[m], j[m]
    g = 1 / np.maximum(np.linalg.norm(at[i] - at[j], axis=1), 1e-4)
    total = np.maximum(np.bincount(i, g, n), 1e-9)
    for _ in range(700):
        w[free] = (np.bincount(i, g * w[j], n) / total)[free]
    return w[key]


# ---------------------------------------------------------------------------------------------------------------- the inside
# rows from the lip inwards: metres are head lengths; (inwards, up, place in the picture's strip) and for the last ones (share of the way to the middle, height there)
OVER = [(0, 0, 0), (.002, -.013, .13), (.013, -.011, .27), (.017, .010, .42), (.025, -.004, .60), (.046, .016, 1.)]
UNDER = [(0, 0, 0), (-.009, .011, .12), (-.004, .025, .24), (.011, .024, .36), (.018, .015, .46), (.027, .028, .62), (.048, .010, 1.)]
FEW = {"over": [0, 2, 4, 5], "under": [0, 2, 5, 6]}
ROOF = [(.45, 1.), (1., 1.)]
# where things lie in the picture: left, top, width, height
STRIP = {"over": (0, 0, 1, .16), "under": (0, .16, 1, .16)}
ROOM, FLOOR, TONGUE, TOOTH = (.0, .34, .46, .66), (.80, .34, .14, .66), (.47, .34, .32, .66), (.95, .34, .05, .66)
DEEP = .13, .83                                                # the two ends of ROOM and FLOOR, ahead
WIDE = .22                                                     # and how far to the side


def box(r, u, v, edge=.004):
    return np.stack([r[0] + edge + (r[2] - 2 * edge) * np.clip(u, 0, 1), r[1] + edge + (r[3] - 2 * edge) * np.clip(v, 0, 1)], -1)


def planar(r, h):
    return box(r, .5 + h[:, 0] / WIDE / 2, (h[:, 2] - DEEP[0]) / (DEEP[1] - DEEP[0]))


def zipped(a, sa, b, sb):
    """Triangles between two rows of corners, each with its place along the row."""
    i, j, F = 0, 0, []
    while i < len(a) - 1 or j < len(b) - 1:
        if j == len(b) - 1 or i < len(a) - 1 and sa[i + 1] <= sb[j + 1]:
            F.append((a[i], a[i + 1], b[j]))
            i += 1
        else:
            F.append((a[i], b[j + 1], b[j]))
            j += 1
    return F


class Inside:
    """Collects corners: places in head lengths, the jaw's share, the picture's place, triangles."""

    def __init__(self):
        self.h, self.w, self.u, self.F, self.n = [], [], [], [], 0
        self.hard = []

    def put(self, h, w, u):
        h = np.asarray(h, float).reshape(-1, 3)
        self.h.append(h), self.w.append(np.broadcast_to(np.asarray(w, float), len(h)).copy()), self.u.append(np.asarray(u, float).reshape(-1, 2))
        self.n += len(h)
        return np.arange(self.n - len(h), self.n)

    def add(self, F, flip=False):
        F = np.asarray(F, int).reshape(-1, 3)
        self.F.append(F[:, ::-1] if flip else F)

    def solid(self, h, w, u, F):
        """A thing with an outside: turned so that it looks outwards."""
        h, F = np.asarray(h, float), np.asarray(F, int)
        v = np.einsum("ij,ij->", np.cross(h[F[:, 0]] - h.mean(0), h[F[:, 1]] - h.mean(0)), h[F[:, 2]] - h.mean(0))
        self.add(self.put(h, w, u)[F], v < 0)


def lining(I, E, wE, back, which, look, lod):
    """One half from its lip inwards. E: the edge in head lengths, wE: the jaw's share there, back: which way it goes straight into her from there. -> the corners of its rear end, right to left."""
    over = which == "over"
    rows = OVER if over else UNDER
    if look["thin"]:
        rows = [rows[i] for i in FEW[which]] if lod < 2 else [rows[0], rows[FEW[which][2]]]
    L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(E, axis=0), axis=1))]
    s = L / L[-1]
    t = np.linspace(0, 1, look["cols"])
    at = lambda v: np.stack([np.interp(t, s, v[:, k]) for k in range(v.shape[1])], 1)  # noqa: E731
    # evened, so that no single corner of the cut shows inside
    fine = np.linspace(0, 1, 241)
    X = np.stack([np.interp(fine, s, E[:, k]) for k in range(3)], 1)
    kernel = np.hanning(27)[1:-1] / np.hanning(27).sum()
    Y = np.stack([np.convolve(np.pad(X[:, k], 12, mode="reflect", reflect_type="odd"), kernel, "valid") for k in range(3)], 1)
    C = np.stack([np.interp(t, fine, Y[:, k]) for k in range(3)], 1)
    C[[0, -1]] = E[[0, -1]]
    wC = at(wE[:, None])[:, 0]
    z = C[:, 2]
    zm = np.where(z > .66, .66 + (z - .66) * .35, z)
    way = np.stack([-C[:, 0], 0 * z, zm - z], 1)
    far = np.maximum(np.linalg.norm(way, axis=1), 1e-6)
    way = way / far[:, None]
    open_ = ramp(z, CORNER, CORNER + .07)                      # towards the corner all of it runs out flat
    level = np.convolve(np.pad(C[:, 1], 2, mode="edge"), [.1, .2, .4, .2, .1], "valid") * open_ + C[:, 1] * (1 - open_)
    give = lambda d: ramp(d, 0, .05)  # noqa: E731
    share = lambda f: wC * (1 - f) if over else 1 - (1 - wC) * (1 - f)  # noqa: E731
    ids = [I.put(E, wE, box(STRIP[which], s, 0 * s))]
    sp, rear = [s], [E[[0, -1]]]
    F, last = [], None
    # first straight in, corner by corner: the cut runs in a zigzag, and shut its edges would show
    ids.append(I.put(E + back * .0045, wE, box(STRIP[which], s, 0 * s + .05))), sp.append(s)
    rear.append((E + back * .0045)[[0, -1]])
    for inw, up, q in rows[1:]:
        d = np.minimum(inw, .5 * far)
        h = C + way * d[:, None]
        h[:, 1] = level + up * (.25 + .75 * open_)
        last = h
        ids.append(I.put(h, share(give(max(inw, .004) + .004)), box(STRIP[which], t, 0 * t + q))), sp.append(t)
        rear.append(h[[0, -1]])
    for a, sa, b, sb in zip(ids, sp, ids[1:], sp[1:]):
        F += zipped(a, sa, b, sb)
    # on to the middle with a picture that lies flat
    room = ROOM if over else FLOOR
    top = np.interp(zm, [.40, .55, .72], [-.172, -.158, -.170] if over else [-.262, -.272, -.268])
    base = [I.put(last, share(give(max(rows[-1][0], .02) + .004)), planar(room, last))]
    for a, k in (ROOF if lod < 2 else ROOF[1:]):
        h = last + (np.stack([0 * z, top, zm], 1) - last) * a
        h[:, 1] = last[:, 1] + (top - last[:, 1]) * np.sin(a * np.pi / 2)
        base.append(I.put(h, share(np.ones(len(z))), planar(room, h)))
        rear.append(h[[0, -1]])
    for a, b in zip(base, base[1:]):
        F += zipped(a, t, b, t)
    # which way round: it looks down (up) into the mouth
    h = np.concatenate(I.h)
    G = np.array([f for f in F])
    n = np.cross(h[G[:, 1]] - h[G[:, 0]], h[G[:, 2]] - h[G[:, 0]])
    inner = np.isin(G, np.concatenate(base)).all(1)
    I.add(G, (n[inner][:, 1].sum() > 0) == over)
    arch = np.array([r[0] for r in rear] + [r[1] for r in rear[::-1]])
    m = len(rear)
    f = [give(max(r[0], .004) + .004) for r in rows[1:]]
    f = np.r_[0, 0, f, np.ones(m - len(rows) - 1)]
    f = np.r_[f, f[::-1]]
    w = wC[0] * (1 - f) if over else 1 - (1 - wC[0]) * (1 - f)
    return arch, w


def throat(I, arch, w, which):
    """From the rear end of palate or tongue's bed back into the dark: rings that grow narrower and hang less and less on the jaw."""
    over, rings = which == "over", []
    room = ROOM if over else FLOOR
    n = len(arch)
    for z, kx, ky, y, k in ((None, 1, 1, None, 0), (.40, .86, .95, -.214, .15), (.30, .60, .80, -.205, .55), (.21, .34, .50, -.200, .9), (.17, .02, .03, -.198, 1)):
        h = arch.copy()
        if z is not None:
            h = np.stack([arch[:, 0] * kx, y + (arch[:, 1] + .222) * ky, np.full(n, z)], 1)
        rings.append(I.put(h, w * (1 - k) + .35 * k, planar(room, h)))
    F, t = [], np.linspace(0, 1, n)
    for a, b in zip(rings, rings[1:]):
        F += zipped(a, t, b, t)
    end = np.array([[0, -.198, .165]])
    F += zipped(rings[-1], t, I.put(end, .35, planar(room, end)), [0])                            # shut: one saw a speck of sky through it
    h, G = np.concatenate(I.h), np.array(F)
    c = h[G].mean(1)
    nn = np.cross(h[G[:, 1]] - h[G[:, 0]], h[G[:, 2]] - h[G[:, 0]])
    I.add(G, ((np.array([0, -.21, 0]) - c * [1, 1, 0]) * nn).sum() < 0)


LAGS = .12, .06                                                 # how much less of the jaw's turn the tongue's tip and its rims take


def tongue(I, rings, lod):
    """Broad and a little hollow, a furrow down the middle; at the back it rises, its tip lies behind the front teeth. It has no joint of its own: tip and rims go along with the jaw a little less than the middle does,
    so in a yawn or a hiss the tip curls up and the edges rise by themselves, and shut it lies as it is built."""
    if not rings:
        return
    way = np.array([(.33, -.240), (.40, -.214), (.47, -.196), (.55, -.200), (.63, -.207), (.70, -.202), (.745, -.203), (.766, -.210)])
    z = (1 - (1 - np.linspace(0, 1, rings)) ** 1.7) * (way[-1, 0] - way[0, 0]) + way[0, 0]
    y = np.interp(z, way[:, 0], way[:, 1])
    left = (way[-1, 0] - z) / .062
    wide = np.interp(z, [.33, .45, .60, .70, .77], [.050, .066, .064, .062, .058]) * np.where(left < 1, np.sqrt(np.clip(left * (2 - left), .06, 1)), 1)
    high = np.interp(z, [.33, .45, .70, .77], [.030, .030, .020, .009])
    ring = np.array([(-1, .42), (-.86, .92), (-.48, .66), (-.13, .46), (0, .16), (.13, .46), (.48, .66), (.86, .92), (1, .42), (.62, -.8), (-.62, -.8)]) if lod == 0 else np.array([(-1, .45), (-.6, .85), (0, .28), (.6, .85), (1, .45), (0, -.8)])
    m = len(ring)
    tops = int((ring[:, 1] > 0).sum())
    h = np.stack([np.stack([ring[:, 0] * a, b + ring[:, 1] * c, np.full(m, d)], 1) for a, b, c, d in zip(wide, y, high, z)])
    v = (z - z[0]) / (z[-1] - z[0])
    u = np.stack([box(TONGUE, np.clip(np.r_[.5 + ring[:tops, 0] * .46, .5 + ring[tops:, 0] * .79], .01, .99), np.full(m, q)) for q in v])
    F = []
    for i in range(rings - 1):
        for k in range(m):
            a, b, c, d = i * m + k, i * m + (k + 1) % m, (i + 1) * m + (k + 1) % m, (i + 1) * m + k
            F += [(a, b, c), (a, c, d)]
    F += [((rings - 1) * m, (rings - 1) * m + k, (rings - 1) * m + k + 1) for k in range(1, m - 1)]
    w = (ramp(z, .30, .52) * .45 + .55 - LAGS[0] * ramp(z, .60, .77) ** 1.5)[:, None] - LAGS[1] * ramp(z, .42, .60)[:, None] * ramp(abs(ring[:, 0]), .40, .95)
    I.solid(h.reshape(-1, 3), w.ravel(), u.reshape(-1, 2), F)


def horn(I, way, thick, w, sides, pieces, deep=1.3, blunt=False):
    """A long tooth: round a bent way from its root to its point."""
    way = np.asarray(way, float)
    t = np.linspace(0, 1, pieces + 1)[:, None]
    X = way[0] * (1 - t) ** 2 + 2 * way[1] * t * (1 - t) + way[2] * t * t
    r = thick * (np.clip(1 - t[:, 0] ** 3.5, .22, 1) if blunt else np.clip(1 - t[:, 0] ** 2.1, .03, 1) ** .72)
    T = unit(np.gradient(X, axis=0))
    a = unit(np.cross(T, [1., 0, 0]))
    b = np.cross(T, a)
    k = np.arange(sides + 1) / sides * 2 * np.pi
    h = X[:, None] + r[:, None, None] * (np.cos(k)[None, :, None] * a[:, None] * deep + np.sin(k)[None, :, None] * b[:, None])
    u = box(TOOTH, np.tile(np.arange(sides + 1) / sides, (pieces + 1, 1)), np.tile(t, (1, sides + 1)))
    m = sides + 1
    F = [q for i in range(pieces) for j in range(sides) for q in ((i * m + j, i * m + j + 1, (i + 1) * m + j + 1), (i * m + j, (i + 1) * m + j + 1, (i + 1) * m + j))]
    F += [(pieces * m, pieces * m + j, pieces * m + j + 1) for j in range(1, sides - 1)]
    I.solid(h.reshape(-1, 3), w, u.reshape(-1, 2), F)


# the edge of a cheek tooth from its front to its rear: (along, how high)
EDGES = {"small": [(-.5, .12), (-.30, .50), (-.16, .42), (0, 1), (.17, .45), (.32, .52), (.5, .12)], "blade": [(-.5, .12), (-.37, .50), (-.24, .36), (-.06, 1), (.12, .58), (.33, .78), (.5, .15)], "shears": [(-.5, .12), (-.27, .92), (-.12, .74), (0, .50), (.12, .74), (.28, 1), (.5, .15)]}


def cheek(I, at, long, high, thick, turn, kind, w, up, fine):
    """A cutting tooth of the side: its edge along the jaw. at: the middle of its root; turn: which way the jaw runs there; up: +1 in the lower jaw."""
    e = np.array(EDGES[kind] if fine == 2 else [EDGES[kind][i] for i in (0, 3, 5, 6)])
    ahead = unit(np.array([turn, 0, -1.]))                      # front to rear
    out = np.array([-ahead[2], 0, ahead[0]])
    body = 1 - (2 * abs(e[:, 0])) ** 4 * .75
    X = np.array(at, float) + ahead * (e[:, :1] * long)
    top = X + np.array([0, up, 0]) * (e[:, 1:] * high)
    mid = X + np.array([0, up, 0]) * (e[:, 1:] * high * .48)
    n = len(e)
    for s in (1, -1):
        rows = [X + out * s * (thick * body)[:, None], mid + out * s * (thick * .80 * body)[:, None], top]
        rows = rows if fine == 2 else [rows[0], rows[2]]
        v = [np.zeros(n), e[:, 1] * .42, e[:, 1] * .86] if fine == 2 else [np.zeros(n), e[:, 1] * .86]
        i = I.put(np.concatenate(rows), w, box(TOOTH, np.tile(.5 + e[:, 0] * .9, len(rows)), np.concatenate(v))).reshape(len(rows), n)
        I.hard += i.ravel().tolist()                           # its two sides meet in an edge
        F = [f for a, b in zip(i, i[1:]) for f in zipped(a, e[:, 0], b, e[:, 0])]
        h, G = np.concatenate(I.h), np.array(F)
        c = np.cross(h[G[:, 1]] - h[G[:, 0]], h[G[:, 2]] - h[G[:, 0]])
        I.add(G, (c @ out * s).sum() < 0)


def teeth(I, look, lod):
    for s in (1, -1):
        m = np.array([s, 1, 1])
        if look["long"]:
            horn(I, np.array([(.062, -.222, .748), (.070, -.285, .770), (.060, -.335, .737)]) * m, .0178, 0., *look["long"])
            horn(I, np.array([(.050, -.234, .772), (.065, -.188, .798), (.061, -.140, .776)]) * m, .0148, 1., *look["long"])
        if look["front"]:
            for x, z, wide, long in ((.0085, .779, .0072, .040), (.0245, .779, .0078, .043), (.0410, .775, .0098, .053)):
                horn(I, np.array([(x, -.226, z), (x, -.240, z + .004), (x, -.232 - long, z)]) * m, wide, 0., 5, 2, .8, True)
            for x, z, wide, long in ((.0070, .777, .0052, .020), (.0185, .776, .0056, .022), (.0300, .773, .0064, .024)):
                horn(I, np.array([(x, -.222, z), (x, -.209, z + .004), (x, -.214 + long, z + .002)]) * m, wide, 1., 5, 2, .8, True)
        if look["cheek"]:
            for x, z, long, high, thick, turn, kind in ((.0915, .672, .050, .030, .0095, .22, "small"), (.1100, .590, .086, .042, .0110, .26, "blade")):
                cheek(I, np.array([x, -.227, z]) * m, long, high, thick, turn * s, kind, 0., -1, look["cheek"])
            for x, z, long, high, thick, turn, kind in ((.0735, .692, .046, .035, .0090, .20, "small"), (.0850, .632, .058, .042, .0098, .22, "small"), (.1000, .556, .086, .050, .0110, .26, "shears")):
                cheek(I, np.array([x, -.227, z]) * m, long, high, thick, turn * s, kind, 1., 1, look["cheek"])


# ---------------------------------------------------------------------------------------------------------------- one file
def pieces(F, n):
    """The connected piece of every corner."""
    lab = np.arange(n)
    while True:
        k = lab[F].min(1)
        new = lab.copy()
        np.minimum.at(new, F.ravel(), np.repeat(k, 3))
        new = new[new]
        if (new == lab).all():
            return lab
        lab = new


def four(D):
    J = np.argsort(-D, 1, kind="stable")[:, :4]
    W = np.take_along_axis(D, J, 1).astype(float)
    W = np.maximum(W, 0) / np.maximum(W.sum(1, keepdims=True), 1e-9)
    q = np.floor(W * 65535 + .5).astype(int)
    q[:, 0] += 65535 - q.sum(1)
    return np.where(q > 0, J, 0).astype("u1"), q.astype("<u2")


def inside_of(X, P, F):
    """How often the closed skin goes round each place: near 1 inside, near 0 outside."""
    out, P, X = np.zeros(len(X)), P.astype("f4"), X.astype("f4")
    for a in range(0, len(X), 40):
        q = P[F][None] - X[a:a + 40, None, None]
        l = np.linalg.norm(q, axis=-1)
        num = np.einsum("abk,abk->ab", q[:, :, 0], np.cross(q[:, :, 1], q[:, :, 2]))
        den = l.prod(-1) + np.einsum("abk,abk->ab", q[:, :, 0], q[:, :, 1]) * l[:, :, 2] + np.einsum("abk,abk->ab", q[:, :, 1], q[:, :, 2]) * l[:, :, 0] + np.einsum("abk,abk->ab", q[:, :, 2], q[:, :, 0]) * l[:, :, 1]
        out[a:a + 40] = 2 * np.arctan2(num, den).sum(1) / 4 / np.pi
    return out


def shut_skin(X, Q, R, far=.12, k=7):
    """-> a function that says how often the closed skin (Q, R) goes round a place near X (head lengths), as inside_of does, only sooner: skin that lies `far` off changes the number so slowly that a coarse grid of it will do."""
    lo, hi = X.min(0) - .03, X.max(0) + .03
    c = to_head(Q)[R]
    away = np.linalg.norm(np.maximum(np.maximum(lo - c.max(1), c.min(1) - hi), 0), axis=1) > far
    ax = [np.linspace(lo[i], hi[i], k) for i in range(3)]
    grid = np.stack(np.meshgrid(*ax, indexing="ij"), -1)
    W = inside_of(from_head(grid.reshape(-1, 3)), Q, R[away]).reshape(k, k, k)

    def ask(h):
        u = np.clip((h - lo) / (hi - lo), 0, 1) * (k - 1)
        i = np.minimum(u.astype(int), k - 2)
        f, v = u - i, 0
        for d in np.ndindex(2, 2, 2):
            v = v + W[i[:, 0] + d[0], i[:, 1] + d[1], i[:, 2] + d[2]] * np.prod(np.where(np.array(d) == 1, f, 1 - f), 1)
        return v + inside_of(from_head(h), Q, R[~away])
    return ask


def part_of(doc, blob, p, names):
    """One part of a finished file; D: how much of each corner every joint holds."""
    g = lambda k: glb.numbers(doc, blob, p["attributes"][k])  # noqa: E731
    J, W = g("JOINTS_0"), g("WEIGHTS_0")
    D = np.zeros((len(J), len(names)))
    np.add.at(D, (np.repeat(np.arange(len(J)), 4), J.astype(int).ravel()), W.astype(float).ravel() / 65535)
    return dict(P=g("POSITION"), N=g("NORMAL"), T=g("TEXCOORD_0"), J=J, W=W, D=D, F=glb.numbers(doc, blob, p["indices"]).reshape(-1, 3).astype(int))


def drawn_in(X, G, held, Q, R, step=.0025, rounds=60):
    """Shut, nothing of the mouth may show: what stands through her closed skin (Q, R) goes back under it, little by little, away from the skin that is nearest; a tooth goes as a whole, the lining takes its neighbours along.
    `held` corners are the lips themselves."""
    g = places(X)
    n = g.max() + 1
    Y, fast = np.zeros((n, 3)), np.zeros(n, bool)
    Y[g], fast[g[held]] = X, True
    T, was = g[G], Y.copy()
    k = 8
    S = np.array([(a, b, k - a - b) for a in range(k + 1) for b in range(k + 1 - a)]) / k
    hq = to_head(Q)
    near = np.flatnonzero((hq[:, 2] > .1) & (hq[:, 1] < .05) & (hq[:, 1] > -.5))
    N, there = normals(hq, R, places(Q))[near], hq[near]
    lab = pieces(T, n)
    lining_ = np.isin(lab, np.unique(lab[fast]))
    e = np.unique(np.sort(np.concatenate([T[:, [i, (i + 1) % 3]] for i in range(3)]), 1), axis=0)
    skin = shut_skin(X, Q, R)
    bad, look, first = np.zeros((len(T), len(S)), bool), np.flatnonzero(~fast[T].all(1)), None
    for k in range(rounds):
        # the corners and the middle first; closely only where the lips are near, teeth are small enough as they are
        p = np.einsum("sk,tkc->tsc", S, Y[T[look]])
        ask = np.einsum("sk,tk->ts", S, fast[T[look]].astype(float)) < .90
        ask[~lining_[T[look, 0]]] &= (S.max(1) == 1)
        q = np.zeros(ask.shape, bool)
        q[ask] = skin(p[ask]) < .75
        bad[look] = q
        first = int(bad.any(1).sum()) if first is None else first
        if not bad.any():
            break
        go = np.zeros(n, bool)
        t, q = np.nonzero(bad)
        go[T[t][S[q] > .15]] = True
        m = np.flatnonzero(go & ~fast)
        d = np.linalg.norm(Y[m][:, None] - there[None], axis=2)
        way = -unit(N[np.argsort(d, 1)[:, :6]].sum(1)) if k < 26 else unit(np.array([0, -.21, .5]) - Y[m])      # no way out like that: straight to the middle of the mouth
        V = np.zeros((n, 3))
        V[m] = way
        for a in np.unique(lab[m[~lining_[m]]]):
            V[lab == a] = unit(V[m[lab[m] == a]].sum(0))
        many, sums = np.zeros(n), np.zeros((n, 3))
        for a, b in (e.T, e.T[::-1]):
            w = go[a] & ~fast[a] & lining_[a]
            np.add.at(sums, b[w], V[a[w]]), np.add.at(many, b[w], 1)
        side = (many > 0) & ~go & ~fast & lining_
        V[side] = .5 * sums[side] / many[side, None]
        Y += V * step
        gone = Y - was
        Y = was + gone * np.minimum(1, .035 / np.maximum(np.linalg.norm(gone, axis=1), 1e-9))[:, None]
        look = np.flatnonzero((np.abs(V[T]).sum((1, 2)) > 0) & ~fast[T].all(1))
    far = np.linalg.norm(Y - was, axis=1)
    return Y[g], first, int(bad.any(1).sum()), (round(float(far[lining_].max() * SIZE * 1000), 1), round(float(far[~lining_].max(initial=0) * SIZE * 1000), 1))


def open_mouth(path, level):
    doc, blob = glb.read(path)
    if doc["asset"].get("extras", {}).get("mouth"):
        print(f"{Path(path).name}: has a mouth already")
        return
    names = [doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"]]
    head, jaw, look = names.index("head"), names.index("jaw"), LEVELS[level]
    prims = {doc["materials"][p["material"]]["name"]: p for p in doc["meshes"][0]["primitives"]}

    part = lambda n: part_of(doc, blob, prims[n], names)  # noqa: E731
    A = part("face")
    n0, h0, w0 = len(A["P"]), to_head(A["P"].astype(float)), A["D"][:, jaw].copy()
    c = LINE - w0
    c = np.where(abs(c) < .012, 0., c)
    c = np.where((h0[:, 2] > CORNER - .02) & (h0[:, 1] > -.32), c, np.where(c == 0, 1e-3, c))
    V, F, side, on = cut(dict(P=A["P"].astype(float), N=A["N"].astype(float), T=A["T"].astype(float), D=A["D"]), A["F"], c, h0[:, 2] > CORNER)
    # the lower lip gets corners of its own, but not where the cut ends
    whole = np.zeros(len(V["P"]), bool)
    whole[F[side == 0]] = True
    w = places(V["P"])
    ends = np.zeros(w.max() + 1, bool)
    ends[w[whole]] = True
    low = np.unique(F[side < 0])
    twice = low[on[low] & ~ends[w[low]]]
    to = np.arange(len(V["P"]))
    to[twice] = len(to) + np.arange(len(twice))
    src = np.r_[np.arange(len(to)), twice]
    V, on = {k: v[src] for k, v in V.items()}, on[src]
    F = np.where((side < 0)[:, None], to[F], F)
    w = w[src]
    s, of = np.zeros(len(src)), np.zeros(w.max() + 1)
    s[F[side > 0]], s[F[side < 0]] = 1, -1
    of[w[(s != 0) & ~on]] = s[(s != 0) & ~on]
    s = np.where(ends[w] & on, 0, np.where(on, s, of[w]))      # corners in one place, on one side, are one
    key = np.unique(w * 3 + s.astype(int), return_inverse=True)[1].ravel()
    h = to_head(V["P"])
    old = V["D"][:, jaw].copy()
    last = ends[w] & on
    tips = [h[last & (h[:, 0] * k > 0)].mean(0) for k in (1, -1)]
    new = given(h, F, key, old, s, tips)
    moved = abs(new - old) > .002
    D = V["D"].copy()
    rest = np.where(moved, (1 - new) / np.maximum(1 - old, 1e-6), 1)
    lone = moved & (old > .999)
    keep = D[:, jaw].copy()
    D *= rest[:, None]
    D[:, jaw] = np.where(moved, new, keep)
    D[lone, head] += 1 - D[lone].sum(1)
    V["D"] = D
    V["N"] = unit(V["N"])
    print(f"{Path(path).name}: the corners of her mouth at {np.round(tips, 3).tolist()}, {len(A['F'])} -> {len(F)} triangles of skin, {int(moved.sum())} corners with another share", end="; ")
    # the inside
    I, ends_, seam = Inside(), {}, {}
    into = np.concatenate([V["P"], part("coat")["P"]]), np.concatenate([F, part("coat")["F"] + len(V["P"])])
    into = -normals(*into, places(into[0]))
    into = np.stack([into[:, 0], into @ UP, into @ AHEAD], 1)
    for which, sg in (("over", 1), ("under", -1)):
        q = chain(V["P"], F[side == sg], on)
        E = to_head(V["P"][q])
        print(which, len(q), "corners of the lip, longest step", round(float(np.linalg.norm(np.diff(E, axis=0), axis=1).max() * SIZE * 1000)), "mm", end="; ")
        seam[which] = I.n + np.arange(len(q)), q
        ends_[which] = lining(I, E, V["D"][q, jaw], into[q], which, look, level)
    for which in ("over", "under"):
        throat(I, *ends_[which], which)
    tongue(I, look["tongue"], level)
    teeth(I, look, level)
    X, wj, U, G = np.concatenate(I.h), np.concatenate(I.w), np.concatenate(I.u), np.concatenate(I.F)
    I.h = None
    P = from_head(X)
    G = G[np.linalg.norm(np.cross(P[G[:, 1]] - P[G[:, 0]], P[G[:, 2]] - P[G[:, 0]]), axis=1) > 1e-10]
    # shut, all of it lies inside her closed skin
    B = part("coat")
    Q, R = np.concatenate([A["P"], B["P"]]).astype(float), np.concatenate([A["F"], B["F"] + n0])
    held = np.concatenate([i for i, _ in seam.values()])
    X, was, now, far = drawn_in(X, G, held, Q, R)
    P = from_head(X)
    print(f"mouth: {len(G)} triangles, {len(P)} corners, {was} triangles stood out of the shut skin, now {now} (moved at most {far[0]} mm, teeth {far[1]} mm)")
    M = np.zeros((len(P), len(names)))
    M[:, jaw], M[:, head] = wj, 1 - wj
    for i, q in seam.values():                                 # on the lip itself exactly what the skin does
        M[i] = V["D"][q]
    parts = {"face": dict(P=V["P"], N=V["N"], T=V["T"], D=V["D"], F=F), "mouth": dict(P=P, N=faced(P, G, I.hard), T=U, D=M, F=G)}
    use, inv = np.unique(G, return_inverse=True)
    parts["mouth"] = {k: v[use] if k != "F" else inv.reshape(-1, 3) for k, v in parts["mouth"].items()}
    # hair that grows there goes with its skin
    ow, nw = old[:n0], new[:n0]
    for name in ("hair", "hair_back"):
        if name in prims:
            Z = part(name)
            lab = pieces(Z["F"], len(Z["P"]))
            hz = to_head(Z["P"].astype(float))
            strips = np.unique(lab[(Z["D"][:, jaw] > .01) & (hz[:, 2] > CORNER - GIVE)])
            did = 0
            for k in strips:
                q = np.flatnonzero(lab == k)
                j = int(np.linalg.norm(A["P"] - Z["P"][q[:2]].mean(0), axis=1).argmin())
                if abs(nw[j] - ow[j]) < .002:
                    continue
                a = Z["D"][q, jaw]
                b = a * nw[j] / max(ow[j], 1e-6) if nw[j] < ow[j] else 1 - (1 - a) * (1 - nw[j]) / max(1 - ow[j], 1e-6)
                Z["D"][q] *= ((1 - b) / np.maximum(1 - a, 1e-6))[:, None]
                Z["D"][q, jaw] = b
                did += 1
            if did:
                parts[name] = Z
            print(f"   {name}: {did} strips go another way")
    write(path, doc, blob, prims, parts, "mouth")


def write(path, doc, blob, prims, parts, step):
    """The same file; the parts that changed are written anew, and corners that did not change keep every byte."""
    old = {k: {a: glb.numbers(doc, blob, prims[k]["attributes"][a]) for a in ("JOINTS_0", "WEIGHTS_0", "NORMAL", "POSITION", "TEXCOORD_0")} for k in parts if k in prims}
    new = {}
    for name, p in parts.items():
        J, W = four(p["D"])
        at = {"POSITION": p["P"].astype("<f4"), "NORMAL": p["N"].astype("<f4"), "TEXCOORD_0": p["T"].astype("<f4"), "JOINTS_0": J, "WEIGHTS_0": W}
        if name in old:
            n = len(old[name]["POSITION"])
            for k in ("POSITION", "NORMAL", "TEXCOORD_0"):
                at[k][:n] = old[name][k]
            q = np.zeros((2, n, p["D"].shape[1]))
            for i, (j, w) in enumerate(((J[:n], W[:n]), (old[name]["JOINTS_0"], old[name]["WEIGHTS_0"]))):
                np.add.at(q[i], (np.repeat(np.arange(n), 4), j.astype(int).ravel()), w.astype(float).ravel())
            same = abs(q[0] - q[1]).max(1) < 4
            at["JOINTS_0"][:n][same], at["WEIGHTS_0"][:n][same] = old[name]["JOINTS_0"][same], old[name]["WEIGHTS_0"][same]
        assert len(at["POSITION"]) < 65536, name
        assert np.linalg.norm(at["NORMAL"], axis=1).min() > .99, f"{name}: a corner without a direction"      # the game's cook refuses it
        new[name] = at, p["F"].astype("<u2").ravel()
    put = {}
    for name, (at, F) in new.items():
        if name in prims:
            put |= {prims[name]["attributes"][k]: v for k, v in at.items()} | {prims[name]["indices"]: F}
    out = bytearray()

    def view(x):
        out.extend(b"\0" * (-len(out) % 4))
        i = len(out), len(x)
        out.extend(x)
        return i
    for i, a in enumerate(doc["accessors"]):
        v = doc["bufferViews"][a["bufferView"]]
        x = put[i].tobytes() if i in put else blob[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]]
        v["byteOffset"], v["byteLength"] = view(x)
        if i in put:
            a["count"] = len(put[i])
            if "min" in a:
                a["min"], a["max"] = put[i].min(0).tolist(), put[i].max(0).tolist()
    for name in [k for k in new if k not in prims]:
        at, F = new[name]
        ids = {}
        for k, x in (*at.items(), ("F", F)):
            o, l = view(x.tobytes())
            doc["bufferViews"].append({"buffer": 0, "byteOffset": o, "byteLength": l, "target": 34963 if k == "F" else 34962})
            kind = {"POSITION": ("VEC3", 5126), "NORMAL": ("VEC3", 5126), "TEXCOORD_0": ("VEC2", 5126), "JOINTS_0": ("VEC4", 5121), "WEIGHTS_0": ("VEC4", 5123), "F": ("SCALAR", 5123)}[k]
            a = {"bufferView": len(doc["bufferViews"]) - 1, "componentType": kind[1], "count": len(x), "type": kind[0]}
            if k == "WEIGHTS_0":
                a["normalized"] = True
            if k == "POSITION":
                a["min"], a["max"] = x.min(0).tolist(), x.max(0).tolist()
            doc["accessors"].append(a)
            ids[k] = len(doc["accessors"]) - 1
        doc["materials"].append({"name": name, "pbrMetallicRoughness": {"metallicFactor": 0, "roughnessFactor": .35}})
        doc["meshes"][0]["primitives"].append({"attributes": {k: v for k, v in ids.items() if k != "F"}, "indices": ids["F"], "material": len(doc["materials"]) - 1, "mode": 4})
    doc["asset"].setdefault("extras", {})[step] = f"art/leopard/{step}.py"
    glb.write(path, doc, bytes(out))


# ---------------------------------------------------------------------------------------------------------------- its picture
def paint(folder, S=1024):
    """After photographs of yawning snow leopards: lips black and wet, gums pink with dark blots, folds across the palate, the tongue rough with a furrow, teeth ivory, yellower at the root. All of it darker the deeper it lies."""
    from PIL import Image
    g = np.random.default_rng(11)
    c, high, rough, dim = np.zeros((S, S, 3)), np.zeros((S, S)), np.full((S, S), .35), np.ones((S, S))

    def noise(h, w, ky, kx):
        q = g.normal(size=(int(h // ky) + 4, int(w // kx) + 4)).astype("f4")
        im = np.asarray(Image.fromarray(q).resize((int(q.shape[1] * kx), int(q.shape[0] * ky)), Image.BICUBIC))
        return im[int(ky):int(ky) + h, int(kx):int(kx) + w]
    k_ = lambda t: np.clip(t, 0, 1)[..., None]  # noqa: E731
    mix = lambda a, b, t: a * (1 - k_(t)) + b * k_(t)  # noqa: E731
    col = lambda *v: np.array(v)  # noqa: E731
    BLACK, PINK, RED, PALE, INK = col(.075, .072, .080), col(.82, .53, .54), col(.66, .34, .36), col(.90, .67, .66), col(.17, .10, .10)

    def spot(r):
        x0, y0, w, h = (int(round(v * S)) for v in r)
        v, u = np.meshgrid((np.arange(h) + .5) / h, (np.arange(w) + .5) / w, indexing="ij")
        return (slice(y0, y0 + h), slice(x0, x0 + w)), u, v, (h, w)
    for which in STRIP:
        at, u, v, sh = spot(STRIP[which])
        n1, n2, n3 = noise(*sh, 26, 40), noise(*sh, 9, 14), noise(*sh, 3, 3)
        corner = 1 - ramp(np.minimum(u, 1 - u), .02, .16)
        edge = .37 + .035 * n1 + .02 * n2 + .10 * corner
        x = mix(PINK, PALE, .35 + .25 * n1) * (1 + .035 * n2 + .02 * n3)[..., None]
        x = mix(x, RED, .55 * np.exp(-((v - .46) / .07) ** 2) + .5 * corner)
        x = mix(x, INK, ramp(n1 + .5 * n2, 1.35, 1.75) * .75)
        x = mix(x, BLACK * (1 + .22 * n2 + .10 * n3)[..., None], ramp(edge - v, -.035, .035))
        c[at] = x
        high[at] = .5 * n2 + .25 * n3 + 1.2 * ramp(v, edge - .02, edge + .06)
        rough[at] = np.where(v < edge, .27, .30) + .03 * n2
        dim[at] = 1 - .45 * corner - .30 * np.exp(-((v - .42) / .06) ** 2)
    deep = lambda v: DEEP[0] + v * (DEEP[1] - DEEP[0])  # noqa: E731
    # palate and throat
    at, u, v, sh = spot(ROOM)
    x_, z = (u - .5) * 2 * WIDE, deep(v)
    n1, n2, n3 = noise(*sh, 46, 46), noise(*sh, 14, 14), noise(*sh, 3, 3)
    x = mix(PINK, PALE, .30 + .22 * n1) * (1 + .04 * n2 + .02 * n3)[..., None]
    bow = z + 2.2 * x_ ** 2 + .004 * n2
    folds = np.sin(2 * np.pi * (bow - .50) / .031) * ramp(z, .49, .56) * ramp(.80 - z, 0, .04)
    seam = np.exp(-(x_ / .0035) ** 2) * ramp(z, .40, .5)
    blots = ramp(n1 * .8 + .35 * n2 + 1.6 * np.exp(-((abs(x_) - .115) / .05) ** 2) * ramp(.56 - z, 0, .10), 1.30, 1.75)
    x = x * (1 - .20 * np.clip(-folds, 0, 1) + .05 * np.clip(folds, 0, 1) - .12 * seam)[..., None]
    x = mix(x, INK, .85 * blots)
    c[at], high[at], rough[at] = x, 1.5 * folds + .35 * n2 + .2 * n3 - .5 * seam, .33 + .04 * n2 + .5 * (1 - ramp(z, .24, .46))
    dim[at] = .05 + .95 * ramp(z, .17, .50)
    # the bed of the tongue
    at, u, v, sh = spot(FLOOR)
    n1, n2 = noise(*sh, 30, 30), noise(*sh, 8, 8)
    c[at], high[at], rough[at] = mix(RED, PINK, .35 + .25 * n1) * (1 + .05 * n2)[..., None], .5 * n2, .30 + .5 * (1 - ramp(deep(v), .24, .46))
    dim[at] = (.05 + .75 * ramp(deep(v), .19, .62))
    # the tongue: v runs from its root to its tip
    at, u, v, sh = spot(TONGUE)
    a = abs(u - .5) * 2
    n1, n2 = noise(*sh, 50, 36), noise(*sh, 12, 9)
    hooks = np.clip(noise(*sh, 5.5, 2.6), -1.6, 1.6) + .5 * np.clip(noise(*sh, 8, 3.4), -1.6, 1.6)
    where = ramp(.93 - a, 0, .25) * ramp(v, .10, .35) * (1 - .55 * ramp(v, .90, .99))
    x = mix(col(.86, .50, .55), col(.93, .66, .68), .35 + .22 * n1 + .25 * where) * (1 + .035 * n2)[..., None]
    x = x * (1 + (.075 * hooks * where))[..., None]
    furrow = np.exp(-((u - .5 - .006 * n1) / .020) ** 2) * ramp(v, .12, .3) * ramp(.97 - v, 0, .12)
    x = x * (1 - .26 * furrow)[..., None]
    x = mix(x, RED, .45 * ramp(a, .84, 1.0))
    c[at], high[at], rough[at] = x, 1.1 * hooks * where - 1.8 * furrow + .4 * n2, .38 + .07 * where
    dim[at] = .20 + .80 * ramp(v, .02, .42)
    # teeth: v from the root to the point
    at, u, v, sh = spot(TOOTH)
    n1, n2 = noise(*sh, 60, 9), noise(*sh, 24, 3)
    x = mix(col(.80, .62, .36), col(.92, .84, .66), ramp(v, .08, .45) + .10 * n1)
    x = mix(x, col(.95, .92, .82), ramp(v, .45, .95)) * (1 + .025 * n2 + .02 * n1)[..., None]
    cuff = ramp(.115 + .018 * np.cos(4 * np.pi * u) + .008 * n1 - v, -.012, .012)
    x = mix(x, col(.55, .34, .22), .55 * np.exp(-((v - .135) / .022) ** 2))
    c[at] = mix(x, PINK * .96, cuff)
    high[at], rough[at] = .5 * n2 * (1 - cuff) + 1.6 * cuff, .20 + .12 * cuff
    dim[at] = 1 - .25 * np.exp(-((v - .13) / .03) ** 2)
    c = c * (.20 + .80 * dim)[..., None]
    dy, dx = np.gradient(high)
    N = unit(np.stack([-dx * .55, dy * .55, np.ones_like(dx)], -1))
    folder = Path(folder)
    folder.mkdir(parents=True, exist_ok=True)
    orm = np.stack([.30 + .70 * dim, np.clip(rough, .12, .9), 0 * rough], -1)
    for name, a in (("albedo", c), ("normal", N * .5 + .5), ("orm", orm)):
        Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype("u1")).save(folder / f"mouth_{name}.png", optimize=True)
    print("painted", folder)


if __name__ == "__main__":
    if sys.argv[1] == "--paint":
        paint(sys.argv[2])
    else:
        for f in sys.argv[1:]:
            stem = Path(f).stem
            open_mouth(f, int(stem[-1]) if "_lod" in stem else 0)
