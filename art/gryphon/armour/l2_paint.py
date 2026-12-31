# SPDX-License-Identifier: MIT
"""The pictures of the gryphon's Spellbound Barding: python3 -B -m gryphon.armour.l2_paint OUT (from art/). Crystal, silver, breaks and signs come from the horse's own painter (art/model/armours/l2_paint.py); here are the drawings on the
gryphon's plates and the second picture, cut out: feathers that are written. Every barb is a line of writing. First they are folded out of the book's pages, then paper that goes over into light, then light alone, at last only a sketch."""
import math
import os
import sys
from pathlib import Path

import numpy as np

ART = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ART / "model")]
import paintlib  # noqa: E402

from croc.armour import l2_paint as croc  # noqa: E402  (it brings the horse's painter and the cracks)
from croc.armour.l2_paint import CORE, GLOW, INK, PAPER, SILVER, STAIN, WARM, Pen, horse, light, openbook  # noqa: E402
from paintlib import lerp, srgb, ss  # noqa: E402

from .l2_break import PLATES, cells  # noqa: E402,F401
from .l2_sheet import ATLAS, SOFT, SOFTS  # noqa: E402

VIOLET = srgb("#5a2f86")
RIB, SLOPE = .0120, .75                                                                     # from barb to barb; how steeply they run to the edge


# ------------------------------------------------------------------------------------------------ a feather: x from its shaft, y from its root, in metres
def half(y, w, h):
    """How far its edge is from the shaft."""
    t = np.clip(np.asarray(y, float) / h, 0, 1)
    return (w / 2 - .006) * (1 - (1 - np.clip(t / .40 + .012, 0, 1)) ** 2.3) ** .62 * np.clip(1 - (np.maximum(t - .30, 0) / .685) ** 1.75, 0, 1) ** .80


def scribble(p, a, b, size, width, r):
    """A line of small writing from a to b: strokes, not letters of any alphabet."""
    a, b = np.asarray(a, float), np.asarray(b, float)
    l = np.linalg.norm(b - a)
    d = (b - a) / max(l, 1e-9)
    n, x = np.array([-d[1], d[0]]), 0.
    while x < l - .003:
        k = min(r.uniform(.005, .015), l - x)
        t = np.arange(0, k, .0010)
        p.line(a + d * (x + t)[:, None] + n * (size * np.sign(np.sin(t * 2900 + r.random() * 6)) * r.uniform(.35, 1.25, len(t)))[:, None], width)
        x += k + .0030


def barbs(p, w, h, r, y0=.10, y1=.93, size=.0023, width=.0012, sparse=1, inner=.0050, cx=None):
    """The writing: from the shaft out and up to the edge, line upon line."""
    cx = w / 2 if cx is None else cx
    for k, y in enumerate(np.arange(h * y0, h * y1, RIB * sparse)):
        for s in (-1, 1):
            x = np.linspace(inner, w / 2, 40)
            on = x < half(y + (x - inner) * SLOPE, w, h) - .0055
            if on.sum() > 3:
                e = x[on][-1] * (1 if r.random() > .12 else r.uniform(.5, .9))
                scribble(p, (cx + s * inner, y), (cx + s * e, y + (e - inner) * SLOPE), size, width, r)


def outline(p, w, h, width, dash=None):
    y = np.linspace(.004, h * .985, 90)
    for s in (-1, 1):
        P = np.stack([w / 2 + s * half(y, w, h), y], 1)
        p.dash(P, width, *dash) if dash else p.line(P, width)
    p.line([(w / 2, .002), (w / 2, h * .93)], width) if not dash else p.dash([(w / 2, .002), (w / 2, h * .95)], width, .016, .006)


