# SPDX-License-Identifier: MIT
"""Everything stiff, and the tongue, as finished nets with their places on the one picture they share (forge/horn.h paints it). parts.py <folder> writes horn.rows.npy; other scripts call stiff()."""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import sculpt
from clayfile import Clay
from rig import A, unit

KIND = dict(horn=0, claw=1, tooth=2, spine=3, eye=4, tongue=5); DENSE = dict(horn=1.2, claw=1.6, tooth=2.8, spine=.80, eye=2.4, tongue=1.5); RES = 2048; ROUND = 1.9; TONGUE = (.30, 1.72, .15)      # eye: how far round its picture reaches; tongue: from, to, half width, in the head's measure


def make(fine):
    Clay.fine = fine
    try: return sculpt.dragon()
    finally: Clay.fine = None


def skinlen(V): return np.r_[0, np.cumsum(np.linalg.norm(np.diff(V, axis=0), axis=2).mean(1))]       # the way along the outside, over the broken face to its middle


def sizes(c):
    """Length and radius of every piece, in metres."""
    out = []
    for q in c.parts:
        if q['kind'] == 'eye': out.append((2 * ROUND * c.eye[4] * c.q['head_l'] / 1.9 * c.size,) * 2 + (c.eye[4] * c.q['head_l'] / 1.9 * c.size,)); continue
        n, m = q['grid']; V = q['P'][:n * m].reshape(n, m, 3) * c.size; C = V.mean(1); L = np.linalg.norm(np.diff(C, axis=0), axis=1).sum() + np.linalg.norm(q['P'][-1] * c.size - C[-1]) if not q['broken'] else skinlen(V)[-1]; rad = np.linalg.norm(V - C[:, None], axis=2).max(1).max(); per = max(np.linalg.norm(V - np.roll(V, 1, 1), axis=2).sum(1).max(), 1e-4); out.append((per, L, rad))
    z = c.q['head_l'] / 1.9 * c.size; out.append((2 * TONGUE[2] * z, (TONGUE[1] - TONGUE[0]) * z, TONGUE[2] * z)); return out


def layout(c):
    """A rectangle for every piece (x, y from the top, w, h in pixels), rows of like height; the size is the largest that fits."""
    S = sizes(c); K = [q['kind'] for q in c.parts] + ['tongue']; W = A([[s[0], s[1]] for s in S]) * A([DENSE[k] for k in K])[:, None]; o = np.argsort(-W[:, 1], kind='stable'); gap = 7
    def put(px):
        x, y, row, R = gap, gap, 0, np.zeros((len(K), 4))
        for i in o:
            w, h = np.maximum(8, np.round(W[i] * px))
            if x + w + gap > RES: x, y, row = gap, y + row + gap, 0
            R[i] = x, y, w, h; x += w + gap; row = max(row, h)
            if x > RES or y + row + gap > RES: return None
        return R
    lo, hi = 20., 4000.
    for _ in range(40): m = (lo + hi) / 2; lo, hi = (m, hi) if put(m) is not None else (lo, m)
    return put(lo), S, lo


def face(q, c):
    """Where on a broken piece the break begins, as a part of its length; 0 for a whole one."""
    if not q['broken']: return 0.
    n, m = q['grid']; l = skinlen(q['P'][:n * m].reshape(n, m, 3)); return float(.985 * l[-4] / l[-1])


def rows(c):
    R, S, px = layout(c); out = []; rng = np.random.default_rng(3)
    for i, q in enumerate(c.parts + [dict(kind='tongue', on='jaw', name='tongue', count=0, broken=False)]):
        pale = 0. if q['kind'] in ('eye', 'tongue', 'tooth') else .72 if q['on'] == 'jaw' or q['name'].startswith('chin') else .30 if q['name'] in ('horn2', 'horn7', 'horn8', 'horn9') else 0.; out.append([*R[i], KIND[q['kind']], S[i][1], S[i][2], rng.uniform(1, 40), pale, q['count'] if q['kind'] != 'spine' else 0, face(q, c), ROUND])
    print('ATLAS', len(out), 'pieces,', round(px), 'pixels per metre, %.0f %% used' % (100 * (R[:, 2] * R[:, 3]).sum() / RES ** 2)); return A(out, 'f4')


def outwards(P, F, C): n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); return F if (np.einsum('ij,ij->i', n, P[F].mean(1) - C[F].mean(1)) > 0).mean() > .5 else F[:, ::-1]


def own(c, q, V, other, rng):
    """The second dragon's horns and spines: the same pieces about their own roots, longer or shorter, some lost; nothing that carries skin, teeth or claws."""
    f = rng.uniform(.62, 1.14) if q['kind'] == 'spine' else rng.uniform(.78, 1.16); gone = rng.random() < .10                              # drawn for every piece, so that all levels agree
    if not other or q['kind'] not in ('spine', 'horn') or q['name'].startswith('ray') or q['name'] in ('horn0', 'horn1', 'horn2'): return V
    if gone and q['name'].startswith(('sp', 'stud')) and not str(q['on']).startswith('spike'): return None
    n, m = q['grid']; o = V[:m].mean(0); return o + (V - o) * f if f < 1 else o + (V - o) * (1 + (f - 1) * np.clip(np.linalg.norm(V - o, axis=1) / max(1e-6, np.linalg.norm(V[-1] - o)), 0, 1)[:, None])


