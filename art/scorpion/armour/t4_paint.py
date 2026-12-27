# SPDX-License-Identifier: MIT
"""The steel's pictures: python3 -m scorpion.armour.t4_paint OUT (from art/). The horse's own painter does the work (art/model/armours/t4_paint.py: the same steel, gold, wood and leather); here are only the pieces
that the horse doesn't have: the dragon's face over the sting, its jaw, the plates of its throat and the scorpion's own mask. The cloth is the horse's own picture."""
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

from .sheets import pack, plain  # noqa: E402

PIECES = {"rope": (PX_ := 2048 / 1692.5, .050, "rope"), **{f"scale{k}": (.12, .14, "scale") for k in range(8)}, "face": (.62, .25, "face"), "jaw": (.27, .12, "jaw"), "finger": (.30, .10, "jaw"), "lid": (.16, .05, "lid"), "mask": (.46, .27, "carapace"),
          **{f"scute{k}": (.27, .11, "scute") for k in range(3)}, "crest": (.30, .10, "blade"), "horn": (.40, .10, "horn"), "horn2": (.26, .10, "horn"), "wingsword": (1.13, .10, "wingsword"), "sword": (.26, .06, "sword"),
          "rib": (.32, .05, "blade"), "thorn": (.16, .06, "blade"), "tooth": (.05, .05, "tooth"), "gem": (.05, .05, "gem"), "eye": (.07, .07, "eye"), "guard": (.18, .05, "guard"), "pommel": (.05, .10, "guard"),
          **{f"grip_{c}": (.14, .08, "grip") for c in ("brown", "teal", "black")}, "gilt": (.20, .04, "gilt"), "wood": (.30, .10, "wood"), "mail": (.16, .10, "mail"), "palate": (.14, .10, "palate"), "back": (.10, .10, "inside")}
ATLAS = pack(PIECES)


def gilt(m, base, g):
    m["H"] = m["H"] + .0010 * g
    return mix(base, GOLD, g)


def face(name, U, V, w, h):
    """u from the nape to the nose, v from the forehead down to the lip: the fire ran along the brow, the keel and the nose, and at the nape the face breaks up into scales."""
    from .t4 import brow_line
    u, v = np.clip(U / w, 0, 1), np.clip(V / h, 0, 1)
    e = np.minimum(h - V, w - U)
    d = (v - brow_line(u)) * h / .0022                                                     # from the brow, "degrees" as on the horse's mask
    f_, se = fish(V, w - U, .030)
    nape, cheek = ss(.34, .10, u), ss(4, 14, d) * ss(.38, .46, u) * ss(.86, .70, u)
    heat = 1.02 * np.where(d < 0, np.exp(d / 7), np.exp(-d / 5.)) * ss(.05, .26, u) * ss(.97, .80, u) + .60 * np.exp(-(V / .010) ** 2) * ss(.22, .40, u) + .95 * ss(.86, 1., u + .05 * np.cos(v * 3)) + nape * (.35 + .55 * f_)
    m = dict(H=f_ * (.0012 * nape + .0018 * cheek), metal=1., own=1., ao=1.)
    base = fire(np.clip(heat + .03 * np.sin(U * 40 + 5 * v), 0, 1)) * (1 - .30 * ss(.45, 0, heat) - .20 * ss(2, 9, d))[..., None]
    socket = np.exp(-(((u - .455) * w / .036) ** 2 + ((d - 9) / 9) ** 2) ** 1.4)              # dark under the brow, round the eye
    base = base * (1 - .75 * socket)[..., None] * (1 - .55 * se * np.maximum(nape, .55 * cheek))[..., None]
    under = np.where(d > 0, np.exp(-d / 5.), 0) * ss(.15, .3, u) * ss(.9, .7, u)
    base = base * (1 - .45 * under)[..., None]
    line = ss(1.7, 1.2, np.abs(d + 10 - 3 * ss(.55, .8, u))) * ss(.16, .22, u) * ss(.93, .89, u)
    rim = ss(.0068, .0056, np.minimum(h - V, w - U))
    base = gilt(m, base, np.clip(line + rim, 0, 1))
    pit = ss(1., .55, np.hypot((u - .905) * w / .0075, (d + 2) / 7.))                         # the nostril
    base = base * (1 - .9 * pit)[..., None]
    m["H"] = m["H"] - .0030 * pit - .0011 * np.exp(-((e - .0105) / .0013) ** 2)
    m["wear"] = ss(.0022, .0004, e) + .75 * np.exp(-(d / 1.2) ** 2) * ss(.16, .3, u) * ss(.96, .86, u)
    m["rough"] = .32 + .06 * nape + .16 * ss(0, 6, d) + .2 * socket
    m["ao"] = 1 - .6 * socket - .25 * under
    return base, m


