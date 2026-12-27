# SPDX-License-Identifier: MIT
"""grow.py: the whole animal out of skin.py's parts.   grow.py <out.npz> [--from Z] [--quick]"""
import argparse, os, sys, time
import numpy as np
from skin import *
from net import _near
from skin import BALL, EYE, SMALL
import eye, skin

OLD = 'out/mounts/film/croc.npz'


def skin_file(n):
    return 'out/mounts/croc2/work/' + n


def arc(T, u, v):
    us, vs = np.unique(np.concatenate([np.arange(-4.41, 1.6, .06), np.arange(1.6, 3.34, .025)])), np.linspace(0, 1, 61)
    U, W = (x.ravel() for x in np.meshgrid(us, vs, indexing='ij'))
    X = T(U, W).reshape(len(us), len(vs), 3)
    s = np.concatenate([np.zeros((len(us), 1)), np.cumsum(np.linalg.norm(np.diff(X, axis=1), axis=2), 1)], 1)
    i = np.clip(np.searchsorted(us, u, 'right') - 1, 0, len(us) - 2); f = np.clip((u - us[i]) / (us[i + 1] - us[i]), 0, 1)
    b = np.abs(v) * 60; j = np.clip(b.astype(int), 0, 59); g = b - j
    return ((s[i, j] * (1 - f) + s[i + 1, j] * f) * (1 - g) + (s[i, j + 1] * (1 - f) + s[i + 1, j + 1] * f) * g) * np.sign(v)


def socket(P, N):
    """The skin is laid round the ball: a hard brow above, a pad below, and inside the slit it goes in behind the ball."""
    o, r, f, l = opening(P)
    c = EYE * np.stack([np.where(P[:, 0] >= 0, 1., -1.), np.ones(len(P)), np.ones(len(P))], 1)
    d = (P - c) / np.maximum(r, 1e-6)[:, None]
    above = ease(f, 25, 70) * (1 - ease(f, 150, 175))
    above = ease(f, 3, 28); hang = above * (1 - ease(l, 4, 42))          # towards the nose the brow runs out
    rim = BALL + .0085 + .0030 * above + .0075 * hang
    w = .006
    soft = rim + w * np.logaddexp(0, (r - rim) / w)                       # never nearer than the rim
    out = rim + (soft - rim) * ease(o, 1.0, 1.85 - .30 * above - .28 * above * ease(l, 30, 62)) + (.0030 + .0125 * hang) * bell(o - 1.22 - .10 * above, .16 + .12 * above)
    to = np.where(o < 1, BALL * .80 + (rim - BALL * .80) * ease(o, .86 - .10 * above, 1.0) ** .5, out)
    to = np.where(o < 2.6, to + (r - to) * ease(r, .115, .18), np.maximum(soft, r))
    return c + d * to[:, None], o, f, l


