# SPDX-License-Identifier: MIT
"""The finish as a grey film with its three cameras: finfilm.py <folder with the clips> <out> film [body] | sheet [body] | stills <seconds,...> [body] [camera 1 2 3 or side near neck].

The cameras are a proposal for whoever makes the final cut. What glows and what smokes is a stand-in: a ball in her throat as big as the light there is strong, grey balls for the last breath."""
import os, subprocess, sys
from multiprocessing import Pool
from pathlib import Path
import numpy as np
sys.path.insert(0, str(Path(__file__).resolve().parent))
import finisher as p
f, V, m, END, FPS, Kt = p.f, p.V, p.m, p.END, p.FPS, p.Kt
CUTS = 2.74, 4.92
# second, eye (3), aim (3), field
CAMS = [[(0, -2.30, .92, 7.62, -.80, 1.03, 6.06, 31), (.62, -2.36, .90, 7.69, -.82, 1.03, 6.04, 31), (1.50, -3.70, .42, 9.14, -1.68, 1.14, 5.9, 44), (2.0, -3.92, .34, 9.40, -1.84, 1.20, 5.9, 45), (3.0, -3.80, .36, 9.22, -1.78, 1.26, 5.95, 45)],
        [(2.6, -2.72, .52, 3.20, -1.42, 1.66, 5.6, 54), (3.0, -2.72, .52, 3.22, -1.25, 1.98, 5.5, 56), (3.5, -2.72, .53, 3.20, -1.12, 2.34, 5.4, 64), (4.25, -2.68, .54, 3.26, -1.10, 2.42, 5.35, 64), (4.45, -2.68, .55, 3.28, -1.12, 2.04, 5.25, 61), (5.0, -2.68, .56, 3.28, -1.12, 2.08, 5.25, 61)],
        [(4.8, -7.6, 3.2, 11.0, -1.3, 1.25, 2.6, 55), (5.9, -7.7, 3.2, 10.8, -1.3, 1.2, 2.7, 54), (6.7, -7.8, 3.15, 10.2, -1.2, 1.1, 3.1, 52), (7.3, -7.6, 2.95, 9.0, -1.2, 1.0, 4.0, 52), (8.1, -6.9, 2.5, 7.7, -1.35, .92, 4.95, 54), (END, -6.5, 2.2, 7.2, -1.55, .86, 5.15, 55)]]
KNOCKS = (m['home'], .055, 10.), (m['breastFalls'], .020, 7.), (m['wingFalls'], .035, 7.)          # second, metres, how fast it dies down


def cams(t):
    t = np.asarray(t, float); c = np.zeros((len(t), 8)); g = np.arange(round(END * FPS) + 1) / FPS; i = np.minimum((t * FPS).round().astype(int), len(g) - 1); n = np.searchsorted(CUTS, t, 'right')
    for k in range(3): c[n == k, :7] = Kt(g, *CAMS[k], soft=6.)[i][n == k]
    for a, d, q in KNOCKS: u = np.maximum(t - a, 0); w = np.where(t >= a, d * np.exp(-q * u), 0); c[:, 1] -= w * np.cos(38 * u); c[:, 4] -= w * .6 * np.cos(38 * u); c[:, 0] += w * .5 * np.sin(31 * u); c[:, 7] += np.degrees(w) * .35 * np.sin(33 * u)
    return c


def sphere(k=10):
    a, b = np.meshgrid(np.linspace(0, np.pi, k), np.arange(2 * k) * np.pi / k, indexing='ij'); P = np.stack([np.sin(a) * np.cos(b), np.cos(a), np.sin(a) * np.sin(b)], 2).reshape(-1, 3); q = np.array([(i * 2 * k + j, i * 2 * k + (j + 1) % (2 * k), (i + 1) * 2 * k + (j + 1) % (2 * k), (i + 1) * 2 * k + j) for i in range(k - 1) for j in range(2 * k)]); return P, np.concatenate([q[:, [0, 1, 2]], q[:, [0, 2, 3]]])


def blobs(at, r, c): P, F = sphere(); b = np.zeros((len(at), 1, 3, 4)); b[:, 0, :, :3] = np.eye(3) * np.maximum(r, 1e-4)[:, None, None]; b[:, 0, :, 3] = np.where(r[:, None] > .002, at, V(0, -5, 0)); return P, np.zeros(len(P), int), None, F, c, b


