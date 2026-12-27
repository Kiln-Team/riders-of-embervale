# SPDX-License-Identifier: MIT
"""Our scenes for ART's clay painter (kit-art/art/kit/film/draw.cpp), which needs no graphics card: paint.py <scene.npz> <new folder> [first] [end] [every] writes its plain files; paint.sh draws them on a rented server.
Her own finished net (60,000 triangles), one colour a material; fire as small bright lumps; the crags stand still. Looks at movement and at where things are, not at paint."""
import os, sys
import numpy as np
from PIL import Image

LOW = os.environ.get('LOW', 'out/dragon/kit/final/low'); TEX = os.environ.get('TEX', 'out/dragon/kit/final/models/textures/dragon'); LUMPS = 260; CALM = np.zeros((189, 3, 4), 'f4'); A4 = np.array(((0, 1, 2), (0, 2, 3)))


def tones(k, z, b):
    """The colour of every triangle, out of her own paint, a little brighter."""
    if os.environ.get('GRAY'): return np.full((len(z[k + '.F']), 3), .10 if 'horn' in k else .21 if 'wing' in k else .28, 'f4')      # clay: only the shape
    n = k.split('_')[1]; p = f'{TEX}/{n}_albedo{"2" if b and n != "horn" else ""}.png'; im = Image.open(p).convert('RGB').resize((512, 512), Image.BOX); a = (np.asarray(im, 'f4') / 255) ** 2.2; u = z[k + '.uv'][z[k + '.F']].mean(1) % 1; return a[np.clip(((1 - u[:, 1]) * 512).astype(int), 0, 511), np.clip((u[:, 0] * 512).astype(int), 0, 511)] * 1.7 + .015


