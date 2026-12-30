# SPDX-License-Identifier: MIT
"""The snow leopard by day in the yard: she rubs her cheek along another one's, swats at it in play, rolls onto her back like a house cat, and stretches from the fore paws to the hind ones.

  python3 art/leopard/leopard_yard.py [BARE.glb]        writes models/mounts/leopard/leopard-yard-clips.glb and leopard-yard.footfalls.json"""
import importlib.util
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE.parent)]
_q = importlib.util.spec_from_file_location("leopard_home", HERE / "at_home.py")
A = importlib.util.module_from_spec(_q)
_q.loader.exec_module(A)
from kit import home, make, yards  # noqa: E402
from kit.act import Curve  # noqa: E402
from kit.space import bump, smooth  # noqa: E402
from kit.yards import FORE, HIND, TAU, mixed, through  # noqa: E402

ROOT = HERE.parents[1]
NOSE, CHEEK = (-.07, 1.40, 2.00), (-.20, 1.52, 1.72)
MEETS = 2.14
# on her back, in the room: her left is to the right then; the fore paws hang from bent wrists, the hind legs fall open
BACK = dict(lf=[[-.35, .62, -.55], [-.10, .85, .45], [.05, .30, -.85], [.05, -.05, -1]], rf=[[.35, .66, -.50], [.05, .80, .55], [-.05, .45, -.80], [-.05, .10, -1]],
            lh=[[-.55, .55, .60], [-.25, .55, -.75], [-.15, .80, .45], [-.1, .60, .75]], rh=[[.50, .60, .62], [.30, .65, -.70], [.10, .85, .35], [.1, .70, .65]])
SIDE = dict(lf=[[.62, .20, -.62], [.85, .05, .45], [.80, -.15, -.50], [.7, -.2, -.7]], rf=[[.60, -.10, -.70], [.90, -.10, .50], [.85, -.05, .20], [.9, 0, .2]],
            lh=[[.65, .22, .70], [.60, .0, -.75], [.75, -.12, .55], [.7, -.1, .7]], rh=[[.60, -.05, .75], [.65, -.12, -.70], [.80, -.02, .50], [.8, 0, .6]])


