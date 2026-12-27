#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""The War Horn as a model for the hand: models/war-horn.glb, its coarser levels and its three textures. Everything is made here, from the shape of the icon
(art/icons/make_horn.py): the same curve, the same carving, the same bands. Needs numpy and Pillow, no Blender and nothing of the game's.

    python3 -B art/horn/make_model.py [--out DIR]          (DIR: the repository)

Where it sits. The game puts the model's origin into the slot of the right hand (HandR). In that slot the closed fist lies round the y axis, from y -0.01 (little finger)
to +0.07 (index finger), and holds what is up to about 4 cm thick. Two moments decide how the horn lies in it (GRIP, TURN and AT, metres in the slot: x, y, z, left-handed):
- the potion's drinking clip, which a blow plays, holds the lips at (-0.034, 0.178, -0.031) of the slot while the hand is up (0.67 to 1.0 s of the clip, within 3 cm);
  the face looks along (0.32, -0.95, 0). So the mouthpiece ends there, and the hand can only hold the narrow neck: held at the belly it would go through the head;
- the great swords' way to stand and walk, which the item asks for (blocks/items.json, tweak), has the hand before the right shoulder, the slot's -y ahead and its z up.
So the bell leaves the fist to -y and z: ahead and up in both.
"""
import argparse
import io
import json
import math
import struct
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SIZE = .24                                                                                              # metres to one unit of the icon: 51 cm from the mouthpiece to the bell
NECK, UPTO = .7, .34                                                                                    # the neck bends a little less than on the icon, for the fist
BELL, FROM = .5, .60                                                                                    # and the bell opens more ahead than back, for both poses
GRIP = .192                                                                                             # what of the horn's length is in the middle of the fist
TURN = np.array([[.6558, -.3952, .6433], [.4193, .8992, .1251], [-.6279, .1877, .7554]])                # the icon's axes (x mirrored, y up) in the slot
AT = np.array([-.0003, .028, -.0139])                                                                   # where the middle of the fist is
T = 1024                                                                                                # the textures' width and height


def ss(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def lin(h):
    c = np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


# ---- the curve: mouthpiece, belly, bell (the icon's points and its spline)
def spline(P, n):
    P = np.asarray(P, float); d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1) ** .5)]; t = np.linspace(0, d[-1], n); out = np.zeros((n, P.shape[1]))
    Q = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]]); D = np.r_[2 * d[0] - d[1], d, 2 * d[-1] - d[-2]]
    for k, x in enumerate(t):
        i = min(np.searchsorted(d, x, side='right') - 1, len(P) - 2) + 1; h = D[i + 1] - D[i]; u = (x - D[i]) / h
        m0 = (Q[i + 1] - Q[i - 1]) / (D[i + 1] - D[i - 1]) * h; m1 = (Q[i + 2] - Q[i]) / (D[i + 2] - D[i]) * h
        out[k] = (2 * u ** 3 - 3 * u ** 2 + 1) * Q[i] + (u ** 3 - 2 * u ** 2 + u) * m0 + (-2 * u ** 3 + 3 * u ** 2) * Q[i + 1] + (u ** 3 - u ** 2) * m1
    return out


N = 400
U = np.linspace(0, 1, N)
C = spline([(-.93, .10, .62), (-.88, .06, .30), (-.72, .02, -.10), (-.40, 0, -.42), (.02, -.02, -.50), (.42, -.12, -.30), (.68, -.34, .06)], N)
_s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))]
LEN = _s[-1]
C = np.stack([np.interp(U, _s / LEN, C[:, k]) for k in range(3)], 1)
ALONG = unit(np.gradient(C, axis=0))
_k = int(FROM * (N - 1)); _w = ss(FROM, .92, U)[:, None]
ALONG = unit(ALONG * (1 - _w * (1 - BELL)) + ALONG[_k] * _w * (1 - BELL))
_k = int(UPTO * (N - 1)); _w = ss(UPTO, UPTO * .4, U)[:, None]
ALONG = unit(ALONG * (1 - _w * (1 - NECK)) + ALONG[_k] * _w * (1 - NECK))
_p = np.vstack([[0, 0, 0], np.cumsum((ALONG[1:] + ALONG[:-1]) / 2 * LEN / (N - 1), axis=0)])
C = _p + C[0]
C = np.stack([-C[:, 0], C[:, 2], -C[:, 1]], 1) * SIZE                                                    # into the slot: metres, y up, left-handed like the game
ALONG = np.stack([-ALONG[:, 0], ALONG[:, 2], -ALONG[:, 1]], 1) @ TURN.T
C = (C - [np.interp(GRIP, U, C[:, k]) for k in range(3)]) @ TURN.T + AT
LEN *= SIZE
SIDE = np.zeros_like(C); _f = np.array([0, 0, 1.]) @ TURN.T
for _i in range(N):                                                                                     # a frame that does not twist along the horn
    _f = unit(_f - ALONG[_i] * (_f @ ALONG[_i])); SIDE[_i] = _f
OVER = np.cross(ALONG, SIDE)


def rad(u):
    """The horn's radius in metres at u of its length."""
    return (.040 + .235 * np.maximum(np.asarray(u, float), 0) ** 1.35 + .045 * ss(.90, 1.0, u)) * SIZE


