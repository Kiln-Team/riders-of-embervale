# SPDX-License-Identifier: MIT
"""The mesh of one wing: arm, flight feathers, coverts, thumb. `build(level)` -> list of parts (P, N, UV, I, W) with W = {joint: share per vertex}, left wing, model space."""
import numpy as np

import gquill as quill
import gwing as G
from gwing import BONE, LEN, S, smooth, unit

# how much mesh each level gets: rows along and columns across for flight feathers, coverts; which cover rows; shafts as solids; rings and points of the arm
LEVELS = [dict(fl=(11, 5), gc=(7, 5), mc=(6, 5), lc=(5, 3), rows=1., shaft=True, arm=(30, 14), wide=1., soft=.42), dict(fl=(8, 3), gc=(5, 3), mc=(4, 3), lc=(4, 3), rows=.78, shaft=False, arm=(20, 10), wide=1.25, soft=.60),
          dict(fl=(5, 3), gc=(3, 3), mc=(3, 2), lc=None, rows=.42, shaft=False, arm=(12, 8), wide=2.0, soft=.92), dict(fl=(3, 2), gc=(3, 2), mc=(3, 2), lc=None, rows=.3, shaft=False, arm=(7, 6), wide=2., soft=.95)]
UE, UW, UH = LEN['arm'], LEN['arm'] + LEN['fore'], sum(LEN.values())


# ------------------------------------------------------------------------------------------------------------------------- the arm: a line of bones with a round front and flesh around it
def frames(u):
    """Place and frame of the arm's line at u metres from the shoulder; the corners at elbow and wrist are rounded."""
    u = np.atleast_1d(np.asarray(u, float)); A, F, H = BONE['arm'], BONE['fore'], BONE['hand']; e = smooth((u - UE + .16) / .32)[:, None, None]; w = smooth((u - UW + .12) / .24)[:, None, None]
    R = A * (1 - e) + F * e; R = R * (1 - w) + H * w; d = R[:, :, 0] / np.linalg.norm(R[:, :, 0], axis=1, keepdims=True); n = R[:, :, 1] - d * (R[:, :, 1] * d).sum(1, keepdims=True); n /= np.linalg.norm(n, axis=1, keepdims=True); R = np.stack([d, n, np.cross(d, n)], 2)
    p = S + np.outer(np.minimum(u, UE), A[:, 0]) + np.outer(np.clip(u - UE, 0, UH), F[:, 0]) * 0
    p = np.where((u <= UE)[:, None], S + np.outer(u, A[:, 0]), np.where((u <= UW)[:, None], G.ELBOW + np.outer(u - UE, F[:, 0]), G.WRIST + np.outer(u - UW, H[:, 0]))); return p, R


def _front():
    """The skin between shoulder and wrist in front of the elbow: how far the leading edge lies before the bones."""
    a, b = S + BONE['arm'][:, 2] * .155, G.WRIST + BONE['fore'][:, 2] * .052; u = np.linspace(0, UW, 60); p, R = frames(u); d = unit(b - a); q = p - a; out = []
    for i in range(len(u)):                                        # along f until the line from a to b, seen from above
        f = R[i][:, 2]; M = np.array([[f[0], -d[0]], [f[2], -d[2]]]); out.append(np.linalg.solve(M, -np.array([q[i][0], q[i][2]]))[0])
    x = np.array(out); sag = .105 * np.sin(np.pi * np.clip(u / (UE * 1.5), 0, 1)) ** 1.1; return u, np.maximum(x - sag, .05)


FRONT = _front()
front = lambda u: np.where(u <= UW, np.interp(u, *FRONT), np.interp(u, [UW, UH - .1, UH + .02], [FRONT[1][-1], .036, .012]))
back = lambda u: np.interp(u, [-.2, 0, .3, UE, UE + .5, UW, UH - .1, UH + .02], [.23, .215, .15, .115, .10, .075, .035, .012])
up_ = lambda u: np.interp(u, [-.2, 0, .18, .5, UE, UE + .3, UW - .1, UW, UH - .1, UH + .02], [.115, .112, .094, .062, .046, .045, .034, .033, .017, .007])
down = lambda u: np.interp(u, [-.2, 0, .18, .5, UE, UE + .3, UW - .1, UW, UH - .1, UH + .02], [.120, .118, .090, .056, .054, .056, .040, .037, .018, .006])


