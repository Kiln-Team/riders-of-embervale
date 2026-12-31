# SPDX-License-Identifier: MIT
"""The pictures of the salamander's Spellbound Barding: python3 -B -m salamander.armour.l2_paint OUT (from art/). Crystal, silver, breaks, signs and the ring come from the horse's own painter (art/model/armours/l2_paint.py), the quills from
the crocodile's; here are the drawings on the salamander's plates, the star chart that wound itself round its tail, the stars, and the candle. The loose pages are the horse's own picture."""
import math
import os
import sys
from pathlib import Path

import numpy as np

ART = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ART / "model")]
import paintlib  # noqa: E402

from croc.armour import l2_paint as croc  # noqa: E402  (it brings the horse's painter and the cracks)
from croc.armour.l2_paint import CORE, GLOW, INK, PAPER, SILVER, STAIN, WARM, Pen, circle, horse, light, openbook, star, text  # noqa: E402,F401
from paintlib import lerp, srgb, ss  # noqa: E402

from .l2_break import PLATES, cells  # noqa: E402,F401
from .l2_sheet import ATLAS  # noqa: E402

VIOLET, EMBER = srgb("#5a2f86"), np.array([1., .26, .03])
# the salamander among the stars, from above, its head to the right: places, and which ones a line joins
FIGURE = [(0, 0), (.12, .05), (.24, .02), (.36, -.03), (.47, .0), (.58, .03), (.69, .02), (.80, -.02), (.90, .0), (.45, .12), (.40, .20), (.50, -.11), (.55, -.19), (.72, .13), (.78, .20), (.70, -.11), (.64, -.19), (.98, .04), (.98, -.05)]
JOIN = [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 6), (6, 7), (7, 8), (4, 9), (9, 10), (4, 11), (11, 12), (7, 13), (13, 14), (7, 15), (15, 16), (8, 17), (8, 18), (17, 18)]


def point(p, c, r, w):
    """A star as a chart shows it: four points."""
    a = np.radians(np.arange(8) * 45 - 90)
    q = np.where(np.arange(8) % 2, .30, 1.) * r
    p.fill(np.stack([c[0] + q * np.cos(a), c[1] + q * np.sin(a)], 1))


def heaven(p, lit, c, size, turn=0.):
    """The salamander's own constellation."""
    F = (np.array(FIGURE) - [.5, 0]) * size
    t = math.radians(turn)
    F = F @ np.array([[math.cos(t), math.sin(t)], [-math.sin(t), math.cos(t)]]) + c
    for i, j in JOIN:
        d = F[j] - F[i]
        p.line([F[i] + d * .16, F[j] - d * .16], .0018)
    for i, q in enumerate(F):
        point(lit, q, size * (.030 if i in (0, 4, 7, 8, 17, 18) else .020), 0)


def d_neck(p, w, h):
    c, r = (w / 2, h * .52), h * .36
    circle(p, c, r, 5, .0044)
    for q in (-1, 1):
        o = (w / 2 + q * w * .315, h * .50)
        F = (np.array(FIGURE) - [.5, 0]) * w * .27 * [-q, 1] + o
        for i, j in JOIN:
            p.line([F[i], F[j]], .0024)
        for k, z in enumerate(F):
            point(p, z, .015 if k in (0, 4, 7, 8) else .010, 0)
        for y in (.13, .90):
            for k in range(8):
                p.sign(k * 5 + (q > 0) + int(y * 9), (w / 2 + q * (.20 + k * .043), h * y), .034, .0028)
        for y in (.055, .205, .825, .965):
            p.line([(w / 2 + q * .17, h * y), (w / 2 + q * (w / 2 - .04), h * y)], .0022)


def d_brow(p, w, h):
    """The house sign between eye and nose, and two long lines from the nose over the eyes to the nape."""
    openbook(p, (w / 2, h * .70), .070, .0038)
    for q in (-1, 1):
        for z, t in ((.13, .0036), (.155, .0016)):
            y = np.linspace(.04, .95, 40)
            p.line(np.stack([w / 2 + q * w * (z + .10 * np.sin((1 - y) * 2.4)), y * h], 1), t)
        for k in range(13):
            y = .08 + k * .062
            p.sign(k * 7 + (q > 0), (w / 2 + q * w * (.205 + .10 * math.sin((1 - y) * 2.4)), y * h), .040, .0030)
    p.line([(w / 2, h * .80), (w / 2, h * .97)], .0036)
    for k in range(5):
        point(p, (w / 2, h * (.44 + k * .035)), .012 - .001 * k, 0)


