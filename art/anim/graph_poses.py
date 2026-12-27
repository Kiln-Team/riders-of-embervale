#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Run after every cook and turn_graph.py: do the poses that a graph stacks while it blends fit into the game's memory for them?

  KILN_CANDIDATE_ROOT=<Kiln checkout> python3 art/anim/graph_poses.py [--joints 182] [--all] [graph_x.bin ...]

Without a file: every graph of assets/graphs. Without --joints: the number in the graph's .graph.json. --all: every state with its poses.
Ends with 1 if a graph doesn't fit, with 3 if it fits with less than three poses to spare.

The game gives each creature's graph 131,072 bytes for its poses, whatever its skeleton, and doesn't check whether they are full. A pose takes
48 bytes a joint, joints rounded up to four, and 16 more. So more joints mean fewer poses, and every blend inside a blend, every layer and every machine of states costs one more.
What each kind of node costs:
  a clip                    one pose, two if it is additive
  a blend by a number       its two neighbours, one after the other: the first lies there while the second is worked out. One more if it blends directly (allowDirectBlending)
  a machine of states       the pose it comes from lies there while the state it goes to is worked out, then the two become one. So it is one more than its deepest state, however many of
                            its (at most eight) changes run at the same time. A change without a fade (0 seconds) leaves the pose it comes from lying there until the picture is done
  a layer                   the body lies there while the layer is worked out
  the leg solver            a copy of the pose it is given
Where the order isn't known the worse one counts."""
import argparse
import json
import os
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
FINISHED = ROOT / "assets" / "graphs"
MEMORY, SPARE = 0x20000, 3
TYPE = "keen::anim_graph::runtime_graph::AnimationGraphResource2_0"
SAME = {"PoseResult": "input", "StateMachineState": "poseResult", "CharacterToLocalPose": "inputPoseCS", "LocalToCharacterPose": "inputPoseLS", "SaveCachedPose": "inputPose"}
ONE = ("EmptyOverridePose", "EmptyAdditivePose", "PostProcessInput", "UseCachedPose")


def room(joints):
    """How many poses fit."""
    return MEMORY // ((joints + 3) // 4 * 4 * 48 + 16)


class Poses:
    """at(id) -> (poses at once, what lies there, from the outside in)."""

    def __init__(self, nodes, names):
        self.by, self.names, self.known = {n["value"]["id"]["value"]: n["value"] for n in nodes}, names, {}

    def at(self, i):
        if i not in self.known:
            self.known[i] = None  # a ring would come back here
            self.known[i] = self.work_out(self.by[i])
        if self.known[i] is None:
            sys.exit(f"node {i:#x} leads back to itself")
        return self.known[i]

    @staticmethod
    def after(what, first, second):
        """first is worked out and stays (what) while second is worked out."""
        return max(first, (second[0] + 1, [what, *second[1]]), key=lambda x: x[0])

    def work_out(self, n):
        kind = n["type"]
        if kind in ONE:
            return 1, [kind]
        if kind in SAME:
            return self.at(n[SAME[kind]]["value"])
        if kind == "SampleAnimationClip":
            return (1, ["clip"]) if n["additiveType"] == "None" else (2, ["additive clip", "its reference"])
        if kind == "BlendSpace_1D":
            items = [self.at(i["inputId"]["value"]) if i["mode"] == "Advanced" else (1, ["clip"]) for i in n["items"]]
            what = f"blend by {self.names.get(n['parameterHash']['value'], hex(n['parameterHash']['value']))}"
            pairs = list(zip(items, items[1:])) + ([(items[-1], items[0])] if n["circularInputValue"] and len(items) > 1 else [])
            deep = max((self.after(what, *p) for p in pairs), key=lambda x: x[0], default=items[0])
            more = (["the pose before a direct blend"] if n["allowDirectBlending"] else []) + (["additive reference"] if n["additiveType"] != "None" else [])
            return deep[0] + len(more), more + deep[1]
        if kind == "StateMachine":
            deep = self.states(n)[0]
            changes = n["globalTransitions"][:n["numGlobalTransitions"]] + [self.by[t["value"]] for t in n["transitions"]]
            hard = ["the pose of a change without a fade"] if any(t["duration"] <= 0 for t in changes) else []
            return deep[0] + 1 + len(hard), [f"machine '{n['debugName']}' changes to {deep[2]}", *hard, *deep[1]]
        if kind in ("LayerBlend", "LayerBlendCharacterSpace"):
            base, layer = (next(v["value"] for k, v in n.items() if k.startswith(word) and isinstance(v, dict) and "value" in v) for word in ("base", "layer"))
            return self.after("body under a layer", self.at(base), self.at(layer))
        if kind.startswith("SelectPose"):
            deep = max((self.at(v) for v in self.inputs(n)), key=lambda x: x[0])
            return deep[0] + 1, ["a choice that fades", *deep[1]]
        if kind in ("GenericFeetIKSolver", "BipedFeetIKSolver"):
            deep = self.at(next(v["value"] for k, v in n.items() if k.startswith("inputPose")))
            return deep[0] + 1, ["leg solver", *deep[1]]
        sys.exit(f"A kind of node this file doesn't know: {kind}. Read what it costs in the game before trusting a number.")

    @staticmethod
    def inputs(n):
        for k, v in n.items():
            if "ose" in k:
                yield from (x["value"] for x in (v if isinstance(v, list) else [v]) if isinstance(x, dict) and x.get("value"))

    def states(self, machine):
        """Its states, the deepest first: (poses, what lies there, name)."""
        return sorted(((*self.at(s["value"]), self.by[s["value"]]["debugName"]) for s in machine["states"]), key=lambda x: -x[0])


