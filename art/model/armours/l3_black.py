"""python3 armours/l3_black.py <work folder with the .glb> <kit's legend folder> <out.png> [title]: horse and pegasus as black shapes, large and as small as from 20 m. No Blender, no light: only the outline counts here."""
import json
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [os.path.join(HERE, '..'), os.path.join(HERE, '../../pegasus/look')]
import glbz
import armour_float

VIEWS = ((False, 'idle', 1., (.75, .12, .80)), (False, 'idle', 1., (1, .05, 0)), (False, 'saddle_walk', .5, (0, .2126, -1)), (True, 'idle', 1., (.80, .16, .72)), (True, 'saddle_walk', .5, (0, .2126, -1)), (True, 'glide', .5, (.62, .26, .78)))


def main(work, legend, out, title='', idea=''):
    rows = []; have = {}
    for peg, clip, sec, d in VIEWS:
        if peg not in have:
            q, names, _ = glbz.mesh(f"{work}/l3{'_pegasus' if peg else ''}.glb"); have[peg] = [(x['P'].astype(float), x['I'], names, x['J'], x['W']) for x in q if not (idea and x['mat'].startswith('AR_'))]
            if idea: y = np.load(f"{work}/idea_{idea}_{'pegasus' if peg else 'horse'}.npz"); have[peg].append((y['P'], y['I'], [*map(str, y['names'])], y['J'], y['W']))
        prims = have[peg]; z = np.load(f"{legend + '/data' if peg else legend + '/../kit/data'}/clips/{clip}.npz", allow_pickle=True); jn, M = armour_float.moves(z['names'], z['M'], (len(z['M']) - 1) / float(z['fps'])); i = min(len(M) - 1, int(round(sec * float(z['fps'])))); at = {n: M[i][k] for k, n in enumerate(jn)}
        d = np.array(d, float); d /= np.linalg.norm(d); r = np.cross([0, 1., 0], d); r /= np.linalg.norm(r); u = np.cross(d, r); tri = []
        for P, I, names, J, W in prims:
            A = np.stack([at.get(n, at['root']) for n in names])[:, :3]; V = np.einsum('nk,nkij,nj->ni', W, A[J], np.c_[P, np.ones(len(P))]); tri.append(np.stack([V @ r, V @ u], 1)[I])
        tri = np.concatenate(tri); air = clip == 'glide'; o = np.array([0, 1.75, .14 if d[0] > .95 else 0.]); c = np.array([o @ r, o @ u]); im = []
        for s, w, h in ((88 if air else 146 if d[0] > .95 else 190, 640, 620), (46.8, 150 if not air else 260, 620)):
            q = Image.new('L', (w * 2, h * 2), 236); D = ImageDraw.Draw(q); p = np.stack([(tri[..., 0] - c[0]) * s + w / 2, h / 2 - (tri[..., 1] - c[1]) * s], -1) * 2; [D.polygon([tuple(a) for a in t], fill=14) for t in p.tolist()]; im.append(np.asarray(q.resize((w, h), Image.LANCZOS)))
        rows.append(np.concatenate(im, 1))
    w = max(x.shape[1] for x in rows); rows = [np.pad(x, ((0, 0), (0, w - x.shape[1])), constant_values=236) for x in rows]; q = Image.fromarray(np.concatenate([np.concatenate(rows[:3], 1), np.concatenate(rows[3:], 1)], 0)); ImageDraw.Draw(q).text((20, 14), title, fill=90); q.save(out); print('SHOT', out)


# how light each thing is on the reward poster: 0 ink, 1 paper. The rest is the dark cloth of the hood
TONE = dict(gold=.95, crown=.95, rose=.95, pearl=1., ruby=.05, sapphire=.05, eye=1., beak=.30, mask=.42, brow=.02, lid=.02, knife=.62, rim=.8, grip=.05, hood=.17, hood_in=.0, collar=.30, piping=.75, bristle=.05, knot=.6, crown_in=.05)


def pieces(prim, A):
    """Which drawing each triangle of a material lies on, and that drawing's tone."""
    px = A['px']; uv = (prim['UV'][prim['I']].mean(1) % 1) * px; names = sorted(A['rect']); got = np.full(len(uv), -1)
    for k, n in enumerate(names):
        x, y, w, h = A['rect'][n][:4]; got[(uv[:, 0] >= x - 2) & (uv[:, 0] <= x + w + 2) & (uv[:, 1] >= y - 2) & (uv[:, 1] <= y + h + 2)] = k
    return names, got


def tone(n):
    return next((v for k, v in sorted(TONE.items(), key=lambda q: -len(q[0])) if n.startswith(k)), .15)


