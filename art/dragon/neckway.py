# SPDX-License-Identifier: MIT
"""How a long, heavy neck goes from one shape into another. standing.py works the neck out backwards, from where the mouth is to be, at every moment anew: right for a bite and for standing still, but on a long way all its joints then start, hurry and stop together, and it turns like a stiff
pole. Here the shapes are worked out that way only at a few moments (`Shapes`), and between them each joint goes by itself: later than the one before it (`lags`), as a weight on a spring of its own, the head quick, the root of the neck slow, a little too far and back. So a movement runs through the
neck, the head goes in arcs, and the bow travels instead of growing.
A row is 27 numbers, degrees to the ground: 12 joints up, 12 to the left, the head up, left, right ear down."""
import numpy as np
import standing as S
from flight import HZ, late, sm, spring
from ground import fk, rad, deg, stretch
from rig import A, lean_left, nose_up, to_left

J = np.arange(12)
QUICK = np.r_[np.interp(J, (0, 11), (5.2, 9.0)), np.interp(J, (0, 11), (4.6, 8.4)), 10., 9.5, 7.]          # rad/s, each joint's own spring
DAMPED = np.r_[np.full(12, .80), np.full(12, .74), .78, .72, .9]


def lags(each=.07, first='head', look=None):
    """Seconds each of the 27 comes later than the first of them. first 'head': she looks, the neck follows, its root last; 'root': the root heaves and the head is taken along last."""
    j = (11 - J if first == 'head' else J) * each; h = 0. if first == 'head' else 12 * each; h = h if look is None else look; return np.r_[j, j, h, h, h + .05]


def root_of(state):
    """Where the root of her neck is in the middle of one of her states."""
    f, P = S.STATES[state][:2]; V = {**S.BASE, **f(np.arange(0, P, .05))}; m = lambda k: float(np.mean(A(V[k], float))); high = m('high'); bed = 2.43 - m('sunk') - .9 * np.sin(rad(m('pitch'))); high = bed + .05 * np.logaddexp(0, (high - bed) / .05)
    return A((m('side'), high, S.PIVOT[2] + m('ahead'))) + to_left(m('yaw')) @ nose_up(m('pitch')) @ lean_left(-m('roll')) @ S.at_rest('neck_001')


def shape(root, neck, bend, mouth, look):
    """The neck that has her mouth there, as standing.py works it out for somebody who stands still."""
    root, mouth, look = A(root, float)[None], A(mouth, float)[None], A(look, float)[None]; HU, HL, HR = look.T; e, l = rad(HU + 6), rad(HL); M = S.MOUTH; my, mz = M[1] * np.cos(e) + M[2] * np.sin(e), M[2] * np.cos(e) - M[1] * np.sin(e); d = mouth - np.stack([mz * np.sin(l), my, mz * np.cos(l)], 1) - root; ln = np.linalg.norm(d, axis=1); m, soft = .91 * S.Ln.sum(), .06 * S.Ln.sum(); short = np.where(ln < m, ln, m + soft * np.tanh(np.maximum(ln - m, 0) / soft)); skull = root + d / ln[:, None] * short[:, None]
    to = deg(np.arctan2(skull[:, 0] - root[:, 0], skull[:, 2] - root[:, 2])); y = to[:, None] * np.interp(J, (0, 4, 11), (.55, 1., 1.))[None] + (HL - to)[:, None] * sm((J - 5.) / 7.)[None] + A(bend, float); loose = np.ones((1, 12)); a, y = stretch(root, A(neck, float)[None], y, S.Ln, skull, np.ones(1), 8, loose)[:2]; a, y, miss = S.lifted(root, a, y, skull, loose, lambda x, z: 0 * x); return np.r_[a[0], y[0], look[0]]


def through(t, K):
    """Through its keys (second, row), never beyond them, still at both ends and wherever it turns round. t: (time, 27), for each number its own."""
    x = A([k[0] for k in K], float); Y = A([k[1] for k in K], float); h = np.diff(x); d = np.diff(Y, axis=0) / h[:, None]; m = np.zeros_like(Y)
    for i in range(1, len(x) - 1): w1, w2 = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]; same = d[i - 1] * d[i] > 0; m[i] = np.where(same, (w1 + w2) / (w1 / np.where(same, d[i - 1], 1) + w2 / np.where(same, d[i], 1)), 0)
    t = np.clip(t, x[0], x[-1]); i = np.clip(np.searchsorted(x, t, 'right') - 1, 0, len(x) - 2); c = np.arange(Y.shape[1])[None]; H = h[i]; u = (t - x[i]) / H; return Y[i, c] * (1 + 2 * u) * (1 - u) ** 2 + m[i, c] * H * u * (1 - u) ** 2 + Y[i + 1, c] * u * u * (3 - 2 * u) - m[i + 1, c] * H * u * u * (1 - u)


def leans(X, much=.055):
    """The head tilts a little into the turn it makes."""
    v = np.gradient(X[:, 25]) * HZ; return np.clip(spring(v * much, 6., 1.), -10, 10)