def stiff(c, R, small=0., eye=(11, 20), other=False):
    """All stiff pieces of both sides: list of (P, uv, W, F) in metres. R: the rectangles; pieces shorter than small are left out. other: the second dragon, who has both great horns whole and spines of her own."""
    out = []; X = A((-1, 1, 1.)); S = sizes(c); rng = np.random.default_rng(61); px = lambda r, u, v: np.stack([(r[0] + u * r[2]) / RES, 1 - (r[1] + (1 - v) * r[3]) / RES], -1)
    for i, q in enumerate(c.parts):
        Q, side = own(c, q, q['P'], other, rng), True if other and q['name'] == 'horn0' else q['side']
        if S[i][1] < small or Q is None or (other and q['name'] == 'horn0b'): continue
        if q['kind'] == 'eye':
            E, o, f, u, er = c.eye; a, b = np.meshgrid(np.linspace(0, ROUND, eye[0]), np.linspace(0, 2 * np.pi, eye[1] + 1), indexing='ij'); V = c.G(E + (o * np.cos(a)[..., None] + (u * np.cos(b)[..., None] + f * np.sin(b)[..., None]) * np.sin(a)[..., None]).reshape(-1, 3) * er) * c.size; uv = px(R[i], .5 + .5 * a / ROUND * np.sin(b), .5 + .5 * a / ROUND * np.cos(b)).reshape(-1, 2); n, m = eye; C = np.broadcast_to(c.G(E[None])[0] * c.size, V.shape); W = c.hang(V, 'eye_L'); tip = None
        else:
            n, m = q['grid']; G = np.concatenate([Q[:n * m].reshape(n, m, 3)] * 2, 1)[:, :m + 1] * c.size; ce = G[:, :m].mean(1); l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(ce, axis=0), axis=1))]; T = Q[-1] * c.size; e = .985 * skinlen(G[:, :m]) / skinlen(G[:, :m])[-1] if q['broken'] else l / (l[-1] + np.linalg.norm(T - ce[-1])); a, b = np.meshgrid(e, np.arange(m + 1) / m, indexing='ij'); V = np.vstack([G.reshape(-1, 3), np.repeat(T[None], m, 0)]); uv = np.vstack([px(R[i], b, a).reshape(-1, 2), px(R[i], (np.arange(m) + .5) / m, np.ones(m))]); C = np.vstack([np.repeat(ce, m + 1, 0), np.repeat(ce[-1:] if not q['broken'] else ce[-2:-1], m, 0)]); w = q['W']; W = np.vstack([np.concatenate([w[:n * m].reshape(n, m, -1)] * 2, 1)[:, :m + 1].reshape(n * (m + 1), -1), np.repeat(w[-1:], m, 0)]); tip = n * (m + 1)
        I = np.arange(n * (m + 1)).reshape(n, m + 1); a, b, d, g = I[:-1, :-1].ravel(), I[:-1, 1:].ravel(), I[1:, 1:].ravel(), I[1:, :-1].ravel(); F = np.vstack([np.c_[a, b, d], np.c_[a, d, g]]); F = F[~((V[F[:, 0]] == V[F[:, 1]]).all(1) | (V[F[:, 1]] == V[F[:, 2]]).all(1) | (V[F[:, 0]] == V[F[:, 2]]).all(1))]; F = outwards(V, F, C)
        if tip is not None: t = np.c_[I[-1, :-1], I[-1, 1:], tip + np.arange(m)]; ax = unit(ce[-1] - ce[-2]) if not q['broken'] else unit(ce[-4] - ce[-5]); F = np.vstack([F, outwards(V, t, np.broadcast_to(ce[-1] - ax * 3 * np.linalg.norm(G[-1, 0] - ce[-1]), V.shape))])
        for r in {True: (0, 1), 'R': (1,)}.get(side, (0,)): out.append((V * X if r else V, uv, c.right(W) if r else W, F[:, ::-1] if r else F))
    return out


def tongue(c, P, F, R):
    """The tongue's net (thinned elsewhere) with weights and its place on the picture: laid flat from above."""
    s = c.q['head_l'] / 1.9 * c.size; J = c.D(A([[0, 0, 0], [1, 0, 0], [0, 0, 1.]])) * c.size; ex, ez = unit(J[1] - J[0]), unit(J[2] - J[0]); L = (P - J[0]) @ np.c_[ex, ez] / s; r = R[-1]; u, v = .5 + .5 * L[:, 0] / TONGUE[2], (L[:, 1] - TONGUE[0]) / (TONGUE[1] - TONGUE[0]); u, v = np.clip(u, 0, 1), np.clip(v, 0, 1); uv = np.c_[(r[0] + u * r[2]) / RES, 1 - (r[1] + (1 - v) * r[3]) / RES]; W = c.hang(P / c.size, [f'tongue_{i}' for i in (1, 2, 3, 4)]); g = np.clip(1 - v / .18, 0, 1)[:, None]; k = np.zeros_like(W); k[:, c.rig.i('jaw')] = 1; return P, uv, W * (1 - g) + k * g, F


if __name__ == '__main__': np.save(f'{sys.argv[1]}/horn.rows.npy', rows(sculpt.dragon()))