def light(B, t):
    """The fire deep in her throat and the last smoke, as balls."""
    i = np.minimum((np.asarray(t) * FPS).round().astype(int), len(B) - 1); g = np.arange(len(B)) / FPS; s = Kt(g, (0, .35), (1.5, .55), (1.95, .8), (2.4, .4), (3.1, .45), (4.2, 1.25), (4.36, 1.35), (4.42, 1.9), (4.62, 1.5), (5.2, .8), (6.2, .35), (7.2, 0), (END, 0), soft=1.5); out = []
    for at, r in ((V(-1.06, .74, 5.90), .075), (V(-1.02, .70, 6.02), .05), (V(-1.10, .80, 5.78), .06)): out.append(blobs(p.carried(B, 'head', 0, at)[i], (r * s)[i], (2.4, .95, .15)))
    a, b = m['lastBreath']; mouth = f.spot(B, 'tongue_3')
    for k in range(34): t0 = a + (b - a) * k / 34; u = np.maximum(g - t0, 0); at = mouth[int(t0 * FPS)] + np.c_[-.10 * u - .12 * np.sin(k * 2.1) * u, .55 * u + .0 * u, .22 * u + .10 * np.cos(k * 1.7) * u]; r = np.where(g > t0, (.02 + .055 * np.sqrt(u)) * (1 + .4 * np.sin(k * 5.3)) * np.clip((3.0 - u) / 2., 0, 1), 0); out.append(blobs(at[i], r[i], (.42, .42, .43)))
    return out


def load(folder):
    X = np.load(f'{folder}/player.npz')['W'].astype(float); M = np.load(f'{folder}/spear.npz')['M'].astype(float); return p.seen(folder), X, M


BAR = 44 / 360
def pictures(folder, out, t, cam, body, size, **by): by.setdefault('sun', (-.60, .75, .30)); B, X, M = load(folder); i = np.minimum((np.asarray(t) * FPS).round().astype(int), len(B) - 1); f.draw(out, B[i], [f.player(X[i], body), p.item(M[i]), *light(B, t)], cam, size=size, **by)


def part(a): folder, out, t, body, size, k = a; pictures(folder, f'{out}-{k}', t, cams(t), body, size, fps=30, rays=2, jobs=2)


SHEET = .60, 1.40, 2.0, 2.62, 3.08, 4.20, 4.38, 4.62, 5.35, 6.18, 7.45, 8.55
if __name__ == '__main__':
    folder, out, what, *g = sys.argv[1:]
    if what == 'film':
        t = np.arange(round(END * 30)) / 30; body = int(g[0]) if g else 0; q = np.array_split(t, 6); jobs = [(folder, out, x, body, (640, 360), k) for k, x in enumerate(q)]
        with Pool(2) as pool: pool.map(part, jobs, 1)
        Path(f'{out}.txt').write_text(''.join(f"file '{os.path.abspath(out)}-{k}.mp4'\n" for k in range(len(q)))); bar = 44; y = f"min(1,min(t/.3,({END}-.02-t)/.4))"
        subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'concat', '-safe', '0', '-i', f'{out}.txt', '-f', 'lavfi', '-i', f'color=black:s=640x{bar}:r=30', '-f', 'lavfi', '-i', f'color=black:s=640x{bar}:r=30', '-filter_complex', f"[0][1]overlay=0:'-{bar}+{bar}*max(0,{y})':shortest=1[a];[a][2]overlay=0:'360-{bar}*max(0,{y})':shortest=1", '-c:v', 'libx264', '-crf', '18', '-pix_fmt', 'yuv420p', f'{out}.mp4'], check=True)
        for k in range(len(q)): os.unlink(f'{out}-{k}.mp4')
        os.unlink(f'{out}.txt')
    elif what == 'sheet': t = np.array(SHEET); pictures(folder, out, t, cams(t), int(g[0]) if g else 0, (640, 360), tile=3, rays=3)
    else: t = np.array([float(x) for x in g[0].split(',')]); pictures(folder, out, t, cams(t), int(g[1]) if len(g) > 1 else 0, (480, 270), tile=int(g[2]) if len(g) > 2 else 4)
