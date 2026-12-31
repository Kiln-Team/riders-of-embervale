# SPDX-License-Identifier: MIT
"""How well feet stand: for every gait of an animal, how far a foot that carries slides over the ground and how deep any foot sinks into it, measured on the pictures the game shows, not on
the numbers the gait was made from.

  python3 art/kit/ground.py leopard scorpion [--gait walk] [--between 3]

The game mixes two keys of a clip as places and turns, so the places between the keys count too (--between: how many of them). A foot carries while its lowest point is within 6 mm of the
ground; the slide of a stance is how far that point gets from where it first stood. `stretch`: 1 is a leg as long as it gets; more would tear it off its foot.
`clears`: how near a swinging foot comes to the ground between 15 and 85 percent of its swing.
`legs apart`: the shortest way between two legs. With "thick" in the leg's description (half its thickness at each joint and at the toes, metres) it is the room between the flesh: below 0 they
go through each other. Without it, it is the way between the bones, and the flesh has to fit in it."""
import argparse
import itertools
import math
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit import animal, body, gait as gaits, hills, turning  # noqa: E402
from kit.space import at, mix  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
FPS = gaits.FPS


def soles(leg):
    """The points of a foot that touch the ground."""
    return [leg.F] if np.allclose(leg.T, leg.F) else [leg.T, leg.H]


def feet(g, between=0):
    """leg -> [picture, point, xyz] over one stride; the most any leg is stretched in stance; and how near a foot comes to the ground in the middle of its swing.
`legs apart`: the shortest way between two legs. With "thick" in the leg's description (half its thickness at each joint and at the toes, metres) it is the room between the flesh: below 0 they
go through each other. Without it, it is the way between the bones, and the flesh has to fit in it."""
    n = round(g.T * FPS)
    poses = [g.pose(i / n) for i in range(n)]
    out = {}
    for k, leg in g.rig.legs.items():
        j = leg.parts[-1][0]
        rows = []
        for i in range(n):
            A, B = poses[i][0][j], poses[(i + 1) % n][0][j]
            for s in range(between + 1):
                M = mix(A, B, s / (between + 1), g.rig.p[j]) if s else A
                rows.append([at(M, p) for p in soles(leg)])
        out[k] = np.array(rows)
    clear = min(out[k][i * (between + 1), :, 1].min() for i, p in enumerate(poses) for k in g.rig.legs if not p[2][k]["down"] and .15 < p[2][k]["u"] < .85)
    return out, max(p[2][k]["stretch"] for p in poses for k in g.rig.legs if p[2][k]["down"]), clear


def apart(a, b, ra=(0.0, 0.0), rb=(0.0, 0.0)):
    """The shortest way between two bones, each a pair of points, less how thick each is at its two ends."""
    (p, q), (r, s) = a, b
    d1, d2, w = q - p, s - r, p - r
    A, E, F = d1 @ d1, d2 @ d2, d2 @ w
    B, C = d1 @ d2, d1 @ w
    n = A * E - B * B
    x = float(np.clip((B * F - C * E) / n, 0, 1)) if n > 1e-12 else 0.0
    y = (B * x + F) / E
    if not 0 <= y <= 1:
        y = float(np.clip(y, 0, 1))
        x = float(np.clip((B * y - C) / A, 0, 1))
    return float(np.linalg.norm(p + d1 * x - r - d2 * y)) - ra[0] - (ra[1] - ra[0]) * x - rb[0] - (rb[1] - rb[0]) * y


def crossing(g, pairs=None):
    """How near two legs come to each other through the stride, below the first joint and down to the toes -> (metres, the two legs, when)."""
    legs, best = g.rig.legs, (9.0, "", 0.0)
    n = round(g.T * FPS)
    thick = {}
    for q in g.rig.animal["skeleton"]["legs"]:
        t = q.get("thick") or [0.0] * (len(q["joints"]) + 1)
        thick[q["key"]] = t[1:]
    for i in range(n):
        out = g.pose(i / n)[0]
        P = {}
        for k, leg in legs.items():
            P[k] = [at(out[p[0]], g.rig.p[p[0]]) for p in leg.parts[1:]]
            if len(soles(leg)) > 1:
                P[k].append(at(out[leg.parts[-1][0]], leg.T))
        for a, b in pairs or itertools.combinations(P, 2):
            for u in range(len(P[a]) - 1):
                for v in range(len(P[b]) - 1):
                    d = apart(P[a][u:u + 2], P[b][v:v + 2], thick[a][u:u + 2], thick[b][v:v + 2])
                    if d < best[0]:
                        best = d, f"{a}-{b}", i / n
    return best


