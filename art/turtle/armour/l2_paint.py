# SPDX-License-Identifier: MIT
"""The pictures of the turtle's Spellbound Barding: python3 -m turtle.armour.l2_paint OUT (from art/). Crystal, silver, breaks, signs, rings and paper come from the horse's own painter (art/model/armours/l2_paint.py); here are the drawings on
the turtle's plates, the wall of the tower with its windows, the great book that is its roof, and the quills. The loose pages are the horse's own picture."""
import math
import os
import sys
from pathlib import Path

import numpy as np

ART = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ART / "model")]
import paintlib  # noqa: E402

from .l2_break import COLS, FINE, ROWS, STONE, cells  # noqa: E402  (before the horse's painter: it reads the same cracks)
from armours import l2_paint as horse  # noqa: E402
from armours.l2_paint import BLUE, CHINA, CORE, DEEP, DULL, GLOW, INK, PAPER, SILVER, SINK, STAIN, WARM, Pen, circle, light, line, openbook, pottery, silver, star, text  # noqa: E402,F401
from paintlib import lerp, srgb, ss  # noqa: E402

from .l2_sheet import ATLAS, PLATES  # noqa: E402

LEATHER, HIGH = srgb("#1d2a63"), srgb("#4256b4")                                           # the book's covers: ink-blue leather, worn lighter where a hand held it
ROCK, WORN = srgb("#20253f"), srgb("#5d6796")                                              # the tower was built of the same dark crystal, rough hewn
# the turtle from its left side and its shell alone (z, y): traced from the model
TURTLE = [(-.48, 1.92), (-.27, 1.9), (-.01, 1.77), (.08, 1.85), (.17, 1.88), (.44, 1.72), (.59, 1.58), (.72, 1.65), (.81, 1.65), (.99, 1.56), (1.15, 1.4), (1.32, 1.35), (1.55, 1.35), (1.69, 1.4), (1.9, 1.38), (2.1, 1.28), (2.35, 1.23), (2.55, 1.12), (2.59, 1.05),
          (2.56, .9), (2.51, .86), (2.47, .91), (2.41, .82), (2.06, .78), (1.7, .81), (1.32, .68), (1.26, .57), (1.13, .55), (1.11, .48), (1.16, .32), (1.45, .05), (1.33, .08), (1.12, .02), (.97, .03), (.91, .08), (.91, .28), (.78, .47), (.03, .38), (-.92, .41),
          (-.97, .32), (-.86, .22), (-.85, .21), (-.66, .05), (-.88, .08), (-1.02, .02), (-1.16, .03), (-1.22, .14), (-1.18, .23), (-1.22, .36), (-1.19, .46), (-1.32, .48), (-2.77, .19), (-3.32, .18), (-3.93, .29), (-3.89, .33), (-3.42, .33), (-3.04, .39),
          (-2.15, .68), (-1.8, .88), (-2.08, .92), (-2.15, 1), (-2.13, 1.04), (-1.74, 1.25), (-1.49, 1.52), (-1.22, 1.62), (-1.19, 1.75), (-1.12, 1.83), (-.81, 1.85), (-.62, 1.8)]
RIM = [(1.58, 1.29), (1.53, 1.23), (1.06, 1.06), (.33, .95), (-.16, .93), (-1.82, .89)]


# ---------------------------------------------------------------- moons and stars
def moon(p, c, r, phase, width):
    """The moon, `phase` from -1 (waning) over 0 (full) to 1 (new again): its lit part is filled."""
    p.ring(c, r, width, n=60)
    a = np.linspace(-math.pi / 2, math.pi / 2, 30)
    k = 1 - 2 * abs(phase)
    s = -1 if phase < 0 else 1
    edge = np.stack([c[0] + s * r * np.cos(a), c[1] + r * np.sin(a)], 1)
    inner = np.stack([c[0] - s * k * r * np.cos(a), c[1] + r * np.sin(a)], 1)
    p.fill(np.vstack([edge, inner[::-1]]))


