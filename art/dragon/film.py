# SPDX-License-Identifier: MIT
"""The first moving picture: film.py <out.npz>. Both dragons, twenty seconds: circling, one beat, tipping over, the dive with fire, the pull-out, the launch.
Her way through the air comes first: speed, climb and turning over time. From it follow how far she banks and how many g she pulls, and those go into the score of her movement."""
import os, sys, time
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import show
from flight import Flight, HZ, FPS, G, keys, sm, spring, late
from rig import A, unit
from show import SLOW, HARD, PIVOT

FILM, PRE = 20., 16.                                                                       # seconds; and how long she circles before the film begins, until every spring has come to rest
rad, deg = np.radians, np.degrees; un = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


class Way:
    """speed (m/s), pull (how fast the way bends up, rad/s) and round (how fast it goes round, right positive) over time -> places, attitude, bank, g"""

    def __init__(s, speed, pull, round_, nose, end=FILM):
        t = s.t = np.arange(int((PRE + end) * HZ) + 1) / HZ - PRE; V, gd, pd, al = (keys(t, k) for k in (speed, pull, round_, nose)); z = PRE_I = int(PRE * HZ); it = lambda x: np.r_[0, np.cumsum((x[1:] + x[:-1]) / 2)] / HZ; g, h = it(gd), it(pd); s.climb = g; f = np.stack([-np.sin(h) * np.cos(g), np.sin(g), np.cos(h) * np.cos(g)], 1); v = f * V[:, None]; s.p = np.stack([it(v[:, k]) for k in range(3)], 1); s.p -= s.p[z]; s.v, s.V, s.heading = v, V, h
        a = np.gradient(v, 1 / HZ, axis=0) + A((0, G, 0)); left = np.stack([np.cos(h), 0 * h, np.sin(h)], 1); up = np.cross(f, left); b = np.arctan2(-(a * left).sum(1), (a * up).sum(1)); b = np.unwrap(b); s.bank = spring(spring(b, 5., .9), 9., .9); s.bank = np.interp(t + .26, t, s.bank)                # the spring's lateness taken back: she leans as the way bends
        c, n = np.cos(s.bank)[:, None], np.sin(s.bank)[:, None]; U = up * c - left * n; Lf = left * c + up * n; s.g = spring((a * U).sum(1) / G, 9., .9); al = rad(spring(al, 5., .9))[:, None]; F2, U2 = f * np.cos(al) + U * np.sin(al), U * np.cos(al) - f * np.sin(al); s.R = np.stack([Lf, U2, F2], 2)

    def at(s, x, t): return np.stack([np.interp(t, s.t, x[:, k]) for k in range(x.shape[1])], -1) if x.ndim == 2 else np.interp(t, s.t, x)


def play(way, score, a=0., b=FILM):
    """Her movement on that way, 60 pictures a second."""
    q = dict(score); q['bank'] = q['turn'] = 0.; f = Flight.__new__(Flight); import flight
    old = flight.keys; flight.keys = lambda t, k: k(t - PRE) if callable(k) else old(t - PRE, k)
    mixed = flight.mixed; flight.mixed = lambda t, k, tab: mixed(t - PRE, k, tab)
    try: q.update(bank=lambda t: deg(way.at(way.bank, t)), turn=lambda t: 1.15 * np.tanh(deg(way.at(way.bank, t)) / 50.) * way.soft(t), g=lambda t: 1 + 4.2 * np.tanh((way.at(way.g, t) - 1) / 4.2), speed=lambda t: way.at(way.V, t)); f.__init__(show.dragon(), PRE + b, q)
    finally: flight.keys, flight.mixed = old, mixed
    n = int(round((b - a) * FPS)); M = f.frames(PRE + a, PRE + b)[:n]; tt = a + np.arange(n) / FPS; i = np.round((tt + PRE) * HZ).astype(int); return f, M, way.R[i], way.p[i], tt, i


# ---------------------------------------------------------------------------------------------- the ground and the fog over it
rng = np.random.default_rng(7); LAT = rng.uniform(-1, 1, (256, 256))


def noise(x, y):
    i, j = np.floor(x).astype(int), np.floor(y).astype(int); u, v = x - i, y - j; u, v = u * u * u * (u * (6 * u - 15) + 10), v * v * v * (v * (6 * v - 15) + 10); g = lambda a, b: LAT[a & 255, b & 255]; return (g(i, j) * (1 - u) + g(i + 1, j) * u) * (1 - v) + (g(i, j + 1) * (1 - u) + g(i + 1, j + 1) * u) * v


