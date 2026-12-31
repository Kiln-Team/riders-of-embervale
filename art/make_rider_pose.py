#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Write the rider's poses (art/poses/clip_rider_*.bin) on the player's skeleton. Then run rider_clips.py: what ships is made of them there.

The motion is ours: art/anim/rider.py solves every frame from the horse's own clips (art/anim/clips.py), so a pose carries the saddle's movement and stays in step with
the horse. From the game this reads only the player's skeleton (bone lengths, rest turns) and the skeleton's hash; no animation of the game goes in.

    KILN_CANDIDATE_ROOT=<Kiln checkout> KILN_GAME_DIR=<game or server folder, only read> python3 art/make_rider_pose.py [--out DIR] [--names a,b]

On another animal of mounts/: --animal leopard --out DIR. It has no poses of the game's own yet, so they go nowhere by themselves; for getting on and off an animal needs a "mounting" first.
"""
import argparse
import json
import math
import os
import sys
import types
import uuid
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
WHOLE = ROOT / "art" / "poses"                                 # every pose of the whole body, for the player's skeleton as it is today; not packed
sys.path.insert(0, str(ROOT / "art" / "anim"))
if kiln := os.environ.get("KILN_CANDIDATE_ROOT"):
    sys.path.insert(0, str(Path(kiln) / "tools" / "kfc"))

import numpy as np

import clips as horse
import rider

PLAYER_SKELETON = "87b29df6-6518-43ef-9298-e3f85a6204b9"
ANY_PLAYER_CLIP = "8eda1470-8ed4-4070-bf05-93cc27fe7b73"          # read for the skeleton hash in its header, nothing else
FPS = 60
OFF_PLACE = {"saddle_kick": .030}                                 # metres a hand may be off its place, where it is not .015: in the horse's kick the reins jerk away from the fist for a moment, 26 mm


def guid(name, animal="horse"):
    """The clip's GUID in the game: `kiln-warhorse:clip/rider_<name>`, on another animal `kiln-warhorse:clip/<animal>/rider_<name>`."""
    return str(uuid.uuid5(uuid.NAMESPACE_DNS, f"kiln-warhorse:clip/rider_{name}" if animal == "horse" else f"kiln-warhorse:clip/{animal}/rider_{name}"))


PLAIN, PLAIN_MOUNT = dict(rider.CLIPS), rider.mount.CLIPS             # the rider's clips as they are on the horse


def ridden(key):
    """Puts the rider on the animal -> what makes its clips. From the plain clips on, every time: an animal may lay its own over one of them (art/croc/rider.py, HOLDS), and in a process that makes several clips it was laid on once
    more for each."""
    from kit import check, clips, make
    rider.CLIPS.clear()
    rider.CLIPS.update(PLAIN)
    rider.mount.CLIPS = PLAIN_MOUNT
    rig = make.rig_of(key)
    has, missing = clips.of(rig), rig.animal.get("missing", {})
    rider.on(rig.animal)
    if "mounting" in rig.animal:
        rider.ways.of(rig.animal)
        for n in rider.mount.CLIPS:
            del rider.CLIPS[n]
        rider.mount.CLIPS = rider.mount.clips()
        rider.CLIPS.update(rider.mount.CLIPS)
    named = {c for parts, _, _ in (rider.CLIPS | rider.leaper.CLIPS | rider.clinger.CLIPS).values() for c, _ in parts}
    if rider.SEAT.get("jockey"):
        import jockey
        named |= {c for parts, _, _ in jockey.CLIPS.values() for c, _ in parts}
    named |= set(has)
    rider.CLIPS.update(rider.others({n: n if n in has else s for n in named if n in has or (s := check.stand_in(missing, n, has))}))
    return has


def sorts(key):
    """The clips a rider needs on this animal, by name."""
    if key == "horse":
        return packed()
    ridden(key)
    return [n for n, c in rider.CLIPS.items() if c is not PLAIN.get(n)]


def skeleton(game):
    from kfc import anim
    from kfc.archive import ResourceKey
    from kfc.blob import Decoder
    from kfc.cli import Ctx
    c = Ctx(types.SimpleNamespace(game=game, exe=None))
    h = c.types.get("keen::ModelHierarchyResource")
    raw = c.kfc.read(ResourceKey(PLAYER_SKELETON, h["hash"], 0))
    parents = [-1 if int(p) in (0xFFFF, -1) else int(p) for p in Decoder(c.types).decode(h, raw)["jointParentIndices"]]
    clip = anim.parse(c.kfc.read(ResourceKey(ANY_PLAYER_CLIP, c.types.get("keen::JointAnimation")["hash"], 0)))
    return anim.parse_default_pose(raw), parents, clip.hierarchy_hash


