# SPDX-License-Identifier: MIT
"""The pictures of the crocodile's Spellbound Barding: python3 -m croc.armour.l2_paint OUT (from art/). Crystal, silver, breaks, signs, rings and paper come from the horse's own painter (art/model/armours/l2_paint.py); here are the drawings on
the crocodile's plates, the great book with its covers and pages, and the quills. The loose pages are the horse's own picture."""
import math
import os
import sys
from pathlib import Path

import numpy as np

ART = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ART / "model")]
import paintlib  # noqa: E402

from .l2_break import cells  # noqa: E402  (before the horse's painter: it reads the same cracks)
from armours import l2_paint as horse  # noqa: E402
from armours.l2_paint import CORE, DEEP, DULL, GLOW, INK, PAPER, SILVER, SINK, STAIN, WARM, Pen, circle, light, line, openbook, silver, star, text  # noqa: E402,F401
from paintlib import lerp, noise, srgb, ss  # noqa: E402

from .l2_sheet import ATLAS, PLATES  # noqa: E402

LEATHER, HIGH = srgb("#1d2a63"), srgb("#4256b4")                                           # the book's covers: ink-blue leather, worn lighter where a hand held it
# the crocodile from its left side, tail to nose and back along its belly (z, y): traced from the model
CROC = [(-4.42, .54), (-4.31, .65), (-4.24, .62), (-4.15, .74), (-4.06, .68), (-3.93, .81), (-3.87, .76), (-3.76, .89), (-3.66, .81), (-3.54, .95), (-3.44, .85), (-3.31, .98), (-3.21, .87), (-3.04, 1.), (-2.97, .89), (-2.81, 1.06), (-2.71, .93), (-2.56, 1.),
        (-2.43, .96), (-2.27, 1.03), (-2.16, .98), (-1.99, 1.05), (-1.86, 1.), (-1.68, 1.09), (-1.58, 1.05), (-1.41, 1.12), (-1.27, 1.13), (-1.09, 1.22), (-.78, 1.22), (-.61, 1.29), (-.47, 1.24), (-.31, 1.3), (-.19, 1.26), (.05, 1.29), (.3, 1.24), (.33, 1.29),
        (.61, 1.22), (.77, 1.22), (.98, 1.22), (1.08, 1.15), (1.27, 1.18), (1.41, 1.1), (1.64, 1.06), (1.79, 1.06), (1.91, 1.12), (2.27, 1.15), (2.66, .96), (3.03, .9), (3.23, .93), (3.32, .86), (3.32, .71), (3.23, .66), (2.37, .61), (1.93, .55), (1.59, .56), (1.02, .4),
        (1., .36), (1.08, .24), (1.32, .1), (1.38, .1), (1.43, .02), (1.01, .04), (.81, .38), (.15, .29), (-.72, .29), (-1.16, .35), (-1.17, .28), (-1.1, .2), (-.88, .1), (-.81, .1), (-.75, .03), (-1.13, .02), (-1.26, .08), (-1.35, .39), (-1.94, .38), (-2.84, .21),
        (-3.74, .22), (-4.23, .36), (-4.41, .46)]


# ---------------------------------------------------------------- what is engraved on each plate
def waves(p, x0, x1, y, high, long, width, n=3):
    """Water: rows of long waves, each a little behind the other."""
    x = np.linspace(x0, x1, 260)
    for k in range(n):
        p.line(np.stack([x, y + k * high * 1.5 + high * np.abs(np.sin((x / long + k * .33) * math.pi)) ** .8], 1), width * (1 if k == 0 else .6))


def d_nape(p, w, h):
    c, r = (w / 2, h * .50), h * .40
    circle(p, c, r, 2, .0046)
    for q in (-1, 1):
        for k in range(8):
            p.sign(k * 3 + (q > 0), (w / 2 + q * (r + .050 + k * .042), h * .50), .046, .0034)
        for z in (-.040, .040):
            p.line([(w / 2 + q * (r + .012), h * .50 + z), (w / 2 + q * (w / 2 - .035), h * .50 + z)], .0028)
        waves(p, *sorted((w / 2 + q * (r * .80), w / 2 + q * (w / 2 - .035))), h * .77, .016, .070, .0032)
        waves(p, *sorted((w / 2 + q * (r * .80), w / 2 + q * (w / 2 - .035))), h * .12, .016, .070, .0032)


