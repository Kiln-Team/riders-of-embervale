"""red_dome.py FOLDER : the burning sky of the last act (blocks/dragon.vfx.json, "dragon-red-sky"), painted once and cut into tiles.
The sky is strewn with some 300 of the clouds of red_cloud.py, in several layers, before a red vapour that is brightest along the horizon; where the meteors come from they stand aside round a glowing hole.
Then it is cut into tiles, each as one sees it when one looks straight at it, so that a tile hung in its place shows exactly this sky. THE GAME DOES NOT SORT see-through pieces: it averages all that lie over a pixel, and lays
those that are large on the screen over the small ones. So every direction belongs to ONE tile (shut(): the one in whose middle it lies most) and nothing hangs behind them; where two meet both show the same picture. And a
tile is so small, 10.6 degrees, that the game never counts it as large, wherever it stands on the screen: the ball round it stays under a quarter of the picture's width.
Half the sky is painted, the other half is the same turned round, which nobody sees at once; only the tiles round the hole are there twice, with it and without. shaders/finale.hlsl knows the same rows.
THE COLOURS are painted as they shall look, and written() makes of them what the game needs: the colours over the whole picture (RedSky.Dusk) and the fog lift the dark ones, so the picture has more contrast than the sky has.
Our own picture, made of nothing but numbers. 4096 x 2048, nineteen by ten tiles (their sides fall between the pixels, each is painted as it lies); the last two are the vapour below the horizon, for one who stands high up. `red_dome.py -` only prints the rows, as the shader has them."""
import os, sys, math, numpy as np
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path
from PIL import Image
SIZE, WIDE, FAR, STEP, MORE = (4096, 2048), 44.4, 240.0, 90 / 9.5, 2      # pixels of the picture, metres of a tile, metres away, degrees from tile to tile, and so many times finer while it is painted
HALF = math.degrees(math.atan(WIDE / 2 / FAR))   # half of a tile, in degrees
CONTRAST, TILE, PEAK, DULL = 1.28, 1.16, 1.5, .12      # how much more contrast; how bright a tile is on an average; what 255 stands for, in the sky and in the dull red under it. shaders/finale.hlsl: painted()
ACROSS, DOWN = 19, 10
BAND, THIN = np.array([.50, .042, .011]), .38      # the red along the horizon, and how much of the clouds one sees before it
soft = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((np.asarray(x, float) - a) / (b - a), 0, 1))
mix = lambda a, b, x: a + (b - a) * x
def way(a, y): r = math.sqrt(max(1 - y * y, 0)); return np.array([math.sin(a) * r, y, math.cos(a) * r])      # azimuth 0: where the meteors come from
def frame(w):
    r = np.cross((0, 1, 0), w); r /= np.linalg.norm(r); return r, np.cross(w, r)
HOLE, WIDTH = way(0, .719), .22
ROWS = [STEP * k for k in range(10)]; BELOW = [-STEP, -2 * STEP]      # the last one reaches half a step over the top; below the horizon there are as many as along it
def counts():
    out = []
    for e in ROWS: k = math.ceil(360 * math.cos(math.radians(max(e - STEP / 2, 0))) / STEP); out.append(max(k + k % 2, 4))
    return out
