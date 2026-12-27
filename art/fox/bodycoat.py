# SPDX-License-Identifier: MIT
"""The body's hair: for every place behind the head a length, a way, a lift and a clump, as coat.fields gives them for the head; `fields` joins the two without an edge.
Long at the ruff, breast, belly line, rump and thighs, feathered down the backs of the legs, short on their fronts, tufts between the toes, and a tail that is nearly all hair."""
import numpy as np

import coat
from coat import unit
from head import ramp

A = lambda *v: np.array(v, float)          # noqa: E731


def near(P, line):
    """Nearest place on a line of points -> distance, place along it (0 at the first point, 1 at the second, ...), the line's direction there (smooth)."""
    line = np.asarray(line, float)
    a, d = line[:-1], np.diff(line, axis=0)
    best, at = np.full(len(P), 9.), np.zeros(len(P))
    for i in range(len(d)):
        t = np.clip(((P - a[i]) @ d[i]) / (d[i] @ d[i]), 0, 1)
        r = np.linalg.norm(P - a[i] - t[:, None] * d[i], axis=1)
        m = r < best
        best, at = np.where(m, r, best), np.where(m, i + t, at)
    T = unit(d)
    J = np.vstack([T[:1], unit(T[:-1] + T[1:]), T[-1:]])          # the direction at every point
    i = np.clip(at.astype(int), 0, len(d) - 1)
    f = (at - i)[:, None]
    return best, at, unit(J[i] * (1 - f) + J[i + 1] * f)


def mix(a, b, w):
    return a * (1 - w[:, None]) + b * w[:, None] if a.ndim == 2 else a * (1 - w) + b * w


def lines(c):
    q, r = c.q, c.rig
    fore, hind = np.array(q['fore'], float), np.array(q['hind'], float)
    tail = np.array([r.at(n) for n in r.tail] + [r.tip[r.i(r.tail[-1])]])
    return fore, hind, tail


