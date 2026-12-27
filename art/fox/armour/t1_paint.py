# SPDX-License-Identifier: MIT
"""The hide's pictures: python3 -m fox.armour.t1_paint OUT (from art/). The horse's own painter does the work (art/model/armours/t1_paint.py: hide, quilt, the beast's face, bone, ivory, rope, wood and iron); here are only the pieces
that the horse doesn't have: the brand and the beast's own ears (as art/scorpion/armour paints them). Fur and rags are the horse's own picture."""
import os
import sys
from pathlib import Path

import numpy as np
from PIL import Image

ART = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ART / "model")]
import paintlib  # noqa: E402
from armours import t1_paint as horse  # noqa: E402
from armours import t1_plan as plan  # noqa: E402
from armours.t1_paint import C, G, mixc, quilting  # noqa: E402,F401
from paintlib import cells, fractal, noise, normal_png, save_orm, save_rgb, ss  # noqa: E402

from .sheets import plain  # noqa: E402
from .t1_sheet import ATLAS, HEN_HIGH, HEN_LOW, HEN_UP, PATCH  # noqa: E402


class Maps(horse.Maps):
    def __init__(m, A):
        m.A, m.N, m.D = A, A["px"], A["density"]
        n = (m.N, m.N)
        m.ao, m.pos = np.ones(n, "f4"), np.full(n + (3,), 2., "f4")
        m.base, m.rough, m.metal, m.H = np.full(n + (3,), .05, "f4"), np.full(n, .8, "f4"), np.zeros(n, "f4"), np.zeros(n, "f4")
        m.n = [fractal(n, s, k) for s, k in ((220, 1), (60, 2), (14, 3))]
        m.streak = [noise(n, 5, 4, (14, 1)), noise(n, 5, 4, (1, 14))]
        m.fine, m.c, m.crack = noise(n, 2.2, 6), cells(n, 26, 7), cells(n, 90, 8)


def face(m):
    """The beast that hunted her: the folds as deep as on the horse although the picture is larger, and shade where the eyes, the lip and the nape are."""
    for name, s, x, y, W, H, turned in m.each("face"):
        a, b = x / W * 84 / 70, np.abs((y / H * 2 - 1) * 126)
        m.H[s] = m.H[s] * 1.7
        m.ao[s] = 1 - .45 * G(a, .42, .07) * G(b, 62, 20) - .35 * ss(108, 124, b) - .30 * ss(.10, .0, a)


def brand(m):
    """A pale skin with spots, and burnt into it the sign of whoever hunts here: a jaw with three teeth, as on the horse's rump, only that it was put here with a hot iron twice."""
    cx, cy, rx, ry, seed, _ = PATCH["brand"]
    for name, s, x, y, W, H, turned in m.each("brand"):
        n0, n1, n2 = (q[s] for q in m.n)
        st, f = m.streak[1 if turned else 0][s], m.fine[s]
        d, _ = plan.patch("brand", x, y)
        big = paintlib.blur(n0, 3) + .22 * n1
        c = mixc(C["pale"], C["pale2"], .26 + .20 * n1 + .20 * st + .5 * ss(.70, .98, d))
        c = mixc(c, C["spot"], .92 * ss(.80, .94, big + .06 * f) * ss(.55, .70, d))          # the spots stay at the rim: the sign has the middle for itself
        q = .0009 * n1 + .0006 * st
        for dx, dy, k, turn, deep in ((.022, -.012, 2.05, .10, .30), (0, 0, 2.05, 0, 1.)):    # the first try slipped
            u, t = (x - cx + dx) / k, (y - cy + dy) / k                                         # along the flank, and down it: the jaw's teeth point up
            u, t = u * np.cos(turn) - t * np.sin(turn), u * np.sin(turn) + t * np.cos(turn)
            t = t + .010
            j = np.where(t > 0, np.abs(np.hypot(u, t) - .085), np.hypot(np.abs(u) - .085 - .25 * t, np.maximum(-t - .055, 0)))
            j = np.minimum.reduce([j] + [np.hypot(u - e, np.maximum(np.abs(t - .010) - .030, 0)) for e in (-.038, 0, .038)])
            mark = ss(.0135, .0090, j + .0014 * n2) * deep
            c = mixc(c, C["pale"], .75 * deep * ss(.045, .022, j))
            c = mixc(c, C["burn"], .95 * mark + .30 * deep * ss(.022, .010, j))
            q = q - .0036 * mark
        seam = G(d, .99, .030)
        c = mixc(c, C["dirt"], .85 * seam)
        m.put(s, np.clip(c, 0, 1), np.clip(.74 + .06 * n1, .5, 1), 0., q - .0035 * seam + .0020 * G(d, .90, .035) * (.6 + .5 * np.sin(np.arctan2(y - cy, x - cx) * 60)))


