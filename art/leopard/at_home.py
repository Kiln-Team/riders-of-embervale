# SPDX-License-Identifier: MIT
"""The snow leopard at home: she turns the straw over with her nose, lies down with her hind legs to one side, looks about, yawns, curls up with her chin on her paw and her tail round herself, and drinks.

  python3 art/leopard/at_home.py [OUT.glb]        writes models/mounts/leopard/leopard-care-clips.glb and leopard-care.footfalls.json; the finished files stay as they are"""
import importlib.util
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE.parent), str(HERE)]
_q = importlib.util.spec_from_file_location("leopard_tame", HERE / "tame.py")
L = importlib.util.module_from_spec(_q)
_q.loader.exec_module(L)
import biscuits  # noqa: E402
from kit import home, make  # noqa: E402
from kit.clip import flick  # noqa: E402

C, ROOT = L.C, HERE.parents[1]
high = lambda d: tuple(round(x + d, 3) for x in L.FLAT)
REST = dict(hip=.45, shoulder=.46, loin=7, chest=4, head=1.16, look=-2), dict(loin_roll=22, loin_yaw=8)
SLEEP = dict(hip=.485, shoulder=.45, loin=26, chest=-4, head=.55, look=-6), dict(loin_roll=48, loin_yaw=42, chest_yaw=38, chest_roll=-14, neck_yaw=48, head_yaw=16, head_roll=12)
LOW = dict(hip=.66, shoulder=.56, loin=26, chest=-4, head=1.02, look=-8, z=-.04)
WAYS = dict(rest=dict(lf=[[.22, -.6, -.75], [-.10, -.05, 1], [-.05, 0, 1], [0, 0, 1]], rf=[[-.25, -.5, -.8], [.12, -.05, 1], [.25, 0, 1], [.2, 0, 1]], lh=[[.7, -.25, .7], [.3, -.35, -.85], [.5, -.10, .85], [.35, 0, 1]], rh=[[-.1, -.25, .95], [.45, -.12, -.8], [.5, 0, .85], [.4, 0, 1]]),
            sleep=dict(lf=[[.35, -.5, -.8], [.55, -.05, .85], [.9, 0, .45], [1, 0, .1]], rf=[[-.05, -.5, -.85], [.30, -.05, .95], [.6, 0, .8], [.9, 0, .45]], lh=[[.75, -.05, .65], [.1, -.4, -.9], [.5, 0, .88], [.5, 0, .88]], rh=[[.25, -.25, .95], [.55, -.05, -.8], [.85, 0, .5], [.9, 0, .4]]))
TAIL = dict(stand=L.HANGS, rest=((20, 45, 70, 92, 110, 126, 140, 152, 164, 176, 188, 200), high(.06)), sleep=((25, 60, 95, 122, 142, 158, 172, 186, 200, 216, 234, 252), high(.07)))
PAWS = dict(lf=(.02, .44), rf=(-.01, .37), lh=(.10, .30), rh=(.10, .40))
MOUTH = L.LIPS + [0, -.03, -.01]


def solve(rig, row):
    return {k: v[0][1] for k, v in C.trunk(rig, [(0, row)]).items()}


def tip(pose, T):
    """The end of the tail has a mind of its own; asleep it twitches once."""
    beats = ((1.0, .55, 1), (2.9, .8, -1), (3.6, .5, 1), (6.4, .75, -1), (8.5, .45, 1)) if pose == "rest" else ((8.3, .30, 1),)
    return lambda t: L.tip(t, beats, *TAIL[pose])[0], lambda t: L.tip(t, beats, *TAIL[pose])[1]


class Cat(home.Paws):
    solve = lambda self, row: solve(self.rig, row)
    shut = staticmethod(L.shut)

    def hangs(self, rig, frames, sway, much=lambda t: 1.0):
        """The tail as it hangs when she stands, clear of the ground however low the rump is. sway(t, n): how far its nth bone points to the left besides, degrees."""
        heads, highs = TAIL["stand"]
        return L.lies(rig, frames, lambda t: [a + sway(t, n) for n, a in enumerate(heads)], lambda t: highs, much)

    def clips(self):
        return super().clips() | dict(bed_spin=lambda: biscuits.spins(self), bed_knead=lambda: biscuits.kneads(self), bed_knead_down=lambda: biscuits.goes_down(self), bed_knead_low=lambda: biscuits.kneads_lying(self))


def house(rig, skin, was):
    s = lambda q: solve(rig, q)
    stand = s(C.stood(rig))
    stand |= dict(tail_yaw=17 * math.sin(.6), tail=rig.animal["stand"]["body"]["tail"] - 3 * math.sin(1), x=.012, roll=.31, loin_roll=1.26, loin_yaw=-1.44, chest_roll=-.62, chest_yaw=1.02)             # as idle begins
    out = dict(hip=1.24, shoulder=.98, loin=14, chest=0, look=-42)
    drinks, ahead = {}, {}
    for n, row, y in (("drink", out, .672), ("eat_trough", out, .70), ("drink_low", dict(hip=1.12, shoulder=.70, loin=20, chest=2, look=-38), .035)):
        drinks[n], ahead[n] = home.lips(rig, row, MOUTH, y)
        drinks[n] |= {k: stand[k] for k in ("tail_yaw", "tail")}
    h = Cat(rig, skin, stand, s(LOW), s(REST[0]) | REST[1], s(SLEEP[0]) | SLEEP[1], WAYS, TAIL, rig.animal["stand"]["feet"], PAWS, lambda tail, lids: L.after(tail=tail, lids=lids), drinks,
                  dict(drink_low=dict(lf=.10, rf=-.06)), tip, was)
    h.ahead = ahead
    return h


def one(a):
    model, name, was = a
    rig = make.rig_of("leopard")
    c = house(rig, home.skins(model, rig), was).clips()[name]()
    c.name, c.gait = name, None
    return c


def build(model, names=None, jobs=5):
    from concurrent.futures import ProcessPoolExecutor
    rig = make.rig_of("leopard")
    was = C.stands(rig).frames[0]
    h = house(rig, home.skins(model, rig), was)
    names = names or list(h.clips())
    with ProcessPoolExecutor(jobs) as ex:
        return rig, h, dict(zip(names, ex.map(one, [(model, n, was) for n in names])))


if __name__ == "__main__":
    to = ROOT / "models/mounts/leopard"
    model = sys.argv[1] if len(sys.argv) > 1 else str(to / "leopard_bare.glb")
    rig, h, built = build(model)
    print("the mouth is ahead of the origin:", {k: round(v, 3) for k, v in h.ahead.items()})
    home.write("leopard", rig, built, to / "leopard-care-clips.glb", "art/leopard/at_home.py")