def at(u):
    u = np.asarray(u, float); c, t, f, b = [np.stack([np.interp(np.clip(u, 0, 1), U, A[:, k]) for k in range(3)], -1) for A in (C, ALONG, SIDE, OVER)]
    return c + t * (u - np.clip(u, 0, 1))[..., None] * LEN, t, f, b


# ---- the atlas: the carved horn above, strips for the metal, the strap and the inside below. A strip runs round its piece once along the whole width.
STRIPS = {}
_y = 0
for _name, _h in (('horn', 544), ('bell', 64), ('ring', 44), ('belly', 48), ('neck', 32), ('collar', 32), ('lip', 40), ('mouth', 64), ('inside', 56), ('strap', 60), ('knob', 40)):
    STRIPS[_name] = (_y, _h); _y += _h
assert _y == T
PAD = 4                                                                                                 # pixels at a strip's edges that repeat what is inside


def place(strip, x, y):
    """Texture coordinates of (x, y), both 0 to 1 within a strip."""
    y0, h = STRIPS[strip]
    return np.stack([np.broadcast_to(x, np.broadcast(x, y).shape), (y0 + PAD + (h - 2 * PAD) * np.asarray(y, float)) / T * np.ones(np.broadcast(x, y).shape)], -1)


class Mesh:
    def __init__(self):
        self.p, self.n, self.t, self.f, self.count = [], [], [], [], 0

    def add(self, p, n, t, f):
        p, n, t, f = np.asarray(p, float).reshape(-1, 3), unit(np.asarray(n, float).reshape(-1, 3)), np.asarray(t, float).reshape(-1, 2), np.asarray(f, int).reshape(-1, 3)
        a, b, c = p[f[:, 0]], p[f[:, 1]], p[f[:, 2]]; w = np.cross(b - a, c - a); keep = np.linalg.norm(w, axis=1) > 1e-12; f, w = f[keep], w[keep]
        back = np.einsum('ij,ij->i', w, n[f].sum(1)) < 0; f[back] = f[back][:, ::-1]                      # every face looks the way its normals do (in this left-handed space: see save)
        self.p.append(p); self.n.append(n); self.t.append(t); self.f.append(f + self.count); self.count += len(p)

    def grid(self, p, n, t, close=False):
        """p, n: rows x columns x 3."""
        r, c = p.shape[:2]; i, j = np.meshgrid(np.arange(r - 1), np.arange(c - 1), indexing='ij'); a = (i * c + j).ravel()
        self.add(p, n, t, np.concatenate([np.stack([a, a + 1, a + c + 1], 1), np.stack([a, a + c + 1, a + c], 1)]))

    def tube(self, prof, sides, strip, along_x=False, inward=False, sharp=False):
        """A piece round the horn: prof is rows of (u, metres from the middle). `sharp`: every row's faces stand alone, for hard edges."""
        prof = np.asarray(prof, float); a = np.linspace(0, 2 * np.pi, sides + 1); y = np.r_[0, np.cumsum(np.hypot(np.diff(prof[:, 0]) * LEN, np.diff(prof[:, 1])))]; y /= y[-1]
        pieces = [(k, k + 1) for k in range(len(prof) - 1)] if sharp else [(0, len(prof) - 1)]
        for k0, k1 in pieces:
            q = prof[k0:k1 + 1]; c, t, f, b = at(q[:, 0]); out = np.cos(a)[None, :, None] * f[:, None] + np.sin(a)[None, :, None] * b[:, None]
            p = c[:, None] + q[:, 1, None, None] * out; d = np.gradient(q, axis=0); d = d * [LEN, 1]
            n = out * d[:, 0, None, None] - t[:, None] * d[:, 1, None, None]
            if q[-1, 0] < q[0, 0] and not inward and not np.any(np.diff(q[:, 0]) > 0): n = -n
            if inward: n = -out if np.ptp(q[:, 0]) == 0 else -np.sign(d[:, 0, None, None]) * (out * d[:, 0, None, None] - t[:, None] * d[:, 1, None, None])
            x = np.broadcast_to(a / (2 * np.pi), p.shape[:2]); v = np.broadcast_to(y[k0:k1 + 1, None], p.shape[:2])
            self.grid(p, n, place(strip, np.broadcast_to(q[:, 0, None], p.shape[:2]), x) if along_x else place(strip, x, v))

    def save(self, path, name):
        p, n, t, f = np.concatenate(self.p), np.concatenate(self.n), np.concatenate(self.t), np.concatenate(self.f)
        mirror = np.array([-1., 1, 1]); p, n = (p * mirror).astype('<f4'), unit(n * mirror).astype('<f4')                          # glTF is right-handed: x turns round, and with it the way round a face
        a, b, c = p[f[:, 0]], p[f[:, 1]], p[f[:, 2]]; assert (np.einsum('ij,ij->i', np.cross(b - a, c - a), n[f].sum(1)) < 0).mean() > .999; f = f[:, ::-1].astype('<u2')
        blobs, views = b'', []
        for data, target in ((p.tobytes(), 34962), (n.tobytes(), 34962), (t.astype('<f4').tobytes(), 34962), (f.tobytes(), 34963)):
            views.append(dict(buffer=0, byteOffset=len(blobs), byteLength=len(data), target=target)); blobs += data + b'\0' * (-len(data) % 4)
        doc = dict(asset=dict(version='2.0', generator='art/horn/make_model.py'), scene=0, scenes=[dict(nodes=[0])], nodes=[dict(name=name, mesh=0)], materials=[dict(name='Horn', pbrMetallicRoughness={})],
                   meshes=[dict(name=name, primitives=[dict(attributes=dict(POSITION=0, NORMAL=1, TEXCOORD_0=2), indices=3, material=0)])], buffers=[dict(byteLength=len(blobs))], bufferViews=views,
                   accessors=[dict(bufferView=0, componentType=5126, count=len(p), type='VEC3', min=p.min(0).tolist(), max=p.max(0).tolist()), dict(bufferView=1, componentType=5126, count=len(p), type='VEC3'),
                              dict(bufferView=2, componentType=5126, count=len(p), type='VEC2'), dict(bufferView=3, componentType=5123, count=f.size, type='SCALAR')])
        head = json.dumps(doc, separators=(',', ':')).encode(); head += b' ' * (-len(head) % 4)
        path.write_bytes(struct.pack('<4sII', b'glTF', 2, 28 + len(head) + len(blobs)) + struct.pack('<I4s', len(head), b'JSON') + head + struct.pack('<I4s', len(blobs), b'BIN\0') + blobs)
        return len(f), p


