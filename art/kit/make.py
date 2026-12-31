# SPDX-License-Identifier: MIT
"""One command from an animal's description to all its clips, measured and checked.

  python3 art/kit/make.py leopard [--out DIR] [--names walk,trot] [--jobs 4]
  python3 art/kit/make.py horse --measure          only measures the clips that are there

It writes, where the description's "model" says (an animal in work: beside its draft, not into git) or into --out:
  <clips>.glb          the skeleton and its clips, no mesh
  <footfalls>.json     when each foot lands, where and how hard, and what else is heard
  <key>.made.json      what the mod wants to know of them (below), with the fingerprint of the description they were made from
and then says what check.py finds.

made.json: "of": the fingerprint (animal.py). "seconds": of every clip. "strides": seconds of one stride of each gait. "begins": {gait: {gait before it: [where in the clip of the one before, 0 to 1,
the game best goes over into the new one, how far feet slide then, metres]}}; "stop", "stop_short" and "leap" are in it like a gait. "passes": {clip: seconds after which it goes over into the gait
it ends in}, at the picture with which that gait begins."""
import argparse
import json
import os
import sys
import time
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

for k in ("OPENBLAS_NUM_THREADS", "OMP_NUM_THREADS"):
    os.environ.setdefault(k, "1")
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit import animal, body, check, clips, gait as gaits, leaping, ride, writer  # noqa: E402
from kit.gait import FPS  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
SAYS = ("Made by art/kit/make.py. Seconds from the start of each clip at playback speed 1; divide by the state's speed in the graph. "
        "pos: where, in the game's axes from the entity's origin (x to the animal's right, y up, z forward), metres. strength 0 to 1.")


def rig_of(key, *, pack=None):
    if pack is not None:
        animal.use(pack)
    a = animal.load(key)
    return body.Rig(str(animal.root(key) / a["model"]["file"]), a)


def _some(a):
    """These clips of an animal, in a process of its own."""
    key, names = a
    makers, out = clips.of(rig_of(key)), {}
    for n in names:
        c = makers[n]()
        c.name = n
        for k in ("gait", "leap", "going"):                                          # these hold functions: not for sending between processes
            setattr(c, k, None)
        out[n] = c
    return out


def build(key, names, jobs):
    if jobs < 2:
        return _some((key, names))
    with ProcessPoolExecutor(jobs, initializer=animal.use, initargs=(animal.MOUNTS.parent,)) as ex:
        out = {}
        for part in ex.map(_some, [(key, names[i::jobs * 3]) for i in range(jobs * 3) if names[i::jobs * 3]]):
            out |= part
        return out


def begins(rig):
    """The best moment for every change of gait, for the stop and for the leap (see above)."""
    q = rig.animal["gaits"]
    order = sorted(q, key=lambda k: q[k]["speed"])
    has = set(gaits.gait(rig, order[0]).pose(0)[0])
    names = [n for n in rig.names if n in has and n != rig.animal["skeleton"]["root"]]
    g = {k: ride.Gaits(rig, k, names) for k in order}
    out = {}
    for i, new in enumerate(order):
        said = q[new].get("after", {})                                               # settled by hand, as the horse's were; "after_off": its other lead, where that differs
        if said:
            out[new] = {k: [x] for k, x in said.items()}
        if "after_off" in q[new]:
            out[f"{new}_off"] = {k: [x] for k, x in (said | q[new]["after_off"]).items() if k != f"{new}_off"}
        for j, old in enumerate(order):
            if i != j and old not in said:
                v = max(q[new]["from"], g[old].straight[0].v) if i > j else q[order[i + 1]]["until"]
                s, slip = ride.begins(rig, g[old], g[new], v, q[new].get("fade", ride.FADE))[0]
                out.setdefault(new, {})[old] = [round(s, 2), round(slip, 3)]
    at = lambda name, phase: [round((phase - g[name].starts) % 1.0, 4), 0.0]
    if "stop" in rig.animal and "begins" in rig.animal["stop"]:
        for clip, k in clips.STOPS:
            if k in q:
                out[clip] = {k: at(k, rig.animal["stop"]["begins"])}
    if "leap" in rig.animal and "passes" not in rig.animal["leap"]:
        k = leaping.numbers(rig)["gait"]
        out["leap"] = {k: at(k, leaping.air(rig, gaits.gait(rig, k))[0])}
    return out


