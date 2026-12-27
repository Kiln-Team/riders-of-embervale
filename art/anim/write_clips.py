#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Builds every clip and writes models/warhorse-clips.glb (the skeleton and the clips, no mesh), models/footfalls.json and models/warhorse.measurements.json.

  python3 art/anim/write_clips.py [--model models/warhorse.glb] [--names walk,trot] [--npz DIR]"""
import argparse
import json
from pathlib import Path

import clips as C
import rig as R
from kit.writer import check, footfalls, write

ROOT = Path(__file__).resolve().parents[2]
COMMENT = ("Made by art/anim/write_clips.py. Seconds from the start of each clip at playback speed 1; divide by the state's speed in blocks/animations.json. "
           "pos: where, in the game's axes from the entity's origin (x to the horse's right, y up, z forward), metres. strength 0 to 1. lf rf lh rh: near fore, off fore, near hind, off hind.")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--model", default=str(ROOT / "models" / "warhorse.glb"))
    ap.add_argument("--out", default=str(ROOT / "models"))
    ap.add_argument("--names", default=",".join(C.NAMES))
    a = ap.parse_args()
    rig = R.Rig(a.model)
    built = C.build_all(a.model, a.names.split(","))
    out = Path(a.out)
    out.mkdir(parents=True, exist_ok=True)
    write(a.model, str(out / "warhorse-clips.glb"), built, rig, "art/anim/write_clips.py")
    check(str(out / "warhorse-clips.glb"), built, rig)
    (out / "footfalls.json").write_text(json.dumps(footfalls(built, rig, COMMENT), indent=1) + "\n", encoding="utf-8")
    print(f"{len(built)} clips, {(out / 'warhorse-clips.glb').stat().st_size / 1e6:.1f} MB")


if __name__ == "__main__":
    main()
