#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Writes what the game is told an animal is, out of its description (mounts/KEY.json):

    python3 art/kit/blocks.py --root ROOT [--mounts DIR] [--check]

  blocks/...json     its creatures, its wild ones and its body, in the files its `blocks.files` names (blocks/KEY.creatures.json and so on for one that names none)
  pets/clearance.json    how each of its creatures gets through gaps, where that was measured for a body like it

--check writes nothing: it shows what would change and ends with 1. --mounts DIR reads the descriptions of DIR in place of ROOT/mounts (drafts, tests), and only theirs are written.
A description that lacks something, or says something in `blocks` that nobody reads, ends it with 2, and nothing is written.

What a file holds beside these creatures, bodies and rows stays as it is, its comment too. All of them are JSON indented by two spaces."""
import argparse
import difflib
import json
import re
import sys
import uuid
from pathlib import Path

# ---------------------------------------------------------------------------------------------------------- what is the same for all animals
IDS = uuid.UUID("6f6d2a44-53c1-5c52-9d51-0a3c6e1f2b77")     # Kiln's own rule for the ids of what a mod makes (BlockIds.Derive)
MADE_FROM = "vukah"                                         # the creature every animal is made from: blocks/slopes.json gives that one what an animal needs
LEVEL = 12                                                  # src/Balance.cs, BlockLevel: the numbers in the blocks are those of an animal of this level
ALONE_AGAIN = 4                                             # src/Balance.cs, AloneRearAgain: seconds between two blows of one that fights alone
ANGLE = 220                                                 # degrees in front that its blow reaches, from its chest: what bites at its breast is just below that
NO_BLOW_REACH = 2.8                                         # an animal that strikes nobody still has to be told how near to a foe its own AI would stand
KNOCKBACK = {"verylight": "verySmall", "light": "small", "medium": "normal", "heavy": "big"}                        # the push that goes with a blow's stagger
# A tamed one is its owner's ally and sees every foe it is sent at, by day and night, twice the guard range off; our code steers it, so its own AI is off.
SENSES = {"sight": 44, "nightSight": 1, "sightAngle": 180, "aggro": 4, "hears": False, "returnsHome": False, "callsForHelp": False,
          "disable": "Roaming, RunAround, Prowl, Patrol, Investigate, Circling, SearchForCover, MoveToMarker, Interact, TriggerAlarm, Awareness"}
# A wild one is wildlife without an enemy in the world, and nothing goes for it of its own: it is there to be tamed.
NEUTRAL = ("Player", "AutomatedPlayer", "PlayerAlly", "Fogger", "Vukah", "Scavenger", "WildBeast", "Skeleton", "Cyclops", "Drak", "Ancients", "FarmAnimal")
# The body the game walks with (its path and its own collider), not the one that is hit: one for all, so the one measurement of gaps holds. `blocks.walker` says otherwise.
WALKER = {"radius": "0", "height": "2.0", "width": "1.0", "tall": "1.0"}
FLIGHT = {"startsFlying": False, "fallsWhenHit": False}     # it stands where it appears, and no hit throws it out of the sky
SEAT = {"name": "saddle", "slot": "Generic00", "offset": [0, 0.1, 0]}                                               # the rider's place: just over the joint "seat"
SLOTS = ("Root", "Head", "Pelvis", "Chest", "FootL", "FootR", "FootRL", "FootRR", "HandR", "HandL", "KneeR", "KneeL", "ArmL", "Block", "HandPalmR",
         "HandPalmL", *(f"Generic{i:02d}" for i in range(20)))             # the game's slots, in the order a body's file lists them
FEET = ("FootL", "FootR", "FootRL", "FootRR")               # the first four legs, in the order of the description
SOLES = 2                                                   # their soles are Generic02 to Generic05; a fifth leg and on takes a foot and a sole in turn
MORE = 6                                                    # from Generic06 (src/HorseSprings.cs, FootSlot and SoleSlot)
MOST_LEGS = 4 + (20 - MORE) // 2

# ------------------------------------------------------------------------------------------- what `blocks` may say (a key ending in "comment" too)
WORDS = {"files": ("creatures", "wild", "bodies"), "models": ("tame", "wild"), "slots": SLOTS, "size": ("radius", "height"), "sphere": ("radius", "ahead"),
         "bounds": ("min", "max"), "climbs": ("voxels", "props"), "walker": tuple(WALKER), "colliders": ("shape", "radius", "height"), "attacks": None, "gaps_like": None,
         "runs_from": None, "wild_name": None}
KINDS = {"colliders": list, "runs_from": (int, float), "wild_name": str, "gaps_like": str}       # every other is a table; `false` takes one away, as everywhere in a description


class Fault(Exception):
    """What only the description's author can put right."""


