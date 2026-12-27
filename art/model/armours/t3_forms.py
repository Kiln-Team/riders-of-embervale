"""The giant's face and hand as heights over a surface, numbers only: the model (t3.py) and the painter (t3_paint.py) read the same drawing.
Lengths in centimetres of a man's own head and hand; FACE and HAND say how much larger the giant is."""
import numpy as np

FACE, HAND = .0315, .047                                    # metres on the horse for one centimetre on a man
pi = np.pi


def ss(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def bump(x, s):
    return np.exp(-.5 * (x / s) ** 2)


def blob(u, v, cu, cv, ru, rv):
    return np.exp(-.5 * (((u - cu) / ru) ** 2 + ((v - cv) / rv) ** 2))


def seg(u, v, a, b):
    """Distance to the line a-b and the place along it, 0 to 1."""
    a, b = np.asarray(a, float), np.asarray(b, float); d = b - a; t = np.clip(((u - a[0]) * d[0] + (v - a[1]) * d[1]) / (d @ d), 0, 1); return np.hypot(u - a[0] - t * d[0], v - a[1] - t * d[1]), t


def poly(u, v, P):
    """The same along a line of several points."""
    best, at = np.full(np.shape(u), 99.), np.zeros(np.shape(u)); n = len(P) - 1
    for i in range(n):
        d, t = seg(u, v, P[i], P[i + 1]); m = d < best; best = np.where(m, d, best); at = np.where(m, (i + t) / n, at)
    return best, at


# ---------------------------------------------------------------- the face. u to the horse's left, v up; 0, 0 between the brows
EYE = (3.15, -1.75); CY = -2.5; VIS = 6.5; ROW = 1.95      # the eye, the middle of the rings of curls, where they begin, how far apart


def _bow(P, n=22):
    P = np.asarray(P, float); Q = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]]); out = []
    for k in range(len(P) - 1):
        t = np.linspace(0, 1, n // (len(P) - 1) + 1, endpoint=False)[:, None]; a, b, c, d = Q[k:k + 4]; out.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t ** 2 + (-a + 3 * b - 3 * c + d) * t ** 3))
    return np.vstack(out + [P[-1:]])


STACHE = _bow([(.10, -6.10), (1.5, -6.15), (3.0, -6.95), (4.1, -8.2), (5.3, -8.7), (6.0, -8.2)])


def rho(u, v):
    """Distance from the face's middle in the measure of the rings, and the angle: 0 straight down, + to the left."""
    d = v - CY; y = np.where(d > 0, d / .62, d / .98); return np.hypot(u, y), np.arctan2(u, -y)


def curls(u, v, r=None, th=None):
    """Beard and hair as rings of snail curls round the face: (height 0 to 1, distance from the curl's middle 0 to 1, angle in it, a number for each)."""
    if r is None:
        r, th = rho(u, v)
    i = np.maximum(np.round((r - VIS - ROW * .5) / ROW), 0); R0 = VIS + ROW * (i + .5); n = np.maximum(np.round(2 * pi * R0 * .93 / (ROW * 1.04)), 6); s = th / (2 * pi) * n + .5 * (i % 2); k = np.round(s)
    x = (s - k) / n * 2 * pi * R0 * .93; y = r - R0; d = np.hypot(x, y) / (ROW * .56); return np.sqrt(np.clip(1 - d ** 2, 0, 1)), d, np.arctan2(y, x), i * 97 + (k % n)


def face(u, v, fine=False):
    """Height in centimetres. fine: with what only the picture shows."""
    u, v = np.asarray(u, float), np.asarray(v, float); a = np.abs(u); r, th = rho(u, v)
    h = 2.3 * np.sqrt(np.clip(1 - (u / 9.5) ** 2, .02, 1)) + .5 * blob(u, v, 0, 2.2, 5, 2)
    h = h + 1.25 * bump(v - (-.75 + .42 * a - .031 * np.maximum(a - 1.6, 0) ** 2.2), .62) * ss(.1, 1.4, a) * ss(7.2, 5, a) + .50 * blob(a, v, .95, -.2, .45, .8) - .45 * blob(u, v, 0, .1, .30, .9)       # heavy brows, low between the eyes
    h = h - 1.55 * blob(a, v, EYE[0], EYE[1] - .1, 1.75, 1.05)                                          # the hollow, the ball in it, the lids
    x, y = (a - EYE[0]) / 1.62, (v - EYE[1] + .10 * (a - EYE[0])) / .78; e = x * x + np.abs(y) ** 1.7; h = h + 1.15 * np.exp(-.9 * e) + .42 * bump(np.sqrt(e) - 1.12, .16) * (1.02 + .23 * np.tanh(y * 3))
    h = h - 2.6 * ss(1.0, .72, e)                                                                          # and through it: the eyes were of stone
    nose = ss(.6, -.6, v) * ss(-5.75, -5.05, v); prof = .95 + 2.15 * ss(-.2, -4.9, v) ** 1.25; w = .62 + .42 * ss(-1, -4.8, v)
    h = h + nose * prof * np.exp(-(a / w) ** 2.4) + nose * .9 * np.exp(-(a / (w * 2.3)) ** 2) + 1.25 * blob(a, v, 1.42, -4.72, .52, .55)
    h = h + .75 * blob(a, v, 5.0, -3.6, 1.7, 1.2) - .55 * blob(a, v, 4.0, -6.0, 1.2, 1.3)                  # cheekbones, hollow cheeks
    d, _ = seg(a, v, (1.9, -4.4), (3.7, -6.7)); h = h - .30 * bump(d, .28) * (v < -3)
    h = h + .75 * blob(u, v, 0, -8.05, 1.9, .55) + .45 * blob(u, v, 0, -6.95, 1.6, .35) - 1.5 * bump(v + 7.42 - .05 * a, .26) * ss(2.7, 1.7, a)                # lips, a little open
    c, dd, an, _ = curls(u, v, r, th); b = ss(VIS - .25, VIS + .35, r); hair = 1.75 + .35 * ss(9, 13, r) * 0 + 1.05 * c
    h = h * (1 - b) + (hair * np.sqrt(np.clip(1 - (u / 21) ** 2, .1, 1))) * b
    d, t = poly(a, v, STACHE); m = .95 * (1 - .55 * t ** 1.5) * ss(-.25, .12, t + .1); k = 2.25 + 1.55 * np.sqrt(np.clip(1 - (d / m) ** 2, 0, 1)) * (1 - .25 * t); h = np.where(d < m, np.maximum(h, k), h)          # the moustache
    return h


def edge(th, seed=4):
    """How far the plate goes, in the rings' measure: three rings of curls, scalloped; the right temple is broken off."""
    a = np.abs(th); out = VIS + ROW * (2.0 + 1.0 * ss(.55, 1.0, a) * ss(2.35, 1.9, a)); return out + .22 * np.cos(th * 21)


ARCH, RAIL = .098, .116                                    # one arch of the comb that carries the crest, and how high over the skin the rail runs


def arcade(L, h):
    """The arena's arches, pierced through the comb: distance to the nearest hole, + on the metal."""
    x = np.abs((np.asarray(L) / ARCH) % 1 - .5) * ARCH; return np.where(h < .060, np.maximum(x - .033, .028 - h), np.hypot(x, h - .060) - .033)


# ---------------------------------------------------------------- the hand. q from the wrist (-) over the knuckles (0) to the tips, p across, + to the thumb
#            knuckle p, q; tip p; length from the web; half width
FINGERS = [(-3.15, -.75, -5.7, 5.2, .82), (-1.10, -.05, -2.2, 7.5, .93), (1.05, .20, 1.45, 8.5, .97), (3.20, -.10, 5.0, 8.6, .96)]
WEB = 1.1; WRIST = -9.2
_Q = np.linspace(-13, 12, 251); _A = np.radians(8 + 40 * ss(-9, 7, _Q)); _C = np.stack([np.r_[0, np.cumsum((f(_A)[1:] + f(_A)[:-1]) / 2 * .1)] for f in (np.sin, np.cos)]); _C -= _C[:, 130:131]


def bend(p, q):
    """The hand turns in the wrist, as if it had just taken hold: the wrist lies across the horse, the fingers come down over the haunch towards whoever rides behind. -> centimetres backwards, centimetres to the left."""
    a = np.interp(q, _Q, _A); return np.interp(q, _Q, _C[0]) + p * np.cos(a), np.interp(q, _Q, _C[1]) - p * np.sin(a)


def hand_grid(nq=66, back=26, nw=9):
    """Places p, q and heights h of one sheet: the back of the hand, that splits into four fingers after the web. Rows along q, columns finger by finger. -> P[rows, columns, 3], split row."""
    w = np.sin(np.linspace(-pi / 2, pi / 2, nw)); rows = []
    qb = np.linspace(WRIST - 2.2, WEB, back)
    for i in range(nq):
        row = []; b = i / (back - 1); after = max(0., (i - back + 1) / (nq - back)); q = qb[min(i, back - 1)]
        half = 2.9 + 1.55 * ss(WRIST, -1.5, q); mid = .12 * ss(WRIST, 0, q)
        for k, (p0, q0, p1, L, hw) in enumerate(FINGERS):
            c = (k + (w + 1) / 2) / 4 * 2 - 1; pb = mid + c * half; H = back_h(pb, q, c)
            t = after; x = 1 - (1 - t) ** 1.0; tip = np.sqrt(np.clip(1 - np.clip((x - .90) / .10, 0, 1) ** 2, 0, 1)); g = hw * (1 - .16 * x + .07 * bump(x - .36, .06) + .05 * bump(x - .70, .05)) * tip
            bow = p0 * 1.04 + (p1 - p0) * (x ** 1.15); pf = bow + w * g; qf = WEB + L * x - .10 * (p1 - p0) * w * hw * x; F = finger_h(x, w, hw) * (.35 + .65 * tip)
            s = ss(WEB - 2.0, WEB + .02, q) if after == 0 else 1.; row.append(np.stack([pb * (1 - s) + (p0 * 1.04 + w * g) * s if after == 0 else pf, q * np.ones(nw) if after == 0 else qf, H * (1 - s) + F * s if after == 0 else F], -1))
        r = np.concatenate(row); r[:, 1] += (.55 * np.sin(np.arange(len(r)) * 1.7) + .45 * np.sin(np.arange(len(r)) * .61 + 1)) * ss(WRIST - 1.0, WRIST - 2.2, r[:, 1]); rows.append(r)
    return np.array(rows), back - 1


def back_h(p, q, c):
    k = sum(1.15 * blob(p, q, f[0], f[1], .60, .72) for f in FINGERS); t = sum(.20 * bump(p - f[0] * (.55 + .45 * ss(WRIST, 0, q)), .22) * ss(-8, -4, q) * ss(.2, -1.4, q) for f in FINGERS)
    return (2.05 + .30 * ss(-5, WRIST, q)) * np.clip(1 - np.abs(c) ** 3.2, 0, 1) ** .5 + (k + t) * np.clip(1 - c * c, 0, 1) ** .3


def finger_h(x, w, hw):
    return (hw * (1.72 - .45 * x) + .80 * bump(x - .33, .16) + hw * (.26 * bump(x - .36, .055) + .18 * bump(x - .70, .05) - .16 * bump(x - .55, .09))) * np.clip(1 - np.abs(w) ** 2.5, 0, 1) ** .5


THUMB = [(2.2, -8.6), (4.4, -7.7), (6.3, -6.7), (7.9, -5.6), (9.3, -4.6)]          # spread wide: the tail comes out between it and the first finger


def thumb_grid(n=26, nw=9):
    import numpy as _n; w = np.sin(np.linspace(-pi / 2, pi / 2, nw)); t = np.linspace(0, 1, n); C = np.stack([np.interp(t * 4, range(5), [a[k] for a in THUMB]) for k in (0, 1)], 1)
    for _ in range(3):
        C[1:-1] = (C[:-2] + 2 * C[1:-1] + C[2:]) / 4
    T = np.gradient(C, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True); N = np.stack([-T[:, 1], T[:, 0]], 1); tip = np.sqrt(np.clip(1 - np.clip((t - .88) / .12, 0, 1) ** 2, 0, 1)); g = (1.32 - .18 * t + .10 * bump(t - .62, .06)) * tip
    return np.concatenate([C[:, None] + N[:, None] * (w[None] * g[:, None])[..., None], (1.12 * (1.75 - .35 * t + .25 * bump(t - .62, .06))[:, None] * np.clip(1 - np.abs(w) ** 2.5, 0, 1)[None] ** .5 * (.35 + .65 * tip[:, None]))[..., None]], -1)


# ---------------------------------------------------------------- the helmet's outline: metres down the face from the poll, degrees round the head from the forehead
KD = .115 * pi / 180                                    # metres for one degree round the head
OUT = [(.492, 0), (.488, 12), (.468, 25), (.425, 36), (.375, 38), (.315, 32), (.262, 28), (.214, 31), (.176, 41), (.150, 56), (.142, 74), (.148, 92), (.172, 103), (.215, 106), (.262, 108), (.318, 112), (.368, 118), (.372, 128), (.325, 142), (.262, 151), (.185, 152), (.105, 147), (.030, 139), (-.045, 128), (-.100, 110), (-.135, 82), (-.155, 45), (-.162, 0), (-.162, -30), (.492, -30)]
EAR = [(.058, 47), (.030, 66), (-.008, 77), (-.046, 72), (-.060, 54), (-.046, 34), (-.010, 26), (.030, 32)]
L0 = -.175


def closed(P, n=160):
    """A smooth closed line through points."""
    P = np.asarray(P, float); t = np.linspace(0, 1, 16, endpoint=False)[:, None]; out = []
    for k in range(len(P)):
        a, b, c, d = P[k - 1], P[k], P[(k + 1) % len(P)], P[(k + 2) % len(P)]; out.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t ** 2 + (-a + 3 * b - 3 * c + d) * t ** 3))
    P = np.vstack(out); P = np.vstack([P, P[:1]]); L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]; s = np.linspace(0, L[-1], n + 1)[:-1]; return np.stack([np.interp(s, L, P[:, k]) for k in (0, 1)], 1)


def inside(x, y, P):
    """Signed distance to a closed line, + inside."""
    s = np.shape(x); q = np.stack([np.ravel(x), np.ravel(y)], 1); A = P; B = np.roll(P, -1, 0); d = B - A; w = q[:, None] - A[None]; t = np.clip((w * d).sum(-1) / np.maximum((d * d).sum(-1), 1e-12), 0, 1); r = np.linalg.norm(w - d * t[..., None], axis=-1).min(1)
    c = ((A[None, :, 1] > q[:, 1:2]) != (B[None, :, 1] > q[:, 1:2])) & (q[:, :1] < (B - A)[None, :, 0] * (q[:, 1:2] - A[None, :, 1]) / np.where(np.abs(d[:, 1]) < 1e-12, 1e-12, d[:, 1])[None] + A[None, :, 0]); return np.where(c.sum(1) % 2 == 1, r, -r).reshape(s)