def profile(q):
    """Height over the wing's plane from the leading edge (0) to the trailing edge (1), 1 at the thickest."""
    q = np.clip(q, 0, 1); return np.sin(np.pi * q ** .62) ** .72


def flight_level(u, x):
    """Height of the flight feathers' surface behind the arm, in the arm's frame."""
    z = np.maximum(-x - .05, 0); return -.006 - .055 * z * z


def height(u, x, side):
    """Height of the layer the coverts lie on: level over the bones, round at the front, sinking slowly to the flight feathers behind.
    Level on purpose: when the wing closes these feathers turn by a right angle against the arm, and on a slope they would stand up or sink in."""
    a = front(u); h = np.where(side > 0, up_(u), down(u)); f = side * flight_level(u, x) + .004; t = np.clip((x - a * .74) / (a * .30), 0, 1); top = h * np.sqrt(np.maximum(1 - t ** 2.2, 0)); k = smooth((-x - .02) / .40)
    return side * np.where(x > 0, top, h * (1 - k) + f * k)


def layer_normal(u, x, side):
    """Which way the layer of coverts looks: feathers are shaded mostly like the wing they lie on, or every one would show as a facet."""
    e = .02; a = place(u + e, x, height(u + e, x, side)) - place(u - e, x, height(u - e, x, side)); b = place(u, x + e, height(u, x + e, side)) - place(u, x - e, height(u, x - e, side)); n = np.cross(b, a) * side; return n / np.linalg.norm(n, axis=1, keepdims=True)


def place(u, x, y):
    """(along the arm, before the bones, over their plane) -> model space."""
    p, R = frames(u); return p + R[:, :, 2] * np.asarray(x)[:, None] + R[:, :, 1] * np.asarray(y)[:, None]


# ------------------------------------------------------------------------------------------------------------------------- which joint holds what
KNOTS = [(-.10, 'base'), (.10, 'arm'), (UE - .15, 'arm'), (UE, 'elbow'), (UE + .15, 'fore'), (UW - .13, 'fore'), (UW, 'wrist'), (UW + .12, 'hand'), (UH, 'hand')]


def arm_weights(u):
    """{joint: share} along the arm."""
    u = np.atleast_1d(u); k = np.array([q[0] for q in KNOTS]); i = np.clip(np.searchsorted(k, u) - 1, 0, len(k) - 2); t = np.clip((u - k[i]) / (k[i + 1] - k[i]), 0, 1); W = {}
    for j in range(len(u)):
        for n, w in ((KNOTS[i[j]][1], 1 - t[j]), (KNOTS[i[j] + 1][1], t[j])):
            if w > 0:
                W.setdefault(n, np.zeros(len(u)))[j] += w
    return W


FL = G.flights()
_uP = UW + G.P_AT; _uS = UE + G.S_AT; _uT = G.T_AT


def three(p, a, b, c):
    """Shares of three places in the plane that add up to p; never below zero."""
    M = np.array([[a[0], b[0], c[0]], [a[1], b[1], c[1]], [1, 1, 1.]]); w = np.clip(np.linalg.solve(M, [p[0], p[1], 1.]), 0, None); return w / w.sum()


def flight_weights(u):
    """The joints that turn a flight feather, or one that lies right on it, rooted `u` along the arm."""
    if u >= UW - .02:
        b = np.clip(np.interp(u, _uP, np.arange(G.NP)), 0, G.NP - 1); k = min(int(b), G.NP - 2); t = b - k; return {f'P{k + 1}': 1 - t, f'P{k + 2}': t}
    if u >= UE:
        b = np.clip(np.interp(-(u - UE), -G.C_AT, np.arange(G.NC)), 0, G.NC - 1); k = min(int(b), G.NC - 2); t = b - k; return {f'C{k + 1}': 1 - t, f'C{k + 2}': t}
    t = float(np.clip((u - G.T_PIV[0]) / (G.T_PIV[1] - G.T_PIV[0]), 0, 1)); return {'T2': 1 - t, 'T': t}


