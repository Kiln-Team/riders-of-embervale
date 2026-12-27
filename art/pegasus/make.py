# SPDX-License-Identifier: MIT
"""Builds the pegasus from the finished war horse: python3 make.py [level ...] -> models/pegasus.glb, pegasus_lod1..3.glb.
Reads the horse's committed glb (never changes it), opens the barding where the wing grows, swells the shoulder, adds both wings, the feathers that run over into the coat, and the wing joints after the horse's own."""
import json
import os
import struct
import sys

import numpy as np

import barding
import feathers
import horsekit
import quill
import wing
from look import glbz, raster

# The joints' own axes as the game's winged creatures have them (raven, bat, bird, vulture, dragon), seen in the game, where x is mirrored: X out along the bone on both sides, Z ahead, so Y is up on the right wing and
# down on the left. Clips and blends don't care; a solver of the engine that turns a chain does (the horse's legs, whose Y lies along the bone, stood out sideways).
OWN = {'L': np.diag([-1., -1, 1, 1]), 'R': np.diag([-1., 1, -1, 1])}
ORDER = ['WH_Coat', 'WH_Hoof', 'WH_Mouth', 'WH_Eye', 'WH_Hair', 'WH_Steel', 'WH_Brass', 'WH_Leather', 'WH_Cloth', 'WH_Feather']
MASKED = ('WH_Hair', 'WH_Feather'); TWO = ('WH_Hair', 'WH_Steel', 'WH_Brass', 'WH_Leather', 'WH_Cloth', 'WH_Feather')
Z0, Y0 = wing.S[2] - .02, wing.S[1] - .02                           # the middle of the wing's root on the side of the body


def top4(W, n):
    """{joint index: share per vertex} -> joints and weights, four at most."""
    k = sorted(W); A = np.stack([np.broadcast_to(W[j], n) for j in k], 1).astype(float); o = np.argsort(-A, 1)[:, :4]; w = np.take_along_axis(A, o, 1); j = np.array(k)[o]
    if w.shape[1] < 4:
        w = np.pad(w, ((0, 0), (0, 4 - w.shape[1]))); j = np.pad(j, ((0, 0), (0, 4 - j.shape[1])))
    w[w < .004] = 0; w /= w.sum(1, keepdims=True); return np.where(w > 0, j, 0), w


def smooth_normals(P, I, old):
    """New normals after a move: joined over texture seams."""
    key = np.round(P / 1e-4).astype(np.int64); _, inv = np.unique(key, axis=0, return_inverse=True); inv = inv.ravel(); N = np.zeros((inv.max() + 1, 3)); f = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]])
    for k in range(3):
        np.add.at(N, inv[I[:, k]], f)
    N = N[inv]; return N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12)


def shoulder(q, idx):
    """The muscle that carries the wing: the coat rises towards the root and goes a little with the wing's shoulder joint."""
    P = q['P'].astype(float); N = q['N'].astype(float); out = P.copy(); W = [(q['J'][:, k], q['W'][:, k].astype(float)) for k in range(4)]; add = {}
    for s, side in ((1, 'L'), (-1, 'R')):
        m = P[:, 0] * s > .03; r = np.hypot((P[:, 2] - Z0) / 1.25, P[:, 1] - Y0); k = np.exp(-(r / .20) ** 2) * m * np.clip(P[:, 0] * s / .10, 0, 1); d = N * .4 + np.array([s, .1, 0]) * .6; out += d * (.045 * k)[:, None]
        r2 = np.hypot((P[:, 2] - Z0 + .30) / 1.5, P[:, 1] - Y0 - .06); out += d * (.018 * np.exp(-(r2 / .14) ** 2) * m)[:, None]        # and its tail towards the back
        add[side] = .55 * np.exp(-(r / .17) ** 2) * m
    f = out - P; moved = np.linalg.norm(f, axis=1) > 1e-5; n = smooth_normals(out, q['I'], N); n0 = smooth_normals(P, q['I'], N); R = N + (n - n0); q['P'] = out; q['N'] = np.where(moved[:, None], R / np.linalg.norm(R, axis=1, keepdims=True), N)
    D = {}
    for j, w in W:
        for a in np.unique(j):
            D[int(a)] = D.get(int(a), 0) + np.where(j == a, w, 0) * (1 - add['L'] - add['R'])
    D[idx[wing.NAME('base', 'L')]] = add['L']; D[idx[wing.NAME('base', 'R')]] = add['R']; q['J'], q['W'] = top4(D, len(P)); return q


