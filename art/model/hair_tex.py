"""Paint the hair texture: python3 hair_tex.py <out dir>. Strands drawn one by one into strips; grey, so each livery's tint sets the colour.
Writes hair_albedo.png (RGB grey + alpha), hair_normal.png, hair_orm.png (R occlusion, G roughness, B metallic)."""
import sys

import numpy as np
try:
    from PIL import Image, ImageDraw, ImageFilter
except ImportError:                 # Blender's own Python only wants the table of strips (hair.py)
    Image = None

N = 1024; SS = 3
# u0, v0, u1, v1 of each strip; hair.py reads these too
STRIPS = {'A': (0, 0, .20, 1), 'B': (.20, 0, .40, 1), 'C': (.40, 0, .56, 1), 'D': (.56, 0, .68, 1),
          'E': (.68, 0, .84, .5), 'F': (.84, 0, 1, .5), 'core': (.68, .5, 1, 1)}


def strands(rng, box, count, clumps, wave, end, width, tones, spread=.94, root=0.):
    """Polylines for one strip: from the root line down, gathering into clumps, tips at different lengths."""
    x0, y0, x1, y1 = [c * N * SS for c in box]; w = x1 - x0; h = y1 - y0; out = []
    cc = np.sort(rng.uniform(.10, .90, clumps)); ph = rng.uniform(0, 6.28, clumps); ln = rng.uniform(end[0], end[1], clumps)
    order = rng.permutation(count)
    for k in order:
        r = (k + rng.uniform(0, 1)) / count; r = .5 + (r - .5) * spread
        c = int(np.argmin(np.abs(cc - r) + rng.normal(0, .05, clumps)))
        t = np.linspace(0, 1, 26); g = t ** 1.5
        L = np.clip(ln[c] * rng.uniform(.84, 1.03), .3, .985)
        x = r * (1 - .80 * g) + cc[c] * .80 * g + rng.normal(0, .010) * t
        x = x + wave * np.sin(ph[c] + t * 5.2) * t + .006 * np.sin(rng.uniform(0, 6.28) + t * 9) * t
        tone = rng.uniform(*tones); W = width * rng.uniform(.65, 1.35)
        out.append((x0 + np.clip(x, .02, .98) * w, y0 + (root * rng.uniform(0, 1) ** 1.3 * (1 - t) + t * L) * h, tone, W * SS))
    return out


def main(out):
    rng = np.random.default_rng(11); S = N * SS
    col = Image.new('L', (S, S), 0); al = Image.new('L', (S, S), 0); hi = Image.new('L', (S, S), 0)
    dc, da, dh = ImageDraw.Draw(col), ImageDraw.Draw(al), ImageDraw.Draw(hi)
    sets = [('A', 330, 7, .035, (.86, .98), 2.3), ('B', 300, 5, .05, (.80, .98), 2.3), ('C', 170, 5, .06, (.72, .98), 2.0), ('D', 60, 4, .07, (.70, .97), 1.7),
            ('E', 230, 9, .04, (.74, .97), 2.1), ('F', 190, 7, .06, (.66, .97), 2.0)]
    for name, count, clumps, wave, end, width in sets:
        L = strands(rng, STRIPS[name], count, clumps, wave, end, width, (.34, 1.0), root=.34 if name in 'EF' else .16 if name == 'D' else .02)
        L.sort(key=lambda q: q[2] + rng.uniform(-.35, .35))                 # lighter strands mostly on top
        for i, (x, y, tone, W) in enumerate(L):
            z = i / len(L); m = len(x)
            for a in range(m - 1):
                t = a / (m - 1); w = max(1.2, W * (1 - .72 * t ** 2)); seg = [(x[a], y[a]), (x[a + 1], y[a + 1])]
                v = tone * (.62 + .38 * min(1, t * 3.2)) * (.94 + .10 * t)
                dc.line(seg, fill=int(255 * v * .62), width=int(round(w))); dc.line(seg, fill=int(255 * v), width=max(1, int(round(w * .5))))
                da.line(seg, fill=255, width=int(round(w)))
                dh.line(seg, fill=int(40 + 130 * z), width=int(round(w))); dh.line(seg, fill=int(85 + 170 * z), width=max(1, int(round(w * .5))))
    # the core: closed hair, no gaps, repeats sideways
    x0, y0, x1, y1 = [int(c * S) for c in STRIPS['core']]
    dc.rectangle((x0, y0, x1, y1), fill=70); da.rectangle((x0, y0, x1, y1), fill=255); dh.rectangle((x0, y0, x1, y1), fill=30)
    for i in range(900):
        x = rng.uniform(x0, x1); t = np.linspace(0, 1, 14); X = x + 9 * SS * np.sin(rng.uniform(0, 6.28) + t * 4) * .5; Y = y0 + t * (y1 - y0); v = rng.uniform(.35, .85)
        p = [(float(np.clip(a, x0, x1 - 1)), float(b)) for a, b in zip(X, Y)]
        dc.line(p, fill=int(255 * v * .6), width=3 * SS // 2); dc.line(p, fill=int(255 * v), width=SS // 2 + 1); dh.line(p, fill=int(60 + 190 * i / 900), width=3 * SS // 2)
    f = lambda im: np.asarray(im.resize((N, N), Image.LANCZOS), float) / 255
    a = f(al); c = f(col); h = f(hi)
    # colour bleeds out under the transparent parts
    m = np.asarray(al.filter(ImageFilter.GaussianBlur(9 * SS)).resize((N, N)), float) / 255; q = np.asarray(col.filter(ImageFilter.GaussianBlur(9 * SS)).resize((N, N)), float) / 255
    fill = np.where(m > .01, q / np.maximum(m, .01), .5); c = np.where(a > .02, c / np.maximum(a, .02), fill); c = c * np.clip(a * 1.5, 0, 1) + fill * (1 - np.clip(a * 1.5, 0, 1))
    c = np.clip(c, 0, 1); alpha = np.clip(a * 1.35, 0, 1)
    b = 1 - (1 - c) ** 1.7                                              # light strands: a livery's tint can only darken, and an ivory mane has to stay ivory
    rgb = np.stack([b, b * .985, b * .96, alpha], -1)
    Image.fromarray((np.clip(rgb, 0, 1) * 255 + .5).astype(np.uint8), 'RGBA').save(f'{out}/hair_albedo.png', optimize=True)
    gy, gx = np.gradient(h); k = 2.6; n = np.stack([-gx * k, gy * k, np.ones_like(h)], -1); n = n * np.clip(a, 0, 1)[..., None] + np.array([0, 0, 1.0]) * (1 - np.clip(a, 0, 1))[..., None]
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    Image.fromarray(((n * .5 + .5) * 255 + .5).astype(np.uint8)).save(f'{out}/hair_normal.png', optimize=True)
    occ = np.clip(.55 + .45 * h * 1.6, 0, 1); ro = np.clip(.62 - .14 * c, .3, .9)
    # 512 is plenty for these
    orm = np.stack([occ, ro, 0 * ro], -1); Image.fromarray((orm * 255 + .5).astype(np.uint8)).resize((512, 512), Image.LANCZOS).save(f'{out}/hair_orm.png', optimize=True)


if __name__ == '__main__':
    main(sys.argv[1])
