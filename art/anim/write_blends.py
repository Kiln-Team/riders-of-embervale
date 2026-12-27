#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Writes into blocks/animations.json which clips a gait mixes, and by which numbers. Run it after a change of a gait there or of the tables here:

  python3 art/anim/write_blends.py [--check]

A gait mixes its clips by the speed. A horse needs more: how sharp it turns, our own number "turn" (-1 left, 0 straight on, 1 right: src/HorseTurns.cs), and how steep the ground
is, "slope" (-1 steeply down, 0 level, 1 steeply up: src/HorseSprings.cs). An item of a blend may be another blend (Kiln 0.2.0-dev.33.28), so each gait is a blend by the turn; its
middle, straight on, is one by the slope; and the middle of that, level ground, is the blend by speed. On level ground, and in the sharpest turn anywhere, the horse goes as it would
without hills. All of it takes the numbers as they come: the code changes them in small steps.

What stands in the middle of a gait is the block's own: change clips and speeds of the straight gait there. What stands around it comes from here, and is written anew each time.
The pegasus takes the same gaits without the hills, and its looks in the air turn and climb (art/pegasus/make_blocks.py)."""
import argparse
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
if str(ROOT / "art") not in sys.path:
    sys.path.append(str(ROOT / "art"))
from kit import animal  # noqa: E402

HORSE = animal.load("horse")
AIR = {"pegasus-moves": "flight.json"}  # the graphs that fly -> the file in models/ with their looks in the air (art/pegasus/anim/write_clips.py)
SPEED = "0x251ea4f4"  # the engine's own number: the speed over the ground



def turns(animal):
    """state of the graph -> the clips of its sharpest turn to the left, by speed; to the right they have the same names. One without a speed is one clip."""
    out = {}
    for g in animal["gaits"].values():
        speed = {"": g["speed"], **{way: q["speed"] for way, q in g.get("also", {}).items()}}
        for state, clip in ((g["state"], g["clip"]), (g.get("other_lead"), g.get("other_lead"))) if "turns_at" in g else ():
            if state:
                out[state] = {speed[way]: f"{clip}_{way}" if way else clip for way in g["turns_at"]}
    return out | {"land_run": {None: "land_run"}, "land_run_off": {None: "land_run_off"}}


TURNS = turns(HORSE)
ONCE = ("land_run", "land_run_off")  # too short to go over a hill
# of the walk, which goes any way, the items that go straight on
WALK = "walk"
FIELDS = {"Run": "run", "Sprint": "sprint"}  # states of the engine have a place of their own in the block
SIDES = ("left", "right")
HILLS = ("down", "up")


def clips(hilly=True):
    """Every clip that only this file puts into a graph -> whether it repeats. hilly: with those for hills."""
    out = {}
    for state, takes in {**TURNS, "Walk": {None: WALK}}.items():
        for clip in takes.values():
            for side in SIDES if state in ONCE or not hilly else SIDES + HILLS:
                out[f"{clip}_{side}"] = state not in ONCE
    return out


def flight(graph):
    """Every look in the air that has clips by turn and climb -> (does it play once, {turn: {climb: clip}})."""
    if graph not in AIR:
        return {}
    doc, out = json.loads((ROOT / "models" / AIR[graph]).read_text(encoding="utf-8")), {}
    for kind, once in (("states", False), ("links", True)):
        for state, look in doc[kind].items():
            if isinstance(look, dict):
                places = out.setdefault(state, (once, {}))[1]
                for clip, at in look["clips"].items():
                    places.setdefault(at["turn"], {})[at["climb"]] = clip
    return out


def names(item):
    """Every clip under an item of the blocks: a name, or something with "clip" or "blend" in it."""
    return [item] if isinstance(item, str) else [item["clip"]] if "clip" in item else [n for x in item["blend"]["clips"].values() for n in names(x)]


def by(number, items):
    """A blend by a number of our own that has ends and comes smooth. items: {value: a clip's name or {"blend": ...}}"""
    return {"blend": {"input": number, "circular": False, "smoothing": -1, "clips": {f"{v:g}": items[v] for v in sorted(items)}}}


def middle(item, *numbers):
    """What an item shows where these numbers are 0."""
    while isinstance(item, dict) and item["blend"]["input"] in numbers:
        item = item["blend"]["clips"]["0"]
    return item


def around(level, take, hilly):
    """One gait. level: what it shows straight on, on level ground. take: the name of a way -> what it shows there."""
    if hilly:
        level = by("slope", {-1: take("down"), 0: level, 1: take("up")})
    return by("turn", {-1: take("left"), 0: level, 1: take("right")})


def gaits(moves, hilly=True):
    """A graph of the blocks, with its gaits as this file wants them."""
    moves = json.loads(json.dumps(moves))
    for state, takes in TURNS.items():
        place = moves if state in FIELDS else moves["states"]
        entry = place[FIELDS.get(state, state)]
        level = middle({"blend": entry["blend"]}, "turn", "slope")
        assert level["blend"]["input"] == SPEED, state
        level["blend"]["smoothing"] = -1

        def take(way, takes=takes):
            if None in takes:
                return f"{takes[None]}_{way}"
            return {"blend": {"input": SPEED, "circular": False, "smoothing": -1, "clips": {f"{v:g}": f"{clip}_{way}" for v, clip in takes.items()}}}

        entry["blend"] = around(level, take, hilly and state not in ONCE)["blend"]
    ahead = moves["walk"]["blend"]["clips"]
    straight = [at for at, item in ahead.items() if middle(item, "turn", "slope") == WALK]
    assert len(straight) == 2, straight
    for at in straight:
        ahead[at] = around(WALK, lambda way: f"{WALK}_{way}", hilly)
    return moves


def looks(graph):
    """The looks in the air as blends by the turn, and in each of its places by the climb where the look has clips for that -> {state: (does it play once, blend)}"""
    out = {}
    for state, (once, places) in flight(graph).items():
        climbs = all(len(p) > 1 for p in places.values())
        assert climbs or all(p.keys() == {0} for p in places.values()), state
        out[state] = once, by("turn", {turn: by("climb", p) if climbs else p[0] for turn, p in places.items()})["blend"]
    return out


def lines(value, indent, width=190):
    """JSON as the block is written: on one line what fits there, and of the rest only the lists of clips on lines of their own."""
    def one(v):
        return "{ " + ", ".join(f"{json.dumps(k)}: {one(x)}" for k, x in v.items()) + " }" if isinstance(v, dict) and v else json.dumps(v, ensure_ascii=False)

    text = one(value)
    if not isinstance(value, dict) or len(text) + indent <= width:
        return text
    if set(value) == {"blend"}:  # an item that is a blend: its head and the word stay on one line
        return "{ \"blend\": " + lines(value["blend"], indent, width) + " }"
    if "clips" in value and list(value)[-1] == "clips":
        head = ", ".join(f"{json.dumps(k)}: {one(v)}" for k, v in value.items() if k != "clips")
        pad = " " * (indent + 2)
        return "{ " + head + ", \"clips\": {\n" + ",\n".join(f"{pad}{json.dumps(k)}: {lines(v, indent + 2, width)}" for k, v in value["clips"].items()) + " } }"
    pad = " " * (indent + 2)
    return "{\n" + ",\n".join(f"{pad}{json.dumps(k)}: {lines(v, indent + 2, width)}" for k, v in value.items()) + "\n" + " " * indent + "}"


def put(text, key, indent, value):
    """The entry `key` that begins at this indent, written anew; everything else stays as somebody wrote it."""
    start = re.search(rf"^ {{{indent}}}\"{key}\": ", text, re.M)
    begin = start.end()
    _, length = json.JSONDecoder().raw_decode(text[begin:])
    return text[:begin] + lines(value, indent) + text[begin + length:]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--check", action="store_true", help="only say whether the block is up to date")
    a = ap.parse_args()
    path = ROOT / "blocks" / "animations.json"
    text = path.read_text(encoding="utf-8")
    want = gaits(json.loads(text)["animations"]["warhorse-moves"])
    new = put(text, "walk", 6, want["walk"])
    for state in TURNS:
        new = put(new, FIELDS[state], 6, want[FIELDS[state]]) if state in FIELDS else put(new, state, 8, want["states"][state])
    assert json.loads(new)["animations"]["warhorse-moves"] == want
    if a.check:
        raise SystemExit(0 if new == text else "blocks/animations.json is not up to date: run art/anim/write_blends.py")
    path.write_text(new, encoding="utf-8")
    print(f"{len(TURNS) + 1} gaits turn, {len(TURNS) + 1 - len(ONCE)} go up and down hills, {len(clips())} clips of theirs")


if __name__ == "__main__":
    main()
