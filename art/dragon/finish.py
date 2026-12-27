# SPDX-License-Identifier: MIT
"""The build we chose, as the finished model: finish.py <kit of the first model> <new folder>
Bends all four levels of both dragons (body.py), makes room for a rider in the mane, turns directions and tangents along, lays the scales on as leaves with a painted patch of their own, and paints the narrower underside into the pictures. Writes low/lod<n>[b].npz, models/dragon*.glb, models/textures/dragon/*.png (only the changed ones) and measures.json. No Blender, no card."""
import json, os, struct, sys
from concurrent.futures import ProcessPoolExecutor as Pool
import numpy as np
from PIL import Image
Image.MAX_IMAGE_PIXELS = None
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import body, build, lean, show
from rig import unit
A = np.asarray; sm = lean.sm; two = ('dragon_body', 'dragon_head'); SIDE = 4096
RIDER = 3.62                                                                               # metres before `root`, at rest: where a rider sits, on neck_004
LAP = (3.22, 4.14)                                                                         # from behind the rider to before the knees: what of the mane stands or lies over this
CELL, ROWS, COLS = (128, 256), 2, 8                                                        # the painted scales in the free corner of the body's picture (top left, 1024 by 512): 0 to 9 the colour of the flank, 10 to 15 of the bleached keel