# ---- the pieces
mm = lambda x: x * SIZE                                                                                 # a length on the icon


def band(m, u0, u1, thick, bead, sides, strip, plain=False):
    """A metal ring with a rolled bead at both ends."""
    e, r = bead / (LEN / SIZE), lambda u: float(rad(u)) + mm(thick)
    prof = [(u0, float(rad(u0)) - .001), (u0, r(u0) + mm(bead) * .5), (u1, r(u1) + mm(bead) * .5), (u1, float(rad(u1)) - .001)] if plain else \
        [(u0 - e, float(rad(u0)) - .001), (u0 - e, r(u0)), (u0, r(u0) + mm(bead)), (u0 + e, r(u0) + .0003), (u1 - e, r(u1) + .0003), (u1, r(u1) + mm(bead)), (u1 + e, r(u1)), (u1 + e, float(rad(u1)) - .001)]
    m.tube(prof, sides, strip)


def studs(m, u, count, size, lift, brass=True):
    c, t, f, b = at(np.array(u)); r = mm(size)
    for k in range(count):
        a = 2 * np.pi * (k + .5) / count; d = math.cos(a) * f + math.sin(a) * b; e = np.cross(t, d); o = c + d * (float(rad(u)) + mm(lift) - r * .15); q = np.linspace(0, 2 * np.pi, 7)[:-1]
        ring = lambda h, w: o + d * r * h + (np.cos(q)[:, None] * t + np.sin(q)[:, None] * e) * r * w
        p = np.vstack([ring(0, 1), ring(.7, .72), [o + d * r]]); n = np.vstack([p[:6] - o + d * r * .25, p[6:12] - o, [d]]); i = np.arange(6); j = (i + 1) % 6
        x = (.05 if brass else .55) + .2 * (np.r_[np.cos(q), np.cos(q) * .6, 0] * .5 + .5); y = np.r_[np.sin(q), np.sin(q) * .6, 0] * .4 + .5
        m.add(p, n, place('knob', x, y), np.concatenate([np.stack([i, j, j + 6], 1), np.stack([i, j + 6, i + 6], 1), np.stack([i + 6, j + 6, np.full(6, 12)], 1)]))


