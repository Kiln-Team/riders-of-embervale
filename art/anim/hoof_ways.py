#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Where the hooves are in the clips in which a wild horse goes somewhere by itself, straight out of the clips' own file: python3 art/anim/hoof_ways.py

It writes tests/WarHorse.Tests/hooves.json. There the C# moves a body as src/Wild/WildWalk.cs tells it to and looks whether a hoof that is down stays where it is."""
import json
from pathlib import Path

import numpy as np

import glb

ROOT = Path(__file__).resolve().parents[2]
CLIPS = ["startle_left", "startle", "startle_right", "uneasy_left", "uneasy_right", "walk_low"]
TOES = dict(lf="f_toe_L", rf="f_toe_R", lh="r_toe_L", rh="r_toe_R")
FPS = 60


def turned(q, v):
    q = q / np.linalg.norm(q, axis=-1, keepdims=True)
    u, w = q[..., :3], q[..., 3:]
    return v + 2 * np.cross(u, np.cross(u, v) + w * v)


def sole(rest, places, turns):
    """The point under the hoof: straight below its joint as the horse stands at rest, and from there on it goes with the hoof."""
    at, turn = np.array(rest["translation"]), np.array(rest["rotation"])
    under = turned(turn * (-1, -1, -1, 1), np.array([0, -at[1], 0]))
    return places + turned(turns, np.broadcast_to(under, places.shape))


def main():
    doc, blob = glb.read(ROOT / "models" / "warhorse-clips.glb")
    names = [n.get("name") for n in doc["nodes"]]

    out = {}
    for one in doc["animations"]:
        if one["name"] not in CLIPS:
            continue
        ways = {}
        for c in one["channels"]:
            bone, path = names[c["target"]["node"]], c["target"]["path"]
            if path == "scale" or bone not in TOES.values() and bone != "root":
                continue
            s = one["samplers"][c["sampler"]]
            ways[bone, path] = glb.numbers(doc, blob, s["input"], True).ravel(), glb.numbers(doc, blob, s["output"], True)
        for b in TOES.values():  # what stays as at rest the file doesn't say (smaller.py)
            for path in ("translation", "rotation"):
                ways.setdefault((b, path), (np.zeros(1), np.array([doc["nodes"][names.index(b)][path]], float)))
        long = max(float(t[-1]) for t, _ in ways.values())
        at = np.arange(int(round(long * FPS)) + 1) / FPS
        place = {b: np.stack([np.interp(at, t, p[:, i]) for i in range(p.shape[1])], 1) for b, (t, p) in ways.items()}
        assert ("root", "translation") not in place or np.ptp(place["root", "translation"], 0).max() < 1e-5, "the body moves in its own clip"
        # The file has the left at +x, the game and the mod at -x.
        out[one["name"]] = {k: (sole(doc["nodes"][names.index(b)], place[b, "translation"], place[b, "rotation"]) * (-1, 1, 1)).round(4).tolist() for k, b in TOES.items()}
    assert sorted(out) == sorted(CLIPS), sorted(out)
    f = ROOT / "tests" / "WarHorse.Tests" / "hooves.json"
    f.write_text(json.dumps(dict(fps=FPS, clips=out), separators=(",", ":")) + "\n")
    print(f, f.stat().st_size, {k: (len(v["lf"]), v["lf"][0], round(min(p[1] for h in v.values() for p in h), 4)) for k, v in out.items()})


if __name__ == "__main__":
    main()
