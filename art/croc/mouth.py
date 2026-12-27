# SPDX-License-Identifier: MIT
"""Opens the crocodile's mouth, in the finished model of every level:

  python3 art/croc/mouth.py models/mounts/croc/croc.glb models/mounts/croc/croc_lod1.glb ...
  python3 art/croc/mouth.py --paint models/textures/croc

The sculpt is one closed skin; nothing of it hung on the jaw. This cuts the skin along the line where the upper lip lies over the lower one, hangs everything under it on the jaw, and closes both halves
from the inside: palate, tongue, gums, the wall of the throat, a second row of teeth. With the mouth shut the crocodile looks as before. The inside has its own picture, on a corner of the head's that no
part of the model used (--paint). A model that has a mouth already is left alone. After it: art/kit/thick.py croc."""
import json
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit import glb  # noqa: E402

CORNER = 2.02                                                  # metres ahead: the corner of the mouth
THROAT = 1.80, 2.03                                            # between these the skin under it begins to go with the jaw; the deeper under the lips, the earlier: that skin has the longest way to go
PATCH = 1120 / 2048, 76 / 2048, 768 / 2048, 320 / 2048         # left, top, width, height in the head's picture; above the palate, below the tongue
NAME = "croc_mouth"                                            # says in the file that this was done


