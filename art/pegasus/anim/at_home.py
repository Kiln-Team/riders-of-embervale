# SPDX-License-Identifier: MIT
"""The pegasus at home: the horse's clips of art/anim/resting.py joint for joint, and what its wings do meanwhile. They sink with it: laid over its sides as it rests, slack with the wrists in the straw as
it sleeps. Before it rolls onto its side it takes the wing out from under itself and lays it behind its back; the other one slides over its belly.

python3 art/pegasus/anim/at_home.py HORSE PEGASUS OUT.glb [clip,clip]: both animals without the joints of the armours (copies after art/anim/armour_joints.py --off). Then art/anim/armour_joints.py OUT.glb."""
import json
import math
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE), str(HERE.parent), str(HERE.parents[1] / "anim")]
import ground
import unbroken
import wing

D, TAU, FPS = dict, 2 * math.pi, 60
bump, smooth = unbroken.R.bump, unbroken.R.smooth
CLOSED = ground.CLOSED
BALANCE = D(fold=.84, raise_=14., sweep=-5., twist=5., fore_up=2., thumb=6.)            # held out as the weight goes over, no wider than a stall has room for
SLACK = D(fold=.99, raise_=-7., sweep=1.5, trail=-2.)                                   # asleep on its feet
REST = (D(fold=.98, raise_=-10., sweep=5., fore_up=-4., trail=-1.5), D(fold=.97, raise_=-17., sweep=4., twist=-2., fore_up=-4., trail=-3.))
SLEEP = (D(fold=.93, raise_=-31., sweep=1., twist=-3., fore_up=-4., trail=-2., elbow=-6.), D(fold=.94, raise_=-33., sweep=.5, twist=-4., fore_up=-1., hand_up=-1., trail=-2., elbow=-8.))
FLAT = (D(fold=.89, raise_=-55., sweep=3., fore_up=-1., hand_up=2., trail=-1., elbow=-12.), D(fold=1., raise_=69., sweep=-3.7, twist=-9.5, fore_up=4., hand_up=-5.8, trail=3.4, elbow=14.4))
OUT = D(fold=.97, raise_=48., sweep=-6., twist=2., fore_up=5.)                           # taken up from under itself
pair = lambda *rows: tuple({t: (c[s] if isinstance(c, tuple) else c) for t, c in rows} for s in (0, 1))
OPEN = D(
    bed_down=pair((0, CLOSED), (.8, CLOSED), (1.7, D(BALANCE, fold=.90, raise_=8.)), (2.5, BALANCE), (3.5, D(BALANCE, fold=.80, raise_=17.)), (4.5, D(fold=.93, raise_=-3., sweep=2., trail=-1.)), (5.6, REST)),
    bed_rest=pair((0, REST), (10., REST)), bed_sleep=pair((0, SLEEP), (12., SLEEP)), bed_drop=pair((0, REST), (.7, REST), (3.2, SLEEP), (3.6, SLEEP)), bed_wake=pair((0, SLEEP), (.25, SLEEP), (1.1, D(fold=.92, raise_=-6., sweep=1.)), (2.2, REST)),
    bed_flat_in=({0: SLEEP[0], .5: SLEEP[0], 1.5: D(fold=.88, raise_=-20., sweep=0.), 2.6: D(FLAT[0], raise_=-46.), 3.4: FLAT[0]}, {0: SLEEP[1], .15: SLEEP[1], .80: D(OUT, raise_=62.), 1.25: D(OUT, raise_=92.), 1.9: D(FLAT[1], raise_=95.), 2.9: FLAT[1], 3.4: FLAT[1]}),
    bed_flat=pair((0, FLAT), (12., FLAT)),
    bed_flat_out=({0: FLAT[0], .3: FLAT[0], 1.2: D(fold=.84, raise_=-18., sweep=-2.), 2.0: D(fold=.92, raise_=-4., sweep=1.), 2.8: REST[0]}, {0: FLAT[1], .7: D(FLAT[1], raise_=80.), 1.3: D(OUT, raise_=70.), 1.8: D(OUT, raise_=36.), 2.3: D(fold=.93, raise_=2., sweep=0.), 2.8: REST[1]}),
    bed_up=pair((0, REST), (.5, REST), (1.2, D(BALANCE, fold=.90, raise_=8.)), (1.9, D(BALANCE, fold=.76, raise_=22.)), (2.6, BALANCE), (3.3, D(fold=.92, raise_=4., sweep=-1.)), (4., CLOSED)),
    bed_up_quick=pair((0, REST), (.2, REST), (.65, D(BALANCE, fold=.86, raise_=12.)), (1.1, D(BALANCE, fold=.73, raise_=25., bend=3.)), (1.6, BALANCE), (2.1, D(fold=.93, raise_=3.)), (2.45, CLOSED)),
    nap_in=pair((0, CLOSED), (.6, CLOSED), (2.6, SLACK)), nap=pair((0, SLACK), (12., SLACK)), nap_out=pair((0, SLACK), (.3, SLACK), (1.0, D(fold=.92, raise_=5., sweep=-2.)), (2., CLOSED)))
