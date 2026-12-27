# SPDX-License-Identifier: MIT
"""look.py: the crocodile's file in clay on one core.  look.py <croc.npz> <out.jpg> <view> ... [--t 2.2 | --rest] [--size W H] [--rays N] [--cols N] [--colour part|grey] [--water]"""
import argparse, os, sys, tempfile, time
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); sys.path.insert(1, HERE + '/../scorpion2')
import importlib.util
_s = importlib.util.spec_from_file_location('look2', HERE + '/../scorpion2/look.py'); L = importlib.util.module_from_spec(_s); _s.loader.exec_module(L)
OUT = 'out/mounts/croc2'; L.OUT = OUT; L.HERE = HERE
GREY = dict(clay=(.27, .26, .245), eye=(.05, .05, .045), lid=(.27, .26, .245), rim=(.33, .27, .25), claw=(.13, .12, .11), tooth=(.52, .49, .43), snag=(.24, .20, .16))
VIEWS = dict(side=(-3.9, .95, 2.62, 0, .86, 2.62, 26), front=(-.25, 1.3, 6.2, 0, .90, 2.4, 14), quarter=(-2.0, 1.5, 4.6, .02, .86, 2.62, 29), top=(-.01, 4.6, 2.5, 0, .9, 2.45, 26), whole=(-8.5, 2.4, 1.2, 0, .55, -.55, 38), eye=(-1.0, 1.16, 2.62, -.18, 1.04, 2.31, 24), scene=(-1.72, 1.16, 4.75, -.02, .92, 2.4, 21), back=(-2.6, 2.3, 2.9, 0, 1.0, .75, 38), nape=(-1.3, 1.9, 2.4, 0, 1.0, 1.45, 34))


def main_(argv=None):
    a = argparse.ArgumentParser(); a.add_argument('npz'); a.add_argument('out'); a.add_argument('views', nargs='+', type=lambda v: v.lstrip('=')); a.add_argument('--t', type=float, default=2.2); a.add_argument('--size', type=int, nargs=2, default=(960, 540)); a.add_argument('--rays', type=int, default=2); a.add_argument('--cols', type=int, default=2); a.add_argument('--colour', default='part'); a.add_argument('--rest', action='store_true'); a.add_argument('--sun', type=float, nargs=3, default=(-.55, .75, .35)); a.add_argument('--only', default='')
    a = a.parse_args(argv); t0 = time.time(); q = np.load(a.npz, allow_pickle=True); i = int(round(a.t * 60)) + 21
    B = None if a.rest or 'bones' not in q.files else q['bones'][i].astype(float)
    P, F, C, S, n = [], [], [], [], 0
    for k in [k[:-2] for k in q.files if k.endswith('.F') and k != 'stones.F' and (not a.only or k[:-2] in a.only.split(','))]:
        p = q[k + '.P'].astype(float)
        if B is not None:
            w = q[k + '.W'].astype(float); p = L.bent(p, q[k + '.J'].astype(int), w / np.maximum(w.sum(1, keepdims=True), 1e-9), B)
        P.append(p); F.append(q[k + '.F'].astype(int) + n); n += len(p); C.append(np.tile(GREY.get(k, GREY['clay']) if a.colour == 'part' or k == 'eye' else GREY['clay'], (len(p), 1)))
        if k == 'snag' and 'snag.weed' in q.files and a.colour == 'part':
            C[-1][q['snag.weed'] > .5] = (.16, .21, .10)
        if k == 'claw' and 'claw.tooth' in q.files:
            C[-1][q['claw.tooth'] > .5] = GREY['tooth']
        S.append(np.full(len(p), {'eye': 1., 'tooth': .3, 'rim': .5}.get(k, .10)))
    P, F, C, S = map(np.concatenate, (P, F, C, S)); ims = []
    with tempfile.TemporaryDirectory(dir=f'{OUT}/work') as d:
        L.write(d, P, F, C, S)
        for v in a.views:
            if v.startswith('eyes'):          # straight at the nearer eye, from the film's side
                n = [str(x) for x in q['names']].index('head'); E = B[n, :, :3] @ np.array([-.176, 1.058, 2.291]) + B[n, :, 3]
                ims.append(L.draw(d, E + np.array([-1.0, .12, .9]), E, float(v[4:]), a.size, a.rays, a.sun, False)); continue
            if v.startswith('film'):          # l2's own camera at the end: 53 mm, 3.9 m from the nearer eye, 35 degrees off the nose, 15 cm over the water
                n = [str(x) for x in q['names']].index('head'); E = B[n, :, :3] @ np.array([-.176, 1.058, 2.291]) + B[n, :, 3]; g = np.radians(35)
                far, deg = (3.9, 37.5) if v == 'film' else (3.9, float(v[4:])); c = E + far * np.array([-np.sin(g), 0, np.cos(g)]); c[1] = .155
                to = E + np.array([.12, 0, .28]); to[1] = .06; ims.append(L.draw(d, c, to, deg, a.size, a.rays, a.sun, True)); continue
            r = VIEWS[v] if v in VIEWS else [float(x) for x in v.split(',')]
            ims.append(L.draw(d, np.array(r[:3]), np.array(r[3:6]), r[6], a.size, a.rays, a.sun, not a.rest))
    w, h = a.size; X = Image.new('RGB', (a.cols * w, -(-len(ims) // a.cols) * h))
    for k, m in enumerate(ims):
        X.paste(m, (k % a.cols * w, k // a.cols * h))
    X.save(a.out, quality=90); print(a.out, len(F), 'triangles', round(time.time() - t0, 1), 's')


if __name__ == '__main__':
    main_()
