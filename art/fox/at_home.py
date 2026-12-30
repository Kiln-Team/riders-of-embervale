# SPDX-License-Identifier: MIT
"""The fox at home: it treads itself a place, lies down with its brush beside it, listens with one ear after the other, and sleeps rolled up into a ball, its nose in its tail.

  python3 art/fox/at_home.py [BARE.glb]        writes models/mounts/fox/fox-care-clips.glb and fox-care.footfalls.json; the finished files stay as they are"""
import importlib.util
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE.parent), str(HERE.parent / "leopard")]


def of(name, path):
    q = importlib.util.spec_from_file_location(name, path)
    m = importlib.util.module_from_spec(q)
    q.loader.exec_module(m)
    return m


F, L = of("fox_tame", HERE / "tame.py"), of("leopard_tame", HERE.parent / "leopard/tame.py")
from kit import clips, home, make, standing  # noqa: E402

ROOT = HERE.parents[1]
REST = dict(hip=.56, shoulder=.64, loin=6, chest=3, head=1.55, look=-2), dict(loin_roll=16, loin_yaw=10)
SLEEP = dict(hip=.60, shoulder=.62, loin=40, chest=-8, head=.60, look=-30), dict(loin_roll=40, loin_yaw=66, chest_yaw=60, chest_roll=-20, neck_yaw=76, head_yaw=38, head_roll=-4)
LOW = dict(hip=.86, shoulder=.84, loin=16, chest=-2, head=1.42, look=-8)
WAYS = dict(rest=dict(lf=[[.18, -.6, -.75], [-.08, -.05, 1], [-.05, 0, 1], [0, 0, 1]], rf=[[-.2, -.5, -.8], [.10, -.05, 1], [.2, 0, 1], [.15, 0, 1]], lh=[[.6, -.15, .75], [.25, -.35, -.85], [.45, -.08, .85], [.35, 0, 1]], rh=[[-.15, -.2, .95], [.40, -.12, -.8], [.45, 0, .85], [.4, 0, 1]]),
            sleep=dict(lf=[[.35, -.4, -.85], [.75, -.05, .65], [1, 0, -.1], [1, 0, -.3]], rf=[[.0, -.5, -.85], [.45, -.05, .9], [.9, 0, .4], [1, 0, .1]], lh=[[.75, -.1, .65], [.0, -.35, -.9], [.55, 0, .85], [.5, 0, .88]], rh=[[.25, -.25, .95], [.45, -.05, -.85], [.8, 0, .6], [.8, 0, .5]]))
# the brush is as thick as the fox: its bones lie high, and its hair gives way in the straw. Asleep it lies over the whole face: the fox has no lids, its eyeballs hang on the head
TAIL = dict(stand=((0,) * 12, (.40,) * 12), rest=((10, 30, 55, 78, 98, 114, 128, 140, 152, 164, 176, 186), (.40, .40, .40, .40, .40, .39, .38, .36, .35, .34, .33, .32)),
            sleep=((28, 72, 97, 101, 103, 104, 105, 107, 114, 128, 146, 165), (.46, .46, .46, .47, .49, .52, .58, .65, .73, .785, .795, .775)))
PAWS = dict(lf=(.02, .50), rf=(.0, .42), lh=(.08, .30), rh=(.08, .38))


def solve(rig, row):
    return {k: v[0][1] for k, v in F.trunk(rig, [(0, row)]).items()}


def tip(pose, T):
    beats = ((1.6, .45, 1), (4.3, .5, -1), (8.1, .4, 1)) if pose == "rest" else ((8.3, .25, 1),)
    return lambda t: L.tip(t, beats, *TAIL[pose])[0], lambda t: L.tip(t, beats, *TAIL[pose])[1]


def house(rig, skin, was):
    s = lambda q: solve(rig, q)
    b = rig.Trunk()
    standing.alive(rig, 8.0)(0.0, b)
    stand = {f: getattr(b, f) for f in b.FIELDS if getattr(b, f) and not f.startswith(("ear", "breath"))}                          # as idle begins
    drinks, ahead = {}, {}
    for n, row, y in (("drink", dict(hip=1.42, shoulder=1.16, loin=8, look=-42), .672), ("eat_trough", dict(hip=1.42, shoulder=1.18, loin=8, look=-42), .70), ("drink_low", dict(hip=1.32, shoulder=.86, loin=14, look=-40), .035)):
        drinks[n], ahead[n] = home.lips(rig, row, F.MOUTH, y)
        drinks[n] |= {k: v for k, v in stand.items() if k.startswith("tail")}
    h = home.Paws(rig, skin, stand, s(LOW), s(REST[0]) | REST[1], s(SLEEP[0]) | SLEEP[1], WAYS, TAIL, rig.animal["stand"]["feet"], PAWS, lambda tail, lids: L.after(tail=tail), drinks,
                  dict(drink_low=dict(lf=.10, rf=-.08)), tip, was, look=1.15, laps=3.4)
    h.ahead = ahead
    return h


def one(a):
    model, name, was = a
    rig = make.rig_of("fox")
    c = house(rig, home.skins(model, rig), was).clips()[name]()
    c.name, c.gait = name, None
    return c


def build(model, names=None, jobs=5):
    from concurrent.futures import ProcessPoolExecutor
    rig = make.rig_of("fox")
    was = clips.of(rig)["idle"]().frames[0]
    h = house(rig, home.skins(model, rig), was)
    names = names or list(h.clips())
    with ProcessPoolExecutor(jobs) as ex:
        return rig, h, dict(zip(names, ex.map(one, [(model, n, was) for n in names])))


if __name__ == "__main__":
    to = ROOT / "models/mounts/fox"
    rig, h, built = build(sys.argv[1] if len(sys.argv) > 1 else str(to / "fox_bare.glb"))
    print("the mouth is ahead of the origin:", {k: round(v, 3) for k, v in h.ahead.items()})
    home.write("fox", rig, built, to / "fox-care-clips.glb", "art/fox/at_home.py")
