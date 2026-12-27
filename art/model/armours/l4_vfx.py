"""Shroudgrown's effect pictures: a bank of fog seen from above, a puff of it, one falling thread, the small lantern caps that come up in its hoofprints and a soft round glow. Called by the painter; `out` is the beginning of the files' names; they belong into vfx/legend-l4/."""
import numpy as np
from PIL import Image

from paintlib import fractal, noise, ss


def save(rgb, a, path):
    Image.fromarray((np.clip(np.concatenate([rgb, a[..., None]], -1), 0, 1) * 255 + .5).astype('u1'), 'RGBA').save(path, optimize=True)


def make(out):
    N = 512; y, x = (np.mgrid[0:N, 0:N].astype('f4') + .5) / N * 2 - 1; r, a = np.hypot(x, y), np.arctan2(y, x)
    # the bank: arms that turn in slowly, open in places, nothing left at the edge
    m, n = fractal((N, N), 150, 3), fractal((N, N), 60, 4); arm = .5 + .5 * np.sin(3 * a + 5.5 * r + 1.1 * m) * ss(.02, .38, r); den = ss(1.02, .10, r + .10 * m) * (.42 + .58 * ss(.15, .85, arm + .22 * n)); den = np.clip(den * (1 + .22 * n), 0, 1) * ss(1., .82, r); tone = np.clip(.78 + .16 * arm + .07 * n, 0, 1); save(np.stack([tone * .93, tone * .985, tone], -1), den * .85, f'{out}bank.png')
    # the thread: wide at the top, thin and torn below
    N = 256; y, x = (np.mgrid[0:N, 0:N].astype('f4') + .5) / N; m, n = noise((N, N), 90, 7), noise((N, N), 26, 8, (4, 1)); w = .30 * (1 - .62 * y); c = .5 + .09 * np.sin(y * 5 + .6) + .035 * m * y; d = np.abs(x - c) / w; den = ss(1., .05, d + .16 * n * y) * ss(0, .22, y) * ss(1., .35, y + .10 * n); tone = np.clip(.86 + .08 * n, 0, 1); save(np.stack([tone * .93, tone * .985, tone], -1), np.clip(den, 0, 1) * .8, f'{out}thread.png')
    # the puff: a few round billows, lighter above, with a soft edge everywhere
    N = 256; y, x = (np.mgrid[0:N, 0:N].astype('f4') + .5) / N * 2 - 1; g = np.random.default_rng(5); m, n = fractal((N, N), 80, 11), noise((N, N), 24, 12); den = np.zeros((N, N), 'f4'); top = np.zeros((N, N), 'f4')
    for i in range(11):
        a, q, w = g.uniform(0, 6.28), g.uniform(.05, .46), g.uniform(.26, .44); u, v = x - q * np.cos(a), y - q * np.sin(a) * .8; k = np.clip(1 - (np.hypot(u, v) / w + .10 * m) ** 2, 0, 1); den = 1 - (1 - den) * (1 - .55 * k ** 1.2); top = np.maximum(top, k * (.55 - .45 * v / w))
    den = den * ss(1., .45, np.hypot(x, y) + .05 * n) * (.88 + .12 * n); tone = np.clip(.70 + .30 * top, 0, 1); save(np.stack([tone * .93, tone * .985, tone], -1), np.clip(den, 0, 1) * .85, f'{out}puff.png')
    # the caps: three of them on thin stems, light under the bells; their feet stand on the lower edge
    y, x = (np.mgrid[0:N, 0:N].astype('f4') + .5) / N; rgb = np.zeros((N, N, 3), 'f4'); al = np.zeros((N, N), 'f4')
    for cx, top, r, lean in ((.50, .20, .165, .02), (.24, .46, .115, -.05), (.76, .52, .100, .05)):
        t = np.clip((y - top) / (1 - top), 0, 1); mid = cx - lean * (1 - t) + lean * .6; stem = ss(.016, .008, np.abs(x - mid)) * (y > top + r * .5); d = np.hypot((x - cx + lean * .4) / r, (y - top - r * .62) / (r * .95)); low = top + r * (.62 + .10 * np.cos((x - cx) / r * 14)); bell = ss(1.02, .96, d) * ss(low + .012, low - .004, y); under = np.exp(-((x - cx + lean * .4) / (r * .85)) ** 4) * ss(low - .03, low + .004, y) * np.exp(-np.clip(y - low, 0, 1) / (r * .55)); rib = .5 + .5 * np.cos((x - cx + lean * .4) / r * 16)
        for a, col in ((np.clip(under, 0, 1) * .75, np.array([.20, .72, .95])), (stem, np.array([.62, .84, .88])), (bell, None)):
            c = (np.array([.24, .52, .60]) * (.75 + .25 * rib[..., None]) + np.array([.55, .42, .36]) * (ss(.55, 1., d) * .8)[..., None]) if col is None else col; rgb = rgb * (1 - a[..., None]) + c * a[..., None]; al = 1 - (1 - al) * (1 - a)
    save(rgb / np.maximum(al, 1e-3)[..., None], al * ss(0, .02, x) * ss(1, .98, x) * ss(0, .02, y), f'{out}caps.png')
    # the glow: a soft round light. A particle without a picture is drawn as a hard square
    N = 128; y, x = (np.mgrid[0:N, 0:N].astype('f4') + .5) / N * 2 - 1; r = np.hypot(x, y); save(np.ones((N, N, 3), 'f4'), (.75 * np.exp(-(r / .36) ** 2) + .25 * np.exp(-(r / .13) ** 2)) * ss(1., .70, r), f'{out}glow.png')
