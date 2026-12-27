# SPDX-License-Identifier: MIT
"""The turtle's shell is one hard thing: every point of it hangs on the joint `shell` alone. Some along its front edge had come out of the baking tied to the neck too, and when the neck stretched or
turned the rim was drawn out into spikes. They share no place with the skin, so nothing opens. And the other way round: a few points of the nape hung on the shell, and at the right eye some on the
other lid. A point of the head that hangs on the shell, or on something quite different from its neighbours, takes what its neighbours have. Nothing moves while it stands.

  python3 art/turtle/rigid.py models/mounts/turtle/turtle.glb models/mounts/turtle/turtle_lod1.glb ..."""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit import glb  # noqa: E402


def write(doc, blob, p, J, W):
    for k, x in (("JOINTS_0", J), ("WEIGHTS_0", W)):
        a = doc["accessors"][p["attributes"][k]]
        v = doc["bufferViews"][a["bufferView"]]
        data = x.astype({5121: "u1", 5123: "<u2"}[a["componentType"]]).tobytes()
        assert v.get("byteStride") in (None, len(data) // len(J)) and "byteOffset" not in a and len(data) <= v["byteLength"]
        blob[v.get("byteOffset", 0):v.get("byteOffset", 0) + len(data)] = data
        a.pop("min", None), a.pop("max", None)


def nape(doc, blob, names):
    """-> how many places of the head got the ties of their neighbours. What lies in one place, head or skin, gets the same."""
    prims = [p for p in doc["meshes"][0]["primitives"] if doc["materials"][p["material"]]["name"] in ("head", "skin")]
    P, D, F, head, n = [], [], [], [], 0
    for p in prims:
        g = lambda k, r=False: glb.numbers(doc, blob, p["attributes"][k], r)  # noqa: E731
        J, d = g("JOINTS_0").astype(int), np.zeros((len(g("JOINTS_0")), len(names)))
        np.add.at(d, (np.arange(len(J))[:, None], J), g("WEIGHTS_0", True).astype(float))
        P.append(g("POSITION")), D.append(d), F.append(glb.numbers(doc, blob, p["indices"]).reshape(-1, 3).astype(int) + n)
        head.append(np.full(len(J), doc["materials"][p["material"]]["name"] == "head"))
        n += len(J)
    P, D, F, head = map(np.concatenate, (P, D, F, head))
    _, at = np.unique(np.round(P, 4), axis=0, return_inverse=True)
    at = at.ravel()
    m, G = at.max() + 1, at[F]
    E = np.unique(np.sort(np.concatenate([G[:, [0, 1]], G[:, [1, 2]], G[:, [2, 0]]]), 1), axis=0)
    E = E[E[:, 0] != E[:, 1]]
    one, mine = np.zeros(m, int), np.zeros(m, bool)
    one[at], mine[at[head]] = np.arange(len(at)), True
    X, shell, done = D[one].copy(), names.index("shell"), np.zeros(m, bool)
    for _ in range(12):
        good = X[:, shell] <= .02                              # only what is right itself is asked
        S, c = np.zeros_like(X), np.zeros(m)
        for a, b in ((0, 1), (1, 0)):
            k = good[E[:, b]]
            np.add.at(S, E[k, a], X[E[k, b]]), np.add.at(c, E[k, a], 1)
        mean = S / np.maximum(c, 1)[:, None]
        k = mine & (c > 0) & (~good | (np.abs(X - mean).sum(1) / 2 > .5) & ~done)
        if not k.any():
            break
        new = mean[k]
        new[new < np.sort(new, 1)[:, -4:-3]] = 0               # four joints a point, no more
        X[k], done = new / new.sum(1, keepdims=True), done | k
    n = 0
    for p in prims:
        J, W = (glb.numbers(doc, blob, p["attributes"][k]).copy() for k in ("JOINTS_0", "WEIGHTS_0"))
        for i in np.flatnonzero(done[at[n:n + len(J)]]):
            d = X[at[n + i]]
            j = np.argsort(-d, kind="stable")[:4]
            w = np.floor(d[j] * 65535 + .5).astype(int)
            w[0] += 65535 - w.sum()
            J[i], W[i] = np.where(w > 0, j, 0), w
        n += len(J)
        write(doc, blob, p, J, W)
    return int(done.sum())


def rigid(path):
    doc, blob = glb.read(path)
    blob, names = bytearray(blob), [doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"]]
    on = names.index("shell")
    for p in doc["meshes"][0]["primitives"]:
        if doc["materials"][p["material"]]["name"] != "shell":
            continue
        J, W = (glb.numbers(doc, blob, p["attributes"][k]) for k in ("JOINTS_0", "WEIGHTS_0"))
        astray = int(((J != on) & (W > 0)).any(1).sum())
        write(doc, blob, p, np.tile([on, 0, 0, 0], (len(J), 1)), np.tile([65535, 0, 0, 0], (len(J), 1)))
        print(f"{Path(path).name}: {astray} of {len(J)} points of the shell hung on something else too, {nape(doc, blob, names)} places of the head on the wrong thing")
    glb.write(path, doc, bytes(blob))


if __name__ == "__main__":
    for f in sys.argv[1:]:
        rigid(f)
