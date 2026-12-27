# jets.py <folder with clips> <dragon-flight.json> [write]: where her fire leaves her mouth in the clips that have a `jet` row, new against the table; `write` puts it in, and `meets`
import json, os, sys
import numpy as np
sys.path.insert(0, os.environ['ART']); W, p = sys.argv[1:3]
import clips, mouth
A = np.asarray; T = json.load(open(p)); rad = np.radians
for n, e in {**T['links'], **T['states']}.items():
    if 'jet' not in e: continue
    J0 = A(e['jet'], float); s = mouth.shown(W, n, J0[:, 0]); J = np.round(s[:, :6], 2)
    if n not in clips.SPITS: J[:, 4] = np.round(np.unwrap(J[:, 4], period=360), 2)
    d = np.abs(J - J0); d[:, 4] = np.minimum(d[:, 4] % 360, 360 - d[:, 4] % 360); m = np.linalg.norm(d[:, 1:4], axis=1); say = f'{n}: mouth {m.max():.2f} m off at {J0[m.argmax(), 0]:.2f} s (up {(J - J0)[m.argmax(), 2]:+.2f}), way {d[:, 4].max():.1f} {d[:, 5].max():.1f} degrees'
    if 'meets' in e: M = [[x[0], *np.round((x[7] * np.sin(rad(x[8])), x[7] * np.cos(rad(x[8]))), 2).tolist()] for x in s]; say += f", meets the ground {np.linalg.norm(A(M)[:, 1:] - A(e['meets'])[:, 1:], axis=1).max():.2f} m off"; e['meets'] = M
    e['jet'] = J.tolist(); print(say)
if sys.argv[3:] == ['write']: clips.tell(T, p); print('written')
