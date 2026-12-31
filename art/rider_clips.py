#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Writes models/rider-clips.glb, the rider's poses for Kiln's cook, and their step in assets/cook.json. Run it after make_rider_pose.py, make_aim_pose.py, make_fight_pose.py and pegasus/anim/write_seats.py, and cook then:

    KILN_CANDIDATE_ROOT=<Kiln checkout> KILN_GAME_DIR=<game or server folder, only read> python3 art/rider_clips.py [--out FILE]

Those four write each pose for the player's skeleton as it is today (art/poses, not packed). If an update changes that skeleton, they no longer fit, so what ships is this file: each joint's turn away from the way it stands in
the skeleton's rest pose, seen from the body, not from the joint above it. The cook ("retarget") lays these turns over the skeleton it finds. Bones keep the game's lengths; only the joints in PLACED also move.

The file has a rig of our own, all at rest where its root is: one joint for each of the player's that ever leaves its rest. It hangs where our own motion lets it lie still most often (tree()), so that a finger that keeps its hold
on the reins is one key and not a hundred. Nothing of the game's skeleton is in it.

The rider of another animal, one of mounts/, has poses of their own: art/make_rider_pose.py --animal KEY --out DIR writes them, and this makes models/mounts/KEY/KEY-rider.glb of them and beside it KEY.rider.json, their step,
which art/kit/game.py puts into the recipe:

    python3 art/rider_clips.py --animal KEY --poses DIR

More poses of the horse's and the pegasus's rider, out of a folder of their own in art/poses, into a file and a step of their own, so that models/rider-clips.glb stays byte for byte. The pegasus's first rider in the air (pegasus/anim/seat_bare.py):

    python3 art/rider_clips.py --also bare_air                 # art/poses/bare_air -> models/rider-clips-bare-air.glb

Some new clips for a file that is there already, without the poses of the others: --add 'saddle_up_[lr][6-9]' takes those of DIR into it, on the rig it has. Everything in it before stays byte for byte.
A clip that is in it already and was made anew: --again feed. It takes the place of the old one; the others keep theirs, and every number of them.

A clip that lies over another (the aiming ones) needs a word of the step that Kiln doesn't have yet, "additive": it would be written as the whole body it makes over the seat in the saddle, and the cook would take that seat away again.
Until then those stay in assets/poses as they are; --laid-over writes them too."""
import argparse
import json
import os
import re
import struct
import sys
import uuid
from pathlib import Path

import numpy as np

import make_rider_pose as base
import rider

LAID, OUT, COOK = base.ROOT / "assets" / "poses", base.ROOT / "models" / "rider-clips.glb", base.ROOT / "assets" / "cook.json"
PLAYER = {"player_skeleton": {"type": "keen::ModelHierarchyResource", "guid": "87b29df6-6518-43ef-9298-e3f85a6204b9"}}
SEAT = "saddle"                                                # what the aiming clips lie over: its first frame
UNIT = 131072                                                  # places in steps of 1/131072 m
STILL = 2e-5                                                   # of a turn's numbers: less than the poses' own rounding
TOLERANCE = {"rotation": .00007, "position": .00004}           # as fine as the four scripts write them
NOTE = "Written by art/rider_clips.py; don't edit by hand."


def turns(q):
    """Quaternions (..., 4) -> matrices."""
    x, y, z, w = np.moveaxis(q / np.linalg.norm(q, axis=-1, keepdims=True), -1, 0)
    return np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w), 2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w), 2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)], -1).reshape(*q.shape[:-1], 3, 3)


def body(L, t, parents):
    """Every joint seen from the body: turns and places, for all frames at once."""
    W, P = np.empty_like(L), np.empty_like(t)
    for j, p in enumerate(parents):
        W[:, j], P[:, j] = (L[:, j], t[:, j]) if p < 0 else (W[:, p] @ L[:, j], P[:, p] + (W[:, p] @ t[:, j, :, None])[..., 0])
    return W, P


def load(path, default):
    """-> turns, places against the joint above, whether it repeats, whether it lies over another clip"""
    from kfc import anim
    clip = anim.parse(path.read_bytes())
    frames = [anim.sample_frame(clip, float(i), default) for i in range(clip.frame_count + 1)]
    sizes = np.array([f[2] for f in frames])
    over = bool((sizes == 0).all())
    assert over or np.abs(sizes - np.array(default[2])).max() < 1e-6, path.name
    return turns(np.array([f[0] for f in frames], float)), np.array([f[1] for f in frames], float), clip.flags == 1, over


def quats(W):
    """Matrices (frames, 3, 3) -> quaternions that don't jump to the other sign."""
    q = np.array([rider.quat(m) for m in W])
    for i in range(1, len(q)):
        if q[i] @ q[i - 1] < 0:
            q[i] = -q[i]
    return q


