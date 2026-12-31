# SPDX-License-Identifier: MIT
"""The hide's pictures: python3 -B -m gryphon.armour.t1_paint OUT (from art/). The horse's own painter does the work (rope, bone, ivory, the colours of all hides: art/model/armours/t1_paint.py); here are only the pieces the horse
doesn't have: the giant's glove, the hood and the sleeves with their patches (hide.py says where), straps, the bells and the feathers of the lure. Fur is the horse's own picture."""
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

from . import hide  # noqa: E402
from .t1_sheet import ATLAS  # noqa: E402

TORN = np.array([.52, .36, .23])                                                            # leather where it is freshly torn


def sign(u, t):
    """The hunters' sign: a jaw with three teeth (as on the horse's rump); how far a place is from its lines."""
    d = np.where(t > 0, np.abs(np.hypot(u, t) - .085), np.hypot(np.abs(u) - .085 - .25 * t, np.maximum(-t - .055, 0)))
    return np.minimum.reduce([d] + [np.hypot(u - o, np.maximum(np.abs(t - .010) - .030, 0)) for o in (-.038, 0, .038)])


def folds(x, y, n, at, wide, deep, count=5):
    """Creases across a finger where it bends."""
    k = G(x, at, wide)
    w = np.sin((x + .012 * np.sin(y * 9 + 1) + .008 * n) / wide * count)
    return deep * k * (np.abs(w) ** .6 - .6), k * ss(.45, .05, np.abs(w))


