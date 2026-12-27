#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Writes the animation steps of assets/cook.json: for the horse and for the pegasus the skeleton, and every clip with the effects and sounds it starts.

  python3 art/anim/write_recipe.py [--check]

Times come from models/footfalls.json, so run it after write_clips.py. The effects are here; the sounds come from art/sound/events.py. Everything else in the recipe (models, cues) is left alone. A block cannot hold clip events on
Kiln 0.2.0-dev.33, so they live here; the step's clips win over the ones Kiln would make from blocks/animations.json, with the same names and GUIDs.
The pegasus's clips are the horse's with wings on (art/pegasus/anim/ground.py, and unbroken.py for a wild one): same names, same times, same effects and sounds, but that a wild one's wings are heard. It has none for hills. Its flight is in a file of its own,
with its times in models/flight.json (art/pegasus/anim/write_clips.py), and its hind legs up there in a third (art/pegasus/anim/hind.py). Those start nothing: what is heard and seen of a look comes from the clip of the whole animal."""
import argparse
import importlib.util
import json
import uuid
from pathlib import Path

import feeding
import herd
import taming
import write_blends

ROOT = Path(__file__).resolve().parents[2]
# skeleton and model file -> the graph in blocks/, the file of clips
ANIMALS = {"warhorse": ("animations.json", "warhorse-moves", "warhorse-clips.glb"), "pegasus": ("pegasus.animations.json", "pegasus-moves", "pegasus-ground-clips.glb")}
# what flies -> the file of its clips in the air, the file that says when what happens in them
AIR = {"pegasus": ("pegasus-air-clips.glb", "flight.json")}
# what lives in the wild with clips in a file of their own -> the graph of a wild one, and that file (art/pegasus/anim/unbroken.py). Same names and times as the horse's
WILD = {"pegasus": ("pegasus-bare.animations.json", "pegasus-bare", "pegasus-wild-clips.glb")}
# and when what happens in those the horse hasn't (art/pegasus/anim/fling.py)
ALONE = json.loads((ROOT / "models" / "pegasus-wild.json").read_text(encoding="utf-8"))["footfalls"]
# and the file that says which clips its hind legs have of their own there, and in which file those are
HIND = {"pegasus": "pegasus-hind.json"}
MOD = "kiln-warhorse"
NS = uuid.UUID("6f6d2a44-53c1-5c52-9d51-0a3c6e1f2b77")
HORSE = write_blends.HORSE
SLOTS = {joint: slot for slot, joint in json.loads((ROOT / "blocks" / "bodies.json").read_text(encoding="utf-8"))["bodies"][HORSE["names"]["body"]]["slots"].items()}
FOOT = {leg["key"]: SLOTS[leg["joints"][-1][0]] for leg in HORSE["skeleton"]["legs"]}
FORE = tuple(leg["key"] for leg in HORSE["skeleton"]["legs"] if leg["row"] == "fore")
NOSE = SLOTS[HORSE["places"]["mouth"]]
WAYS = ("_slow", "_fast", "_left", "_right", "_off", "_up", "_down")
STEPPING = ("turn", "walk", "walk_back", "strafe_left", "strafe_right", "strafe_fore_left", "strafe_fore_right", "strafe_back_left", "strafe_back_right", "turn_left", "turn_right")


def fx(name, at, slot, attach=False):
    return {"at": at, "vfx": str(uuid.uuid5(NS, f"{MOD}:vfx:{name}")), "slot": slot, "attach": attach, "comment": name}


def events(name, c):
    """The effects a clip starts, and when: the table of out/vfx/NAMES.md in words."""
    ev, clip = [], name
    for way in WAYS:                                              # another speed, side or lead of a gait, or the gait on a hill, looks like the gait
        name = name.replace(way, "") if not name.startswith("strafe") else name
    steps = sorted(((s["at"], k) for k in FOOT for s in c[k]), key=lambda s: s[0])
    at = lambda kind: [m["at"] for m in c["moments"] if m["kind"] == kind]
    one = lambda kind: at(kind)[0]
    dust = lambda effect: [fx(effect, t, FOOT[k]) for t, k in steps]
    if clip in taming.THROWS:                                     # a wild horse under its first rider: earth flies where it pushes off and where it comes down
        ev += [fx("kick-dirt", taming.AIR[clip][0], FOOT[k]) for k in ("lh", "rh") if clip in taming.AIR]
        ev += [fx("land-dust" if k in FORE else "hoof-gallop", t, FOOT[k]) for t, k in steps] + [fx("breath-hard", t, NOSE, True) for t in at("snort") + at("whinny")]
    elif clip in ALONE:                                           # and one in the air: only its breath
        ev += [fx("breath-hard", t, NOSE, True) for t in at("snort") + at("grunt")]
    elif clip in taming.NAMES:
        ev += dust("hoof-walk") + [fx("breath-hard", t, NOSE, True) for t in at("exhale") + at("snort")]
    elif name == "startle":                                       # a wild horse that jumps off: earth flies where the hind legs push, once for each
        pushes = {k: [s["at"] for s in c[k]][-1] for k in ("lh", "rh") if c[k]}
        ev += [fx("kick-dirt", t, FOOT[k]) for k, t in pushes.items()] + dust("hoof-canter") + [fx("breath-hard", t, NOSE, True) for t in at("snort") + at("exhale")]
    elif clip in herd.NAMES + feeding.NAMES:                      # the rest of a day in the wild
        ev += dust("hoof-walk") + [fx("breath-hard" if name in ("uneasy", "shake") else "breath", t, NOSE, True) for t in at("snort") + at("exhale")]
    elif name in STEPPING:
        ev += dust("hoof-walk")
    elif name == "trot":
        ev += dust("hoof-trot")
    elif name == "canter":
        ev += dust("hoof-canter")
    elif name in ("gallop", "takeoff_run"):
        ev += dust("hoof-gallop")
    elif name == "idle":
        ev += [fx("breath", t, NOSE, True) for t in at("exhale")]
    elif name == "idle_graze":
        ev += [fx("breath", t, NOSE, True) for t in at("exhale") + at("snort")]
    elif name == "idle_look":
        ev += [fx("breath-hard", one("snort"), NOSE, True)] + [fx("breath", t, NOSE, True) for t in at("exhale")]
    elif name == "idle_winded":
        ev += [fx("breath-hard", t, NOSE, True) for t in at("exhale")]
    elif name == "alert":
        ev += [fx("breath-hard", one("snort"), NOSE, True)] + [fx("breath", t, NOSE, True) for t in at("exhale")]
    elif name == "rear":
        ev += [fx("rear-slam" if k in FORE else "hoof-trot", t, FOOT[k]) for t, k in steps if k in FORE or t < one("hit")] + [fx("breath-hard", t, NOSE, True) for t in at("exhale")]
    elif name == "kick":
        ev += [fx("breath-hard", one("snort"), NOSE, True)]
        ev += [fx("kick-dirt", .29, FOOT[k]) for k in ("lh", "rh")] + [fx("kick-swing", .42, FOOT[k], True) for k in ("lh", "rh")]
        ev += dust("hoof-trot")
    elif name == "hit":
        ev += [fx("hoof-walk", t, FOOT[k]) for t, k in steps[:1]]
    elif name in ("jump", "leap"):
        t = one("takeoff")
        ev += [fx("hoof-gallop", t, FOOT[k]) for k in ("lh", "rh")] + [fx("breath-hard", t, NOSE, True) for t in at("exhale")]
    elif name == "takeoff":                                       # from a stand, up on its wings
        ev += dust("hoof-walk") + [fx("hoof-gallop", one("takeoff"), FOOT[k]) for k in ("lh", "rh")] + [fx("breath-hard", t, NOSE, True) for t in at("exhale")]
    elif name == "landing":                                       # and down again: each hoof once, then the hind ones step under
        ev += [fx("land-dust" if k in FORE else "hoof-canter", t, FOOT[k]) if t < 1.5 else fx("hoof-walk", t, FOOT[k]) for t, k in steps] + [fx("breath-hard", t, NOSE, True) for t in at("exhale")]
    elif name in ("crash", "crash_down"):                         # into the ground out of the air: the knees, then the breast; then it gets up, a hoof at a time
        ev += [fx("land-dust", one("knees"), FOOT[k]) for k in FORE] + [fx("fall-dust", one("bodyfall"), s) for s in ("Chest", "Pelvis")] + dust("hoof-walk") + [fx("breath-hard", t, NOSE, True) for t in at("exhale")]
    elif name == "land":
        ev += [fx("land-dust", t, FOOT[k]) if k in FORE else fx("hoof-skid", t, FOOT[k], True) for t, k in steps] + [fx("breath-hard", t, NOSE, True) for t in at("exhale")]
    elif name == "land_run":
        ev += [fx("land-dust" if t < .2 and k in FORE else "hoof-canter", max(t, .01), FOOT[k]) for t, k in steps] + [fx("breath-hard", t, NOSE, True) for t in at("exhale")]
    elif name in ("stop", "stop_short"):
        seen = set()
        for t, k in steps:
            early = k not in seen
            seen.add(k)
            ev += [fx("hoof-skid", t, FOOT[k], True) if early else fx("hoof-walk", t, FOOT[k])]
        ev += [fx("breath-hard", t, NOSE, True) for t in at("exhale")]
    elif name == "rise":
        ev += dust("hoof-walk") + [fx("breath-hard", t, NOSE, True) for t in at("exhale") + at("snort")]
    elif name == "death":
        t = one("bodyfall")
        ev += [fx("land-dust", one("knees"), FOOT[k]) for k in FORE]
        ev += [fx("fall-dust", t, s) for s in ("Chest", "Pelvis")] + [fx("breath", t, NOSE, True) for t in at("exhale")]
    # nothing on the very first or last instant of a clip: a loop's end is its beginning
    for e in ev:
        e["at"] = round(min(max(e["at"], .005), c["seconds"] - .005), 4)
    return sorted(ev, key=lambda e: e["at"])


def used(graph, skeleton):
    """Every clip of the graph with its loop flag, under the name Kiln itself gives it."""
    LOOPED = {"idle", "idleCombat", "walk", "run", "sprint"}
    out = {}

    def add(c, d):
        c = {"clip": c} if isinstance(c, str) else c
        loop = c.get("loop", d)
        for a in write_blends.names(c):
            out[f"{skeleton}.{a}" + ("" if loop else ".once")] = (a, loop)
    for f in ("idle", "idleCombat", "walk", "run", "sprint", "fall", "dead", "hit", "stagger"):
        if f in graph:
            add(graph[f], f in LOOPED)
    for s in graph["states"].values():
        add(s, False)
    return out


def sounds():
    """art/sound/events.py: the sounds of the same clips."""
    spec = importlib.util.spec_from_file_location("sound_events", ROOT / "art" / "sound" / "events.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--check", action="store_true", help="only say whether the recipe is up to date")
    a = ap.parse_args()
    path = ROOT / "assets" / "cook.json"
    doc = json.loads(path.read_text(encoding="utf-8"))
    # Stays "modelcook", though every step names its own tool: with any other word here `kiln cook` cooks the looks of blocks/*.json once more by itself. It would write
    # material blocks the package hasn't got, so a server refuses the cook, and make both horses' models again with the glTF's plain materials.
    doc["tool"] = "modelcook"
    foot = json.loads((ROOT / "models" / "footfalls.json").read_text(encoding="utf-8"))["clips"] | ALONE
    note = "Written by art/anim/write_recipe.py from models/footfalls.json; don't edit by hand."
    mine, n, counts = [], 0, []
    for animal, (block, moves, file) in ANIMALS.items():
        graph = json.loads((ROOT / "blocks" / block).read_text(encoding="utf-8"))["animations"][moves]
        clips, flying = {}, {}
        air, times = AIR.get(animal, (None, None))
        sky = json.loads((ROOT / "models" / times).read_text(encoding="utf-8"))["footfalls"] if air else {}
        hind = json.loads((ROOT / "models" / HIND[animal]).read_text(encoding="utf-8")) if animal in HIND else None
        legs = {f"{animal}.{clip}" + ("" if look["loop"] else ".once"): {"animation": clip, "loop": look["loop"]} for look in (hind["looks"].values() if hind else ()) for clip in look["clips"]}
        tame, day = used(graph, animal), {}
        block, moves, wild = WILD.get(animal, (None, None, None))
        runs = used(json.loads((ROOT / "blocks" / block).read_text(encoding="utf-8"))["animations"][moves], animal) if wild else {}
        for key, (name, loop) in sorted((tame | runs).items()):
            c = {"animation": name, "loop": loop}
            ev = events(name, sky.get(name) or foot[name])
            if ev:
                c["events"] = ev
                n += len(ev)
            (day if key not in tame else flying if name in sky else clips)[key] = c
        counts.append(f"{len(clips)} clips of the {animal}" + (f", {len(flying)} in the air" if air else "") + (f" and {len(legs)} of its hind legs" if legs else "") + (f", {len(day)} of a wild one" if day else ""))
        mine += [{"tool": "animcook", "op": "skeleton", "name": animal, "gltf": f"../models/{animal}.glb", "comment": note},
                 {"tool": "animcook", "op": "clips", "skeleton": animal, "gltf": f"../models/{file}", "comment": note, "tolerance": {"rotation": 0.0004}, "clips": clips}]
        if air:
            mine += [{"tool": "animcook", "op": "clips", "skeleton": animal, "gltf": f"../models/{air}", "comment": note.replace("footfalls", "flight"), "tolerance": {"rotation": 0.0004}, "clips": flying}]
        if legs:
            mine += [{"tool": "animcook", "op": "clips", "skeleton": animal, "gltf": f"../models/{hind['clips']}", "comment": note.replace("footfalls", "pegasus-hind"), "tolerance": {"rotation": 0.0004}, "clips": dict(sorted(legs.items()))}]
        if day:
            mine += [{"tool": "animcook", "op": "clips", "skeleton": animal, "gltf": f"../models/{wild}", "comment": note, "tolerance": {"rotation": 0.0004}, "clips": day}]
    rest = [s for s in doc["steps"] if not s.get("comment", "").startswith("Written by art/anim/write_recipe.py")]  # the rider's are art/rider_clips.py's, those of other animals art/kit/game.py's and art/dragon/game.py's
    doc["steps"] = mine + rest
    heard = sounds().write(doc)
    text = json.dumps(doc, indent=2, ensure_ascii=False) + "\n"
    if a.check:
        raise SystemExit(0 if text == path.read_text(encoding="utf-8") else "assets/cook.json is not up to date: run art/anim/write_recipe.py")
    path.write_text(text, encoding="utf-8")
    print(f"{', '.join(counts)}, {n} effects, {heard} sounds")


if __name__ == "__main__":
    main()
