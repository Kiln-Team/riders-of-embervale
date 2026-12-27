#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Run after every cook: takes what the cook made of the graphs and writes the finished ones into assets/graphs. assets/cooked stays as Kiln's cook wrote it.

  KILN_CANDIDATE_ROOT=<Kiln checkout> python3 art/anim/turn_graph.py

The gaits that turn and go up and down hills, and the looks in the air that turn and climb, are in the blocks (art/anim/write_blends.py), and Kiln's cook makes them. One thing the
blocks have no word for: a layer with states of its own. The hind legs of what flies have one (HIND), with a machine of states that goes along with the looks: in each the legs' own
clips, by the legs' own two numbers, and nothing at all in every other state. The block says which joints and has a blend to hold the place; this writes the rest into the graph that
the cook made. Then art/anim/hooves.py makes legs of the joints, the layer of a hit gets another rest (saved),
and art/anim/bare_graph.py makes the graph of a horse that wears nothing.

A folder of its own, because Kiln cooks a package completely or not at all: one that brings assets/cooked is never cooked on the player's PC, one that doesn't gets everything in there from
the recipe. So assets/graphs ships, and assets.json names it last (listed). Kiln 0.2.0-dev.33.28 has words for all of it ("feet", layers with states): with them in the blocks this script can go."""
import copy
import json
import os
import shutil
import sys
from pathlib import Path

import write_blends

ROOT = Path(__file__).resolve().parents[2]
COOKED, FINISHED = ROOT / "assets" / "cooked", ROOT / "assets" / "graphs"
MOD = "kiln-warhorse"
SKELETON = {"pegasus-moves": "pegasus"}  # graph -> skeleton
GRAPHS = "warhorse-moves", "pegasus-moves", "pegasus-bare"  # those a hit has a layer in
HIND = {"pegasus-moves": "pegasus-hind.json"}  # the graphs whose hind legs move by themselves in the air -> the file in models/ with their clips (art/pegasus/anim/hind.py)
TYPE = "keen::anim_graph::runtime_graph::AnimationGraphResource2_0"
ZERO = "00000000-0000-0000-0000-000000000000"


class Finish:
    def __init__(self, kiln):
        for p in ("kfc", "animcook"):
            sys.path.insert(0, str(Path(kiln) / "tools" / p))
        from anicook.graphgen import derive
        from kfc.animgraph import STATE_INPUT, Nodes, fnv_guid
        from kfc.blob import Decoder
        from kfc.blobwrite import Encoder
        from kfc.refl import TypeDb
        self.types = TypeDb.load(str(Path(kiln) / "tools" / "animcook" / "types" / "anim-types.json"))
        self.type, self.Decoder, self.Encoder, self.guid_hash = self.types.get(TYPE), Decoder, Encoder, fnv_guid
        self.legs_turn, self.legs_climb = (fnv_guid(derive(MOD, "input", n)) for n in ("legs_turn", "legs_climb"))
        self.Nodes, self.state_input, self.state_id = Nodes, STATE_INPUT, lambda n: fnv_guid(derive(MOD, "state", n))  # noqa: E731
        manifest = json.loads((ROOT / "assets" / "assets.json").read_text(encoding="utf-8"))["entries"]
        self.guids = {e["file"]: e["guid"] for e in manifest if e.get("type") == "keen::JointAnimation"}

    def item(self, value, clip, once, seconds):
        name = f"{self.skeleton}.{clip}" + (".once" if once else "")
        guid = self.guids[f"cooked/clip_{name}.bin"]
        return dict(mode="Regular", parameterValue=float(value), applySpeedMultiplier=True, animationDuration=seconds, animation=guid, animationGenderAlternative=ZERO,
                    animationHash={"value": self.guid_hash(guid)}, animationGenderAlternativeHash={"value": 0}, hasSequences=(COOKED / f"clip_{name}.events.bin").exists(), inputId={"value": 0})

    @staticmethod
    def of(value, node):
        """An item that is another blend."""
        return dict(mode="Advanced", parameterValue=float(value), applySpeedMultiplier=True, animationDuration=0.0, animation=ZERO, animationGenderAlternative=ZERO,
                    animationHash={"value": 0}, animationGenderAlternativeHash={"value": 0}, hasSequences=False, inputId={"value": node})

    @staticmethod
    def changes(nodes, by):
        """Every state the graph can be told to show -> the seconds of the fade into it, whatever group it is in."""
        out = {}
        for n in nodes:
            v = n["value"]
            if v["type"] == "StateMachine" and v["debugName"] != "hind":
                for t in v["globalTransitions"][:v["numGlobalTransitions"]]:
                    c = by[t["conditionNode"]["value"]]["value"]
                    if c["type"] == "IdParameterEqualsConstant":
                        out[c["value"]["value"]] = t["duration"]
                    elif t["duration"] and not by[t["toState"]["value"]]["value"]["debugName"].startswith("group"):  # a chain of states: the fade into its first one is asked for by any of its ids
                        out |= {x["value"]: t["duration"] for x in c["values"] if x["value"] not in out}
        return out

    def hind(self, nodes, by, prefix, graph):
        """The layer the block has room for, with everything in it. The same number that tells the graph its look tells this machine, so both go over at the same time and equally fast, and a look and its legs run side by side from the same moment."""
        doc = json.loads((ROOT / "models" / HIND[graph]).read_text(encoding="utf-8"))
        n = self.Nodes(prefix)
        layer = by[n.nid("layer.hind")]
        like, fades, states, ways = by[layer["value"]["layer"]["value"]], self.changes(nodes, by), [], []
        # At rest the layer shows the pose below, saved, and not an EmptyOverridePose: when a change into or out of that is broken off by the next one, the game loses how far it was and shows the layer in full for the rest of the fade.
        below = n._add("SaveCachedPose", "hind.below", inputPose=dict(layer["value"]["base"]), debugName="below hind", freezePoseAfterFirstEvaluation=False, silentEvaluateWhileFrozen=False, preventFromRest=False)
        empty = n.state("hind.rest", "rest", n.pose("hind.pose.rest", n._add("UseCachedPose", "hind.empty", cachedPose={"value": below}, cachedPoseDebugName="below hind")), "hind", retrigger=.25, restart=False)
        for look, q in doc["looks"].items():
            places = {}
            for clip, at in q["clips"].items():
                places.setdefault(at["turn"], {})[at["climb"]] = clip
            rows = []
            for turn, column in sorted(places.items()):
                items = [self.item(climb, clip, not q["loop"], q["seconds"]) for climb, clip in sorted(column.items())]
                if len(items) > 1:
                    key = f"hind.{look}.{len(rows)}"
                    n.nodes.append(self.like(like, n.nid(key), items, self.legs_climb, q["loop"]))
                    items = [self.of(turn, n.nid(key))]
                rows.append(dict(items[0], parameterValue=float(turn)))
            key = f"hind.{look}"
            n.nodes.append(self.like(like, n.nid(key), rows, self.legs_turn, q["loop"]))
            value = self.state_id(look)
            states.append(n.state(f"hind.state.{look}", look, n.pose(f"hind.pose.{look}", n.nid(key)), "hind", retrigger=fades[value]))
            fade = fades.pop(value)
            ways.append((states[-1], q.get("fade", fade), n.id_equals(f"hind.cond.{look}", self.state_input, value)))
        # Everywhere else they are their clip's own. A look that comes after one of these has its own fade; the ground's, which come after a landing, when there is nothing left to fade, take the nearest: a machine holds 34 changes.
        moves = {self.state_id(m) for m in json.loads((ROOT / "models" / write_blends.AIR[graph]).read_text(encoding="utf-8"))["moves"]}
        exact = sorted({round(s, 4) for v, s in fades.items() if v in moves})
        rest = {}
        for value, seconds in fades.items():
            rest.setdefault(min(exact, key=lambda x: abs(x - seconds)), []).append(value)
        for i, (seconds, values) in enumerate(sorted(rest.items())):
            ways.append((empty, seconds, n.id_equals_any(f"hind.cond.rest.{i}", self.state_input, sorted(values))))
        layer["value"]["base"] = {"value": below}
        layer["value"]["layer"] = {"value": n.machine("hind", "hind", [empty, *states], empty, global_transitions=ways)}
        at = nodes.index(layer)
        assert not {x["value"]["id"]["value"] for x in n.nodes} & by.keys()
        nodes[at:at] = n.nodes
        nodes.remove(like)
        return len(states)

    @staticmethod
    def like(node, number, items, by, loop):
        """Another blend, by the number `by`, without a smoothing of its own."""
        n = copy.deepcopy(node)
        n["value"].update(id={"value": number}, items=items, parameterHash={"value": by}, interpolationSpeed=-1.0, circularInputValue=False, loop=loop)
        return n

    def saved(self, file, graph):
        """A layer that has nothing to show rests on the pose below it, saved, and not on an EmptyOverridePose: a horse that is hit once more while it comes out of the first flinch would snap into it, for the reason said in hind().
        A graph that is finished already can have it too. -> the names of the layers that got it, or None."""
        value = self.Decoder(self.types, max_array=1 << 26).decode(self.type, file.read_bytes())
        nodes, found = value["nodeDefinitions"], []
        by = {n["value"]["id"]["value"]: n for n in nodes}
        for layer in [n for n in nodes if n["value"]["type"] == "LayerBlend"]:
            machine = by[layer["value"]["layer"]["value"]]["value"]
            poses = [by[by[by[s["value"]]["value"]["poseResult"]["value"]]["value"]["input"]["value"]] for s in machine["states"]]
            empty = [p for p in poses if p["value"]["type"] == "EmptyOverridePose"]
            if not empty:
                continue
            n, title = self.Nodes(f"{MOD}.{graph}"), f"below {machine['debugName']}"
            below = {"value": n._add("SaveCachedPose", f"{machine['debugName']}.below", inputPose=dict(layer["value"]["base"]), debugName=title, freezePoseAfterFirstEvaluation=False, silentEvaluateWhileFrozen=False, preventFromRest=False)}
            assert below["value"] not in by
            for p in empty:
                p["$type"] = p["$type"].replace("EmptyOverridePose", "UseCachedPose")
                p["value"] = {"id": p["value"]["id"], "type": "UseCachedPose", "cachedPose": below, "cachedPoseDebugName": title}
            layer["value"]["base"] = below
            at = nodes.index(layer)
            nodes[at:at] = n.nodes
            found.append(machine["debugName"])
        if not found:
            return None
        file.write_bytes(self.Encoder(self.types).encode(self.type, value))
        return found

    def finish(self, file, graph):
        self.skeleton = SKELETON[graph]
        value = self.Decoder(self.types, max_array=1 << 26).decode(self.type, file.read_bytes())
        nodes = value["nodeDefinitions"]
        by = {n["value"]["id"]["value"]: n for n in nodes}
        prefix = next(p for p in (f"{MOD}.{graph}", f"{MOD}." + file.stem.removeprefix("graph_")) if self.Nodes(p).nid("layer.hind") in by)
        self.hind(nodes, by, prefix, graph)
        known = value["floatParameters"]["parameterIds"]
        known += [{"value": n} for n in (self.legs_turn, self.legs_climb) if {"value": n} not in known]
        out = self.Encoder(self.types).encode(self.type, value)
        assert self.Encoder(self.types).encode(self.type, self.Decoder(self.types, max_array=1 << 26).decode(self.type, out)) == out
        file.write_bytes(out)
        return out


def listed(files):
    """assets.json: the finished files last of all. A player's PC cooks the graphs and the skeleton anew from the recipe, and of two files with one id Kiln serves the later one. The cook finds its own lines as it wrote them and leaves the file alone."""
    path = ROOT / "assets" / "assets.json"
    doc = json.loads(path.read_text(encoding="utf-8"))
    before = json.dumps(doc)
    own = {Path(e["file"]).name: e for e in doc["entries"] if e["file"].startswith("cooked/")}
    gone = {e["file"] for e in doc["entries"] if e["file"].startswith("graphs/") and not (path.parent / e["file"]).exists()}
    doc["entries"] = [e for e in doc["entries"] if e["file"] not in gone and e["file"] not in files] + [{**(files[f] or own[Path(f).name]), "file": f} for f in sorted(files, key=lambda f: (files[f] is None, f))]
    if json.dumps(doc) != before:
        path.write_text(json.dumps(doc, indent=2) + "\n", encoding="utf-8")


