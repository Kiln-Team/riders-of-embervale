# SPDX-License-Identifier: MIT
"""The pictures of the scorpion's Spellbound Barding: python3 -m scorpion.armour.l2_paint OUT (from art/). Glass, silver, light, signs, the breakfast plate, the pages and the book are painted by the horse's own painter (art/model/armours/l2_paint.py);
here are only the pieces the horse doesn't have: the quill the tail has become, its splinters, the nib, and the drawings on this animal's plates. The book shows this armor as it was."""
import math
import os
import sys
from pathlib import Path

import numpy as np
from PIL import Image

ART = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ART / "model")]
import paintlib  # noqa: E402
from armours import l2_paint as horse  # noqa: E402
from armours.l2_paint import CORE, DEEP, DULL, GLOW, INK, PAPER, SILVER, SINK, STAIN, VEIL, Pen, circle, glass, light, lerp, line, openbook, silver, srgb, star  # noqa: E402
from armours.t1_paint import fewer  # noqa: E402
from paintlib import normal_png, save_orm, save_rgb, ss  # noqa: E402

from . import l2 as shape  # noqa: E402
from .sheets import plain, tight  # noqa: E402

cells = shape.cells
D, WHOLE = shape.DENSITY, shape.WHOLE
QUILL = (3.55, .92)                                                                          # metres along the tail, and from the middle of its back to the middle of its belly
#        piece: metres of it, how much larger than that in the picture
SIZE = {"break": (WHOLE, shape.BREAK, 1), "edge": (WHOLE, shape.EDGE, 1), "trim": (WHOLE, .020, 1), "light": (WHOLE, .008, 1), "rune": (WHOLE, .008, 1),
        **{k: (*cells.SIZE[k], 1) for k in ("croup2", "palmL", "palmR", "tailA", "tailB")}, "maskL": (*cells.SIZE["maskL"], 1), "maskR": (*cells.SIZE["maskR"], 1),
        "quill": (2.45, .46, 1), "barbt": (.50, .060, 1.4), "barbm": (.36, .060, 1.4), "nib": (.72, .30, 1), "tile": (.19, .070, 1.8), "kite": (.05, .14, 1.4), "stone0": (.13, .20, 1.1), "stone1": (.13, .20, 1.1), "drop": (.05, .17, 1.3), "corner": (.07, .07, 1),
        "page_r": (.235, .345, 1.75), "page_l": (.235, .345, 1.75), "pages": (.45, .050, 1), "cover": (.249, .381, 1.1), "sheet0": (.20, .28, 1.4), "sheet1": (.20, .28, 1.4), "sheet2": (.20, .28, 1.4), "inside": (.25, .25, 1), "inkglass": (.20, .10, 1)}
ATLAS = tight({k: (w * z, h * z, k) for k, (w, h, z) in SIZE.items()}, density=D)
horse.FRAME.update(maskL=.42, maskR=.42, tailA=.70, tailB=.70, palmL=.75, palmR=.75, croup2=.9)


class Sheet(horse.Sheet):
    """As the horse's, but a piece may lie larger in the picture than it is."""

    def at(S, name, margin=6):
        s, u, v, w, h, o = super().at(name, margin)
        S.z = SIZE[name][2]
        o = dict(o)
        if name in shape.CUT:
            q, own = np.array(shape.CUT[name][0], float), shape.CUT[name][1]
            o["line"] = ((q - q.min(0)) / np.ptp(q, 0) * [w / S.z, h / S.z]).tolist()
            o["broken"] = [i for i in range(len(q)) if i not in own]
        return s, u / S.z, v / S.z, w / S.z, h / S.z, o

    def put(S, s, c=None, r=None, m=None, H=None, g=None, A=None):
        super().put(s, c, r, m, None if H is None else np.asarray(H) * S.z, g, A)


