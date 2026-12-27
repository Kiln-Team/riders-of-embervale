# SPDX-License-Identifier: MIT
"""The Fell Critter Queen under the dragon: where any point of her goes at a second of the gap. For the film's queen and for my own simple one alike:
  q = queen.Queen('.../end/queen.npz'); P1 = q.press(P0, t)      P0: (n, 3) points of the queen as she stands before the strike (posed by her own clip), metres, x y z of the stage; t: the gap's second
Before the strike she only stands a little further back (`stand`), so that the feet come down on her. Then she is pressed flat under feet, breast, neck and chin, swells out to the sides and behind, is pushed along, shakes, and where the jaws hold her she is drawn out until it tears; a hole stays.
Needs nothing but numpy."""
import numpy as np
A = np.asarray
sm = lambda x: (lambda t: t * t * t * (t * (6 * t - 15) + 10))(np.clip(x, 0, 1))

SINK = .38      # metres: how high the fold stands over the tips of the upper teeth (between coarse points it is less)


class Queen:
    def __init__(s, src): z = np.load(src) if isinstance(src, str) else src; s.z = {k: A(z[k]) for k in ('t', 'flat', 'shove', 'feet', 'on', 'bite.at', 'bite.pull', 'bite.hole', 'strike', 'stand', 'drag', 'kicks', 'low', 'splat', 'grip', 'mouth', 'hold') if k in z}

    def now(s, k, t): v = s.z[k]; i = np.clip(np.interp(t, s.z['t'], np.arange(len(s.z['t']))), 0, len(v) - 1.001); j = int(i); return v[j] * (1 - i + j) + v[j + 1] * (i - j)

    def press(s, P, t):
        P = A(P, float) + s.z['stand']; T0 = float(s.z['strike']); u = t - T0
        if u <= 0: return P
        x, y, z = P[:, 0].copy(), P[:, 1].copy(), P[:, 2].copy(); c = float(s.now('flat', t)); tall = np.maximum(y - 2.7, 0); y = y - tall * min(1.15 * c, .93); x = x + np.sign(x) * tall * .22 * c      # what she held up is folded down first
        up = np.clip(y, 0, None); w = sm((z + 6.5) / 2.) * (1 - .93 * sm((z + .7) / 2.3)); squeeze = 1 - c * w * .58
        y1 = np.where(y > 0, up * squeeze, y); belly = np.sin(np.pi * np.clip(up / 5.5, 0, 1)) ** .5 * .5 + .5; x1 = x * (1 + .62 * c * w * belly); back = sm((z + .3) / 2.8); y1 = y1 * (1 + .26 * c * back * (1 - .5 * sm((z - 1.) / 3.))); x1 = x1 * (1 + .30 * c * back); z1 = z + 1.7 * c * back - .9 * c * sm((-z - 1.) / 3.)
        j = np.exp(-1.9 * u) * min(u / .08, 1.); y1 = y1 + np.where(y > 0, 1, 0) * up / 4. * .55 * j * np.sin(2 * np.pi * (1.9 * u - .085 * (z + 2))); x1 = x1 + np.sign(x) * np.minimum(np.abs(x) / 2.5, 1) * .30 * j * np.sin(2 * np.pi * (2.3 * u - .07 * (z + 2)) + .8)
        if 'splat' in s.z:                                                                   # the blow itself: for a moment she is a flat cake, far wider than she ever was; until the hunter sees her, her hind end stays low, so that one looks over it at the jaws
            e = float(s.now('splat', t)); f = 1 - .46 * e - .30 * float(s.now('low', t)) * sm((z1 - 1.6) / 2.2); y1 = np.where(y > 0, y1 * f, y1); r_ = .45 * e * np.clip(up / 1.2, .25, 1); x1 = x1 * (1 + r_); z1 = z1 * (1 + .8 * r_)
        z1 = z1 + float(s.now('shove', t)); Q = np.stack([x1, y1, z1], 1)
        for f in s.now('feet', t):                                                       # x, y (how high the sole is), z, how hard it presses
            r2 = ((Q[:, 0] - f[0]) ** 2 + (Q[:, 2] - f[2]) ** 2) / 1.05 ** 2; g = np.exp(-r2 ** 1.5) * f[3]; Q[:, 1] = np.where(y > .05, Q[:, 1] * (1 - g) + np.minimum(Q[:, 1], np.maximum(f[1] - .1, .1)) * g, Q[:, 1])
        for f in s.now('on', t):                                                         # breast, neck and chin lie on her: x, how low, z, how broad
            r2 = ((Q[:, 0] - f[0]) ** 2 + (Q[:, 2] - f[2]) ** 2) / f[3] ** 2; top = f[1] + .45 * f[3] * r2; d = (Q[:, 1] - top) / .18; low = Q[:, 1] - .18 * np.logaddexp(0, d); Q[:, 1] = np.where((r2 < 4) & (y > .05), np.maximum(low, np.minimum(Q[:, 1], .12 * y)), Q[:, 1])
        for at, pull, hole in zip(s.z['bite.at'], s.now('bite.pull', t), s.now('bite.hole', t)):
            first = 'kicks' in s.z and np.allclose(at, s.z['bite.at'][0]);      # the great bite: a whole tent of skin goes up with the jaws
            r = np.linalg.norm((Q - at) * ((1, .45, 1) if first else 1.), axis=1); g = np.exp(-(r / (1.15 if first else .75)) ** 2)[:, None]; tall = np.exp(-(r / (.62 if first else .42)) ** 2)[:, None]; Q = Q + pull * (.35 * g + .47 * tall + .18 * np.exp(-(r / 2.) ** 2)[:, None] * np.clip(P[:, 1:2] / 1.5, 0, 1)); Q[:, 1] -= .75 * hole * np.exp(-(r / .8) ** 2) * (Q[:, 1] > .3)
        # ---- blows run through her: (second, x y z, how hard, how broad): a pit under the blow, a wall round it, and a wave that runs outwards and dies
        for m, (t0, kx, ky, kz, how, wide) in enumerate(s.z.get('kicks', ())):
            v = t - t0
            if v <= 0 or v > 1.9: continue
            mouth = m == 1; g = float(s.now('grip', t)) if mouth and 'grip' in s.z else 0.; dx, _, dz = s.now('bite.pull', t)[0] if mouth else (0, 0, 0); X_, Z_ = Q[:, 0] - kx - dx * (v < 1.4), Q[:, 2] - kz - dz * (v < 1.4); r = np.hypot(X_, Z_) / wide; soft = np.clip(y / 1.2, 0, 1); hold = max(np.exp(-max(v - .06, 0) / (.13 if mouth else .28)), .0); ring = max(np.exp(-max(v - .08, 0) / .30), .62 * g); push = min(v / .022, 1.) * how; pit = np.exp(-(r / .62) ** 2); wall = np.exp(-((r - 1.15) / .38) ** 2)
            Q[:, 1] += soft * push * wide * (-.40 * hold * pit * (Q[:, 1] > .2) + .32 * ring * wall); out = np.stack([X_, Z_], 1) / (r * wide + .2)[:, None]; Q[:, [0, 2]] += out * (soft * push * ring * wide * .26 * wall)[:, None]
            Q[:, 1] += soft * how * .20 * wide ** .5 * np.exp(-v / .30) * np.exp(-r / 3.) * np.sin(2 * np.pi * (3.4 * v - .42 * r)) * sm((3.4 * v - .42 * r) / .25)
            if g > 0: f = g * soft * np.exp(-(r * wide / .55) ** 2); Q[:, 1] += .42 * f; Q[:, 0] -= .42 * f * X_; Q[:, 2] -= .30 * f * Z_      # a thick fold of her stands up between the jaws
        if 'kicks' in s.z:                                                                   # her hind end and what is left of her feelers whip up after the body has struck, and slap down
            v = t - s.z['kicks'][0][0] - .02; b = 0 if v <= 0 else np.sin(np.pi * min(v / .42, 1.)) + .28 * np.sin(np.pi * np.clip((v - .42) / .26, 0, 1)); Q[:, 1] += b * (1.7 * sm((P[:, 2] - 1.3) / 2.2) ** 1.5 * (y > -.2) + 1.5 * sm((P[:, 1] - 5.3) / 1.) * (1 - sm((P[:, 2] - .8) / 1.)))
        if 'drag' in s.z:                                                                    # and the jaws drag her whole body along, what is far from them a little later
            at = s.z['bite.at'][0]; far = np.minimum(np.linalg.norm(Q[:, [0, 2]] - at[[0, 2]], axis=1), 7.); L = np.linspace(0, 7., 8); D = np.stack([s.now('drag', t - .013 * l) for l in L]); Q[:, 0] += np.interp(far, L, D[:, 0] * np.linspace(1, .72, 8)); Q[:, 2] += np.interp(far, L, D[:, 1] * np.linspace(1, .72, 8)); Q[:, 1] += .16 * np.abs(D[0, 0]) * np.clip(y / 2., 0, 1) * np.sin(np.clip(Q[:, 0] * np.sign(D[0, 0] + 1e-9) / 3., -1, 1) * np.pi / 2)
        g = float(s.now('hold', t)) if 'hold' in s.z else 0.
        if g > .01:                                                                          # whatever queen it is, thick or thin at that place: between the jaws her flesh stands up until the upper teeth are in it
            U, V, S = s.now('mouth', t); d = (V - U)[[0, 2]]; long = np.linalg.norm(d); d = d / long; c = np.array((-d[1], d[0])); c = c if c @ (S - V)[[0, 2]] > 0 else -c; tilt = np.clip((S - V)[1] / max(np.linalg.norm((S - V)[[0, 2]]), .1), -1, 1)      # along the mouth, across it, and how far the head leans over
            G = Q[:, [0, 2]] - U[[0, 2]]; e, x = G @ d, G @ c; r = np.hypot(e - np.clip(e, 0, long), x); K, X = np.linspace(-.1, long + .1, 9), np.linspace(-.6, .6, 9); m = r < 1.6
            have = np.array([[(Q[m, 1] - 4. * ((e[m] - a) ** 2 + (x[m] - b) ** 2)).max() for b in X] for a in K]); lack = np.clip(U[1] + np.clip(K, 0, long)[:, None] / long * (V[1] - U[1]) + tilt * np.clip(X, -.35, .35) + SINK - have, 0, 1.2)
            a, b = np.clip((e - K[0]) / (K[1] - K[0]), 0, 7.999), np.clip((x - X[0]) / (X[1] - X[0]), 0, 7.999); i, j = a.astype(int), b.astype(int); a, b = a - i, b - j; on = lambda F: (F[i, j] * (1 - a) + F[i + 1, j] * a) * (1 - b) + (F[i, j + 1] * (1 - a) + F[i + 1, j + 1] * a) * b
            Q[:, 1] += g * on(lack) * (.80 / (1 + (r / .58) ** 6) + .20 * np.exp(-(r / 1.2) ** 2)) * np.clip(Q[:, 1] / np.maximum(on(have), .3), 0, 1) ** 1.3
        return Q


