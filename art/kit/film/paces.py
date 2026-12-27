# SPDX-License-Identifier: MIT
"""One clip of an animal as a scene to draw, gone on and on, with a rider who sits as the description's "seat" has it: for looking at a gait long before there is a whole ride (scene.py).

  python3 art/kit/film/paces.py <key> <clay.npz> <out.npz> --clip walk [--seconds 5] [--side OFF HIGH LOOKS ANGLE AHEAD] [--water] [--bare]

--water: the surface stands where the description's "water" floats the animal ("water" in the file; cpu.py draws none, so with --lid a dull sheet lies there and hides what is under it).
--bare: no rider. --side: metres the camera stands off, how high, how high it looks, degrees across, degrees ahead of the animal's side."""
import argparse
import math
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kit import animal, body, clips  # noqa: E402
from kit.film import figure, scene  # noqa: E402
from kit.space import D, Rx, smooth  # noqa: E402

FPS = 60


def ridden(moves, seat, v):
    """The two moves of a rider made of one piece, for every picture: the legs go with the seat, the back stays half way to upright and leans forward at speed."""
    lean = 12 * min(max((v - 4) / 7, 0), 1)
    hip = np.array(figure.hip(seat))
    n = len(moves)
    up = np.tile(np.eye(4), (n, 1, 1))
    R = moves[:, :3, :3]
    half = .45 * R + .55 * R.mean(0)                                   # what is quick stays with the legs
    u, _, w = np.linalg.svd(half)
    half = u @ w
    k = 6
    P = np.stack([np.roll(half, i, 0) for i in range(-k, k + 1)]).mean(0)      # the clip goes round, so this may too
    u, _, w = np.linalg.svd(P)
    up[:, :3, :3] = u @ w @ Rx(lean)
    up[:, :3, 3] = np.einsum("fab,b->fa", R, hip) + moves[:, :3, 3] - up[:, :3, :3] @ hip
    return up


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("key")
    ap.add_argument("clay")
    ap.add_argument("out")
    ap.add_argument("--clip", default="walk")
    ap.add_argument("--seconds", type=float, default=5)
    ap.add_argument("--side", type=float, nargs=5, default=[12, 1.8, 1.0, 38, 0])
    ap.add_argument("--water", action="store_true")
    ap.add_argument("--lid", action="store_true")
    ap.add_argument("--bare", action="store_true")
    o = ap.parse_args()
    a = animal.load(o.key)
    rig = body.Rig(str(animal.MOUNTS.parent / a["model"]["file"]), a)
    c, clay = clips.of(rig)[o.clip](), dict(np.load(o.clay))
    n = round(o.seconds * FPS)
    m = len(c.frames) - 1
    at = [i % m if c.loop else min(i, m) for i in range(n)]
    v = c.speed[1]
    go = np.arange(n) * v / FPS
    names = [str(x) for x in clay["names"]]
    root = a["skeleton"]["root"]
    over = {n: names[k] if k >= 0 else root for n, k in zip(names, clay["parent"])}

    def held(f, j):
        """A joint the clip says nothing of goes with the one it hangs on."""
        while j not in f:
            j = over[j]
        return f[j]
    B = np.array([[held(c.frames[i], j) for i in at] for j in names])
    parts = {k: x for k, x in clay.items() if "." in k}
    if not o.bare:
        seat = np.array([f["seat"] for f in c.frames[:m]])
        up = ridden(seat, a["seat"], v)
        k = len(names)
        B = np.concatenate([B, [seat[[i % m for i in at]], up[[i % m for i in at]]]])
        P, F = figure.sitting(a["seat"])
        low, high = a["seat"]["dip"][1] + .04, a["seat"]["dip"][1] + .36
        w = np.array([smooth(y, low, high) * (abs(x) < .30 or y > a["seat"]["dip"][1] + .15) for x, y, _ in P])
        parts |= {"rider.P": P, "rider.F": F, "rider.J": np.tile([k, k + 1], (len(P), 1)).astype("i2"), "rider.W": np.stack([1 - w, w], 1).astype("f4"), "rider.colour": (.16, .23, .34)}
        P, F = figure.pad(a["seat"])
        parts |= {"saddle.P": P, "saddle.F": F, "saddle.J": np.full((len(P), 1), k, "i2"), "saddle.W": np.ones((len(P), 1), "f4"), "saddle.colour": (.17, .10, .06)}
    B[:, :, 2, 3] += go
    off, high, looks, angle, ahead = o.side
    r = (90 - ahead) * D
    look = np.stack([np.zeros(n), np.full(n, looks), go], 1)
    eye = look + [math.sin(r) * off, high - looks, math.cos(r) * off]
    side = np.c_[eye, look, np.full(n, angle), np.zeros(n)]
    way = np.stack([np.zeros(n), go, np.zeros(n)], 1)
    s = scene.stones(np.vstack([way + [0, d, 0] for d in (-14, 0, 14)]), np.random.default_rng(4))
    if o.lid:
        y, far = a["water"]["floats"], 400
        s = np.vstack([s[0], [(-far, y, -far), (far, y, -far), (far, y, far), (-far, y, far)]]).astype("f4"), np.vstack([s[1], np.array([(0, 2, 1), (0, 3, 2)]) + len(s[0])]).astype("i4")
    more = {"water": a["water"]["floats"]} if o.water else {}
    np.savez_compressed(o.out, names=np.array(names), bones=B[:, :, :3].transpose(1, 0, 2, 3).astype("f4"), side=side.astype("f4"), eyes=side.astype("f4"), fps=FPS, speed=v, **{"stones.P": s[0], "stones.F": s[1]}, **parts, **more)
    print(o.key, o.clip, n, "pictures at", v, "m/s; the clip lasts", round(c.seconds, 3), "s")


if __name__ == "__main__":
    main()
