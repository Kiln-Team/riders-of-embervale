# SPDX-License-Identifier: MIT
"""Pictures side by side, on the Mac inside Blender (its own image library and font): pics.py -- <out.jpg> <columns> <width> <height> <title> <file|words> ...   files: .npy (from `forge look`), .png, .jpg"""
import os, sys, tempfile
import numpy as np
import OpenImageIO as oiio
from OpenImageIO import ImageBuf, ImageBufAlgo as ia, ImageSpec

a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]; out, cols, w, h, title, items = a[0], int(a[1]), int(a[2]), int(a[3]), a[4], a[5:]


def words(S, x, y, text, size, color):
    """Writes text with its lower left corner at x, y."""
    import blf, imbuf
    t = imbuf.new((int(len(text) * size * .66) + 12, int(size * 1.6)))
    with blf.bind_imbuf(0, t): blf.size(0, size); blf.position(0, 2, size * .42, 0); blf.color(0, 1, 1, 1, 1); blf.draw_buffer(0, text)
    p = os.path.join(tempfile.mkdtemp(dir=os.path.dirname(out) or '.'), 't.png'); imbuf.write(t, filepath=p); b = ImageBuf(p); X = b.get_pixels('float'); os.remove(p); os.rmdir(os.path.dirname(p)); m = X[..., 3:4] if X.shape[2] == 4 else X[..., :1]; hh, ww = m.shape[:2]; y0 = int(y - size * 1.18); x1 = min(S.spec().width, x + ww); roi = oiio.ROI(x, x1, max(0, y0), max(0, y0) + hh, 0, 1, 0, 3); bg = S.get_pixels('float', roi); m = m[:, :x1 - x]; S.set_pixels(roi, (bg * (1 - m) + np.array(color, 'f4') * m).astype('f4'))


def load(p):
    if p.endswith('.npy'): x = np.load(p); b = ImageBuf(ImageSpec(x.shape[1], x.shape[0], 3, 'uint8')); b.set_pixels(oiio.ROI(), x.astype('f4') / 255); return b
    b = ImageBuf(p); return ia.channels(b, (0, 1, 2)) if b.nchannels != 3 else b


gap, cap, top = 8, 30 if any('|' in i and i.split('|')[1] for i in items) else 0, 46 if title else 0; rows = -(-len(items) // cols); W, H = cols * (w + gap) + gap, top + rows * (h + gap + cap) + gap
S = ImageBuf(ImageSpec(W, H, 3, 'uint8')); ia.fill(S, (.055, .058, .065))
for i, it in enumerate(items):
    p, _, t = it.partition('|'); x, y = gap + i % cols * (w + gap), top + gap + i // cols * (h + gap + cap)
    if os.path.exists(p):
        b = load(p); s = min(w / b.spec().width, h / b.spec().height); nw, nh = max(1, round(b.spec().width * s)), max(1, round(b.spec().height * s)); r = b if (nw, nh) == (b.spec().width, b.spec().height) else ia.resize(b, filtername='lanczos3', roi=oiio.ROI(0, nw, 0, nh, 0, 1, 0, 3)); ia.paste(S, x + (w - nw) // 2, y + (h - nh) // 2, 0, 0, r)
    try:
        if t: words(S, x + 6, y + h + 21, t, 18, (.68, .67, .63))
    except Exception as e: print('no words:', e)
try:
    if title: words(S, 14, 34, title, 24, (.90, .88, .83))
except Exception as e: print('no title:', e)
S.specmod().attribute('CompressionQuality', 90); S.set_write_format('uint8'); S.write(out); print('SHEET', out, W, H)
