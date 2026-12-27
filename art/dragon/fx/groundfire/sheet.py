"""sheet.py FOLDER OUT.jpg K,K,... NAME... : fires as pictures, one row each, over dark grass."""
import sys, numpy as np
from PIL import Image, ImageDraw
RAMP = [(.00, (.05, .003, .0005)), (.14, (.30, .026, .002)), (.32, (.78, .100, .006)), (.50, (1., .185, .012)), (.68, (1., .36, .038)), (.84, (1., .57, .12)), (.95, (1., .78, .32)), (1., (1., .90, .55))]
def ramp(h): x = [r[0] for r in RAMP]; return np.stack([np.interp(h, x, [r[1][c] for r in RAMP]) for c in range(3)], -1).astype(np.float32)
def srgb(x): x = np.clip(x, 0, 1); return np.where(x <= .0031308, x * 12.92, 1.055 * x ** (1 / 2.4) - .055)
def grade(cover, heat, thick, low=.12, high=1.0, body=.50):
    """heat -> colour, lifted where the fire is thick, dark and ragged where it is thin and cold"""
    h = np.clip((heat - low) / (high - low), 0, 1); d = 1 - np.exp(-thick * .8); h = np.clip(h * (1 - body + body * 1.30 * d), 0, 1); a = np.clip(cover * 1.12, 0, 1) * np.clip(h * 4.5, 0, 1); a = np.clip((a - .05) / .95, 0, 1) ** .62; return ramp(h), a      # thin tips hide what is behind them: red over a bright sky would be pink
def load(p): z = np.load(p); return [z[k].astype(np.float32) for k in ('cover', 'heat', 'thick')] + [float(z['cell'])]
def over(c, a, bg=(.030, .040, .016), gain=1.25): return srgb(np.array(bg, np.float32) * (1 - a[..., None]) + c * a[..., None] * gain)
if __name__ == '__main__':
    folder, out, ks = sys.argv[1], sys.argv[2], [int(k) for k in sys.argv[3].split(',')]; rows = []
    for n in sys.argv[4:]:
        C, H, B, cell = load(f'{folder}/{n}.npz'); t = []
        for k in ks:
            c, a = grade(C[k % len(C)], H[k % len(C)], B[k % len(C)]); im = Image.fromarray((over(c, a) * 255).astype(np.uint8)); im = im.crop((0, int(im.height * .18), im.width, im.height)); w = 660; t.append(im.resize((w, int(im.height * w / im.width)), Image.LANCZOS))
        r = Image.new('RGB', (sum(i.width for i in t), t[0].height)); x = 0
        for i in t: r.paste(i, (x, 0)); x += i.width
        ImageDraw.Draw(r).text((6, 4), n, fill=(255, 255, 255)); rows.append(r)
    s = Image.new('RGB', (max(r.width for r in rows), sum(r.height for r in rows))); y = 0
    for r in rows: s.paste(r, (0, y)); y += r.height
    s.save(out, quality=88); print(s.size)
