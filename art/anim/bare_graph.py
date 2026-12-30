#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""The graphs of animals that wear nothing: "warhorse-bare" and "pegasus-bare", for the creatures of wild ones. The last step of art/anim/turn_graph.py, which runs after every cook; it writes into
assets/graphs.

The sounds of leather and plates stand in the clips' own events, and an event sounds on every body. So a wild horse would jingle like one in armour. A graph can't leave a sound out, but
it can name other clips. This graph is "warhorse-moves" to the last state and number, only that each clip with a tack sound (cues "tack-...", art/sound/cues.py) has a second id in it, and
under that id the same events without them. The solver and its chains take their own ids from the cooked bare graph. The movement isn't there twice: assets.json names the clip's one file under both ids. Hooves, breath and voice stay.

Kiln's cook has to know the graph's name, or no creature can have it. So blocks/bare.animations.json holds the block of "warhorse-moves" once more. After a change of blocks/animations.json
or blocks/pegasus.animations.json, and before the cook:

  python3 art/anim/bare_graph.py blocks

The pegasus's is no copy: a tame one's hind legs hang by two numbers of their own, a wild one's bucking runs on the clock and takes those two, and a creature has room for four. So "pegasus-bare"
has the wild horse's day and bucking, a state of its own in the air (models/pegasus-wild.json) and no layer for the hind legs. The cook makes it from its own block, turn_graph.py finishes it as it does the others, and here it gets the second ids."""
import copy
import json
import os
import sys
import uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
COOKED, FINISHED = ROOT / "assets" / "cooked", ROOT / "assets" / "graphs"
MOD, IDS = "kiln-warhorse", uuid.UUID("6f6d2a44-53c1-5c52-9d51-0a3c6e1f2b77")  # Kiln's own rule for the ids of what a mod makes (tools/animcook/anicook/graphgen.py)
LIKE, BARE = "warhorse-moves", "warhorse-bare"
FROM, BLOCKS = ROOT / "blocks" / "animations.json", ROOT / "blocks" / "bare.animations.json"
WINGED, WILD = "pegasus-moves", "pegasus-bare"
WINGED_FROM, WILD_BLOCKS = ROOT / "blocks" / "pegasus.animations.json", ROOT / "blocks" / "pegasus-bare.animations.json"
ALONE = ROOT / "models" / "pegasus-wild.json"  # what only a wild one can do in the air (art/pegasus/anim/fling.py)
HORSE_ONLY = {"roll"}  # horse-only yard clips: never copied into pegasus-bare
CLIPS = {BARE: ("warhorse.", "warhorse-bare."), WILD: ("pegasus.", "pegasus-bare.")}  # what the names of its clips begin with, and those of their second ids
GRAPH_TYPE = "keen::anim_graph::runtime_graph::AnimationGraphResource2_0"
EVENTS_TYPE, LIST_TYPE = "keen::SequenceResource", "keen::AnimationSequenceContainer"
NAMES = {"animation": "animationHash", "animationGenderAlternative": "animationGenderAlternativeHash", "additiveReferenceAnimation": "additiveReferenceAnimationHash"}  # a graph names a clip and its hash


def derive(kind, name):
    return str(uuid.uuid5(IDS, f"{MOD}:{kind}:{name}"))


def block():
    """blocks/bare.animations.json, out of blocks/animations.json."""
    text = FROM.read_text(encoding="utf-8")
    doc = json.loads(text)
    assert list(doc["animations"]) == [LIKE], f"{FROM.name} has more than {LIKE}"
    said = 'Written by art/anim/bare_graph.py out of animations.json: change it there. The same graph for a horse that wears nothing: after the cook the script takes the sounds of leather and plates out of it.'
    old = json.dumps(doc["comment"], ensure_ascii=False)
    assert text.count(old) == 1 and text.count(f'"{LIKE}": {{') == 1
    return text.replace(old, json.dumps(said)).replace(f'"{LIKE}": {{', f'"{BARE}": {{')