def along_flight(u, y):
    """The shares of a point `y` metres down the flight feathers rooted at `u`: near the tip they go with the tip's joint, and so must what lies on them."""
    L = np.interp(u, np.concatenate([_uT[::-1], _uS[::-1], _uP]), np.concatenate([G.T_LEN[::-1], G.S_LEN[::-1], G.P_LEN])); h = np.clip((np.maximum(y, 0) / L - .12) / .70, 0, 1) ** 1.25; W = {}
    for j, w in flight_weights(u).items():
        if j + 't' in G.J:
            W[j] = w * (1 - h); W[j + 't'] = w * h
        else:
            W[j] = w + 0 * h
    return W


def cover_weights(u, x):
    """The joints that turn a small feather rooted `u` along the arm and `x` before the bones, about its own root, flat on the arm."""
    if u >= UW + .03:                                             # on the hand each primary has its joint; small feathers in front stay with the hand
        h = float(np.clip((x + .03) / .06, 0, .85)); return {**{j: w * (1 - h) for j, w in flight_weights(u).items()}, 'hand': h}
    g, at, v = ('K', G.K_AT, u - UE) if u >= UE else ('U', G.U_AT, u); W = dict(zip((g + '1', g + '2', g + '3'), three((v, max(x, at[0][1])), *at))); k = float(smooth((u - .52) / .26)) if g == 'U' else 0.
    return {**{j: w * (1 - k) for j, w in W.items()}, 'U4': k} if k else W


_az = sorted([(u, a) for u, a in zip(_uP, G.P_AIM)] + [(u, a) for u, a in zip(_uS, G.S_AIM)] + [(u, a) for u, a in zip(_uT, G.T_AIM)] + [(-.1, 96.), (.25, 92.)])
azimuth = lambda u: np.interp(u, [q[0] for q in _az], [q[1] for q in _az])


def mix(W, n, *parts):
    for w, D in parts:
        for j, v in D.items():
            W[j] = W.get(j, np.zeros(n)) + w * np.asarray(v)
    return W


# ------------------------------------------------------------------------------------------------------------------------- feathers
def grid(n, m):
    i = np.arange(n * m).reshape(n, m); a, b, c, d = i[:-1, :-1].ravel(), i[:-1, 1:].ravel(), i[1:, 1:].ravel(), i[1:, :-1].ravel(); return np.concatenate([np.stack([a, b, c], 1), np.stack([a, c, d], 1)])


def normals(P, I, up=None):
    N = np.zeros_like(P); f = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]])
    for k in range(3):
        np.add.at(N, I[:, k], f)
    N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12); return N


def oriented(P, I, up):
    """Triangles wound so that their front looks along `up`."""
    f = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]]); m = (f.sum(0) @ up) < 0; return I[:, ::-1] if m else I


def rows(kind, n):
    """Places along a feather, closer together towards the tip."""
    b = quill.FORM[kind]; t = b['tip']
    if n <= 3:
        return np.array([0, max(.45, t * .8), 1.])[-n:] if n == 3 else np.linspace(0, 1, n)
    k = max(2, round(n * .36)); return np.concatenate([np.linspace(0, t - .04, n - k), t - .04 + (1.04 - t) * np.sin(np.linspace(0, 1, k + 1)[1:] * np.pi / 2) ** .9])


def cols(kind, s, m, pad=.022):
    """Across: the card's edges run just outside the painted outline, also between the rows; the texture cuts the round shape."""
    f = np.linspace(0, 1, 241); k = np.clip(np.searchsorted(s, f, 'right') - 1, 0, len(s) - 2); w = (f - s[k]) / (s[k + 1] - s[k]); e = []
    for want, at in zip(quill.outline(kind, f), quill.outline(kind, s)):
        at = np.maximum(at, .02).copy()
        for _ in range(40):
            d = np.maximum(want - (at[k] * (1 - w) + at[k + 1] * w), 0); up = np.zeros(len(s)); np.maximum.at(up, k, d * (1 - w)); np.maximum.at(up, k + 1, d * w); at += up
        e.append(at + pad)
    a, b = (np.minimum(x, room + .01) for x, room in zip(e, (quill.shaft(kind), 1 - quill.shaft(kind))))      # with few rows the corners would stand in the next feather's picture: far off that showed as white slivers
    if m == 2:
        return np.stack([a, -b], 1)
    if m == 3:
        return np.stack([a, 0 * a, -b], 1)
    return np.stack([a, a * .42, 0 * a, -b * .48, -b], 1)


