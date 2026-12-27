"""Shapes of the Oathlight Barding (l1.py): places on the horse with axes of their own, bars and round mouldings, and the surfaces the plates lie on.
A `Bay` is a flat place on the horse: at(x, y, z) gives the point x metres to the viewer's right, y up, z towards the viewer."""
import math

import numpy as np

import forge as f
import tack
from forge import R, Part, curve, lerp, spline, ss

X, Y, Z = np.eye(3)


def unit(v):
    v = np.asarray(v, float); return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def fine():
    return f.LOD[0] > .8


def near():
    """Levels 0 and 1, up to 26 metres."""
    return f.LOD[0] > .45


def mid():
    """Levels 0, 1 and 2."""
    return f.LOD[0] > .3


def far():
    """Level 3, from 60 metres: a pixel is six centimetres."""
    return f.LOD[0] < .15


def few(n, k):
    """k places out of n, the first and the last among them."""
    return np.unique(np.linspace(0, n - 1, min(n, k)).round().astype(int))


# ------------------------------------------------------------------------------------------------ places
class Bay:
    def __init__(s, c, n, t, bow=0.):
        s.c, s.n = np.asarray(c, float), unit(n); t = np.asarray(t, float); s.t = unit(t - s.n * (t @ s.n)); s.s = np.cross(s.t, s.n); s.bow = bow

    def __call__(s, x, y, z=0.):
        x, y, z = np.broadcast_arrays(np.asarray(x, float), np.asarray(y, float), np.asarray(z, float)); q = lambda a, v: a[..., None] * v
        if s.bow:
            a = x / s.bow; return s.c + q((s.bow + z) * np.sin(a), s.s) + q((s.bow + z) * np.cos(a) - s.bow, s.n) + q(y, s.t)
        return s.c + q(x, s.s) + q(z, s.n) + q(y, s.t)

    def out(s, x=0.):
        a = x / s.bow if s.bow else 0.; return s.n * math.cos(a) + s.s * math.sin(a)


BOX = [(-1, -1), (-1, .55), (-.55, 1), (.55, 1), (1, .55), (1, -1), (.0, -1.), (-1, -1)]


def bar(p, path, w, h, up, isl='steel', closed=False, scale=None, keep=3):
    """A square bar with its two outer edges taken off, w wide and h high, along a path."""
    path = np.asarray(path, float)
    if far() and not closed and len(path) > 3:
        k = few(len(path), keep); up = np.asarray(up, float); up = up[k] if up.ndim == 2 and len(up) == len(path) else up; scale = None if scale is None else np.asarray(scale, float)[k]; path = path[k]
    q = np.array(BOX if fine() else [(-1, -1), (-1, 1), (1, 1), (1, -1), (-1, -1)]) * [w / 2, h / 2]; p.sweep(path, q, isl, up=up, closed=closed, scale=scale, vsize=.05)


def roll(p, path, r, up=None, isl='gold', sides=6, closed=False, scale=None):
    """A round moulding. A finger thick at most, so level 3 goes without."""
    if far():
        return
    m = max(3, R(sides, 3)) + 1; a = np.linspace(0, 2 * math.pi, m); p.sweep(path, np.stack([np.cos(a) * r, np.sin(a) * r], 1), isl, up=up, closed=closed, scale=scale, vsize=.05)


def ring_of(at, r, n, x=0., y=0., z=0.):
    g = np.linspace(0, 2 * math.pi, n, endpoint=False); return at(x + r * np.cos(g), y + r * np.sin(g), z)


# ------------------------------------------------------------------------------------------------ surfaces the plates lie on (left half)
def neck(T, i0, i1, n=33, m=29, span=(98, 80), off=0.):
    """u from i0 to i1 along the neck (0 the withers, 59 the poll), v from the crest down the side."""
    ax, tan, up = tack.neck_axis(T); i = np.linspace(i0, i1, n); L = np.arange(len(ax)); g = lambda A: np.stack([np.interp(i, L, A[:, k]) for k in range(3)], 1); C, U = g(ax), g(up); th = np.radians(np.interp(i, [0, 59], span)[:, None] * np.linspace(0, 1, m)[None]); O = np.repeat(C[:, None], m, 1); D = np.sin(th)[..., None] * X + np.cos(th)[..., None] * U[:, None]
    return f.Surf(f.raysurf(T, O, D, off, 12, hold=.006, reach=.7), out=lambda q: q - O)


def round_chest(T, z0, z1, span=(0, 104), n=57, m=33, off=0., convex=True, smooth=18):
    """u around from the middle of the breast to behind the shoulder, v from z0 down to z1 (numbers or functions of the angle)."""
    ph = np.linspace(*span, n); a = np.radians(ph); t = np.linspace(0, 1, m); z0, z1 = [np.asarray(q(ph) if callable(q) else np.full(n, q), float) for q in (z0, z1)]; O = np.zeros((n, m, 3)); O[..., 1] = tack.CF; O[..., 2] = lerp(z0[:, None], z1[:, None], t[None]); D = np.repeat(np.stack([np.sin(a), -np.cos(a), 0 * a], -1)[:, None], m, 1)
    return f.Surf(f.raysurf(T, O, D, off, smooth, hold=.010, convex=convex), out=lambda q: q - np.array([0, tack.CF, 1.6]))


def on(S, u, v):
    """Point, normal, the two ways along the surface, and metres per unit of u and v."""
    e = .02; a, b, c, g = [S.at([x], [y])[0] for x, y in ((u - e, v), (u + e, v), (u, v - e), (u, v + e))]; du, dv = min(1, u + e) - max(0, u - e), min(1, v + e) - max(0, v - e); return S.at([u], [v])[0], S.normal([u], [v])[0], unit(b - a), unit(g - c), np.linalg.norm(b - a) / du, np.linalg.norm(g - c) / dv


def stiff(skin, at):
    """One set of weights for everything, taken at a point."""
    at = np.asarray(at, float)[None]; return lambda K, V: np.repeat(skin(K, at), len(V), 0)
