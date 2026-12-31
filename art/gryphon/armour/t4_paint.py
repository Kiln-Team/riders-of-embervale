# SPDX-License-Identifier: MIT
"""The steel's pictures: python3 -B -m gryphon.armour.t4_paint OUT (from art/). The horse's own painter does the work (art/model/armours/t4_paint.py: the same steel, gold, wood and leather); here are only the pieces the horse
doesn't have: the gryphon's mask and the dragon's hand. The cloth is the horse's own picture."""
import os
import sys
from pathlib import Path

import numpy as np

ART = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ART / "model"), str(ART / "model/armours")]
import paintlib  # noqa: E402
import t4_paint as horse  # noqa: E402
from paintlib import srgb, ss  # noqa: E402
from t4_paint import DARK, GOLD, STEEL, fire, fish, mix  # noqa: E402

from .t4_sheet import ATLAS  # noqa: E402


def gilt(m, base, g):
    m["H"] = m["H"] + .0010 * g
    return mix(base, GOLD, g)


def face(name, U, V, w, h):
    """u from the nape to the beak, v from the ridge down to the edge: the fire ran along the brow and down to the beak's root; behind, the mask is feathered like the head it lies on."""
    from .t4 import brow_line
    u, v = np.clip(U / w, 0, 1), np.clip(V / h, 0, 1)
    e = np.minimum(h - V, w - U)
    d = (v - brow_line(u)) * h / .0030                                                      # from the brow, "degrees" as on the horse's mask
    f_, se = fish(V, w - U, .036)
    nape = ss(.62, .30, u)
    ray = np.sin(2 * np.pi * ((V / .036) % 1) * 5)
    heat = 1.10 * np.where(d < 0, np.exp(d / 10), np.exp(-d / 5.)) * ss(.10, .55, u) * ss(1., .93, u) + .55 * np.exp(-(V / .008) ** 2) * ss(.12, .40, u) + .95 * ss(.86, .99, u + .03 * np.cos(v * 3)) + nape * (.10 + .62 * f_ ** 1.6)
    m = dict(H=.0015 * f_ * nape + .00016 * ray * nape * ss(.2, .6, f_), metal=1., own=1., ao=1.)
    base = fire(np.clip(heat + .03 * np.sin(U * 34 + 5 * v), 0, 1)) * (1 - .26 * ss(.45, 0, heat) - .16 * ss(2, 9, d))[..., None]
    base = base * (1 - .55 * se * nape)[..., None]
    under = np.where(d > 0, np.exp(-d / 5.), 0) * ss(.10, .5, u) * ss(.99, .92, u)
    base = base * (1 - .45 * under)[..., None]
    line = ss(1.4, .9, np.abs(d + 7.5)) * ss(.34, .46, u) * ss(.97, .93, u)
    fine = ss(.7, .4, np.abs(d + 10.6)) * ss(.38, .48, u) * ss(.95, .90, u)
    base = gilt(m, base, np.clip(line + ss(.0066, .0055, np.minimum(h - V, w - U)), 0, 1))
    m["H"] = m["H"] - .0011 * fine - .0010 * np.exp(-((e - .0100) / .0013) ** 2)
    m["wear"] = ss(.0022, .0004, e) + .75 * np.exp(-(d / 1.2) ** 2) * ss(.2, .5, u) * ss(.99, .9, u) + .35 * nape * ss(.7, 1., f_)
    m["rough"] = .31 + .06 * nape + .14 * ss(0, 6, d)
    m["ao"] = 1 - .28 * under - .25 * se * nape
    return base, m


def palm(name, U, V, w, h):
    """The hand under its scales: small ones between the large, darker, the fire of its blood at the fingers' roots."""
    f_, se = fish(U, V, .020)
    x = .10 + .22 * f_ + .40 * ss(.6, 1., V / h) * (name == "palm")
    base = fire(np.clip(x, 0, 1)) * (.62 + .30 * f_)[..., None] * (1 - .60 * se)[..., None]
    return base, dict(H=.0010 * f_, rough=.36, metal=1., own=1., wear=.35 * ss(.8, 1., f_), ao=1 - .45 * se)


def finger(name, U, V, w, h):
    """u along the finger, v from its back (1) round to where it lies on the breast (0): rings of steel skin, each over the next."""
    p = .021
    y = U / p + .10 * np.sin(V * 40)
    q, k = y % 1, np.floor(y)
    base = fire(np.clip(.06 + .55 * ss(.35, 1., U / w) + .10 * np.sin(k * 2.3), 0, 1)) * (.42 + .58 * ss(0, .35, q))[..., None]
    side = np.sin(np.pi * np.clip(V / h, 0, 1))
    return base, dict(H=.0016 * np.sqrt(np.clip(q * (2 - q), 0, 1)), rough=.33, metal=1., own=1., wear=.6 * ss(.84, .98, q) * (.4 + .6 * side), ao=.55 + .45 * ss(0, .30, q))


def inside(name, U, V, w, h):
    """Where it was bitten off: dark, with a little rust."""
    base = mix(np.broadcast_to(DARK * .55, U.shape + (3,)), srgb("#4a2c1c"), .4 * ss(.2, 1., np.sin(U * 210 + 2 * np.sin(V * 170))))
    return base, dict(H=.0008 * np.sin(U * 300 + 2 * np.sin(V * 300)) * np.sin(V * 260), rough=.6, metal=.8, own=1., ao=.6)


MINE = dict(face=face, palm=palm, finger=finger, inside=inside)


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
