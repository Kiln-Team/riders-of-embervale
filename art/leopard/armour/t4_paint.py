# SPDX-License-Identifier: MIT
"""The steel's pictures: python3 -m leopard.armour.t4_paint OUT (from art/). The horse's own painter does the work (art/model/armours/t4_paint.py: the same steel, gold and leather); here are only the pieces the
horse doesn't have: the buckler with the holes of her teeth, the bell and its clapper, the rolled cloak and her mask. The cloth of the sail is the horse's own picture."""
import os
import sys
from pathlib import Path

import numpy as np

ART = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ART / "model"), str(ART / "model/armours")]
import paintlib  # noqa: E402
import t4_paint as horse  # noqa: E402
from paintlib import horn, noise, srgb, ss  # noqa: E402
from t4_paint import DARK, GOLD, fire, fish, mix  # noqa: E402

from .sheets import pack  # noqa: E402

PIECES = {"rope": (2048 / 1692.5, .050, "rope"), **{f"scale{k}": (.12, .14, "scale") for k in range(8)}, "mask": (.46, .23, "forehead"), "shield": (.27, .27, "shield"), "bell": (.36, .22, "bell"), "roll": (.60, .20, "roll"),
          "sword": (.56, .062, "sword"), "thorn": (.24, .06, "blade"), "guard": (.18, .05, "guard"), "pommel": (.05, .10, "guard"), **{f"grip_{c}": (.14, .08, "grip") for c in ("brown", "teal", "black")},
          "gilt": (.20, .04, "gilt"), "clapper": (.18, .08, "iron"), "roll_end": (.07, .07, "roll_end"), "shield_torn": (.05, .05, "torn"), "back": (.10, .10, "inside")}
ATLAS = pack(PIECES)


def gilt(m, base, g):
    m["H"] = m["H"] + .0010 * g
    return mix(base, GOLD, g)


def forehead(name, U, V, w, h):
    """u from the nape ahead to the point between the eyes, v from the middle out to the edge. The fire ran in from the edge; on it lie the dark strokes of a cat's forehead, inlaid."""
    u, v = np.clip(U / w, 0, 1), np.clip(V / h, 0, 1)
    e = (1 - v) * h * (.35 + .65 * ss(0, .5, u) * ss(1, .8, u))                              # metres to the edge, nearly
    f_, se = fish(V + .5 * .030, w - U, .030)
    nape = ss(.42, .16, u)
    heat = .95 * np.exp(-e / .020) * ss(.05, .35, u) + .35 * np.exp(-(V / .010) ** 2) + .9 * ss(.80, 1., u) + nape * (.25 + .5 * f_)
    base = fire(np.clip(heat + .03 * np.sin(U * 60 + 6 * v), 0, 1)) * (1 - .55 * se * nape)[..., None]
    m = dict(H=.0012 * f_ * nape, metal=1., own=1., ao=1., rough=.31)
    s = np.zeros_like(u)
    for at, bow, a, b, wide in ((.17, .10, .34, .86, .055), (.42, .22, .40, .82, .060), (.68, .16, .46, .74, .050)):  # the strokes: from the brow back over the head
        x = (u - a) / (b - a)
        mid = at + bow * (1 - x) ** 2 - bow * .4
        s = np.maximum(s, ss(1., .75, np.abs(v - mid) / (wide * np.sqrt(np.clip(4 * x * (1 - x), 0, 1)) + 1e-3)) * (x > 0) * (x < 1))
    base = mix(base, srgb("#123a48"), s * .92)
    rim = ss(1., .8, np.abs(s - .5) * 2) * (s > .02)
    base = gilt(m, base, np.clip(rim * .9 + ss(.0075, .0062, (1 - v) * h) * (u > .03), 0, 1))
    m["H"] = m["H"] - .0008 * s - .0011 * np.exp(-(((1 - v) * h - .0110) / .0013) ** 2)
    m["wear"] = ss(.0022, .0004, (1 - v) * h) + .6 * np.exp(-(V / .0035) ** 2) * ss(.2, .4, u)
    return base, m


def shield(name, U, V, w, h):
    """A buckler from above: iron rim, painted boards, a gilt horn on it, an iron boss, and where her teeth went in the paint is gone."""
    x, y = (U / w - .5) * 2, (V / h - .5) * 2
    r, a = np.hypot(x, y), np.arctan2(y, x)
    grain = np.sin(y * 60 + 2.5 * np.sin(x * 5)) * .5 + .5
    old = noise(U.shape, 40, 5)
    base = mix(np.broadcast_to(srgb("#1a5f61"), U.shape + (3,)), srgb("#0f3b40"), (np.abs(a) < np.pi / 2) * 1.)              # two halves, two teals
    base = base * (.80 + .20 * grain)[..., None]
    gold = ss(.045, .030, np.abs(r - .80)) + np.clip(np.maximum.reduce(horn(U, V, w * .34, h * .34, .10)), 0, 1) * .9
    bare = ss(.55, 1.1, old + .35 * np.sin(a * 7 + 9 * r))
    base = mix(base, GOLD, np.clip(gold, 0, 1) * .85)
    base = mix(base, srgb("#6e5236") * (.7 + .5 * grain)[..., None], bare * .85)
    iron = np.clip(ss(.86, .885, r) + ss(.285, .265, r), 0, 1)
    base = mix(base, srgb("#82858b"), iron)
    H = .0006 * grain * (1 - iron) + .0016 * iron + .0012 * np.sin(a * 16) ** 8 * ss(.02, .0, np.abs(r - .93)) * 1.4
    for px, py in ((.36, .50), (.36, -.50), (-.52, .34), (-.52, -.34)):
        d = np.hypot(x - px, y - py)
        base = mix(base, srgb("#a98555"), ss(.150, .105, d + .02 * np.sin(np.arctan2(y - py, x - px) * 9)))
        base = base * (1 - .97 * ss(.085, .070, d))[..., None]
        H = H - .004 * ss(.095, .06, d)
    return base, dict(H=H, metal=np.clip(iron + .6 * np.clip(gold, 0, 1) * (1 - bare), 0, 1), rough=.72 - .36 * iron, own=1., ao=1 - .35 * ss(.10, .0, np.abs(r - .87)), wear=.8 * iron * ss(.98, 1., r))