def wild_block():
    """blocks/pegasus-bare.animations.json, out of blocks/pegasus.animations.json and the states of blocks/animations.json that a tame pegasus hasn't, and what a wild one alone can do in the air."""
    doc = json.loads(WINGED_FROM.read_text(encoding="utf-8"))
    horse, moves = json.loads(FROM.read_text(encoding="utf-8"))["animations"][LIKE]["states"], doc["animations"].pop(WINGED)
    ground = [n for n in moves["states"] if n in horse]
    assert list(moves["states"])[:len(ground)] == ground
    states = {n: moves["states"][n] for n in ground} | {n: v for n, v in horse.items() if n not in moves["states"] and n not in HORSE_ONLY} | {n: v for n, v in moves["states"].items() if n not in horse}
    states |= {n: {"clip": n, "loop": q["loop"], "blendIn": q["blendIn"]} for n, q in json.loads(ALONE.read_text(encoding="utf-8"))["states"].items()}
    doc["comment"] = ("The graph of a wild pegasus: that of pegasus.animations.json with the wild horse's day and bucking (blocks/animations.json), what it alone does in the air (models/pegasus-wild.json) and without the layer of its hind legs. A creature has room for four numbers of ours: "
                      "turn, climb and the two of the states on the clock, so none is left for legs_turn and legs_climb. After the cook art/anim/bare_graph.py takes the sounds of leather and plates out of it.")
    wild_entry = {k: states if k == "states" else copy.deepcopy(v) for k, v in moves.items() if k != "layers"}
    if "feet" in wild_entry:
        off = list(wild_entry["feet"].get("off", []))
        for extra in ("rest", "buck_hop", "flings"):
            if extra in states and extra not in off:
                off.append(extra)
        wild_entry["feet"]["off"] = off
    doc["animations"][WILD] = wild_entry
    return json.dumps(doc, indent=2, ensure_ascii=False) + "\n"


class Undress:
    def __init__(self, kiln):
        for p in ("kfc", "animcook"):
            sys.path.insert(0, str(Path(kiln) / "tools" / p))
        from kfc.animgraph import fnv_guid
        from kfc.blob import Decoder
        from kfc.blobwrite import Encoder
        from kfc.refl import TypeDb
        self.types, self.hash, self.Decoder, self.Encoder = TypeDb.load(str(Path(kiln) / "tools" / "animcook" / "types" / "anim-types.json")), fnv_guid, Decoder, Encoder
        self.tack = {c["guid"] for n, c in json.loads((COOKED / "audio.json").read_text(encoding="utf-8"))["cues"].items() if n.startswith("tack-")}
        assert self.tack

    def read(self, kind, path):
        return self.Decoder(self.types, max_array=1 << 26).decode(self.types.get(kind), path.read_bytes())

    def bytes(self, kind, value):
        out = self.Encoder(self.types).encode(self.types.get(kind), value)
        assert self.Encoder(self.types).encode(self.types.get(kind), self.Decoder(self.types, max_array=1 << 26).decode(self.types.get(kind), out)) == out
        return out

    def clips(self, entries, first, second):
        """-> ({id of a clip with tack sounds: its second id}, {file: bytes}, [their entries])."""
        ids, files, listed = {}, {}, []
        for e in entries:
            if e.get("type") != LIST_TYPE or not e["file"].startswith(f"cooked/clip_{first}"):
                continue
            stem = Path(e["file"]).name.removeprefix(f"clip_{first}").removesuffix(".notify.bin")
            events = COOKED / f"clip_{first}{stem}.events.bin"
            assert self.read(LIST_TYPE, ROOT / "assets" / e["file"])["sequences"] == [derive("notify", first + stem)] and e["guid"] == derive("clip", first + stem), stem
            value = self.read(EVENTS_TYPE, events)
            left = [v for v in value["events"] if v["value"].get("sound") not in self.tack]
            if len(left) == len(value["events"]):
                continue
            clip, notify = derive("clip", second + stem), derive("notify", second + stem)
            ids[e["guid"]] = clip
            for kind, guid, name, data in ((EVENTS_TYPE, notify, "events", self.bytes(EVENTS_TYPE, {**value, "events": left})), (LIST_TYPE, clip, "notify", self.bytes(LIST_TYPE, {"sequences": [notify]}))):
                file = f"clip_{second}{stem}.{name}.bin"
                files[file] = data
                listed.append({"kind": "resource", "guid": guid, "type": kind, "part": 0, "file": f"graphs/{file}", "mode": "new"})
            # whatever else goes by the clip's id: the movement itself, and its way over the ground if it has one
            listed += [{**x, "guid": clip} for x in entries if x.get("guid") == e["guid"] and x is not e]
        return ids, files, listed

    def graph(self, file, ids, bare=None):
        """Use the finished graph's state and input ids, even for the states with a second clip."""
        value, swapped = self.read(GRAPH_TYPE, file), 0
        if bare:
            # The creature asks for the solver of its own block. Keep the finished graph's
            # inputs (including the off states), but link them to the bare solver and settings.
            cooked = self.read(GRAPH_TYPE, bare)

            def node(graph, key):
                return next(n["value"] for n in graph["nodeDefinitions"] if n["value"]["id"] == graph[key])

            solver, own = (node(graph, "genericFeetIkNodeId") for graph in (value, cooked))
            result = node(value, "postProcessRootNode")
            assert result["input"] == solver["id"] and solver["type"] == own["type"] == "GenericFeetIKSolver", bare
            assert [(c["start"], c["effector"]) for c in value["ikChains"]] == [(c["start"], c["effector"]) for c in cooked["ikChains"]], bare
            result["input"] = solver["id"] = own["id"]
            solver["footIKEntries"] = own["footIKEntries"]
            for key in ("genericFeetIkNodeId", "ikChains", "feetIKSettingsReference"):
                value[key] = cooked[key]

        def walk(v):
            nonlocal swapped
            if isinstance(v, dict):
                for name, hashed in NAMES.items():
                    if v.get(name) in ids:
                        assert v[hashed]["value"] == self.hash(v[name]), f"{file.name}: {name} has another hash"
                        v[name] = ids[v[name]]
                        v[hashed] = {"value": self.hash(v[name])}
                        swapped += 1
            for x in v.values() if isinstance(v, dict) else v:
                if isinstance(x, (dict, list)):
                    walk(x)
        walk(value)
        out = self.bytes(GRAPH_TYPE, value)
        assert swapped and not [g for g in ids if uuid.UUID(g).bytes_le in out], f"{file.name} still names a clip with tack sounds"
        return out


