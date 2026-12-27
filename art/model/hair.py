"""Mane, forelock, tail and feathering as layered cards that follow guide curves draped over the body."""
import math

import bpy
import numpy as np
from mathutils import Vector

import forge as f
import horse
import tack
from forge import R, curve, lerp, spline, ss
from hair_tex import STRIPS

Z = np.array([0, 0, 1.0])


class Hair:
    def __init__(self, K):
        self.K = K; self.V, self.N, self.W, self.F, self.UV = [], [], [], [], []; self.n = 0; self.rng = np.random.default_rng(5)

    def card(self, P, N, width, strip, W, bulge=.16, flip=None, v=(0, 1)):
        """P, N: points and outward normals along the guide; width along it; W: weights per point."""
        P = np.asarray(P, float); N = np.asarray(N, float); m = len(P)
        t = np.gradient(P, axis=0); t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-9)
        N = N - t * (N * t).sum(1, keepdims=True); N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
        S = np.cross(t, N); w = np.asarray(width, float) * np.ones(m)
        cols = (-1, 0, 1) if f.LOD[0] > .4 else (-1, 1)
        G = np.stack([P + S * (c * w / 2)[:, None] + N * (bulge * w * (1 - abs(c)) if len(cols) == 3 else 0 * w)[:, None] for c in cols], 1)
        Q = np.stack([N + S * c * .45 for c in cols], 1); Q /= np.linalg.norm(Q, axis=-1, keepdims=True)
        u0, v0, u1, v1 = STRIPS[strip]; e = .004
        if flip if flip is not None else self.rng.random() < .5:
            u0, u1 = u1, u0; e = -e
        tv = np.linspace(v[0], v[1], m)
        for i in range(m - 1):
            for j in range(len(cols) - 1):
                a = self.n + i * len(cols) + j; self.F.append((a, a + 1, a + len(cols) + 1, a + len(cols)))
                q = [(i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j)]
                self.UV += [(lerp(u0 + e, u1 - e, (cols[b] + 1) / 2), 1 - lerp(v0, v1, tv[a_])) for a_, b in q]
        self.V.append(G.reshape(-1, 3)); self.N.append(Q.reshape(-1, 3)); self.W.append(np.repeat(W, len(cols), 0)); self.n += m * len(cols)

    def drape(self, T, p, d, length, steps, off, g=.55, wind=(0, 0, 0)):
        """Lay a strand down from p: it keeps some of its direction, falls, and stays off(t) outside the skin."""
        p = np.array(p, float); d = np.array(d, float); d /= np.linalg.norm(d); P, N = [], []; h = length / steps; n = None
        for i in range(steps + 1):
            t = i / steps; q, nr, _, _ = T.nearest(p); q = np.array(q); nr = np.array(nr); s = (p - q) @ nr; o = off(t)
            if s < o:
                p = q + nr * o
            c = (nr if s < .09 else nr * .5 + (n if n is not None else nr) * .5); n = c / np.linalg.norm(c)
            P.append(p.copy()); N.append(n.copy())
            d = d * (1 - g) + (np.array([0, 0, -1.0]) + np.array(wind)) * g
            if s < o + .02:
                d = d - nr * min(0, d @ nr)
            d /= np.linalg.norm(d); p = p + d * h
        P = f.blur(np.array(P)[:, None], 1)[:, 0]
        return P, np.array(N)

    def build(self, name='WH_Hair'):
        V = np.concatenate(self.V); W = np.concatenate(self.W); N = np.concatenate(self.N)
        o = np.argsort(-W, 1, kind='stable')[:, 4:]; np.put_along_axis(W, o, 0, 1); W[W < .01] = 0; W /= W.sum(1, keepdims=True)
        me = bpy.data.meshes.new(name); me.from_pydata([tuple(v) for v in V], [], self.F); uv = me.uv_layers.new(name='UVMap')
        uv.data.foreach_set('uv', np.array(self.UV, 'f').ravel()); me.polygons.foreach_set('use_smooth', [True] * len(self.F))
        me.normals_split_custom_set_from_vertices([tuple(n) for n in N])
        ob = bpy.data.objects.new(name, me)
        for n in self.K.names:
            ob.vertex_groups.new(name=n)
        for i, w in enumerate(W):
            for j in np.nonzero(w)[0]:
                ob.vertex_groups[int(j)].add([i], float(w[j]), 'REPLACE')
        me.materials.append(bpy.data.materials.get('WH_Hair') or bpy.data.materials.new('WH_Hair'))
        return ob


