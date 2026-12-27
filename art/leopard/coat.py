# SPDX-License-Identifier: MIT
"""The snow leopard's final coat for the promo film, strand by strand (kit/film/fur.py lets them ride, hang and blow).

  python3 art/leopard/coat.py <sculpted.npz> <out.npz> [thousand strands] [side=-1]

sculpted: the skin (`clay`), eyes and lids, and `sculpt`: the joints of the pose it was sculpted in; hair is laid on the shape there and taken back to rest. Lengths by place, colours after the owner's
photographs: dark solid spots on head, neck and legs, broken rings on the back, all of it thinning out into a warm white throat and breast. side: the side the film never sees gets a third of the hair."""
import sys

import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import face as face_  # noqa: E402

LIPS = face_.LIPS
WHITE, WARM, CREAM, GREY, SMOKE, DARK = (np.array(c) for c in ((.76, .74, .69), (.80, .725, .595), (.60, .560, .490), (.37, .358, .338), (.150, .138, .125), (.017, .0155, .0145)))


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


def ramp(x, a, b):
    k = np.clip((x - a) / (b - a), 0, 1)
    return k * k * (3 - 2 * k)


def nearest(X, C, k=1):
    """The k nearest of C for every place in X: distances, numbers."""
    X, C = X.astype("f4"), C.astype("f4")
    D, I = [], []
    cc = (C * C).sum(1)
    for x in np.array_split(X, max(1, len(X) // 3000)):
        d = (x * x).sum(1)[:, None] + cc[None] - 2 * x @ C.T
        i = np.argpartition(d, min(k, len(C) - 1), 1)[:, :k] if k < len(C) else np.tile(np.arange(len(C)), (len(x), 1))
        e = np.take_along_axis(d, i, 1)
        o = np.argsort(e, 1)
        D.append(np.sqrt(np.maximum(np.take_along_axis(e, o, 1), 0))), I.append(np.take_along_axis(i, o, 1))
    return np.vstack(D), np.vstack(I)


class Coat:
    def __init__(self, q, side=0, seed=3, only=False):
        self.only = only
        self.q, self.side, self.rng = q, side, np.random.default_rng(seed)
        self.names = names = [str(n) for n in q["names"]]
        self.head, self.tip = q["head"].astype(float), q["tip"].astype(float)
        self.P, self.F, self.J, self.W = P, F, J, W = q["clay.P"].astype(float), q["clay.F"], q["clay.J"].astype(int), q["clay.W"].astype(float)
        self.VN, _ = self.normals(P)
        B = np.einsum("pk,pkab->pab", W, q["sculpt"][J])          # rest -> as it was sculpted
        self.A, self.a = B[:, :3, :3], B[:, :3, 3]
        self.XP = np.einsum("pab,pb->pa", self.A, P) + self.a
        self.XN, self.area = self.normals(self.XP)
        G = np.zeros((len(P), len(names)))
        for k in range(J.shape[1]):
            np.add.at(G, (np.arange(len(P)), J[:, k]), W[:, k])
        self.G = G
        of = lambda *keys: G[:, [i for i, n in enumerate(names) if n.startswith(keys)]].sum(1)  # noqa: E731
        i = names.index("head")
        self.size = np.linalg.norm(self.tip[i] - self.head[i])
        self.hz = (self.tip[i] - self.head[i]) / self.size
        self.hy = np.cross(self.hz, (1., 0, 0))
        self.face, self.neck, self.tail, self.ear = of("head", "jaw"), of("neck"), of("tail"), of("ear")
        self.paw, self.leg, self.up = of("forefoot", "f_toe", "hind_foot", "r_toe"), of("forearm", "lower_leg"), of("upper_arm", "thigh", "shoulder", "pelvis_hip")
        self.body = np.clip(1 - self.face - self.neck - self.tail - self.ear - self.paw - self.leg - self.up, 0, 1)
        E = q["eye.P"].astype(float)
        self.eyes = [E[E[:, 0] * s > 0].mean(0) for s in (1, -1)]
        self.er = np.linalg.norm(E[E[:, 0] > 0] - self.eyes[0], axis=1).max()
        edges = np.unique(np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0)
        self.ea, self.eb = np.concatenate([edges[:, 0], edges[:, 1]]), np.concatenate([edges[:, 1], edges[:, 0]])
        self.many = np.maximum(np.bincount(self.ea, minlength=len(P)), 1)
        self.shape()

    def normals(self, P):
        F = self.F
        fn = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
        N = np.stack([np.bincount(F.ravel(), np.repeat(fn[:, k], 3), len(P)) for k in range(3)], 1)
        return unit(N), np.linalg.norm(fn, axis=1) / 2

    def soft(self, m, rounds):
        """Spreads a value over the skin, so that nothing ends at a line."""
        for _ in range(rounds):
            m = .5 * m + .5 * np.bincount(self.ea, m[self.eb], len(m)) / self.many
        return m

    def hd(self, X):
        """The head's own measure: to the side, up, towards the nose, in head lengths."""
        i = self.names.index("head")
        return np.stack([abs(X[:, 0]) / self.size, (X - self.head[i]) @ self.hy / self.size, (X - self.head[i]) @ self.hz / self.size], 1)

    def at(self, x, y, z):
        return self.head[self.names.index("head")] + (np.array([1., 0, 0]) * x + self.hy * y + self.hz * z) * self.size

    def eyed(self, X):
        return np.min([np.linalg.norm(X - e, axis=1) for e in self.eyes], 0)

    def shape(self):
        P, VN, face, neck, body, up = self.P, self.VN, self.face, self.neck, self.body, self.up
        hx, hY, hZ = self.hd(P).T
        er = self.er
        # the bib: throat, breast and the insides of the shoulders; soft at its edges
        front = ramp(VN[:, 2], .05, .75) * ramp(P[:, 2], .70, 1.05) * ramp(.40 - abs(P[:, 0]), 0, .16)
        throat = ramp(-VN[:, 1], -.35, .55)
        below = ramp(-hY, .15, .27) * face
        self.bib = np.clip(self.soft(np.clip(np.maximum(np.maximum(front * (body + neck + .7 * up), throat * neck), below), 0, 1), 170) * 1.25 - .06, 0, 1)
        self.low = self.soft(ramp(1.22 - P[:, 1], 0, .22) * ramp(-VN[:, 1], -.2, .8) * body, 40)
        crest = ramp(VN[:, 1], .45, .85) * np.exp(-((P[:, 2] - .72) / .50) ** 2)
        # how long, in metres
        inear = (self.ear > .5) * ramp(VN @ self.hz, .05, .5)
        crown = ramp(.52 - hZ, 0, .30) * ramp(hY, .10, .26)
        chin = ramp(hZ, .50, .66) * ramp(-hY, .23, .30)
        lf = .0110 + .0130 * ramp(.68 - hZ, 0, .14) + .006 * ramp(.42 - hZ, 0, .10) * ramp(hY, -.04, .08) + .012 * crown + .012 * ramp(.30 - hZ, 0, .14)
        rag = .055 * (np.sin(P @ np.array([47., 31, 19])) + np.sin(P @ np.array([-23., 61, 37]) + 1) + np.sin(P @ np.array([71., -29, 53]) + 2)) / 1.7          # no border like the rim of a mask: long and short hair reach into each other
        ruff = np.maximum(ramp(.52 - hZ + rag, 0, .27) * ramp(-hY + rag, -.085, .03), .70 * ramp(.54 - hZ + rag, 0, .15) * ramp(-hY + .5 * rag, .08, .18))          # behind the cheekbone and along the jaw it begins at once
        self.cheek = np.maximum(ruff, .5 * crown) * face
        lf += .112 * ruff + .040 * chin
        lf *= .55 + .45 * ramp(self.eyed(P), er * 1.1, er * 2.8)
        ln = face * lf + neck * (.110 + .085 * self.bib) + self.tail * (.064 + .050 * ramp(-P[:, 2], 1.5, 2.6)) + self.ear * (.018 + .036 * inear) + self.paw * .034 + self.leg * .050 + up * .068
        ln += body * (.068 + .085 * self.low) + (body + up) * .045 * self.bib + (body + up + neck) * .050 * crest
        self.long = self.soft(ln, 8)
        # which way: back along the body, down the legs, away from the nose, out along the tail
        f = body[:, None] * (0, -.35, -1) + up[:, None] * (0, -.80, -.60) + (self.leg + self.paw)[:, None] * (0, -1, -.15) + neck[:, None] * (0, -.55, -1) + self.paw[:, None] * (0, .2, .8)
        f = f + self.bib[:, None] * (body + neck + up)[:, None] * (0, -.75, .25)          # the bib hangs
        D = P - self.at(0, .02, .84)
        f += face[:, None] * unit(D + np.outer(np.clip(-hY - .1, 0, 1), -self.hy) * .5)
        for k, n in enumerate(self.names):
            if n.startswith("tail"):
                f += self.G[:, [k]] * unit(self.tip[k] - self.head[k])
        out = np.sign(P[:, [0]])
        f += self.ear[:, None] * (out * (.50, 0, 0) + (0, 1, -.1)) * (1 - inear)[:, None] + inear[:, None] * (out * (.75, 0, 0) + (0, .75, 0))
        f = np.stack([self.soft(f[:, k], 6) for k in range(3)], 1)
        self.way = unit(f - VN * (f * VN).sum(1, keepdims=True))
        a = np.concatenate([p + (q_ - p) * np.linspace(0, 1, 12, endpoint=False)[:, None] for p, q_ in zip(LIPS[:-1], LIPS[1:])])
        m = np.flatnonzero((face > .5) & (hZ > .22))
        far = (hx[m] - a[:, :1]) ** 2 + (hY[m] - a[:, 1:]) ** 2
        k = m[(np.sqrt(far) - .05 * hZ[m]).argmin(1)]          # the foremost skin there: the fold behind it is never what the eye sees
        self.lips, self.lipped = P[k], np.linspace(0, 1, len(k))
        SP, SW, SD = [], [], []
        for pts, w0, w1, dark in face_.STROKES + face_.dashes():
            pts = np.array(pts)
            c = np.concatenate([p + (q_ - p) * np.linspace(0, 1, 8)[:, None] for p, q_ in zip(pts[:-1], pts[1:])])
            f2 = (hx[m] - c[:, :1]) ** 2 + (hY[m] - c[:, 1:]) ** 2
            j = m[(np.sqrt(f2) - .05 * hZ[m]).argmin(1)]
            SP.append(P[j]), SW.append(np.linspace(w0, w1, len(j))), SD.append(np.full(len(j), dark))
        self.stroke = np.abs(np.concatenate(SP) * (1, 0, 0)) + np.concatenate(SP) * (0, 1, 1), np.concatenate(SW) * self.size, np.concatenate(SD)
        side = np.where(P[:, :1] < 0, -1., 1.)
        line = nearest(P * (side * (1, 0, 0) + (0, 1, 1)), self.lips * ((-1. if self.lips[len(k) // 2, 0] < 0 else 1.) * np.array([1, 0, 0]) + (0, 1, 1)))[0][:, 0]
        seam = (hx < .012) & (hY < -.09) & (hY > -.21) & (hZ > .80)
        self.long *= 1 - .55 * self.soft(face * np.maximum(ramp(.014 - line, 0, .008), seam), 2)          # shortest along the mouth, or the hair beside it closes it
        self.nose = (face > .5) & (hZ > .800) & (hY > -.112) & (hY < -.012 - .25 * hx) & (hx < .072 - .42 * np.clip(-.058 - hY, 0, 1))

    # ------------------------------------------------------------------------------------------------------------------- markings
    def scatter(self, mask, gap, seed):
        """Places on the skin at least `gap` apart; the right side is its own, not the left one's mirror."""
        r = np.random.default_rng(seed)
        got, cell = [], {}
        for k in r.permutation(np.flatnonzero(mask))[:40000]:
            p = self.P[k]
            a, b, c = (p // gap).astype(int)
            if not any(np.linalg.norm(p - self.P[m]) < gap for i in (-1, 0, 1) for j in (-1, 0, 1) for l in (-1, 0, 1) for m in cell.get((a + i, b + j, c + l), ())):
                cell.setdefault((a, b, c), []).append(k)
                got.append(k)
        return np.array(got, int)

    def plan(self):
        """Every solid spot: where, how large, how long, how dark; and the rings."""
        P, VN = self.P, self.VN
        hx, hY, hZ = self.hd(P).T
        face, r = self.face > .5, np.random.default_rng(21)
        rows = [((self.leg + self.paw > .5) & (P[:, 1] > .13), .125, 1, .043, 1.25), ((self.up > .5) & (P[:, 1] < 1.35), .165, 2, .056, 1.3), ((self.neck > .5) | (self.body > .5) & (P[:, 2] > .80) & (self.bib > .25), .150, 3, .034, 1.6),
                (face & (hY > .12) & (hZ < .60) & (hZ > .06), .038, 4, .0078, 2.8), (face & (hY < .12) & (hY > -.105) & (hZ < .50) & (hZ > .08), .078, 5, .0132, 2.6),
                (face & (hZ > .62) & (hY < -.075) & (hY > -.20) & (hx > .07), .034, 6, .0080, 1.5), ((self.tail > .5) & (VN[:, 1] > -.5) & (P[:, 2] < -1.6), .185, 7, .072, 1.0), ((self.paw > .5) & (VN[:, 1] > .2), .085, 9, .017, 1.0)]
        C, R, L, D = [], [], [], []
        for mask, gap, seed, size, long in rows:
            S = self.scatter(mask, gap, seed)
            b = self.bib[S] * (seed not in (6,))
            brow = (seed == 6) | (seed in (4, 5)) & (nearest(P[S] * (np.where(P[S][:, :1] < 0, -1, 1) * (1, 0, 0) + (0, 1, 1)), self.stroke[0])[0][:, 0] < .022) | (seed in (4, 5)) & (self.eyed(P[S]) < 2.3 * self.er) & (hY[S] > np.median(self.hd(np.array(self.eyes))[:, 1]) + .03)          # a spot right over the eye frowns
            keep = ~brow & (r.random(len(S)) > np.clip(b * 1.45 - .12, 0, .97))
            S, b = S[keep], b[keep]
            C.append(S), R.append(size * r.uniform(.75, 1.25, len(S)) * (1 - .42 * b)), L.append(np.full(len(S), long)), D.append(1 - .80 * ramp(b, .10, .75))
        self.spots = np.concatenate(C), np.concatenate(R), np.concatenate(L), np.concatenate(D)
        self.rings = self.scatter((self.body + self.up > .55) & (P[:, 1] > 1.14) & (P[:, 2] < .75) & (self.low < .3), .225, 8)

    def colours(self, X, NX, near, rng):
        """The colour of hair that grows at X."""
        n = len(X)
        h, eyed = self.hd(X), self.eyed(X)
        g = lambda m: m[near]  # noqa: E731
        face, neck, tail, ear, limb, body, up, bib = g(self.face), g(self.neck), g(self.tail), g(self.ear), g(self.leg + self.paw), g(self.body), g(self.up), g(self.bib)
        r = lambda: rng.random(n)  # noqa: E731
        wob = lambda s, a: a * (np.sin(X @ np.array([61., 23, 37]) * s + 1) + np.sin(X @ np.array([-29., 53, 41]) * s) + np.sin(X @ np.array([17., -47, 59]) * s + 2)) / 3  # noqa: E731
        mix = lambda A, B, k: A + (B - A) * np.asarray(k)[..., None]  # noqa: E731
        back = ramp(NX[:, 1] + wob(.25, .35), .05, .85) * (body + up * .8 + neck * .7 + tail * .9)
        white = np.clip(ramp(-NX[:, 1] + wob(.3, .3), -.35, .45) * (body + neck + tail * .6) + limb * .55 + bib, 0, 1)
        wf = np.clip(ramp(h[:, 2], .55, .68) * ramp(-h[:, 1], .02, .10) + ramp(-h[:, 1], .12, .26) + .8 * ramp(1 - eyed / (self.er * 2.7), 0, .5) * (h[:, 2] < .70), 0, 1)
        gf = np.clip(ramp(h[:, 1], .06, .24) + .8 * ramp(h[:, 2], .56, .68) * ramp(h[:, 1] + .05, 0, .05) * ramp(.13 - h[:, 0], 0, .05), 0, 1)
        grey = 1.15 * np.exp(-(h[:, 0] / .115) ** 2) * ramp(h[:, 1], -.055, .06) * ramp(h[:, 2], .10, .30) + .55 * ramp(h[:, 1], .15, .26) * ramp(h[:, 2], .0, .2)
        pale = np.maximum(np.exp(-((h[:, 0] - .178) / .045) ** 2 - ((h[:, 1] - .172) / .030) ** 2), np.exp(-((h[:, 0] - .170) / .075) ** 2 - ((h[:, 1] + .010) / .038) ** 2)) * (h[:, 2] > .3)
        gf, wf = np.clip(grey, 0, 1) * (1 - pale), np.maximum(wf * (1 - np.clip(grey, 0, 1)), pale)
        back, white = (back * (1 - face) + face * gf * .95) * (1 - bib), np.maximum(white * (1 - face) + face * wf, bib)
        C = np.where((r() < white * .92)[:, None], WHITE, CREAM)
        k = r()
        C = np.where(((k < back * .80) & (C[:, 0] < .6))[:, None], np.where((r() < .10)[:, None], SMOKE, GREY), C)
        warm = np.clip(1.15 * bib + .35 * (1 - face) * white * limb, 0, 1)          # throat and breast a warmer white; a few cream strands in it
        C = mix(C, np.where((r() < .16)[:, None], CREAM * 1.12, WARM), warm * (r() < .55 + .45 * bib))
        # the face: grey hair lies in every hollow, cream and grey mixed in elsewhere, so that no part of it is one white
        X_ = np.c_[h[:, 0], h[:, 1:]]
        low = np.clip(-face_.relief(X_) / .014, 0, 1) + .30 * np.exp(-(h[:, 0] / .10) ** 2) * ramp(h[:, 2], .60, .70) * ramp(h[:, 1], -.10, -.03) + .16
        low = np.where(face > .5, np.clip(low * (1 + 1.2 * wob(.5, .5)), 0, .80) * (h[:, 2] > .02), 0)
        C = np.where((r() < low)[:, None], np.where((r() < .5)[:, None], GREY, CREAM * .82), C)
        S, R, L, D = self.spots
        dd, ii = nearest(X, self.P[S], 4)
        dark = np.zeros(n)
        for m in range(4):
            j = ii[:, m]
            v = X - self.P[S[j]]
            al = np.einsum("ij,ij->i", v, self.way[S[j]])
            rho = np.sqrt(np.maximum((v ** 2).sum(1) - al ** 2, 0) + (al / L[j]) ** 2) / R[j]
            edge = .06 + .20 * (1 - D[j])          # the paler the spot, the softer its edge
            hit = (rho + wob(1.4, .22) + rng.normal(0, 1, n) * edge < 1) & (r() < .30 + .67 * D[j])
            dark = np.where(hit, np.maximum(dark, D[j]), dark)
        C = np.where((dark > 0)[:, None], mix(np.array([.20, .165, .125]), DARK, np.clip(dark * 1.35 - .35, 0, 1)), C)
        gr = np.random.default_rng(11)
        rr, a0 = gr.uniform(.070, .100, len(self.rings)), gr.uniform(0, 6.28, len(self.rings))
        dd, ii = nearest(X, self.P[self.rings], 2)
        for m in (0, 1):
            j = self.rings[ii[:, m]]
            v = X - self.P[j]
            al, ac = np.einsum("ij,ij->i", v, self.way[j]), np.einsum("ij,ij->i", v, np.cross(self.VN[j], self.way[j]))
            rho = np.sqrt((al / 1.2) ** 2 + ac ** 2) / rr[ii[:, m]] + wob(1.0, .16)
            th = np.arctan2(ac, al) + a0[ii[:, m]]
            flat = (dd[:, m] < .16) & (bib < .5)
            C = np.where((flat & (rho < .72) & (r() < .45))[:, None], SMOKE, C)
            C = np.where((flat & (abs(rho - .82) < .24 * (.65 + .6 * np.sin(3 * th) * .8)) & (r() < .90))[:, None], np.where((r() < .72)[:, None], DARK, SMOKE), C)
        C = np.where(((tail > .5) & (X[:, 2] < -3.72 + .05 * rng.normal(size=n)))[:, None], DARK, C)
        # round the eye a broad black rim; the strokes: corners of the eye, brows, forehead, rows on the lip
        rim = eyed / self.er
        C = np.where(((face > .5) & (rim < 1.05 + .10 * ramp(h[:, 1], .075, .115) + .04 * rng.normal(size=n)) & (r() < .97))[:, None], DARK, C)
        L, Lw, Ld = self.stroke
        dd, ii = nearest(X * (np.where(X[:, :1] < 0, -1., 1.) * (1, 0, 0) + (0, 1, 1)), L)
        k = dd[:, 0] / Lw[ii[:, 0]] + wob(1.3, .16) + rng.normal(0, .10, n)
        C = np.where(((face > .5) & (k < 1) & (r() < Ld[ii[:, 0]]))[:, None], np.where((r() < .9)[:, None], DARK, SMOKE), C)
        near_ = np.where(face > .5)[0]
        lip = np.full(n, 9.)
        X_ = X[near_] * (np.sign(X[near_, :1]) * (1, 0, 0) + (0, 1, 1))
        dd, ii = nearest(X_, np.abs(self.lips[:, :1]) * (1, 0, 0) + self.lips * (0, 1, 1))
        far = np.zeros(n)
        far[near_] = self.lipped[ii[:, 0]]
        lip[near_] = dd[:, 0] / (.0055 + .0105 * ramp(far[near_], .25, .75) - .0080 * ramp(far[near_], .84, 1.))
        C = np.where((r() < np.exp(-lip ** 4) * (.98 - .55 * ramp(far, .88, 1.)))[:, None], np.where((r() < .92)[:, None], DARK, SMOKE), C)          # dark to its corner
        C = np.where(((face > .5) & (h[:, 0] < .0052) & (h[:, 1] < -.10) & (h[:, 1] > -.210) & (h[:, 2] > .82) & (r() < .9))[:, None], DARK, C)          # the seam under the nose
        fr, edge = NX @ self.hz > .15, h[:, 1] > .375
        E = np.where((fr & ~edge)[:, None], np.where((r() < .80)[:, None], WHITE, CREAM), np.where((r() < np.where(h[:, 1] > .33, .85, .40))[:, None], DARK, GREY))
        C = np.where((ear > .5)[:, None], E, C)
        muzzle = (face > .5) & (h[:, 2] > .800) & (h[:, 1] > -.115) & (h[:, 1] < -.012) & (h[:, 0] < .083 - .34 * np.clip(-.058 - h[:, 1], 0, 1))
        return np.where((muzzle & (r() < .85))[:, None], DARK * 1.6, C)

    # ------------------------------------------------------------------------------------------------------------------- the strands
    def strands(self, N):
        rng, F, P = self.rng, self.F, self.P
        close = ramp(self.eyed(P), self.er * 2.4, self.er * 1.2)
        d = 1 + 6.6 * self.face + 9. * close + 3.0 * self.ear + 1.2 * self.paw + .6 * self.leg + .45 * self.neck
        if self.side:          # hair the film never sees: the far flank and leg, and what lies on the ground
            away = ramp(self.XN[:, 0] * -self.side, .30, .62) * (1 - self.face - self.ear) * (1 - .8 * self.neck)
            d *= 1 - .70 * self.soft(away, 12)
        if self.only:
            d = np.where(self.face + self.ear + .6 * self.neck > .4, d, 0)
        w = d[F].mean(1) * self.area
        pick = rng.choice(len(F), N, p=w / w.sum())
        b = rng.random((N, 2))
        b = np.where(b.sum(1, keepdims=True) > 1, 1 - b, b)
        b = np.c_[1 - b.sum(1), b]
        on = lambda X: np.einsum("nk,nk...->n...", b, X[F[pick]])  # noqa: E731
        R, long = on(P), on(self.long)
        ok = (on(self.nose.astype(float)) < .3) & (self.eyed(R) > self.er * 1.06)
        pick, b, R, long = pick[ok], b[ok], R[ok], long[ok] * rng.uniform(.70, 1.24, ok.sum())
        N, near = len(R), F[pick, b.argmax(1)]
        n, xn = unit(on(self.VN)), unit(on(self.XN))
        self.near = near
        C = self.colours(R, n, near, rng)
        # a clump leads its neighbours: one in so many strands, by how long the hair is there
        gap = np.clip(.34 * long, .009, .036)
        per = np.bincount(pick, minlength=len(F)) / np.maximum(self.area, 1e-9)
        lead = np.flatnonzero(rng.random(N) < 1 / np.maximum(per[pick] * gap ** 2, 1.))
        best = nearest(P, R[lead], 2)[1]
        cand = best[F[pick]].reshape(N, -1)
        far = np.stack([((R - R[lead[cand[:, k]]]) ** 2).sum(1) for k in range(cand.shape[1])], 1)
        mine = lead[cand[np.arange(N), far.argmin(1)]]
        mine[lead] = lead
        # directions in the sculpted pose, then taken back to rest
        way = np.einsum("pab,pb->pa", self.A, self.way)
        t = unit(on(unit(way)))
        X = on(self.XP)
        wave = np.sin(X @ np.array([[31., 17, 23], [19, 37, -13], [-29, 11, 41]]).T) @ np.array([[.5, .3, .2], [.2, .5, .3], [.3, .2, .5]])
        noise = rng.normal(size=(N, 3))
        t = unit(t + .13 * wave + np.where(mine == np.arange(N), .17, .085)[:, None] * noise + .04 * noise[mine])
        t = unit(t - xn * (t * xn).sum(1, keepdims=True))
        back = np.linalg.inv(self.A[near])
        lift = rng.uniform(.26, .50, N) * (1 + .35 * (on(self.face) > .5) * (long < .035)) * (1 - .22 * ramp(long, .10, .19)) * (1 + .60 * on(self.cheek))          # longer, not thicker
        q = {"root": R, "n": np.einsum("nab,nb->na", back, xn), "d": np.einsum("nab,nb->na", back, t), "J": self.J[near].astype("i2"), "W": self.W[near], "long": long, "lift": lift,
             "wide": np.minimum((.0013 + .020 * long) * rng.uniform(.8, 1.2, N), .0034), "lock": (.22 + .34 * ramp(long, .045, .150)) * (1 - .35 * on(self.tail)) * (1 - .28 * on(self.bib)) * rng.uniform(.5, 1.25, N), "lead": mine.astype("i4"),
             "phase": rng.uniform(0, 6.283, N)[mine], "colour": C * (1 + rng.uniform(-1, 1, N) * (.12 + .12 * (on(self.face) > .5)))[:, None]}
        q["stiff"] = np.ones(N)
        for more in (self.lashes(rng, N), self.whiskers(rng, N + 9000)):
            q = {k: np.concatenate([v, more[k].astype(v.dtype)]) for k, v in q.items()}
        print(N, "strands in", len(lead), "locks; longest", long.max().round(3), "mean", long.mean().round(3), "; spots", len(self.spots[0]), "rings", len(self.rings))
        return q


    def lashes(self, rng, N, n=9000):
        """Short hair on the lids, away from the opening: dark at the edge, wide above, narrow below."""
        q = self.q
        P, F, E = q["lid.P"].astype(float), q["lid.F"], q["rim.P"].astype(float)
        a = np.linalg.norm(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), axis=1)
        pick, b = rng.choice(len(F), n, p=a / a.sum()), rng.dirichlet((1, 1, 1), n)
        R, near = np.einsum("nk,nkc->nc", b, P[F[pick]]), F[pick, b.argmax(1)]
        d, i = nearest(R, E)
        c = np.array(self.eyes)[(R[:, 0] < 0).astype(int)]
        nn = unit(R - c)
        t = unit(R - E[i[:, 0]])
        t = unit(t - nn * (t * nn).sum(1, keepdims=True) + .25 * rng.normal(size=(n, 3)))
        up = ramp((R - c) @ self.hy, -.002, .010)
        C = np.where((d[:, 0] < (.0065 + .10 * up) * rng.uniform(.8, 1.2, n))[:, None], DARK, np.where((rng.random(n) < .6)[:, None], SMOKE, GREY))
        one = np.ones(n)
        return {"root": R - nn * .0005, "n": nn, "d": t, "J": q["lid.J"][near], "W": q["lid.W"][near], "long": rng.uniform(.006, .011, n) * ramp(d[:, 0], -.002, .006), "lift": .22 * one, "wide": .0012 * one, "lock": 0 * one,
                "lead": N + np.arange(n), "phase": 0 * one, "colour": C, "stiff": 0 * one}

    def whiskers(self, rng, N):
        """The long stiff hairs on the lips and over the eyes: strands like the others, only stiffer."""
        rows, hy, hz = [], self.hy, self.hz
        for s in (1, -1):
            for a in range(4):
                for c in range(5):
                    g = np.array([s * 1., 0, 0]) * (.85 + .1 * c) + hy * (.12 - .16 * a + .10 * rng.normal()) - hz * (.10 + .16 * c + .10 * rng.normal())
                    rows.append((self.at(s * (.115 + .012 * c + .008 * a), -.095 - .030 * a, .800 - .038 * c), g, (.17 + .035 * c) * rng.uniform(.8, 1.15)))
            for c in range(4):
                rows.append((self.at(s * (.10 + .03 * c), .195, .60), np.array([s * .5, 0, 0]) + hy * .8 + hz * .35, .10))
        n, i = len(rows), self.names.index("head")
        R, d = np.array([r[0] for r in rows]), unit(np.array([r[1] for r in rows]))
        J, W = np.zeros((n, self.J.shape[1]), "i2"), np.zeros((n, self.J.shape[1]))
        J[:, 0], W[:, 0] = i, 1
        one = np.ones(n)
        return {"root": R, "n": np.tile(hy, (n, 1)), "d": d, "J": J, "W": W, "long": np.array([r[2] for r in rows]), "lift": .06 * one, "wide": .0016 * one, "lock": 0 * one, "lead": N + np.arange(n), "phase": rng.uniform(0, 6.28, n),
                "colour": np.tile((.72, .71, .68), (n, 1)), "stiff": .16 * one}


def main():
    src, out = sys.argv[1:3]
    more = dict(a.split("=") for a in sys.argv[3:] if "=" in a)
    many = next((float(a) for a in sys.argv[3:] if "=" not in a), 400.)
    q = dict(np.load(src))
    c = Coat(q, int(more.get("side", 0)), only="face" in more)
    c.plan()
    s = c.strands(int(many * 1000))
    # the skin under it: the same markings, darker
    C = c.colours(c.P, c.VN, np.arange(len(c.P)), np.random.default_rng(5)) * .62
    C = np.stack([c.soft(C[:, k], 1) for k in range(3)], 1)
    hx, hY, _ = c.hd(c.P).T
    half = .008 + .025 * ramp(hY, -.098, -.040)
    wing = np.maximum(np.maximum(ramp(hx, half - .014, half + .010), ramp(hY, -.044, -.026)), .8 * ramp(-hY, .088, .102))[:, None]
    C[c.nose] = (np.array([.215, .100, .095]) * (1 - wing) + np.array([.016, .013, .013]) * wing)[c.nose]
    q["clay.paint"], q["clay.nose"], q["clay.bib"] = C.astype("f4"), c.nose.astype("f4"), c.bib.astype("f4")
    # lids: dark at the edge, wide above, narrow below, then as light as the hair around
    L, E = q["lid.P"].astype(float), q["rim.P"].astype(float)
    mid = np.array(c.eyes)[(L[:, 0] < 0).astype(int)]
    above = ramp((L - mid) @ c.hy, -.002, .010)
    k = ramp(nearest(L, E)[0][:, 0], .0050 + .10 * above, .0090 + .11 * above)[:, None]          # the upper lid black all over, below a black line, then pale
    q["lid.paint"] = (np.array([.014, .012, .0115]) * (1 - k) + np.array([.17, .163, .150]) * k).astype("f4")
    U = E[((E - np.array(c.eyes)[(E[:, 0] < 0).astype(int)]) @ c.hy) > .002]          # the upper lid shades the eye
    for p in ("iris", "pupil", "eye"):
        if p == "pupil":          # bright snow: a small pupil
            for s_ in (1, -1):
                m = q["pupil.P"][:, 0] * s_ > 0
                x = q["pupil.P"][m].astype(float)
                e = c.eyes[0 if s_ > 0 else 1]
                y = x.mean(0) + (x - x.mean(0)) * .74
                q["pupil.P"][m] = (e + unit(y - e) * np.linalg.norm(x - e, axis=1, keepdims=True)).astype("f4")
        q[p + ".shade"] = (.52 + .48 * ramp(nearest(q[p + ".P"].astype(float), U)[0][:, 0], .000, .011)).astype("f4")
    i = c.names.index("head")
    B = np.stack([[1., 0, 0], c.hy, c.hz])

    def pull(X, n, ear):
        return face_.pull((X - c.head[i]) @ B.T / c.size, n @ B.T, ear) @ B * c.size + c.head[i]

    def share(J, W, *keys):
        k = np.array([n.startswith(keys) for n in c.names])
        return (np.asarray(W, float) * k[np.asarray(J, int)]).sum(1)
    for p in ("clay", "nostril", "eye", "lid", "rim", "pupil", "iris"):
        X, J, W = q[p + ".P"].astype(float), q[p + ".J"], q[p + ".W"]
        if p == "nostril":          # commas at the sides of the nose
            for s_ in (1, -1):
                m = X[:, 0] * s_ > 0
                mid = X[m].mean(0)
                X[m] = mid + (X[m] - mid) * .74 + np.array([s_ * .006, 0, 0]) - c.hy * .004
        on = share(J, W, "head", "jaw", "ear", "eye", "lid")[:, None]
        VN = c.VN if p == "clay" else unit(X - np.array(c.eyes)[(X[:, 0] < 0).astype(int)]) if p != "nostril" else np.tile(c.hz, (len(X), 1))
        q[p + ".P"] = (X + (pull(X, VN, share(J, W, "ear")) - X) * on * (p in ("clay", "nostril"))).astype("f4")
    on, ear, R = share(s["J"], s["W"], "head", "jaw", "ear")[:, None], share(s["J"], s["W"], "ear"), s["root"]
    sn = s["n"]
    new, e = pull(R, sn, ear), 2e-3
    d = unit(pull(R + e * s["d"], sn, ear) - new)
    a = unit(np.cross(s["n"], s["d"]))
    n = unit(np.cross(pull(R + e * unit(s["d"] - s["n"] * (s["n"] * s["d"]).sum(1, keepdims=True)), sn, ear) - new, pull(R + e * a, sn, ear) - new))
    n *= np.sign((n * s["n"]).sum(1, keepdims=True))
    s["root"], s["d"], s["n"] = R + (new - R) * on, unit(s["d"] + (d - s["d"]) * on), unit(s["n"] + (n - s["n"]) * on)
    for k_, v in s.items():
        q["fur." + k_] = v if v.dtype.kind == "i" else np.asarray(v, "f4")
    np.savez_compressed(out, **q)


if __name__ == "__main__":
    main()
