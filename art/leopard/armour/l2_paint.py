# SPDX-License-Identifier: MIT
"""The Spellbound Barding's pictures on the leopard: python3 -m leopard.armour.l2_paint OUT (from art/). The horse's own painter does the work (art/model/armours/l2_paint.py: the same ink-blue crystal, silver and light);
here is what is engraved on her plates, the shard of the vase, and the two pages: one shows her, spots and all, the other the prints of wet paws."""
import math
import os
import sys
from pathlib import Path

import numpy as np

ART = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ART / "model"), str(ART / "model/armours")]
import l2_paint as horse  # noqa: E402
import paintlib  # noqa: E402
from l2_paint import CORE, GLOW, Pen, circle, line, openbook, srgb, ss, star  # noqa: E402
from paintlib import lerp  # noqa: E402

from .l2_sheet import ATLAS  # noqa: E402

_srgb = horse.srgb
horse.srgb = lambda c: _srgb("#565183") if c == "#a9a0d6" else _srgb(c)                      # her plates are half as large as the horse's: the chipped seams a shade darker, or they were all seams
horse.VEIL = horse.VEIL * .55                                                               # and the ink a little deeper: small pieces catch more of the sky
horse.FRAME.update(back=.62, nape=.40, bladeL=.50, bladeR=.50, haunchL=.50, haunchR=.50, brow=.36)


def rosette(p, c, r, seed, w=.0030):
    """One of her spots, engraved: five strokes in a broken ring, doubled."""
    g = np.random.default_rng(seed)
    n, a = int(g.integers(4, 6)), g.uniform(0, 360)
    for k in range(n):
        h = 180 / n * g.uniform(.55, .80)
        q = r * g.uniform(.92, 1.06)
        m = a + k * 360 / n
        p.ring(c, q, w * 1.5, m - h, m + h, 24)
        p.ring(c, q * .80, w * .5, m - h * .8, m + h * .8, 24)


def d_back(p, w, h):
    """From the saddle to the tail: a line of signs down the spine, the great circle on her croup, her spots left and right of it."""
    c = (w / 2, h * .63)
    circle(p, c, .165, 2, .0032)
    for q in (-1, 1):
        for x, t in ((.022, .0026), (.030, .0010)):
            p.line([(w / 2 + q * x, h * .055), (w / 2 + q * x, c[1] - .172)], t)
            p.line([(w / 2 + q * x, c[1] + .172), (w / 2 + q * x, h * .965)], t)
    for k in range(9):
        p.sign(k * 5 + 1, (w / 2, h * (.085 + k * .043)), .030, .0024)
    for k in range(5):
        p.sign(k * 7 + 3, (w / 2, h * (.825 + k * .032)), .026, .0022)
    for i, (x, y, r) in enumerate(((.17, .11, .040), (.83, .12, .046), (.30, .20, .036), (.68, .25, .043), (.15, .33, .050), (.86, .36, .044), (.31, .39, .040), (.70, .42, .030), (.13, .55, .042), (.88, .58, .048), (.15, .76, .044), (.84, .78, .040), (.30, .86, .036), (.68, .88, .036))):
        rosette(p, (w * x, h * y), r, i)
    for q in (-1, 1):                                                                       # two long lines swing from the saddle round the circle to the tail
        t = np.linspace(0, 1, 70)
        for z, wide in ((0, .0030), (.010, .0011)):
            x = w / 2 + q * (.085 + z + .150 * np.exp(-((t - .60) / .17) ** 2))
            p.line(np.stack([x, h * (.05 + .90 * t)], 1), wide)


def d_nape(p, w, h):
    for k in range(13):
        p.sign(k * 5 + 2, (w / 2, h * (.07 + k * .072)), .034, .0024)
    for q in (-1, 1):
        p.line([(w / 2 + q * .030, .03), (w / 2 + q * .030, h - .03)], .0024)
        for k in range(6):
            rosette(p, (w / 2 + q * .058, h * (.12 + .155 * k + (.05 if q > 0 else 0))), .017, k + 30, .0018)


