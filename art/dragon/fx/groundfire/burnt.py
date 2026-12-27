"""burnt.py OUT.png [look.jpg]: the sheet of what lies on burnt ground (vfx/burnt.png), made from noise alone. 2048 x 2048, four by four pictures of 512.
Rows from the top: burnt earth (soft at its edge, it fills up between the marks the game paints and gives their flat black a ground), singed and yellowed ground (its top is the side away from the fire: there it runs out in patches), ash, bare soil with bits of coal.
Nothing in it is a ray: every edge is a noise of the place, never of the direction. The colours are those of things in the light of day; the block says "lit"."""
import sys, numpy as np
from PIL import Image, ImageDraw
N, K = 512, 2                                                   # one picture; it is made twice as large and then made smaller
M = N * K; rng = np.random.default_rng(1225)
def smooth(a, b, x): x = np.clip((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x)
def noise(cells):
    g = rng.random((cells + 3, cells + 3)).astype(np.float32); x = np.arange(M, dtype=np.float32) / M * cells; i = x.astype(int); f = x - i; w = f * f * f * (f * (f * 6 - 15) + 10)
    rows = g[i] * (1 - w)[:, None] + g[i + 1] * w[:, None]; return rows[:, i] * (1 - w)[None] + rows[:, i + 1] * w[None]
def fbm(cells, octaves, gain=.55):
    s, a = 0, 1.
    for k in range(octaves): s = s + a * noise(cells * 2 ** k); a *= gain
    return np.clip((s - s.mean()) / (s.std() * 5) + .5, 0, 1)
def bits(many, least, most, share, wide=2):
    """Stalks and crumbs, a few millimetres to some centimetres: -1 dark, 1 pale, 0 nothing."""
    S = Image.new('L', (M, M), 128); w = ImageDraw.Draw(S); at, turn, long_, tone = rng.random((many, 2)) * M, rng.random(many) * np.pi, least + rng.random(many) ** 2 * (most - least), rng.random(many)
    for (a, b), t, l, k in zip(at, turn, long_, tone): w.line((a, b, a + l * np.cos(t), b + l * np.sin(t)), fill=int(10 + 70 * rng.random()) if k < share else int(170 + 75 * rng.random()), width=wide)
    return np.asarray(S, np.float32) / 128 - 1
c = lambda *v: np.array(v, np.float32) / 255
between = lambda a, b, t: a + (b - a) * np.clip(t, 0, 1)[..., None]
y, x = (np.mgrid[:M, :M].astype(np.float32) + .5) / M * 2 - 1      # y -1: the picture's top
def body(rough=.34):
    """1 in the middle, 0 before the border; how it gets there is uneven."""
    d = np.hypot(x + .30 * (fbm(3, 2) - .5), y + .30 * (fbm(3, 2) - .5)) + rough * (fbm(5, 4) - .5)
    return smooth(.90, .28, d) * smooth(.985, .86, np.maximum(abs(x), abs(y)))
frame = smooth(.97, .84, np.maximum(abs(x), abs(y)))            # nothing of a picture may reach its border
def soot():
    """Burnt earth as one stands on it: coal, paler dust in its hollows, small cracks, stalks."""
    b, f, dust, clump = body(), fbm(40, 5, .72), fbm(13, 5, .62), fbm(24, 4, .6); crack = 1 - smooth(.0, .035, np.abs(fbm(16, 3) - .5)); earth = smooth(.60, .74, fbm(9, 5, .62))
    colour = between(between(c(17, 16, 15), c(44, 40, 36), f), c(74, 70, 65), smooth(.52, .86, dust) * (.35 + .65 * f)); colour = between(colour, between(c(36, 29, 23), c(62, 51, 41), f), earth * .75)
    return colour * (1 - .45 * crack * smooth(.35, .6, clump))[..., None] * (1 + .75 * bits(5200, 5, 40, .55))[..., None], smooth(.10, .60, b + .24 * (fbm(14, 3) - .5)) * .96
def singed():
    b, f, clump, s = body(.42), fbm(44, 4, .7), fbm(9, 4, .6), bits(9000, 8, 46, .38); away = smooth(.55, -.75, y + .5 * (fbm(5, 3) - .5))
    colour = between(between(c(44, 34, 25), c(84, 67, 47), f), between(c(98, 84, 54), c(142, 126, 88), f), away * .75 + .5 * (fbm(12, 3) - .5))
    there = b * (1.14 - .60 * away) + (.80 + .45 * away) * (clump - .5) + .40 * (fbm(30, 3) - .5)                  # the farther from the fire, the fewer and smaller the patches
    return colour * (1 + .55 * s)[..., None], np.clip(smooth(.40, .56, there) * (.86 - .22 * away) + (np.abs(s) > .3) * smooth(.24, .40, there) * .75, 0, 1)
def ash():
    b, f, clump = body(.5), fbm(60, 4, .75), fbm(12, 4, .66); there = b + 1.5 * (clump - .54) + .45 * (fbm(34, 3) - .5)
    return between(c(58, 56, 53), c(124, 121, 115), .20 + .9 * (f - .5) + .7 * (fbm(7, 3) - .4) + .35 * smooth(.45, .95, there)) * (1 + .42 * bits(3000, 4, 26, .8))[..., None], smooth(.36, .92, there) * (.30 + .52 * smooth(.32, .66, f))
def soil():
    b, f = body(.46), fbm(36, 5, .7); there = b + .85 * (fbm(8, 4, .6) - .5) + .25 * (fbm(28, 3) - .5)
    return between(c(37, 30, 24), c(76, 62, 49), f) * (1 + .6 * bits(4200, 6, 40, .74, 3))[..., None], smooth(.40, .62, there) * .92
def main(out, look=None):
    sheet = np.zeros((4 * N, 4 * N, 4), np.uint8)
    for row, make in enumerate((soot, singed, ash, soil)):
        for k in range(4):
            colour, cover = make(); cover = cover * frame; light = np.clip(colour, 0, 1) ** 2.2; q = lambda v: v.reshape(N, K, N, K, -1).mean((1, 3)); a = q(cover[..., None]); full = q(light * (cover[..., None] + .02)) / (a + .02)
            cell = np.concatenate([np.clip(full, 0, 1) ** (1 / 2.2), a], -1); sheet[row * N:(row + 1) * N, k * N:(k + 1) * N] = (cell * 255).round().astype(np.uint8)
            print(('soot', 'singed', 'ash', 'soil')[row], k, 'covers', round(float(a.mean()), 3), 'at the border', round(float(max(a[0].max(), a[-1].max(), a[:, 0].max(), a[:, -1].max())), 3))
    Image.fromarray(sheet).save(out, optimize=True)
    if look:
        s = sheet.astype(np.float32); green = np.array([88, 112, 52], np.float32); green = green * (.8 + .4 * rng.random((4 * N, 4 * N, 1))); a = s[..., 3:] / 255; Image.fromarray((s[..., :3] * a + green * (1 - a)).astype(np.uint8)).resize((1024, 1024), Image.LANCZOS).save(look, quality=88)
if __name__ == '__main__': main(*sys.argv[1:])