def fbm(x, y, n=5, r=.5): return sum(r ** k * noise(x * 2 ** k + 17.3 * k, y * 2 ** k - 9.1 * k) for k in range(n))


class Land:
    def __init__(s, clear, middle):
        """clear: places (x, z) no rock may stand near."""
        s.clear = clear[::12]; s.mid = middle; s.R = []; k = 0
        while len(s.R) < 46 and k < 4000: k += 1; p = middle + rng.uniform(-1150, 1150, 2); r = rng.uniform(30, 85); d = np.linalg.norm(s.clear - p, axis=1).min(); s.R += [(p, r, rng.uniform(70, 150) * (r / 60) ** .5, rng.uniform(0, 99))] if d > r + 42 and all(np.linalg.norm(p - q[0]) > r + q[1] for q in s.R) else []

    def keep_clear(s, cam, p, m, far=380.):
        """No crag right behind her: she is brown and so are they. Looks along every line of sight past her, as far as it stays above the ground. m: the pictures it matters in."""
        d = un(p[m] - cam[m, :3]); G = np.concatenate([p[m] + d * f for f in np.arange(0, far, 9.)]); G = G[G[:, 1] > 15]; n = len(s.R); s.R = [q for q in s.R if not ((np.hypot(G[:, 0] - q[0][0], G[:, 2] - q[0][1]) < q[1] * .9 + 12) & (G[:, 1] < q[2] + 6)).any()]; print('crags', n, 'kept', len(s.R))

    def h(s, x, z, rocks=True):
        y = 5.0 * fbm(x / 95., z / 95.) + 1.1 * fbm(x / 14., z / 14., 4)
        if not rocks: return y
        for p, r, H, k in s.R:
            dx, dz = x - p[0], z - p[1]; d = np.hypot(dx, dz) / r; m = d < 1.6
            if m.any(): X, Q = x[m] + 9 * noise(x[m] / 40. + k, z[m] / 40.), z[m] + 9 * noise(x[m] / 40. - k, z[m] / 40.); a = d[m] * (1 + .30 * fbm(X / 26. + k, Q / 26., 4)); q = np.clip(1.15 - a, 0, 1); rid = sum(.5 ** i * (1 - np.abs(noise(X * 2 ** i / 21. + k, Q * 2 ** i / 21.)) * 1.7) for i in range(4)) / 1.9; e = q * q * (3 - 2 * q); y[m] += H * (.62 * e + .38 * q ** 1.7) * (.62 + .46 * rid) + 3.0 * np.sin((H * e) / 5.5 + 2 * noise(X / 30., Q / 30. + k)) * np.minimum(1, 5 * q)
        return y

    def crags(s, step=2.6):
        """Every crag as a finer sheet of its own; what lies outside its foot sinks into the ground."""
        P, F, o = [], [], 0
        for p, r, _, _ in s.R:
            n = int(2.9 * r / step) + 1; a = np.linspace(-1.45 * r, 1.45 * r, n); X, Zz = (v.ravel() for v in np.meshgrid(p[0] + a, p[1] + a, indexing='ij')); y0 = s.h(X, Zz, False); Y = s.h(X, Zz); I = np.arange(n * n).reshape(n, n); f = np.stack([I[:-1, :-1], I[:-1, 1:], I[1:, 1:], I[1:, :-1]], -1).reshape(-1, 4); high = (Y - y0) > .4; f = f[high[f].any(1)]; P.append(np.stack([X, np.where(high, Y, y0 - 2.), Zz], 1)); F.append(f + o); o += n * n
        return np.vstack(P), np.vstack(F)

    def sheet(s, mid, half, step, down=0., rocks=False):
        n = int(2 * half / step) + 1; a = np.linspace(-half, half, n); X, Zz = np.meshgrid(mid[0] + a, mid[1] + a, indexing='ij'); Y = s.h(X.ravel(), Zz.ravel(), rocks) - down; I = np.arange(n * n).reshape(n, n); F = np.stack([I[:-1, :-1], I[:-1, 1:], I[1:, 1:], I[1:, :-1]], -1).reshape(-1, 4); return np.stack([X.ravel(), Y, Zz.ravel()], 1), F


