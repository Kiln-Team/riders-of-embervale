"""coals.py : vfx/coals.png, what glows on under the flames: burst black earth with fire in its cracks, coals and glowing stalks, four different ones (2 x 2). Light on black, drawn additively and flat on the ground."""
import sys, numpy as np
from pathlib import Path
from PIL import Image, ImageFilter
N = 512; ROOT = Path(__file__).resolve().parents[4]
def noise(rnd, n, cells, octaves=5):
    out, amp, tot = np.zeros((n, n), np.float32), 1., 0.
    for o in range(octaves):
        k = cells * 2 ** o
        if k > n // 2: break
        g = rnd.random((k + 3, k + 3)).astype(np.float32); out += amp * np.asarray(Image.fromarray(g).resize((int(n * (k + 3) / k),) * 2, Image.BICUBIC))[:n, :n]; tot += amp; amp *= .55
    return out / tot
def cracks(rnd, n, count):
    """how near a point is to the edge between two of the clods, in clods"""
    p = rnd.random((count, 2)) * 1.3 - .15; y, x = np.mgrid[:n, :n].astype(np.float32) / n; wx, wy = (noise(rnd, n, 7) - .5) * .13, (noise(rnd, n, 7) - .5) * .13; x, y = x + wx, y + wy; a = np.full((n, n), 9., np.float32); b = a.copy()
    for q in p: d = np.hypot(x - q[0], y - q[1]); b = np.where(d < a, a, np.minimum(b, d)); a = np.minimum(a, d)
    return (b - a) * np.sqrt(count)
def one(seed):
    rnd = np.random.default_rng(seed); y, x = np.mgrid[:N, :N] / N * 2 - 1; far = np.hypot(x, y) + (noise(rnd, N, 5) - .5) * .75; inside = np.clip((.80 - far) / .42, 0, 1)
    big, small = cracks(rnd, N, 46), cracks(rnd, N, 260); live = np.clip((noise(rnd, N, 4) - .43) * 5.5, 0, 1); fine = noise(rnd, N, 40, 3)
    g = np.exp(-(big / .050) ** 2) * (.35 + .65 * live) + .55 * np.exp(-(small / .070) ** 2) * live + .13 * np.exp(-(big / .26) ** 2) * live + .5 * np.clip((fine - .63) * 7, 0, 1) * live
    for _ in range(26):         # stalks that glow
        cx, cy, a, l = rnd.random() * N, rnd.random() * N, rnd.random() * 6.3, rnd.uniform(10, 34); t = np.linspace(-1, 1, 60); bend = rnd.uniform(-5, 5); xs, ys = cx + np.cos(a) * l * t - np.sin(a) * bend * t * t, cy + np.sin(a) * l * t + np.cos(a) * bend * t * t; ok = (xs > 1) & (ys > 1) & (xs < N - 2) & (ys < N - 2); g[ys[ok].astype(int), xs[ok].astype(int)] += rnd.uniform(.4, 1.0) * (1 - np.abs(t[ok]))
    g = np.clip(g * inside, 0, 1.2); return g
def main():
    S = np.zeros((2 * N, 2 * N, 4), np.uint8)
    for k in range(4):
        g = one(31 + k); soft = np.asarray(Image.fromarray((np.clip(g, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(5))) / 255.; h = np.clip(g + .22 * soft, 0, 1); c = np.dstack([np.interp(h, [0, .2, .5, 1], v) for v in ([0, .30, 1., 1.], [0, .022, .24, .74], [0, .001, .012, .28])]); v = np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - .055); y, x = divmod(k, 2); S[y * N:(y + 1) * N, x * N:(x + 1) * N] = np.dstack([v * 255 + .5, np.clip(h * 1.6, 0, 1) * 255]).astype(np.uint8)
    S[S[..., 3] == 0] = 0; Image.fromarray(S, 'RGBA').save(ROOT / 'vfx/coals.png', optimize=True); print(S.shape, (ROOT / 'vfx/coals.png').stat().st_size)
    if len(sys.argv) > 1: a = S[..., 3:4] / 255.; Image.fromarray((S[..., :3] * a).astype(np.uint8)).save(sys.argv[1])
main()
