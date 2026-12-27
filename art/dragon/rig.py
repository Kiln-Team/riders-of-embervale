# SPDX-License-Identifier: MIT
"""The dragon's skeleton: where every joint stands at rest, and how a pose moves it.
x to its left, y up, z towards the nose, metres (as in the glb). A move is kept as a turn away from rest in the world's axes, carried by the parent."""
import numpy as np

A = np.asarray
unit = lambda v: A(v, float) / max(1e-12, np.linalg.norm(v))


def turn(axis, deg):
    x, y, z = unit(axis); a = np.radians(deg); c, s, t = np.cos(a), np.sin(a), 1 - np.cos(a)
    return np.array([[t*x*x+c, t*x*y-s*z, t*x*z+s*y], [t*x*y+s*z, t*y*y+c, t*y*z-s*x], [t*x*z-s*y, t*y*z+s*x, t*z*z+c]])


nose_up = lambda d: turn((1, 0, 0), -d)
to_left = lambda d: turn((0, 1, 0), d)
lean_left = lambda d: turn((0, 0, 1), -d)


def between(a, b):
    a, b = unit(a), unit(b); c = np.cross(a, b); s, d = np.linalg.norm(c), a @ b
    if s < 1e-9: return np.eye(3) if d > 0 else turn(np.cross(a, (1, 0, 0) if abs(a[0]) < .9 else (0, 1, 0)), 180)
    return turn(c, np.degrees(np.arctan2(s, d)))


def curve(P, n):
    """n points at even distance along a smooth line through P (centripetal Catmull-Rom)."""
    P = A(P, float); Q = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]]); out = []
    for i in range(1, len(Q) - 2):
        p0, p1, p2, p3 = Q[i-1:i+3]; t0 = 0; t1 = t0 + max(1e-6, np.linalg.norm(p1 - p0)) ** .5; t2 = t1 + max(1e-6, np.linalg.norm(p2 - p1)) ** .5; t3 = t2 + max(1e-6, np.linalg.norm(p3 - p2)) ** .5; t = np.linspace(t1, t2, 24, endpoint=False)[:, None]
        a1 = (t1-t)/(t1-t0)*p0+(t-t0)/(t1-t0)*p1; a2 = (t2-t)/(t2-t1)*p1+(t-t1)/(t2-t1)*p2; a3 = (t3-t)/(t3-t2)*p2+(t-t2)/(t3-t2)*p3; b1 = (t2-t)/(t2-t0)*a1+(t-t0)/(t2-t0)*a2; b2 = (t3-t)/(t3-t1)*a2+(t-t1)/(t3-t1)*a3; out.append((t2-t)/(t2-t1)*b1+(t-t1)/(t2-t1)*b2)
    R = np.vstack(out + [P[-1:]]); s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(R, axis=0), axis=1))]; u = np.linspace(0, s[-1], n); return np.stack([np.interp(u, s, R[:, k]) for k in range(R.shape[1])], 1)


def bent(start, angles, step):
    """A line in the middle plane: each step goes forward and up by its angle."""
    P = [A(start, float)]
    for a, s in zip(angles, np.broadcast_to(step, len(angles))): P.append(P[-1] + s * A((0, np.sin(np.radians(a)), np.cos(np.radians(a)))))
    return A(P)


class Rig:
    def __init__(s): s.names, s.parent, s.head, s.tip, s.up = [], [], [], [], []

    def add(s, name, parent, head, tip, up=(0, 1, 0)):
        s.names.append(name); s.parent.append(s.names.index(parent) if parent else -1); s.head.append(A(head, float)); s.tip.append(A(tip, float)); s.up.append(A(up, float)); return name

    def chain(s, names, parent, P, up=(0, 1, 0)):
        for i, n in enumerate(names): parent = s.add(n, parent, P[i], P[i + 1], up)
        return parent

    def i(s, n): return s.names.index(n)
    def at(s, n): return s.head[s.i(n)]
    def dir(s, n): return unit(s.tip[s.i(n)] - s.head[s.i(n)])

    def rest(s):
        """World matrices at rest: x out along the bone, on both sides."""
        M = np.tile(np.eye(4), (len(s.names), 1, 1))
        for i in range(1, len(s.names)): x = unit(s.tip[i] - s.head[i]); z = np.cross(x, s.up[i]); z = unit(z if np.linalg.norm(z) > .05 else np.cross(x, (0, 0, 1.))); M[i, :3, 0], M[i, :3, 1], M[i, :3, 2], M[i, :3, 3] = x, np.cross(z, x), z, s.head[i]
        M[0, :3, 3] = s.head[0]; return M

    def pose(s, turns={}, aims={}, move=(0, 0, 0), moves={}):
        """turns: joint -> 3x3 away from rest, carried by the parent. aims: joint -> direction in the world (and a roll about it), or the whole turn away from rest. -> M (n, 4, 4): rest point -> posed point"""
        n = len(s.names); D, p = np.zeros((n, 3, 3)), np.zeros((n, 3))
        for i, nm in enumerate(s.names):
            q = s.parent[i]
            if q < 0: D[i] = turns.get(nm, np.eye(3)); p[i] = s.head[i] + A(move, float); continue
            p[i] = p[q] + D[q] @ (s.head[i] - s.head[q] + A(moves.get(nm, (0, 0, 0)), float)); D[i] = D[q] @ turns.get(nm, np.eye(3))
            if nm in aims:
                a = aims[nm]
                if np.shape(a) == (3, 3) and not isinstance(a, tuple): D[i] = a; continue
                d, roll = a if isinstance(a, tuple) and len(a) == 2 and np.ndim(a[0]) else (a, 0); D[i] = turn(d, roll) @ between(D[i] @ (s.tip[i] - s.head[i]), d) @ D[i]
        M = np.tile(np.eye(4), (n, 1, 1)); M[:, :3, :3] = D; M[:, :3, 3] = p - np.einsum('nij,nj->ni', D, A(s.head)); return M


def reach(a, b, l1, l2, pole):
    """Two bones from a to b: the direction of each; the knee goes towards the pole."""
    a, b = A(a, float), A(b, float); d = b - a; L = min(np.linalg.norm(d), (l1 + l2) * .999); d = unit(d); x = (l1*l1 - l2*l2 + L*L) / (2 * L); h = np.sqrt(max(0, l1*l1 - x*x)); q = A(pole, float); q = unit(q - d * (q @ d)); k = a + d * x + q * h; return unit(k - a), unit(a + d * L - k), k


def mirror(rig, table, sign=(-1, 1, 1)):
    """The same for the right side: names _L -> _R, directions and turns mirrored."""
    S = np.diag(sign); out = {}
    for k, v in table.items():
        out[k] = v
        if k.endswith('_L'):
            r = k[:-2] + '_R'
            if r in table: continue
            out[r] = (S @ v @ S) if np.ndim(v) == 2 else ((S @ A(v[0], float), -v[1]) if isinstance(v, tuple) and len(v) == 2 and np.ndim(v[0]) else S @ A(v, float))
    return out