def bell(name, U, V, w, h):
    """u once round, v from the ear at the top down over the rim and up again inside: bronze, green in its corners, with two bands and a row of little fish cast on it."""
    u, v = U / w, V / h
    out = ss(.585, .565, v)
    base = np.broadcast_to(srgb("#b07c3a"), U.shape + (3,)).copy()
    band = ss(.012, .008, np.abs(v - .245)) + ss(.012, .008, np.abs(v - .275)) + ss(.014, .010, np.abs(v - .455))
    n = noise(U.shape, 30, 9)
    q = (u * 9) % 1 - .5                                                                    # nine little fish: she thought it was for her
    p = (v - .365) / .05
    fishy = ss(1.1, .9, np.hypot((q + .06) / .24, p / .62)) + ss(1.1, .85, np.abs(p) / np.clip((q - .14) * 6, 1e-3, 1)) * (q > .14) * (q < .32)
    rel = np.clip(band + fishy, 0, 1)
    green = ss(.1, 1.2, n + .5 * np.exp(-((v - .30) / .05) ** 2) - rel * 1.2) * .75
    base = mix(base, srgb("#3f7a68"), green * out)
    base = base * (.16 + .84 * out)[..., None] * (.80 + .28 * rel)[..., None]
    return base, dict(H=.0016 * rel * out + .0003 * n, metal=np.clip(1 - .7 * green, 0, 1), rough=.36 + .35 * green + .2 * (1 - out), own=1., ao=.35 + .65 * out, wear=.7 * ss(.012, .004, np.abs(v - .545)))


def roll(name, U, V, w, h):
    """The rolled cloak: u along it, v once round. The cloak's edge with its gilt hem runs along it, and it is creased at the cords."""
    u, v = U / w, V / h
    crease = np.sin(u * 95 + 4 * np.sin(v * 9) + 6 * np.sin(u * 13)) * .5 + .5
    edge = v - .33 - .02 * np.sin(u * 19) - .012 * np.sin(u * 47)
    gold = ss(.050, .040, np.abs(edge - .055))
    base = np.broadcast_to(srgb("#1b6264"), U.shape + (3,)) * (.55 + .5 * crease)[..., None] * (1 - .6 * np.exp(-(edge / .02) ** 2) * (edge < 0.01))[..., None]
    base = mix(base, srgb("#c9a23f"), gold * .9)
    return base, dict(H=.0022 * crease + .0030 * ss(-.01, .02, edge) * ss(.35, .0, edge), metal=.5 * gold, rough=.86 - .34 * gold, own=1., ao=.55 + .45 * crease)


def roll_end(name, U, V, w, h):
    x, y = U / w - .5, V / h - .5
    r = np.hypot(x, y)
    s = ((r * 9 - np.arctan2(y, x) / (2 * np.pi)) % 1)
    line = ss(.30, .05, np.minimum(s, 1 - s))
    return np.broadcast_to(srgb("#1b6264"), U.shape + (3,)) * (.95 - .75 * line)[..., None], dict(H=-.002 * line, metal=0., rough=.88, own=1., ao=1 - .5 * line)


def iron(name, U, V, w, h):
    """The clapper: black iron, bright where it struck."""
    u = U / w
    b = ss(.58, .65, u) * ss(.88, .78, u)
    n = noise(U.shape, 14, 4)
    rust = np.clip(.35 + .9 * n, 0, 1) * (1 - .8 * b)
    return mix(mix(np.broadcast_to(srgb("#45423f"), U.shape + (3,)), srgb("#7a4a2c"), rust * .75), srgb("#a8a9ab"), b * .8), dict(H=.0006 * n, metal=.95, rough=.52 - .22 * b, own=1., ao=1., wear=b * .3)


def torn(name, U, V, w, h):
    """Splintered boards."""
    g = np.sin(U * 1400 + 3 * np.sin(V * 200)) * .5 + .5
    return np.broadcast_to(srgb("#b58d5b"), U.shape + (3,)) * (.6 + .4 * g)[..., None], dict(H=.0006 * g, metal=0., rough=.85, own=1., ao=.8)


def inside(name, U, V, w, h):
    """The back of a plate: hammered, dark."""
    return np.broadcast_to(DARK * .8, U.shape + (3,)), dict(H=.0006 * np.sin(U * 500 + 2 * np.sin(V * 300)) * np.sin(V * 460), rough=.55, metal=.9, own=1., ao=.7)


MINE = dict(forehead=forehead, shield=shield, bell=bell, roll=roll, roll_end=roll_end, iron=iron, torn=torn, inside=inside)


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
