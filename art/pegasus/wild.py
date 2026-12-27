# SPDX-License-Identifier: MIT
"""The pegasus as it lives in the wild, with nothing on: python3 wild.py [level ...] -> models/wild_pegasus.glb, wild_pegasus_lod1..3.glb.
Its body is the bare horse's (models/wild*.glb, art/model/wild.py), its wings are the pegasus's own to the last feather, and its skeleton is the one of models/pegasus.glb, joint for joint: whatever moves a tamed one moves this one.
It only reads those files. HORSE may stay unset: the bare horse of today has the same shape under other leg joints, and every joint here goes by its name."""
import json
import os
import struct
import sys

import numpy as np

import feathers
import horsekit
import make
import quill
import wing
from look import glbz

HAIR = ('WH_Hair', 'WH_TuftF', 'WH_TuftR')
ORDER = ['WH_Coat', 'WH_Hoof', 'WH_Mouth', 'WH_Eye', 'WH_Hair', 'WH_TuftF', 'WH_TuftR', 'WH_Feather']


# Where feathers grow on the body, round the root of each wing: seen on a cylinder about the trunk, u metres ahead of the root and v metres over it, along the skin.
AXIS, ROUND = 1.80, .42                                            # its middle's height, and the radius that turns an angle into metres
ROOT = (make.Z0 + .02, ROUND * np.arctan2(make.Y0 + .02 - AXIS, .30))
AHEAD, BEHIND, ABOVE, BELOW = .34, .60, .27, .30                   # how far they reach from the root
#            how many rows, and in a row how close; shortest and longest plume; rows and columns of mesh
PLUMES = [dict(row=.050, col=.046, long=(.062, .150), mesh=(4, 3), wide=1.0), dict(row=.078, col=.070, long=(.085, .175), mesh=(3, 3), wide=1.35)]


def flat(ax, height, ahead):
    """A place on the skin (metres to the side, up, ahead) -> u, v."""
    return ahead - ROOT[0], ROUND * np.arctan2(height - AXIS, ax) - ROOT[1]


def reach(u, v):
    """0 at the root of the wing, 1 where the last plumes stand."""
    return np.hypot(np.where(u > 0, u / AHEAD, u / BEHIND), np.where(v > 0, v / ABOVE, v / BELOW))