# how a flight feather lies: swept back at the tip and hanging down there (shares of its length), hollow below, twisted (degrees)
CURVE = dict(PO=(.050, .010, .10, -3), PI=(.045, .025, .13, -2), S=(.030, .055, .15, -3), T=(.015, .060, .15, 0))
bend = lambda s: np.clip((np.asarray(s, float) - .12) / .70, 0, 1) ** 1.25          # how much a place on it, 0 the root to 1 the tip, goes with the joint near the tip


def shaft(i, s):
    """The shaft of primary i (1 to 10) at s, 0 the root to 1 the tip: how far it lies above and before the straight line from its root (metres), how steeply both change, and the share of the joint near the tip.
    For all that is fixed on a feather: it leaves the straight line by up to 7 cm, and in flight its tip bends by 12 more."""
    side, droop, _, tw = CURVE['PO' if i > 4 else 'PI']; L = G.P_LEN[i - 1]; s = np.asarray(s, float); c = np.cos(np.radians(tw) * s); return -droop * L * s * s * c, -side * L * s * s, -2 * droop * s * c, -2 * side * s, bend(s) if f'P{i}t' in G.J else 0 * s


def flight(q, lv, v=0):
    """One flight feather, solid shaft included. The vane is hollow below, the shaft bends back and down."""
    k, i, L, F, p0 = q['kind'], q['i'], q['L'], q['F'], q['base']; kind = ('PO' if i >= 4 else 'PI') if k == 'P' else 'T' if i >= G.NS - 2 else k; n, m = lv['fl']; s = rows(kind, n); z0 = .085 * ((v * .618 + i * .381966) % 1); at = z0 + (1 - z0) * s; T = cols(kind, at, m); W = quill.CELLS[kind][2] * (q.get('w', 1) if k != 'P' else [1.10, 1.12, 1.12, 1.10, 1.04, 1.03, 1.02, 1, .94, .84][i])
    side, droop, arch, tw = CURVE[kind]
    def shape(s, t):                                              # t in metres from the shaft, + leading
        x = s * L; r = np.radians(tw) * s; y = -droop * L * s * s - arch * np.abs(t) ** 1.35 * np.where(t > 0, .8, 1.) * (1 - .35 * s) * 1.5; z = t - side * L * s * s; return np.stack([x, y * np.cos(r) + t * np.sin(-r), z], -1)
    ss_ = np.repeat(s[:, None], m, 1); P = shape(ss_, T * W).reshape(-1, 3); UV = quill.uv(kind, v, np.repeat(at[:, None], m, 1), T).reshape(-1, 2); I = grid(n, m); hold = bend(ss_.ravel())
    if lv['shaft']:                                               # a three-sided quill, thick at the root, seen from below above all
        z = np.linspace(0, .93, 7); r = .0105 * (1 - z) ** .8 * (L / 1.5) ** .6 + .0016; o = len(P); ring = []
        for dy, dz in ((.75, 0), (-.9, .8), (-.9, -.8)):
            c = shape(z, 0 * z); c[:, 1] += dy * r; c[:, 2] += dz * r; ring.append(c)
        V = np.stack(ring, 1).reshape(-1, 3); u = quill.uv(kind, v, np.repeat(np.full(7, .02) + z * .02, 3), np.tile([0, .012, -.012], 7)); T3 = []
        for a in range(6):
            for b in range(3):
                c = (b + 1) % 3; T3 += [(o + a * 3 + b, o + a * 3 + c, o + a * 3 + 3 + c), (o + a * 3 + b, o + a * 3 + 3 + c, o + a * 3 + 3 + b)]
        P = np.concatenate([P, V]); UV = np.concatenate([UV, u]); hold = np.concatenate([hold, np.repeat(bend(z), 3)]); card = len(I); I = np.concatenate([I, np.array(T3)])
    P = p0 + P @ F.T; I[:2 * (n - 1) * (m - 1)] = oriented(P, I[:2 * (n - 1) * (m - 1)], F[:, 1]); N = normals(P, I); W_ = {}
    for j, w in q['ctl'].items():
        if w > 0:
            W_[j] = w * (1 - hold) if j + 't' in G.J else w + 0 * hold
            if j + 't' in G.J:
                W_[j + 't'] = w * hold
    return dict(P=P, N=N, UV=UV, I=I, W=W_, tag=f"{k}{i + 1}")