BEND = unit(C[int(.99 * N)] + C[0] - 2 * C[int(.5 * N)])                                                 # towards the hollow side of the horn


def hollow(u):
    """The angle round the horn that looks to its hollow side."""
    _, _, f, b = [q[0] for q in at(np.array([u]))]
    return math.atan2(b @ BEND, f @ BEND)


def ring(m, u, parts, size=.034, wire=.009):
    """The steel ring the strap hangs in, standing on the hollow side. Returns where the strap goes through."""
    c, t, f, b = [q[0] for q in at(np.array([u]))]; a = hollow(u); d = math.cos(a) * f + math.sin(a) * b; o = c + d * (float(rad(u)) + mm(.012 + size * .7)); w = np.linspace(0, 2 * np.pi, parts + 1); v = np.linspace(0, 2 * np.pi, 5)
    out = np.cos(w)[:, None] * d + np.sin(w)[:, None] * t; e = np.cross(d, t); n = np.cos(v)[None, :, None] * out[:, None] + np.sin(v)[None, :, None] * e
    m.grid(o + out[:, None] * mm(size) + n * mm(wire), n, place('knob', .55 + .4 * np.broadcast_to(w[:, None] / (2 * np.pi), n.shape[:2]), np.broadcast_to(v[None] / (2 * np.pi), n.shape[:2])))
    return o + d * mm(size) * .55


def strap(m, a, b, steps, u0, u1, width=.040, thick=.010):
    """A leather strap from ring to ring that lies close along the hollow side of the horn."""
    u = np.linspace(u0, u1, steps + 1); w = np.linspace(0, 1, steps + 1); c, t, f, o = at(u); g = np.array([hollow(x) for x in u]); d = np.cos(g)[:, None] * f + np.sin(g)[:, None] * o
    p = c + d * (rad(u) + mm(.030 + .022 * np.sin(w * np.pi * 3) ** 2))[:, None]; p[0], p[-1] = a, b
    t = unit(np.gradient(p, axis=0)); e = unit(np.cross(t, d)); d = np.cross(e, t); h, k = mm(width), mm(thick)
    x = place('strap', np.broadcast_to((w * 1.0)[:, None], (steps + 1, 2)), np.broadcast_to([[.0, .92]], (steps + 1, 2)))
    for s in (-1, 1): m.grid(np.stack([p - e * h + d * k * s, p + e * h + d * k * s], 1), np.broadcast_to(d[:, None] * s, (steps + 1, 2, 3)), x)
    x = place('strap', np.broadcast_to(w[:, None], (steps + 1, 2)), np.broadcast_to([[.95, 1.]], (steps + 1, 2)))
    for s in (-1, 1): m.grid(np.stack([p + e * h * s - d * k, p + e * h * s + d * k], 1), np.broadcast_to(e[:, None] * s, (steps + 1, 2, 3)), x)