def write(prims, like, path):
    """Skeleton, skin and bind matrices of `like`, as they are, with another mesh on them."""
    b = open(like, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; J = json.loads(b[20:20 + n]); B = b[28 + n:]; bins, views, acc = [], [], []; pos = 0

    def add(raw, comp, typ, count, target=None, **more):
        nonlocal pos; raw = raw + b'\0' * (-len(raw) % 4); views.append(dict(buffer=0, byteOffset=pos, byteLength=len(raw), **({'target': target} if target else {}))); pos += len(raw); bins.append(raw); acc.append(dict(bufferView=len(views) - 1, componentType=comp, count=count, type=typ, **more)); return len(acc) - 1
    sk = dict(J['skins'][0]); a = J['accessors'][sk['inverseBindMatrices']]; v = J['bufferViews'][a['bufferView']]; o = v.get('byteOffset', 0) + a.get('byteOffset', 0); sk['inverseBindMatrices'] = add(B[o:o + 64 * a['count']], 5126, 'MAT4', a['count']); pr, mats, info = [], [], {}
    for name in [x for x in ORDER if x in prims]:
        q = prims[name]; c = len(q['P']); assert c <= 65535, f'{name}: {c} corners, the cook takes 65535'
        P = q['P'].astype('<f4'); w = np.round(q['W'] * 65535).astype(int); w[np.arange(c), w.argmax(1)] += 65535 - w.sum(1); N = q['N'] / np.linalg.norm(q['N'], axis=1, keepdims=True)
        at = dict(POSITION=add(P.tobytes(), 5126, 'VEC3', c, 34962, min=P.min(0).tolist(), max=P.max(0).tolist()), NORMAL=add(N.astype('<f4').tobytes(), 5126, 'VEC3', c, 34962), TEXCOORD_0=add(q['UV'].astype('<f4').tobytes(), 5126, 'VEC2', c, 34962), JOINTS_0=add(q['J'].astype('u1').tobytes(), 5121, 'VEC4', c, 34962), WEIGHTS_0=add(w.astype('<u2').tobytes(), 5123, 'VEC4', c, 34962, normalized=True))
        pr.append(dict(attributes=at, indices=add(q['I'].astype('<u2').tobytes(), 5123, 'SCALAR', q['I'].size, 34963), material=len(mats), mode=4)); soft = name in (*HAIR, 'WH_Feather')
        mats.append(dict(name=name, pbrMetallicRoughness=dict(metallicFactor=0, roughnessFactor=.6), **({'doubleSided': True, 'alphaMode': 'MASK'} if soft else {}))); info[name] = (len(q['I']), c)
    out = dict(asset=dict(version='2.0', generator='kiln-warhorse pegasus art/pegasus/wild.py'), scene=J.get('scene', 0), scenes=J['scenes'], nodes=J['nodes'], skins=[sk], meshes=[dict(name='Pegasus', primitives=pr)], materials=mats, accessors=acc, bufferViews=views, buffers=[dict(byteLength=pos)])
    j = json.dumps(out, separators=(',', ':')).encode(); j += b' ' * (-len(j) % 4); bb = b''.join(bins); open(path, 'wb').write(struct.pack('<III', 0x46546C67, 2, 28 + len(j) + len(bb)) + struct.pack('<II', len(j), 0x4E4F534A) + j + struct.pack('<II', len(bb), 0x004E4942) + bb); return info


def body(level):
    """The bare horse over the pegasus's joints, by name, with the hair of wild_mane.py: MANE is the folder with its mane0.glb to mane3.glb."""
    tail = '' if level == 0 else f'_lod{level}'; pr, names, _ = glbz.mesh(f'{horsekit.MODELS}/wild{tail}.glb'); hair, own, _ = glbz.mesh(f"{os.environ['MANE']}/mane{level}.glb"); pr = [q for q in pr if q['mat'] not in HAIR] + [dict(q, J=np.array([names.index(n) for n in own])[q['J']]) for q in hair if q['mat'] in HAIR]; own = glbz.mesh(f'{horsekit.MODELS}/pegasus.glb')[1]; to = np.array([own.index(n) if n in own else -1 for n in names]); D = {}
    for q in pr:
        assert (to[q['J']][q['W'] > 0] >= 0).all(), f"{q['mat']} hangs on a joint the pegasus hasn't"
        D[q['mat']] = {**{k: q[k].astype(float) for k in ('P', 'N', 'UV', 'W')}, 'J': np.maximum(to[q['J']], 0), 'I': q['I']}
    return D, own


def unrolled(q):
    """A mesh on that cylinder: out from the axis, v, u."""
    P = q['P']; m = P[:, 0] > .004; u, v = flat(np.maximum(P[:, 0], 1e-4), P[:, 1], P[:, 2]); return dict(P=np.stack([np.where(m, np.hypot(P[:, 0], P[:, 1] - AXIS), 0), v, u], 1), I=q['I'], two=True)


def plumage(coat, armp, level, idx):
    """Small feathers from the coat over the shoulder onto the wing. Each starts under the skin and rises towards its tip, so it grows out of the hair and lies over the root of the one behind it; small and flat where they begin, longer at the wing."""
    if level > 1:
        return []
    from look import raster
    S = PLUMES[level]; n = 900; wide = 1.8; k = n / wide; c = raster.camera((6, 0, 0), (0, 0, 0), 50, n, n, ortho=wide); Z, hit = raster.raster(c, [unrolled(coat)])[:2]; skin = np.where(hit >= 0, 6 - Z, np.nan).reshape(n, n); Z, hit = raster.raster(c, [unrolled(armp)])[:2]; wing_ = np.where(hit >= 0, 6 - Z, 0.).reshape(n, n)
    R = np.fmax(skin, np.minimum(wing_, np.nan_to_num(skin) + .030))
    for _ in range(14):                                            # no crease between body and arm
        R = np.fmax(skin, (R + np.roll(R, 2, 0) + np.roll(R, -2, 0) + np.roll(R, 2, 1) + np.roll(R, -2, 1)) / 5)

    def at(A, u, v):
        i = np.clip(n / 2 - v * k - .5, 1, n - 2); j = np.clip(n / 2 - u * k - .5, 1, n - 2); a, b = np.floor(i).astype(int), np.floor(j).astype(int); e, f = i - a, j - b; return (A[a, b] * (1 - f) + A[a, b + 1] * f) * (1 - e) + (A[a + 1, b] * (1 - f) + A[a + 1, b + 1] * f) * e

    def back(u, v, r):
        a = (v + ROOT[1]) / ROUND; return np.stack([r * np.cos(a), AXIS + r * np.sin(a), u + ROOT[0]], -1)
    rnd = np.random.default_rng(11); near = coat['P'][:, 0] > .02; C = coat['P'][near]; J, W = coat['J'][near], coat['W'][near]; CN = coat['N'][near]; out = []; rows, m = S['mesh']; i = 0
    for u0 in np.arange(AHEAD, -BEHIND, -S['row']):
        i += 1
        for v0 in np.arange(-BELOW, ABOVE, S['col']) + (S['col'] / 2 if i % 2 else 0):
            j = rnd.uniform(-1, 1, 6); u, v = u0 + .012 * j[0], v0 + .010 * j[1]; far = float(reach(u, v))
            if far > .90 + .12 * j[2]:
                continue
            grown = np.clip(1.08 - far, 0, 1) ** .8; L = (S['long'][0] + (S['long'][1] - S['long'][0]) * grown) * (1 + .10 * j[3]); kind = 'L' if L < .125 else 'M'; s = feathers.rows(kind, rows); T = feathers.cols(kind, s, m); w = quill.CELLS[kind][2] * .90 * (L / quill.CELLS[kind][1]) ** .72 * S['wide']
            ahead = np.clip(u / AHEAD, 0, 1); to = np.array([-1., -.16 * v / ABOVE * (1 - ahead) - .85 * ahead * v / ABOVE - .10]) + [0, .10 * j[4]]; to /= np.linalg.norm(to)      # those before the wing run together towards its root, the others along the ribs
            ss_ = np.repeat(s[:, None], m, 1).ravel(); t = (T * w).ravel(); uu = u + to[0] * ss_ * L + to[1] * t; vv = v + to[1] * ss_ * L - to[0] * t; r = at(R, uu, vv)
            if np.isnan(r).any() or np.ptp(r) > .10:
                continue
            lift = .0035 + .0125 * grown; r = r + (-.006 + lift * 1.6 * np.minimum(ss_ * 2.2, 1) ** .8 * (.75 + .25 * ss_) + .0015 * j[5]) - 1.2 * np.abs(t) ** 1.6; P = back(uu, vv, r)
            I = feathers.oriented(P, feathers.grid(rows, m), np.array([1., .3, 0])); N = feathers.normals(P, I); q = np.argmin(((C[None] - P[:, None]) ** 2).sum(-1), 1); N = N * .45 + CN[q] * .55; N /= np.linalg.norm(N, axis=1, keepdims=True); hold = float(np.clip(1.05 - far * 1.25, 0, .85)); D = {}
            for a_, b_ in zip(J[q[0]], W[q[0]]):
                D[int(a_)] = D.get(int(a_), 0) + b_ * (1 - hold)
            for name, b_ in (('base', .55), ('arm', .45)):
                D[idx[wing.NAME(name, 'L')]] = D.get(idx[wing.NAME(name, 'L')], 0) + hold * b_
            out.append(dict(P=P, N=N, UV=quill.uv(kind, int(rnd.integers(0, 2)), ss_, T.ravel()), I=I, Wi={a_: np.full(len(P), b_) for a_, b_ in D.items()}, tag='plume'))
    return out


def skin_of_arm(u, w):
    """A place on the arm (feathers.arm): u along it, w round it from the leading edge, + over its upper side, - under it. -> place, normal."""
    u, w = np.atleast_1d(u).astype(float), np.atleast_1d(w).astype(float)

    def ring(u, q, side):
        a = feathers.front(u); x = a - q * (a + feathers.back(u)); h = np.where(side > 0, feathers.up_(u), feathers.down(u)); return feathers.place(u, x, side * h * feathers.profile(q) * np.interp(u, [.0, .35], [1., .78]))
    side = np.where(w < 0, -1., 1.); q = np.linspace(0, 1, 60) ** 1.8; P = np.stack([ring(u, np.full(len(u), x), side) for x in q], 1); far = np.concatenate([np.zeros((len(u), 1)), np.cumsum(np.linalg.norm(np.diff(P, axis=1), axis=2), 1)], 1)
    return np.stack([[np.interp(abs(w[i]), far[i], P[i, :, k]) for k in range(3)] for i in range(len(u))])


def sleeve(level):
    """Small feathers over the front of the arm, where a tamed one shows only its painted skin. They lie round the leading edge like the sleeve of a coat of mail, tips outwards, those further from the edge more and more to the rear."""
    if level > 1:
        return []
    rnd = np.random.default_rng(3); out = []; step, m = ((.056, 3), (.092, 3))[level]; rows = 4 if level == 0 else 3; e = .006
    for r, w0 in enumerate((-.265, -.215, -.165, -.115, -.066, -.020, .024, .066) if level == 0 else (-.25, -.17, -.09, -.02, .045)):
        for u0 in np.arange(-.09, feathers.UH - .10, step) + (step / 2 if r % 2 else 0):
            j = rnd.uniform(-1, 1, 5); u0 = u0 + .010 * j[0]; thin = float(np.interp(u0, [.1, feathers.UW, feathers.UH], [1., .78, .5])); L = .125 * thin * (1 + .10 * j[1]) * (1.25 if level else 1); kind = 'L'; s = feathers.rows(kind, rows); T = feathers.cols(kind, s, m); wd = quill.CELLS[kind][2] * .72 * (L / quill.CELLS[kind][1]) ** .6 * (1.5 if level else 1.15)
            a = np.radians(np.clip(-w0 / .20, -1, 1) * 52 + 7 * j[2]); ss_ = np.repeat(s[:, None], m, 1).ravel(); t = (T * wd).ravel(); u = u0 + ss_ * L * np.cos(a) + t * np.sin(a); w = w0 * thin - ss_ * L * np.sin(a) + t * np.cos(a)
            P = skin_of_arm(u, w); N = np.cross(skin_of_arm(u + e, w) - skin_of_arm(u - e, w), skin_of_arm(u, w + e) - skin_of_arm(u, w - e)); N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9); mid = feathers.frames(u)[0]; N *= np.sign(((P - mid) * N).sum(1, keepdims=True)); high = -.004 + .017 * np.minimum(ss_ * 2.4, 1) ** .8 * (.8 + .2 * ss_) + .0012 * j[3]; P = P + N * high[:, None]
            I = feathers.oriented(P, feathers.grid(rows, m), N.mean(0)); F = feathers.normals(P, I); N = N * .6 + F * .4; N /= np.linalg.norm(N, axis=1, keepdims=True); W = {n: np.full(len(P), v[0]) for n, v in feathers.arm_weights(np.array([u0])).items()}
            x = float((P[0] - feathers.frames(np.array([u0]))[0][0]) @ feathers.frames(np.array([u0]))[1][0][:, 2]); k = np.clip((x - .09) / .12, 0, 1) * np.clip(min(u0 / .25, (feathers.UW - u0) / .25), 0, 1); tt = np.clip(u0 / feathers.UW, 0, 1)      # as the skin before the elbow (feathers.arm)
            W = {n: v * (1 - .75 * k) for n, v in W.items()}; feathers.mix(W, len(P), (1, {'arm': .75 * k * (1 - tt), 'fore': .75 * k * tt})) if k > 0 else None
            out.append(dict(P=P, N=N, UV=quill.uv(kind, int(rnd.integers(0, 6)), ss_, T.ravel()), I=I, W=W, tag='sleeve'))
    return out


def build(level):
    D, names = body(level); idx = {n: i for i, n in enumerate(names)}; make.FLIP = np.arange(len(names))
    for n in names:
        for a, b in (('_L', '_R'), ('_l', '_r'), ('_fl', '_fr'), ('_rl', '_rr')):
            if n.endswith(a) and n[:-len(a)] + b in idx:
                m = idx[n[:-len(a)] + b]; make.FLIP[idx[n]] = m; make.FLIP[m] = idx[n]
    D['WH_Coat'] = make.shoulder(D['WH_Coat'], idx); parts = feathers.build(level); left = parts + sleeve(level) + plumage(D['WH_Coat'], parts[0], level, idx); D['WH_Feather'] = make.join(make.side(left, idx, 'L') + make.side(left, idx, 'R')); return D


def main(level):
    info = write(build(level), f'{horsekit.MODELS}/pegasus.glb', f"{horsekit.MODELS}/wild_pegasus{'' if level == 0 else f'_lod{level}'}.glb"); print('LEVEL', level, 'triangles', sum(t for t, _ in info.values()), info)


if __name__ == '__main__':
    for l in [int(x) for x in sys.argv[1:]] or range(4):
        main(l)
