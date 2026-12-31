# SPDX-License-Identifier: MIT
"""The hide's pictures: python3 -B -m salamander.armour.t1_paint OUT (from art/). The horse's own painter does the work (hide, quilt, the beast's face, bone, ivory, rope, wood); here are only the pieces the horse doesn't have: the two
pelts with their patches and burnt holes, the black flaps at the neck, and what still glows along the burnt edges. Fur is the horse's own picture."""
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
from armours.t1_paint import C, G, mixc, quilting  # noqa: E402
from croc.armour import t1_paint as croc  # noqa: E402
from croc.armour.sheets import plain  # noqa: E402
from paintlib import normal_png, save_orm, save_rgb, ss  # noqa: E402

from . import body  # noqa: E402
from .pelt import BRAND, Pelt  # noqa: E402
from .t1_sheet import ATLAS  # noqa: E402

COAL, ASH = np.array([.012, .010, .009]), np.array([.20, .185, .17])


def pelts(m, glow):
    f = body.flesh()
    T = body.Lay(f).trunk
    for name, s, x, y, W, H, turned in m.each("pelt"):
        p = Pelt(T, f, name)
        z, a = p.Z0 - x / W * (p.Z0 - p.Z1), (y / H - .5) * 2 * p.WIDE
        n0, n1, n2 = (q[s] for q in m.n)
        st, fine = m.streak[1 if turned else 0][s], m.fine[s]
        i, e, j = p.patch(z, a)
        kind = np.array([q[2] for q in p.seeds])[i]
        base, rough, h = mixc(C["skin"], C["hair"], .30 + .22 * st + .10 * n1), np.full(z.shape, .86, "f4"), .0012 * st
        for k in ("pale", "dark", "raw", "quilt"):
            on = kind == k
            if not on.any():
                continue
            if k == "pale":
                c = mixc(C["pale"], C["pale2"], .28 + .20 * n1 + .22 * st + .5 * ss(.05, .0, e))
                c = mixc(c, C["spot"], .92 * ss(.62, .78, paintlib.blur(n0, 3) + .22 * n1 + .06 * fine) * ss(.07, .04, e))
                r, q = .74 + .06 * n1, .0009 * n1 + .0006 * st
                if name == "pelt1":                                                         # the hunters' sign, burnt in twice: the first try slipped
                    for dz, da, turn, deep in ((.020, -.012, .10, .30), (0, 0, 0, 1.)):
                        u, t = -(z - BRAND[0] + dz) / BRAND[2], -(a - BRAND[1] + da) / BRAND[2]
                        u, t = u * np.cos(turn) - t * np.sin(turn), u * np.sin(turn) + t * np.cos(turn) - .012
                        d = np.where(t > 0, np.abs(np.hypot(u, t) - .085), np.hypot(np.abs(u) - .085 - .25 * t, np.maximum(-t - .055, 0)))
                        d = np.minimum.reduce([d] + [np.hypot(u - o, np.maximum(np.abs(t - .010) - .030, 0)) for o in (-.038, 0, .038)])
                        mark = ss(.0145, .0095, d + .0014 * n2) * deep
                        c = mixc(mixc(c, C["pale"], .75 * deep * ss(.045, .022, d)), C["burn"], np.clip(.95 * mark + .30 * deep * ss(.022, .010, d), 0, 1))
                        q = q - .0036 * mark
            elif k == "dark":
                fold = ss(.05, .0, np.abs(n1 + .3 * n0))
                c = mixc(mixc(C["dark"], C["dark2"], .30 + .26 * n0 + .16 * n1 + .5 * ss(.05, .0, e)), C["scar"], .30 * fold * ss(-.2, .8, n0))
                r, q = .60 + .08 * n1, .0013 * n1 + .0006 * n2 - .0012 * fold
            elif k == "raw":
                scar = ss(.94, 1., 1 - np.abs(n1 + .3 * n0) * .55) * ss(-.2, .8, n0)
                c = mixc(mixc(C["raw"], C["raw2"], .32 + .30 * n0 + .16 * n1 + .5 * ss(.05, .0, e)), C["scar"], .55 * scar)
                r, q = .66 + .08 * n1, .0011 * n1 + .0005 * n2 - .0010 * scar
            else:
                puff, seam = quilting(x, y, n0, .070)
                c = mixc(mixc(C["quilt"] * 1.25, C["stuff"], .22 * puff), C["seam"], .75 * seam) * (1 + .10 * n1 + .10 * fine)[..., None]
                r, q = .86 + 0 * x, .0050 * puff + .0003 * fine
            w = on.astype("f4")
            base, rough, h = base * (1 - w[..., None]) + np.clip(c, 0, 1) * w[..., None], np.where(on, r, rough), np.where(on, q, h)
        seam = np.exp(-(e / .0045) ** 2)                                                    # where two hides meet
        base, h = mixc(base, C["dirt"], .85 * seam), h - .0040 * seam + .0022 * np.exp(-((e - .012) / .006) ** 2)
        hole = p.free(z, a)                                                                 # what the salamander burnt: brown, black, grey ash, and the very edge still glows
        door = p.edge(a) - z if name == "pelt1" else 9 + 0 * z
        q = np.minimum(hole, door) + .008 * n1 + .004 * n2
        base = mixc(base, C["burn"], .80 * ss(.090, .040, q))
        base = mixc(base, COAL, .97 * ss(.050, .024, q))
        base = mixc(base, ASH, .55 * ss(.026, .016, q) * ss(.2, 1.1, n2 + .5 * n1))
        crackle = ss(.10, .02, np.abs(n2 + .4 * n1))
        h = h - .0016 * crackle * ss(.06, .03, q) + .0030 * ss(.022, .012, q)
        rough = np.where(q < .05, .92, rough)
        m.put(s, np.clip(base, 0, 1), np.clip(rough, .4, 1), 0., h)
        d = np.minimum(hole, door)
        glow[s] = np.maximum(glow[s], ss(.021, .012, d + .004 * n1) * ss(-.5, .7, n1 + .5 * n2) + .55 * crackle * ss(.036, .018, d + .006 * n1) * ss(-.1, .9, n1))
    for name, s, x, y, W, H, turned in m.each("flap"):
        n0, n1, n2 = (q[s] for q in m.n)
        st = m.streak[1 if turned else 0][s]
        u, v = np.clip(x / W, 0, 1), np.abs(y / H * 2 - 1)
        k = np.clip(u + .10 * n1 + .25 * v ** 3, 0, 1)
        c = mixc(mixc(mixc(C["skin"], C["raw2"], .35 + .2 * st), C["burn"], ss(.05, .35, k)), COAL, .97 * ss(.25, .60, k))
        c = mixc(c, ASH, .60 * ss(.70, .95, k) * ss(-.2, .8, n2 + .4 * n1))
        crackle = ss(.12, .02, np.abs(n2 + .4 * n1))
        m.put(s, np.clip(c, 0, 1), .90 + 0 * u, 0., .0010 * n1 - .0018 * crackle * ss(.2, .6, k))
        glow[s] = ss(.90, .985, np.maximum(u + .03 * n1, v + .03 * n1 - .02)) * ss(-.5, .6, n1 + .5 * n2) * ss(.12, .40, u) + .50 * crackle * ss(.45, .85, k) * ss(-.2, .8, n1)
    for name, s, x, y, W, H, turned in m.each("char"):
        n1, n2 = m.n[1][s], m.n[2][s]
        m.put(s, np.clip(mixc(COAL + 0 * x[..., None], ASH, .5 * ss(.3, 1.2, n2)), 0, 1), .92, 0., .0012 * n2)
        glow[s] = .70 * ss(.3, 1.3, n1 + .5 * n2)


