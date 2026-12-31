#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""The pictures of one coat for the stable's window and the panel in the corner: its head on a plate in the coat's colours, as the horses have it.

  python3 art/kit/portrait.py KEY COAT PICTURE.png

PICTURE is the head with nothing behind it (transparent, square, 512 pixels or more), from the side and a little from the front, looking to the picture's right or left as the others do.
The plate's cloth and metal are the coat's "plate" in mounts/drafts/KEY.code.json: ["#5a3a2a", "#c9a45c"]. Writes icons/portraits/COAT.png and -small.png, icons/hud/COAT.png and -small.png."""
import argparse
import json
import runpy
import sys
import tempfile
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
sys.dont_write_bytecode = True


def script(file, *argv):
    """One of the horses' own scripts, on a folder with nothing in it but what is asked for."""
    before, sys.argv = sys.argv, [str(file), *map(str, argv)]
    try:
        return runpy.run_path(str(file))
    finally:
        sys.argv = before


def main(key, coat, picture, pack=ROOT):
    code = json.loads((pack / f"mounts/drafts/{key}.code.json").read_text(encoding="utf-8"))
    cloth, metal = next(c for c in code["coats"] if c["key"] == coat)["plate"]
    head = Image.open(picture)
    if head.mode != "RGBA" or head.width != head.height or head.width < 512 or head.getchannel("A").getextrema()[0] != 0:
        sys.exit(f"{picture}: a square picture of 512 pixels or more with nothing behind the head is needed, this one is {head.size}, {head.mode}")
    with tempfile.TemporaryDirectory() as at:
        there = Path(at) / "icons" / "portraits"
        there.mkdir(parents=True)
        frame = script(ROOT / "art/portraits/frame.py", at, at)              # an empty folder: it frames nothing, and we have its plate
        whole = frame["plate"](str(picture), cloth, metal, .985, False)
        whole.save(there / f"{coat}.png", optimize=True)
        script(ROOT / "art/portraits/hud.py", at)
        small = Image.open(ROOT / "icons/portraits/pegasus-small.png").size
        for folder in ("portraits", "hud"):
            (pack / "icons" / folder).mkdir(parents=True, exist_ok=True)
        whole.save(pack / f"icons/portraits/{coat}.png", optimize=True)
        whole.resize(small, Image.LANCZOS, reducing_gap=3).save(pack / f"icons/portraits/{coat}-small.png", optimize=True)
        for name in (f"{coat}.png", f"{coat}-small.png"):
            Image.open(Path(at) / "icons" / "hud" / name).save(pack / "icons" / "hud" / name, optimize=True)
    print(f"{coat}: icons/portraits and icons/hud, two pictures each")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("key")
    parser.add_argument("coat")
    parser.add_argument("picture")
    parser.add_argument("--pack", type=Path, default=ROOT)
    main(**vars(parser.parse_args()))