def feather(S, name, kind, k):
    s, U, V, w, h, _ = S.at(name, 4)
    r = np.random.default_rng(k + 3)
    x, n1, n0 = np.abs(U - w / 2), S.n[1][s], S.n[0][s]
    d = half(V, w, h) - x                                                                   # metres inside its edge
    ink, red, lit, thin = Pen(w, h, 2600), Pen(w, h, 2600), Pen(w, h, 2600), Pen(w, h, 2600)
    big = h > .5
    paper = np.zeros(U.shape, "f4")
    if kind in ("page", "half"):
        paper += 1
        for _ in range(2 if kind == "page" else 1):                                          # torn in between two lines, as feathers part
            y, q, deep = r.uniform(.45, .80) * h, r.choice([-1, 1]), r.uniform(.012, .030)
            gap = np.abs(V - y - x * SLOPE) - .0032 * ss(half(y, w, h) - deep, half(y, w, h), x)
            paper = np.where((np.sign(U - w / 2) == q) & (gap < 0), 0, paper)
        paper = paper * (d > .0012 * n0 + .0016 * n1 - .0005)
        barbs(ink, w, h, r, .10, .90, .0024, .0012, 1.35)
        if k % 2 == 0:
            red.sign(k * 3 + 1, (w / 2 - .024 * (-1) ** (k // 2), h * .26), .026, .0026)
    to = 9.
    if kind == "half":
        to = h * (.40 + .06 * (k % 3)) + .35 * x + .010 * n1 + .006 * n0 - V                     # metres before the place where the paper ends
        paper = paper * (to > 0)
    if kind != "page":
        outline(lit, w, h, .0034 if kind != "draft" else .0032, None if kind != "draft" else (.020, .009))
        if kind != "draft":
            barbs(thin, w, h, r, .06 if kind == "light" else .30, .95, .0024, .0012, 1 if not big else 1.25)
        else:                                                                               # only where they will go
            for y in np.arange(h * .16, h * .86, .034):
                for q in (-1, 1):
                    e = half(y + .03 * SLOPE, w, h) * .62
                    lit.line([(w / 2 + q * .004, y), (w / 2 + q * e, y + (e - .004) * SLOPE)], .0018)
    m, q, l, t = ink.see(U, V), red.see(U, V), lit.see(U, V), thin.see(U, V)
    halo = np.maximum(lit.see(U, V, .0032), .7 * thin.see(U, V, .0020))
    if big:                                                                                 # a long one fades towards its root: there it goes over into the wing
        f = ss(.02, .22, V / h)
        l, t, halo = l * f, t * f, halo * f
    lights = np.clip(np.maximum(l, t) + .45 * halo, 0, 1) * (1 - paper)
    c, _ = horse.paper(S, s, U, V, w, h, k)
    c = c * np.array([1.0, .97, .90]) * (lerp(.34, 1.22, ss(.04, .80, V / h)) * (.98, 1.12, .84, 1.05, .93)[k % 5])[..., None]                 # dark at its root: there the next one lies over it
    c = lerp(c, STAIN * .8, (ss(.012, .0, d + .004 * n1) * .70 + .35 * ss(.10, .0, V / h))[..., None])
    c = c * (np.where(U < w / 2, 1.06, .84) * (1 - .10 * (np.abs(((V - x * SLOPE) / RIB / 1.35) % 1 - .5) > .42)))[..., None]     # folded along the middle, and a fine fold between the lines
    c = lerp(c, STAIN * .45, (.75 * np.exp(-(x / .0011) ** 2))[..., None])
    c = lerp(c, INK, (m * .80)[..., None])
    c = lerp(c, VIOLET, (q * .92)[..., None])
    p3 = paper[..., None]
    c = np.where(p3 > 0, c, GLOW * .55)
    burn = np.exp(-np.maximum(d, 0) / .0030) * ss(-.1, 1.0, n1 + .5 * n0) if kind == "page" else np.exp(-np.maximum(to, 0) / .0060)
    g = p3 * (WARM * .030 * (1 - .8 * m)[..., None] + GLOW * (.55 * q + (.45 if kind == "page" else .95) * burn)[..., None] + CORE * ((kind != "page") * .5 * np.exp(-np.maximum(to, 0) / .0022 + 0 * d))[..., None])
    g = g + (1 - p3) * ((CORE * .28 + GLOW * .62) * np.maximum(l, .72 * t)[..., None] + horse.SINK * (.75 * halo)[..., None])
    A = np.maximum(paper, lights * (1 if kind != "draft" else .92))
    S.put(s, c, .85, 0, 0, g, A)


def pen(S):
    """One of the mage's own pens: a goose feather, stripped where he held it, cut to a nib, blue with ink to the fingers."""
    s, U, V, w, h, _ = S.at("pen", 4)                                                         # V: 0 the nib, h the feather's end
    x, y, n0, n1 = U - w / 2 - .010 * np.sin(V / h * 2.6), V / h, S.n[0][s], S.n[1][s]
    e = (w / 2 - .012) * ss(.30, .46, y) * np.sqrt(np.clip(1 - (np.maximum(y - .52, 0) / .47) ** 2.4, 0, 1)) * np.where(x < 0, .62, 1)
    slit = np.abs((V - np.abs(x) * 1.3) % .083 - .04) < .0016 * ss(.4, 1., np.abs(x) / np.maximum(e, 1e-4))
    vane = (np.abs(x) < e + .0010 * n0) & ~slit
    shaft = np.abs(x) < np.interp(y, [0, .045, .05, .3, 1], [.0006, .0046, .0050, .0042, .0010])
    barb = .5 + .5 * np.sin((V - np.abs(x) * 1.3) * 2 * math.pi / .0042 + n1)
    c = lerp(srgb("#b9bed0"), srgb("#f1f0ec"), (.45 + .35 * barb + .25 * n1)[..., None].clip(0, 1))
    c = lerp(c, srgb("#5d6aa8"), (ss(.80, 1., y + .04 * n1) * .85)[..., None])
    c = np.where(shaft[..., None], lerp(srgb("#e9dcc0"), srgb("#a98f66"), ss(.0, 1., np.abs(x) / .005)[..., None]), c)
    c = lerp(c, np.array([.030, .028, .090]), (ss(.20, .10, y + .03 * n1) * shaft)[..., None])
    c = np.where((shaft & (np.abs(x) < .0007) & (y < .045))[..., None], 0, c)
    S.put(s, c, .7, 0, 0, (GLOW * (1.0 * ss(.055, .010, y) * shaft)[..., None]), np.where(vane | shaft, 1., 0.))


def words(S):
    s, U, V, w, h, _ = S.at("words", 4)
    p, r = Pen(w, h, 2600), np.random.default_rng(2)
    scribble(p, (.004, h / 2), (w - .004, h / 2), .0062, .0026, r)
    m, b = p.see(U, V), p.see(U, V, .0035)
    S.put(s, np.zeros(U.shape + (3,), "f4") + GLOW * .55, .85, 0, 0, (CORE * .28 + GLOW * .62) * m[..., None] + horse.SINK * (.75 * b)[..., None], np.clip(m + .55 * b, 0, 1))


# ------------------------------------------------------------------------------------------------ what is engraved on the plates: feathers, before it lost them
def quill(p, c, long, wide, turn, width=.0030, n=9):
    """A feather as an engraver sees it; c its root, turn 0: its point down (degrees)."""
    a = math.radians(turn)
    M = np.array([[math.cos(a), -math.sin(a)], [math.sin(a), math.cos(a)]])
    at = lambda x, y: np.asarray(c, float) + np.stack([np.asarray(x, float) + 0 * np.asarray(y, float), np.asarray(y, float) + 0 * np.asarray(x, float)], -1) @ M
    e = lambda y: half(y, wide + .012, long)
    y = np.linspace(.01 * long, .985 * long, 40)
    for s in (-1, 1):
        p.line(at(s * e(y), y), width)
        for t in np.linspace(.16, .80, n):
            x = np.linspace(0, wide / 2, 12)
            z = t * long + x * .8
            on = x < e(z) * .86
            p.line(at(s * x[on], z[on]), width * .55) if on.sum() > 1 else None
    p.line(at(np.zeros(2), np.array([-.10, .94]) * long), width * 1.1)


def d_brow(p, w, h):
    """One great feather from the beak back over the crown, the house sign on its root, a line of writing along both edges."""
    openbook(p, (w / 2, h * .80), .040, .0034)
    quill(p, (w / 2, h * .70), h * .62, w * .30, 180, .0036, 13)
    for q in (-1, 1):
        for z, t in ((.245, .0032), (.375, .0016)):
            y = np.linspace(.03, .80, 30)
            p.line(np.stack([w / 2 + q * w * (z - .10 * ss(.30, .0, y)), y * h], 1), t)
        for k in range(15):
            y = .06 + k * .049
            p.sign(k * 7 + (q > 0), (w / 2 + q * w * (.310 - .10 * ss(.30, .0, y)), y * h), .036, .0030)


def d_croup(p, w, h):
    c = (w / 2, h * .50)
    for z, t in ((.36, .0046), (.335, .0018), (.115, .0036)):
        p.ring(c, h * z, t)
    for k in range(12):
        quill(p, (c[0] + h * .125 * math.sin(math.radians(k * 30)), c[1] + h * .125 * math.cos(math.radians(k * 30))), h * .20, .046, k * 30, .0024, 4)
    for q in (-1, 1):
        for k in range(6):
            quill(p, (w / 2 + q * (h * .40 + k * .043), h * .30), h * .42, .042, 0, .0026, 6)
        for y in (.17, .86):
            p.line([(w / 2 + q * h * .39, h * y), (w / 2 + q * (w / 2 - .03), h * y)], .0026)


def d_limb(p, w, h):
    c = (w / 2, h * .50)
    for z, t in ((.40, .0042), (.365, .0018)):
        p.ring(c, min(w, h) * z, t)
    quill(p, (w / 2, h * .22), h * .56, w * .22, 0, .0034, 8)
    for q in (-1, 1):
        for k in range(3):
            p.sign(k * 4 + (q > 0), (w / 2 + q * w * .235, h * (.36 + k * .14)), .038, .0030)


def d_arm(p, w, h):
    n = max(2, int(round((w - .06) / .115)))
    for k in range(n):
        quill(p, (.035 + (w - .07) * (k + .10) / n, h * .5), (w - .07) / n * .92, h * .40, 90, .0030, 6)
    for q in (.17, .83):
        p.line([(.03, h * q), (w - .03, h * q)], .0026)


def d_wrist(p, w, h):
    for k in range(5):
        p.sign(k * 5 + 2, (w * (k + .9) / 5.8, h * .5), .050, .0036)
    for q in (.25, .75):
        p.line([(.026, h * q), (w - .026, h * q)], .0026)


def small(S):
    s, U, V, w, h, _ = S.at("silver")
    c, r = horse.silver(S, s, U)
    S.put(s, c, r, 1, S.n[1][s] * .00012 + S.n[0][s] * .00004, 0)
    s, U, V, w, h, _ = S.at("quill")                                                         # a splinter: dark at its root, lit towards its point
    c, ro, me, H = horse.glass(S, s, U, V, 21, .5)
    e, t = np.abs(U / w - .5) * 2, V / h
    S.put(s, lerp(c, srgb("#5866b4"), (.6 * ss(.4, 1., t))[..., None]), ro, me, H, light((1 - e) * w * .5, .006, .0022, .10) + GLOW * (.30 * ss(.5, 1., t))[..., None])
    s, U, V, w, h, _ = S.at("glass")                                                         # the inkwell: u round it, v from its neck down; the ink is light
    c, ro, me, H = horse.glass(S, s, U, V, 9, .5)
    ink = ss(.0, .004, V - h * (.42 + .035 * np.sin(U / w * 2 * math.pi)))
    top = np.exp(-np.abs(V - h * (.42 + .035 * np.sin(U / w * 2 * math.pi))) / .0016)
    face = np.exp(-((((U / w * 6) % 1) - .5) / .46) ** 8)
    cs, rs = horse.silver(S, s, H)
    rim = np.maximum(ss(.010, .008, V), ss(.0060, .0045, h - V))
    c = lerp(lerp(c, srgb("#7a68e0"), (.7 * ink)[..., None]) * (.6 + .4 * face)[..., None], cs, rim[..., None])
    g = GLOW * (ink * (.55 + .30 * S.n[2][s].clip(-1, 1)) * (.45 + .55 * face) + .10 * (1 - ink))[..., None] + CORE * (.8 * top)[..., None]
    S.put(s, c, lerp(ro, rs, rim), lerp(me * .4, 1, rim), H, g * (1 - rim)[..., None])
    s, U, V, w, h, _ = S.at("horn")                                                          # a pen's shaft and nib: v from the nib up
    t = V / h
    c = lerp(srgb("#e9dcc0"), srgb("#a98f66"), (.35 + .3 * S.n[1][s] + .3 * ss(.6, 1., t))[..., None].clip(0, 1))
    c = lerp(c, np.array([.030, .028, .090]), ss(.42, .22, t + .05 * S.n[1][s])[..., None])
    S.put(s, c, .42, 0, S.n[1][s] * .0001, GLOW * (.9 * ss(.14, .02, t))[..., None])


def main(out):
    os.makedirs(f"{out}/armour", exist_ok=True)
    S = horse.Sheet({"armour": ATLAS}, "armour", out)
    horse.bands(S), horse.inside(S)
    for n, draw in dict(brow=d_brow, croup=d_croup, haunch=d_limb, shoulder=d_limb, arm=d_arm, fore=d_arm, wrist=d_wrist).items():
        horse.plate(S, n, draw)
    small(S)
    S.save(out, "l2_main")
    S = horse.Sheet({"soft": SOFT}, "soft", out)
    S.A[:] = 0
    S.c[:] = GLOW
    for i, (n, (_, _, kind)) in enumerate(SOFTS.items()):
        if kind in ("page", "half", "light", "draft"):
            feather(S, n, kind, i)
    pen(S), words(S)
    S.save(out, "l2_soft", orm=False, alpha=True)
    paintlib.done()
    names = (("", "albedo"), ("_n", "normal"), ("_orm", "orm"), ("_glow", "glow"))
    for a, b in names:
        croc.squeeze(f"{out}/armour/l2_main{a}.png", f"{out}/armour_l2_{b}.png", b)
        os.remove(f"{out}/armour/l2_main{a}.png")
    from PIL import Image
    a = np.asarray(Image.open(f"{out}/armour/l2_soft.png")).astype(int)
    a[..., :3] = np.minimum((a[..., :3] + 2) // 4 * 4, 255)
    a[..., 3] = np.minimum((a[..., 3] + 8) // 17 * 17, 255)
    Image.fromarray(a.astype("uint8")).save(f"{out}/armour_l2_soft.png", optimize=True)
    croc.squeeze(f"{out}/armour/l2_soft_glow.png", f"{out}/armour_l2_soft_glow.png", "glow")
    for k in ("l2_soft", "l2_soft_glow"):
        os.remove(f"{out}/armour/{k}.png")
    os.rmdir(f"{out}/armour")
    print("PAINTED", {b: round(os.path.getsize(f"{out}/armour_l2_{b}.png") / 1e6, 2) for b in ("albedo", "normal", "orm", "glow", "soft", "soft_glow")}, f"pictures filled {ATLAS['used']:.0%} {SOFT['used']:.0%}")


if __name__ == "__main__":
    horse.FRAME.update(brow=.36, croup=.46, haunch=.42, shoulder=.42, arm=.34, fore=.34, wrist=.32)
    main(sys.argv[1])
