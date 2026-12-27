# SPDX-License-Identifier: MIT
"""Four-legged animals in clay from one table of measures: skeleton at rest (standing), body, legs, tail. The heads and what makes each animal its own are in leopard.py and reptile.py.
Uses the dragon's rig.py and clayfile.py as they are. x to the animal's left, y up, z towards the nose, metres. Joint names are the horse's where a part is the same part."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from rig import A, Rig, unit, curve, turn, nose_up, to_left, lean_left          # noqa: E402,F401
from clayfile import Clay, along                                                # noqa: E402,F401

V = lambda *v: A(v, float)
FORE, HIND = ('upper_arm', 'forearm', 'forefoot', 'f_toe'), ('thigh', 'lower_leg', 'hind_foot', 'r_toe')
S7 = ['pelvis'] + [f'spine_{i:03d}' for i in range(1, 7)]
SEAT = V(0, 2.00, .27)                                                          # the horse's bare back under its saddle


def quad(q):
    """q: trunk rows (z, top, bottom, half width); neck, tail: points in the middle plane (y, z); fore, hind: five points each; head: (length, pitch); seat: z."""
    r = Rig(); T = A(q['trunk'], float); top = lambda z: float(along(A([z]), T[:, :2])[0, 0]); low = lambda z: float(along(A([z]), T[:, [0, 2]])[0, 0]); r.top, r.low = top, low
    zs = np.linspace(q['hind'][0][2] - .05, q['fore'][0][2] + .10, 8); sp = [V(0, top(z) - .30 * (top(z) - low(z)), z) for z in zs]
    r.add('root', None, V(0, 0, 0), V(0, 0, 1)); r.chain(S7, 'root', sp)
    nn, nt = q.get('necks', 4), q.get('tails', 12); P = curve([V(0, *p) for p in q['neck']], nn + 1); r.neck = [f'neck_{i:03d}' for i in range(1, nn + 1)]; r.chain(r.neck, S7[-1], P)
    L, pitch = q['head']; d = V(0, np.sin(np.radians(pitch)), np.cos(np.radians(pitch))); r.add('head', r.neck[-1], P[-1], P[-1] + d * L); r.add('jaw', 'head', P[-1] + d * L * .2, P[-1] + d * L * .9)
    r.tail = [f'tail_{i:03d}' for i in range(1, nt + 1)]; r.chain(r.tail, 'pelvis', curve([V(0, *p) for p in q['tail']], nt + 1))
    for names, pts, base, hub in ((FORE, q['fore'], S7[-2], 'shoulder'), (HIND, q['hind'], 'pelvis', 'pelvis_hip')):
        a = V(pts[0][0] * .45, top(pts[0][2]) - .10, pts[0][2]); r.add(hub + '_L', base, a, V(*pts[0])); r.chain([n + '_L' for n in names], hub + '_L', [V(*p) for p in pts], (0, 0, 1))
    z = q['seat']; r.seat = V(0, q.get('seat_y', top(z)), z); r.add('seat', S7[int(np.clip(np.searchsorted(zs, z) - 1, 0, 6))], r.seat, r.seat + V(0, 0, .3))
    if q.get('more'): q['more'](r, q)
    for i in range(len(r.names)):
        n = r.names[i]
        if n.endswith('_L'): p = r.names[r.parent[i]]; f = V(-1, 1, 1); r.add(n[:-2] + '_R', p[:-2] + '_R' if p.endswith('_L') else p, r.head[i] * f, r.tip[i] * f, r.up[i] * f)
    return r


def trunk(c, q, e=2.1, k=0.):
    T = A(q['trunk'], float); mid = (T[:, 1] + T[:, 2]) / 2; c.add(np.c_[0 * mid, mid, T[:, 0]], T[:, 3], T[:, 1] - mid, mid - T[:, 2], on=S7, k=k, e=q.get('square', e), n=34, label=1)


def rope(c, names, base, table, k=.25, n=40, on=None, into=(0, -.05, 0)):
    """Neck or tail: along the joints, table (t, side, up, down)."""
    r = c.rig; P = np.array([r.at(base) + V(*into)] + [r.at(x) for x in names] + [r.tip[r.i(names[-1])]]); t = A(table, float); c.tube(P, t, on=(on or [base] + names), k=k, n=n, label=2); return P


def limb(c, pts, side, front, back, on, k=.08, n=20, label=4): c.add([V(*p) for p in pts], side, front, back, on=on, k=k, up=(0, 0, 1), n=n, label=label)


def ball(c, name, p, r, on, kind='eye', side=True):
    """A stiff ball: eyes."""
    m, n = 9, 14; u = np.linspace(0, np.pi, m)[1:-1]; w = np.arange(n) / n * 2 * np.pi; P = [V(0, 1, 0)] + [V(np.sin(a) * np.cos(b), np.cos(a), np.sin(a) * np.sin(b)) for a in u for b in w] + [V(0, -1, 0)]; F = [(0, 1 + (j + 1) % n, 1 + j) for j in range(n)]
    for i in range(m - 3): F += [f for j in range(n) for f in ((1 + i * n + j, 1 + i * n + (j + 1) % n, 1 + (i + 1) * n + j), (1 + i * n + (j + 1) % n, 1 + (i + 1) * n + (j + 1) % n, 1 + (i + 1) * n + j))]
    b = 1 + (m - 3) * n; F += [(b + j, b + (j + 1) % n, len(P) - 1) for j in range(n)]; c.part(name, A(P) * r + p, F, on, kind, side)


def headframe(c):
    """Points in the head's own measure: x left, y up, z from the skull's base to the nose (1)."""
    r = c.rig; i = r.i('head'); o = r.head[i]; L = np.linalg.norm(r.tip[i] - o); z = (r.tip[i] - o) / L; y = np.cross(z, V(1, 0, 0)); c.L, c.hy, c.hz = L, y, z; c.H = lambda x, yy, zz: o + (V(1, 0, 0) * x + y * yy + z * zz) * L; return c.H, L


def tuft(c, p, d, ln, w, on, k=.05, bend=(0, -.25, 0), thick=.55):
    """A lock of thick winter fur, as the game cuts them: broad and pointed."""
    p, d = A(p, float), unit(d); b = V(*bend) * ln; c.add([p - d * ln * .25, p + d * ln * .35 + b * .15, p + d * ln * .75 + b * .55, p + d * ln + b], [w * .8, w, w * .55, .006], A([w * .8, w, w * .55, .006]) * thick, on=on, k=k, up=p - c.axis(p) if hasattr(c, 'axis') else (0, 1, 0), n=9, label=8)


def legs(r, M, want):
    """Turns a leg's joints so that they point where they should. want: joint name without side -> direction, or (left, right)."""
    a = {}
    for n, d in want.items():
        l, g = d if isinstance(d, tuple) and np.ndim(d[0]) else (d, d); a[n + '_L'] = V(*l); a[n + '_R'] = V(*g) * (-1, 1, 1)
    return a


def seat_move(c, M=None):
    """4x4 that carries the horse's saddle and rider onto this animal."""
    r = c.rig; T = np.eye(4); T[:3, 3] = r.seat - SEAT + V(0, c.q.get('seat_up', 0), 0); return T if M is None else M[r.i('seat')] @ T