def said(value):
    """A number as the game's fields have it."""
    return repr(float(round(value, 6)))


def number(value):
    return isinstance(value, (int, float)) and not isinstance(value, bool)


def derive(mod, kind, name):
    return str(uuid.uuid5(IDS, f"{mod}:{kind}:{name}"))


def fnv(text):
    """The game's number of a name (FNV-1a, 32 bit)."""
    h = 0x811C9DC5
    for byte in text.encode():
        h = (h ^ byte) * 0x01000193 & 0xFFFFFFFF
    return h


def plain(text):
    """JSON with the comments and last commas that Kiln's block files may have."""
    text = re.sub(r'("(?:\\.|[^"\\])*")|//[^\n]*|/\*.*?\*/', lambda m: m[1] or "", text, flags=re.S)
    return json.loads(re.sub(r'("(?:\\.|[^"\\])*")|,(?=\s*[\]}])', lambda m: m[1] or "", text))


def load(path, read=json.loads):
    try:
        return read(path.read_text(encoding="utf-8-sig"))
    except (OSError, ValueError) as e:
        raise Fault(f"{path}: can't be read: {e}") from e


# ----------------------------------------------------------------------------------------------------------------------- one description
class Mount:
    """A description as it stands, `like` laid under it. What is asked for and isn't there is noted, and all of it is said at once."""

    def __init__(self, key, find, animal):
        self.key, chain, seen = key, [], []
        at = key
        while at:
            if at in seen:
                raise Fault(f"mounts/{key}.json is like itself, by way of {', '.join(seen)}")
            seen.append(at)
            data = load(find(at))
            if not isinstance(data, dict) or data.get("key") != at:
                raise Fault(f"mounts/{at}.json calls itself something else than {at}")
            chain.append(data)
            at = data.get("like")
        self.own = chain[0]                                     # what this file says itself
        self.data = chain[-1]
        for more in reversed(chain[:-1]):
            self.data = animal.over(self.data, {k: v for k, v in more.items() if k != "like"})
        self.gaps, self.wrong = [], []
        self.animal = animal

    def get(self, path, at=None):
        """The value at "a.b.c"; None where there is none."""
        at = self.data if at is None else at
        for step in path.split("."):
            if not isinstance(at, dict):
                return None
            at = at.get(step)
        return at

    def has(self, path):
        """A part of it: there, and not `false`."""
        return self.get(path) not in (None, False)

    def need(self, path, fits=lambda v: True, kind="", at=None, named=None):
        value = self.get(path, at)
        if value is None:
            self.gaps.append(named or path)
        elif not fits(value):
            self.wrong.append(f"{named or path} has to be {kind}")
        else:
            return value
        return None

    def num(self, path, **where):
        return self.need(path, number, "a number", **where)

    def word(self, path, **where):
        return self.need(path, lambda v: isinstance(v, str) and v != "", "a word", **where)

    def seq(self, path, count=None, of=number, **where):
        return self.need(path, lambda v: isinstance(v, list) and (count is None or len(v) == count) and all(of(x) for x in v), f"a list{f' of {count}' if count else ''}", **where)

    def sound(self):
        if self.gaps or self.wrong:
            lacks = [f"mounts/{self.key}.json lacks: {', '.join(dict.fromkeys(self.gaps))}"] if self.gaps else []
            raise Fault("\n".join(lacks + [f"mounts/{self.key}.json: {w}" for w in dict.fromkeys(self.wrong)]))