def jaw(name, U, V, w, h):
    """u from the hinge to the tip, v from the keel to the lip."""
    u, v = np.clip(U / w, 0, 1), np.clip(V / h, 0, 1)
    f_, se = fish(V, w - U, .030)
    base = fire(np.clip((.92 if name == "finger" else .75) * ss(.42, 1, u) + .22 * ss(.7, 1, v) * ss(.1, .5, u) + .30 * f_ * ss(.6, .3, u) * (np.sin(np.floor(U / .030) * 7) > .3), 0, 1)) * (1 - .55 * se * ss(.85, .5, u))[..., None]
    m = dict(H=.0014 * f_ * ss(.85, .5, u), metal=1., own=1., ao=.75 + .25 * v, rough=.36)
    e = np.minimum(h - V, w - U)
    base = gilt(m, base, ss(.0068, .0056, e))
    m["wear"] = ss(.0022, .0004, e)
    return base, m


def carapace(name, U, V, w, h):
    """The scorpion's own mask: u from the nape ahead to the brim, v from the middle to the side. One long line from the brow back over the cheek; the fire runs along it; scales at the nape."""
    u, v = np.clip(U / w, 0, 1), np.clip(V / h, 0, 1)
    e = np.minimum(h - V, w - U)
    from .t4 import cheek_line
    d = (v - cheek_line(u)) * h / .0022
    f_, se = fish(V, w - U, .030)
    nape = ss(.30, .04, u)
    heat = np.where(d < 0, np.exp(d / 8), np.exp(-d / 6.)) * ss(.02, .25, u) + .55 * np.exp(-(V / .010) ** 2) + .85 * ss(.84, 1., u) + nape * (.25 + .5 * f_)
    base = fire(np.clip(heat, 0, 1)) * (1 - .30 * ss(.45, 0, heat))[..., None] * (1 - .55 * se * nape)[..., None]
    m = dict(H=.0012 * f_ * nape, metal=1., own=1., ao=1., rough=.33 + .10 * ss(0, 8, d))
    g = np.clip(ss(1.7, 1.2, np.abs(d + 9)) * ss(.05, .12, u) * ss(.92, .87, u) + ss(.0068, .0056, e), 0, 1)
    base = gilt(m, base, g)
    m["H"] = m["H"] - .0011 * np.exp(-((e - .0105) / .0013) ** 2)
    m["wear"] = ss(.0022, .0004, e) + .7 * np.exp(-(d / 1.2) ** 2)
    return base, m


def palate(name, U, V, w, h):
    """The mouth from inside: folded leather, dark as wine at the back."""
    r = np.sin(U / .012 * 2 * np.pi / 1.4 + 1.5 * np.cos(V / h * np.pi * 2))
    base = mix(np.broadcast_to(srgb("#3a1f22"), U.shape + (3,)), srgb("#1a0f12"), ss(-.2, -1, r)) * (.55 + .45 * U / w)[..., None]
    return base, dict(H=.0012 * r, rough=.55, metal=0., own=1., ao=.45 + .4 * U / w)


