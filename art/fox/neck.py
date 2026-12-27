# SPDX-License-Identifier: MIT
"""The last step on the finished fox.glb, after game.py: the head's skin ends in an open edge at the neck, and when the neck stretches (gallop) one looked under it, a thin dark line.

  python3 art/fox/neck.py [IN.glb OUT.glb]          (without names: models/mounts/fox/fox.glb onto itself; once is enough)

That edge goes down to just below the lining (`Light.lined` in game.py), so nothing stands open. The lining goes below the skin wherever there is skin, and only what lies near an open edge stays."""
import json
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "art")]
from kit import glb  # noqa: E402

AXIS, BELOW, REACH, NEAR = 1.72, .004, .05, .06          # the neck's middle line; metres the edge goes under the lining, at most from how far, and how near to an edge lining is kept


def loose(P, F):
    """Open edges, as pairs of corners, places that lie on each other taken as one."""
    _, first, w = np.unique(np.round(P * 1e5).astype(int), axis=0, return_index=True, return_inverse=True)
    w = w.ravel()
    f = w[F]
    E = np.sort(np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]), 1)
    U, c = np.unique(E[E[:, 0] != E[:, 1]], axis=0, return_counts=True)
    return first[U[c == 1]], w


def nearest(X, Q, k=1):
    """Distances and numbers of the k points of X nearest to each of Q. Plain numbers: the rented servers have no scipy."""
    d, j = [], []
    for q in np.array_split(Q, max(1, len(Q) * len(X) // 20_000_000 + 1)):
        D = ((q[:, None] - X[None]) ** 2).sum(-1)
        i = np.argpartition(D, k - 1, 1)[:, :k]
        d.append(np.sqrt(np.take_along_axis(D, i, 1))), j.append(i)
    return np.concatenate(d), np.concatenate(j)


def spread(P, F):
    """Points all over the triangles."""
    s = [(a, b) for a in np.linspace(0, 1, 7) for b in np.linspace(0, 1, 7) if a + b <= 1]
    w = np.array([(1 - a - b, a, b) for a, b in s])
    return np.einsum("sk,fkc->fsc", w, P[F]).reshape(-1, 3)


def written(dst, doc, blob, put):
    """The file anew: accessor -> numbers in `put`, every other one stays, number for number."""
    out, new = bytearray(), {k: doc[k] for k in doc if k not in ("bufferViews", "accessors", "buffers")}
    views, acc = [], []
    for i, a in enumerate(doc["accessors"]):
        x, v = put.get(i, glb.numbers(doc, blob, i)), doc["bufferViews"][a["bufferView"]]
        out += b"\0" * (-len(out) % 4)
        views.append({k: q for k, q in v.items() if k not in ("byteOffset", "byteLength")} | {"byteOffset": len(out), "byteLength": x.nbytes})
        a = {k: q for k, q in a.items() if k != "byteOffset"} | {"bufferView": i, "count": len(x)}
        if "min" in a:
            a |= {"min": x.min(0).tolist(), "max": x.max(0).tolist()}
        acc.append(a)
        out += x.tobytes()
    glb.write(dst, new | {"bufferViews": views, "accessors": acc}, bytes(out))


def main(src, dst):
    doc, blob = glb.read(src)
    get = lambda i: glb.numbers(doc, blob, i)  # noqa: E731
    prims = {doc["materials"][p["material"]]["name"]: p for p in doc["meshes"][0]["primitives"]}
    face, coat = prims["face"], prims["coat"]
    A = {k: get(i).copy() for k, i in face["attributes"].items()}
    P, F = A["POSITION"], get(face["indices"]).reshape(-1, 3).astype(int)
    U = A["TEXCOORD_0"][F]
    ours = (np.abs(U - U[:, :1]).max((1, 2)) < 1e-6)                    # the lining: one colour, all three corners in one spot of the picture
    skin, lining = F[~ours], F[ours]
    e, w = loose(P, skin)
    ends = np.unique(e)
    ends = ends[(P[ends, 2] > .90) & (P[ends, 2] < 1.45) & (P[ends, 1] < 2.12)]
    far = lambda X: np.hypot(X[:, 0], X[:, 1] - AXIS)  # noqa: E731
    flat = lambda X: np.c_[np.arctan2(X[:, 0], X[:, 1] - AXIS) * .40, X[:, 2]]  # noqa: E731
    # the lining first: it was laid by the shape the skin was asked for, and the skin stayed a little lower where the notch had been deep; there the lining showed
    C, G = get(coat["attributes"]["POSITION"]), get(coat["indices"]).reshape(-1, 3).astype(int)
    outer = []
    for X, k in ((P.astype(float), skin), (C.astype(float), G)):
        c = X[k].mean(1)
        n = np.cross(X[k[:, 1]] - X[k[:, 0]], X[k[:, 2]] - X[k[:, 0]])
        outer.append(spread(X, k[((n * (c * (1, 1, 0) - (0, AXIS, 0))).sum(1) > 0) & (c[:, 2] > .85) & (c[:, 2] < 1.8) & (c[:, 1] < 2.15)]))
    outer = np.concatenate(outer)
    size = np.linalg.norm(np.cross(P[lining[:, 1]] - P[lining[:, 0]], P[lining[:, 2]] - P[lining[:, 0]]), axis=1) / 2
    own = np.unique(lining[size > .0003])          # not the fine patch behind the cheek: that one is there because the skin is too low
    r, X = far(P[own].astype(float)), flat(P[own].astype(float))
    top, R, O = np.full(len(own), np.nan), far(outer), flat(outer)
    for i in range(len(own)):
        k = R[(np.abs(O - X[i]).max(1) < .012) & (R > r[i] - .045)]
        if len(k):
            top[i] = k.max()
    low = np.where(np.isnan(top), r, np.minimum(r, top - .006))
    P[own] = np.stack([P[own, 0] * low / r, AXIS + (P[own, 1] - AXIS) * low / r, P[own, 2]], 1)
    print("lining lowered at", int((r - low > 1e-4).sum()), "of", len(own), "by at most mm", round(float((r - low).max()) * 1000, 1))
    S = spread(P.astype(float), lining)
    d, j = nearest(flat(S), flat(P[ends].astype(float)), 6)
    r = far(P[ends].astype(float))
    want = far(S)[j].min(1) - BELOW
    go = (d.min(1) < .035) & (r > want) & (r - want < REACH)
    same = {w[v]: want[i] / r[i] for i, v in enumerate(ends) if go[i]}
    moved = 0.
    for v in np.unique(skin):          # every corner at that place, whichever spot of the picture it has
        k = same.get(w[v])
        if k is not None:
            q = np.array([P[v, 0] * k, AXIS + (P[v, 1] - AXIS) * k, P[v, 2]])
            moved = max(moved, float(np.linalg.norm(q - P[v])))
            P[v] = q
    e, _ = loose(P, skin)
    c, _ = loose(C, G)
    t = np.linspace(0, 1, 5)[:, None, None]
    edge = np.concatenate([(X[k[:, 0]] * (1 - t) + X[k[:, 1]] * t).reshape(-1, 3) for X, k in ((P, e), (C, c))])
    edge = edge[(edge[:, 2] > .8) & (edge[:, 2] < 1.8)]
    near = nearest(edge, spread(P.astype(float), lining))[0].reshape(len(lining), -1).min(1) < NEAR
    F = np.concatenate([skin, lining[near]])
    used, F = np.unique(F, return_inverse=True)
    A = {k: x[used] for k, x in A.items()}
    print(json.dumps({"edge lowered at": len(same), "by at most mm": round(moved * 1000, 1), "lining kept": int(near.sum()), "of": len(lining), "corners": len(used), "triangles": len(F) // 3 if F.ndim == 1 else len(F)}))
    F = F.reshape(-1, 3)
    written(dst, doc, blob, {face["attributes"][k]: x for k, x in A.items()} | {face["indices"]: F.astype("<u2").reshape(-1, 1)})


if __name__ == "__main__":
    own = ROOT / "models/mounts/fox/fox.glb"
    main(*(Path(p) for p in sys.argv[1:3])) if len(sys.argv) > 2 else main(own, own)
