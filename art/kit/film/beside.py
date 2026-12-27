# SPDX-License-Identifier: MIT
"""One movement of an animal with its rider, as the game plays the clip, for a film beside another animal's: the same camera, the same light, the same size.

  python3 art/kit/film/beside.py scorpion walk <clay.npz | model.glb> <out.npz> [--seconds 5] [--clips FILE.glb] [--off 12] [--angle 38] [--looks 1.55] [--high 2.2] [--from 0] [--bare]
  python3 art/kit/film/cpu.py <out.npz> <folder> --size 1280 640                       views: side (straight from its left), eyes (from ahead, three quarters)

Without --clips the clip is made on the spot out of the description (an animal in work); the horse's come out of the file it ships. The animal goes as fast as the clip says; the camera goes along.
The ground has squares of a metre: a foot that slides shows on them."""
import argparse
import json
import math
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kit import clipfile, clips, glb, make  # noqa: E402
from kit.film import sitting  # noqa: E402
from kit.gait import FPS  # noqa: E402
from kit.space import Ry  # noqa: E402

ROOT = Path(__file__).resolve().parents[3]
COLOURS = {"Coat": (.27, .26, .245), "Hoof": (.10, .09, .085), "Mouth": (.2, .1, .09), "Eye": (.03, .025, .02), "Hair": (.12, .11, .10), "Tuft": (.12, .11, .10), "Leather": (.17, .10, .06), "Steel": (.35, .35, .36), "Brass": (.36, .28, .13), "Cloth": (.20, .22, .25)}


def flesh(path):
    """{part: (points, triangles, joints' numbers, weights, colour)}, names of the joints"""
    if str(path).endswith(".npz"):
        q = np.load(path)
        kinds = [k[:-2] for k in q.files if k.endswith(".J")]
        return {k: (q[k + ".P"], q[k + ".F"], q[k + ".J"], q[k + ".W"], tuple(q[k + ".colour"]) if k + ".colour" in q.files else (.27, .26, .245)) for k in kinds}, [str(n) for n in q["names"]]
    doc, blob = glb.read(path)
    out = {}
    for m in doc["meshes"]:
        for i, p in enumerate(m["primitives"]):
            a, name = p["attributes"], doc["materials"][p["material"]]["name"]
            get = lambda k, real=False: glb.numbers(doc, blob, a[k], real)
            out[f"{name}{i}"] = get("POSITION"), glb.numbers(doc, blob, p["indices"]).reshape(-1, 3).astype("i4"), get("JOINTS_0").astype("i2"), get("WEIGHTS_0", True).astype("f4"), next((c for k, c in COLOURS.items() if k in name), (.27, .26, .245))
    return out, [doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"]]


def moves(rig, clip, names, path=None):
    """([picture, joint, 4, 4] from the body at rest, speed: left, forward, degrees a second)"""
    if path:
        f = clipfile.File(path, rig)
        W = f.worlds(clip, list(dict.fromkeys(n for n in names if n in rig.rest)))
        inv = {n: np.linalg.inv(rig.rest[n]) for n in W}
        n = len(next(iter(W.values())))
        q = json.loads((ROOT / rig.animal["model"]["footfalls"]).read_text(encoding="utf-8"))["clips"][clip]
        g = q.get("groundSpeed", {})
        return np.stack([W[j] @ inv[j] if j in W else np.tile(np.eye(4), (n, 1, 1)) for j in names], 1), (-g.get("right", 0), g.get("forward", 0), g.get("turnLeftDegrees", 0)), q["loop"]
    c = clips.of(rig)[clip]()
    return np.array([[f.get(j, np.eye(4)) for j in names] for f in c.frames]), c.speed, c.loop


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("animal")
    ap.add_argument("clip")
    ap.add_argument("mesh")
    ap.add_argument("out")
    ap.add_argument("--seconds", type=float, default=5)
    ap.add_argument("--clips")
    ap.add_argument("--off", type=float, default=12)
    ap.add_argument("--angle", type=float, default=38)
    ap.add_argument("--looks", type=float, default=1.55)
    ap.add_argument("--high", type=float, default=2.2)
    ap.add_argument("--from", type=float, default=0, dest="first")
    ap.add_argument("--bare", action="store_true")
    a = ap.parse_args()
    rig = make.rig_of(a.animal)
    parts, names = flesh(a.mesh)
    M, (vx, vz, turn), loop = moves(rig, a.clip, names + ["seat"], a.clips)
    n, m = round(a.seconds * FPS), len(M) - 1
    i = np.arange(n) + round(a.first * FPS)
    M = M[i % m if loop else np.minimum(i, m)]
    head, at = np.arange(n) * turn / FPS, np.zeros((n, 3))
    for k in range(1, n):
        at[k] = at[k - 1] + Ry((head[k - 1] + head[k]) / 2) @ np.array([vx, 0, vz]) / FPS
    G = np.tile(np.eye(4), (n, 1, 1))
    G[:, :3, :3], G[:, :3, 3] = [Ry(h) for h in head], at
    B = G[:, None] @ M
    z, bones = {}, [B[:, :-1]]
    for k, (P, F, J, W, colour) in parts.items():
        z |= {f"{k}.P": P, f"{k}.F": F, f"{k}.J": J, f"{k}.W": W, f"{k}.colour": colour}
    if not a.bare:
        does = rig.animal.get("film", {}).get("braces", {}).get(a.clip)                   # {"down": [[s, degrees], ...], "over": [...]}: how he ducks under a blow of the animal
        t = i % m / FPS if loop else np.minimum(i, m) / FPS
        does = np.stack([np.interp(t, *zip(*does.get(k, [[0, 0]]))) for k in ("down", "over")], 1) if does else None
        figure, R = sitting.rider(B[:, -1], head, math.hypot(vx, vz), FPS, rig.animal["seat"], does)
        for k, (P, F, b, colour) in figure.items():
            z |= {f"rider_{k}.P": P, f"rider_{k}.F": F, f"rider_{k}.J": np.full((len(P), 1), len(names) + b, "i2"), f"rider_{k}.W": np.ones((len(P), 1), "f4"), f"rider_{k}.colour": colour}
        bones.append(R)

    def camera(ahead, off, high):
        d = np.radians(head + ahead)
        look = at + [0, a.looks, 0]
        return np.c_[at + np.stack([np.sin(d) * off, np.full(n, high), np.cos(d) * off], 1), look, np.full(n, a.angle), np.zeros(n)].astype("f4")
    rng = np.random.default_rng(4)
    from kit.film.scene import stones
    s = stones(np.c_[at[:, 0], at[:, 2], head], rng, 500)
    np.savez_compressed(a.out, bones=np.concatenate(bones, 1)[:, :, :3].astype("f4"), side=camera(90, a.off, a.high), eyes=camera(38, a.off, a.high + .5), fps=FPS, way=np.c_[at[:, 0], at[:, 2], head, np.full(n, vz), np.full(n, turn)].astype("f4"),
                        **{"stones.P": s[0], "stones.F": s[1]}, **z)
    print(a.animal, a.clip, n, "pictures", f"{vz:.1f} m/s", f"{m / FPS:.2f} s a clip")


if __name__ == "__main__":
    main()