def relief(P, N, u, a, s, L, quick):
    """All that has grown on the skin, as a lift along N, and what the paint wants to know about it."""
    n = len(P); at, r = {}, np.random.default_rng(3)
    W = P + np.stack([noise(P, .030, 60 + k) for k in range(3)], 1) * .0055 + np.stack([noise(P, .011, 70 + k) for k in range(3)], 1) * .0016
    wob = noise(P, .10, 1) * .05
    table = ease(u + wob, 1.87, 1.92) * (1 - ease(a + 2 * wob, 1.08, 1.28))
    snout = ease(u + wob + .10 * np.clip(2.2 - a, -1, 1.2), 2.30, 2.44) * (1 - ease(a, 3.02, 3.1))
    bone = np.clip(np.maximum(table, snout), 0, 1)
    jaw = ease(u + wob, 2.05, 2.35) * ease(a, 3.05, 3.12) * (1 - ease(a, 5.2, 5.8))
    lipband = ease(a, 2.12, 2.5) * (1 - ease(a, 3.02, 3.1)) * ease(u + wob, 2.02, 2.3)
    plate, keel, on, which = lay(u, s, L, P)
    scales = np.clip(1 - np.maximum(bone, jaw), 0, 1)
    # 1 small and large scales, each its own height
    R = np.interp(u, [-4.4, -3, -1.6, .8, 1.3, 1.65, 1.9, 2.4], [.050, .056, .046, .042, .036, .030, .0235, .0205])
    R = R * (1 - .42 * ((u < 1.75) & (np.abs(s) < .42) & (u > -1.7))) * (1 + .35 * ease(a, 4.4, 5.2))
    R = R * np.interp(np.abs(s), [.0, .2, .5], [1., 1., 1.12])
    R = R * (1 + ease(u, 1.86, 1.96) * (ease(a, 1.3, 1.6) * (1 - ease(a, 2.45, 2.8)) * (.95 * ease(noise(P, .09, 140), -.3, .6) - .15)))
    S = P[seeds(W, np.where(scales > .02, R, 0), 4)]
    c = Cells(W, S, R.max() * 1.02); rr = R
    e = np.clip(c.edge / (.30 * rr), 0, 1); id_ = c.id
    tall, tint = r.uniform(.55, 1.25, len(S))[id_], r.random(len(S))[id_]
    lean = (c.off * unit(r.normal(size=(len(S), 3)))[id_]).sum(1) / rr
    h = .150 * rr * tall * (1 - (1 - e) ** 2.2) * (1 + .5 * lean) + .05 * rr * np.clip(1 - (c.d / (.55 * rr)) ** 2, 0, 1)
    h = np.where(c.on, h, 0)
    d = scales * (1 - on) * (h - .10 * rr) * np.interp(u, [1.6, 2.0], [1., .82])
    gap = scales * (1 - on) * (1 - ease(e, .05, .75))
    # 2 bone skin: low knobs that have grown into one another, pits, wrinkles that run round the forms; nowhere a net
    b = np.flatnonzero(bone > .02); at['pit'] = np.zeros(n); at['worm'] = np.zeros(n)
    if len(b):
        Q, A_ = P[b], bone[b] * (1 - .55 * lipband[b])
        lumps = .0044 * noise(Q, .060, 11) + .0016 * noise(Q, .022, 12)
        Wk = Q + np.stack([noise(Q, .026, 110 + k) for k in range(3)], 1) * .009 + np.stack([noise(Q, .009, 120 + k) for k in range(3)], 1) * .0022
        gap_ = np.linalg.norm(np.stack([np.abs(Q[:, 0]), Q[:, 1], Q[:, 2]], 1) - EYE, axis=1)
        big = ease(gap_ + .03 * noise(Q, .08, 134), .085, .17) * (1 - ease(a[b] + .25 * noise(Q, .07, 135), 1.95, 2.45)) * ease(noise(Q, .085, 130), -.75, .45)
        Rk = .0165 + .0400 * big; Sk = Wk[seeds(Wk, Rk, 131)]; ck = Cells(Wk, Sk, Rk.max() * 1.03)
        amp = r.uniform(.25, 1.25, len(Sk)); knob = amp[ck.id] * (1 - np.exp(-(ck.edge / .0042) ** 1.5))
        flow = Q * [1., 1., .55] + np.stack([noise(Q, .050, 80 + k) for k in range(3)], 1) * .020
        few = ease(noise(Q, .10, 15), -.25, .45)
        worm = bell(noise(flow, .021, 13), .15) * (.10 + .90 * few)
        S2 = Q[seeds(Q, np.full(len(b), .0185), 6)]; c2 = Cells(Q, S2, .0190)
        deep = (np.clip(r.random(len(S2)) * 1.9 - .95, 0, 1) * (.4 + .6 * ease(noise(S2, .08, 16), -.3, .4)))[c2.id]; wide = r.uniform(.0036, .0088, len(S2))[c2.id]
        pit = deep * np.exp(-(c2.d / wide) ** 2.4)
        seam = bell(ck.edge, .0028) * ease(noise(Q, .06, 17), -.25, .30)
        smooth_ = 1 - .70 * bell(np.hypot(Q[:, 0], (Q[:, 2] - 3.205)), .055)
        d[b] += A_ * (lumps + (.0058 * knob * (.45 + .55 * ease(noise(Q, .13, 132), -.5, .3)) - .0036 * worm - (.0050 + .0045 * big) * pit - .0034 * seam) * smooth_)
        at['pit'][b], at['worm'][b] = A_ * pit, A_ * np.maximum(worm * .8, seam)
    # 3 jaws: cracked into uneven fields, with small dark grains in them
    j = np.maximum(jaw, lipband); q = np.flatnonzero(j > .02); at['grain'] = np.zeros(n); cr = np.zeros(n)
    if len(q):
        Q = P[q]; W3 = Q + np.stack([noise(Q, .030, 100 + k) for k in range(3)], 1) * .010
        S4 = W3[seeds(W3, np.interp(a[q], [2.4, 3.0, 4.2], [.027, .030, .046]), 8)]; c4 = Cells(W3, S4, .049)
        crack = bell(c4.edge, .0029) * (.35 + .65 * ease(noise(Q, .05, 18), -.35, .15))
        swell = (1 - np.exp(-c4.edge / .006)) * .0022
        S5 = Q[seeds(Q, np.full(len(q), .0125), 10)]; c5 = Cells(Q, S5, .0130)
        dot = (r.random(len(S5)) < .42)[c5.id] * np.exp(-(c5.d / .0026) ** 2.5)
        d[q] += j[q] * (swell - .0036 * crack - .0012 * dot + .0012 * noise(Q, .02, 19))
        at['grain'][q], cr[q] = j[q] * dot, j[q] * crack
    # 4 plates: worn horn, furrows from the keel outwards
    p = np.flatnonzero(on > .01)
    d[p] += plate[p] + on[p] * (.0022 * noise(P[p], .030, 20) - .0020 * bell(noise(P[p] * [1, 1, .45], .012, 21), .16) * (1 - .5 * keel[p]) - .0025 * (bell(noise(P[p], .017, 22) - .75, .12)))
    # 5 folds: from the eye to the jaw's corner, on the throat, round the neck
    x, z = np.abs(P[:, 0]), P[:, 2]
    line = (z - 2.12) * .75 + (P[:, 1] - .93) * 1.0 + .010 * noise(P, .07, 23)
    m = bell(z - 2.12, .13) * ease(a, 1.75, 2.0) * (1 - ease(a, 2.75, 2.98))
    d -= .0050 * m * sum(bell(line - k, .0052) for k in (-.075, -.038, .004, .040))
    neck = bell(z - 1.80, .055) * ease(a, .9, 1.4) * ease(noise(P, .16, 25), -.4, .3); d -= .005 * neck * sum(bell(z - k + .030 * noise(P, .15, 24) + .006 * noise(P, .03, 26), .008) for k in (1.76, 1.83))
    at.update(bone=bone, jaw=j, crack=np.maximum(cr, gap), plate=on, keel=keel * on, tint=np.where(on > .3, r.random(len(L) + 1)[which], tint), scale=scales * (1 - on), lipband=lipband)
    return d, at


