# SPDX-License-Identifier: MIT
"""Two small cures on the finished models, every level, with tack and without:

  python3 art/leopard/cures.py models/mounts/leopard/leopard.glb models/mounts/leopard/leopard_lod1.glb ...

1. The shoulder blade. Over it the coat has a corner every ten to fifteen centimetres, so when the blade comes up out of the back (`stalk`, `crouch`) its edge was a cone with flat sides. There the triangles are cut finer, the new
   corners take the blade's share from a bowed sheet through the old ones, and the slopes on the back get more of it, the edge itself does not: the same height, a rounded ridge. At rest the back is what it was.
2. The throat. Right under the chin the coat had an open slot, 17 centimetres wide and 5 high, behind the ruff: from the front one looked into her neck and out again. It is sewn up with the corners of its own rim.

A file that has them already is left alone. After mouth.py or before it, both ways work."""
import importlib.util
import sys
from pathlib import Path

import numpy as np

_q = importlib.util.spec_from_file_location("leopard_mouth", Path(__file__).with_name("mouth.py"))
M = importlib.util.module_from_spec(_q)
_q.loader.exec_module(M)
unit, places = M.unit, M.places

BLADE = (.15, 1.72, .60), .34                                  # the left one's upper edge, and how far round it the coat is cut finer, metres
FINE = [(.055, .05), (.11, .08), None, None]                   # by level: edges longer than this over which the share changes more than that are cut in two
SLOT = (0, 1.368, 1.556), (.105, .035, .020)                   # where the slot under the chin lies, and how far its rim reaches
ROUND = 2.6, (1.48, 1.62), (.24, .36)                          # how much rounder the slopes get; from which height on; how far round the edge it fades


def cut_edges(A, cut):
    """Every edge in `cut` (pairs of places) gets a corner in its middle; triangles beside it are divided so that nothing gapes. -> the part, and for every new corner the two it lies between."""
    w, n = places(A["P"]), len(A["P"])
    new, F = {}, []

    def mid(a, b):
        k = (min(a, b), max(a, b))
        return new.setdefault(k, n + len(new))
    for f in A["F"].tolist():
        on = [(min(w[f[i]], w[f[(i + 1) % 3]]), max(w[f[i]], w[f[(i + 1) % 3]])) in cut for i in range(3)]
        k = sum(on)
        if k == 0:
            F.append(f)
        elif k == 3:
            a, b, c = f
            x, y, z = mid(a, b), mid(b, c), mid(c, a)
            F += [(a, x, z), (x, b, y), (z, y, c), (x, y, z)]
        elif k == 1:
            i = on.index(True)
            a, b, c = f[i], f[(i + 1) % 3], f[(i + 2) % 3]
            x = mid(a, b)
            F += [(a, x, c), (x, b, c)]
        else:
            i = on.index(False)                                # the whole edge a-b
            a, b, c = f[i], f[(i + 1) % 3], f[(i + 2) % 3]
            y, z = mid(b, c), mid(c, a)
            F += [(z, y, c), (a, b, y), (a, y, z)]
    of = np.array(list(new), int).reshape(-1, 2)
    B = {k: np.concatenate([A[k], (A[k][of[:, 0]].astype(float) + A[k][of[:, 1]]) / 2]) for k in ("P", "N", "T", "D")}
    B["N"] = B["N"].astype(float)
    B["N"][n:] = unit(B["N"][n:])
    return B | {"F": np.array(F, int)}, of


def bowed(P, F, w, fixed):
    """The share at the corners that are not `fixed`, so that it runs over the skin like a thin springy sheet that is held at the fixed ones. All by place."""
    use = np.unique(F)
    at = np.full(len(P), -1)
    at[use] = np.arange(len(use))
    e = np.unique(np.sort(np.concatenate([F[:, [i, (i + 1) % 3]] for i in range(3)]), 1), axis=0)
    e = e[e[:, 0] != e[:, 1]]
    g = 1 / np.maximum(np.linalg.norm(P[e[:, 0]] - P[e[:, 1]], axis=1), 1e-4)
    L = np.zeros((len(use), len(use)))
    i, j = at[e[:, 0]], at[e[:, 1]]
    np.add.at(L, (i, j), -g), np.add.at(L, (j, i), -g), np.add.at(L, (i, i), g), np.add.at(L, (j, j), g)
    L /= np.diag(L)[:, None]
    hold = fixed[use]
    x = w[use].copy()
    x[~hold] = np.linalg.lstsq(L[:, ~hold], -L[:, hold] @ x[hold], rcond=None)[0]
    out = w.copy()
    out[use] = x
    return out


