"""Shroudgrown's pictures: python3 armours/l4_paint.py <atlas.json> <bake dir> <out dir>. Ash grey roots, slate and cream shelves, dark steel, one red shield; light only in the cracks (blue) and in the lantern (ember)."""
import json
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import numpy as np
from paintlib import *
from armours.l4_fans import fans

C = {k: srgb(v) for k, v in dict(ash='#b3b3a7', ash2='#7d8789', bark='#4a565c', deep='#1b242b', black='#0a0f13', slate='#33454f', teal='#4d7380', mist='#a9c0c6', cream='#e9e5d3', nacre='#b7cfd0', ember='#ff8a34', cyan='#2fb4e6', ice='#a6ecff', blue='#0d5f9c', steel='#4b5258', steel2='#788087', fog='#788b93', fog2='#a3b3b6', fog3='#4a6570', dark='#1d2125', rust='#7b3a19', rust2='#a55a26', brass='#94773f', madder='#7a201b', madder2='#3f100e', ivory='#d8cbaa', wood='#8a6a48', lichen='#93aaa2').items()}
q = lambda c: np.asarray(c, 'f4')
m3 = lambda a: np.asarray(a)[..., None]
mix = lambda a, b, t: lerp(q(a), q(b), m3(np.clip(t, 0, 1)))

# ------------------------------------------------------------------------------------------------ letters cut by hand: strokes in a box 1 high
LET = dict(A=(.72, [[(0, 1), (.36, 0), (.72, 1)], [(.14, .64), (.58, .64)]]), D=(.66, [[(0, 0), (0, 1), (.38, .96), (.66, .6), (.62, .3), (.36, .03), (0, 0)]]), E=(.52, [[(.52, 0), (0, 0), (0, 1), (.52, 1)], [(0, .48), (.42, .48)]]), H=(.62, [[(0, 0), (0, 1)], [(.62, 0), (.62, 1)], [(0, .5), (.62, .5)]]), K=(.6, [[(0, 0), (0, 1)], [(.58, 0), (0, .56)], [(.16, .42), (.6, 1)]]), L=(.5, [[(0, 0), (0, 1), (.5, 1)]]), N=(.64, [[(0, 1), (0, 0), (.64, 1), (.64, 0)]]),
           O=(.7, [[(.35, 0), (.04, .28), (.04, .72), (.35, 1), (.66, .72), (.66, .28), (.35, 0)]]), R=(.6, [[(0, 1), (0, 0), (.42, .02), (.56, .24), (.42, .48), (0, .52)], [(.24, .5), (.6, 1)]]), S=(.54, [[(.52, .1), (.28, 0), (.04, .2), (.12, .42), (.44, .58), (.5, .8), (.28, 1), (0, .9)]]), T=(.6, [[(0, 0), (.6, 0)], [(.3, 0), (.3, 1)]]), V=(.66, [[(0, 0), (.33, 1), (.66, 0)]]), W=(.9, [[(0, 0), (.22, 1), (.45, .3), (.68, 1), (.9, 0)]]), Y=(.62, [[(0, 0), (.31, .48), (.62, 0)], [(.31, .48), (.31, 1)]]))


def canvas(w, h, D, k=3):
    im = Image.new('L', (max(1, int(round(w * D * k))), max(1, int(round(h * D * k)))), 0); return im, ImageDraw.Draw(im), D * k


def write_on(d, S, text, x, y, size, width, gap=.26, jitter=0., seed=1, middle=False, value=255):
    """Letters `size` metres high with their top left at x, y; jitter: an unsteady hand."""
    g = np.random.default_rng(seed); w = sum((LET[c][0] + gap) if c != ' ' else .45 for c in text) - gap; x = x - w * size / 2 if middle else x
    for c in text:
        if c == ' ':
            x += .45 * size; continue
        W, L = LET[c]; dy, tilt = g.normal(0, jitter * .6), g.normal(0, jitter)
        for l in L:
            P = [((x + (a + tilt * (1 - b) + g.normal(0, jitter * .35)) * size) * S, (y + (b + dy + g.normal(0, jitter * .35)) * size) * S) for a, b in l]; d.line(P, fill=value, width=max(1, int(round(width * S))), joint='curve')
        x += (W + gap) * size


def fine(im, sh):
    return np.asarray(im.resize((sh[1], sh[0]), Image.LANCZOS), 'f4') / 255


class Sheet:
    """One picture with everything that belongs to it."""

    def __init__(s, a, bake, atlas):
        s.a, s.N, s.D = a, a['px'], a['density']; N = s.N; s.sh = (N, N); L = lambda n: up2(np.load(f'{bake}/{atlas}_{n}.npy').astype('f4'), N).copy(); s.ao, s.nrm = L('ao'), L('nrm'); s.base = np.full((N, N, 3), .1, 'f4'); s.glow = np.zeros((N, N, 3), 'f4'); s.rough = np.full(s.sh, .8, 'f4'); s.metal = np.zeros(s.sh, 'f4'); s.H = np.zeros(s.sh, 'f4'); s.shade = np.ones(s.sh, 'f4')
        s.n1, s.n2, s.n3 = fractal(s.sh, .16 * s.D, 1), fractal(s.sh, .030 * s.D, 2), noise(s.sh, .007 * s.D, 3); s.edge = np.clip(blur(sum(np.abs(np.roll(s.nrm, 1, k) - np.roll(s.nrm, -1, k)).sum(-1) for k in (0, 1)), 1.4) * 1.3, 0, 1)

    def pieces(s):
        for name, r in s.a['rect'].items():
            W, H, o = s.a['size'][name]; x, y, w, h = r[:4]; p = 6; ys, xs = slice(max(0, y - p), min(s.N, y + h + p)), slice(0, s.N) if o.get('band') else slice(max(0, x - p), min(s.N, x + w + p)); Y, X_ = np.mgrid[ys, xs].astype('f4'); U, V = ((Y + .5 - y) / s.D, (X_ + .5 - x) / s.D) if len(r) == 5 else ((X_ + .5 - (0 if o.get('band') else x)) / s.D, (Y + .5 - y) / s.D); yield name, o.get('kind') or name.rstrip('0123456789'), (ys, xs), U, V, W, H, o

    def put(s, z, base, rough=.8, metal=0., H=0., glow=None, shared=False):
        s.base[z] = base; s.rough[z] = rough; s.metal[z] = metal; s.H[z] = H
        if glow is not None:
            s.glow[z] = glow
        if shared:
            s.ao[z] = 1.


