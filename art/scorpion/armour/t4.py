# SPDX-License-Identifier: MIT
"""Steel Barding on the scorpion: the dragon no knight could kill rears up over the rider. The tail is its neck, the sting its one fang, and the claws carry the wings it made of the knights' swords and cloaks."""
import json
import math
from pathlib import Path

import numpy as np

from .shapes import LEAF, NARROW, X, Y, Z, Roof, Tube, curve, frame, lerp, spline, ss, unit

NECK = ["tail_001", "tail_002", "tail_003", "tail_004", "tail_005", "tail_006", "sting"]
SOFT = json.loads((Path(__file__).resolve().parents[2] / "model/armours/t4.atlas.json").read_text(encoding="utf-8"))["soft"]      # the cloth is the horse's own picture
HUB = np.array([0, 2.35, -1.15])                                                             # what the tail bends round at rest


class Lay:
    """The surfaces the steel lies on."""

    def __init__(s, flesh):
        s.f, at = flesh, flesh.at
        s.neck = []
        for a, b in zip(NECK, NECK[1:]):
            m = (at[a] + at[b]) / 2
            s.neck.append((a, Tube(flesh.of(a), at[a], at[b], m - HUB if a != "tail_001" else [0, -1, -.4], lo=-.04, hi=np.linalg.norm(at[b] - at[a]) + .06)))
        s.back = Roof(flesh.of("pelvis", "spine_001", "spine_002", "spine_003", "spine_004", "spine_005", "spine_006", "head"))
        s.palm = {k: Tube(flesh.of(f"claw_3_{k}"), at[f"claw_3_{k}"] + [0, 0, .02], [(.60 if k == "L" else -.60), 1.27, 3.05], [.9 if k == "L" else -.9, .55, 0], Y, lo=0, hi=.56) for k in "LR"}
        s.arm = {}
        for k, x in (("L", 1), ("R", -1)):
            a, c, e = (at[f"claw_{n}_{k}"] for n in (1, 2, 3))
            s.arm[k] = [(f"claw_1_{k}", Tube(flesh.of(f"claw_1_{k}"), a, c, [-.25 * x, 1, .45], [x, 0, 1], nh=10, nphi=32, lo=.05, hi=.66)), (f"claw_2_{k}", Tube(flesh.of(f"claw_2_{k}"), c, e, [.35 * x, 1, 0], [x, 0, 0], nh=10, nphi=32, lo=.02, hi=.50))]
        s.finger = {}
        for k, x in (("L", 1), ("R", -1)):
            P = flesh.of(f"claw_3_{k}")
            s.finger[k] = [(f"claw_finger_{k}", Tube(flesh.of(f"claw_finger_{k}"), [.73 * x, 1.53, 2.80], [.50 * x, 1.55, 3.38], Y, [x, 0, 0], nh=12, nphi=32, lo=0, hi=.62)),
                           (f"claw_3_{k}", Tube(P[P[:, 2] > 2.92], [.58 * x, 1.24, 2.95], [.38 * x, 1.32, 3.42], -Y, [x, 0, 0], nh=10, nphi=32, lo=0, hi=.50))]

    def spine(s, x, z):
        return s.f.nearest(np.array([x, s.back.y(x, z), z]), ["pelvis", "spine_001", "spine_002", "spine_003", "spine_004", "spine_005", "spine_006"])


    def sunk(s, P, lead):
        """The animal's points under the steel, with its warts pressed flat: nothing of the shell sticks out between the scales. What nobody sees may change; its outline and the open places stay."""
        P = np.array(P, float)
        for j, T, wide, h0, h1 in [(f"claw_3_{k}", s.palm[k], 100, .03, .46) for k in "LR"] + [(j, T, 78 if n else 62, .03, T.L - .04) for k in "LR" for n, (j, T) in enumerate(s.arm[k])]:
            m = np.flatnonzero(lead == j)
            d = P[m] - T.a
            h, x, y = d @ T.t, d @ T.o, d @ T.s
            r, phi = np.hypot(x, y), np.degrees(np.arctan2(y, x))
            most = T.r(h, phi) - .002
            on = (np.abs(phi) <= wide) & (h > h0) & (h < h1) & (r > most) & (r < most + .030)
            P[m[on]] -= T.way(phi[on]) * (r - most)[on, None]
        m = np.flatnonzero(np.isin(lead, ["pelvis", "spine_001", "spine_002", "tail_001"]) & (P[:, 2] < -.72) & (P[:, 2] > -1.62) & (P[:, 1] > 1.0) & (np.abs(P[:, 0]) < .62))
        P[m, 1] = np.minimum(P[m, 1], s.back.y(P[m, 0], P[m, 2]) - .006)
        return P


def pick(r, heat):
    """Which of the eight scale pictures: 0 to 2 plain steel, 3 to 5 straw-gold and blue at the tip, 6 and 7 blue far up (as on the horse)."""
    return f"scale{int(np.clip(round(heat * 6.4 + r.uniform(-1.4, 1.4)), 0, 7))}"