def spark(p, c, r, width):
    """A star of four long and four short rays."""
    for k in range(8):
        a, l = math.radians(k * 45), r * (1 if k % 2 == 0 else .42)
        p.line([c, (c[0] + l * math.cos(a), c[1] + l * math.sin(a))], width * (1 if k % 2 == 0 else .7))


def figures(p, box, seed, n, width, r):
    """Pictures in the sky, n of them side by side in the box (x0, y0, x1, y1): each a handful of stars tied together by a thin line, one of them bright, and small ones strewn between."""
    g = np.random.default_rng(seed)
    x0, y0, x1, y1 = box
    a, b = (x1 - x0) / n, y1 - y0
    for k in range(n):
        m = 5 + k % 2
        t = np.linspace(.10, .90, m) + g.uniform(-.05, .05, m)
        y = np.where(np.arange(m) % 2 == (k % 2), g.uniform(.12, .38, m), g.uniform(.60, .88, m))
        P = np.stack([x0 + (k + t) * a, y0 + y * b], 1)
        w = [(0, 1), (1, 2), (2, 3), (3, 4), (1, 3)] + [(4, 5)] * (m - 5)
        for i, j in w:
            d = P[j] - P[i]
            e = r * .55 / max(np.hypot(*d), 1e-9)
            p.line([P[i] + d * e, P[j] - d * e], width * .5)
        for i, q in enumerate(P):
            if i == 2:
                spark(p, q, r, width * .9)
            else:
                z = np.radians(np.arange(0, 360, 30))
                p.fill(np.stack([q[0] + r * .22 * np.cos(z), q[1] + r * .22 * np.sin(z)], 1))
    for _ in range(n * 4):
        q = g.uniform([x0, y0], [x1, y1])
        z = np.radians(np.arange(0, 360, 45))
        p.fill(np.stack([q[0] + r * .09 * np.cos(z), q[1] + r * .09 * np.sin(z)], 1))


# ---------------------------------------------------------------- what is engraved on each plate
def d_tail(p, w, h):
    """Thirteen moons, from new to full and back; under them their months are written."""
    for k in range(13):
        x = w * (k + .75) / 13.5
        moon(p, (x, h * .36), .027, (k - 6) / 6.5, .0032)
        p.sign(k * 5 + 2, (x, h * .575), .040, .0034)
    for y in (.215, .495, .655):
        p.line([(.035, h * y), (w - .035, h * y)], .0032)
    figures(p, (.05, h * .70, w - .05, h * .93), 4, 4, .0040, .020)


def d_tip(p, w, h):
    for k in range(15):
        p.sign(k * 7 + 1, (w * (k + .8) / 15.6, h * .5), .050, .0038)
    for z in (-.048, .048):
        p.line([(.03, h * .5 + z), (w - .03, h * .5 + z)], .0030)


def d_limb(p, w, h):
    c = (w / 2, h * .50)
    for z, t in ((.33, 1.), (.295, .5), (.13, .8)):
        p.ring(c, min(w, h) * z, .0040 * t)
    star(p, c, min(w, h) * .29, 7, 2, .0026, -90)
    for q in (-1, 1):
        for z in (.36, .395):
            p.line([(w * .10, h / 2 + q * h * z), (w * .90, h / 2 + q * h * z)], .0024)


def d_face(p, w, h):
    """The house sign on the brow, a spine of strokes down the nose, and two long lines from the nostrils over the eyes to the nape with writing between them."""
    openbook(p, (w / 2, h * .330), .066, .0036)
    p.line([(w / 2, h * .41), (w / 2, h * .95)], .0040)
    for k in range(13):
        y, s = h * (.455 + k * .038), 1 - .03 * k
        for q in (-1, 1):
            p.line([(w / 2, y + .016), (w / 2 + q * .034 * s, y - .010), (w / 2 + q * .052 * s, y - .034)], .0030)
    for k in range(4):
        moon(p, (w / 2, h * (.055 + k * .052)), .017, (k - 1.5) / 2, .0024)
    for q in (-1, 1):
        for z, t in ((.375, .0038), (.350, .0018), (.215, .0026)):
            p.line([(w / 2 + q * w * z, y * h) for y in (.03, .97)], t)
        for k in range(24):
            p.sign(k * 7 + (q > 0), (w / 2 + q * w * .283, h * (.05 + k * .039)), .044, .0032)