def still(W):
    """Does it stand as it stood in the first frame, all the way through?"""
    return np.abs(W - W[0]).max() < STILL


def tree(clips, moves, placed):
    """For each joint that moves, the one before it against which it is still in most frames of all clips; -1 is the root. The placed ones hang on the root: their places are seen from there."""
    out = {}
    for k, j in enumerate(moves):
        best = (-1, -1)
        for p in [-1] if j in placed else [-1, *moves[:k]]:
            n = sum(len(W) for W, *_ in clips.values() if still(W[:, j] if p < 0 else np.swapaxes(W[:, p], -1, -2) @ W[:, j]))
            best = max(best, (n, p))                             # of equal ones the nearest
        out[j] = best[1]
    return out


class File:
    """The .glb: numbers of one kind once, a channel that never changes as one key, one that says nothing not at all."""

    def __init__(self, above):
        self.blob, self.seen, self.acc, self.views, self.above, self.node = bytearray(), {}, [], [], above, {j: i + 1 for i, j in enumerate(above)}
        below = lambda j: {"children": [self.node[c] for c, p in above.items() if p == j]} if j in above.values() else {}  # noqa: E731
        self.doc = {"asset": {"version": "2.0", "generator": "kiln-warhorse"}, "scene": 0, "scenes": [{"nodes": [0]}], "nodes": [{"name": "rider", **below(-1)}] + [{"name": f"r{j}", **below(j)} for j in above], "animations": []}

    @classmethod
    def read(cls, path):
        """One that is there already, to put more into."""
        data = path.read_bytes()
        long = struct.unpack_from("<I", data, 12)[0]
        doc, blob = json.loads(data[20:20 + long]), data[28 + long:]
        names = [int(n["name"][1:]) for n in doc["nodes"][1:]]
        above = dict.fromkeys(names, -1)
        for j, n in zip(names, doc["nodes"][1:]):
            above |= {names[c - 1]: j for c in n.get("children", [])}
        f = cls(above)
        f.blob, f.acc, f.views = bytearray(blob), doc.pop("accessors"), doc.pop("bufferViews")
        doc.pop("buffers")
        f.doc = doc
        for i, a in enumerate(f.acc):
            v = f.views[a["bufferView"]]
            f.seen[blob[v["byteOffset"]:v["byteOffset"] + v["byteLength"]], {5126: "<f4", 5122: "<i2"}[a["componentType"]], a["type"]] = i
        return f

    def put(self, x, kind, **more):
        key = x.tobytes(), x.dtype.str, kind
        if key not in self.seen:
            self.blob += b"\0" * (-len(self.blob) % 4)
            self.views.append({"buffer": 0, "byteOffset": len(self.blob), "byteLength": x.nbytes})
            self.blob += x.tobytes()
            self.acc.append({"bufferView": len(self.views) - 1, "componentType": {"<f4": 5126, "<i2": 5122}[x.dtype.str], "count": len(x), "type": kind, **more})
            self.seen[key] = len(self.acc) - 1
        return self.seen[key]

    def add(self, name, W, P, placed):
        n = len(W)
        when = (np.arange(n) / base.FPS).astype("<f4")
        channels, samplers, first = [], [], True                 # one channel at least: a clip is as long as its keys say

        def channel(j, path, x, kind, **more):
            lies = bool((x == x[0]).all())
            t = when[[0, -1]] if lies else when                  # two keys: the clip is as long as its last one says
            samplers.append({"input": self.put(t, "SCALAR", min=[float(t[0])], max=[float(t[-1])]), "output": self.put(x[[0, -1]] if lies else x, kind, **more)})
            channels.append({"sampler": len(samplers) - 1, "target": {"node": self.node[j], "path": path}})
        stands = {-1: np.eye(3)[None]}                           # what comes out of the rounded numbers, so that the rounding doesn't add up along an arm
        for j, p in self.above.items():
            L = W[:, j] if p < 0 else np.swapaxes(W[:, p], -1, -2) @ W[:, j]
            lies = still(L)
            L = L[:1] if lies else np.swapaxes(stands[p], -1, -2) @ W[:, j]
            q = np.round(quats(L) * (1, -1, -1, 1) * 32767)       # a glTF file is the game's space in the mirror
            stands[j] = stands[p] @ turns(q * (1, -1, -1, 1))
            if lies and np.abs(q[0, :3]).max() == 0 and j not in placed and not first:
                continue
            channel(j, "rotation", np.repeat(q, n, 0).astype("<i2") if lies else q.astype("<i2"), "VEC4", normalized=True)
            first = False
            if j in placed:
                channel(j, "translation", (np.round(P[:, j] * (-1, 1, 1) * UNIT) / UNIT).astype("<f4"), "VEC3")
        self.doc["animations"].append({"name": name, "samplers": samplers, "channels": channels})

    def write(self, path):
        d = dict(self.doc, accessors=self.acc, bufferViews=self.views, buffers=[{"byteLength": len(self.blob) + -len(self.blob) % 4}])
        j = json.dumps(d, separators=(",", ":")).encode()
        j += b" " * (-len(j) % 4)
        self.blob += b"\0" * (-len(self.blob) % 4)
        path.write_bytes(struct.pack("<4sII", b"glTF", 2, 28 + len(j) + len(self.blob)) + struct.pack("<I4s", len(j), b"JSON") + j + struct.pack("<I4s", len(self.blob), b"BIN\0") + self.blob)