def main():
    f = Finish(os.environ.get("KILN_CANDIDATE_ROOT") or sys.exit("Set KILN_CANDIDATE_ROOT to a Kiln checkout (its tools read and write the graph)."))
    import bare_graph
    import hooves
    FINISHED.mkdir(exist_ok=True)
    for old in FINISHED.iterdir():
        old.unlink()
    for name in (*(f"graph_{g}*.bin" for g in GRAPHS), *(f"{g}*.graph.json" for g in GRAPHS), f"{hooves.NAME}.skeleton.*"):
        for file in sorted(COOKED.glob(name)):
            shutil.copyfile(file, FINISHED / file.name)
    for file, graph in ((file, graph) for graph in HIND for file in sorted(FINISHED.glob(f"graph_{graph}*.bin"))):
        out = f.finish(file, graph)
        info = FINISHED / (file.stem.removeprefix("graph_") + ".graph.json")
        doc = json.loads(info.read_text(encoding="utf-8"))
        doc["floatInputs"] += [w for w in (f"0x{n:08x}" for n in (f.legs_turn, f.legs_climb)) if w not in doc["floatInputs"]]
        info.write_text(json.dumps(doc, indent=1), encoding="utf-8")
        print(f"{file.name}: the hind legs move in the air, {len(out)} bytes")
    settings = hooves.main()
    for file, graph in ((file, graph) for graph in GRAPHS for file in sorted(FINISHED.glob(f"graph_{graph}*.bin"))):
        if layers := f.saved(file, graph):
            print(f"{file.name}: at rest its layer {', '.join(layers)} shows the pose below, saved")
    bare_graph.main()
    listed({f"graphs/{p.name}": None for p in FINISHED.glob("*.bin") if (COOKED / p.name).exists()} | settings)


if __name__ == "__main__":
    main()