# ---------------------------------------------------------------- the wall of the tower
_C = {}


def _cells(n, size, seed):
    if (n, size) not in _C:
        _C[n, size] = paintlib.cells((n, n), size, seed)
    return _C[n, size]


def rock(S, s, U, V, seed, turn=.0):
    """The crystal the tower was built of: hewn, so it is duller than the plates, and lighter where the chisel left a ridge."""
    c, ro, me, H = horse.glass(S, s, U, V, seed, .6)
    f1, f2, v = [q[s] for q in _cells(S.N, 26, 9)]
    hewn = ss(.0, .9, f1) * .6 + .4 * v
    n = S.n[2][s] * .6 + S.f[s] * .6
    stroke = ss(.50, 1., np.sin((U * np.cos(turn) + V * np.sin(turn) + .0060 * S.n[2][s] + .0020 * S.n[1][s]) * 2 * math.pi / .0135) * .5 + .5) * ss(-.2, 1.4, S.n[2][s] + .4 * S.n[1][s])      # the strokes of the chisel
    c = lerp(c * .75 + ROCK * .55, WORN, ((.04 + .30 * hewn * ss(-.8, 1.6, n) + .14 * stroke))[..., None]) * (1 + .07 * S.n[0][s])[..., None]
    return c, .30 + .12 * hewn + .10 * stroke, me * .6, H + hewn * .0013 + stroke * .0004 + S.n[1][s] * .00030


def wall(S):
    """One drawing over all the stones: on the battlements the moons, under them a band of writing, and below it the sky with its pictures, as the arch-mage had it painted on their wall. Every stone is set in silver."""
    s, U, V, w, h, _ = S.at("wall")
    sw, sh = STONE[0] * FINE, STONE[1] * FINE
    k = np.floor(V / sh).clip(0, ROWS - 1)
    x = (U / sw - .5 * (k % 2)) % 1 * sw
    y = V - k * sh
    d = np.minimum(np.minimum(x, sw - x), np.minimum(y, sh - y))
    p, q = Pen(w, h, 2400), Pen(w, h, 2400)
    for i in range(COLS):                                                                    # the moons, one to a stone
        c = ((i + .5) * sw, sh * .52)
        moon(p, c, sh * .30, (i - 4) / 4.5, .0034)
        for z in (-1, 1):
            spark(p, (c[0] + z * sw * .36, c[1]), sh * .13, .0022)
    for z in (.16, .84):
        p.line([(0, sh * (1 + z)), (w, sh * (1 + z))], .0030)
    for i in range(27):
        q.sign(i * 5 + 1, ((i + .5) * w / 27, sh * 1.5), sh * .46, .0042)
    g = np.random.default_rng(14)
    for j in range(2, ROWS):                                                                 # a stone of the sky shows one picture whole, or only a few stars: so nothing is cut where the wall broke
        for i in range(-1, COLS):
            x0 = (i + .5 * (j % 2)) * sw
            n = int(g.integers(0, 10 ** 6))
            if (i + 2 * j) % 5 in (0, 2, 3):
                figures(p, (x0 + .012, sh * j + .010, x0 + sw - .012, sh * (j + 1) - .010), n, 1, .0030, .015)
            else:
                for z in np.random.default_rng(n).uniform([x0 + .016, sh * j + .016], [x0 + sw - .016, sh * (j + 1) - .016], (4, 2)):
                    spark(p, z, .0065, .0020)
    who = k.astype(int), np.floor(U / sw - .5 * (k % 2)).astype(int).clip(-1, COLS) + 1
    c, ro, me, H = rock(S, s, U, V, 31, np.random.default_rng(6).uniform(.3, 2.6, (ROWS, COLS + 2))[who])      # each stone was hewn from another side
    tone = np.random.default_rng(5).normal(0, 1, (ROWS, COLS + 2))[who]
    c = c * (1 + .16 * tone)[..., None].clip(.65, 1.45)
    m, l, b = p.see(U, V), q.see(U, V), q.see(U, V, .004)
    rough = d + .0006 * S.n[1][s] + .0003 * S.n[0][s] - .0050 * ss(1.1, 1.9, S.n[2][s])
    e = ss(.0078, .0062, rough)                                                              # silver runs round every stone, worn here and there
    a = np.maximum(e, m * ss(.010, .012, d))
    sc, sr = silver(S, s, H)
    sc = lerp(sc, DULL * .5, (line(d - .0072, .0016, .0010) * .7)[..., None])
    c, ro, me = lerp(c, sc, a[..., None]), lerp(ro, sr, a), lerp(me, 1, a)
    c = lerp(c, DEEP * .5, ((p.see(U, V, .003) * 1.6 + b).clip(0, 1) * (1 - a) * .55)[..., None])
    l = l * ss(.009, .011, d)
    S.put(s, c, ro, me, H * (1 - .85 * a) + a * .0009 - l * .0008, lerp(CORE, GLOW, .60) * .62 * l[..., None] + GLOW * (.13 * b * (1 - l) * (1 - a))[..., None])