def covert(kind, v, u0, x0, L, side, lv, off, lift, held, turn=0., wide=1., roll=.10, tag='', soft=.65):
    """A feather that hugs the wing: starts `x0` before the bones at `u0`, runs with the flight feathers, lies `off` over what is below and rises by `lift` towards its tip."""
    n, m = lv; s = rows(kind, n); T = cols(kind, s, m); Wd = quill.CELLS[kind][2] * wide * (L / quill.CELLS[kind][1]) ** .45; p, R = frames(u0); R = R[0]; d = G.aim(float(azimuth(u0)) + turn); a = np.arctan2(-(d @ R[:, 2]), d @ R[:, 0])                         # against the bone, + back
    if side < 0:                                                  # below the upper arm they lie close: there the rider's knee is when the wing is closed
        th = float(np.interp(u0, [.55, UE + .12], [.35, 1.])); off *= th; lift *= th
    ss_ = np.repeat(s[:, None], m, 1).ravel(); t = (T * Wd).ravel(); xl = ss_ * L; u = u0 + xl * np.cos(a) + t * np.sin(a); x = x0 - xl * np.sin(a) + t * np.cos(a)
    y = height(u, x, side) + side * (off + lift * ss_ ** 1.4 + roll / wide * t - .9 * (np.abs(t) / max(wide / 1.1, 1)) ** 1.5 * (.4 + .6 * ss_)); y = np.where(ss_ < .02, y - side * .006, y); P = place(u, x, y); UV = quill.uv(kind, v, ss_, T.ravel())
    I = oriented(P, grid(n, m), side * R[:, 1]); N = normals(P, I); L_ = layer_normal(u, np.minimum(x, front(u) * .97), side); L_ *= np.sign((L_ * (side * R[:, 1])).sum(1, keepdims=True)); N = N * (1 - soft) + L_ * soft; N /= np.linalg.norm(N, axis=1, keepdims=True); W = {}
    mix(W, len(P), (1 - held, {j: w[0] for j, w in arm_weights(min(max(u0, -.1), UH)).items()}), (held, along_flight(u0, xl - x0 - .045) if kind == 'G' else cover_weights(u0, x0))) if held > 0 else mix(W, len(P), (1, {j: w[0] for j, w in arm_weights(u0).items()}))
    return dict(P=P, N=N, UV=UV, I=I, W=W, tag=tag or kind, u=u0, x=x0, s=ss_)


def arm(lv):
    """The arm itself: feathered skin over bone and muscle; the first ring is inside the body."""
    nr, nc = lv['arm']; u = np.unique(np.concatenate([np.linspace(-.16, UH, nr - 4), [UE - .08, UE + .08, UW - .06, UW + .06]])); nr = len(u); half = nc // 2; q = np.linspace(0, 1, half + 1) ** 1.25; Q = np.concatenate([q, q[-2:0:-1]]); sd = np.concatenate([np.ones(half + 1), -np.ones(half - 1)]); sd[0] = 1; nc = len(Q)
    U = np.repeat(u[:, None], nc + 1, 1); q_ = np.append(Q, Q[0])[None].repeat(nr, 0); s_ = np.append(sd, -1)[None].repeat(nr, 0); x = front(U) - q_ * (front(U) + back(U)); h = np.where(s_ > 0, up_(U), down(U)); y = s_ * h * profile(q_) * np.interp(U, [.0, .35], [1., .78]); P = place(U.ravel(), x.ravel(), y.ravel())
    tx, ty, tw, th = quill.TILE; c = (np.arange(nc + 1) / nc * 2) % 1.0001; vv = np.abs(((U + .16) / quill.TILE_M[1]) % 2 - 1); uu = np.abs((np.arange(nc + 1)[None] / nc * 2) % 2 - 1).repeat(nr, 0); UV = np.stack([(tx + 6 + uu * (tw - 12)) / 2048, (ty + 6 + vv * (th - 12)) / 2048], -1).reshape(-1, 2)
    I = grid(nr, nc + 1); N = normals(P, I); cen = place(U.ravel(), 0 * x.ravel(), 0 * y.ravel())
    if ((P - cen) * N).sum() < 0:
        I = I[:, ::-1]; N = -N
    n0 = N.reshape(nr, nc + 1, 3); m = n0[:, 0] + n0[:, -1]; n0[:, 0] = n0[:, -1] = m / np.linalg.norm(m, axis=1, keepdims=True)
    # the skin before the elbow hangs between shoulder and wrist: its front goes with a straight line between the two, not with the corner
    W = arm_weights(U.ravel()); k = np.clip((x.ravel() - .09) / .12, 0, 1) * np.clip(np.minimum(U.ravel() / .25, (UW - U.ravel()) / .25), 0, 1); t = np.clip(U.ravel() / UW, 0, 1); S_ = {j: w * (1 - .75 * k) for j, w in W.items()}; mix(S_, len(k), (1, {'arm': .75 * k * (1 - t), 'fore': .75 * k * t}))
    return dict(P=P, N=n0.reshape(-1, 3), UV=UV, I=I, W=S_, tag='arm')


