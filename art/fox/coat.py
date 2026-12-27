# SPDX-License-Identifier: MIT
"""The fox's hair, strand by strand, the way the snow leopard's is laid (art/leopard/coat.py; kit/film/fur.py lets the strands lie, hang and gather): a length, a way, a lift and a clump for every
place of the skin and of the ears, short on the face and longer without an edge towards the ruff, the neck and the mane. In grey now; the paint comes later into the same strands.

strands(c, P, F, D, number) -> the strands of the skin, strands of the ears and the whiskers in one table (`fur.*` as fur.Fur reads them), at rest."""
import os
import sys
from concurrent.futures import ThreadPoolExecutor

import numpy as np

here = os.path.dirname(os.path.abspath(__file__))
for d in (os.path.join(here, '..', 'kit'), os.path.join(here, '..', 'kit', 'film')):
    sys.path.append(d)
import fur  # noqa: E402
import head as H2  # noqa: E402
from head import ramp  # noqa: E402

GREY = np.array((.47, .452, .42))


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


def normals(P, F):
    fn = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    N = np.stack([np.bincount(F.ravel(), np.repeat(fn[:, k], 3), len(P)) for k in range(3)], 1)
    return unit(N), np.linalg.norm(fn, axis=1) / 2


def jaw_of(D):
    """D: distances of every place to the strokes of each label (the tool's `labels`) -> which places are the lower jaw's."""
    return (D[:, 10] <= D[:, [1, 2, 3, 4]].min(1) + .002) & (D[:, 10] < .02)


def mouth_of(D, h, updown):
    """Inside the mouth, 0 to 1: near the cuts and facing into it (updown: how far the skin's direction points along the head's up)."""
    into = np.where(jaw_of(D), ramp(updown, .30, .62), ramp(-updown, .30, .60))
    j = jaw_of(D)
    into = np.where(j, ramp(updown, .10, .42), into) * ramp(np.where(j, .828, .880) - h[:, 2], 0, .030)          # the lower lip right out to its edge; nothing under the nose
    return ramp(np.where(j, .024, .013) - D[:, 11], 0, np.where(j, .012, .007)) * ramp(h[:, 2], .34, .38) * ramp(.118 - np.abs(h[:, 0]), 0, .010) * ramp(-h[:, 1], .046, .054) * ramp(h[:, 1], -.165, -.150) * into


def at_eye(c, P):
    """Where a place lies against the eyes' openings: how far outside the almond (angle on the ball; < 0 inside), and the way from the eye's middle outward."""
    C, f, sl, ul = c.lids
    side = np.where(P[:, :1] < 0, -1., 1.) * np.array([1., 0, 0]) + np.array([0, 1., 1.])
    v = P * side - C
    a, b, d = v @ sl, v @ ul, v @ f
    t = np.arctan2(a, np.maximum(d, 1e-4)) / H2.HALF
    h = b / np.maximum(d, 1e-4)
    over = np.maximum(h - H2.lid_top(t), H2.lid_low(t) - h)
    out = np.where(np.abs(t) < 1, over, np.hypot((np.abs(t) - 1) * H2.HALF, np.abs(h - H2.droop(t))))
    far = np.linalg.norm(v, axis=1)
    out = out + 2.5 * np.maximum(far / (H2.ER * c.L * .96) - 1.10, 0)          # the bridge of the nose stands before the inner corner: not the eye's
    near = (far < H2.ER * c.L * 1.9) & (d > 0)
    return np.where(near, out, 9.), unit(v - f * d[:, None]) * side.clip(-1, 1)