def along(names, x, at, K, sigma):
    W = np.zeros((len(x), len(K.names)))
    for n, a in zip(names, at):
        W[:, K.ix[n]] = np.exp(-.5 * ((x - a) / sigma) ** 2)
    return W / W.sum(1, keepdims=True)


COLLAR = curve([-1.35, -1.19, -1.03, -.87, -.71, -.60], [1.935, 1.930, 1.925, 1.955, 1.985, 2.060])     # the mane ends above the cloth's collar, by y


def under_reins(H, T, K):
    """The rein presses the mane down where it crosses it, and that hair goes along with the rein: it stays on top in every gait."""
    Q, O = tack.REIN; Wr = tack.skin_reins(K, Q); on = np.arange(len(Q)) > len(Q) * .12
    for V, W in zip(H.V, H.W):
        S = np.where(V[:, :1] < 0, -1.0, 1.0); A = V * np.concatenate([S, 0 * S + 1, 0 * S + 1], 1); D = A[:, None] - Q[None]; h = (D * O[None]).sum(-1); t = np.linalg.norm(D - h[..., None] * O[None], axis=-1); t[:, ~on] = 9; j = t.argmin(1); k = np.arange(len(A))
        w = ss(.105, .045, t[k, j]); down = np.maximum(h[k, j] + .009, 0) * w; A = A - O[j] * down[:, None]
        for i in np.nonzero(down > 1e-4)[0]:
            c, n = [np.array(x) for x in T.nearest(A[i])[:2]]; A[i] += n * max(0, .005 - (A[i] - c) @ n)
        V[:] = A * np.concatenate([S, 0 * S + 1, 0 * S + 1], 1); W[:] = W * (1 - w[:, None]) + Wr[j] * w[:, None]


def under_crinet(H, T, K):
    """Hair that starts under the neck plates stays under them until it is past their edge, and moves with them."""
    tree = tack.CRINET[0]
    for V, W in zip(H.V, H.W):
        mix = tack.crinet_mix(K, V)
        for i in range(len(V)):
            m = np.array([-1.0 if V[i, 0] < 0 else 1.0, 1, 1]); a = V[i] * m; c, n = [np.array(x) for x in T.nearest(a)[:2]]; h = (a - c) @ n; low = None
            if h > .12:
                continue
            along = np.array([0, 0, 1.0]) - n * n[2]; along /= max(1e-6, np.linalg.norm(along)); side = np.cross(n, along)
            for u, v in ((0, 0), (.022, 0), (.045, 0), (0, .022), (0, -.022), (-.015, 0)):
                g = tree.ray_cast(Vector(c + n * .15 + along * u + side * v), Vector(-n), .17)
                if g[0] is not None:
                    low = min(low if low is not None else 9, .15 - g[3])
            if low is not None and h > low - .009:
                V[i] = (a - n * (h - max(.002, low - .009))) * m
            if low is not None:
                W[i] = mix[i]


def under_dock(H, first):
    """The tail's roots stay inside the dock plate."""
    top, half = tack.DOCK
    for V in H.V[first:]:
        y = V[:, 1]; w = ss(.875, .835, y) * (V[:, 2] > 1.95); hw = half(np.clip(y, .655, .822)); a = np.abs(V[:, 0]) / hw; x = V[:, 0] * np.minimum(1, .86 / np.maximum(a, 1e-6)); z = np.minimum(V[:, 2], top(y, np.minimum(a, .86)) - .012)
        V[:, 0] += (x - V[:, 0]) * w; V[:, 2] += (z - V[:, 2]) * w


