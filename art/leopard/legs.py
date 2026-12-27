# SPDX-License-Identifier: MIT
"""How far two legs stay apart through a gait, for settings of the description tried side by side.

  python3 art/leopard/legs.py walk_left "gaits.walk.bend.wide.fore=.05,.08" "gaits.walk.bend.round=0,.2"      every combination, the best first"""
import copy
import itertools
import json
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "art"), str(ROOT / "art/leopard")]
import setting  # noqa: E402
from kit import animal, body, ground  # noqa: E402

BASE = animal.load("leopard")


def put(d, path, v):
    *way, last = path.split(".")
    for k in way:
        d = d[int(k)] if isinstance(d, list) else d.setdefault(k, {})
    if isinstance(d, list):
        d[int(last)] = v
    else:
        d[last] = v


def one(job):
    clip, sets = job
    a = copy.deepcopy(BASE)
    for p, v in sets:
        put(a, p, v)
    rig = body.Rig(str(ROOT / a["model"]["file"]), a)
    name = next(n for n in sorted([*a["gaits"], *a["paces"]], key=len, reverse=True) if clip == n or clip.startswith(n + "_") or n == clip.rsplit("_", 1)[0])
    g = ground.ways(rig, name)[clip]
    X, stretch, _ = ground.feet(g, 0)
    slide = max(ground.slide(x, 1 / ground.FPS, g.v, g.vx, g.turn)[0] for x in X.values())
    seen = {}
    for q in itertools.combinations(g.rig.legs, 2):
        d, _, at = ground.crossing(g, [q])
        seen["-".join(q)] = f"{d * 100:.0f}@{at:.2f}"
    return min(float(v.split("@")[0]) for v in seen.values()), stretch, slide, seen, sets


if __name__ == "__main__":
    ways = []
    for s in sys.argv[2:]:
        p, v = s.split("=")
        ways.append([(p, float(x)) for x in v.split(",")])
    with ProcessPoolExecutor(12) as ex:
        got = sorted(ex.map(one, [(c, s) for c in sys.argv[1].split("+") for s in itertools.product(*ways)]), key=lambda r: -r[0])
    for r in got[:8]:
        print(f"{r[0]:5.0f} cm  stretch {r[1]:.3f}  slides {r[2] * 1000:.1f} mm", r[3], " ".join(f"{p.split('.', 2)[-1]}={v:g}" for p, v in r[4]))