def step(S):
    """A step of the winding stair: hollow in the middle from all the feet, bound with silver, a sign on its broad end."""
    s, U, V, w, h, _ = S.at("step")
    c, ro, me, H = rock(S, s, U, V, 12, 1.2)
    foot = np.exp(-((U - w * .55) / (w * .24)) ** 2 - ((V - h / 2) / (h * .26)) ** 2)
    c = lerp(c, WORN * 1.1, (foot * .42)[..., None])
    p = Pen(w, h, 2400)
    p.ring((w * .82, h / 2), .022, .0026)
    p.sign(4, (w * .82, h / 2), .026, .0030)
    for x in (.945, .965):
        p.line([(w * x, 0), (w * x, h)], .0024)
    m = p.see(U, V)
    sc, sr = silver(S, s, m)
    S.put(s, lerp(c, sc, m[..., None]), lerp(ro - .12 * foot, sr, m), lerp(me, 1, m), H * (1 - .8 * foot) + m * .0004, GLOW * (.05 * p.see(U, V, .005) * (1 - m))[..., None])


def china(S):
    """A piece of the arch-mage's breakfast plate, walled in where a stone was missing."""
    s, U, V, w, h, _ = S.at("china")
    x, y = U - w * .56, V - h * .60
    far = np.array([w * .56 + .10, h * .60 + .085])
    R, z = np.hypot(U - far[0], V - far[1]), np.arctan2(V - far[1], U - far[0])
    rim = np.hypot(.10, .085)
    q = pottery(R - rim + .012, z * rim, x, y)
    d = np.minimum(np.minimum(U, w - U), np.minimum(V, h - V)) + .002 * S.n[0][s]
    c = lerp(CHINA * (1 + .015 * S.n[2][s][..., None]), BLUE, q[..., None])
    c = lerp(c, srgb("#c9b79c"), (ss(.0060, .0035, d) * .8)[..., None])
    S.put(s, c, .10, 0, S.n[3][s] * .0001, 0)


def pane(S):
    """A window: small slanting panes in lead, no two of quite the same yellow, and behind them somebody still has a light on."""
    s, U, V, w, h, _ = S.at("pane")
    a, b = (U / .030 + V / .042), (U / .030 - V / .042)
    lead = np.minimum(np.abs(a - np.round(a)), np.abs(b - np.round(b))) * .0245
    i, j = np.round(a - .5).astype(int), np.round(b - .5).astype(int)
    tone = np.random.default_rng(8).uniform(0, 1, (64, 64))[i % 64, j % 64]
    m = ss(.0020, .0012, lead)
    near = np.exp(-((U - w / 2) / (w * .42)) ** 2 - ((V - h * .62) / (h * .34)) ** 2)
    hot = lerp(srgb("#ff9a3c"), srgb("#ffe2a4"), (.25 + .55 * tone * .8 + .3 * near).clip(0, 1)[..., None])
    g = hot * ((.26 + .74 * near) * (.72 + .28 * tone) * (1 + .06 * S.n[2][s]))[..., None]
    g = lerp(g, srgb("#a08fff") * .55, (ss(.90, .96, tone) * .8)[..., None])                 # one or two panes are violet
    S.put(s, lerp(hot * .42, srgb("#23222c"), m[..., None]), lerp(.16, .5, m), m * .8, -m * .0010 + S.n[2][s] * .0001, g * .92 * (1 - m)[..., None])