def portrait(work, legend, A, size=(246, 280), look=(.80, .13, .58), S=4):
    """This very horse from the shoulders up, three quarters from the left, cut like a woodblock: 1 where there is ink. For the reward poster: hood, beak, knives with the gap, and the crown that was the king's."""
    q, names, _ = glbz.mesh(f'{work}/l3.glb'); z = np.load(f'{legend}/../kit/data/clips/idle.npz', allow_pickle=True); jn, M = armour_float.moves(z['names'], z['M'], (len(z['M']) - 1) / float(z['fps'])); at = {n: M[int(float(z['fps']))][k] for k, n in enumerate(jn)}; d = np.array(look) / np.linalg.norm(look); r = np.cross([0, 1., 0], d); r /= np.linalg.norm(r); u = np.cross(d, r); sun = r * -.55 + u * .65 + d * .52
    P2, tn, ids, frame = [], [], [], []
    for k, x in enumerate(q):
        B = np.stack([at.get(n, at['root']) for n in names])[:, :3]; V = np.einsum('nk,nkij,nj->ni', x['W'], B[x['J']], np.c_[x['P'].astype(float), np.ones(len(x['P']))]); T = V[x['I']]; n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12); n *= np.sign((n @ d)[:, None] + 1e-9); lit = np.clip(n @ sun, 0, 1); m = x['mat']; key = {'AR_Main': 'armour', 'AR_Fine': 'fine', 'AR_Soft': 'soft'}.get(m); base = np.full(len(T), dict(WH_Coat=.80, WH_Eye=.0, WH_Mouth=.2, WH_Leather=.10, WH_Steel=.6, WH_Hoof=.3).get(m, .12)); who = np.full(len(T), k * 100)
        if key:
            nn, g = pieces(x, A[key]); base = np.array([tone(n) for n in nn] + [.15])[g]; who = k * 100 + g + 1; frame.append(T[np.isin(g, [i for i, n in enumerate(nn) if n in ('beak', 'hood', 'crown', 'crown_leaf')])].reshape(-1, 3))
        P2.append(np.stack([T @ r, T @ u, T @ d], -1)); tn.append(np.clip(base * (.45 + .85 * lit) + .12 * base * (lit > .8), 0, 1)); ids.append(who)
    P2, tn, ids = np.concatenate(P2), np.concatenate(tn), np.concatenate(ids); F = np.concatenate(frame); F = F[F[:, 2] > .55]; a, b = F @ r, F @ u;          # in front of the saddle only: the sceptre on the sack has a crown's leaves too
    W, H = size[0] * S, size[1] * S; pad = .05; s = min(W / (np.ptp(a) + 2 * pad), H / (np.ptp(b) + 2 * pad)); cx, top = (a.min() + a.max()) / 2, b.max() + pad; X, Y = (P2[..., 0] - cx) * s + W / 2, (top - P2[..., 1]) * s; ok = (X.max(1) > 0) & (X.min(1) < W) & (Y.max(1) > 0) & (Y.min(1) < H); X, Y, tn, ids, D = X[ok], Y[ok], tn[ok], ids[ok], P2[ok][..., 2].mean(1); I = [Image.new('F', (W, H), v) for v in (1.4, -1., -9.)]; pens = [ImageDraw.Draw(i) for i in I]
    for i in np.argsort(D):
        t = [(float(x), float(y)) for x, y in zip(X[i], Y[i])]; [g.polygon(t, fill=float(v)) for g, v in zip(pens, (tn[i], ids[i], D[i]))]
    t, who, dep = [np.asarray(i, float) for i in I]; yy, xx = np.mgrid[0:H, 0:W].astype(float); c = (xx + .55 * yy) / S; hatch = lambda gap, wide: np.abs((c / gap) % 1 - .5) * 2 < wide; t = np.where(who < 0, 1.4, np.clip(t, 0, 1.2)); ink = (t < .13) | ((t < .30) & hatch(5.2, .66)) | ((t >= .30) & (t < .52) & hatch(5.2, .34))
    edge = np.zeros((H, W), bool)          # where one thing ends in front of another: an ink line in the light, a cut line in the dark
    for ax in (0, 1):
        for k in (1, 2, 3):
            j = np.abs(np.roll(dep, k, ax) - dep) > .028; w_ = (np.roll(who, k, ax) != who) & (np.minimum(np.roll(who, k, ax), who) >= -1); e = j | w_; edge |= e | np.roll(e, -k, ax)
    edge[:6] = edge[-6:] = False; edge[:, :6] = edge[:, -6:] = False          # the picture's own border is no edge
    dark = np.asarray(Image.fromarray((ink * 255).astype('u1')).resize((W // (S * 5), H // (S * 5)), Image.BOX).resize((W, H), Image.BILINEAR), float) / 255 > .52; out = np.where(edge, ~dark | (who < 0), ink).astype(float); wave = H * (.955 + .02 * np.sin(xx / W * 9) + .014 * np.sin(xx / W * 31)); out *= yy < wave
    return np.asarray(Image.fromarray((out * 255).astype('u1')).resize(size, Image.LANCZOS), float) / 255


def levels(work, legend, tex, out):
    """Each coarser level beside the finer one it takes over from, as large as it is on the screen at that moment (210, 90 and 38 pixels for the horse's height), then enlarged: does one see the change?"""
    AVG = dict(WH_Coat=(96, 58, 38), WH_Hair=(22, 20, 22), WH_TuftF=(22, 20, 22), WH_TuftR=(22, 20, 22), WH_Steel=(70, 82, 104), WH_Leather=(66, 52, 46), WH_Hoof=(60, 52, 46), WH_Feather=(20, 24, 32)); pics = {m: np.asarray(Image.open(f'{tex}/armour/l3_{k}.png').convert('RGB'), float) for m, k in (('AR_Main', 'main'), ('AR_Fine', 'fine'), ('AR_Soft', 'soft'))}; rows = []
    for peg, d in ((False, (.80, .12, .55)), (True, (.80, .16, -.62))):
        z = np.load(f"{legend + '/data' if peg else legend + '/../kit/data'}/clips/idle.npz", allow_pickle=True); jn, M = armour_float.moves(z['names'], z['M'], (len(z['M']) - 1) / float(z['fps'])); at = {n: M[int(float(z['fps']))][k] for k, n in enumerate(jn)}; d = np.array(d) / np.linalg.norm(d); r = np.cross([0, 1., 0], d); r /= np.linalg.norm(r); u = np.cross(d, r); sun = r * -.45 + u * .75 + d * .48; row = []
        for lv, px in ((0, 210), (1, 210), (1, 90), (2, 90), (2, 38), (3, 38)):
            q, names, _ = glbz.mesh(f"{work}/l3{'_pegasus' if peg else ''}{f'_lod{lv}' if lv else ''}.glb"); B = np.stack([at.get(n, at['root']) for n in names])[:, :3]; tri, colr = [], []
            for x in q:
                V = np.einsum('nk,nkij,nj->ni', x['W'], B[x['J']], np.c_[x['P'].astype(float), np.ones(len(x['P']))]); T = V[x['I']]; n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12); n *= np.sign((n @ d)[:, None] + 1e-9); lit = .35 + .9 * np.clip(n @ sun, 0, 1); im = pics.get(x['mat'])
                if im is None:
                    c = np.tile(np.array(AVG.get(x['mat'], (40, 38, 38)), float), (len(T), 1))
                else:
                    e = (x['UV'][x['I']].mean(1) % 1) * im.shape[0]; c = im[np.clip(e[:, 1].astype(int), 0, im.shape[0] - 1), np.clip(e[:, 0].astype(int), 0, im.shape[1] - 1)]
                tri.append(np.stack([T @ r, T @ u, T @ d], -1)); colr.append(np.clip(c * lit[:, None], 0, 255))
            tri, colr = np.concatenate(tri), np.concatenate(colr).astype(int); s = px / 2.6 * 4; w = int(px * 1.45); X, Y = tri[..., 0] * s + w * 2, w * 4 - (tri[..., 1] + .25) * s; im = Image.new('RGB', (w * 4, w * 4), (150, 156, 160)); D = ImageDraw.Draw(im)
            for i in np.argsort(tri[..., 2].mean(1)):
                D.polygon([(float(a), float(b)) for a, b in zip(X[i], Y[i])], fill=tuple(colr[i]))
            row.append(np.asarray(im.resize((w, w), Image.BOX).resize((420, 420), Image.NEAREST)))
        rows.append(np.concatenate(row, 1))
    q = Image.fromarray(np.concatenate(rows, 0)); D = ImageDraw.Draw(q); [D.text((8 + 420 * i, 6), t, fill=(20, 20, 20)) for i, t in enumerate(('level 0 at 210 px', 'level 1 at 210 px', 'level 1 at 90 px', 'level 2 at 90 px', 'level 2 at 38 px', 'level 3 at 38 px'))]; q.save(out); print('SHOT', out)


if __name__ == '__main__':
    if sys.argv[1] == 'portrait':          # portrait <folder with glb and atlas> <kit's legend folder> <out.png>
        Image.fromarray((255 - portrait(sys.argv[2], sys.argv[3], json.load(open(sys.argv[2] + '/l3.atlas.json'))) * 235).astype('u1')).save(sys.argv[4]); print('SHOT', sys.argv[4])
    else:
        main(*sys.argv[1:])