def rimward(P, o):
    """About how far a place of the skin is from the slit's edge, metres."""
    _, r, f, _ = opening(P)
    return np.hypot(np.maximum(r - BALL - .0085 - .0105 * ease(f, 3, 28), 0), np.maximum(o - 1, 0) * .080)


def eyefolds(P, o, f, l, g):
    """Wrinkles round the slit, close together below, bony knobs above."""
    above = ease(f, 4, 30) * (1 - ease(f, 140, 170))
    wob = .0042 * noise(P, .030, 30) + .0016 * noise(P, .011, 33)
    ring = sum(k * bell(g + wob * (1 + 14 * c) - c, .0024 + .02 * c) for c, k in ((.0085, 1.), (.0185, 1.), (.031, .85), (.046, .6)))
    ray = bell(noise(np.stack([f / 14, l / 60, 0 * f], 1) * .02, .012, 31), .22) * ease(g, .002, .008)
    near = (1 - ease(g, .050, .075)) * (f > -200)
    return near * (-.0036 * ring * (1 - .7 * above) - .0016 * ray * (1 - above) + above * .0030 * noise(P, .020, 32))


def groove(P, u, a, hang):
    """The shut mouth: under the lip's edge the skin goes in, the lower jaw comes out of the dark a little further in; the big upper teeth lie in hollows of it."""
    far = ease(u, 1.985, 2.06) * (1 - ease(u, 3.326, 3.338) * .6)
    t = a - 3.
    back = ease(u, 2.10, 2.55); into = far * (.010 + .014 * back) * np.exp(-((t - .035) / (.020 + .010 * back)) ** 2) * (t > -.01)
    inside = far * .0125 * ease(t, .015, .05) * (1 - ease(t, .55, 1.7))
    for z, w, l in skin.TEETH_UP:
        inside = inside + .010 * w * bell(u - z, .0125 * w * .95 + .001) * ease(t, .015, .05) * (1 - ease(t, 8 * l, 8 * l + .28))
    mid = np.stack([0 * u, P[:, 1], np.minimum(P[:, 2], 3.16)], 1); w = P - mid; w[:, 1] = 0
    k = into + inside
    Q = P - unit(w) * np.minimum(k, .6 * np.linalg.norm(w, axis=1))[:, None]
    Q[:, 1] -= hang * far + far * .003 * bell(t, .05)
    return Q


