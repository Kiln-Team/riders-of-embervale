# SPDX-License-Identifier: MIT
"""The painted pictures as PNG, inside Blender (its image library): png.py -- <from> <to> <name> ...   <name>_albedo.npy, _alpha, _normal, _orm, _glow, _fire; each set of colours may have its own _alpha2"""
import os, sys
import numpy as np
import OpenImageIO as oiio
src, dst, *names = sys.argv[sys.argv.index('--') + 1:]; os.makedirs(dst, exist_ok=True)
for n in names:
    for k in ('albedo', 'albedo2', 'normal', 'orm', 'glow', 'fire'):
        if not os.path.exists(f'{src}/{n}_{k}.npy'): continue
        x = np.load(f'{src}/{n}_{k}.npy')
        if x.ndim == 2: x = np.repeat(x[..., None], 3, 2)
        if k.startswith('albedo') and os.path.exists(f'{src}/{n}_{k.replace("albedo", "alpha")}.npy'): x = np.dstack([x, np.load(f'{src}/{n}_{k.replace("albedo", "alpha")}.npy')])
        x = np.ascontiguousarray(x); s = oiio.ImageSpec(x.shape[1], x.shape[0], x.shape[2], 'uint8'); s.attribute('png:compressionLevel', 7); s.attribute('oiio:UnassociatedAlpha', 1); f = f'{dst}/{n}_{k}.png'; o = oiio.ImageOutput.create(f); o.open(f, s); o.write_image(x); o.close(); print('PNG', f, x.shape, round(os.path.getsize(f) / 1e6, 1), 'MB')