def d_flank(p, w, h):
    c = (w * .5, h * .46)
    star(p, c, h * .25, 8, 3, .0030)
    for z, t in ((.355, 1.), (.325, .45), (.25, .6), (.10, .7)):
        p.ring(c, h * z, .0046 * t)
    for q in (-1, 1):
        for k in range(5):
            p.sign(k * 3 + (q > 0), (w * .5 + q * (h * .355 + .042 + k * .044), h * .46), .046, .0034)
        for z in (-.040, .040):
            p.line([(w * .5 + q * (h * .355 + .006), h * .46 + z), (w * .5 + q * (w * .5 - .035), h * .46 + z)], .0026)
    waves(p, .035, w - .035, h * .855, .014, .066, .0030, 2)


def d_tail(p, w, h):
    for k in range(23):
        p.sign(k * 5 + 2, (w * (k + .8) / 23.6, h * .40), .050, .0036)
    for z in (-.046, .046):
        p.line([(.035, h * .40 + z), (w - .035, h * .40 + z)], .0030)
    waves(p, .035, w - .035, h * .70, .018, .088, .0034, 3)


def d_tip(p, w, h):
    for k in range(20):
        p.sign(k * 7 + 1, (w * (k + .8) / 20.6, h * .5), .050, .0036)
    for z in (-.048, .048):
        p.line([(.03, h * .5 + z), (w - .03, h * .5 + z)], .0028)


def d_limb(p, w, h):
    c = (w / 2, h * .52)
    for z, t in ((.33, 1.), (.295, .5), (.13, .8)):
        p.ring(c, min(w, h) * z, .0042 * t)
    star(p, c, min(w, h) * .29, 7, 2, .0026, -90)
    for q in (-1, 1):
        for z in (.36, .395):
            p.line([(w * .10, h / 2 + q * h * z), (w * .90, h / 2 + q * h * z)], .0024)


def d_face(p, w, h):
    """The house sign between the eyes, a spine of strokes down the snout, and from the nostrils over the eyes to the nape two long lines with writing between them."""
    openbook(p, (w / 2, h * .285), .062, .0034)
    p.line([(w / 2, h * .35), (w / 2, h * .955)], .0040)
    for k in range(17):
        y, s = h * (.385 + k * .032), 1 - .025 * k
        for q in (-1, 1):
            p.line([(w / 2, y + .016), (w / 2 + q * .034 * s, y - .010), (w / 2 + q * .052 * s, y - .034)], .0028)
    for k in range(5):
        p.sign(k * 3 + 1, (w / 2, h * (.05 + k * .038)), .046, .0034)
    for q in (-1, 1):
        for z, t in ((.375, .0036), (.350, .0018), (.215, .0024)):
            p.line([(w / 2 + q * w * z, y * h) for y in (.03, .97)], t)
        for k in range(30):
            p.sign(k * 7 + (q > 0), (w / 2 + q * w * .283, h * (.05 + k * .0312)), .040, .0028)


# ---------------------------------------------------------------- the great book
def grain(S, s):
    f1, f2, v = [q[s] for q in _cells(S.N)]
    return (f2 - f1).clip(0, 3) / 3


_C = {}


def _cells(n):
    if n not in _C:
        _C[n] = paintlib.cells((n, n), 7, 3)
    return _C[n]


def leather(S, s, U, V, w, h, m):
    n, g = S.n[2][s] * .6 + S.f[s] * .6, grain(S, s)
    d = np.minimum(np.minimum(U, w - U), np.minimum(V, h - V))
    c = lerp(LEATHER, HIGH, (.10 + .16 * ss(-.5, 1.8, n) + .45 * ss(.030, .0, d + .010 * S.n[1][s]) * ss(-.6, .8, S.n[1][s]))[..., None]) * (.72 + .28 * g)[..., None]
    sc, sr = silver(S, s, m)
    return lerp(c, sc, m[..., None]), lerp(.46 + .10 * (1 - g), sr, m), m, g * .00022 + m * .0007