def vein(sh, size, seed, D):
    """Cracks: a net of fine lines, metres apart by `size`; small = in the crack."""
    a, b, _ = cells(sh, size * D, seed, 1.); return (b - a) * size


def main_sheet(A, bake, out):
    s = Sheet(A['armour'], bake, 'armour'); D = s.D; net, small = vein(s.sh, .085, 5, D) + .004 * s.n2, vein(s.sh, .030, 8, D) + .002 * s.n3; thread = np.abs(noise(s.sh, .05 * D, 12)); rng = np.random.default_rng(6)
    for name, k, z, U, V, W, H, o in s.pieces():
        n1, n2, n3, E, nt, sm, th = s.n1[z], s.n2[z], s.n3[z], s.edge[z], net[z], small[z], thread[z]; u, v = U / W, V / H
        if name in ('bark', 'stem', 'twig', 'wrap'):               # cords and grooves along the root; what repeats around it fits together
            a = 2 * np.pi * v; w = .9 * np.sin(U * 13 + 1) + .5 * np.sin(U * 31 + 2 * np.sin(U * 7)); g = .5 + .5 * np.sin(5 * a + 2.2 * w + .8 * np.sin(2 * a + U * 9)); g2 = .5 + .5 * np.sin(17 * a + 5 * w + 2.4 * np.sin(3 * a + U * 17)); groove = ss(.30, .02, g) + .45 * ss(.35, .05, g2); ring = .5 + .5 * np.sin(U * 2 * np.pi / .045 + 3 * np.sin(a + U * 5)); b = mix(C['ash2'], C['ash'], .55 * g + .30 * g2 + .16 * n1); b = mix(b, C['bark'], .8 * ss(.1, 1.1, groove)); b = mix(b, C['deep'], .75 * ss(.7, 1.4, groove)); b = mix(b, C['slate'], .30 * ss(.4, 1.6, n1))
            if name == 'stem':
                b = mix(C['mist'], C['cream'], .5 + .4 * g2 - .2 * n1)
            if name == 'wrap':                             # the roots in the dark behind the lantern
                b = mix(b, C['deep'], .62) * .8
            s.put(z, b, .82 + .05 * n2, 0, .0022 * g + .0008 * g2 - .0014 * ss(.7, 1.4, groove) + .0003 * ring, shared=True)
        elif name == 'rim':
            s.put(z, mix(C['ash2'], C['bark'], .4 + .3 * n2), .8, 0, 0, shared=True)
        elif k == 'rib':                                   # growth like a horn's: rings across, keel along, a crack that glows in the front half
            t = 1 - u; out_ = ss(.565, .535, v); keel = np.abs(v - .267) / .267; r = U + .010 * keel ** 2 + .004 * n2 + .003 * np.sin(U * 40); ring = (r / .021) % 1; step = ss(0, .75, ring) * ss(1, .90, ring); big = .5 + .5 * np.sin(r * 2 * np.pi / .115 + int(name[3:4])); b = mix(C['ash2'], C['ash'], .20 + .42 * step + .25 * big + .12 * n1) * .88; b = mix(b, C['teal'], .55 * ss(.45, 1., keel) * (.6 + .4 * big)); b = mix(b, C['bark'], .72 * ss(.40, 0, step)); b = mix(b, C['bark'], .35 * ss(.3, 1.4, n1 + .5 * n2)); b = mix(b, C['deep'], .65 * ss(.25, .0, u)); b = mix(b, C['cream'], .60 * ss(.78, 1., u) + .32 * ss(.10, 0, keel))
            c0 = .267 + .075 * np.sin(U * 17 + int(name[3:4]) * 2) + .035 * np.sin(U * 47); d = np.abs(v - c0) * H + .0012 * n3; on = ss(.42, .60, u) * ss(.95, .86, u); wide = .0042 * (.5 + .5 * np.sin(U * 23) ** 2); crack = ss(wide, wide * .45, d) * on * out_; halo = np.exp(-(d / .011) ** 2) * on * out_
            inside = 1 - out_; b = mix(b, C['deep'], .85 * inside); lit = inside * ss(.45, .95, u); b = mix(b, C['black'], .9 * crack); s.put(z, b, .52 + .20 * (1 - step) + .1 * inside, 0, .0022 * step + .0010 * big - .0030 * crack, m3(crack) * C['cyan'] * 1.0 + m3(halo) * C['blue'] * .22 + m3(lit) * C['blue'] * .16)
        elif k == 'inner':                                 # u 0 in front
            f = ss(.60, .20, u) * ss(-.1, .25, v) * ss(1.08, .75, v) * (.06 + .94 * ss(.10, .27, u)); line_ = ss(.0052, .0018, nt) * f; fil = ss(.0026, .0010, sm) * f * ss(.45, 1, f); halo = np.exp(-(nt / .010) ** 2) * f; b = mix(C['deep'], C['black'], .5 + .3 * n1); b = mix(b, C['slate'], .5 * ss(.012, .035, nt) * (.5 + .3 * n2)); s.put(z, b, .60 - .15 * line_, 0, .0030 * ss(.0, .022, nt) + .0006 * n2, m3(line_) * C['cyan'] * .85 + m3(fil) * C['cyan'] * .45 + m3(halo) * C['blue'] * .40)
        elif k == 'heart':
            R = np.hypot(U - W / 2, V - H / 2) / (W / 2); a = np.arctan2(V - H / 2, U - W / 2); d = nt; split = ss(.0060, .0022, nt) * ss(.98, .55, R); halo = np.exp(-(d / .012) ** 2) * ss(1., .3, R); ring = .5 + .5 * np.sin(R * 38 + 1.6 * np.sin(3 * a + 1) + .8 * n2); b = mix(C['deep'], C['bark'], .25 + .55 * ring + .12 * n1); b = mix(b, C['black'], .6 * ss(.75, 1., R) + .3 * halo); b = mix(b, C['black'], split); s.put(z, b, .7, 0, .0016 * ring - .004 * split, m3(np.clip(split, 0, 1)) * C['cyan'] * .30 + m3(halo) * C['blue'] * .12)
        elif k == 'mask':                                  # u from the poll to the nose, v from the seam to the edge: four shells, each over the next, slate at the root and pale at the lip (l4.py, mask: `grown`)
            x = u * 4 + .30 * v ** 2; i = np.floor(x); fr = x - i; f = np.clip(fr + .018 * n2, 0, 1); ring = .5 + .5 * np.sin(f * 2 * np.pi * 7 + .7 * n2); fib = .5 + .5 * np.sin(v * 210 + 3 * n2 + 5 * np.sin(u * 5)); b = mix(C['slate'], C['ash2'], ss(.0, .18, f)); b = mix(b, C['ash'], ss(.16, .50, f)); b = mix(b, C['cream'], .9 * ss(.55, .92, f)); b = mix(b, C['bark'], .55 * ss(.42, .05, ring) * ss(.96, .80, f)); b = b * m3(.90 + .12 * fib) * m3(1 + .08 * n1); under = ss(.10, .0, f) * (i > 0); b = mix(b, C['deep'], .8 * under); near_ = ss(.30, .0, v) * ss(.02, .18, u) * ss(1., .86, u); line_ = ss(.0036, .0012, nt) * near_; halo = np.exp(-(nt / .008) ** 2) * near_ + np.exp(-(V / .008) ** 2) * ss(0, .1, u) * ss(1, .9, u); b = mix(b, C['deep'], .8 * line_ + .35 * np.clip(halo, 0, 1))
            s.put(z, b, .50 + .16 * (1 - ring) + .05 * n2, 0, .0020 * ring * ss(.96, .84, f) + .0005 * fib - .002 * line_, m3(line_) * C['cyan'] * .8 + m3(np.clip(halo, 0, 1)) * C['blue'] * .35 + m3(np.exp(-(fr / .035) ** 2) * (i > 0) * (i < 4)) * C['cyan'] * .30)
        elif k == 'seam':                                  # the crack between the halves: hot in the middle, black at the edges
            on = ss(.01, .08, u) * ss(1., .92, u) * (.80 + .20 * np.sin(u * 23)); mid = np.exp(-((v - .5 - .06 * np.sin(u * 60)) / .24) ** 2); s.put(z, C['black'], .9, 0, 0, m3(on * mid) * mix(C['cyan'], C['ice'], .20 + .75 * mid ** 3), shared=True)
        elif k == 'knot':                                  # the wing's joints: a knot in old wood, no light
            R = np.hypot(U - W / 2, V - H / 2) / (W / 2); a = np.arctan2(V - H / 2, U - W / 2); ring = .5 + .5 * np.sin(R * 30 + 1.4 * np.sin(3 * a + 1) + .5 * np.sin(7 * a) + 1.1 * n2); b = mix(C['deep'], C['bark'], .3 + .6 * ring); b = mix(b, C['ash2'], .35 * ss(.5, 1, ring) * ss(.2, .8, R)); s.put(z, b, .80, 0, .0018 * ring, shared=True)
        elif k == 'shelf':                                 # rings from the foot (V 0) to the rim
            i = 'ABCD'.index(name[-1]); a = u * 2 * np.pi; r = v + .030 * np.sin(3 * a + i) + .016 * np.sin(8 * a + 2 * i) + .012 * n2 + .02 * n1; bands = [(0., 'deep'), (.14, 'slate'), (.27, 'teal'), (.33, 'bark'), (.44, 'slate'), (.52, 'mist'), (.57, 'teal'), (.70, 'bark'), (.76, 'mist'), (.84, 'ash'), (.93, 'cream'), (1.02, 'cream')] if i == 0 else [(0., 'deep'), (.18, 'bark'), (.30, 'ash2'), (.36, 'slate'), (.50, 'teal'), (.56, 'ash'), (.66, 'rust2'), (.70, 'ash2'), (.80, 'mist'), (.90, 'cream'), (1.02, 'cream')] if i == 1 else [(0., 'black'), (.22, 'deep'), (.40, 'bark'), (.46, 'slate'), (.60, 'bark'), (.66, 'ash2'), (.72, 'bark'), (.86, 'slate'), (.93, 'ash2'), (.97, 'mist'), (1.02, 'mist')] if i == 3 else [(0., 'black'), (.2, 'deep'), (.38, 'slate'), (.44, 'mist'), (.49, 'slate'), (.64, 'teal'), (.70, 'mist'), (.76, 'teal'), (.88, 'nacre'), (.95, 'cream'), (1.02, 'cream')]
            xs = np.array([x for x, _ in bands]); P = np.stack([np.interp(r, xs, np.array([C[c][j] for _, c in bands])) for j in range(3)], -1); fib = .5 + .5 * np.sin(a * 60 + 3 * n2); P = P * m3(.88 + .16 * fib) * m3(1 + .07 * n1); ridge = np.interp(r, xs, [0, .6, .2, .9, .3, .8, .2, .7, .3, .8, .5, .1][:len(xs)]); s.put(z, P, .66 + .06 * n2, 0, .0024 * ridge + .0004 * fib, m3(ss(.93, .985, v)) * C['blue'] * (.0 if i == 3 else .30), shared=True); s.shade[z] = .55 + .45 * ss(.0, .45, v)
        elif k == 'gill':
            a = u * 150; g = .5 + .5 * np.cos(a * 2 * np.pi * .5 + .5 * n2); b = mix(C['mist'], C['cream'], .4 + .5 * g); b = mix(b, C['slate'], .6 * ss(.4, 0, g)); s.put(z, b, .8, 0, .0022 * g, m3(ss(1.02, .3, v) * (.35 + .65 * g)) * C['cyan'] * .20, shared=True); s.shade[z] = .5 + .5 * ss(.1, .9, v)
        elif k == 'cap':
            R = np.hypot(U - W / 2, V - H / 2) / (W / 2); a = np.arctan2(V - H / 2, U - W / 2); st = .5 + .5 * np.cos(22 * a + .6 * n2); b = mix(C['mist'], C['teal'], ss(.15, .75, R) * (.7 + .3 * st)); b = mix(b, C['cream'], .8 * ss(.28, 0, R)); b = mix(b, C['slate'], .5 * ss(.5, .1, st) * ss(.3, .8, R)); s.put(z, b, .42, 0, .0012 * st * ss(.2, .8, R), m3(ss(.45, 1., R) * (.35 + .65 * st)) * C['cyan'] * .30, shared=True)
        elif k == 'glowgill':
            R = np.hypot(U - W / 2, V - H / 2) / (W / 2); a = np.arctan2(V - H / 2, U - W / 2); g = .5 + .5 * np.cos(26 * a); s.put(z, mix(C['mist'], C['ice'], g), .6, 0, .002 * g, m3(.35 + .65 * g) * mix(C['ice'], C['cyan'], ss(0, .9, R)) * .85, shared=True)
        elif k == 'wing':                                  # shelves like scales (l4_fans.py): large pale ones along the wing's front edge, a dark row of small ones behind them, a shadow under every rim
            R, a, i, front, sh = fans(name, u, v); on = R <= 1; r = np.clip(R + .015 * n2 + .02 * n1, 0, 1); fib = .5 + .5 * np.sin(a * 46 + 3 * n2 + i); ring = .5 + .5 * np.cos(2 * np.pi * (r * 3.2 + .1 * n1)); pale = mix(C['bark'], C['ash2'], ss(.0, .30, r)); pale = mix(pale, C['ash'], .85 * ss(.25, .70, r)); pale = mix(pale, C['cream'], .85 * ss(.80, .95, r)); pale = mix(pale, C['bark'], .38 * ss(.35, .0, ring) * ss(.95, .80, r)); low_ = mix(C['deep'], C['slate'], ss(.1, .7, r)); low_ = mix(low_, C['bark'], .8 * ss(.72, .92, r)); low_ = mix(low_, C['ash2'], .55 * ss(.90, .99, r)); b = np.where(m3(front > 0), pale, low_); b = np.where(m3(on), b, np.broadcast_to(C['deep'], b.shape)); b = b * m3(.90 + .12 * fib) * m3(1 + .06 * n1); b = mix(b, C['black'], .72 * sh); rim_ = np.where(on, ss(.90, .97, r), 0); cut = ss(.86, .99, sh)
            s.put(z, b, .60 + .10 * (1 - ring) + .06 * n2, 0, np.where(on, (.0030 + .0032 * front) * (.35 + .65 * r) + .0009 * ring * front, 0) + .0004 * fib, m3(cut * ss(.02, .10, u) * ss(1., .9, u)) * C['cyan'] * .22); s.shade[z] = 1 - .55 * sh
    ao = np.clip(s.ao, 0, 1); dark = (.30 + .70 * ss(.05, .85, ao)) * s.shade; base = s.base * m3(dark) * (1 - m3(ss(.75, .2, ao) * .25) * q([1., .75, .55])); return s, base, 'main'


