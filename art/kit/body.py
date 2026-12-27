# SPDX-License-Identifier: MIT
"""An animal as a body to pose, out of its model and its description (animal.py): a trunk, chains of joints that hang on it one after the other, and legs that are solved from where
the foot is (hoof.py, limb.py).

The skeleton is flat: every joint hangs under `root`. So a pose is one rigid move per part of the body, applied to the joints that belong to it: {joint: move}. Beside it goes
{chain: frame}, the move at the end of each chain: legs, eyes and riders hang on those."""
import types

import numpy as np

from . import glb, hoof, limb
from .space import I4, Rx, Ry, Rz, about, at, euler, mat, mix, unit

LEGS = {"hoof": hoof.Leg, "paw": limb.Leg, "claw": limb.Leg, "spike": limb.Leg}      # kind of leg -> what solves it
SIDES = {"L": 1.0, "R": -1.0}
BARREL = ("x", "y", "z", "pitch", "yaw", "roll")               # the trunk itself, about its pivot


class Settings:
    """Settings of the body for one instant; all zero is the rest pose. x to the left, y up, z ahead, pitch, yaw and roll move the trunk; a chain called neck has neck (+ up), neck_yaw (+ left)
    and neck_roll (+ its left side up); `breath` goes from -1, out, to 1, in. Which there are is the animal's own (trunk_of).
    A bend with an "axis" of its own in the description (a claw's finger, a jaw that opens sideways) turns about that instead, by the chain's first field alone, as a right-handed screw does in the glTF."""
    FIELDS = {}
    SIDEWAYS = ()                                              # those that change their sign in a mirror
    turns = {}                                                 # joint -> degrees to the left at that bend alone, besides what its chain does: a wave that runs down a back (waving.py)

    def __init__(self, **kw):
        self.__dict__.update(self.FIELDS)
        for k, v in kw.items():
            if k not in self.FIELDS:
                raise KeyError(k)
            setattr(self, k, v)


def trunk_of(animal):
    """The class of an animal's settings."""
    s = animal["skeleton"]
    names = list(BARREL)
    for name, c in s["chains"].items():
        names += [name, f"{name}_yaw", f"{name}_roll", *(f for q in c["bends"] for f in q.get("with", {}))]
    names.append("breath")
    if "ears" in s:
        names += ["ear_l", "ear_r", "ear_l_yaw", "ear_r_yaw"]  # + pins it back; yaw turns it outward
    return type("Trunk", (Settings,), {"FIELDS": dict.fromkeys(names, 0.0), "SIDEWAYS": tuple(k for k in dict.fromkeys(names) if k == "x" or k.endswith(("yaw", "roll")) and not k.startswith("ear_"))})


def local(node):
    M = np.eye(4)
    M[:3, :3] = mat(np.array(node.get("rotation", [0, 0, 0, 1]), float)) * np.array(node.get("scale", [1, 1, 1]), float)
    M[:3, 3] = node.get("translation", [0, 0, 0])
    return M


class Rig:
    """rest: each joint's place at rest; p: the same without the turn; legs: key -> its solver, in the order of the description."""

    def __init__(self, path, animal):
        doc, _ = glb.read(path)
        nodes = doc["nodes"]
        parent = {c: i for i, n in enumerate(nodes) for c in n.get("children", [])}

        def world(i):
            M = local(nodes[i])
            while i in parent:
                i = parent[i]
                M = local(nodes[i]) @ M
            return M
        self.animal, s = animal, animal["skeleton"]
        soles = {leg.get("sole") for leg in s["legs"]}
        self.joints = [j for j in doc["skins"][0]["joints"] if nodes[j]["name"] not in soles]
        self.names = [nodes[j]["name"] for j in self.joints]
        self.rest = {n: world(j) for n, j in zip(self.names, self.joints)}
        self.p = {n: M[:3, 3].copy() for n, M in self.rest.items()}
        self.pivot = np.array(s["pivot"], float)
        self.Trunk = trunk_of(animal)
        self.chains = [types.SimpleNamespace(name=n, on=c["on"], down=c.get("turns") == "down",
                                             bends=[(q["at"], q["share"], q.get("side", q["share"]), tuple(q.get("with", {}).items()), q.get("moves", [q["at"]]), unit(np.array(q["axis"], float) * [-1, 1, 1]) if "axis" in q else None) for q in c["bends"]])
                       for n, c in s["chains"].items()]
        self.rows = s["rows"]                                  # row of legs -> how far ahead it carries the body; the first is the front one
        self.legs = {leg["key"]: LEGS[leg["kind"]](self, leg) for leg in s["legs"]}
        of_legs = {j for leg in s["legs"] for part in leg["joints"] for j in part} | {leg.get("shoulder") for leg in s["legs"]}
        self.early, self.late = ({j: q for j, q in s["between"].items() if any(a in of_legs for a, _ in q["of"]) == late} for late in (False, True))

    def flip(self, name):
        return name[:-2] + ("_R" if name.endswith("_L") else "_L") if name.endswith(("_L", "_R")) else name.replace("_L_", "_R_") if "_L_" in name else name.replace("_R_", "_L_")