def cone(root, way, bend, length, wide, n=14, m=11, curl=.16):
    """A tooth: round, a little flat, with two cutting edges, bent inwards."""
    k = np.linspace(0, 1, m); t = 2 * np.pi * np.arange(n) / n
    way = unit(way); side = unit(np.cross(way, bend)); bend = unit(np.cross(side, way))
    mid = root + way * (k * length)[:, None] + bend * (curl * length * k ** 2)[:, None]
    r = wide * np.sqrt(np.clip(1 - k ** 1.7, 0, 1)) * (1 - .12 * k); r[-1] = wide * .05
    e = 1 + .10 * np.abs(np.cos(t)) ** 6
    X = mid[:, None] + (r[:, None] * np.cos(t) * e)[..., None] * side + (r[:, None] * np.sin(t) * .86)[..., None] * bend
    X = np.concatenate([X.reshape(-1, 3), mid[-1:] + way * wide * .06])
    a, b = (x.ravel() for x in np.meshgrid(np.arange(m - 1), np.arange(n), indexing='ij')); c = (b + 1) % n
    F = [np.stack([a * n + b, a * n + c, (a + 1) * n + c], 1), np.stack([a * n + b, (a + 1) * n + c, (a + 1) * n + b], 1)]
    o = (m - 1) * n; b = np.arange(n); F.append(np.stack([o + b, o + (b + 1) % n, 0 * b + m * n], 1))
    return X, np.concatenate(F), np.append(np.repeat(k, n), 1.)


def teeth(T):
    r, Ps, Fs, ls, n = np.random.default_rng(12), [], [], [], 0
    for up, row in ((1, skin.TEETH_UP), (0, skin.TEETH_LOW)):
        for z, w, l in row:
            for s in (1, -1):
                z_ = z + r.normal(0, .003); v = s * (3.0 if up else 3.10 if w < .9 else 3.55) / 6
                p, q = T(A(z_), A(v))[0], T(A(z_ + .01), A(v))[0]; along = unit(q - p); out = unit(np.cross(along, A(0, 1, 0)) * (1 if np.dot(np.cross(along, A(0, 1, 0)), p * [1, 0, 1] - A(0, 0, min(z_, 3.16))) > 0 else -1))
                big = .0125 * w * r.uniform(.93, 1.07); L_ = l * r.uniform(.88, 1.1)
                if up:
                    root = p - out * (.002 + .60 * big + .010) + A(0, .016, 0); X, F, k = cone(root, A(0, -1, 0) + .62 * out + .05 * r.normal() * along, -out, L_ + .018, big, curl=.40)
                else:
                    hi = w > .9; root = p - out * (.027 if hi else .030) - A(0, .014, 0); X, F, k = cone(root, A(0, 1, 0) + (.34 if hi else .03) * out + .05 * r.normal() * along, -out, L_ + .014, big)
                Ps.append(X), Fs.append(F + n), ls.append(k); n += len(X)
    return np.concatenate(Ps), np.concatenate(Fs), np.concatenate(ls)