def build(level):
    m = Mesh(); near = level == 0; sides = (22, 14, 9, 6)[level]; rows = (36, 20, 11, 6)[level]
    m.tube([(u, float(rad(u))) for u in np.linspace(0, .985, rows + 1)], sides, 'horn', along_x=True)
    m.tube([(u, float(rad(u)) - mm(.016) * min(1, (1 - u) * 40 + .3)) for u in np.linspace(.995, .52, (8, 5, 3, 2)[level])], sides, 'inside', inward=True)
    r1 = float(rad(1.)); lip = [(.985 + mm(.030) * math.cos(q) / LEN, r1 + mm(.008 + .030 * math.sin(q))) for q in np.linspace(np.pi * .95, -np.pi * .72, (8, 5, 4, 3)[level])]
    m.tube(lip, sides, 'lip')
    band(m, .915, .978, .018, .012, sides, 'bell', not near)
    if level < 3: band(m, .545, .610, .016, .011, sides, 'belly', not near)
    if level < 2:
        band(m, .862, .898, .014, .010, sides, 'ring', not near); band(m, .262, .286, .012, .009, max(sides - 6, 8), 'neck', not near); band(m, .075, .100, .012, .008, max(sides - 6, 8), 'collar', not near)
    mouth = [(.02, .038), (.012, .056), (-.012, .060), (-.030, .072), (-.046, .078), (-.056, .070), (-.052, .050), (-.030, .024), (.0, .012)]
    mouth = mouth if near else [mouth[i] for i in ((0, 2, 4, 5, 7) if level == 1 else (0, 4, 5))]
    m.tube([(u, mm(r)) for u, r in mouth], max(sides - 6, 5), 'mouth')
    if near: studs(m, .947, 14, .021, .018); studs(m, .5775, 10, .017, .016)
    if level < 3:
        a, b = ring(m, .274, (10, 7, 5)[level]), ring(m, .880, (10, 7, 5)[level]); strap(m, a, b, (20, 10, 6)[level], .30, .855)
    return m


# ---- the textures
def grid(nu, nv, seed, u, v):
    """Soft noise that closes round v; u and v 0 to 1."""
    g = np.random.default_rng(seed).random((nv, nu + 1)); x = np.clip(u, 0, 1) * nu; i = np.floor(x).astype(int).clip(0, nu - 1); fx = ss(0, 1, x - i); y = (v % 1) * nv; j = np.floor(y).astype(int); fy = ss(0, 1, y - j); j0, j1 = j % nv, (j + 1) % nv
    return (g[j0, i] * (1 - fx) + g[j0, i + 1] * fx) * (1 - fy) + (g[j1, i] * (1 - fx) + g[j1, i + 1] * fx) * fy


def cut(d, w):
    return np.clip(1 - np.abs(d) / w, 0, 1)