def ease(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def welded(P):
    _, w = np.unique(np.round(P, 5), axis=0, return_inverse=True)
    return w.ravel()


def pieces(F, w):
    """The connected piece of every corner."""
    f, lab = w[F], np.arange(w.max() + 1)
    while True:
        k = lab[f].min(1)
        new = lab.copy()
        np.minimum.at(new, f.ravel(), np.repeat(k, 3))
        new = new[new]
        if (new == lab).all():
            return lab[w]
        lab = new


# ---------------------------------------------------------------------------------------------------------------- where the lips meet
def lip_line(P, F):
    """[(z, y left, y right)]: the step under the upper lip, found in slices of the finest level: the height at which the outline jumps outward."""
    rows = []
    for z in np.arange(CORNER, 3.305, .01):
        d = P[F][:, :, 2] - z
        near = (d.min(1) < 0) & (d.max(1) > 0)
        pts = []
        for t, s in zip(P[F][near], d[near]):
            for i in range(3):
                j = (i + 1) % 3
                if s[i] * s[j] < 0:
                    pts.append(t[i] + (t[j] - t[i]) * s[i] / (s[i] - s[j]))
        c = np.array(pts)
        row = [z]
        for side in (1, -1):
            guess = np.interp(z, [2.02, 2.1, 2.2, 2.3, 2.4, 2.9, 3.0, 3.1, 3.2, 3.3], [.895, .875, .845, .815, .803, .802, .803, .818, .795, .795])
            ys = np.arange(guess - .030, guess + .030, .0015)
            q = c[(c[:, 0] * side > .02) & (np.abs(c[:, 1] - guess) < .05)]
            if len(q) < 4:
                row.append(np.nan)
                continue
            q = q[np.argsort(q[:, 1])]
            x = np.interp(ys, q[:, 1], np.abs(q[:, 0]))
            step = np.interp(ys + .0045, ys, x) - np.interp(ys - .0045, ys, x)
            step = step - .10 * np.abs(ys - guess)
            row.append(ys[int(np.argmax(step))] - .003)
        rows.append(row)
    r = np.array(rows)
    for k in (1, 2):
        ok = np.isfinite(r[:, k])
        v = np.interp(r[:, 0], r[ok, 0], r[ok, k])
        m = np.array([np.median(v[max(0, i - 2):i + 3]) for i in range(len(v))])          # single slices that found a tooth or a scale
        r[:, k] = np.convolve(np.pad(m, 2, mode="edge"), [.1, .2, .4, .2, .1], "valid")
    return r


def over(P, line):
    """How high above the line of the lips a place is, metres."""
    left = np.interp(P[:, 2], line[:, 0], line[:, 1])
    right = np.interp(P[:, 2], line[:, 0], line[:, 2])
    w = ease(-.05, .05, P[:, 0])
    return P[:, 1] - (left * w + right * (1 - w))


# ---------------------------------------------------------------------------------------------------------------- the cut
def cut(V, F, h):
    """Splits the triangles `h` changes its sign in. V: {name: values per corner}. -> V, F, which side each triangle is on, `h` with the new corners, which lie on the line, and
    {edge: how far from its first end it was split}."""
    h = np.where(np.abs(h) < 4e-4, 0.0, h)                      # a corner that is as good as on the line is on it
    n, new, F2, up = len(h), {}, [], []
    add = {k: [] for k in V}

    def on(a, b):
        key = (min(a, b), max(a, b))
        if key not in new:
            t = h[key[0]] / (h[key[0]] - h[key[1]])
            for k, v in V.items():
                add[k].append(v[key[0]] * (1 - t) + v[key[1]] * t)
            new[key] = n + len(new)
        return new[key]
    for f in F:
        s = h[f]
        if (s >= 0).all() or (s <= 0).all():
            F2.append(f)
            up.append(s.sum() > 0)
            continue
        ring = []                                              # the outline with the points on the line, then one half after the other
        for i in range(3):
            a, b = f[i], f[(i + 1) % 3]
            ring.append((a, h[a]))
            if h[a] * h[b] < 0:
                ring.append((on(a, b), 0.0))
        for side in (1, -1):
            q = [a for a, x in ring if x * side >= 0]
            for i in range(1, len(q) - 1):
                F2.append(np.array([q[0], q[i], q[i + 1]]))
                up.append(side > 0)
    V = {k: np.concatenate([v, np.array(add[k]).reshape(-1, *v.shape[1:])]) if add[k] else v for k, v in V.items()}
    return V, np.array(F2), np.array(up), np.concatenate([h, np.zeros(len(new))]), {k: h[k[0]] / (h[k[0]] - h[k[1]]) for k in new}


def follow(V, F, h, cuts):
    """The neighbours of the cut triangles that weren't cut themselves: where such an edge was split they are split at the same place, or the skin would gape there."""
    P = V["P"]
    name = lambda i: tuple(np.round(P[i], 5))  # noqa: E731
    at = {}
    for (a, b), t in cuts.items():
        at[name(a), name(b)], at[name(b), name(a)] = t, 1 - t
    ends = {q for pair in at for q in pair}
    n, add, out, todo = len(P), {k: [] for k in V}, [], [list(f) for f in F]
    near = {i for i in np.unique(F) if name(i) in ends}
    while todo:
        f = todo.pop()
        for i in range(3):
            a, b, c = f[i], f[(i + 1) % 3], f[(i + 2) % 3]
            if a in near and b in near and (name(a), name(b)) in at:
                t = at[name(a), name(b)]
                for k, v in V.items():
                    add[k].append(v[a] * (1 - t) + v[b] * t)
                m = n + len(add["P"]) - 1
                todo += [[a, m, c], [m, b, c]]
                break
        else:
            out.append(f)
    many = len(add["P"])
    V = {k: np.concatenate([v, np.array(add[k]).reshape(-1, *v.shape[1:])]) if many else v for k, v in V.items()}
    return V, np.array(out), np.concatenate([h, np.zeros(many)])


def chain(P, F, on):
    """The open edge along the line, from the right corner of the mouth round the snout to the left one: corners of P. on: which corners lie on the line."""
    w = welded(P)
    first = np.full(w.max() + 1, -1)
    mine = np.unique(F)[::-1]                                  # the other half has corners of its own at the same places
    first[w[mine]] = mine
    e = np.concatenate([w[F[:, [i, (i + 1) % 3]]] for i in range(3)])
    k, many = np.unique(np.sort(e, 1), axis=0, return_counts=True)
    ow = np.zeros(w.max() + 1, bool)
    ow[w[on]] = True
    k = k[(many == 1) & ow[k].all(1)]
    to = {}
    for a, b in k:
        to.setdefault(a, []).append(b), to.setdefault(b, []).append(a)
    best = []
    for a in to:                                               # the longest way through
        if len(to[a]) == 1:
            way, seen = [a], {a}
            while nxt := [b for b in to[way[-1]] if b not in seen]:
                b = max(nxt, key=lambda b: len(to[b]))
                way.append(b), seen.add(b)
            if len(way) > len(best):
                best = way
    c = first[np.array(best)]
    return c if P[c[0], 0] < P[c[-1], 0] else c[::-1]


def thinned(P, off):
    """Which of a chain of places are needed so that no other is further than `off` from it."""
    keep, todo = {0, len(P) - 1}, [(0, len(P) - 1)]
    while todo:
        a, b = todo.pop()
        if b - a < 2:
            continue
        d = P[b] - P[a]
        t = np.clip((P[a + 1:b] - P[a]) @ d / max(d @ d, 1e-12), 0, 1)
        far = np.linalg.norm(P[a + 1:b] - P[a] - t[:, None] * d, axis=1)
        i = int(far.argmax())
        if far[i] > off:
            keep.add(a + 1 + i)
            todo += [(a, a + 1 + i), (a + 1 + i, b)]
    return np.array(sorted(keep))


# ---------------------------------------------------------------------------------------------------------------- the inside
ROOF = [(.0, .0), (.010, -.004), (.024, .010), (.045, .026), (None, .55, .034), (None, 1.0, .038)]          # metres inward (or a share of the way to the middle), and up: gum, then the palate
FLOOR = [(.0, .0), (.010, .005), (.022, -.010), (.036, -.030), (None, .42, -.036), (None, .55, -.020), (None, 1.0, -.012)]          # gum, the groove beside the tongue, the tongue


def lining(E, rows, upper, room):
    """The inside of one half from its edge E (right corner .. left corner) -> places, picture places, triangles. room: how high the head is above the lips there, or deep below them."""
    half = np.abs(E[:, 0])
    z = E[:, 2]
    zm = np.where(z > 3.18, 3.18 + (z - 3.18) * .35, z)
    by = [E[E[:, 0] * s > 0] for s in (1, -1)]
    by = [q[np.argsort(q[:, 2])] for q in by]
    level = lambda v, at: sum(np.interp(at, q[:, 2], v(q)) for q in by) / 2          # both sides meet in the middle at one height  # noqa: E731
    mid = np.stack([np.zeros(len(E)), level(lambda q: q[:, 1], zm), zm], 1)
    deep = np.empty(len(E))
    deep[:] = room
    order = np.argsort(z)
    deep = np.interp(zm, z[order], np.convolve(np.pad(deep[order], 3, mode="edge"), np.ones(7) / 7, "valid"))
    way = mid - E
    far = np.maximum(np.linalg.norm(way, axis=1), 1e-6)
    back = ease(CORNER, CORNER + .10, z)                       # it runs out flat at the corners
    P, T = [], []
    v0, along = (0.0 if upper else .5), (z - CORNER) / (3.34 - CORNER)
    for r in rows:
        a = np.minimum(r[0], far * (.30 + 6 * r[0])) / far if r[0] is not None else np.full(len(E), r[1])
        up = r[-1] * np.minimum(1.0, (deep if r[0] is None else room) * .55 / .040) * ((ease(CORNER, CORNER + .10, zm) if r[0] is None else back) if r[0] != 0 else 1)
        P.append(E + way * (np.clip(a, 0, 1) + (.03 if r[0] is None and r[1] == 1 else 0))[:, None] +          # the halves lie a little over each other in the middle
                 np.stack([0 * up, up, 0 * up], 1))
        side = np.sign(E[:, 0]) * half * (1 - np.clip(a, 0, 1)) / .30                      # -1 .. 1 across
        T.append(np.stack([PATCH[0] + PATCH[2] * np.clip(along, .004, .996), PATCH[1] + PATCH[3] * (v0 + .25 + .235 * np.clip(side, -1, 1))], 1))
    n, m = len(E), len(rows)
    i = np.arange(n * m).reshape(m, n)
    a, b, c, d = i[:-1, :-1].ravel(), i[:-1, 1:].ravel(), i[1:, 1:].ravel(), i[1:, :-1].ravel()
    F = np.concatenate([np.stack([a, b, c], 1), np.stack([a, c, d], 1)])
    return np.concatenate(P), np.concatenate(T), F, i


def facing(P, F, way):
    """The triangles turned so that they look along `way` (per triangle)."""
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    F = F.copy()
    t = (n * way).sum(1) < 0
    F[t] = F[t][:, ::-1]
    return F[np.linalg.norm(n, axis=1) > 1e-9]


def smooth_normals(P, F):
    w = welded(P)
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    s = np.zeros((w.max() + 1, 3))
    for i in range(3):
        np.add.at(s, w[F[:, i]], n)
    s = s[w]
    return s / np.maximum(np.linalg.norm(s, axis=1), 1e-12)[:, None]


# ---------------------------------------------------------------------------------------------------------------- one file
def rises(P, lab, i):
    """Whether the thin end of this tooth is up: then it stands in the lower jaw."""
    p = P[lab == i]
    lo, hi = p[p[:, 1] <= np.quantile(p[:, 1], .2)], p[p[:, 1] >= np.quantile(p[:, 1], .8)]
    wide = [np.ptp(x[:, 0]) + np.ptp(x[:, 2]) for x in (lo, hi)]
    return bool(wide[1] < wide[0])


def teeth_of(P, lab, line):
    """The pieces that are teeth."""
    ids, many = np.unique(lab, return_counts=True)
    out = []
    for i in ids:
        p = P[lab == i]
        if i != ids[many.argmax()] and p[:, 2].min() >= 2.38 and np.ptp(p[:, 1]) <= .13 and np.abs(over(p, line)).min() <= .03:
            out.append(i)
    return out


def open_mouth(path, line, below):
    """below: the middles of the teeth of the lower jaw, found on the finest level."""
    doc, blob = glb.read(path)
    if doc["asset"].get("extras", {}).get("mouth"):
        print(f"{Path(path).name}: has a mouth already")
        return
    names = [doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"]]
    head, jaw = names.index("head"), names.index("jaw")
    prim = next(p for p in doc["meshes"][0]["primitives"] if doc["materials"][p["material"]]["name"] == "head")
    g = lambda k, r=False: glb.numbers(doc, blob, prim["attributes"][k], r).astype(float)  # noqa: E731
    P, N, T, J, W = g("POSITION"), g("NORMAL"), g("TEXCOORD_0"), g("JOINTS_0").astype(int), g("WEIGHTS_0", True)
    F = glb.numbers(doc, blob, prim["indices"]).reshape(-1, 3).astype(int)
    full = np.zeros((len(P), len(names)))                      # weights by joint: they can be mixed
    np.add.at(full, (np.repeat(np.arange(len(P)), 4), J.ravel()), W.ravel())
    lab = pieces(F, welded(P))
    ids, many = np.unique(lab, return_counts=True)
    skin = lab == ids[many.argmax()]
    before, turned = len(F), 0
    for i in ids:                                              # the teeth came out of the sculpt inside out: one saw through their front onto their back
        q, f = np.flatnonzero(lab == i), lab[F[:, 0]] == i
        c = P[q].mean(0)
        if i != ids[many.argmax()] and np.linalg.det(P[F[f]] - c).sum() < 0 and (N[q] * (P[q] - c)).sum(1).mean() < 0:
            F[f], N[q] = F[f][:, ::-1], -N[q]
            turned += 1

    # the skin
    fs = skin[F[:, 0]]
    V = {"P": P, "N": N, "T": T, "W": full}
    h = np.where(skin & (P[:, 2] > CORNER - .06), over(P, line), 1.0)
    ahead = P[F][:, :, 2].min(1) > CORNER - .012               # only triangles before the corner are cut
    V2, F2, up, h2, cuts = cut(V, F[fs & ahead], h)
    V2, rest, h2 = follow(V2, F[~(fs & ahead)], h2, cuts)
    P, N, T, full = V2["P"], V2["N"], V2["T"], V2["W"]
    N /= np.maximum(np.linalg.norm(N, axis=1), 1e-9)[:, None]
    # the lower half gets corners of its own
    under = h2[rest].max(1) < 1e-9                             # uncut triangles behind the corner that lie all below the line go with the lower half: else the skin gapes between them and the cut ones
    low = np.unique(np.concatenate([F2[~up].ravel(), rest[under].ravel()]))
    to = np.arange(len(P))
    shared = np.intersect1d(low, np.unique(np.concatenate([F2[up].ravel(), rest[~under].ravel()])))
    corner = (P[shared, 2] < CORNER + .004) | (h2[shared] < -1e-9)          # but none at the very corner, where the skin goes on, nor below the line
    mine = shared[~corner]
    to[mine] = len(P) + np.arange(len(mine))
    P, N, T, full, h2 = (np.concatenate([x, x[mine]]) for x in (P, N, T, full, h2))
    Fl, Fu = to[F2[~up]], F2[up]
    rest = np.where(under[:, None], to[rest], rest)
    lower = h2 < -1e-9
    lower[Fl] = lower[rest[under]] = True
    # what goes with the jaw: all under the line, less and less behind the corner; and round the corner the cheek gives
    y = over(P, line)
    is_skin = np.concatenate([skin, np.ones(len(P) - len(skin), bool)])
    back = np.maximum(THROAT[0] - 1.3 * np.clip(-y - .03, 0, .25), 1.64)          # not as far as the seam with the body's part (1.62): that would tear open
    pull = ease(0, 1, (P[:, 2] - back) / (THROAT[1] - back))
    half, ahead_ = ease(.05, -.05, y), ease(CORNER, CORNER + .07, P[:, 2])          # at the corner both lips go halfway; further ahead the lower one goes all the way and the upper one stays
    share = pull * np.where(lower, 1 - (1 - half) * (1 - ahead_), half * (1 - ahead_)) * is_skin
    gum = full[:, head] + full[:, names.index("neck_004")]
    share = share * np.minimum(gum, 1)

    def give(full, share, of):
        full = full.copy()
        s = share / np.maximum(full[:, of].sum(1), 1e-9)
        full[:, of] *= (1 - np.clip(s, 0, 1))[:, None]
        full[:, jaw] += share
        return full
    full = give(full, share, [head, names.index("neck_004")])

    # where the cut took a bit of the overhanging upper lip along, the lower one would show it as a spike: it is drawn in to where the lip is beside it. With the mouth shut the upper lip lies over it
    c = chain(P, Fl, np.abs(h2) < 1e-9)
    for side in (1, -1):
        q = c[(P[c, 0] * side > .02) & (P[c, 2] < 3.27)]
        q = q[np.argsort(P[q, 2])]
        z = np.arange(CORNER, 3.27, .004)
        x = np.interp(z, P[q, 2], P[q, 0] * side)
        wide = np.lib.stride_tricks.sliding_window_view(np.pad(x, 8, mode="edge"), 17)
        x = np.convolve(np.pad(np.quantile(wide, .30, axis=1), 4, mode="edge"), np.hanning(11)[1:-1] / np.hanning(11).sum(), "valid")
        k = np.flatnonzero(lower & is_skin & (P[:, 0] * side > .02) & (y > -.022) & (P[:, 2] > CORNER + .03) & (P[:, 2] < 3.27))
        most = np.interp(P[k, 2], z, x) + .001 + .9 * np.maximum(-y[k] - .003, 0)
        P[k, 0] = side * np.minimum(P[k, 0] * side, most)

    # the teeth there are: one whose thin end is up belongs below
    parts, teeth = [(Fu, None), (Fl, None), (rest, None)], []
    for i in teeth_of(P[:len(lab)], lab, line):
        q = np.flatnonzero(lab == i)
        if np.linalg.norm(below - P[q].mean(0), axis=1).min() < .012:
            full[q] = 0
            full[q, jaw] = 1
        else:
            teeth.append(q)
    print(f"{Path(path).name}: {turned} pieces were inside out, {len(teeth)} upper teeth,", end=" ")

    new = []
    def piece(p, t, f, way, joint):
        f = facing(p, f, way)
        w = np.zeros((len(p), len(names)))
        if np.ndim(joint):
            w = joint
        else:
            w[:, joint] = 1
        new.append((p, smooth_normals(p, f), t, w, f))
    # palate, tongue, throat
    level = {"croc": .0015, "croc_lod1": .003, "croc_lod2": .006, "croc_lod3": .016}.get(Path(path).stem, .003)
    rowsR, rowsF = (ROOF, FLOOR) if level < .005 else (ROOF[:1] + ROOF[2:3] + ROOF[-1:], FLOOR[:1] + FLOOR[3:4] + FLOOR[-1:])
    edges, ends = {}, {}
    for name, f, rows, joint, s in (("roof", Fu, rowsR, head, -1.), ("floor", Fl, rowsF, jaw, 1.)):
        c = chain(P, f, np.abs(h2) < 1e-9)
        near = np.flatnonzero(P[c, 2] < CORNER + (.26 if level < .005 else 0))          # by the corner the lip bends when the jaw opens: it keeps all its points there
        c = c[np.union1d(thinned(P[c], level), near)]
        E = P[c]
        top = P[is_skin & (np.abs(P[:, 0]) < .10)]
        y_ = np.array([top[np.abs(top[:, 2] - z) < .05][:, 1].max() if s < 0 else top[np.abs(top[:, 2] - z) < .05][:, 1].min() for z in E[:, 2]])
        room = np.maximum(np.abs(y_ - E[:, 1]), .02)
        p, t, ff, grid = lining(E, rows, s < 0, room)
        w = np.tile(full[c], (len(rows), 1))                   # all of the inside goes the way of the lip it hangs on
        piece(p, t, ff, np.tile([0, s, 0], (len(ff), 1)), w)
        k = np.concatenate([grid[:, 0], grid[::-1, -1][1:]])
        edges[name], ends[name] = np.concatenate([E, full[c]], 1), np.concatenate([p[k], w[k]], 1)          # its rear end, from corner to corner
        print(f"{name} edge {len(c)} -> {len(E)} from z {E[0][2]:.3f} to {E[-1][2]:.3f},", end=" ")
    # the wall at the back of the throat: a fold between the rear ends of palate and tongue that opens with the jaw
    across = lambda q: np.stack([np.interp(np.linspace(0, 1, 9), np.linspace(0, 1, len(q)), q[:, k]) for k in range(q.shape[1])], 1)  # noqa: E731
    top, low_ = across(ends["roof"]), across(ends["floor"])
    full_w = np.concatenate([top[:, 3:], (top + low_)[:, 3:] / 2, low_[:, 3:]])
    top, low_ = top[:, :3], low_[:, :3]
    fold = (top + low_) / 2 - [0, 0, .09] * np.sin(np.pi * np.linspace(0, 1, 9))[:, None]
    p = np.concatenate([top + [0, .004, .005], fold, low_ + [0, -.004, .005]])          # its edges lie behind theirs
    i = np.arange(27).reshape(3, 9)
    q = [i[:-1, :-1].ravel(), i[:-1, 1:].ravel(), i[1:, 1:].ravel(), i[1:, :-1].ravel()]
    ff = np.concatenate([np.stack([q[0], q[1], q[2]], 1), np.stack([q[0], q[2], q[3]], 1)])
    wide = np.clip(p[:, 0] / .30, -1, 1)
    t = np.stack([np.full(27, PATCH[0] + PATCH[2] * .006), PATCH[1] + PATCH[3] * (.25 + .20 * wide)], 1)
    opened = p - np.repeat([[0, 0, 0], [0, .1, 0], [0, .2, 0]], 9, axis=0)          # which way it looks shows only when it is open
    n = np.cross(opened[ff[:, 1]] - opened[ff[:, 0]], opened[ff[:, 2]] - opened[ff[:, 0]])
    ff[n[:, 2] < 0] = ff[n[:, 2] < 0][:, ::-1]
    new.append((p, smooth_normals(opened, ff), t, full_w, ff))
    # the skin that is stretched between the jaws at the corner, and behind it nothing: palate and tongue meet there
    if level < .01:
        n, m = (7, 6) if level < .002 else (4, 4)
        for s in (0, 1):
            a, b = ([q[::-1] if s else q for q in (edges["roof"], edges["floor"])])
            z = np.linspace(min(edges["roof"][0 if s == 0 else -1][2], edges["floor"][0 if s == 0 else -1][2]), CORNER + .19, n)
            order = lambda q: q[np.sign(q[:, 0]) == np.sign(q[0, 0])]  # noqa: E731
            up_, lo_ = (np.stack([np.interp(z, order(q)[:, 2], order(q)[:, k]) for k in range(a.shape[1])], 1) for q in (a, b))
            v = np.linspace(0, 1, m)[:, None, None]
            w = (lo_[None, :, 3:] * (1 - v) + up_[None, :, 3:] * v).reshape(n * m, -1)
            up_, lo_ = up_[:, :3], lo_[:, :3]
            p = lo_[None] * (1 - v) + up_[None] * v
            k = np.sin(np.pi * v[..., 0]) * np.linspace(0, 1, n)[None] ** 1.5
            p[..., 2] -= .055 * k                               # its free edge is a bow
            p[..., 0] -= np.sign(a[0, 0]) * (.006 * np.sin(np.pi * v[..., 0]) + .010 * k)
            i = np.arange(n * m).reshape(m, n)
            q = [i[:-1, :-1].ravel(), i[:-1, 1:].ravel(), i[1:, 1:].ravel(), i[1:, :-1].ravel()]
            ff = np.concatenate([np.stack([q[0], q[1], q[2]], 1), np.stack([q[0], q[2], q[3]], 1)])
            u, vv = np.meshgrid(np.linspace(0, 1, n), np.linspace(0, 1, m))
            t = np.stack([PATCH[0] + PATCH[2] * (.01 + .10 * u.ravel()), PATCH[1] + PATCH[3] * (.06 + .10 * vv.ravel())], 1)
            p = p.reshape(-1, 3)
            wide_open = p + np.outer(vv.ravel(), [0, .2, 0])      # shut, it is folded flat: which way it looks shows only when it is open
            for f in (ff, ff[:, ::-1]):                        # it is seen from both sides
                new.append((p, smooth_normals(wide_open, f), t, w, f))
    # the lower row: every upper tooth once more, upside down, in the gap before the next one and inside the lip
    if level < .005:
        sky = P[is_skin & ~lower & (over(P, line) > .012)]
        for side in (1, -1):
            row = sorted((q for q in teeth if P[q, 0].mean() * side > 0), key=lambda q: P[q, 2].mean())
            f_of = {}
            for f in rest:
                f_of.setdefault(lab[f[0]] if f[0] < len(lab) else -1, []).append(f)
            for q, nxt in zip(row, row[1:]):
                f = np.array(f_of[lab[q[0]]])
                back = np.full(len(P), -1)
                back[q] = np.arange(len(q))
                p, n = P[q].copy(), N[q].copy()
                c, d = p.mean(0), P[nxt].mean(0)
                z = (c[2] + d[2]) / 2
                E = edges["floor"]
                E = E[np.sign(E[:, 0]) == side]
                E = E[np.argsort(E[:, 2])]
                x, y0 = np.interp(z, E[:, 2], E[:, 0]), np.interp(z, E[:, 2], E[:, 1])
                x -= side * .013
                near = sky[np.hypot(sky[:, 0] - x, sky[:, 2] - z) < .016]                    # the skin over it: with the mouth shut its tip stays under that
                tall = min(np.ptp(p[:, 1]) * .80, (near[:, 1].min() if len(near) else 9) - y0 - .006)
                p[:, 1] = y0 - .006 + (p[:, 1].max() - p[:, 1]) / np.ptp(p[:, 1]) * tall
                p[:, 0] = (p[:, 0] - c[0]) * .85 + x
                p[:, 2] = (p[:, 2] - c[2]) * .85 + z - (.006 if z > 3.2 else 0)
                w = np.zeros((len(q), len(names)))
                w[:, jaw] = 1
                new.append((p, n * [1, -1, 1], T[q], w, back[f][:, ::-1]))
    for p, n, t, w, f in list(new):                            # close to the corner what is stretched may turn over: there the inside is seen from both sides
        k = f[p[f][:, :, 2].min(1) < CORNER + .05]
        if len(k) and not np.array_equal(np.sort(f[:len(f) // 2], 1), np.sort(k[:len(f) // 2], 1)) and t[:, 0].max() > PATCH[0]:
            new.append((p, -n, t, w, k[:, ::-1]))
    F = np.concatenate([Fu, Fl, rest])
    for p, n, t, w, f in new:
        F = np.concatenate([F, f + len(P)])
        P, N, T, full = np.concatenate([P, p]), np.concatenate([N, n]), np.concatenate([T, t]), np.concatenate([full, w])
    used = np.unique(F)
    to = np.zeros(len(P), int)
    to[used] = np.arange(len(used))
    P, N, T, full, F = P[used], N[used], T[used], full[used], to[F]
    J = np.argsort(-full, 1, kind="stable")[:, :4]
    W = np.take_along_axis(full, J, 1)
    W /= W.sum(1, keepdims=True)
    q = np.floor(W * 65535 + .5).astype(int)
    q[np.arange(len(q)), W.argmax(1)] += 65535 - q.sum(1)
    J = np.where(q > 0, J, 0)
    assert len(P) < 65536
    P = P.astype("<f4")
    write(path, doc, blob, prim, {"POSITION": P, "NORMAL": N.astype("<f4"), "TEXCOORD_0": T.astype("<f4"), "JOINTS_0": J.astype("|u1"), "WEIGHTS_0": q.astype("<u2")}, F.astype("<u2").ravel())
    print(f"{before} -> {len(F)} triangles, {len(P)} corners")


def write(path, doc, blob, prim, at, F):
    """The same file with other numbers for this part."""
    new = {prim["attributes"][k]: v for k, v in at.items()} | {prim["indices"]: F}
    out = bytearray()
    for i, a in enumerate(doc["accessors"]):
        v = doc["bufferViews"][a["bufferView"]]
        x = new[i].tobytes() if i in new else blob[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]]
        out.extend(b"\0" * (-len(out) % 4))
        v["byteOffset"], v["byteLength"] = len(out), len(x)
        out.extend(x)
        if i in new:
            a["count"] = len(new[i])
    a = doc["accessors"][prim["attributes"]["POSITION"]]
    a["min"], a["max"] = at["POSITION"].min(0).tolist(), at["POSITION"].max(0).tolist()
    doc["asset"].setdefault("extras", {})["mouth"] = "art/croc/mouth.py"
    glb.write(path, doc, bytes(out))


# ---------------------------------------------------------------------------------------------------------------- its picture
def paint(folder):
    """An old crocodile's mouth: pale, between cream and flesh; the palate in low cross folds, the tongue broad, grown on, with fine pores; the gums redder, dark in their grooves, and dark towards the throat."""
    from PIL import Image
    folder = Path(folder)
    a, n, o = (np.asarray(Image.open(folder / f"head_{k}.png").convert("RGB"), float) / 255 for k in ("albedo", "normal", "orm"))
    S = len(a)
    x0, y0, w, h = (int(round(v * S)) for v in PATCH)
    g = np.random.default_rng(7)

    def noise(k, stretch=1):
        q = g.normal(size=(h // k + 3, w // (k * stretch) + 3))
        im = Image.fromarray(q.astype("f4")).resize((w + 2 * k * stretch, h + 2 * k), Image.BICUBIC)
        return np.asarray(im)[k:k + h, k * stretch:k * stretch + w]
    u, v = np.meshgrid((np.arange(w) + .5) / w, (np.arange(h) + .5) / h)          # 0 corner .. 1 snout; upper half palate, lower half tongue
    roof = v < .5
    across = np.abs((v * 2) % 1 - .5) / .47                    # 0 in the middle, 1 at the widest edge
    half = np.interp(u, [0, .1, .3, .55, .8, .93, 1], [.36, .33, .27, .215, .17, .14, .05]) / .30          # how wide the mouth is there: the gum follows it
    e = np.clip(across / half, 0, 1.4)
    n1, n2, n3, fine = noise(40), noise(14), noise(5), noise(2)
    cream, flesh, red, dark = (np.array(c) for c in ((.74, .60, .44), (.66, .42, .33), (.50, .22, .18), (.10, .055, .045)))
    k = lambda t: np.clip(t, 0, 1)[..., None]  # noqa: E731
    c = cream * (1 - k(.42 + .30 * n1)) + flesh * k(.42 + .30 * n1)
    c = c * (1 + .06 * n2 + .05 * n3 + .03 * fine)[..., None]
    gum = ease(.80, .93, e)
    c = c * (1 - k(.75 * gum)) + red * (1 + .10 * n3)[..., None] * k(.75 * gum)
    folds = np.sin(2 * np.pi * (u * 30 + .10 * n2 + 1.6 * np.minimum(e, 1) ** 2)) * roof * (1 - gum)
    seam = np.exp(-(across / .030) ** 2)
    groove = .7 * np.exp(-((e - .62 - .03 * n1) / .10) ** 2) * ~roof * ease(.02, .12, u) * ease(.98, .90, u)
    pores = np.clip(noise(2, 2) - 1.5, 0, 1) * ~roof * (e < .55)
    height = .35 * folds + .30 * n3 + .22 * n2 - 1.6 * groove - .8 * seam * roof - .9 * pores + .6 * gum
    c = c * (1 - .16 * np.clip(-folds, 0, 1) - .55 * groove - .20 * seam * roof - .22 * pores)[..., None]
    deep = ease(.22, .0, u)
    c = c * (1 - .80 * k(deep)) + dark * .80 * k(deep)
    c = c * (1 - .25 * k(ease(.95, 1.25, e)))
    dy, dx = np.gradient(height)
    N = np.stack([-dx * 1.1, dy * 1.1, np.ones_like(dx)], -1)          # as the head's own: green up
    N /= np.linalg.norm(N, axis=-1, keepdims=True)
    orm = np.stack([np.clip(.92 - .5 * groove - .45 * deep, .2, 1), np.clip(.34 + .06 * n2 + .10 * gum, .2, .7), 0 * u], -1)          # wet
    m = 12                                                     # and the edge goes on round it, for the smaller pictures of the game
    for big, new in ((a, c), (n, N * .5 + .5), (o, orm)):
        big[y0 - m:y0 + h + m, x0 - m:x0 + w + m] = np.pad(np.clip(new, 0, 1), ((m, m), (m, m), (0, 0)), mode="edge")
    for name, x in (("albedo", a), ("normal", n), ("orm", o)):
        Image.fromarray((x * 255 + .5).astype("u1")).save(folder / f"head_{name}.png", optimize=True)
    print("painted", x0, y0, w, h)


if __name__ == "__main__":
    if sys.argv[1] == "--paint":
        paint(sys.argv[2])
    else:
        files = sys.argv[1:]
        first = Path(files[0]).with_name("croc.glb")           # the line is found on the finest one and holds for all
        side = Path(__file__).with_name("lips.json")
        if not side.exists():
            doc, blob = glb.read(first)
            prim = next(p for p in doc["meshes"][0]["primitives"] if doc["materials"][p["material"]]["name"] == "head")
            P, F = glb.numbers(doc, blob, prim["attributes"]["POSITION"]).astype(float), glb.numbers(doc, blob, prim["indices"]).reshape(-1, 3).astype(int)
            lab = pieces(F, welded(P))
            ids, many = np.unique(lab, return_counts=True)
            line = lip_line(P, F[lab[F[:, 0]] == ids[many.argmax()]])
            low = [P[lab == i].mean(0) for i in teeth_of(P, lab, line) if rises(P, lab, i)]
            rows = lambda q: "[" + ",\n  ".join(json.dumps([round(float(x), 4) for x in r]) for r in q) + "]"  # noqa: E731
            side.write_text('{"line": ' + rows(line) + ',\n "lower teeth": ' + rows(low) + "}\n")
        found = json.loads(side.read_text())
        for f in files:
            open_mouth(f, np.array(found["line"]), np.array(found["lower teeth"]))
