# SPDX-License-Identifier: MIT
"""Writes the rider's poses in the air (art/poses/clip_rider_saddle_air_*.bin) from the seats of seat.py, the way art/make_rider_pose.py writes those on the ground. Then run art/rider_clips.py.

    HORSE=<export of cfb1987> KILN_CANDIDATE_ROOT=<Kiln checkout> KILN_GAME_DIR=<game folder, only read> python3 write_seats.py

A pose can't blend by `turn` and `climb` as the animal does, so a look has up to five: straight on, in the sharpest turn to either side, in the steepest climb and dive. src/AirLooks.cs says which one is shown when.
From the game this reads the player's skeleton and its hash, as the horse's script does; no animation of the game goes in."""
import json
import os
import sys
from pathlib import Path

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE]
import fly
import rider
import seat

ROOT = Path(fly.horsekit.ROOT); sys.path.insert(0, str(ROOT / 'art'))
import make_rider_pose as horse

FPS, STAYS = fly.FPS, 1.0                                          # seconds a move that plays once goes on in its last frame: every pose repeats, and one that is a step late must not begin again
LOOKS = dict(glide='glide', flap='flap', hard='flap_hard', hover='hover', brake='brake', stoop='stoop')
MOVES = dict(takeoff='takeoff', landing='landing', offrun='takeoff_run', downrun='touchdown_run', surge='surge_up', again='surge_up', leap='leap_fly', struck='hit_air', struck_again='hit_air', crash='crash', crash_down='crash_down', wateroff='water_off', waterin='water_in', roll_left='roll_left', roll_right='roll_right')      # the strong beat and the blow twice, like their states: a pose that is already shown can't begin again
ONCE = ('takeoff', 'landing', 'surge', 'again', 'leap', 'struck', 'crash', 'wateroff', 'waterin', 'roll')
WAYS = {'': (0, 0), '_left': (-1, 0), '_right': (1, 0), '_up': (0, 1), '_down': (0, -1)}
DEEP = {'': (0, -1), '_left': (-1, -1), '_right': (1, -1)}          # the fast dive: they lie on the neck from the first moment to the last


def names():
    """pose -> clip of the animal"""
    out = {f'saddle_air_{n}{w}': fly.names(s)[at] for n, s in LOOKS.items() for w, at in (DEEP if s == 'stoop' else WAYS).items() if at in fly.names(s)}; return out | {f'saddle_air_{n}': c for n, c in MOVES.items()}


def write(name, W, default, parents, key):
    from kfc import anim
    n = len(parents); W = W.copy(); W[:, :, :3, 3] -= rider.ATTACH; ones = [tuple(s) for s in default[2]]; frames = []
    for w in W:
        R = [w[i, :3, :3] if p < 0 else w[p, :3, :3].T @ w[i, :3, :3] for i, p in enumerate(parents)]; t = [w[i, :3, 3] if p < 0 else w[p, :3, :3].T @ (w[i, :3, 3] - w[p, :3, 3]) for i, p in enumerate(parents)]; frames.append((np.array([rider.quat(m) for m in R]), np.array(t)))
    data = anim.build(anim.encode([(q.tolist(), t.tolist(), ones) for q, t in frames], default, key, fps=FPS, loop=True, rot_tol=0.00007, pos_tol=0.00004)); back = anim.parse(data); assert anim.build(back) == data and back.hierarchy_hash == key and back.joint_count == n
    body = rider.Body(default[0], default[1], parents); deg = mm = 0.
    for i in range(0, len(frames), 3):                             # what the file says against what was meant, through the whole chain
        q, t, _ = anim.sample_frame(back, float(i), default); A, P = body.fk([rider.mat(np.array(x) / np.linalg.norm(x)) for x in q], np.array(t)); A = np.array(A); mm = max(mm, 1000 * float(np.abs(np.array(P) - W[i, :, :3, 3]).max())); deg = max(deg, float(np.degrees(2 * np.arcsin(np.clip(np.linalg.norm(A - W[i, :, :3, :3], axis=(1, 2)) / 8 ** .5, 0, 1))).max()))
    assert deg < .1 and mm < .5, (name, deg, mm); (horse.WHOLE / f'clip_rider_{name}.bin').write_bytes(data); return dict(name=name, guid=horse.guid(name), seconds=round((len(frames) - 1) / FPS, 4), bytes=len(data), errorDegrees=round(deg, 3), errorMm=round(mm, 2))


def main():
    default, parents, key = horse.skeleton(os.environ.get('KILN_GAME_DIR') or sys.exit(__doc__)); poses = names(); W = seat.ready(list(poses.values()))
    for name, clip in poses.items():
        w = W[clip]
        if name.split('_')[2] in ONCE:
            w = np.concatenate([w, np.repeat(w[-1:], round(STAYS * FPS), 0)])
        else:
            assert np.abs(w[0] - w[-1]).max() < 1e-4, (name, 'the loop does not close')
        print(json.dumps(write(name, w, default, parents, key)))


if __name__ == '__main__':
    main()