SHRUGS = D(bed_rest=((3.10, 1, .8), (3.32, -1, .9), (7.9, -1, .35)), bed_sleep=((8.35, -1, .30),), bed_flat=((5.1, 1, .35),), nap=((7.2, 1, .45), (7.4, -1, .35)), bed_down=((4.35, 0, .5),), bed_up=((3.25, 0, .4),), drink=((7.15, 0, .5),), eat_trough=((7.6, 1, .45), (7.75, -1, .5)))
BREATH = D(bed_rest=(5., 1.), bed_sleep=(6., 1.2), bed_flat=(6., .8), nap=(6., .9), drink=(4.5, .5), drink_low=(4.5, .5), eat_trough=(5., .5))      # each as often in the clip as the horse breathes


def layer(name, M, J, loop):
    """Controls of the left and the right wing for every frame."""
    T = (len(M) - 1) / FPS; B = M[:, J.index("spine_006")]; pulls = ground.shaken(B, loop); rows = OPEN.get(name) or pair((0, CLOSED), (T, CLOSED)); out = []
    for i, s in enumerate((1, -1)):
        x, side = ground.hang(pulls[i][0], loop), ground.hang(pulls[i][1], loop, 1.9); ctl = []
        for f in range(len(M)):
            t = f / FPS; w = smooth(t, 0, .35) * (1 - smooth(t, T - .35, T)); c = D(raise_=0., sweep=0., twist=0., fore_up=0., hand_up=0., trail=0., bend=0., thumb=0.) | ground.smooth(rows[i], t); more = lambda q, k: unbroken.fly.add(c, **{n: v * k for n, v in q.items()}); lies = name == "bed_flat" and s < 0      # that wing lies on the ground
            if name in BREATH:
                P, k = BREATH[name]; more(D(raise_=1.1, sweep=-.5, trail=.6), (.25 if lies else 1.) * k * math.sin(TAU * t / P))
            for at, which, k in SHRUGS.get(name, ()):
                if which in (0, s):
                    at += .05 if which == 0 and s < 0 else 0.; more(unbroken.LIFT, k * (bump(t, at, at + .20, at + .30, at + .74) - .16 * bump(t, at + .62, at + .80, at + .86, at + 1.15))); more(D(twist=1.5, trail=1.2, hand_up=1.2), k * bump(t, at + .16, at + .30, at + .50, at + .90) * math.sin(TAU * 7.5 * t + s))
            shut = min(max(c["fold"], 0.), 1.); q = w * math.tanh(x[f] / 1.6) * 1.6; c["fold"] = shut - .015 * abs(math.tanh(x[f])) * w; c["raise_"] -= (1.6 * shut + 3.4 * (1 - shut)) * q; c["sweep"] -= 1.5 * w * math.tanh(side[f]); c["bend"] += w * float(np.clip(x[f], -2.5, 2.5)) * (3. * (1 - shut) + .8 * shut); ctl.append(c)
        out.append(ctl)
    return out


def winged(name, clip, J):
    """The horse's clip with wings: [frame, joint, 4, 4]."""
    M = np.array([[f[j] for j in J] for f in clip.frames]); L, r = layer(name, M, J, clip.loop); unbroken.LIES.update({n + e: .8 for n in ("drink", "drink_low", "eat_trough") for e in ("_in", "", "_out")}); W = []
    for i, m in enumerate(M):
        w = wing.pose(L[i], r[i]); a, b = unbroken.base(name, m, J, L[i]), unbroken.base(name, m, J, r[i]); W.append([(b if j in unbroken.RIGHT else a) @ w[j] for j in wing.JOINTS])
    clip.frames = [dict(zip([*J, *wing.JOINTS], q)) for q in np.concatenate([M, np.array(W)], 1)]; return clip


def build(horse, rig, names=None, workers=6):
    import resting as S
    J = [n for n in rig.names if n not in set(wing.JOINTS)]; built = S.build(horse, names or S.NAMES, workers); return {n: winged(n, c, J) for n, c in built.items()}, S


def main():
    horse, pegasus, out = sys.argv[1:4]
    import rig as R
    from kit.writer import footfalls
    from write_clips import horse as files
    rig = R.Rig(pegasus); k = rig.animal["skeleton"]; rig.animal = {**rig.animal, "skeleton": {**k, "legs": [{a: b for a, b in q.items() if a != "sole"} for q in k["legs"]]}}          # this one has no soles
    built, S = build(horse, rig, tuple(sys.argv[4].split(",")) if len(sys.argv) > 4 else None)
    files.write(pegasus, out, built, rig); files.check(out, built, rig); own = R.Rig(horse)
    Path(out).with_name("pegasus-care.footfalls.json").write_text(json.dumps(footfalls(built, own, S.COMMENT.replace("art/anim/resting.py", "art/pegasus/anim/at_home.py")), indent=1) + "\n", encoding="utf-8"); print(len(built), "clips,", round(Path(out).stat().st_size / 1e6, 1), "MB")


if __name__ == "__main__":
    main()
