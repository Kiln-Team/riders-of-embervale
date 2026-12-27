#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Writes models/dragon-finish-player-clips.glb, whoever finishes the dragon, and its step in assets/cook.json: what riders.py does for those who sit on her, in a file of its own, so that neither changes the other's.
First the clip itself and the table of the place it is written against, out of what art/dragon/finisher.py made:

    export KILN_CANDIDATE_ROOT=<Kiln checkout> KILN_GAME_DIR=<game or server folder, only read>
    python3 art/dragon/finishers.py clip <folder with player.npz> && python3 art/dragon/finishers.py

In the game it is a state of the player's graph like the climb onto her (src/Dragon/Ride/DragonPoses.cs); the place goes by src/Dragon/Hunt/FinishWay.Made.cs."""
import sys

import numpy as np

import riders

FPS, STANDS = 60, 2.1                                           # from STANDS on the place is still (FinishWay.Stands)
riders.POSES, riders.OUT = riders.Path(__file__).resolve().parent / "finisher", riders.base.ROOT / "models" / "dragon-finish-player-clips.glb"
riders.SKELETON, riders.NOTE = "dragon_finish_skeleton", "Written by art/dragon/finishers.py; don't edit by hand."

MADE = """// SPDX-License-Identifier: MIT
// Made by art/dragon/finisher.py: change it there.
namespace WarHorse;

internal sealed partial class FinishWay
{
    /// <summary>The place their clip is written against, from the clip's first second on: metres to her right and ahead of her root, on flat ground, and which way they look, in degrees to the right of hers.</summary>
    private static readonly (float X, float Z, float Looks)[] s_made =
    [
%s
    ];
    /// <summary>Seconds from one of them to the next.</summary>
    internal const double MadeEvery = 0.1;
}
"""


def table(way):
    """The place as the mod reads it: every tenth of a second until it stands still."""
    rows = [f"({x:.3f}f, {z:.3f}f, {a:.1f}f)," for x, z, a in way[:round(STANDS * FPS) + 1:round(FPS / 10)]]
    return MADE % "\n".join("        " + " ".join(rows[i:i + 6]) for i in range(0, len(rows), 6))


def local(X, way):
    """The joints in `root` metres of hers -> against their own moving place, which is joint 0: it stands still in the clip."""
    a, T = np.radians(way[:, 2]), np.tile(np.eye(4), (len(X), 1, 1))
    T[:, 0, 0], T[:, 0, 2], T[:, 2, 0], T[:, 2, 2], T[:, 0, 3], T[:, 2, 3] = np.cos(a), np.sin(a), -np.sin(a), np.cos(a), way[:, 0], way[:, 1]
    out = np.linalg.inv(T)[:, None] @ X
    out[:, 0] = np.eye(4)
    return out


def clip(folder):
    from tumble import as_file
    z = np.load(f"{folder}/player.npz")
    default, parents, key = riders.base.skeleton(riders.os.environ["KILN_GAME_DIR"])
    X = local(z["W"].astype(float), z["way"])[:round(float(z["end"]) * FPS) + 1]
    riders.POSES.mkdir(exist_ok=True)
    size, off = as_file(X, default, parents, key, riders.POSES / "clip_rider_dragon_finish.bin")
    (riders.base.ROOT / "src/Dragon/Hunt/FinishWay.Made.cs").write_text(table(z["way"]), encoding="utf-8")
    print(f"{len(X)} pictures, {size} bytes, {off:.2f} mm off")


if __name__ == "__main__":
    clip(sys.argv[2]) if sys.argv[1:2] == ["clip"] else riders.main()