# ---------------------------------------------------------------- the great book
def leather(S, s, U, V, w, h, m):
    f1, f2, v = [q[s] for q in _cells(S.N, 7, 3)]
    n, g = S.n[2][s] * .6 + S.f[s] * .6, (f2 - f1).clip(0, 3) / 3
    d = np.minimum(np.minimum(U, w - U), np.minimum(V, h - V))
    rain = ss(.4, 1.9, S.n[3][s] * .5 + S.f[s] * .8) * .20                                   # it has lain in the weather for a long time
    c = lerp(LEATHER, HIGH, (.10 + .16 * ss(-.5, 1.8, n) + rain + .45 * ss(.030, .0, d + .010 * S.n[1][s]) * ss(-.6, .8, S.n[1][s])).clip(0, 1)[..., None]) * (.72 + .28 * g)[..., None]
    sc, sr = silver(S, s, m)
    return lerp(c, sc, m[..., None]), lerp(.46 + .10 * (1 - g), sr, m), m, g * .00022 + m * .0007


def cover(S):
    """Blue leather in a silver frame: the house sign in a ring of twelve, over it and under it the sky, in the corners the moon as it comes and goes. u runs from the spine to the edge, v from the head of the book to its foot."""
    s, U, V, w, h, _ = S.at("cover")
    p = Pen(w, h, 1800)
    for q, t in ((.022, .0070), (.034, .0026), (.074, .0036)):
        p.line([(q, q), (w - q, q), (w - q, h - q), (q, h - q)], t, closed=True)
    for k in range(13):
        for x in (.0540, w - .0540):
            p.sign(k * 5 + (x > .1), (x, .105 + k * (h - .21) / 12), .030, .0032)
    for k in range(9):
        for y in (.0540, h - .0540):
            p.sign(k * 7 + (y > .1), (.105 + k * (w - .21) / 8, y), .030, .0032)
    c = (w / 2, h / 2)
    for q, t in ((.205, .0074), (.192, .0028), (.146, .0048)):
        p.ring(c, q, t)
    for k in range(12):
        a = math.radians(k * 30 + 15)
        p.sign(k, (c[0] + .169 * math.cos(a), c[1] + .169 * math.sin(a)), .035, .0040, k * 30 + 105)
    openbook(p, (c[0], c[1] + .016), .092, .0062)
    for i, y in enumerate((.105, h - .200)):
        figures(p, (.150, y - .008, w - .150, y + .100), 21 + i, 2, .0048, .024)
    for i, (x, y) in enumerate(((.118, .125), (w - .118, .125), (.118, h - .125), (w - .118, h - .125))):
        moon(p, (x, y), .029, (-.62, .62, -.30, .30)[i], .0040)
    m, b = p.see(U, V), p.see(U, V, .005)
    col, ro, me, H = leather(S, s, U, V, w, h, m)
    S.put(s, col, ro, me, H, GLOW * (.10 * b * (1 - m) + .22 * m)[..., None])
    s, U, V, w, h, _ = S.at("spine")
    p = Pen(w, h, 1800)
    for k, y in enumerate((.055, .209, .403, .597, .791, .945)):                             # between its raised bands: a moon, the house sign, writing
        if k in (0, 5):
            p.sign(k + 3, (w / 2, y * h), .040, .0040)
        elif k == 2:
            openbook(p, (w / 2, y * h + .010), .036, .0036)
        elif k == 3:
            moon(p, (w / 2, y * h), .030, .28, .0040)
        else:
            for z in (-1, 0, 1):
                p.sign(k * 5 + z + 3, (w / 2 + z * .034, y * h), .036, .0036)
        if 0 < k < 5:
            for z in (-.058, .058):
                p.line([(.004, y * h + z), (w - .004, y * h + z)], .0032)
    m = p.see(U, V)
    col, ro, me, H = leather(S, s, U, V, w + 1, h, m)
    S.put(s, col, ro, me, H, GLOW * (.08 * p.see(U, V, .005) * (1 - m) + .20 * m)[..., None])


