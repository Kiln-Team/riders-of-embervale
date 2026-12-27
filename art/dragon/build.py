# SPDX-License-Identifier: MIT
"""Puts the finished levels together: build.py <folder> <out>. Writes dragon.glb and dragon_lod1..3.glb, dragon_b.glb and dragon_b_lod1..3.glb (the pictures lie beside them in textures/dragon/), and lod<n>.npz, lod<n>b.npz for pictures of our own.
The second dragon has the same skeleton, joint names, weights and body; her colours, horns, spines and the tears in her wings are her own."""
import json, os, struct, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import parts, webnet
import mesh as M
from rig import A
# name, rings and sides of the stiff parts, shorter pieces left out (metres), eye, step of the wings' grid
LEVELS = [('lod0', (.55, .62), 0., (11, 20), 1), ('lod1', (.36, .46), .05, (7, 12), 2), ('lod2', (.22, .32), .16, (4, 7), 4), ('lod3', (.12, .30), .46, (3, 5), 12)]; MATS = ['dragon_head', 'dragon_body', 'dragon_wing', 'dragon_horn']


def level(W, name, fine, small, eye, step, R):
    c = parts.make(fine); n = len(c.rig.names); out = {}; q = np.load(f'{W}/thin_{name}.npz'); jw, ww = np.load(f'{W}/w.joints.npy'), np.load(f'{W}/w.weights.npy'); H = np.zeros((len(jw), n), 'f4'); np.put_along_axis(H, jw.astype(int), ww, 1); B = np.einsum('pk,pkj->pj', q['w'], H[q['k']]); LN = np.load(f'{W}/b.LN.npy')
    P, F, uv, s = q['P'].astype(float), q['F'], q['uv'].astype(float), q['sheet']; N = M.normals(P, F) if name != 'lod0' else LN
    if name != 'lod0': fine_n = M.rows(np.einsum('pk,pkj->pj', q['w'], LN[q['k']])); N = M.rows(N * .5 + fine_n * .5)
    lost = []
    for k in (0, 1): f = s == k; used, idx = np.unique(F[f], return_inverse=True); m, vid = M.corners(P[used], N[used], idx.reshape(-1, 3), uv[f]); m['J'], m['W'], l = M.four(B[used][vid]); lost.append(l); out[MATS[k]] = m
    V, u, w, f, _ = webnet.skins(c, step, np.load(f'{W}/web.vuv.npy').astype(float)); out['dragon_wing'], l = M.joined([(V, u, w, f)]); lost.append(l); c.fine = None
    tg = parts.tongue(c, q['TP'].astype(float), q['TF'], R); out['dragon_horn'], l = M.joined(parts.stiff(c, R, small, eye) + [tg]); lost.append(l); two = dict(out, dragon_horn=M.joined(parts.stiff(c, R, small, eye, True) + [tg])[0]); print('LEVEL', name, {k: (len(v['F']), len(v['P'])) for k, v in out.items()}, 'triangles', sum(len(v['F']) for v in out.values()), 'corners', sum(len(v['P']) for v in out.values()), 'dropped at most', np.round(lost, 3), '| the second', sum(len(v['F']) for v in two.values())); return c, out, two


def quat(R):
    K = A([[R[0, 0] - R[1, 1] - R[2, 2], 0, 0, 0], [R[0, 1] + R[1, 0], R[1, 1] - R[0, 0] - R[2, 2], 0, 0], [R[0, 2] + R[2, 0], R[1, 2] + R[2, 1], R[2, 2] - R[0, 0] - R[1, 1], 0], [R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1], np.trace(R)]]) / 3; w, v = np.linalg.eigh(K); q = v[:, 3]; return q if q[3] >= 0 else -q      # x y z w


def moves(c, poses, G):
    """Poses (matrices from rest, unscaled) as turns and places of every joint under its parent."""
    r = c.rig; n = len(r.names); Q, X = np.zeros((len(poses), n, 4)), np.zeros((len(poses), n, 3))
    for k, M in enumerate(poses):
        m = M.copy(); m[:, :3, 3] *= c.size; W = m @ G
        for i in range(n): p = r.parent[i]; L = W[i] if p < 0 else np.linalg.inv(W[p]) @ W[i]; q = quat(L[:3, :3]); Q[k, i] = -q if k and q @ Q[k - 1, i] < 0 else q; X[k, i] = L[:3, 3]
    return Q, X