def skirt(coat, armp, level, idx, tack):
    """Short feathers on shoulder and back, from the wing out into the coat. Laid on the skin seen from the side."""
    if level > 1:
        return []
    n = 700; reach = 1.6; c = raster.camera((6, 1.9, .55), (0, 1.9, .55), 50, n, n, ortho=reach); Zc, PR, TR, BC = raster.raster(c, [dict(P=coat['P'], I=coat['I'], two=True), dict(P=armp['P'], I=armp['I'], two=True)]); X = np.where(PR >= 0, 6 - Zc, np.nan).reshape(n, n); k = n / reach
    Zt, Pt = raster.raster(c, [dict(P=tack['P'], I=tack['I'], two=True)])[:2]; Xt = np.where(Pt >= 0, 6 - Zt, -9.).reshape(n, n); Xs = X.copy()
    for _ in range(12):                                            # soften the crease between body and arm
        Xs = np.nanmean(np.stack([Xs, np.roll(Xs, 2, 0), np.roll(Xs, -2, 0), np.roll(Xs, 2, 1), np.roll(Xs, -2, 1)]), 0) if False else np.maximum(X, (Xs + np.roll(Xs, 2, 0) + np.roll(Xs, -2, 0) + np.roll(Xs, 2, 1) + np.roll(Xs, -2, 1)) / 5)
    def at(z, y):
        # seen from +x with y up the picture's right is -z
        i = np.clip(n / 2 - (y - 1.9) * k - .5, 1, n - 2); j = np.clip(n / 2 - (z - .55) * k - .5, 1, n - 2); a, b = np.floor(i).astype(int), np.floor(j).astype(int); u, v = i - a, j - b; return (Xs[a, b] * (1 - v) + Xs[a, b + 1] * v) * (1 - u) + (Xs[a + 1, b] * (1 - v) + Xs[a + 1, b + 1] * v) * u
    rnd = np.random.default_rng(5); out = []; cp = coat['P']; near = cp[:, 0] > .02; C = cp[near]; J, W = coat['J'][near], coat['W'][near]
    rings = [(.345, .125, 25), (.290, .150, 23), (.235, .165, 21), (.180, .175, 17), (.125, .175, 12)] if level == 0 else [(.31, .19, 15), (.22, .21, 12), (.13, .21, 8)]
    for r, (rad, L, cnt) in enumerate(rings):                      # the outermost ring first: each lies under the next
        for a in np.linspace(-40, 235, cnt) + (4 if r % 2 else -3):
            j = rnd.uniform(-1, 1, 5); t = np.radians(a + 2.5 * j[0]); R = rad * (1 + .07 * j[1]); z = Z0 + R * 1.18 * np.cos(t) - .02; y = Y0 + R * .82 * np.sin(t) + .01
            if y > 2.155 or y < 1.72:
                continue
            tow = np.array([Z0 - z, Y0 - y]); tow /= np.linalg.norm(tow) + 1e-6; d = np.array([-1., -.06]) + .55 * tow * (1 if np.cos(t) > -.2 else .15) + np.array([0, .10 * j[2]]); d /= np.linalg.norm(d); l = L * (1 + .12 * j[3]) * (1.35 if np.cos(t) < -.3 else 1); kind = 'L' if l < .19 else 'C'; nn, m = (4, 3) if level == 0 else (3, 2)
            s = feathers.rows(kind, nn); T = feathers.cols(kind, s, m); w = quill.CELLS[kind][2] * .92 * (l / quill.CELLS[kind][1]) ** .5 * (1 if level == 0 else 1.5); ss_ = np.repeat(s[:, None], m, 1).ravel(); tt = (T * w).ravel(); zz = z + d[0] * ss_ * l + d[1] * tt * -1; yy = y + d[1] * ss_ * l + d[0] * tt * -1 * -1 * -1
            i_ = np.clip(n / 2 - (yy - 1.9) * k, 0, n - 1).astype(int); j_ = np.clip(n / 2 - (zz - .55) * k, 0, n - 1).astype(int)
            if np.cos(t) < 0 and np.sin(t) < .35 and (Xt[i_, j_] > -9).mean() > .2:      # none on the saddle: they would stay behind there when the wing goes up
                continue
            xx = at(zz, yy); base = .0025 + .0035 * r; P = np.stack([xx + base + .010 * ss_ ** 1.5 * (1 + .4 * j[4]) - .5 * np.abs(tt) ** 1.5 + .05 * tt, yy, zz], 1)
            if np.isnan(P).any() or np.ptp(P[:, 0]) > .30:
                continue
            I = feathers.oriented(P, feathers.grid(nn, m), np.array([1., .3, 0])); N = feathers.normals(P, I); q = np.argmin(((C - P[0]) ** 2).sum(1)); D = {}
            hold = np.clip(1.1 - rad / .30, 0, .8)
            for a_, b_ in zip(J[q], W[q]):
                D[int(a_)] = D.get(int(a_), 0) + b_ * (1 - hold)
            for nme, b_ in (('base', .45), ('arm', .55)):
                D[idx[wing.NAME(nme, 'L')]] = D.get(idx[wing.NAME(nme, 'L')], 0) + hold * b_
            out.append(dict(P=P, N=N, UV=quill.uv(kind, int(rnd.integers(0, 4)), ss_, T.ravel()), I=I, Wi={a_: np.full(len(P), b_) for a_, b_ in D.items()}, tag='skirt'))
    return out


