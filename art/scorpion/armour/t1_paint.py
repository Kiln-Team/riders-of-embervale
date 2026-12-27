# SPDX-License-Identifier: MIT
"""The hide's pictures: python3 -m scorpion.armour.t1_paint OUT (from art/). The horse's own painter does the work (art/model/armours/t1_paint.py: hide, quilt, the beast's face, bone, ivory, rope, wood and iron); here are only the pieces
that the horse doesn't have: the brand over the tail, the beast's own ears, the hole the needle left, and the rawhide on the scorpion's head. Fur and rags are the horse's own picture."""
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

from .sheets import plain, tight  # noqa: E402

D = 524.8770751953125                                                                       # as fine as the horse's
WHOLE = 2048 / D
PIECES = {"rope": (WHOLE, .1163, "rope"), "cord": (WHOLE, .0442, "cord"), "wood": (WHOLE, .1033, "wood"), "toy": (WHOLE, .100, "toy"), "face": (1.86, 1.62, "face"), "hide": (1.08, .74, "hide"), "quilt": (1.00, 1.05, "quilt"), "brand": (.86, .74, "brand"),
          "dark": (.40, .36, "hide"), "quiltpatch": (.36, .34, "hide"), "palate": (.62, .34, "palate"), "jaw": (1.85, .35, "bone"), "rib0": (1.25, .165, "bone"), "rib1": (1.25, .165, "bone"), "tusk": (1.10, .412, "tusk"), "stump": (.90, .36, "stump"),
          "fang": (.90, .2236, "fang"), "tooth": (.45, .158, "tooth"), "claw": (.60, .140, "claw"), "iron": (.90, .24, "iron"), "bit": (.50, .1154, "bit"), "rim": (.50, .040, "rim"), "ear": (.42, .30, "ear"), "hole": (.27, .27, "hole"), "flap": (1.00, .30, "flap"), "flap2": (1.00, .30, "flap")}
ATLAS = tight(PIECES, density=D)
#        sheet: (middle along it, middle down it, half length, half height, how it is cut, what), metres on the sheet
PATCH = {"dark": (.20, .18, .165, .148, 2, "dark"), "quiltpatch": (.18, .17, .148, .140, 5, "quilt"), "brand": (.43, .37, .375, .322, 1, "pale")}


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
    """What killed it came from above: round the hole the skin is dead and dark, cracks run out of it, and what ran down to the nose has dried."""
    from .t1 import HOLE
    h0, h1, half = HOLE
    for name, s, x, y, W, H, turned in m.each("face"):
        a, g = x / W * 84 / 70, (y / H * 2 - 1) * 126
        n0, n1, n2 = (q[s] for q in m.n)
        d, t = np.hypot((a - h0) * .535, (g - h1) / 126 * .30), np.arctan2((g - h1) / 126 * .30, (a - h0) * .535)
        base, rough, metal, h = m.base[s], m.rough[s], m.metal[s], m.H[s] * 1.7                # the same folds on a larger picture: as deep as before
        dead = ss(.115, .045, d + .012 * n1)
        base = mixc(base, C["gum2"] * .8, .78 * dead)
        crack = sum(np.exp(-.5 * ((np.abs((t - c + 9.42478) % 6.28319 - 3.14159) * d + .003 * n2) / .0024) ** 2) * ss(e, e * .6, d) for c, e in ((.5, .12), (1.7, .085), (2.6, .13), (-2.4, .10), (-1.3, .13), (-.4, .08)))
        base = mixc(base, C["burn"], .9 * np.clip(crack, 0, 1))
        run = sum(ss(w, w * .35, np.abs(g - h1 - c - 5 * np.sin(a * 21 + c)) + 1.2 * n2 * .4) * ss(h0 - .02, h0 + .03, a) * ss(e, e - .10, a + .02 * n1) for c, w, e in ((-1, 5.0, .92), (9, 3.0, .70), (-11, 2.6, .60)))
        run = np.clip(run, 0, 1)
        base = mixc(base, C["burn"] * 1.3, .80 * run)
        m.put(s, base, np.clip(rough - .30 * run - .10 * dead, .3, 1), metal, h - .0030 * np.clip(crack, 0, 1) + .0008 * run)
        b = np.abs(g)
        m.ao[s] = 1 - .45 * G(a, .42, .07) * G(b, 62, 20) - .35 * ss(108, 124, b) - .30 * ss(.10, .0, a)
    for name, s, x, y, W, H, turned in m.each("hole"):
        u, v = x / W * 2 - 1, y / H * 2 - 1
        n0, n1, n2 = (q[s] for q in m.n)
        q, t = np.hypot(u, v), np.arctan2(v, u)
        fur = mixc(C["skin"], C["hair"], .34 + .16 * np.sin(t * 41 + 3 * n1))
        base = mixc(fur, C["gum2"] * .8, .80 * ss(1.0, .70, q + .06 * n1))
        torn = ss(.74, .66, q) * ss(.44, .52, q)
        base = mixc(base, C["scar"], .70 * torn * (.6 + .4 * np.sin(t * 19 + 2 * n1)))
        base = mixc(base, C["gum"], .75 * ss(.52, .46, q))
        base = base * (1 - .985 * ss(.47, .36, q))[..., None]
        m.put(s, base, .70 + .28 * ss(.55, .45, q), 0., .0016 * np.sin(t * 23 + 2 * n1) * ss(.4, .6, q) * ss(1, .8, q))
        m.ao[s] = 1 - .9 * ss(.5, .38, q)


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
            # on the tail its length runs along x of the picture: the sign stands upright there, its teeth pointing up
            u, t = (y - cy + dy) / k, -(x - cx + dx) / k
            u, t = u * np.cos(turn) - t * np.sin(turn), u * np.sin(turn) + t * np.cos(turn)
            t = -t + .010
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


