# SPDX-License-Identifier: MIT
"""The outline sheet of the three foxes.  outlines.py shots <out.json>   writes the list of pictures;  blender ... --python outlines.py -- page <pictures> <out.jpg>   puts the sheet together."""
import json
import os
import sys
import tempfile

BUILDS = [('a', 'A  Sail ears.  Ears longer than its head: they shed the jungle heat and hear frogs under the water.'),
          ('b', 'B  The wader.  Stilt legs and broad webbed paws carry you through flooded ground; a mane like a reed bed.'),
          ('c', 'C  Rain roof.  A tail of long hair like palm leaves, carried over the rider as a roof against the rain.')]
SIZES = dict(side=(760, 430), front=(340, 430), three=(390, 430), run=(390, 430))
TITLE = 'Jungle fox, three builds in rough clay. Our horse and rider for size. Side, front, three quarters, and a bound.'


def shots():
    out = []
    for b, _ in BUILDS:
        out += [dict(name=f'{b}-side', scene=f'{b}.stand', eye=(40, 3.6, 1.30), look=(0, 1.75, 1.30), width=9.6, size=SIZES['side'], horse=(0, 0, 3.75)),
                dict(name=f'{b}-front', scene=f'{b}.stand', eye=(1.2, 3.0, 40), look=(.95, 1.80, 0), width=3.95, size=SIZES['front'], horse=(1.95, 0, .3)),
                dict(name=f'{b}-three', scene=f'{b}.stand', eye=(9.0, 4.2, 10.5), look=(0, 1.70, -.25), width=5.5, size=SIZES['three'], horse=None),
                dict(name=f'{b}-run', scene=f'{b}.run', eye=(14, 3.0, 3.6), look=(0, 2.30, -.95) if b == 'c' else (0, 2.15, -.62), width=8.3 if b == 'c' else 7.0, size=SIZES['run'], horse=None)]
    for b, _ in BUILDS:                                                       # for our own look only: large, not on the sheet
        out += [dict(name=f'check-{b}-head', scene=f'{b}.stand', at='head', eye=(2.4, .5, 3.4), look=(0, .05, -.05), width=2.2, size=(900, 800), horse=None),
                dict(name=f'check-{b}-side', scene=f'{b}.stand', eye=(40, 3.6, 0), look=(0, 1.75, -.35), width=6.6, size=(1600, 1100), horse=None)]
    return out


def page(pics, out):
    import numpy as np
    import OpenImageIO as oiio
    from OpenImageIO import ImageBuf, ImageSpec
    import blf
    import imbuf
    BACK, INK, SOFT = (.055, .058, .065), (.92, .90, .84), (.70, .69, .65)

    def words(S, x, y, text, size, color):
        t = imbuf.new((int(len(text) * size * .66) + 12, int(size * 1.6)))
        with blf.bind_imbuf(0, t):
            blf.size(0, size)
            blf.position(0, 2, size * .42, 0)
            blf.color(0, 1, 1, 1, 1)
            blf.draw_buffer(0, text)
        d = tempfile.mkdtemp(dir=pics)
        p = os.path.join(d, 't.png')
        imbuf.write(t, filepath=p)
        X = ImageBuf(p).get_pixels('float')
        os.remove(p)
        os.rmdir(d)
        m = X[..., 3:4] if X.shape[2] == 4 else X[..., :1]
        y0 = int(y - size * 1.18)
        x1 = min(S.shape[1], x + m.shape[1])
        m = m[:, :x1 - x]
        S[y0:y0 + m.shape[0], x:x1] = S[y0:y0 + m.shape[0], x:x1] * (1 - m) + np.array(color, 'f4') * m

    W, row = 1920, 430 + 40
    S = np.full((62 + row * len(BUILDS) + 6, W, 3), BACK, 'f4')
    words(S, 14, 40, TITLE, 26, INK)
    y = 62
    for b, text in BUILDS:
        x = 8
        for v in ('side', 'front', 'three', 'run'):
            a = ImageBuf(f'{pics}/{b}-{v}.jpg').get_pixels('float')[..., :3]
            S[y:y + a.shape[0], x:x + a.shape[1]] = a
            x += a.shape[1] + 8
        words(S, 14, y + 430 + 27, text, 21, INK)
        y += row
    o = ImageBuf(ImageSpec(S.shape[1], S.shape[0], 3, 'uint8'))
    o.set_pixels(oiio.ROI(), np.ascontiguousarray(S))
    o.specmod().attribute('CompressionQuality', 92)
    o.set_write_format('uint8')
    o.write(out)
    print('SHEET', out, S.shape)


if __name__ == '__main__':
    args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
    if args[0] == 'shots':
        json.dump(shots(), open(args[1], 'w'))
    else:
        page(args[1], args[2])