class Leopard(yards.Yard):
    def play_swat(self, T=3.7):
        """Sits back on her haunches, a paw comes up; two quick swats with the right, one with the left, claws in, ears flat out to the sides; then she stands as if nothing had been."""
        st, H, z = self.st, self.h.stood, self.h.feet
        h, s, k = H["hip"], H["shoulder"], H["head"]
        back = self.at(hip=h - .46, shoulder=s + .10, loin=28, chest=2, head=k + .18, look=-8, z=-.30)
        out = self.at(hip=h - .38, shoulder=s + .12, loin=20, chest=4, head=k + .16, look=-14, z=-.14)
        hits = (1.02, 1.50, 2.00)
        r, l = dict(x=.075, chest_yaw=10, chest_roll=4, neck_yaw=-8, roll=3), dict(x=-.075, chest_yaw=-10, chest_roll=-4, neck_yaw=8, roll=-3)      # the weight over the paw that stands
        table = through((0, st), (.10, st), (.34, mixed(st, back, .30)), (.72, back | mixed(r, {}, .3)), (.88, back | r), (hits[0], out | r | dict(chest_yaw=-4)), (1.24, back | r), (hits[1], out | r | dict(chest_yaw=-5)), (1.74, back), (1.86, back | l), (hits[2], out | l | dict(chest_yaw=5)), (2.24, back | mixed(l, {}, .5)),
                        (2.85, mixed(back, st, .6)), (3.40, st), (T, st), tail=[(0, st["tail"]), (.5, 22), (2.3, 20), (3.3, st["tail"]), (T, st["tail"])])
        feet = self.feet()
        self.step(feet, "lf", .06, .34, -.36, 0, .05)
        feet["rf"]["z"] += [(.40, z["rf"]), (.70, -.30)]
        self.step(feet, "rh", .10, .36, z["rh"] + .22, -.05)
        self.step(feet, "lh", .30, .58, z["lh"] + .30, .05)
        self.step(feet, "lh", 2.44, 2.74, z["lh"], 0)
        self.step(feet, "rh", 2.70, 3.00, z["rh"], 0)
        late = {}
        for q, a in (("lf", 2.86), ("rf", 3.10)):                                                 # and the fore paws go ahead again, once they stand
            late[q] = a
        up, reach, low = dict(fy=.66, fz=.42, curl=70), dict(fy=.92, fz=.86, curl=0), dict(fy=.48, fz=.72, curl=30)
        for q, a, b, blows in (("rf", .40, 1.72, hits[:2]), ("lf", 1.60, 2.40, hits[2:])):
            side = self.rig.legs[q].side
            rows = [(0, up), (a, up)]
            for w in blows:
                rows += [(w - .17, up | dict(fy=.86, fz=.52, curl=50)), (w - .03, reach), (w + .08, low), (w + .24, up)]
            for f in ("fy", "fz", "curl"):
                feet[q][f] = [(t, p[f]) for t, p in rows]
            feet[q]["fx"] = [(0, 0), *((t, v * side) for w in blows for t, v in ((w - .17, .10), (w + .02, -.10), (w + .10, -.20), (w + .26, 0)))]
            feet[q] |= {"free": [(0, 0), (a, 0), (a + .28, 1), (b, 1), (b + .28, 0), (T, 0)], "pitch": [*feet[q].get("pitch", [(0, 0)]), (a, 0), (a + .12, 26), (b + .1, 20), (b + .28, 0)]}
            self.step(feet, q, late[q], late[q] + .30, z[q], 0, .06)

        def live(t, b):
            w = bump(t, .4, .8, 2.2, 2.9)
            self.ears(b, 12 * w, 12 * w, 34 * w, 34 * w)
            b.tail_yaw += 20 * w * math.sin(TAU * t / .95)
            b.tail_curl += 18 * w * math.sin(TAU * t / .62)
            b.breath += .8 * math.sin(TAU * t / 1.5)
            b.jaw += 7 * bump(t, .85, 1.0, 2.05, 2.4)
            for a in hits:
                b.head += 4 * bump(t, a - .16, a - .03, a + .05, a + .25)
        return self.clip("play_swat", T, table, feet, live, lambda t: .35 * bump(t, .7, .9, 2.1, 2.5), soft=.02, steps=[("rh", .36, .2), ("lh", .58, .2), ("rf", 2.00, .35), ("lf", 2.68, .35), ("lh", 2.74, .2), ("rh", 3.00, .2), ("lf", 3.16, .2), ("rf", 3.40, .2)],
                         moments=[dict(kind="exhale", at=1.02, strength=.4), dict(kind="exhale", at=2.0, strength=.4)])

    def roll(self, T=9.6):
        """Lies down, falls onto her side, rolls onto her back with her paws in the air, wriggles there with her eyes shut, looks at you upside down, comes round again and gets up."""
        h, st = self.h, self.st
        low, rest = h.low, h.rest
        tl = {k: v for k, v in st.items() if k.startswith("tail")}
        flat = dict(rest) | dict(neck=rest["neck"] - 26, head=rest["head"] + 8, pitch=0.0, loin=8, chest=0, loin_roll=6, loin_yaw=6)
        side = flat | dict(roll=86, x=-.10, loin_roll=0, neck=-14, head=6, neck_yaw=0)
        belly = dict(y=flat["y"], pitch=0.0, z=flat.get("z", 0), roll=172, x=-.46, loin=20, chest=-8, neck=-34, head=6, loin_roll=0, loin_yaw=0)
        a, b_, c, d = 2.75, 3.55, 6.05, 6.75                                                      # on her side, on her back; leaves it, on her side again
        table = through((0, st), (.60, mixed(st, low, .28, neck=st["neck"] - 22)), (1.35, low), (2.05, mixed(low, rest, .85)), (a, side), (b_, belly), (4.20, belly | dict(loin_yaw=15, chest_yaw=-13, neck_yaw=-10)), (4.75, belly | dict(loin_yaw=-15, chest_yaw=13, neck_yaw=12, roll=178)),
                        (5.30, belly | dict(loin_yaw=9, chest_yaw=-8, neck_yaw=-16, head_yaw=-10, roll=168)), (c, belly), (d, side), (7.35, mixed(low, rest, .85)), (7.95, low), (8.75, mixed(low, st, .85)), (9.25, st), (T, st))
        feet = h.stands_in(dict(rh=(.30, .62), lh=(.60, .92), lf=(.84, 1.18), rf=(1.10, 1.42)), T)
        home_ = h.stands_in(dict(lf=(8.02, 8.36), rf=(8.32, 8.66), rh=(8.60, 8.92), lh=(8.86, 9.18)), T, True)
        for k in feet:
            for f in feet[k]:
                feet[k][f] += [q for q in home_[k][f] if q[0] > 5]
        go = dict(lf=(1.42, 2.05), rf=(1.55, 2.20), rh=(1.75, 2.45), lh=(1.95, 2.60))
        up = dict(rf=(7.30, 7.86), lf=(7.40, 7.98), lh=(7.25, 7.88), rh=(7.42, 8.05))
        limbs = {}
        for i, k in enumerate(("lf", "rf", "lh", "rh")):
            w, o = h.ways["rest"][k], .05 * i
            bent = [[x + .14 * (1 if j % 2 else -1), y, zz + .22 * (1 if j % 2 else -1)] for j, (x, y, zz) in enumerate(BACK[k])]
            rows = [(0, w), (2.10 + o, w), (a + o, SIDE[k]), (b_ + o * .8, BACK[k])]
            rows += [(3.75 + .55 * j + .13 * i, (bent if (j + i) % 2 else BACK[k])) for j in range(4)]                                   # they knead the air, each in its own time
            rows += [(c - .10 + o, BACK[k]), (d - .05 + o, SIDE[k]), (7.25 + o * .5, w)]
            limbs[k] = (Curve([(0, 0), (go[k][0], 0), (go[k][1], 1), (up[k][0], 1), (up[k][1], 0), (T, 0)]), rows)

        def live(t, b):
            on = bump(t, b_, 3.9, 5.7, c)
            b.breath += .9 * math.sin(TAU * t / 2.2)
            b.loin_roll += 6 * on * math.sin(TAU * t / 1.1)
            b.chest_roll += -5 * on * math.sin(TAU * t / 1.1 - .4)
            self.ears(b, 12 * on, 12 * on, 14 * on, 14 * on)
            b.head_roll += 14 * bump(t, 4.0, 4.4, 5.0, 5.5) - 10 * bump(t, 5.0, 5.4, 5.7, 6.1)
            b.jaw += 5 * bump(t, 4.0, 4.3, 5.0, 5.4)
        settled = lambda t: bump(t, 1.95, 2.45, 7.0, 7.45)
        head_, high = h.tails((.9, "stand"), (2.6, "rest"), (7.0, "rest"), (T - .3, "stand"))
        tail = head_, lambda t: [y + .07 * settled(t) for y in high(t)]
        lids = lambda t: max(.95 * bump(t, 3.5, 3.9, 5.0, 5.25), .9 * bump(t, 5.75, 5.95, 6.2, 6.5))
        return self.clip("roll", T, table, feet, live, lids, limbs=limbs, lifts=dict(rh=home.clear(*go["rh"], .10), lh=home.clear(*go["lh"], .08)), tail=tail, much=lambda t: bump(t, .05, .7, 8.0, T - .1), settled=settled, hangs=lambda t: max(1 - smooth(t, .05, .8), smooth(t, 8.2, T - .05)),
                         steps=[("rh", .62, .2), ("lh", .92, .2), ("lf", 1.18, .2), ("rf", 1.42, .2), ("lf", 8.36, .2), ("rf", 8.66, .2), ("rh", 8.92, .2), ("lh", 9.18, .2)],
                         moments=[dict(kind="bodyfall", at=2.5, strength=.3), dict(kind="exhale", at=2.7, strength=.5), dict(kind="exhale", at=4.6, strength=.4), dict(kind="exhale", at=7.6, strength=.4)])

    def clips(self):
        return dict(greet=lambda: self.greet(rubs=1.0, low=.02), play_swat=self.play_swat, roll=self.roll, stretch=lambda: self.stretch(deep=.57, out=.62, hind=.95, lifts=.32, yawns=29))


def yard(model):
    rig = make.rig_of("leopard")
    h = A.house(rig, home.skins(model, rig), A.C.stands(rig).frames[0])
    h.stood, h.puts = A.C.stood(rig), h.solve
    return rig, Leopard(h, model, NOSE, CHEEK, MEETS, 78, 34)


def one(a):
    c = yard(a[0])[1].clips()[a[1]]()
    c.name, c.gait = a[1], None
    return c


NAMES = "greet", "play_swat", "roll", "stretch"

if __name__ == "__main__":
    to = ROOT / "models/mounts/leopard"
    model = sys.argv[1] if len(sys.argv) > 1 else str(to / "leopard_bare.glb")
    home.write("leopard", make.rig_of("leopard"), yards.build(one, NAMES, model, "leopard"), to / "leopard-yard-clips.glb", "art/leopard/leopard_yard.py")