def shield_art(U, V, W, H, D, n1, n2, n3):
    """A lantern over three banks of fog, the name above, and what he scratched in later."""
    sh = U.shape; swap = abs(U[-1, 0] - U[0, 0]) > abs(U[0, -1] - U[0, 0]); x, y = (U.T, V.T) if swap else (U, V); X0, Y0 = float(x[0, 0]), float(y[0, 0]); w, h = float(x[0, -1]) - X0, float(y[-1, 0]) - Y0
    def layer(fn):
        im, d, S = canvas(w + 1 / D, h + 1 / D, D); fn(d, S); r = fine(im, x.shape); return r.T if swap else r
    P = lambda pts, S: [((a - X0) * S, (b - Y0) * S) for a, b in pts]; cx = W / 2

    def emblem(d, S):
        top, k = .205, 1.
        d.polygon(P([(cx - .060, top + .052), (cx, top - .012), (cx + .060, top + .052)], S), fill=255); d.rectangle([*P([(cx - .070, top + .052)], S)[0], *P([(cx + .070, top + .064)], S)[0]], fill=255); d.rectangle([*P([(cx - .062, top + .180)], S)[0], *P([(cx + .062, top + .198)], S)[0]], fill=255)
        for a in (-.052, .052):
            d.line(P([(cx + a, top + .06), (cx + a, top + .185)], S), fill=255, width=int(.011 * S))
        d.ellipse([*P([(cx - .016, top - .052)], S)[0], *P([(cx + .016, top - .018)], S)[0]], outline=255, width=int(.007 * S))
        f = np.linspace(0, 1, 24); r = .026 * np.sin(np.pi * f ** 1.6) ** .9; yy = top + .066 + .108 * f; d.polygon(P(list(zip(cx + r, yy)) + list(zip(cx - r[::-1], yy[::-1])), S), fill=255)
        for a in (-68, -40, 40, 68, 112, -112):
            c, s_ = np.sin(np.radians(a)), -np.cos(np.radians(a)); o = (cx, top + .120); d.line(P([(o[0] + c * .092, o[1] + s_ * .092), (o[0] + c * .150, o[1] + s_ * .150)], S), fill=255, width=int(.009 * S))
        for j, yy in enumerate((.462, .497, .532)):
            t = np.linspace(0, 1, 60); hw = (.205, .180, .145)[j]; d.line(P([(cx + (a * 2 - 1) * hw, yy + .009 * np.sin(a * 2 * np.pi * (3.5 - .5 * j) + j)) for a in t], S), fill=255, width=int(.010 * S), joint='curve')
    name_ = layer(lambda d, S: write_on(d, S, 'ALDREN VOSS', cx - X0, .070 - Y0, .044, .0072, middle=True)); em = layer(emblem)
    nail = layer(lambda d, S: [write_on(d, S, t, cx + e - X0, yy - Y0, z, .0030, gap=.30, jitter=.055, seed=i, middle=True) for i, (t, e, yy, z) in enumerate((('THE HORSE', -.012, .352 + .215, .026), ('KNOWS', .010, .605, .026), ('THE WAY', -.004, .643, .024)))]); bar = layer(lambda d, S: [d.line(P([(.0, b), (W, b + .004)], S), fill=255, width=int(.006 * S)) for b in (.050, .134)])
    return name_, em, nail, bar


