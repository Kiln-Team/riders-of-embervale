#!/usr/bin/env python3
"""The sounds a clip starts, and when: cues.py puts them into the clips step of assets/cook.json, beside the effects art/anim/write_recipe.py
writes there. Times come from models/footfalls.json, those of the wings from models/wingbeats.json. The other animals and the dragon's feet: animals.py.

A recording strikes some hundredths of a second after it starts (LEAD, measured at pitch 1), so its event comes that much before the hoof
lands; in a loop, before the first beat means at the end of the loop.
"""
import json
import sys
import uuid
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import animals  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
NAMESPACE = uuid.UUID("708fcb13-886f-5dac-899b-604966a7c2ee")   # as in cues.py
FOOT = dict(lf="FootL", rf="FootR", lh="FootRL", rh="FootRR")
FORE = ("lf", "rf")
STEERED = ("left", "right", "climb", "climb_left", "climb_right", "dive", "dive_left", "dive_right")
SEAT, NOSE, MIDDLE = "Generic00", "Generic01", "Pelvis"

# seconds from a take's start to its strike, divided by the cue's pitch
LEAD = {
    "hoof-walk": .050 / 1.06, "hoof-walk-heavy": .050 / .94, "hoof-grass": .048 / .86,
    "hoof-trot": .049 / .95, "hoof-trot-heavy": .050 / .92, "hoof-canter": .049 / .90, "hoof-canter-heavy": .050 / .88,
    "hoof-gallop": .049 / .90, "hoof-gallop-heavy": .050 / .86,
    "tack-trot": .040, "tack-canter": .040, "tack-gallop": .040, "tack-shift": .10, "tack-walk": .10,
    # loudest .145 s after its start; the feathers begin with it
    **{f"wing-{w}{f}": .145 / .95 for w in ("beat", "strong", "hard", "hover") for f in ("", "-feathers")},
    "land": .050 / .90, "rear-stomp": .030 / .92, "bodyfall": .16 / .94, "snort": .06, "breath": .08,
    "buck-land": .085 / .98, "buck-grunt": .10 / .80,
}


def cue(name, at, slot):
    return {"at": at - LEAD.get(name, 0), "sound": str(uuid.uuid5(NAMESPACE, f"cue:{name}")), "slot": slot, "volumeHint": "Pet", "comment": name}


# How the wings sound in each clip of the flight, beat by beat (models/wingbeats.json); one name: every beat. None: a beat nobody hears. A link has only those before the next look is shown: that one brings its own.
WINGS = {
    "flap": "beat", "flap_hard": "hard", "hover": "hover", "brake": "hover",
    "hover_off": ["hover", "beat"], "harder": ["hard"], "easier": ["beat"], "rein_in": ["hover"], "hit_air": [None, "hard"],
    "surge_up": ["strong"], "leap_fly": ["strong"], "water_off": ["strong"], "water_in": ["hover"],
    "takeoff": ["hard", "strong"], "landing": ["hard", "beat"], "takeoff_run": "hard", "touchdown_run": "beat",
}
# Without a sound of their own: the wings closed or closing, and lying on the ground. There is the wind (src/AirRush.cs).
STILL = ("stoop", "tuck", "unfurl", "roll", "crash", "crash_down")
# A wild pegasus on the ground, and one under its first rider (`wild` in the same file). "rustle": only the feathers.
WINGS_WILD = {"buck": ["strong", "rustle"], "buck_left": ["strong", "hover"], "buck_right": ["strong", "hover"], "buck_up": ["hard"], "buck_hop": ["beat"], "startle": ["hard"], "startle_left": ["hard"], "startle_right": ["hard"], "shake": ["rustle", "rustle"],
              "flings": ["beat", "strong", None]}      # the third comes after the next look is shown, which brings its own
OPENED = {"buck_won": .55, "startle": .24, "startle_left": .24, "startle_right": .24, "buck_in": .36}      # feathers, as the wings are flung open
GLIDES_AT = .25     # seconds into the glide's loop at which the air along the wings begins to swell


def wings(clip, c):
    """The beats of a clip of the flight, two layers each, and the air along still wings."""
    name = clip
    for way in ("_left", "_right"):
        name = name.removesuffix(way)
    name = name.removesuffix("_climb").removesuffix("_dive").removesuffix("_rise").removesuffix("_sink")
    if name == "glide":
        return [cue("wing-glide", GLIDES_AT, MIDDLE)]
    if name in STILL:
        return []
    if name not in WINGS:
        raise SystemExit(f"{clip}: nobody has said how its wings sound (WINGS or STILL in art/sound/events.py)")
    beats, how = [b["at"] for b in c["wings"] if b["at"] < c.get("until", c["seconds"])], WINGS[name]
    how = [how] * len(beats) if isinstance(how, str) else how
    if not beats or len(how) != len(beats):
        raise SystemExit(f"{clip}: {len(beats)} beats of the wings, and WINGS in art/sound/events.py has {len(how)}")
    return [cue(f"wing-{w}{layer}", t, MIDDLE) for t, w in zip(beats, how) if w for layer in ("", "-feathers")]


