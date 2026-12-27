# SPDX-License-Identifier: MIT
"""The Spellbound Barding's pictures on the fox: python3 -m fox.armour.l2_paint OUT (from art/). The horse's own painter does the work (art/model/armours/l2_paint.py: the same ink-blue crystal, silver and light); here is what is
engraved on the fox's plates, the shard of a plate with a hen on it, the star, and the light its eight tails are made of (armour_l2_soft: its alpha is how dense the light is)."""
import math
import os
import sys
from pathlib import Path

import numpy as np
from PIL import Image

ART = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ART / "model"), str(ART / "model/armours")]
import l2_paint as horse  # noqa: E402
import paintlib  # noqa: E402
from l2_paint import CORE, GLOW, SINK, Pen, srgb, ss, star  # noqa: E402
from paintlib import lerp, noise, save_rgb, to_srgb  # noqa: E402

from .l2_sheet import ATLAS, SOFT, VEILS, WISPS  # noqa: E402
from .t1_sheet import HEN_LOW, HEN_UP  # noqa: E402

_srgb = horse.srgb
horse.srgb = lambda c: _srgb("#565183") if c == "#a9a0d6" else _srgb(c)                      # its plates are half as large as the horse's: the chipped seams a shade darker, or they were all seams
horse.VEIL = horse.VEIL * .55                                                               # and the ink a little deeper: small pieces catch more of the sky
horse.FRAME.update(croup=.60, bladeL=.50, bladeR=.50, haunchL=.46, haunchR=.46, brow=.26)


def brush(p, c, turn, long, w, full=False, bend=.10):
    """A fox's brush from its root c: its outline, doubled; or filled."""
    t = np.linspace(0, 1, 40)
    f = np.interp(t, [0, .10, .28, .50, .70, .86, .95, 1], [.10, .24, .52, .84, 1., .78, .40, 0]) * long * .115
    a = math.radians(turn)
    d, q = np.array([math.sin(a), -math.cos(a)]), np.array([math.cos(a), math.sin(a)])
    M = np.asarray(c) + d * (t * long)[:, None] + q * (bend * long * np.sin(t * 4.4) * t)[:, None]
    T = np.gradient(M, axis=0)
    T /= np.linalg.norm(T, axis=1, keepdims=True)
    N = np.stack([-T[:, 1], T[:, 0]], 1)
    L, R = M + N * f[:, None], M - N * f[:, None]
    if full:
        p.fill(np.vstack([L, R[::-1]]))
        return
    p.line(L, w), p.line(R, w)
    for z in (.45, -.15):
        p.line((M + N * (f * z)[:, None])[8:30], w * .4)
    p.line(np.stack([np.linspace(L[29], R[29], 9)[:, k] + d[k] * long * .03 * np.where(np.arange(9) % 2, 1, -1) for k in (0, 1)], 1), w * .7)          # where the tip begins


def d_croup(p, w, h):
    """The fan of nine: one brush filled with silver, the one it has; eight outlines, the ones it lacks. Round them the signs of the spell that is to make up for it."""
    c = (w / 2, h * .80)
    brush(p, c, 0, .40, .0030, True)
    for i, a in enumerate((-84, -63, -42, -21, 21, 42, 63, 84)):
        brush(p, c, a, .385 - .055 * abs(a) / 84, .0030, bend=.10 * (1 if a > 0 else -1))
    p.ring(c, .052, .0040), p.ring(c, .042, .0014)
    star(p, c, .040, 7, 3, .0018, -90)
    for z, t in ((.425, .0030), (.436, .0012)):
        p.ring(c, z, t, 183, 357)
    for k in range(17):
        a = math.radians(188 + k * 10.25)
        p.sign(k * 5 + 1, (c[0] + .462 * math.cos(a), c[1] + .462 * math.sin(a)), .030, .0024, 188 + k * 10.25 + 90)
    for q in (-1, 1):
        t = np.linspace(0, 1, 40)
        for z, wide in ((0, .0028), (.009, .0010)):
            p.line(np.stack([w / 2 + q * (.062 + .30 * t ** 1.3), c[1] + .030 + z + .055 * np.sin(t * math.pi)], 1), wide)
    for k in range(5):
        p.sign(k * 7 + 3, (w / 2 + (k - 2) * .040, h * .945), .024, .0020)


def d_blade(p, w, h):
    c = (w * .50, h * .38)
    for z, t in ((.102, 1.), (.094, .45), (.072, .6), (.030, .7)):
        p.ring(c, z, .0036 * t)
    star(p, c, .072, 9, 4, .0021, -90)                                                       # nine points
    for k in range(9):
        a = math.radians(k * 40 - 90)
        p.sign(k + 4, (c[0] + .083 * math.cos(a), c[1] + .083 * math.sin(a)), .013, .0014, k * 40)
    brush(p, (w * .50, h * .97), -14, .165, .0026), brush(p, (w * .50, h * .97), 14, .165, .0026, bend=-.10)
    for q in (-1, 1):
        p.sign(0, (w * (.5 + q * .30), h * .09), .034, .0024), p.sign(0, (w * (.5 + q * .26), h * .72), .030, .0022)