def check_words(mount):
    """A word in `blocks` that nobody reads is mostly one with a slip in it."""
    blocks = mount.data.get("blocks", {})
    if not isinstance(blocks, dict):
        raise Fault(f"mounts/{mount.key}.json: blocks has to be a table")
    wrong = [f"blocks.{k} is not of its kind" for k, v in blocks.items() if k in WORDS and v is not False and not isinstance(v, KINDS.get(k, dict))]
    wrong += [f"blocks.{k}.{w} has to be a word" for k in ("files", "models") if isinstance(blocks.get(k), dict) for w, v in blocks[k].items() if not (isinstance(v, str) and v)]
    if wrong:
        raise Fault("\n".join(f"mounts/{mount.key}.json: {w}" for w in wrong))
    slips = []

    def walk(value, words, path):
        for i, one in enumerate(value) if isinstance(value, list) else [(None, value)]:
            here = path if i is None else f"{path}[{i}]"
            if isinstance(one, dict):
                slips.extend(f"{here}.{k}" for k in one if k not in words and not k.endswith("comment"))

    for name, value in blocks.items():
        if name not in WORDS:
            if not name.endswith("comment"):
                slips.append(f"blocks.{name}")
        elif name == "attacks" and isinstance(value, dict):
            for clip, entry in value.items():
                walk(entry, ("name", "range"), f"blocks.attacks.{clip}")
        elif WORDS[name]:
            walk(value, WORDS[name], f"blocks.{name}")
    mine = mount.own.get("blocks", {})
    front = mount.get("fights.front.clip") if mount.has("fights.front") else None
    slips += [f"blocks.attacks.{clip}" for clip in mine.get("attacks") or {} if clip != front and not clip.endswith("comment")]
    if not mount.has("parts.herds"):
        slips += [f"blocks.{what}" for what, there in (("files.wild", "wild" in (mine.get("files") or {})), ("wild_name", "wild_name" in mine)) if there]
    if slips:
        raise Fault(f"mounts/{mount.key}.json: nothing reads {', '.join(slips)}")


