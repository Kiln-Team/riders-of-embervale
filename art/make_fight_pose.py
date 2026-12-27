#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Write how a rider strikes and wards off (art/poses/clip_rider_saddle_hit_*.bin, for rider_clips.py) on the player's skeleton: art/anim/fighting.py has the moves, this writes and checks them.

It starts from the riding clip as it lies in art/poses, so run it again after make_rider_pose.py. From the game it reads the player's skeleton, and how much of each joint the game's own layer over
the upper body lets through: neither ends up in a file here but as our own poses, drawn so much further.

    KILN_CANDIDATE_ROOT=<Kiln checkout> KILN_GAME_DIR=<game or server folder, only read> python3 art/make_fight_pose.py [--out DIR]
"""
import argparse
import json
import math
import os
import sys
import types
from pathlib import Path

import numpy as np

import make_aim_pose as aim
import make_rider_pose as base
import fighting
import rider

UPPER = "7e153eab-d5b4-4246-a7f4-810e8205b5ca"               # the game's mask of the machine a wand's swing lies in
KIND = "clip_rider_saddle_hit"


def mask(game, joints):
    """How much of each joint's turn that layer gives."""
    from kfc.archive import ResourceKey
    from kfc.blob import Decoder
    from kfc.cli import Ctx
    c = Ctx(types.SimpleNamespace(game=game, exe=None))
    h = c.type_hash("keen::anim_graph::BoneMaskResource")
    gives = np.zeros(joints)
    for e in Decoder(c.types).decode(h, c.kfc.read(ResourceKey(UPPER, h, 0)))["entries"]:
        if e["boneIndex"] < joints:
            gives[e["boneIndex"]] = e["weight"]
    assert gives[1] == 0 and gives[rider.ARM[1][5]] == 1 and gives[rider.ARM[-1][5]] == 1, "the game's mask of the upper body is another one now"
    return gives


def over(body, rest, drawn, gives):
    """What the game makes of it over the seat: turns by the mask, places in each joint's own space."""
    (A, _), (B, _) = body.fk(*rest), body.fk(*drawn)
    W = [rider.rmix(a, b, g) for a, b, g in zip(A, B, gives)]
    return body.fk([W[j] if body.par[j] < 0 else W[body.par[j]].T @ W[j] for j in range(body.n)], rest[1] + (drawn[1] - rest[1]) * gives[:, None])


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=str(base.WHOLE))
    a = ap.parse_args()
    game = os.environ.get("KILN_GAME_DIR") or sys.exit("Set KILN_GAME_DIR to the game's or the server's folder (it is only read).")
    out = Path(a.out)
    out.mkdir(parents=True, exist_ok=True)
    default, parents, key = base.skeleton(game)
    body = rider.Body(default[0], default[1], parents)
    ones = [tuple(s) for s in default[2]]
    rest, gives = aim.riding("saddle", default)[0], mask(game, body.n)
    total, worst, names = 0, dict(turn=0.0, hand=0.0, shaft=0.0), []
    for name, move in fighting.MOVES.items():
        meant, off = fighting.frames(body, rest, move)
        drawn = [fighting.through(body, rest, p, gives) for p in meant]
        for i in range(0, len(meant), 3):
            (W, P), (X, Q) = body.fk(*meant[i]), over(body, rest, drawn[i], gives)
            worst["turn"] = max(worst["turn"], max(math.degrees(2 * math.asin(min(1.0, np.linalg.norm(x - y) / math.sqrt(8)))) for x, y in zip(W, X)))
            for s in (1, -1):
                worst["hand"] = max(worst["hand"], 1000 * np.linalg.norm(P[rider.ARM[s][5]] - Q[rider.ARM[s][5]]))
            if move.two and move.own(i / fighting.FPS) == 1:
                worst["shaft"] = max(worst["shaft"], 1000 * max(o[1] for o in off[i].values()))
        total += aim.write(out / f"{KIND}_{name}.bin", drawn, default, key, ones, False)
        names.append(f"saddle_hit_{name}")
    assert worst["turn"] < .1 and worst["hand"] < 1 and worst["shaft"] < 10, worst
    print(json.dumps(dict(blows=len(names), bytes=total, worst={k: round(v, 3) for k, v in worst.items()}, wrote=str(out))))


if __name__ == "__main__":
    main()
