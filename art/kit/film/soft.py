# SPDX-License-Identifier: MIT
"""Skin that goes softly from a trunk into its legs: spreads the weights over the mesh around some joints and leaves everything else as it is.

  python3 art/kit/film/soft.py <animal.npz> <out.npz> [--part clay] [--wide .12] [--roof JOINT,JOINT>TRUNK:LOW:HIGH:KEEP ...] JOINT:RADIUS ...

Within RADIUS metres of the joint (at rest) the weights are spread by about --wide metres, less and less towards the edge. No corner moves; each keeps its four strongest joints.
--roof, before and after that: skin that is grown to the inside of a shell. Above LOW (y at rest) the share of these joints fades, at HIGH to KEEP of what it was; the joint TRUNK gets the rest."""
import argparse

import numpy as np


def spread(P, F, J, W, places, wide, joints):
    """-> (J, W). places: [(where, radius), ...]"""
    n, k = len(P), W.shape[1]
    E = np.unique(np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0)
    much = np.zeros(n)
    for c, r in places:
        x = np.clip(1.25 * (1 - np.linalg.norm(P - c, axis=1) / r), 0, 1)
        much = np.maximum(much, x * x * (3 - 2 * x))
    near = much > 0
    long = np.sqrt(np.mean(np.sum((P[E[:, 0]] - P[E[:, 1]])[near[E[:, 0]]] ** 2, 1)))
    turns = int(np.ceil((wide / long) ** 2))
    X = np.zeros((n, joints))
    np.add.at(X, (np.repeat(np.arange(n), k), J.astype(int).ravel()), W.ravel())
    E = E[near[E].any(1)]                                              # only what lies there, and its neighbours
    some, e = np.unique(E, return_inverse=True)
    e = e.reshape(-1, 2)
    used = np.flatnonzero(X[some].any(0))
    Y, m = X[np.ix_(some, used)], much[some][:, None]
    count = np.bincount(e.ravel(), minlength=len(some))[:, None]
    for _ in range(turns):
        S = np.zeros_like(Y)
        np.add.at(S, e[:, 0], Y[e[:, 1]])
        np.add.at(S, e[:, 1], Y[e[:, 0]])
        Y = Y + m * (S / count - Y)
    X[np.ix_(some, used)] = Y
    top = np.argsort(-X, 1)[:, :4]
    w = np.take_along_axis(X, top, 1)
    return top.astype("i2"), (w / w.sum(1, keepdims=True)).astype("f4"), turns, long


def under(P, J, W, names, roof):
    """-> (J, W) with five joints a corner: what the leg gives up goes to the trunk."""
    legs, low, high, keep = roof.split(":")
    legs, trunk = legs.split(">")
    x = np.clip((P[:, 1] - float(low)) / (float(high) - float(low)), 0, 1)
    f = 1 - (1 - float(keep)) * x * x * (3 - 2 * x)
    of = np.isin(J, [names.index(j) for j in legs.split(",")])
    kept = np.where(of, W * f[:, None], W)
    return np.hstack([J, np.full((len(J), 1), names.index(trunk), J.dtype)]), np.hstack([kept, (W - kept).sum(1, keepdims=True)])


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("src")
    ap.add_argument("out")
    ap.add_argument("--part", default="clay")
    ap.add_argument("--wide", type=float, default=.12)
    ap.add_argument("--roof", action="append", default=[])
    ap.add_argument("joints", nargs="+")
    o = ap.parse_args()
    q = dict(np.load(o.src))
    names = [str(n) for n in q["names"]]
    places = [(q["head"][names.index(j)], float(r)) for j, r in (x.split(":") for x in o.joints)]
    k = o.part
    for r in o.roof:
        q[f"{k}.J"], q[f"{k}.W"] = under(q[f"{k}.P"], q[f"{k}.J"], q[f"{k}.W"], names, r)
    q[f"{k}.J"], q[f"{k}.W"], turns, long = spread(q[f"{k}.P"], q[f"{k}.F"], q[f"{k}.J"], q[f"{k}.W"], places, o.wide, len(names))
    for r in o.roof:                                                   # the spreading brought some of it back
        J, W = under(q[f"{k}.P"], q[f"{k}.J"], q[f"{k}.W"], names, r)
        top = np.argsort(-W, 1)[:, :4]
        J, W = np.take_along_axis(J, top, 1), np.take_along_axis(W, top, 1)
        q[f"{k}.J"], q[f"{k}.W"] = J, (W / W.sum(1, keepdims=True)).astype("f4")
    np.savez_compressed(o.out, **q)
    print(k, "spread", turns, "times; an edge there is", round(long * 100, 1), "cm")


if __name__ == "__main__":
    main()