def describe(mount, mod, graphs, states_of=None):
    """What the files get of one animal: (files, tame creatures, wild creatures, body name, body, what each creature walks with)."""
    check_words(mount)
    m = mount
    title, tame = m.word("creature.title"), m.word("creature.tame")
    coats = m.need("coats", lambda v: isinstance(v, list) and v and all(isinstance(c, dict) and isinstance(c.get("key"), str) for c in v), "a list of coats, each with its key") or []
    body_name, graph = m.word("names.body"), m.word("names.graph")
    file = m.word("model.file")

    # ------------------------------------------------------------------------------------------------------------------ its gaits
    missing = m.get("missing")
    missing = missing if isinstance(missing, dict) else {}

    def gait(name):
        """The gait it goes in when this one is asked for."""
        seen = set()
        while not m.has(f"gaits.{name}"):
            seen.add(name)
            name = missing.get(name)
            if name is None or name in seen:
                m.gaps.append(f"gaits.{next(iter(seen))} or missing.{next(iter(seen))}")
                return None
        return name

    walk = m.num("gaits.walk.speed")
    run, sprint = gait("canter"), gait("gallop")
    run_speed = m.num(f"gaits.{run}.speed") if run else None
    sprint_speed = m.num(f"gaits.{sprint}.speed") if sprint else None
    run_until = m.num(f"gaits.{run}.until") if run else None
    runs_from = m.num("blocks.runs_from")
    sprints_from = None
    if sprint == "gallop":
        sprints_from = m.num("gaits.gallop.from")
    elif sprint_speed is not None:                              # it has no gallop: only its fastest take counts as one
        fast = m.get(f"gaits.{sprint}.also.fast.speed")
        sprints_from = fast if number(fast) else sprint_speed + 1

    # ------------------------------------------------------------------------------------------------------------------- its legs
    solver = m.need("skeleton.solver", lambda v: isinstance(v, bool), "true or false")
    rows = m.seq("skeleton.legs", of=lambda leg: isinstance(leg, dict) and "key" in leg)
    legs = []
    if rows:
        try:
            legs = m.animal.legs(rows)
        except KeyError as e:
            m.wrong.append(f"skeleton.legs: a leg is like {e}, which doesn't come before it")
    if len(legs) > MOST_LEGS:
        m.wrong.append(f"skeleton.legs: there are slots for {MOST_LEGS} legs, not {len(legs)}")
        legs = []
    feet, soles = [], []
    for leg in legs:
        named = f"skeleton.legs[{leg['key']}]."
        joints = m.seq("joints", of=lambda j: isinstance(j, list) and j, at=leg, named=named + "joints")
        feet.append(joints[-1][0] if joints else None)
        if solver:
            soles.append(m.word("sole", at=leg, named=named + "sole"))

    # ------------------------------------------------------------------------------------------------------------------- its body
    size = {k: m.num(f"blocks.size.{k}") for k in ("radius", "height")}
    colliders = m.seq("blocks.colliders", of=lambda c: isinstance(c, dict) and (c.get("shape") == "sphere" and number(c.get("radius")) or c.get("shape") == "capsule" and number(c.get("radius")) and number(c.get("height")) and c["height"] >= 2 * c["radius"]))
    sphere = m.num("blocks.sphere.radius"), m.num("blocks.sphere.ahead")
    bounds = {k: m.seq(f"blocks.bounds.{k}", 3) for k in ("min", "max")}
    climbs = m.num("blocks.climbs.voxels"), m.num("blocks.climbs.props")
    mouth = m.word("places.mouth")
    walker = dict(WALKER)
    for k in WALKER:
        if m.get(f"blocks.walker.{k}") is not None:
            walker[k] = said(m.num(f"blocks.walker.{k}") or 0)

    # Every foot has its slot, whether the code sets the feet on slopes (`solver`) or not: its step is heard there and its dust rises there.
    slots = {name: foot for name, foot in zip((*FEET, *(f"Generic{i:02d}" for i in range(MORE, 20, 2))), feet)}
    slots["Generic00"], slots["Generic01"] = "seat", mouth       # every skeleton calls the joint under its rider "seat"
    sole_slots = m.seq("skeleton.sole_slots", len(soles), lambda v: isinstance(v, str) and v in SLOTS) if solver and m.has("skeleton.sole_slots") else None
    for i, sole in enumerate(soles):
        slot = sole_slots[i] if sole_slots else (f"Generic{SOLES + i:02d}" if i < 4 else f"Generic{MORE + 2 * (i - 4) + 1:02d}")
        if slot in slots:
            m.wrong.append(f"skeleton.sole_slots: {slot} is {slots[slot]}'s already")
        slots[slot] = sole
    given = {k: v for k, v in (m.get("blocks.slots") or {}).items() if not k.endswith("comment")}
    for name in ("Head", "Pelvis", "Chest"):
        m.word(f"blocks.slots.{name}")
    m.wrong += [f"blocks.slots.{k} is {slots[k]}'s already" for k, v in given.items() if k in slots and v != slots[k]]
    slots.update(given)

    # ------------------------------------------------------------------------------------------------------------- water and slopes
    floats = m.num("water.floats")
    along, across = m.seq("handling.footing.shares", 2) or (None, None)

    # ---------------------------------------------------------------------------------------------------------------- its own blow
    attack, reach = None, NO_BLOW_REACH
    if m.has("fights.front"):
        clip, hits_at, strength = m.word("fights.front.clip"), m.num("fights.front.hits_at"), m.num("fights.front.strength")
        reaction = m.need("fights.front.reaction", lambda v: str(v).lower() in KNOCKBACK, f"one of {', '.join(KNOCKBACK)}")
        if clip:
            reach = m.num(f"blocks.attacks.{clip}.range")
            attack = (clip, m.get(f"blocks.attacks.{clip}.name") or f"{clip}-strike", hits_at, strength, reaction)
    if reach is not None and reach < 1.2:
        m.wrong.append(f"blocks.attacks: a range of {reach} is too short: it would stand on its foe")

    wild = m.word("creature.wild") if m.has("parts.herds") else None
    if None not in (walk, run_speed, runs_from, run_until) and not walk < runs_from < run_until:
        m.wrong.append(f"blocks.runs_from is {runs_from}: it has to be over the walk ({walk}) and under the speed its {run} ends at ({run_until})")
    if None not in (sprints_from, run_speed) and not sprints_from > run_speed:
        m.wrong.append(f"gaits.{sprint} begins at {sprints_from}, which its {run} ({run_speed}) reaches: it would sprint from there on")
    m.sound()

    # ------------------------------------------------------------------------------------------------------------------ the creatures
    def clip_of(name):
        seen = set()
        while name in missing and name not in seen:
            seen.add(name)
            name = missing[name]
        return derive(states_of or mod, "state", name)

    own_model = file[:-len(".glb")] if file.endswith(".glb") else file
    patterns = m.get("blocks.models") or {}

    def model(coat, which, otherwise):
        name = (coat.get("bare") if which == "wild" else None) or coat.get("model") or (patterns[which].replace("{coat}", coat["key"]) if which in patterns else otherwise)
        return name, {} if name == own_model else {"ModelResource.model": derive(mod, "model", name)}    # a creature needn't name its body's own model

    home = m.has("parts.swims")

    def tune(model_of_coat, moves):
        ik = {}
        # A graph with "feet" supplies its own solver id. A value here would override it on the creature.
        if solver and not any("feet" in graphs.get(g, {}) for g in (graph, moves)):
            ik = {"GenericFeetIKComponent.genericAnimationNodeId.value": str(fnv(f"{mod}.{graph}.feet")),
                  "GenericFeetIKComponent.numGenericFeetIKCount": str(len(legs)),
                  "AnimationGraphComponent2.hasPostProcessGraph": "true", "ServerAnimationGraphComponent2.hasPostProcessGraph": "true"}
        # Without a foot solver no leg takes a part of a slope: the body lies on it.
        shares = {"Longitudinal": said(along if solver else 1), "Lateral": said(across)}
        water = "Locomotion.waterConfig."
        return {
            **model_of_coat, "enabledFeatures": "69674", "pushBackScale": "0",
            "combatCommitmentSetup.checks.lineOfSight": "false", "combatCommitmentSetup.loss.outOfSight": "0",      # it takes up a foe it doesn't see
            "Movement.dataStorage[3]": said(walk), "Movement.dataStorage[4]": said(run_speed), "Movement.dataStorage[5]": said(sprint_speed),
            **{f"Locomotion.accelerationConfig.max{k}Acceleration": "60" for k in ("Walk", "Run", "Sprint")},       # our code sets the pace
            "ClientLocomotion.runSpeed": said(runs_from), "ClientLocomotion.sprintSpeed": said(sprints_from),
            **ik,
            "SlopeAlignment.isEnabled": "true",
            **{f"SlopeAlignment.{k}{way}Factor": share for k in ("default", "current") for way, share in shares.items()},
            "MovementColliderConfig.maxStepHeightVoxels": said(climbs[0]), "MovementColliderConfig.maxStepHeightProps": said(climbs[1]),
            "MovementColliderConfig.width": walker["width"], "MovementColliderConfig.height": walker["tall"],
            water + "minDiveWaterDepth": "1000", water + "minSwimWaterDepth": said(floats),                        # no water is so deep: it floats
            # One that is at home there is told a speed of its own (src/Handling.cs): the game's own step mustn't hold it back.
            water + "swimAcceleration": "60" if home else "6", water + "swimDeceleration": "60" if home else "6",
            water + "swimIdleAnimation": clip_of("tread"), water + "swimMoveAnimation": clip_of("swim"), water + "swimSprintAnimation": clip_of("swim"),
            "PathWalker.horizontalRadius": walker["radius"], "PathWalker.height": walker["height"],
            # The game keeps this far from a foe, more or less the variation: all of that within the blow's reach.
            "combatSetup.preferedDistance": said(reach - 0.6), "combatSetup.preferedDistanceVariation": "0.4",
            "combatSetup.preferedDistanceEngaged": said(reach - 0.8), "combatSetup.preferedDistanceEngagedVariation": "0.4",
            "combatSetup.runStartDistance": "5.0",
            "ColliderResourceComponent.colliders[*].dataArray[SphereColliderData#0].shape.radius": said(sphere[0]),
            "ColliderResourceComponent.colliders[*].dataArray[SphereColliderData#0].offset.z": said(sphere[1]),
        }

    behaviour = {}
    if attack:
        clip, name, hits_at, strength, reaction = attack
        damage = max(1, round((7 + LEVEL) * (1 + LEVEL / 100) ** 4 * strength))        # src/Balance.cs, Damage
        behaviour = {"behaviour": {"attacks": [{"name": name, "plays": f"{states_of}:{clip}" if states_of else clip, "range": reach, "hitAt": hits_at, "cooldown": ALONE_AGAIN, "angle": ANGLE,
                                                "onHit": [{"damage": {"blunt": damage}, "knockback": KNOCKBACK[reaction.lower()]}]}]}}
    flies = {"flight": dict(FLIGHT)} if m.animal.needs_flight(m.get("parts") or {}) and "flightRoles" in graphs.get(graph, {}) else {}

    # A wild one that hunts or steals leaps by Kiln's flight (src/Wild/Hunter, Thief), and one that waits for bait is flown under water by it (src/Wild/Bait). One with wings has them in the wild too.
    leaps = {"flight": dict(FLIGHT)} if flies or any(m.has(f"parts.herds.{game}") for game in ("hunts", "steals", "baits")) else {}
    # One that has a graph without the sounds of tack goes by that in the wild.
    bare = graph.removesuffix("-moves") + "-bare"
    moves = bare if bare in graphs else graph
    wild_name = m.get("blocks.wild_name") or f"Wild {m.key.capitalize()}"
    tamed, herds = {}, {}
    for i, coat in enumerate(coats):
        suffix = "" if i == 0 else f"-{coat['key']}"            # src/Mounts/Keeping.cs: the first coat's creature has the animal's own name
        name, on = model(coat, "tame", own_model)
        tamed[tame + suffix] = {"name": title, "body": body_name, "animation": graph,
                                "ai": {"like": MADE_FROM, "faction": "PlayerAlly", **SENSES, "sight": 95 if attack else SENSES["sight"], "tune": tune(on, graph), **flies},
                                **behaviour, "stats": {"level": LEVEL}}
        if wild:
            _, on = model(coat, "wild", name)
            herds[wild + suffix] = {"name": wild_name, "body": body_name, "animation": moves,
                                    "ai": {"like": MADE_FROM, "faction": "Wildlife", "threat": 0, "relations": {f: "neutral" for f in NEUTRAL}, **SENSES,
                                           "tune": tune(on, moves), **leaps},
                                    "stats": {"level": LEVEL}}

    # What an animal has in its mouth in its game hangs there (src/Wild/WildKinds.cs, Define).
    carries = [{"name": m.get("parts.herds.steals.boot.at"), "slot": "Head", "offset": [0, 0, 0]}] if m.has("parts.herds.steals") else []
    if m.has("parts.herds.baits"):
        at = m.get("parts.herds.baits.meat.held.at")               # the point is called as the joint
        carries = [{"name": at, "slot": next((s for s, joint in slots.items() if joint == at), None), "offset": [0, 0, 0]}]
        m.wrong += [f"parts.herds.baits.meat.held.at: {at} has no slot in blocks.slots"] if carries[0]["slot"] is None else []
    body = {"model": file, "slots": {k: slots[k] for k in sorted(slots, key=SLOTS.index)}, "size": size, "colliders": colliders,
            "attachmentPoints": [SEAT, *carries], "visualBounds": bounds}
    walks = {"walkerRadius": float(walker["radius"]), "walkerHeight": float(walker["height"]), "colliderWidth": float(walker["width"]),
             "colliderHeight": float(walker["tall"]), "templateScale": 1.0}
    files = {what: f"blocks/{m.key}.{what}.json" for what in WORDS["files"]}
    files.update((m.own.get("blocks", {}).get("files") or {}))  # the names of its files are its own: `like` doesn't hand them on
    # What the game gets through a gap with: the walking body, and all else of its size. A measurement holds for another creature only where all of it is the same.
    alike = json.dumps([walks, size, colliders, sphere], sort_keys=True)
    return files, tamed, herds, body_name, body, (walks, alike, m.get("blocks.gaps_like"))