def burn(M, way_i, way, land, on, t):
    """Fire out of the mouth, puff by puff, 240 steps a second. -> where each picture's puffs begin, places, (size, age, seed, thickness, turn), lamps"""
    c = show.dragon(); r = c.rig; j = r.i('mouth_fire'); P0 = r.head[j] * c.size; D0 = r.dir('mouth_fire'); B = M; o = np.einsum('tab,b->ta', B[:, j, :, :3], P0) + B[:, j, :, 3]; d = un(np.einsum('tab,b->ta', B[:, j, :, :3], D0)); ov = np.gradient(o, 1 / FPS, axis=0); X = np.zeros((0, 3)); Vv = np.zeros((0, 3)); Q = np.zeros((0, 6)); out, lamps, frm = [], [], [0]; g = np.random.default_rng(5); sub = 4; dt = 1 / (FPS * sub)      # Q: age (s), life, seed, turn, spin, on the ground
    for k in range(len(B)):
        for u in range(sub):
            w = u / sub; k2 = min(k + 1, len(B) - 1); m = o[k] * (1 - w) + o[k2] * w; e = un(d[k] * (1 - w) + d[k2] * w); n = g.poisson(6.5 * on[k])
            if n: s = g.normal(size=(n, 3)) * .055; f = un(e + s) * (62 * g.uniform(.80, 1.06, n))[:, None] * (.75 + .25 * on[k]); X = np.vstack([X, m + e * g.uniform(0, .5, n)[:, None] + g.normal(size=(n, 3)) * .06]); Vv = np.vstack([Vv, ov[k] * .92 + f]); Q = np.vstack([Q, np.c_[g.uniform(0, dt, n), g.uniform(.75, 1.35, n), g.uniform(0, 1, n), g.uniform(0, 6.3, n), g.normal(size=n) * 1.6, np.zeros(n)]])
            if len(X):
                a = Q[:, 0:1]; Vv += dt * (-Vv * (.9 + 2.0 * np.minimum(a, .7)) + A((0, 7., 0)) * np.minimum(1, a * 2.2)); sc = 2.2 + 3 * a[:, 0]; tb = np.stack([noise(X[:, 1] / sc + q0, X[:, 2] / sc + k / 40.) for q0 in (0, 40, 80)], 1); Vv += dt * tb * 55 * np.minimum(1, a * 2) * (1 - .72 * Q[:, 5:6]); Vv -= dt * Q[:, 5:6] * (Vv * (.8, .8, .8) + A((0, 4.5, 0))); X += dt * Vv; Q[:, 0] += dt; Q[:, 3] += dt * Q[:, 4]; y = land.h(X[:, 0], X[:, 2]) + .35; hit = X[:, 1] < y
                if hit.any(): sp = np.linalg.norm(Vv[hit], axis=1); X[hit, 1] = y[hit]; an = g.uniform(0, 6.3, hit.sum()); Vv[hit] = Vv[hit] * (.35, 0, .35) + np.stack([np.cos(an), g.uniform(.05, .35, hit.sum()), np.sin(an)], 1) * (sp * .16)[:, None]; first = hit & (Q[:, 5] == 0); Q[first, 5] = 1; Q[first, 1] += np.where(g.uniform(size=first.sum()) < .30, g.uniform(1.6, 4.6, first.sum()), g.uniform(.2, 1.3, first.sum()))
                keep = Q[:, 0] < Q[:, 1]; X, Vv, Q = X[keep], Vv[keep], Q[keep]
        a = Q[:, 0] / Q[:, 1] if len(X) else np.zeros(0); size = .32 + 4.6 * (Q[:, 0] / 1.1) ** .72 if len(X) else a; out.append(np.c_[X, size, np.clip(a, 0, 1), Q[:, 2], np.where(Q[:, 0] < .06, .75, .62), Q[:, 3]] if len(X) else np.zeros((0, 8))); frm.append(frm[-1] + len(X)); L = []
        for lo, hi, pw in ((0, .12, 20e3), (.12, .4, 48e3), (.4, .8, 40e3)): m = (Q[:, 0] >= lo) & (Q[:, 0] < hi) if len(X) else np.zeros(0, bool); L.append((*(X[m].mean(0) + A((0, 1.5, 0))), pw * min(1., m.sum() / (1560 * (hi - lo)) * 1.4) * (1 + .12 * np.sin(k * 1.7) + .08 * np.sin(k * 2.9 + 1))) if m.sum() > 3 else (0, -500, 0, 0))
        lamps.append(L)
    F = np.vstack(out).astype('f4'); return dict([('fire.from', A(frm)), ('fire.at', F[:, :3]), ('fire.is', F[:, 3:]), ('lamp', A(lamps, 'f4'))])