def quilts(m):
    """The horse's quilt, but no tear at the edges of the sheet: there it is laid on mirrored, and one would see a face in it."""
    for name, s, x, y, W, H, turned in m.each("quilt"):
        n0, n1, n2 = (q[s] for q in m.n)
        f = m.fine[s]
        puff, seam = quilting(x, y, n0)
        weave = np.sin(x * 2 * np.pi / .0032) * np.sin(y * 2 * np.pi / .0032)
        base = C["quilt"] * (.80 + .42 * puff + .10 * n1 + .08 * f)[..., None]
        base = mixc(mixc(base, C["seam"], .85 * seam), C["stuff"], .20 * ss(.5, 1.6, n1) * puff)
        away = ss(.05, .16, np.minimum(np.minimum(x, W - x), np.minimum(y, H - y)))
        rip = ss(1.45, 1.75, n1 + .35 * n2) * ss(.2, .5, puff) * away
        base = mixc(mixc(base, C["raw2"] * .7, .35 * ss(.6, 1.8, n0)), C["stuff"] * (1 + .25 * f[..., None]), rip)
        m.put(s, np.clip(base, 0, 1), .88 + .04 * n1, 0., .0085 * puff - .0015 * seam + .00025 * weave + .0018 * rip * f)


def ears(m):
    for name, s, x, y, W, H, turned in m.each("ear"):
        u, v = np.clip(x / W, 0, 1), np.abs(np.clip(y / H, 0, 1) * 2 - 1)
        n0, n1, n2 = (q[s] for q in m.n)
        st = m.streak[1 if turned else 0][s]
        c = mixc(C["gum2"] * 1.7, C["skin"], np.clip(ss(.20, .80, v) + .45 * ss(.45, .0, u) + .16 * n1, 0, 1))
        vein = ss(.10, .0, np.abs(np.sin((v * 3.2 + .8 * u + .15 * n0) * np.pi))) * ss(.9, .5, v)
        c = mixc(c, C["gum2"], .45 * vein)
        c = mixc(c, C["hair"], .45 * ss(.6, 1, v) * (.5 + .5 * st))
        m.put(s, np.clip(c, 0, 1), .62 + .06 * n1, 0., .0012 * vein + .0006 * st)
        m.ao[s] = 1 - .55 * ss(.45, .0, u) * ss(1, .3, v)


