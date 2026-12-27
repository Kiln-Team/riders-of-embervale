"""sheet.py OUT.jpg PICTURE:NAME ...: painted pictures side by side, two in a row, each with its name."""
import sys

from PIL import Image, ImageDraw, ImageFont

out, L = sys.argv[1], [a.rsplit(':', 1) for a in sys.argv[2:]]
w, h, g = 1280, 720, 8
S = Image.new('RGB', (2 * w + g, -(-len(L) // 2) * (h + g) - g), (20, 18, 16))
f = ImageFont.load_default(26)
for k, (p, n) in enumerate(L):
    m = Image.open(p).convert('RGB').resize((w, h), 1)
    d = ImageDraw.Draw(m)
    d.text((19, h - 41), n, (0, 0, 0), f), d.text((18, h - 42), n, (240, 232, 220), f)
    S.paste(m, (k % 2 * (w + g), k // 2 * (h + g)))
S.save(out, quality=92)
print(out, S.size)