# ---------------------------------------------------------------------------------------------- the two performances
def ways():
    a = Way(speed=[(1.6, 26), (3.4, 27.5), (5.4, 25), (7.2, 22.5), (9.0, 31), (11.6, 56), (13.2, 57), (16.0, 42), (20., 29)], pull=[(5.9, 0), (6.6, -.52), (7.7, -.52), (8.5, 0), (11.35, 0), (12.0, .60), (13.9, .60), (15.2, 0)], round_=[(5.6, -.28), (6.5, -.70), (7.6, -.64), (9.9, 0), (15.5, 0), (17., .10)], nose=[(5.6, 4), (7.5, 1), (11.3, 1), (12.4, 15), (14.4, 12), (16., 8)])
    a.soft = lambda t: 1 - .75 * sm((t - 6.4) / 1.2) * (1 - sm((t - 15) / 1.5)); T = 15.4                                    # how far head and wings steer into the turn; in the fall she steers no more
    b = Way(speed=[(-1, 26), (T - .5, 25), (T + 1.3, 22.5), (T + 3.2, 33), (T + 5, 46)], pull=[(T, 0), (T + .7, -.52), (T + 1.8, -.52), (T + 2.6, 0)], round_=[(T - .3, .22), (T + .6, .70), (T + 1.7, .64), (T + 4.0, 0)], nose=[(T - .3, 4), (T + 1.6, 1)]); b.soft = lambda t: 1 - .75 * sm((t - T - .5) / 1.2); b.T = T; return a, b


def over(T):
    """Tipping over into the dive, from second T: she looks first, gathers once with the wings, lets the inner one go, and falls out of the turn."""
    return dict(tuck=[(T + .65, 0), (T + 2.5, 1.)], lift=[(T - .7, 0), (T + .25, 9), (T + 1.6, 0)])


def scores(a, b):
    o = over(5.9); A_ = dict(rate=[(1.0, 0), (1.35, SLOW), (4.4, SLOW), (5.0, 0), (14.15, 0), (14.6, HARD)], force=[(1.0, 0), (1.9, 1.05), (3.3, 1.05), (4.7, 0), (14.05, 0), (15.0, 1.30), (17.5, 1.18)], beat=.80, tuck=[(6.5, 0), (8.6, 1.45), (9.9, 1.45), (10.9, 1.), (11.35, 1.), (12.75, 0.)], lift=[*o['lift'], (11.6, 0), (12.6, 12), (14.2, 6), (15., 0)], twist=[(11.5, 0), (12.5, -.16), (14.3, 0)], hold=[(0, 'glide'), (6.3, 'down', 1.3), (8.7, 'dive', 1.9), (10.6, 'aim', 1.1), (13.3, 'brace', 1.5), (16.2, 'climb', 2.2)], legs=[(0, 'trail'), (8.2, 'tuck', 1.8), (13.2, 'hang', 1.6), (16.4, 'climb', 2.2)], jaw=[(9.7, 2), (10.0, 11), (10.35, 11), (10.65, 37), (13.5, 35), (14.3, 4)], heat=[(9.3, 0), (10.35, 5), (10.6, 15), (13.5, 14), (14.8, 0)], throat=[(9.4, 0), (10.3, 1), (10.8, .7), (13.4, .6), (14.2, 0)])
    T = b.T; o = over(T); B_ = dict(rate=[(4.2, 0), (4.6, SLOW), (12.4, SLOW), (13., 0)], force=[(4.2, 0), (5.2, 1.), (11.1, 1.), (12.7, 0)], beat=.80, tuck=o['tuck'], lift=o['lift'], hold=[(0, 'glide'), (T + .4, 'down', 1.3), (T + 2.8, 'dive', 1.9)], legs=[(0, 'trail'), (T + 2.3, 'tuck', 1.8)]); return A_, B_