# ------------------------------------------------------------------------------------------------ the dragon's neck: the tail
def sleeve(b, L):
    """Mail under the scales, in one piece from the rump to the head: it bends where the tail bends, and it is what one sees when the scales open."""
    P, W, n = [], [], b.R(24, 6) + 1
    phi = np.linspace(-180, 180, n)
    for k, (j, T) in enumerate(L.neck):
        for f, mine in ((-.02, .5), (.22, .92), (.50, 1.), (.80, .95)) if b.lod < 2 else ((0., .5), (.5, 1.)):
            P.append(T.at(T.L * f, phi, -.008 - .016 * ss(100, 150, np.abs(phi))))
            W.append(b.w({j: mine, (L.neck[k - 1][0] if k else "pelvis"): 1 - mine} if f < .5 else {j: mine, (L.neck[k + 1][0] if k < 5 else "sting"): 1 - mine}))
    P = np.array(P)
    v = np.arange(len(P)) % 2
    b.grid(P, "mail", np.repeat(np.array(W), n, 0), np.stack(np.meshgrid(v, np.linspace(0, 1, n), indexing="ij"), -1), P.mean(1), tag="mail")


def neck(b, L, r):
    done = 0.
    for k, (j, T) in enumerate(L.neck):
        long = T.L
        rows = max(2, round(long / (.118 * b.big)))
        if k:                                                                               # over the seam: a flared row that hangs from this piece over the rim of the last one
            was, (_, U) = (.17, .172, .172, .165, .158, .150)[k] * b.big, L.neck[k - 1]
            step = math.degrees(was * .80 / float(U.r(U.L, 0)))
            for q in range(-int(126 / step) - 1, int(126 / step) + 2):
                phi = (q + .25) * step
                if abs(phi) > 126:
                    continue
                c, o, up, _ = T.on(.115, phi)
                end, rim = U.at(U.L - .12, phi, .034), U.at(U.L + .03, phi, .020)
                f = np.clip((rim - c) @ (end - c) / ((end - c) @ (end - c)), 0, 1)
                more = max(0., float((rim - (c + (end - c) * f)) @ o)) + .008
                g = 1 - .15 * abs(phi) / 128
                t = unit(end - c - o * more * .4)
                b.scale(c + o * more, o - t * (o @ t), t, was * g, float(np.linalg.norm(end - c)) * 1.10, pick(r, .95 - .6 * abs(phi) / 128 + .06 * k), j, lift=.0, bow=1 / float(U.r(U.L, 0)) * .8, tip=.006, keel=.014, roll=r.uniform(-3, 3), tag="neck")
        for i in range(rows):
            h = long * (i + .95) / rows
            w = (.165, .175, .172, .165, .158, .150)[k] * b.big
            f0, f1 = (128, 128) if k else (118, 118)
            R = float(T.r(h, 0))
            step = math.degrees(w * .80 / R)
            n = int(f0 / step)
            for q in range(-n - 1, n + 2):
                phi = (q + .5 * ((i + k) % 2)) * step
                if abs(phi) > f0:
                    continue
                c, o, up, side = T.on(h, phi)
                heat = .92 - .85 * abs(phi) / 128 + .10 * (k - 2)
                g = 1 - .18 * abs(phi) / 128
                b.scale(c, o, -up, w * g, w * 1.55 * g, pick(r, heat), j, bow=1 / R * .8, tip=.026, keel=.012, roll=r.uniform(-3, 3), tag="neck")
        # the throat: broad plates across, each over the next
        m = max(2, round(long / (.17 * b.big)))
        for i in range(m if k else 0):
            h0 = long * (i + .98) / m
            wide = 60
            u, v = np.linspace(-1, 1, 2 * b.R(4, 1) + 1), np.linspace(0, 1, b.R(3, 1) + 1)
            P = np.array([[T.at(h0 - (long / m * 1.32) * y * (1 - .30 * abs(x) ** 2.4), 180 + wide * x, .004 + (.026 if k in (0, 5) else .013) * y ** 1.3 + .004 * (1 - abs(x))) for y in v] for x in u])
            b.grid(P, f"scute{(i + k) % 3}", j, np.array([[[abs(x), y] for y in v] for x in u]), -T.o, tag="throat")
        done += long
    # the crest: blades down the back of the neck, long in its middle, laid back, and between them what is left of the cloaks
    s = 0.
    total, was = sum(T.L for _, T in L.neck[1:]), None
    for k, (j, T) in enumerate(L.neck[1:]):
        for e in ((.30, .80) if b.lod < 3 else (.55,)):
            h = T.L * e
            x = (s + h) / total
            long = .15 + .36 * math.sin(math.pi * np.clip(x * .92 + .06, 0, 1)) ** 1.25
            c, o, up, _ = T.on(h, 0)
            way = lambda a: c - o * .03 + o * (long + .03) * a - up * long * .95 * a ** 1.5
            b.blade(way(np.linspace(0, 1, b.R(8, 2) + 1)[:, None]), up, .20 * b.big ** .4, .034, "crest", j, lambda a: (1 - a ** 1.7) * (.80 + .20 * np.sin(math.pi * np.clip(a * 1.6, 0, 1))), "crest")
            now = way(np.linspace(.04, 1, 13)[:, None]), b.w(j)
            i = round(len(b.used.setdefault("sail", [])))
            if was and b.lod < 3 or was and i % 2:
                far = (.66, .80, .42, .74, .86, .60, .30, .78, .70, .55, .62)[i % 11]
                n = np.linspace(0, 1, 13)[:, None]
                A, C = (np.stack([np.interp(n[:, 0] * f, n[:, 0], q[:, a]) for a in range(3)], 1) for q, f in ((was[0], far), (now[0], min(.88, far + .12))))
                nu = 6
                w0, w1, rows = was[1], now[1], b.R(nu, 2) + 1
                b.web(A, C, ("wing1", "wing3", "wing0", "fin", "wing2")[i % 5], lambda Q, _: np.repeat(np.linspace(1, 0, rows)[:, None] * w0 + np.linspace(0, 1, rows)[:, None] * w1, len(Q) // rows, 0), .10, .035 * (-1) ** i, nu, 5, "sail", jag=r.uniform(-.24, .12, 20))
            b.used["sail"].append(1)
            was = now
        s += T.L


# ------------------------------------------------------------------------------------------------ the dragon's head: round the sting
WAY = curve([0, .22, .45, .64, .82, 1], [[0, 3.475, -1.13], [0, 3.44, -.93], [0, 3.375, -.70], [0, 3.275, -.49], [0, 3.155, -.30], [0, 3.05, -.145]])     # the middle of the skull, nape to nose
HALF = curve([0, .15, .30, .45, .58, .72, .86, .94, 1], [.262, .300, .312, .290, .208, .154, .146, .128, .068])
HIGH = curve([0, .15, .30, .44, .56, .68, .80, .90, .96, 1], [.235, .295, .318, .285, .190, .138, .122, .138, .110, .050])


def brow_line(l):
    """Where the brow runs, as a share of the way from the forehead down to the lip."""
    return lerp(16, 52, ss(1.0, .38, l)) / LIP(l)


def cheek_line(u):
    """The long line of the scorpion's own mask, as a share of the way from the middle to the side."""
    return .30 + .42 * ss(1., .15, u)


LIP = curve([0, .3, .5, .62, .8, 1], [112, 116, 108, 96, 92, 88])


def head_at(l, th):
    """l from the nape (0) to the nose (1), th in degrees round from the forehead."""
    l, th = np.broadcast_arrays(np.asarray(l, float), np.radians(np.asarray(th, float)))
    c = WAY(l.ravel()).reshape(l.shape + (3,))
    t = unit(WAY(np.clip(l + .02, 0, 1).ravel()) - WAY(np.clip(l - .02, 0, 1).ravel())).reshape(c.shape)
    up = np.cross(t, X)
    up = up * np.sign(up[..., 1:2] + up[..., 2:3] + 1e-9)
    d = np.degrees(np.abs(th))
    g = lambda c_, w, q: np.exp(-((q - c_) / w) ** 2)
    brow = lerp(16, 52, ss(1.0, .38, l)) + 0 * l
    line = np.where(d < brow, np.exp((d - brow) / 12), np.exp(-(d - brow) / 4))
    more = 1 + .27 * line * (g(.42, .15, l) + .38) * ss(.02, .15, l) * ss(1, .9, l) + .10 * np.clip(1 - d / 13, 0, 1) * ss(.3, .6, l) - .20 * g(.45, .07, l) * g(67, 13, d) + .22 * g(.92, .05, l) * g(36, 14, d) + .10 * g(.30, .10, l) * g(96, 16, d)
    return c + X * (np.sin(th) * HALF(l) * more)[..., None] + up * (np.cos(th) * HIGH(l) * more)[..., None], up


def head(b, L, r):
    j = "sting"
    l, th = np.linspace(0, 1, b.R(26, 5) + 1), np.linspace(-1, 1, 2 * b.R(13, 2) + 1)
    G = lambda l_, x, d=0.: (lambda P, up: P + d * unit(P - WAY(np.asarray(l_, float).ravel()).reshape(P.shape)))(*head_at(l_, np.asarray(x) * LIP(np.asarray(l_, float))))
    LL, TT = np.meshgrid(l, th, indexing="ij")
    P, uv = G(LL, TT), np.stack([LL, np.abs(TT)], -1)
    end = WAY(np.array([1.])) - Y * .012                                                   # the nose is closed in front
    b.grid(np.concatenate([P, np.repeat(end[None], P.shape[1], 1)]), "face", j, np.concatenate([uv, uv[-1:]]), np.vstack([WAY(l), end - Z * .1]), tag="face")
    # the roof of its mouth, from the bulb to the nose
    l2, x2 = np.linspace(.55, 1, b.R(8, 2) + 1), np.linspace(-1, 1, 2 * b.R(2, 1) + 1)
    A, B = G(l2, 0 * l2 - 1), G(l2, 0 * l2 + 1)
    P = np.stack([A * (1 - (x + 1) / 2) + B * (x + 1) / 2 + (WAY(l2) + 0 * A - (A + B) / 2) * (1 - x * x) * .75 for x in x2], 1)
    b.grid(P, "palate", j, None, [0, -1, -1], tag="palate")
    # teeth along the lip
    for k, x in enumerate(np.linspace(.60, .985, 8) if b.lod < 2 else (.72, .9)):
        for s in (1, -1):
            c = G(np.array([x]), np.array([s * .985]))[0]
            t = unit(WAY(np.array([x]))[0] - WAY(np.array([x - .05]))[0])
            long = (.115, .062, .088, .055)[k % 4] * (1.25 if x > .95 else 1)
            q = np.linspace(0, 1, b.R(4, 1) + 1)[:, None]
            down = unit(np.cross(X, t) * np.sign(np.cross(X, t)[1] * -1) - X * s * .12)
            b.blade(c - down * .015 + down * long * q - t * long * .30 * q ** 2, t, .045, .030, "tooth", j, tag="tooth")
    # the nape: a row of scales over the seam between head and neck
    for q in np.arange(-3, 4) if b.lod < 2 else (-2, 0, 2):
        c = G(np.array([.13]), np.array([q * .27]))[0]
        n = unit(c - WAY(np.array([.13]))[0])
        b.scale(c - n * .008, n, unit(WAY(np.array([0.]))[0] - WAY(np.array([.13]))[0]) + n * .10, .19 * b.big ** .5, .30, f"scale{5 + abs(q) % 3}", j, bow=2.5, tip=.045, tag="nape")
    # the lower jaw: behind the needle, wide open, hung on two gilt pins like a visor
    J = curve([0, .3, .65, 1], [[0, 3.235, -1.03], [0, 3.115, -1.030], [0, 2.99, -.965], [0, 2.895, -.850]])
    jh = curve([0, .3, .7, 1], [.245, .215, .135, .050])
    m, x = np.linspace(0, 1, b.R(8, 2) + 1), np.linspace(-1, 1, 2 * b.R(4, 1) + 1)
    t = unit(np.gradient(J(m), axis=0))
    o = np.cross(X, t)
    o = o * np.sign((o * [0, -.3, -1]).sum(1, keepdims=True))                                 # outwards: to the rider
    lip = lambda e, s_, d=0.: J(np.atleast_1d(e)) + X * (s_ * math.sin(1.75) * (jh(np.atleast_1d(e)) + d))[:, None] - np.stack([np.interp(np.atleast_1d(e), m, o[:, a]) for a in range(3)], 1) * (.18 * jh(np.atleast_1d(e)) * .62)[:, None]
    P = np.stack([J(m) + X * (np.sin(q * 1.75) * jh(m))[:, None] + o * (np.cos(q * 1.75) * jh(m) * .66 + .022 * np.exp(-(q / .16) ** 2))[:, None] for q in x], 1)
    b.grid(P, "jaw", j, np.stack(np.meshgrid(m, np.abs(x), indexing="ij"), -1), J(m) - o * .1, tag="jaw")
    b.grid(P - o[:, None] * .016 * (1 - np.abs(x)[None, :, None] ** 4), "palate", j, None, P[:, len(x) // 2] + o * .5, tag="palate")
    for k, e in enumerate(np.linspace(.36, .97, 6) if b.lod < 2 else (.6, .95)):
        for s in (1, -1):
            c = lip(e, s)[0]
            i = min(int(e * (len(m) - 1)), len(m) - 1)
            up = unit(-o[i] + X * s * .15)
            long = (.060, .080, .050, .066, .055, .105)[k % 6]
            q = np.linspace(0, 1, b.R(4, 1) + 1)[:, None]
            b.blade(c + up * (long * q - .012) + t[i] * long * .3 * q ** 2, t[i], .042, .028, "tooth", j, tag="tooth")
    for s in (1, -1):
        pin = G(np.array([.215]), np.array([s * .93]))[0]
        n = unit(pin - WAY(np.array([.215]))[0] + X * s * .3)
        arm = spline([pin + n * .012, (pin + lip(.16, s, .02)[0]) / 2 + n * .030, lip(.36, s, .014)[0]], b.R(6, 2) + 1)
        b.blade(arm, np.cross(arm[-1] - arm[0], n), .115, .020, "rib", j, lambda a: 1 - .45 * a, "hinge")
        if b.lod < 3:
            b.limb(pin + n * np.array([-.03, .016, .026, .034])[:, None], lambda a: np.interp(a, [0, .6, .8, 1], [.050, .050, .040, 0]), "pommel", j, 12, up=t[0], tag="hinge")
        # the skin at the corner of the mouth: cloak, torn
        A = G(np.linspace(.25, .52, 13), np.full(13, s * .985))
        C = np.vstack([lip(e, s, .004) for e in np.linspace(.05, .62, 13)])
        b.web(A * .985 + C * .015, C, "wing2" if s > 0 else "wing3", j, .34, .035 * s, 8, 6, "mouth", jag=r.uniform(-.16, .10, 20))
        for e, long in ((.80, .11), (.98, .15)):                                             # barbs under the chin
            c = J(np.array([e]))[0] + X * s * jh(e) * .5 + np.array([np.interp(e, m, o[:, a]) for a in range(3)]) * jh(e) * .55
            q = np.linspace(0, 1, b.R(4, 1) + 1)[:, None]
            b.blade(c + (np.array([s * .25, .10, -1.]) * long) * q + Y * .05 * q ** 2, Y, .042, .026, "thorn", j, tag="barb")
    # eyes deep under the brow, spikes growing out of brow and cheek, horns and folded fins laid back along the neck
    c = G(np.array([.93]), np.array([0.]))[0]
    q = np.linspace(0, 1, b.R(5, 2) + 1)[:, None]
    b.blade(c + np.array([0, .115, .010]) * q + np.array([0, .02, -.075]) * q ** 2 - Y * .012, Z, .085, .036, "thorn", j, tag="nose")
    for s in (1, -1):
        P, _ = head_at(np.array([.455, .480, .430]), np.array([s * 65., s * 64, s * 70]))
        n = unit(P[0] - WAY(np.array([.455]))[0])
        long, up = unit(P[1] - P[2]), None
        up = np.cross(long, n) * s
        up = up if up[1] > 0 else -up
        q, a = np.array([0, .45, .78, 1.]), np.linspace(0, 2 * math.pi, b.R(14, 5) + 1)
        U, V = np.cos(a)[:, None] * q, np.sin(a)[:, None] * q
        E = P[0] - n * .014 + long * (U * .066)[..., None] + up * (V * .046)[..., None] + n * (.034 * np.sqrt(np.maximum(1 - q ** 2 * .98, 0)))[None, :, None]
        b.grid(E, "eye", j, np.stack([U, V], -1) * .5 + .5, n, tag="eye")
        if b.lod < 2:
            a = np.linspace(-1, 1, b.R(7, 3) + 1)[:, None]
            b.blade(P[0] + n * .012 + long * .092 * a + up * (.040 - .040 * a ** 2 - .010 * a), n, .066, .030, "lid", j, lambda a: np.sin(math.pi * np.clip(a, .05, .95)) ** .45, "lid")
            b.blade(P[0] + n * .000 + long * .086 * a - up * (.044 - .040 * a ** 2 + .006 * a), n, .046, .022, "lid", j, lambda a: np.sin(math.pi * np.clip(a, .05, .95)) ** .45, "lid")
        q = np.linspace(0, 1, b.R(5, 1) + 1)[:, None]
        for l_, at_, size, isl in ((.52, "brow", .060, "thorn"), (.44, "brow", .115, "thorn"), (.34, "brow", .165, "thorn"), (.36, .90, .11, "thorn"), (.28, .84, .16, "thorn"), (.20, .72, .13, "thorn"))[:6 if b.lod < 2 else 3]:
            x = brow_line(l_) if at_ == "brow" else at_
            c = G(np.array([l_]), np.array([s * x]))[0]
            w = unit(c - WAY(np.array([l_]))[0])
            back_ = unit(WAY(np.array([l_ - .1]))[0] - WAY(np.array([l_]))[0])
            b.blade(c - w * .015 + (w * .55 + back_ * .80 + (Y * .25 if at_ == "brow" else 0)) * size * q + back_ * size * .25 * q ** 2, back_, .050 + size * .18, .030, isl, j, tag="spike")
        c = G(np.array([.20]), np.array([s * .44]))[0]
        H = b.path([c - [s * .03, .03, 0], c + [s * .045, .085, -.13], c + [s * .085, .115, -.36], c + [s * .095, .115, -.62], c + [s * .055, .185, -.88]], 18, 4)
        b.limb(H, lambda a: .066 * (1 - a) ** .72, "horn", j, 9, squash=.85, up=Y, ring=.05, tag="horn")
        c = G(np.array([.17]), np.array([s * .70]))[0]
        H = b.path([c - [s * .02, 0, 0], c + [s * .08, .01, -.10], c + [s * .12, -.01, -.28], c + [s * .10, .02, -.48]], 12, 3)
        b.limb(H, lambda a: .038 * (1 - a) ** .8, "horn2", j, 7, up=Y, tag="horn")
        root = [G(np.array([l_]), np.array([s * x]))[0] for l_, x in ((.10, .74), (.12, .84), (.14, .93), (.17, 1.0))]
        tip = [root[0] + [s * .15, .00, -.44], root[1] + [s * .22, -.12, -.38], root[2] + [s * .23, -.23, -.28], root[3] + [s * .17, -.29, -.14]]
        ribs = [spline([a, (a + c_) / 2 + [s * .04, .02, 0], c_], 13) for a, c_ in zip(root, tip)]
        for q in ribs:
            b.blade(q[np.linspace(0, 12, b.R(7, 2) + 1).astype(int)], np.cross(q[-1] - q[0], X), .024, .018, "rib", j, lambda a: 1 - a ** 2.5, "rib")
        for a, c_ in zip(ribs, ribs[1:]):
            b.web(a, c_, "fin", j, .22, -.015 * s, 3, 5, "fin")


# ------------------------------------------------------------------------------------------------ the back, the breast shield, the knees
def back(b, L, r):
    rows, big = np.arange(-.70, -1.50, -.112 * b.big), .165 * b.big
    for i, z in enumerate(rows):
        half = np.interp(z, [-1.5, -1.35, -1.2, -.9, -.75, -.6], [.24, .33, .39, .45, .54, .64])
        n = int(half / (big * .82))
        for q in range(-n - 1, n + 2):
            x = (q + .5 * (i % 2)) * big * .82
            if abs(x) > half:
                continue
            c, o, _, dz = L.back.on(x, z)
            b.scale(c, o, -dz + X * x * .35 - Y * abs(x) * .4, big, big * 1.6, pick(r, .30 + .55 * (1 - abs(x) / .6)), L.spine(x, z), bow=1.5, tip=.030, roll=r.uniform(-3, 3), tag="back")


MASK = np.array([[.41, .415, .425], [.49, .325, .455], [.58, .185, .450], [.68, .110, .428], [.80, .150, .422], [.90, .185, .432], [1.00, .185, .446], [1.10, .125, .446], [1.20, .080, .415], [1.28, .066, .37], [1.36, .070, .30], [1.41, .085, .22]])   # z, inner edge, outer edge: the great eyes look out between the two plates, the small ones beside them


def mask(b, L):
    """On the scorpion's own head: two close plates swept back from the brim, and the narrow one between the great eyes."""
    names = ["spine_001", "spine_002", "spine_003", "spine_004", "spine_005", "spine_006", "head"]
    z = np.interp(np.linspace(0, 1, b.R(24, 4) + 1), np.linspace(0, 1, len(MASK)), MASK[:, 0])
    v = np.linspace(0, 1, b.R(8, 2) + 1)
    for s in (1, -1):
        xi, xo = curve(MASK[:, 0], MASK[:, 1])(z), curve(MASK[:, 0], MASK[:, 2])(z)
        u = (z - z[0]) / (z[-1] - z[0])
        U, V = np.meshgrid(u, v, indexing="ij")
        x = xi[:, None] * (1 - v) + xo[:, None] * v
        line = np.exp(-((V - cheek_line(U)) / .13) ** 2)
        P = L.back.at(s * x, np.repeat(z[:, None], len(v), 1), .010 + .016 * np.sin(math.pi * np.clip(V, 0, 1)) ** .6 + .026 * line * ss(0, .2, U) * ss(1, .85, U) + .020 * ss(.16, 0, U))
        b.grid(P, "mask", L.f.skin(P, names), np.stack([U, V], -1), Y, tag="mask")
        if b.lod < 3:                                                                       # its edges have a thickness, so that it lies on the shell and isn't painted on it
            for e in (0, -1):
                Q = np.stack([P[:, e], L.back.at(P[:, e, 0], P[:, e, 2], -.004)], 1)
                b.grid(Q, "gilt", L.f.skin(Q, names), None, P[:, len(v) // 2], tag="mask")
            Q = np.stack([P[-1], L.back.at(P[-1, :, 0], P[-1, :, 2], -.004)], 1)
            b.grid(Q, "gilt", L.f.skin(Q, names), None, [0, 0, 1], tag="mask")
    z = np.linspace(.93, 1.45, b.R(12, 3) + 1)
    w = curve([.93, 1.02, 1.12, 1.24, 1.36, 1.45], [.020, .050, .052, .058, .050, .004])(z)
    x = np.linspace(-1, 1, 2 * b.R(2, 1) + 1)
    P = L.back.at(w[:, None] * x, np.repeat(z[:, None], len(x), 1), .018 + .020 * (1 - np.abs(x)))
    b.grid(P, "crest", L.f.skin(P, names), np.stack(np.meshgrid((z - z[0]) / (z[-1] - z[0]), .25 + .25 * x, indexing="ij"), -1), Y, tag="mask")


def arms(b, L, r):
    """The arms in scales on top and outside; along the back of each claw's two fingers a fitted plate with thorns, the bare talon ahead of it."""
    for k, s in (("L", 1), ("R", -1)):
        for n, (j, T) in enumerate(L.arm[k]):
            big = .135 * b.big
            rows = max(1, round((T.L - .06) / (big * .80)))
            for i in range(1 if n == 0 else 0, rows):
                h = .06 + (T.L - .10) * (i + .9) / rows
                step = math.degrees(big * .84 / float(T.r(h, 0)))
                most = 78 if n else 62
                for q in range(-int(most / step) - 1, int(most / step) + 2):
                    phi = (q + .5 * (i % 2)) * step
                    if -most * (.45 if n == 0 else 1) <= phi <= most:
                        c, o, up, _ = T.on(h, phi)
                        b.scale(c, o, -up, big, big * 1.6, pick(r, .55 - .35 * abs(phi) / 80), j, bow=1 / float(T.r(h, phi)) * .7, tip=.018, keel=.009, roll=r.uniform(-4, 4), tag="arm")
        for n, (j, T) in enumerate(L.finger[k]):
            h, x = np.linspace(0, 1, b.R(9, 2) + 1), np.linspace(-1, 1, 2 * b.R(3, 1) + 1)
            half = (72 if n == 0 else 64) * (1 - .80 * h ** 2.6)
            P = T.at((.03 + .80 * h[:, None]) * T.L, half[:, None] * x, .010 + .016 * (1 - np.abs(x)) + .010 * ss(.25, 0, h)[:, None])
            b.grid(P, "finger", j, np.stack(np.meshgrid(h, np.abs(x), indexing="ij"), -1), T.a + T.t * ((.03 + .80 * h) * T.L)[:, None], tag="finger")
            for e, size in () if n else ((.10, .115), (.33, .092), (.55, .066)) if b.lod < 2 else ((.2, .11),):
                size *= 1 if s > 0 else .62                                                  # in the guard the left claw lies on the right one
                c, o, up, _ = T.on(e * T.L, 0)
                a = np.linspace(0, 1, b.R(4, 1) + 1)[:, None]
                b.blade(c + o * (.012 + size * a) - up * size * .55 * a ** 1.6, up, .070 + size * .15, .026, "thorn", j, tag="finger")


def swords(b, L, r):
    T = dict(L.neck)
    def stuck(c, o, out, broad, joint, **k):
        b.torn(c, o, joint)
        b.sword(c, out, broad, joint, **k)
    for x, z, out, broad, k in ((.24, -.86, (.42, 1, -.55), (1, -.3, .5), dict(blade=.34, kind="teal", pommel="disc")), (-.30, -1.04, (-.45, 1, -.30), (.3, .3, 1), dict(blade=.25, kind="brown", pommel="ball", bend=.03)),
                                (.32, -1.12, (.34, 1, -.42), (1, -.2, .6), dict(blade=.23, kind="black", pommel="spike"))):
        c, o, *_ = L.back.on(x, z)
        stuck(c, o, out, broad, L.spine(x, z), **k)
    c, o, up, side = T["tail_004"].on(.44, 58)
    stuck(c, o, side * .95 + o * .35 + up * .25, up, "tail_004", blade=.22, kind="black", pommel="disc", guard=.28, grip=.18, w=.070)
    c2, *_ = T["tail_004"].on(.40, -66)                                                       # it came out again on the other side
    a = np.linspace(0, 1, b.R(5) + 1)[:, None]
    d = unit(c2 - c - Z * .10)
    b.torn(c2, d, "tail_004")
    b.blade(c2 - d * .05 + d * .42 * a, up, .066, .016, "sword", "tail_004", lambda a: 1 - a ** 3, "sword")
    c, o, up, side = T["tail_002"].on(.30, -52)
    stuck(c, o, o + .25 * up - .5 * side * -1, side, "tail_002", blade=.36, kind="teal", pommel="ball", droop=.02)
    c, o, up, side = T["tail_005"].on(.22, -34)
    stuck(c, o, o * .9 - up * .55 - side * .2, side, "tail_005", blade=.20, kind="brown", pommel="spike", guard=.20)


    # a broken lance in the back of the neck; its pennon still hangs on it
    c, o, up, side = T["tail_003"].on(.36, 56)
    d = unit(o * .95 + up * .30 + side * .12)
    b.torn(c, o, "tail_003", out=.036)
    a = np.linspace(0, 1, b.R(6, 1) + 1)[:, None]
    b.limb(c - d * .06 + d * .92 * a + up * .012 * np.sin(a * 6), lambda a: np.interp(a, [0, .12, .9, 1], [.026, .021, .019, .010]), "wood", "tail_003", 8, up=up, tag="lance")
    if b.lod < 2:
        for i in range(5):                                                                  # splintered where it broke
            q = unit(up * math.cos(i * 1.3) + side * math.sin(i * 1.3))
            b.blade(c + d * (.84 + np.linspace(0, .10 + .035 * (i % 3), 3))[:, None] + q * np.array([.012, .014, .004])[:, None], np.cross(d, q), .016, .008, "wood", "tail_003", tag="lance")
        for e in (.30, .72):
            b.limb(c + d * (e + np.array([0, .035]))[:, None], lambda a: 0 * a + .025, "gilt", "tail_003", 8, up=up, tag="lance")
    b.rag(c + d * .735 - up * .015, -up - o * .10, d, .56, .24, "pennon", "tail_003", "tail_002", .35, .05, "pennon", 4, 9)


def wings(b, L, r):
    for k, s in (("L", 1), ("R", -1)):
        j, T = f"claw_3_{k}", L.palm[k]
        big = .118 * b.big
        rows = round(.44 / (big * .72))
        for i in range(rows):
            h = .05 + .44 * (i + .5) / rows
            R = float(T.r(h, 0))
            step = math.degrees(big * .82 / R)
            n = int(105 / step)
            for q in range(-n - 1, n + 2):
                phi = (q + .5 * (i % 2)) * step
                if abs(phi) > 105:
                    continue
                c, o, up, _ = T.on(h, phi)
                b.scale(c, o, -up, big, big * 1.55, pick(r, .75 - .5 * abs(phi) / 105), j, bow=1 / R * .7, tip=.020, keel=.009, roll=r.uniform(-3, 3), tag="palm")
        q = np.linspace(-112, 112, 2 * b.R(11, 3) + 1)                                      # a fitted plate over the first roots, its gilt edge towards the fingers
        x = np.linspace(0, 1, b.R(4, 1) + 1)
        P = np.stack([T.at(.425 + .100 * e - .030 * (np.abs(q) / 112) ** 2, q, .024 - .010 * e + .012 * math.sin(math.pi * e)) for e in x], 1)
        b.grid(P, "scute1", j, np.stack(np.meshgrid(np.abs(q) / 112, x, indexing="ij"), -1), T.a + T.t * .46, tag="palm")
        # the wing: four swords, straight, each of another length, their pommels together at the wrist and their points far out; between them what is left of three cloaks
        hub, o, up, side = T.on(.13, 14)
        hub = hub + o * .10
        ways = [unit(np.array(w) * [s, 1, 1]) for w in ((.16, 1.0, .30), (.60, .86, .02), (.92, .46, -.20), (1.0, .02, -.34))]
        flat = unit(np.cross(ways[0], ways[-1]))
        long, wide = (1.18, 1.34, 1.02, .86), (.070, .082, .062, .070)
        ribs = []
        for i, (w, q) in enumerate(zip(ways, long)):
            across = np.cross(w, flat)
            g = hub + w * .20
            b.blade(g + w * np.linspace(-.01, q, b.R(5, 1) + 1)[:, None], across, wide[i], .020, "wingsword", j, lambda a: 1 - .22 * a - .78 * ss(.86, 1, a), "wing_blade")
            b.hilt(g, -w, unit(across), flat, j, (.26, .30, .22, .24)[i], .13, ("brown", "teal", "black", "brown")[i], ("ball", "disc", "spike", "ball")[i], tag="wing_hilt")
            ribs.append(g + w * np.linspace(.05, q, 13)[:, None])
        for i, (x, y) in enumerate(((.74, .60), (.66, .84), (.80, .78))):                     # how far out the cloak still hangs on, at one sword and at the next
            n = np.linspace(0, 1, 13)[:, None]
            A, C = ribs[i][0] + (ribs[i][-1] - ribs[i][0]) * x * n, ribs[i + 1][0] + (ribs[i + 1][-1] - ribs[i + 1][0]) * y * n
            b.web(A, C, ("wing0", "wing1", "wing2")[i] if s > 0 else ("wing3", "wing2", "wing0")[i], j, .16, .06 * s, 12, 8, "wing", jag=r.uniform(-.13, .10, 20), fold=.016)
        if b.lod < 3:                                                                       # the four grips are lashed together, and the lashing is made fast to the wrist
            for i, w in enumerate(ways):
                across, q = unit(np.cross(w, flat)), np.linspace(0, 2 * math.pi, b.R(8, 4) + 1)[:, None]
                for e in (.075, .105) if b.lod < 2 else (.09,):
                    b.limb(hub + w * e + (across * np.cos(q) + flat * np.sin(q)) * .030, lambda a: 0 * a + .011, "rope", j, 5, up=w, tag="rope")
            base = [T.at(.075, p, .034) for p in (-62, -20, 48, 88)]
            for i, q in enumerate(base):
                e = hub + ways[i] * .09
                b.limb(b.path([q, (q + e) / 2 + o * .02, e + flat * .02 * (-1) ** i], 5, 1), lambda a: 0 * a + .013, "rope", j, 5, up=o, tag="rope")
        for i, (p, long) in enumerate(((62, .52), (96, .40), (34, .34))):                    # the cloaks' ends hang from the wrist
            q = T.at(.085, p, .045)
            b.rag(q, [s * .22, -1, -.30 + .12 * i], T.t, long, (.17, .13, .15)[i], f"rag{i % 2}", j, f"claw_2_{k}", .30, .045, "rag", 3, 7)
        for h in (.055, .10):                                                                # what holds them: the rope round the wrist
            q = np.linspace(0, 360, b.R(20, 6) + 1)
            b.limb(T.at(0 * q + h, q, .030), lambda a: 0 * a + .019, "rope", j, 6, up=T.t, tag="rope")


def legs(b, L, r):
    if b.lod == 3:
        return
    for n in range(1, 5):
        for k, s in (("L", 1), ("R", -1)):
            j = f"leg{n}_1_{k}"
            a, c = L.f.at[j], L.f.at[f"leg{n}_2_{k}"]
            T = Tube(L.f.of(j), a, c, [0, 1, 0], [0, 0, 1], nh=10, nphi=24, lo=.05, hi=np.linalg.norm(c - a) + .05)
            for i, h in enumerate(np.array((.99, .84, .69) if b.lod < 2 else (.98, .70)) * T.L):
                q, o, up, _ = T.on(h, 0)
                b.scale(q, o, -up, .20 - .015 * i, .235, pick(r, .9 - .2 * i), j, bow=5., tip=.026, tag="leg")
            q, o, up, _ = T.on(T.L * .93, 0)
            a_ = np.linspace(0, 1, b.R(5, 2) + 1)[:, None]
            b.blade(q - o * .03 + (o * .75 + up * .75 if n in (1, 4) else o * .95 + up * .45) * (.26 if n in (1, 4) else .17) * a_ - up * .05 * a_ ** 2, up, .085, .030, "thorn", j, tag="knee")
            j = f"leg{n}_2_{k}"                                                             # greaves: three scales down the shin
            a, c = L.f.at[j], L.f.at[f"leg{n}_3_{k}"]
            T = Tube(L.f.of(j), a, c, [s, 0, 0], [0, 0, 1], nh=10, nphi=24, lo=.05, hi=np.linalg.norm(c - a))
            for i, h in enumerate((.10, .25, .40) if b.lod < 2 else (.12,)):
                q, o, up, _ = T.on(h, 0)
                b.scale(q, o, up, (.17 - .015 * i) * (1.2 if b.lod > 1 else 1), .24 if b.lod < 2 else .40, pick(r, .35 + .2 * i), j, bow=6., tip=.022, tag="shin")


def under(P, lead):
    """The skin of the tail that lies inside the mail: all of it but its lowest end, where the scales of the back begin."""
    out = np.isin(lead, NECK[1:6])
    T = LAID["L"].neck[0][1]
    return out | (lead == "tail_001") & ((P - T.a) @ T.t > .10)


def loses(name, a, lead, level):
    """What of the animal goes under the steel: the bristles that would come through it (not the skin inside the arms' joints, the lower quarter of the same picture)."""
    on = np.isin(lead, NECK + ["claw_3_L", "claw_3_R", "pelvis", "spine_001"]) & (a["TEXCOORD_0"][:, 1] < .5)
    return on if name == "hair" else under(a["POSITION"].astype(float), lead) if name in ("body", "limbs") else np.zeros(len(lead), bool)


LAID = {}


def sinks(P, lead):
    return LAID["L"].sunk(P, lead)


def build(b, flesh):
    L, r = Lay(flesh), np.random.default_rng(4)
    LAID["L"] = L
    sleeve(b, L)
    neck(b, L, r)
    head(b, L, r)
    back(b, L, r)
    mask(b, L)
    arms(b, L, r)
    swords(b, L, r)
    wings(b, L, r)
    legs(b, L, r)
    return L
