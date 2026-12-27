# SPDX-License-Identifier: MIT
"""blender -b low-<set>.blend --python uvpic.py -- <uv.npz>, then python3 uvpic.py <uv.npz> <out.png>: how a set lies on its picture, each piece in a colour of its own."""
import sys
import numpy as np
if '--' in sys.argv:
    import bpy
    out = {}
    for o in bpy.data.objects: uv = np.zeros(len(o.data.loops) * 2, np.float32); o.data.uv_layers[0].data.foreach_get('uv', uv); out[o.name] = uv.reshape(-1, 3, 2)
    np.savez(sys.argv[-1], **out)
else:
    from PIL import Image, ImageDraw
    d, S = np.load(sys.argv[1]), 1400; im = Image.new('RGB', (S, S), (20, 20, 24)); w = ImageDraw.Draw(im); g = np.random.default_rng(3)
    for i, n in enumerate(d.files):
        c = tuple(int(x) for x in g.uniform(90, 240, 3)); w.text((8, 8 + 12 * i), n, fill=c)
        for t in d[n] * S: w.polygon([(x, S - y) for x, y in t], fill=c, outline=(30, 30, 30))
    im.save(sys.argv[2])
