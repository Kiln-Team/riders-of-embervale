# SPDX-License-Identifier: MIT
"""The wing's skin grows out of the fold along her flank (hind.FOLD) instead of ending deep inside the body: the last columns of the inner panel are led to the fold's edge and into it, its end lies on the hip before the thigh, and there it hangs on what the body's skin hangs on. The rest of the wing, its outline and its joints stay.
Used by relay.py. Needs only numpy."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hind, wing
from rig import curve

A = np.asarray; sm = lambda x: (lambda t: t * t * (3 - 2 * t))(np.clip(x, 0, 1)); NU, NV = wing.GRID[3]; FIRST = sum(a * b for a, b in wing.GRID[:3]); SIDE = sum(a * b for a, b in wing.GRID) + 4 * wing.VANE[0] * wing.VANE[1]
ROWS, KNOTS = (24, 28, 30, 32, 34, 36, 40, 44, 48, 52, 56, 60), (-.4, .45, .9, 1.4, 1.85, 2.3, 3.05, 3.75, 4.35, 4.95, 5.45, 5.92)          # which row of the panel (from the wrist to the free edge) meets which knot of the fold
TUCK = .10                                                                                                          # how far behind the edge, as a part of the fold's width, the hidden end of the skin lies: no farther, or it would come out of the thin fold when the wing is raised
ARM = float(os.environ.get('ARM', 32))                                                                                 # up to this row the skin runs into the upper arm and the armpit as it always did: a fold on the surface there would crumple whenever the wing is folded
EDGE, OUT = 22, 15                                                                                                  # the column that lies on the fold's edge; from here outwards nothing changes


def lines():
    """For every row: the fold's middle line, its edge, and how much the row belongs to it"""
    F = curve(A(hind.FOLD), 121); T = np.gradient(F[:, :3], axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True); S = np.cross((0, 1, 0), T); S /= np.linalg.norm(S, axis=1, keepdims=True); S *= np.sign((S * (.4, 0, -1)).sum(1))[:, None]; k = np.interp(np.arange(NU), ROWS, KNOTS); K = np.linspace(0, 6, 121); at = lambda X: np.stack([np.interp(k, K, X[:, j]) for j in range(3)], 1)
    return at(F[:, :3]), at(F[:, :3] + S * F[:, 3:4] * .99), sm((np.arange(NU) - ARM) / 6.)


def share(rig):
    """How much of each point of the panel hangs on its inner edge (as wing.panels weighs it)"""
    u, v = np.meshgrid(np.linspace(.015, 1, NU), np.linspace(0, 1, NV), indexing='ij'); K = [q[2] for q in wing.SKINS if q[0] == 3]; lo, hi = min(K), max(K); g = sm((u - .05) / .27); f = np.where(v < lo, v / lo, np.where(v > hi, (1 - v) / (1 - hi), 1.)); f = .5 * f + .5 * sm(f); return (v * (1 - g) + (v >= .5 * (lo + hi)) * g) * (1 - g * f)


def places(P0, edge=None):
    """P0: the finest net's skin at rest, both sides -> the same with the new root. edge: the fold's edge as the laid net really has it, per row (rows, 3), left side"""
    P = P0.astype(float).copy(); B, C, on = lines(); C = C if edge is None else edge
    for s, sg in ((0, 1), (1, -1)):
        o = s * SIDE + FIRST; G = P[o:o + NU * NV].reshape(NU, NV, 3) * (sg, 1, 1); d1, d2 = C - G[:, EDGE], B - G[:, -1]; j = np.arange(NV); a = sm((j - OUT) / (EDGE - OUT))[None, :, None]; t = np.clip((j - EDGE) / (NV - 1. - EDGE), 0, 1)[None, :, None]; tuck = C[:, None] + (B - C)[:, None] * TUCK * t - G; D = np.where(j[None, :, None] <= EDGE, d1[:, None] * a, tuck); P[o:o + NU * NV] = ((G + D * on[:, None, None]) * (sg, 1, 1)).reshape(-1, 3)
    return P


def weights(W0, body, rig, places=None, wide=int(os.environ.get('WIDE', 15))):
    """W0 (points, joints) of the finest skin; body(places) -> what the body's skin there hangs on. places: where the skin lies now. The rows along the upper arm hang on the body as well (it is fuller there than it was, and in a raised wing the skin would come out of it), and from row to row the shares change slowly, so that the fold is drawn up evenly with the arm"""
    W = W0.astype(float).copy(); B, C, on = lines(); on = np.maximum(on, sm((np.arange(NU) - 19) / 5.)); h = share(rig) * on[:, None]; k = np.hanning(wide + 2)[1:-1]; k /= k.sum(); e = wide // 2
    for s, sg in ((0, 1), (1, -1)):
        o = s * SIDE + FIRST; G = W[o:o + NU * NV].reshape(NU, NV, -1); new = body(B * (sg, 1, 1) if places is None else places[o:o + NU * NV].reshape(NU, NV, 3)[:, -1])
        new = np.stack([np.convolve(np.r_[[x[0]] * e, x, [x[-1]] * e], k, 'valid') for x in new.T], 1); old = G[:, -1].copy(); G += h[:, :, None] * (new - old)[:, None]; G[:] = np.maximum(G, 0); W[o:o + NU * NV] = (G / G.sum(2, keepdims=True)).reshape(NU * NV, -1)
    return W


def soft(e, wide=int(os.environ.get('WIDE', 15))):
    """e (rows, joints): the shares of the skin's edge -> what to add so that along the flank and on the hip they change slowly from row to row, and its end hangs on the hip instead of the tail. Inside the body that change could be as sudden as it liked; on the surface it would fray the fold. The rows between arm and flank stay: they hang on too many joints to be mixed further"""
    e2 = e.copy(); e2[57:] = e[56]; k = np.hanning(wide + 2)[1:-1]; k /= k.sum(); h = wide // 2; S = np.stack([np.convolve(np.r_[[x[0]] * h, x, [x[-1]] * h], k, 'valid') for x in e2.T], 1); return (S - e) * sm((np.arange(NU) - float(os.environ.get('FROM', 38))) / 6.)[:, None]
