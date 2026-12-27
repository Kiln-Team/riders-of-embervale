# SPDX-License-Identifier: MIT
"""eye.py: the lids, made new: a thick wrinkled fold that cuts the ball off almost straight, a loose creased one below, the wet edge between lid and ball.
f: degrees round the lids' line (0 straight out, 90 up), l: degrees along it (+ towards the nose)."""
import numpy as np
from net import A, Cells, bell, ease, noise, normals, seeds, unit
from skin import BALL, EYE, LONG

CORNER, L0, L1 = -9., -24., 78.
SHUTS = 39. / 58.          # the upper lid starts lower than ART's, so it turns less until it is shut


def upper(l):
    u = np.clip((np.asarray(l, float) - L0) / (L1 - L0), 0, 1)
    return CORNER + 31. * (np.sin(np.pi * u ** .92) ** .50) * (1.04 - .20 * u)


def lower(l):
    u = np.clip((np.asarray(l, float) - L0) / (L1 - L0), 0, 1)
    return CORNER - 23. * np.sin(np.pi * u) ** .80


def share(l):
    """How far a place goes with its lid: 0 at the corners, 1 in the middle."""
    u = np.clip((np.asarray(l, float) - L0) / (L1 - L0), 0, 1)
    return np.sin(np.pi * u) ** .62


def at(r, f, l, side):
    f, l = np.radians(f), np.radians(l); up = np.cross(LONG, A(1., 0, 0)); out = np.cross(up, LONG)
    d = (np.cos(f) * np.cos(l))[..., None] * out + (np.sin(f) * np.cos(l))[..., None] * up + np.sin(l)[..., None] * LONG
    return (EYE + d * r[..., None]) * [side, 1, 1]


def lid(side, top, n=110, m=46):
    """One lid: from inside the ball's edge round the thick margin and back under the skin."""
    l = np.linspace(L0 - 13, L1 + 11, n); edge = upper(l) if top else lower(l); k = 1 if top else -1
    thick, B = (.0076 if top else .0050), BALL
    q = np.linspace(0, 1, m); round_ = 9                                                               # the first rows go round the margin, the others back over the ball
    T = np.where(np.arange(m) < round_, 0, (np.maximum(np.arange(m) - round_ + 1, 0) / (m - round_)) ** 1.55 * (128 if top else 92))
    w = np.pi * np.clip(np.arange(m) / (round_ - 1), 0, 1)
    r0 = B * 1.010 + thick * (.5 - .5 * np.cos(w)); f0 = -np.sin(w) * np.degrees(thick * .5 / B) * .9
    f0 = f0 + 6. * (np.arange(m) == 0)
    back = ease(T, 12, 44)
    R = np.repeat(r0[None], n, 0) - thick * .45 * back; Fq = edge[:, None] + k * (T + f0)[None]; Lq = np.repeat(l[:, None], m, 1)
    X = at(R, Fq, Lq, side); P = X.reshape(-1, 3); t, ll = np.tile(T, n), np.repeat(l, m); outer = np.tile(ease(np.arange(m), 4, 8), n)
    D = unit(P - EYE * [side, 1, 1]); wob = 1.7 * noise(P, .020, 40 + top) + .8 * noise(P, .008, 42 + top)
    if top:
        fold = sum(c * bell(t + wob * (1 + g * .05) - g, .95 + .035 * g) for g, c in ((4.6, .75), (9.0, 1.), (14.5, 1.), (21., .8), (29., .5)))
        d = .0022 * bell(t - 3, 4.) - .0027 * fold + .0010 * noise(P, .016, 44)
    else:
        fold = sum(c * bell(t + wob * 1.3 - g, .9 + .03 * g) for g, c in ((5., .7), (9.5, 1.), (15., .9), (22., .6))) + .55 * bell(noise(np.stack([ll / 9, t / 40, 0 * t], 1) * .02, .012, 45), .20) * ease(t, 1, 5)
        d = .0034 * bell(t - 9, 8.) - .0021 * fold + .0008 * noise(P, .012, 46)
    S = P[seeds(P, np.full(len(P), .0052), 41)]; c = Cells(P, S, .0055); grain = np.clip(c.edge / .0016, 0, 1)
    P = P + D * (outer * (d + .0009 * (grain - .6)))[:, None]
    i, j = (x.ravel() for x in np.meshgrid(np.arange(n - 1), np.arange(m - 1), indexing='ij')); a = i * m + j
    F = np.concatenate([np.stack([a, a + 1, a + m + 1], 1), np.stack([a, a + m + 1, a + m], 1)])
    f = P[F]; nn = np.cross(f[:, 1] - f[:, 0], f[:, 2] - f[:, 0]); mid = np.tile(np.arange(m), n)[F[:, 0]] > round_
    if (nn[mid] * D[F[mid, 0]]).sum() < 0:
        F = F[:, ::-1]
    return P, F, share(ll), dict(far=t, fold=outer * np.clip(fold, 0, 1), grain=np.where(outer > .5, grain, 1.), outer=outer, up=np.full(len(P), float(top)))