def mane(H, T, K):
    ax, tan, up = tack.neck_axis(T); L = len(ax); rng = H.rng; seg = R(7, 3)
    y_of = lambda i: np.interp(i, np.arange(L), ax[:, 1])
    base_y = np.array([-1.567, -1.359, -1.201, -1.026, -.809]); base = [f'mane_base_0{k}' for k in range(1, 6)]
    X = np.array([1.0, 0, 0])

    def lock(i, deg, side, length, wid, strip, lift, back, root=.006, bulge=.16):
        C = np.array([np.interp(i, np.arange(L), ax[:, c]) for c in range(3)]) + tan[-1] * max(0, i - L + 1) * np.linalg.norm(ax[-1] - ax[-2]); U = np.array([np.interp(i, np.arange(L), up[:, c]) for c in range(3)]); t = np.array([np.interp(i, np.arange(L), tan[:, c]) for c in range(3)])
        a = math.radians(deg); d = U * math.cos(a) + X * side * math.sin(a); r = T.far(C, d, .7); p = C + d * (r + root)
        go = X * side * math.cos(a) - U * math.sin(a) - t * back
        P, N = H.drape(T, p, go, length, seg, lambda q: root + (.006 - root) * ss(0, .3, q) + lift * ss(.15, .55, q), g=.42, wind=(0, .10, 0))
        over = np.nonzero(P[:, 2] < COLLAR(P[:, 1]))[0]
        if len(over):                                    # too long: cut it off above the cloth, not all at the same height
            cut = max(.25, (over[0] - .3) / seg * rng.uniform(.80, .98)); P, N = H.drape(T, p, go, length * cut, seg, lambda q: root + (.006 - root) * ss(0, .3, q) + lift * ss(.15, .55, q * cut), g=.42, wind=(0, .10, 0))
        s = np.linspace(0, 1, seg + 1); w = wid * (.80 + .35 * np.sin(math.pi * np.clip(s * .9, 0, 1))) * (1 - .25 * s ** 3)
        Wn = K.near(P[:1], 10, ('neck_', 'spine_006', 'head')).repeat(seg + 1, 0); Wm = along(base, np.full(seg + 1, C[1]), base_y, K, .085)
        k = (.75 * ss(.02, .55, s))[:, None]
        H.card(P, N, w, strip, Wn * (1 - k) + Wm * k, bulge=bulge)

    k = f.LOD[0]; q = .45 + .55 * k                                             # fewer, wider locks on coarse levels
    for side, layers in ((-1, ((38, .40, 34, .014), (46, .36, 30, .024), (53, .27, 24, .032))), (1, ((44, .27, 30, .014), (52, .21, 26, .024)))):
        for li, (deg, length, count, lift) in enumerate(layers if k > .4 else layers[:2]):
            n = max(6, int(count * (k if k < 1 else 1)))
            for j in range(n):
                i = lerp(9, 66, (j + rng.uniform(.2, .8)) / n); e = .52 + .48 * ss(2, 30, i) - .12 * ss(56, 66, i)                    # shorter towards the withers
                if i > 56:
                    deg = lerp(deg, 30, ss(56, 60, i))                                                                     # past the last lame it starts higher up
                lock(i, deg + rng.uniform(-4, 4), side, length * e * rng.uniform(.82, 1.12), .088 * count / n * rng.uniform(.85, 1.2), 'ABAC'[rng.integers(4)] if li < 2 else 'CCDB'[rng.integers(4)], lift + rng.uniform(0, .006), rng.uniform(-.1, .35))
    # the tuft at the poll, falling to both sides from the crest itself
    for j in range(max(7, int(34 * q))):
        s = -1 if j % 3 else 1
        lock(rng.uniform(56.5, 68), rng.uniform(-6, 18), s, rng.uniform(.26, .38), .085, 'ABC'[rng.integers(3)], .010 + rng.uniform(0, .008), rng.uniform(-.2, .2), root=.005, bulge=.05)
    # forelock: comes forward between the ears, over the chanfron's top, and parts around the spike
    n = max(5, int(22 * q)); hx, hn = tack.HX, tack.HN
    for j in range(n):
        x = (j + .5) / n * 2 - 1 + rng.uniform(-.06, .06); ln = rng.uniform(.20, .29) * (.80 + .20 * abs(x)); m = seg + 1; t = np.linspace(0, 1, m); l = -.055 + ln * t; P, N = [], []
        for a_, u in zip(l, t):
            th = x * lerp(16, 40 + 14 * rng.uniform(-.2, .2), ss(0, .8, u)) + math.copysign(9 * math.exp(-((a_ - .115) / .06) ** 2), x)
            o = tack.POLL + hx * a_; d = X * math.sin(math.radians(th)) + hn * math.cos(math.radians(th)); r = T.far(o, d, .5)
            P.append(o + d * (r + .012 + (.030 + .010 * (j % 3) / 2) * ss(-.058, -.030, a_) - .006 * u)); N.append(d)        # clear of the chanfron's upper rim, which starts at -.035
        P = f.blur(np.array(P)[:, None], 1)[:, 0]; N = np.array(N)
        W = K.one(P, skull=1); Wm = K.one(P, mane_base_06=1); kk = (.45 * ss(.25, .9, t))[:, None]
        H.card(P, N, .060 * (1 - .30 * t ** 2) * (1.2 if q < .9 else 1), 'ACDB'[rng.integers(4)], W * (1 - kk) + Wm * kk, bulge=.10)