def cover(S):
    """Blue leather with a silver frame, the house sign in a ring of twelve, the four fields full of water."""
    s, U, V, w, h, _ = S.at("cover")
    p = Pen(w, h, 1800)
    for q, t in ((.020, .0056), (.031, .0022), (.066, .0030)):
        p.line([(q, q), (w - q, q), (w - q, h - q), (q, h - q)], t, closed=True)
    for k in range(13):
        for x in (.0485, w - .0485):
            p.sign(k * 5 + (x > .1), (x, .10 + k * (h - .20) / 12), .024, .0026)
    c = (w / 2, h / 2)
    for q, t in ((.185, .0060), (.174, .0024), (.132, .0040)):
        p.ring(c, q, t)
    for k in range(12):
        a = math.radians(k * 30 + 15)
        p.sign(k, (c[0] + .153 * math.cos(a), c[1] + .153 * math.sin(a)), .030, .0032, k * 30 + 105)
    openbook(p, (c[0], c[1] + .014), .082, .0052)
    for y in (.105, h - .165):
        waves(p, .085, w - .085, y, .016, .060, .0036, 3)
    m = p.see(U, V)
    b = p.see(U, V, .005)
    col, ro, me, H = leather(S, s, U, V, w, h, m)
    S.put(s, col, ro, me, H, GLOW * (.10 * b * (1 - m) + .22 * m)[..., None])
    s, U, V, w, h, _ = S.at("spine")
    p = Pen(w, h, 1800)
    for k in range(6):
        y = h * (.10 + k * .16)
        p.sign(k * 5 + 3, (w / 2, y), .055, .0046)
        for z in (-.045, .045):
            p.line([(.004, y + z), (w - .004, y + z)], .0030)
    m = p.see(U, V)
    S.put(s, *leather(S, s, U, V, w + 1, h, m))


def croc(p, lit, at, k):
    """The crocodile with its barding as it was; what is lost since is dotted, and shines."""
    p.line(at(CROC), .0025, closed=True)
    e = np.radians(np.linspace(0, 360, 12))
    p.line(at(np.stack([2.29 + .05 * np.cos(e), 1.06 + .04 * np.sin(e)], 1)), .0018)
    p.line(at([(3.30, .74), (2.7, .80), (2.2, .70), (1.95, .74)]), .0016)                  # its mouth
    q = lambda *z: p.line(at(z), .0017, closed=True)
    q((1.04, .72), (1.05, 1.18), (1.62, 1.08), (1.66, .72))
    q((-.07, .62), (-.07, 1.05), (-1.0, 1.0), (-1.0, .60))
    q((-1.55, .66), (-1.55, 1.02), (-2.72, .92), (-2.72, .50))
    q((-2.8, .52), (-2.8, .88), (-3.9, .72), (-3.9, .42))
    q((1.70, 1.10), (2.27, 1.20), (3.18, .95), (3.18, .86), (2.30, 1.02), (1.80, .92))
    q((-.42, 1.30), (-1.48, 1.18), (-1.48, 1.26), (-.42, 1.38))                             # the book, shut
    for z in (1.24, -2.96):
        for o in (-.035, .035):
            p.line(at([(z + o, .20 if z > 0 else .12), (z + o, 1.52 if z > 0 else 1.12)]), .0016)
    for P in ([(1.12, .98), (1.30, 1.10), (1.40, .88), (1.20, .80)], [(-.88, .84), (-.82, 1.0), (-1.0, .99), (-1.0, .80)], [(-1.95, .78), (-1.95, .97), (-2.25, .94), (-2.25, .74)], [(-3.4, .62), (-3.4, .78), (-3.6, .74), (-3.6, .60)]):
        P = np.array(P + P[:1])
        lit.dash(at(P), .0026, .0062, .0036)