def rim(side, top, n=90, m=8):
    """The wet edge: a thin uneven line of flesh and water between lid and ball."""
    l = np.linspace(L0 - 1, L1 + 1, n); edge = (upper(l) if top else lower(l)) + (1.8 if top else -.6) * 1.; r_ = (.0011 if top else .0019) * (1 + .3 * noise(np.stack([l / 40, 0 * l, 0 * l], 1), .3, 50 + top)) * np.sin(np.pi * np.linspace(.04, .96, n)) ** .4
    c = at(np.full(n, BALL * 1.004 + .0010), edge, l, side); t = unit(np.gradient(c, axis=0)); o = unit(c - EYE * [side, 1, 1]); s = np.cross(t, o); a = 2 * np.pi * np.arange(m) / m
    P = (c[:, None] + r_[:, None, None] * (np.cos(a)[None, :, None] * o[:, None] + np.sin(a)[None, :, None] * s[:, None])).reshape(-1, 3)
    i, j = (x.ravel() for x in np.meshgrid(np.arange(n - 1), np.arange(m), indexing='ij')); k = (j + 1) % m
    F = np.concatenate([np.stack([i * m + j, i * m + k, (i + 1) * m + k], 1), np.stack([i * m + j, (i + 1) * m + k, (i + 1) * m + j], 1)])
    f = P[F]
    if (np.cross(f[:, 1] - f[:, 0], f[:, 2] - f[:, 0]) * (f.mean(1) - np.repeat(c, m, 0)[F[:, 0]])).sum() < 0:
        F = F[:, ::-1]
    return P, F, np.repeat(share(l), m), np.repeat(np.linspace(0, 1, n), m)


def both(names):
    out = {}
    for part in ('lid', 'rim'):
        Ps, Fs, Js, Ws, more, n = [], [], [], [], [], 0
        for side, s in ((1, 'L'), (-1, 'R')):
            for top, k in ((True, 'up'), (False, 'low')):
                P, F, g, x = (lid if part == 'lid' else rim)(side, top); x = x if isinstance(x, dict) else {'long': x, 'up': np.full(len(P), float(top))}
                Js.append(np.tile([names.index('head'), names.index(f'lid_{k}_half_{s}'), names.index(f'lid_{k}_{s}'), 0], (len(P), 1)))
                Ws.append(np.stack([np.clip(1 - 2 * g, 0, 1), np.where(g < .5, 2 * g, 2 - 2 * g), np.clip(2 * g - 1, 0, 1), 0 * g], 1)); Ps.append(P), Fs.append(F + n), more.append(x); n += len(P)
        out.update({f'{part}.P': np.concatenate(Ps).astype('f4'), f'{part}.F': np.concatenate(Fs).astype('i4'), f'{part}.J': np.concatenate(Js).astype('i2'), f'{part}.W': np.concatenate(Ws).astype('f4'), **{f'{part}.{k}': np.concatenate([x[k] for x in more]).astype('f4') for k in more[0]}})
    return out