def d_blade(p, w, h):
    c = (w * .50, h * .40)
    for z, t in ((.098, 1.), (.090, .45), (.070, .6), (.030, .7)):
        p.ring(c, z, .0036 * t)
    star(p, c, .070, 7, 3, .0022, -90)
    for k in range(9):
        a = math.radians(k * 40)
        p.sign(k + 4, (c[0] + .080 * math.cos(a), c[1] + .080 * math.sin(a)), .013, .0014, k * 40 + 90)
    for i, (x, y, r) in enumerate(((.30, .10, .024), (.72, .12, .026), (.24, .70, .030), (.74, .69, .032), (.50, .83, .034))):
        rosette(p, (w * x, h * y), r, i + 50)


def d_haunch(p, w, h):
    for i, (x, y, r) in enumerate(((.30, .12, .030), (.70, .20, .036), (.30, .34, .038), (.72, .46, .042), (.30, .62, .040), (.70, .72, .032), (.50, .87, .030))):
        rosette(p, (w * x, h * y), r, i + 70)
    t = np.linspace(0, 1, 60)
    for z in (0, .009):
        p.line(np.stack([w * (.05 + .90 * t), h * (.20 + .10 * np.sin(math.pi * t)) + z], 1), .0026 if z == 0 else .0010)


def d_brow(p, w, h):
    """The house sign between her ears, the strokes of a cat's forehead below it, and writing along the long lines."""
    openbook(p, (w / 2, h * .20), .030, .0020)
    p.line([(w / 2, h * .34), (w / 2, h * .93)], .0024)
    t = np.linspace(0, 1, 30)
    for q in (-1, 1):
        for k, (x0, y0, x1, y1) in enumerate(((.07, .40, .16, .80), (.15, .44, .30, .76), (.24, .50, .42, .73))):
            x = w * (.5 + q * (x0 + (x1 - x0) * t ** 1.4))
            y = h * (y0 + (y1 - y0) * t)
            p.line(np.stack([x, y], 1), .0034), p.line(np.stack([x + q * .0065, y + .003], 1), .0010)
        for k in range(8):
            p.sign(k * 7 + (q > 0), (w / 2 + q * w * .30, h * (.05 + k * .042)), .014, .0012)


def vase(d, a, x, y):
    """Blue on white, on the piece the spell never found: the shoulder of a vase, two bands, waves, and a fish that leaps between them. That is why she sat on the shelf. x, y: from the piece's middle."""
    p = Pen(.30, .30, 1800)
    c = np.array([.150, .145])
    t = np.linspace(0, 2 * math.pi, 60)
    body = np.stack([c[0] - .006 + .034 * np.cos(t), c[1] + .0125 * np.sin(t) * (1 + .25 * np.cos(t)) - .010 * np.cos(t) ** 2], 1)
    p.fill(body)
    p.fill([(c[0] - .036, c[1] - .008), (c[0] - .060, c[1] - .030), (c[0] - .054, c[1] - .008), (c[0] - .062, c[1] + .010)])
    p.line([(c[0] - .010, c[1] - .018), (c[0] + .004, c[1] - .028), (c[0] + .012, c[1] - .017)], .0030)
    p.d.ellipse([(c[0] + .0135) * p.k, (c[1] - .0125) * p.k, (c[0] + .0185) * p.k, (c[1] - .0075) * p.k], fill=0)
    p.line(np.stack([c[0] + .006 + .006 * np.cos(np.linspace(-1.2, 1.2, 9)), c[1] - .006 + .011 * np.sin(np.linspace(-1.2, 1.2, 9))], 1), .0013, fill=0)
    for k in range(4):
        p.line([(c[0] - .024 + k * .007, c[1] - .009), (c[0] - .027 + k * .007, c[1] - .002), (c[0] - .024 + k * .007, c[1] + .005)], .0010, fill=0)
    for y0, w in ((.046, .0045), (.054, .0014), (-.050, .0014), (-.058, .0045)):
        p.line([(0, c[1] + y0), (.3, c[1] + y0)], w)
    u = np.arange(0, .30, .002)
    for y0 in (.030, .038):
        p.line(np.stack([u, c[1] + y0 + .0036 * np.abs(np.sin(u * 150 + y0 * 200))], 1), .0013)
    return p.see(x + c[0], y + c[1], .0004)