def blend(out, spec, p):
    """The mix of several rigid moves at the point p. spec: ((joint, share), ...)"""
    M, w = out[spec[0][0]], spec[0][1]
    for j, x in spec[1:]:
        M = mix(M, out[j], x / (w + x), p)
        w += x
    return M


def pose_trunk(rig, b):
    """The moves of every joint but the legs and what swings after the body, and the frames of the chains."""
    p, s, out = rig.p, rig.animal["skeleton"], {}
    trunk = about(rig.pivot, euler(b.pitch, b.yaw, b.roll), (b.x, b.y, b.z))
    out[s["root"]] = I4
    for j in s["still"]:
        out[j] = trunk
    frames = {"trunk": trunk}
    for c in rig.chains:
        M, up, yaw, roll = frames[c.on], getattr(b, c.name), getattr(b, c.name + "_yaw"), getattr(b, c.name + "_roll")
        for joint, share, side, more, moves, axis in c.bends:
            pitch, turn = up * share, yaw * side
            for field, w in more:
                if field.endswith("_yaw"):
                    turn += getattr(b, field) * w
                else:
                    pitch += getattr(b, field) * w
            if joint in b.turns:
                turn += b.turns[joint]
            M = M @ about(p[joint], euler(-pitch if c.down else pitch, turn, roll * side) if axis is None else limb.spin(axis, pitch))
            for j in moves:
                out[j] = M
        frames[c.name] = M
    if "ears" in s:
        e = s["ears"]
        for q, k, pin, yaw in (("L", 1, b.ear_l, b.ear_l_yaw), ("R", -1, b.ear_r, b.ear_r_yaw)):
            M = frames[e["on"]]
            for i, (joint, share) in enumerate(e["bends"]):
                joint = joint.replace("_L", f"_{q}")
                M = M @ about(p[joint], Ry(k * yaw) @ Rx(-pin * share) @ Rz(-k * pin * e["out"]) if i == 0 else Rx(-pin * share))
                out[joint] = M
    lie_between(rig, out, rig.early)
    return out, frames


def lie_between(rig, out, table):
    """What lies between parts that move against each other goes with each of them a little."""
    for joint, q in table.items():
        M = blend(out, q["of"], rig.p[joint])
        for j in q.get("moves", [joint]):
            out[j] = M


def swing_blade(rig, out, frames, leg, protract, lift=0.0, spread=0.0):
    """The shoulder blade turns about its upper edge and carries the shoulder point forward (+) or back. A leg without one hangs in its hip, which stays put.
    -> where the leg starts, and the axis it bends about."""
    M = frames[leg.carries]
    across = M[:3, :3] @ np.array([1.0, 0, 0])
    if leg.shoulder:
        M = M @ about(rig.p[leg.shoulder], Rz(leg.side * spread) @ Rx(-protract), (0, lift, 0))
        out[leg.shoulder] = M
    return at(M, leg.S), across


def settle(rig, out, breath=0.0):
    """After the legs: muscle that follows a leg and the trunk at once, and what a breath moves besides the ribs."""
    lie_between(rig, out, rig.late)
    for joint, d in rig.animal["skeleton"]["breath"].items():
        M = np.eye(4)
        M[:3, 3] = np.array([-d[0], *d[1:]]) * breath
        out[joint] = out[joint] @ M