def fine_sheet(A, bake, out):
    s = Sheet(A['fine'], bake, 'fine'); D = s.D; scr = np.abs(noise(s.sh, .004 * D, 9, (1, 24))); crack = vein(s.sh, .12, 21, D); g = np.random.default_rng(4)
    for name, k, z, U, V, W, H, o in s.pieces():
        n1, n2, n3, E, sc, nt = s.n1[z], s.n2[z], s.n3[z], s.edge[z], scr[z], crack[z]; u, v = U / W, V / H; ao = np.clip(s.ao[z], 0, 1); rim = np.minimum(np.minimum(U, W - U), np.minimum(V, H - V)) if not o.get('band') else 0 * U + .05; disc_ = o.get('disc'); R = np.hypot(U - W / 2, V - H / 2) if disc_ else 0 * U; a = np.arctan2(V - H / 2, U - W / 2)
        if disc_:
            rim = W / 2 - R
        shared = bool(o.get('band')); wear = np.clip(ss(.006, .001, rim + .002 * n2) + E * .8 + .15 * n2 - .1, 0, 1); hol = ss(.75, .30, ao + .06 * n2); old = ss(.8, 2.1, .6 * n1 + .35 * n2 + 1.5 * hol); steel = mix(C['steel'], C['steel2'], .32 + .09 * n1 + .05 * n2); steel = mix(steel, C['dark'], .30 * ss(.4, 1.8, -n1)); steel = mix(steel, C['rust'], .75 * old * (1 - wear)); steel = mix(steel, C['rust2'], .30 * ss(2.0, 3.0, n1 + n2)); steel = mix(steel, q([.62, .65, .68]), .75 * wear); steel = mix(steel, q([.45, .48, .52]), .3 * ss(2.2, 3.2, sc)); ro = .42 + .28 * old - .12 * wear + .05 * n2; me = 1 - .75 * old * (1 - wear); hh = .0005 * n2 * old - .0002 * ss(2.2, 3.2, sc); gl = np.zeros(U.shape + (3,), 'f4'); grow_ = 0 * U; line2 = lambda e, at, w=.0024: line(e - at, w, .0014)
        if name in ('brass', 'rim'):
            b = mix(C['brass'], C['dark'], .35 + .25 * n1); b = mix(b, q([.75, .62, .36]), .35 * ss(.3, 1.3, n2)); s.put(z, b, .40 + .1 * n2, .95, .0002 * n2, shared=True); continue
        if name == 'flame':
            t = np.clip(R / (W / 2), 0, 1); lick = .5 + .5 * np.sin(5 * a + 9 * t); f = np.stack([0 * t + 1., lerp(.80, .20, t ** .8) - .06 * lick, lerp(.34, .015, t ** .6)], -1); s.put(z, f, .6, 0, 0, f * m3(lerp(1.0, .75, t)), shared=True); continue
        if name == 'rooflow':
            s.put(z, mix(C['brass'], C['dark'], .3), .5, .8, 0, m3(ss(1., .1, R / (W / 2))) * C['ember'] * .55, shared=True); continue
        if name == 'pane':                                 # horn, yellow with age, the light stands in it; soot under the roof
            c = np.exp(-(((u - .36) / .42) ** 2 + ((v - .5) / .46) ** 2)); soot = ss(.70, 1., u); hot = np.stack([.95 * c + .05, .46 * c ** 1.3 + .01, .13 * c ** 2], -1) * m3((1 - .8 * soot) * (1 + .10 * n2)); s.put(z, mix(srgb('#a9743a'), C['black'], .25 + .6 * soot), .5, 0, 0, np.clip(hot, 0, 1), shared=True); continue
        if name in ('roof', 'foot'):
            ray = np.abs(np.sin(6 * a)); b = mix(C['brass'] * .8, C['dark'], .35 + .3 * n1); b = mix(b, srgb('#4f7d74'), .45 * ss(-.2, 1.2, n1 + n2)); b = mix(b, q([.80, .66, .38]), .7 * wear + .3 * ss(.10, 0, ray)); hole = ss(.010, .007, np.abs(((R - .105) + 0 * a))) * ss(.40, .55, ray) * (name == 'roof'); b = mix(b, C['black'], hole); s.put(z, b, .42, .85, .0014 * ss(.12, 0, ray) - .002 * hole, m3(hole) * C['ember'] * .9); continue
        if name == 'finger':
            b = mix(C['steel'], C['steel2'], .45 + .3 * np.cos(2 * np.pi * v)); b = mix(b, C['dark'], .5 * ss(.35, .0, .5 + .5 * np.sin(U * 60 + 2 * n1))); b = mix(b, C['rust'], .30 * ss(.3, 1.6, n2)); s.put(z, b, .42 + .08 * n2, .9, .0003 * n2, shared=True); continue
        if k in ('lame', 'steel', 'gorget'):              # a double line along the rims; the shoulders' lames wear brass
            e = np.minimum(U, W - U); ln = line2(e, .011) + line2(e, .017, .0014); steel = mix(steel, C['dark'], .75 * ln); hh = hh - .0009 * ln; fl = np.abs(np.cos(np.pi * V / H * (9 if k == 'steel' else 16))) ** .5 * ss(.020, .032, e); hh = hh + .0020 * fl; steel = mix(steel, C['dark'], .35 * (1 - fl) * ss(.020, .032, e)); grow_ = ss(1.2, 1.7, n1 + .25 * n2)
        if k == 'visor':                                   # u from the poll to the nose, v from the seam to the edge: flutes that run with the face, a brass edge at the seam, air holes on the cheek as on his helm
            steel = mix(steel, q([.024, .033, .045]), .86 * (1 - .85 * wear)); ro = ro + .06 * (1 - wear); fl = np.abs(np.sin(np.pi * v * 4)) ** .5; hh = hh + .0014 * fl; steel = mix(steel, C['black'], .50 * (1 - fl)); run = np.exp(-((v - .80 + .03 * n2) / .10) ** 2) * ss(.40, .50, u) * ss(.80, .55, u) * ss(-.6, .8, n2 + .5 * n1); steel = mix(steel, C['rust'], .08 * run); me = me * (1 - .10 * run); e = H - V; ln = line2(e, .006) + line2(e, .0105, .0012); steel = mix(steel, C['dark'], .75 * ln); hh = hh - .0008 * ln; ln = ss(.0085, .0065, V + .0012 * n2); steel = mix(steel, C['brass'], .85 * ln); hh = hh + .0006 * ln; br = np.zeros_like(U)
            for i in range(3):
                for j in range(6 - i):
                    br = np.maximum(br, ss(.0046, .0030, np.hypot((u - .665 - .036 * j - .018 * i) * W, (v - .42 - .125 * i) * H)))
            steel = mix(steel, C['black'], br); hh = hh - .0014 * br; me = me * (1 - br); gl += m3(np.exp(-(V / .0035) ** 2) * ss(0, .1, u) * ss(1, .9, u)) * C['cyan'] * .6; grow_ = ss(1.5, 1.9, .45 * n1 + .22 * n2 + 1.7 * ss(.16, .0, u) + 1.3 * ss(.10, 0, v) * (.5 + .5 * np.sin(u * 27)))
        if name in ('couter', 'pauldron', 'pivot'):
            fl = np.abs(np.cos(a * (6 if name == 'pivot' else 8 if name == 'couter' else 12))) ** .5; band_ = ss(.25, .32, 2 * R / W) * ss(.92, .84, 2 * R / W); hh = hh + .0022 * fl * band_; steel = mix(steel, C['dark'], .45 * (1 - fl) * band_); r2 = 2 * R / W; ln = line(r2 - .23, .02, .012) + line(r2 - .94, .02, .012); steel = mix(steel, C['brass'], .85 * ln); hh = hh + .0008 * ln; grow_ = ss(1.1, 1.6, n1 + .25 * n2) * ss(.3, .8, r2)
        if k == 'helm':
            z0 = U; th = (V / H - .5) * 2 * np.pi; ab = np.abs(th); slit = ss(.186, .189, z0) * ss(.2155, .2125, z0) * ss(1.02, .97, ab) * ss(.055, .085, ab); eye = np.exp(-((ab - .47) / .15) ** 2 - ((z0 - .2005) / .0065) ** 2); steel = mix(steel, C['black'], slit); gl += m3(slit * eye) * C['ice'] * 1.0 + m3(slit * ss(1., .2, ab)) * C['blue'] * .55; ro = lerp(ro, .9, slit); me = me * (1 - slit); hh = hh - .002 * slit
            tear = np.zeros_like(U)          # rust has run out of the slit
            for c in (-.72, -.40, -.18, .24, .52, .80):
                L = .05 + .09 * g.random(); tear = np.maximum(tear, np.exp(-((th - c - .05 * np.sin(z0 * 60 + c * 9)) / (.030 + .03 * g.random())) ** 2) * ss(.187 - L, .186, z0) * (z0 < .189))
            steel = mix(steel, C['rust'], .80 * tear * (1 - slit)); me = me * (1 - .8 * tear); ro = ro + .2 * tear
            br = np.zeros_like(U)            # air holes, on his right cheek only
            for i in range(4):
                for j in range(5 - i):
                    br = np.maximum(br, ss(.0052, .0036, np.hypot((th + .42 + .17 * j + .085 * i) * .13, z0 - .060 - .021 * i)))
            steel = mix(steel, C['black'], br); hh = hh - .0015 * br; cr = np.exp(-(ab / .035) ** 2) * ss(.185, .175, z0) + np.exp(-((z0 - .232) / .006) ** 2) * ss(1.3, 1.1, ab) + line(z0 - .016, .010, .003); steel = mix(steel, C['brass'], .85 * np.clip(cr, 0, 1) * (1 - slit)); hh = hh + .0012 * cr; gash = ss(.0042, .0016, np.abs(th - 1.75 - .35 * np.sin(z0 * 19) - .12 * np.sin(z0 * 61)) * .12) * ss(.10, .16, z0); steel = mix(steel, C['black'], gash); hh = hh - .002 * gash; gl += m3(gash * .55) * C['cyan']; grow_ = ss(1.3, 1.8, .8 * n1 + .25 * n2 + 1.3 * ss(.9, 1.9, th) * ss(.10, .24, z0))
        if name == 'shield':
            nm, em, nail, bar = shield_art(U, V, W, H, D, n1, n2, n3); rag = ss(-1.5, -.2, n2 + .6 * n1); chip = ss(2.0, 2.4, n2 + .7 * n1 + 1.5 * ss(.045, .0, rim)); b = mix(C['madder'], C['madder2'], .35 + .16 * n1); b = b * m3(1 + .04 * n2); chief = ss(.137, .134, V); b = mix(b, C['madder2'] * .55, .75 * chief); iv = np.clip(np.maximum(np.maximum(nm, em), bar), 0, 1) * (.62 + .38 * rag); b = mix(b, mix(C['ivory'], C['brass'] * 1.5, np.maximum(nm, bar)), .95 * iv); under = mix(C['steel2'], C['rust'], .4 + .4 * n1); b = mix(b, under, chip); cut = ss(3.0, 3.8, sc + .3 * n1); b = mix(b, C['steel2'], .7 * cut); b = mix(b, q([.80, .80, .77]), .95 * nail); b = mix(b, C['dark'], .5 * hol)
            steel = b; me = np.clip(.85 * chip + .6 * nail + .5 * cut, 0, 1); ro = np.clip(.62 - .2 * chip + .06 * n2, .2, 1); hh = .0008 * iv - .0010 * chip - .0016 * nail - .0006 * cut + .0002 * n2; grow_ = ss(1.5, 2.0, .7 * n1 + .25 * n2 + 1.7 * ss(.065, .0, rim)) * (1 - .9 * np.clip(blur(nail, 5) * 4, 0, 1))
        spot = grow_ * (.86 + .14 * np.clip(n3, -1, 1)); steel = mix(steel, mix(C['lichen'], C['teal'], .35 + .12 * n3 + .5 * ss(.9, .3, grow_)), .85 * spot); me = me * (1 - spot); ro = lerp(ro, .92, spot); hh = hh + .0009 * spot; s.put(z, steel, np.clip(ro, .15, 1), np.clip(me, 0, 1), hh, gl, shared=shared)
    ao = np.clip(s.ao, 0, 1); return s, s.base * m3(.35 + .65 * ss(.05, .85, ao)), 'fine'


