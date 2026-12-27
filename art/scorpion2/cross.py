# SPDX-License-Identifier: MIT
"""cross.py: what passes through what, in the film's own pictures (0 to 150), one core.

  python3 cross.py <scorpion.npz> [first last step]"""
import os, subprocess, sys, tempfile
import numpy as np
from look import OUT, HERE, poses

q, z = np.load(sys.argv[1], allow_pickle=True), poses()
a, b, s = (int(x) for x in (sys.argv[2:5] or (21, 170, 3)))
names = [str(n) for n in z['names']]


def group(n):
    if n[:3] in ('leg',):
        return n[:4] + n[-2:]
    if n.startswith(('claw', 'jaw')):
        return n
    if n in ('tail_001',) or n.startswith(('spine', 'pelvis', 'root', 'seat', 'head')):
        return 'body'
    return n


G = list(dict.fromkeys(group(n) for n in names))
of = np.array([G.index(group(n)) for n in names])
ok = np.eye(len(G), dtype='i4')
chain = [('body', 'tail_002'), *[(f'tail_00{i}', f'tail_00{i + 1}') for i in range(2, 6)], ('tail_006', 'sting'), *[('body', f'jaw_{s_}') for s_ in 'LR'], *[p for s_ in 'LR' for p in (('body', f'claw_1_{s_}'), (f'claw_1_{s_}', f'claw_2_{s_}'), (f'claw_2_{s_}', f'claw_3_{s_}'), (f'claw_3_{s_}', f'claw_finger_{s_}'))], *[('body', f'leg{i}_{s_}') for i in (1, 2, 3, 4) for s_ in 'LR']]
for x, y in chain:
    ok[G.index(x), G.index(y)] = ok[G.index(y), G.index(x)] = 1
P, F, J, W, n = [], [], [], [], 0
for k in ('clay', 'claw', 'eye', 'shell', 'tooth'):
    if k + '.P' not in q.files:
        continue
    P.append(q[k + '.P']), F.append(q[k + '.F'] + n), J.append(q[k + '.J']), W.append(q[k + '.W'])
    n += len(P[-1])
P, F, J, W = (np.concatenate(x) for x in (P, F, J, W))
J4, W4 = np.zeros((len(P), 4), 'i4'), np.zeros((len(P), 4), 'f4')
J4[:, :J.shape[1]], W4[:, :W.shape[1]] = J, W
g = of[np.take_along_axis(J4, W4.argmax(1)[:, None], 1)[:, 0]]
exe = f'{OUT}/work/cross'
if not os.path.exists(exe) or os.path.getmtime(exe) < os.path.getmtime(f'{HERE}/cross.cpp'):
    subprocess.run(['g++', '-O3', '-march=native', '-ffast-math', '-std=c++17', '-o', exe, f'{HERE}/cross.cpp'], check=True)
with tempfile.TemporaryDirectory(dir=f'{OUT}/work') as d:
    for nm, x, t in (('P0', P, '<f4'), ('F', F, '<i4'), ('J', J4, '<i4'), ('W', W4, '<f4'), ('G', g, '<i4'), ('A', ok, '<i4'), ('B', z['B'][a:b + 1:s], '<f4')):
        np.ascontiguousarray(x).astype(t).tofile(f'{d}/{nm}')
    r = subprocess.run(['nice', '-n', '19', 'taskset', '-c', os.environ.get('CORE', '13'), exe, d, str(len(G)), str(len(names))], check=True, capture_output=True, text=True).stdout
hit = {}
for l in r.splitlines():
    t, x, y, c, *p = l.split()
    hit.setdefault((G[int(x)], G[int(y)]), []).append((a + int(t) * s, int(c), *map(float, p)))
for k, v in sorted(hit.items(), key=lambda kv: -max(e[1] for e in kv[1])):
    w = max(v, key=lambda e: e[1])
    if '-v' in sys.argv:
        print('   ', *(f'{e[0]}:{e[1]}@y{e[3]:.2f}/{e[5] * 100:.0f}cm' for e in v))
    print(f'{k[0]:>14} x {k[1]:<14} in {len(v):3} pictures ({v[0][0]}..{v[-1][0]}); worst {w[0]}: {w[1]} edges at ({w[2]:.2f} {w[3]:.2f} {w[4]:.2f}), up to {max(e[5] for e in v) * 100:.1f} cm')
print('nothing passes through anything else' if not hit else f'{len(hit)} pairs')
