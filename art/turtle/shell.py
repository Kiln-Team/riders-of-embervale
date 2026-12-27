# SPDX-License-Identifier: MIT
"""The bogback's shell: the accepted outline (out/mounts/kit/water.py) with the plates a real turtle has: five down the middle, four on each side, eleven along each rim and a small one over the neck. Every plate has grown
outwards from an old middle near its rear end: rings round that middle, a blunt hump on it, a worn seam round it; moss sits in the seams and on top.  shell.py FOLDER STEP OUT.npz [keep]"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE), os.path.join(os.path.dirname(HERE), "kit", "film")]
import bogback  # noqa: E402
import water  # noqa: E402
from beast import Clay, V  # noqa: E402
from hide import Hide, bell, heal, ip, on_line, rows  # noqa: E402

A = np.asarray
SZ, SW, SH, SB = water.SZ, water.SW, water.SH, water.SB
MID = (-1.78, -1.22, -.62, .00, .60, 1.16)                              # the seams across the five middle plates, rear to front
SIDE = (-.94, -.31, .32)                                               # the seams between the four side plates
RIM = 11
WIDE = (.85, 1.25, .80, 1.10, 1.45, .70, 1.20, .95, 1.35, .75, 1.05)          # no two of the rim's plates are equally wide
HANG = (.4, .5, 1.5, .2, .9, 1.3, .1, 1.7, .5, 1.3, .3, .9)              # how far each hangs down over the skin, and how far it tips outwards
TIP = (.0, .4, 1.4, .1, .9, .5, .2, 1.5, .0, 1.1, .3, .8)
CUT = np.r_[0, .055 + .945 * np.r_[0, np.cumsum(WIDE)] / sum(WIDE)]       # a small one over the neck, then eleven
STEP = lambda x, a, b: np.clip((x - a) / (b - a), 0, 1) ** 2 * (3 - 2 * np.clip((x - a) / (b - a), 0, 1))  # noqa: E731


def waves(P, long, seed, n=5):
    """Soft unevenness, about -1 to 1, bumps about `long` metres long."""
    g = np.random.default_rng(seed)
    v = 0
    for _ in range(n):
        d = rows(g.normal(size=3))
        e = rows(np.cross(d, g.normal(size=3)))
        k = 2 * np.pi / long * g.uniform(.7, 1.4)
        v = v + np.sin(P @ d * k + g.uniform(0, 6.3) + 1.2 * np.sin(P @ e * k * .8 + g.uniform(0, 6.3)))
    return v / n * 1.6


def body():
    c = Clay(bogback.rig()[0])
    c.axis = lambda p: V(0, .8, p[2])
    c.open(.012)
    c.add(np.c_[0 * SZ, SB, SZ], SW, SH - SB, np.interp(SZ, [-1.66, -1.5, .6, 1.25], [.02, .07, .07, .035]), on="shell", k=0, e=2.1, label=6)
    c.cut([(0, .95, .80), (0, .98, 1.05), (0, 1.0, 1.40)], [.40, .43, .47], [.16, .17, .18], [.2, .2, .2], on="shell", k=.03, n=8)            # the arch over the opening
    c.close()
    return c


def rim_line(P, N, F):
    """The shell's outer edge, front to rear, as it really is: where the skin turns from up to down, the outermost such place in every direction."""
    e = np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
    m = (N[e[:, 0], 1] > .05) != (N[e[:, 1], 1] > .05)
    q = P[e[m]].mean(1)
    a = np.degrees(np.arctan2(q[:, 0], q[:, 2] + .2))
    R = np.hypot(q[:, 0], q[:, 2] + .2)
    L = []
    for g in np.linspace(0, 180, 73):
        k = np.where(np.abs(a - g) < 2.5)[0]
        k = k[np.argsort(-R[k])[:6]]
        L.append(q[k].mean(0))
    L = A(L)
    for _ in range(3):
        L[1:-1] = (L[:-2] + 2 * L[1:-1] + L[2:]) / 4
    L[[0, -1], 0] = 0
    return L