MANY = counts()
def rows():
    """for each row: how high, how many tiles, the first of its cells, how far to each side its tiles with the hole go (-1: none), the first of those"""
    at, out = 0, []
    for e, n in zip(ROWS, MANY): out.append([e, n, at]); at += n // 2
    for k, (e, n, _) in enumerate(list(out)):
        reach = -1
        for i in range(n // 2):
            if math.degrees(math.acos(np.clip(way(math.tau * i / n, math.sin(math.radians(e))) @ HOLE, -1, 1))) < 35: reach = i
        out[k] += [reach, at]; at += 2 * reach + 1 if reach >= 0 else 0
    return out, at
# ---- the clouds
def strewn():
    rng = np.random.default_rng(8); out = []
    for many, dist, size, lo, hi in ((230, 246, 64, .26, .99), (190, 240, 62, .02, .40)):
        for i in range(many):
            r = rng.random(4); u = (i + .5) / many; up = mix(lo, hi, u * u * .55 + u * .45) + .03 * (r[2] - .5); a = (i * 2.39996323 + .5 * r[0]) % math.tau
            if a > math.pi: a -= math.tau
            if abs(a) > math.pi / 2: continue                                                                     # half the sky; the other half is this one turned round
            up = min(up, .997); wide = min(size * (.85 + .3 * r[0]), 64); out.append((a, up, dist * mix(1, .74, float(soft(.05, .85, up))), wide, wide * mix(.62, 1, float(soft(.04, .5, up))), .22 * (r[3] - .5), .85 + .15 * r[1], i % 4, rng.random()))
    return sorted(out, key=lambda c: -c[2])
def lit(up, b): return mix(.95, .38, float(soft(.04, .60, up))) * (.16 + .84 * b * b) * 1.2
def glow_at(d): return np.arccos(np.clip(d @ HOLE, -1, 1))
def lies(j, half=1):
    """the pixels of cell j, in the picture or in one that is so many times smaller"""
    span = lambda k, n, of: range(-(-k * of // n), -(-(k + 1) * of // n)); return span(j % ACROSS, ACROSS, SIZE[0] // half), span(j // ACROSS, DOWN, SIZE[1] // half)
def seen(w, j, half=1, more=1):
    """which way each pixel of cell j lies when the tile hangs at w"""
    X, Y = lies(j, half); at = lambda R, k, n, of: ((np.arange(len(R) * more) + .5) / more + R.start) * n / of - k - .5
    r, u = frame(w); x, y = np.meshgrid(at(X, j % ACROSS, ACROSS, SIZE[0] // half) * WIDE, -at(Y, j // ACROSS, DOWN, SIZE[1] // half) * WIDE); d = w * FAR + x[..., None] * r + y[..., None] * u; return d / np.linalg.norm(d, axis=2, keepdims=True)
def felt(far): return 1 - soft(23, 30.5, np.degrees(far))      # the hole changes nothing of the sky where the tiles without it begin
def paint(job):
    """one tile: linear light, as it is seen when one looks straight at it"""
    w, hole, j = job; d = seen(w, j, more=MORE); up = d[..., 1]; coarse = lambda c: c.reshape(c.shape[0] // MORE, MORE, c.shape[1] // MORE, MORE, 3).mean((1, 3))
    low, mid, high = np.array([.36, .029, .008]), np.array([.17, .008, .006]), np.array([.045, .003, .006]); k = np.sqrt(np.clip(up, 0, .30) / .30)[..., None]
    c = np.where(up[..., None] < .30, mix(low, mid, k), mix(mid, high, soft(.30, .95, up)[..., None])) * 1.15
    high_up = np.degrees(np.arcsin(up)); c = mix(BAND * mix(1, .80, soft(2, 13, high_up))[..., None], c, soft(12, 23, high_up)[..., None])      # the fire along the horizon: she stands black before it
    if w[1] < -.01: return coarse(c)      # below it there is only vapour
    ends = soft(-STEP / 2 - .2, -STEP / 2 + 1.6, high_up)                          # and no cloud hangs down into that
    ends = ends * mix(THIN, 1, soft(8, 20, high_up))                                # and far off they drown in it
    if hole: g = glow_at(d); c += np.array([.62, .125, .018]) * (felt(g) * np.exp(-(g / .27) ** 2))[..., None] + np.array([.55, .22, .05]) * np.exp(-(g / .11) ** 2)[..., None] + np.array([.18, .048, .006]) * (np.exp(-(g / .05) ** 2) + .33 * np.exp(-(g / .11) ** 2))[..., None]
    for a, y0, dist, wide, high_, roll, alpha, pic, spot in CLOUDS:
        for turn in (0, math.pi):
            v = way(a + turn, y0)
            if hole and not turn:
                h = v @ HOLE; away = v - HOLE * h; m = np.linalg.norm(away)
                if m > 1e-3 and h > 0: v = v + away / m * .19 * math.exp(-(m / WIDTH) ** 2) * float(felt(glow_at(v))); v /= np.linalg.norm(v)
            if v @ w < .78: continue
            pr, pu = frame(v); t = dist / (d @ v); q = d * t[..., None] - v * dist; px, py = q @ pr, q @ pu; cs, sn = math.cos(roll), math.sin(roll); px, py = (px * cs + py * sn) / wide + .5, .5 - (py * cs - px * sn) / high_
            inside = (px > 0) & (px < 1) & (py > 0) & (py < 1)
            if not inside.any(): continue
            P = PICS[pic]; S = P.shape[0]; fx, fy = np.clip(px[inside] * S - .5, 0, S - 1.001), np.clip(py[inside] * S - .5, 0, S - 1.001); ix, iy = fx.astype(int), fy.astype(int); fx, fy = (fx - ix)[:, None], (fy - iy)[:, None]
            z = (P[iy, ix] * (1 - fx) + P[iy, ix + 1] * fx) * (1 - fy) + (P[iy + 1, ix] * (1 - fx) + P[iy + 1, ix + 1] * fx) * fy
            b = .5 + .5 * math.sin(3.1 * a * 2 + 5 * y0 + 1.7) * math.cos(4.3 * y0 * 2 - 1.1 * a * 2) + .35 * (spot - .5); b = min(max(b, 0), 1); near = math.exp(-(float(glow_at(v)) / .42) ** 2) * float(felt(glow_at(v))) if hole and not turn else 0
            light = lit(max(y0, 0), b) * mix(np.array([1, .62, .50]), np.array([1, 1, .95]), min(near * 1.3, 1)) + 1.05 * near; al = z[:, 3:] * alpha * ends[inside][:, None]; c[inside] = c[inside] * (1 - al) + z[:, :3] / np.maximum(z[:, 3:], 1e-4) * light * al
    return coarse(c)
def all_ways(): return [way(math.tau * i / n, math.sin(math.radians(e))) for e, n in zip(ROWS + BELOW, MANY + MANY[:1] * 2) for i in range(n)]
def middle(d, v):
    """how far from the middle of the tile v these ways go, as a tile is square: 0 in it, 1 at its rim"""
    a, b = frame(v); t = d @ v; return np.where(t > .5, np.maximum(np.abs(d @ a), np.abs(d @ b)) / np.maximum(t, 1e-3) / (WIDE / 2 / FAR), 9.0)
def shut(job):
    """what of its square is this tile's own: all that lies nearer to its middle than to any other's, and beyond that it goes within a fifth of a degree. So there is always one that is whole, and hardly anywhere two:
    nothing shines through between them, and far land, before which they are thin, has no bars. Below the lowest row the vapour ends softly."""
    w, _, j = job; d = seen(w, j); own = middle(d, w); other = np.min([middle(d, v) for v in all_ways() if .94 < v @ w < .999999], axis=0); f = np.clip(1.5 - (own - other) * HALF / .125, 0, 1)
    return f * (soft(-2.5 * STEP + .3, -2 * STEP, np.degrees(np.arcsin(d[..., 1]))) if w[1] < math.sin(math.radians(-1.5 * STEP)) else 1)
def share(job):
    """a tile for while the sky is still growing (red-haze.png, red-tint.png), when each is only half there: how much of a place is this tile's, so that all that lie there come to one. Then no edge is seen, however much or little is there."""
    w, j, half, tint = job; d = seen(w, j, half); much = lambda v: soft(0, .55, 1 - middle(d, v))
    e = np.degrees(np.arcsin(d[..., 1])); f = much(w) / np.maximum(sum(much(v) for v in all_ways() if v @ w > .84), 1e-3) * soft(-2.5 * STEP + .3, -2 * STEP, e)
    # Two that lie over each other cover less than both together: 1 - (1 - a)(1 - b). So where they meet each is a little thicker, by what is right in the middle of its growing.
    thicker = lambda f, D: (1 - (1 - D) ** f) / D
    # That is exact only when it is about as thick as D. Over one's head several of them meet, and while it was thin one saw them there as a dark patch: so it hangs there three times, each a third of it, and D is what one of them comes to.
    if not tint: return thicker(f, .42)
    x = np.clip(e, 0, 90)[..., None] / 90; c = mix(np.array([.120, .012, .006]), np.array([.045, .007, .008]), 1 - (1 - x) ** 2.2); c = written(c, 1.55) / DULL; D = mix(.56, .32, 1 - (1 - x) ** 1.8)[..., 0]; return np.dstack([c, thicker(f, D) * D])       # thickest and reddest at the horizon; it hangs there twice
def hung(table):
    """what each cell shows: the way one looks at it, and whether the hole is on it"""
    at = lambda i, n, e: way(math.tau * i / n, math.sin(math.radians(e)))
    return [(at(i, n, e), False) for e, n, _, _, _ in table for i in range(n // 2)] + [(at(i, n, e), True) for e, n, _, r, _ in table if r >= 0 for i in range(-r, r + 1)] + [(at(0, 1, e), False) for e in BELOW]
def laid(cells, half=1):
    out = np.zeros((SIZE[1] // half, SIZE[0] // half) + cells[0].shape[2:])
    for j, c in enumerate(cells): X, Y = lies(j, half); out[Y.start:Y.stop, X.start:X.stop] = c
    return out
def many(f, jobs):
    with ProcessPoolExecutor(min(len(os.sched_getaffinity(0)), 16)) as pool: return list(pool.map(f, jobs, chunksize=2))
def written(c, by=1.0): return np.maximum(c * by, 0) ** CONTRAST
def shown(c): return np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - .055)
def noise(like): return np.random.default_rng(3).random(like.shape[:2])[..., None]
def told(table):
    """the rows as shaders/finale.hlsl has them: the lowest two first"""
    n = MANY[:1] * 2 + MANY; first = [sum(n[:k]) for k in range(len(n) + 1)]; cells = sum(MANY) // 2; sums = lambda v, x, start=0: ' '.join(f'{b - a:+d} from({x}, {k})' for k, (a, b) in enumerate(zip([start] + v, v)) if b != a)
    print('row_of  ', ' + '.join(f'from(i, {a})' for a in first[1:-1])); print('first   ', sums(first[:-1], 'k')); print('many_in ', sums(n, 'k')); r = [-1, -1] + [t[3] for t in table]; print('reach   ', sums(r, 'k')); print('hole at ', sums([0, 0] + [t[4] for t in table], 'k'))
    print('steps', STEP, 'pieces', sum(n), 'cells: painted', cells, 'below', used_(table), used_(table) + 1)
def used_(table): return sum(MANY) // 2 + sum(2 * t[3] + 1 for t in table if t[3] >= 0)
def load(folder):
    im = np.asarray(Image.open(folder / 'red-cloud.png').convert('RGBA')).astype(float) / 255; n = im.shape[0] // 2; c = im[..., :3]; c = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4) ** (1 / CONTRAST); q = np.dstack([c * im[..., 3:], im[..., 3]])
    return [q[j * n:(j + 1) * n, i * n:(i + 1) * n] for j in (0, 1) for i in (0, 1)]
CLOUDS = strewn(); PICS = load(Path(__file__).resolve().parents[2] / 'vfx')
def main(folder):
    """all three pictures: the sky, the same at half the size with softer edges, and the dull red under it, which shows no picture at all"""
    table, used = rows(); assert used == used_(table) and used + 2 <= ACROSS * DOWN; told(table)
    if folder == '-': return
    folder = Path(folder); jobs = [(w, hole, j) for j, (w, hole) in enumerate(hung(table))]; ways = [(w, j) for w, _, j in jobs]
    save = lambda c, alpha, name: Image.fromarray(np.clip(np.dstack([c * 255 + noise(c), alpha[..., None] * 255 + .5]), 0, 255).astype(np.uint8)).save(folder / name, optimize=True)
    tiles = many(paint, jobs); c = shown(np.clip(laid([written(t, TILE) for t in tiles]) / written(PEAK, TILE), 0, 1)); print('brightest', max(t.max() for t in tiles), '255 is', written(PEAK, TILE))
    edge = many(shut, jobs); rim = max(max(e[:3].max(), e[-3:].max(), e[:, :3].max(), e[:, -3:].max()) for e in edge); print('at the rim of a tile', rim); assert rim < .01
    save(c, laid(edge), 'red-dome.png'); save(c.reshape(SIZE[1] // 2, 2, SIZE[0] // 2, 2, 3).mean((1, 3)), laid(many(share, [(w, j, 2, False) for w, j in ways]), 2), 'red-haze.png')
    a = laid(many(share, [(w, j, 4, True) for w, j in ways]), 4); save(shown(a[..., :3]), a[..., 3], 'red-tint.png')
if __name__ == '__main__': main(sys.argv[1])