def leather(m):
    for name, s, x, y, W, H, turned in m.each("leather"):
        q = y if name == "sleeve" else y - H / 2
        n0, n1, n2 = (k[s] for k in m.n)
        st, fine = m.streak[1 if turned else 0][s], m.fine[s]
        c1, c2, _ = (k[s] for k in m.crack)
        i, e, j = hide.patch(name, x, q)
        kind = hide.kinds(name)[i]
        base, rough, h = mixc(C["skin"], C["hair"], .30 + .22 * st + .10 * n1), np.full(x.shape, .86, "f4"), .0012 * st
        tone = 1 + .16 * np.sin(i * 2.4 + 1)                                                  # no two hides quite alike
        grain = np.minimum(c2 - c1, .5)                                                     # fine cells, as thick leather has
        for k in ("pale", "dark", "raw", "quilt"):
            on = kind == k
            if not on.any():
                continue
            if k == "pale":
                c = mixc(C["pale"], C["pale2"], .28 + .20 * n1 + .22 * st + .5 * ss(.05, .0, e))
                c = mixc(c, C["spot"], .92 * ss(.62, .78, paintlib.blur(n0, 3) + .22 * n1 + .06 * fine) * ss(.07, .04, e))
                r, p = .74 + .06 * n1, .0009 * n1 + .0006 * st
            elif k == "dark":
                line = ss(.05, .0, np.abs(n1 + .3 * n0))
                c = mixc(mixc(C["dark"] * 1.15, C["dark2"], .30 + .26 * n0 + .16 * n1 + .5 * ss(.05, .0, e)), C["scar"], .30 * line * ss(-.2, .8, n0))
                r, p = .56 + .08 * n1, .0011 * n1 + .0016 * grain - .0012 * line
            elif k == "raw":
                scar = ss(.94, 1., 1 - np.abs(n1 + .3 * n0) * .55) * ss(-.2, .8, n0)
                c = mixc(mixc(C["raw"], C["raw2"], .32 + .30 * n0 + .16 * n1 + .5 * ss(.05, .0, e)), C["scar"], .55 * scar)
                r, p = .62 + .08 * n1, .0010 * n1 + .0014 * grain - .0010 * scar
            else:
                puff, seam = quilting(x, q, n0, .070)
                c = mixc(mixc(C["quilt"] * 1.25, C["stuff"], .22 * puff), C["seam"], .75 * seam) * (1 + .10 * n1 + .10 * fine)[..., None]
                r, p = .86 + 0 * x, .0050 * puff + .0003 * fine
            c = c * tone[..., None]
            if name == hide.BRAND[0] and k == "pale":                                       # burnt in twice: the first try slipped
                for dx, dy, turn, deep in ((.020, -.012, .10, .30), (0, 0, 0, 1.)):
                    u, t = -(q - hide.BRAND[2] + dy) / hide.BRAND[3], -(x - hide.BRAND[1] + dx) / hide.BRAND[3]
                    u, t = u * np.cos(turn) - t * np.sin(turn), u * np.sin(turn) + t * np.cos(turn) + .010
                    d = sign(u, t)
                    mark = ss(.0145, .0095, d + .0014 * n2) * deep
                    c = mixc(mixc(c, C["pale"], .75 * deep * ss(.045, .022, d)), C["burn"], np.clip(.95 * mark + .30 * deep * ss(.022, .010, d), 0, 1))
                    p = p - .0036 * mark
            w = on.astype("f4")
            base, rough, h = base * (1 - w[..., None]) + np.clip(c, 0, 1) * w[..., None], np.where(on, r, rough), np.where(on, p, h)
        ao = np.ones(x.shape, "f4")
        seam = np.exp(-(e / .0045) ** 2)                                                    # where two hides meet, the one over the other
        base, h = mixc(base, C["dirt"], .85 * seam), h - .0044 * seam + .0026 * np.exp(-((e - .013) / .007) ** 2)
        ao = ao * (1 - .35 * ss(.018, .0, e))
        crease = 0 * x
        if name == "leg":                                                                   # the knee, the groin, and what slid down to the hock
            for at, wide, deep in ((.56, .10, .0046), (.86, .07, .0040), (.10, .06, .0030)):
                a, b = folds(x, q, n1, at, wide, deep)
                h, crease = h + a, np.maximum(crease, b)
            wear = G(x, .56, .10) * ss(.26, .10, np.abs(q - .30))                                 # bald and bright over the knee
            base = mixc(base, C["scar"] * .8, .42 * wear * ss(-.6, .9, n1))
        elif name == "tail":
            a, crease = folds(x, q, n1, .26, .22, .0034, 8)
            h = h + a
        elif name == "digit":
            for at, wide in ((.16, .05), (.34, .05), (.47, .03)):
                a, b = folds(x, q, n1, at, wide, .0050, 4)
                h, crease = h + a, np.maximum(crease, b)
            base = mixc(base, C["dark2"] * .6, .55 * ss(.36, .52, x))                         # the tip is greasy: the giant was no clean eater
            rough = rough - .18 * ss(.36, .52, x)
        elif name == "tip":
            a, crease = folds(x, q, n1, .10, .05, .0040, 4)
            h = h + a
            base = mixc(base, C["scar"] * .7, .40 * G(x, .27, .05) * ss(-.5, 1, n1))
        elif name == "hood":
            y_ = np.abs(q)
            hole, out = hide.eyehole(x, q), hide.hood_edge(x, q)
            for k_, (a0, b0, a1, b1, w0) in enumerate(((.195, .232, .335, .175, 1.), (.200, .262, .372, .232, 1.15), (.192, .292, .330, .298, .8))):      # three claws at once; this is how it got the holes
                t = np.clip(((x - a0) * (a1 - a0) + (y_ - b0) * (b1 - b0)) / ((a1 - a0) ** 2 + (b1 - b0) ** 2), 0, 1)
                d = np.hypot(x - a0 - t * (a1 - a0), y_ - b0 - t * (b1 - b0) - .010 * np.sin(t * 3.1)) + .0012 * n2
                w_ = .0062 * w0 * (1 - .80 * t)
                base = mixc(mixc(base, TORN, .80 * ss(w_ + .008, w_ + .002, d)), C["dirt"] * .5, .96 * ss(w_ + .001, w_ - .002, d))
                h = h + .0026 * np.exp(-((d - w_ - .003) / .003) ** 2) - .0050 * ss(w_ + .001, w_ - .002, d)
            base = mixc(base, TORN, .75 * ss(.013, .004, hole + .004 * n1))
            base = mixc(base, C["dirt"], .35 * ss(.030, .0, out))
            ao = ao * (1 - .30 * ss(.05, .0, out))
            sun = G(q, 0, .09) * ss(.10, .30, x)                                              # bleached along the middle
            base = mixc(base, C["scar"], .16 * sun * ss(-.5, 1, n0))
        elif name == "sleeve":
            fore = ss(.030, .0, x) + ss(.05, .0, q)
            base = mixc(base, C["scar"] * .75, np.clip(.35 * fore * ss(-.6, .9, n1), 0, 1))           # rubbed where the wind meets it
        if name in hide.END:
            edge = hide.END[name] - x
            base = mixc(base, TORN, .70 * ss(.030, .008, edge + .006 * n1))
            ao = ao * (1 - .25 * ss(.12, .04, edge) * ss(.03, .05, edge))
        base = mixc(base, C["dirt"], .55 * crease)
        base = mixc(base, C["dirt"], .30 * ss(.4, 1.6, n0 + .4 * n1))                         # years of a giant's hands
        m.put(s, np.clip(base, 0, 1), np.clip(rough, .38, 1), 0., h)
        m.ao[s] = np.clip(ao * (1 - .35 * crease), 0, 1)


