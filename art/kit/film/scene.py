# SPDX-License-Identifier: MIT
"""An animal's ride as a scene to draw, with its rider on it, from the side and from the rider's eyes:

  python3 art/kit/film/scene.py <key> <clay.npz (clay.py)> <folder with the saddle, .P.npy and .F.npy> <out.npz>

The ride is the description's "film": `speed`, `turn`, `stop`, `leaps`, `seconds` (ride.py), and `side`: how far the camera stands off, how high, and how high it looks, metres. The rider is a plain figure of our own
(figure.py)."""
import argparse
import math
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kit import animal, body, ride, standing  # noqa: E402
from kit.film import figure  # noqa: E402
from kit.space import D, Rx, Ry, mat, quat, slerp, smooth  # noqa: E402

SADDLE = np.array([0, 2.00, .27])                                  # where the horse's back is under the saddle, in which saddle and rider are given
HIP, WAIST = np.array([0, 2.08, .20]), (2.10, 2.42)               # the rider bends here
EYES = np.array([0, 2.92, .33])


def soft(X, sigma, fps):
    """Smoothed over time, no later than it was."""
    n = max(1, round(3 * sigma * fps))
    w = np.exp(-.5 * (np.arange(-n, n + 1) / (sigma * fps)) ** 2)
    P = np.pad(np.asarray(X, float), [(n, n)] + [(0, 0)] * (np.ndim(X) - 1), mode="edge")
    return sum(k * P[i:i + len(X)] for i, k in enumerate(w / w.sum()))


def rider(r, seat, T, fps):
    """The two moves of a rider made of one piece: the legs go with the saddle, the back stays half way to upright, sways late, leans forward at speed and back when the animal brakes."""
    way = r.way
    v, a = way[:, 3], np.gradient(way[:, 3]) * fps
    lean = soft(12 * np.clip((v - 4) / 7, 0, 1) + 1.1 * np.clip(a, -9, 5), .12, fps)
    Q = np.array([quat(Ry(-h) @ M[:3, :3]) for M, h in zip(seat, way[:, 2])])
    Q = soft(Q, .07, fps)
    up = []
    for M, h, q, k in zip(seat, way[:, 2], Q, lean):
        R = Ry(h) @ mat(slerp(np.array([0, 0, 0, 1.0]), q / np.linalg.norm(q), .55)) @ Rx(k)
        hip = M[:3, :3] @ (HIP + T) + M[:3, 3]
        U = np.eye(4)
        U[:3, :3], U[:3, 3] = R, hip - R @ HIP
        up.append(U)
    low = seat.copy()
    low[:, :3, 3] += np.einsum("fab,b->fa", seat[:, :3, :3], T)
    return low, np.array(up)


def side(r, q, fps):
    """A camera that goes along on the animal's left and comes round after it when it turns."""
    head = soft(np.unwrap(r.way[:, 2] * D), .8, fps)
    at = np.stack([soft(r.way[:, 0], .30, fps), np.full(len(head), q["looks"]), soft(r.way[:, 1], .30, fps)], 1)
    a = head + math.radians(90 - q.get("ahead", 14))
    at[:, 1] += .75 * soft(r.high, .10, fps)                          # it goes up a little with a leap
    eye = at + np.stack([np.sin(a) * q["off"], np.full(len(a), q["high"] - q["looks"]), np.cos(a) * q["off"]], 1)
    return np.c_[eye, at, np.full(len(a), q.get("angle", 38.0)), np.zeros(len(a))]


def eyes(r, up, fps):
    """What the rider sees: the head goes with the back, but holds itself quieter, and looks where the animal turns."""
    E = np.einsum("fab,b->fa", up[:, :3, :3], EYES) + up[:, :3, 3]
    E = .5 * E + .5 * soft(E, .12, fps)
    head = soft(np.unwrap(r.way[:, 2] * D), .10, fps) + np.radians(10 * soft(r.way[:, 4], .25, fps) / 80)
    down = math.radians(15)
    d = np.stack([np.sin(head) * math.cos(down), np.full(len(head), -math.sin(down)), np.cos(head) * math.cos(down)], 1)
    x = up[:, :3, 0]
    roll = soft(np.degrees(np.arcsin(np.clip(x[:, 1], -1, 1))), .1, fps) * .5
    return np.c_[E, E + d, np.full(len(head), 82.0), roll]


def stones(way, rng, n=1400):
    """Small stones beside the way, so that one sees how fast it goes."""
    i = rng.integers(0, len(way), n)
    p = way[i][:, [0, 1]] + rng.uniform(-26, 26, (n, 2))
    d = np.array([np.linalg.norm(way[:, [0, 1]] - q, axis=1).min() for q in p])
    p, d = p[d > 2.6], d[d > 2.6]
    s = rng.uniform(.05, .16, len(p)) * (1 + 1.6 * (rng.random(len(p)) > .93) * (d > 6))
    P, F = [], []
    for (x, z), k in zip(p, s):
        a = np.sort(rng.uniform(0, 2 * np.pi, 6))
        ring = np.stack([np.cos(a), rng.uniform(.1, .5, 6), np.sin(a)], 1)
        o = len(P) * 8
        P.append(np.vstack([ring * k, [[0, .8 * k, 0], [0, -.3 * k, 0]]]) + [x, 0, z])
        F += [(o + j, o + 6, o + (j + 1) % 6) for j in range(6)] + [(o + j, o + (j + 1) % 6, o + 7) for j in range(6)]
    return np.vstack(P).astype("f4"), np.array(F, "i4")