def side(parts, idx, s):
    """Wing parts of the left -> arrays of one side with joint numbers."""
    out = []
    for p in parts:
        W = p.get('Wi') or {idx[wing.NAME(j, 'L')]: w for j, w in p['W'].items()}; J, w = top4(W, len(p['P'])); q = dict(P=p['P'], N=p['N'], UV=p['UV'], I=p['I'], J=J, W=w, tag=p['tag'])
        if s == 'R':
            q['P'] = q['P'] * [-1, 1, 1]; q['N'] = q['N'] * [-1, 1, 1]; q['I'] = q['I'][:, ::-1]; q['J'] = FLIP[q['J']]
        out.append(q)
    return out


def join(L):
    o = 0; I = []
    for p in L:
        I.append(p['I'] + o); o += len(p['P'])
    return dict(I=np.concatenate(I), **{k: np.concatenate([p[k] for p in L]) for k in ('P', 'N', 'UV', 'J', 'W')})


def write(prims, src, path):
    """The horse's own nodes, skin and bind matrices, the wing joints after them."""
    b = open(src, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; J = json.loads(b[20:20 + n]); B = b[28 + n:]; bins, views, acc = [], [], []; pos = 0

    def add(raw, comp, typ, count, target=None, lo=None, hi=None):
        nonlocal pos; raw = raw + b'\0' * (-len(raw) % 4); v = dict(buffer=0, byteOffset=pos, byteLength=len(raw)); pos += len(raw); bins.append(raw)
        if target:
            v['target'] = target
        views.append(v); a = dict(bufferView=len(views) - 1, componentType=comp, count=count, type=typ)
        if lo:
            a.update(min=lo, max=hi)
        acc.append(a); return len(acc) - 1
    nodes = [dict(x) for x in J['nodes']]; sk = dict(J['skins'][0]); old = J['accessors'][sk['inverseBindMatrices']]; bv = J['bufferViews'][old['bufferView']]; o = bv.get('byteOffset', 0) + old.get('byteOffset', 0); ibm = np.frombuffer(B, '<f4', 16 * old['count'], o).reshape(-1, 4, 4)
    W = {nodes[j]['name']: np.linalg.inv(ibm[i].T.astype(float)) for i, j in enumerate(sk['joints'])}; W.update({j: F @ OWN[j[-1]] for j, F in wing.rest().items()}); num = {x['name']: i for i, x in enumerate(nodes)}; js = list(sk['joints']); new = []
    for j in wing.JOINTS:
        p = wing.PARENT[j]; M = np.linalg.inv(W[p]) @ W[j]; q = quat(M[:3, :3] / np.linalg.norm(M[:3, :3], axis=0)); num[j] = len(nodes); nodes.append(dict(name=j, translation=[round(float(v), 7) for v in M[:3, 3]], rotation=[round(float(v), 8) for v in q])); par = nodes[num[p]]; par['children'] = par.get('children', []) + [num[j]]; js.append(num[j]); new.append(np.linalg.inv(W[j]).T)
    ib = add(np.concatenate([ibm, np.array(new, '<f4')]).astype('<f4').tobytes(), 5126, 'MAT4', len(js)); sk.update(joints=js, inverseBindMatrices=ib); pr, mats, info = [], [], {}
    for name in [x for x in ORDER if x in prims]:
        q = prims[name]; c = len(q['P'])
        if c > 65535:
            raise ValueError(f'{name}: {c} vertices, the cook takes 65535')
        P = q['P'].astype('<f4'); w = np.round(q['W'] * 65535).astype(int); w[np.arange(c), w.argmax(1)] += 65535 - w.sum(1); N = q['N'] / np.linalg.norm(q['N'], axis=1, keepdims=True)
        at = dict(POSITION=add(P.tobytes(), 5126, 'VEC3', c, 34962, P.min(0).tolist(), P.max(0).tolist()), NORMAL=add(N.astype('<f4').tobytes(), 5126, 'VEC3', c, 34962), TEXCOORD_0=add(q['UV'].astype('<f4').tobytes(), 5126, 'VEC2', c, 34962), JOINTS_0=add(q['J'].astype('u1').tobytes(), 5121, 'VEC4', c, 34962), WEIGHTS_0=add(w.astype('<u2').tobytes(), 5123, 'VEC4', c, 34962)); acc[at['WEIGHTS_0']]['normalized'] = True
        pr.append(dict(attributes=at, indices=add(q['I'].astype('<u2').tobytes(), 5123, 'SCALAR', q['I'].size, 34963), material=len(mats), mode=4)); m = dict(name=name, pbrMetallicRoughness=dict(metallicFactor=0, roughnessFactor=.6))
        if name in TWO:
            m['doubleSided'] = True
        if name in MASKED:
            m['alphaMode'] = 'MASK'
        mats.append(m); info[name] = (len(q['I']), c)
    out = dict(asset=dict(version='2.0', generator='kiln-warhorse pegasus art/pegasus/make.py'), scene=J.get('scene', 0), scenes=J['scenes'], nodes=nodes, skins=[sk], meshes=[dict(name='Pegasus', primitives=pr)], materials=mats, accessors=acc, bufferViews=views, buffers=[dict(byteLength=pos)])
    j = json.dumps(out, separators=(',', ':')).encode(); j += b' ' * (-len(j) % 4); bb = b''.join(bins); open(path, 'wb').write(struct.pack('<III', 0x46546C67, 2, 28 + len(j) + len(bb)) + struct.pack('<II', len(j), 0x4E4F534A) + j + struct.pack('<II', len(bb), 0x004E4942) + bb); return info


def quat(R):
    K = np.array([[R[0, 0] - R[1, 1] - R[2, 2], 0, 0, 0], [R[0, 1] + R[1, 0], R[1, 1] - R[0, 0] - R[2, 2], 0, 0], [R[0, 2] + R[2, 0], R[1, 2] + R[2, 1], R[2, 2] - R[0, 0] - R[1, 1], 0], [R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1], R[0, 0] + R[1, 1] + R[2, 2]]]) / 3; w, v = np.linalg.eigh(K); q = v[:, -1]; return q if q[3] >= 0 else -q


