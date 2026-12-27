#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Write what a rider shows while they aim (art/poses/clip_rider_saddle_aims*.bin: the seats, for rider_clips.py; assets/poses/clip_rider_saddle_aim_*.bin: the holds, the turns and the casts) on the player's skeleton: art/anim/aiming.py.

It starts from the riding clips as they lie in art/poses, so run it again after make_rider_pose.py. From the game it reads the player's skeleton, nothing else.

    KILN_CANDIDATE_ROOT=<Kiln checkout> KILN_GAME_DIR=<game or server folder, only read> python3 art/make_aim_pose.py [--out DIR]
"""
import argparse
import json
import math
import os
import sys
from pathlib import Path

import numpy as np

import make_rider_pose as base
import aiming
import rider

POSES = base.ROOT / "assets" / "poses"                         # what lies over another clip ships as it is
NOTHING = (0.0, 0.0, 0.0)                                     # a layer's size is added too: 0 leaves the body as big as it is


def riding(name, default):
    from kfc import anim
    clip = anim.parse((base.WHOLE / f"clip_rider_{name}.bin").read_bytes())
    out = []
    for i in range(clip.frame_count + 1):
        q, t, _ = anim.sample_frame(clip, float(i), default)
        out.append(([rider.mat(np.array(x) / np.linalg.norm(x)) for x in q], np.array(t)))
    return out


def write(path, frames, default, key, size, loop):
    """The file, and how far it is off what was meant (degrees, mm), joint by joint."""
    from kfc import anim
    n = len(frames[0][0])
    data = anim.build(anim.encode([([rider.quat(m).tolist() for m in L], t.tolist(), size or [NOTHING] * n) for L, t in frames], default, key, fps=base.FPS, loop=loop, rot_tol=0.00007, pos_tol=0.00004))
    back = anim.parse(data)
    assert anim.build(back) == data and back.hierarchy_hash == key and back.joint_count == n
    deg = mm = 0.0
    for i in range(0, len(frames), 5):
        q, t, _ = anim.sample_frame(back, float(i), default)
        mm = max(mm, 1000 * np.abs(np.array(t) - frames[i][1]).max())
        deg = max(deg, max(math.degrees(2 * math.asin(min(1.0, np.linalg.norm(rider.mat(np.array(x) / np.linalg.norm(x)) - y) / math.sqrt(8)))) for x, y in zip(q, frames[i][0])))
    assert deg < .1 and mm < .5, f"{path.name}: the file is {deg:.3f} degrees / {mm:.2f} mm off"
    path.write_bytes(data)
    return len(data)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", help="write all of it there")
    a = ap.parse_args()
    game = os.environ.get("KILN_GAME_DIR") or sys.exit("Set KILN_GAME_DIR to the game's or the server's folder (it is only read).")
    out, whole = (Path(a.out),) * 2 if a.out else (POSES, base.WHOLE)
    for d in (out, whole):
        d.mkdir(parents=True, exist_ok=True)
    default, parents, key = base.skeleton(game)
    body = rider.Body(default[0], default[1], parents)
    ones = [tuple(s) for s in default[2]]
    clips = {n: riding(n, default) for n in {source for source, _ in aiming.SEATS.values()}}
    rest = clips["saddle"][0]
    total, seats = 0, {}
    for name, (source, third) in aiming.SEATS.items():
        seats[name] = frames = aiming.seat(body, clips[source], rest, name)
        first, last = (body.fk(*frames[i])[1] for i in (0, -1))
        assert max(np.abs(x - y).max() for x, y in zip(first, last)) < 1e-4, f"{name}: the loop does not close"
        total += write(whole / f"clip_rider_{name}.bin", frames, default, key, ones, True)
    worst = dict(aim=0.0, hand=0.0)
    for name, (weapon, aside, up) in aiming.CLIPS.items():
        L, t, off = aiming.solve(body, rest, weapon, aside, up)
        assert off["hand"] < .003, f"{name}: a hand is {off['hand'] * 1000:.0f} mm off the weapon"
        hold = aiming.over(body, rest, (L, t))
        y0, p0, l0, r0 = aiming.points(body, L, t)
        for seat in ("saddle_aims", "saddle_aims_trot_0", "saddle_aims_canter_left_0", "saddle_aims_gallop_1", "saddle_aims_gallop_right_2", "saddle_aims_jump"):
            for f in seats[seat][::12]:
                y, p, l, r = aiming.points(body, *aiming.laid(hold, f))
                worst["aim"] = max(worst["aim"], abs((y - y0 + 180) % 360 - 180) * math.cos(math.radians(p0)), abs(p - p0))
                worst["hand"] = max(worst["hand"], 1000 * abs(np.linalg.norm(l - r) - np.linalg.norm(l0 - r0)))
        total += write(out / f"clip_rider_{name}.bin", [hold] * 31, default, key, None, True)
    for name, aside in aiming.TURNING.items():
        total += write(out / f"clip_rider_{name}.bin", [aiming.over(body, rest, aiming.twist(body, rest, aside))] * 31, default, key, None, True)
    longest = 0
    for name, what in aiming.CASTING.items():
        frames, off = aiming.cast(body, rest, *what)
        assert off["hand"] < .003, f"{name}: a hand is {off['hand'] * 1000:.0f} mm off its place"
        size = write(out / f"clip_rider_{name}.bin", frames, default, key, None, True)
        total, longest = total + size, max(longest, size)
    assert worst["aim"] < 16 and worst["hand"] < 1, worst
    nothing = [np.eye(3) for _ in range(body.n)], np.zeros((body.n, 3))
    total += write(out / f"clip_rider_{aiming.LOWER}.bin", [nothing] * 31, default, key, None, True)
    names = [*aiming.CLIPS, *aiming.TURNING, *aiming.CASTING, aiming.LOWER]
    print(json.dumps(dict(seats=len(aiming.SEATS), holds=len(aiming.CLIPS), turns=len(aiming.TURNING), casts=len(aiming.CASTING), longestCast=longest, bytes=total, weaponOffAtAnyPaceDegrees=round(worst["aim"], 1), handsApartMm=round(worst["hand"], 2))))
    if not a.out:
        entries(base.ROOT / "assets" / "assets.json", names)


def entries(path, names):
    """Their entries in assets/assets.json, where they stood."""
    doc = json.loads(path.read_text())
    files = {f"poses/clip_rider_{n}.bin": base.guid(n) for n in names}
    kept = [e for e in doc["entries"] if not e["file"].startswith("poses/")]
    at = next((i for i, e in enumerate(doc["entries"]) if e["file"].startswith("poses/")), len(kept))
    doc["entries"] = kept[:at] + [{"kind": "resource", "guid": g, "type": "keen::JointAnimation", "part": 0, "file": f, "mode": "new"} for f, g in sorted(files.items())] + kept[at:]
    path.write_text(json.dumps(doc, indent=2) + "\n")


if __name__ == "__main__":
    main()