def wild_wings(clip, beats):
    how = WINGS_WILD.get(clip, [])
    if len(how) != len(beats):
        raise SystemExit(f"{clip}: {len(beats)} beats of a wild one's wings, and WINGS_WILD in art/sound/events.py has {len(how)}")
    ev = [cue(c, b["at"], MIDDLE) for b, w in zip(beats, how) if w for c in (("wing-hover-feathers",) if w == "rustle" else (f"wing-{w}", f"wing-{w}-feathers"))]
    return ev + ([cue("wing-hover-feathers", OPENED[clip], MIDDLE)] if clip in OPENED else [])


GENERAL = ("leap", "wade")                                      # known clips that the general rule is meant for


def kin(clip):
    """The clip this one sounds like: its own name, or for a new one the gait, jump, landing or stop it is named after (canter_left)."""
    name = {"takeoff_run": "gallop"}.get(clip, clip)            # the pegasus's way up at a run is a gallop under beating wings
    for way in ("_slow", "_fast", "_left", "_right", "_off"):  # another speed, side or lead of a gait sounds like the gait
        name = name.replace(way, "")
    if name == "walk_low":
        return name
    first = name.split("_")[0]
    if first in ("walk", "strafe", "turn"):
        return "walk"
    return first if first in ("trot", "canter", "gallop", "jump", "stop") or first == "land" and name != "land_run" else name


