# SPDX-License-Identifier: MIT
"""Tries numbers of the description side by side without writing them: how a gait then stands on the ground.

  python3 art/leopard/scan.py gallop 'hind.swing_dx=.28 fore.swing_dx=-.14' 'hind.dx=.12' ...       numbers of the gait itself; from the top of the file with a / in front: /step.fore.hike=.1"""
import json
import sys
import tempfile
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "art"), str(ROOT / "art/leopard")]
import setting  # noqa: E402
from kit import animal, body, gait, ground  # noqa: E402


def one(job):
    name, words = job
    d = json.loads(setting.FILE.read_text())
    part = next(p for p in ("gaits", "paces") if name in d.get(p, {}))
    for a in words.split():
        way, word = a.split("=", 1)
        setting.put(d, way[1:] if way[0] == "/" else f"{part}.{name}.{way}", setting.value(word))
    with tempfile.TemporaryDirectory(dir="/dev/shm") as t:
        (Path(t) / "leopard.json").write_text(json.dumps(d))
        animal.MOUNTS = Path(t)
        animal.load.cache_clear()
        a = animal.load("leopard")
        rig = body.Rig(str(ROOT / a["model"]["file"]), a)
        rows = [f"[{words}]"]
        for clip, g in (gait.speeds(rig, name) if part == "gaits" else ground.ways(rig, name)).items():
            X, stretch, clear = ground.feet(g, 3)
            r = {k: ground.slide(x, 1 / ground.FPS / 4, g.v, g.vx, g.turn) for k, x in X.items()}
            near, who, when = ground.crossing(g)
            deep = min(r, key=lambda k: r[k][1])
            low = X[deep][:, :, 1].min(1).argmin() / len(X[deep])
            rows.append(f"   {clip:18} slides " + " ".join(f"{k} {q[0] * 1000:4.1f}" for k, q in r.items()) + f"  sinks {max(0, -r[deep][1]) * 1000:4.1f} ({deep} at {low:.2f})  stretch {stretch:.3f}  legs {near * 100:3.0f} cm ({who} at {when:.2f})")
    return "\n".join(rows)


if __name__ == "__main__":
    with ProcessPoolExecutor(8) as ex:
        for x in ex.map(one, [(sys.argv[1], w) for w in ["", *sys.argv[2:]]]):
            print(x, flush=True)
