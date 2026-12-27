"""A quick look at a model without the graphics chip: t4_look.draw(<model.glb>, <out.png>) draws it as clay from some sides and as a black shape at the size it has from 20 m on a 1080p screen. Only for shaping; runs on the Mac in the paint step."""
import json
import struct

import numpy as np
from PIL import Image, ImageDraw

COL = {'WH_Coat': (110, 74, 52), 'WH_Hoof': (70, 56, 46), 'WH_Hair': (44, 36, 32), 'WH_TuftF': (44, 36, 32), 'WH_TuftR': (44, 36, 32), 'WH_Leather': (140, 86, 50), 'WH_Steel': (150, 152, 156), 'WH_Brass': (190, 150, 70), 'AR_Main': (178, 186, 192), 'AR_Soft': (44, 122, 122), 'WH_Eye': (10, 10, 10), 'WH_Mouth': (120, 60, 60)}


def load(path):
    b = open(path, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; J = json.loads(b[20:20 + n]); B = b[20 + n + 8:]; out = []

    def acc(i):
        a = J['accessors'][i]; v = J['bufferViews'][a['bufferView']]; o = v.get('byteOffset', 0) + a.get('byteOffset', 0); t = {5126: 'f4', 5125: 'u4', 5123: 'u2', 5121: 'u1'}[a['componentType']]; k = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}[a['type']]
        return np.frombuffer(B, t, a['count'] * k, o).reshape(-1, k)
    for m in J['meshes']:
        for p in m['primitives']:
            P = acc(p['attributes']['POSITION']).astype(float); out.append((J['materials'][p['material']]['name'].split('.')[0], np.stack([P[:, 0], -P[:, 2], P[:, 1]], 1), acc(p['indices']).reshape(-1, 3).astype(int)))
    return out


def view(M, frm, at, scale, size, black=False):
    d = np.array(frm, float); d /= np.linalg.norm(d); r = np.cross((0, 0, 1), d); r /= np.linalg.norm(r); u = np.cross(d, r); L = np.array([.35, -.45, .82]); L = L / np.linalg.norm(L); im = Image.new('RGB', size, (236, 236, 238) if not black else (255, 255, 255)); D = ImageDraw.Draw(im); T, Z, C = [], [], []
    for name, P, F in M:
        Q = P - np.array(at); S = np.stack([Q @ r * scale + size[0] / 2, size[1] / 2 - Q @ u * scale], 1); t = S[F]; n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12); n = n * np.sign(n @ d)[:, None]
        e = (.30 + .55 * np.clip(n @ L, 0, 1) + .22 * np.clip(n @ d, 0, 1))[:, None] * np.array(COL.get(name, (200, 80, 200)), float); T.append(t); Z.append((Q @ d)[F].mean(1)); C.append(np.zeros_like(e) if black else np.clip(e, 0, 255))
    T, Z, C = np.concatenate(T), np.concatenate(Z), np.concatenate(C).astype(int); o = np.argsort(Z) if not black else np.arange(len(Z))
    for i in o:
        D.polygon([tuple(T[i, 0]), tuple(T[i, 1]), tuple(T[i, 2])], fill=tuple(C[i]))
    return im