def events(clip, c):
    name = kin(clip)
    steps = sorted(((s["at"], k) for k in FOOT for s in c[k]), key=lambda s: s[0])
    at = lambda kind: [m["at"] for m in c["moments"] if m["kind"] == kind]
    hard = {(s["at"], k): s.get("strength", .5) for k in FOOT for s in c[k]}
    beat = lambda gait, t, k: cue(f"hoof-{gait}" + ("-heavy" if k in FORE else ""), t, FOOT[k])
    walk = lambda some: [e for t, k in some for e in (beat("walk", t, k), cue("hoof-grass", t, FOOT[k]))]
    stride = lambda sound, leg: [cue(sound, s["at"], SEAT) for s in c[leg]]

    def one(kind):
        if not at(kind):
            raise SystemExit(f"{clip}: its sounds need the moment '{kind}', and models/footfalls.json has none (art/sound/events.py)")
        return at(kind)[0]

    def push(t):
        """Off the ground: the hind hooves where they push, or both at once if the clip doesn't say."""
        hind = [(s, k) for s, k in steps if k not in FORE and abs(s - t) < .3] or [(t, "lh"), (t, "rh")]
        return [cue("jump-effort", t, "Head"), cue("tack-canter", t + .06, SEAT)] + [beat("gallop", s, k) for s, k in hind], hind

    down = lambda t: [cue("land", t, "Chest"), cue("tack-gallop", t + .04, SEAT)]
    # First the clips of a horse in the wild: nothing on it rattles.
    if name == "buck" or name.startswith("buck_"):
        ev = [beat("gallop" if hard[s] > .6 else "walk", *s) for s in steps] + [cue("snort", t, NOSE) for t in at("snort")] + [cue("breath", t, NOSE) for t in at("exhale")]
        ev += [cue("buck-land", min(t for t, k in steps if k in FORE) + .01, "Chest")] if any(k in FORE and s > .9 for (_, k), s in hard.items()) else []
        ev += [cue("buck-squeal", t - .04, "Head") for t in at("whinny")] + [cue("buck-grunt", t + (.06 if at("whinny") else .14), "Head") for t in at("grunt")]      # at the kick itself, clear of the landing
    elif name == "flings":                               # in the air: it snorts as the head is torn up, and grunts as both hind legs go
        ev = [cue("snort", t, NOSE) for t in at("snort")] + [cue("buck-grunt", t, "Head") for t in at("grunt")]
    elif name in ("graze_wide", "graze_lift", "walk_low", "eat_hand"):
        ev = walk(steps) + [cue("breath", t, NOSE) for t in at("snort") + at("exhale")]
    elif name in ("uneasy", "shake"):
        ev = [beat("trot", t, k) for t, k in steps] if clip != name else walk(steps)                                                                                 # the step aside is a quick one
        ev += [cue("snort", t, NOSE) for t in at("snort")] + [cue("snort" if name == "shake" else "breath", t, NOSE) for t in at("exhale")]
    elif name == "startle":
        ev = [beat("canter", t, k) for t, k in steps] + [cue("snort", t, NOSE) for t in at("snort")] + [cue("jump-effort", t, "Head") for t in at("grunt")]
    elif name == "walk":
        ev = walk(steps) + stride("tack-walk", "rf")
    elif name in ("trot", "canter", "gallop"):
        ev = [beat(name, t, k) for t, k in steps] + stride(f"tack-{name}", "lf")   # the weight comes down on the leading fore
    elif name == "idle":
        ev = [cue("breath", one("exhale"), NOSE)]
    elif name in ("fall", "idle_winded"):
        ev = []   # in the air; and the code breathes for a winded horse (src/Sounds)
    elif name == "idle_graze":
        ev = [cue("breath", one("snort"), NOSE)] + walk(steps)
    elif name == "idle_look":
        ev = [cue("tack-shift", steps[0][0] - .25, SEAT), cue("snort", one("snort"), NOSE)] + walk(steps)
    elif name == "alert":
        ev = [cue("snort", one("snort"), NOSE)] + walk(steps)
    elif name == "rear":
        ev = [cue("squeal", one("whinny") - .15, "Head"), cue("rear-stomp", one("hit"), "FootL"), cue("tack-gallop", one("jingle"), SEAT), cue("tack-gallop", one("hit"), SEAT)]
        ev += [beat("trot", t, k) for t, k in steps if k not in FORE]
    elif name == "kick":
        ev = [cue("kick-grunt", one("hit") - .15, "Head"), cue("tack-canter", one("hit") - .15, SEAT)] + [beat("canter", t, k) for t, k in steps]
    elif name == "hit":
        ev = [cue("pain", one("grunt") - .03, "Head"), cue("tack-canter", one("jingle") - .03, SEAT)] + walk(steps)
    elif name == "jump":
        ev, hind = push(one("takeoff"))
        ev += [beat("gallop", t, k) for t, k in steps if (t, k) not in hind]
    elif name == "takeoff":
        ev, hind = push(one("takeoff"))
        ev += walk([s for s in steps if s not in hind])
    elif name == "landing":                              # on the spot out of the air: hind hooves, forehand, then two steps
        ev = down(one("landing")) + [beat("gallop" if k in FORE else "canter", t, k) for t, k in steps if t < 1.5] + walk([s for s in steps if s[0] >= 1.5])
    elif name in ("crash", "crash_down"):                # into the ground out of the air: feet and plates, the heavy body in them, its breath knocked out, and up again a hoof at a time
        t = one("bodyfall")
        ev = down(t) + [cue("bodyfall", t + .05, "Chest"), cue("kick-grunt", one("grunt"), "Head"), cue("tack-canter", .82, SEAT), cue("snort", one("exhale"), NOSE)] + [beat("canter", t, k) for t, k in steps]
    elif not steps and not c["moments"]:
        ev = []   # a look in the air: no hoof on the ground, only the wings
    elif name in ("land", "land_run"):
        ev = down(steps[0][0] if steps else one("landing")) + [beat("canter" if name == "land_run" else "gallop", t, k) for t, k in steps]
    elif name == "stop":
        first = {k: min(t for t, leg in steps if leg == k) for _, k in steps}
        ev = [beat("canter", t, k) for t, k in steps if t == first[k]] + walk([(t, k) for t, k in steps if t != first[k]])
        ev += [cue("tack-canter", steps[0][0] + .06, SEAT)] if steps else []
    elif name == "rise":
        ev = walk(steps) + [cue("tack-shift", steps[0][0], SEAT), cue("tack-canter", one("jingle"), SEAT), cue("snort", one("snort"), NOSE)]
    elif name == "death":
        t = one("bodyfall")
        ev = [cue("death-groan", one("grunt"), "Head"), cue("bodyfall", t, "Chest"), cue("tack-gallop", t, SEAT), cue("tack-canter", one("knees"), SEAT)] + [beat("canter", t, k) for t, k in steps]
    else:
        ev = other(steps, at, beat, walk, push, down)
        silent = sorted({m["kind"] for m in c["moments"]} - {"takeoff", "landing", "bodyfall", "snort", "exhale", "jingle"})
        if name not in GENERAL or silent:
            print(f"{clip}: a new clip, {len(ev)} sounds by the general rule" + (f"; its moments {', '.join(silent)} are silent" if silent else ""))
    if "wings" in c:
        ev += wings(clip, c)
    if "wild wings" in c:
        ev += wild_wings(clip, c["wild wings"])
    # nothing on the very first or last instant of a clip: a loop's end is its beginning
    for e in ev:
        t = e["at"] % c["seconds"] if c["loop"] else e["at"]
        e["at"] = round(min(max(t, .005), c["seconds"] - .005), 4)
    return sorted(ev, key=lambda e: e["at"])