def carving(u, v):
    """The icon's carving at (u along, v round): height and colour. Lengths in units of the icon."""
    H = np.zeros(u.shape); groove = np.zeros(u.shape); L = LEN / SIZE; R = lambda x: rad(x) / SIZE

    def knot(u0, u1, turns):
        mid, half = (u0 + u1) / 2, (u1 - u0) / 2; inside = ss(u0, u0 + .004, u) * ss(u1, u1 - .004, u); w = half * L * .27; best = np.full(u.shape, -1.); edge = np.zeros(u.shape)
        for k in range(3):
            ph = 2 * np.pi * (turns * v + k / 3); d = (u - (mid + .66 * half * np.sin(ph))) * L / np.sqrt(1 + (.66 * half * L * 2 * np.pi * turns * np.cos(ph) / (2 * np.pi * R(mid))) ** 2); z = np.sin(2 * ph) * .5
            on = np.abs(d) < w; h = np.sqrt(np.clip(1 - (d / w) ** 2, 0, 1)) + z * .9; take = on & (h > best); best = np.where(take, h, best); rim = np.clip((np.abs(d) - w * .72) / (w * .28), 0, 1) * on; edge = np.where(take, rim, edge)
        return inside, np.where(best > -1, np.clip(best, -.4, 1.4), -1.1), np.where(best > -1, edge, 1.)

    for a0, a1, n in ((.315, .425, 3), (.700, .840, 4)):
        ins, lay, edge = knot(a0, a1, n); H += ins * (lay * .013 - .010); groove = np.maximum(groove, ins * np.clip(edge ** .7 * .95 + (lay < -1) * 1., 0, 1))
        for e in (a0 - .010, a0 - .002, a1 + .002, a1 + .010):
            g = cut((u - e) * L, .009); H -= .007 * g; groove = np.maximum(groove, g)
    for e, n, sg in ((.445, 22, 1), (.685, 30, -1)):                                                    # wolf teeth beside each plait
        tri = np.abs(((v * n) % 1) - .5) * 2; h = (u - e) * sg / .030; g = ((h > 0) & (h < 1 - tri)) * 1. * np.clip((1 - tri - h) * 6, 0, 1) * np.clip(h * 8, 0, 1); H -= .008 * g; groove = np.maximum(groove, g * .9)
    tw = cut(((u * 26 + v) % 1 - .5) / 26 * L, .009) * ss(.10, .115, u) * ss(.262, .25, u); H -= .006 * tw; groove = np.maximum(groove, tw)      # and a spiral on the neck
    grain = grid(24, 90, 1, u, v) * .5 + grid(70, 260, 2, u, v) * .3 + grid(200, 512, 4, u, v) * .2; H += (grain - .5) * .0045 * ss(-.1, .45, u)
    cr = cut(grid(10, 60, 7, u, v) - .5, .018) * ss(.42, .6, grid(9, 14, 8, u, v)); groove = np.maximum(groove, cr * .5); H -= cr * .0015
    age = grid(7, 7, 9, u, v) * .6 + grid(26, 20, 10, u, v) * .4; dark = ss(.36, .06, u)[..., None]; old = .55 * ss(.45, .75, age)[..., None]; g = .88 * np.clip(groove, 0, 1)[..., None]
    col = lin('#dcb873') * (1 - dark) + lin('#2a1a11') * dark; col = (col * (1 - old) + lin('#8f5a24') * old) * (.74 + .52 * grain[..., None]); col = (col * (1 - g) + lin('#1d0e06') * g) * (1 + .12 * ss(0, .008, H)[..., None])
    return H * SIZE, col, groove