def bony(q, z, y):
    """The joints of the long chain, each for its own stretch, blended over the joints between them."""
    names = [str(x) for x in q['names']]; H, T_ = q['head'], q['tip']
    chain = [f'tail_{i:03d}' for i in range(16, 0, -1)] + ['pelvis'] + [f'spine_{i:03d}' for i in range(1, 7)] + [f'neck_{i:03d}' for i in range(1, 5)] + ['head']
    chain = [c for c in chain if c in names]
    ends = np.array([(T_[names.index(c)][2] + H[names.index(c)][2]) / 2 for c in chain]); o = np.argsort(ends); chain = [chain[i] for i in o]; ends = ends[o]
    cut = (ends[1:] + ends[:-1]) / 2
    cut[-1] = 1.70
    g = np.minimum(np.gradient(ends)[1:], .20); g[-1] = .17
    W = np.ones((len(z), len(chain)))
    for i, (c, k) in enumerate(zip(cut, g)):
        t = ease(z, c - .55 * k, c + .55 * k); W[:, i + 1:] *= t[:, None]; W[:, :i + 1] *= (1 - t)[:, None]
    return four(W, np.array([names.index(c) for c in chain])), chain, cut


def four(W, idx):
    o = np.argsort(-W, 1)[:, :4]; w = np.take_along_axis(W, o, 1); return idx[o].astype('i2'), (w / w.sum(1, keepdims=True)).astype('f4')


def halve(P, F, W, size):
    """A net made finer, its joints' shares with it. W: a column for every joint."""
    n = P.shape[1]; X = np.concatenate([P, W], 1)
    X, _, F = refine(lambda U, V: U[:, :3], X, np.zeros(len(X)), F, size, 5)
    return X[:, :n], F, X[:, n:]


def shares(q, part, k):
    W = np.zeros((k.sum(), len(q['names']))); J, w = q[part + '.J'][k], q[part + '.W'][k]
    for c in range(J.shape[1]):
        np.add.at(W, (np.arange(len(J)), J[:, c]), w[:, c])
    return W


def legs(q):
    """The legs stay under the water: ART's own, only with scales on them."""
    names = [str(x) for x in q['names']]; own = [i for i, n in enumerate(names) if n[:-2] in ('shoulder', 'upper_arm', 'forearm', 'forefoot', 'f_toe', 'pelvis_hip', 'thigh', 'lower_leg', 'hind_foot', 'r_toe')]
    P, F = q['clay.P'].astype(float), q['clay.F'].astype(int); W = shares(q, 'clay', np.ones(len(P), bool))
    k = W[:, own].sum(1) > .02; F = F[k[F].all(1)]; i, F = np.unique(F, return_inverse=True); F = F.reshape(-1, 3); P, W = P[i], W[i]
    P = calm(P, edges(F), 2); P, F, W = halve(P, F, W, lambda U, V, m: np.full(len(U), .0125))
    e, c = np.unique(np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0, return_counts=True); rim = np.unique(e[c == 1])          # its open edge goes deep into the trunk
    far = np.minimum(_near('three', .20, P=P, S=P[rim])[1].reshape(-1, 3)[:, 0], .3); N = unit(calm(normals(P, F), edges(F), 6)); P = P - N * (.115 * (1 - ease(far, .0, .17)))[:, None]
    N, R = unit(calm(normals(P, F), edges(F), 2)), np.interp(P[:, 1], [.05, .5, .9], [.026, .038, .040]); S = P[seeds(P, R, 50)]; c = Cells(P, S, .047)
    e = np.clip(c.edge / (.30 * R), 0, 1); r = np.random.default_rng(51)
    P = P + N * (.17 * R * r.uniform(.6, 1.2, len(S))[c.id] * (1 - (1 - e) ** 2.2))[:, None]
    J, w = four(W, np.arange(W.shape[1]))
    return P, F, J, w, 1 - ease(e, .05, .75), r.random(len(S))[c.id]