def flaps(m):
    """Rawhide, scraped, dried hard and cut with a knife; whipped with sinew along the edge."""
    for name, s, x, y, W, H, turned in m.each("flap"):
        u, v = np.clip(x / W, 0, 1), np.clip(y / H, 0, 1)
        n0, n1, n2 = (q[s] for q in m.n)
        st, f = m.streak[1 if turned else 0][s], m.fine[s]
        e = np.minimum(np.minimum(y, H - y), W - x)
        scar = ss(.94, 1., 1 - np.abs(n1 + .3 * n0) * .55) * ss(-.2, .8, n0)
        c = mixc(C["raw"], C["raw2"] * [.92, 1.05, 1.1], .80 + .28 * n0 + .14 * n1 + .10 * st + .35 * ss(.035, .0, e) + .30 * ss(.25, .0, u))
        c = mixc(c, C["scar"], .16 * scar + .08 * ss(.8, 2, n2)) * .84
        along = np.where(W - x < np.minimum(y, H - y), y, x)
        p = (along / .034) % 1
        stitch = ss(.20, .12, np.abs(p - .5 - (e - .014) * 9)) * ss(.0, .003, e) * ss(.030, .025, e)
        hole = np.exp(-((np.hypot((p - .5) * .034, e - .027)) / .0042) ** 2)
        c = mixc(mixc(c, C["cord"], .92 * stitch), C["dirt"] * .5, .9 * hole)
        h = .0010 * n1 + .0005 * n2 - .0006 * scar + .0030 * stitch - .0030 * hole
        r = np.random.default_rng(3 if name == "flap" else 4)
        for i in range(3 if name == "flap" else 5):                                         # what a claw did to it
            u0, v0, k = r.uniform(.12, .7), r.uniform(.25, .7), r.uniform(-.25, .25)
            t = (u - u0) / .22
            q = np.abs(v - v0 - k * t + .02 * n2) * H
            w = ss(.0065, .002, q) * ss(0, .1, t) * ss(1, .8, t)
            c, h = mixc(c, C["raw2"] * .45, .75 * w), h - .0026 * w
        m.put(s, np.clip(c, 0, 1), np.clip(.62 + .08 * n1 - .06 * stitch, .4, 1), 0., h)
        m.ao[s] = 1 - .35 * hole - .20 * ss(.2, 0, u)


def ears(m):
    for name, s, x, y, W, H, turned in m.each("ear"):
        u, v = np.clip(x / W, 0, 1), np.abs(np.clip(y / H, 0, 1) * 2 - 1)
        n0, n1, n2 = (q[s] for q in m.n)
        st = m.streak[1 if turned else 0][s]
        c = mixc(C["gum2"] * 1.25, C["skin"], np.clip(ss(.20, .80, v) + .45 * ss(.45, .0, u) + .16 * n1, 0, 1))
        vein = ss(.10, .0, np.abs(np.sin((v * 3.2 + .8 * u + .15 * n0) * np.pi))) * ss(.9, .5, v)
        c = mixc(c, C["gum2"], .45 * vein)
        c = mixc(c, C["hair"], .45 * ss(.6, 1, v) * (.5 + .5 * st))
        m.put(s, np.clip(c, 0, 1), .62 + .06 * n1, 0., .0012 * vein + .0006 * st)
        m.ao[s] = 1 - .55 * ss(.45, .0, u) * ss(1, .3, v)


def under(m):
    """The skin the fur grows on: darker, or one sees it as straw between the tufts."""
    for name, s, x, y, W, H, turned in m.each("hide"):
        if name == "hide":
            m.base[s] = mixc(m.base[s], C["skin"] * .8, .55 + 0 * x)


def deeper(m):
    """Shade where one thing lies on the other: the horse's was measured on the model, here it is painted."""
    for name, s, x, y, W, H, turned in m.each("bone"):
        u, v = x / W, y / H
        m.ao[s] = 1 - (.42 * ss(.09, .0, np.minimum(u, 1 - u)) if name == "jaw" else .40 * ss(.16, .0, u) + .12 * ss(.9, 1, u)) - .16 * ss(.12, .02, np.abs(v - .5))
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
    face(m), brand(m), under(m), quilts(m), flaps(m), ears(m)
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