def far(P, F, start):
    """How far every point is from the points `start`, over the surface: from neighbour to neighbour until nothing gets nearer; two neighbours on look a little straighter than one."""
    e = np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]])
    e = np.unique(np.sort(np.vstack([e, np.sort(e, 1)]), 1), axis=0)
    # across every edge the two far corners see each other too
    k = np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1)
    o = np.r_[F[:, 2], F[:, 0], F[:, 1]]
    q = np.lexsort((k[:, 1], k[:, 0]))
    k, o = k[q], o[q]
    m = (k[1:] == k[:-1]).all(1)
    e = np.vstack([e, np.c_[o[1:][m], o[:-1][m]]])
    a, b = np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]]
    w = np.linalg.norm(P[a] - P[b], axis=1)
    d = np.full(len(P), 99.)
    d[start] = 0
    for _ in range(900):
        new = d.copy()
        np.minimum.at(new, b, d[a] + w)
        if np.abs(new - d).max() < 1e-6:
            break
        d = new
    return d * .975


def plates(P, edge, lat, d, seed=3):
    """Which plate a place belongs to, how far it is from the seam (m), how far it has grown (0 at the seam, 1 at the plate's old middle), and the hump."""
    w = lambda k: A([waves(P, .30, seed + 9 * k + j) for j in range(3)]).T * .011 + A([waves(P, .09, seed + 50 + 9 * k + j) for j in range(3)]).T * .0035  # noqa: E731
    Q = P + w(0)                                                       # no seam is straight
    x, y, z = np.abs(Q[:, 0]), Q[:, 1], Q[:, 2]
    lat, d = lat + w(4)[:, 0], d + w(5)[:, 0]
    s, _, _ = on_line(np.c_[x, y, z], edge)
    total = np.linalg.norm(np.diff(edge, axis=0), axis=1).sum()
    t = s / total
    deep = ip(t, (0, .17), (.10, .18), (.3, .22), (.6, .27), (.85, .28), (1, .25))      # how far a rim plate reaches up
    cut = CUT
    k = np.clip(np.searchsorted(cut, t, side="right") - 1, 0, len(cut) - 2)
    deep = deep + .020 * np.cos((t - cut[k]) / (cut[k + 1] - cut[k]) * 2 * np.pi)            # the inner edge of the rim's plates goes up and down
    saw = np.abs(((np.interp(z, MID, np.arange(6.)) + .5) % 1) - .5) * 2                      # 0 at the seams of the middle row, 1 halfway
    half = ip(z, (-1.8, .24), (-1.4, .29), (-.8, .31), (0, .33), (.7, .34), (1.2, .34)) + .062 * (saw - .5) * 2
    n = len(P)
    who, D, grown, hump = np.zeros(n, int), np.full(n, 9.), np.zeros(n), np.zeros(n)

    def cell(m, name, E, home, keel):
        """E: distances to its edges (a list), home: the same at the old middle; keel: the ridge."""
        E = A(E)[:, m]
        g = (np.maximum(E, 0) / A(home)[:, None])
        g = -np.log(np.exp(-9 * g).sum(0)) / 9 + .10
        who[m], D[m], grown[m], hump[m] = name, E.min(0), np.clip(g, 0, 1.05), keel[m]
    rim = d < deep
    for i in range(len(cut) - 1):
        a, b_ = cut[i] * total, cut[i + 1] * total
        L = b_ - a
        far = [s - a if i else 0 * s + 9, b_ - s if i < len(cut) - 2 else 0 * s + 9, deep - d]
        cell(rim & (k == i), 30 + i, far, [.80 * L, .22 * L, .75 * .2], .55 * bell(s - (a + .74 * L), .30 * L) * STEP(d, .16, .02) * (.5 + .5 * STEP(t, .25, .6)))
    mid = ~rim & (lat < half)
    for i in range(5):
        a, b_ = MID[i], MID[i + 1]
        a, b_ = (-9 if i == 0 else a), (9 if i == 4 else b_)
        L = MID[i + 1] - MID[i]
        up = np.clip((z - MID[i]) / L, 0, 1)
        cell(mid & (z >= a) & (z < b_), i, [z - a if i else 0 * z + 9, b_ - z if i < 4 else 0 * z + 9, half - lat, d - deep], [.26 * L, .74 * L, .30, .3], bell(lat, .060 + .05 * up) * (STEP(up, 1.15, .20) * STEP(up, -.02, .13)))
    side = ~rim & ~mid
    out = lat - .33                                                    # the seams between them lean: the rear ones back, the front one forward
    B = [0 * z - 9, *(q - lean * out for q, lean in zip(SIDE, (.20, .10, -.06))), 0 * z + 9]
    for i in range(4):
        lo, hi = np.maximum(B[i], -1.62), np.minimum(B[i + 1], 1.05)
        L = np.maximum(hi - lo, .2)
        up = np.clip((z - lo) / L, 0, 1)
        ln = lat - half
        cell(side & (z >= B[i]) & (z < B[i + 1]), 10 + i, [z - B[i] if i else 0 * z + 9, B[i + 1] - z if i < 3 else 0 * z + 9, ln, d - deep], [.16, .42, .26, .34], 1.0 * bell(ln - .22 - .06 * up, .075 + .06 * up) * (STEP(up, 1.1, .22) * STEP(up, -.02, .14)))
    return who, D, grown, hump, t, d, lat