def less(R, k):
    """Turns made smaller by k about their own line."""
    v = np.stack([R[:, 2, 1] - R[:, 1, 2], R[:, 0, 2] - R[:, 2, 0], R[:, 1, 0] - R[:, 0, 1]], 1) / 2; s = np.linalg.norm(v, axis=1); a = np.arctan2(s, (np.trace(R, axis1=1, axis2=2) - 1) / 2) * k; v = v / np.maximum(s, 1e-12)[:, None]
    K = np.zeros_like(R); K[:, 0, 1], K[:, 0, 2], K[:, 1, 0], K[:, 1, 2], K[:, 2, 0], K[:, 2, 1] = -v[:, 2], v[:, 1], v[:, 2], -v[:, 0], -v[:, 1], v[:, 0]
    return np.eye(3) + np.sin(a)[:, None, None] * K + (1 - np.cos(a))[:, None, None] * K @ K


def moved(q, names, mv):
    """The joints of eye and lids turn about the new place; everything else stays as it was."""
    B, H, T_ = q['bones'].astype(float), q['head'].astype(float), q['tip'].astype(float); h = names.index('head'); Rh, th = B[:, h, :, :3], B[:, h, :, 3]
    for j, n in enumerate(names):
        if n.startswith(('eye_', 'lid_')):
            old = H[j].copy(); new = old + mv * [1 if n.endswith('L') else -1, 1, 1]
            R = np.einsum('tji,tjk->tik', Rh, B[:, j, :, :3]); t = np.einsum('tji,tj->ti', Rh, B[:, j, :, 3] - th)          # seen from the head
            deep = t - old + np.einsum('tij,j->ti', R, old)
            if n.startswith('lid_up'):          # the same movement over a shorter way
                R = less(R, eye.SHUTS); B[:, j, :, :3] = Rh @ R
            t = deep + new - np.einsum('tij,j->ti', R, new)
            B[:, j, :, 3] = np.einsum('tij,tj->ti', Rh, t) + th; H[j], T_[j] = new, T_[j] + new - old
    return B.astype(q['bones'].dtype), H.astype(q['head'].dtype), T_.astype(q['tip'].dtype)