def cover_rows(k):
    """The rows of coverts, trailing first: kind, side, places along the arm, start before the bones (share of front), length, offset, lift, how much they go with the flight feathers, turn, width."""
    f = lambda a, b, n: np.linspace(a, b, max(3, round(n * k))); w = 1 / k ** .9 if k < 1 else 1.; out = []
    along = lambda *z: np.concatenate(z)
    fl = along(_uT[::-1], _uS[::-1], _uP) if k == 1 else f(_uT[-1], _uP[-1], 28)
    lens = lambda u, a: np.interp(u, *a)
    out.append(('G', 1, fl, lambda u: -.035 * np.ones_like(u), lambda u: lens(u, ([.4, UE, UE + .3, UW, UH - .15, UH], [.40, .47, .50, .50, .54, .44])), .010, .009, 1., 0, 1.12 * w))
    out.append(('G', -1, fl, lambda u: -.040 * np.ones_like(u), lambda u: lens(u, ([.4, UE, UE + .3, UW, UH - .15, UH], [.36, .40, .42, .42, .46, .38])), .022, .012, 1., 0, 1.12 * w))
    out.append(('M', 1, f(.30, UH - .03, 38 if k > .5 else 31), lambda u: np.interp(u, [.3, UE, UW, UH], [.035, .030, .012, .004]), lambda u: lens(u, ([.3, UE, UW, UH], [.32, .33, .30, .22])), .017, .007, .92, 0, 1.1 * w))
    out.append(('M', -1, f(.34, UH - .03, 25), lambda u: np.interp(u, [.3, UE, UW, UH], [.02, .015, .006, .0]), lambda u: lens(u, ([.3, UE, UW, UH], [.28, .28, .25, .20])), .028, .008, 1., 0, 1.15 * w))
    # shoulder feathers: they close the notch between body and arm feathers, short enough to clear the rider's knee; on the closed wing they are its upper edge
    for x, z, n, a1, o in ((-.125, .22, 6, .34, .013), (-.060, .29, 9, .50, .017), (.010, .27, 8, .42, .021)):
        out.append(('C', 1, f(-.02, a1, n), lambda u, x=x: x * np.ones_like(u), lambda u, z=z: z * np.interp(u, [0, .2, .5], [.62, 1., 1.2]), o, .006, 1., 0, 1.1 * w))
    out.append(('C', -1, f(.02, .46, 7), lambda u: -.045 * np.ones_like(u), lambda u: np.interp(u, [0, .2, .5], [.15, .25, .30]), .024, .006, 1., 0, 1.15 * w))
    if k > .5:
        for a, z, o, h in ((.28, .245, .018, .90), (.46, .225, .0185, .84), (.62, .205, .019, .77), (.78, .185, .019, .70)):
            out.append(('L', 1, f(.02, UH - .05, 45) + (.014 if a in (.46, .78) else -.014), lambda u, a=a: front(u) * a, lambda u, z=z: z * np.interp(u, [.2, UW, UH], [1.1, 1., .7]), o, .008, h, -6, .84 * w))
        for a, z, o in ((.38, .22, .032), (.74, .17, .034)):
            out.append(('L', -1, f(.10 if a < .5 else .62, UH - .05, 27 if a < .5 else 21), lambda u, a=a: front(u) * a, lambda u, z=z: z * np.interp(u, [.2, UW, UH], [1.1, 1., .7]), o, .006, 1., -6, 1.05 * w))
        # the front edge: two rows of small ones that lie along it when the wing is closed, and one below
        out.append(('L', 1, f(.03, UH - .05, 42), lambda u: front(u) * .90, lambda u: .118 * np.interp(u, [.2, UW - .1, UW + .1, UH], [1.15, .95, .80, .70]), .014, .003, .62, -6, .80 * w))
        out.append(('L', 1, f(.03, UH - .04, 56), lambda u: front(u) * .985, lambda u: .080 * np.interp(u, [.2, UW - .1, UW + .1, UH], [1.15, .95, .80, .70]), .010, .002, .50, -8, .72 * w))
        out.append(('L', -1, f(.05, UH - .05, 40), lambda u: front(u) * .94, lambda u: .100 * np.interp(u, [.2, UW - .1, UW + .1, UH], [1.15, .95, .80, .70]), .016, .003, .80, -8, .80 * w))
    return out