def turtle(p, lit, at):
    """The turtle with the tower on its back, as it stood before it fell; what is lost since is dotted, and shines."""
    p.line(at(TURTLE), .0026, closed=True)
    p.line(at(RIM), .0018)
    e = np.radians(np.linspace(0, 360, 12))
    p.line(at(np.stack([2.27 + .045 * np.cos(e), 1.13 + .04 * np.sin(e)], 1)), .0018)
    p.line(at([(2.52, .90), (2.25, .93), (2.02, .90)]), .0016)                              # its mouth
    x0, x1, y0, y1 = -1.25, .10, 1.86, 3.55                                                 # the tower: wall, battlements, door and windows, the roof on it
    p.line(at([(x0 + .08, y0 - .06), (x0, y1), (x1, y1), (x1 - .06, y0)]), .0022)
    for k in range(5):
        a = x0 - .06 + k * .30
        p.line(at([(a, y1), (a, y1 + .16), (a + .17, y1 + .16), (a + .17, y1)]), .0018)
    for k in range(1, 9):
        y = y0 + k * (y1 - y0) / 9
        p.line(at([(x0 + .02, y), (x1 - .03, y)]), .0008)
        for j in range(5):
            x = x0 + .12 + (j + .5 * (k % 2)) * .25
            x < x1 - .05 and p.line(at([(x, y), (x, y - (y1 - y0) / 9)]), .0008)
    for a, b in ((-.90, 2.95), (-.35, 2.55), (-.72, 2.12)):
        t = np.linspace(0, math.pi, 12)
        P = np.vstack([[(a - .09, b)], np.stack([a - .09 * np.cos(t), b + .20 + .11 * np.sin(t)], 1), [(a + .09, b)]])
        p.fill(at(P), 60)
        p.line(at(P), .0018, closed=True)
    for P in ([(x0 - .12, y1 + .16), (-.58, y1 + 1.02), (x1 + .12, y1 + .16)], [(-.58, y1 + 1.02), (-.58, y1 + 1.34), (-.20, y1 + 1.24), (-.58, y1 + 1.14)], [(-1.85, 1.50), (-1.75, 2.0), (-1.45, 2.3), (-1.38, 2.0)]):
        P = np.array(P + P[:1])
        lit.dash(at(P), .0026, .0062, .0036)