def normals(P, F, half=True):
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    N = np.stack([np.bincount(F.ravel(), np.repeat(n[:, j], 3), len(P)) for j in range(3)], 1)
    if half:
        N[np.abs(P[:, 0]) < 1e-6, 0] = 0
    return rows(N)


def make(folder, step=.006, keep=False, cell=.009):
    h = Hide(folder + "/shell", body())
    h.net(cell, ["base .0065 .0105 .5 .3"], ((-.02, .6, -2.5), (1.5, 2.1, 2.1)), keep=keep)
    P0, N = h.P.copy(), h.N
    edge = rim_line(P0, N, h.F)
    crossing = np.where((np.abs(N[:, 1] - .05) < .22) & (on_line(P0, edge)[1] < .06))[0]
    middle = np.where((np.abs(P0[:, 0]) < 1e-6) & (N[:, 1] > .2))[0]
    who, D, g, hump, t, d, lat = plates(P0, edge, h.even(far(P0, h.F, middle), 3), h.even(far(P0, h.F, crossing), 3))
    top = np.maximum(STEP(N[:, 1], -.62, -.22), 0)                      # not underneath
    r = np.random.default_rng(8)
    each = r.uniform(.75, 1.25, 60)[who]
    rough = waves(P0, .30, 31) * .5 + waves(P0, .13, 47) * .18
    rim = who >= 30
    # ---- the shape: every plate a worn mound, highest at its old middle, a hump there, the seam a rounded valley
    # ridges run from every plate's peak to its edge, sharp on top, no two alike (an alligator snapping turtle's shell)
    ang, away = np.zeros(len(P0)), np.ones(len(P0))
    for w_ in np.unique(who):
        m = np.where((who == w_) & (top > .3))[0]
        if len(m) < 10:
            continue
        a_ = m[(g[m] + .5 * hump[m]).argmax()]
        e1 = rows(np.cross(N[a_], (0, 0, 1.))[None])[0]
        v_ = P0[m] - P0[a_]
        ang[m], away[m] = np.arctan2(v_ @ e1, v_ @ np.cross(N[a_], e1)), np.linalg.norm(v_, axis=1)
    spoke = lambda k_, sd: 1 - np.abs(np.sin(np.round(k_ * r_[who]) * ang / 2 + 7 * r_[who] + .55 * waves(P0, .22, sd)))  # noqa: E731
    r_ = np.random.default_rng(23).uniform(.75, 1.3, 60)
    spokes = (.75 * spoke(11, 51) ** 1.6 + .35 * spoke(23, 52) - .42) * STEP(away, .03, .13) * STEP(D, .006, .030) * (.65 + .35 * waves(P0, .16, 53))
    q_ = g * 7 + .32 * waves(P0, .34, 40) + .06 * waves(P0, .10, 41)
    ring = np.sqrt(q_ % 1) * STEP(q_ % 1, 1.0, .86) * STEP(D, .012, .035) * STEP(g, 1.04, .92)             # layers of horn, each a little smaller than the one below it
    up = (np.where(rim, .046 * g ** 1.2, .092 * g ** 1.1) * each - np.where(rim, .006, .032) + hump * each * np.where(rim, .045, .046) + ring * np.where(rim, .0065, .0115) + spokes * np.where(rim, .010, .024)
          - .021 * bell(D, .013) - .012 * bell(D, .034) + .0055 * bell(D - .026, .009) * (.5 + .5 * waves(P0, .11, 12)) + .007 * rough
          + .0018 * waves(P0, .060, 13) * STEP(D, .01, .04) - .0040 * np.maximum(waves(P0, .024, 14) - .95, 0) * STEP(D, .01, .04))
    # the rim: behind the middle its plates end in blunt points, in front they are only wavy
    cut = CUT
    k = np.clip(np.searchsorted(cut, t, side="right") - 1, 0, len(cut) - 2)
    f = (t - cut[k]) / (cut[k + 1] - cut[k])
    tooth = np.where(k > 0, STEP(f, 0, .80) * STEP(f, 1.0, .86), 0) * STEP(t, .18, .62)
    out = bell(d, .075) * (.075 * tooth - .012 * (1 - tooth))
    # bites: old damage along the seams and the rim
    m = np.where((D < .03) & (top > .8) & (P0[:, 0] > .02))[0]
    bite = np.zeros(len(P0))
    for i in r.choice(m, 15, replace=False):
        q = np.linalg.norm((P0 - P0[i]) * (1, 1, 1), axis=1) / r.uniform(.022, .060)
        bite = np.maximum(bite, STEP(q + .22 * waves(P0, .035, i % 97), 1.0, .72))
    up = up * (1 - .35 * bite) - .010 * bite
    # moss: cushions out of the seams, whole carpets on the back
    flat = STEP(N[:, 1], .35, .85)
    back = STEP(P0[:, 1] + .05 * waves(P0, .30, 62), 1.34, 1.74)
    wet = .20 * flat + .50 * back * flat + .52 * bell(D, .036) * STEP(N[:, 1], .05, .5) + .30 * waves(P0, .38, 61) + .16 * waves(P0, .11, 77) - .42 * STEP(g, .45, .95) - .16 * hump - .22 * STEP(d, .30, .05)
    moss = STEP(wet, .50, .60) * top
    clump = np.clip(.60 + .34 * waves(P0, .060, 90) + .16 * waves(P0, .028, 91), .1, 1.3)
    up = up + moss * (.004 + .010 * clump)
    P = P0 + N * (up * top)[:, None] + rows(np.c_[P0[:, 0], 0 * d, (P0[:, 2] + .2) * .55]) * (out * top)[:, None] - A((0, 1., 0)) * (out * .35 * top)[:, None]
    # its lower edge: every plate hangs as it likes, lowest behind its middle, a notch at the seam; the edge is thick and worn round
    k_in = np.clip(f, 0, 1)
    sag = np.sin(np.pi * k_in ** 1.25) ** .7 * STEP(t, .02, .14)
    near_ = bell(d, .085)
    P[:, 1] -= near_ * (.040 * A(HANG)[k] * sag - .010 * (1 - sag) + .006 * waves(P0, .16, 71))
    P += rows(np.c_[P0[:, 0], 0 * d, (P0[:, 2] + .2) * .55]) * (near_ * (.036 * A(TIP)[k] * sag - .012 * (1 - sag)))[:, None]
    P += (h.even(P, 26) - P) * (bell(d, .030) * (.55 + .45 * np.clip(waves(P0, .20, 72) + .5, 0, 1)))[:, None]
    mid = np.abs(P0[:, 0]) < 1e-6
    P[mid, 0] = 0
    P[:, 0] = np.maximum(P[:, 0], 0)
    h.P, h.N = P, normals(P, h.F)
    # ---- the fine things: growth rings, lines from the middle outwards, pores
    bare = 1 - moss
    h.flow[:] = (0, 0, -1.)
    size = .24
    a = np.arctan2(lat - np.where(who < 5, 0, .5), P0[:, 2])
    h.put(slice(None), SIZE=.010, LONG=1.0, DOME=0 * moss, SPREAD=1., RING=(.0050 * STEP(g, 1.04, .90) + .0008) * STEP(D, .010, .040) * bare * top * np.where(rim, .8, 1), RINGW=.0200, S=g * size + who * 3.7, ROW=.0020 * bare * STEP(D, .010, .040), ROWW=.034, T=a * .6 + who * 1.3, MICRO=.0010 * bare + .0030 * moss + .0022 * bite)
    h.settle(np.ones(len(P0)))
    # cracks: where the plate has split from the seam inwards
    s = np.where((D < .012) & (top > .9) & (P0[:, 0] > .05) & (moss < .3))[0]
    gr = np.stack([np.zeros(len(P0))] * 3, 1)
    for i in r.choice(s, 34, replace=False):
        q = np.linalg.norm(P0 - P0[i], axis=1)
        near = np.where((q > .05) & (q < .14) & (who == who[i]))[0]
        if len(near) < 5:
            continue
        j = near[g[near].argmax()]
        L = [P[i] + (P[j] - P[i]) * v + r.normal(0, .006, 3) * np.sin(np.pi * v) for v in np.linspace(0, 1, 7)]
        h.scar(L, r.uniform(.003, .006), r.uniform(.005, .010), int(r.choice((-1, 1))))
    del gr
    under = STEP(top, .5, .1)

    def damage(WP, right, src, WF):
        """The right rim only: one plate has lost its outer half long ago, two have a piece out of the edge."""
        T, d_, new, up_ = t[src], d[src], WP.copy(), N[src, 1] > .05
        damage.lost = np.zeros(len(T), bool)
        for k_, at_, deep_ in ((5, (.10, .13, .34, .37, .66, .72, .93, .96), (0, .085, .110, .175, .160, .085, .070, 0)), (3, (.66, .70, .88, .99, 1.02), (0, .060, .080, .035, 0)), (8, (.12, .17, .30, .36), (0, .045, .055, 0)), (2, (.40, .43, .52, .57), (0, .035, .040, 0))):
            f_ = (T - CUT[k_]) / (CUT[k_ + 1] - CUT[k_])                       # snapped off along straight lines with corners, as horn over bone breaks
            b_ = np.interp(f_ + .012 * waves(WP * (1, .3, 1), .05, 204 + k_), at_, deep_, left=0, right=0)
            b_ = np.where(right & (b_ > 0), b_ + .006 * waves(WP * (1, .3, 1), .030, 202) * STEP(b_, 0, .03), 0)
            ends = []
            for side in (up_, ~up_):                                          # where the break begins on top and where it comes out below
                m = np.where((b_ > .004) & side & (np.abs(d_ - b_) < .010))[0]
                m = m[np.argsort(T[m])]
                e = np.stack([np.convolve(np.pad(WP[m, a], 4, "edge"), np.ones(9) / 9, "valid") for a in range(3)], 1)
                ends.append(np.stack([np.interp(T, T[m], e[:, a]) for a in range(3)], 1))
            m = (b_ > .004) & (d_ < b_)
            v = np.clip(d_ / np.maximum(b_, 1e-6), 0, 1)
            u = np.where(up_, (1 - v) / 2, (1 + v) / 2)[:, None]                # the old edge between them becomes the face of the break
            face = ends[0] * (1 - u) + ends[1] * u
            out_ = rows(np.c_[WP[:, 0], 0 * T, (WP[:, 2] + .2) * .55])
            face = face + out_ * ((.007 * waves(face * (1, 3, 1), .045, 203) + .003 * waves(face, .014, 205)) * np.sin(np.pi * u[:, 0]))[:, None]
            new[m] = face[m]
            damage.lost |= m
        return new, normals(new, WF, False)
    Q, F = h.make(step * (1 + 4 * under), left=3.6, warp=damage)
    Q, _ = heal(Q, F)
    i = h.src[h.WF[h.tri]]
    mix = lambda v: np.einsum("ij,ij->i", A(v, float)[i], h.bar)  # noqa: E731
    who_ = i[np.arange(len(i)), h.bar.argmax(1)]
    return {"clay.P": Q, "clay.F": F, "clay.det": h.det, "clay.moss": mix(moss), "clay.seam": mix(np.minimum(D, .2)), "clay.grown": mix(g), "clay.hump": mix(hump), "clay.bite": np.maximum(mix(bite), np.einsum("ij,ij->i", damage.lost.astype(float)[h.WF[h.tri]], h.bar)), "clay.plate": who[who_] + 100 * h.right[h.tri * 0 + who_ * 0]}, h


if __name__ == "__main__":
    out, _ = make(sys.argv[1], float(sys.argv[2]), "keep" in sys.argv, float(os.environ.get("CELL", ".009")))
    np.savez(sys.argv[3], **out)