def slide(X, dt, v, vx=0.0, turn=0.0, limit=.006):
    """(worst slide of a stance, deepest point, share of the stride it stands): metres."""
    n = len(X)
    y = X[:, :, 1].min(1)
    low = X[:, :, 1].argmin(1)
    down = y < limit
    worst = 0.0
    w = math.radians(turn)
    for s in (i for i in range(n) if down[i] and not down[i - 1]):
        gone = np.zeros(2)
        i = s
        while down[(i + 1) % n] and i < s + n:
            a, b = i % n, (i + 1) % n
            c = low[a]
            p = (X[a, c] + X[b, c]) / 2
            gone = gone + (X[b, c] - X[a, c])[[0, 2]] - np.array([-vx - w * p[2], -v + w * p[0]]) * dt
            worst = max(worst, float(np.hypot(*gone)))
            i += 1
    return worst, float(y.min()), float(down.mean())


def report(rig, name, g, between):
    X, stretch, clear = feet(g, between)
    dt = 1 / FPS / (between + 1)
    r = {k: slide(x, dt, g.v, g.vx, g.turn) for k, x in X.items()}
    near, who, when = crossing(g)
    print(f"{rig.animal['key']:9} {name:12} {g.v:5.1f} m/s  slides {max(q[0] for q in r.values()) * 1000:5.1f} mm  sinks {max(0, -min(q[1] for q in r.values())) * 1000:4.1f} mm  stretch {stretch:.3f}  clears {clear * 100:4.1f} cm  legs {near * 100:3.0f} cm apart ({who} at {when:.2f})  "
          + " ".join(f"{k} {q[0] * 1000:.1f}/{q[2]:.2f}" for k, q in r.items()), flush=True)
    return r


def ways(rig, name):
    """A gait and all that is made out of it, or a pace: clip -> gait."""
    d = rig.animal
    if name in d["gaits"]:
        out = gaits.speeds(rig, name)
        g = gaits.gait(rig, name)
        for side, s in ((1, "left"), (-1, "right")):
            if "turns" in d:
                out[f"{name}_{s}"] = turning.round_a_turn(g, name, side)
        for way in hills.WAYS:
            if way in d.get("hills", {}):
                out[f"{name}_{way}"] = hills.on_a_hill(g, name, way)
        return out
    if name == "strafe":
        return {f"strafe_{s}{a}": gaits.strafe(rig, side, x) for side, s in ((1, "left"), (-1, "right")) for a, x in (("", 0.0), ("_ahead", 1.0), ("_back", -1.0))}
    if name == "turn":
        return {f"turn_{s}{a}": gaits.turn(rig, side, x) for side, s in ((1, "left"), (-1, "right")) for a, x in (("", 1.0), ("_slow", d["turns"]["slow"]))}
    return {name: gaits.gait(rig, name)}


def main():
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument("animals", nargs="+")
    a.add_argument("--gait", action="append")
    a.add_argument("--all", action="store_true", help="turns, hills, backing up, sideways and turning on the spot too")
    a.add_argument("--between", type=int, default=3)
    a.add_argument("--pack", type=Path)
    o = a.parse_args()
    animal.use(o.pack)
    for key in o.animals:
        d = animal.load(key)
        rig = body.Rig(animal.root(key) / d["model"]["file"], d)
        for name in o.gait or [*d["gaits"], *(d.get("paces", {}) if o.all else {})]:
            for clip, g in (ways(rig, name) if o.all else gaits.speeds(rig, name)).items():
                report(rig, clip, g, o.between)


if __name__ == "__main__":
    main()