def log(x, z, head, far, rng, thick=.34, long=5.6):
    """A fallen trunk across the way, under the middle of a leap."""
    m, k = 26, 18
    P, F = [], []
    for i in range(m + 1):
        u = i / m
        r = thick * (1 - .25 * u) * (1 + .05 * math.sin(9 * u)) * (1 if 0 < i < m else .82)
        a = np.arange(k) / k * 2 * np.pi
        bark = 1 + .05 * np.sin(5 * a + 3 * u) + rng.uniform(-.03, .03, k)
        P.append(np.stack([np.full(k, (u - .5) * long), thick * .92 + r * bark * np.sin(a), r * bark * np.cos(a) + .10 * math.sin(3 * u)], 1))
    for i in range(m):
        F += [q for j in range(k) for q in ((i * k + j, (i + 1) * k + j, (i + 1) * k + (j + 1) % k), (i * k + j, (i + 1) * k + (j + 1) % k, i * k + (j + 1) % k))]
    P = np.vstack(P + [[[-.5 * long, thick, 0], [.5 * long, thick, .02]]])
    F += [(m * k + k, (j + 1) % k, j) for j in range(k)] + [(m * k + k + 1, m * k + j, m * k + (j + 1) % k) for j in range(k)]
    d = head * D
    return (P @ Ry(head).T + [x + math.sin(d) * far / 2, 0, z + math.cos(d) * far / 2]).astype("f4"), np.array(F, "i4")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--pack", type=Path)
    parser.add_argument("files", nargs=4)
    args = parser.parse_args()
    animal.use(args.pack)
    key, clay, ref, out = args.files
    a = animal.load(key)
    rig = body.Rig(str(animal.root(key) / a["model"]["file"]), a)
    f = a["film"]
    names = [n for n in rig.names if n != a["skeleton"]["root"]]
    r = ride.Ride(rig, ride.Way(f["speed"], f["turn"], f["stop"], f.get("leaps", ())), f["seconds"], ride.Table(rig, standing.idle(rig), names))
    fps, c = r.fps, dict(np.load(clay))
    ground = np.tile(np.eye(4), (len(r.moves), 1, 1))
    for i, (x, z, h, *_) in enumerate(r.way):
        ground[i, :3, :3], ground[i, :3, 3] = Ry(h), (x, 0, z)
    bones = {n: r.moves[:, i] for i, n in enumerate(names)}
    missing = [str(n) for n in c["names"] if n not in bones and n != "root"]
    assert not missing, f"the clay has joints the animal has not: {missing}"
    off = max(np.abs(rig.p[n] - h).max() for n, h in zip(c["names"], c["head"]) if n in rig.p)
    assert off < .002, f"clay and skeleton are {off:.3f} m apart"
    T = c["seat"] - SADDLE
    low, up = rider(r, bones["seat"], T, fps)
    B = [bones.get(str(n), ground) for n in c["names"]] + [low, up]
    n = len(c["names"])
    z = {k: v for k, v in c.items() if "." in k}
    for what, colour in (("saddle", (.17, .10, .06)), ("rider", (.16, .23, .34))):
        P, F = figure.rider() if what == "rider" else (np.load(f"{ref}/{what}.P.npy"), np.load(f"{ref}/{what}.F.npy"))
        w = np.array([smooth(y, *WAIST) for y in P[:, 1]]) if what == "rider" else np.zeros(len(P))
        z |= {f"{what}.P": P, f"{what}.F": F, f"{what}.J": np.tile([n, n + 1], (len(P), 1)).astype("i2"), f"{what}.W": np.stack([1 - w, w], 1).astype("f4"), f"{what}.colour": colour}
    # from its own eyes the rider has no head
    P, F = z["rider.P"], z["rider.F"]
    z["rider.head"] = (P[F][:, :, 1] > figure.HEAD).any(1)
    s = stones(r.way, np.random.default_rng(4))
    for x, y, h, far in r.leaps:
        P, F = log(x, y, h, far, np.random.default_rng(8))
        s = np.vstack([s[0], P]), np.vstack([s[1], F + len(s[0])])
    np.savez_compressed(out, bones=np.array(B)[:, :, :3].transpose(1, 0, 2, 3).astype("f4"), side=side(r, f["side"], fps).astype("f4"), eyes=eyes(r, up, fps).astype("f4"), fps=fps, way=r.way.astype("f4"),
                        **{"stones.P": s[0], "stones.F": s[1]}, **z)
    print(key, len(r.moves), "pictures;", "; ".join(f"{t:.1f} s {w}" for t, w in r.said))
    print("  feet slide at most (mm at s):", ", ".join(f"{k} {a_:.0f} at {t:.1f}" for k, (a_, t) in r.slides().items()))
    print("  most sudden in body, head and tail (m/s from one picture to the next):", ", ".join(f"{n} {x:.1f} at picture {i}" for i, n, x in r.jumps()))


if __name__ == "__main__":
    main()