def d_haunch(p, w, h):
    for i, (x, y, a, l) in enumerate(((.50, .97, 0, .22), (.42, .66, -22, .16), (.60, .62, 20, .17), (.50, .36, -4, .13))):
        brush(p, (w * x, h * y), a, l, .0026, bend=.12 * (-1) ** i)
    t = np.linspace(0, 1, 60)
    for z in (0, .009):
        p.line(np.stack([w * (.05 + .90 * t), h * (.68 + .06 * np.sin(math.pi * t)) + z], 1), .0024 if z == 0 else .0010)


def d_brow(p, w, h):
    """A flame, and in it a ball: the sign such foxes carry."""
    for q, big in ((1, 1.), (-1, 1.), (1, .55), (-1, .55)):
        t = np.linspace(0, 1, 40)
        x = w / 2 + q * big * w * .27 * np.sin(np.pi * t ** .75) * (1 - .15 * t)
        p.line(np.stack([x, h * (.10 + .84 * t) if big == 1 else h * (.24 + .54 * t)], 1), .0030 if big == 1 else .0014)
    p.fill(np.stack([w / 2 + .0135 * np.cos(np.linspace(0, 6.283, 24)), h * .40 + .0135 * np.sin(np.linspace(0, 6.283, 24))], 1))
    p.ring((w / 2, h * .40), .021, .0016)


def plate_(d, a, x, y):
    """Blue on white, on the piece the spell never found: the hen from the bottom of the arch-mage's breakfast plate. x, y: from the piece's middle."""
    p = Pen(.36, .36, 1800)
    c, l = np.array([.18, .18]), .150
    P = np.array(list(HEN_UP) + list(HEN_LOW)[::-1])
    p.fill(np.stack([c[0] + (P[:, 0] - .5) * l, c[1] - (P[:, 1] - .52) * l], 1))
    at = lambda u, h: (c[0] + (u - .5) * l, c[1] - (h - .52) * l)
    e = at(.80, .77)
    p.d.ellipse([(e[0] - .0035) * p.k, (e[1] - .0035) * p.k, (e[0] + .0035) * p.k, (e[1] + .0035) * p.k], fill=0)
    for z in (1., .62):
        t = np.linspace(.1, math.pi * 1.25, 24)
        p.line([at(.40 + .17 * z * math.cos(q), .36 - .11 * z * math.sin(q)) for q in t], .0024, fill=0)
    for q in (.42, .56):                                                                     # its legs run
        p.line([at(q, .11), at(q + .05, .0), at(q + .12, .0)], .0040), p.line([at(q + .05, .0), at(q, -.03)], .0030)
    for y0, w in ((.100, .0050), (.109, .0014), (-.094, .0014), (-.103, .0050)):
        p.line([(0, c[1] + y0), (.36, c[1] + y0)], w)
    return p.see(x + c[0], y + c[1], .0004)


def ball(S):
    """The star: light that turns slowly in itself, white where it is thickest."""
    s, u, v, w, h, _ = S.at("star", 6)
    a, b = u / w * 2 * math.pi, v / h
    q = np.sin(a * 2 + 9 * b + 1.6 * S.n[2][s]) + .8 * np.sin(a - 14 * b + 1.2 * S.n[2][s] + 2) + .5 * S.n[1][s]
    k = ss(-1.2, 1.7, q)
    g = lerp(SINK * .9, CORE * .72, (k ** 1.9)[..., None])
    S.put(s, lerp(SINK * 1.4, CORE, (k ** 1.5)[..., None]), .25, 0, .0006 * k, g)


