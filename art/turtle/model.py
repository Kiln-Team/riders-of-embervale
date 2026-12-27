# SPDX-License-Identifier: MIT
"""The turtle's model for the game: how it is cut into pieces, how many triangles each gets, and its paint (the film's own). art/kit/model/build.py asks."""
import numpy as np

GROUPS = {"head": 4096, "shell": 4096, "skin": 4096, "fern": 1024}          # as baked
SIZES = {"head": 2048, "shell": 2048, "skin": 2048, "fern": 1024, "leather": 1024}          # in the package (ship.py); the leather is the saddle's (tack.py)
# level, share of the triangles of level 0, and shares of their own (0: left out)
LEVELS = [("lod0", 1, {}), ("lod1", .40, {"lid": .5, "eye": .4}), ("lod2", .15, {"lid": .2, "eye": .15, "fern": .22}), ("lod3", .040, {"lid": 0, "eye": 0, "fern": .06})]
STEM = 39                                                           # so many corners has a frond's stem (ferns.py); its leaves come after it


def ease(x, a, b):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def pieces_of(F, n):
    """Which connected piece each corner is on."""
    lab = np.arange(n)
    while True:
        m = lab[F].min(1)
        new = lab.copy()
        np.minimum.at(new, F.ravel(), np.repeat(m, 3))
        new = new[new]
        if (new == lab).all():
            return lab
        lab = new


def under_saddle(q):
    """The ferns where the saddle lies and where the rider's legs hang (tack.py): whole fronds, so that no leaf is left in the air."""
    P, F = q["horn.P"].astype(float), q["horn.F"]
    lab = pieces_of(F, len(P))
    first, inv, many = np.unique(lab, return_inverse=True, return_counts=True)
    plant, k, leaves = np.zeros(len(first), int), -1, False                                     # the pieces stand in the order they grew: a stem, then its leaves
    for i, m in enumerate(many):
        if m == STEM or not leaves or m != 5:
            k, leaves = k + 1, m == STEM
        plant[i] = k
    of = plant[inv]
    x, y, z = np.abs(P[:, 0]), P[:, 1], P[:, 2]
    in_ = (x < .50) & (z > .02) & (z < 1.30) | (x < .92) & (z > .30) & (z < 1.25)
    share = np.bincount(of, in_, k + 1) / np.maximum(np.bincount(of, minlength=k + 1), 1)
    return (share > .10)[of[F[:, 0]]]


def pieces(q):
    names, head = [str(n) for n in q["names"]], q["head"].astype(float)
    J = lambda n: head[names.index(n)]
    F, plate, hx = q["clay.F"], q["clay.plate"], q["clay.hx"]
    lab = pieces_of(F, len(plate))[F[:, 0]]
    k, n = np.unique(lab, return_counts=True)
    big = k[np.argsort(-n)[:3]]                                                                  # hull, shell, head; the crumbs inside the neck stay behind
    kind = {("shell" if plate[c] >= 0 else "head" if hx[c] < 8 else "hull"): lab == c for c in big}

    def shell(c, at):
        """Every plate by itself, cut in the seams between them; the inside is one more."""
        return np.where(at("N")[:, 1] < -.30, 100, np.round(at("plate")).astype(int))

    def neck_and_head(c, at):
        """Above, below, the two sides, on the head and on the neck; the beak, and each horn."""
        N = at("N")
        way = np.where(N[:, 1] < -.45, 1, np.where(N[:, 1] > .50, 0, np.where(c[:, 0] > 0, 2, 3)))
        out = way + 4 * (at("hz") < -.12)
        return np.where(at("horn") > .55, 12, np.where(at("beak") > .5, 8 + way, out))

    def hull(c, at):
        up, leg = at("N")[:, 1], at("leg") > .5
        s, fore = c[:, 0] > 0, c[:, 2] > 0
        out = np.where(up < -.35, 30 + 2 * s + fore, np.where(up > .45, 2, 3 + 2 * s + fore))        # belly, what lies in the shell, and the sides; belly and sides in quarters
        out = np.where(c[:, 2] < -1.50, 8, out)                                                  # the tail, cut open below
        for i, (row, S) in enumerate((r, S) for r in (True, False) for S in "LR"):
            low, foot = (J(f"{x}_{S}") for x in (("forearm", "forefoot") if row else ("lower_leg", "hind_foot")))
            t = np.clip((low[1] - c[:, 1]) / (low[1] - foot[1]), 0, 1)
            m = leg & (s == (S == "L")) & (fore == row)
            half = c[:, 2] > low[2] + (foot[2] - low[2]) * t - .04 * (c[:, 1] < .25)
            sole = (up < -.55) & (c[:, 1] < .16)
            out = np.where(m, 10 + 3 * i + np.where(sole, 2, half), out)
        return out

    def below(c, at):
        return np.where((c[:, 2] < -1.45) & (at("N")[:, 1] < -.45), np.sign(c[:, 0]), 0).astype(int)
    every = lambda p: np.ones(len(q[p + ".F"]), bool)
    return {"head": dict(part="clay", faces=kind["head"], n=17000, how="tube", group="head", density=lambda c: 1 + .5 * ease(c[:, 2], 1.5, 1.9), region=neck_and_head),
            "shell": dict(part="clay", faces=kind["shell"], n=28500, cull=True, how="tube", group="shell", density=1.0, region=shell, less={100: .3}, cage=.014),
            "hull": dict(part="clay", faces=kind["hull"], n=22000, cull=True, how="tube", group="skin", density=1.0, region=hull, less={2: .35}, side=below),
            "lid": dict(part="lid", faces=every("lid"), n=2000, how="smart", group="head", density=1.6, cage=.002, far=.008),
            "eye": dict(part="eye", faces=every("eye"), n=1000, how="smart", group="head", density=2.4, cage=.002, far=.008),
            "fern": dict(part="horn", faces=(on := ~under_saddle(q)), n=16000, how="given", uv=leaf(q, on), group="fern")}


