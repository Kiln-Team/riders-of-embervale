# SPDX-License-Identifier: MIT
"""How true the cooked clips are: gamecheck.py <kiln's tools> <mod folder>. Reads the cook's report (errors, sizes, poses stacked), then plays every cooked clip as the game's format has it and compares the places of fingertips, nose and tail tip with the clip file, picture by picture."""
import json, sys
from pathlib import Path
import numpy as np
T, MOD = Path(sys.argv[1]).resolve(), Path(sys.argv[2]).resolve(); [sys.path.insert(0, str(T / d)) for d in ('kfc', 'animcook', 'modelcook')]
from anicook import skeleton
from anicook.gltfdoc import Doc
from anicook import clips as C
from kfc import anim
R = json.loads(next((MOD / 'assets/cooked').glob('cook-report*animcook.json')).read_text()); S = R['steps']; assert R['ok'], R['manifest']
c = [x for s in S if s['op'] == 'clips' for x in s['clips']]; print('RECIPE ok,', len(c), 'clips,', round(sum(x['bytes'] for x in c) / 1e6, 1), 'MB cooked, worst joint', max((x['errors']['rotationDeg'], x['name']) for x in c), 'degrees,', max((round(x['errors']['position'] * 1000, 2), x['name']) for x in c), 'mm; not ok:', [x['name'] for x in c if not x['ok']], '; warnings:', sorted({w for x in c for w in x['warnings']}))
for s in S:
    if s['op'] == 'graph': print('GRAPH', s['name'], {k: v for k, v in s.items() if k in ('bytes', 'nodes', 'ok', 'warnings', 'poses', 'inputs', 'flightRoles')})
    if s['op'] == 'skeleton': print('SKELETON', s)
sk = skeleton.from_gltf(Doc(MOD / 'models/dragon.glb')); par = [-1 if p == 0xFFFF else p for p in sk.parents]; doc = Doc(MOD / 'models/dragon-clips.glb'); ends = [sk.names.index(n) for n in ('wing_finger1_4_L', 'wing_finger1_4_R', 'head', 'tail_016')]; recipe = json.loads((MOD / 'assets/cook.json').read_text()); J = {k: v for s in recipe['steps'] if s['op'] == 'clips' for k, v in s['clips'].items()}; ORDER = [doc.by_name[n] for n in sk.names]     # Kiln sorts the joints its own way


def turns(q): x, y, z, w = np.moveaxis(q / np.linalg.norm(q, axis=-1, keepdims=True), -1, 0); return np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w), 2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w), 2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)], -1).reshape(*q.shape[:-1], 3, 3)


def places(f):
    L = turns(np.array([x[0] for x in f], float)); t = np.array([x[1] for x in f], float); W, P = np.empty_like(L), np.empty_like(t)
    for j, p in enumerate(par): W[:, j], P[:, j] = (L[:, j], t[:, j]) if p < 0 else (W[:, p] @ L[:, j], P[:, p] + (W[:, p] @ t[:, j, :, None])[..., 0])
    return P[:, ends]


def one(name):
    """How far the ends are from where the clip file has them, at 60 pictures a second. Where the movement itself (work/clips) lies there, against that: then the pictures the file leaves out count too."""
    want, n = C.sample_animation(doc, J[name]['animation'], sk); c = anim.parse((MOD / f'assets/cooked/clip_{name}.bin').read_bytes()); f = [anim.sample_frame(c, min(i, n) - (1e-3 if i == n else 0), sk.default_pose()) for i in range(n + 1)]
    W, G = places(want), places(f); a = J[name]['animation']; z = np.load(f'work/clips/{a}.npz') if Path(f'work/clips/{a}.npz').exists() else None; W = W if z is None else places([(q[ORDER] * (1, -1, -1, 1), x[ORDER] * (-1, 1, 1)) for q, x in zip(z['Q'][:n + 1], z['X'][:n + 1])]); file = np.linalg.norm(W - places(want), axis=-1).max() * 1000; e = np.linalg.norm(W - G, axis=-1) * 1000; step = lambda P: np.linalg.norm(np.diff(P, 3, axis=0), axis=-1).max(0) * 1000; return name, e.max(0), n + 1, step(W), step(G), file


if __name__ == '__main__':
    from multiprocessing import get_context
    with get_context('fork').Pool(5) as p: rows = p.map(one, sys.argv[3:] or sorted(J), chunksize=1); E = np.array([r[1] for r in rows]); print('CHECK', len(rows), 'clips; furthest any fingertip, nose, tail tip strays, mm:', E.max(0).round(1)); [print(f'{r[0]:34s} {r[2]:4d} pictures, off mm {r[1].round(1)}, the file alone {r[5]:.1f}, jerk before {r[3].round(2)} after {r[4].round(2)}') for r in sorted(rows, key=lambda r: -r[1].max())[:8]]