def lead_of(R, lead, gap=.032):
    """For every root the nearest leader near by (itself when there is none): leaders kept in cells."""
    cell = np.floor(R / gap).astype(np.int64) + 2000
    key = lambda c_: (c_[:, 0] * 4096 + c_[:, 1]) * 4096 + c_[:, 2]          # noqa: E731
    lk = key(cell[lead])
    order = np.argsort(lk, kind='stable')
    lk, lead = lk[order], lead[order]
    keys, start, count = np.unique(lk, return_index=True, return_counts=True)
    K = 8
    table = np.full((len(keys), K), -1)
    for i in range(K):
        m = count > i
        table[m, i] = lead[start[m] + i]

    def part(s_):
        r_, c_, here_ = R[s_], cell[s_], np.arange(len(R))[s_]
        best, mine = np.full(len(r_), 9.), here_.copy()
        for off in np.ndindex(3, 3, 3):
            k = key(c_ + np.array(off) - 1)
            i = np.minimum(np.searchsorted(keys, k), len(keys) - 1)
            hit = np.flatnonzero(keys[i] == k)
            for j in range(K):
                cand = table[i[hit], j]
                hit, cand = hit[cand >= 0], cand[cand >= 0]
                if not len(hit):
                    break
                d = ((r_[hit] - R[cand]) ** 2).sum(1)
                m = d < best[hit]
                best[hit[m]], mine[hit[m]] = d[m], cand[m]
        return mine
    with ThreadPoolExecutor(int(os.environ.get('JOBS', 4))) as pool:
        return np.concatenate(list(pool.map(part, [slice(i, i + 60000) for i in range(0, len(R), 60000)])))


def fields(c, P, N, D):
    """Every corner of the skin (closed mouth) -> length (m), way, lift, clumping, density, width factor."""
    h = H2.headco(c, P)
    x, y, z = np.abs(h[:, 0]), h[:, 1], h[:, 2]
    out = np.where(P[:, :1] < 0, -1., 1.) * np.array([1., 0, 0])
    jaw = jaw_of(D)
    rag = .045 * (np.sin(P @ np.array([47., 31, 19])) + np.sin(P @ np.array([-23., 61, 37]) + 1) + np.sin(P @ np.array([71., -29, 53]) + 2)) / 1.7          # long and short reach into each other
    face = ramp(z + rag * .6, -.14, .14) * ramp(y, -.62, -.40)
    eye = np.sqrt((x - H2.EYE[0]) ** 2 + (y - H2.EYE[1]) ** 2 + (z - H2.EYE[2]) ** 2)
    # ---- the head
    muzz = ramp(z, .50, .70)
    lf = .032 * (1 - muzz) + .0165 * muzz
    lf += .004 * np.exp(-((x - .074) / .05) ** 2 - ((y + .026) / .045) ** 2) * ramp(z, .72, .80)          # the pad
    top = ramp(y, .07, .15) * ramp(z + rag, .58, .18)
    lf += .026 * top
    cheek = ramp(.505 - z + rag, 0, .29) * ramp(.085 - y + .6 * rag, 0, .13) * ramp(x, .075, .15)          # from behind the corner of the mouth on: out and back, ever longer
    lf += .205 * cheek
    lf += .060 * np.exp(-((x - .235) / .062) ** 2 - ((y - .125) / .060) ** 2 - ((z - .235) / .080) ** 2)          # tufts in the ear's foot
    flare = np.exp(-((z - .29) / .14) ** 2 - ((y + .070) / .095) ** 2) * ramp(x, .16, .24)
    low = np.exp(-((z - .30) / .17) ** 2 - ((y + .135) / .070) ** 2) * ramp(x, .09, .17)          # long and soft at the cheek's lower edge
    lf += .085 * flare + .110 * low
    under = ramp(-y, .075, .150) * ramp(z, .26, .56) * (1 - cheek)          # the lower jaw and chin
    lf = lf * (1 - under) + (.013 + .050 * ramp(.68 - z, 0, .36)) * under
    throat = ramp(-y, .15, .27) * ramp(.52 - z, 0, .22)
    lf += .115 * throat
    d_lip, _ = H2.along(np.stack([z, y], 1), H2.LIP)
    lf *= 1 - .62 * ramp(.040 - d_lip, 0, .036) * ramp(z, .46, .62)
    gap_eye, from_eye = at_eye(c, P)
    lf = np.minimum(lf, .0050 + .055 * np.maximum(gap_eye - .03, 0))
    # ---- the neck and breast
    front = ramp(N[:, 2], .05, .75) * ramp(-y, .10, .45)
    crest = ramp(N[:, 1], .50, .90) * ramp(z + 1.3 * rag, .46, -.12) * ramp(np.abs(P[:, 0]), .17, .05)          # the reed mane, from between the ears down the nape; it rises over the whole forehead, lock by lock: begun in one line it sat there like a cap
    ruff = np.exp(-((z + .10) / .24) ** 2) * ramp(.16 - y, 0, .22)          # the collar behind the cheeks
    ln = .112 + .085 * front + .150 * ruff * (1 - .30 * front) + .070 * crest + .012 * np.sin(P @ np.array([13., 29, 17]))
    long = face * lf + (1 - face) * ln
    long = long * (1 - crest * face) + (.03 + .10 * crest) * crest * face
    # ---- which way
    nose = c.H(0, -.01, 1.06)
    fh = unit(P - nose)
    fh += out * (.62 * cheek)[:, None] + c.hy * (-.30 * cheek + .16 * top)[:, None] - c.hz * (.35 * cheek)[:, None]
    ahead = ramp(N @ c.hz, -.15, .45)[:, None]
    fh = fh * (1 - under[:, None]) + (-c.hz * (1 - ahead) - c.hy * (.25 + ahead)) * under[:, None]
    fn = np.array([0, -.50, -1.]) * (1 - front)[:, None] + np.array([0, -1., -.20]) * front[:, None]
    fn = fn + out * (.55 * ruff * (1 - front))[:, None]
    fn = fn * (1 - crest[:, None]) + np.array([0, .72, -.90]) * crest[:, None]
    fh += (out * 1.15 - c.hz * .10 - c.hy * .22) * flare[:, None] + (out * .55 - c.hy * .75) * low[:, None]
    near_eye = ramp(gap_eye, .42, .05)[:, None]
    fh = unit(fh) * (1 - near_eye) + from_eye * near_eye
    f = face[:, None] * unit(fh) + (1 - face)[:, None] * unit(fn)
    way = unit(f - N * (f * N).sum(1, keepdims=True))
    lift = .50 - .02 * face + .30 * cheek + .17 * crest + .12 * face * ramp(long, .022, .008) + .26 * flare + .20 * low + .30 * ruff * (1 - face)
    lift = lift * (1 - .62 * ramp(.34 - gap_eye, 0, .26))          # flat against the lids
    lock = .08 + .10 * ramp(long, .030, .12) + .02 * crest + .14 * flare + .04 * cheek          # soft tufts on the cheeks without dark hollows, no partings on the neck
    close = ramp(eye, .30, .15)
    dens = 1 + face * (3.0 + 3.0 * ramp(z, .40, .62) + 4.0 * close) * (1 - .75 * cheek) + 1.0 * crest
    dens = np.where(H2.in_leather(h) < .97, 0., dens)          # no hair on the nose
    wide = 1 - .25 * ramp(z, .55, .75)
    tuft = np.clip(face * (.22 * cheek + .26 * flare + .22 * low) + (1 - face) * (.08 * ruff + .15), 0, 1)
    return dict(tuft=tuft, long=long, way=way, lift=lift, lock=lock, dens=dens, wide=wide, jaw=jaw, h=h, face=face, cheek=cheek, gap_eye=gap_eye)


