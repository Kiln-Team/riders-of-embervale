# SPDX-License-Identifier: MIT
"""The body of a gait by what one sees in a film of a real fox: how high hips, shoulders and head are, how round the back is, picture by picture. Works out the body's keys and writes them into the
description (the leopard's shape.py does the sums).

  python3 art/fox/heights.py trot canter gallop [--look]"""
import importlib.util
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "art"), str(ROOT / "art/leopard")]
_s = importlib.util.spec_from_file_location("lepshape", ROOT / "art/leopard/shape.py")
S = importlib.util.module_from_spec(_s)
_s.loader.exec_module(S)
import setting  # noqa: E402
from kit import animal, body  # noqa: E402

FILE = ROOT / "mounts/drafts/fox.json"
TEN = [0, .1, .2, .3, .4, .5, .6, .7, .8, .9]
# phases of the stride; metres; degrees: loin + is tucked under, chest + is hollow, look + is nose up. Standing: hip 1.54, shoulder 1.42, head 1.93.
# A fox keeps its back far straighter than a cat: it springs from the legs, the loin gives half as much, the head stays still.
WAYS = {
    "walk": dict(at=[0], hip=[1.52], shoulder=[1.41], loin=[3], chest=[-1], head=[1.86], look=[0]),
    "trot": dict(at=[0], hip=[1.53], shoulder=[1.42], loin=[3], chest=[-1], head=[1.90], look=[0]),
    "canter": dict(at=TEN,
                   hip=[1.33, 1.34, 1.41, 1.48, 1.54, 1.56, 1.53, 1.46, 1.38, 1.33],
                   shoulder=[1.38, 1.46, 1.52, 1.53, 1.48, 1.40, 1.33, 1.29, 1.30, 1.33],
                   loin=[31, 21, 6, -7, -12, -10, -1, 13, 27, 33],
                   chest=[-6, -3, 1, 4, 5, 3, 0, -3, -6, -7],
                   head=[1.88, 1.90, 1.93, 1.95, 1.95, 1.93, 1.90, 1.87, 1.86, 1.86], look=[1, 0, 0, -1, -1, -1, -1, 0, 1, 1]),
    "gallop": dict(at=TEN,          # off the ground from .29 to .50, long, and from .81 to 1, gathered
                   hip=[1.28, 1.31, 1.42, 1.53, 1.60, 1.60, 1.54, 1.45, 1.35, 1.29],
                   shoulder=[1.34, 1.46, 1.58, 1.62, 1.57, 1.45, 1.32, 1.24, 1.23, 1.27],
                   loin=[42, 25, 3, -12, -17, -14, -3, 18, 38, 46],
                   chest=[-8, -3, 2, 6, 8, 6, 2, -4, -8, -9],
                   head=[1.80, 1.85, 1.91, 1.95, 1.95, 1.91, 1.85, 1.80, 1.77, 1.77], look=[1, 0, -1, -3, -4, -3, -1, 1, 2, 2]),
}


def main():
    look = "--look" in sys.argv
    for name in (n for n in sys.argv[1:] if not n.startswith("-")):
        animal.load.cache_clear() if hasattr(animal.load, "cache_clear") else None
        a = animal.load("fox")
        rig = body.Rig(str(ROOT / a["model"]["file"]), a)
        if not look:
            w = WAYS[name]
            got = S.solve(rig, w)
            d = json.loads(FILE.read_text())
            q = d["gaits"][name]
            for k, v in got.items():
                print(name, k, v)
                waves = [t for t in q["body"].get(k, []) if isinstance(t, list)]
                q["body"][k] = [v[0], *waves] if len(v) == 1 else [{"keys": [[p, x] for p, x in zip(w["at"], v)]}]
            q["drop"] = 0.0
            if len(w["at"]) > 1:
                q["bounce"] = 0.0
            setting.write(FILE, setting.text(d) + "\n")
        else:
            S.look(rig, name, 10)


if __name__ == "__main__":
    main()