# -------------------------------------------------------------------------------------------------------------------------- the files
def new_file(path, section, keys):
    if path.exists():
        doc = load(path)
        if not isinstance(doc, dict) or not isinstance(doc.get(section), dict if section != "profiles" else list):
            raise Fault(f"{path}: has no \"{section}\"")
        return doc
    who = ", ".join(f"mounts/{k}.json" for k in keys)
    return {"format": 1, "comment": f"Made by art/kit/blocks.py from {who}: change it there and run it again.", section: {}}


def base_clearance(base, mod, other, walks):
    """An explicit gaps_like may name a built-in mount with the same walking body."""
    profiles = base / "pets/clearance.json"
    if not profiles.exists() or other not in {p.stem for p in (base / "mounts").glob("*.json")}:
        return None
    tame = load(base / f"mounts/{other}.json").get("creature", {}).get("tame")
    return next((row for row in load(profiles)["profiles"]
                 if row.get("creature") == f"{mod}:{tame}" and row.get("body") == walks), None)


def build(root, folder):
    """-> ({path: text}, what differs that only a person can settle, what to know)"""
    sys.path.append(str(root / "art" / "kit"))
    import animal                                               # art/kit/animal.py: how `like` lays one description over another, and one leg over the next

    mod = next((found[1] for project in sorted(root.glob("*.csproj")) if (found := re.search(r"<KilnModId>(.+?)</KilnModId>", project.read_text(encoding="utf-8")))), None)
    states_of = None
    if (root / "riders.json").is_file():
        mod = load(root / "kiln.mod.json", plain)["id"]
        states_of = "kiln-warhorse"
    if not mod:
        raise Fault(f"{root}: no project there says its KilnModId")
    graphs = {}
    for file in sorted((root / "blocks").glob("*.json")):
        doc = load(file, plain)
        graphs.update(doc.get("animations", {}))

    home = root / "mounts"
    find = lambda key: next((p for p in (folder / f"{key}.json", home / f"{key}.json", Path(__file__).resolve().parents[2] / "mounts" / f"{key}.json") if p.exists()), folder / f"{key}.json")
    keys = lambda where: [p.stem for p in sorted(where.glob("*.json")) if "." not in p.stem]      # horse.made.json is no animal
    wanted = keys(folder)
    if not wanted:
        raise Fault(f"{folder}: no description there")
    made, faults = {}, []
    for key in dict.fromkeys(wanted + keys(home)):              # the mod's own are read as well: their creatures' names are taken, and their gaps were measured
        try:
            mount = Mount(key, find if key in wanted else lambda k: home / f"{k}.json", animal)
            made[key] = (mount.data.get("order", 10 ** 9), describe(mount, mod, graphs, states_of))
        except Fault as e:
            if key in wanted:
                faults.append(str(e))
    if faults:
        raise Fault("\n".join(faults))
    order = sorted(made, key=lambda k: (made[k][0], k))

    taken = {}
    for key in order:
        _, (_, tamed, herds, body_name, _, _) = made[key]
        for name in [*(("creature", n) for n in [*tamed, *herds]), ("body", body_name)]:
            if name in taken:
                raise Fault(f"mounts/{key}.json: the {name[0]} {name[1]} is {taken[name]}'s already")
            taken[name] = key

    blocks, notes, differs = {}, [], []                          # {path: (section, {name: entry}, [keys])}
    for key in (k for k in order if k in wanted):
        files, tamed, herds, body_name, body, _ = made[key][1]
        for what, section, entries in (("creatures", "creatures", tamed), ("wild", "creatures", herds), ("bodies", "bodies", {body_name: body})):
            if not entries:
                continue
            place = blocks.setdefault(files[what], (section, {}, []))
            if place[0] != section:
                raise Fault(f"mounts/{key}.json: blocks.files.{what} names {files[what]}, which holds {place[0]}")
            place[1].update(entries)
            place[2].append(key)

    texts = {}
    for name, (section, entries, who) in blocks.items():
        doc = new_file(root / name, section, who)
        notes += [f"{name}: no description has {stale}; it stays" for stale in doc[section] if stale not in entries]
        doc[section] = {**doc[section], **entries}
        texts[name] = doc

    # How a creature gets through gaps is measured in the game (lab/clearance_lab.py, Kiln's tools/pets-clearance/profiles.py): the first row in the file for a body like
    # it is the measurement, and every creature with such a body gets that one.
    name = "pets/clearance.json"
    doc = new_file(root / name, "profiles", wanted) if (root / name).exists() else {"format": 1, "generator": "art/kit/blocks.py", "profiles": []}
    like = {f"{mod}:{creature}": what for _, (_, tamed, _, _, _, what) in made.values() for creature in tamed}
    measured = {}
    for row in doc["profiles"]:
        walks, alike, _ = like.get(row.get("creature"), (None, None, None))
        if alike and row.get("body") == walks:
            measured.setdefault(alike, row)
    rows = list(doc["profiles"])
    for key in (k for k in order if k in wanted):
        for creature in made[key][1][1]:
            who = f"{mod}:{creature}"
            walks, alike, other = like[who]
            # `blocks.gaps_like`: until somebody measures it, it goes where that animal goes. Only one that walks with the same body can: Kiln looks at that.
            if other and alike not in measured and other in made:
                there = like[f"{mod}:{next(iter(made[other][1][1]))}"]
                if there[0] == walks and there[1] in measured:
                    alike = there[1]
                    notes.append(f"{name}: {creature} goes through gaps as the {other} does; nobody has measured it for its own size (lab/clearance_lab.py)")
            elif other and alike not in measured and states_of:
                if source := base_clearance(Path(__file__).resolve().parents[2], states_of, other, walks):
                    measured[alike] = source
                    notes.append(f"{name}: {creature} uses the clearance of {source['creature']} until measured")
            at = next((i for i, row in enumerate(rows) if row.get("creature") == who), None)
            if alike in measured:
                row = {**measured[alike], "creature": who, "body": walks}
                if at is None:
                    rows.append(row)
                else:
                    rows[at] = row
            elif at is None:
                notes.append(f"{name}: {creature} has no way through gaps: none was measured for a body like it (lab/clearance_lab.py)")
            elif rows[at].get("body") != walks:
                differs.append(f"{name}: {creature} was measured with another body ({rows[at].get('body')}, now {walks}): measure it again (lab/clearance_lab.py)")
    if rows != doc["profiles"] or (root / name).exists():
        texts[name] = {**doc, "profiles": rows}

    return {n: json.dumps(d, indent=2, ensure_ascii=False) + "\n" for n, d in texts.items()}, differs, notes