def pages(S):
    """Four pages: the great circle, the turtle's own page, the plan of the tower, and one of writing."""
    for i, name in enumerate(("page_l", "page_r", "leaf_a", "leaf_b")):
        s, U, V, w, h, _ = S.at(name)
        c, d = horse.paper(S, s, U, V, w, h, i + 1)
        p, red, lit = Pen(w, h, 2400), Pen(w, h, 2400), Pen(w, h, 2400)
        if name == "page_l":
            circle(red, (w / 2, .200), .150, 0, .0028)
            red.sign(9, (.046, .385), .040, .0040)
            text(p, .078, w * .5 - .010, .372, .412, .0148, 7, 1.55)
            text(p, .028, w * .5 - .010, .425, h - .035, .0148, 17, 1.55)
            text(p, w * .5 + .010, w - .032, .372, h - .035, .0148, 8, 1.55)
        elif name == "page_r":
            k = (w - .070) / 6.52
            at = lambda P: np.stack([w - .035 - (np.asarray(P, float)[:, 0] + 3.93) * k, .372 - np.asarray(P, float)[:, 1] * k], 1)
            turtle(p, lit, at)
            p.line([(.030, .374), (w - .030, .374)], .0014)
            for j, (x, y) in enumerate(((.060, .070), (w - .060, .125))):                    # what is written about it stands beside the tower
                text(p, x - .034, x + .034, y, y + .075, .0165, 40 + j, 2.)
            red.ring((.050, .040), .022, .0022)
            red.sign(3, (.050, .040), .024, .0026)
            text(p, .030, w * .5 - .010, .405, h - .035, .0148, 4, 1.55)
            text(p, w * .5 + .010, w - .030, .405, h - .035, .0148, 5, 1.55)
        elif name == "leaf_a":                                                               # the tower seen from above: its rings, its rooms, its winding stair
            c0 = (w * .5, .205)
            for q, t in ((.165, .0040), (.146, .0018), (.052, .0030), (.020, .0020)):
                red.ring(c0, q, t)
            for k in range(14):
                a = math.radians(k * 360 / 14)
                red.line([(c0[0] + z * math.cos(a), c0[1] + z * math.sin(a)) for z in (.020, .052)], .0016)
            for k in range(5):
                a = math.radians(k * 72 + 20)
                red.line([(c0[0] + z * math.cos(a), c0[1] + z * math.sin(a)) for z in (.052, .146)], .0026)
                a += math.radians(36)
                red.sign(k * 3 + 2, (c0[0] + .100 * math.cos(a), c0[1] + .100 * math.sin(a)), .034, .0034)
            red.sign(6, (.048, .425), .046, .0044)
            text(p, .084, w - .030, .405, .450, .0148, 11, 1.55)
            text(p, .030, w - .030, .465, h - .035, .0148, 12, 1.55)
        else:                                                                                # a year of moons round the margin, and writing
            for k in range(9):
                moon(red, (.044, .050 + k * .060), .016, (k - 4) / 4.4, .0020)
            text(p, .082, w - .030, .036, .250, .0148, 14, 1.55)
            figures(red, (.085, .265, w - .035, .375), 5, 2, .0034, .020)
            text(p, .082, w - .030, .390, h - .035, .0148, 15, 1.55)
        m, q, l = p.see(U, V), red.see(U, V), lit.see(U, V)
        c = lerp(c, INK, (m * .85)[..., None])
        c = lerp(c, srgb("#5a2f86"), (q * .90)[..., None])
        c = lerp(c, GLOW, (l * .8)[..., None])
        inner = {"page_l": w - U, "page_r": U}.get(name, np.minimum(U, w - U) + .05)        # it grows dark towards the fold, and warm: the light sits up there
        gut = ss(.0, .060, inner)
        c = c * (.50 + .50 * gut)[..., None]
        warm = np.exp(-np.maximum(inner, 0) / .13)[..., None] * (1 if name.startswith("page") else .60)
        glow = lerp(WARM, PAPER, .35) * (.030 + .215 * warm) * (1 - .8 * m)[..., None] + CORE * .9 * l[..., None] + GLOW * .50 * (q + .5 * red.see(U, V, .004))[..., None].clip(0, 1)
        S.put(s, c, .85, 0, S.n[1][s] * .00016 - m * .0001, glow)
    s, U, V, w, h, _ = S.at("pages", 5)                                                      # their edges, one over the other
    r = np.random.default_rng(3)
    lines = np.interp((V / h * 34).clip(0, 34), np.arange(35), r.uniform(0, 1, 35) * (.45 + .55 * (np.arange(35) % 2)))      # leaf and gap by turns
    k = lines * .85 + .15 * ss(-1, 1, S.n[0][s])
    S.put(s, lerp(PAPER * 1.02, STAIN * .55, (k * .62)[..., None]), .9, 0, -lines * .0010, WARM * .030)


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
    for n, draw in dict(tail=d_tail, tip=d_tip, shin=d_limb, face=d_face).items():
        horse.plate(S, n, draw)
    wall(S)
    step(S)
    china(S)
    pane(S)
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
    horse.FRAME.update(tail=.46, tip=.36, shin=.34, face=.42)
    main(sys.argv[1])