def breath(b, up=.7):
    """What a breath does to the neck, from its root out: b between 0 and 1."""
    return np.stack([late(b, .05 * j) * up * v for j, v in zip(J, np.interp(J, (0, 3, 7, 11), (1., .6, -.3, -.5)))], 1)


LOOPS = {}


def loop(name, K, lag, b=None, soft=1.):
    """A state's neck: K: keys (second, row) that come round again after its seconds P."""
    P = S.STATES[name][1]; n = int(round(P * HZ)); K = [(k[0] + j * P, k[1]) for j in range(-3, 4) for k in sorted(K, key=lambda k: k[0])]; t = (np.arange(-2 * n, n) / HZ)[:, None] - lag[None]; X = spring(through(t, K), QUICK * soft, DAMPED); X[:, 26] += leans(X); X = X[2 * n:]
    if b is not None: X[:, :12] += np.stack([np.roll(b(np.arange(n) / HZ), int(.05 * j * HZ)) * v for j, v in zip(J, .7 * np.interp(J, (0, 3, 7, 11), (1., .6, -.3, -.5)))], 1)
    LOOPS[name] = X; return X


def of_loop(name, t): X = LOOPS[name]; return X[np.round(t * HZ).astype(int) % len(X)]


def goes(T, end, a, b, K, lag, soft=1., home=.6):
    """Out of one state into another. a, b: their necks at every moment; K: keys (second, row, or 'A' and 'B')."""
    i0, i1 = int(np.argmin(np.abs(T))), int(np.argmin(np.abs(T - end))); A0, B1 = a[i0], b[i1]; row = lambda k: A0 if isinstance(k, str) and k == 'A' else B1 if isinstance(k, str) and k == 'B' else k; K = [(k[0], row(k[1])) for k in K]; t0, t1 = K[0][0], K[-1][0]
    if K[0][0] > 0: K = [(0., A0)] + K if np.any(K[0][1] != A0) else K
    X = spring(through(T[:, None] - lag[None], K), QUICK * soft, DAMPED, start=A0); X[:, 26] += leans(X); X = X + (a - A0) * (1 - sm((T - .1) / 1.2))[:, None] + (b - B1) * sm((T - end + 1.) / 1.)[:, None]; w = sm((T - end + home) / home)[:, None]; X = X * (1 - w) + b * w; return np.where((T <= 0)[:, None], a, np.where((T >= end)[:, None], b, X))


def lies(X, root, there, w):
    """The head lies on the ground (w: 0 to 1) while the neck still comes down behind it, or already goes up. there: the row with the head where it lies."""
    e = lambda R: fk(root, rad(R[:, :12]), rad(R[:, 12:24]), S.Ln)[:, -1]; g = e(X); g = g + (e(there) - g) * w[:, None]; a, y, _ = stretch(root, X[:, :12], X[:, 12:24], S.Ln, g, np.ones(len(X)), 5, np.ones((len(X), 12))); on = w[:, None] > 0; X = X.copy(); X[:, :12], X[:, 12:24] = np.where(on, a, X[:, :12]), np.where(on, y, X[:, 12:24]); return X


def told(X, root, level=lambda x, z: 0 * x):
    """-> what standing.py goes on with; the neck lies on the ground and not in it."""
    a, y = X[:, :12].copy(), X[:, 12:24].copy(); a, y, _ = S.lifted(root, a, y, fk(root, rad(a), rad(y), S.Ln)[:, -1], np.ones((len(X), 12)), level); return a, y, X[:, 24], X[:, 25], X[:, 26]


def wave(T, period, times, each, size, wide=1.6, first='head'):
    """A bump that runs through the neck at these seconds: the joints ahead of it rise, those behind it sink, so both ends stay where they are. -> degrees for the 12 joints up."""
    X = np.zeros((len(T), 12))
    for x in times:
        d = T - x if period is None else (T - x + 1.) % period - 1.; at = d / each; at = 11 - at if first == 'head' else at; g = (J[None] - at[:, None]) / wide; X -= size * g * np.exp(.5 - .5 * g * g)
    return X


def whips(NA, NY, look, root, each=.035, hold=None, bump=0., own=None, first='root'):
    """What standing.py worked out, but each joint a little later than the one before it: a toss begins in the root and whips up to the head. hold: 0 to 1, how much the head keeps its place (in the water, in the trough). own: 0 to 1, how much of all this counts (0 where the next clip takes over)."""
    lag = (J if first == 'root' else 11 - J) * each; h = lag.max() * (.5 if first == 'root' else 0.); A0, Y0 = (np.stack([late(v[:, j], lag[j]) for j in J], 1) for v in (NA, NY)); L = np.stack([late(v, h) for v in look.T], 1); o = own[:, None]
    A0, Y0, L = NA + (A0 - NA + bump) * o, NY + (Y0 - NY) * o, look + (L - look) * o * (1 - hold[:, None]); a, y, _ = stretch(root, A0, Y0, S.Ln, fk(root, rad(NA), rad(NY), S.Ln)[:, -1], np.maximum(hold, 1 - own), 4, np.ones((len(NA), 12))); return a, y, *L.T