def soft_sheet(a, out):
    """Fog: threads that lie close at the root and come apart. The veil: a net like the skirt of a bridal fungus, close at the top, torn at the hem."""
    N, D = a['px'], a['density']; rgba = np.zeros((N, N, 4), 'f4'); rgba[..., :3] = C['mist']; glow = np.zeros((N, N, 3), 'f4')
    for name, r in a['rect'].items():
        x, y, w, h = r[:4]; turned = len(r) == 5; W, H = (h, w) if turned else (w, h); sh = (int(H), int(W)); v, u = np.mgrid[0:H, 0:W].astype('f4'); v, u = (v + .5) / H, (u + .5) / W; pad = lambda A, z: A[:H, :W]
        big = (int(np.ceil(H / 64) * 64), int(np.ceil(W / 64) * 64)); no = lambda size, seed, an=(1, 1): noise(big, size, seed, an)[:H, :W]
        if name.startswith('fog'):
            i = int(name[3:]); m1, m2, fall = no(W * .9, 10 + i), no(W * .38, 20 + i), no(W * .16, 25 + i, (5, 1)); J = np.random.default_rng(30 + i); uu = u + (.12 * m1 + .04 * m2) * ss(.05, .9, v); clear = np.ones(sh, 'f4'); tone = np.zeros(sh, 'f4')
            for j in range(4):                             # a few broad billows, no hairs: what looks combed is fur
                c = .5 + (j - 1.5) * .175 + J.normal(0, .03); wd = J.uniform(.115, .175); ln = J.uniform(.72, 1.05); k = np.exp(-((uu - c - .07 * np.sin(v * J.uniform(3, 6) + J.uniform(0, 6)) * v) / (wd * (1 - .30 * v))) ** 2) * ss(ln, ln - .60, v); clear = clear * (1 - .82 * k); tone = np.maximum(tone, k ** 2 * J.uniform(.5, 1.))
            al = (1 - clear) * ss(.0, .16, u) * ss(1., .84, u) * ss(1., .80, v) * (1 - .80 * ss(.18, .95, v)) * (1 + .07 * fall * ss(.1, .5, v)); al = np.clip(al * 1.12, 0, 1); b = mix(C['fog'], C['fog2'], .8 * tone * ss(1., .2, v)); b = mix(b, C['fog3'], .75 * ss(.30, 1., v) * (1 - .4 * tone) + .25 * (1 - tone) * ss(.5, .1, v)); gl = m3(al * ss(.9, .1, v) * tone) * C['blue'] * .10
        else:
            m1, m2 = no(W * .16, 40), no(W * .05, 41); fall = no(W * .030, 42, (11, 1)); wide = no(W * .085, 43, (7, 1)); fold = .5 + .5 * np.sin(u * 2 * np.pi * 5 + .5 * np.sin(v * 5) + .5 * m1); tongue = .5 + .5 * np.sin(u * 2 * np.pi * 7 + 1.4 * m1 + 2 * np.sin(v * 3)); hem = np.clip(.66 + .30 * tongue + .07 * np.clip(m1, -1, 1.5), .5, .99)          # a sheet at the top, tongues of fog at the hem
            soft = .5 + .5 * np.clip(.8 * wide + .15 * fall, -1, 1); al = ss(hem + .02, hem - .48, v + .08 * (1 - soft)); al = al * (1 - ss(.20, .95, v) * (.35 + .5 * ss(.7, .1, soft))); b = mix(C['fog'], C['fog2'], .75 * soft * ss(.95, .1, v)); b = mix(b, C['fog3'], .75 * ss(.30, 1., v) * (1 - .4 * soft) + .30 * (1 - soft)); b = b * m3(.70 + .34 * fold); gl = m3(al * ss(.35, .9, v) * soft) * C['blue'] * .12
        T = (lambda A: A.transpose(1, 0, 2) if A.ndim == 3 else A.T) if turned else (lambda A: A); z = (slice(y, y + h), slice(x, x + w)); rgba[z + (slice(0, 3),)] = T(b)[:h, :w]; rgba[z + (3,)] = T(al)[:h, :w]; glow[z] = T(gl)[:h, :w]
    rgba[..., :3] = to_srgb(np.clip(rgba[..., :3], 0, 1)); im = Image.fromarray((np.clip(rgba, 0, 1) * 255 + .5).astype('u1'), 'RGBA'); write(im, f'{out}/armour/l4_soft.png'); save_rgb(np.clip(glow, 0, 1), f'{out}/armour/l4_soft_glow.png', 1024)