def shots(a, b, land):
    """Eye, what it looks at, width of the view, roll, brightness, for every picture."""
    t = np.arange(int(FILM * FPS)) / FPS; pa, pb = a.at(a.p, t), b.at(b.p, t); out = np.zeros((len(t), 9)); H = a.at(a.heading, t); fw, lf = np.stack([-np.sin(H), 0 * H, np.cos(H)], 1), np.stack([np.cos(H), 0 * H, np.sin(H)], 1); Y = A((0, 1., 0)); slow = lambda x, w=3.: (lambda q: np.stack([np.interp(t + 1.6 / w, t, q[:, k]) for k in range(3)], 1))(spring(np.repeat(x, HZ // FPS, 0), w, 1.)[::HZ // FPS])
    def put(m, eye, at, fov, roll=0., ev=0.): out[m] = np.c_[eye[m], at[m], np.broadcast_to(fov, len(t))[m], np.broadcast_to(roll, len(t))[m], np.broadcast_to(ev, len(t))[m]]
    s1 = t < 5.5; w = sm(t / 5.5)[:, None]; put(s1, pa + fw * (38 - 40 * w) - lf * (55 + 5 * w) + Y * (6 + 9 * w), pa + fw * 3 + lf * 3 + Y * 3.5, 60)
    s2 = (t >= 5.5) & (t < 8.7); i = int(5.5 * FPS); d = np.clip(t - 5.5, 0, None)[:, None]; go = d - .10 * d * d; put(s2, pa[i] - fw[i] * (50 - 21 * go) + lf[i] * (30 - 4 * go) + Y * (25 + 1.5 * d), pa + Y * 2. * (1 - sm(d / 1.6)), 61 - 17 * sm((t - 6.6) / 2.), 0., .15)
    k = int(np.argmin(np.where((t > 11) & (t < 16), pa[:, 1], 1e9))); low = pa[k]; e = low + fw[k] * 9 + lf[k] * 34; e = A((e[0], land.h(A([e[0]]), A([e[2]]))[0] + 3.2, e[2])); s3 = (t >= 11.5) & (t < 14.); aim = slow(pa + a.at(a.v, t) * .05, 9.); put(s3, np.tile(e, (len(t), 1)), aim, 40 + 22 * sm((t - 11.6) / 1.4)); vv = un(a.at(a.v, t)); s2b = (t >= 8.7) & (t < 11.5); w = sm((t - 8.7) / 2.8)[:, None]; bk = un(Y - vv * vv[:, 1:2]); put(s2b, pa + bk * (31 - 6 * w) + lf * (36 - 5 * w) + vv * (10 + 10 * w), pa - vv * (4 - 5 * w), 50)
    s4 = t >= 14.; w = sm((t - 14.) / 5.)[:, None]; put(s4, pa - fw * (52 - 26 * w) - lf * (22 + 26 * w) + Y * (-6 - 6 * w), slow(pa, 6.) + Y * (2.5 + 4.5 * sm((t - 14.4) / 2.) - 4.0 * sm((t - 17.7) / 1.8))[:, None] + fw * 4 * w, 55 + 5 * sm((t - 14.4) / 2.))
    sun = np.where(s1[:, None], -lf * .62 + Y * .36 + fw * .42, np.where(s2[:, None], lf[i] * .62 + Y * .50 - fw[i] * .40, np.where(s2b[:, None], lf * .70 + Y * .40 + fw * .20, np.where(s3[:, None], lf * .66 + Y * .36 + fw * .30, -lf * .55 + Y * .36 - fw * .50)))); return out, sun, low


def framing(cam, BA, BB, t):
    """Where they are in the picture, before anything is drawn: left, right, bottom, top in hundredths of the picture, and how far away."""
    r = show.dragon().rig; H = np.asarray(r.head) * show.dragon().size
    for i in range(0, len(t), 15):
        e, at = cam[i, :3], cam[i, 3:6]; z = un(at - e); x = un(np.cross(z, A((0, 1., 0)))); y = np.cross(x, z); f = 50 / np.tan(rad(cam[i, 6] / 2)); s = f'{t[i]:5.2f}'
        for n, B in (('a', BA), ('b', BB)): p = np.einsum('jab,jb->ja', B[i, :, :, :3], H) + B[i, :, :, 3] - e; d = p @ z; q = p[d > 1]; d = d[d > 1]; u, v = (50 + f * (q @ x) / d, 50 + f * (q @ y) / d * 16 / 9) if len(d) else (A([999]), A([999])); s += f'  {n} {u.min():5.0f} {u.max():5.0f} | {v.min():5.0f} {v.max():5.0f} at {np.linalg.norm(p, axis=1).mean():4.0f} m' if u.min() < 100 and u.max() > 0 and v.min() < 100 and v.max() > 0 else f'  {n} unseen'
        print('FRAME', s)


def main(out):
    t0 = time.time(); a, b = ways(); S = scores(a, b); fa, MA, RA, pa, t, ia = play(a, S[0]); fb, MB, RB, pb, _, ib = play(b, S[1]); print('moved', round(time.time() - t0), 's', flush=True)
    low = a.p[(a.t > 10) & (a.t < 17), 1].min(); a.p[:, 1] += 11. - low; pa = pa + A((0, 11. - low, 0)); k = np.argmin(np.where(a.t > 10, a.p[:, 1], 1e9)); mid = a.p[k, [0, 2]]; land = Land(np.vstack([a.p[int(PRE * HZ):][:, [0, 2]]]), mid); high = a.at(a.p, 0.)[1]
    # the second one is where each shot wants her: far across the circle, then coming down past the first
    land.keep_clear(shots(a, b, land)[0], pa, (t >= 5.5) & (t < 11.5)); cam, sun, lowp = shots(a, b, land); off = np.zeros((len(t), 3)); H = a.at(a.heading, t); lf = np.stack([np.cos(H), 0 * H, np.sin(H)], 1); fw = np.stack([-np.sin(H), 0 * H, np.cos(H)], 1); j = int(2.5 * FPS); off[t < 14] = pa[j] + lf[j] * 150 + fw[j] * 34 + A((0, -4., 0)) - pb[j]; j = int(17.4 * FPS); off[t >= 14] = pa[j] + lf[j] * 34 + fw[j] * 92 + A((0, 27., 0)) - pb[j]; pb = pb + off
    BA, BB = show.world(MA, RA, pa), show.world(MB, RB, pb); on = np.interp(t, [10.55, 10.75, 13.35, 13.6], [0, 1, 1, 0]); fire = burn(BA, ia, a, land, on, t); print('burnt', round(time.time() - t0), 's, puffs at most', np.diff(fire['fire.from']).max(), flush=True)
    dist = lambda p: np.linalg.norm(p - cam[:, :3], axis=1); lev = lambda p: np.where(dist(p) < 75, 0, np.where(dist(p) < 170, 1, 2)); P1, F1 = land.sheet(mid, 1500, 7.5, .0); P2, F2 = land.sheet(mid, 150, 1.0); P1[(np.abs(P1[:, 0] - mid[0]) < 140) & (np.abs(P1[:, 2] - mid[1]) < 140), 1] -= 4; P3, F3 = land.crags(); land_ = (np.vstack([P1, P2, P3]), np.vstack([F1, F2 + len(P1), F3 + len(P1) + len(P2)])); n = 180; g = np.linspace(-2600, 2600, n); X, Zz = np.meshgrid(mid[0] + g, mid[1] + g, indexing='ij'); I = np.arange(n * n).reshape(n, n); dk = np.stack([X.ravel(), 44 + 7 * fbm(X.ravel() / 130, Zz.ravel() / 130, 3), Zz.ravel()], 1); dF = np.stack([I[:-1, :-1], I[:-1, 1:], I[1:, 1:], I[1:, :-1]], -1).reshape(-1, 4)
    framing(cam, BA, BB, t); print('ROLL', *(f'{x:.2f}:{deg(a.at(a.bank, x)):.0f}' for x in np.arange(5.5, 11, .25)), 'fastest', round(np.abs(np.gradient(deg(a.bank), 1 / HZ)).max()), 'degrees a second')
    np.savez(out, **{'a.B': BA, 'a.level': lev(pa), 'a.heat': fa.heat[ia], 'b.B': BB, 'b.level': lev(pb), 'b.heat': fb.heat[ib], 'cam': cam, 'sun': sun, 'fog': A((.0038, 17., .00034)), 'land.P': land_[0].astype('f4'), 'land.F': land_[1], 'deck.P': dk.astype('f4'), 'deck.F': dF, **fire})
    print('start height', round(high), 'lowest', lowp.round(1), 'g at most', a.g[a.t > 0].max().round(2), 'least', a.g[a.t > 0].min().round(2)); [print('t', x, 'height', a.at(a.p, x)[1].round(), 'climb', deg(a.at(a.climb, x)).round(), 'bank', deg(a.at(a.bank, x)).round(), 'g', a.at(a.g, x).round(2), 'speed', a.at(a.V, x).round()) for x in np.arange(0, 20.1, 1.)]; print('SCENE', len(t), 'pictures', round(time.time() - t0), 's', flush=True)


if __name__ == '__main__': main(sys.argv[1])