# ------------------------------------------------------------------------------------------------ drawn on the plates
def d_palm(p, w, h):
    c, r = (w / 2, h / 2), h * .43
    circle(p, c, r, 3, .0036)
    for q in (-1, 1):
        for z, t in ((-.052, .0030), (-.040, .0012), (.040, .0012), (.052, .0030)):
            p.line([(c[0] + q * math.sqrt(r * r - z * z), c[1] + z), (c[0] + q * (w / 2 - .035), c[1] + z)], t)
        for k in range(8):
            p.sign(k * 5 + (q > 0) * 3, (c[0] + q * (r + .035 + k * .048), c[1]), .050, .0036)
        for z in (-.115, .115):
            t = np.linspace(0, 1, 70)
            for e in (1, -1):
                p.line(np.stack([c[0] + q * (r + .03 + t * (w / 2 - r - .08)), c[1] + z + e * .018 * np.sin(t * 5 * np.pi)], 1), .0028)


def d_tail(p, w, h):
    horse.d_flank(p, w, h)
    for q in (-1, 1):
        for z in (-.034, .034):
            p.line([(w / 2 + q * h * .37, h / 2 + z), (w / 2 + q * (w / 2 - .03), h / 2 + z)], .0022)


def d_tail2(p, w, h):
    for z in (.24, .76):
        for k in range(15):
            p.sign(k * 7 + int(z * 9), (w * (k + .9) / 16.8, h * z), .042, .0030)
    for z in (.33, .36, .64, .67):
        p.line([(.03, h * z), (w - .03, h * z)], .0030 if z in (.33, .67) else .0012)
    t = np.linspace(0, 1, 160)
    for e in (1, -1):
        p.line(np.stack([.04 + t * (w - .08), h * .5 + e * .038 * np.sin(t * 9 * np.pi)], 1), .0036)
    for k in range(9):
        p.ring((.04 + (w - .08) * (k + .5) / 9, h * .5), .012, .0020)


def d_mask(p, w, h):
    """The wake: three long lines run back from the brim, writing between the first two."""
    t = np.linspace(0, 1, 60)
    y = lambda z: h * (.5 + (z - .5) * (.72 + .28 * np.sin(np.pi * t)))
    for z, e in ((.26, .0030), (.29, .0012), (.60, .0012), (.63, .0030), (.80, .0018)):
        p.line(np.stack([.02 + t * (w - .04), y(z)], 1), e)
    for k in range(21):
        f = (k + .6) / 21.4
        p.sign(k * 5 + 1, (.02 + f * (w - .04), float(np.interp(f, t, y(.445)))), .046, .0030)


def d_rump(p, w, h):
    c, r = (w / 2, h / 2), h * .42
    circle(p, c, r, 5, .0036)
    for q in (-1, 1):
        for k in range(4):
            p.sign(k * 5 + (q > 0) * 2, (c[0] + q * (r + .035 + k * .043), c[1]), .046, .0034)
        for z, t in ((-.040, .0028), (.040, .0028)):
            p.line([(c[0] + q * math.sqrt(r * r - z * z), c[1] + z), (c[0] + q * (w / 2 - .035), c[1] + z)], t)