def leaf(q, on):
    """Every leaf lies on the same picture: across, how withered it is; upward, from the root to the tip. A picture of their own for five thousand leaves would leave each of them a few pixels."""
    F = q["horn.F"]
    lab, n = pieces_of(F, len(q["horn.P"])), np.arange(len(q["horn.P"]))
    first = np.unique(lab, return_index=True)[1][np.unique(lab, return_inverse=True)[1]]
    many = np.bincount(lab, minlength=len(n))[lab]
    k = n - first
    side = np.where(many == 5, np.array([0, 1, 0, -1, 0])[np.minimum(k, 4)], np.array([-.5, .5, 0])[k % 3])
    tone = q["horn.tone"].astype(float)
    u = np.where(tone > 1.5, .91, .04 + .76 * tone) + .018 * side + .012 * np.sin(first * 2.399)
    return np.stack([u, .03 + .94 * np.clip(q["horn.long"].astype(float), 0, 1)], 1)[F][on]


def leaves(n):
    """The picture the leaves share: the film's colours for them (beasts_turtle.py, turtle.fern), with a rib and fine veins."""
    v, u = np.meshgrid((np.arange(n) + .5) / n, (np.arange(n) + .5) / n, indexing="ij")
    tone, long = np.where(u > .85, 2., np.clip((u - .04) / .76, 0, 1)), np.clip((v - .03) / .94, 0, 1)
    mix = lambda a, b, k: np.asarray(a, float) + (np.asarray(b, float) - a) * k[..., None]
    c = mix((.022, .038, .013), (.085, .118, .038), long)
    c = c + (mix((.058, .060, .020), (.165, .150, .048), long) - c) * ease(tone, .02, .45)[..., None]
    c = c + (mix((.085, .050, .022), (.235, .135, .052), long) - c) * ease(tone, .50, .85)[..., None]
    c = c + (mix((.070, .036, .018), (.260, .125, .045), long) - c) * ease(tone, 1.2, 1.8)[..., None]
    r = np.random.default_rng(4)

    def soft(a, b):
        g = r.random((a + 1, b + 1))
        y, x = v * a, u * b
        i, j = y.astype(int), x.astype(int)
        s, t = y - i, x - j
        s, t = s * s * (3 - 2 * s), t * t * (3 - 2 * t)
        return (g[i, j] * (1 - s) + g[i + 1, j] * s) * (1 - t) + (g[i, j + 1] * (1 - s) + g[i + 1, j + 1] * s) * t
    cloud, vein = soft(24, 90), soft(200, 40)
    c = c * (.70 + .55 * cloud + .25 * vein)[..., None]
    one = np.ones((n, n, 1))
    bump = np.gradient(.5 * vein + .5 * cloud, axis=0) * n * .010
    N = np.stack([0 * bump, -bump, 1 + 0 * bump], -1)
    N = N / np.linalg.norm(N, axis=-1, keepdims=True) * .5 + .5
    return {"colour": np.concatenate([c, one], -1), "normal": np.concatenate([N, one], -1), "rough": np.concatenate([np.repeat(.62 * one, 3, -1), one], -1), "ao": np.concatenate([np.repeat((.45 + .55 * long)[..., None], 3, -1), one], -1)}


DRAWN = {"fern": leaves}


def paint(o, clip, path):
    import beasts_turtle
    beasts_turtle.turtle(o, clip, path)
