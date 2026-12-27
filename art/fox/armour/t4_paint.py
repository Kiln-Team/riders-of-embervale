# SPDX-License-Identifier: MIT
"""The steel's pictures: python3 -m fox.armour.t4_paint OUT (from art/). The horse's own painter does the work (art/model/armours/t4_paint.py: the same steel, gold and leather); here are only the pieces the
horse doesn't have. The cloth of the wings is the horse's own picture."""
import os
import sys
from pathlib import Path

import numpy as np

ART = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ART / "model"), str(ART / "model/armours")]
import paintlib  # noqa: E402
import t4_paint as horse  # noqa: E402
from paintlib import noise, srgb, ss  # noqa: E402
from t4_paint import DARK, GOLD, fire, fish, mix  # noqa: E402

from .sheets import pack  # noqa: E402

PIECES = {"rope": (2048 / 1692.5, .050, "rope"), **{f"scale{k}": (.12, .14, "scale") for k in range(8)}, "mask": (.55, .27, "face"), "spade": (.36, .24, "spade"), "sword": (.56, .062, "sword"), "thorn": (.24, .06, "blade"),
          "bone": (.26, .10, "horn"), "guard": (.18, .05, "guard"), "pommel": (.05, .10, "guard"), **{f"grip_{c}": (.14, .08, "grip") for c in ("brown", "teal", "black")}, "gilt": (.20, .04, "gilt"), "wood": (.40, .12, "wood"),
          "back": (.22, .22, "inside")}
ATLAS = pack(PIECES)


def inside(name, U, V, w, h):
    """The back of the skin: hammered, dark."""
    return np.broadcast_to(DARK * .8, U.shape + (3,)), dict(H=.0006 * np.sin(U * 500 + 2 * np.sin(V * 300)) * np.sin(V * 460), rough=.55, metal=.9, own=1., ao=.7)


def gilt(m, base, g):
    m["H"] = m["H"] + .0010 * g
    return mix(base, GOLD, g)


def face(name, U, V, w, h):
    """The dragon's face from above: u from its crown ahead to the tip of its nose, v from the middle out to its edge. Nobody looks out of its eyes."""
    u, v = np.clip(U / w, 0, 1), np.clip(V / h, 0, 1)
    f_, se = fish(V + .5 * .034, w - U, .034)
    crown = ss(.55, .30, u)
    crown = np.clip(crown, 0, 1)
    brow = np.exp(-((u - .672 + .30 * v) / .045) ** 2) * ss(.05, .2, v)
    heat = .92 * brow + .95 * ss(.80, 1., u) + .55 * np.exp(-(V / .012) ** 2) * ss(.25, .5, u) + crown * (.30 + .45 * f_) + .5 * ss(.80, 1., v) * ss(.2, .5, u)
    base = fire(np.clip(heat + .03 * np.sin(U * 60 + 6 * v), 0, 1)) * (1 - .55 * se * crown)[..., None]
    m = dict(H=.0014 * f_ * crown, metal=1., own=1., ao=1., rough=.31)
    x, y = (u - .576 + .147 * (v - .45)) / .055, (v - .45) / .19                               # an almond that slants down to the nose
    d = np.hypot(x, y * (1 + .35 * x * np.sign(y)))
    hole, rim = ss(1.02, .94, d), ss(1.40, 1.30, d) * ss(.98, 1.06, d)
    base = gilt(m, base, rim)
    nost = np.hypot((u - .945) / .017, (v - .35) / .13)
    dark = np.clip(hole + ss(1., .7, nost), 0, 1)
    edge = ss(.0085, .0072, (1 - v) * h) * (u > .02)
    base = gilt(m, base, edge)
    m["H"] = m["H"] - .0011 * np.exp(-(((1 - v) * h - .0125) / .0013) ** 2) - .003 * dark
    for k in range(3):                                                                       # wrinkles over the nose
        r = np.exp(-((u - .76 - .050 * k - .06 * v ** 2) / .006) ** 2) * ss(.62, .45, v)
        m["H"] = m["H"] - .0010 * r
        base = base * (1 - .35 * r)[..., None]
    base = mix(base, np.array([.006, .005, .005]), dark)
    m["metal"], m["rough"] = 1 - dark, .31 + .60 * dark
    m["wear"] = (ss(.0022, .0004, (1 - v) * h) + .7 * np.exp(-(V / .0035) ** 2) * ss(.35, .55, u) + .5 * brow ** 4) * (1 - dark)
    return base, m


MINE = dict(inside=inside, face=face)


class Sheet(horse.Sheet):
    """The horse's sheet; when one of my pieces comes along, my painter's word goes in instead of plain steel."""

    def pieces(s, pad=6):
        for q in super().pieces(pad):
            s.now = q
            yield q

    def put(s, at, **m):
        name, kind, U, V, w, h, _ = s.now
        if kind in MINE:
            base, more = MINE[kind](name, U, V, w, h)
            m = dict(rough=.34, metal=1., H=0 * U, own=1., wear=0 * U, ao=1.) | more | dict(base=np.clip(base, 0, 1))
        super().put(at, **m)


def main(out):
    horse.Sheet = Sheet
    os.makedirs(f"{out}/armour", exist_ok=True)
    N = ATLAS["px"]
    horse.solid(ATLAS, np.ones((N, N), "f4"), out)
    paintlib.done()
    for a, b in (("", "albedo"), ("_n", "normal"), ("_orm", "orm")):
        os.replace(f"{out}/armour/t4_main{a}.png", f"{out}/armour_t4_{b}.png")
    os.rmdir(f"{out}/armour")
    print("PAINTED", {q: round(os.path.getsize(f"{out}/armour_t4_{q}.png") / 1e6, 2) for q in ("albedo", "normal", "orm")}, f"picture filled {ATLAS['used']:.0%}")


if __name__ == "__main__":
    main(sys.argv[1])
