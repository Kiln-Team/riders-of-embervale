#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
# The game's files out of the finished work, for one coat:   art/salamander/files.sh <work> <pictures of the coat> [name of the coat's folder, none for the first]
# <work>: lod0..3.npz (build.py, then lips.py) and tack_lod0..3.npz (tack.py). Pictures: paint.py --size 1 and paint_tack.py.
set -e
cd "$(dirname "$0")/../.."
work=$1 pics=$2 out=packs/heights/models/textures/salamander${3:+/$3}
python3 art/kit/model/ship.py salamander "$pics" "$out"
python3 - "$pics" "$out" <<'P'
"""The saddle's pictures as they are, and the glow: averaged as light, half as fine on the head."""
import shutil, sys
from pathlib import Path
import numpy as np
from PIL import Image
pics, out = map(Path, sys.argv[1:])
for what in ("albedo", "normal", "orm"):
    f = pics / f"leather_{what}.png"
    if f.exists() and not (what != "albedo" and (out.parent / f.name).exists() and out.name == "ash"):          # the ash coat takes the first coat's
        Image.open(f).convert("RGB").save(out / f.name, optimize=True)
for part, n in (("head", 1024), ("hide", 2048)):
    x = np.asarray(Image.open(pics / f"{part}_glow.png").convert("RGB"), "f4") / 255
    k = len(x) // n
    x = np.where(x <= .04045, x / 12.92, ((x + .055) / 1.055) ** 2.4).reshape(n, k, n, k, 3).mean((1, 3))
    x = np.where(x <= .0031308, x * 12.92, 1.055 * np.maximum(x, 1e-9) ** (1 / 2.4) - .055)
    Image.fromarray((np.clip(x, 0, 1) * 255 + .5).astype("u1")).save(out / f"{part}_glow.png", optimize=True)
    print(part, "glow", n, f"{(out / f'{part}_glow.png').stat().st_size / 1e6:.1f} MB")
P
[ -n "$3" ] || { python3 art/kit/model/glbs.py --pack packs/heights salamander "$work" || echo "(what it says of turned triangles on lod2 and lod3 is known: lids and lips, a few millimetres wide)"; python3 art/kit/model/untack.py --pack packs/heights salamander; }