def on_skin(c, P, F, D, number, rng, places=None):
    """number: how many, or (below 10,000,000 a square metre) `dict(per=...)`: how many a square metre where the density is 1."""
    N, area = normals(P, F)
    v = (places or fields)(c, P, N, D)
    h = v['h']
    x = np.abs(h[:, 0])
    skin_n, N = N, v.get('N', N)
    bare = (np.linalg.norm(np.stack([x, h[:, 1] - H2.NOSE[1], h[:, 2] - H2.NOSE[2]], 1) / np.array([1., .85, .80]), axis=1) < .046) | (mouth_of(D, h, skin_n @ c.hy) > .35)
    bare |= v['gap_eye'] < .040
    w = v['dens'][F].mean(1) * area * ~bare[F].any(1)
    if isinstance(number, dict):
        number = int(number['per'] * w.sum())
    print('hair a square metre at density 1:', int(number / w.sum()))
    pick = np.searchsorted(np.cumsum(w), rng.random(number) * w.sum()).clip(0, len(F) - 1)
    b = rng.random((number, 2))
    b = np.where(b.sum(1, keepdims=True) > 1, 1 - b, b)
    b = np.c_[1 - b.sum(1), b]
    on = lambda X: np.einsum('nk,nk...->n...', b, X[F[pick]])          # noqa: E731
    R, n = on(P), unit(on(N))
    near = F[pick, b.argmax(1)]
    long = on(v['long']) * rng.uniform(.72, 1.22, number)
    Rs = np.abs(R) * (1, 0, 0) + R * (0, 1, 1) + np.sign(R[:, :1]) * (.004, .006, .003)          # nearly the same tufts on both sides
    lumps = sum(np.sin(Rs @ np.array(k_) + f_) for k_, f_ in (((61., 37, 23), 0), ((-29., 71, 41), 1.7), ((43., -31, 67), 3.1), ((-83., -47, 19), .6))) / 2.4          # tufts of a hand's width, longer and shorter
    long *= 1 + .42 * on(v['tuft']) * np.clip(lumps, -.35, 1)          # tufts stand out; no holes between them
    gap = np.clip(.30 * long, .0065, .030) * (1 - .45 * on(v['body']) if 'body' in v else 1) * (1 - .38 * on(v['cheek']))          # on the body many small locks
    per = np.bincount(pick, minlength=len(F)) / np.maximum(area, 1e-9)
    lead = np.flatnonzero(rng.random(number) < 1 / np.maximum(per[pick] * gap ** 2, 1.))
    mine = lead_of(R, lead)
    mine[lead] = lead
    wave = np.sin(R @ np.array([[31., 17, 23], [19, 37, -13], [-29, 11, 41]]).T) @ np.array([[.5, .3, .2], [.2, .5, .3], [.3, .2, .5]])
    noise = rng.normal(size=(number, 3))
    t = unit(on(v['way']))
    t = unit(t + (.05 + .09 * on(v['face']) + .16 * on(v['tuft']) * on(v['face']))[:, None] * wave + .13 * noise + .05 * noise[mine])
    t = unit(t - n * (t * n).sum(1, keepdims=True))
    wide = np.minimum((.00070 + .0065 * long) * rng.uniform(.75, 1.25, number) * on(v['wide']), .0013)
    return dict(root=R, n=n, d=t, long=long, wide=wide, lift=on(v['lift']) * rng.uniform(.8, 1.25, number), lock=on(v['lock']) * rng.uniform(.5, 1.25, number), lead=mine,
                phase=rng.uniform(0, 6.283, number)[mine], stiff=np.ones(number), jaw=v['jaw'][near].astype(int), colour=GREY * rng.uniform(.93, 1.07, (number, 1)), ear=np.full((number, 3), np.nan))