def feathers(out):
    """The pegasus's feathers after a long time in the Shroud: slate at the root, ash at the tip, bitten along the edges, a thin blue vein in the shaft. Only colours; what cuts them out stays as it is."""
    sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'pegasus')); import quill
    p = np.asarray(Image.open(f'{out}/feather_pearl.png').convert('RGBA')).copy(); N = p.shape[0]; al = p[..., 3].astype('f4') / 255; lum = (p[..., :3].astype('f4') / 255).mean(-1); mean = blur(lum * al, 14) / np.maximum(blur(al, 14), .03); det = np.clip(lum / np.maximum(mean, .05), .55, 1.35); n1, n2 = noise((N, N), 90, 61), noise((N, N), 26, 62); base = np.broadcast_to(mix(C['slate'], C['deep'], .35 + .2 * n1), (N, N, 3)).copy(); glow = np.zeros((N, N, 3), 'f4')
    for kind, (cells_, L, W) in quill.CELLS.items():
        great = kind in ('PO', 'PI', 'S'); end = {'L': .38, 'M': .28, 'C': .24, 'G': .22, 'A': .4}.get(kind, 1.)
        for i, (x, y, w, h) in enumerate(cells_):
            z = (slice(y, y + h), slice(x, x + w)); s, u = np.mgrid[0:h, 0:w].astype('f4'); s, u = (s + .5) / h, (u + .5) / w; t = quill.shaft(kind) - u; before, behind = quill.outline(kind, s[:, 0]); e = np.where(t > 0, before[:, None] - t, behind[:, None] + t) * W; d = np.abs(t) * W; m1, m2 = n1[z], n2[z]; k = s + .012 * m1 + .10 * d / W; barb = s * L - d * 1.3
            b = mix(C['deep'], C['slate'], ss(.0, .22, k)); b = mix(b, C['teal'], .75 * end * ss(.25, .58, k)); b = mix(b, C['mist'], .85 * end * ss(.52, .80, k)); b = mix(b, C['ash'], .9 * end * ss(.74, .97, k)); band = .5 + .5 * np.sin(barb * 2 * np.pi / (.17 if great else .07) + .3 * m1); b = mix(b, C['slate'], .22 * ss(.62, 1., band) * ss(.2, .5, s))
            nick = np.sin(barb * 47 + i * 2 + kind.__len__()) + .8 * np.sin(barb * 89 + i * 5) + .6 * np.sin(barb * 163 + 1.3 * m1); deep_ = W * .34 * ss(.55, 2.0, nick) * ss(.22, .60, s); bite = ss(.0035, -.0015, e - deep_) * ss(.15, .4, s); b = mix(b, C['deep'], (.50 if great else 0.) * bite)          # torn along the barbs, as feathers tear; only the great ones: on the small ones it looked like camouflage
            if not great:          # the small ones lie quiet and dark behind the shelves: shadow at the root, a thin pale line round the end
                b = b * m3(.64 + .36 * ss(.05, .55, s)); b = mix(b, C['ash2'], .32 * ss(.0075, .0025, e) * ss(.45, .75, s))
            if great:
                on = ss(.03, .10, s) * ss(.80, .45, s); v = ss(.0042, .0018, d) * on; side = np.abs((barb / .105 + .12 * m1 + i * .3) % 1 - .5) * .105; reach = .55 * W * (.5 + .5 * np.sin(np.floor(barb / .105 + .12 * m1 + i * .3) * 12.9)) * .6 + .006; v2 = ss(.0022, .0009, side) * ss(reach, reach * .4, d) * on; b = mix(b, mix(C['cyan'], C['ice'], .4), np.clip(.85 * v + .5 * v2, 0, 1)); glow[z] = m3(np.clip(v + .45 * v2, 0, 1)) * C['cyan'] * .55
            base[z] = b
    p[..., :3] = (to_srgb(np.clip(base * m3(det ** 1.35), 0, 1)) * 255 + .5).astype('u1'); write(Image.fromarray(p, 'RGBA'), f'{out}/armour/l4_feather.png'); save_rgb(np.clip(glow, 0, 1), f'{out}/armour/l4_feather_glow.png', 1024)


def main(aj, bake, out):
    A = json.load(open(aj)); os.makedirs(f'{out}/armour', exist_ok=True)
    for make in (main_sheet, fine_sheet):
        s, base, stem = make(A, bake, out); save_rgb(np.clip(base, 0, 1), f'{out}/armour/l4_{stem}.png'); save_orm(np.clip(s.ao * s.shade, 0, 1), np.clip(s.rough, .1, 1), s.metal, f'{out}/armour/l4_{stem}_orm.png', 1024); normal_png(blur(s.H, .8), s.D, f'{out}/armour/l4_{stem}_n.png'); save_rgb(np.clip(s.glow, 0, 1), f'{out}/armour/l4_{stem}_glow.png', 1024)
    soft_sheet(A['soft'], out); feathers(out); done()
    if not os.environ.get('FINAL'):                        # while shaping: the effects' pictures come back with the others; they belong into vfx/legend-l4/
        from armours import l4_vfx; l4_vfx.make(f'{out}/armour/l4_fx_')


if __name__ == '__main__':
    main(*sys.argv[1:4])
