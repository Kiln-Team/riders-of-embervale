# SPDX-License-Identifier: MIT
"""The red fox's skin takes the colour of the hair that lies over it: at the side of the neck, on the thigh and behind the elbow the skin was white under red hair, and where the hair parts (landing, shake, bow, sitting) white patches showed. Only the picture of
the red coat's skin changes, and that of its face where the face ends under the hair of the neck; the saddled fox and the wild one, at all levels, share them.

  blender -b --factory-startup --python art/fox/skin.py -- HAIR.glb OUTFOLDER          HAIR.glb: fox_wild.glb after tufts.py (it has hair on the back too). A second time changes nothing much"""
import sys
from pathlib import Path

import bpy
import numpy as np

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE.parent), str(HERE)]
import tufts  # noqa: E402
from kit import glb  # noqa: E402

src, to = sys.argv[sys.argv.index("--") + 1:][:2]
light = lambda c: np.where(c < .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)  # noqa: E731
back = lambda c: np.where(c < .0031308, c * 12.92, 1.055 * np.maximum(c, 0) ** (1 / 2.4) - .055)  # noqa: E731
soft = lambda x: np.clip(x, 0, 1) ** 2 * (3 - 2 * np.clip(x, 0, 1))  # noqa: E731

h = tufts.Hair(src)
white, red = (h.pale > .42) & (h.colour.mean(1) > .16), (h.pale < .25) & (h.colour[:, 0] > .10)
TONE = [0.0] * 3                                                                                # the red of the skin that was red already


def paint(part, name):
    prim = next(p for p in h.doc["meshes"][0]["primitives"] if h.doc["materials"][p["material"]]["name"] == part)
    P, U = (glb.numbers(h.doc, h.blob, prim["attributes"][k]).astype(float) for k in ("POSITION", "TEXCOORD_0"))
    F = glb.numbers(h.doc, h.blob, prim["indices"]).reshape(-1, 3).astype(int)
    d, j = tufts.nearest(h.mid, P, 8)
    w = 1 / (d ** 2 + .02 ** 2)
    r, p = (w * red[j]).sum(1), (w * white[j]).sum(1)
    share = np.where((r + p > .5 * w.sum(1)) & (d.min(1) < .12), r / (r + p + 1e-9), 0)                 # how red the hair over this corner of the skin is; 0 at the black legs
    share[(P[:, 2] < -1.05) | ((P[:, 2] > 1.5) & (P[:, 1] > 1.72))] = 0                             # not the tail, not the cheeks
    if part == "face":
        share[(P[:, 2] > 1.5) | (P[:, 1] > 1.66)] = 0

    im = bpy.data.images.load(str(tufts.ROOT / "models/textures/fox" / name))
    wide, high = im.size
    A = np.empty(wide * high * im.channels, "f4")
    im.pixels.foreach_get(A)
    A = A.reshape(high, wide, im.channels)                                                           # its first row is the lowest
    C = light(A[..., :3].astype(float))
    over = np.zeros((high, wide))
    q = np.stack([U[:, 0] % 1 * wide - .5, (1 - U[:, 1] % 1) * high - .5], 1)
    for f in F[share[F].max(1) > .3]:
        a, b, c = q[f]
        det = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        lo, hi = np.floor(q[f].min(0) - 3).astype(int), np.ceil(q[f].max(0) + 4).astype(int)
        if abs(det) < 1e-9 or (hi - lo).max() > 400:
            continue
        lo, hi = np.maximum(lo, 0), np.minimum(hi, [wide, high])
        x, y = np.meshgrid(np.arange(lo[0], hi[0]), np.arange(lo[1], hi[1]))
        v = ((x - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (y - a[1])) / det
        t = ((b[0] - a[0]) * (y - a[1]) - (x - a[0]) * (b[1] - a[1])) / det
        s = np.clip(np.stack([1 - v - t, v, t], -1), 0, None)
        s /= s.sum(-1, keepdims=True)
        far = np.hypot(*(np.moveaxis(s @ q[f], -1, 0) - [x, y]))                                       # up to 3 dots beyond its edge, so that no white line stays between two pieces
        here = over[lo[1]:hi[1], lo[0]:hi[0]]
        np.maximum(here, np.where(far < 3, s @ share[f], 0), out=here)
    pale = C.min(-1) / (C.max(-1) + 1e-6)
    is_white, is_red = (pale > .42) & (C.mean(-1) > .16), (pale < .25) & (C[..., 0] > .10)
    if part == "coat":
        TONE[:] = C[is_red & (over > .8)].mean(0)
    tone, bright = np.array(TONE), C[is_white & (over > .3)].mean()
    m = (soft((over - .35) / .3) * soft((pale - .22) / .2) * (C.mean(-1) > .05))[..., None]
    new = np.clip(tone * (C.mean(-1, keepdims=True) / bright) ** .8, 0, 1)
    A[..., :3] = back(C * (1 - m) + new * m)
    im.pixels.foreach_set(A.astype("f4").ravel())
    im.filepath_raw, im.file_format = str(Path(to).resolve() / name), "PNG"
    im.save()
    print("SKIN", name, (wide, high, im.channels), "dots under red hair", int((over > .5).sum()), "of them white before", int((is_white & (over > .5)).sum()), "| red", tone.round(3).tolist(), "how bright the white was", round(float(bright), 3), "| changed", int((m > .02).sum()))


paint("coat", "coat_albedo.png")
paint("face", "face_albedo.png")
