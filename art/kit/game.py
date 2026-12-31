#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Brings a finished animal into the mod: out of what its makers hand over and of the code's own half of its description it writes everything the cook and the mod read.

  python3 art/kit/game.py leopard [scorpion ...] [--check] [--unpainted]      then art/kit/blocks.py, then the whole cook

Reads     mounts/drafts/KEY.json                the makers' half: joints, seat, gaits, water, ways up (art/kit/check.py)
          mounts/drafts/KEY.code.json           the code's half: coats, names, handling, voice, special moves (below)
          models/mounts/KEY/KEY-care-clips.glb and KEY-yard-clips.glb with their .footfalls.json, where they are: its clips at home and in the yard; each gets a state of its own and is cooked
          models/mounts/KEY/KEY.glb and its _lod1 to _lod3, KEY-clips.glb, KEY.footfalls.json, KEY.made.json, KEY-rider.glb and KEY.rider.json (art/rider_clips.py --animal KEY)
          models/mounts/KEY/KEY-hang-clips.glb and KEY-hang.made.json, where they are: what its feet and its tail do in the air on top of its clips, and the layers that show it ("layers" as in blocks/animations.json)
          blocks/KEY.materials.json             a block for each material: KEY.PART.COAT where the coats differ, else KEY.PART; PART is the material's name in the .glb
