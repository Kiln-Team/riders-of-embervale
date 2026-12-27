# SPDX-License-Identifier: MIT
"""wood.py: what a drowned log carries: broken stumps grown out of the back between the plates, and weed that the water has left hanging on it."""
import numpy as np
from net import A, _near, bell, calm, ease, noise, unit

STUMPS = [          # joint, x, z, length, thickness, lean (sideways, forward), a side twig
    ('spine_006', -.255, 1.17, .17, .050, (-.45, .10), 0), ('spine_004', -.245, -.03, .24, .066, (-.30, -.25), 1), ('spine_004', .245, -.02, .27, .068, (.30, -.15), 0),
    ('spine_003', -.330, -.37, .50, .082, (-.42, -.10), 2), ('spine_002', .180, -.63, .40, .074, (.25, -.35), 1), ('spine_002', -.215, -.66, .36, .072, (-.15, -.30), 0),
    ('spine_001', -.240, -1.02, .23, .056, (-.50, .15), 0), ('pelvis', .190, -1.22, .48, .080, (.30, -.20), 2), ('pelvis', -.200, -1.23, .45, .080, (-.35, -.05), 1), ('spine_005', .300, .52, .15, .046, (.5, .1), 0)]


def stem(foot, way, length, wide, seed, flare=1., n=60, m=46):
    """A broken stem: roots at its foot, ridges along it, a knot or two, a top torn off slantwise with a few long splinters, hollow inside."""
    r = np.random.default_rng(seed); th = 2 * np.pi * np.arange(n) / n
    way = unit(way); side = unit(np.cross(way, A(.2, .1, 1.))); fwd = np.cross(side, way); bow = unit(r.normal(size=3)) * .10 * length
    ring = np.stack([np.cos(th), 0 * th, np.sin(th)], 1)
    grain = noise(ring * [1, 0, 1] * .5, .16, seed) * .6 + noise(ring * .5, .07, seed + 1) * .5                    # the same all the way up: ridges
    top = length * (1 + .20 * np.cos(th - r.uniform(0, 6)) + .10 * noise(ring * .5, .20, seed + 2)) + wide * .75 * np.clip(noise(ring * .5, .110, seed + 3), 0, None) + wide * .16 * noise(ring * .5, .040, seed + 4)
    k = np.linspace(0, 1, m) ** .9; roots = r.integers(3, 5); turn = r.uniform(0, 6)
    X = []
    for i, t in enumerate(k):
        up = t * top; mid = foot + way * up[:, None] + bow * (np.sin(np.pi * .8 * t) - .2 * t)
        w = wide * (1 - .30 * t) * (1 + flare * (.55 + .55 * np.cos(roots * th + turn + 1.4 * t)) * np.exp(-t / .13)) * (1 + .13 * grain)
        w = w * (1 - .16 * ease(t, .86, 1.0))
        X.append(mid + (side * np.cos(th)[:, None] + fwd * np.sin(th)[:, None]) * w[:, None])
    X = np.array(X); N = unit(X - X.mean(1, keepdims=True)); p = X.reshape(-1, 3); d = np.zeros(len(p))
    along = (p - foot) @ way
    q = np.stack([np.tile(np.cos(th), m) * .5, along * .16 / wide * .1, np.tile(np.sin(th), m) * .5], 1)
    d += wide * (.10 * noise(q, .045, seed + 5) - .10 * bell(noise(q, .085, seed + 6), .13))                       # cracks that follow the grain
    for _ in range(r.integers(1, 3)):          # knots
        c = X[int(m * r.uniform(.25, .7)), r.integers(n)]; e = np.linalg.norm(p - c, axis=1) / (wide * .42)
        d += wide * (.28 * bell(e - .8, .42) - .22 * bell(e, .42))
    X = (p + N.reshape(-1, 3) * d[:, None]).reshape(m, n, 3)
    rim = X[-1]; c = rim.mean(0); inner = [c + (rim - c) * s - way * h * wide for s, h in ((.80, .12), (.55, .75), (.25, 1.15), (.02, 1.25))]          # inside it goes down into rotten wood
    X = np.concatenate([X, np.array(inner)]); M = len(X)
    a, b = (x.ravel() for x in np.meshgrid(np.arange(M - 1), np.arange(n), indexing='ij')); e = (b + 1) % n
    F = np.concatenate([np.stack([a * n + b, (a + 1) * n + e, a * n + e], 1), np.stack([a * n + b, (a + 1) * n + b, (a + 1) * n + e], 1)])
    P = X.reshape(-1, 3); f = P[F]
    if np.einsum('ij,ij->i', np.cross(f[:m * n, 1] - f[:m * n, 0], f[:m * n, 2] - f[:m * n, 0]), np.repeat(N.reshape(-1, 3)[None], 1, 0)[0][F[:m * n, 0].clip(0, m * n - 1)]).mean() < 0:
        F = F[:, ::-1]
    return P, F, np.concatenate([np.repeat(k, n), np.repeat([1.02, 1.1, 1.2, 1.3], n)]), X


