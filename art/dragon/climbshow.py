# SPDX-License-Identifier: MIT
"""The rider beside her and on her while she lies, for looking at on this PC: her own net at the game's size, and a stand-in made of round limbs that hang on the player's own joints (not the player's model).

Everything is laid in `level`: right, up, ahead of the point on the ground under the seat, ahead = along her neck, metres of the game (as riding.py climb() is written)."""
import os, subprocess, sys
from pathlib import Path
import numpy as np
HERE = Path(__file__).resolve().parent; W_ = Path('.'); LOW = W_ / 'out/dragon/kit/final/low/lod0.npz'; DRAW = W_ / 'out/dragon/paint/here/draw'; HERS = str(W_ / 'out/dragon/keep/clips2'); FPS = 60; V = np.array


def her(clip, seconds, start=0.):
    """-> bones [picture, joint, 3, 4] in level metres, the seat [picture, 3, 4] there (columns: right, up, ahead, the point)"""
    sys.path.insert(0, str(HERE)); here = os.getcwd(); os.chdir(HERE); import clips, play, show; from seat import HER; clips.W_OF[0] = HERS; r = show.dragon().rig; Z = show.dragon().size; k = r.i('neck_005'); n = int(round(seconds * FPS)); M = []
    for c in clip.split(','):                                                              # 'dazed:1.6,dazed_out'
        c, _, s = c.partition(':'); z = np.load(f'{HERS}/{c}.npz'); q, x = z['Q'].astype(float), z['X'].astype(float); i = np.arange(int(float(s) * FPS) if s else n); i = (i + int(start * FPS)) % (len(q) - 1) if c in ('dazed', 'lie', 'stand') else np.minimum(i, len(q) - 1); M.append(play.matrices(q[i], x[i])); start = 0.
    M = np.concatenate(M)[:n]; M = M[np.minimum(np.arange(n), len(M) - 1)]; rq, rx = clips.ridden(); G = r.rest().copy(); G[:, :3, 3] *= Z; Gi = np.linalg.inv(G); full = lambda m: np.concatenate([m[:, :3], np.tile(V((0, 0, 0, 1.)), (len(m), 1, 1))], 1)
    for b in clips.RIDDEN:                                                                 # the spikes under the rider lie down, as the layer does in the game
        j = r.i(b); x, y, z, w = rq[0][j].astype(float); L = np.eye(4); L[:3, :3] = [[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]; L[:3, 3] = rx[0][j]; M[:, j] = (full(M[:, r.parent[j]]) @ G[r.parent[j]] @ L @ Gi[j])[:, :M.shape[2]]
    a = M[:, k, :3, :3] @ r.rest()[k][:3, :3]; f, u = (a[:, :, i] / np.linalg.norm(a[:, :, i], axis=1)[:, None] for i in (0, 1)); o = M[:, k, :3, :3] @ (r.head[k] * Z) + M[:, k, :3, 3] + f * clips.SEAT['at'][0] + u * clips.SEAT['at'][1]; c, s = np.cos(np.radians(clips.SEAT['pitch'])), np.sin(np.radians(clips.SEAT['pitch'])); f, u = f * c + u * s, u * c - f * s; N = np.stack([np.cross(f, u), u, f], 2)
    g = o[0] * HER * (1, 0, 1); w = N[0, :, 2] * (1, 0, 1); w /= np.linalg.norm(w); F = np.stack([np.cross(w, (0, 1, 0)), V((0, 1., 0)), w]); os.chdir(here)      # F: her model's axes -> level (which is left-handed, as the game is)
    B = np.concatenate([F @ M[:, :, :3, :3] * HER, (np.einsum('ab,tjb->tja', F, M[:, :, :3, 3] * HER - g))[..., None]], 3); return B, np.concatenate([F @ N, ((o * HER - g) @ F.T)[:, :, None]], 2)


def figure():
    """-> corners at rest, the joint that carries each, triangles, colours"""
    z = np.load(W_ / 'out/pegasus/work/rider/rest.npz'); R = z['P'].astype(float); P, J, F, C = [], [], [], []; n = [0]
    def cap(col, j, a, b, r0, r1, flat=1., k=12, m=4):
        a, b = V(a, float), V(b, float); d = b - a; d = d / max(np.linalg.norm(d), 1e-6); x = V((1., 0, 0)); x = x - d * (x @ d); x = x / np.linalg.norm(x) if np.linalg.norm(x) > .2 else np.cross((0, 1., 0), d); x /= np.linalg.norm(x); y = np.cross(d, x); w = np.arange(k) * 2 * np.pi / k
        for i in range(2 * m): e = -np.pi / 2 + np.pi * i / (2 * m - 1); c, r = (a, r0) if i < m else (b, r1); P.append(c + d * r * np.sin(e) + r * np.cos(e) * (flat * x * np.cos(w)[:, None] + y * np.sin(w)[:, None]))
        f = V([[i * k + q, i * k + (q + 1) % k, (i + 1) * k + (q + 1) % k, (i + 1) * k + q] for i in range(2 * m - 1) for q in range(k)]) + n[0]; F.append(f[:, [0, 1, 2]]); F.append(f[:, [0, 2, 3]]); C.extend([col] * (2 * len(f))); J.extend([j] * (2 * m * k)); n[0] += 2 * m * k
    p = lambda i: R[i]; T, L_, R_, B_, S_, H_ = (.30, .06, .035), (.10, .075, .05), (.05, .075, .13), (.05, .03, .02), (.42, .20, .10), (.45, .28, .19)      # coat, trousers left and right, boots, gloves, head
    cap(T, 1, p(1) + (0, -.05, 0), p(11) + (0, .03, 0), .125, .120, 1.28); cap(T, 12, p(12) - (0, .03, 0), p(14), .116, .134, 1.3); cap(T, 15, p(15) - (0, .05, 0), p(15) + (0, .09, -.01), .140, .112, 1.34)
    for h, k, a, t, c in ((2, 3, 4, 5, L_), (6, 7, 8, 9, R_)): d, e = p(k) - p(h), p(a) - p(k); cap(T, h, p(h), p(h) + d * .35, .112, .104); cap(c, h, p(h) + d * .2, p(k), .092, .068); cap(c, k, p(k), p(k) + e * .3, .068, .062); cap(B_, k, p(k) + e * .25, p(a), .068, .050); cap(B_, a, p(a) + (0, -.02, -.035), p(t) + (0, .014, 0), .050, .046); cap(B_, t, p(t) + (0, .014, 0), p(t) + (0, .010, .07), .044, .034)
    for c, s, u, e, f, h, m, fs in ((39, 40, 41, 42, 43, 44, 53, (49, 53, 57, 61)), (69, 70, 71, 72, 73, 74, 83, (79, 83, 87, 91))):
        cap(T, c, p(c), p(s), .070, .080); cap(T, s, p(s), p(u), .076, .066); cap(T, u, p(u), p(e), .066, .056); cap(T, e, p(e), p(f), .056, .048); cap(T, f, p(f), p(f) + (p(h) - p(f)) * .6, .048, .040); cap(S_, f, p(f) + (p(h) - p(f)) * .5, p(h), .042, .034); cap(S_, h, p(h), p(m), .034, .034, 1.3)
        for q in fs: cap(S_, q, p(q), p(q + 1), .016, .015, k=8, m=2); cap(S_, q + 1, p(q + 1), p(q + 2), .015, .014, k=8, m=2); cap(S_, q + 2, p(q + 2), p(q + 2) + (p(q + 2) - p(q + 1)) * .7, .015, .012, k=8, m=2)
        t = 45 if h == 44 else 75; cap(S_, t, p(t), p(t + 1), .018, .017, k=8, m=2); cap(S_, t + 1, p(t + 1), p(t + 2), .017, .015, k=8, m=2)
    cap(H_, 16, p(16) - (0, .03, 0), p(17), .054, .054); cap(H_, 17, p(17) + (0, .025, .030), p(17) + (0, .110, .018), .072, .080); cap(H_, 17, p(17) + (0, .050, .098), p(17) + (0, .085, .098), .016, .010); cap(B_, 17, p(17) + (0, .125, -.012), p(17) + (0, .135, -.012), .088, .082)
    return np.concatenate(P), V(J), np.concatenate(F), V(C, 'f4'), np.concatenate([np.concatenate([z['W'], z['P'][:, :, None]], 2), np.tile(V((0, 0, 0, 1.)), (len(R), 1, 1))], 1).astype(float)


def draw(out, B, X, cam, size=(960, 540), rays=2, tile=None, fps=None, sun=(-.35, .8, .35), marks=(), jobs=4, hide=()):
    """B: her bones in level; X: the rider's joints in level [picture, joint, 4, 4] or None; cam: [picture, 8] eye, aim, field, roll. marks: (point, metres, colour) small balls. -> out.jpg (tile: columns) or out.mp4 (fps)"""
    q = np.load(LOW); D = W_ / 'out/dragon/climb-on/work/draw' / str(os.getpid()); D.mkdir(parents=True, exist_ok=True); P, J, W, F, C, bones, n, at = [], [], [], [], [], [], 0, 0; flip = V((-1., 1, 1)); tone = dict(body=(.30, .27, .22), head=(.33, .30, .24), horn=(.55, .50, .40), wing=(.26, .20, .17)); T = len(cam); B = np.asarray(B, 'f4')
    def put_(p, j, w, f, c, b): nonlocal n, at; P.append(np.asarray(p, 'f4')); J.append(np.asarray(j, 'i4') + at); W.append(np.asarray(w, 'f4')); F.append(np.asarray(f, 'i4') + n); C.append(np.asarray(c, 'f4')); bones.append(np.asarray(b, 'f4')); n += len(p); at += b.shape[1]
    m = B.copy(); m[:, :, 0] *= -1; at0 = 0
    for k in ('body', 'head', 'horn', 'wing'):
        if k in hide: continue
        k_ = 'dragon_' + k; w = q[k_ + '.W'].astype('f4'); P.append(q[k_ + '.P'].astype('f4')); J.append(q[k_ + '.J'].astype('i4')); W.append(w / np.maximum(w.sum(1, keepdims=True), 1e-9)); f = q[k_ + '.F'].astype('i4'); F.append(f + n); t = q[k_ + '.tone'][f].mean(1)[:, None] if k_ + '.tone' in q.files else 1.; C.append(np.tile(V(tone[k], 'f4'), (len(f), 1)) * t); n += len(P[-1])
    bones.append(m); at = m.shape[1]
    if X is not None: p, j, f, c, G = figure(); b = (X @ np.linalg.inv(G))[:, :, :3]; b[:, :, 0] *= -1; put_(p, np.repeat(j[:, None], 4, 1), np.tile((1, 0, 0, 0), (len(p), 1)), f, c, b)
    for a, r, c in marks: g = V(((1, 0, 0), (0, 1, 0), (0, 0, 1), (-1, 0, 0), (0, -1, 0), (0, 0, -1)), float) * r; a = np.broadcast_to(np.asarray(a, float), (T, 3)) * flip; b = np.zeros((T, 1, 3, 4)); b[:, 0, :, :3] = np.eye(3); b[:, 0, :, 3] = a; put_(g, np.zeros((6, 4)), np.tile((1, 0, 0, 0), (6, 1)), ((0, 1, 2), (1, 3, 2), (3, 4, 2), (4, 0, 2), (1, 0, 5), (3, 1, 5), (4, 3, 5), (0, 4, 5)), np.tile(c, (8, 1)), b)
    save = lambda name, x, t: np.ascontiguousarray(x).astype(t).tofile(D / name); cam = np.asarray(cam, 'f4').copy(); cam[:, 0] *= -1; cam[:, 3] *= -1; s = V(sun) * flip
    save('P', np.concatenate(P), '<f4'), save('J', np.concatenate(J), '<i4'), save('W', np.concatenate(W), '<f4'), save('F', np.concatenate(F), '<i4'), save('C', np.concatenate(C), '<f4'), save('hide.film', np.zeros(sum(map(len, F))), 'u1'), save('bones', np.concatenate(bones, 1), '<f4'), save('sun', np.tile(s / np.linalg.norm(s), (T, 1)), '<f4'), save('cam.film', cam, '<f4'), save('SP', V(((0, -9, 0), (1, -9, 0), (0, -9, 1))), '<f4'), save('SF', V(((0, 1, 2),)), '<i4'), save('SC', np.full((1, 3), .2), '<f4')
    subprocess.run([str(DRAW), str(D), 'film', str(size[0]), str(size[1]), str(rays), '0', str(T), '1'], check=True, env={**os.environ, 'JOBS': str(jobs)}); name = ['-framerate', str(fps or 10), '-i', f'{D}/film-%05d.ppm']
    if fps: subprocess.run(['ffmpeg', '-v', 'error', '-y', *name, '-c:v', 'libx264', '-crf', '19', '-pix_fmt', 'yuv420p', '-threads', '4', f'{out}.mp4'], check=True)
    if tile: subprocess.run(['ffmpeg', '-v', 'error', '-y', *name, '-vf', f'tile={tile}x{-(-T // tile)}:padding=3', '-frames:v', '1', '-q:v', '2', f'{out}.jpg'], check=True)
    for f in D.iterdir(): f.unlink()
    D.rmdir()


def look(eye, aim, field=50, n=1): return np.tile(V((*eye, *aim, field, 0), float), (n, 1))


def seated(W, S):
    """A clip of riding.py (joints against the player's own place at the seat) -> joints in level, S: the seat, a picture each."""
    from seat import ORIGIN; W = np.asarray(W, float).copy(); W[:, :, :3, 3] += ORIGIN; G = np.tile(np.eye(4), (len(W), 1, 1)); G[:, :3] = S[np.minimum(np.arange(len(W)), len(S) - 1)]; return G[:, None] @ W


WALKS = {'0': (0, .28), '1': (.6, .46), '2': (1.1, .56), '3': (1.8, .68), '4': (2.7, .88), '5': (3.8, 1.12)}      # mounts/horse.json: metres, seconds of the walks up to an animal; only that part of their clips is played here
CLIPS = W_ / 'out/dragon/climb-on/work'


def climbs(side, S, start=None, looks=None, after=1., fade=.18):
    """The whole of it, as the game plays it: the walk's clip from `start` (right, ahead; None: they stand there already), the climb's clip, the loop in the seat. S: the seat, a picture each. -> joints in level, seconds of the walk"""
    import climbway as w; x, z, y = w.STANDS[side]; a = V(start if start is not None else (x, z), float); d = V((x, z)) - a; m = np.linalg.norm(d); fast = lambda k: m <= 4.4 * (WALKS[k][1] - .22); few = m <= 1.2
    k = min([k for k in WALKS if fast(k) and (WALKS[k][0] < 1.2) == few] or ['5'], key=lambda k: abs(np.log((WALKS[k][0] + .25) / (m + .25)))); T = WALKS[k][1] if start is not None else 0.; near = lambda p, q: p - 360 * round((p - q) / 360); y0 = y if looks is None else near(looks, y); way = near(np.degrees(np.arctan2(*d)), y0) if m > .01 else y; y1 = near(y, way if not few else y0)
    walk = np.load(CLIPS / f"walks/saddle_up_{'l' if side < 0 else 'r'}{k}.npz")['W'].astype(float); climb = np.load(CLIPS / f"rider/dragon_climb{'' if side < 0 else '_right'}.npz")['W'].astype(float); sit = np.load(CLIPS / 'rider/dragon_lie.npz')['W'].astype(float); X = []
    for i in range(int(round((T + len(climb) / FPS + after) * FPS))):
        t = i / FPS; c = t - T; s = S[min(i, len(S) - 1)]
        if c < 0:
            e = float(w.run(t, 0, T, .22, .22)); G = np.eye(4); G[:3, 3] = a[0] + d[0] * e, 0, a[1] + d[1] * e
            if few: q = y0 + (y1 - y0) * float(w.run(t, 0, T + .1, .14, .14))
            else: q = y0 + (way - y0) * float(w.run(t, 0, min(.42, .65 * T), .15, .15)); q += (y1 - q) * float(w.run(t, T - .28, T + .16, .12, .12))
            G[:3, :3] = w.yaw(q)
        else: G = w.place(side, c); G[1, 3] += (s[1, 3] - w.HIGH) * float(w.run(c, *w.RISE, w.RAMP, w.RAMP))      # her breath
        J = climb[min(int(c * FPS), len(climb) - 1)] if c >= 0 else walk[i]; f = 0
        if 0 <= c < fade: f, o = 1 - c / fade, walk[min(i, len(walk) - 1)]
        if c >= (len(climb) - 1) / FPS: J = sit[(int(c * FPS) - len(climb) + 1) % (len(sit) - 1)]
        if f > 0: q = o + (J - o) * (1 - f) ** 1; u, _, v = np.linalg.svd(q[:, :3, :3]); q[:, :3, :3] = u @ v; J = q      # how the game goes over from clip to clip, near enough
        X.append(G @ J)
    return np.stack(X), T