def chart(S):
    """The mage's star chart, two and a third metres of it, over and over: heavens in light, writing between them, a scale along both edges, and what the fire left of it."""
    s, U, V, w, h, _ = S.at("scroll", 5)
    c, _ = horse.paper(S, s, U, V + 1, w, h + 2, 5)
    p, red, lit = Pen(w, h, 2000), Pen(w, h, 2000), Pen(w, h, 2000)
    for y in (.040, h - .040):
        red.line([(0, y), (w, y)], .0018)
    for k in range(int(w / .0297)):
        for y, q in ((.040, 1), (h - .040, -1)):
            red.line([(k * .0297, y), (k * .0297, y - q * (.012 if k % 5 else .020))], .0012)
    m = h / 2
    circle(red, (.17, m), .098, 0, .0026)
    text(p, .30, .58, .062, h - .055, .0170, 31, 1.9)
    heaven(red, lit, (.80, m), .34)
    text(p, 1.01, 1.23, .062, h - .055, .0170, 32, 1.9)
    for q, t in ((.100, .0030), (.090, .0014), (.052, .0020), (.020, .0024)):                # the moon through its month
        red.ring((1.37, m), q, t)
    for k in range(12):
        a = math.radians(k * 30)
        red.ring((1.37 + .071 * math.cos(a), m + .071 * math.sin(a)), .0125, .0016)
        lit.ring((1.37 + .071 * math.cos(a), m + .071 * math.sin(a)), .009, .0030, k * 30 - 90, k * 30 + 90 + k * 8)
    text(p, 1.50, 1.70, .062, h - .055, .0170, 33, 1.9)
    r = np.random.default_rng(8)
    P = np.stack([np.sort(r.uniform(1.76, 2.30, 13)), m + r.uniform(-.080, .080, 13)], 1)     # and one that nobody has named yet
    for i in range(12):
        if np.hypot(*(P[i + 1] - P[i])) < .13:
            red.line([P[i] * .84 + P[i + 1] * .16, P[i] * .16 + P[i + 1] * .84], .0018)
    for i, q in enumerate(P):
        point(lit, q, .013 if i % 3 else .020, 0)
    a, q, l, soft = p.see(U, V), red.see(U, V), lit.see(U, V), lit.see(U, V, .005)
    c = lerp(c, INK, (a * .85)[..., None])
    c = lerp(c, VIOLET, (q * .90)[..., None])
    c = lerp(c, GLOW, (l * .85)[..., None])
    n1, n2 = S.n[1][s], S.n[2][s]
    d = np.minimum(V, h - V) + .0060 * n2 + .0022 * n1                                       # from the burnt edge inwards: black, brown, scorched
    c = lerp(c, STAIN * .55, (.75 * ss(.050, .016, d))[..., None])
    c = lerp(c, np.array([.010, .008, .007]), (.97 * ss(.020, .008, d))[..., None])
    ember = np.exp(-((d - .0125) / .0026) ** 2) * ss(-.3, .9, n1 + .6 * n2)
    glow = CORE * .85 * l[..., None] + GLOW * (.42 * q + .22 * soft)[..., None] * ss(.010, .026, d)[..., None] + WARM * .030 * ss(.02, .05, d)[..., None] + EMBER * (.80 * ember)[..., None]
    S.put(s, c, np.where(d < .02, .95, .85), 0, n1 * .00016 - a * .0001 - .0010 * ss(.020, .008, d), glow)
    s, U, V, w, h, _ = S.at("roll", 5)                                                       # its end: sheet upon sheet
    k = .5 + .5 * np.sin(V * 2 * math.pi / .0085 + .6 * S.n[2][s])
    S.put(s, lerp(PAPER * .95, STAIN * .30, (k * .85)[..., None]), .9, 0, -k * .0010, 0)


def stars(S):
    """A cut star: dark glass, silver along its ridges, and the light in the middle runs out into its four long points."""
    s, U, V, w, h, _ = S.at("star")
    c, ro, me, H = horse.glass(S, s, U, V, 14, .6)
    x, y = (U / w - .5) * 2, (V / h - .5) * 2
    r, a = np.hypot(x, y), np.arctan2(y, x)
    k = np.abs((np.degrees(a) + 22.5) % 45 - 22.5)                                           # degrees from the nearest ridge
    off = r * np.sin(np.radians(k)) * w / 2
    ridge = ss(.0030, .0018, off)
    axis = np.minimum(np.abs(x), np.abs(y)) * w / 2
    edge = np.abs(((np.degrees(a) + 45) % 90) - 45)
    rim = ss(.0075, .0045, (np.where(True, .92 * .32 / np.maximum(np.cos(np.radians(45 - np.minimum(edge, 45))) * 1. + .0, .2), 0) - r) * w / 2) * 0
    c = lerp(c * 1.25, SILVER, np.maximum(ridge * .85, rim)[..., None])
    g = CORE * (1.05 * np.exp(-(r / .17) ** 1.4))[..., None] + GLOW * (.55 * np.exp(-r / .30))[..., None] + (CORE * .35 + GLOW * .55) * (np.exp(-(axis / .0042) ** 1.3) * ss(1.0, .25, r))[..., None]
    S.put(s, c, lerp(ro, .2, ridge), lerp(me, 1, ridge), H + ridge * .0006, g)