def pages(S):
    """Four pages: the great circle, the crocodile's own page, and two of writing with small drawings."""
    for i, name in enumerate(("page_l", "page_r", "leaf_a", "leaf_b")):
        s, U, V, w, h, _ = S.at(name)
        c, d = horse.paper(S, s, U, V, w, h, i + 1)
        p, red, lit = Pen(w, h, 2400), Pen(w, h, 2400), Pen(w, h, 2400)
        if name == "page_l":
            circle(red, (w / 2, .185), .135, 0, .0026)
            red.sign(9, (.042, .345), .036, .0036)
            text(p, .070, w * .5 - .010, .335, .375, .0165, 7, 1.9)
            text(p, .026, w * .5 - .010, .385, h - .035, .0165, 17, 1.9)
            text(p, w * .5 + .010, w - .030, .335, h - .035, .0165, 8, 1.9)
        elif name == "page_r":                                                               # the long way up the page, its head at the top
            k = (h - .075) / 7.75
            at = lambda P: np.stack([.108 - (np.asarray(P, float)[:, 1] - .65) * k, h - .040 - (np.asarray(P, float)[:, 0] + 4.42) * k], 1)
            croc(p, lit, at, k)
            for y, z in ((.17, .10), (.32, .21), (.47, .30)):                                # a line from each part to what is written about it
                p.line([(.148, y), (.176, y - .012), (.190, y - .012)], .0011)
            text(p, .196, w - .028, .045, .225, .0165, 4, 1.9)
            text(p, .196, w - .028, .262, .405, .0165, 5, 1.9)
            text(p, .196, w - .028, .442, h - .035, .0165, 6, 1.9)
            for j, y in enumerate((.036, .247, .427)):
                red.line([(.196, y - .004), (w - .028, y - .004)], .0020)
            red.ring((.050, .055), .024, .0022)
            red.sign(3, (.050, .055), .026, .0026)
        elif name == "leaf_a":
            red.sign(6, (.048, .052), .048, .0044)
            text(p, .086, w - .028, .032, .078, .0165, 11, 1.9)
            text(p, .028, w - .028, .098, .300, .0165, 12, 1.9)
            c0 = (w * .5, .405)
            for q, t in ((.090, .0032), (.080, .0014), (.036, .0022)):
                red.ring(c0, q, t)
            star(red, c0, .078, 7, 3, .0018, -90)
            text(p, .028, w - .028, .520, h - .035, .0165, 13, 1.9)
        else:                                                                                # the river, its bends and where it lives in it
            x = np.linspace(.03, w - .03, 90)
            y = .150 + .055 * np.sin(x * 21) + .018 * np.sin(x * 47 + 1)
            for o in (-.017, .017):
                p.line(np.stack([x, y + o * (1 + .3 * np.sin(x * 33))], 1), .0020)
            for k in range(16):
                j = 3 + k * 5
                p.line([(x[j] - .006, y[j]), (x[j], y[j] - .004), (x[j] + .006, y[j])], .0011)
            red.ring((x[52], y[52]), .024, .0030)
            red.line([(x[52] - .009, y[52] - .009), (x[52] + .009, y[52] + .009)], .0030)
            red.line([(x[52] + .009, y[52] - .009), (x[52] - .009, y[52] + .009)], .0030)
            for k in range(7):
                a = (.06 + k * .047, .045 + .012 * math.sin(k * 2))
                p.line([(a[0] - .010, a[1] + .012), (a[0], a[1] - .010), (a[0] + .010, a[1] + .012)], .0014)
            text(p, .028, w * .5 - .010, .275, h - .035, .0165, 14, 1.9)
            text(p, w * .5 + .010, w - .028, .275, h - .035, .0165, 15, 1.9)
        m, q, l = p.see(U, V), red.see(U, V), lit.see(U, V)
        c = lerp(c, INK, (m * .85)[..., None])
        c = lerp(c, srgb("#5a2f86"), (q * .90)[..., None])
        c = lerp(c, GLOW, (l * .8)[..., None])
        inner = {"page_l": w - U, "page_r": U}.get(name, np.minimum(U, w - U) + .05)        # it grows dark towards the fold, and warm: the light sits down there
        gut = ss(.0, .060, inner)
        c = c * (.50 + .50 * gut)[..., None]
        warm = np.exp(-np.maximum(inner, 0) / .11)[..., None] * (1 if name.startswith("page") else .55)
        glow = WARM * (.050 + .30 * warm) * (1 - .8 * m)[..., None] + CORE * .9 * l[..., None] + GLOW * .50 * (q + .5 * red.see(U, V, .004))[..., None].clip(0, 1)
        S.put(s, c, .85, 0, S.n[1][s] * .00016 - m * .0001, glow)
    s, U, V, w, h, _ = S.at("pages", 5)                                                      # their edges, one over the other
    r = np.random.default_rng(3)
    lines = np.interp((V / h * 40).clip(0, 40), np.arange(41), r.uniform(0, 1, 41))
    k = lines * .75 + .25 * ss(-1, 1, S.n[1][s])
    S.put(s, lerp(PAPER * .92, STAIN * .42, (k * (.5 + .5 * lines))[..., None]), .9, 0, -lines * .0010, WARM * .020)