def other(steps, at, beat, walk, push, down):
    """A clip this file doesn't know: every hoof is heard where it lands, and so are the moments that sound the same in any clip."""
    ev, hind, big = [], [], at("takeoff") + at("landing") + at("bodyfall")
    for t in at("takeoff"):
        some, feet = push(t)
        ev, hind = ev + some, hind + feet
    for t in at("landing"):
        ev += down(t)
    for t in at("bodyfall"):
        ev += [cue("bodyfall", t, "Chest"), cue("tack-gallop", t, SEAT)]
    rest = [s for s in steps if s not in hind]
    ev += [beat("gallop", t, k) for t, k in rest] if big else walk(rest)
    ev += [cue("snort", t, NOSE) for t in at("snort")] + [cue("breath", t, NOSE) for t in at("exhale")]
    return ev + [cue("tack-canter", t, SEAT) for t in at("jingle") if all(abs(t - b) > .15 for b in big)]   # those have plates of their own


def flights():
    """The clips of the flight: their hooves and moments, the beats of their wings, and for a link when the next look is shown."""
    flight = json.loads((ROOT / "models" / "flight.json").read_text(encoding="utf-8"))
    beats = json.loads((ROOT / "models" / "wingbeats.json").read_text(encoding="utf-8"))["clips"]
    ends = {n: v["goOverAt"] for part in ("links", "moves") for n, v in flight[part].items() if isinstance(v, dict) and "goOverAt" in v}
    out = {}
    for clip, c in flight["footfalls"].items():
        link = max((n for n in ends if clip == n or clip.startswith(n + "_") and clip.removeprefix(n + "_") in STEERED), key=len, default=None)
        out[clip] = c | {"wings": beats[clip]} | ({"until": ends[link]} if link and not c["loop"] else {})
    return out


def write(recipe):
    """Every clip of the recipe gets its sounds: those it has are replaced, its effects stay. -> how many sounds."""
    foot = flights() | json.loads((ROOT / "models" / "footfalls.json").read_text(encoding="utf-8"))["clips"] | json.loads((ROOT / "models" / "pegasus-wild.json").read_text(encoding="utf-8"))["footfalls"]
    count, hers = 0, animals.dragons()
    beats = json.loads((ROOT / "models" / "wingbeats.json").read_text(encoding="utf-8"))["wild"]
    for step in recipe["steps"]:
        if step.get("tool", recipe.get("tool")) != "animcook" or step.get("op") != "clips":
            continue
        key = step["skeleton"]
        if "hind-clips" in step["gltf"] or key in ("@player_skeleton", "@dragon_rider_skeleton", "@dragon_thrown_skeleton", "@dragon_finish_skeleton", "finish_spear"):  # legs laid over another look (art/pegasus/anim/hind.py): that one is heard; the riders
            continue
        if key.startswith("harpoon_"):      # a thrower and its chain are heard by what they do (src/Dragon/Show/HarpoonsHeard.cs): a clip of theirs is only one length or one height out of many
            continue
        if key != "dragon" and step["gltf"].endswith("-care-clips.glb"):
            # Separate performances with their own times, outside the gait tables. Preserve their events.
            continue
        own = animals.footfalls(key) if key in animals.HEARD else None
        winged = {n: foot[n] | {"wild wings": b} for n, b in beats.items()} if step["gltf"].endswith("/pegasus-wild-clips.glb") else {}      # the horse's clips by the same names have none
        for clip in step["clips"].values():
            # One that is cut out of another clip has no name of its own: for an animal the sounds of that one's end, for the dragon none.
            cut = step["clips"][clip["from"]] if own and "from" in clip else None
            name = (cut or clip).get("animation")
            # The dragon in the air is heard by the server's hand: she is too far away for a clip's sounds. Her feet aren't.
            mine = hers.get(name, []) if key == "dragon" else animals.trap(name) if key.startswith("trap_") else animals.events(key, name, animals.later(own[name], clip["trim"][0]) if cut else own[name]) if own else events(name, winged.get(name) or foot[name])
            both = sorted([e for e in clip.get("events", []) if "sound" not in e] + mine, key=lambda e: e["at"])
            if both:
                clip["events"] = both
            else:
                clip.pop("events", None)
            count += len(mine)
    return count
