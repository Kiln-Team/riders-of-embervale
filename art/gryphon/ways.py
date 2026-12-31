# SPDX-License-Identifier: MIT
"""The body of the gryphon's gaits, told by what one sees: how high hips and shoulders are, how round the back is, where the head is carried and where it looks. The leopard's tool works out the
settings and writes them into the gryphon's description (art/leopard/shape.py says how a line is read).

  python3 art/gryphon/ways.py [gallop ...]            work out and write (all, without a name)
  python3 art/gryphon/ways.py gallop --look           print what stands there now

It goes like a lion that knows it is a king: the hips swing, the back gives, but breast and head are up where the leopard's creep along; and the head has the eagle's habit of standing still in the
air while the body moves on under it, then coming after.

Gallop and canter were eased by hand in the description afterwards (neck, head and chest: half the swing, the chest going with the neck, so that breast and neck stay one line):
whoever runs this for them again has to do that again."""
import importlib.util
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "art"), str(ROOT / "art/leopard")]
spec = importlib.util.spec_from_file_location("leopard_shape", ROOT / "art/leopard/shape.py")
shape = importlib.util.module_from_spec(spec)
spec.loader.exec_module(shape)
spec = importlib.util.spec_from_file_location("gryphon_setting", ROOT / "art/gryphon/setting.py")
setting = importlib.util.module_from_spec(spec)
spec.loader.exec_module(setting)
from kit import animal, body  # noqa: E402

WAYS = {
    # the hind paw lands at 0, the talon of its side at .2: hips swing wide, shoulders roll, the head nods once for every talon
    "walk": dict(hip=[1.335, [.014, .10, 2]], shoulder=[1.262, [.014, .36, 2]], loin=[7, [3, .05, 2]], chest=[-2, [2, .30, 2]], head=[2.25, [.012, .30, 2]], look=[-3, [1.5, .40, 2]],
                 also=dict(loin_yaw=[[-15.5, .03]], loin_roll=[[10.5, .31]], chest_yaw=[[10.5, .17]], chest_roll=[[-7, .45]], x=[[.030, .33]], z=[[.012, .1, 2]], tail=[-6, [3, .3, 2]], tail_curl=[-24, [16, .30], [8, .80, 2]], tail_yaw=[[31, .35]])),
    # a proud, springing trot: diagonal legs, a moment in the air after each
    "trot": dict(hip=[1.325, [.042, .30, 2]], shoulder=[1.262, [.044, .27, 2]], loin=[7, [5, .05, 2]], chest=[-2, [3, .30, 2]], head=[2.23, [.022, .30, 2]], look=[-2, [1.5, .45, 2]],
                 also=dict(loin_yaw=[[-10, .05]], loin_roll=[[8, .30]], chest_yaw=[[8.5, .55]], chest_roll=[[-6, .70]], x=[[.014, .3]], tail=[8, [5, .15, 2]], tail_curl=[-20, [16, .30, 2]], tail_yaw=[[20, .35]])),
    # hind, hind, talon, talon: the back opens and closes, not as far as the leopard's
    "canter": dict(hip={0: 1.235, .1: 1.225, .2: 1.27, .3: 1.35, .4: 1.43, .5: 1.475, .6: 1.485, .7: 1.44, .8: 1.355, .9: 1.27}, shoulder={0: 1.27, .1: 1.36, .2: 1.415, .3: 1.415, .4: 1.36, .5: 1.27, .6: 1.19, .7: 1.15, .8: 1.155, .9: 1.195},
                   loin={0: 34, .1: 22, .2: 6, .3: -6, .4: -11, .5: -9, .6: 1, .7: 16, .8: 30, .9: 37}, chest={0: -8, .1: -4, .2: 0, .3: 4, .4: 6, .5: 5, .6: 1, .7: -4, .8: -8, .9: -9}, head=[2.12, [.040, .32]], look=[-2, [2, .45]],
                   also=dict(loin_yaw=[[-7, .08]], loin_roll=[[6.5, .3]], chest_yaw=[[6, .55]], chest_roll=[[-5.5, .7]], tail=[18, [10, .08]], tail_curl=[-8, [46, .35]], tail_yaw=[[10, .4]])),
    # the great bound: neck stretched ahead, hind paws reach past the talons
    "gallop": dict(hip={0: 1.17, .1: 1.15, .2: 1.20, .3: 1.32, .4: 1.44, .5: 1.525, .6: 1.55, .7: 1.50, .8: 1.38, .9: 1.255}, shoulder={0: 1.29, .1: 1.40, .2: 1.475, .3: 1.485, .4: 1.42, .5: 1.31, .6: 1.18, .7: 1.10, .8: 1.10, .9: 1.17},
                   loin={0: 55, .1: 34, .2: 8, .3: -11, .4: -20, .5: -19, .6: -6, .7: 22, .8: 50, .9: 62}, chest={0: -10, .1: -5, .2: 1, .3: 7, .4: 10, .5: 9, .6: 5, .7: -1, .8: -8, .9: -11}, head=[1.96, [.070, .32]], look=[-1, [2.5, .45]],
                   also=dict(loin_yaw=[[-6, .1]], chest_yaw=[[5, .55]], loin_roll=[[5.5, .2]], chest_roll=[[-6, .7]], tail=[26, [12, .02]], tail_curl=[-6, [58, .30]], tail_yaw=[[9, .4]])),
}


def rig():
    animal.use(ROOT / "packs/heights")
    a = animal.load("gryphon")
    return body.Rig(str(ROOT / "packs/heights" / a["model"]["file"]), a)


def main():
    names = [a for a in sys.argv[1:] if a in WAYS] or list(WAYS)
    r = rig()
    if "--look" in sys.argv:
        for n in names:
            print(n)
            shape.look(r, n)
        return
    out = {}
    for n in names:
        out[f"gaits.{n}.body"] = shape.carried(r, WAYS[n])
        out[f"gaits.{n}.drop"] = out[f"gaits.{n}.bounce"] = 0.0
        out[f"gaits.{n}.shape"] = None
    setting.change(out)


if __name__ == "__main__":
    main()