def small(S):
    s, U, V, w, h, _ = S.at("ribbon")
    e = np.abs(U / w - .5) * 2
    m = line((e - .80) * w / 2, .0030, .001)
    t = .5 + .5 * np.sin((U + V) * 2 * math.pi / .0052)
    p = Pen(w, h, 2400)
    for k in range(8):
        p.sign(k * 5 + 4, (w / 2, .030 + k * .048), .024, .0026)
    q = p.see(U, V)
    c = lerp(srgb("#4b2a86") * (.75 + .35 * t)[..., None], SILVER, np.maximum(m, q)[..., None])
    S.put(s, c, .62 - .3 * m, m, t * .0002, GLOW * (.05 + .35 * q)[..., None])
    s, U, V, w, h, _ = S.at("silver")
    c, r = silver(S, s, U)
    S.put(s, c, r, 1, S.n[1][s] * .00012 + S.n[0][s] * .00004, 0)
    s, U, V, w, h, _ = S.at("quill")                                                         # u .5 is its ridge, 0 and 1 its edges; v from its root to its point
    c, ro, me, H = horse.glass(S, s, U, V, 21, .5)
    e, t = np.abs(U / w - .5) * 2, V / h
    rib = ss(.16, .10, e)
    barb = line(((V - e * .030) % .017) - .0085, .0024, .0012) * ss(.92, .80, e) * ss(.14, .22, e) * ss(.20, .30, t)
    c = lerp(lerp(c, srgb("#5866b4"), (barb * .55)[..., None]), SILVER, rib[..., None])
    S.put(s, c, lerp(ro, .24, rib), lerp(me, 1, rib), H + rib * .0006 + barb * .0002, (light((1 - e) * w * .5, .006, .0022, .10) + GLOW * (.16 * ss(.72, 1., t) + .10 * barb * t)[..., None]))


def squeeze(old, new, kind):
    """The same picture in fewer bytes: colors in steps of two, and a slope of less than one step in 128 is flat."""
    from PIL import Image
    a = np.asarray(Image.open(old).convert("RGB")).astype(int)
    if kind == "normal":
        a[(np.abs(a[..., :2] - 128) <= 1).all(2)] = 128, 128, 255
    elif kind != "orm":
        a = np.minimum((a + 1) // 2 * 2, 255)
    Image.fromarray(a.astype("uint8")).save(new, optimize=True)


def main(out):
    os.makedirs(f"{out}/armour", exist_ok=True)
    horse.CHINA = srgb("#cfd4d6")                                                             # on the back it lies flat under the sun: a little darker, or it is only white
    S = horse.Sheet({"armour": ATLAS}, "armour", out)
    horse.bands(S)
    horse.inside(S)
    for n, draw in dict(nape=d_nape, flank=d_flank, tail=d_tail, tip=d_tip, thigh=d_limb, arm=d_limb, shin=d_limb, face=d_face).items():
        horse.plate(S, n, draw)
    horse.tile(S, "tile_a", (0, 9, 2))
    horse.tile(S, "tile_b", (4, 1, 10))
    cover(S)
    pages(S)
    small(S)
    S.save(out, "l2_main")
    paintlib.done()
    names = (("", "albedo"), ("_n", "normal"), ("_orm", "orm"), ("_glow", "glow"))
    for a, b in names:
        squeeze(f"{out}/armour/l2_main{a}.png", f"{out}/armour_l2_{b}.png", b)
        os.remove(f"{out}/armour/l2_main{a}.png")
    os.rmdir(f"{out}/armour")
    print("PAINTED", {b: round(os.path.getsize(f"{out}/armour_l2_{b}.png") / 1e6, 2) for _, b in names}, f"picture filled {ATLAS['used']:.0%}", "plates", len(PLATES))


if __name__ == "__main__":
    horse.FRAME.update(nape=.52, flank=.50, tail=.46, tip=.36, thigh=.42, arm=.40, shin=.34, face=.42)
    main(sys.argv[1])
