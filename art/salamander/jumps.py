# SPDX-License-Identifier: MIT
"""Looks for jumps no sheet of pictures shows: how much a point of the skin changes its speed from one picture to the next, in every clip and where one clip goes over into another.

  python3 art/salamander/jumps.py <clay.npz> [clip,clip] [--most 4.5]        metres a second; prints the clips over it, worst first, with the second and the place at rest"""
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit import clips, make  # noqa: E402
from kit.film import beside  # noqa: E402

JOINS = [("cool_in", "cool_rest"), ("cool_rest", "cool_rest"), ("cool_watch", "cool_low"), ("cool_watch", "cool_flare"), ("cool_flare", "cool_rest"), ("shield_in", "shield"), ("shield", "shield_out"), ("updraft_in", "updraft"), ("updraft", "updraft_out"), ("climb_in_air", "climb_idle")]


def points(path):
    parts, names = beside.flesh(path)
    P, F, J, W, _ = parts["clay"] if "clay" in parts else next(iter(parts.values()))
    i = np.arange(0, len(P), 17)
    return np.c_[P[i], np.ones(len(i))], J[i], W[i], names


def one(job):
    clip, clay = job
    rig = make.rig_of("salamander", pack=make.ROOT / "packs/heights")
    P, J, W, names = points(clay)
    M, (vx, vz, turn), loop = beside.moves(rig, clip, names)
    if clip == "still" or clip in rig.animal.get("poses", {}):
        return None
    X = np.einsum("fpkij,pk,pj->fpi", M[:, J], W, P)[..., :3]
    if loop:
        X = np.concatenate([X, X[1:3]])
    a = np.linalg.norm(np.diff(X, n=2, axis=0), axis=2) * 60
    k, p = np.unravel_index(a.argmax(), a.shape)
    return clip, float(a[k, p]), (k + 1) / 60, np.round(P[p, :3], 1).tolist(), X[0], X[-3 if loop else -1]


def main():
    clay, most = sys.argv[1], float(sys.argv[sys.argv.index("--most") + 1]) if "--most" in sys.argv else 4.5
    rig = make.rig_of("salamander", pack=make.ROOT / "packs/heights")
    names = sys.argv[2].split(",") if len(sys.argv) > 2 and sys.argv[2][0] != "-" else list(clips.of(rig))
    with ProcessPoolExecutor(6) as pool:
        found = {q[0]: q for q in pool.map(one, [(n, clay) for n in names]) if q}
    for n, a, t, p, *_ in sorted(found.values(), key=lambda q: -q[1]):
        if a > most:
            print(f"{n:16} {a:6.1f} m/s at {t:.2f} s, place {p}")
    for x, y in JOINS:
        if x in found and y in found:
            d = np.linalg.norm(found[x][5] - found[y][4], axis=1)
            print(f"{x} -> {y}: {d.max() * 100:.1f} cm apart")
    print(len(found), "clips; middle of their worst", round(float(np.median([q[1] for q in found.values()])), 1), "m/s")


if __name__ == "__main__":
    main()