TAIL = np.array([[0, .72, 2.075], [0, .82, 2.075], [0, .945, 2.015], [0, 1.065, 1.880], [0, 1.135, 1.690], [0, 1.165, 1.430], [0, 1.172, 1.130], [0, 1.165, .830], [0, 1.150, .540]])


TAIL_AT = np.array([0, .055, .20, .44, .72])       # where along the hair tail_001..005 take over. Further down than the joints rest: the clips move them as free frames, and a tail that hangs on the last one alone swings like a board


def tail_weights(K, s):
    """Weights at s (0 the root, 1 the tip) of the tail: two joints per point, smooth between them."""
    root = ss(.13, .04, s)[:, None]                   # under the dock plate the hair goes with the plate, or its roots come through when the tail lifts
    x = np.clip(s, 0, TAIL_AT[-1]); i = np.clip(np.searchsorted(TAIL_AT, x, 'right') - 1, 0, 3); u = np.clip((x - TAIL_AT[i]) / (TAIL_AT[i + 1] - TAIL_AT[i]), 0, 1); u = u * u * (3 - 2 * u)
    B = np.zeros((len(s), len(K.names))); r = np.arange(len(s)); js = np.array([K.ix[f'tail_00{q}'] for q in range(1, 6)])
    B[r, js[i]] = 1 - u; B[r, js[i + 1]] += u
    return B * (1 - root) + tack.skin_tail_lame(K, np.zeros((len(s), 3))) * root