def blades(A, hairs, names, level):
    if not FINE[level]:
        return A, ""
    long, apart = FINE[level]
    text = []
    for side, s in ((1, "L"), (-1, "R")):
        k = names.index("shoulder_" + s)
        mid = np.array(BLADE[0]) * [side, 1, 1]
        start = len(A["P"])
        for _ in range(3 if level == 0 else 2):
            w, P = places(A["P"]), A["P"].astype(float)
            e = np.unique(np.sort(np.concatenate([A["F"][:, [i, (i + 1) % 3]] for i in range(3)]), 1), axis=0)
            a, b = e.T
            near = (np.linalg.norm(P[a] - mid, axis=1) < BLADE[1]) & (np.linalg.norm(P[b] - mid, axis=1) < BLADE[1]) & (np.minimum(P[a, 1], P[b, 1]) > 1.45)
            q = near & (np.linalg.norm(P[a] - P[b], axis=1) > long) & ((abs(A["D"][a, k] - A["D"][b, k]) > apart) | (np.maximum(A["D"][a, k], A["D"][b, k]) > .8))
            if not q.any():
                break
            A, _ = cut_edges(A, {(min(x, y), max(x, y)) for x, y in zip(w[a[q]].tolist(), w[b[q]].tolist())})
        w = places(A["P"])
        n = w.max() + 1
        P, D, old = np.zeros((n, 3)), np.zeros(n), np.zeros(n, bool)
        P[w], D[w] = A["P"], A["D"][:, k]
        old[w[:start]] = True
        G = w[A["F"]]
        G = G[(np.linalg.norm(P[G].mean(1) - mid, axis=1) < BLADE[1] + .15)]
        new = np.clip(bowed(P, G, D, old), 0, .97)
        new[old] = D[old]
        top = D[old].max()
        much = M.ramp(P[:, 1], *ROUND[1]) * (1 - M.ramp(np.linalg.norm(P - mid, axis=1), *ROUND[2]))
        new = new + much * (np.maximum(top * (1 - np.maximum(1 - new / top, 0) ** ROUND[0]), new) - new)
        more = new - D
        i = np.flatnonzero(abs(more[w]) > .002)
        a, b = A["D"][i, k].copy(), new[w[i]]
        A["D"][i] *= ((1 - b) / np.maximum(1 - a, 1e-6))[:, None]
        A["D"][i, k] = b
        text.append(f"{s}: {len(A['P']) - start} corners more, share changed {more.min():+.2f} to {more.max():+.2f}, {int((old & (abs(more) > .002)).sum())} old ones by {more[old].max():.2f} at most")
        # hair that lies there rises with it
        q = np.flatnonzero(np.linalg.norm(P - mid, axis=1) < BLADE[1] + .10)
        for h in hairs.values():
            i = np.flatnonzero(np.linalg.norm(h["P"] - mid, axis=1) < BLADE[1] + .05)
            if not len(i):
                continue
            d = np.linalg.norm(h["P"][i][:, None].astype(float) - P[q][None], axis=2)
            o = np.argsort(d, 1)[:, :4]
            g = 1 / (np.take_along_axis(d, o, 1) + .004) ** 2
            up = (g * more[q][o]).sum(1) / g.sum(1)
            up = np.where(np.take_along_axis(d, o, 1)[:, 0] < .09, up, 0)
            a = h["D"][i, k]
            b = np.where(abs(up) > .004, np.clip(a + up, 0, .97), a)
            h["D"][i] *= ((1 - b) / np.maximum(1 - a, 1e-6))[:, None]
            h["D"][i, k] = b
    return A, f"blades: {'; '.join(text)}"