def body(c, P, N):
    """Every corner -> long, way, lift, lock, dens, wide, tuft, for the body."""
    r = c.rig
    side = np.where(P[:, :1] < 0, -1., 1.) * A(1, 0, 0) + A(0, 1, 1)
    P, N = P * side, N * side          # the left half; turned back at the end
    x, y, z = P.T
    nx, ny, nz = N.T
    fore, hind, tail = lines(c)
    one = np.ones(len(P))
    lump = np.sin(P @ A(7., 11, 5)) * np.sin(P @ A(-5., 6, 12) + 1)          # nothing on an animal is even

    # ---- the trunk: back over the ribs, falling towards the belly
    long = .135 + .040 * ramp(-ny, -.55, .45) + .010 * lump
    nape = ramp(z, .30, .95) * ramp(ny, -.1, .6)          # from the back up into the mane without a step
    long = long + .085 * nape
    way = np.stack([.12 * one, -.10 - .62 * ramp(-ny, -.80, .20), -1.0 * one], 1)
    lift, lock, dens, tuft = .56 * one + .10 * nape, .09 * one, one.copy(), .16 * one
    blade = np.exp(-((z - .62) / .22) ** 2) * ramp(y, 1.15, 1.45)          # over the shoulder it falls steeper
    way = way + A(0, -.30, .05) * blade[:, None]
    belly = ramp(-ny, .30, .80) * ramp(1.62 - y, 0, .20)
    long, lift = mix(long, .285 * one, belly), mix(lift, .46 * one, belly)
    low_ = ramp(-ny, -.10, .30) * (1 - belly) * ramp(1.62 - y, 0, .20)          # and the fringe along its edge
    long = long + .105 * low_
    way = mix(way, np.stack([.10 * one, -.55 * one, -one], 1), belly)
    breast = ramp(nz, .15, .75) * ramp(z, .55, .85)
    long, lift, tuft = mix(long, .205 * one, breast), mix(lift, .58 * one, breast), mix(tuft, .20 * one, breast)
    way = mix(way, np.stack([.10 * one, -one, -.22 * one], 1), breast)
    between = ramp(-ny, .0, .6) * ramp(z, .30, .60)          # the bib runs on between the forelegs
    long = mix(long, np.maximum(long, .165), between)
    loin = np.exp(-((z + .24) / .30) ** 2) * ramp(ny, -.45, .30)          # fills the hollow between shoulder and croup, above and at the sides: one back, not two domes
    long, lift, tuft = long + .045 * loin, lift + .10 * loin, tuft * (1 - .6 * loin)
    calm = np.exp(-((z - .68) / .26) ** 2) * ramp(y, 1.10, 1.30)          # where neck, shoulder and breast meet no knots
    tuft, lock = tuft * (1 - .75 * calm), lock * (1 - .45 * calm)
    rump = ramp(-z, .20, 1.0) * ramp(y, 1.15, 1.40)
    long, lift = mix(long, .185 - .045 * ramp(ny, .45, .90) + .045 * ramp(-nz, .25, .75), rump), mix(lift, .56 * one, rump)
    way = mix(way, np.stack([.18 * one, -.55 * one, -one], 1), rump)
    croup = rump * ramp(ny, .25, .65)          # lies smooth: no partings on top
    tuft, lock = tuft * (1 - .75 * croup), lock * (1 - .45 * croup)

    inner = ramp(-nx, .05, .55) * ramp(1.42 - y, 0, .22) * ramp(-z, .10, .35)          # between the thighs it is short

    # ---- legs. t: 0 at the shoulder or hip, 1 elbow or knee, 2 wrist or hock, 3 the ball of the foot, 4 the toes
    for line, first, start in ((fore, 1.16, .98), (hind, 1.50, 1.22)):
        front_leg = line is fore
        d, t, T = near(P, line)
        w = ramp(first - y, 0, first - start) * ramp(.24 - d, 0, .06) * (1 - (belly * (x < .10) if front_leg else belly * ramp(z, -.42, -.30) * (t < .9)))
        if not front_leg:
            w = w * ramp(-z, .05, .22)
        back = ramp(-nz, .10, .75)          # which way this place looks
        front = ramp(nz, .10, .70)
        if front_leg:
            l_ = np.interp(t, [0, .8, 1.15, 1.7, 2.1, 2.7, 3.2], [.135, .095, .048, .032, .027, .022, .015])
            f_ = np.interp(t, [0, .8, 1.15, 1.6, 2.0, 2.35, 2.8, 3.2], [.15, .215, .220, .165, .098, .058, .030, .016])          # feathers behind, from the elbow down to the wrist
        else:
            l_ = np.interp(t, [0, .5, .95, 1.3, 1.8, 2.2, 2.8, 3.2], [.145, .135, .110, .082, .048, .032, .022, .015])
            f_ = np.interp(t, [0, .5, 1.0, 1.4, 1.8, 2.05, 2.4, 2.8, 3.2], [.165, .170, .155, .145, .135, .108, .050, .026, .016])          # full trousers, thinning to the hock
        f_ = f_ * (1 + .16 * np.sin(y * 37 + x * 20))
        thin = .22 if front_leg else np.interp(t, [0, .35, .85, 1.3, 1.9], [.10, .24, .50, .46, .22])          # over the knee it lies short: no hem before the shin
        l = l_ * (1 - thin * front) + (f_ - l_) * back
        go = T + A(0, 0, -.42 if front_leg else -.30) * (1 - front[:, None] * .8) + A(0, -.05, -.55 if front_leg else -.35) * back[:, None]
        if not front_leg:          # the thigh's bone runs forward, its hair does not
            high = ramp(1.35 - t, 0, .55)[:, None]
            go = go * (1 - high) + A(.06, -.80, -.62) * high
        go = go + np.stack([.10 * one, 0 * one, 0 * one], 1)
        short = ramp(.06 - l, 0, .035)
        long, way = mix(long, l, w), mix(way, go, w)
        lift = mix(lift, .34 + .20 * back - .06 * short, w)
        lock = mix(lock, .08 + .08 * back, w)
        dens = mix(dens, 1 + 1.9 * short, w)
        tuft = mix(tuft, .08 + .14 * back, w)

    long, tuft = long * (1 - .58 * inner), tuft * (1 - inner)

    # ---- the feet
    split = np.zeros(len(P))
    foot = np.zeros(len(P))
    for f in c.feet:
        q = P - f['o']
        a, b, h = q @ f['S'] / f['s'], q @ f['u'] / f['s'], y / f['s']
        on = ramp(.185 - h, 0, .085) * ramp(.175 - np.abs(a), 0, .02) * ramp(b, -.20, -.12) * ramp(.30 - b, 0, .02)
        foot = np.maximum(foot, on)
        go = f['u'] * (.95 + 0 * a)[:, None] + A(0, -.55, 0) + f['S'] * (a * 2.2)[:, None]          # forward over the toes
        go = np.where((b < -.02)[:, None], go * .4 + A(0, -.8, -.25), go)
        long, way, lift = mix(long, .0095 + .012 * ramp(-b, -.07, .05), on), mix(way, go, on), mix(lift, .30 * one, on)
        dens, lock, tuft = mix(dens, 3.6 * one, on), mix(lock, .05 * one, on), mix(tuft, 0 * one, on)
        s_ = np.zeros(len(P))
        for x0, f0, f1 in c.splits:
            s_ = np.maximum(s_, ramp(.0125 - np.abs(a - x0 * (.85 + .20 * np.clip((b - f0) / (f1 - f0), 0, 1))), 0, .008) * ramp(b, f0 - .03, f0 + .01) * ramp(f1 + .012 - b, 0, .02))
        s_ = s_ * on * ramp(h, .020, .034)
        split = np.maximum(split, s_)
        sole = on * ramp(-ny, .55, .85) * ramp(.05 - h, 0, .02)
        long, lift = mix(long, .026 * one, sole), mix(lift, .25 * one, sole)
    long, lift, lock, dens = mix(long, .024 * one, split), mix(lift, .45 * one, split), mix(lock, .20 * one, split), mix(dens, 1.6 * one, split)

    # ---- the tail: short at the root, very long from a fifth on, standing off all round and running to a soft point
    d, t, T = near(P, tail)
    s = t / (len(tail) - 1)
    w = ramp(-z, .93, 1.12) * ramp(.20 - d, 0, .05)
    way = mix(way, T * 1.0 + A(0, .06, 0), w)
    long = mix(long, np.interp(s, [0, .08, .22, .42, .60, .80, .92, 1], [.150, .215, .390, .480, .430, .385, .370, .400]) * (1 + .06 * lump), w)
    lift = mix(lift, np.interp(s, [0, .10, .30, .60, .85, .96, 1], [.56, .90, 1.32, 1.12, .80, .50, .22]), w)          # no step where the white tip begins
    lock, tuft, dens = mix(lock, .18 * one, w), mix(tuft, .42 * one, w), mix(dens, 2.3 * one, w)
    cap = w * ramp(s, .94, .99) * ramp((N * T).sum(1), .45, .80)          # the very end of the core looks backwards: no hair standing off it
    long, dens = mix(long, .05 * one, cap), mix(dens, .3 * one, cap)

    way = unit(way - N * (way * N).sum(1, keepdims=True))
    return dict(long=long, way=way * side, lift=lift, lock=lock, dens=dens, wide=one.copy(), tuft=tuft, hold=np.maximum.reduce([foot, w * ramp(s, .72, .90), .80 * ramp(1.04 - y, 0, .24)]))


