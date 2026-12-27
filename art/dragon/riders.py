#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Writes models/dragon-rider-clips.glb, the poses of whoever sits on the dragon, and their step in assets/cook.json: what art/rider_clips.py does for those on a horse, in a file of its own,
so that no pose of theirs is ever written again for hers. Run it after art/dragon/game.py install and after new poses in art/dragon/rider (clip_rider_dragon_*.bin, for the player's skeleton as it is today).

    KILN_CANDIDATE_ROOT=<Kiln checkout> KILN_GAME_DIR=<game or server folder, only read> python3 art/dragon/riders.py

A pose's origin is under the seat, in the frame of her joint that carries the rider (src/Dragon/Ride/DragonMeasures.cs). In the game it goes by src/Dragon/Ride/DragonPoses.cs."""
import json
import os
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import make_rider_pose as base
import rider_clips as R

POSES, OUT, PREFIX = Path(__file__).resolve().parent / "rider", base.ROOT / "models" / "dragon-rider-clips.glb", "rider_dragon_"
SKELETON, NOTE = "dragon_rider_skeleton", "Written by art/dragon/riders.py; don't edit by hand."
GROUP = "dragonrider."                                          # what the clips are called in the recipe


def main():
    default, parents, _ = base.skeleton(os.environ.get("KILN_GAME_DIR") or sys.exit("Set KILN_GAME_DIR to the game's or the server's folder (it is only read)."))
    rest = R.body(R.turns(np.array(default[0], float))[None], np.array(default[1], float)[None], parents)
    clips, placed = {}, set()
    for file in sorted(POSES.glob("clip_*.bin")):
        name = file.stem[len("clip_"):]
        assert name.startswith(PREFIX), name
        L, t, loop, over = R.load(file, default)
        assert not over, name
        placed |= set(np.nonzero(np.abs(t - np.array(default[1])).max((0, 2)) > 2e-5)[0].tolist())
        W, P = R.body(L, t, parents)
        clips[name] = W @ np.swapaxes(rest[0], -1, -2), P - rest[1], loop
    placed = sorted(placed)
    moves = [j for j in range(len(parents)) if j in placed or any(np.abs(W[:, j] - (W[:, parents[j]] if parents[j] >= 0 else np.eye(3))).max() > R.STILL for W, *_ in clips.values())]
    f = R.File(R.tree(clips, moves, placed))
    for name, (W, P, _) in clips.items():
        f.add(name, W, P, placed)
    f.write(OUT)
    made = R.step({n: (loop, False) for n, (*_, loop) in clips.items()}, moves, placed) | {"comment": NOTE, "skeleton": f"@{SKELETON}", "gltf": f"../models/{OUT.name}"}
    made["clips"] = {f"{GROUP}{n[len(PREFIX):]}": {"animation": n, **c} for n, c in made["clips"].items()}
    doc = json.loads(R.COOK.read_text(encoding="utf-8"))
    doc["inputs"] = doc["inputs"] | {SKELETON: R.PLAYER["player_skeleton"]}
    steps = [s for s in doc["steps"] if s.get("skeleton") != made["skeleton"]]
    # Before her own two: art/dragon/game.py puts those behind all other clips, so neither script moves what the other wrote.
    at = next(i for i, s in enumerate(steps) if s.get("tool") == "animcook" and s.get("op") == "skeleton" and s.get("name") == "dragon")
    doc["steps"] = steps[:at] + [made] + steps[at:]
    R.COOK.write_text(json.dumps(doc, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(json.dumps({"poses": {n: round((len(W) - 1) / base.FPS, 3) for n, (W, *_) in clips.items()}, "joints": len(moves), "placed": placed, "bytes": OUT.stat().st_size}))


if __name__ == "__main__":
    main()