def veils(out):
    """What the tails are made of. veil: a whole brush lying along the picture, root on the left: streaks that run out from its middle to its outline, a breath of light inside, a bright broken outline, the tip nearly white.
    wisp: one lock of the same light, its root above."""
    N = SOFT["px"]
    A, C, G_ = np.zeros((N, N), "f4"), np.zeros((N, N, 3), "f4") + GLOW, np.zeros((N, N, 3), "f4")
    def place(name):
        r = SOFT["rect"][name]
        x, y, w, h = r[:4]
        v, u = np.mgrid[0:h, 0:w].astype("f4")
        u, v = (u + .5) / w, (v + .5) / h
        if len(r) == 5:
            u, v = v, u
        return (slice(y, y + h), slice(x, x + w)), u, v, len(r) == 5
    for i, name in enumerate(VEILS):
        s, u, v, turned = place(name)
        q = 2 * v - 1
        # hair: noise drawn out along lines that leave the middle and lean to the tip
        grid = [noise((512, 2048), a, 60 + 7 * i + j, (1, 1)) for j, a in enumerate((5, 14, 44))]
        lean = u * 2.0 - .74 * np.abs(q) ** .55 - .04 * q                                      # stays the same along one hair: along the middle they lie with it, and lean out towards the edge
        side = np.sign(q)
        def along(n, a, b):
            y, x = ((lean * a + side * .31 + 1) % 1 * 511).astype(int), ((np.abs(q) * b + u * .10 + side * .23 + 1) % 1 * 2047).astype(int)
            return n[y, x]
        hair = .55 * along(grid[0], 7.0, .05) + .45 * along(grid[1], 7.0, .06)
        lock = along(grid[2], 5.0, .04)
        edge = np.abs(q) + .050 * lock + .035 * hair                                           # its outline is ragged: locks end at different places
        body = ss(1.02, .86, edge)
        rim = np.exp(-((edge - .86) / .085) ** 2)
        tip = ss(.60, .93, u)
        root = ss(.0, .05, u)
        fade = ss(1.0, .985, u)
        streak = ss(.25, 1.5, hair + .35 * lock)
        core = np.exp(-(q / .10) ** 2) * ss(.75, .30, u)                                      # a thread of light down the middle of its first half
        a = body * (.10 + .34 * streak + .10 * tip) + rim * (.26 + .30 * ss(-.6, 1.2, hair)) + body * tip * (.04 + .36 * streak) + .30 * core
        a = np.clip(a, 0, .97) * root * fade * (1 - .92 * ss(.62, .90, u))                     # its body goes out before the end: the tip is hair and nothing else
        bright = np.clip(.30 * streak + .45 * rim + .42 * tip + .30 * core, 0, 1)
        c = lerp(lerp(SINK * 1.25, GLOW, np.clip(.25 + bright + .4 * u, 0, 1)[..., None]), CORE, (bright ** 1.6 * (.35 + .65 * tip))[..., None])
        A[s], C[s], G_[s] = a, lerp(c, CORE, .15), c * (.18 + .30 * bright + .22 * tip)[..., None]
    for i, name in enumerate(WISPS):
        s, u, v, turned = place(name)
        r = np.random.default_rng(90 + i)
        a = np.zeros(u.shape, "f4")
        for _ in range(11):
            x0, x1, x2, l, w = r.uniform(.30, .70), r.uniform(-.16, .16), r.uniform(-.20, .20), r.uniform(.60, .97), r.uniform(.010, .026)
            t = v / l
            a = np.maximum(a, np.exp(-((u - x0 - x1 * t - x2 * t * t * r.uniform(.4, 1)) / (w * (1.05 - .75 * t.clip(0, 1)))) ** 2) * ss(1., .80, t) * ss(0, .05, v) * r.uniform(.5, .95))
        k = ss(.1, 1., v)
        white = i > 2                                                                       # the last three: the tips, brightest of all
        c = lerp(lerp(GLOW if white else SINK * 1.6, GLOW, ss(0, .35, v)[..., None]), CORE, ((ss(0, .55, v) if white else k ** 1.6 * .7))[..., None])
        A[s], C[s], G_[s] = a, c, c * ((.40 + .50 * k) if white else (.22 + .34 * k))[..., None]
    q = np.dstack([to_srgb(C) * 255, A * 255]).clip(0, 255)
    q[..., 3] = (np.round(q[..., 3] / 8) * 8).clip(0, 255)
    q[..., :3] = (np.round(q[..., :3] / 8) * 8).clip(0, 252) * (q[..., 3:] > 0) + (q[..., 3:] == 0) * np.array([160, 143, 255])
    Image.fromarray(q.astype("u1")).save(f"{out}/armour_l2_soft.png", optimize=True)
    save_rgb((G_ * (A > .004)[..., None]).clip(0, 1), f"{out}/armour_l2_soft_glow.png", 512)


def main(out):
    os.makedirs(f"{out}/armour", exist_ok=True)
    A = ATLAS
    horse.pottery = plate_
    S = horse.Sheet({"armour": A}, "armour", out)
    horse.bands(S), horse.inside(S)
    for k, d in dict(croup=d_croup, bladeL=d_blade, bladeR=d_blade, haunchL=d_haunch, haunchR=d_haunch, brow=d_brow).items():
        horse.plate(S, k, d)
    horse.stone(S, "kite", 5)
    horse.tile(S, "tile_clasp", (0, 5, 9))
    s, U, *_ = S.at("spot", 5)                                                              # what is only remembered shines faintly: the signs that hold stay the brightest
    S.put(s, np.ones(U.shape + (3,), "f4") * GLOW * .8, .5, 0, 0, np.ones(U.shape + (3,), "f4") * lerp(CORE, GLOW, .85) * .40 * (.8 + .2 * S.n[2][s].clip(-1, 1))[..., None])
    ball(S)
    S.save(out, "l2")
    paintlib.done()
    for a, b in (("", "albedo"), ("_n", "normal"), ("_orm", "orm"), ("_glow", "glow")):
        os.replace(f"{out}/armour/l2{a}.png", f"{out}/armour_l2_{b}.png")
    os.rmdir(f"{out}/armour")
    veils(out)
    paintlib.done()
    print("PAINTED", {q: round(os.path.getsize(f"{out}/armour_l2_{q}.png") / 1e6, 2) for q in ("albedo", "normal", "orm", "glow", "soft", "soft_glow")}, f"picture filled {A['used']:.0%}")


if __name__ == "__main__":
    main(sys.argv[1])
