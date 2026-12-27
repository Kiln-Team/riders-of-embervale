# SPDX-License-Identifier: MIT
"""How the turtle built anew looks. The same call as beasts.turtle; only with turtle2.npz:

    import beasts_turtle
    beasts_turtle.turtle(o, beast, CLIP, spark=TO_THE_LIGHT)          # o: kit.mesh('beast', animal(0.), beast.F)
    beasts_turtle.quick(beast)          # right after L.Clip(...): it moves a hundred times faster, everything else stays as it is
    few = beasts_turtle.few(beast)          # the same animal with every tenth point, for the water and the drops: few(t) as animal(t), few.of(joint)

The skin, its scales, the plates and their rings are in the mesh itself, 1.7 million points: without quick() they take seconds for one moment."""
import copy

import numpy as np

from beasts import Corners, Look, eyeball, put, smooth


def few(clip, every=10):
    """The animal with every tenth point (they lie closer than the water's net): the same joints, and what was turned on them. .k: which points of the whole one they are."""
    c = copy.copy(clip)
    c.k = np.arange(0, len(clip.P), every)
    c.P, c.J, c.W, c.lead = (getattr(clip, n)[c.k] for n in ("P", "J", "W", "lead"))
    c.F = c.which = None
    c.__dict__.pop("_bent", None)
    return c


def quick(clip):
    """Lets the whole animal move a hundred times faster, to the same places (a thousandth of a millimetre): joint by joint, every joint with only the points that hang on it. Changes clip itself; turn() still works."""
    n, P = len(clip.P), np.c_[clip.P, np.ones(len(clip.P))]
    order = np.argsort(clip.J, axis=None, kind="stable")
    joint, who = clip.J.ravel()[order], order // clip.J.shape[1]
    w = clip.W.ravel()[order]
    keep = w > 0
    joint, who, w = joint[keep], who[keep], w[keep]
    at = np.searchsorted(joint, np.arange(clip.B.shape[1] + 1))
    sets = []
    for j in range(clip.B.shape[1]):
        i = who[at[j]:at[j + 1]]                                         # in the points' own order: a point that names a joint twice stands there twice in a row
        if len(i):
            first = np.r_[0, np.nonzero(np.diff(i))[0] + 1]
            sets.append((j, i[first], (P[i[first]] * np.add.reduceat(w[at[j]:at[j + 1]], first)[:, None]).astype("f4")))

    def bent(i):
        X, B = np.zeros((n, 3), "f4"), clip.B[i].astype("f4")
        for j, k, A in sets:
            X[k] += A @ B[j].T
        return X.astype(float)
    clip._bent = bent
    return clip


def dust(P, scale, seed=0, octaves=3):
    """Soft noise 0..1 at the places P (worked out here, for the corners), about 1/scale metres wide."""
    T = np.random.default_rng(seed).random((48, 48, 48))
    out, amp, all_ = np.zeros(len(P)), 1., 0.
    for o in range(octaves):
        X = np.asarray(P, float) * scale * 2 ** o + 11.3 * o + 100
        i = np.floor(X).astype(int)
        f = X - i
        f = f * f * (3 - 2 * f)
        a, b = i % 48, (i + 1) % 48
        v = 0.
        for k in range(8):
            c = [(b if k >> j & 1 else a)[:, j] for j in range(3)]
            w = np.prod([f[:, j] if k >> j & 1 else 1 - f[:, j] for j in range(3)], 0)
            v = v + w * T[c[0], c[1], c[2]]
        out, all_, amp = out + amp * v, all_ + amp, amp * .5
    return np.clip((out / all_ - .5) * 1.7 + .5, 0, 1)


def layers(x, seed=0):
    """A random height 0..1 for every layer x (one layer = 1), soft from one to the next."""
    T = np.random.default_rng(seed).random(4096)
    i = np.floor(x).astype(int)
    f = smooth(x - i, .25, 1.)
    return T[i % 4096] * (1 - f) + T[(i + 1) % 4096] * f


