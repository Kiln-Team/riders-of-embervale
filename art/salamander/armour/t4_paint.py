# SPDX-License-Identifier: MIT
"""The steel's pictures: python3 -B -m salamander.armour.t4_paint OUT (from art/). The horse's own painter does the work (art/model/armours/t4_paint.py: the same steel, gold, wood and leather); here are only the pieces the horse doesn't have:
the mask, steel that ran and set, the smith's black iron, and what still glows in the drops. The cloth is the horse's own picture."""
import os
import sys
from pathlib import Path

import numpy as np

ART = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ART / "model"), str(ART / "model/armours")]
import paintlib  # noqa: E402
import t4_paint as horse  # noqa: E402
from paintlib import srgb, ss  # noqa: E402
from t4_paint import GOLD, STEEL, fire, fish, mix  # noqa: E402

from .t4_sheet import ATLAS  # noqa: E402


def gilt(m, base, g):
    m["H"] = m["H"] + .0010 * g
    return mix(base, GOLD, g)


def face(name, U, V, w, h):
    """u from the nape to the nose, v from the ridge down to the edge: the fire ran along the brow, the keel and the nose, and at the nape the mask breaks up into scales."""
    from .t4 import brow_line
    u, v = np.clip(U / w, 0, 1), np.clip(V / h, 0, 1)
    e = np.minimum(h - V, w - U)
    d = (v - brow_line(u)) * h / .0030                                                      # from the brow, "degrees" as on the horse's mask
    f_, se = fish(V, w - U, .034)
    nape, cheek = ss(.24, .06, u), ss(5, 16, d) * ss(.40, .30, u)
    heat = 1.10 * np.where(d < 0, np.exp(d / 14), np.exp(-d / 6.)) * ss(.04, .20, u) * ss(.99, .88, u) + .62 * np.exp(-(V / .011) ** 2) * ss(.12, .28, u) + .95 * ss(.93, 1., u + .02 * np.cos(v * 3)) + nape * (.35 + .55 * f_)
    m = dict(H=f_ * (.0012 * nape + .0018 * cheek), metal=1., own=1., ao=1.)
    base = fire(np.clip(heat + .03 * np.sin(U * 34 + 5 * v), 0, 1)) * (1 - .30 * ss(.45, 0, heat) - .18 * ss(2, 9, d))[..., None]
    base = base * (1 - .50 * se * np.maximum(nape, .55 * cheek))[..., None]
    under = np.where(d > 0, np.exp(-d / 5.), 0) * ss(.05, .16, u) * ss(.97, .88, u)
    base = base * (1 - .50 * under)[..., None]
    line = ss(1.5, 1.0, np.abs(d + 10 - 3 * ss(.65, .9, u))) * ss(.10, .16, u) * ss(.95, .90, u)
    fine = ss(.7, .4, np.abs(d + 13.6 - 4 * ss(.65, .9, u))) * ss(.14, .20, u) * ss(.93, .88, u)
    base = gilt(m, base, np.clip(line + ss(.0068, .0056, np.minimum(h - V, w - U)), 0, 1))
    m["H"] = m["H"] - .0012 * fine - .0011 * np.exp(-((e - .0105) / .0013) ** 2)
    m["wear"] = ss(.0022, .0004, e) + .75 * np.exp(-(d / 1.2) ** 2) * ss(.08, .2, u) * ss(.98, .9, u)
    m["rough"] = .32 + .06 * nape + .16 * ss(0, 6, d)
    m["ao"] = 1 - .30 * under
    return base, m


def skinned(U, V, k):
    """The skin on steel that ran: fine folds across the way it went, as on cooling wax."""
    a = V + .010 * np.sin(U * 60 + k) + .006 * np.sin(U * 143 + 2 * k)
    return np.sin(a * 2 * np.pi / .021 + 2.2 * np.sin(U * 31 + k)) * .6 + .4 * np.sin(a * 2 * np.pi / .0085 + 3 * np.sin(U * 52 + k))


def drip(name, U, V, w, h):
    """v from where it left the scale to the drop: steel first, then the colours of the heat, and the drop itself bright, with black scale round it."""
    k, u, v = int(name[-1]), np.abs(U / w * 2 - 1), np.clip(V / h, 0, 1)
    f = skinned(U, V, k * 2.1) * ss(1., .4, v)
    x = (.02, .08, .16)[k] + .62 * v ** 1.6 + .06 * np.sin(U * 110 + k)
    base = fire(np.clip(x, 0, .82)) * (.72 + .28 * ss(0, .3, v))[..., None]
    base = base * (1 - .16 * ss(.2, -.8, f) - .42 * ss(.62, 1., u))[..., None]
    crust = ss(.70, .80, v) * ss(1.02, .93, v)
    base = mix(base, srgb("#2b2826"), .55 * crust * (.55 + .45 * np.sin(U * 190 + 9 * v + k)))
    return base, dict(H=.0006 * f + .0012 * crust * np.sin(U * 160 + 5 * v), rough=.24 + .30 * crust + .05 * u, metal=1. - .35 * crust, own=1., wear=.75 * ss(.35, 0, u) * ss(.1, .3, v) * ss(.8, .6, v), ao=1 - .35 * ss(.7, 1, u))


def back():
    from .body import Lay, flesh
    from .melt import Melt
    if not hasattr(back, "is_"):
        f = flesh()
        back.is_ = Melt(Lay(f).trunk, f)
    return back.is_