# ------------------------------------------------------------------------------------------------ the quill
def quill(S):
    """Horn as pale as the pages at the rump; dipped, so the ink climbs along its fibres; and the line it writes shines through it, wet and bright at the nib, nearly dry at the rump."""
    s, U, V, w, h, _ = S.at("quill")
    L, H_ = QUILL
    a, b = U / w, V / h                                                                       # along, and round from the back to the belly
    x, y = a * L, b * H_
    n0, n1, n2, n3 = (q[s] for q in S.n)
    way = (1, 34) if len(S.a["rect"]["quill"]) == 4 else (34, 1)                              # its fibres run lengthwise
    fib, fib2 = paintlib.noise(S.r.shape, 3.0, 91, way)[s], paintlib.noise(S.r.shape, 9.0, 92, way)[s]
    f = S.f[s]
    horn = PAPER * (1.02 + .05 * fib + .05 * fib2)[..., None]
    horn = lerp(horn, STAIN, (.16 + .16 * f.clip(-1, 1) + .30 * ss(.16, .0, a) + .10 * fib2.clip(-1, 1)).clip(0, .7)[..., None])
    dip = .47 + .022 * fib2 + .010 * fib + .03 * f                                            # where the ink ends
    ink = ss(-.035, .035, a - dip)
    ink = ink + .34 * ss(-.16, .0, a - dip) * ss(-.9, 1.4, fib2) * (1 - ink)
    dark = lerp(srgb("#0d0f1e"), srgb("#1f2447"), (.55 * ss(-.8, 1.8, fib2) + .25 * ss(-.5, 2, n3))[..., None])
    c = lerp(horn, dark, ink[..., None])
    ro, me = lerp(.42 + .05 * fib, .17 + .03 * fib, ink), .25 * ink
    H = (.00030 * fib + .00045 * fib2) * (1 - .4 * ink)
    # what it writes: two lines on each side
    p = Pen(L, H_, 700)
    for j, (yy, x0, x1, k0) in enumerate(((.545, .95, 3.20, 2), (.665, 1.35, 3.05, 7))):
        n = int((x1 - x0) / .080)
        for k in range(n):
            p.sign(k * 5 + k0, (x0 + (k + .5) * .080, yy), .066 if j == 0 else .056, .0066, 90 * 0)
    thin = Pen(L, H_, 700)
    for yy in (.488, .606, .720):
        thin.line([(.80, yy), (3.30, yy)], .0034)
    m, m2, soft = p.see(x, y), thin.see(x, y), p.see(x, y, .016)
    wet = ss(.28, .92, a) ** 1.5
    c = lerp(c, lerp(srgb("#3a2f63"), GLOW, ink[..., None]), (m * .9)[..., None])
    c = lerp(c, SILVER, (m2 * .85)[..., None])
    me, ro = lerp(me, 1, m2), lerp(ro, .25, m2)
    g = lerp(GLOW, CORE, (.55 * wet)[..., None]) * (m * (.05 + .75 * wet))[..., None] + GLOW * (soft * .20 * wet * (1 - m))[..., None] + SINK * (.020 * ink * wet)[..., None]
    c = c * (1 - .45 * ss(.93, 1., b))[..., None]                                             # the groove below
    S.put(s, c, ro, me, H - m * .0006 + m2 * .0004, g)


def barbs(S):
    """A splinter of its vane: glass, silver along the edge that cuts the air, the fine lines a feather has, light where it broke."""
    for name in ("barbt", "barbm"):
        s, U, V, w, h, _ = S.at(name)
        c, ro, me, H = glass(S, s, U, V, 21 if name == "barbt" else 22, .7)
        q = np.abs(V - h / 2)
        ridge = ss(.0045, .0, q)
        fine = line((U + q * 1.6) % .0085 - .00425, .0011, .0007) * ss(.0, .006, q) * ss(.0, .004, h / 2 - q)
        c = lerp(c, VEIL, (.50 * fine + .55 * ridge)[..., None])
        e = ss(.0098, .0088, V)
        sc, sr = silver(S, s, H)
        c, ro, me = lerp(c, sc, e[..., None]), lerp(ro, sr, e), lerp(me, 1, e)
        d = U if name == "barbt" else np.minimum(U, w - U)
        g = light(d - .001, .012, .0030, .35) + light(h - V - .0005, .004, .0014) * .8
        S.put(s, c, ro, me, H + ridge * .0006 - fine * .0002 + e * .0003, g * (1 - .7 * e)[..., None])


def nib(S):
    s, U, V, w, h, _ = S.at("nib")
    p = Pen(w, h, 1600)
    mid = h / 2
    for q in (-1, 1):
        t = np.linspace(0, 1, 60)
        for z, e in ((.118, .0030), (.106, .0014)):
            p.line(np.stack([.05 + t * .50, mid + q * z * (1 - .62 * t ** 1.6)], 1), e)
        for k in range(6):
            p.sign(k * 5 + (q > 0), (.10 + k * .050, mid + q * .068 * (1 - .05 * k)), .036, .0028)
        for k in range(3):                                                                   # the engraver's leaves towards the point
            p.line(np.stack([.40 + .04 * k + .13 * t, mid + q * (.012 + .040 * np.sin(np.pi * t) * (1 - .25 * k))], 1), .0022)
    m, soft = p.see(U, V), p.see(U, V, .003)
    n = S.n[1][s]
    H = S.n[2][s] * .00012 - m * .0007
    c, ro = silver(S, s, H, .7)
    c = lerp(c, DULL * .28, (.85 * m + .35 * soft * (1 - m))[..., None])
    inked = ss(.10, .34, U / w + .02 * n + .10 * (np.abs(V / h - .5) - .25))                                                # ink still clings to its point
    c = lerp(c, srgb("#12142a"), (inked * (1 - .75 * m))[..., None])
    S.put(s, c, lerp(ro, .30, inked), 1 - .92 * inked, H, GLOW * (.10 * inked * ss(.03, .0, np.abs(V - mid)))[..., None])