def main(argv=None):
    ask = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ask.add_argument("--root", default=Path(__file__).resolve().parents[2], type=Path, help="the mod's folder")
    ask.add_argument("--pack", type=Path, help="write this content pack instead of the main mod")
    ask.add_argument("--mounts", type=Path, help="descriptions from elsewhere than ROOT/mounts")
    ask.add_argument("--check", action="store_true", help="write nothing, show what differs")
    given = ask.parse_args(argv)
    sys.dont_write_bytecode = True
    for stream in (sys.stdout, sys.stderr):
        stream.reconfigure(errors="replace")                    # a Windows console has not every letter
    root = (given.pack or given.root).resolve()
    try:
        texts, differs, notes = build(root, (given.mounts or root / "mounts").resolve())
    except Fault as e:
        print(e, file=sys.stderr)
        return 2
    changed = 0
    for name, text in texts.items():
        path = root / name
        there = path.read_text(encoding="utf-8") if path.exists() else ""          # a checkout on Windows may end its lines another way: that is no difference
        if there == text:
            continue
        changed += 1
        if given.check:
            sys.stdout.writelines(difflib.unified_diff(there.splitlines(keepends=True), text.splitlines(keepends=True), name, f"{name}, as the descriptions have it", n=2))
        else:
            path.parent.mkdir(parents=True, exist_ok=True)
            with open(path, "w", encoding="utf-8", newline="\n") as out:        # not write_text: a Python before 3.10 gives it no line ends
                out.write(text)
            print(f"wrote {name}")
    for line in notes + differs:
        print(line)
    if not given.check:
        print(f"{changed} of {len(texts)} files changed")
        return 0
    if changed or differs:
        print(f"DIFFERS: run python3 art/kit/blocks.py ({changed} of {len(texts)} files)")
        return 1
    print(f"nothing differs ({len(texts)} files)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