def weed(out, stumps):
    """Strands that lie over the plates and hang from the wood, and small round leaves in the hollows."""
    r = np.random.default_rng(31); m = out['clay.scale'].size; body = np.flatnonzero((out['clay.o'] > 1.6) & (out['clay.a'] < 3.2) & (out['clay.u'] > -1.9) & (out['clay.u'] < 2.2))
    S, J, W, u, v = out['clay.P'][body].astype(float), out['clay.J'][body], out['clay.W'][body], out['clay.u'][body], (out['clay.a'] / 6)[body] * np.sign(out['clay.s'][body])
    import grow as G
    N = G.normals(out['clay.P'].astype(float), out['clay.F'])[body]; flat = np.stack([u, v * 2.2, 0 * u], 1)
    Ps, Fs, Js, Ws, Ls, Ks, n = [], [], [], [], [], [], 0
    def ribbon(C, up, wide, j, w, kind=1.):
        nonlocal n
        k = len(C); t = unit(np.gradient(C, axis=0)); s = unit(np.cross(up, t)); q = np.linspace(0, 1, k); w_ = wide * np.sin(np.pi * np.clip(q * .93 + .05, 0, 1)) ** .5
        X = np.stack([C - s * w_[:, None], C + up * (.18 * w_)[:, None], C + s * w_[:, None]], 1).reshape(-1, 3); i = np.arange(k - 1) * 3
        f = np.concatenate([np.stack(x, 1) for x in ((i, i + 1, i + 4), (i, i + 4, i + 3), (i + 1, i + 2, i + 5), (i + 1, i + 5, i + 4))])
        Ps.append(X), Fs.append(f + n), Js.append(np.repeat(j, 3, 0)), Ws.append(np.repeat(w, 3, 0)), Ls.append(np.repeat(q, 3)), Ks.append(np.full(3 * k, kind)); n += 3 * k
    for z, x, many in ((1.42, -.10, 7), (1.10, -.30, 6), (.78, -.20, 7), (.50, .10, 5), (.30, -.36, 7), (-.05, -.10, 6), (-.45, -.30, 6), (-.90, -.10, 5), (1.62, -.26, 5), (1.30, .22, 5), (.95, .30, 5), (.0, .35, 5), (1.80, .08, 3)):
        a0 = np.sign(x) * .10 if abs(x) < .05 else x
        for _ in range(many):
            k = int(r.uniform(.16, .46) / .012); g = r.normal(0, .55); zz = z + r.normal(0, .045) + np.cumsum(np.full(k, .012 * np.sin(g)) + .012 * .35 * np.sin(np.arange(k) / r.uniform(4, 9) + r.uniform(0, 6)))
            xx = (x + r.normal(0, .03)) / 2.1 / .62 * .62 + np.sign(a0) * np.cumsum(np.full(k, .0050 * np.cos(g)))
            i, d = _near('three', .12, P=np.stack([zz, xx * 2.2 * .55, 0 * zz], 1), S=flat); i = i.reshape(-1, 3)[:, 0]
            if (i < 0).any():
                continue
            C, U = S[i].copy(), N[i].copy(); lift = np.interp(np.arange(k), [0, 3, k - 1], [.002, .005, .003])
            for _ in range(5):
                C[1:-1] = .5 * C[1:-1] + .25 * (C[2:] + C[:-2]); U[1:-1] = .5 * U[1:-1] + .25 * (U[2:] + U[:-2])
            U = unit(U); out_ = ((S[i] - C) * U).sum(1).clip(0, None); ribbon(C + U * (lift + out_ * .8)[:, None], U, r.uniform(.0028, .0055), J[i], W[i])
    for R, j in stumps:          # from the wood it hangs straight down
        for _ in range(r.integers(4, 9)):
            a, b = r.integers(18, 40), r.integers(R.shape[1]); c = R[a].mean(0); p = R[a, b]; o = unit((p - c) * [1, 0, 1]); L = r.uniform(.05, .17); k = max(int(L / .010), 5); t = np.linspace(0, 1, k)[:, None]
            C = p + o * (.004 + .012 * np.sin(np.pi * t * .8)) - A(0, 1, 0) * L * t + np.cross(o, A(0, 1, 0)) * .010 * np.sin(5 * t + a); jj = np.zeros((k, 4), J.dtype); jj[:, 0] = j; ww = np.zeros((k, 4), W.dtype); ww[:, 0] = 1
            ribbon(C, np.repeat(o[None], k, 0), r.uniform(.0025, .0050), jj, ww)
    low = np.clip(-out['clay.hollow'][body], 0, 1) * 0 + (out['clay.plate'][body] < .15); lump = ease(noise(S, .16, 300), .10, .55) * low * ease(u, -1.9, -1.2) * (1 - ease(u, 1.62, 1.86)); f = np.linalg.norm(S[:, None, [0, 2]][:, 0] * 0, axis=1)
    pick = np.flatnonzero(r.random(len(S)) < .030 * lump + f * 0)
    for i in pick:
        R = r.uniform(.0035, .0080); t = 2 * np.pi * np.arange(7) / 7; U = unit(N[i] + r.normal(0, .25, 3)); s = unit(np.cross(U, r.normal(size=3))); e = np.cross(U, s); c = S[i] + N[i] * r.uniform(.002, .005)
        X = np.concatenate([c[None] + U * .0012, c + (s * np.cos(t)[:, None] + e * np.sin(t)[:, None] * r.uniform(.75, 1.)) * R]); b = np.arange(7) + 1
        Ps.append(X), Fs.append(np.stack([0 * b, b, b % 7 + 1], 1) + n), Js.append(np.repeat(J[i:i + 1], 8, 0)), Ws.append(np.repeat(W[i:i + 1], 8, 0)), Ls.append(np.full(8, r.random())), Ks.append(np.full(8, 2.)); n += 8
    print('leaves', len(pick), 'strands', sum(k[0] == 1 for k in Ks))
    return [np.concatenate(x) for x in (Ps, Fs, Js, Ws, Ls, Ks)]