def main(scene, out, first=0, end=10 ** 9, every=1):
    q = np.load(scene); os.makedirs(out, exist_ok=True); I = np.arange(int(first), min(int(end), len(q['cam'])), int(every)); P, J, W, F, C, bones, n, at = [], [], [], [], [], [], 0, 0
    for x in 'ab':
        if f'{x}.B' not in q.files or (q[f'{x}.level'][I] < 0).all(): continue
        near = q[f'{x}.level'][I]; z = np.load(f'{LOW}/lod{os.environ.get('LOD', 2 if near.min() >= 2 else 1)}{"b" if x == "b" and q.get("pair") is None else ""}.npz'); B = q[f'{x}.B'][I].astype('f4').copy(); B[near < 0] = 0; bones.append(B)
        for k in sorted({k.split('.')[0] for k in z.files if '.' in k}): P.append(z[k + '.P']); J.append(z[k + '.J'].astype('i4') + at); W.append(z[k + '.W'].astype('f4') / np.maximum(z[k + '.W'].astype('f4').sum(1, keepdims=True), 1e-9)); F.append(z[k + '.F'] + n); C.append(tones(k, z, x == 'b') * (z[k + '.tone'][z[k + '.F']].mean(1)[:, None] if k + '.tone' in z.files else 1)); n += len(P[-1])
        at += 189
    if 'fire.from' in q.files and np.diff(q['fire.from'])[I].max() > 0:
        o = np.array(((1, 0, 0), (0, 1, 0), (0, 0, 1), (-1, 0, 0), (0, -1, 0), (0, 0, -1)), 'f4'); t = np.array(((0, 1, 2), (1, 3, 2), (3, 4, 2), (4, 0, 2), (1, 0, 5), (3, 1, 5), (4, 3, 5), (0, 4, 5))); B = np.zeros((len(I), LUMPS, 3, 4), 'f4'); g = np.random.default_rng(3)
        for m, i in enumerate(I):
            a, b = q['fire.from'][i:i + 2]; w = np.arange(a, b); w = w if len(w) <= LUMPS else np.sort(g.permutation(w)[:LUMPS]); s = q['fire.is'][w, 0] * .42 * np.clip(1.15 - q['fire.is'][w, 1], .1, 1); B[m, :len(w), [0, 1, 2], [0, 1, 2]] = s; B[m, :len(w), :, 3] = q['fire.at'][w]
        for k in range(LUMPS): P.append(o); J.append(np.full((6, 4), at + k, 'i4')); W.append(np.tile(np.array((1, 0, 0, 0), 'f4'), (6, 1))); F.append(t + n); C.append(np.tile(np.array((3.2, 1.25, .22), 'f4'), (8, 1))); n += 6
        bones.append(B)
    if 'net.P' in q.files:                                                                   # what lies over her and goes with her joints (the net): joints and weights like her own skin's, drawn in the pictures `net.on` names
        P.append(q['net.P'].astype('f4')); J.append(q['net.J'].astype('i4') + at); W.append(q['net.W'].astype('f4')); F.append(np.asarray(q['net.F']) + n); C.append(np.tile(np.array((.30, .21, .11), 'f4'), (len(F[-1]), 1))); n += len(P[-1]); at += 189; bones.append(q['a.B'][I].astype('f4') * q['net.on'][I].astype('f4')[:, None, None, None])
    if 'mine.P' in q.files:                                                                  # my own simple queen: every corner of her is a joint without a turn, so that she may be pressed and torn
        X, f = q['mine.P'][I].astype('f4'), np.asarray(q['mine.F']); f = np.vstack([f[:, :3], f[:, [0, 2, 3]]]) if f.shape[1] == 4 else f; k = X.shape[1]; B = np.zeros((len(I), k, 3, 4), 'f4'); B[..., 3] = X; P.append(np.zeros((k, 3), 'f4')); J.append(np.repeat(at + np.arange(k, dtype='i4')[:, None], 4, 1)); W.append(np.tile(np.array((1, 0, 0, 0), 'f4'), (k, 1))); F.append(f + n); C.append(np.tile(np.array((.11, .135, .05), 'f4'), (len(f), 1))); n += k; at += k; bones.append(B)
    put = lambda name, x, t: np.ascontiguousarray(np.concatenate(x) if isinstance(x, list) else x).astype(t).tofile(f'{out}/{name}')
    put('P', P, '<f4'), put('J', J, '<i4'), put('W', W, '<f4'), put('F', F, '<i4'), put('C', C, '<f4'), put('hide.film', np.zeros(sum(map(len, F)), 'u1'), 'u1'), np.concatenate(bones, 1).astype('<f4').tofile(f'{out}/bones'); s = q['sun'] if q['sun'].ndim == 2 else np.tile(q['sun'], (len(q['cam']), 1)); s = s[I]; put('sun', s / np.linalg.norm(s, axis=1, keepdims=True), '<f4'), put('cam.film', q['cam'][I, :8], '<f4')
    SP, SF, SC = np.array(((0, -9, 0), (1, -9, 0), (0, -9, 1)), 'f4'), np.array(((0, 1, 2),)), np.full((1, 3), .2)
    if 'land.P' in q.files: L, f = q['land.P'], q['land.F']; f = f[L[f, 1].max(1) > 9.]; f = f[::1]; u, i = np.unique(f, return_inverse=True); f = i.reshape(-1, 4); SP = L[u]; SF = np.vstack([f[:, :3], f[:, [0, 2, 3]]]); SC = np.tile((.17, .175, .18), (len(SF), 1))
    if 'deck.P' in q.files: SF = np.vstack([SF, (f := q['deck.F'])[:, :3] + len(SP), f[:, [0, 2, 3]] + len(SP)]); SC = np.vstack([SC, np.full((2 * len(f), 3), (.62, .65, .69))]); SP = np.vstack([SP, q['deck.P']])                       # the mist, as a closed lid
    # soft.* (the queen) is the game's own model: it stays on this PC and is left out here on purpose
    if os.environ.get('HERE') and 'soft.queen.P' in q.files: X, f = q['soft.queen.P'][I[0]], np.asarray(q['soft.queen.F']); f = f[:, :3] if f.shape[1] == 3 else np.vstack([f[:, :3], f[:, [0, 2, 3]]]); SF = np.vstack([SF, f + len(SP)]); SC = np.vstack([SC, np.full((len(f), 3), (.16, .19, .07))]); SP = np.vstack([SP, X])      # only for a picture drawn on this PC (here.sh)
    tilt = q['level.tilt'] if 'level.tilt' in q.files else (0, 0)
    if 'level.floor' in q.files: SF = np.vstack([SF, A4 + len(SP)]); SC = np.vstack([SC, np.full((2, 3), .30)]); SP = np.vstack([SP, np.array([(-90, 0, -90), (-90, 0, 90), (90, 0, 90), (90, 0, -90)], 'f4') @ np.array(((1, tilt[0], 0), (0, 1, 0), (0, tilt[1], 1)), 'f4') + (0, float(q['level.floor']), 0)])
    put('SP', SP, '<f4'), put('SF', SF, '<i4'), put('SC', SC, '<f4'); print('PAINT', len(I), 'pictures', sum(map(len, F)), 'triangles that move', len(SF), 'that stand', round(sum(os.path.getsize(f'{out}/{f}') for f in os.listdir(out)) / 1e6), 'MB')


if __name__ == '__main__': main(*sys.argv[1:])