def on_ears(c, rng):
    """Short on the back, long soft hair from the inner edge out and up across the opening, a little deeper in the cup; both ears."""
    e = c.ear
    surf, thick, X, Z, S = e['surf'], e['thick'], e['X'], e['Z'], e['S']
    out = []
    for side in (1, -1):
        rows = []

        def lay(number, v, a, inner, long, way, lift, lock, wide=1.0, gap=.012):
            p, nb = surf(v, a)
            nn = -nb if inner else nb
            R = p + nn * (thick(v, a)[:, None] / 2 * .9)
            d = way(number, v, a) if callable(way) else np.tile(way, (number, 1))
            d = unit(d + .17 * rng.normal(size=(number, 3)))
            d = unit(d - nn * np.minimum((d * nn).sum(1, keepdims=True), 0))          # never into the ear
            lead = np.flatnonzero(rng.random(number) < min(1., 40. / number * 8))
            mine = lead_of(R, lead, gap)
            mine[lead] = lead
            ln = long * rng.uniform(.70, 1.22, number)
            rows.append(dict(root=R, n=nn, d=d, long=ln, wide=np.minimum(.00075 + .0075 * ln, .0013) * wide, lift=np.full(number, lift), lock=np.full(number, lock) * rng.uniform(.5, 1.2, number), lead=mine, ear=np.stack([np.full(number, float(inner)), v, a], 1)))

        def pick(number, v0, v1, a0, a1, power=1.0):
            return v0 + (v1 - v0) * rng.random(number) ** power, rng.uniform(a0, a1, number)

        def tousle(v, a, much):          # neighbours alike, places not: long and short tufts
            w_ = np.sin(v * 41 + a * 9) + np.sin(v * 67 - a * 17 + 1.3) + np.sin(v * 23 + a * 29 + 2.1)
            return 1 + much * np.clip(w_ / 2.2, -.40, 1)          # tufts, but no holes

        v, a = pick(115000, .0, .995, -1, 1, 1.1)          # the back: short, towards the tip
        lay(115000, v, a, False, (.021 + .020 * ramp(.50 - v, 0, .5)) * rng.uniform(.78, 1.10, 115000), X, .30, .035)
        v, a = pick(9000, -.06, .40, -1, 1)          # low on the back: the head's own fur climbs up it
        lay(9000, v, a, False, .026 + .034 * ramp(.36 - v, 0, .34), unit(X - Z * .10), .40, .16, 1.0, .018)

        v, a = pick(9000, -.08, .30, .30, 1.0, 1.2)          # the foot of the outer edge is lost in fur that climbs up and falls forward over it
        lay(9000, v, a, False, (.034 + .044 * ramp(.30 - v, 0, .26)) * tousle(v, a, .35) * rng.uniform(.6, 1.15, 9000), unit(X * .62 + S * .30 + Z * .42), .46, .24, 1.0, .018)
        v, a = pick(5000, -.08, .22, .45, 1.0, 1.2)
        lay(5000, v, a, True, (.030 + .040 * ramp(.24 - v, 0, .22)) * tousle(v, a, .35) * rng.uniform(.6, 1.15, 5000), unit(X * .60 + Z * .75 - S * .10), .50, .24, 1.0, .018)
        fine = np.linspace(-.08, 1., 600)

        def rim(number, side_):          # evenly along the rim's real length: near the round tip it runs across the ear
            p_ = surf(fine, np.full(600, side_))[0]
            run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p_, axis=0), axis=1))]
            return np.interp(rng.random(number) * run[-1], run, fine)

        def edge(number, v, a):          # straight out over the edge, up towards the tip
            s_ = np.sign(a)
            o_ = unit(surf(v, s_)[0] - surf(v, s_ * .9)[0])
            t_ = ramp(v, .86, 1.0)[:, None]
            return unit(o_ * (.8 - .45 * t_) + X * (.75 + .5 * t_))

        for s_, more in ((1.0, .004), (-1.0, .020)):          # over the edges, from both faces: no bare rim
            for inner in (False, True):
                v = rim(8000, s_)
                a = s_ * rng.uniform(.93, 1.0, 8000)
                lay(8000, v, a, inner, (.021 + (.014 + more) * ramp(.62 - v, 0, .5)) * tousle(v, a, .22), edge, .34, .10, .9, .008)
            v = rim(11000, s_)          # out of the rim itself
            a = np.full(11000, s_)
            p, nb = surf(v, a)
            ln = (.018 + more * .5) * rng.uniform(.6, 1.25, 11000)
            d_ = edge(11000, v, a)
            rows.append(dict(root=p + nb * (thick(v, a) * rng.uniform(-.5, .5, 11000))[:, None], n=d_, d=unit(d_ + .20 * rng.normal(size=(11000, 3))), long=ln, wide=np.full(11000, .0009),
                             lift=np.full(11000, .45), lock=np.zeros(11000), lead=np.arange(11000), ear=np.stack([np.full(11000, .5), v, a], 1)))
        deep = lambda n_, w_, p_: w_ * rng.random(n_) ** p_          # noqa: E731  most at the edge, ever fewer inwards
        v, _ = pick(26000, -.06, .97, 0, 1, 1.35)          # the long hair of the inner edge: up, across and out of the opening, no two tufts alike
        a = -1 + deep(26000, .95, 1.55)
        lay(26000, v, a, True, (.028 + .150 * ramp(.92 - v, 0, .80)) * tousle(v, a, .45) * rng.uniform(.35, 1.15, 26000), unit(S * .24 + X * .95 + Z * .62), .42, .30, .9, .020)
        v, _ = pick(13000, -.04, .97, 0, 1, 1.35)          # a shorter fringe from the outer edge inwards
        a = 1 - deep(13000, .60, 1.5)
        lay(13000, v, a, True, (.022 + .070 * ramp(.85 - v, 0, .7)) * tousle(v, a, .40) * rng.uniform(.4, 1.15, 13000), unit(-S * .30 + X * .90 + Z * .50), .36, .26, .9, .018)
        v, a = pick(20000, -.04, .72, -.85, .85, 1.7)          # a cloud from the floor of the funnel, spilling out
        lay(20000, v, a, True, (.030 + .130 * ramp(.62 - v, 0, .6)) * tousle(v, a, .20) * rng.uniform(.4, 1.15, 20000), unit(X * .80 + S * .08 + Z * .70), .46, .20, .9, .022)
        v, a = np.ones(700), rng.uniform(-1, 1, 700)          # closes the tip
        lay(700, v, a, False, .018, X, .5, .0, .9, .008)
        v, a = pick(95000, .0, .998, -1, 1)          # the cup: a fine down
        lay(95000, v, a, True, .023, X, .30, .02, .9, .010)
        v, a = pick(2200, -.10, .12, -1, 1)          # the foot, both faces
        lay(1100, v[:1100], a[:1100], False, .045, X, .30, .3)
        lay(1100, v[1100:], a[1100:], True, .040, X, .25, .3)
        start = 0
        for r in rows:
            r['lead'] = r['lead'] + start
            start += len(r['long'])
        t = {k: np.concatenate([r[k] for r in rows]) for k in rows[0]}
        if side < 0:
            for k in ('root', 'n', 'd'):
                t[k] = t[k] * (-1, 1, 1)
        out.append(t)
    out[1]['lead'] = out[1]['lead'] + len(out[0]['long'])
    t = {k: np.concatenate([o[k] for o in out]) for k in out[0]}
    n = len(t['long'])
    t.update(phase=rng.uniform(0, 6.283, n), stiff=np.full(n, .4), jaw=np.zeros(n, int), colour=GREY * rng.uniform(.93, 1.07, (n, 1)))
    return t