def field(U, V, w, h):
    """The skin of steel over the back at each dot: z, metres from the ridge, how far inside the edge."""
    from .melt import WIDE, Z0, Z1
    if not hasattr(field, "is_"):
        z, a = Z0 + (Z1 - Z0) * U / w, (V / h * 2 - 1) * WIDE
        field.is_ = z, a, back().inside(z, a).astype("f4")
    return field.is_


def melt(name, U, V, w, h):
    """Along the ridge one still sees the scales; from there it ran in soft folds, and round every opening it shows the colours of the heat. The relief is that of the real size: a dot is 2.5 times as large here."""
    z, a, f = field(U, V, w, h)
    s = np.abs(a)
    f_, se = fish(a, -z, .058)
    left = ss(.34, .16, s + .03 * np.sin(z * 23)) * ss(.02, .05, f)
    way = s + .016 * np.sin(z * 31) + .007 * np.sin(z * 83 + s * 40)
    run = np.sin(z * 2 * np.pi / .062 + 2.6 * np.sin(way * 21) + 1.3 * np.sin(z * 13)) * .65 + .35 * np.sin(way * 2 * np.pi / .090 + 3 * np.sin(z * 23))
    x = .03 + .10 * f_ * left + .07 * np.sin(z * 9 + s * 7) * np.sin(s * 13 - z * 4) + .52 * np.exp(-np.maximum(f - .002, 0) / .0065) + .05 * run
    base = fire(np.clip(x, 0, .74)) * (1 - .55 * se * left)[..., None] * (1 - .16 * ss(.2, -.9, run) * (1 - left))[..., None]
    m = dict(rough=.27 + .08 * left, metal=1., own=1., ao=1.)
    m["H"] = (.0016 * f_ * left + .0022 * run * (1 - .8 * left) * ss(.004, .03, f)) / 2.5
    vein = np.abs(np.sin(z * 8.3 + 1.7 * np.sin(s * 11) + np.sign(a))) * .11 - .0042                # veins of gold that ran with it
    base = gilt(m, base, ss(.0016, -.0012, vein) * ss(.24, .30, s) * ss(.012, .020, f))
    m["wear"] = .5 * left * ss(.7, 1., f_) + .35 * ss(.5, 1., run) * (1 - left)
    return base, m


def iron(name, U, V, w, h):
    """The smith's own tongs: black, forged in flats, bright where his hands and the work were."""
    u = U / w
    flat = np.sin(U * 2 * np.pi / .043 + 1.2 * np.sin(V * 60))
    base = np.broadcast_to(srgb("#4b4745"), U.shape + (3,)) * (1 + .07 * flat)[..., None]
    base = mix(base, srgb("#6a4a34"), .40 * ss(.3, 1.4, np.sin(U * 41 + 3) + np.sin(U * 17 + V * 60)))
    return base, dict(H=.0002 * flat, rough=.44, metal=.9, own=1., wear=.7 * np.maximum(ss(.10, .0, u), ss(.90, 1., u)), ao=1.)


MINE = dict(face=face, drip=drip, iron=iron, melt=melt)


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


HOT = np.array([[0, 0, 0], [.16, .008, .0], [.62, .075, .006], [1., .30, .035], [1., .58, .16]])


def glow(out, size=512):
    """What never went quite cold: the drops, deep in and at their ends, and the seams of the plates' rear edges."""
    s = Sheet(ATLAS)
    s.base[:] = 0
    for name, kind, U, V, w, h, at in s.pieces():
        u, v = np.abs(U / w * 2 - 1), np.clip(V / h, 0, 1)
        if kind == "drip":
            k = int(name[-1])
            crack = np.abs(np.sin(U * 95 + 3.2 * np.sin(V * 70 + k) + k))
            q = ss(.60, .90, v) * (.40 + .60 * ss(.42, .08, crack)) * ss(1.05, .55, u)
        elif kind == "melt":
            z, a, f = field(U, V, w, h)
            q = .50 * np.exp(-np.maximum(f, 0) / .008) * ss(.70, .10, np.abs(np.sin(z * 38 + 3.2 * np.sin(a * 28) + a * 9)))
        else:
            q = 0 * U
        horse.Sheet.put(s, at, base=np.stack([np.interp(q, np.linspace(0, 1, 5), HOT[:, c]) for c in range(3)], -1))
    paintlib.save_rgb(np.clip(s.base, 0, 1), f"{out}/armour_t4_glow.png", size)


def main(out):
    horse.Sheet = Sheet
    os.makedirs(f"{out}/armour", exist_ok=True)
    N = ATLAS["px"]
    horse.solid(ATLAS, np.ones((N, N), "f4"), out)
    glow(out)
    paintlib.done()
    for a, b in (("", "albedo"), ("_n", "normal"), ("_orm", "orm")):
        os.replace(f"{out}/armour/t4_main{a}.png", f"{out}/armour_t4_{b}.png")
    os.rmdir(f"{out}/armour")
    print("PAINTED", {q: round(os.path.getsize(f"{out}/armour_t4_{q}.png") / 1e6, 2) for q in ("albedo", "normal", "orm", "glow")}, f"picture filled {ATLAS['used']:.0%}")


if __name__ == "__main__":
    main(sys.argv[1])
