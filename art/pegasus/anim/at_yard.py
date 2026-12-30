# SPDX-License-Identifier: MIT
"""The pegasus in the yard: the horse's clips of art/anim/yard.py joint for joint, without the roll, and its wings: closed with others beside it, a hand's breadth open as it hops, let go and rustled into place as it shakes.

python3 art/pegasus/anim/at_yard.py HORSE PEGASUS OUT.glb [clip,clip]: as at_home.py, then art/anim/armour_joints.py and eyes_shut.py."""
import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE), str(HERE.parent), str(HERE.parents[1] / "anim")]
import at_home as H
import wing

D, CLOSED, pair = dict, H.CLOSED, H.pair
NAMES = ("greet", "groom_in", "groom", "groom_out", "play", "shake")
LOOSE = D(fold=.955, raise_=4., sweep=-2., twist=2., fore_up=1., thumb=3.)
H.OPEN.update(
    play=pair((0, CLOSED), (.40, D(fold=.97, raise_=1.)), (.95, D(fold=.74, raise_=16., sweep=-6., twist=6., fore_up=3., thumb=8.)), (1.36, D(fold=.88, raise_=5., sweep=-2., thumb=3.)), (1.72, D(fold=.78, raise_=13., sweep=-5., twist=5., thumb=6.)), (2.2, D(fold=.92, raise_=3., sweep=-1.)), (2.9, CLOSED), (3.6, CLOSED)),
    shake=pair((0, CLOSED), (.55, CLOSED), (.95, D(LOOSE, fold=.93, raise_=6.)), (1.45, D(LOOSE, fold=.925, raise_=5.)), (1.95, LOOSE), (2.45, CLOSED), (2.8, CLOSED)))
H.SHRUGS.update(greet=((1.62, 0, .45), (3.25, 1, .5), (3.38, -1, .6)), groom=((4.45, -1, .5), (4.62, 1, .35)), groom_in=((.35, -1, .4),), groom_out=((1.05, 0, .55),), play=((2.75, 1, .8), (2.95, -1, .9)),
                shake=((.75, 1, .45), (.80, -1, .5), (1.12, 1, .5), (1.20, -1, .45), (1.52, 1, .4), (1.60, -1, .4), (2.12, 1, .55), (2.27, -1, .5)))
H.BREATH.update(greet=(2.2, .8), groom=(4., .8))


def build(horse, rig, names=None, workers=6):
    import yard as Y
    J = [n for n in rig.names if n not in set(wing.JOINTS)]
    return {n: H.winged(n, c, J) for n, c in Y.build(horse, names or NAMES, workers).items()}, Y


def main():
    horse, pegasus, out = sys.argv[1:4]
    import rig as R
    from kit.writer import footfalls
    from write_clips import horse as files
    rig = R.Rig(pegasus)
    k = rig.animal["skeleton"]
    rig.animal = {**rig.animal, "skeleton": {**k, "legs": [{a: b for a, b in q.items() if a != "sole"} for q in k["legs"]]}}          # this one has no soles
    built, Y = build(horse, rig, tuple(sys.argv[4].split(",")) if len(sys.argv) > 4 else None)
    files.write(pegasus, out, built, rig)
    files.check(out, built, rig)
    Path(out).with_name("pegasus-yard.footfalls.json").write_text(json.dumps(footfalls(built, R.Rig(horse), Y.COMMENT.replace("art/anim/yard.py", "art/pegasus/anim/at_yard.py")), indent=1) + "\n", encoding="utf-8")
    print(len(built), "clips,", round(Path(out).stat().st_size / 1e6, 1), "MB")


if __name__ == "__main__":
    main()