def whiskers(c, P, F, rng):
    """Long stiff hairs out of the pits of the pads and a few over the eyes."""
    h = H2.headco(c, P)
    N, _ = normals(P, F)

    def surface(z, y, side):
        m = np.flatnonzero((h[:, 0] * side > .01) & (np.abs(h[:, 2] - z) < .010) & (np.abs(h[:, 1] - y) < .010))
        return m[np.argmax(h[m, 0] * side)] if len(m) else None

    R, D_, L = [], [], []
    for side in (1, -1):
        for i, (z, y) in enumerate(H2.PITS):
            k = surface(z, y, side)
            if k is None:
                continue
            R.append(P[k])
            back = (.82 - z) * 3.0
            D_.append(unit(np.array([side * .88, 0, 0]) + c.hy * (-.20 - 3.0 * (y + .03) * -1) + c.hz * (-.30 - back * .4) + rng.normal(0, .09, 3)))
            L.append((.105 + .085 * ramp(.86 - z, 0, .10)) * rng.uniform(.7, 1.15))
    n = len(R)
    R, D_, L = np.array(R), np.array(D_), np.array(L)
    return dict(root=R, n=D_.copy(), d=D_, long=L, wide=np.full(n, .0015), lift=np.full(n, .05), lock=np.zeros(n), lead=np.arange(n), phase=rng.uniform(0, 6.28, n), stiff=np.full(n, .12), jaw=np.zeros(n, int),
                colour=np.tile((.62, .60, .56), (n, 1)), ear=np.full((n, 3), np.nan))