Writes    mounts/KEY.json                       both halves in one, and what the finished clips say of themselves ("made")
          blocks/KEY.animations.json            its graph: the horse's, with a clip of its own or the one that stands in ("missing") in each place, by its own speeds
          assets/cook.json                      its steps: skeleton, clips with dust and steps, each coat's model, its rider's clips
          i18n/*.json                           what its coats are called; art/pack/light/: the empty files that stand in for its model and its clips in the light package

--remove: takes these animals out again, everywhere but in mounts/drafts/, models/ and icons/. One that isn't good enough stays out of the mod that way.
--unpainted: without its model and materials, to see early whether all the rest fits. Such a recipe can't be packed.
Nothing here knows an animal by name, and none of it is anybody's work by hand: change the halves and run it again. Whatever isn't whole ends it with 2, and nothing is written.

KEY.code.json is laid over the draft as it stands, but for these words, which only this file reads:
  "coats"   as everywhere; "paint" is the coat's name in the materials (its key without KEY-, if it says nothing), "names" what players read, by language,
            "plate" the cloth and the metal behind its portrait (art/kit/portrait.py)
  "steps"   {gait or clip: {"dust": effect}}: what a foot stirs up where it comes down (art/anim/write_recipe.py has the names). How it sounds stands in art/sound/animals.py
  "moves"   {name: {"states": {state: as in blocks/animations.json}, "lay": what its description gets, "blows": rows for parts.moves}}: a special move. One whose clips aren't there yet is left out, and that is said.
            A state {"turns": clip} is that clip with its _left and _right by the turn, where it has them. {"over": "walk", "gallop" or a state of the legs, as "turn_left"} shows what the body shows then: the legs go on, and what the
            move does lies on top, in "layers": as in blocks/animations.json, each with "states" only. Two moves may name the same layer: the states of both are in it then. Such a state's own clip, if
            code asks for its length, is the one of the state's name.
            "stand_ins" beside the states: {a clip that isn't made yet: the one that is shown for it until then}; each is said as the files are written."""
import argparse
import copy
import json
import math
import re
import sys
import uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.dont_write_bytecode = True
sys.path[:0] = [str(ROOT / "art"), str(ROOT / "art" / "anim"), str(ROOT / "art" / "sound")]
import animals as sounds  # noqa: E402
from kit import animal, pack, stirs  # noqa: E402

MOD = "kiln-warhorse"
FX = uuid.UUID("6f6d2a44-53c1-5c52-9d51-0a3c6e1f2b77")      # Kiln's own rule for ids (art/anim/write_recipe.py)
SPEED = "0x251ea4f4"                                        # the engine's own number: the speed over the ground
LEVELS = [0, 0.012, 0.028, 0.065]                           # from which share of the picture's height on a coarser model does
# One gait into the next in step: all of them lie in one state of the graph, one beside the other, and the number "gait" says which one shows (src/Mounts/Goes.cs). It glides from one to the next, and while two
# are mixed the clip goes on by the mix of their lengths, so no foot ever stands still on the way. (Kiln's "sync" on a state of its own for each gait does that: until it is all there both clips stand.) Their
# rider's clips lie in one state in the same way. The states the engine calls by name stay beside it, for one that nobody rides and for steps backwards.
# An animal that is accepted as it goes says "in_step": false.
GOES, GLIDES = "goes", .2
AT = {"walk": 0, "trot": 30, "canter": 60, "gallop": 90}
# The same gaits once more, low and gathered for a leap. Which of the two says the number "lands", for there is no room for one more: the engine keeps sixteen for a creature, fills twelve, and turn, slope, gait and
# lands are ours. Up to PLAIN it is a pace that one brakes from out of a leap (its landing reads it) and the gaits are as they are, and so much as LOW further on they are gathered; its landing sees the same pace there.
# (No circle here with the number some turns further on: the picture is right then, but the length is that of the clip at the end, so a trot goes by at the walk's speed.)
PLAIN, LOW, GATHERS = 100, 1000, .3
STRIDES = 4                                                 # so many are in every clip of a gait the kit makes
# Seconds in which an animal goes into a clip that takes it from one gait to another, or from standing into one (made.json, "bridges"; src/Mounts/Bridge.cs): that begins with the picture it is in.
INTO_BRIDGE = .1
# state of the graph -> (the gait it shows, whether its other lead)
GAITS = {"walk": ("walk", False), "trot": ("trot", False), "run": ("canter", False), "canter_off": ("canter", True), "sprint": ("gallop", False), "gallop_off": ("gallop", True)}
ENGINE = {"walk": "Walk", "run": "Run", "sprint": "Sprint"}  # what the engine calls those that have a place of their own in a graph
# The states code asks every animal for (src/HorseClips.cs, Ours); each other one of the horse's is there only for an animal that has its clip.
NEEDED = {"trot", "canter_off", "gallop_off", "turn_left", "turn_right", "jump", "jump_air", "land", "leap", "leap_air", "land_run", "land_run_off", "stop", "stop_short", "alert", "wade", "swim", "tread"}
FIELDS = ("idle", "idleCombat", "walk", "run", "sprint", "fall", "dead", "hit", "stagger")
LOOPED = {"idle", "idleCombat", "walk", "run", "sprint"}
LEGS = {"idle", "walk", "canter", "gallop", "turn_left", "turn_right", "trot", "canter_off", "gallop_off", "leap", "jump", "jump_air", "land_run", "land_run_off", "land", "stop", "stop_short", "wade", "swim", "tread"}
FEET = ("FootL", "FootR", "FootRL", "FootRR", "Generic06", "Generic08", "Generic10", "Generic12", "Generic14", "Generic16", "Generic18")      # art/kit/blocks.py: the slot of each foot, in the order of its legs
NEUTRAL = {"walk": {"dust": "hoof-walk"}, "trot": {"dust": "hoof-trot"}, "canter": {"dust": "hoof-canter"}, "gallop": {"dust": "hoof-gallop"}, "land": {"dust": "land-dust"},
           "land_run": {"dust": "hoof-canter"}, "stop": {"dust": "hoof-skid"}, "stop_short": {"dust": "hoof-skid"},
           # Out of a great leap, by how hard each foot comes down: [at least this strength, effect or gait], the first that fits; weaker than all of them, none.
           # Where it runs on, the second stride (.45) is a stride like any other and has the dust of that gait, or there'd be half a second without any before the gait's own clip.
           "leap_land": {"dust": {"fore": [[.95, "leap-land"], [.75, "land-dust"], [.5, "hoof-canter"]], "hind": [[.7, "land-dust"], [.5, "hoof-canter"]]}},
           "leap_land_run": {"dust": {"fore": [[.75, "leap-land"], [.4, "canter"]], "hind": [[.7, "land-dust"], [.4, "canter"]]}},
           "leap_land_run_fast": {"dust": {"fore": [[.75, "leap-land"], [.4, "gallop"]], "hind": [[.7, "land-dust"], [.4, "gallop"]]}}}


class Fault(Exception):
    """Something isn't whole, and only its maker can put it right."""


def look(name, mod=MOD):
    """An effect's id, out of its name."""
    return str(uuid.uuid5(FX, f"{mod}:vfx:{name}"))


def over(under, more):
    """`more` laid over `under`, as everywhere in a description: tables join, everything else replaces."""
    return animal.over(copy.deepcopy(under), more)


def names(item):
    return [item] if isinstance(item, str) else [item["clip"]] if "clip" in item else [] if "over" in item else [n for x in item["blend"]["clips"].values() for n in names(x)]


def laid(layers):
    """Every clip of these layers, and the pictures that adding ones are measured from."""
    return [n for layer in layers for n in [*([layer["reference"]] if "reference" in layer else []), *(n for state in shown(layer) for n in names(state))]]


def shown(layer):
    """What a layer shows: something for each of its states, or the one thing it always shows."""
    return list(layer["states"].values()) if "states" in layer else [{k: layer[k] for k in ("clip", "blend", "loop") if k in layer}]


def mix(number, items, smoothing=-1):
    """A blend by a number of ours; where all of it would be the same, just that."""
    values = list(items.values())
    if all(v == values[0] for v in values):
        return values[0]
    return {"blend": {"input": number, "circular": False, "smoothing": smoothing, "clips": {f"{v:g}": items[v] for v in sorted(items)}}}


class Animal:
    def __init__(self, key, root=ROOT, painted=True):
        self.key, self.root, self.painted, self.notes = key, root, painted, []
        read = lambda p, what: json.loads((root / p).read_text(encoding="utf-8")) if (root / p).exists() else self.lacks(p, what)  # noqa: E731
        self.home = f"models/mounts/{key}/{key}"
        self.pack = read("riders.json", "its pack index") if (root / "riders.json").is_file() else {}
        self.owner = read("kiln.mod.json", "the pack manifest")["id"] if self.pack else MOD
        self.draft, self.code = read(f"mounts/drafts/{key}.json", "its makers' half"), read(f"mounts/drafts/{key}.code.json", "the code's half")
        self.made, foot = read(f"{self.home}.made.json", "what art/kit/make.py wrote"), read(f"{self.home}.footfalls.json", "what art/kit/make.py wrote")
        if (heard := root / f"mounts/drafts/{key}.sounds.json").exists():         # what the sound tables say of its cues (art/sound/heights.py)
            self.code = over(self.code, json.loads(heard.read_text(encoding="utf-8")))
        self.foot, self.has = foot["clips"], self.made["seconds"]
        # what is made for its taming, where that has a file of its own: more clips (KEY-wild-clips.glb), and where the body goes in those that take it somewhere
        wild = lambda end: json.loads((root / f"{self.home}-wild.{end}.json").read_text(encoding="utf-8")) if (root / f"{self.home}-wild.{end}.json").exists() else {}  # noqa: E731
        self.tames, tamed = wild("made"), wild("footfalls")
        self.foot, self.has = {**self.foot, **tamed.get("clips", {})}, {**self.has, **self.tames.get("seconds", {})}
        # what lies on top of its flight, where that has a file of its own (KEY-hang-clips.glb): how feet and tail hang by the numbers of src/HindLegs.cs, and what they do within each look. The file beside it says the layers too
        self.hangs = json.loads((root / f"{self.home}-hang.made.json").read_text(encoding="utf-8")) if (root / f"{self.home}-hang.made.json").exists() else {}
        self.has = {**self.has, **self.hangs.get("seconds", {})}
        # what it does at home and in the yard, each in a file of its own: {clip: (file, loops)}
        self.life = {n: (f"-{which}-clips", c["loop"]) for which in ("care", "yard") if (root / f"{self.home}-{which}.footfalls.json").exists()
                     for n, c in json.loads((root / f"{self.home}-{which}.footfalls.json").read_text(encoding="utf-8"))["clips"].items()}
        self.legs = [leg["key"] for leg in self.draft["skeleton"]["legs"]]
        if len(self.legs) > len(FEET):
            raise Fault(f"{key}: {len(self.legs)} legs, and there are slots for {len(FEET)}")
        self.horse = animal.load("horse")
        self.gaits = over(self.draft, {"gaits": self.code.get("gaits", {})})["gaits"]
        self.gaits = {g: q for g, q in self.gaits.items() if q}
        self.moves, self.cuts, self.lent = {}, {}, {}
        moves = {**self.code.get("moves", {}), **({"what hangs in the air": {"states": {}, "layers": self.hangs["layers"]}} if self.hangs else {})}
        for name, move in copy.deepcopy(moves).items():
            if move.get("waits"):                                                                          # its clips are made, and the code that shows them isn't in this package
                self.notes.append(f"{name} waits for {move['waits']}")
                continue
            for new, cut in move.pop("cuts", {}).items():
                self.cut(new, **cut)
            for new, other in move.pop("stand_ins", {}).items():
                self.lend(new, other)
            move["states"] = {state: self.turned(self.prefixed(item)) for state, item in move["states"].items()}
            for layer in move.get("layers", []):
                if "states" in layer:
                    layer["states"] = {state: self.turned(item) for state, item in layer["states"].items()}
            low = [c for g in AT if g in self.gaits for c in names(self.gathered(g, move["gathers"]))] if "gathers" in move else []
            gone = [c for c in [*low, *(c for state in move["states"].values() for c in names(state)), *laid(move.get("layers", []))] if c not in self.has]
            if gone:
                self.notes.append(f"{key} comes without its {name}: no clip {', '.join(dict.fromkeys(gone))}")
            else:
                self.moves[name] = move

    def cut(self, new, of, start):
        """The end of a clip that plays once, from so many seconds on, as a clip of its own: {"cuts": {NEW: {"of": CLIP, "start": seconds}}} beside a move's states."""
        if of not in self.has:
            return                                                                                         # the move doesn't come at all then
        self.cuts[new] = (of, start)
        self.has[new] = round(self.has[of] - start, 4)
        self.foot[new] = sounds.later(self.foot[of], start)
        if of in self.tames.get("seconds", {}):
            self.tames["seconds"][new] = self.has[new]

    def lend(self, new, other):
        """A clip that isn't made yet, out of one that is: {"stand_ins": {NEW: OTHER}} beside a move's states. As soon as its own is there, it has that."""
        if new in self.has:
            return
        self.lent[new], self.has[new], self.foot[new] = other, self.has[other], self.foot[other]
        self.notes.append(f"{self.key}: {other} stands in for {new}")

    def turned(self, item):
        clip = item.get("turns") if isinstance(item, dict) else None
        if not clip:
            return item
        there = all(f"{clip}_{side}" in self.has for side in ("left", "right"))
        return {**(mix("turn", {-1: f"{clip}_left", 0: clip, 1: f"{clip}_right"}) if there else {"clip": clip}), **{k: v for k, v in item.items() if k != "turns"}}

    def prefixed(self, item):
        """{"over": a gait, "with": "gather_"}: that gait's tree with a clip of its own for each of its clips, of the same length and with the same steps. Ahead only, for the walk too."""
        if not isinstance(item, dict) or "with" not in item:
            return item

        tree = self.gathered(item["over"], item["with"])
        return {**({"clip": tree} if isinstance(tree, str) else tree), **{k: v for k, v in item.items() if k not in ("over", "with")}}

    def gathered(self, gait, before):
        def put(there):
            if isinstance(there, str):
                return before + there
            if "clip" in there:
                return {**there, "clip": before + there["clip"]}
            return {**there, "blend": {**there["blend"], "clips": {at: put(x) for at, x in there["blend"]["clips"].items()}}}
        tree = put(self.stride(*{**GAITS, "canter": ("canter", False), "gallop": ("gallop", False)}[gait]))
        for n in names(tree):
            base = n.removeprefix(before)
            if n in self.has and abs(self.has[n] - self.has[base]) > .001:
                raise Fault(f"{self.key}: {n} lasts {self.has[n]:g} s and {base} {self.has[base]:g} s: it can't go on in step")
        return tree

    def lacks(self, path, what):
        raise Fault(f"{self.key}: no {path} ({what})")

    # ------------------------------------------------------------------------------------------------------------------- clips and gaits
    def clip(self, name):
        """Its own clip of this name, or the one that stands in for it."""
        seen, missing = [], self.draft.get("missing", {})
        while name not in self.has:
            seen.append(name)
            fits = [k for k in missing if name == k or name.startswith(k + "_")]
            if not fits or missing[max(fits, key=len)] in seen:
                raise Fault(f"{self.key}: no clip {seen[0]}, and \"missing\" names none that stands in for it")
            name = missing[max(fits, key=len)]
        return name

    def gait(self, name):
        """The gait it goes in when it is asked for this one. What stands in for it may be a gait, or a clip of one."""
        seen = []
        while name not in self.gaits:
            seen.append(name)
            name = self.draft.get("missing", {}).get(name)
            name = next((g for g, q in self.gaits.items() if name and name not in self.gaits and (name == q["clip"] or name.startswith(q["clip"] + "_"))), name)
            if name is None or name in seen:
                raise Fault(f"{self.key}: no gait {seen[0]}, and \"missing\" doesn't say which one stands in")
        return name

    def swap(self, item):
        """An item of the horse's graph with the animal's clips."""
        if isinstance(item, str):
            return self.clip(item)
        if "clip" in item:
            return {**item, "clip": self.clip(item["clip"])}
        b = item["blend"]
        clips = {at: self.swap(x) for at, x in b["clips"].items()}
        same = list(clips.values())
        if all(x == same[0] for x in same) and not b.get("circular"):
            return {k: v for k, v in item.items() if k != "blend"} | (same[0] if isinstance(same[0], dict) else {"clip": same[0]}) if len(item) > 1 else same[0]
        return {**item, "blend": {**b, "clips": clips}}

    def stride(self, name, off):
        """A gait as an item: by the turn, straight on by the slope, on level ground by the speed. A take or a hill nobody made is left out, not stood in for: its neighbour has the right feet."""
        g = self.gaits[self.gait(name)]
        base = g["other_lead"] if off and g.get("other_lead") else g["clip"]
        takes = {"": g["speed"], **{way: q["speed"] for way, q in g.get("also", {}).items()}}
        takes = {f"{base}_{way}" if way else base: v for way, v in takes.items() if (f"{base}_{way}" if way else base) in self.has}
        if base not in takes:
            raise Fault(f"{self.key}: no clip {base}")
        long = {round(self.has[n], 3) for n in self.has if n in takes or any(n == f"{clip}_{side}" for clip in takes for side in ("left", "right", "up", "down"))}
        if len(long) > 1:                                   # they are mixed picture by picture, and the rider has one clip for all of them
            raise Fault(f"{self.key}: the takes of its {name} are of different length: {', '.join(f'{x} s' for x in sorted(long))}")
        level = mix(SPEED, {v: clip for clip, v in takes.items()})

        def way(side):
            there = {v: f"{clip}_{side}" for clip, v in takes.items() if f"{clip}_{side}" in self.has}
            return mix(SPEED, there) if there else None
        sides, hills = {s: way(s) for s in ("left", "right")}, {s: way(s) for s in ("down", "up")}
        if hills["down"] and hills["up"]:
            level = mix("slope", {-1: hills["down"], 0: level, 1: hills["up"]})
        if (sides["left"] is None) != (sides["right"] is None):
            raise Fault(f"{self.key}: {base} turns to one side only")
        return mix("turn", {-1: sides["left"], 0: level, 1: sides["right"]}) if sides["left"] else level

    def goes(self):
        """All its gaits in one item, mixed by the number "gait"; and all of them gathered as well, if one of its moves has clips for that ("gathers": what comes before their names)."""
        def row(items):
            return {"blend": {"input": "gait", "circular": False, "smoothing": GLIDES, "clips": {f"{at}": items[at] for at in sorted(items)}}}
        there = [g for g in AT if g in self.gaits]
        plain = {AT[g]: self.stride(g, False) for g in there}
        before = next((move["gathers"] for move in self.moves.values() if "gathers" in move), None)
        if before is None:
            return row(plain)
        low = {AT[g]: self.gathered(g, before) for g in there}
        return {"blend": {"input": "lands", "circular": False, "smoothing": GATHERS, "clips": {f"{PLAIN}": row(plain), f"{LOW}": row(low)}}}

    @staticmethod
    def lands(item):
        """A state that goes by "lands", for an animal that has its gaits gathered too: the same clips at the same paces with LOW on top."""
        blend = item.get("blend")
        if not blend or blend["input"] != "lands":
            return item
        paces = sorted((float(at), clip) for at, clip in blend["clips"].items())
        assert paces[-1][0] < PLAIN and not blend["circular"], item
        clips = {**{f"{at:g}": clip for at, clip in paces}, f"{PLAIN}": paces[-1][1], f"{LOW}": paces[0][1], **{f"{LOW + at:g}": clip for at, clip in paces if at > 0}}
        return {**item, "blend": {**blend, "clips": copy.deepcopy(clips)}}

    # ------------------------------------------------------------------------------------------------------------------------- the graph
    def graph(self):
        horse = json.loads(((ROOT if self.pack else self.root) / "blocks" / "animations.json").read_text(encoding="utf-8"))["animations"][self.horse["names"]["graph"]]
        whole = lambda item: {"clip": item} if isinstance(item, str) else item  # noqa: E731
        out = {"clips": f"{self.home}-clips.glb", "skeleton": self.key, "retarget": {}}
        for f in FIELDS:
            if f not in GAITS:
                out[f] = self.swap(horse[f])
        fade = lambda gait, there: {"blendIn": self.gaits[self.gait(gait)].get("fade", there["blendIn"])}  # noqa: E731
        ahead = self.stride("walk", False)
        ways = {at: ahead if any(n in ("walk", "walk_left") for n in names(item)) else self.clip(item) for at, item in horse["walk"]["blend"]["clips"].items()}
        out["walk"] = {"blend": {**horse["walk"]["blend"], "clips": ways}, **fade("walk", horse["walk"])}
        for f in ("run", "sprint"):
            out[f] = {**whole(self.stride(GAITS[f][0], False)), **fade(GAITS[f][0], horse[f])}
        states = {}
        canter, gallop = self.gaits[self.gait("canter")], self.gaits[self.gait("gallop")]
        wild = self.code.get("parts", {}).get("herds")
        for name, there in horse["states"].items():
            if name.startswith("buck_") and not wild:                                                      # its clips are there, and nobody can ride it wild yet
                continue
            if name in GAITS:
                states[name] = {**whole(self.stride(*GAITS[name])), "loop": True, **fade(GAITS[name][0], there)}
            elif name in NEEDED or all(n in self.has for n in names(there)):
                states[name] = whole(self.swap(there))
                if name.startswith("land_run") and "blend" in states[name]:                                  # the horse's speeds in it are its own
                    speeds = {5.4: canter.get("also", {}).get("slow", {}).get("speed", canter["speed"] * .72), 7.5: canter["speed"], 12: max(gallop["speed"], canter["speed"] + 1)}
                    self.speeds(states[name], speeds)
            if name in states:
                states[name] = {k: v for k, v in {**states[name], "loop": there.get("loop", False)}.items()}
        if self.in_step():
            states[GOES] = {**self.goes(), "loop": True, "blendIn": out["walk"]["blendIn"]}
        for name, bridge in self.bridges().items():
            slow, fast = f"{name}_slow", f"{name}_fast"
            states[name] = {**(whole(mix(SPEED, dict(zip(bridge["speeds"], (slow, fast))))) if slow in self.has else {"clip": name}), "loop": False, "blendIn": INTO_BRIDGE}
        for move in self.moves.values():
            for name, state in move["states"].items():
                if name in states:
                    raise Fault(f"{self.key}: a move has the state {name}, and there is one of that name")
                states[name] = self.filled(whole(state), {**out, **states})
                if "over" in state:
                    gait = {"walk": out["walk"], "canter": out["run"], "gallop": out["sprint"]}.get(state["over"]) or states.get(state["over"]) or self.lacks(f"state {state['over']} to lay {name} over", "walk, gallop, or one of its legs' states")
                    states[name] = {**{k: copy.deepcopy(v) for k, v in gait.items() if k in ("clip", "blend")}, **{k: v for k, v in state.items() if k != "over"}}
        if any("gathers" in move for move in self.moves.values()):
            states = {name: self.lands(state) if name != GOES else state for name, state in states.items()}
        # Those that leave a loop, wherever it is, take longer to go over than those that go on from where another one ends.
        states |= {name: {"clip": name, "loop": loop, "blendIn": .4 if name.endswith("_out") or name in ("bed_drop", "bed_wake", "bed_up", "bed_up_quick") else .25 if name == "greet" else .15} for name, (_, loop) in self.life.items()}
        out["states"], self.states = states, set(states)
        layers = {}
        for move in self.moves.values():
            for layer in move.get("layers", []):
                if "states" not in layer:                                                                  # it is always on
                    if layer["name"] in layers:
                        raise Fault(f"{self.key}: two moves have a layer {layer['name']}")
                    layers[layer["name"]] = whole(layer)
                    continue
                there = layers.setdefault(layer["name"], {**layer, "states": {}})
                if {k: v for k, v in there.items() if k != "states"} != {k: v for k, v in layer.items() if k != "states"} or "states" not in there or there["states"].keys() & layer["states"].keys():
                    raise Fault(f"{self.key}: two moves say something else of the layer {layer['name']}")
                there["states"] = {**there["states"], **{name: whole(state) for name, state in layer["states"].items()}}
        if layers:
            out["layers"] = list(layers.values())
        rows = [("walk", "Walk"), ("trot", "trot"), ("canter", "Run"), ("gallop", "Sprint")]
        out["gaits"] = [{"state": state, "enterAt": self.gaits[g]["from"], "leaveBelow": self.gaits[g]["until"]} for g, state in rows if g in self.gaits]
        parts = self.code.get("parts", {})
        # A wild one that hunts, or steals, leaps by Kiln's flight. Its mark comes with the clips of that, as `parts.herds` does.
        hunts = any((move.get("lay", {}).get("parts", {}).get("herds") or {}).get(game) for move in self.moves.values() for game in ("hunts", "steals"))
        if animal.needs_flight(parts) or hunts:
            out["flightRoles"] = {"grounded": "Idle", "looks": "mod"}                                        # Kiln moves a body freely only for a graph that says so (src/Dives.cs)
        # Take the chains and any attached toes from the same rig as the slots.
        # The graph owns the ray settings and the states in which feet stay off.
        if self.draft["skeleton"].get("solver") and "feet" in self.code:
            legs = animal.legs(self.draft["skeleton"]["legs"])
            chains = [[group[0] for group in leg["joints"]] for leg in legs]
            along = {joint: group[0] for leg in legs for group in leg["joints"] for joint in group[1:]}
            out["feet"] = {"legs": chains, **({"along": along} if along else {}), **self.code["feet"]}
        return out

    def filled(self, item, there):
        """{"over": a state} inside a blend: all that state shows, in this place."""
        if not isinstance(item, dict) or "blend" not in item:
            return item

        def put(x):
            if not isinstance(x, dict) or "over" not in x:
                return self.filled(x, there)
            shows = there.get(x["over"]) or self.lacks(f"state {x['over']} to mix with others", "one before this move")
            shows = copy.deepcopy({k: v for k, v in shows.items() if k in ("clip", "blend")})
            return shows["clip"] if "clip" in shows else shows
        return {**item, "blend": {**item["blend"], "clips": {at: put(x) for at, x in item["blend"]["clips"].items()}}}

    @staticmethod
    def speeds(item, by):
        if isinstance(item, dict) and "blend" in item:
            b = item["blend"]
            if b["input"] == SPEED:
                b["clips"] = {f"{by[float(at)]:g}": x for at, x in b["clips"].items()}
            for x in b["clips"].values():
                Animal.speeds(x, by)

    # ------------------------------------------------------------------------------------------------------------------ what the cook does
    def effect(self, name):
        return look(name, self.owner if name in self.pack.get("effects", ()) else MOD)

    def events(self, clip, on_top=False):
        """What its feet stir up, what else flies (art/kit/stirs.py), and what is heard of it (art/sound/animals.py). One that lies on top of a gait says nothing of the feet: the gait does."""
        if self.file(clip) == "-hang-clips":                                                                # what hangs makes no sound of its own
            return []
        c = self.foot[clip]
        clip, _ = self.cuts.get(clip, (clip, 0))
        if on_top:
            c = {k: v for k, v in c.items() if k not in self.legs}
        return sorted(self.dust(clip, c) + stirs.events(self.key, clip, c, self.effect) + (sounds.events(self.key, clip, c) if sounds.heard(self.key) else []), key=lambda e: e["at"])

    def dust(self, clip, c):
        says, clip = over(NEUTRAL, self.code.get("steps", {})), sounds.plain(clip)
        kin = [k for k in says if clip == k or clip.startswith(k + "_")]
        step = says[max(kin, key=len)] if kin else None
        if not step or not step.get("dust"):
            return []
        out = []
        t = lambda at: round(min(max(at, .005), c["seconds"] - .005), 4)  # noqa: E731
        for i, (slot, leg) in enumerate(zip(FEET, self.legs)):
            for foot in c.get(leg, []):
                name = step["dust"]
                if isinstance(name, dict):
                    # From its second stride on a clip that runs on treads as any gait does, however hard its maker says a foot comes down there.
                    hard = min(foot.get("strength", 1), .45) if foot["at"] >= c.get("stride", math.inf) - 1e-3 else foot.get("strength", 1)
                    name = next((effect for least, effect in name["fore" if i < 2 else "hind"] if hard >= least), None)
                    name = says[name]["dust"] if name in says else name
                if name:
                    out.append({"at": t(foot["at"]), "vfx": self.effect(name), "slot": slot, "attach": False, "comment": name})
        return out

    def file(self, clip):
        """The end of the name of the file that a clip is in."""
        return next((end for end, more in (("-wild-clips", self.tames), ("-hang-clips", self.hangs)) if clip in more.get("seconds", {})), "-clips")

    def steps(self, graph):
        note = f"Written by art/kit/game.py for {self.key}; don't edit by hand."
        clips = {}

        def add(item, loop, on_top=False):
            loop = item.get("loop", loop) if isinstance(item, dict) else loop
            for name in names(item):
                full = f"{self.key}.{name}" + ("" if loop else ".once")
                # The body has it as well, and there it says its steps.
                if on_top and full in clips:
                    continue
                of, start = self.cuts.get(name, (None, 0))
                what = {"from": f"{self.key}.{of}.once", "trim": [start, self.has[of]]} if of else {"animation": self.lent.get(name, name)}
                clips[full] = {**what, "loop": loop} | ({"events": ev} if (ev := self.events(name, on_top)) else {})
        for f in FIELDS:
            add(graph[f], f in LOOPED)
        for name, state in graph["states"].items():
            if name not in self.life:
                add(state, False)
        for layer in graph.get("layers", []):
            for state in shown(layer):
                add(state, False, True)
            if "reference" in layer:
                add(layer["reference"], False, True)
        out = [{"tool": "animcook", "op": "skeleton", "name": self.key, "gltf": f"../{self.home}.glb", "comment": note},
               *({"tool": "animcook", "op": "clips", "skeleton": self.key, "gltf": f"../{self.home}{which}.glb", "comment": note, "tolerance": {"rotation": 0.0004}, "clips": some}
                 for which in ("-clips", "-wild-clips", "-hang-clips") if (some := {n: c for n, c in sorted(clips.items()) if self.file(n.removeprefix(f"{self.key}.").removesuffix(".once")) == which}))]
        for which in sorted({file for file, _ in self.life.values()}):
            out.append({"tool": "animcook", "op": "clips", "skeleton": self.key, "gltf": f"../{self.home}{which}.glb", "comment": note, "tolerance": {"rotation": 0.0004},
                        "clips": {f"{self.key}.{n}" + ("" if loop else ".once"): {"animation": n, "loop": loop} for n, (file, loop) in sorted(self.life.items()) if file == which}})
        file, rider = self.root / f"models/mounts/{self.key}/{self.key}.rider.json", []
        if file.exists():
            step = json.loads(file.read_text(encoding="utf-8"))
            rider = [name.removeprefix("rider_") for name in step["clips"]]
            # Its file is named after the clip: under the horse's names every animal's rider would be written over the horse's. The guid, which is what the code asks for, is the clip's own already.
            out.append({**step, "comment": note, "clips": {f"{self.key}.{name}": {"animation": name, **clip} for name, clip in step["clips"].items()}})
        else:
            self.notes.append(f"{self.key}: no {self.key}.rider.json, so whoever rides it sits as on the horse")
        return out + self.models(note), rider

    def seats(self, out, rider):
        """What its rider has a clip for because only this animal does it ("own": src/Mounts/RiderClips.cs), and what the code would look for and there is none ("without")."""
        turned = [f"{gait}{side}" for gait in ("walk", "trot", "canter", "gallop", "swim") for side in ("_left", "_right")]
        base = lambda name: name.removesuffix("_left").removesuffix("_right") if name in turned else name  # noqa: E731
        fights = out.get("fights") or {}
        known = {name for name in [*LEGS - {"idle", "turn_left", "turn_right", "jump_air", "wade"}, *turned] if base(name) not in out["missing"] and not (base(name).endswith("_off") and base(name) not in self.has)}
        known |= {name for name, blow in (("rear", "front"), ("kick", "behind")) if fights.get(blow)}
        there = {name.removeprefix("saddle_") for name in rider if name.startswith("saddle_")}
        # Code finds them by the state the animal shows (RiderClips.Through): a clip that still waits for its move would only take a place on the player's graph (src/Mounts/RiderRoom.cs).
        shown = lambda name: name in self.states or name.removesuffix("_left").removesuffix("_right") in self.states  # noqa: E731
        own = sorted(name for name in there - known if (name in self.has or name in self.states) and shown(name) and not name.startswith(("up_", "down_")) and name not in LEGS - {"turn_left", "turn_right"} and name not in turned and name not in ("rear", "kick"))
        # A pose whose clip isn't there is refused with the whole state it lies in, and the riders of other animals have theirs in it too (src/Mounts/RiderRoom.cs). What the draft names is left out until it is made.
        asks, waits = self.code["rider"], []

        def made(names, first):
            waits.extend(first + name for name in names if first + name not in rider)
            return [name for name in names if first + name in rider]

        lists = {}
        own = sorted({*own, *made(asks.get("own", []), "saddle_")})
        if "through" in asks:
            lists["through"] = {state: seat for state, seat in asks["through"].items() if seat in own}
        if "bare" in asks:
            lists["bare"] = made(asks["bare"], "bare_")
        if "holds" in asks:
            lists["holds"] = [name for name in asks["holds"] if name in lists["bare"]]
        if air := asks.get("bare_air"):
            # Each has a twin under the saddle.
            twin = lambda name: f"air_{name}" in own or f"air_{name}" not in asks.get("own", [])  # noqa: E731
            also = [name for name in made(air["also"], "bare_air_") if twin(name)]
            lists["bare_air"] = {**air, "also": also, "through": {name: seat for name, seat in air.get("through", {}).items() if seat in also and twin(name)}} if also else False
        if waits:
            self.notes.append(f"{self.key}: its rider's clips {', '.join(sorted(waits))} aren't made yet, so they are left out")
        without = sorted({*(f"saddle_{name}" for name in known - there), *asks.get("without", [])} - set(rider))
        if without:
            self.notes.append(f"{self.key}: its rider has no clip of their own for {', '.join(without)}")
        # One quiet seat beside each clip they ride with, for whoever aims (src/QuietSeat.cs). They go on in step, so only an animal whose gaits do has them.
        rides = {"aims"} | {f"aims_{name}" for name in (known & there) | set(own)}
        aims = sorted(f"saddle_{name}" for name in there & rides) if self.in_step() else []
        # description() overlays these on the draft. Even an empty list must replace one the draft supplied.
        if own or "own" in asks:
            lists["own"] = own
        if without or "without" in asks:
            lists["without"] = without
        if aims:
            lists["aims"] = aims
        return lists

    def models(self, note):
        """One model for each coat: the same mesh, other materials. One that lives in the wild has another without tack, KEY_bare.glb."""
        if not self.painted:
            return []
        from kit import glb
        meshes = {}
        for which, home, what in (("model", self.home, "its painted model"), *([("bare", f"{self.home}_bare", "its model without tack, for the wild one")] if self.wild else [])):
            path = self.root / f"{home}.glb"
            parts = [m["name"] for m in glb.read(path)[0].get("materials", [])] if path.exists() else self.lacks(f"{home}.glb", what)
            if not parts:
                raise Fault(f"{self.key}: {home}.glb has no materials: that is the skeleton, not the painted model")
            meshes[which] = home, parts, [f"../{home}_lod{i}.glb" for i in (1, 2, 3) if (self.root / f"{home}_lod{i}.glb").exists()]
        file = f"blocks/{self.key}.materials.json"
        blocks = json.loads((self.root / file).read_text(encoding="utf-8"))["materials"] if (self.root / file).exists() else self.lacks(file, "its materials")
        out, used = [], set()
        for i, coat in enumerate(self.coats()):
            coat = {"paint": coat["key"].removeprefix(f"{self.key}-"), **self.code["coats"][i], **coat}
            for which, (home, parts, lods) in meshes.items():
                of = {}
                for part in parts:
                    # A part that had to be cut in two (one has room for 65,535 corners) wears the same paint: hair_back is hair.
                    fits = [n for p in (part, part.split("_")[0]) for n in (f"{self.key}.{p}.{coat['paint']}", f"{self.key}.{p}", p) if n in blocks]
                    if not fits:
                        raise Fault(f"{self.key}: {file} has no {self.key}.{part}.{coat['paint']} and no {self.key}.{part} for the material {part}")
                    of[part] = fits[0]
                used |= set(of.values())
                out.append({"tool": "modelcook", "op": "model", "gltf": f"../{home}.glb", "lods": lods, "pixelSizes": [LEVELS[0], *LEVELS[4 - len(lods):]], "skeleton": self.key, "materialMap": of,
                            "name": coat[which], "stem": coat[which].replace("/", "_"), "mode": "new", "comment": note})
        if idle := set(blocks) - used:
            self.notes.append(f"{self.key}: no part of the model wears {', '.join(sorted(idle))}")
        return out

    def coats(self):
        """The first coat's model is the body's own (art/kit/blocks.py)."""
        homes = [self.home if i == 0 else f"models/mounts/{self.key}/{coat['key']}" for i, coat in enumerate(self.code["coats"])]
        return [{**{k: v for k, v in coat.items() if k not in ("paint", "names", "plate")}, "model": home, **({"bare": f"{home}_bare"} if self.wild else {})} for coat, home in zip(self.code["coats"], homes)]

    @property
    def wild(self):
        """Whether it lives in the wild too: its herds stand in the code's half, or come with one of its moves."""
        return any((half.get("parts") or {}).get("herds") for half in (self.code, *(move.get("lay", {}) for move in self.moves.values())))

    # ------------------------------------------------------------------------------------------------------------------- the description
    def description(self, rider):
        code = {k: v for k, v in self.code.items() if k not in ("steps", "moves", "comment", "in_step", "tack", "feet")}
        out = {k: v for k, v in over(self.draft, code).items() if k not in ("film", "key", "format")}
        # What only the horse says about one of its gaits, sides and the like must not come up from under it (`like`).
        for table in ("paces", "mounting", "seat"):
            out[table] = {**{k: False for k in self.horse.get(table, {}) if k not in out.get(table, {})}, **out.get(table, {})}
        out["gaits"] = {k: False for k in self.horse["gaits"] if k not in self.gaits}
        for name, g in self.gaits.items():
            if there := self.horse["gaits"].get(name):
                out["gaits"][name] = {**{k: False for k in there if k not in g and k != "state"}, **g}
                if also := there.get("also"):
                    out["gaits"][name]["also"] = {**{k: False for k in also if k not in g.get("also", {})}, **g.get("also", {})}
        out["mounting"] = self.mounting(out["mounting"])
        out["names"] = {"body": f"{self.key}-body", "graph": f"{self.key}-moves"}
        out["model"] = {"file": f"{self.home}.glb", "clips": f"{self.home}-clips.glb", "footfalls": f"{self.home}.footfalls.json", "made_by": "art/kit/make.py"}
        out["skeleton"] = {**self.draft["skeleton"]}
        # The code asks for legs and gaits by the horse's names, and never for a clip that stands in for one of its own.
        out["missing"] = {k: v for k, v in self.draft.get("missing", {}).items() if k in LEGS and v in LEGS and k not in self.has} | {g: self.gait(g) for g in ("trot", "canter", "gallop") if g not in self.gaits}
        out["handling"] = self.handling(code.get("handling", {}))
        out["coats"] = self.coats()
        out["creature"] = {"tame": f"mount-{self.key}", "wild": f"wild-{self.key}", "pet": f"{self.key}-", **code.get("creature", {})}
        out["rider"] = {"clips": self.key, **code["rider"], **self.seats(out, rider)} if rider else {"clips": "", "short": ""}
        out["made"] = self.measured(out)
        b, hit, bumps = out.setdefault("blocks", {}), self.draft["room"]["hit"], self.draft["room"]["bumps"]
        b.setdefault("size", dict(bumps))
        # Kiln refuses a capsule that is wider than it is high, and with it the whole mod: a flat animal's are as high as they are wide. Its own way about goes by `size`, as flat as it is.
        b.setdefault("colliders", [{"shape": "capsule", **c, "height": max(c["height"], round(2 * c["radius"], 3))} for c in (hit, bumps)])
        b.setdefault("sphere", {"radius": round(hit["radius"] * 1.25, 3), "ahead": 0.0})
        b.setdefault("bounds", self.draft["room"]["bounds"])
        b.setdefault("models", False)
        run = self.gaits[self.gait("canter")]
        b.setdefault("runs_from", round((self.gaits["walk"]["speed"] + run["until"]) / 2, 2))
        listed = []
        for move in self.moves.values():
            out = over(out, move.get("lay", {}))
            listed += move.get("blows", [])
        if listed:
            out["parts"]["moves"] = listed
        if heat := (out.get("parts") or {}).get("heat"):
            # The server hears no footstep sounds. Give its burning prints the very same times and places, in the game's axes.
            plants = heat["plants"]
            clips = {g: q["clip"] for g, q in self.gaits.items()}
            clips.update({g + "_off": q["other_lead"] for g, q in self.gaits.items() if q.get("other_lead")})
            for name in ("walk_back", "wade", "climb"):
                clips[name] = name
            for name, clip in clips.items():
                if not (step := self.foot.get(clip)):
                    continue
                feet = sorted([s["at"] % step["seconds"], s["pos"][0], s["pos"][2]] for leg in self.legs for s in step.get(leg, []))
                if feet:
                    plants[name] = {"seconds": step["seconds"], "feet": feet}
        return {"format": 1, "key": self.key, "like": "horse", "comment": f"Made by art/kit/game.py from mounts/drafts/{self.key}.json and {self.key}.code.json: change those and run it again.", **out}

    def mounting(self, m):
        """Where its legs stand far out, whoever gets on does so between two of them: straight in from the side, if the makers' half says nothing else ("gate")."""
        corners = m["outline"]
        # Where the hands and a foot take hold on the way is in the clips already (art/anim/mount.py): nothing in the game asks for it.
        m = {**m, **{way: {k: v for k, v in m[way].items() if k not in ("hold", "step")} for way in ("up", "down") if isinstance(m.get(way), dict)}}

        def reaches(z):
            """Metres its outline goes out to the left there."""
            walls = [a[0] + (b[0] - a[0]) * (z - a[1]) / (b[1] - a[1]) for a, b in zip(corners, corners[1:] + corners[:1]) if (a[1] - z) * (b[1] - z) < 0]
            return -min(walls) if walls else 0

        if "gate" not in m and abs(m["up"]["stand"][0]) <= (out := reaches(m["up"]["stand"][1])):
            m = {**m, "gate": {"place": [round(-out - .08, 2), m["up"]["stand"][1]], "half": .35}}
        if m.get("fall"):                                          # who is thrown off comes down beside it, not on its legs
            way = m["fall"]["way"]
            # It begins in the saddle, wherever the makers have moved that since.
            (_, _, up, on, *_), (_, high, back), lands = way[0], self.draft["seat"]["place"], m["fall"]["lands"]
            way = [[t, aside, round(y * high / up, 3), round(z + (back - on) * max(0, 1 - t / lands), 3), *rest] for t, aside, y, z, *rest in way]
            m = {**m, "fall": {**m["fall"], "way": way}}
            if (far := reaches(way[-1][3]) + .25) > way[-1][1]:
                m = {**m, "fall": {**m["fall"], "way": [[t, round(aside * far / way[-1][1], 3), *rest] for t, aside, *rest in way]}}
        return m

    def handling(self, says):
        """What follows from its size and its speeds, as the horse's numbers do from the horse's; what the code's half says wins."""
        horse, floats = self.horse["handling"], self.draft["water"]["floats"]
        share, middle, fast = floats / self.horse["water"]["floats"], self.gaits[self.gait("canter")], self.gaits[self.gait("gallop")]
        rows, eases = self.draft["turns"]["rate"], horse["rate_ease"]
        at = [i * (len(eases) - 1) / max(len(rows) - 1, 1) for i in range(len(rows))]
        out = {"back": abs(self.draft.get("paces", {}).get("walk_back", {}).get("speed", horse["back"])), "hard_stop_from": middle["until"], "long_stop_from": round((middle["speed"] + fast["speed"]) / 2, 2),
               "leap_from": round(min(horse["leap_from"], middle["until"]), 2), "rate_ease": [round(eases[int(x)] + (eases[min(int(x) + 1, len(eases) - 1)] - eases[int(x)]) * (x - int(x)), 3) for x in at],
               "water": {k: round(horse["water"][k] * share, 3) for k in ("wet_from", "wades_from", "wades_until", "swims_until")}}
        return over(out, says)

    def bridges(self):
        """The clips that lead from one of its gaits into another, or out of standing: each alone, or as two takes for a slow and a fast ground ("speeds") of the same length."""
        out, file = {}, self.root / f"{self.home}.rider.json"
        rides = json.loads(file.read_text(encoding="utf-8"))["clips"] if file.exists() else {}
        for name, bridge in self.made.get("bridges", {}).items():
            # Without a clip of theirs they would begin the gait with the bridge, and be off its stride from its end on.
            if f"rider_saddle_{name}" not in rides:
                self.notes.append(f"{self.key} comes without the way over {name}: its rider has no clip for it")
                continue
            takes = [n for n in (f"{name}_slow", f"{name}_fast") if n in self.has]
            if not takes and name not in self.has:
                self.notes.append(f"{self.key} comes without the way over {name}: no such clip")
                continue
            if takes and (len(takes) == 1 or len(bridge.get("speeds", [])) != 2 or abs(self.has[takes[0]] - self.has[takes[1]]) > .002):
                raise Fault(f"{self.key}: {name} has to be two clips of one length, _slow and _fast, with the two speeds they are made for")
            if not 0 < bridge["until"] <= self.has[takes[0] if takes else name]:
                raise Fault(f"{self.key}: {name} is shorter than the {bridge['until']} s after which what it leads into begins")
            out[name] = bridge
        return out

    def in_step(self):
        """Whether its gaits hand their stride on. Every clip of a gait has to hold as many strides as any other, then the same share of the clip is the same moment of a stride. What leads out of
        one into another (walk_to_trot) is none of it."""
        if not self.code.get("in_step", True):
            return False
        if leads := [g for g, q in self.gaits.items() if q.get("other_lead")]:
            raise Fault(f"{self.key}: its {leads[0]} has another lead, and there the feet come down the other way round: its gaits can't go on in step")
        for g, stride in self.made["strides"].items():
            odd = {n: s for n, s in self.has.items() if (n == g or n.startswith(g + "_")) and "back" not in n and "_to_" not in n and abs(s / stride - STRIDES) > .01}
            if odd:
                raise Fault(f"{self.key}: the clips of its {g} don't hold {STRIDES} strides each, so they can't go on in step: {odd}")
        return True

    def measured(self, out):
        """What its clips say of themselves, in the words of src/Mounts/Clips.cs."""
        def said(value): return {value} if isinstance(value, str) else {x for v in (value.values() if isinstance(value, dict) else value) for x in said(v)} if isinstance(value, (dict, list)) else set()
        wild = said([m.get("lay", {}).get("parts", {}).get("herds") for m in self.moves.values()])          # what it shows of its other clips when it is wild
        sec = {name: s for name, s in self.has.items() if name in LEGS or name in wild or name in ("idle_winded", "idle_look", "idle_graze", "alert", "rise", "rear", "kick") or any(name in (*names(x), state) for m in self.moves.values() for state, x in m["states"].items())}
        for name in ("land", "stop", "stop_short"):
            sec[name] = self.has[self.clip(name)]
        for name, s in self.horse["made"]["seconds"].items():       # what the horse has and this one doesn't, code would start on it
            sec.setdefault(name, self.has.get(name, False))
        begins = {}
        for new, before in self.made.get("begins", {}).items():
            for old, (at, *_) in before.items():
                if new in LEGS and old in LEGS:
                    begins.setdefault(old, {})[new] = at
        for old, there in self.horse["made"]["begins"].items():
            begins[old] = {**{new: False for new in there}, **begins.get(old, {})} if old in begins else False
        lands = self.made.get("passes", {}).get("land_run") or self.has.get("land_run") or self.has[self.clip("land_run")]
        lo, hi = self.draft["room"]["bounds"]["min"], self.draft["room"]["bounds"]["max"]
        tall = max([hi[1], *(p["height"] for p in self.draft["room"].get("poses", []))])
        top = self.gaits[self.gait("gallop")]["speed"]
        shown = {n for m in self.moves.values() for x in m["states"].values() for n in names(x)}
        springs = {n: {"takeoff": s["takeoff"], "begins": s["begins"]} for n, s in self.made.get("springs", {}).items() if n in shown}
        step = {"in_step": {"strides": STRIDES}} if self.in_step() else {}
        bridges = {name: {k: bridge[k] for k in ("from", "to", "begins", "until") if k in bridge} for name, bridge in self.bridges().items()}
        ways = {clip: [[round(x + 0.0, 4) or 0 for x in row] for row in rows] for clip, rows in self.tames.get("ways", {}).items() if clip in sec}
        return {"comment": "What the finished clips and the model say of themselves.", "seconds": sec, "begins": begins, **({"ways": ways} if ways else {}), **({"springs": springs} if springs else {}), **step, **({"bridges": bridges} if bridges else {}), "land_run_until": lands,
                "leap_and_land_lean_like": [round(min(10.0, top * .83), 2), self.gaits[self.gait("canter")]["speed"]],
                "room": {"view_from": lo, "view_to": [hi[0], round(tall + .15, 3), hi[2]], "headroom": round(tall + .15, 3)}}


def written(value, indent=0, width=190):
    """JSON with as much on a line as fits."""
    one = json.dumps(value, ensure_ascii=False)
    if not isinstance(value, (dict, list)) or not value or len(one) + indent <= width:
        return one
    pad, (a, z) = " " * (indent + 2), "{}" if isinstance(value, dict) else "[]"
    rows = [f"{json.dumps(k, ensure_ascii=False)}: {written(v, indent + 2, width)}" for k, v in value.items()] if isinstance(value, dict) else [written(v, indent + 2, width) for v in value]
    return a + "\n" + ",\n".join(pad + r for r in rows) + "\n" + " " * indent + z


# Kiln resolves unqualified custom states and floats against the block owner. Riders
# drives them from the main mod. Leave engine inputs and animation clip names alone.
ENGINE_FLOATS = {"moveDirection", "hitDirection", "leanYaw", "leanPitch", "lookYaw", "lookPitch",
                 "targetLookYaw", "targetLookPitch", "headYaw", "headPitch", "groundSpeed"}


def pack_graph(graph):
    custom = set(graph["states"])

    def shared(value):
        return f"{MOD}:{value}" if isinstance(value, str) and value in custom and ":" not in value else value

    def visit(item, field=""):
        if isinstance(item, list):
            return [visit(value, field) for value in item]
        if isinstance(item, dict):
            return {(shared(key) if field in ("states", "transitions") else key): visit(value, key) for key, value in item.items()}
        if field in ("then", "state", "from", "to", "entry", "grounded", "off"):
            return shared(item)
        if field == "input" and isinstance(item, str) and item not in ENGINE_FLOATS and ":" not in item and not item.startswith("0x"):
            return f"{MOD}:{item}"
        return item

    return visit(graph)


def pack_words(text, coats, gone, language):
    rows = json.loads(text)
    for table in ("livery", "coat"):
        for key in gone:
            rows.pop(f"{table}/{key}", None)
        for key, names in coats.items():
            rows[f"{table}/{key}"] = names["en"] if language == "en" else {"en": names["en"], "text": names[language]}
    return json.dumps(rows, ensure_ascii=False, indent=2) + "\n"


def recipe(doc, made, gone=()):
    """The steps of these animals in the place of their old ones, behind those of the horse and the pegasus; everybody else's stay as they are. The horses in armour come after all of them, where
    art/tools/join_armours.py puts them."""
    mine = re.compile(r"Written by art/kit/game\.py for (\S+);")
    steps = [s for s in doc["steps"] if not ((m := mine.match(s.get("comment", ""))) and (m[1] in made or m[1] in gone))]
    at = 1 + max((i for i, s in enumerate(steps) if s.get("tool", doc["tool"]) == "animcook" and s.get("op") == "clips"), default=-1)
    anims = [s for all_ in made.values() for s in all_ if s["tool"] == "animcook"]
    models = [s for all_ in made.values() for s in all_ if s["tool"] != "animcook"]
    def is_model(step):
        return step.get("tool", doc["tool"]) == "modelcook" and step.get("op") == "model" and step.get("skeleton")
    looks = [s for s in steps if is_model(s) and s["name"].startswith("models/looks/")]
    steps = [s for s in steps if not (is_model(s) and s["name"].startswith("models/looks/"))]
    last = 1 + max((i for i, s in enumerate(steps) if is_model(s)), default=at - 1)
    return {**doc, "steps": steps[:at] + anims + steps[at:last] + models + looks + steps[last:]}


def words(text, coats, gone, language):
    """The names of these coats in one of the files of i18n/, before the first line that isn't a coat's; those of the ones that go are taken out."""
    say = lambda x: json.dumps(x, ensure_ascii=False)  # noqa: E731
    for table, before in (("livery", "livery/changed"), ("coat", "coat/unknown")):
        for key in [*coats, *gone]:
            text = re.sub(rf'^  "{table}/{re.escape(key)}": (?:"[^\n]*"|\{{\n(?:    [^\n]*\n)*  \}}),\n', "", text, flags=re.M)
        lines = "".join(f'  "{table}/{key}": {say(names["en"])},\n' if language == "en" else f'  "{table}/{key}": {{\n    "en": {say(names["en"])},\n    "text": {say(names[language])}\n  }},\n' for key, names in coats.items())
        at = re.search(rf'^  "{before}":', text, re.M).start()
        text = text[:at] + lines + text[at:]
    json.loads(text)
    return text


def main(argv=None):
    ask = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ask.add_argument("animals", nargs="+")
    ask.add_argument("--check", action="store_true", help="write nothing, say what would change")
    ask.add_argument("--unpainted", action="store_true", help="without its model and materials")
    ask.add_argument("--remove", action="store_true", help="take these animals out of the mod")
    ask.add_argument("--pack", type=Path)
    given = ask.parse_args(argv)
    root = given.pack.resolve() if given.pack else ROOT
    if given.pack:
        index = json.loads((root / "riders.json").read_text(encoding="utf-8"))
        if not set(given.animals) <= set(index["mounts"]):
            ask.error("Every requested key must be in the pack's riders.json")
    texts, made, notes, faults, coats, gone = {}, {}, [], [], {}, set()
    empty = b"" if given.pack else (root / "art/pack/light/models/pegasus.glb").read_bytes()
    stands = lambda key: [] if given.pack else [root / f"art/pack/light/models/mounts/{key}/{key}{end}.glb" for end in ("", "-clips")]  # noqa: E731
    if given.remove:
        files = [f for key in given.animals for f in (root / f"mounts/{key}.json", *(root / "blocks").glob(f"{key}.*.json"), *stands(key)) if f.exists() and not f.name.endswith((".materials.json", ".vfx.json"))]
        gone = {c["key"] for key in given.animals if (f := root / f"mounts/drafts/{key}.code.json").exists() for c in json.loads(f.read_text(encoding="utf-8"))["coats"]}
    for key in [] if given.remove else given.animals:
        try:
            a = Animal(key, root=root, painted=not given.unpainted)
            graph = a.graph()
            steps, rider = a.steps(graph)
            texts[f"mounts/{key}.json"] = written(a.description(rider)) + "\n"
            texts[f"blocks/{key}.animations.json"] = written({"format": 1, "comment": f"Made by art/kit/game.py from mounts/drafts/{key}.json: change it there and run it again.",
                                                              "animations": {f"{key}-moves": pack_graph(graph) if given.pack else graph}}) + "\n"
            made[key] = steps
            coats |= {c["key"]: c["names"] for c in a.code["coats"]}
            notes += a.notes + [f"{key}: {len(set(n for f in FIELDS for n in names(graph[f])) | set(n for s in graph['states'].values() for n in names(s)))} clips in {len(graph['states'])} states"]
        except (Fault, KeyError, OSError, ValueError) as e:
            faults.append(str(e) if isinstance(e, Fault) else f"{key}: {type(e).__name__} {e}")
    if faults:
        print("\n".join(faults), file=sys.stderr)
        return 2
    doc = json.loads((root / "assets" / "cook.json").read_text(encoding="utf-8"))
    if given.pack:
        doc = pack.with_audio(root, doc, index)
    texts["assets/cook.json"] = json.dumps(recipe(doc, made, given.animals if given.remove else ()), indent=2, ensure_ascii=False) + "\n"
    for language in ("en", "de", "fr"):
        texts[f"i18n/{language}.json"] = (pack_words if given.pack else words)((root / f"i18n/{language}.json").read_text(encoding="utf-8"), coats, gone, language)
    changed = [n for n, text in texts.items() if not (root / n).exists() or (root / n).read_text(encoding="utf-8") != text]
    for f in [f for key in made for f in stands(key) if not f.exists()]:
        changed.append(str(f.relative_to(root)))
    if notes:
        print("\n".join(notes))
    if given.check:
        print(f"differs: {', '.join(changed)}" if changed else "nothing differs")
        return 1 if changed else 0
    for n in changed:
        (root / n).parent.mkdir(parents=True, exist_ok=True)
        (root / n).write_bytes(texts[n].encode() if n in texts else empty)
    if given.remove:
        for f in files:
            f.unlink()
        print(f"took out {', '.join(str(f.relative_to(root)) for f in files) or 'nothing'}")
    print(f"wrote {', '.join(changed) or 'nothing'}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