def gill(S):
    """One splinter of a gill: night blue where it grows, full of light towards its point."""
    s, U, V, w, h, _ = S.at("gill")
    c, ro, me, H = horse.glass(S, s, U, V, 27, .5)
    e, t = np.abs(U / w - .5) * 2, V / h
    rib, on = ss(.20, .10, e), ss(.30, 1., t)
    c = lerp(lerp(c, srgb("#6f7fe0"), (on * .75)[..., None]), SILVER, (rib * (1 - on))[..., None])
    S.put(s, c, lerp(ro, .24, rib), lerp(me, 1, rib * (1 - on)), H + rib * .0005, GLOW * (.95 * on ** 1.6 + .30 * ss(.80, 1., e) * ss(.1, .4, t))[..., None] + CORE * (.75 * on ** 3 * ss(.55, .0, e))[..., None])


def wax(S):
    n0, n1, n2, n3 = S.n
    s, U, V, w, h, _ = S.at("wax")
    q = .5 * n2[s] + .5 * n3[s]
    c = lerp(srgb("#eadcc0"), srgb("#c9a878"), (ss(-.6, 2., q) * .7)[..., None])
    c = lerp(c, srgb("#8a6a48"), (.35 * ss(1.2, 2.6, n1[s] + .5 * q))[..., None])
    S.put(s, c, .34 + .08 * ss(-1, 1, n2[s]), 0, .00035 * n2[s] + .0002 * n1[s], WARM * .035)
    s, U, V, w, h, _ = S.at("seal")
    p = Pen(w, h, 2400)
    openbook(p, (w / 2, h / 2 + .008), .036, .0036)
    m, soft = p.see(U, V), p.see(U, V, .002)
    c = lerp(srgb("#7c1f3d"), srgb("#4a1026"), (ss(-1, 1.6, n2[s]) * .7)[..., None])
    c = lerp(c, srgb("#b8486a"), (m * .45)[..., None])
    S.put(s, c, .28 + .1 * ss(-1, 1, n1[s]), 0, soft * .0012 + .0003 * n2[s], 0)
    s, U, V, w, h, _ = S.at("wick", 3)
    t = np.clip(U / w if w > h else V / h, 0, 1)
    along = np.maximum(np.clip(U / w, 0, 1), 0 * t)
    S.put(s, np.zeros(U.shape + (3,), "f4") + [.014, .011, .010], .95, 0, 0, EMBER * (1.2 * ss(.62, .92, along))[..., None])


def main(out):
    os.makedirs(f"{out}/armour", exist_ok=True)
    S = horse.Sheet({"armour": ATLAS}, "armour", out)
    horse.bands(S)
    horse.inside(S)
    for n, draw in dict(neck=d_neck, hip=croc.d_limb, upper=croc.d_limb, under=croc.d_limb, brow=d_brow).items():
        horse.plate(S, n, draw)
    horse.tile(S, "tile_a", (0, 9, 2))
    croc.small(S)
    chart(S), stars(S), gill(S), wax(S)
    S.save(out, "l2_main")
    paintlib.done()
    names = (("", "albedo"), ("_n", "normal"), ("_orm", "orm"), ("_glow", "glow"))
    for a, b in names:
        croc.squeeze(f"{out}/armour/l2_main{a}.png", f"{out}/armour_l2_{b}.png", b)
        os.remove(f"{out}/armour/l2_main{a}.png")
    os.rmdir(f"{out}/armour")
    print("PAINTED", {b: round(os.path.getsize(f"{out}/armour_l2_{b}.png") / 1e6, 2) for _, b in names}, f"picture filled {ATLAS['used']:.0%}")


if __name__ == "__main__":
    horse.FRAME.update(neck=.50, hip=.42, upper=.42, under=.36, brow=.42)
    main(sys.argv[1])