def main():
    ask = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ask.add_argument("graphs", nargs="*", type=Path)
    ask.add_argument("--joints", type=int)
    ask.add_argument("--all", action="store_true")
    ask = ask.parse_args()
    kiln = os.environ.get("KILN_CANDIDATE_ROOT") or sys.exit("Set KILN_CANDIDATE_ROOT to a Kiln checkout (its tools read the graph).")
    for p in ("kfc", "animcook"):
        sys.path.insert(0, str(Path(kiln) / "tools" / p))
    from anicook.graphgen import ENGINE_FLOATS, derive
    from kfc.animgraph import fnv_guid
    from kfc.blob import Decoder
    from kfc.refl import TypeDb
    types = TypeDb.load(str(Path(kiln) / "tools" / "animcook" / "types" / "anim-types.json"))
    names, worst = {fnv_guid(derive("kiln-warhorse", "input", n)): n for n in ("turn", "slope", "climb")}, 0
    names |= {number: n for n, number in ENGINE_FLOATS.items()}
    for file in ask.graphs or sorted(FINISHED.glob("graph_*.bin")):
        value = Decoder(types, max_array=1 << 26).decode(types.get(TYPE), file.read_bytes())
        info = file.parent / (file.stem.removeprefix("graph_") + ".graph.json")
        joints = ask.joints or json.loads(info.read_text(encoding="utf-8"))["jointCount"]
        poses, fit = Poses(value["nodeDefinitions"], names), room(joints)
        first = poses.at(value["rootNode"]["value"])
        after = poses.at(value["postProcessRootNode"]["value"]) if value["postProcessRootNode"]["value"] else (0, [])
        deep = max(first, (after[0] + 1, ["the finished pose", *after[1]]) if after[0] else first, key=lambda x: x[0])  # the finished pose lies there while the legs are solved
        state = 2 if deep[0] > fit else 1 if fit - deep[0] < SPARE else 0
        worst = max(worst, state)
        print(f"{file.name}: {deep[0]} poses at once, {fit} fit with {joints} joints: {('fits', 'FITS BARELY', 'DOES NOT FIT: the game would write behind its memory')[state]}")
        print("   " + " > ".join(deep[1]))
        for m in (n for n in poses.by.values() if n["type"] == "StateMachine") if ask.all else ():
            print(f"   machine '{m['debugName']}': " + ", ".join(f"{name} {n}" for n, _, name in poses.states(m)))
    sys.exit((0, 3, 1)[worst])


if __name__ == "__main__":
    main()
