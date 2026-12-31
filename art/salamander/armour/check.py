# SPDX-License-Identifier: MIT
"""Does an armor cut into anything? python3 -B -m salamander.armour.check KEY [every] [names] (from art/). Every clip, or those whose names this expression fits, every so many pictures: how deep each kind of piece goes into the animal's skin (more than it does at rest), into the
saddle's leather and into the rider (plain limbs of our own figure), and how near the ground it comes. Centimetres; only what is worth a look."""
import importlib
import re
import sys

import numpy as np
from scipy.spatial import cKDTree

sys.path[:0] = [str(__import__("pathlib").Path(__file__).resolve().parents[2] / "kit/model")]
from croc.armour import shapes  # noqa: E402

from . import body  # noqa: E402

key, every = sys.argv[1], int(sys.argv[2]) if len(sys.argv) > 2 else 6
f = body.flesh()
m = importlib.import_module(f"salamander.armour.{key}")
b = shapes.Build(f.joints, 0)
m.build(b, f)
P, W, T = [], [], []
for name, pieces in b.got.items():
    for p, _, _, _, _, w, tag in pieces:
        P.append(p), W.append(w), T.extend([tag] * len(p))
P, W, T = np.vstack(P), np.vstack(W), np.array(T)
W = W / W.sum(1, keepdims=True)
for q in [q for q, x in sys.modules.items() if "/art/dragon/" in (getattr(x, "__file__", "") or "") or q in ("rig", "model", "shape")]:      # the painter's modules have names the clips' own ones have too
    del sys.modules[q]
sys.path[:] = [q for q in sys.path if not q.rstrip("/").endswith(("/dragon", "/art/salamander"))]
from kit import clips, glb, make  # noqa: E402
from kit.film import ridden  # noqa: E402

doc, blob = glb.read(body.FILE)
S = {}
for p in doc["meshes"][0]["primitives"]:
    a = {k: glb.numbers(doc, blob, i, k == "WEIGHTS_0") for k, i in p["attributes"].items()}
    w = np.zeros((len(a["POSITION"]), len(f.joints)))
    np.add.at(w, (np.arange(len(w))[:, None], a["JOINTS_0"].astype(int)), a["WEIGHTS_0"].astype(float))
    S[doc["materials"][p["material"]]["name"]] = a["POSITION"].astype(float), a["NORMAL"].astype(float), w
V, N, VW = (np.concatenate([S[k][i] for k in ("hide", "head")]) for i in range(3))
C, CN, CW = S["leather"]


def move(P, W, M, turn=False):
    A = np.einsum("nj,jab->nab", W, M)
    Q = np.einsum("nab,nb->na", A[:, :, :3], P)
    return Q / np.maximum(np.linalg.norm(Q, axis=1, keepdims=True), 1e-9) if turn else Q + A[:, :, 3]


def under(Q, V, N, far):
    """how deep each place lies under a skin, metres (0: outside)"""
    d, i = cKDTree(V).query(Q, distance_upper_bound=far, workers=8)
    o = np.zeros(len(Q))
    k = np.isfinite(d)
    h = ((Q[k] - V[i[k]]) * N[i[k]]).sum(1)
    o[k] = np.where((h < 0) & (-h > d[k] * .6), -h, 0)
    return o


rest = {"skin": under(P, V, N, .12), "leather": under(P, C, CN, .05)}
rig = make.rig_of("salamander", pack=make.ROOT / "packs/heights")
makers, worst, low, near = clips.of(rig), {}, {}, {}
riders = {}
for clip, make_ in makers.items():
    if len(sys.argv) > 3 and not re.fullmatch(sys.argv[3], clip):
        continue
    c = make_()
    n = len(c.frames)
    try:
        limbs = ridden.places("saddle_" + clip, "salamander")[0]
    except Exception:  # noqa: BLE001  not every clip carries a rider
        limbs = None
    for i in range(0, n, every):
        moves = c.frames[i]
        root = moves.get(rig.animal["skeleton"]["root"], np.eye(4))
        M = np.array([moves.get(j, root) for j in f.joints])[:, :3]
        Q, B, D = move(P, W, M), move(V, VW, M), move(C, CW, M)
        for what, deep in (("skin", under(Q, B, move(N, VW, M, True), .12) - rest["skin"]), ("leather", under(Q, D, move(CN, CW, M, True), .05) - rest["leather"])):
            for t in np.unique(T):
                k = np.flatnonzero(T == t)
                j = k[deep[k].argmax()]
                if deep[j] > worst.get((what, t), (0,))[0]:
                    worst[what, t] = round(float(deep[j]), 3), clip, i, np.round(P[j], 2).tolist(), int((deep[k] > .02).sum())
        for t in np.unique(T):
            k = T == t
            y = float(Q[k, 1].min())
            if y < low.get(t, (9,))[0]:
                low[t] = round(y, 3), clip, i
        if limbs is not None:
            R = limbs[i % max(len(limbs) - 1, 1)]
            riders["n"] = riders.get("n", 0) + 1
            for a_, b_, r0, r1, *_ in ridden.PARTS:
                d = R[b_] - R[a_]
                t_ = np.clip((Q - R[a_]) @ d / (d @ d), 0, 1)
                h = np.linalg.norm(Q - R[a_] - t_[:, None] * d, axis=1) - (r0 + (r1 - r0) * t_)
                j = int(h.argmin())
                if h[j] < near.get((a_, b_), (9,))[0]:
                    near[a_, b_] = round(float(h[j]), 3), str(T[j]), clip, i, np.round(P[j], 2).tolist()
print(key, "clips", len(makers), "with a rider", riders.get("n"))
for (what, t), v in sorted(worst.items(), key=lambda q: -q[1][0]):
    if v[0] > .015:
        print(f"  {what:8}{t:8} {v[0] * 100:5.1f} cm deeper than at rest, {v[4]} corners, {v[1]} {v[2]}, there {v[3]}")
print("  lowest", {t: v for t, v in low.items() if v[0] < .20})
for k, v in sorted(near.items(), key=lambda q: q[1][0])[:8]:
    print("  rider's limb", k, "nearest", round(v[0] * 100, 1), "cm", *v[1:])