def simple(n=64, m=40):
    """A body of her size, as high and as long as the game's own along the middle: 4.6 m wide, almost 7 high, low behind; she looks towards -z, where the dragon comes from."""
    u = np.linspace(0, 1, n); z = -3.0 + 6.9 * (u + .03 * np.sin(2 * np.pi * u)); e = np.sqrt(np.clip(1 - (2 * u - 1) ** 10, 0, 1)); top = np.interp(z, (-3.0, -2.3, -1.2, .2, 1.3, 2.0, 2.7, 3.5, 3.9), (4.6, 5.3, 5.8, 6.7, 6.0, 4.6, 2.4, 1.0, .6)) * e + .02; half = np.interp(z, (-3.0, -1.5, 1.5, 3.0, 3.9), (1.7, 2.3, 2.4, 1.7, .9)) * e + .02
    a = np.linspace(-.5 * np.pi - .55, .5 * np.pi + .55, m); X = np.sin(a) * (1 + .10 * np.cos(2 * a)); Y = np.maximum((np.cos(a) + .45) / 1.45, 0); ring = 1 + .035 * np.cos(z * 2 * np.pi / 1.05)[:, None]; P = np.stack([half[:, None] * X[None] * ring, top[:, None] * Y[None] ** .85 * ring, np.repeat(z[:, None], m, 1)], -1).reshape(-1, 3)
    I = np.arange(n * m).reshape(n, m); return P, np.stack([I[:-1, :-1], I[1:, :-1], I[1:, 1:], I[:-1, 1:]], -1).reshape(-1, 4)