def guid(name, animal=None):
    """As src/SaddleAim.cs says it."""
    return str(uuid.uuid5(uuid.NAMESPACE_DNS, f"kiln-warhorse:clip/{animal}/rider_{name}")) if animal else base.guid(name)


def step(entries, moves, placed, animal=None, name=OUT.name):
    """The recipe's step for them."""
    return {"tool": "animcook", "op": "clips", "comment": NOTE, "skeleton": "@player_skeleton", "gltf": f"../models/mounts/{animal}/{animal}-rider.glb" if animal else f"../models/{name}", "tolerance": TOLERANCE,
            "retarget": {"map": {f"r{j}": f"j{j}" for j in moves}, "translate": [f"r{j}" for j in placed], "scale": 1},
            "clips": {n: {"guid": guid(n[len("rider_"):], animal), "loop": loop} | ({"additive": {"animation": f"rider_{SEAT}", "at": 0}} if over else {}) for n, (loop, over) in entries.items()}}


def enter(made):
    """The step into the recipe, behind the animals' clips, and the skeleton it is for."""
    doc = json.loads(COOK.read_text(encoding="utf-8"))
    steps = [s for s in doc["steps"] if (s.get("skeleton"), s.get("gltf")) != (made["skeleton"], made["gltf"])]
    at = 1 + max(i for i, s in enumerate(steps) if s.get("tool", doc["tool"]) == "animcook" and s.get("op") == "clips")
    doc = {k: v for k, v in doc.items() if k not in ("inputs", "steps")} | {"inputs": doc.get("inputs", {}) | PLAYER, "steps": steps[:at] + [made] + steps[at:]}
    COOK.write_text(json.dumps(doc, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def adds(a, out, default, parents, rest):
    """--add: more clips for a file that has its rig."""
    recipe = out.with_name(f"{a.animal}.rider.json")
    made, f = json.loads(recipe.read_text()), File.read(out)
    before, has = len(f.blob), {n["name"] for n in f.doc["animations"]}
    placed = [int(r[1:]) for r in made["retarget"]["translate"]]
    new = {n: p for p in sorted(Path(a.poses).glob("clip_*.bin")) if re.fullmatch(f"rider_(?:{a.add})", n := p.name[len("clip_"):-len(".bin")])}
    if not new or has & set(new):
        sys.exit(f"{a.animal}: " + (f"it has {sorted(has & set(new))} already" if new else f"no pose in {a.poses} is called like {a.add}"))
    for n, file in new.items():
        L, t, loop, over = load(file, default)
        if over:
            sys.exit(f"{n} lies over another clip")
        off = set(np.nonzero(np.abs(t - np.array(default[1])).max((0, 2)) > 2e-5)[0].tolist()) - set(placed)
        W, P = body(L, t, parents)
        W, P = W @ np.swapaxes(rest[0], -1, -2), P - rest[1]
        off |= {j for j in range(len(parents)) if j not in f.above and np.abs(W[:, j] - (W[:, parents[j]] if parents[j] >= 0 else np.eye(3))).max() > STILL}
        if off:
            sys.exit(f"{n} moves joints that the rig of {out.name} hasn't: {sorted(off)}")
        f.add(n, W, P, placed)
        made["clips"][n] = {"guid": guid(n[len("rider_"):], a.animal), "loop": loop}
    made["clips"] = dict(sorted(made["clips"].items()))
    f.write(out)
    recipe.write_text(json.dumps(made, indent=1) + "\n")
    print(json.dumps({"added": len(new), "clips": len(made["clips"]), "bytes": out.stat().st_size, "of them new": len(f.blob) - before}))


def swaps(a, out, default, parents, rest):
    """--again: clips that are in the file already, made anew, each where the old one was. With the old poses the file comes out as it is, byte for byte."""
    had, recipe = File.read(out), json.loads(out.with_name(f"{a.animal}.rider.json").read_text())
    placed, f, done = [int(r[1:]) for r in recipe["retarget"]["translate"]], File(had.above), []
    f.doc = had.doc | {"animations": []}

    def copied(i):
        acc = had.acc[i]
        v = had.views[acc["bufferView"]]
        x = np.frombuffer(bytes(had.blob[v["byteOffset"]:v["byteOffset"] + v["byteLength"]]), {5126: "<f4", 5122: "<i2"}[acc["componentType"]])
        return f.put(x.reshape(acc["count"], -1) if acc["type"] != "SCALAR" else x, acc["type"], **{k: w for k, w in acc.items() if k not in ("bufferView", "componentType", "count", "type")})
    for clip in had.doc["animations"]:
        if not re.fullmatch(f"rider_(?:{a.again})", clip["name"]):
            f.doc["animations"].append(clip | {"samplers": [s | {"input": copied(s["input"]), "output": copied(s["output"])} for s in clip["samplers"]]})
            continue
        L, t, loop, over = load(Path(a.poses) / f"clip_{clip['name']}.bin", default)
        W, P = body(L, t, parents)
        W, P = W @ np.swapaxes(rest[0], -1, -2), P - rest[1]
        off = set(np.nonzero(np.abs(t - np.array(default[1])).max((0, 2)) > 2e-5)[0].tolist()) - set(placed)
        off |= {j for j in range(len(parents)) if j not in f.above and np.abs(W[:, j] - (W[:, parents[j]] if parents[j] >= 0 else np.eye(3))).max() > STILL}
        if over or off or loop != recipe["clips"][clip["name"]]["loop"]:
            sys.exit(f"{clip['name']} can't take the old one's place: over another {over}, joints the rig hasn't {sorted(off)}, loop {loop}")
        f.add(clip["name"], W, P, placed)
        done.append(clip["name"])
    if not done:
        sys.exit(f"{out.name} has no clip called like {a.again}")
    f.write(out)
    print(json.dumps({"again": done, "clips": len(f.doc["animations"]), "bytes": out.stat().st_size}))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", help="default: models/rider-clips.glb, or models/mounts/KEY/KEY-rider.glb")
    ap.add_argument("--pack", type=Path, default=base.ROOT)
    ap.add_argument("--animal", help="the rider of this one of mounts/, not the horse's")
    ap.add_argument("--poses", help="where its poses are")
    ap.add_argument("--also", help="the poses in this folder of art/poses, into a file of their own")
    ap.add_argument("--add", help="only the poses called so (a pattern without rider_), into the animal's file as it is")
    ap.add_argument("--again", help="only the poses called so, each in the place of the one the animal's file has by that name")
    ap.add_argument("--step", help="write the step into this file instead of the recipe")
    ap.add_argument("--laid-over", action="store_true", help="the clips that lie over another too: Kiln's cook has no word for them yet")
    a = ap.parse_args()
    if bool(a.animal) != bool(a.poses):
        sys.exit("--animal and --poses belong together: the poses in art/poses are the horse's.")
    own = base.ROOT / "models" / f"rider-clips-{a.also.replace('_', '-')}.glb" if a.also else OUT
    out = Path(a.out) if a.out else a.pack / "models" / "mounts" / a.animal / f"{a.animal}-rider.glb" if a.animal else own
    default, parents, _ = base.skeleton(os.environ.get("KILN_GAME_DIR") or sys.exit("Set KILN_GAME_DIR to the game's or the server's folder (it is only read)."))
    rest = body(turns(np.array(default[0], float))[None], np.array(default[1], float)[None], parents)
    if a.add:
        return adds(a, out, default, parents, rest)
    if a.again:
        return swaps(a, out, default, parents, rest)
    files = {p.name[len("clip_"):-len(".bin")]: p for d in ([Path(a.poses)] if a.animal else [base.WHOLE / a.also] if a.also else [base.WHOLE, LAID] if a.laid_over else [base.WHOLE]) for p in d.glob("clip_*.bin")}
    clips, placed, seat = {}, set(), None
    for n, file in sorted(files.items()):
        L, t, loop, over = load(file, default)
        if over:
            seat = seat or load(files[f"rider_{SEAT}"], default)
            L, t = L @ seat[0][0], t + seat[1][0]
        placed |= set(np.nonzero(np.abs(t - np.array(default[1])).max((0, 2)) > 2e-5)[0].tolist())      # what moves against the joint above it
        W, P = body(L, t, parents)
        clips[n] = W @ np.swapaxes(rest[0], -1, -2), P - rest[1], loop, over
    placed = sorted(placed)
    moves = [j for j in range(len(parents)) if j in placed or any(np.abs(W[:, j] - (W[:, parents[j]] if parents[j] >= 0 else np.eye(3))).max() > STILL for W, *_ in clips.values())]
    f = File(tree(clips, moves, placed))
    for n, (W, P, _, _) in clips.items():
        f.add(n, W, P, placed)
    out.parent.mkdir(parents=True, exist_ok=True)
    f.write(out)
    made = step({n: (loop, over) for n, (_, _, loop, over) in clips.items()}, moves, placed, a.animal, own.name)
    print(json.dumps({"poses": len(clips), "over others": sum(c[3] for c in clips.values()), "joints": len(moves), "placed": placed, "bytes": out.stat().st_size}))
    if a.step or a.animal:
        Path(a.step or out.with_name(f"{a.animal}.rider.json")).write_text(json.dumps(made, indent=1) + "\n")
    elif out.resolve() == own:
        enter(made)


if __name__ == "__main__":
    main()