def bottle(S):
    s, U, V, w, h, _ = S.at("inkglass")
    c, ro, me, H = glass(S, s, U, V, 8)
    k = ss(.0, 1., U / w)
    S.put(s, c, ro * .6, me, H, GLOW * (.30 * ss(.75, .15, k) * (.7 + .3 * S.n[1][s].clip(-1, 1)))[..., None])


# ------------------------------------------------------------------------------------------------ what the book shows: this very armor, what is lost dotted
def drawing():
    Zy = lambda P: [[z, -y] for z, y in P]
    body = [(-1.25, .72), (-.6, .62), (.3, .60), (1.1, .74), (1.55, .92), (2.1, .86), (2.7, .92), (3.45, 1.18), (3.05, 1.34), (3.5, 1.52), (2.9, 1.74), (2.3, 1.62), (1.85, 1.40), (1.45, 1.50), (.9, 1.52), (.1, 1.42), (-.7, 1.36), (-1.25, 1.34),
            (-1.52, 1.60), (-1.74, 2.0), (-1.82, 2.45), (-1.72, 2.86), (-1.45, 3.14), (-1.05, 3.32), (-.78, 3.18), (-.62, 2.90), (-.66, 2.62), (-.82, 2.86), (-1.02, 2.98), (-1.10, 3.36), (-1.18, 3.72), (-1.72, 3.62), (-2.22, 3.24), (-2.46, 2.62), (-2.40, 1.96), (-2.10, 1.42), (-1.66, .98)]
    leg = lambda z, d: [(z, 1.0), (z + d, 1.62), (z + d * 1.9, .04), (z + d * 1.15, 1.46), (z + .10, .86)]
    plates = [[(-2.42, 2.02), (-2.12, 1.48), (-1.98, 1.64), (-2.24, 2.10)], [(-2.47, 2.66), (-2.43, 2.10), (-2.25, 2.16), (-2.28, 2.62)], [(-2.20, 3.22), (-2.44, 2.76), (-2.25, 2.70), (-2.04, 3.08)],
              [(2.32, 1.60), (2.35, 1.0), (2.72, 1.0), (2.70, 1.66)], [(.50, 1.50), (1.35, 1.48), (1.42, 1.34), (.50, 1.36)], [(-1.2, 1.32), (-.7, 1.34), (-.72, 1.14), (-1.18, 1.12)], [(-.86, 1.46), (-.5, 1.72), (-.44, 1.68), (-.80, 1.42)]]
    vane, gone = [], []
    for i in range(12):
        f = i / 11
        z, y = np.interp(f, [0, .25, .5, .75, 1], [-1.9, -2.25, -2.45, -2.36, -1.9]), np.interp(f, [0, .25, .5, .75, 1], [1.2, 1.6, 2.3, 2.95, 3.5])
        l = np.interp(f, [0, .25, .55, 1], [.62, .80, .5, .15])
        a = np.interp(f, [0, .5, 1], [-2.75, -2.75, 2.75])
        t = np.array([math.cos(a), math.sin(a) - .35])
        o = np.array([-t[1], t[0]]) * .035
        q = np.array([z, y]) + t * .08
        P = [q + o, q + t * l * .6 + o * .9, q + t * l, q + t * l * .6 - o * .9, q - o]
        (gone if i in (2, 5, 9) else vane).append(P)
    gone += [[(2.74, 1.66), (2.76, 1.0), (3.02, 1.10), (2.98, 1.34), (3.0, 1.62)], [(-2.02, 3.12), (-2.18, 3.26), (-1.74, 3.58), (-1.66, 3.42)]]
    pieces = plates + vane + [leg(z, d) for z, d in ((.9, .34), (.35, .22), (-.35, -.24), (-.8, -.36))]
    P = np.array(Zy(body))
    return dict(box=[-3.1, -3.75, 3.55, 0.], horse=Zy(body), pieces=[Zy(q) for q in pieces], lost=[Zy(q) for q in gone])