def rim(A):
    """The rim of the open slot, corners in the order in which a triangle that closes it goes round."""
    P, F, w = A["P"].astype(float), A["F"], places(np.round(A["P"].astype(float), 4))
    first = {}
    for c, k in enumerate(w.tolist()):
        first.setdefault(k, c)
    f = w[F]
    keep = (f[:, 0] != f[:, 1]) & (f[:, 1] != f[:, 2]) & (f[:, 2] != f[:, 0])
    go = [(a, b) for i in range(3) for a, b in zip(f[keep, i].tolist(), f[keep, (i + 1) % 3].tolist())]
    many = {}
    for a, b in go:
        many[min(a, b), max(a, b)] = many.get((min(a, b), max(a, b)), 0) + 1
    here = lambda k: (abs(P[first[k]] - SLOT[0]) < SLOT[1]).all()  # noqa: E731
    open_ = {(b, a) for a, b in go if many[min(a, b), max(a, b)] == 1 and here(a) and here(b)}
    while dead := {e for e in open_ if not any(q[0] == e[1] for q in open_) or not any(q[1] == e[0] for q in open_)}:
        open_ -= dead                                          # threads that end somewhere
    if not open_:
        return []
    ring = [min(open_)[0]]
    while (n := next(b for a, b in sorted(open_) if a == ring[-1])) != ring[0]:
        assert n not in ring, "the rim crosses itself"
        ring.append(n)
    return [first[k] for k in ring]


def sewn(X):
    """Triangles that fill a bent ring of places, ear by ear, the roundest first."""
    n = unit(np.cross(X, np.roll(X, -1, 0)).sum(0))
    a = unit(np.cross(n, [0, 1.0, .1]))
    U = np.stack([X @ a, X @ np.cross(n, a)], 1)
    turn = lambda p, q, r: (q[0] - p[0]) * (r[1] - p[1]) - (q[1] - p[1]) * (r[0] - p[0])  # noqa: E731
    left, F = list(range(len(X))), []
    while len(left) > 3:
        best = None
        for i in range(len(left)):
            p, q, r = left[i - 1], left[i], left[(i + 1) % len(left)]
            if turn(U[p], U[q], U[r]) <= 1e-9 or any(min(turn(U[p], U[q], U[o]), turn(U[q], U[r], U[o]), turn(U[r], U[p], U[o])) >= 0 for o in left if o not in (p, q, r)):
                continue
            d = sum(np.linalg.norm(U[x] - U[y]) for x, y in ((p, q), (q, r), (r, p)))
            good = turn(U[p], U[q], U[r]) / d ** 2
            if best is None or good > best[0]:
                best = good, i, (p, q, r)
        assert best, "no ear left"
        F.append(best[2])
        left.pop(best[1])
    return np.array([*F, tuple(left)])


def throats(A):
    q = rim(A)
    if not q:
        return A, "throat: no slot"
    P, n = A["P"].astype(float), len(A["P"])
    F = sewn(P[q])
    # its colour is that of the skin beside it: the picture of the largest triangle at the rim, and nothing beyond its edges
    k = np.isin(A["F"], q).sum(1) >= 2
    G = A["F"][k]
    G = G[np.linalg.norm(np.cross(P[G[:, 1]] - P[G[:, 0]], P[G[:, 2]] - P[G[:, 0]]), axis=1).argmax()]
    a, b = P[G[1]] - P[G[0]], P[G[2]] - P[G[0]]
    u = np.linalg.lstsq(np.stack([a, b], 1), (P[q] - P[G[0]]).T, rcond=None)[0].T
    u = np.clip(np.c_[1 - u.sum(1), u], .04, None)
    T = (u / u.sum(1, keepdims=True)) @ A["T"][G].astype(float)
    B = {"P": P[q], "N": A["N"][q].astype(float), "T": T, "D": A["D"][q]}
    return {k: np.concatenate([A[k], B[k]]) for k in B} | {"F": np.concatenate([A["F"], n + F])}, f"throat: a rim of {len(q)} corners, sewn up with {len(F)} triangles"


def cure(path, level):
    doc, blob = M.glb.read(path)
    if doc["asset"].get("extras", {}).get("cures"):
        print(f"{Path(path).name}: cured already")
        return
    names = [doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"]]
    prims = {doc["materials"][p["material"]]["name"]: p for p in doc["meshes"][0]["primitives"]}
    A = M.part_of(doc, blob, prims["coat"], names)
    hairs = {k: M.part_of(doc, blob, prims[k], names) for k in ("hair", "hair_back") if k in prims}
    n = len(A["F"])
    A, a = blades(A, hairs, names, level)
    A, b = throats(A)
    print(f"{Path(path).name}: {a}; {b}; coat {n} -> {len(A['F'])} triangles")
    M.write(path, doc, blob, prims, {"coat": A} | (hairs if a else {}), "cures")


if __name__ == "__main__":
    for f in sys.argv[1:]:
        stem = Path(f).stem
        cure(f, int(stem[-1]) if "_lod" in stem else 0)
