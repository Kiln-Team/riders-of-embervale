# SPDX-License-Identifier: MIT
"""How much room an animal takes: its flesh, moved by every clip it has. The numbers of the description's "room" come from here.

  python3 art/kit/room.py scorpion [--mesh clay.npz] [--names walk,gallop] [--part 0/4]
  python3 art/kit/room.py scorpion --mounting [--mesh clay.npz]      the whole "mounting" section to start from: the horse's, round this animal, up to this seat

--mesh: the clay with its weights (film/clay.py), for an animal without a model; else the model of the description. In the game's axes: x to the animal's right, y up, z ahead, metres.
Each clip on a line: how high, how low, how wide, how far behind and ahead; then the box around them all (without `death`)."""
import argparse
import json
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit import animal, clips, glb, make  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]


def flesh(rig, mesh=None, every=3):
    """(points at rest, their joints' names' numbers, weights, names)"""
    if mesh:
        q = np.load(mesh)
        kinds = [k[:-2] for k in q.files if k.endswith(".J")]
        return np.vstack([q[k + ".P"][::every] for k in kinds]).astype(float), np.vstack([q[k + ".J"][::every] for k in kinds]).astype(int), np.vstack([q[k + ".W"][::every] for k in kinds]).astype(float), [str(n) for n in q["names"]]
    doc, blob = glb.read(animal.root(rig.animal["key"]) / rig.animal["model"]["file"])
    P, J, W = [], [], []
    for m in doc.get("meshes", []):
        for p in m["primitives"]:
            if "JOINTS_0" in p["attributes"]:
                P.append(glb.numbers(doc, blob, p["attributes"]["POSITION"])[::every].astype(float))
                J.append(glb.numbers(doc, blob, p["attributes"]["JOINTS_0"])[::every].astype(int))
                W.append(glb.numbers(doc, blob, p["attributes"]["WEIGHTS_0"], real=True)[::every].astype(float))
    if not P:
        sys.exit("The model has no mesh yet: --mesh")
    return np.vstack(P), np.vstack(J), np.vstack(W), [doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"]]


def moved(body, frame):
    """The flesh in one picture of a clip, in the game's axes."""
    P, J, W, joints = body
    M = np.array([frame.get(j, np.eye(4)) for j in joints])[:, :3]
    return sum(W[:, k, None] * (np.einsum("nab,nb->na", M[J[:, k]][:, :, :3], P) + M[J[:, k]][:, :, 3]) for k in range(W.shape[1])) * [-1, 1, 1]


def posed(rig, body, clip, frame=0):
    return moved(body, clips.of(rig)[clip]().frames[frame])


def boxes(rig, body, names, step=5):
    """{clip: (low corner, high corner)} in the game's axes."""
    makers, out = clips.of(rig), {}
    for n in names or makers:
        X = [moved(body, f) for f in makers[n]().frames[::step]]
        out[n] = np.min([x.min(0) for x in X], 0), np.max([x.max(0) for x in X], 0)
    return out


def around(P, spare=.28, high=1.8, most=10):
    """Clockwise corners (x, z) round the points below a person's height, the same on both sides, at most `most` of them: the tightest that hold all of them."""
    q = P[P[:, 1] < high][:, [0, 2]]
    q = np.vstack([q, q * [-1, 1]])
    a = (np.arange(72) + .5) * 2 * np.pi / 72                                   # the lines that touch it from all directions; two on their way round meet in a corner
    n = np.stack([np.sin(a), np.cos(a)], 1)
    far = (q @ n.T).max(0) + spare
    corner = lambda i, k: np.linalg.solve(n[[i, k]], far[[i, k]])
    use = list(range(72))
    while len(use) > most:                                                      # leave out the two lines, one on each side, without which it grows least
        def grown(m):
            o, i, k, r = (use[(m + d) % len(use)] for d in (-1, 0, 1, 2))
            if (a[k] - a[o]) % (2 * np.pi) > 2.8:
                return np.inf
            u, v, w = corner(o, i), corner(i, k), corner(o, k)
            return abs(np.linalg.det([v - u, w - u])) / 2
        i = use[min(range(len(use)), key=grown)]
        use = [k for k in use if k not in (i, 71 - i)]
    c = [corner(i, k) for i, k in zip(use, use[1:] + use[:1])]
    return [[round(float(v), 2) for v in p] for p in c]


def mounting(rig, P):
    """The horse's section with this animal's outline and the fall from this seat. Where the rider stands, comes down and (behind) lands stays the horse's: look whether they fit."""
    horse = animal.load("horse")
    m = {**horse["mounting"], "outline": around(P)}
    lower = rig.animal["seat"]["place"][1] / horse["seat"]["place"][1]
    m["fall"] = {**m["fall"], "way": [[t, x, round(y * lower, 3), z, turn] for t, x, y, z, turn in m["fall"]["way"]]}
    m["behind"] = {**m["behind"], "z": round(min(m["behind"]["z"], float(P[P[:, 1] < 1.0][:, 2].min()) - .3), 2)}
    flat = lambda v: json.dumps(v, ensure_ascii=False)
    walk = m["walk"]
    lines = ['  "outline": ' + flat(m["outline"]), '  "walk": {"ramp": %s, "fastest": %s, "ups": [\n   %s]}' % (walk["ramp"], walk["fastest"], ",\n   ".join(map(flat, walk["ups"])))]
    return ' "mounting": {\n' + ",\n".join(lines + [f'  "{k}": {flat(m[k])}' for k in ("up", "down", "behind", "fall")]) + "\n }"


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("animal")
    ap.add_argument("--mesh")
    ap.add_argument("--names", default="")
    ap.add_argument("--part", default="0/1")
    ap.add_argument("--mounting", action="store_true")
    ap.add_argument("--pack", type=Path)
    a = ap.parse_args()
    animal.use(a.pack)
    rig = make.rig_of(a.animal)
    if a.mounting:
        print(mounting(rig, posed(rig, flesh(rig, a.mesh), "idle")))
        return
    i, n = map(int, a.part.split("/"))
    got = boxes(rig, flesh(rig, a.mesh), (a.names.split(",") if a.names else list(clips.of(rig)))[i::n])
    for k, (lo, hi) in got.items():
        print(f"{a.animal} {k:20} high {hi[1]:.2f}  low {lo[1]:+.2f}  wide {hi[0] - lo[0]:.2f}  from {lo[2]:.2f} to {hi[2]:.2f}")
    keep = [v for k, v in got.items() if k != "death"]
    lo, hi = np.min([v[0] for v in keep], 0), np.max([v[1] for v in keep], 0)
    print(f"{a.animal} all of these: min {[round(float(x), 2) for x in lo]} max {[round(float(x), 2) for x in hi]}")


if __name__ == "__main__":
    main()