def one(job):
    from kfc import anim
    name, out, default, parents, key, animal = job
    import rig as R
    body = rider.Body(default[0], default[1], parents)
    makers = ridden(animal) if animal != "horse" else None
    need = sorted({c for c, _ in rider.CLIPS[name][0]})
    under = {n: makers[n]() for n in need} if makers else horse.build(R.Rig(str(ROOT / "models" / "warhorse.glb")), need)
    frames, rep, _ = rider.make(body, name, under)
    ones = [tuple(s) for s in default[2]]
    once = name in rider.bareback.ONCE or name in rider.feeding.CLIPS or getattr(rider.CLIPS[name][1], "stays", False)      # held on its last picture by the pose itself (src/Wild/WildPoses.cs)
    for turn, place in ((.00007, .00004), (.00004, .00003), (.00002, .00002)):      # finer where a long reach makes more of a small turn
        data = anim.build(anim.encode([(q.tolist(), t.tolist(), ones) for q, t in frames], default, key, fps=FPS, loop=not once, rot_tol=turn, pos_tol=place))
        back = anim.parse(data)
        assert anim.build(back) == data and back.hierarchy_hash == key and back.joint_count == len(parents)

        # what the file says against what was meant: turns and places of all joints, through the whole chain
        deg = mm = 0.0
        for i in range(0, len(frames), 3):
            q, t, _ = anim.sample_frame(back, float(i), default)
            a, b = body.fk([rider.mat(np.array(x) / np.linalg.norm(x)) for x in q], np.array(t)), body.fk([rider.mat(x) for x in frames[i][0]], frames[i][1])
            mm = max(mm, 1000 * np.abs(np.array(a[1]) - np.array(b[1])).max())
            deg = max(deg, max(math.degrees(2 * math.asin(min(1.0, np.linalg.norm(x - y) / math.sqrt(8)))) for x, y in zip(a[0], b[0])))
        if deg < .1 and mm < .5:
            break
    first, last = body.fk([rider.mat(x) for x in frames[0][0]], frames[0][1]), body.fk([rider.mat(x) for x in frames[-1][0]], frames[-1][1])
    seam = 1000 * np.abs(np.array(first[1]) - np.array(last[1])).max()
    if name not in rider.mount.CLIPS and not once:               # those begin or end on the ground
        assert seam < .01, f"{name}: the loop does not close ({seam:.3f} mm)"
    if name not in rider.mount.CLIPS and name not in rider.bareback.CLIPS and name not in rider.feeding.CLIPS:      # and on a bare back there is no stirrup, and the fists hold a mane that moves
        assert rep["toe"] < .002, f"{name}: a foot leaves the stirrup by {rep['toe'] * 1000:.0f} mm"
        assert rep["hand"] < OFF_PLACE.get(name, .015), f"{name}: a hand is {rep['hand'] * 1000:.0f} mm off its place"
    assert deg < .1 and mm < .5, f"{name}: the file is {deg:.3f} degrees / {mm:.2f} mm off"
    Path(out).mkdir(parents=True, exist_ok=True)
    (Path(out) / f"clip_rider_{name}.bin").write_bytes(data)
    return dict(name=name, guid=guid(name, animal), frames=len(frames) - 1, seconds=round((len(frames) - 1) / FPS, 4), bytes=len(data), errorDegrees=round(deg, 3), errorMm=round(mm, 2),
                footOffStirrupMm=round(rep["toe"] * 1000, 1), handOffPlaceMm=round(rep["hand"] * 1000, 1), longestLeg=round(rep["leg"], 3))


def packed():
    """The clips the mod plays. The others are drafts, or were made for a film."""
    return [n for n in rider.CLIPS if n not in ("bare_sit", "bare_walk")]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=str(WHOLE))
    ap.add_argument("--names")
    ap.add_argument("--animal", default="horse")
    ap.add_argument("--workers", type=int, default=3)
    ap.add_argument("--pack", type=Path)
    a = ap.parse_args()
    from kit import animal
    animal.use(a.pack)
    game = os.environ.get("KILN_GAME_DIR") or sys.exit("Set KILN_GAME_DIR to the game's or the server's folder (it is only read).")
    if a.animal != "horse" and a.out == str(WHOLE):
        sys.exit("--out: the poses in art/poses are the horse's.")
    names = a.names.split(",") if a.names else sorts(a.animal)
    default, parents, key = skeleton(game)
    with ProcessPoolExecutor(a.workers, initializer=animal.use, initargs=(a.pack,)) as ex:
        jobs, bad = [(n, ex.submit(one, (n, a.out, default, parents, key, a.animal))) for n in names], []
        for n, j in jobs:                                         # one that fails doesn't keep the others
            try:
                print(json.dumps(j.result()), flush=True)
            except Exception as e:  # noqa: BLE001
                bad.append(n)
                print(f"{n} FAILED: {type(e).__name__}: {e}", flush=True)
    if bad:
        sys.exit("not made: " + ",".join(bad))


if __name__ == "__main__":
    main()