def hen(m):
    """The toy: lime white, a red comb, a yellow beak, a blue wing with dots, a tail of three colours; worn at the edges where it was bitten and carried."""
    col = lambda *q: np.array(q, "f4")
    white, red, blue, gold, black, wood = col(.86, .80, .66), col(.72, .10, .06), col(.05, .30, .42), col(.90, .52, .06), col(.03, .025, .02), col(.42, .27, .13)
    for name, s, x, y, W, H, turned in m.each("hen"):
        n0, n1, n2 = (q[s] for q in m.n)
        st, f = m.streak[1 if turned else 0][s], m.fine[s]
        u, h = x / W + .004 * n1, (1 - y / H) * HEN_HIGH + .004 * n1
        up, low = np.interp(u, *np.array(HEN_UP).T), np.interp(u, *np.array(HEN_LOW).T)
        rim = np.minimum(np.minimum(up - h, h - low), np.minimum(u, 1 - u))
        c = np.broadcast_to(white, u.shape + (3,)).copy()
        soft = lambda q, w=.008: ss(-w, w, q)
        for i, k in enumerate((red, gold, blue)):                                             # the tail, feather beside feather
            a = np.arctan2(h - .38, .30 - u)
            c = mixc(c, k, soft(.235 - u) * soft(h - .47 - .25 * u) * soft(a - (.72 + .28 * i), .03) * soft(1.02 + .28 * i - a, .03) if i else soft(.235 - u) * soft(h - .47 - .25 * u) * soft(1.02 - a, .03))
        w = np.hypot((u - .40) / .185, (h - .325) / .115)                                     # the wing: a drop, dots along its edge, three strokes
        c = mixc(c, blue, soft(1 - w, .04))
        c = mixc(c, white, soft(.055 - np.abs(w - .80), .02) * soft(np.cos(np.arctan2(h - .325, (u - .40) * .62) * 11) - .1, .15))
        for i in range(3):
            c = mixc(c, gold, soft(.012 - np.abs(h - .325 - .038 * (i - 1) - .25 * (u - .40) ** 2), .004) * soft(.085 - np.abs(u - .40), .01))
        for i in range(9):                                                                   # red specks on its breast
            q, z = .60 + .045 * (i % 3) + .02 * (i // 3 % 2), .24 + .085 * (i // 3) + .012 * (i % 2)
            c = mixc(c, red, soft(.013 - np.hypot(u - q, h - z), .004))
        c = mixc(c, red, soft(h - .865 - .02 * np.sin(u * 60)) * soft(u - .62))               # comb, wattle, beak, eye
        c = mixc(c, red, soft(.055 - np.hypot((u - .825) * 1.1, h - .525), .006))
        c = mixc(c, gold, soft(u - .885, .006))
        c = mixc(c, black, soft(.030 - np.hypot(u - .795, h - .770), .005))
        c = mixc(c, white, soft(.010 - np.hypot(u - .803, h - .780), .004))
        worn = ss(.030, .004, rim + .012 * n1 + .010 * n2) * .9
        worn = np.maximum(worn, .8 * ss(1.25, 1.6, n1 + .5 * st + .25 * f))
        c = mixc(c * (.90 + .10 * n0 + .05 * st)[..., None], wood * (1 + .25 * st)[..., None], np.clip(worn, 0, 1))
        c = mixc(c, C["dirt"], .22 * ss(.2, 1.6, n0))
        m.put(s, np.clip(c, 0, 1), np.clip(.50 + .30 * worn + .05 * n1, .3, 1), 0., -.0012 * worn + .0004 * st)
        m.ao[s] = 1 - .25 * ss(.05, .0, rim)


def deeper(m):
    """Shade where one thing lies on the other: the horse's was measured on the model, here it is painted."""
    for name, s, x, y, W, H, turned in m.each("bone"):
        u, v = x / W, y / H
        m.ao[s] = 1 - .42 * ss(.09, .0, np.minimum(u, 1 - u)) - .16 * ss(.12, .02, np.abs(v - .5))
    for k in ("tusk", "stump", "fang", "tooth", "claw"):
        for name, s, x, y, W, H, turned in m.each(k):
            m.ao[s] = 1 - .50 * ss(.16, .0, x / W)
    for name, s, x, y, W, H, turned in m.each("palate"):
        m.ao[s] = .55 + .35 * ss(.1, .9, x / W)


def main(out):
    plan.PATCH.clear()
    plan.PATCH.update({k: [v] for k, v in PATCH.items()})
    m = Maps(ATLAS)
    deeper(m)
    horse.paint_hides(m), horse.paint_head(m), horse.paint_bone(m), horse.paint_rest(m)
    face(m), brand(m), quilts(m), ears(m), hen(m)
    ao = np.clip(m.ao, 0, 1)
    m.base = m.base * (.42 + .58 * ss(.0, .9, ao))[..., None]
    f = lambda k: f"{out}/armour_t1_{k}.png"
    save_rgb(np.clip(m.base, 0, 1), f("albedo")), save_orm(ao, np.clip(m.rough, .05, 1), np.clip(m.metal, 0, 1), f("orm"), 1024), normal_png(m.H, m.D, f("normal"))
    paintlib.done()
    for q, rest in (("albedo", (128, 128, 128)), ("normal", (128, 128, 255)), ("orm", (255, 128, 128))):
        plain(ATLAS, f(q), rest)
    horse.fewer(f("albedo"), 3), horse.fewer(f("orm"), 3)
    fine = np.asarray(Image.open(f("normal"))).astype("f4")                                 # the relief gets what is left of 7 MB with the horse's fur
    for step in (2, 3, 4, 5, 6, 8):
        Image.fromarray(np.round(np.clip(np.round((fine - 127.5) / step) * step + 127.5, 0, 255)).astype("u1")).save(f("normal"), optimize=True)
        if os.path.getsize(f("normal")) < 3.2e6:
            break
    print("relief in steps of", step)
    print("PAINTED", {q: round(os.path.getsize(f(q)) / 1e6, 2) for q in ("albedo", "normal", "orm")}, f"picture filled {ATLAS['used']:.0%}")


if __name__ == "__main__":
    main(sys.argv[1])