def small(m):
    for name, s, x, y, W, H, turned in m.each("strap"):
        n0, n1, n2 = (k[s] for k in m.n)
        e = np.minimum(y, H - y)
        c = mixc(C["raw"], C["raw2"], .45 + .3 * n0 + .2 * n1)
        if name == "flap":                                                                  # one sees its rough side
            c = mixc(TORN * .50, TORN * .95, np.clip(.25 + .35 * n1 + .3 * m.streak[0][s] + .5 * ss(.75, .98, x / W + .05 * n1), 0, 1))
        m.put(s, np.clip(mixc(c, C["scar"], .30 * ss(.010, .002, e)), 0, 1), .62 + .06 * n1, 0., .0010 * n1 + .0006 * np.minimum(m.crack[1][s] - m.crack[0][s], .5))
    for name, s, x, y, W, H, turned in m.each("rim"):
        n1, n2 = m.n[1][s], m.n[2][s]
        stitch = ss(.35, .55, np.abs((x / .016) % 1 - .5) * 2) * G(y / H, .5, .22)
        m.put(s, np.clip(mixc(mixc(C["dark"], C["dark2"], .4 + .3 * n1), C["cord"], .55 * stitch), 0, 1), .60, 0., .0010 * stitch + .0004 * n2)
    for name, s, x, y, W, H, turned in m.each("band"):
        n0, n1, n2 = (k[s] for k in m.n)
        e = np.minimum(y, H - y)
        c = mixc(C["dark"] * 1.2, C["raw2"], .45 + .3 * n0 + .2 * n1)
        groove = np.exp(-((e - .020) / .0022) ** 2)
        zig = np.abs(((x / .048) % 1) - .5) * 2
        mark = ss(.0045, .0022, np.abs(y - H / 2 - (zig - .5) * .036)) * ss(.032, .036, e)                # a giant's ornament: a zigzag, pressed in with a tooth
        c = mixc(mixc(c, C["dirt"], .8 * groove), C["pale"], .55 * mark)
        m.put(s, np.clip(mixc(c, C["scar"], .35 * ss(.008, .001, e)), 0, 1), .58 + .06 * n1, 0., .0010 * n1 - .0022 * groove - .0018 * mark)
    for name, s, x, y, W, H, turned in m.each("bell"):                                      # x from top to bottom, y round it
        n0, n1, n2 = (k[s] for k in m.n)
        t, a = x / W, y / H
        c = mixc(C["bone"], C["bone2"], .22 + .22 * n0 + .16 * n1)
        ring = ss(.018, .008, np.abs(t - .30)) + ss(.018, .008, np.abs(t - .37))
        slit = np.maximum(ss(.030, .016, np.abs(((a * 2) % 1) - .5) * .5) * ss(.52, .58, t), *(ss(.060, .040, np.hypot((((a * 2) % 1) - .5) * .5 / .8, (t - .56))),) * 1)
        dots = ss(.020, .012, np.hypot(((a * 10) % 1 - .5) / 10 * 1.6, t - .46))
        c = mixc(c, C["bone2"] * .5, np.clip(.8 * ring + .8 * dots, 0, 1))
        m.put(s, np.clip(mixc(c, C["dirt"] * .25, .97 * slit), 0, 1), .44 + .08 * n1, 0., -.0016 * ring - .0014 * dots - .0040 * slit)
        m.ao[s] = 1 - .4 * ss(.12, .0, t) - .5 * slit
    for name, s, x, y, W, H, turned in m.each("quill"):                                     # a crow's, a jay's, a dove's: y down from the root to the tip
        if name not in ("quill0", "quill1", "quill2"):
            continue
        k = int(name[-1])
        n1, n2 = m.n[1][s], m.n[2][s]
        u, v = (x / W - .5) * 2, y / H
        barb = np.sin((v * H * 900 - np.abs(u) * 26) + 1.5 * n1)
        lo, hi = ((np.array([.012, .013, .017]), np.array([.045, .050, .066])), (np.array([.035, .075, .150]), np.array([.16, .26, .40])), (np.array([.23, .21, .19]), np.array([.56, .53, .49])))[k]
        c = mixc(lo, hi, .40 + .18 * barb + .25 * n1 + .25 * ss(.0, .6, np.abs(u)))
        if k == 1:
            c = mixc(c, np.array([.010, .012, .018]), .85 * ss(.2, .6, np.sin(v * 46)))
        if k == 2:
            c = mixc(c, np.array([.045, .040, .038]), .8 * ss(.80, .90, v))
        shaft = ss(.085, .045, np.abs(u))
        m.put(s, np.clip(mixc(c, C["bone"], .8 * shaft), 0, 1), .55, 0., .0004 * barb + .0014 * shaft)
        m.ao[s] = 1 - .45 * ss(.35, .0, v)