def main():
    a_ = argparse.ArgumentParser(); a_.add_argument('out'); a_.add_argument('--start', type=float, default=-9); a_.add_argument('--quick', action='store_true'); a_ = a_.parse_args()
    t0 = time.time(); say = lambda *x: print(f'{time.time() - t0:6.1f}', *x, flush=True)  # noqa: E731
    P, F, U, V, a = build(a_.quick, a_.start, lambda X: socket(X, None)[0]); T = tube(); say('net', len(P), len(F))
    N = normals(P, F); E = edges(F); s = arc(T, U, V)
    d = form(P, N, U, a, 1); l, hang = lips(U, a); P = P + N * (d + l)[:, None]
    P = groove(P, U, a, hang); edge = ease(a, 2.86, 2.95) * (1 - ease(a, 3.10, 3.22)) * ease(U, 1.93, 1.99)
    for _ in range(3):
        P = P + (edge * .75)[:, None] * (calm(P, E, 1, 1.) - P)
    P, o, f, la = socket(P, N)
    front = ease(la, 48, 66) * (1 - ease(la, 125, 150)) * ease(o, 1.04, 1.22) * (1 - ease(o, 2.3, 2.9)) * ease(f, -8, 4)          # towards the nose the brow ends softly, without a beak
    for _ in range(45):
        P = P + front[:, None] * (calm(P, E, 1, 1.) - P)
    front = ease(la, -14, 12) * (1 - ease(la, 60, 80)) * ease(o, 1.03, 1.14) * (1 - ease(o, 1.9, 2.6)) * ease(f, 8, 20)          # and its edge is rounded off on the way there
    for _ in range(16):
        P = P + .8 * front[:, None] * (calm(P, E, 1, 1.) - P)
    N = normals(P, F); say('forms')
    base = calm(N, E, 3); base = unit(base)
    d, at = relief(P, base, U, a, s, plates(), a_.quick); say('relief')
    g = rimward(P, o); hide = np.maximum(ease(o, .985, 1.0), ease(round_eye(P)[0], BALL + .0115, BALL + .016)) * ease(g, .0, .006); quiet = .30 + .70 * ease(g, .008, .030)
    mouth = 1 - ease(a, 2.985, 3.01) * (1 - ease(a, 3.07, 3.13)) * ease(U, 2.0, 2.06)
    soft = calm(d, E, 2, .5); d = np.where(at['bone'] + at['jaw'] > .3, soft, d)
    d = d * hide * quiet * mouth + eyefolds(P, o, f, la, g) * hide
    P = P + base * d[:, None]; N = normals(P, F)
    hollow = np.clip(-(calm(P, E, 3) - P) * -1 @ np.zeros(3), 0, 0) if False else np.einsum('ij,ij->i', calm(P, E, 4) - P, base)
    at['hollow'] = np.clip(hollow / .0022, -1, 1)
    q = np.load(OLD, allow_pickle=True); (J, W), chain, cut = bony(q, P[:, 2], P[:, 1])
    out = {'clay.P': P.astype('f4'), 'clay.F': F.astype('i4'), 'clay.J': J, 'clay.W': W, 'clay.u': U.astype('f4'), 'clay.a': a.astype('f4'), 'clay.s': s.astype('f4'), 'clay.o': np.minimum(o, 9).astype('f4'), **{'clay.' + k: v.astype('f4') for k, v in at.items()}}
    names_ = [str(x) for x in q['names']]
    if a_.start < -1:
        keep = skin_file('legs.npz')
        if not os.path.exists(keep) or os.path.getmtime(keep) < os.path.getmtime(__file__):
            np.savez(keep, *legs(q))
        X, G, J, w, gap, tint = (np.load(keep)[f'arr_{i}'] for i in range(6)); m = len(P)
        for k, v in list(out.items()):
            add = {'clay.P': X, 'clay.F': G + m, 'clay.J': J, 'clay.W': w, 'clay.crack': gap, 'clay.tint': tint, 'clay.a': 4.5 + 0 * gap, 'clay.o': 9 + 0 * gap, 'clay.scale': 1 + 0 * gap, 'clay.u': X[:, 2]}.get(k, 0 * gap)
            out[k] = np.concatenate([v, add.astype(v.dtype)])
        for n in ('P', 'F', 'J', 'W', 'long'):
            out['claw.' + n] = q['claw.' + n]
        import wood; out.update(wood.grow(out, names_, T))
    X, G, k = teeth(T); names = [str(x) for x in q['names']]
    J, w = np.tile([names.index('head'), 0, 0, 0], (len(X), 1)).astype('i2'), np.tile([1., 0, 0, 0], (len(X), 1)).astype('f4')
    if 'claw.P' in out:
        m = len(out['claw.P']); X, G, J, w, t, k = np.concatenate([out['claw.P'], X]), np.concatenate([out['claw.F'], G + m]), np.concatenate([out['claw.J'], J]), np.concatenate([out['claw.W'], w]), np.append(np.zeros(m), np.ones(len(X))), np.append(out['claw.long'], k)
    else:
        t = np.ones(len(X))
    out.update({'claw.P': X.astype('f4'), 'claw.F': G.astype('i4'), 'claw.J': J.astype('i2'), 'claw.W': w.astype('f4'), 'claw.long': k.astype('f4'), 'claw.tooth': t.astype('f4')})
    mv = EYE - A(.247, 1.054, 2.291)
    out.update(eye.both(names))
    for part in ('eye',):
        for n in ('P', 'F', 'J', 'W', 'long'):
            x = q[f'{part}.{n}']
            s_ = np.where(x[:, :1] > 0, 1, -1) * [1, 0, 0] + [0, 1, 1] if n == 'P' else 0; out[f'{part}.{n}'] = (s_ * EYE + (x - s_ * A(.247, 1.054, 2.291)) * SMALL).astype('f4') if n == 'P' else x
    for k in ('bones', 'fps', 'before', 'side', 'eyes', 'way', 'stones.P', 'stones.F', 'names', 'head', 'tip', 'parent', 'seat'):
        out[k] = q[k]
    out['bones'], out['head'], out['tip'] = moved(q, names, mv)
    np.savez(a_.out, **out); say('saved')


if __name__ == '__main__':
    main()
