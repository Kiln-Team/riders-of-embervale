#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""paint.py WORK : her fire as it shows between her plates while she rages: models/textures/dragon/half/body_rage.png and head_rage.png, the glow of her second look (wire.py). About half a minute; WORK is a folder for what
it works out once. Both colours of hers wear the same two.
The gaps are hers: wherever her painter drew one between two plates (dark lines in the colour, in the light that gets there, in the roughness). They glow only where it is hot: breast and belly, down the throat, a few veins
along the under side of the wing arms; and unevenly, as embers do. Plates stay dark. Nothing on her wings' skin, her horns, her legs, her back."""
import json, os, struct, sys
from multiprocessing import Pool
from pathlib import Path
import numpy as np
from PIL import Image
ROOT = Path(__file__).resolve().parents[3]; HERS = ROOT / 'models/textures/dragon'; WORK = Path(sys.argv[1]).resolve(); S = 2048
Image.MAX_IMAGE_PIXELS = None
def places():
    """Where on her body each place of her pictures lies: place and way out in her model's metres at rest (x to her sides, y up, z ahead), and the joint that holds it most."""
    f = open(ROOT / 'models/dragon.glb', 'rb').read(); n = struct.unpack_from('<I', f, 12)[0]; j = json.loads(f[20:20 + n]); B = f[28 + n:]
    def get(i):
        a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; t = {5126: 'f4', 5123: 'u2', 5125: 'u4', 5121: 'u1'}[a['componentType']]; k = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}[a['type']]
        o = v.get('byteOffset', 0) + a.get('byteOffset', 0); st = v.get('byteStride') or np.dtype(t).itemsize * k
        return np.lib.stride_tricks.as_strided(np.frombuffer(B, t, offset=o, count=(st * (a['count'] - 1)) // np.dtype(t).itemsize + k), (a['count'], k), (st, np.dtype(t).itemsize)).copy()
    for p in j['meshes'][0]['primitives']:
        name = j['materials'][p['material']]['name'].split('_')[1]
        if name not in ('head', 'body'): continue
        a = p['attributes']; P, N, U, J, W, I = [get(a[k]) for k in ('POSITION', 'NORMAL', 'TEXCOORD_0', 'JOINTS_0', 'WEIGHTS_0')] + [get(p['indices']).reshape(-1, 3)]
        J = J[np.arange(len(J)), W.argmax(1)]
        oP, oN, oJ = np.full((S, S, 3), np.nan, 'f4'), np.zeros((S, S, 3), 'f4'), np.full((S, S), -1, 'i2'); X = U * S - .5
        for t in I:
            x = X[t]; lo = np.maximum(np.floor(x.min(0)).astype(int), 0); hi = np.minimum(np.ceil(x.max(0)).astype(int) + 1, S)
            if (hi <= lo).any(): continue
            e1, e2 = x[1] - x[0], x[2] - x[0]; det = e1[0] * e2[1] - e1[1] * e2[0]
            if abs(det) < 1e-9: continue
            gx, gy = np.meshgrid(np.arange(lo[0], hi[0]) - x[0, 0], np.arange(lo[1], hi[1]) - x[0, 1]); b, c = (gx * e2[1] - gy * e2[0]) / det, (gy * e1[0] - gx * e1[1]) / det; w = 1 - b - c; m = (w > -.02) & (b > -.02) & (c > -.02)
            if not m.any(): continue
            yy, xx = np.nonzero(m); k = np.stack([w[m], b[m], c[m]], 1); yy, xx = yy + lo[1], xx + lo[0]; oP[yy, xx] = k @ P[t]; oN[yy, xx] = k @ N[t]; oJ[yy, xx] = J[t[0]]
        np.save(WORK / f'{name}_P.npy', oP); np.save(WORK / f'{name}_N.npy', oN); np.save(WORK / f'{name}_J.npy', oJ)
    (WORK / 'joints.json').write_text(json.dumps([j['nodes'][i]['name'] for i in j['skins'][0]['joints']]))
def box(a, r):
    for _ in (0, 1): c = np.cumsum(np.pad(a, ((0, 0), (r + 1, r)), mode='edge'), 1, dtype='f8'); a = np.ascontiguousarray(((c[:, 2 * r + 1:] - c[:, :-2 * r - 1]) / (2 * r + 1)).astype('f4').T)
    return a
def soft(a, s): r = max(1, round(s * .97)); return box(box(box(a, r), r), r) if s >= 1 else a
def within(a, m, s): return soft(a * m, s) / np.maximum(soft(m, s), 1e-3)          # blurred without what lies beside her skin
sm = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
lin = lambda x: np.where(x <= .04045, x / 12.92, ((x + .055) / 1.055) ** 2.4); srgb = lambda x: np.where(x <= .0031308, x * 12.92, 1.055 * np.maximum(x, 1e-9) ** (1 / 2.4) - .055)
def noise(P, f, seed):
    """Smooth noise in her own metres, so that it goes on over the joins of the pictures."""
    r = np.random.default_rng(seed); T = r.random((32, 32, 32)).astype('f4'); q = P * f + 50; i = np.floor(q).astype(int); t = q - i; t = t * t * (3 - 2 * t); o = 0
    for a in (0, 1):
        for b in (0, 1):
            for c in (0, 1): o = o + T[(i[..., 0] + a) % 32, (i[..., 1] + b) % 32, (i[..., 2] + c) % 32] * (t[..., 0] if a else 1 - t[..., 0]) * (t[..., 1] if b else 1 - t[..., 1]) * (t[..., 2] if c else 1 - t[..., 2])
    return o
def veins(P, along, f, wide, seed):
    """A few winding bands: between small scales only the gaps inside them are lit, so that it runs on as a seam and doesn't outline every scale."""
    n = noise(P * np.array(along, 'f4'), f, seed) * .72 + noise(P * np.array(along, 'f4'), f * 2.7, seed + 1) * .28; return sm(wide, wide * .3, np.abs(n - .5))
joints = []
def heat(part, P, N, J):
    """How hot it is behind each place of her skin, 0 to 1."""
    x, y, z = np.abs(P[..., 0]), P[..., 1], P[..., 2]; under = sm(.75, -.55, N[..., 1]); is_ = lambda *w: np.isin(J, [i for i, n in enumerate(joints) if n.startswith(w)])
    trunk = is_('spine', 'ribs', 'belly', 'pelvis', 'neck', 'throat', 'wing_root')
    if part == 'body':
        breast = 1.25 * np.exp(-(((z - 1.6) / 1.15) ** 2 + ((y - 3.5) / .95) ** 2 + (x / 1.15) ** 2)); belly = .60 * sm(-2.1, .4, z) * under * np.exp(-(x / .75) ** 2)
        arm = is_('wing_arm', 'wing_forearm', 'wing_root') * sm(6.6, 1.6, x) * sm(.95, -.45, N[..., 1]) * 1.25 * veins(P, (.55, 1.3, 1.3), 2.0, .085, 21)      # veins along the arm, dying out towards the wrist
        spikes = is_('neck_006', 'neck_007', 'neck_008')                                                                                                # the spikes on her neck are horn: no fire in them
        return np.clip(np.maximum(np.maximum(breast, belly) * trunk * ~spikes, arm), 0, 1.25)
    front = sm(.98, .55, np.abs(N[..., 0])); neck = is_('neck', 'spine') * sm(.35, -.75, N[..., 1]) * (front + (1 - front) * .8 * veins(P, (1, 1, 1), 2.6, .10, 31)) * (.60 + .40 * np.maximum(np.exp(-((z - 2.4) / 1.1) ** 2), np.exp(-((z - 5.6) / .8) ** 2)))
    jaw = is_('jaw', 'throat') * under * sm(8.1, 6.0, z) * sm(5.95, 5.6, y) * .8 * veins(P, (1, 1, 1), 3.4, .10, 41)          # under her chin it dies out: the fire comes up from below
    return np.clip(np.maximum(neck, jaw), 0, 1)
def gaps(part, on, pic):
    a, o = pic('albedo') @ np.array((.3, .59, .11), 'f4'), pic('orm'); k = a.shape[0] // on.shape[0]; M = np.repeat(np.repeat(on, k, 0), k, 1).astype('f4')
    # her gaps, at the full size of her pictures: darker than what is round them, in the colour and in the light that reaches them
    dark = lambda v, s: np.clip((within(v, M, s) - v) / np.maximum(within(v, M, s), .05), 0, 1)
    gap = np.maximum(sm(.07, .30, dark(o[..., 0], 14)), sm(.10, .34, dark(a, 12))) * M; rough = sm(.05, .22, np.clip(o[..., 1] - within(o[..., 1], M, 14), 0, 1)) * M; gap = np.maximum(gap, .8 * rough)
    size = lambda x: x.reshape(S, x.shape[0] // S, S, x.shape[1] // S).mean((1, 3)) if x.shape[0] > S else x
    m = size(M); np.save(WORK / f'{part}_gap.npy', np.stack([np.where(m > .5, size(gap), 0), m]).astype('f4'))
def paint(part):
    joints[:] = json.loads((WORK / 'joints.json').read_text())
    pic = lambda n: np.asarray(Image.open(HERS / f'{part}_{n}.png').convert('RGB'), 'f4') / 255
    P, N, J = (np.load(WORK / f'{part}_{k}.npy') for k in 'PNJ'); on = ~np.isnan(P[..., 0]); P = np.where(on[..., None], P, 0)
    if not (WORK / f'{part}_gap.npy').exists(): gaps(part, on, pic)
    g, m = np.load(WORK / f'{part}_gap.npy')
    # wide gaps, between big plates, more than the net between small scales: a thin line dies when it is blurred, a long one stays
    big = sm(.02, .16, within(g, m, 3) * sm(.62, .20, within(g, m, 9)))
    h = heat(part, P, N, J); n = noise(P, 1.7, 3) * .6 + noise(P, 4.1, 5) * .4; live = sm(.30, .66, n) * .8 + .2; h = h * live
    core = g * (.16 + .84 * big) * h * 1.15; rim = within(core, m, 3.2) * 1.15; far = within(core, m, 10) * .8                    # the gap itself, the rims it lights, and a breath of warmth over the plates
    e = np.clip(core ** 1.15 * 1.05 + rim * .50 + far * .20, 0, 1)
    hot = np.stack([np.interp(e, (0, .12, .45, 1), c) for c in ((0, .13, .62, 1.), (0, .010, .125, .46), (0, .0008, .012, .10))], -1)            # dark red, then orange, yellow only in the middle of the widest
    if part == 'head':
        eye = lin(np.asarray(Image.open(HERS / 'half/head_glow.png').convert('RGB').resize((S, S), Image.LANCZOS), 'f4') / 255) * lin(np.array((255, 140, 58)) / 255.) * .30; hot = np.maximum(hot, eye)
        fire = lin(np.asarray(Image.open(HERS / 'head_fire.png').convert('L').resize((S, S), Image.LANCZOS), 'f4') / 255); hot = np.maximum(hot, fire[..., None] * np.array((.55, .11, .012)))
    # beyond the edge of her skin it goes on, so that no dark rim comes in from the side when the picture gets small
    w = on.astype('f4'); out = hot * w[..., None]
    for s in (2, 6): b = soft(w, s); fill = np.stack([soft(out[..., c], s) for c in range(3)], -1) / np.maximum(b, 1e-3)[..., None]; out = np.where((w > 0)[..., None], out, np.where((b > .02)[..., None], fill, 0)); w = np.maximum(w, (b > .02).astype('f4'))
    Image.fromarray((srgb(np.clip(out, 0, 1)) * 255 + .5).astype('u1')).save(HERS / f'half/{part}_rage.png', optimize=True); print(part, os.path.getsize(HERS / f'half/{part}_rage.png') // 1024, 'KB; lit', round(float((e[on] > .1).mean()), 3), 'mean', round(float(e[on].mean()), 4))
if __name__ == '__main__':
    WORK.mkdir(parents=True, exist_ok=True)
    if not (WORK / 'joints.json').exists(): places()
    with Pool(2) as p: p.map(paint, ('body', 'head'))