def main(out):
    plan.PATCH.clear()
    m = croc.Maps(ATLAS)
    croc.deeper(m)
    horse.paint_bone(m), horse.paint_rest(m), leather(m), small(m)
    ao = np.clip(m.ao, 0, 1)
    m.base = m.base * (.42 + .58 * ss(.0, .9, ao))[..., None]
    f = lambda k: f"{out}/armour_t1_{k}.png"
    save_rgb(np.clip(m.base, 0, 1), f("albedo")), save_orm(ao, np.clip(m.rough, .05, 1), np.clip(m.metal, 0, 1), f("orm"), 1024), normal_png(m.H, m.D, f("normal"))
    paintlib.done()
    for q, rest in (("albedo", (128, 128, 128)), ("normal", (128, 128, 255)), ("orm", (255, 128, 128))):
        plain(ATLAS, f(q), rest)
    horse.fewer(f("albedo"), 3), horse.fewer(f("orm"), 3)
    fine = np.asarray(Image.open(f("normal"))).astype("f4")                                 # the relief gets what is left
    for step in (2, 3, 4, 5, 6, 8):
        Image.fromarray(np.round(np.clip(np.round((fine - 127.5) / step) * step + 127.5, 0, 255)).astype("u1")).save(f("normal"), optimize=True)
        if os.path.getsize(f("normal")) < 2.6e6:
            break
    print("relief in steps of", step)
    print("PAINTED", {q: round(os.path.getsize(f(q)) / 1e6, 2) for q in ("albedo", "normal", "orm")}, f"picture filled {ATLAS['used']:.0%}")


if __name__ == "__main__":
    main(sys.argv[1])