def build(level):
    lv = LEVELS[level]; out = [arm(lv)]; rnd = np.random.default_rng(7)
    fl = FL
    for a, q in enumerate(fl):
        if level == 3 and q['kind'] != 'P' and q['i'] % 2:
            continue
        q = dict(q, w=1.03 + (.9 if level == 3 else 0)); out.append(flight(q, lv, a % 2))
    size = dict(G=lv['gc'], M=lv['mc'], L=lv['lc'], C=lv['mc'])
    for r, (kind, side, us, x0, ln, off, lift, held, turn, wide) in enumerate(cover_rows(lv['rows'])):
        if size[kind] is None:
            continue
        for a, u in enumerate(us):
            j = rnd.uniform(-1, 1, 4) * (1 if level < 2 else .5); X0 = float(x0(np.array([u]))[0]); out.append(covert(kind, int(rnd.integers(0, 6)), u + (.006 if kind == 'G' else .014) * j[0], X0 + .012 * j[1], float(ln(np.array([u]))[0]) * (1 + .07 * j[2]), side, size[kind], off, lift * (1 + .4 * j[3]), held, turn + 3.0 * j[3], wide, roll=.10 if kind == 'G' else .055, soft=lv['soft'], tag=f'{kind}{"+" if side > 0 else "-"}{r}'))
    for a, (L, az) in enumerate(((.40, 7), (.34, 11), (.27, 15)) if level < 3 else ()):          # the thumb: three narrow stiff feathers on the leading edge
        n = lv['gc'] or (3, 3); s = rows('A', n[0]); T = cols('A', s, n[1]); F = G.flight_frame('hand', az, 3, 8); p = G.J['thumb'][2] + BONE['hand'][:, 0] * (.012 * a) - BONE['hand'][:, 2] * .020 * a + BONE['hand'][:, 1] * (.006 * (2 - a)); ss_ = np.repeat(s[:, None], n[1], 1).ravel(); t = (T * .095).ravel()
        P = p + np.stack([ss_ * L, -.05 * L * ss_ ** 2 - .8 * np.abs(t) ** 1.4, t - .06 * L * ss_ ** 2], 1) @ F.T; I = oriented(P, grid(*n), F[:, 1]); out.append(dict(P=P, N=normals(P, I), UV=quill.uv('A', 0, ss_, T.ravel()), I=I, W={'thumb': np.ones(len(P))}, tag='thumb'))
    return out


def tris(parts):
    return sum(len(p['I']) for p in parts)


if __name__ == '__main__':
    for l in range(4):
        q = build(l); by = {}
        for p in q:
            by[p['tag'].rstrip('0123456789')] = by.get(p['tag'].rstrip('0123456789'), 0) + len(p['I'])
        print(l, tris(q), 'triangles a wing', sum(len(p['P']) for p in q), 'points', by)
