"""When the wings press on the air in each clip: python3 art/pegasus/anim/write_beats.py, after write_clips.py. It measures models/pegasus-air-clips.glb, and under `wild`
models/pegasus-wild-clips.glb, and writes models/wingbeats.json, which art/sound/events.py puts the sound of the wings by. With names of clips it measures only those, and the others keep their numbers.

A wing presses with the square of the speed at which it goes down against the body, the outer wing more than the inner. A beat is a swell of that; `at` is the second at which it is strongest, and `push`
how strong it is there: 1 is the beat of the steady flap."""
import json
import multiprocessing
import os
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "art/pegasus"))
from look import glbz  # noqa: E402

RATE, LEAST, APART = 60, .10, .30       # pictures a second; a swell weaker than this part of the flap's is no beat; seconds between two
BODY = "spine_002"


def swell(name):
    """How hard the wings press at each picture of a clip."""
    source = WILD if name in DAY else CLIPS
    n = int(round(source.length(name) * RATE))
    first = source.world(name, 0.)
    keys = [k for k in first if k.startswith("wing_") and k.endswith(("_L", "_R"))]
    p = np.array([[w[k][:3, 3] for k in keys] + [w[BODY][:3, 3]] for w in (source.world(name, i / RATE) for i in range(n + 1))])
    down = -np.gradient(p[:, :-1, 1] - p[:, -1:, 1], 1 / RATE, axis=0)
    if LOOPS[name]:                     # its end is its beginning
        down[0] = down[-1] = (down[0] + down[-1]) / 2
    return name, (np.clip(down, 0, None) ** 2 * np.abs(p[:, :-1, 0])).sum(1)


def beats(s, loop, unit):
    if loop:
        s = s[:-1]
        s = np.convolve(np.concatenate([s[-2:], s, s[:2]]), np.ones(5) / 5, "valid")
    else:
        s = np.convolve(np.pad(s, 2, mode="edge"), np.ones(5) / 5, "valid")
    n, out, left = len(s), [], s.copy()
    while left.max() > LEAST * unit:
        k = int(left.argmax())
        if loop or 0 < k < n - 1:
            out.append(dict(at=round(k / RATE, 3), push=round(float(s[k] / unit), 2)))
        for i in range(n):              # the whole swell is one beat: down both its sides, and what is too near
            far = min(abs(i - k), n - abs(i - k)) if loop else abs(i - k)
            if far < APART * RATE:
                left[i] = 0
        for way in (1, -1):
            i = k
            while (loop or 0 <= i + way < n) and s[(i + way) % n] <= s[i % n] and abs(i + way - k) < n:
                i += way
                left[i % n] = 0
    return sorted(out, key=lambda b: b["at"])


FEET = json.loads((ROOT / "models/flight.json").read_text(encoding="utf-8"))["footfalls"]
LOOPS = {k: v["loop"] for k, v in FEET.items()}
CLIPS, WILD = (glbz.Clips(str(ROOT / f"models/pegasus-{n}-clips.glb")) for n in ("air", "wild"))
DAY = {k: v for k, v in (json.loads((ROOT / "models/footfalls.json").read_text(encoding="utf-8"))["clips"] | json.loads((ROOT / "models/pegasus-wild.json").read_text(encoding="utf-8"))["footfalls"]).items() if k in {a["name"] for a in WILD.J["animations"]}}      # a wild one's, and one's that has its first rider
LOOPS |= {k: v["loop"] for k, v in DAY.items()}

if __name__ == "__main__":
    with multiprocessing.get_context("fork").Pool(int(os.environ.get("JOBS", 4))) as pool:
        only = sys.argv[1:]
        all_ = dict(pool.map(swell, [k for k in LOOPS if not only or k in ("flap", *only)], chunksize=2))
    plain = all_["flap"][:-1]
    unit = float(np.convolve(np.concatenate([plain[-2:], plain, plain[:2]]), np.ones(5) / 5, "valid").max())
    doc = {"comment": "Written by art/pegasus/anim/write_beats.py: when the wings press on the air in each clip, in seconds, and how hard; 1 is a beat of the steady flap.",
           "clips": {k: beats(v, LOOPS[k], unit) for k, v in all_.items() if k not in DAY and (not only or k in only)},
           "wild": {k: beats(all_[k], LOOPS[k], unit) for k in DAY if not only or k in only}}
    if only:
        was = json.loads((ROOT / "models/wingbeats.json").read_text(encoding="utf-8"))
        doc = {k: was[k] | v if isinstance(v, dict) else v for k, v in doc.items()}
    text = json.dumps(doc, indent=1)
    import re
    text = re.sub(r'\{\s*"at": ([\d.]+),\s*"push": ([\d.]+)\s*\}', r'{"at": \1, "push": \2}', text)
    (ROOT / "models/wingbeats.json").write_text(re.sub(r"\[\s*(\{[^\[\]]*\})\s*\]", lambda m: "[" + re.sub(r"\}\s*,\s*\{", "}, {", m[1]) + "]", text) + "\n", encoding="utf-8")
    for k, v in (doc["clips"] | doc["wild"]).items():
        print(f"{k:28s} {(FEET | DAY)[k]['seconds']:.2f}", "  ".join(f"{b['at']:.3f} x{b['push']}" for b in v))
