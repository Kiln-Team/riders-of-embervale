# SPDX-License-Identifier: MIT
"""The baked numbers as the game's pictures: what no ray has hit takes the nearest place that was hit.   python3 art/kit/model/pictures.py <work> <out> <name> [group ...]
<out>/<name>_<group>_albedo.png, _normal.png (green up), _orm.png (occlusion, roughness, 0)"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt

work, out, name = Path(sys.argv[1]), Path(sys.argv[2]), sys.argv[3]
out.mkdir(parents=True, exist_ok=True)
for g in sys.argv[4:] or sorted({p.name.split(".")[0] for p in work.glob("*.colour.npy")}):
    A = {k: np.load(work / f"{g}.{k}.npy").astype("f4") for k in ("colour", "normal", "rough", "ao")}
    hit = (A["colour"][..., 3] > .5) & (A["normal"][..., 3] > .5) & (A["normal"][..., 2] > .2)
    i, j = distance_transform_edt(~hit, return_distances=False, return_indices=True)
    A = {k: v[i, j, :3][::-1] for k, v in A.items()}
    c = np.clip(A["colour"], 0, 1)
    c = np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)
    save = lambda x, what: Image.fromarray((np.clip(x, 0, 1) * 255 + .5).astype("u1")).save(out / f"{name}_{g}_{what}.png", compress_level=4)
    save(c, "albedo"), save(A["normal"], "normal")
    save(np.stack([.25 + .75 * A["ao"][..., 0], A["rough"][..., 0], 0 * A["ao"][..., 0]], -1), "orm")
    print(g, f"hit {hit.mean():.2f}, albedo mean {A['colour'].mean((0, 1)).round(3)}, rough {A['rough'][..., 0].mean():.2f}, ao {A['ao'][..., 0].mean():.2f}", flush=True)
