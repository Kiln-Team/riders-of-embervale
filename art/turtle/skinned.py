# SPDX-License-Identifier: MIT
"""The bogback's head and neck with their real skin: large plates on the crown, a crest of thick ones over the temple, small ones round the eye and on the jaw, soft pebbles and deep folds on the neck, horn on the beak.
head(folder, step, bare) -> dict of parts for the film's nets."""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(os.path.dirname(HERE), "kit", "film")]
import bogback  # noqa: E402
import head as K  # noqa: E402
from beast import Clay  # noqa: E402
from hide import Hide, bell, heal, ip, on_line, rows  # noqa: E402

A = np.asarray


def curve(P, n):
    from clayfile import curve as c
    return c(A(P, float), n)


def head(folder, step=.003, bare=False, cell=.0065, keep=False, box=None):
    c = bogback.body("head" + ("bare" if bare else ""))
    H, Len, R = c.HEAD
    r = c.rig
    h = Hide(f"{folder}/head" + ("bare" if bare else ""), c)
    E, er, eo, eu, ea = K.eye(r)
    q = lambda p, rad, fade, size, w="at": w + " " + " ".join(f"{v:.4f}" for v in (*np.ravel(p), rad, fade, size))  # noqa: E731
    sizes = ["base .0040 .020 .36 .30", q(E, er * 1.7, .06, .0045), q(H((.02, .09, .985)), .03, .05, .0045)]
    sizes += [q(p, .02, .07, .0050) for p in H(curve(K.LIP, 22))]
    for p, dr, ln, rad in K.HORNS:
        sizes += [q(H(np.asarray(p) + K.unit(dr) * ln * v), .03, .04, .0042) for v in (.35, .75, 1.05)]
    h.net(cell, sizes, box or bogback.BOX["head"], keep=keep)
    P, N, lab = h.P, h.N, h.lab
    L = (P - H((0, 0, 0))[0]) @ R / Len
    Nl = N @ R
    x, y, z = L.T
    up = Nl[:, 1]
    horn = lab[:, K.HORN] < .0030
    low = np.minimum(lab[:, K.JAW], lab[:, K.LOWER]) < np.minimum(lab[:, K.SKIN], lab[:, K.UPPER])
    lip = H(curve(K.LIP, 60))
    s, d, near = on_line(P, lip)
    hi, t = (P - near) @ R[:, 1], s / s.max()
    wav = .003 * np.sin(s * 31) + .002 * np.sin(s * 67 + 1)                      # how far the horn reaches up and down from the mouth's line
    beak = np.where(low, (-hi < np.interp(t, *K.HORN_LOW) + wav) & (up > -.55), hi < np.interp(t, *K.HORN_UP) + wav) & (z > .30) & (d < .13)
    beak |= (lab[:, K.UPPER] < .002) & (z > .90) & (y < .02)
    beak &= ~((z < .50) & (np.minimum(lab[:, K.SKIN], lab[:, K.JAW]) < np.minimum(lab[:, K.UPPER], lab[:, K.LOWER]) - .0005))                 # the corner of the mouth is skin
    neck = (lab[:, 2] < lab[:, K.SKIN]) & (lab[:, 2] < lab[:, K.JAW]) & (z < .12)
    de = np.linalg.norm(P - E, axis=1) / er
    back = R @ A((0, 0, -1.))
    h.flow[:] = back
    # ---- how large, how round
    crown = np.clip((up - .35) * 2.5, 0, 1) * (z < .92)
    size = ip(z, (-.2, .0125), (.2, .0135), (.55, .0105), (.8, .0075), (1, .0050))
    size = np.where(low, ip(z, (0, .012), (.4, .0095), (.85, .0065)), size)
    size = np.minimum(size, .0040 + .0035 * np.maximum(de - 1.2, 0))
    size = np.minimum(size, .0048 + .16 * np.maximum(np.linalg.norm(L - (.322, -.196, .345), axis=1) - .055, 0))                             # fine at the corner of the mouth
    h.put(slice(None), SIZE=size, DOME=.50, OVER=.0, LONG=1.10, RING=.0034, RINGW=.030, ROW=.0026, ROWW=.026, S=z * Len, T=np.arctan2(x, y) * .25, MICRO=.0007)
    cheek = np.clip((.62 - z) * 8, 0, 1) * np.clip((z + .06) * 8, 0, 1) * np.clip((de - 1.9) * 1.5, 0, 1) * np.clip(1 - crown * 2, 0, 1)
    u_, v_ = z * .80 - y * .60, z * .60 + y * .80                                 # streaks of large and of small ones, down and back from the eye
    str_ = np.sin(v_ * 34 + 1.3 * np.sin(u_ * 11)) * .6 + np.sin(v_ * 71 + 2 * np.sin(u_ * 17 + 1) + 1.7) * .4
    h.put(cheek > .5, SIZE=size * (1 + .42 * cheek * str_), LONG=1.38, OVER=.10)
    h.flow[:] = K.unit(back) + cheek[:, None] * (R @ A((0, -.75, 0)))
    h.flow /= np.linalg.norm(h.flow, axis=1)[:, None]
    h.put(crown > .5, DOME=.22, RING=.0022, RINGW=.024, ROW=.0016)
    h.put((de < 3.2) & ~beak, RING=.0022, RINGW=.012, S=de * er, T=np.arctan2((P - E) @ eu, (P - E) @ ea) * er * 1.6, ROW=.0020, ROWW=.009, DOME=.55)          # fine lines round the eye and in rays from it
    C = np.array([r.at("spine_006")] + [r.at(n) for n in bogback.NECK] + [r.at("head")])
    along, _, on = on_line(P, C)
    ang = np.arctan2(P[:, 0], P[:, 1] - on[:, 1])
    h.put(neck, SIZE=ip(np.abs(ang), (0, .0135), (1.2, .0100), (2.2, .0085), (3.1, .0105)), DOME=.60, RING=.0125, RINGW=.050, ROW=.0060, ROWW=.040, S=along, T=ang * .27, MICRO=.0006)
    for a, b_, c_ in ((.056, -.245, .78),):                              # the tags under the chin: fine skin
        h.put(np.linalg.norm(L - (a + .006, b_ - .02, c_), axis=1) < .045, SIZE=.0036, DOME=.3)
    # ---- horn: no scales; lines along the edge from its growth, short wear from the edge upwards
    nose = bell(x, .075) * (z > .85)
    h.put(beak, SIZE=.03, DOME=0, RING=.0005 + .0019 * nose, RINGW=.0065, ROW=.0017 * (1 - .90 * nose), ROWW=.0065, S=s + x * Len * nose, T=hi + .010 * np.sin(s * 9), MICRO=.0005, SPREAD=0)
    if not bare:
        for p, dr, ln, rad in K.HORNS:
            p, dr = H(p)[0], R @ K.unit(dr)
            v = P - p
            a = v @ dr
            m = horn & (np.linalg.norm(v - a[:, None] * dr, axis=1) < rad * Len * 1.8)
            u1 = K.unit(np.cross(dr, (0, 1., .2)))
            h.put(m, SIZE=.03, DOME=0, RING=.0022, RINGW=.0085, ROW=.0018, ROWW=.007, S=a, T=np.arctan2(v @ u1, v @ np.cross(dr, u1)) * rad * Len, MICRO=.0009)
            h.flow[m] = dr
    skin = ~(beak | horn)
    h.settle((beak | horn | (de < 1.12)).astype(float))
    h.f[de < 1.12, 10:15] = 0                                       # nothing sticks out of the socket's floor
    fl = h.fl
    # ---- plates set by hand
    hd = skin & ~neck & ~low
    top = lambda a, b: H((a, .5 + 0 * a, b))[0]  # noqa: E731
    def crest(a, b, w, l, **kw):                                      # on the crown: straight down from above
        m = np.hypot(x - a, z - b) + np.where(up > .2, 0, 9) + np.where(hd, 0, 9)
        k = m.argmin()
        h.plate(P[k], w, l, only=np.arange(len(P)) == k, mid=a == 0, **{**dict(over=.10, dome=.13, depth=.0072, lift=.0050), **kw})
    for a, b, w, l in ((0, .850, .026, .034), (.052, .775, .030, .040), (0, .665, .040, .050), (.098, .660, .034, .046), (.058, .525, .046, .058), (.150, .525, .036, .052), (0, .385, .046, .066), (.112, .385, .050, .062), (.205, .395, .040, .054),
                       (.060, .225, .050, .062), (.170, .230, .050, .066), (0, .085, .046, .054), (.112, .075, .052, .056), (.215, .085, .042, .056), (.055, -.045, .046, .046), (.160, -.060, .048, .044)):
        crest(a, b, w, l)
    row = lambda T_, W_, n, on_=hd, **kw: [h.plate(H(p)[0], w * h.rng.uniform(.84, 1.14), w * h.rng.uniform(1.05, 1.75), only=on_, **{**dict(over=.12, dome=.17, depth=.0062, lift=.0060), **kw}) for p, w in zip(curve(T_, n), np.interp(np.linspace(0, 1, n), np.linspace(0, 1, len(W_)), W_))]  # noqa: E731
    row([(.180, .20, .74), (.232, .215, .640), (.262, .215, .50), (.300, .205, .34), (.325, .195, .16), (.33, .18, .03)], (.022, .030, .034, .042, .046), 8, over=.35, keel=.30, dome=.34, lift=.012)   # the crest
    row([(.300, .105, .47), (.335, .100, .33), (.350, .090, .19), (.350, .07, .07)], (.028, .040), 5)
    row([(.262, .035, .515), (.330, .010, .38), (.355, -.010, .245), (.355, -.03, .12), (.345, -.04, .01)], (.022, .036), 7)
    row([(.310, -.065, .43), (.350, -.095, .30), (.360, -.120, .18), (.350, -.135, .06)], (.018, .030), 7, dome=.40)
    row([(.225, -.045, .625), (.250, -.075, .54), (.290, -.095, .44)], (.012, .015), 7, dome=.45)
    row([(.150, .075, .80), (.110, .100, .87), (.075, .118, .92)], (.014, .010), 5, dome=.35)
    row([(.300, -.300, .32), (.320, -.290, .20), (.320, -.280, .08), (.31, -.27, -.04)], (.016, .024), 7, on_=skin & low, dome=.45)
    row([(.215, -.300, .52), (.260, -.320, .36), (.285, -.330, .20)], (.012, .020), 8, on_=skin & low, dome=.5)
    # the star of little lobes round the eye, two rings
    for q_, n, w, l, a0 in ((1.72, 19, .125, .27, 0), (2.28, 21, .150, .26, 9)):
        for a in np.radians(np.arange(n) * 360 / n + a0):
            v = ea * np.cos(a) * 1.05 + eu * np.sin(a)
            h.plate(E + v * er * q_ + eo * er * .35, er * w, er * l, over=.0, dome=1.0, depth=.0035, lift=.003, fw=v, only=hd & (de > 1.25), even=.14)
    # warts with points: on the cheek behind the mouth, the jaw and all over the neck
    g = np.random.default_rng(5)
    for n, m, lo_, hi_, dm in ((12, hd & (x > .27) & (z < .30) & (y < .04), .010, .015, .95), (14, skin & low & (up < .3), .008, .013, .95), (70, neck & (np.abs(ang) > .5), .011, .021, 1.15)):
        k = np.where(m)[0]
        for i in g.choice(k, min(n, len(k)), replace=False):
            w = g.uniform(lo_, hi_)
            h.plate(P[i], w, w * 1.1, over=0, dome=dm * g.uniform(.6, 1.1), depth=.0028, lift=.002, only=np.arange(len(P)) == i)
    # old scratches on the beak and the crown
    lp = K.LIP
    edge = lambda k, u: H([np.interp(k, np.arange(len(lp)), lp[:, m]) + (.026, u, .004)[m] for m in range(3)])[0]  # noqa: E731
    for a, b, w, d_, sd in ((edge(5.3, .075), edge(4.4, .022), .0035, .0022, 1), (edge(6.2, .080), edge(5.5, .030), .003, .002, 1), (edge(4.3, .060), edge(3.4, .024), .003, .002, -1), (edge(5.8, .070), edge(5.2, .034), .0028, .0018, -1)):          # scratches
        h.scar([a + (b - a) * t for t in np.linspace(0, 1, 8)], w, d_, sd)
    st = np.where(z < -.02, step * 1.6, step) * np.where(horn, .75, 1)
    Q, F = h.make(st, left=1.5)
    Q, _ = heal(Q, F)
    out = {"clay.P": Q, "clay.F": F, "clay.det": h.det}
    i = h.src[h.WF[h.tri]]
    mix = lambda v: np.einsum("ij,ij->i", v[i], h.bar)  # noqa: E731
    out["clay.beak"], out["clay.horn"] = mix(beak.astype(float)), mix(horn.astype(float))
    return out, h, c