def firmer(S):
    """The scorpion in the book is smaller than the horse in it: its lines are drawn over once more, so one can make it out."""
    s, U, V, w, h, _ = S.at("page_r")
    d, p, lit = drawing(), Pen(w, h, 3000), Pen(w, h, 3000)
    x0, y0, x1, y1 = d["box"]
    k = min((w - .040) / (x1 - x0), .165 / (y1 - y0))
    at = lambda P: (np.asarray(P, float) - [(x0 + x1) / 2, y0]) * k + [w / 2, .040]
    p.line(at(d["horse"]), .0021, closed=True)
    for P in d["pieces"]:
        p.line(at(P), .0014, closed=True)
    for P in d["lost"]:
        lit.dash(np.vstack([at(P), at(P)[:1]]), .0026, .005, .0026)
    m, l = p.see(U, V), lit.see(U, V)
    S.c[s] = lerp(lerp(S.c[s], INK, (.80 * m)[..., None]), GLOW, (.85 * l)[..., None])
    S.g[s] = np.maximum(S.g[s] * (1 - m)[..., None], CORE * .9 * l[..., None])


def main(out):
    A = dict(ATLAS)
    A["size"] = {k: [w, h, dict(o)] for k, (w, h, o) in ATLAS["size"].items()}
    A["size"]["page_r"][2]["drawing"] = drawing()
    S = Sheet({"armour": A}, "armour", "/nowhere")
    S.z = 1
    horse.bands(S), horse.inside(S), quill(S), barbs(S), nib(S), bottle(S)
    for k, d in dict(croup2=d_rump, palmL=d_palm, palmR=d_palm, tailA=d_tail, tailB=d_tail2, maskL=d_mask, maskR=d_mask).items():
        horse.plate(S, k, d)
    for i, k in enumerate(("stone0", "stone1", "kite", "drop")):
        horse.stone(S, k, i + 3)
    horse.tile(S, "tile", (0, 9, 2))
    horse.book(S), firmer(S)
    S.A[:] = 1
    horse.sheets(S)
    f = lambda k: f"{out}/armour_l2_{k}.png"
    save_rgb(np.clip(S.c, 0, 1), f("albedo")), save_orm(S.ao, S.r.clip(.04, 1), S.m, f("orm"), 1024), normal_png(S.H, S.D, f("normal")), save_rgb(S.g.clip(0, 1), f("glow"), 1024)
    paintlib.done()
    for q, rest in (("albedo", (20, 22, 40)), ("normal", (128, 128, 255)), ("orm", (255, 60, 110)), ("glow", (0, 0, 0))):
        plain(ATLAS, f(q), rest)
    fewer(f("orm"), 3)
    left = 7e6 - sum(os.path.getsize(f(q)) for q in ("orm", "glow")) - 1.5e5
    for k in (0, 2, 3, 4, 6):                                                                 # color first, then the relief, until all of it is under 7 MB
        if k:
            fewer(f("albedo"), k)
        if os.path.getsize(f("albedo")) < left * .62:
            break
    fine = np.asarray(Image.open(f("normal"))).astype("f4")
    for step in (1, 2, 3, 4, 5, 6, 8, 10):
        Image.fromarray(np.round(np.clip(np.round((fine - 127.5) / step) * step + 127.5, 0, 255)).astype("u1")).save(f("normal"), optimize=True)
        if os.path.getsize(f("normal")) < left - os.path.getsize(f("albedo")):
            break
    print("steps", k, step, "PAINTED", {q: round(os.path.getsize(f(q)) / 1e6, 2) for q in ("albedo", "normal", "orm", "glow")}, f"picture filled {ATLAS['used']:.0%}")


if __name__ == "__main__":
    main(sys.argv[1])
