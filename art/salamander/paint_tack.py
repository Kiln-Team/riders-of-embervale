# SPDX-License-Identifier: MIT
"""What the salamander's saddle is made of: brown leather with a saddler's seams, rust-red felt, a red woven blanket with gold stripes, a fringe, brass. The horse's leather painter knows only leather.

  python3 art/salamander/paint_tack.py <tack.json> <folder with leather_ao.npy> <out> [--look ember]          -> leather_albedo, _normal (green up), _orm .png"""
import argparse
import json
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE.parent / "model")]
from paintlib import blur, cells, done, fractal, lerp, noise, normal_png, save_orm, save_rgb, srgb, ss, up2  # noqa: E402
from paint_leather import stitches  # noqa: E402

LOOKS = {"ember": dict(seat="#7d5038", flap="#6e4732", wrap="#5f3a28", rolled="#6a4430", roll="#5b3a29", strap="#5a3b2b", strapw="#4f3427", rim="#4a3022", cord="#8a6242", boss="#c89a4a", brass="#c89a4a", felt="#74301f", feltroll="#7e3826", feltrim="#5e261a",
                       cloth="#8f3b2c", gold="#cc963a", clothrim="#7e3024", fringe="#b98a48", thread="#c2a878"),
         "ash": dict(seat="#4a3f3c", flap="#3f3634", wrap="#352d2c", rolled="#3d3432", roll="#332b2a", strap="#352c2a", strapw="#2f2726", rim="#2a2322", cord="#8d8172", boss="#a9a6a0", brass="#a9a6a0", felt="#22343a", feltroll="#29404a", feltrim="#1d2c32",
                     cloth="#2c4e59", gold="#cfc5ae", clothrim="#213a43", fringe="#a89e8a", thread="#b3a894")}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("json"), ap.add_argument("bake"), ap.add_argument("out", type=Path), ap.add_argument("--look", default="ember")
    o = ap.parse_args()
    o.out.mkdir(parents=True, exist_ok=True)
    COL = {k: srgb(v) for k, v in LOOKS[o.look].items()}
    A = json.load(open(o.json))["leather"]
    N, D, sh, pad = A["px"], A["density"], (A["px"],) * 2, 6
    ao = up2(np.load(f"{o.bake}/leather_ao.npy"), N).copy()
    Z = lambda v=0.: np.full(sh, v, "f4")
    H, EDGE, TH, GR, WEAR, WOOL, METAL, YARN = Z(), Z(1.), Z(), Z(), Z(), Z(), Z(), Z()
    C = np.full(sh + (3,), .05, "f4")
    for name, r in A["rect"].items():
        w, h, q = A["size"][name]
        x, y, rw, rh = r[:4]
        rot, band = len(r) == 5, bool(q.get("band"))
        if band:
            V, U = np.meshgrid((np.arange(-pad, rh + pad) + .5) / D, (np.arange(N) + .5) / D, indexing="ij")
            k, per = name, N / D
        else:
            W_, H_ = (rh, rw) if rot else (rw, rh)
            V, U = np.meshgrid((np.arange(-pad, H_ + pad) + .5) / D, (np.arange(-pad, W_ + pad) + .5) / D, indexing="ij")
            k = q.get("kind", name)
        u, v = U / w, V / h
        d, th, gr, we, wool, metal, yarn, edge = [np.zeros_like(U) for _ in range(7)] + [np.ones_like(U)]
        eu0, eu1, ev0, ev1 = U, w - U, V, h - V
        col = np.broadcast_to(COL[k], U.shape + (3,)).copy()

        def seam(e, along, inset, m=1.):
            nonlocal d, th, gr
            t, g = stitches(along, e - inset)
            d, th, gr = d + (.0007 * t - .0009 * g) * m, np.maximum(th, t * m), np.maximum(gr, g * m)

        def round_edges(inset, sides):
            for e, al in sides:
                seam(e, al, inset, e <= edge + 1e-6)
        if band:
            n = lambda pitch: max(1, round(per / pitch)) / per                                     # whole repeats around the picture
            if k == "roll":                                                                        # a thong wound round and round
                f_ = np.abs((U * n(.030) + V * 2.6) % 1 - .5) * 2
                d, gr, we = .0030 * (1 - f_ ** 3.2) - .0022 * ss(.86, 1, f_), ss(.80, 1, f_), ss(.5, 0, f_) * .7
            elif k == "rolled":                                                                    # a stuffed roll, sewn below
                seam(np.minimum(V, h - V), U * n(.0085) * .0085, .016)
                we = .5 * np.exp(-((V - h / 2) / .022) ** 2)
            elif k in ("strap", "strapw"):
                wd = {"strap": .046, "strapw": .064}[k]
                e = wd / 2 - np.abs(V - h / 2)
                edge = np.maximum(e, 0)
                seam(e, U * n(.0085) * .0085, .0055)
                d = d + .0005 * ss(0, .004, e) - .0006 * np.exp(-((e - .0095) / .0011) ** 2)
                we = ss(.004, 0, e) * .8 + .12
                if k == "strapw":                                                                  # punched holes along the middle, here and there
                    hu = np.abs((U * n(.040)) % 1 - .5) / n(.040)
                    hole = ss(.0036, .0024, np.hypot(hu, V - h / 2)) * (((U * n(.040)).astype(int) % 9) < 3)
                    d, gr = d - .0012 * hole, np.maximum(gr, hole)
            elif k == "cord":
                d = .0006 * np.abs(np.sin(np.pi * (U * n(.0075) + V * 40)))
            elif k == "brass":
                metal = np.ones_like(U)
                we = .5 + .5 * np.cos(V / h * 2 * np.pi)
            elif k in ("feltroll", "feltrim"):
                wool = np.ones_like(U)
                if k == "feltroll":
                    d = .0022 * np.sin(2 * np.pi * (U * n(.11) + V * 1.5))
                    seam(np.minimum(V, h - V), U * n(.014) * .0085, .020)
            elif k == "clothrim":
                wool, yarn = np.ones_like(U), np.ones_like(U)
            elif k == "fringe":                                                                    # yarn that hangs, red where it is knotted
                wool = np.ones_like(U)
                s = np.sin(2 * np.pi * (U * n(.0042) + .20 * np.sin(V * 95) + 6 * noise(U.shape, 60, 5, (.3, 1)) * .05))
                d = .0011 * s
                g = ss(.012, .020, V + .003 * s)
                col = lerp(COL["cloth"], lerp(COL["fringe"] * .55, COL["fringe"], (.5 + .5 * s)[..., None]), g[..., None])
                gr = np.maximum(.7 * (1 - g) * ss(.008, .012, V), .5 * ss(.2, -.9, s))
            else:
                we = np.full_like(U, .25)
        elif k == "boss":
            metal = np.ones_like(U)
        elif k == "felt":                                                                          # thick wool, pressed; a seam near the edge
            wool = np.ones_like(U)
            edge = np.minimum.reduce([eu0, eu1, ev1])
            round_edges(.030, ((eu0, V), (eu1, V), (ev1, U)))
            d = d + .0016 * fractal(U.shape, 70, 31, 3)
        elif k == "cloth":                                                                         # weft and warp; two gold stripes along three edges, a plain band between
            wool, yarn = np.ones_like(U), np.ones_like(U)
            e = np.minimum.reduce([eu0 + 0 * U, eu1, ev1])
            wob = .0012 * fractal(U.shape, 50, 33, 3)
            e = e + wob
            g = np.maximum.reduce([ss(.0, .0015, e - .030) * ss(.0, .0015, .041 - e), ss(0, .0015, e - .050) * ss(0, .0015, .0565 - e)])
            fade = 1 + .16 * fractal(U.shape, 120, 34, 4)
            col = lerp(COL["cloth"] * fade[..., None], COL["gold"] * (1 + .12 * fractal(U.shape, 40, 35, 3))[..., None], g[..., None])
            dark = ss(.0, .0015, e - .041) * ss(0, .0015, .050 - e)
            col = lerp(col, COL["cloth"] * .52, (dark * .8)[..., None])
            stripes = np.sin(2 * np.pi * V / .0088 + .5 * noise(U.shape, 40, 36)) * .5 + .5                                       # it is woven in ribs
            d = d + .0013 * stripes + .0006 * g
            gr = .55 * ss(.45, .0, stripes)
            col = col * (1 + .13 * noise(U.shape, 5, 37, (4, .4)))[..., None]
        elif k == "flap":
            edge = np.minimum.reduce([eu0, eu1, ev1])
            round_edges(.011, ((eu0, V), (eu1, V), (ev1, U)))
            round_edges(.017, ((eu0, V), (eu1, V), (ev1, U)))
            cx, cy, a = w * .72, h * .60, .040                                                     # a sewn-on square with a cross, behind the leg
            X, Y = (U - cx), (V - cy)
            box = a - np.maximum(np.abs(X), np.abs(Y))
            d = d + .0016 * ss(0, .0025, box)
            m = (box > -.001) * 1.
            seam(box, np.where(np.abs(X) > np.abs(Y), Y, X), .0065, m)
            for s in (1, -1):
                seam(np.abs(X - s * Y) / 2 ** .5, (X + s * Y) / 2 ** .5, .0, (box > .010) * 1.)
            gr = np.maximum(gr, .8 * np.exp(-((box + .001) / .0016) ** 2))
            col = col * (1 - .14 * ss(0, .002, box))[..., None]
            we = .35 * np.exp(-((u - .42) / .22) ** 2 - ((v - .45) / .35) ** 2)                    # where the leg rubs
        elif k == "seat":
            edge = np.minimum.reduce([eu0, eu1, ev1])
            round_edges(.012, ((ev1, U), (eu0, V), (eu1, V)))
            seam(np.abs(V - .205), U, .0, (eu0 > .02) * (eu1 > .02) * 1.)
            seam(np.abs(V - .212), U, .0, (eu0 > .02) * (eu1 > .02) * 1.)
            d = d + .0034 * ss(.200, .165, V) * ss(.0, .05, eu0) * ss(.0, .05, eu1)
            we = .75 * np.exp(-((u - .52) / .24) ** 2 - (V / .17) ** 2) + .12
        elif k == "wrap":
            for z in (.30, .62):
                seam(np.abs(v - z) * h, U, .0)
            we = np.full_like(U, .15)
        P = [np.asarray(z * np.ones_like(U), "f4") for z in (d, edge, th, gr, we, wool, metal, yarn)]
        col = np.asarray(col, "f4")
        if rot:
            P, col = [z.T for z in P], col.transpose(1, 0, 2)
        ys = slice(max(0, y - pad), min(N, y + rh + pad))
        if band:
            xs, cut = slice(0, N), (slice(ys.start - (y - pad), ys.stop - (y - pad)), slice(0, N))
            ao[ys, xs] = .9
        else:
            xs = slice(max(0, x - pad), min(N, x + rw + pad))
            oy, ox = ys.start - (y - pad), xs.start - (x - pad)
            cut = (slice(oy, oy + ys.stop - ys.start), slice(ox, ox + xs.stop - xs.start))
        for M, z in zip((H, EDGE, TH, GR, WEAR, WOOL, METAL, YARN), P):
            M[ys, xs] = z[cut]
        C[ys, xs] = col[cut]
    LEA = np.clip(1 - WOOL - METAL, 0, 1)
    f1, f2, cv = cells(sh, 4.6, 5)
    peb = np.clip((f2 - f1) * 1.9, 0, 1)
    g1, g2, _ = cells(sh, 17, 6)
    cre = np.exp(-((g2 - g1) / .10) ** 2) * ss(-.2, 1.3, noise(sh, 90, 8))
    n1, n2, n3 = fractal(sh, 210, 11, 5), fractal(sh, 46, 12, 4), noise(sh, 3, 13)
    yy, xx = np.mgrid[0:N, 0:N].astype("f4")
    weave = np.sin(xx * 2 * np.pi / 7) * np.sin(yy * 2 * np.pi / 7) * YARN                         # threads over and under
    hair = (noise(sh, 11, 21, (1, .25)) + noise(sh, 11, 22, (.25, 1)) + .7 * noise(sh, 5, 23, (.5, .5))) * WOOL * (1 - YARN)           # felt: hairs that lie across each other
    H += LEA * (peb * .00016 * (1 - .6 * WEAR) - cre * .00025 + n2 * .00012) + weave * .00045 + hair * .00050 + (LEA * .0002 + METAL * .00006) * noise(sh, 70, 15)
    dent = (H - blur(H, 9)) * 700 * (1 - .75 * WOOL)
    hi, lo = ss(.12, .8, dent + .16 * n2), ss(.15, .9, -dent)
    rub = ss(.0045, .0005, EDGE + .0014 * n2)
    wear = np.clip(WEAR * (.75 + .35 * n2) + hi * .55 + rub * .9, 0, 1) * LEA
    dirt = np.clip(GR * .65 + lo * .5 + ss(.35, .9, 1 - ao + .08 * n1) * .7 + ss(1., 2.4, n1) * .35, 0, 1) * (1 - .5 * wear)
    T = C * (1 + (.16 * n1 + .10 * n2) * (1 - .5 * METAL) + .05 * (cv - .5) * LEA + .05 * n3)[..., None]
    T = T * (.90 + .16 * peb * LEA + .30 * weave + .11 * hair + .08 * WOOL)[..., None]
    T = lerp(T, C * 1.62 + np.array([.026, .017, .010]), (wear * .60)[..., None])
    T = lerp(T, C * .22, (dirt * (.80 - .35 * METAL))[..., None])
    T = lerp(T, COL["thread"] * (1 + .15 * n3)[..., None], (TH * .85)[..., None])
    T = T * (.45 + .55 * ss(.05, .80, ao))[..., None]
    rough = .60 - .20 * wear + .12 * dirt + .05 * n2 + .05 * (1 - peb) + .10 * TH
    rough = lerp(rough, .90 + .04 * n3, WOOL)
    rough = lerp(rough, .30 + .10 * n2 + .30 * dirt + .05 * n3, METAL)
    save_rgb(T.astype("f4"), o.out / "leather_albedo.png", 1024)
    save_orm(np.clip(ao * 1.05, 0, 1) * (1 - .4 * np.clip(GR, 0, 1)), np.clip(rough, .22, .97), METAL * (1 - .5 * dirt), o.out / "leather_orm.png", 1024)
    normal_png(H, D, o.out / "leather_normal.png", size=1024)
    done()


if __name__ == "__main__":
    main()