def main():
    for file, now in ((BLOCKS, block()), (WILD_BLOCKS, wild_block())):
        if not file.exists() or file.read_text(encoding="utf-8") != now:
            sys.exit(f"{file.name} is not what the graph it is made from is now. Run `python3 art/anim/bare_graph.py blocks`, then cook again.")
    u = Undress(os.environ.get("KILN_CANDIDATE_ROOT") or sys.exit("Set KILN_CANDIDATE_ROOT to a Kiln checkout (its tools read and write the cooked files)."))
    listing = ROOT / "assets" / "assets.json"
    manifest = json.loads(listing.read_text(encoding="utf-8"))
    mine = {derive(kind, second + Path(e["file"]).name.removeprefix(f"clip_{first}").removesuffix(".bin")) for first, second in CLIPS.values() for e in manifest["entries"] if e["file"].startswith(f"cooked/clip_{first}")
            for kind in ("clip", "notify")}
    entries = [e for e in manifest["entries"] if e.get("guid") not in mine]  # as the cook alone leaves them
    ids, files, listed = u.clips(entries, *CLIPS[BARE])
    winged, more, also = u.clips(entries, *CLIPS[WILD])
    if not ids or not winged:
        sys.exit("No clip has a tack sound: is the recipe there with its events (art/sound/cues.py)?")
    files |= more
    wild = sorted(FINISHED.glob(f"graph_{WILD}*.bin"))
    if len(wild) < 2:
        sys.exit(f"The cook made no graph_{WILD}.bin for a creature (blocks/pegasus.wild.json).")
    for file in wild:
        files[file.name] = u.graph(file, winged)
    for like in sorted(FINISHED.glob(f"graph_{LIKE}*.bin")):
        name = like.stem.removeprefix("graph_")
        own = name.replace(LIKE, BARE)
        info, of = COOKED / f"{own}.graph.json", json.loads((FINISHED / f"{name}.graph.json").read_text(encoding="utf-8"))
        if not info.exists():
            sys.exit(f"The cook made no {info.name}.")
        cooked = json.loads(info.read_text(encoding="utf-8"))
        guid = cooked["guid"]
        assert guid == derive("graph", own) and any(e.get("guid") == guid and e["file"] == f"cooked/graph_{own}.bin" for e in entries), own
        files[f"graph_{own}.bin"] = u.graph(like, ids, COOKED / f"graph_{own}.bin")
        files[info.name] = json.dumps({**of, "guid": guid, "feet": cooked["feet"]}, indent=1).encode()
    # In front: whoever looks an id up by the clip's file, as Kiln's own check of the manifest does, finds the last one, and that has to stay the clip's own.
    manifest["entries"] = listed + also + entries
    for name, data in files.items():
        (FINISHED / name).write_bytes(data)
    listing.write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    print(f"{BARE}: {len(ids)} clips without their tack sounds, {WILD}: {len(winged)}, {sum(map(len, files.values()))} bytes in {len(files)} files")


if __name__ == "__main__":
    if sys.argv[1:] == ["blocks"]:
        BLOCKS.write_text(block(), encoding="utf-8")
        WILD_BLOCKS.write_text(wild_block(), encoding="utf-8")
        print(BLOCKS.name, WILD_BLOCKS.name)
    else:
        main()
