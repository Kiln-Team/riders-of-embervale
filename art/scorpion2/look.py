# SPDX-License-Identifier: MIT
"""look.py: the scorpion file in clay on one core, in the film's own pose, from any place.

  python3 look.py <scorpion.npz> <out.jpg> <view> [<view> ...] [--t 2.4] [--size 960 540] [--rays 3] [--cols 2] [--colour part|grey]

view: film | a name of VIEWS | x,y,z,atx,aty,atz,degrees (the animal's own axes in the pose, metres)."""
import argparse, os, subprocess, sys, tempfile, time
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__)); OUT = 'out/mounts/scorpion2'
SUN = (.45, .75, .55)
GREY = dict(clay=(.27, .26, .245), eye=(.03, .03, .03), skin=(.34, .30, .25), claw=(.13, .12, .11), shell=(.36, .32, .27), snag=(.20, .17, .14), tooth=(.30, .28, .26))


def poses():
    """The film's joints at every picture: ART's clip with the scene's own change (l4_sand.pose), kept in a file."""
    f = os.environ.get('BONES', f'{OUT}/work/film-bones.npz')
    return np.load(f)


def tool():
    exe = f'{OUT}/work/see'
    if not os.path.exists(exe) or os.path.getmtime(exe) < os.path.getmtime(f'{HERE}/see.cpp'):
        subprocess.run(['g++', '-O3', '-march=native', '-ffast-math', '-std=c++17', '-o', exe, f'{HERE}/see.cpp'], check=True)
    return exe


def bent(P, J, W, B):
    X = np.zeros_like(P, float)
    for k in range(J.shape[1]):
        M = B[J[:, k]]
        X += W[:, k:k + 1] * (np.einsum('nij,nj->ni', M[:, :, :3], P) + M[:, :, 3])
    return X


def gather(q, B, colour='part'):
    parts = [k[:-2] for k in q.files if k.endswith('.J')]
    P, F, C, S, n = [], [], [], [], 0
    for k in parts:
        p = q[k + '.P'].astype(float)
        w = q[k + '.W'].astype(float); w = w / np.maximum(w.sum(1, keepdims=True), 1e-9)
        P.append(p if B is None else bent(p, q[k + '.J'].astype(int), w, B)); F.append(q[k + '.F'].astype(int) + n); n += len(p)
        c = np.tile(GREY.get(k, GREY['clay']) if colour == 'part' or k == 'eye' else GREY['clay'], (len(p), 1))
        if k == 'clay' and 'clay.kind' in q.files and colour == 'part':
            c[q['clay.kind'] == 1] = GREY['skin']
        C.append(c); S.append(np.full(len(p), {'eye': 1., 'claw': .25}.get(k, .06)))
    return np.concatenate(P), np.concatenate(F), np.concatenate(C), np.concatenate(S)


def fine(q):
    """Where the horn has its fine relief: all hard plates, less on rubbed rims and high keels, none on fingers, sting, grains."""
    T, G, B = [], [], []
    for k in [k[:-2] for k in q.files if k.endswith('.J')]:
        n = len(q[k + '.P'])
        g = lambda a: q[f'{k}.{a}'] if f'{k}.{a}' in q.files else np.zeros(n)  # noqa: E731,B023
        G.append(np.stack([g(f'grain{i}') for i in range(3)], 1)), B.append(g('big'))
        T.append((1 - .85 * g('horny')) * (1 - .45 * g('rim')) * (1 - .7 * g('dot')) * (1 - .6 * g('scar')) if k == 'clay' else np.full(n, .5 if k == 'shell' else 0.))
    return np.concatenate(G), np.concatenate(T), np.concatenate(B)


def write(d, P, F, C, S, q=None):
    if q is not None:
        for n, x in zip('RTB', fine(q)):
            np.ascontiguousarray(x).astype('<f4').tofile(f'{d}/{n}')
    for n, x, t in (('P', P, '<f4'), ('F', F, '<i4'), ('C', C, '<f4'), ('S', S, '<f4')):
        np.ascontiguousarray(x).astype(t).tofile(f'{d}/{n}')


def draw(d, eye, at, deg, size, rays=3, sun=SUN, ground=True):
    f = f'{d}/x.ppm'
    subprocess.run(['nice', '-n', '19', 'taskset', '-c', os.environ.get('CORE', '13'), tool(), d, *map(str, size), str(rays), *map(str, sun), f, *(f'{v:.5f}' for v in (*eye, *at)), str(deg), '0', '0' if ground else '1'], check=True)
    return Image.open(f).convert('RGB')


VIEWS = dict(front=(.0, 1.5, 9.0, 0, 1.5, 0, 40), right=(-9.5, 1.6, .3, 0, 1.6, .3, 42), left=(9.5, 1.6, .3, 0, 1.6, .3, 42), back=(1.2, 3.2, -9., 0, 1.5, 0, 40), top=(.01, 11., .4, 0, 0, .4, 42), quarter=(-4.5, 2.6, 7.5, 0, 1.4, .4, 40))


def main():
    a = argparse.ArgumentParser(); a.add_argument('npz'); a.add_argument('out'); a.add_argument('views', nargs='+'); a.add_argument('--t', type=float, default=2.4); a.add_argument('--size', type=int, nargs=2, default=(960, 540)); a.add_argument('--rays', type=int, default=3); a.add_argument('--cols', type=int, default=2); a.add_argument('--colour', default='part'); a.add_argument('--rest', action='store_true'); a.add_argument('--sun', type=float, nargs=3, default=SUN)
    a = a.parse_args(); t0 = time.time()
    q, z = np.load(a.npz, allow_pickle=True), poses()
    i = int(round(a.t * 60)) + 21
    P, F, C, S = gather(q, None if a.rest else z['B'][min(i, len(z['B']) - 1)].astype(float), a.colour)
    names = [str(n) for n in z['names']]
    with tempfile.TemporaryDirectory(dir=f'{OUT}/work') as d:
        write(d, P, F, C, S, q); ims = []
        for v in a.views:
            if v == 'film':
                eye, at, deg = z['eye'][i], z['to'][i], float(z['deg'])
            elif '@' in v:          # joint@fraction:dx,dy,dz,degrees : looks at a place of the posed animal from a side
                j, r = v.split(':'); j, f = j.split('@'); k = names.index(j); r = [float(x) for x in r.split(',')]
                p = q['head'][k] * (1 - float(f)) + q['tip'][k] * float(f)
                at = p if a.rest else z['B'][i, k, :, :3] @ p + z['B'][i, k, :, 3]; eye, deg = at + np.array(r[:3]), r[3]
            else:
                r = VIEWS[v] if v in VIEWS else [float(x) for x in v.split(',')]; eye, at, deg = np.array(r[:3]), np.array(r[3:6]), r[6]
            ims.append(draw(d, eye, at, deg, a.size, a.rays, a.sun, not a.rest))
    w, h = a.size; S = Image.new('RGB', (a.cols * w, -(-len(ims) // a.cols) * h))
    for k, m in enumerate(ims):
        S.paste(m, (k % a.cols * w, k // a.cols * h))
    S.save(a.out, quality=90); print(a.out, len(F), 'triangles', round(time.time() - t0, 1), 's')


if __name__ == '__main__':
    main()