def glb(path, c, out, clips=(), name='dragon'):                                          # name dragon_b: the second set of colours
    r = c.rig; n = len(r.names); G = r.rest(); G = G.copy(); G[:, :3, 3] *= c.size; buf, views, acc = bytearray(), [], []
    def put(x, ty, comp, target=None, box=False):
        x = np.ascontiguousarray(x); buf.extend(b'\0' * (-len(buf) % 4)); views.append(dict(buffer=0, byteOffset=len(buf), byteLength=x.nbytes, **({'target': target} if target else {}))); buf.extend(x.tobytes()); a = dict(bufferView=len(views) - 1, componentType=comp, count=x.shape[0], type=ty)
        if box: a.update(min=x.min(0).tolist(), max=x.max(0).tolist())
        acc.append(a); return len(acc) - 1
    nodes = []
    for i in range(n): p = r.parent[i]; L = G[i] if p < 0 else np.linalg.inv(G[p]) @ G[i]; k = [j for j in range(n) if r.parent[j] == i]; nodes.append(dict(name=r.names[i], translation=[float(x) for x in L[:3, 3]], rotation=[float(x) for x in quat(L[:3, :3])], **({'children': k} if k else {})))
    ib = put(np.linalg.inv(G).transpose(0, 2, 1).reshape(n, 16).astype('f4'), 'MAT4', 5126); prims = []
    for i, k in enumerate(MATS):
        m = dict(out[k]); m['N'], m['T'] = M.whole(m['N'], m['T'], m['F']); J = m['J'].astype('u1').copy(); J[m['W'] <= 0] = 0; idx = m['F'].reshape(-1); short = len(m['P']) < 65536; a = dict(POSITION=put(m['P'], 'VEC3', 5126, 34962, True), NORMAL=put(m['N'], 'VEC3', 5126, 34962), TANGENT=put(m['T'], 'VEC4', 5126, 34962), TEXCOORD_0=put(np.c_[m['uv'][:, 0], 1 - m['uv'][:, 1]].astype('f4'), 'VEC2', 5126, 34962), JOINTS_0=put(J, 'VEC4', 5121, 34962), WEIGHTS_0=put(m['W'].astype('f4'), 'VEC4', 5126, 34962)); prims.append(dict(attributes=a, indices=put(idx.astype('u2' if short else 'u4')[:, None], 'SCALAR', 5123 if short else 5125, 34963), material=i, mode=4))
    anims = []
    for name, t, poses in clips:
        Q, X = moves(c, poses, G); ti = put(A(t, 'f4')[:, None], 'SCALAR', 5126, None, True); sa, ch = [], []
        for i in range(n):
            for x, ty, w in ((Q[:, i], 'VEC4', 'rotation'), (X[:, i], 'VEC3', 'translation')):
                if np.ptp(x, axis=0).max() < 1e-5 and w == 'translation' and np.abs(x[0] - A(nodes[i]['translation'])).max() < 1e-4: continue
                sa.append(dict(input=ti, output=put(x.astype('f4'), ty, 5126), interpolation='LINEAR')); ch.append(dict(sampler=len(sa) - 1, target=dict(node=i, path=w)))
        anims.append(dict(name=name, samplers=sa, channels=ch))
    img, mats = [], []; T = lambda f: (img.append(dict(uri=f'textures/dragon/{f}.png', name=f)), dict(index=len(img) - 1))[1]
    for k in MATS:
        s = k.split('_')[1]; orm = T(f'{s}_orm'); m = dict(name=f'{name}_{s}', pbrMetallicRoughness=dict(baseColorTexture=T(f'{s}_albedo' + ('2' if name != 'dragon' and s != 'horn' else '')), metallicRoughnessTexture=orm, metallicFactor=1., roughnessFactor=1.), normalTexture=T(f'{s}_normal'), occlusionTexture=dict(orm))
        if s == 'wing': m.update(alphaMode='MASK', alphaCutoff=.5, doubleSided=True)
        if s == 'head': m.update(emissiveTexture=T('head_glow'), emissiveFactor=[.22, .055, .010])
        mats.append(m)
    d = dict(asset=dict(version='2.0', generator='art/dragon'), scene=0, scenes=[dict(nodes=[0, n])], nodes=nodes + [dict(name=name, mesh=0, skin=0)], meshes=[dict(name=name, primitives=prims)], skins=[dict(joints=list(range(n)), skeleton=0, inverseBindMatrices=ib)], materials=mats, **({'animations': anims} if anims else {}), textures=[dict(source=i, sampler=0) for i in range(len(img))], samplers=[dict(magFilter=9729, minFilter=9987, wrapS=10497, wrapT=10497)], images=img, accessors=acc, bufferViews=views, buffers=[dict(byteLength=len(buf) + (-len(buf) % 4))]); buf.extend(b'\0' * (-len(buf) % 4)); j = json.dumps(d, separators=(',', ':')).encode(); j += b' ' * (-len(j) % 4)
    open(path, 'wb').write(struct.pack('<4sII', b'glTF', 2, 12 + 8 + len(j) + 8 + len(buf)) + struct.pack('<I4s', len(j), b'JSON') + j + struct.pack('<I4s', len(buf), b'BIN\0') + bytes(buf)); print('GLB', path, round(os.path.getsize(path) / 1e6, 2), 'MB')


if __name__ == '__main__':
    if sys.argv[3:4] == ['beat']:                                                         # a worked wing beat on the second level, for whoever animates: build.py <folder> <file> beat
        import stances, wing
        R = parts.layout(parts.make(None))[0]; c, m, _ = level(sys.argv[1], *LEVELS[1], R); T = 24; s = np.arange(T + 1) / T; q = c.q; one = [wing.follow(c, q, stances.beat(c.rig, q, x % 1), billow=stances.filled(x % 1)) for x in s]; still = [wing.follow(c, q, stances.glide(c.rig, q), **stances.wind('glide'))] * 2; glb(sys.argv[2], c, m, [('beat', s * 2.2, one), ('glide', [0, 1], still)]); sys.exit()
    W, out = sys.argv[1:3]; which = sys.argv[3].split(',') if len(sys.argv) > 3 else [x[0] for x in LEVELS]; R = parts.layout(parts.make(None))[0]; os.makedirs(out, exist_ok=True)
    for n, L in enumerate(LEVELS):
        if L[0] not in which: continue
        c, *both = level(W, *L, R)
        for m, x, name in zip(both, ('', 'b'), ('dragon', 'dragon_b')): np.savez(f'{W}/{L[0]}{x}.npz', **{f'{k}.{a}': v for k, q in m.items() for a, v in q.items()}); glb(f'{out}/{name}{"_" + L[0] if n else ""}.glb', c, m, name=name)