def nose(m):
    """Wet and black, two holes in it near the middle: from the saddle one looks right at them."""
    for name, s, x, y, W, H, turned in m.each("face"):
        a, b = x / W * 84 / 70, np.abs(y / H * 2 - 1) * 126
        k = np.maximum(np.cos(np.clip((a - 1) * 5, 0, 1) * np.pi / 2), 0) ** .8                 # the model's own measure across the nose
        on = ss(.985, 1.02, a) * ss(80, 62, b)
        hole = ss(1.0, .55, np.hypot((k - .74) / .115, (b - 27) / 10.5)) * (a > 1)
        rim = np.exp(-((np.hypot((k - .74) / .115, (b - 27) / 10.5) - 1.25) / .28) ** 2) * (a > 1)
        base = m.base[s] * (1 + .55 * on)[..., None]
        base = mixc(base, C["gum"], .30 * rim * on)
        m.base[s], m.rough[s] = mixc(base, C["dirt"] * .08, .98 * hole), np.where(on > .5, .36 + .3 * hole, m.rough[s])
        m.ao[s] = m.ao[s] * (1 - .8 * hole)


HOT = np.array([[0, 0, 0], [.22, .012, .0], [.70, .085, .006], [1., .30, .035], [1., .55, .14]])


def main(out):
    plan.PATCH.clear()
    m = croc.Maps(ATLAS)
    glow = np.zeros((m.N, m.N), "f4")
    croc.deeper(m)
    horse.paint_hides(m), horse.paint_head(m), horse.paint_bone(m), horse.paint_rest(m)
    croc.face(m), croc.quilts(m), croc.ears(m), nose(m), pelts(m, glow)
    ao = np.clip(m.ao, 0, 1)
    m.base = m.base * (.42 + .58 * ss(.0, .9, ao))[..., None]
    f = lambda k: f"{out}/armour_t1_{k}.png"
    save_rgb(np.clip(m.base, 0, 1), f("albedo")), save_orm(ao, np.clip(m.rough, .05, 1), np.clip(m.metal, 0, 1), f("orm"), 1024), normal_png(m.H, m.D, f("normal"))
    save_rgb(np.stack([np.interp(np.clip(glow, 0, 1), np.linspace(0, 1, 5), HOT[:, c]) for c in range(3)], -1), f("glow"), 512)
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
    print("PAINTED", {q: round(os.path.getsize(f(q)) / 1e6, 2) for q in ("albedo", "normal", "orm", "glow")}, f"picture filled {ATLAS['used']:.0%}")


if __name__ == "__main__":
    main(sys.argv[1])