def grow(out, names, T):
    r = np.random.default_rng(77); P, F, J, L, K, n = [], [], [], [], [], 0
    skin, u, a = out['clay.P'].astype(float), out['clay.u'], out['clay.a']; back = skin[(a < 2.2) & (u > -2) & (u < 1.7)]; woods = []
    def put(X, G, j, long, kind):
        nonlocal n
        P.append(X), F.append(G + n), J.append(np.full(len(X), names.index(j))), L.append(long), K.append(np.full(len(X), float(kind))); n += len(X)
    for i, (j, x, z, l, w, lean, twigs) in enumerate(STUMPS):
        y = back[np.argmin((back[:, 0] - x) ** 2 + (back[:, 2] - z) ** 2), 1]
        l *= .72; way = unit(A(lean[0], 1., lean[1])); X, G, k, R = stem(A(x, y - .035, z), way, l + .035, w, 100 + i); put(X, G, j, k, 0); woods.append((R, names.index(j)))
        for t in range(twigs):
            m = int(46 * (.50 + .20 * t)); c = R[m].mean(0); s = unit(np.array([np.cos(2.2 * t + i), .75, np.sin(2.2 * t + i)])); X, G, k, _ = stem(c, s, l * (.42 - .10 * t) + w, w * .46, 200 + 10 * i + t, .5, 32, 26); put(X, G, j, k, 0)
    J_ = np.zeros((n, 4), 'i2'); J_[:, 0] = np.concatenate(J); W = np.zeros((n, 4), 'f4'); W[:, 0] = 1
    X, G, j, w, l, k = weed(out, woods)
    P, F, J_, W, L, K = np.concatenate(P + [X]), np.concatenate(F + [G + n]), np.concatenate([J_, j]), np.concatenate([W, w]), np.concatenate(L + [l]), np.concatenate(K + [k])
    return {'snag.P': P.astype('f4'), 'snag.F': F.astype('i4'), 'snag.J': J_, 'snag.W': W, 'snag.long': L.astype('f4'), 'snag.weed': K.astype('f4')}
