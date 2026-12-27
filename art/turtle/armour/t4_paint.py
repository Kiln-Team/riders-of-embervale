# SPDX-License-Identifier: MIT
"""The steel's pictures: python3 -m turtle.armour.t4_paint OUT (from art/). The horse's own painter does the work (art/model/armours/t4_paint.py: the same steel, gold, wood and leather); here are only the pieces
that the horse doesn't have: the turtle's mask and the lost helmet. The cloth is the horse's own picture."""
import os
import sys
from pathlib import Path

import numpy as np

ART = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ART / "model"), str(ART / "model/armours")]
import paintlib  # noqa: E402
import t4_paint as horse  # noqa: E402
from paintlib import srgb, ss  # noqa: E402
from t4_paint import DARK, GOLD, fire, fish, mix  # noqa: E402

from .t4_sheet import ATLAS  # noqa: E402

def gilt(m, base, g):
    m["H"] = m["H"] + .0010 * g
    return mix(base, GOLD, g)


def face(name, U, V, w, h):
    """u from the nape to the nose, v from the ridge down to the edge: the fire ran along the brow, the keel and the nose, and at the nape the mask breaks up into scales."""
    from .t4 import brow_line
    u, v = np.clip(U / w, 0, 1), np.clip(V / h, 0, 1)
    e = np.minimum(h - V, w - U)
    d = (v - brow_line(u)) * h / .0030                                                     # from the brow, "degrees" as on the horse's mask
    f_, se = fish(V, w - U, .034)
    nape, cheek = ss(.24, .06, u), ss(5, 16, d) * ss(.52, .60, u) * ss(.93, .84, u)
    heat = 1.15 * np.where(d < 0, np.exp(d / 14), np.exp(-d / 6.)) * ss(.04, .20, u) * ss(.99, .88, u) + .62 * np.exp(-(V / .011) ** 2) * ss(.12, .28, u) + .95 * ss(.93, 1., u + .02 * np.cos(v * 3)) + nape * (.35 + .55 * f_)
    m = dict(H=f_ * (.0012 * nape + .0018 * cheek), metal=1., own=1., ao=1.)
    base = fire(np.clip(heat + .03 * np.sin(U * 34 + 5 * v), 0, 1)) * (1 - .30 * ss(.45, 0, heat) - .18 * ss(2, 9, d))[..., None]
    base = base * (1 - .50 * se * np.maximum(nape, .55 * cheek))[..., None]
    under = np.where(d > 0, np.exp(-d / 5.), 0) * ss(.05, .16, u) * ss(.97, .88, u)
    base = base * (1 - .50 * under)[..., None]
    line = ss(1.5, 1.0, np.abs(d + 10 - 3 * ss(.65, .9, u))) * ss(.10, .16, u) * ss(.97, .94, u)
    fine = ss(.7, .4, np.abs(d + 13.6 - 4 * ss(.65, .9, u))) * ss(.14, .20, u) * ss(.95, .91, u)
    base = gilt(m, base, np.clip(line + ss(.0068, .0056, np.minimum(h - V, w - U)), 0, 1))
    knots = ss(.55, .95, np.sin(U * 2 * np.pi / .052)) * np.exp(-(V / .020) ** 2) * ss(.34, .44, u) * ss(.94, .90, u)          # the ridge of the nose, in knots
    m["H"] = m["H"] + .0016 * knots - .0012 * fine - .0011 * np.exp(-((e - .0105) / .0013) ** 2)
    m["wear"] = ss(.0022, .0004, e) + .75 * np.exp(-(d / 1.2) ** 2) * ss(.08, .2, u) * ss(.98, .9, u) + .5 * knots
    m["rough"] = .32 + .06 * nape + .16 * ss(0, 6, d)
    m["ao"] = 1 - .30 * under
    return base, m


def helm(name, U, V, w, h):
    """A helmet that lay in the rain for a hundred years: u round it (its face in the middle), v from the brim to the top. Rust runs down from the slits, moss has settled where the water stands."""
    u, v = U / w, V / h
    n = np.sin(U * 71 + 3 * np.sin(V * 40)) * np.sin(V * 63 + 2 * np.sin(U * 33))
    rust = np.clip(.20 + .45 * ss(.62, .10, v) + .35 * n, 0, 1) * ss(.0, .5, n + .55 + .5 * ss(.5, .1, v))
    base = mix(np.broadcast_to(srgb("#7d8084"), U.shape + (3,)), srgb("#5a3018"), .80 * rust)
    moss = ss(.55, .95, n * .5 + .5 * np.sin(U * 23 + 1.7) + .55 * ss(.75, 1., v) + .45 * ss(.16, .0, v))
    base = mix(base, srgb("#39451b"), .85 * moss)
    m = dict(H=.0010 * n + .0022 * moss, rough=np.clip(.40 + .35 * rust + .45 * moss, 0, 1), metal=np.clip(1 - .75 * rust - moss, 0, 1), own=1., ao=1 - .25 * moss)
    rivet = ss(.0052, .0038, np.hypot(((u * 18) % 1 - .5) * w / 18, V - .018))
    base = gilt(m, base, .8 * rivet)
    return base, m


def inside(name, U, V, w, h):
    """The back of a plate: hammered, dark, a little rust."""
    return np.broadcast_to(DARK * .8, U.shape + (3,)), dict(H=.0006 * np.sin(U * 500 + 2 * np.sin(V * 300)) * np.sin(V * 460), rough=.55, metal=.9, own=1., ao=.7)


MINE = dict(face=face, helm=helm, inside=inside)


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