def draw(glb, out, quick=False):
    M = load(glb); V = [((.75, -.80, .12), (0, -.15, 1.5), 205), ((1, 0, .05), (0, -.30, 1.5), 205), ((0, 1, .21), (0, 0, 1.6), 205), ((.60, .85, .20), (0, -.15, 1.5), 205), ((.85, -.60, .06), (0, -1.55, 2.45), 560), ((.10, -1, .06), (0, -1.0, 2.0), 360)]; w, h = 820, 640
    S = Image.new('RGB', (w * 3 + 60, h * 2 + 420), (255, 255, 255))
    for k, (d, at, s) in enumerate(V):
        S.paste(view(M, d, at, s, (w, h)), (k % 3 * w, k // 3 * h))
    px = 1080 / (2 * 20 * np.tan(np.radians(30)))                         # pixels a metre at 20 m
    for k, d in enumerate(((1, 0, .05), (.8, -.6, .14), (0, 1, .2), (-.6, .8, .2), (.15, -1, .1))):
        big = view(M, d, (0, -.3, 1.55), 118, (400, 400), True); S.paste(big, (10 + k * 490, h * 2 + 10)); S.paste(view(M, d, (0, -.3, 1.55), px, (100, 170), True), (10 + k * 490 + (390 if k < 4 else 380), h * 2 + 10))
    S.save(out)


# ------------------------------------------------------------------------------------------------ the same in its colours: points on every triangle, the nearest one wins
FLAT = {'WH_Coat': '#4a2a1a', 'WH_Hoof': '#5a4a3e', 'WH_Hair': '#1c1512', 'WH_TuftF': '#1c1512', 'WH_TuftR': '#1c1512', 'WH_Leather': '#7a431f', 'WH_Steel': '#a8aaae', 'WH_Brass': '#c9a050', 'WH_Eye': '#0a0806', 'WH_Mouth': '#5a2a26'}


def full(path):
    b = open(path, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; J = json.loads(b[20:20 + n]); B = b[20 + n + 8:]; out = []

    def acc(i):
        a = J['accessors'][i]; v = J['bufferViews'][a['bufferView']]; o = v.get('byteOffset', 0) + a.get('byteOffset', 0); t = {5126: 'f4', 5125: 'u4', 5123: 'u2', 5121: 'u1'}[a['componentType']]; k = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}[a['type']]; return np.frombuffer(B, t, a['count'] * k, o).reshape(-1, k).astype('f4' if t == 'f4' else 'i8')
    z = lambda P: np.stack([P[:, 0], -P[:, 2], P[:, 1]], 1)
    for m in J['meshes']:
        for p in m['primitives']:
            q = p['attributes']; out.append((J['materials'][p['material']]['name'].split('.')[0], z(acc(q['POSITION'])), z(acc(q['NORMAL'])), acc(q['TEXCOORD_0']), acc(p['indices']).reshape(-1, 3)))
    return out


def env(R, rough):
    """The sky as a rough or a clear mirror sees it: dark meadow below, a bright band over the horizon, blue above."""
    z = R[:, 2]; s = np.clip(rough, .05, 1)[:, None]; t = np.clip(z[:, None] / (.10 + .8 * s) * .5 + .5, 0, 1); t = t * t * (3 - 2 * t); ground, sky = np.array([.10, .115, .06]), np.array([.62, .68, .76]) - np.clip(z, 0, 1)[:, None] * np.array([.30, .22, .02]); return ground * (1 - t) + sky * t


def colour(M, tex, frm, at, scale, size):
    d = np.array(frm, float); d /= np.linalg.norm(d); r = np.cross((0, 0, 1), d); r /= np.linalg.norm(r); u = np.cross(d, r); w, h = size; at = np.array(at); best = [np.full(w * h, -1e9), np.zeros((w * h, 3)) + [.55, .58, .60]]; L = np.array([.45, -.45, .77]); L = L / np.linalg.norm(L)
    for name, P, N, T, F in M:
        S = np.stack([(P - at) @ r * scale + w / 2, h / 2 - (P - at) @ u * scale, (P - at) @ d], 1); t = S[F]; box_ = (t[..., 0].max(1) > 0) & (t[..., 0].min(1) < w) & (t[..., 1].max(1) > 0) & (t[..., 1].min(1) < h); F, t = F[box_], t[box_]
        if not len(F):
            continue
        e = np.stack([np.linalg.norm(t[:, i, :2] - t[:, j, :2], axis=1) for i, j in ((0, 1), (1, 2), (2, 0))], 1).max(1); k = np.clip(np.ceil(e * 1.15), 1, 500).astype(int); k = np.where(k > 12, (k + 7) // 8 * 8, k); fi, bc = [], []
        for q in np.unique(k):
            i, j = np.meshgrid(np.arange(q + 1), np.arange(q + 1), indexing='ij'); m = i + j <= q; b = np.stack([i[m], j[m], q - i[m] - j[m]], 1) / q; f = np.nonzero(k == q)[0]; fi.append(np.repeat(f, len(b))); bc.append(np.tile(b, (len(f), 1)))
        fi, bc = np.concatenate(fi), np.concatenate(bc).astype('f4'); s = np.einsum('nk,nkc->nc', bc, t[fi]); x, y = s[:, 0].astype(int), s[:, 1].astype(int); ok = (s[:, 0] >= 0) & (x < w) & (s[:, 1] >= 0) & (y < h); fi, bc, z, px = fi[ok], bc[ok], s[ok, 2], (y[ok] * w + x[ok])
        tx = tex.get(name)
        if tx is not None and tx['a'].shape[2] == 4:
            uv = np.einsum('nk,nkc->nc', bc, T[F][fi]); n_ = tx['a'].shape[0]; a = tx['a'][(uv[:, 1] * n_).astype(int) % n_, (uv[:, 0] * n_).astype(int) % n_, 3]; ok = a > .5; fi, bc, z, px = fi[ok], bc[ok], z[ok], px[ok]
        o = np.argsort(z, kind='stable'); win = np.full(w * h, -1); win[px[o]] = o; hit = np.nonzero(win >= 0)[0]; j = win[hit]; new = z[j] > best[0][hit]; hit, j = hit[new], j[new]; best[0][hit] = z[j]; g, b = F[fi[j]], bc[j]
        n = np.einsum('nk,nkc->nc', b, N[g]); fn = np.cross(P[g[:, 1]] - P[g[:, 0]], P[g[:, 2]] - P[g[:, 0]]); n = n * np.where((fn @ d) < 0, -1, 1)[:, None]; rough, metal, ao = np.full(len(j), .7), np.zeros(len(j)), np.ones(len(j))
        if tx is None:
            c = np.array([int(FLAT.get(name, '#ff00ff')[i:i + 2], 16) / 255 for i in (1, 3, 5)]) ** 2.2 * np.ones((len(j), 1)); metal[:] = name in ('WH_Steel', 'WH_Brass'); rough[:] = .4 if metal.any() else .7
        else:
            uv = np.einsum('nk,nkc->nc', b, T[g]); at_ = lambda A: A[(uv[:, 1] * A.shape[0]).astype(int) % A.shape[0], (uv[:, 0] * A.shape[1]).astype(int) % A.shape[1]]; c = at_(tx['a'])[:, :3] ** 2.2; q = at_(tx['o']); ao, rough, metal = q[:, 0], q[:, 1], q[:, 2]; nm = at_(tx['n'])[:, :3] * 2 - 1
            e1, e2, d1, d2 = P[g[:, 1]] - P[g[:, 0]], P[g[:, 2]] - P[g[:, 0]], T[g[:, 1]] - T[g[:, 0]], T[g[:, 2]] - T[g[:, 0]]; det = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]; det = np.where(np.abs(det) < 1e-12, 1e-12, det)[:, None]; tg = (e1 * d2[:, 1:] - e2 * d1[:, 1:]) / det; bt = -(e2 * d1[:, :1] - e1 * d2[:, :1]) / det; nz = lambda v: v / np.maximum(np.linalg.norm(v, axis=1, keepdims=True), 1e-9); n = nz(n); n = n + nz(tg) * nm[:, :1] + nz(bt) * nm[:, 1:2]
        n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9); nd = np.clip(n @ d, .02, 1); R_ = 2 * nd[:, None] * n - d; dif = np.clip(n @ L, 0, 1)[:, None] * np.array([2.0, 1.85, 1.6]) + (.42 + .30 * n[:, 2:3]) * np.array([.75, .85, 1.0]); H_ = (L + d) / np.linalg.norm(L + d); a2 = np.clip(rough, .08, 1) ** 4; nh = np.clip(n @ H_, 0, 1); spec = a2 / (np.pi * (nh ** 2 * (a2 - 1) + 1) ** 2) * .30 * np.clip(n @ L, 0, 1); f0 = .04 * (1 - metal)[:, None] + c * metal[:, None]
        best[1][hit] = c * dif * (1 - metal)[:, None] * ao[:, None] * .75 + (f0 * env(R_, rough) * 1.25 * ao[:, None] + f0 * np.minimum(spec, 6)[:, None] * 1.5)
    x = best[1].reshape(h, w, 3); x = x * 1.05; x = x * (2.51 * x + .03) / (x * (2.43 * x + .59) + .14); return Image.fromarray((np.clip(x, 0, 1) ** (1 / 2.2) * 255).astype('u1'))


SHOW = dict(front=((.75, -.80, .12), (0, -.10, 1.55), 250), side=((1, 0, .05), (0, -.18, 1.62), 285), back=((.60, .85, .20), (0, -.05, 1.62), 285), player=((0, 1, .21), (0, 0, 1.95), 420), head=((.85, -.60, .06), (0, -1.50, 2.45), 780), face=((.18, -1, .10), (0, -1.6, 2.35), 760), chest=((.45, -1, .05), (0, -.9, 1.75), 760), rump=((.6, .9, .40), (0, .75, 2.1), 620), right=((-.75, -.7, .12), (0, -.05, 1.62), 285))


def _one(a):
    return colour(*a)


def paint(glb, tex, out, names=('front', 'player', 'head', 'face', 'chest', 'rump'), name='t4', size=(700, 620)):
    M = [m for m in full(glb) if not m[0].startswith('WH_Tuft')]; rd = lambda n: np.asarray(Image.open(f'{tex}/armour/{name}_{n}.png'), 'f4') / 255; X = {'AR_Main': dict(a=rd('main'), o=rd('main_orm'), n=rd('main_n')), 'AR_Soft': dict(a=rd('soft'), o=rd('soft_orm'), n=rd('soft_n'))}; w, h = size; S = Image.new('RGB', (w * 3, h * ((len(names) + 2) // 3)))
    from multiprocessing import get_context
    with get_context('fork').Pool(3) as P:
        for k, im in enumerate(P.imap(_one, [(M, X, *SHOW[q][:2], SHOW[q][2] * w / 860, size) for q in names])):
            S.paste(im, (k % 3 * w, k // 3 * h))
    S.save(out, quality=90)