def turtle(o, clip, path, spark=(0, 0, 1)):
    """An old rock with a head. Materials: turtle.rock (the shell), turtle.skin (skin, beak, horns, claws), turtle.fern, turtle.eye, turtle.lid; each with one Principled node. The broad colours are worked out here for every
    corner (each scale has its own tone, dirt lies in the seams, the horn is grown in layers); the material adds what is finer than the corners."""
    c = Corners(clip, path)
    n, m = len(c.P), c.n[0]                                              # the clay comes first
    P, q = c.P[:m], c.q
    get = lambda k, other=0.: q["clay." + k].astype(float) if "clay." + k in q.files else np.full(m, other)  # noqa: E731
    col = lambda *x: np.array(x, float)  # noqa: E731
    mix = lambda A, B, k: A + (np.asarray(B, float) - A) * np.broadcast_to(np.asarray(k, float), len(A))[:, None]  # noqa: E731
    ring, high, fore, own, look = eyeball(c)
    if "eye.lx" in q.files:
        E = c.part("eye")
        look[E] = np.stack([q["eye." + k].astype(float) for k in ("lx", "ly", "lz")], 1)
    high_, fore_ = high, fore
    ring, high, fore = ring[:m], high[:m], fore[:m]
    up = q["clay.N"][:, 1].astype(float)
    det = q["clay.det"].astype(float)
    mid, tone, fold, id_ = det[:, 2], det[:, 3], np.clip(-det[:, 4] * 1e3, 0, 12), det[:, 5]
    tone2, tone3 = (id_ * .6180339) % 1, (id_ * .7548777) % 1
    pit, dip, hx, hy, hz = get("pit"), get("dip"), get("hx", 9.), get("hy", 9.), get("hz", 9.)
    lips, lipd, lipk, lipm = get("lips"), get("lipd"), get("lipk"), get("lipm")
    beak, horn, ht, jaw = get("beak"), get("horn"), get("hornt"), c.on("jaw")[:m]
    stone = get("plate", -1.) >= 0
    head = hx < 8
    body = o.data.vertices
    z = np.empty(len(body) * 3)
    body.foreach_get("co", z)
    z = z.reshape(-1, 3)[:m, 2]                                          # how high over the water it lies at the first moment
    lies = (z.min() < -.15) & (z.max() < 1.6)
    n1, n2, n3, n4 = (dust(P, s, i, k) for i, (s, k) in enumerate(((3.2, 3), (9., 3), (26., 3), (85., 2))))
    # ---- the skin
    seam = smooth(mid, .62, .98)                                        # 1 between the scales
    dark, olive, brown, pale, rust = col(.032, .027, .019), col(.112, .104, .060), col(.128, .082, .046), col(.40, .35, .25), col(.22, .082, .032)
    crown = head * smooth(up, .25, .70) * (hz < .93)
    T = mix(np.tile(olive, (m, 1)), brown, smooth(.55 * tone2 + .45 * n2, .35, .68))
    T = T * (.40 + 1.15 * tone ** 1.5)[:, None]
    T = mix(T, dark, .62 * smooth(n1 + .25 * (n2 - .5), .46, .72))        # dark clouds, as if soaked
    T = mix(T, rust, .75 * smooth(n2 + .30 * (tone3 - .5), .64, .80) * head)
    T = mix(T, col(.200, .195, .140), .55 * crown * smooth(tone + .5 * (n2 - .5), .15, .75))          # old bone, grey and a little green
    under = smooth(-up, .05, .65)
    T = mix(T, col(.335, .235, .140), .62 * under * (1 - beak))           # throat, belly, insides
    # what presses out under the shell never sees the sun: thin tan skin, paler where it is stretched over a roll, dark in the creases
    leg_ = smooth(get("leg"), .3, .7)
    trunk = (~stone) * (~head) * (1 - .55 * leg_) * (1 - c.on("neck")[:m] * .6)
    T = mix(T, mix(np.tile(col(.150, .112, .070), (m, 1)), col(.370, .285, .185), np.clip(.75 * smooth(-dip, -2., 7.) + .45 * (tone - .4) + .5 * (n2 - .5), 0, 1)), .74 * trunk * smooth(n1 + .25 * n2, .80, .40))
    # folds stretch the skin: warmer, thinner in the depth
    corner = head * np.exp(-((hx - .325) ** 2 + (hy + .19) ** 2 + (hz - .34) ** 2) / .085 ** 2) * (np.abs(hx) < 2)
    throat = np.clip((~stone) * smooth(-hz, -.10, .10) * head + c.on("neck")[:m], 0, 1) * smooth(-hy, -.10, .12)
    warm = np.clip(1.2 * corner + .8 * throat, 0, 1) * smooth(fold + .35 * np.clip(pit, 0, 6), .5, 3.2)
    T = mix(T, col(.30, .140, .080), .75 * warm)
    T = mix(T, col(.21, .135, .085), .35 * corner)
    # worn on top: the big plates of the crown and the crest are rubbed pale
    worn = smooth(-dip, .2, 3.2) * (1 - smooth(mid, .30, .85)) * smooth(up, .0, .55) * smooth(n3 + .35 * (tone - .5), .30, .62)
    T = mix(T, pale, np.clip(.88 * worn * np.where(head, 1., .6), 0, 1))
    T = mix(T, pale * (.85, .80, .68), .26 * (1 - smooth(mid, .2, .6)) * smooth(n4, .45, .75) * smooth(-pit, .0, .5) * (1 - under))          # scuffs on all the rest
    # round the eye: dark, with rays
    a = np.arctan2(high, fore)
    ray = smooth(np.sin(a * 11 + 1.8 * np.sin(a * 3 + 1) + 2.2 * (n3 - .5)), -.10, .55)
    star = smooth(ring, 4.0, 2.3) * smooth(up, 2., 0.) * head
    T = mix(T, mix(np.tile(col(.225, .135, .060), (m, 1)) * (.6 + .8 * tone)[:, None], col(.022, .016, .011), ray), .86 * star)
    T = mix(T, col(.020, .015, .011), .88 * smooth(ring, 1.55, 1.18) * head)          # the socket
    # dirt in every seam, algae where it stays wet
    wet = smooth(up, -.15, .55)
    green = smooth(.6 * n1 + .5 * n2 + .10 * np.clip(pit, -2, 4), .52, .78) * wet * np.where(head, smooth(hz, .84, .50), 1.)
    green = green * (1 - .75 * trunk)                                     # no algae where the skin moves
    gap = np.clip(seam * .85 + smooth(pit, .35, 1.6) * .75, 0, 1)
    dirt = mix(np.tile(col(.019, .015, .010), (m, 1)), col(.042, .056, .013), np.clip(green * 1.15, 0, 1))
    T = mix(T, dirt, .93 * gap * (1 - .72 * np.clip(warm, 0, 1)) * (1 - beak))
    T = mix(T, col(.070, .088, .024), .55 * green * smooth(dip, -2.5, 2.) * (1 - beak))
    moss = smooth(dip + 1.2 * np.clip(pit, 0, 3), 2.2, 5.) * smooth(up, .45, .85) * smooth(n2, .42, .60) * np.where(head, smooth(hz, .55, .30) * crown, 0.)          # only in hollows that hold water
    T = mix(T, mix(np.tile(col(.075, .110, .020), (m, 1)), col(.185, .210, .045), n4), .92 * moss)
    # ---- the beak: horn in layers along the edge, running back from the hook
    v = lipd + .0130 * (n2 - .5) + .0060 * (n3 - .5) + .0020 * (n4 - .5)
    L1, L2, L3 = layers(v / .0052 + 40, 1), layers(v / .0021 + 90, 2), layers(v / .0130 + 7, 3)
    grey, sand, soot = col(.215, .205, .175), col(.440, .375, .255), col(.075, .060, .043)
    H = mix(np.tile(grey, (m, 1)), sand, smooth(.55 * L1 + .45 * L3, .38, .75))
    H = mix(H, soot, .46 * smooth(.6 * L2 + .4 * L1, .62, .88))
    blot = dust(P * (1, 1, .55), 17., 41, 4)
    H = H * (.62 + .72 * blot)[:, None]                                                                      # broad clouds in the horn, darker and lighter
    H = mix(H, col(.47, .41, .29), .62 * smooth(-dip, .5, 3.) * smooth(n3, .35, .6))                           # rubbed where it bulges
    H = mix(H, col(.36, .125, .040), .78 * smooth(.55 * L1 + .45 * layers(v / .0036 + 11, 5), .52, .72) * smooth(dust(P * (1, 1, .45), 13., 9, 3), .46, .66) * smooth(lipk, .22, .50) * smooth(lipk, 1.15, .80))          # rusty bands
    H = H * (.74 + .52 * dust(np.c_[lipm * 14, v * 190, 0 * v], 1., 12, 3))[:, None]
    H = mix(H, soot * .8, .80 * smooth(lipk + .30 * (n2 - .5) + .2 * (n3 - .5), .74, 1.02))               # the root: dirt
    H = mix(H, col(.060, .078, .020), .75 * smooth(lipk + .5 * (n2 - .5), .70, .98) * smooth(n2 + .3 * n3, .50, .72) * smooth(lips, .92, .60))          # and algae
    H = mix(H, H * (.50, .47, .43), .80 * jaw)                                                               # the lower half is darker
    g = np.random.default_rng(12)
    for t0, tall, lean, w in ((.30, .8, .4, .0016), (.47, .55, -.3, .0014), (.60, .95, .5, .0019), (.735, .6, -.5, .0014), (.83, .8, .25, .0017), (.90, .5, -.2, .0014)):                       # cracks from the edge up
        x = lipm - t0 * lipm.max() - lean * v - .004 * np.sin(v * 190 + t0 * 50)
        H = mix(H, col(.020, .015, .010), .85 * (np.abs(x) < 3 * w) * np.exp(-(x / w) ** 2) * smooth(lipk, tall, tall * .6) * (lipd > -.02) * ~jaw)
    spots = np.where((beak > .5) & (lips > .55) & (lipk > .2) & ~jaw)[0]
    for i in g.choice(spots, 26, replace=False) if len(spots) > 26 else []:                                    # dark flecks towards the hook
        d = np.linalg.norm(P - P[i], axis=1)
        r_ = g.uniform(.0035, .0085)
        H = mix(H, soot * .6, .80 * smooth(d + .004 * (n4 - .5), r_, r_ * .5))
    edge = ~jaw * smooth(lipd + .012 * (n3 - .5), .0055, -.0050)
    H = mix(H, col(.62, .54, .39), .92 * edge * smooth(n4 + .5 * n3, .35, .65))                              # its edge is worn pale
    hook = smooth(hy, -.085, -.150) * smooth(hz, .92, .96) * ~jaw
    H = mix(H, col(.115, .085, .055), .75 * hook)
    H = mix(H, col(.58, .50, .36), .80 * smooth(det[:, 0] * 1e3, -.5, -1.4) * (lipk < .85) * (dip > .0))      # fresh scratches
    H = mix(H, col(.016, .012, .009), .90 * smooth(pit, .9, 2.2))
    b_ = smooth(beak, .25, .75)
    T = mix(T, H, b_)
    hole = np.hypot(np.abs(hx) - .0245, hy - .096) / .0135                                               # into the nostrils no light falls
    T = mix(T, col(.006, .0045, .004), smooth(hole, 1.05, .70) * smooth(hz, .86, .90) * (hz < 2))
    # ---- horns on the head: dirty at the root, pale, the tip dark and rubbed smooth
    w = ht + .10 * (n3 - .5)
    Q = mix(np.tile(col(.085, .072, .044), (m, 1)), col(.400, .335, .215), smooth(w, .10, .55))
    Q = mix(Q, col(.050, .036, .024), smooth(w, .66, .95))
    Q = mix(Q, dirt, .85 * smooth(pit, .15, 1.1) * smooth(w, .95, .5))
    T = mix(T, Q, smooth(horn, .3, .7))
    # claws and the hard scales of the legs
    claw = smooth(get("claw"), .3, .7)
    T = mix(T, mix(np.tile(col(.060, .048, .034), (m, 1)), col(.30, .25, .17), smooth(n3 + .3 * n4, .5, .9)), claw)
    hard = smooth(get("hard"), .3, .7) * (1 - claw)
    T = mix(T, mix(np.tile(col(.120, .098, .060), (m, 1)), col(.36, .31, .21), smooth(-dip, .5, 5.)) * (.65 + .7 * tone)[:, None], .8 * hard * (1 - .8 * gap))
    # ---- the shell: every plate grown ring by ring, rubbed pale on its hump, dirt and algae in the seams, moss where it lies flat
    who, sd, gr, hump, bite, mo = get("plate", -1.), get("seam", .2), get("grown"), get("hump"), get("bite"), get("moss")
    own_ = (np.maximum(who, 0) * .6180339) % 1
    R1, R2 = layers(gr * 26 + who * 3.1 + .8 * n2, 21), layers(gr * 61 + who * 5.3 + 1.2 * n3, 22)
    S_ = mix(np.tile(col(.066, .057, .038), (m, 1)), col(.200, .170, .112), smooth(.55 * R1 + .30 * R2 + .25 * n2, .34, .78))
    S_ = S_ * (.74 + .50 * own_)[:, None]
    S_ = mix(S_, col(.185, .185, .140), .45 * smooth(n1 + .3 * (n2 - .5), .42, .70))                        # greyed by the weather
    S_ = mix(S_, col(.215, .105, .042), .42 * smooth(n2 + .4 * (R1 - .5), .66, .84))                          # rusty rings
    S_ = mix(S_, col(.043, .036, .025), .60 * smooth(R2 + .3 * (n3 - .5), .30, .12))
    S_ = mix(S_, pale * (1.0, .97, .90), .80 * smooth(hump + .12 * np.clip(-dip, -3, 6) + .45 * (n3 - .5), .42, 1.0) * smooth(up, -.1, .4))          # rubbed
    S_ = mix(S_, pale * (.80, .76, .66), .50 * smooth(-pit, .25, 1.6) * smooth(n3 + .4 * (n2 - .5), .30, .60) * smooth(up, -.2, .35))           # every ridge and ring rubbed on its top
    S_ = mix(S_, col(.36, .27, .165), .55 * smooth(bite, .25, .7) * smooth(n3, .35, .6))                       # where a piece broke off
    S_ = mix(S_, dirt, .93 * np.clip(smooth(sd, .024, .006) + .75 * smooth(pit, .9, 3.6), 0, 1))
    S_ = mix(S_, col(.062, .080, .020), .55 * green * smooth(sd, .10, .01))
    lich = smooth(dust(P, 21., 31, 2), .74, .80) * smooth(n1, .40, .60) * smooth(up, -.2, .3) * smooth(n4, .30, .50)
    S_ = mix(S_, mix(np.tile(col(.40, .41, .315), (m, 1)), col(.46, .27, .060), smooth(dust(P, 5., 33, 2), .60, .66)), .78 * lich * (1 - mo))
    moss_ = smooth(mo + .55 * (n3 - .5) + .35 * (n2 - .5) + .05 * np.clip(pit, -3, 5), .30, .58)
    S_ = mix(S_, mix(np.tile(col(.034, .046, .012), (m, 1)), mix(np.tile(col(.105, .125, .032), (m, 1)), col(.170, .135, .050), smooth(n2, .6, .8)), smooth(.6 * n4 + .5 * n3 - .06 * np.clip(pit, -3, 5), .35, .75)), .96 * moss_)
    T = np.where(stone[:, None], S_, T)
    moss, green = np.where(stone, moss_, moss), np.where(stone, .4 * green, green)
    # where the water stood before it rose: a pale crust of dried mud just over the line, thinner higher up
    line = z + .05 * (n1 - .5) + .03 * (n2 - .5)
    crust = lies * smooth(line, .02, .06) * smooth(line, .26, .08) * smooth(n3 + .4 * n2, .42, .72) * (1 - .55 * b_) * (1 - .8 * moss)
    face = np.clip(head + 1. * c.on("neck")[:m], 0, 1)                     # head and neck lay dry in their folds
    crust = crust * np.maximum(face, smooth(line, .05, .11))
    T = mix(T, col(.42, .355, .245) * 1.0, .62 * crust * (1 - .5 * smooth(-pit, .2, 1.)))
    slime = lies * smooth(line, -.20, -.06) * smooth(line + .05 * (n3 - .5), .085, .035) * (~stone) * (1 - face)          # where the water stands: a dark line, algae on it
    T = mix(T, mix(np.tile(col(.014, .016, .008), (m, 1)), col(.050, .068, .016), smooth(n3 + .4 * n4, .55, .95)), .88 * slime)
    y0 = P[:, 1]                                                           # and where it stands in the water at last: a dark wet line round the legs, algae in threads over it, a little on what is lowest of the belly
    stand = leg_ * (~stone) * smooth(y0 + .07 * (n1 - .5) + .05 * (n3 - .5), .50, .40)
    under_ = (1 - leg_) * (~stone) * (1 - face) * smooth(y0 + .08 * (n2 - .5), .70, .58) * smooth(n1 + .4 * (n3 - .5), .40, .62)
    weed = mix(np.tile(col(.018, .021, .010), (m, 1)), col(.066, .092, .020), smooth(n3 + .35 * n4 + .25 * np.clip(pit, -1, 1), .50, .90))
    T = mix(T, weed, np.clip(.84 * stand + .60 * under_, 0, .9))
    gloss = np.where(b_ > .5, .34 + .22 * blot, .76) - .22 * smooth(w, .6, .95) * (horn > .5) - .24 * warm + .16 * moss + .10 * crust - .10 * star
    gloss = np.where((hole < 1) & (hz > .88) & (hz < 2), .95, gloss)
    all_ = lambda V, other: np.concatenate([V, np.tile(np.asarray(other, float), (n - m,) + (1,) * (V.ndim - 1)) if V.ndim > 1 else np.full(n - m, other)])  # noqa: E731
    put(o, "rest", c.P), put(o, "tint", all_(np.clip(T, .004, .8), (.05, .04, .03))), put(o, "gloss", all_(np.clip(gloss, .2, .95), .5)), put(o, "beak", all_(np.maximum(b_, .8 * (horn > .5)), 0.)), put(o, "look", look)
    put(o, "grain", all_(np.c_[lipm, v, horn * w], (0, 0, 0))), put(o, "long", c.get("long")), put(o, "soft", all_(np.clip(moss + .5 * green * gap, 0, 1), 0.))

    k = Look("turtle.skin")
    v, tint, b_ = k.at("rest", True), k.at("tint", True), k.at("beak")
    grit, fine, flake = k.noise(v, 420., 3.), k.noise(v, 170., 4.), k.noise(v, 60., 5.)
    c0 = k.vec("SCALE", tint, scale=k.math("MULTIPLY", k.step(fine, .30, .70, .66, 1.36), k.step(grit, .30, .70, .80, 1.20)))
    c0 = k.mix(k.math("MULTIPLY", k.step(flake, .60, .70), .35), c0, k.vec("SCALE", tint, scale=1.75))                                   # dry flakes
    lines = k.noise(k.vec("ADD", k.vec("MULTIPLY", k.at("grain", True), (34., 520., 90.)), k.vec("SCALE", k.vec("SUBTRACT", k.swirl(v, 45.), (.5, .5, .5)), scale=1.6)), 1., 5.)                                                       # threads of the horn, along its layers
    c1 = k.vec("SCALE", tint, scale=k.math("MULTIPLY", k.step(lines, .28, .72, .74, 1.26), k.step(fine, .3, .7, .80, 1.18)))
    h = k.math("ADD", k.math("MULTIPLY", grit, .35), k.math("ADD", fine, k.math("MULTIPLY", k.noise(v, 900., 2.), k.math("MULTIPLY", k.at("soft"), 1.6))))
    h = k.math("ADD", k.math("MULTIPLY", h, k.math("SUBTRACT", 1., b_)), k.math("MULTIPLY", k.math("MULTIPLY_ADD", fine, .6, lines), k.math("MULTIPLY", b_, .62)))
    rough = k.math("ADD", k.at("gloss"), k.step(fine, .3, .7, -.08, .08))
    skin = k.set(Base_Color=k.mix(b_, c0, c1), Roughness=rough, Specular_IOR_Level=.42, Normal=k.bump(h, .0016, .85))

    k = Look("turtle.rock")
    v = k.at("rest", True)
    geo = k.N("ShaderNodeNewGeometry")
    nz = k.xyz(geo.outputs["Normal"])[2]
    grit, fine, flake = k.noise(v, 300., 3.), k.noise(v, 120., 4.), k.noise(v, 40., 5.)
    c0 = k.vec("SCALE", k.at("tint", True), scale=k.math("MULTIPLY", k.step(fine, .30, .70, .66, 1.36), k.step(grit, .30, .70, .80, 1.20)))
    soft = k.at("soft")
    h = k.math("ADD", k.math("MULTIPLY", grit, .4), k.math("ADD", fine, k.math("MULTIPLY", k.noise(v, 520., 2.), k.math("MULTIPLY", soft, 2.2))))
    shell = k.set(Base_Color=c0, Roughness=k.math("ADD", k.at("gloss"), k.step(flake, .3, .7, -.06, .10)), Specular_IOR_Level=.35, Normal=k.bump(h, .0030, .85))

    k = Look("turtle.fern")
    v, long = k.at("rest", True), k.at("long")
    tone = k.at("age")                                  # 0 green, 1 withered, 2 a dead leaf
    c0 = k.mix(long, (.022, .038, .013), (.085, .118, .038))
    c0 = k.mix(k.step(tone, .02, .45), c0, k.mix(long, (.058, .060, .020), (.165, .150, .048)))
    c0 = k.mix(k.step(tone, .50, .85), c0, k.mix(long, (.085, .050, .022), (.235, .135, .052)))
    c0 = k.mix(k.step(tone, 1.2, 1.8), c0, k.mix(k.noise(v, 9., 1.), (.070, .036, .018), (.260, .125, .045)))
    c0 = k.vec("SCALE", c0, scale=k.math("MULTIPLY", k.step(k.noise(v, 30., 2.), .3, .7, .62, 1.25), k.step(k.noise(v, 6., 2.), .3, .7, .60, 1.25)))
    fern = k.set(Base_Color=c0, Roughness=.6, Specular_IOR_Level=.35, Subsurface_Weight=.0)
    through = k.N("ShaderNodeBsdfTranslucent")          # the leaves are thin: light from behind comes through, yellower
    k.put(through.inputs["Color"], k.vec("MULTIPLY", c0, (1.55, 1.40, .90)))
    end = next(n_ for n_ in fern.node_tree.nodes if n_.type == "OUTPUT_MATERIAL")
    k.L(k.shade(.34, k.b.outputs[0], through.outputs[0]), end.inputs["Surface"])

    sp = np.asarray(spark, float) / np.linalg.norm(spark) - (0, 0, .20)                                       # a little lower than the scene asks: the lid hangs over it
    sp /= np.linalg.norm(sp)
    # the eye: a ring of gold round the pupil, rays of olive and brown, a broken dark bar through it, a dark rim
    k = Look("turtle.eye")
    x, y, out = k.xyz(k.at("look", True))
    r = k.math("SQRT", k.math("ADD", k.math("MULTIPLY", x, x), k.math("MULTIPLY", y, y)))
    d = k.math("MAXIMUM", r, .02)
    ray = k.N("ShaderNodeCombineXYZ")

    def rays(turns, along, detail):
        q_ = k.N("ShaderNodeCombineXYZ")
        for s_, a_ in zip(q_.inputs, (k.math("MULTIPLY", k.math("DIVIDE", x, d), turns), k.math("MULTIPLY", k.math("DIVIDE", y, d), turns), k.math("MULTIPLY", r, along))):
            k.put(s_, a_)
        return k.noise(q_.outputs[0], 1., detail)
    fine, wide = rays(22., 3.5, 4.), rays(4.5, 2.5, 3.)
    r2 = k.math("ADD", r, k.math("MULTIPLY_ADD", fine, .10, -.05))                                        # every edge in it is frayed
    iris = k.mix(k.step(r2, .36, .60), (.70, .43, .110), (.330, .175, .045))
    iris = k.mix(k.step(r2, .58, .86), iris, (.125, .068, .022))
    iris = k.vec("SCALE", iris, scale=k.math("MULTIPLY", k.step(fine, .34, .64, .40, 1.55), k.step(wide, .32, .62, .55, 1.25)))
    bar = k.math("MULTIPLY", k.step(k.math("ADD", k.math("ABSOLUTE", y), k.math("MULTIPLY_ADD", wide, .22, -.11)), .17, .08), k.step(r2, .44, .56))
    iris = k.mix(k.math("MULTIPLY", bar, .86), iris, (.020, .013, .008))                                     # the dark bar, as turtles have it
    iris = k.mix(k.step(r2, .84, .93), iris, (.010, .0075, .006))
    iris = k.mix(k.step(r2, .375, .345), iris, (.0012, .0012, .0012))
    iris = k.vec("SCALE", iris, scale=k.step(y, .60, .10, .30, 1.))                                       # the lid's shadow
    co = k.N("ShaderNodeTexCoord")
    dot = k.vec("DOT_PRODUCT", k.vec("NORMALIZE", co.outputs["Reflection"]), tuple(sp))
    k.set(Base_Color=iris, Roughness=.5, Specular_IOR_Level=.05, Coat_Weight=.42, Coat_Roughness=.02, Emission_Color=k.vec("SCALE", (1., .97, .90), scale=k.step(dot, .9925, .9975)), Emission_Strength=2.4)
    eye = k.m

    # the lids: thick skin, dark, their very edge thin, black and wet
    k = Look("turtle.lid")
    v = k.at("rest", True)
    fine = k.noise(v, 260., 4.)
    c0 = k.mix(k.at("star"), (.030, .021, .014), (.200, .122, .056))
    c0 = k.vec("SCALE", c0, scale=k.step(fine, .3, .7, .62, 1.40))
    rim_ = k.at("rim")
    c0 = k.mix(rim_, c0, (.010, .0075, .006))
    lid_ = k.set(Base_Color=c0, Roughness=k.step(rim_, 0., 1., .55, .16), Specular_IOR_Level=.5, Normal=k.bump(fine, .0010, .7))
    E = c.part("lid")
    rim, star = np.zeros(n), np.zeros(n)
    rim[E] = np.maximum(smooth(own[E], 1.10, 1.05), smooth(q["lid.away"].astype(float), .105, .055) if "lid.away" in q.files else 0.)                                                                    # what lies on the ball
    a = np.arctan2(high_[E], fore_[E])
    star[E] = smooth(np.sin(a * 11 + 1.8 * np.sin(a * 3 + 1)), .55, -.10)
    age = np.zeros(n)
    if "horn.tone" in q.files:
        age[c.part("horn")] = q["horn.tone"]
    put(o, "age", age)
    put(o, "rim", rim), put(o, "star", star)

    mats = [skin, shell, fern, eye, lid_]
    for m_ in mats:
        o.data.materials.append(m_)
    F = clip.F
    kind = np.zeros(len(F), "i4")
    part = np.array(clip.parts)[clip.which]
    rock = np.r_[stone, np.zeros(n - m, bool)]
    kind[(part == "clay") & rock[F].all(1)] = 1
    kind[part == "horn"], kind[part == "eye"], kind[part == "lid"] = 2, 3, 4          # horn: what grows on the shell
    o.data.polygons.foreach_set("material_index", kind)
    return o