FLOW = {}
SOFT = ('long', 'lift', 'lock', 'tuft', 'dens')


def flow(c, P, F, times=60):
    """The rules above meet along lines, a coat does not: on a coarse skin (cell .014) every place takes on its neighbours' length, way and normal, over a hand's width. Kept for `fields`."""
    N, _ = coat.normals(P, F)
    FLOW.clear()
    b = fields(c, P, N, np.full((len(P), 12), 9., 'f4'))
    i, j = F.ravel(), F[:, [1, 2, 0]].ravel()
    count = np.maximum(np.bincount(i, minlength=len(P)), 1)
    V = np.concatenate([b['way'], N, np.stack([b[k] for k in SOFT], 1)], 1)
    for _ in range(times):
        V = .3 * V + .7 * np.stack([np.bincount(i, V[j, k], len(P)) for k in range(V.shape[1])], 1) / count[:, None]
    n = unit(V[:, 3:6])
    w = unit(V[:, :3])
    FLOW.update(P=P, N=n, way=unit(w - n * (w * n).sum(1, keepdims=True)), **{k: V[:, 6 + x] for x, k in enumerate(SOFT)})


def fields(c, P, N, D):
    """The whole animal: coat.fields up to the neck's middle, `body` behind it, and behind the face all of it as `flow` has settled it."""
    v = coat.fields(c, P, N, D)
    b = body(c, P, N)
    z = v['h'][:, 2]
    w = ramp(-z, .20, .62)
    w = np.maximum(w, ramp(1.30 - P[:, 1], 0, .20))          # legs and breast are never the head's
    w = w * w * (3 - 2 * w)
    out = dict(v)
    for k in ('long', 'lift', 'lock', 'wide', 'tuft'):
        out[k] = mix(v[k], b[k], w)
    out['dens'] = mix(v['dens'], b['dens'] * BODY, w)
    out['way'] = unit(mix(v['way'], b['way'], w))
    if FLOW:
        k0 = len(FLOW['P'])
        near_ = coat.lead_of(np.concatenate([FLOW['P'], P]), np.arange(k0), .034)[k0:]
        own = np.maximum(ramp(-z, -.02, .22), w) * (near_ < k0) * (1 - b['hold'])          # not the face, not feet and tail tip
        at = np.where(near_ < k0, near_, 0)
        for k in SOFT + ('way',):
            out[k] = mix(out[k], FLOW[k][at], own)
        out['way'], out['N'], out['body'] = unit(out['way']), unit(mix(N, FLOW['N'][at], own)), own
        full = np.exp(-((z + .42) / .34) ** 2) + .8 * ramp(N[:, 1] * -1, -.25, .45) * ramp(P[:, 1], .95, 1.15)          # evening out took the tops off: ruff, breast, belly line and trousers get them back
        out['long'] = out['long'] * (1 + own * np.clip(.06 + .17 * full, 0, .25))
        out['lock'], out['tuft'] = out['lock'] * (1 - .35 * own), out['tuft'] * (1 - .45 * own)
    return out


BODY = .55          # the body needs fewer hairs a square metre than the face: they are longer