def dock(body, K):
    """The skin of the dock lies inside the hair: it goes with it, or it comes through as a spike when the tail bends."""
    P = horse.coords(body); names, W = horse.weights(body); js = [names.index(f'tail_00{q}') for q in range(2, 6)]; share = W[:, js].sum(1); on = np.nonzero(share > 0)[0]
    c = spline(TAIL, 201); s = np.linalg.norm(P[on][:, None] - c[None], axis=-1).argmin(1) / 200.; new = tail_weights(K, s); A = np.zeros((len(on), len(names)))
    for i, n in enumerate(names):
        A[:, i] = new[:, K.ix[n]] if n in K.ix else 0
    rest = W[on].copy(); rest[:, js] = 0; A = rest + A * share[on][:, None]
    for i, w in zip(on, A):
        w = np.where(np.isin(np.arange(len(w)), np.argsort(-w, kind='stable')[:4]) & (w > .005), w, 0); w = w / w.sum()
        for j in np.nonzero((W[i] > 0) | (w > 0))[0]:
            if w[j] > 0:
                body.vertex_groups[int(j)].add([int(i)], float(w[j]), 'REPLACE')
            else:
                body.vertex_groups[int(j)].remove([int(i)])
    return len(on), float(s.min()), float(s.max())


def tail(H, T, K, full=1.0, bare=0., reach=1.0):
    """`full`: how thick. `bare`: no plate covers the dock, so hair starts only there (0 the root, 1 the tip) and lies close at first. `reach`: how far it goes on past the end of its line."""
    rng = H.rng; c = spline(TAIL, 81); tan = np.gradient(c, axis=0); tan /= np.linalg.norm(tan, axis=1, keepdims=True); X = np.array([1.0, 0, 0]); back = np.cross(X, tan); back *= np.sign(back[40, 1])
    if back[:, 1].mean() < 0:
        back = -back
    s_ = np.linspace(0, 1, 81); g = lambda A, s: np.stack([np.interp(s, s_, A[:, i]) for i in range(3)], 1)
    rx = curve([0, .12, .26, .45, .65, .85, 1], [.040, .060, .084, .112, .122, .092, .030]); ry = curve([0, .12, .26, .45, .65, .85, 1], [.030, .046, .062, .084, .094, .076, .026])
    if bare or full != 1 or reach != 1:
        long = np.linalg.norm(c[-1] - c[-9]) * 10; line, rx0, ry0 = g, rx, ry; close = lambda s: full * (1 - .56 * ss(bare + .20, bare, s)) if bare else full
        g = lambda A, s: line(A, s) + (tan[-1] * np.maximum(s - 1, 0)[:, None] * long if A is c else 0); rx = lambda s: rx0(s / reach) * close(s); ry = lambda s: ry0(s / reach) * close(s)

    def W(s):
        return tail_weights(K, s)
    k = min(1, f.LOD[0] * 1.5); seg = R(9, 4)                                    # half again as many locks as the other hair keeps: few wide ones bulge at the dock, and the change of level shows
    # a closed core, so light never falls straight through
    n = max(5, R(8)); a = np.linspace(0, 2 * math.pi, n + 1); m = R(9, 4); tip = 1 - .78 * ss(.62 if reach == 1 else .45, 1, np.linspace(0, 1, m + 1))
    for i in range(n):
        s = np.linspace(max(.02, bare), (.93, .84, .90, .80)[i % 4] * reach, m + 1); C, B = g(c, s), g(back, s)                     # ends at different heights, in points: a straight end shows through the thin tips against snow
        for_a = (a[i] + a[i + 1]) / 2; r = lambda t: np.stack([rx(t) * math.sin(for_a), ry(t) * math.cos(for_a)], 1) * .60
        q = r(s); P = C + X * q[:, :1] + B * q[:, 1:]; N = X * math.sin(for_a) / 1 + B * math.cos(for_a)
        H.card(P, N, 2 * math.pi * np.maximum(rx(s), .02) * .60 / n * 1.12 * tip, 'core', W(s), bulge=.06)
    for layer, (count, rho) in enumerate(((34, .80), (44, 1.0), (24, 1.10))):
        n = max(8, int(count * k)) if k < 1 else count
        for j in range(n):
            a = 2 * math.pi * (j + rng.uniform(.1, .9)) / n; s0 = rng.uniform(0, 1) ** 1.6 * .32 if layer else rng.uniform(.0, .16); s0 = bare + s0 * .8 if bare else s0; s1 = min(1.03, s0 + rng.uniform(.60, .82)); s1 = max(s1, .78) if layer < 2 else s1; s1 = min(s1, 1) * (reach if reach == 1 else rng.uniform(.86, reach))
            s = np.linspace(s0, min(s1, max(1, reach)), seg + 1); tw = a + rng.uniform(-.35, .35) * np.linspace(0, 1, seg + 1)
            u = np.linspace(0, 1, seg + 1); sway = .016 * np.sin(u * 5.5 + a * 2) * u; rr = rho * (.80 + .20 * ss(0, .3, u)) * rng.uniform(.93, 1.08)
            C, B = g(c, s), g(back, s); P = C + X * (rx(s) * np.sin(tw) * rr + sway)[:, None] + B * (ry(s) * np.cos(tw) * rr)[:, None]; N = X * np.sin(tw)[:, None] + B * np.cos(tw)[:, None]
            H.card(P, N, .086 * max(1, min(2.2, count / n)) * (.55 + .55 * ss(0, .35, u)) * (1 - .30 * u ** 3) * rng.uniform(.85, 1.15), ('ABA', 'ABC', 'CDC')[layer][rng.integers(3)], W(s))