SIDE = [(38, 192), (36, 184), (46, 164), (58, 144), (66, 139), (68, 131), (76, 138), (100, 133), (130, 132), (165, 137), (200, 146), (250, 153), (300, 151), (345, 154), (368, 162), (388, 177), (410, 196), (438, 222), (470, 247), (505, 264), (545, 271), (580, 266), (606, 251), (622, 234), (632, 228), (637, 236), (628, 256),
        (608, 277), (575, 294), (535, 301), (498, 296), (462, 279), (430, 252), (405, 226), (393, 214), (383, 232), (383, 262), (378, 290), (370, 303), (320, 305), (316, 296), (330, 285), (350, 283), (346, 262), (322, 246), (300, 233), (270, 228), (232, 231), (208, 238), (207, 268), (207, 296), (202, 304), (150, 306), (148, 297), (172, 284), (176, 262),
        (174, 240), (150, 238), (126, 230), (106, 214), (94, 190), (80, 192), (62, 200), (46, 199)]


def her():
    """For the right page: her outline, the splinters over her back as they hang, and in light what the book has only from memory: her spots."""
    g = np.random.default_rng(3)
    spot = lambda x, y, r, n=7: [(x + r * g.uniform(.8, 1.15) * math.cos(k * 2 * math.pi / n), y + r * g.uniform(.7, 1.0) * math.sin(k * 2 * math.pi / n)) for k in range(n)]
    spots = [spot(x, y, r) for x, y, r in ((120, 160, 7), (150, 158, 8), (184, 166, 9), (146, 186, 9), (186, 200, 10), (232, 176, 11), (262, 196, 10), (238, 206, 8), (296, 176, 11), (292, 208, 9), (336, 178, 11), (330, 210, 10), (364, 192, 9), (364, 222, 8), (358, 250, 6), (194, 236, 6), (190, 264, 5), (420, 220, 6), (450, 247, 6), (484, 270, 6), (520, 284, 7), (558, 282, 7), (592, 270, 7))]
    plates = [[(232, 138), (262, 134), (268, 146), (240, 149)], [(268, 133), (296, 131), (300, 144), (272, 146)], [(304, 130), (330, 133), (326, 147), (306, 144)], [(336, 134), (360, 143), (356, 157), (332, 149)], [(364, 146), (384, 160), (380, 170), (360, 159)], [(118, 118), (146, 119), (148, 128), (120, 127)], [(152, 119), (182, 125), (180, 134), (154, 129)]]
    P = np.array(SIDE, float)
    return dict(box=(*(P.min(0) - [4, 22]), *(P.max(0) + 4)), horse=SIDE, pieces=plates, lost=spots)


def paws(S):
    """She walked over the left page while the ink was wet."""
    s, U, V, w, h, _ = S.at("page_l")
    p = Pen(w, h, 3000)
    for (x, y), turn, k in (((.052, .172), -24, 1.), ((.112, .088), -10, .8)):
        t = math.radians(turn)
        R = np.array([[math.cos(t), -math.sin(t)], [math.sin(t), math.cos(t)]])
        a = np.linspace(0, 2 * math.pi, 40)
        pad = np.stack([.0195 * np.cos(a), .0150 * np.sin(a) + .0045 * np.cos(2 * a) + .003], 1)
        p.fill(pad @ R.T * k + [x, y])
        for tx, ty in ((-.0215, -.0145), (-.0080, -.0255), (.0085, -.0252), (.0215, -.0138)):
            p.fill((np.stack([.0066 * np.cos(a), .0090 * np.sin(a)], 1) + [tx, ty]) @ R.T * k + [x, y])
    m = p.see(U, V, .0006) * (.72 + .22 * ss(-1.2, 1., S.n[1][s]))
    S.c[s] = lerp(S.c[s], srgb("#1d1a33"), m[..., None])
    S.r[s] = lerp(S.r[s], .42, m)
    S.g[s] = S.g[s] * (1 - m)[..., None]