def table(path):
    """A level out of a model file, as the tables of build.py."""
    b = open(path, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; j = json.loads(b[20:20 + n]); o = 28 + n; T = {5121: 'u1', 5123: '<u2', 5125: '<u4', 5126: '<f4'}; C = dict(SCALAR=1, VEC2=2, VEC3=3, VEC4=4, MAT4=16)
    def get(i): a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; return np.frombuffer(b, T[a['componentType']], a['count'] * C[a['type']], o + v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(a['count'], -1)
    z = {}
    for p in j['meshes'][0]['primitives']:
        k = j['materials'][p['material']]['name'].replace('dragon_b_', 'dragon_'); a = p['attributes']; uv = get(a['TEXCOORD_0']).copy(); uv[:, 1] = 1 - uv[:, 1]; z.update({f'{k}.{x}': get(a[y]).copy() for x, y in (('P', 'POSITION'), ('N', 'NORMAL'), ('T', 'TANGENT'), ('J', 'JOINTS_0'), ('W', 'WEIGHTS_0'))}); z[k + '.uv'] = uv; z[k + '.F'] = get(p['indices']).reshape(-1, 3).astype('i4')
    return z


def turned(N0, N1, v):
    """v carried along by the turn that takes direction N0 to N1, point by point."""
    c = np.cross(N0, N1); d = (N0 * N1).sum(1, keepdims=True); return v * d + np.cross(c, v) + c * (c * v).sum(1, keepdims=True) / np.maximum(1 + d, .05)


def loose(P, F, J, W, at, new):
    """What of the mane stands in a rider's lap, under the thighs, or lies back over the place, hangs on the loose spikes' joints (spike_1 to spike_5), each on the nearest. So the mane is whole, in the film and on a wild dragon, and one small clip draws just these into the neck when somebody rides her (clips.py, `ridden`). at: the skin's top there. -> which points, how many spikes"""
    c = body.pieces(P, F); J, W = J.copy(), W.copy(); js = [new.names.index(f'spike_{i}') for i in range(1, 6)]; X = A([new.head[j] for j in js]) * body.Z; hang = np.zeros(len(P), bool); n = 0
    for i in range(c.max() + 1):
        m = c == i; p = P[m]; z0, z1 = p[:, 2].min(), p[:, 2].max()
        if z1 < LAP[0] or z0 > LAP[1] or p[:, 1].max() < at - .80 or z1 > 7.6: continue                # neck only, and only its upper half
        root = p[p[:, 2] > z1 - .12].mean(0) if z1 - z0 > .15 else p.mean(0)
        if root[2] < LAP[0] or (A(new.head)[J[m][:, 0].astype(int), 2] * body.Z > 7.4).all(): continue          # rooted behind the rider: a rest for the back; or a horn of the head
        J[m] = 0; W[m] = 0; J[m, 0] = js[int(np.abs(X[:, 2] - root[2]).argmin())]; W[m, 0] = 1; hang |= m; n += 1
    return J, W, hang, n


def follow(q, new):
    """The front skin of the wing hangs on the breast as the breast's own skin does: near the shoulder its points take the shares of the nearest skin and lie under it, so nothing of it shows in the armpit."""
    P, J, W = (q['dragon_wing.' + a] for a in 'PJW'); B, N, JB, WB = (np.concatenate([q[f'{x}.{a}'] for x in two]).astype(float) for a in ('P', 'N', 'J', 'W')); WB = WB / WB.sum(1, keepdims=True); most = 0
    for s in (1, -1):
        a = new.at('wing_arm_L') * body.Z * (s, 1, 1); i = np.nonzero((np.linalg.norm(P - a, axis=1) < 1.9) & (P[:, 2] > a[2] - 1.2))[0]; near = np.nonzero(np.linalg.norm(B - a, axis=1) < 2.6)[0]
        if not len(i): continue
        k = near[((P[i][:, None].astype(float) - B[near][None]) ** 2).sum(2).argmin(1)]; h = ((P[i] - B[k]) * N[k]).sum(1); r = np.linalg.norm((P[i] - a) * (1, .7, .8), axis=1); g = sm((1.12 - r) / .5) * sm((.22 - h) / .25); sink = np.maximum(h + .09, 0) * sm((.95 - r) / .4); P[i] = (P[i] - N[k] * sink[:, None]).astype(P.dtype); most = max(most, float(sink.max()))
        for x, y, t in zip(i, k, g):
            if t < .01: continue
            w = np.zeros(256); np.add.at(w, J[x].astype(int), W[x] * (1 - t)); np.add.at(w, JB[y].astype(int), WB[y] * t); top = np.argsort(-w)[:4]; J[x], W[x] = top, w[top] / w[top].sum()
    return round(most, 2)


FACES = {0: (((0, 3, 5), (0, 5, 2), (3, 6, 5)), ((2, 5, 4), (2, 4, 1), (5, 6, 4)), ((3, 4, 6), (0, 1, 4), (0, 4, 3))), 1: (((0, 3, 5), (0, 5, 2), (3, 6, 5)), ((2, 5, 4), (2, 4, 1), (5, 6, 4))), 2: (((0, 6, 2),), ((2, 6, 1),))}
FLAT = A(((-.72, 0), (.72, 0), (0, 0), (-1, .46), (1, .46), (0, .48), (0, 1)))              # where the seven points of a leaf lie on its painted patch: across, along


def leaves(S, k, level):
    """The scales of one level. S: what `sites` found on the finest net."""
    g = np.random.default_rng(5); out = {a: [] for a in ('P', 'N', 'T', 'uv', 'J', 'W', 'F')}; n = 0; rows = S['rows']
    for a, (o, nn, d, size, far, row, J, W, dish) in enumerate(S['list']):
        b = unit(-d + nn * (d @ nn)); tw, wr, lf, tall, pick = g.normal(0, 5 + 14 * k['rough']), g.normal(0, k['rough'] * .5), g.uniform(*k['lift']), g.random(), g.random(); b = body.turn(nn, tw) @ b; x = np.cross(nn, b); keel = far < .16 or row > rows * .62
        if level == 2:
            if (row + a) % 2: continue
            size = size * 1.34
        lift = np.radians(lf) * (.35 + .65 * (1 - far)); L, w = k['long'] * size, k['wide'] * size * .5 * (1 + wr)
        if tall < k['tall'] and far > .12: L *= 1.18; w *= .74; lift += np.radians(9)
        f = b * np.cos(lift) + nn * np.sin(lift); h = np.cross(x, f); h = h if h @ nn > 0 else -h; r = o - b * L * .22; down = lambda p, s: p - nn * ((p - o) @ nn - dish(p, x, b) + s)          # the root lies a finger's breadth in the skin, whatever way it bends
        p = A((down(r - x * w * .72, .035), down(r + x * w * .72, .035), down(r + h * w * .30, .010), r + f * L * .46 - x * w - h * .012, r + f * L * .46 + x * w - h * .012, r + f * L * .48 + h * w * .42, r + f * L - h * L * .05)); cell = 10 + int(pick * 6) if keel else int(pick * 10)
        u = A(((cell % COLS + .5 + FLAT[:, 0] * .44) * CELL[0], (cell // COLS + .97 - FLAT[:, 1] * .94) * CELL[1])).T / SIDE; u[:, 1] = 1 - u[:, 1]
        for fs in FACES[level]:
            ids, F = np.unique(A(fs), return_inverse=True); F = F.reshape(-1, 3); q = p[ids]; m = np.cross(q[F[:, 1]] - q[F[:, 0]], q[F[:, 2]] - q[F[:, 0]]).sum(0); m = unit(m); back = fs[0] == (3, 4, 6); m = m if (m @ nn > 0) != back else -m; e = np.cross(q[F[:, 1]] - q[F[:, 0]], q[F[:, 2]] - q[F[:, 0]]) @ m < 0; F[e] = F[e][:, ::-1]
            N = A([unit(m * .75 + .25 * (-nn if back else nn))] * len(ids)); T = unit(x - m * (x @ m)); up = np.cross(N[0], T); out['P'].append(q); out['N'].append(N); out['T'].append(np.tile(np.r_[T, np.sign(up @ f) or 1.], (len(ids), 1))); out['uv'].append(u[ids]); out['J'].append(np.tile(J, (len(ids), 1))); out['W'].append(np.tile(W, (len(ids), 1))); out['F'].append(F + n); n += len(ids)
    return {a: np.concatenate(v) for a, v in out.items()}


def sites(z, k, new, old):
    join = lambda v: np.concatenate([z[f'{n}.{v}'] for n in two]); P, J, W = join('P').astype(float), join('J'), join('W'); F = np.vstack([z['dragon_body.F'], z['dragon_head.F'] + len(z['dragon_body.P'])]); on = (np.isin(J, [i for i, n in enumerate(old.names) if n.startswith(('pelvis', 'spine', 'ribs', 'belly', 'seat', 'neck', 'throat', 'spike'))]) * body.share(W)).sum(1); uv = np.vstack([z['dragon_body.uv'], np.full_like(z['dragon_head.uv'], np.nan)]); g, N, out, rows = body.places(P, F, uv, on, new, k); L = []
    for i, d, size, far, row, side in out:
        q = P - P[i]; near = np.nonzero((np.einsum('ij,ij->i', q, q) < .30 ** 2) & (N @ N[i] > .3))[0]; n = N[i]; b = unit(-d + n * (d @ n)); x = np.cross(n, b); a, c, h = q[near] @ x, q[near] @ b, q[near] @ n; M = np.c_[a, c, a * a, a * c, c * c]; co = np.linalg.lstsq(M.T @ M + 1e-6 * np.eye(5), M.T @ h, rcond=None)[0]
        def dish(p, x_, b_, o=P[i], x=x, b=b, co=co): e = p - o; s, t = np.clip(e @ x, -.3, .3), np.clip(e @ b, -.3, .3); return co @ A((s, t, s * s, s * t, t * t))
        w = W[i].astype(float); L.append((P[i], n, d, size, far, row, J[i], w / w.sum(), dish))
    return dict(list=L, rows=rows, at=A([o[0] for o in L]))


def level(z, k, new, old, mid, S, n):
    """One level: bent, with room for the rider, its directions turned along, the scales on it."""
    q = body.bend(z, k, new, old, mid, f'lod{n}'); join = lambda t, v: np.concatenate([t[f'{x}.{v}'] for x in two]); F = np.vstack([z['dragon_body.F'], z['dragon_head.F'] + len(z['dragon_body.P'])]); N0, N1 = lean.normals(join(z, 'P').astype(float), F), lean.normals(join(q, 'P').astype(float), F); nb = len(z['dragon_body.P'])
    for x in ('dragon_body', 'dragon_head', 'dragon_wing', 'dragon_horn'):
        a, b = (N0[:nb], N1[:nb]) if x == 'dragon_body' else (N0[nb:], N1[nb:]) if x == 'dragon_head' else (lean.normals(z[x + '.P'].astype(float), z[x + '.F']), lean.normals(q[x + '.P'].astype(float), q[x + '.F'])); N = turned(a, b, z[x + '.N'].astype(float)); N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9); T = turned(a, b, z[x + '.T'][:, :3].astype(float)); T -= N * (T * N).sum(1, keepdims=True); T /= np.maximum(np.linalg.norm(T, axis=1, keepdims=True), 1e-9); q[x + '.N'], q[x + '.T'] = N.astype('f4'), np.c_[T, z[x + '.T'][:, 3]].astype('f4')
    P = join(q, 'P'); top = P[(np.abs(P[:, 2] - RIDER) < .12) & (np.abs(P[:, 0]) < .3)][:, 1].max(); q['dragon_horn.J'], q['dragon_horn.W'], q['hang'], many = loose(q['dragon_horn.P'].astype(float), q['dragon_horn.F'], q['dragon_horn.J'], q['dragon_horn.W'], top, new); under = follow(q, new); note = f'level {n}: {many} spikes over the rider\'s place hang on the loose joints; wing skin drawn in at the shoulder by up to {under} m'
    if S is None: S = sites(q, k, new, old)
    if n < 3:
        s = leaves(S, k, n); at = len(q['dragon_body.P']); note += f', scales {len(s["F"])} triangles'
        for a in ('P', 'N', 'T', 'uv', 'W'): q['dragon_body.' + a] = np.vstack([q['dragon_body.' + a], s[a]]).astype('f4')
        q['dragon_body.J'] = np.vstack([q['dragon_body.J'], s['J'].astype(q['dragon_body.J'].dtype)]); q['skin'] = A(at); q['dragon_body.F'] = np.vstack([q['dragon_body.F'], s['F'] + at]).astype('i4')
    print(note, '; triangles', sum(len(v) for a, v in q.items() if a.endswith('.F')), flush=True); return q, S


def lay(uv, F, v, side):
    """A value per point drawn into the picture's flat triangles -> sum, how often."""
    s, c = np.zeros((side, side), 'f4'), np.zeros((side, side), 'f4'); X = uv.astype(float) * side; X[:, 1] = side - X[:, 1]
    for f in F:
        p = X[f]; lo, hi = np.floor(p.min(0) - .5).astype(int), np.ceil(p.max(0) + .5).astype(int); lo = np.maximum(lo, 0); hi = np.minimum(hi, side); d = (p[1, 0] - p[0, 0]) * (p[2, 1] - p[0, 1]) - (p[2, 0] - p[0, 0]) * (p[1, 1] - p[0, 1])
        if abs(d) < 1e-9: continue
        x, y = np.meshgrid(np.arange(lo[0], hi[0]) + .5, np.arange(lo[1], hi[1]) + .5); b = ((x - p[0, 0]) * (p[2, 1] - p[0, 1]) - (p[2, 0] - p[0, 0]) * (y - p[0, 1])) / d; g = ((p[1, 0] - p[0, 0]) * (y - p[0, 1]) - (x - p[0, 0]) * (p[1, 1] - p[0, 1])) / d; m = (b > -.02) & (g > -.02) & (b + g < 1.02); w = slice(lo[1], hi[1]), slice(lo[0], hi[0]); s[w] += m * (v[f[0]] * (1 - b - g) + v[f[1]] * b + v[f[2]] * g); c[w] += m
    return s, c


def filled(s, c):
    """The gaps between the pieces get the colour of their neighbours."""
    if s.shape[0] == 1: return s / np.maximum(c, 1e-6)
    h = lambda a: a.reshape(a.shape[0] // 2, 2, a.shape[1] // 2, 2).sum((1, 3)); low = filled(h(s), h(c)); return np.where(c > 0, s / np.maximum(c, 1e-6), np.repeat(np.repeat(low, 2, 0), 2, 1))


def patch(kind, base, seed):
    """One scale, painted: colour (linear), height, how open, how rough. base: a piece of her own skin in the same measure (256, 128, 3)."""
    g = np.random.default_rng(seed); w, h = CELL; u, v = np.meshgrid((np.arange(w) + .5) / w * 2 - 1, 1 - (np.arange(h) + .5) / h); u = u / .88; v = (v - .03) / .94; half = np.interp(v, (0, .46, 1), (.72, 1., .02)); e = np.abs(u) / np.maximum(half, .02)
    noise = lambda a, b: np.asarray(Image.fromarray(g.normal(0, 1, (a, b)).astype('f4')).resize((w, h), Image.BICUBIC)); n = noise(20, 6) * .6 + noise(60, 24) * .4; streak = noise(5, 40); rings = np.sin(2 * np.pi * (v * 9 + .55 * np.abs(u) ** 1.6 + .16 * n)) * np.clip(1.1 - v, 0, 1); t = 1.3 * np.interp(v, (0, .12, .46, .8, 1), (.34, .52, .86, 1.12, 1.55)); rim = sm((e - .72) / .25) * (.35 + .65 * v); ridge = np.exp(-(u / .10) ** 2) * np.interp(v, (0, .3, .8, 1), (.1, .6, 1, 1))
    m = 1 + g.normal(0, .08); c = base * (t * (1 + .10 * n + .07 * streak + .06 * rings) * (1 + .30 * rim + .22 * ridge) * m)[..., None]; bone = A((.36, .30, .22)); tip = np.clip(.40 * sm((v - .72) / .28) + .16 * rim, 0, .55)[..., None]; c = c * (1 - tip) + bone * (.62 if kind else .80) * tip; hgt = .55 * rings + .35 * n + .30 * streak - 1.2 * sm((e - .86) / .14); return c * (.60 if kind else 1.), hgt, np.interp(v, (0, .10, .35, 1), (.35, .55, .95, 1)), np.clip(.70 + .05 * n - .16 * ridge - .10 * sm((v - .75) / .25), .3, .95)


def picture(job):
    kind, src, dst, tone, areas, skin = job; im = Image.open(src); mode = im.mode; a = np.asarray(im).copy(); W, H = CELL
    if kind.endswith('albedo'):
        f = np.asarray(Image.fromarray(tone).resize((SIDE, SIDE), Image.BICUBIC)); a = np.clip(np.rint(a * (np.clip(f, .05, 1.5) ** (1 / 2.2))[..., None]), 0, 255).astype('u1')
    if areas is not None:
        b0 = np.asarray(im, 'f4') / 255
        for c in range(ROWS * COLS):
            g = np.random.default_rng(40 + c); y, x = areas[c >= 10][g.integers(len(areas[c >= 10]))]; w = slice(c // COLS * H, (c // COLS + 1) * H), slice(c % COLS * W, (c % COLS + 1) * W); piece = np.asarray(Image.open(skin).convert('RGB').crop((x, y, x + W, y + H)), 'f4') / 255 if kind == 'body_albedo' else None; col, hgt, ao, ro = patch(c >= 10, (np.asarray(Image.fromarray((piece * 255).astype('u1')).resize((W // 4, H // 4), Image.BOX).resize((W, H), Image.BICUBIC), 'f4') / 255) ** 2.2 * .5 + piece ** 2.2 * .5 if piece is not None else np.zeros((H, W, 3)), 90 + c)
            if kind == 'body_albedo': a[w] = np.rint(np.clip(col, 0, 1) ** (1 / 2.2) * 255)
            elif kind == 'body_normal': gy, gx = np.gradient(hgt); q = np.stack([-gx * 1.6, gy * 1.6, np.ones_like(gx)], 2); q /= np.linalg.norm(q, axis=2, keepdims=True); a[w] = np.rint((q * .5 + .5) * 255)
            else: a[w] = np.rint(np.stack([ao, ro, np.zeros_like(ao)], 2) * 255)
    Image.fromarray(a, mode).save(dst, compress_level=6); return os.path.basename(dst)


if __name__ == '__main__':
    kit, out = sys.argv[1:3]; k = body.KINDS['b']; new, old = body.rigs(); mid = body.Middle(old, k); c = show.dragon(); os.makedirs(f'{out}/low', exist_ok=True), os.makedirs(f'{out}/models/textures/dragon', exist_ok=True); S = None; first = None; got = {}
    for n in range(4):
        for x in ('', 'b'):
            z = dict(np.load(f'{kit}/low/lod{n}{x}.npz')) if n < 3 else table(f'{kit}/models/dragon{"_b" if x else ""}_lod3.glb'); q, S = level(z, k, new, old, mid, S, n)
            if n == 0 and not x: first = q
            build.glb(f'{out}/models/dragon{"_b" if x else ""}{f"_lod{n}" if n else ""}.glb', c, {m: {a: q[f'{m}.{a}'] for a in ('P', 'N', 'T', 'uv', 'J', 'W', 'F')} for m in build.MATS}, name='dragon_b' if x else 'dragon'); np.savez(f'{out}/low/lod{n}{x}.npz', **{a: v for a, v in q.items() if not a.endswith('.tone') and a not in ('skin', 'hang')})
    q = first; nb = int(q['skin']); T = {}
    for m, cut in (('dragon_body', nb), ('dragon_head', len(q['dragon_head.P']))):
        F = q[m + '.F']; F = F[(F < cut).all(1)]; t = q[m + '.tone'][:cut] * (1 - .34 * body.cover(q[m + '.P'][:cut], S['at'])); s, h = lay(q[m + '.uv'], F, t, SIDE // 2); T[m] = filled(s, h).astype('f4'); free = h[:260, :516].sum() if m == 'dragon_body' else 0; print(m, 'tone from', t.min().round(2), 'to', t.max().round(2), '; painted corner overlaps', free)
        if m == 'dragon_body':          # pieces of plain flank and of plain underside, whole on the picture, to paint the scales from
            P, N = q[m + '.P'][:cut], q[m + '.N'][:cut]; I = np.pad(np.cumsum(np.cumsum((np.repeat(np.repeat(h, 2, 0), 2, 1) > 0).astype(np.int64), 0), 1), ((1, 0), (1, 0))); X = q[m + '.uv'][:cut] * (SIDE, SIDE); X[:, 1] = SIDE - X[:, 1]; w, hh = CELL; areas = []; small = np.asarray(Image.open(f'{kit}/models/textures/dragon/body_albedo.png').convert('L').resize((SIDE // 16,) * 2, Image.BOX), 'f4')
            for want in ((P[:, 1] > 3.3) & (P[:, 1] < 4.6) & (np.abs(N[:, 0]) > .75) & (np.abs(P[:, 2]) < 2.4), (N[:, 1] < -.8) & (P[:, 2] > -1.5) & (P[:, 2] < 2.6)):
                p = np.rint(X[want] - (w / 2, hh / 2)).astype(int); p = p[(p >= 0).all(1) & (p[:, 0] < SIDE - w) & (p[:, 1] < SIDE - hh)]; r = [(y, x_) for x_, y in p if I[y + hh, x_ + w] - I[y, x_ + w] - I[y + hh, x_] + I[y, x_] == w * hh]; light = [float(small[y // 16:(y + hh) // 16, x_ // 16:(x_ + w) // 16].mean()) for y, x_ in r]; even = [float(small[y // 16:(y + hh) // 16, x_ // 16:(x_ + w) // 16].std()) for y, x_ in r]; good = np.median(light) * .92 if len(areas) else np.percentile(light, 55); r = [p_ for p_, a_, e_ in zip(r, light, even) if (a_ > good if len(areas) else a_ < good) and e_ <= np.median(even) * 1.2]; areas.append(r); print('places to paint scales from', len(r))
    tex = f'{kit}/models/textures/dragon'; to = f'{out}/models/textures/dragon'; J = [('body_albedo', f'{tex}/body_albedo{b}.png', f'{to}/body_albedo{b}.png', T['dragon_body'], areas, f'{tex}/body_albedo{b}.png') for b in ('', '2')] + [('head_albedo', f'{tex}/head_albedo{b}.png', f'{to}/head_albedo{b}.png', T['dragon_head'], None, None) for b in ('', '2')] + [('body_normal', f'{tex}/body_normal.png', f'{to}/body_normal.png', None, areas, None), ('body_orm', f'{tex}/body_orm.png', f'{to}/body_orm.png', None, areas, None)]
    with Pool(6) as pool: print(*pool.map(picture, J))
