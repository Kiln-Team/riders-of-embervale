# SPDX-License-Identifier: MIT
"""The baked pictures as they go into the package: smaller, by the names of their materials.   python3 art/kit/model/ship.py <key> <pictures> <out>   (sizes: SIZES in art/<key>/model.py)"""
import importlib.util
import sys
from pathlib import Path

import numpy as np
from PIL import Image

key, pics, out = sys.argv[1], Path(sys.argv[2]), Path(sys.argv[3])
spec = importlib.util.spec_from_file_location("m", Path(__file__).resolve().parents[2] / key / "model.py")
m = importlib.util.module_from_spec(spec)
spec.loader.exec_module(m)
out.mkdir(parents=True, exist_ok=True)
for part, n in m.SIZES.items():
    for what in ("albedo", "normal", "orm"):
        f = next(p for p in (pics / f"{key}_{part}_{what}.png", pics / f"{part}_{what}.png") if p.exists())
        x = np.asarray(Image.open(f).convert("RGB"), "f4") / 255
        k = len(x) // n
        if k > 1:
            x = np.where(x <= .04045, x / 12.92, ((x + .055) / 1.055) ** 2.4) if what == "albedo" else x * 2 - 1 if what == "normal" else x
            x = x.reshape(n, k, n, k, 3).mean((1, 3))
            if what == "normal":
                x = x / np.maximum(np.linalg.norm(x, axis=-1, keepdims=True), 1e-6) * .5 + .5
            if what == "albedo":
                x = np.where(x <= .0031308, x * 12.92, 1.055 * np.maximum(x, 0) ** (1 / 2.4) - .055)
        Image.fromarray((np.clip(x, 0, 1) * 255 + .5).astype("u1")).save(out / f"{part}_{what}.png", optimize=True)
        print(part, what, n, f"{(out / f'{part}_{what}.png').stat().st_size / 1e6:.1f} MB", flush=True)