def eye(name, U, V, w, h):
    """The dragon's eye, a cut stone, seen from straight ahead: a slit from lid to lid, rays from it outwards, dark at the rim."""
    x, y = U / w * 2 - 1, V / h * 2 - 1
    r, a = np.hypot(x, y), np.arctan2(y, x)
    slit = ss(.16, .09, np.abs(x) / np.maximum(1 - (y / .92) ** 2, .02) ** .5) * ss(1, .85, np.abs(y))
    ray = .5 + .5 * np.sin(a * 23 + 3 * np.sin(a * 7))
    base = mix(np.broadcast_to(srgb("#0f5fc4"), U.shape + (3,)), srgb("#a9f0ff"), np.clip(ss(.75, .15, np.abs(x)) * (.45 + .55 * ray) * ss(1, .6, r), 0, 1)) * (1.9 - 1.5 * ss(.62, .98, r))[..., None] * (1 - .97 * slit)[..., None]
    return base, dict(rough=.05, metal=0., own=1., ao=1.)


def lid(name, U, V, w, h):
    """Fine scales, dark, with a worn edge."""
    f_, se = fish(V, U, .016)
    e = np.abs((V / h * 2) % 1 - .5) * 2
    base = fire(np.clip(.08 + .55 * ss(.6, 1, U / w) + .1 * f_, 0, 1)) * (.62 + .38 * ss(.75, .95, e))[..., None] * (1 - .5 * se)[..., None]
    return base, dict(H=.0008 * f_, rough=.36, metal=1., own=1., ao=.8, wear=.6 * ss(.94, 1, e))


def inside(name, U, V, w, h):
    """The back of a plate: hammered, dark, a little rust."""
    return np.broadcast_to(DARK * .8, U.shape + (3,)), dict(H=.0006 * np.sin(U * 500 + 2 * np.sin(V * 300)) * np.sin(V * 460), rough=.55, metal=.9, own=1., ao=.7)


def wingsword(name, U, V, w, h):
    """The wing's long blades: u from the guard to the point, v once round (edge, ridge, edge, ridge). A dark fuller, a bright ground edge with the nicks of its last fight, and the color of the fire that ran up it from the guard."""
    u, q = U / w, np.abs((V / h * 2) % 1 - .5) * 2                                          # q: 0 on the ridge, 1 on the edge
    full = ss(.40, .30, q) * ss(.72, .66, u)
    side = (V / h * 2).astype(int)
    r = np.random.default_rng(11)
    nick = sum(np.exp(-((U - a) / b_) ** 2) * (side == k % 2) * ss(1 - c, 1, q) for k, (a, b_, c) in enumerate(zip(r.uniform(.1, .95, 14) * w, r.uniform(.0015, .005, 14), r.uniform(.15, .55, 14))))
    base = fire(np.clip(1.0 * ss(.20, .0, u) + .10 * ss(.9, 1, u) + .05 * np.sin(U * 23 + q), 0, 1))
    base = base * (1.05 + .45 * ss(.70, .78, q) - .40 * full + .05 * np.sin(U * 900 + 9 * np.sin(U * 31)))[..., None]
    base = base * (1 - .8 * np.clip(nick, 0, 1))[..., None]
    return base, dict(H=-.0012 * full + .0006 * ss(.70, .78, q) - .0015 * np.clip(nick, 0, 1), rough=.24 + .12 * full + .1 * np.sin(U * 40) ** 2, metal=1., own=1., ao=1 - .45 * full, wear=.6 * ss(.94, 1, q))


MINE = dict(wingsword=wingsword, face=face, jaw=jaw, carapace=carapace, palate=palate, eye=eye, lid=lid, inside=inside)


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
    for q, rest in (("albedo", (128, 128, 128)), ("normal", (128, 128, 255)), ("orm", (255, 128, 128))):
        plain(ATLAS, f"{out}/armour_t4_{q}.png", rest)
    print("PAINTED", {q: round(os.path.getsize(f"{out}/armour_t4_{q}.png") / 1e6, 2) for q in ("albedo", "normal", "orm")}, f"picture filled {ATLAS['used']:.0%}")


if __name__ == "__main__":
    main(sys.argv[1])
