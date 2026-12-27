#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Writes models/dragon-thrown-clips.glb, a player whom her blow throws or knocks down, and its step in assets/cook.json: what riders.py does for those who sit on her, in a file of its own,
so that neither changes the other's. First the clips themselves:

    export KILN_CANDIDATE_ROOT=<Kiln checkout> KILN_GAME_DIR=<game or server folder, only read>
    python3 art/dragon/tumble.py art/dragon/thrown bins && python3 art/dragon/fallers.py

In the game they are states of the player's graph (src/Dragon/Hunt/HuntFalls.cs), asked for by the sequences of art/dragon/throws.py."""
import riders

riders.POSES, riders.OUT, riders.PREFIX = riders.Path(__file__).resolve().parent / "thrown", riders.base.ROOT / "models" / "dragon-thrown-clips.glb", "rider_thrown_"
riders.SKELETON, riders.NOTE, riders.GROUP = "dragon_thrown_skeleton", "Written by art/dragon/fallers.py; don't edit by hand.", "thrown."

if __name__ == "__main__":
    riders.main()
