# SPDX-License-Identifier: MIT
"""Which clips an animal has, all out of its description: {name: what makes it}. Nothing is made before it is asked for.

An animal that has something of its own (art/<key>/clips.py with `clips(rig)` -> {name: maker}) puts it over these; its `over_all(rig, name, make)` -> clip, if it has one, gets every clip last. The horse has made its clips by hand since before there was a kit (art/anim)."""
import functools
import importlib.util
from pathlib import Path

import numpy as np

from . import follow, gait as gaits, hills, leaping, lids, ride, standing, stepping, swimming, turning, waving
from .clip import drift, gait_clip
from .gait import FPS

STRIDES = 4
SIDES = (("left", 1), ("right", -1))
STOPS = (("stop", "gallop"), ("stop_short", "canter"))          # a pull at full speed, and one at less


def landings(rig):
    """{clip: (gait, "" or which of its other speeds)}: into what the animal lands out of a leap."""
    q = rig.animal["gaits"]
    fast = leaping.numbers(rig)["gait"]
    slower = "canter" if "canter" in q else fast
    ways = (("land_run", slower, ""), ("land_run_slow", slower, "_slow"), ("land_run_fast", fast, ""))
    return {n: (k, w) for n, k, w in ways if not w or w[1:] in q[k].get("also", {})}


def alive(rig, seed):
    """What wanders over a gait: neck, head, tail and arms, each in its own way; the legs know nothing of it."""
    def f(t, ph, b, T, ways={}):
        if T not in ways:
            ways[T] = standing.wanders(rig, T, seed, "gait", .45, (1, 2))
        standing.add(b, {k: w(t) for k, w in ways[T].items()})
    return f


def raised(make, lift):
    """A clip with the whole animal `lift` metres higher, every joint alike, for one whose feet are drawn lower than the places they are planted by. What lies on the ground says so itself, `clip.lies`:
    seconds -> 0 to 1, how much of the lift is taken back."""
    c = make()
    lies = getattr(c, "lies", None) or (lambda t: 0.0)

    def up(i):
        M = np.eye(4)
        M[1, 3] = lift * (1 - lies(i / FPS))
        return M
    c.frames = [{j: U @ M for j, M in f.items()} for f, U in ((f, up(i)) for i, f in enumerate(c.frames))]
    c.lies = None                                                                    # a function: not for sending between processes
    return c


def of(rig):
    """{name: maker} for this animal. Its "stand" may say "lift": so many metres higher is it in every clip than its feet are planted (raised); "seat", "place" is then that much higher too."""
    a, out = rig.animal, {}
    lazy = lambda name, make, seed, water=None, start=0.0: lambda: gait_clip(rig, name, make(), STRIDES, follow.Style(water=water), alive(rig, seed), start=start)
    for i, (name, q) in enumerate(a["gaits"].items()):
        clip, seed, start = q["clip"], 100 * (i + 1), gaits.starts(rig, name)
        speeds = functools.cache(functools.partial(gaits.speeds, rig, name))
        out |= {n: lazy(n, lambda n=n, speeds=speeds: speeds()[n], seed, start=start) for n in [clip, *(f"{clip}_{w}" for w in q.get("also", {}))]}
        for w in q.get("turns_at", [""]):
            n = f"{clip}_{w}" if w else clip
            for side, s in SIDES:
                out[f"{n}_{side}"] = lazy(f"{n}_{side}", lambda n=n, s=s, name=name, speeds=speeds: turning.round_a_turn(speeds()[n], name, s), seed, start=start)
            for way in hills.WAYS:
                if way in a.get("hills", {}):
                    out[f"{n}_{way}"] = lazy(f"{n}_{way}", lambda n=n, way=way, name=name, speeds=speeds: hills.on_a_hill(speeds()[n], name, way), seed, start=start)
    p = a.get("paces", {})
    if "walk_back" in p:
        out[p["walk_back"]["clip"]] = lazy(p["walk_back"]["clip"], lambda: gaits.gait(rig, "walk_back"), 700)
    for side, s in SIDES:
        if "strafe" in p:
            out |= {f"strafe_{w}{side}": lazy(f"strafe_{w}{side}", lambda s=s, x=x: gaits.strafe(rig, s, x), 800) for w, x in (("", 0), ("fore_", 1), ("back_", -1))}
        if "turn" in p:
            out |= {f"turn_{side}{w}": lazy(f"turn_{side}{w}", lambda s=s, x=x: gaits.turn(rig, s, x), 900) for w, x in (("", 1.0), ("_slow", a["turns"]["slow"]))}
    if "water" in a:
        w = a["water"]
        out |= {f"swim{n}": lazy(f"swim{n}", lambda s=s: swimming.Swim(rig, "swim", s), 1000, w["floats"]) for n, s in (("", 0), ("_left", 1), ("_right", -1))}
        out["tread"] = lazy("tread", lambda: swimming.Swim(rig, "tread"), 1100, w["floats"])
        out |= waving.clips(rig, lambda name, make, seed, held: lambda: gait_clip(rig, name, make(), STRIDES, follow.Style(water=w["floats"], held=held), alive(rig, seed)))
    if "stand" in a:
        out |= {n: functools.partial(getattr(standing, n), rig) for n in ("idle", "idle_winded", "alert", "idle_look", "hit", "jump", "fall", "land")}
        if "belly" in a["stand"]:
            out["death"] = functools.partial(standing.death, rig)
        if "stop" in a:
            out |= {n: lambda n=n, k=k: ride.stop_clip(rig, n, stepping.Pull(rig, gaits.gait(rig, k))) for n, k in STOPS if k in a["gaits"]}
    if a.get("poses"):
        out |= {n: functools.partial(standing.held, rig, n) for n in ("still", *a["poses"])}
    if "leap" in a:
        name = leaping.numbers(rig)["gait"]
        out["leap"] = functools.partial(leaping.leap, rig)
        lean = lambda s: turning.lean_over(leaping.leap(rig), s, turning.at(a["turns"]["lean"], a["gaits"][name]["speed"]))
        out |= {f"leap_{side}": functools.partial(lean, s) for side, s in SIDES}
        lands = lambda n, k, w: lambda: leaping.land_run(rig, n, gaits.speeds(rig, k)[a["gaits"][k]["clip"] + w])
        out |= {n: lands(n, k, w) for n, (k, w) in landings(rig).items()}
        slower = landings(rig)["land_run"][0]
        out |= {f"land_run_{side}": lambda s=s, side=side: leaping.land_run(rig, f"land_run_{side}", turning.round_a_turn(gaits.gait(rig, slower), slower, s)) for side, s in SIDES}
    own = Path(__file__).resolve().parents[1] / a["key"] / "clips.py"
    if own.exists():
        spec = importlib.util.spec_from_file_location(f"{a['key']}_clips", own)
        m = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(m)
        out |= m.clips(rig)
        for n, times in getattr(m, "BLINKS", {}).items():
            out[n] = functools.partial(lids.blinking, rig, out[n], m.LIDS, times)
        if hasattr(m, "over_all"):
            out = {n: functools.partial(m.over_all, rig, n, make) for n, make in out.items()}
    if lift := a.get("stand", {}).get("lift"):
        out = {n: functools.partial(raised, make, lift) for n, make in out.items()}
    return out
