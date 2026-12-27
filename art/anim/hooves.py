#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Makes legs of the cooked joints. A step of art/anim/turn_graph.py, which runs after every cook and has put the graphs and the skeleton into assets/graphs.

In the clips every joint says where it stands in the body, and so they mix: a hoof halfway between two gaits is halfway between two places. (Mixed as angles of joints that hang
on each other, the hooves go up to 17 cm into the ground while a gait changes.) The game's solver that puts feet on the ground wants legs, though: joints that hang on each other.
So the graph makes them, after all mixing, with its own node (CharacterToLocalPose), and the cooked skeleton says what hangs on what (art/model/leg_order.py).

Then the solver itself: whatever height a clip gives a hoof, the leg bends until the hoof has it over the ground that is really there. On level ground every joint stands where it
stood before. It is off in the air and where the horse swims (AIR). It turns a joint by building it anew, x axis along the bone: so the bones have to lie that way (art/model/leg_order.py), or the legs come out
sideways. The creatures say so too: blocks/slopes.json and creatures.json, GenericFeetIKComponent. Its numbers are SETTINGS, a resource of our own.

Two things in the skeleton stay places in the body: `defaultPose`, for that is what the graph mixes in when a layer has nothing to say, and the bind matrices."""
import json
import math
import os
import sys
import uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "art" / "model"))
import leg_order  # noqa: E402

FINISHED = ROOT / "assets" / "graphs"
NAME = "warhorse"  # and no other: the pegasus keeps every joint on root, and no solver moves its legs
GRAPH = "warhorse-moves"
MOD = "kiln-warhorse"
LOCAL = "legs.local"
# The solver has one name in all graphs: the creatures name it too (GenericFeetIKComponent.genericAnimationNodeId).
SOLVER = f"{MOD}.{GRAPH}.feet"
CHAINS = tuple((leg[0], leg[3]) for leg in leg_order.LEGS)
# Where the bones end that the solver turns: from the joint a chain starts with to its effector.
AIMED = {j for leg in leg_order.LEGS for j in leg[1:4]}
AIR = "jump", "leap", "jump_air", "swim", "tread"
STATE = 1563163402
SETTINGS = FINISHED / "feet_warhorse.bin"
SETTINGS_ID = str(uuid.uuid5(uuid.UUID("708fcb13-886f-5dac-899b-604966a7c2ee"), "feet/warhorse"))
SETTINGS_TYPE = "keen::anim_graph::tool_graph::FeetIKSettings"
# A horse steps higher and lower than a man, and its hooves come down on ground that has moved 20 cm since the last look: it looks further and follows sooner.
# It looks from the fetlock, a quarter of a metre up: from a block's edge it has to find the ground half a metre lower.
NUMBERS = {
    "computeSettings": {
        "blendInTime": 0.3, "blendOutTime": 0.0, "blendPlaneVelocity": 0.4, "pelvisVerticalVelocity": 10.0, "floatGroundBlendingVelocity": 5.0, "reachTolerance": 0.01,
        "poleDistance": 0.4, "angleValidityThreshold": 45.0, "flatGroundMaxAngle": 10.0,
        "heightDifferenceSettings": {"maxFootHeightDifferenceAllowedStand": 1.0, "maxFootHeightDifferenceAllowedCrouch": 1.0},
        "disableIKFootMinDistance": 0.15, "disableIKFootMaxDistance": 0.35, "maxSpeedForPelvisMotionBlending": 5.0,
    },
    "raycastSettings": {"updateRate": 1, "startOffset": 0.7, "distanceThreshold": 0.01},
    "advancedFootPositionSettings": {"minFootAnkleAngle": 115.0, "maxFootAnkleAngle": 125.0, "horizontalHeelMaxOffset": 11.0, "verticalHeelMaxOffset": 10.0, "blendInVelocity": 10.0, "blendOutVelocity": 25.0},
}
SKELETON_TYPE = "keen::ModelHierarchyResource"
NODE = "keen::anim_graph::runtime_graph::"
GRAPH_TYPE = NODE + "AnimationGraphResource2_0"


def qmul(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return (aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx, aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz)


def rot(q, v):
    x, y, z, _ = qmul(qmul(q, (*v, 0.0)), (-q[0], -q[1], -q[2], q[3]))
    return (x, y, z)


def under(a, b):
    """The place b = (position, turn) in the body, as seen from the place a."""
    back = (-a[1][0], -a[1][1], -a[1][2], a[1][3])
    q = qmul(back, b[1])
    n = math.sqrt(sum(c * c for c in q))
    return rot(back, [m - k for m, k in zip(b[0], a[0])]), tuple(c / n for c in q)


def hang(joints):
    """joints: [(name, position, turn)] in the body, `root` first -> [(parent or None, position, turn)], each seen from its parent."""
    names = [j[0] for j in joints]
    up = leg_order.hangs_on(names)
    out = []
    for i, (name, *place) in enumerate(joints):
        if name == "root":
            assert i == 0, "root comes first"
            out.append((None, *place))
            continue
        p = names.index(up.get(name, "root"))
        assert p < i, f"{name} comes before {names[p]}, the joint it hangs on: run art/model/leg_order.py on the model"
        out.append((p, *under(joints[p][1:], place)))
    return out


class Legs:
    def __init__(self, kiln):
        for p in ("kfc", "animcook"):
            sys.path.insert(0, str(Path(kiln) / "tools" / p))
        from kfc.animgraph import fnv1a32
        from kfc.blob import Decoder
        from kfc.blobwrite import Encoder
        from kfc.refl import TypeDb
        self.types = TypeDb.load(str(Path(kiln) / "tools" / "animcook" / "types" / "anim-types.json"))
        self.Decoder, self.Encoder, self.hash = Decoder, Encoder, fnv1a32

    def read(self, file, type_):
        return self.Decoder(self.types, max_array=1 << 26).decode(self.types.get(type_), file.read_bytes())

    def write(self, file, type_, value):
        out = self.Encoder(self.types).encode(self.types.get(type_), value)
        assert self.Encoder(self.types).encode(self.types.get(type_), self.Decoder(self.types, max_array=1 << 26).decode(self.types.get(type_), out)) == out
        file.write_bytes(out)

    def skeleton(self, file, info):
        """The cooked skeleton: who hangs on whom, and how they stand to each other at rest."""
        doc = json.loads(info.read_text(encoding="utf-8"))
        assert not any(j["parent"] for j in doc["joints"]), f"{info.name}: something hangs on something already"
        done = hang([(j["name"], j["translation"], j["rotation"]) for j in doc["joints"]])
        for j, (up, (x, y, z), _) in zip(doc["joints"], done):
            if j["name"] in AIMED:
                assert x > 0 and math.hypot(y, z) < 1e-3, f"the bone to {j['name']} lies along ({x:.3f}, {y:.3f}, {z:.3f}) of the joint above it, not along x: run art/model/leg_order.py, then make the clips and cook again"
        value = self.read(file, SKELETON_TYPE)
        assert len(value["jointParentIndices"]) == len(done)
        value["jointParentIndices"] = [0xFFFF if p is None else p for p, *_ in done]
        for joint, of, (p, t, q) in zip(value["defaultPoseJoints"], doc["joints"], done):
            joint["position"] = dict(zip("xyz", map(float, t)))
            joint["orientation"] = dict(zip("xyzw", map(float, q)))
            of.update(parent=p, translation=list(t), rotation=list(q))
        self.write(file, SKELETON_TYPE, value)
        info.write_text(json.dumps(doc, indent=1), encoding="utf-8")

    def graph(self, file, joints):
        """The graph: what comes out of all the mixing becomes joints that hang on each other, and the solver puts the hooves on the ground."""
        value = self.read(file, GRAPH_TYPE)
        nodes = value["nodeDefinitions"]
        by = {n["value"]["id"]["value"]: n for n in nodes}
        prefix = f"{MOD}.{file.stem.removeprefix('graph_')}"

        def name(what):
            return {"value": self.hash(f"{prefix}.{what}".encode())}

        def node(type_, id_, **fields):
            nodes.append({"$type": f"{NODE}{type_}NodeDefinition", "value": {"id": id_, "type": type_, **fields}})
            return id_

        assert not value["genericFeetIkNodeId"]["value"], f"{file.name} has a foot solver already"
        if name(LOCAL)["value"] not in by:
            last = by[value["rootNode"]["value"]]["value"]
            assert last["type"] == "PoseResult"
            last["input"] = node("CharacterToLocalPose", name(LOCAL), inputPoseCS=last["input"])

        assert value["postProcessRootNode"]["value"] == 0
        states = [by[name(f"cond.{s}")["value"]]["value"]["value"] for s in AIR]
        air = node("IdParameterEqualsConstantList", name("feet.air"), parameterHash={"value": STATE}, parameterId={"value": STATE}, values=states, ignoreForAnimationSequences=False)
        chains = [{"value": self.hash(f"{SOLVER}.{end}".encode())} for _, end in CHAINS]
        solver = node("GenericFeetIKSolver", {"value": self.hash(SOLVER.encode())}, footIKEntries=[{"footIKChainHash": c} for c in chains], inputPose=node("PostProcessInput", name("feet.in")), disableIK=air)
        value["postProcessRootNode"] = node("PoseResult", name("feet.out"), input=solver)
        value["genericFeetIkNodeId"] = solver
        value["numGenericFeetIKCount"] = len(CHAINS)
        value["ikChains"] = [{"hash": c, "start": joints.index(a), "effector": joints.index(b)} for c, (a, b) in zip(chains, CHAINS)]
        value["feetIKSettingsReference"] = SETTINGS_ID
        self.write(file, GRAPH_TYPE, value)

    def settings(self):
        """The solver's numbers. -> their line in assets.json"""
        self.write(SETTINGS, SETTINGS_TYPE, NUMBERS)
        return {f"graphs/{SETTINGS.name}": {"kind": "resource", "guid": SETTINGS_ID, "type": SETTINGS_TYPE, "part": 0, "file": None, "mode": "new"}}


def main():
    legs = Legs(os.environ.get("KILN_CANDIDATE_ROOT") or sys.exit("Set KILN_CANDIDATE_ROOT to a Kiln checkout (its tools read and write the cooked files)."))
    skeleton, info = FINISHED / f"{NAME}.skeleton.bin", FINISHED / f"{NAME}.skeleton.json"
    legs.skeleton(skeleton, info)
    joints = [j["name"] for j in json.loads(info.read_text(encoding="utf-8"))["joints"]]
    files = sorted(FINISHED.glob(f"graph_{GRAPH}*.bin"))
    for f in files:
        legs.graph(f, joints)
    print("legs:", ", ".join(p.name for p in (skeleton, *files)), f"(solver {legs.hash(SOLVER.encode())})")
    return legs.settings()