def eyes(folder, c, step=.0016, keep=False):
    """Ball and lids, both sides."""
    E, er, eo, eu, ea = K.eye(c.rig)
    out = {}
    X = A((-1, 1, 1.))
    for w in ("up", "low"):
        k = K.lids(Clay(c.rig), w)
        h = Hide(f"{folder}/lid_{w}", k)
        h.net(.0024, ["base .0015 .0045 .35 .3"], (E - er * 1.5, E + er * 1.5), keep=keep)
        v = (h.P - E) / er
        a, u = v @ ea, v @ eu
        f = 1 if w == "up" else -1
        away = np.abs(u - K.edge(w, np.clip(a, -1., 1.)))
        h.put(slice(None), SIZE=np.clip(.0028 + .004 * away, .0028, .0048), DOME=.70, RING=.0012, RINGW=.007, S=u * er, T=a * er, ROW=.0008, ROWW=.008, MICRO=.0002)
        h.flow[:] = eu * f
        h.settle(((away < .045) | (np.linalg.norm(v, axis=1) < 1.09)).astype(float))
        h.f[np.linalg.norm(v, axis=1) < 1.10, 10:15] = 0
        h.f[away < .05, 10:15] *= .15                                 # the wet edge is smooth
        h.P, h.F = h.P, h.F
        h.f[:, 4] *= 1 - .75 * bell(away - .22, .07)                  # the scales lie down in the first fold
        Q, F = h.make(step)
        Q, _ = heal(Q, F)
        out[f"lid_{w}.P"], out[f"lid_{w}.F"] = Q, F
    a, b = np.meshgrid(np.linspace(0, np.pi, 65), np.arange(96) / 96 * 2 * np.pi, indexing="ij")
    V = E + er * .985 * (eo * np.cos(a)[..., None] + (eu * np.cos(b)[..., None] + ea * np.sin(b)[..., None]) * np.sin(a)[..., None]).reshape(-1, 3)
    G = A([t for i in range(64) for j in range(96) for t in ((i * 96 + j, i * 96 + (j + 1) % 96, (i + 1) * 96 + (j + 1) % 96), (i * 96 + j, (i + 1) * 96 + (j + 1) % 96, (i + 1) * 96 + j))])
    ring = np.arange(len(G)) // 192                                            # which ring of the ball, from the middle of the look (2.8 degrees each)
    for k, m in (("pupil", ring < 8), ("iris", (ring >= 8) & (ring < 24)), ("eye", ring >= 24)):
        out[k + ".P"], out[k + ".F"] = np.vstack([V, V * X]), np.vstack([G[m], G[m][:, ::-1] + len(V)])
    return out


if __name__ == "__main__":                                           # skinned.py head|eyes FOLDER STEP OUT.npz [bare] [keep]
    what, folder, step, to = sys.argv[1:5]
    keep = "keep" in sys.argv
    if what == "head":
        o, h_, c_ = head(folder, float(step), "bare" in sys.argv, float(os.environ.get("CELL", .0065)), keep)
        o["clay.J"], o["clay.W"] = h_.weigh(c_)
    else:
        o = eyes(folder, Clay(bogback.rig()[0]), keep=keep)
    np.savez(to, **{k: v.astype("i4" if k.endswith((".F", ".J")) else "f4") for k, v in o.items()})
    print(to, {k: v.shape for k, v in o.items() if k.endswith("P")})