def strands(c, P, F, D, number=230000, seed=3, places=None):
    rng = np.random.default_rng(seed)
    tables = [on_skin(c, P, F, D, number, rng, places), on_ears(c, rng), whiskers(c, P, F, rng)]
    start = 0
    for t in tables:
        t['lead'] = t['lead'] + start
        start += len(t['long'])
    q = {k: np.concatenate([t[k] for t in tables]) for k in tables[0]}
    n_all = {n: len(t['long']) for n, t in zip(('skin', 'ears', 'whiskers'), tables)}
    print('hair', n_all, 'mean length', round(float(q['long'].mean()), 4), 'longest', round(float(q['long'].max()), 3))
    return q


def lie(q, jaw=None):
    """The strands as lines: X [hair, 5, 3], radius [hair, 5]. jaw: the lower jaw's move (4x4) when the mouth is open."""
    n = len(q['long'])
    z = {'fur.' + k: v for k, v in q.items() if k not in ('jaw', 'ear')}
    z['fur.J'], z['fur.W'] = q['jaw'][:, None], np.ones((n, 1))
    f = fur.Fur(z)
    B = np.stack([np.eye(4)[:3], np.eye(4)[:3] if jaw is None else jaw[:3]])
    X, nn = f.at(B)
    X += nn[:, None] * .0027          # fur.py sinks a root 3 mm: the face's short hair would stay under the skin
    return X, f.widths().astype('f4')