LEGS = {'f': dict(axis=((.216, -.842, .50), (.224, -.834, .26), (.218, -.875, .12)), back=.40, front=.225),
        'r': dict(axis=((.252, 1.050, .53), (.253, 1.076, .26), (.252, 1.010, .12)), back=.43, front=.235)}


def feather(H, T, K, side):
    rng = H.rng; k = f.LOD[0]; seg = R(4, 2)
    for L in LEGS.values():
        A = np.array(L['axis'], float) * [side, 1, 1]
        rows = ((.0, 11, .150), (.33, 12, .150), (.66, 13, .145), (1.0, 14, .130))
        for row, (h, count, length) in enumerate(rows if k > .4 else rows[1::2]):
            n = max(5, int(count * k)) if k < 1 else count
            for j in range(n):
                a = math.pi * 2 * (j + rng.uniform(.15, .85)) / n; b = (1 + math.cos(a)) / 2             # a = 0 at the back of the leg, b 1 there
                top = lerp(L['front'], L['back'], b ** 1.3); z = lerp(top, .185, h)
                if b < .30 and row < 2:
                    continue                                                                             # the front stays clean above the fetlock
                C = np.array([np.interp(-z, -A[:, 2], A[:, 0]), np.interp(-z, -A[:, 2], A[:, 1]), z]); d = np.array([math.sin(a), math.cos(a), 0])
                r = T.first(C, d, .3); r = .035 if not np.isfinite(r) else r; p = C + d * (r - .006)
                ln = length * (.80 + .45 * b) * rng.uniform(.85, 1.15); out = .55 + .25 * b
                P, N = H.drape(T, p, d * out - Z, ln, seg, lambda q: -.004 + .010 * ss(0, .3, q) + .016 * q + .006 * (3 - row) * q, g=.30, wind=tuple(d * .22))
                P[:, 2] = np.maximum(P[:, 2], .022); s = np.linspace(0, 1, seg + 1)
                Wa = K.near(P[:1], 6).repeat(seg + 1, 0); Wb = K.near(P, 6); q = (.65 * s)[:, None]
                H.card(P, N * .75 + d * .4, .058 * max(1, min(2, count / n)) * (.75 + .5 * s) * rng.uniform(.85, 1.15), 'EFE'[rng.integers(3)], Wa * (1 - q) + Wb * q, bulge=.12)


def build(T, K):
    H = Hair(K); mane(H, T, K); under_crinet(H, T, K); under_reins(H, T, K); n = len(H.V); tail(H, T, K); under_dock(H, n); feather(H, T, K, 1); feather(H, T, K, -1)
    return H.build()