def loose(S, name, seed):
    """A loose page with writing on it and one sign that shines."""
    s, U, V, w, h, _ = S.at(name, 3)
    c, d = horse.paper(S, s, U, V, w, h, seed)[:2]
    p, l = Pen(w, h, 2500), Pen(w, h, 2500)
    horse.text(p, .016, w - .014, .062 if seed % 2 else .024, h - .016, .0125, 20 + seed, 1.8)
    if seed % 2:
        l.sign(0, (w / 2, .034), .030, .0028), l.ring((w / 2, .034), .024, .0014)
    else:
        rosette(l, (w * .5, h * .62), .026, 4, .0022)
    m, q, b = p.see(U, V), l.see(U, V), l.see(U, V, .003)
    m = m * (1 - ss(.02, .2, b))
    c = lerp(c, horse.INK, (m * .85)[..., None])
    c = lerp(c, srgb("#4b2a78"), (q * .8)[..., None])
    S.put(s, c, .85, 0, S.n[1][s] * .00012 - m * .0001, CORE * .55 * q[..., None] + GLOW * .22 * b[..., None])


def main(out):
    os.makedirs(f"{out}/armour", exist_ok=True)
    A = ATLAS
    A["size"]["page_r"][2]["drawing"] = her()
    horse.pottery = vase
    S = horse.Sheet({"armour": A}, "armour", out)
    horse.bands(S), horse.inside(S)
    for k, d in dict(back=d_back, nape=d_nape, bladeL=d_blade, bladeR=d_blade, haunchL=d_haunch, haunchR=d_haunch, brow=d_brow).items():
        horse.plate(S, k, d)
    horse.stone(S, "kite", 5)
    for k, word in (("tile_neck", (0, 9, 2, 6)), ("tile_tail", (3,)), ("ferrule", (5,))):
        horse.tile(S, k, word)
    s, U, *_ = S.at("spot", 5)                                                              # what is only remembered shines faintly: the signs that hold stay the brightest
    S.put(s, np.ones(U.shape + (3,), "f4") * GLOW * .8, .5, 0, 0, np.ones(U.shape + (3,), "f4") * lerp(CORE, GLOW, .85) * .34 * (.8 + .2 * S.n[2][s].clip(-1, 1))[..., None])
    horse.book(S), paws(S)
    for k in ("page_l", "page_r"):                                                          # the open pages lie in the middle of what the player sees: at night a warm shimmer, no lamp; her spots on them stay bright
        i = S.at(k)[0]
        g = S.g[i]
        S.g[i] = g * (1 - .68 * ((g[..., 0] - g[..., 2]) / (g[..., 0] + 1e-4) * 2).clip(0, 1))[..., None]
    for i, k in enumerate(("sheet0", "sheet1")):
        loose(S, k, i)
    S.save(out, "l2")
    paintlib.done()
    for a, b in (("", "albedo"), ("_n", "normal"), ("_orm", "orm"), ("_glow", "glow")):
        os.replace(f"{out}/armour/l2{a}.png", f"{out}/armour_l2_{b}.png")
    os.rmdir(f"{out}/armour")
    print("PAINTED", {q: round(os.path.getsize(f"{out}/armour_l2_{q}.png") / 1e6, 2) for q in ("albedo", "normal", "orm", "glow")}, f"picture filled {A['used']:.0%}")


if __name__ == "__main__":
    main(sys.argv[1])