def passes(rig):
    """After how many seconds a landing in the stride goes over into its gait: the first time, once the fall is caught, at which it is where that gait's clip begins."""
    out = dict(rig.animal.get("leap", {}).get("passes", {}))
    if "leap" in rig.animal and not out:
        for clip, (name, way) in clips.landings(rig).items():
            g = gaits.speeds(rig, name)[rig.animal["gaits"][name]["clip"] + way]
            s = (gaits.starts(rig, name) - leaping.air(rig, g)[1]) % 1.0
            while s * g.T < leaping.CAUGHT:
                s += 1
            out[clip] = round(s * g.T, 4)
    return out


def measure(rig, footfalls):
    a = rig.animal
    heard = footfalls["clips"]
    out = {"comment": "Made by art/kit/make.py out of the clips; what stands here is explained there.", "key": a["key"], "of": animal.fingerprint(a["key"]), "seconds": {n: c["seconds"] for n, c in heard.items()},
           "strides": {k: round(q["frames"] / FPS, 4) for k, q in a["gaits"].items()}, "begins": begins(rig)}
    if (p := passes(rig)):
        out["passes"] = p
    return out


def written(x):
    """JSON with one line for every entry of the tables that matter to a reader."""
    rows = [f'"{k}": ' + (json.dumps(v) if not isinstance(v, dict) or k == "strides" or k == "passes" else "{\n" + ",\n".join(f'  "{n}": {json.dumps(e)}' for n, e in v.items()) + "\n }") for k, v in x.items()]
    return "{\n " + ",\n ".join(rows) + "\n}\n"


def paths(a, out):
    m, folder = a["model"], (animal.where(a["key"]).parent if "drafts" in animal.where(a["key"]).parts else animal.root(a["key"]))
    f = {"clips": folder / m["clips"], "footfalls": folder / m["footfalls"], "made": animal.where(a["key"]).parent / f"{a['key']}.made.json"}
    return {k: out / p.name for k, p in f.items()} if out else f


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("animal")
    ap.add_argument("--out", type=Path)
    ap.add_argument("--names", default="")
    ap.add_argument("--jobs", type=int, default=1)
    ap.add_argument("--measure", action="store_true")
    ap.add_argument("--pack", type=Path)
    o = ap.parse_args()
    animal.use(o.pack)
    if o.pack and animal.root(o.animal) != o.pack.resolve():
        ap.error(f"{o.animal} does not belong to {o.pack}")
    t = time.time()
    rig = rig_of(o.animal)
    if (by := rig.animal["model"].get("made_by")) and not o.measure:
        sys.exit(f"The clips of this animal have a script of their own: {by}. After it: --measure")
    to = paths(rig.animal, o.out)
    for p in to.values():
        p.parent.mkdir(parents=True, exist_ok=True)
    if o.measure:
        heard = json.loads(paths(rig.animal, None)["footfalls"].read_text(encoding="utf-8"))
    else:
        names = o.names.split(",") if o.names else list(clips.of(rig))
        built = build(o.animal, names, o.jobs)
        writer.write(str(animal.root(o.animal) / rig.animal["model"]["file"]), str(to["clips"]), built, rig)
        writer.check(str(to["clips"]), built, rig)
        heard = writer.footfalls(built, rig, SAYS)
        to["footfalls"].write_text(json.dumps(heard, indent=1) + "\n", encoding="utf-8")
        print(f"{o.animal}: {len(built)} clips, {to['clips'].stat().st_size / 1e6:.1f} MB, {time.time() - t:.0f} s", flush=True)
    to["made"].write_text(written(measure(rig, heard)), encoding="utf-8")
    print(f"{to['made']}, {time.time() - t:.0f} s", flush=True)
    sys.exit(0 if check.report(rig, to) else 1)


if __name__ == "__main__":
    main()