FLIP = None


def make(level):
    global FLIP
    src = f"{horsekit.HORSE}/models/warhorse{'' if level == 0 else f'_lod{level}'}.glb"; pr, names, _ = glbz.mesh(src); base = glbz.mesh(f'{horsekit.HORSE}/models/warhorse.glb')[1]; assert names == base; names = horsekit.flat_legs(names) + wing.JOINTS; idx = {n: i for i, n in enumerate(names)}
    FLIP = np.arange(len(names))
    for n in names:                                               # left and right of the horse's own joints
        for a, b in (('_L', '_R'), ('_l', '_r'), ('_fl', '_fr'), ('_rl', '_rr')):
            if n.endswith(a) and n[:-len(a)] + b in idx:
                m = idx[n[:-len(a)] + b]; FLIP[idx[n]] = m; FLIP[m] = idx[n]
    D = {q['mat']: {k: (v.astype(float) if k in ('P', 'N', 'UV', 'W') else v) for k, v in q.items() if k != 'mat'} for q in pr}; D = barding.open_up(D, level); D['WH_Coat'] = shoulder(D['WH_Coat'], idx)
    parts = feathers.build(level); left = parts + skirt(D['WH_Coat'], parts[0], level, idx, D['WH_Leather']); D['WH_Feather'] = join(side(left, idx, 'L') + side(left, idx, 'R')); os.makedirs(horsekit.MODELS, exist_ok=True); info = write(D, f'{horsekit.HORSE}/models/warhorse.glb', f"{horsekit.MODELS}/pegasus{'' if level == 0 else f'_lod{level}'}.glb"); print('LEVEL', level, 'triangles', sum(t for t, _ in info.values()), 'wings', info['WH_Feather'], info, flush=True)


if __name__ == '__main__':
    for l in [int(x) for x in sys.argv[1:]] or range(4):
        make(l)