def paint():
    color, height, orm = np.zeros((T, T, 3)), np.zeros((T, T)), np.zeros((T, T, 3)); across = np.zeros((T, T)); along = np.zeros((T, T)); x = (np.arange(T) + .5)[None] / T
    for name, (y0, h) in STRIPS.items():
        y = np.clip((np.arange(h) + .5 - PAD) / (h - 2 * PAD), -.05, 1.05)[:, None]; X, Y = np.broadcast_to(x, (h, T)), np.broadcast_to(y, (h, T)); s = slice(y0, y0 + h)
        if name == 'horn':
            H, c, g = carving(X, Y); shade = np.ones(X.shape)
            for a, b in ((-.02, .100), (.262, .286), (.545, .610), (.862, 1.)): shade *= 1 - .55 * ss(.022, .002, np.maximum(a - X, X - b)) * (np.maximum(a - X, X - b) > -.004)
            color[s], height[s], orm[s] = c * (.55 + .45 * shade[..., None]), H, np.stack([shade * (1 - .5 * g), np.clip(.46 + .25 * g + .10 * (grid(60, 80, 11, X, Y) - .5), 0, 1), np.zeros(X.shape)], -1); across[s], along[s] = LEN / T, (2 * np.pi * rad(X) / (h - 2 * PAD))
            continue
        y01 = np.clip(Y, 0, 1); rub = grid(4, 90, 21, y01, X) * .5 + grid(9, 512, 22, y01, X) * .5; spots = grid(12, 40, 23, y01, X)       # brushed round the horn, and stains
        if name in ('inside', 'strap'):
            if name == 'inside': c = lin('#3a2417') * (1.25 - 1.05 * ss(.0, .8, y01))[..., None] * (.8 + .4 * rub[..., None]); o, r, H = 1 - .8 * ss(0, .7, y01), .8 * np.ones(X.shape), (rub - .5) * .0004
            else:
                e = np.minimum(y01, .92 - y01) / .92; hide = grid(200, 30, 24, X, y01) * .5 + grid(60, 12, 25, X, y01) * .5; side = y01 > .935; seam = cut(e - .13, .05) * (np.abs((X * 46) % 1 - .5) < .33) * ~side; H = -(hide - .5) * .0006 + seam * .0007 - ss(.05, .0, e) * .0006 * ~side
                c = lin('#8a4a22') * (.62 + .7 * hide[..., None]) * (1 - .45 * ss(.08, .0, e) * ~side)[..., None] * np.where(side, .55, 1)[..., None]; c = c * (1 - seam[..., None]) + lin('#d9b878') * .8 * seam[..., None]; o, r = 1 - .3 * cut(e - .13, .09), .62 - .1 * hide
            color[s], height[s], orm[s] = c, H, np.stack([o * np.ones(X.shape), r, np.zeros(X.shape)], -1); across[s], along[s] = (.45 if name == 'strap' else .4) / T, .03 / h
            continue
        brass = {'collar': 1., 'lip': 1., 'mouth': 1., 'knob': (X < .5) * 1.}.get(name, 0.) * np.ones(X.shape); edge = np.minimum(y01, 1 - y01) if name in ('bell', 'ring', 'belly', 'neck', 'collar') else np.ones(X.shape)
        bead = ss(.30, .20, edge) * ss(.06, .12, edge); fold = cut(edge - .33, .07); brass = np.where(name in ('bell', 'ring', 'belly', 'neck'), ss(.29, .25, edge), brass)               # the rolled edge of a steel band is brass, as on the icon
        pit = ss(.62, .85, spots) * .6 + ss(.55, .9, grid(20, 200, 26, y01, X)) * .3; o = np.clip(1 - .7 * fold - .8 * ss(.05, 0, edge), .1, 1)
        for n, w in (((14, .30),) if name == 'bell' else ((10, .36),) if name == 'belly' else ()):       # the shade round every stud
            dx = ((X * n) % 1 - .5) / n * 2 * np.pi * float(rad(.947 if name == 'bell' else .5775)); dy = (Y - .5) * (.0675 if name == 'bell' else .070) * LEN; o = o * (1 - .7 * ss(.0088, .0050, np.hypot(dx, dy)))
        c = (lin('#b9bec6') * (1 - brass[..., None]) + lin('#d59c3c') * brass[..., None]) * (.80 + .34 * rub[..., None]) * (1 - .45 * pit[..., None]) * (.35 + .65 * o[..., None])
        color[s], height[s], orm[s] = c, (rub - .5) * .00022 - pit * .00018, np.stack([o, np.clip(.30 + .10 * rub + .28 * pit + .25 * (1 - o), 0, 1), np.clip(1 - .35 * pit - .3 * (1 - o), 0, 1)], -1); across[s], along[s] = .35 / T, .02 / h
    gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) / (2 * across); gy = np.zeros((T, T))
    for name, (y0, h) in STRIPS.items(): gy[y0:y0 + h] = np.gradient(height[y0:y0 + h], axis=0) / along[y0:y0 + h]
    n = unit(np.stack([-gx, gy, np.ones((T, T))], -1))                                                   # green looks up on the picture
    return srgb(color), n * .5 + .5, orm


def picture(path, a):
    buffer = io.BytesIO(); Image.fromarray(np.round(np.clip(a, 0, 1) * 255).astype('u1'), 'RGB').save(buffer, 'PNG', optimize=True); path.write_bytes(buffer.getvalue())
    return len(buffer.getvalue())


def main():
    ap = argparse.ArgumentParser(); ap.add_argument('--out', default=str(ROOT)); out = Path(ap.parse_args().out) / 'models'; (out / 'textures').mkdir(parents=True, exist_ok=True)
    for level in range(4):
        faces, p = build(level).save(out / ('war-horn.glb' if level == 0 else f'war-horn_lod{level}.glb'), 'war_horn')
        print(f'level {level}: {faces} triangles, {len(p)} vertices, box', p.min(0).round(3), p.max(0).round(3))
    print('mouthpiece to bell %.3f m' % np.linalg.norm(at(np.array([1.]))[0][0] - at(np.array([-.056]))[0][0]), 'mouthpiece at', at(np.array([-.056]))[0][0].round(3))
    for name, a in zip(('albedo', 'normal', 'orm'), paint()): print(f'horn_{name}.png', picture(out / 'textures' / f'horn_{name}.png', a))


if __name__ == '__main__':
    main()
