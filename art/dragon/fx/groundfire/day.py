"""day.py FROM TO [WIDE HIGH] : the flame sheet as it is by day, before a bright sky. There a thin flame is a pink rag, so each tongue is all there or not there: what is thinner than a tongue goes,
holes in one are closed, what hangs in the air by itself grows together with the flame below it or burns out, and its edge is as sharp as the picture allows. WIDE HIGH: the size of the sheet it writes."""
import sys, numpy as np
from multiprocessing import get_context
from PIL import Image, ImageFilter
COLS, ROWS = 8, 16
LO, HI = .15, .40                       # what covers less than LO is nothing, more than HI is flame
SOFT = (7, 4)                           # pixels, across and up: what is smaller than that is no tongue and no hole
DEEP, SIDE = 44, 12                     # pixels under a place, and to both sides of it, in which there has to be flame
FOOT, DROOP = 46, 10                    # pixels above the lower edge up to which a flame is at its foot; pixels a tongue may hang down again from its top
BIG, GAP = 120, 16                      # pixels (two across are one): a tongue, no scrap; so far over the flame below it such a one still grows together with it
LATE = 2                                # pictures in which what will come off sinks before it does
LOOPS, LONG = 3, 42                     # the sheet is three fires of 42 pictures, each going round
def step(a, b, x): x = np.clip((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x)
def blur(x):
    # Pillow blurs a grey float picture alike in both directions; so it is squeezed first.
    h, w = x.shape; i = Image.fromarray(x.astype(np.float32)).resize((w * SOFT[1] // SOFT[0], h), Image.BILINEAR)
    for r in (3, 3, 3):                  # three boxes are nearly a bell
        k = np.ones(r * 2 - 1) / (r * 2 - 1); a = np.asarray(i); a = np.apply_along_axis(lambda v: np.convolve(v, k, 'same'), 0, a); a = np.apply_along_axis(lambda v: np.convolve(v, k, 'same'), 1, a); i = Image.fromarray(a.astype(np.float32))
    return np.asarray(i.resize((w, h), Image.BILINEAR))
def below(x):                           # how much flame there is under a place: a scrap that hangs in the air has none
    k = np.ones(SIDE * 2 + 1) / (SIDE * 2 + 1); y = np.minimum(1.6 * np.apply_along_axis(lambda v: np.convolve(v, k, 'same'), 1, x), 1); s = np.cumsum(np.vstack([y, np.zeros((DEEP + 1, x.shape[1]), y.dtype)]), 0)
    return (s[DEEP + 1:] - s[:-DEEP - 1]) / DEEP
def round_in(m):                         # one step in from the edge, all round
    e = np.pad(m, 1); return e[1:-1, 1:-1] & e[:-2, 1:-1] & e[2:, 1:-1] & e[1:-1, :-2] & e[1:-1, 2:]
def inside(m):                           # pixels from each place to the edge
    thick = np.zeros(m.shape, np.float32); e = m
    for i in range(24):
        thick += e; r = round_in(e)
        if i % 2: p = np.pad(e, 1); r &= p[:-2, :-2] & p[2:, 2:] & p[:-2, 2:] & p[2:, :-2]       # now by the edges alone, now by the corners as well: nearly a circle
        e = r
        if not e.any(): break
    return thick
def stands(m):                           # what of a picture stands on the foot of the flame: up from there or sideways, and down again no more than DROOP
    s = np.zeros(m.shape, bool); s[-FOOT:] = m[-FOOT:]
    for y in range(len(m) - FOOT - 1, -1, -1):
        u = np.pad(s[y + 1], 1); n = np.cumsum(~m[y]); s[y] = m[y] & np.isin(n, n[m[y] & (u[1:-1] | u[:-2] | u[2:])])
    for _ in range(DROOP): p = np.pad(s, 1); s = m & (s | p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:])
    return s
def adrift(m):                           # the pieces of a picture that hang in the air; what hangs down from a flame counts if it is BIG
    s = stands(m); t = (m & ~s).tolist(); h, w = m.shape; p = np.pad(s, 1); by = p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:]; out = []
    for y0, x0 in zip(*np.nonzero(m & ~s)):
        if not t[y0][x0]: continue
        t[y0][x0] = False; q = [(y0, x0)]
        for y, x in q:
            for j, i in ((y - 1, x), (y + 1, x), (y, x - 1), (y, x + 1)):
                if 0 <= j < h and 0 <= i < w and t[j][i]: t[j][i] = False; q.append((j, i))
        q = np.array(q).T
        if len(q[0]) >= BIG or not by[q[0], q[1]].any(): out.append(q)
    return out
def soft(m, r): k = np.ones(r * 2 + 1) / (r * 2 + 1); return np.apply_along_axis(lambda v: np.convolve(v, k, 'same'), 1, np.apply_along_axis(lambda v: np.convolve(v, k, 'same'), 0, m))
def joined(b):
    """A great tongue that hangs less than GAP pixels over the flame below it is one with it: the two grow together. Picture by picture; what is new is where the result is more than b."""
    b = b.copy()
    for k in range(len(b)):
        for again in range(3):
            m = b[k].reshape(H, W // 2, 2).mean(2) > .5; new = np.zeros(m.shape, np.float32)
            for ys, xs in adrift(m):
                if len(ys) < BIG: continue
                own = np.zeros(m.shape, bool); own[ys, xs] = True; ways = []
                for x in np.unique(xs):
                    y = int(ys[xs == x].max()); under = np.flatnonzero(m[y + 1:, x] & ~own[y + 1:, x])
                    if len(under): ways.append((int(under[0]), int(x), y))
                if not ways or min(ways)[0] > GAP: continue
                near = min(ways)[0]; mid = np.median([x for g, x, y in ways if g <= near + 3])
                for g, x, y in ways:
                    if g <= near + 8 and abs(x - mid) <= 7: new[max(0, y - 3):y + g + 4, x] = 1
            if not new.any(): break
            n = step(.35, .65, soft(new, 2)); b[k] = np.maximum(b[k], np.asarray(Image.fromarray(n.astype(np.float32)).resize((W, H), Image.BILINEAR)))
    return b
def burn_out(p):
    """p: one fire, picture by picture. First its tongues grow together, with the colours round about; then the rest burns out."""
    b = joined(p[..., 3]); q = p.copy()
    for k in range(LONG):
        c = np.stack([soft(p[k, ..., i] * p[k, ..., 3], 14) for i in range(3)], 2) / np.maximum(soft(p[k, ..., 3], 14), .001)[..., None]; w = np.clip((b[k] - p[k, ..., 3]) * 3, 0, 1)[..., None]; q[k, ..., :3] = p[k, ..., :3] * (1 - w) + c * w
    q[..., 3] = sunk(b); return q
def sunk(b):
    """Nothing hangs in the air: what would come off sinks from its top in the LATE pictures before, and is gone when it would hang there."""
    small = b.reshape(LONG, H, W // 2, 2).mean(3); thick = np.stack([soft(inside(x > .5), 2) * (x > .02) for x in small]).astype(np.float32); off = np.zeros(thick.shape, np.float32)
    left = lambda k: small[k] * np.where(off[k] > 0, step(off[k] - .3, off[k] + .3, thick[k]), 1)
    for again in range(6):
        more = 0
        for k in range(LONG):
            for ys, xs in adrift(left(k) > .5):
                more += 1; far = float(thick[k][ys, xs].max()); m = np.zeros(thick[k].shape, np.float32); m[ys, xs] = 1; off[k] = np.maximum(off[k], (soft(m, 2) > 0) * (far + 2))
                if len(ys) < (BIG if again else 40): continue        # nobody sees a spark go; and what falls off while a tongue sinks goes with it
                y, x = ys, xs
                for d in range(1, LATE + 1):
                    j = (k - d) % LONG; best = (-1, 0, 0)
                    for dy in range(0, 15):        # flames rise: where was it before
                        for dx in range(-4, 5):
                            v = y + dy, x + dx; ok = (v[0] >= 0) & (v[0] < H) & (v[1] >= 0) & (v[1] < W // 2); n = int((thick[j][v[0][ok], v[1][ok]] > 0).sum())
                            if n > best[0]: best = (n, dy, dx)
                    if best[0] < len(ys) * .8: break
                    y, x = y + best[1], x + best[2]; ok = (y >= 0) & (y < H) & (x >= 0) & (x < W // 2); y, x = y[ok], x[ok]
                    m = np.zeros(thick[j].shape, np.float32); m[y, x] = 1; r = float(thick[j][y, x].max()) + 1; w = 1 - d / (LATE + 1)
                    sinks = np.clip(4 * w - 3 * (np.arange(H) - y.min()) / max(1, y.max() - y.min()), 0, 1)[:, None]      # from its top down
                    off[j] = np.maximum(off[j], np.minimum(1, soft(m, 5) * 1.6) * r * sinks)
        if not more: break
    big = lambda x: np.asarray(Image.fromarray(np.asarray(x, np.float32)).resize((W, H), Image.BILINEAR)); out = b.copy()
    for k in range(LONG):
        o = big(off[k]); c = step(.3, .7, soft(b[k] * step(o - .3, o + .3, big(thick[k])), 1)); c = np.where(o > 0, np.minimum(b[k], c), b[k])      # as sharp as the rest
        m = np.zeros(thick[k].shape, np.float32)
        for q in adrift(c.reshape(H, W // 2, 2).max(2) > .06): m[q[0], q[1]] = 1                 # and the last dust
        out[k] = c * (big(soft(m, 1)) < .01)
    return out
def picture(p):
    a = p[..., 3]; cut = step(LO, HI, a)
    held = np.maximum(step(.10, .40, below(cut)), step(H - 70, H - 40, np.arange(H))[:, None])
    b = step(.36, .58, .55 * blur(cut) + .45 * cut - .62 * (1 - held))                                                  # it gets smaller, never paler
    fill = np.stack([blur(p[..., k] * a) for k in range(3)], 2) / np.maximum(blur(a), .02)[..., None]                    # the colour of what is round a hole
    m = step(.05, .30, a)[..., None]; q = np.zeros_like(p); q[..., :3] = p[..., :3] * m + fill * (1 - m); q[..., 3] = b
    q[:2] = q[-1:] = 0; q[:, :2] = q[:, -2:] = 0                                                                         # nothing runs over into the next picture
    return q
im = np.asarray(Image.open(sys.argv[1]).convert('RGBA')).astype(np.float32) / 255; H, W = im.shape[0] // ROWS, im.shape[1] // COLS; out = np.zeros_like(im)
at = [(slice(r * H, r * H + H), slice(c * W, c * W + W)) for r in range(ROWS) for c in range(COLS)]
with get_context('fork').Pool(6) as pool:
    for i, q in zip(at, pool.map(picture, [im[i] for i in at], 4)): out[i] = q
    fires = [at[f * LONG:f * LONG + LONG] for f in range(LOOPS)]
    for f, q in zip(fires, pool.map(burn_out, [np.stack([out[i] for i in f]) for f in fires])):
        for i, b in zip(f, q): out[i] = b
o = Image.fromarray((np.clip(out, 0, 1) * 255 + .5).astype(np.uint8))
if len(sys.argv) > 3: o = o.resize((int(sys.argv[3]), int(sys.argv[4])), Image.BOX)
o.save(sys.argv[2], compress_level=6); a, b = im[..., 3], np.asarray(o)[..., 3] / 255.
print(f'covers {(b > .85).mean() * 100:.2f} % (before {(a > .85).mean() * 100:.2f} %), thin {((b > .02) & (b < .85)).mean() * 100:.2f} % (before {((a > .02) & (a < .85)).mean() * 100:.2f} %)')
