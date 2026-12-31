# SPDX-License-Identifier: MIT
"""What the gryphon is painted with: where which colour is, and the hair, the small feathers and the scales the pictures are made of. All by our own hand; game.py asks it for every texel.

Every place is told in the space the animal is drawn in (shape.py), left side; the right one is alike.
A coat is a table of colours (COATS). What a feather looks like stands in the pictures (grey), its colour comes from the corners of the model, so that breast, shoulder and wing can run into each other without a line."""
import numpy as np
from scipy.spatial import cKDTree

import plumage
import shape
from shape import EYE, LEG_F, TAIL, TALONS, toe_points

unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)  # noqa: E731


def lin(h):
    c = np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c < .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)


def ramp(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


# ------------------------------------------------------------------------------------------------------------------- the coats
# plume: (place, colour of its edges, how much darker its middle is 0..1); lion: (place, colour); wing: colours by row; legs and beak
COATS = {
    "gold": dict(
        plume=[((.13, 2.60, 1.30), "#9a6636", .5), ((.17, 2.70, 1.20), "#7f4f29", .5), ((.21, 2.83, 1.07), "#432817", .5), ((0, 2.500, 1.550), "#e3bd84", .1), ((.055, 2.485, 1.555), "#d8ac70", .1), ((.080, 2.450, 1.545), "#8a5f38", .1), ((.110, 2.488, 1.505), "#7a5130", .1), ((.120, 2.522, 1.450), "#cf9f62", .2), ((.150, 2.515, 1.360), "#b98449", .4), ((.150, 2.470, 1.390), "#7c5230", .2), ((.158, 2.460, 1.310), "#a2703f", .4), ((.110, 2.405, 1.470), "#c7a67c", .1), ((.130, 2.375, 1.400), "#dcc7a2", .1), ((.080, 2.325, 1.530), "#e6d6b6", 0), ((0, 2.285, 1.520), "#efe2c6", 0),
               ((0, 2.23, 1.42), "#fbf4e3", 0), ((0, 2.10, 1.42), "#fdf7e8", 0), ((0, 1.90, 1.42), "#fdf6e6", 0), ((0, 1.55, 1.34), "#fbf1dc", 0), ((.17, 1.62, 1.26), "#f8ecd2", .05), ((.10, 1.25, 1.24), "#efdcb4", .15), ((0, 1.06, 1.08), "#b98c58", .7),
               ((.10, .95, .80), "#a8773f", .7), ((.17, 2.28, 1.24), "#f0e0c0", .10), ((.21, 2.08, 1.20), "#f6e9cd", .05), ((.23, 2.06, 1.00), "#b27b42", .85), ((.25, 1.85, 1.12), "#d9bd8c", .35), ((.29, 1.72, .98), "#ad763f", .9),
               ((0, 2.44, 1.10), "#a86f38", .9), ((.12, 2.40, 1.12), "#b27c44", .8), ((0, 2.56, 1.32), "#bb874f", .6), ((.07, 2.55, 1.42), "#cfa164", .35), ((0, 2.53, 1.47), "#d9af74", .2), ((0, 2.20, .96), "#a06632", 1), ((0, 1.98, .80), "#9b6230", 1), ((.18, 1.90, .78), "#a46b36", 1),
               ((.34, 1.58, .72), "#a56b36", 1), ((.40, 1.32, .86), "#a8713c", .95), ((.33, 1.40, 1.06), "#b58148", .8), ((.38, 1.14, .74), "#d3b587", .35), ((.42, 1.02, .58), "#eedfc0", .08), ((.36, .82, .60), "#f1e5ca", 0), ((.30, 1.05, .95), "#bf9560", .5),
               ((0, 1.76, .40), "#8f5a2c", 1), ((.20, 1.70, .20), "#955e2e", 1), ((.39, 1.36, .40), "#9c6533", .95), ((.30, 1.02, .36), "#b98852", .6), ((0, .90, .62), "#c7a171", .4), ((.36, 1.30, .18), "#b27b44", .6), ((.14, 1.70, -.10), "#8f5a2d", 1), ((.30, 1.60, -.30), "#99632f", .95)],
        ear=dict(out="#9a6838", edge="#4a3324", inside="#b57f4a"),
        lion=[((0, 1.72, -.40), "#9c6a37"), ((0, 1.74, -1.00), "#a47340"), ((.30, 1.42, -.40), "#b57d43"), ((.32, 1.45, -.98), "#b0763c"), ((.32, 1.12, -.68), "#c08c50"), ((.26, 1.06, -.40), "#d2a870"), ((0, 1.00, -.20), "#e4cb9c"), ((0, 1.03, -.62), "#e8d2a6"), ((.09, 1.10, -.85), "#e6cfa2"),
              ((.32, .90, -.75), "#bf8b50"), ((.30, .62, -1.10), "#c2925a"), ((.26, .32, -1.23), "#d2ae7a"), ((.26, .12, -1.02), "#e4cfa3"), ((.26, .07, -.86), "#ecdcb8"), ((0, 1.42, -1.36), "#a97039"), ((.22, 1.02, -1.24), "#cfa66c"), ((.37, 1.25, .10), "#a9733c"), ((0, .93, .30), "#d5b383")],
        tail=[(0, "#a87743"), (.12, "#b98a55"), (.55, "#b88850"), (.74, "#9a6b40"), (.86, "#5e3e28"), (1, "#3a261a")], tuft=("#5b3a25", "#2a1b13"),
        scales=dict(top="#e6b154", mid="#c98d34", gap="#a06c2c", dirt="#8a5f2c"), cere=("#e5b043", "#dda53c"), beak=("#e3ae42", "#66707e", "#23262d"), claw=("#4b4742", "#16161a"), iris=("#e8941c", "#7d3b0c"), sclera="#2b1a10", fringe="#d3a348", lid="#5e3d25", rim="#2a1b12", nostril="#3a2415", mouth="#8d3f3a",
        feather=dict(base="#5c4433", vane="#4d3a2d", tip="#30241d", edge="#a87c52", down="#ad957b", shaft="#a58a66", shaft_tip="#42332a", mark="#7a5d45"),
        wing=dict(top=["#965321", "#b8692a", "#c9843a"], mid="#a5642c", band="#f0e2c2", great="#6d4a30", great_out="#4c3628", under=["#b97f42", "#a06b38", "#6d4c33"], scapular="#8c572b", arm="#a06a36", thumb="#4a3426")),
}


COATS["gold"] |= dict(cloth=("#a32a26", "#6d1517", "#d3a348", "#3d1012"), leather=("#5f3520", "#8d5733", "#c8a878"))
# the storm's: slate and black over a white, scaled breast, a pale head, a black panther behind, whose rosettes show in the light
STORM = dict(
    zip((q[0] for q in COATS["gold"]["plume"]), (
        ("#8d969f", .35), ("#373f4b", .45), ("#141921", .35), ("#d3d9dd", .05), ("#c3cacf", .05), ("#4b545f", .1), ("#38404a", .1), ("#aeb6bd", .2), ("#98a1aa", .35), ("#3b424d", .2), ("#89929b", .35), ("#c5ccd1", .1), ("#d3d9dc", .05), ("#e3e7e8", 0), ("#edf0f0", 0),
        ("#e6eaeb", 0), ("#8f99a4", .3), ("#2d3541", .5), ("#e6eaec", 0), ("#d9dfe2", .05), ("#e4e8ea", 0), ("#b9c0c6", .3),
        ("#596370", .5), ("#c9d0d5", .10), ("#596571", .4), ("#333d49", .75), ("#2d3642", .65), ("#3c4754", .8),
        ("#5d6875", .65), ("#747d89", .55), ("#a2abb3", .4), ("#b7bfc5", .25), ("#c8cfd4", .1), ("#323b48", .85), ("#2a343f", .85), ("#303946", .85),
        ("#374251", .85), ("#3e4a58", .85), ("#4b5867", .7), ("#929ca6", .35), ("#d5dbde", .08), ("#e1e5e7", 0), ("#c2c9cf", .3),
        ("#29313d", .85), ("#2e3743", .85), ("#374251", .85), ("#596571", .5), ("#99a2ab", .3), ("#3c4756", .7), ("#27303b", .85), ("#2e3844", .85))))
assert len(STORM) == len(COATS["gold"]["plume"])
COATS["storm"] = COATS["gold"] | dict(
    plume=[(at, *v) for at, v in STORM.items()], scallop=("#39424e", .80), gape="#59616b", inner="#8b95a0",
    ear=dict(out="#59626e", edge="#1c2027", inside="#a5adb5"),
    lion=[(q[0], c) for q, c in zip(COATS["gold"]["lion"], ("#1d232c", "#1f2630", "#455062", "#414b5c", "#586478", "#76818e", "#a3abb4", "#a9b1b9", "#99a2ab", "#4a5567", "#3f495a", "#4a5564", "#7a848f", "#a4acb4", "#1d232c", "#5c6776", "#3a4453", "#8f98a2"))],
    rosette=("#0c0e12", "#6b7890"), tail=[(0, "#252c37"), (.12, "#2b333f"), (.55, "#28303b"), (.74, "#20262f"), (.86, "#181e25"), (1, "#12171e")], tuft=("#1d2127", "#c9d1d7"),
    scales=dict(top="#c4a457", mid="#9a7c38", gap="#5c4a26", dirt="#4a4130"), cere=("#939ca4", "#7c858e"), beak=("#7d868f", "#444b55", "#16181c"), claw=("#30333a", "#0d0e11"), iris=("#d6e8ee", "#5a93ad"), sclera="#15181c", fringe="#cdd5da", lid="#414954", rim="#121418", nostril="#1f2329", mouth="#8d4a4c",
    feather=dict(base="#3b434f", vane="#333b47", tip="#1b1f26", edge="#8996a3", down="#98a1a9", shaft="#97a1ab", shaft_tip="#20242b", mark="#6f7b88", bar="#8c98a5"),
    wing=dict(top=["#293340", "#394553", "#566475"], mid="#364250", band="#d3dbe0", great="#2c3642", great_out="#202731", under=["#a3adb7", "#88939f", "#4b5663"], scapular="#2d3744", arm="#3a4653", thumb="#1d232c"),
    cloth=("#1d4c63", "#0f2a3a", "#c3cbd0", "#0b1a24"), leather=("#2d2b2e", "#5b5a60", "#b9c2c8"), metal="#c3cad0")


def field(X, table, near=.16, n=None):
    """Colours (or anything else) that stand at some places, spread over all others."""
    at = np.array([q[0] for q in table], float)
    val = np.array([[*lin(q[1]), *q[2:]] for q in table], float)
    out = np.empty((len(X), val.shape[1]))
    for i in range(0, len(X), 200000):
        out[i:i + 200000] = plumage.mixed(X[i:i + 200000], at, val, near)
    return out


def stern(X):
    """1 on the dark line that runs from under the brow past the eye to the bill, 0 beside it."""
    X, far = np.c_[np.abs(X[:, 0]), X[:, 1:]], np.full(len(X), 9.)
    P = np.array([(.176, 2.484, 1.405), (.158, 2.468, 1.500), (.118, 2.451, 1.542), (.088, 2.444, 1.566), (.066, 2.440, 1.590)])
    for a, b in zip(P, P[1:]):
        t = np.clip(((X - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1)
        far = np.minimum(far, np.linalg.norm(X - a - t[:, None] * (b - a), axis=1))
    return 1 - ramp(far, .008, .022)


def noise(X, step, seed=0):
    """Smooth random values -1..1 in space."""
    r = np.random.default_rng(seed).random((32, 32, 32))
    q = X / step + 700.5
    i = np.floor(q).astype(int)
    f = q - i
    f = f * f * (3 - 2 * f)
    v = 0
    for a in (0, 1):
        for b in (0, 1):
            for c in (0, 1):
                w = (f[:, 0] if a else 1 - f[:, 0]) * (f[:, 1] if b else 1 - f[:, 1]) * (f[:, 2] if c else 1 - f[:, 2])
                v = v + w * r[(i[:, 0] + a) & 31, (i[:, 1] + b) & 31, (i[:, 2] + c) & 31]
    return 2 * v - 1


# ------------------------------------------------------------------------------------------------------------------- the parts of the body
GROUPS = (("forearm", "forefoot", "f_toe", "talon"), ("f_toe", "talon"), ("thigh", "lower_leg", "hind_foot", "r_toe"), ("r_toe",), ("tail_",), ("head", "jaw", "ear", "crest", "neck_004", "lid", "eye"))


def shares(J, w, names):
    """How much of a corner belongs to front leg, front toes, hind leg, hind toes, tail, head."""
    return np.stack([(np.isin(J, [i for i, n in enumerate(names) if n.startswith(k)]) * w).sum(1) for k in GROUPS], 1)


class Regions:
    """For places of the skin: which of them carry fur, scales, small feathers, bare skin. D: the place as drawn; S: shares()."""

    def __init__(self, D, S):
        self.D, self.S = D, S
        self.fore, self.toe, self.hind, self.paw, self.tailed, self.head = S.T
        x, y, z = abs(D[:, 0]), D[:, 1], D[:, 2]
        low = .655 + .030 * noise(D, .035, 3)
        self.scale = ramp(self.fore, .35, .6) * ramp(low - y, -.03, .03) * (z > 0)
        self.cere, self.gape, self.lids = self.bare(D)
        self.lion = ramp(plumage.seam(y) + .10 - z, -.05, .05) * (1 - self.scale)
        self.front = np.clip(self.scale + self.head * (y > 2.15), 0, 1)                             # what has the finer picture

    @staticmethod
    def scales():
        return Scales()

    def at(self, D, S):
        return Regions(D, S)

    def skins(self, C, plates, D, c, n, r, M, far, hollow):
        """What isn't covered by hair or feathers, over colour c, direction n, roughness r of the hairs. far: metres to the nearest hair."""
        m = np.flatnonzero(self.scale > .01)
        c, n, r = c.copy(), n.copy(), r.copy()
        bare = ramp(far, .004, .009)[:, None]                                                         # nothing grows near: skin in the shade
        c = c * (1 - bare) + field(D, C["plume"], .16)[:, :3] * .55 * bare
        n = unit(n * (1 - bare) + M * bare)
        if len(m):
            col, dirs, rough = self.scaled(C["scales"], plates, D[m], self.toe[m], M[m], hollow[m])
            k = self.scale[m][:, None]
            c[m], n[m], r[m] = c[m] * (1 - k) + col * k, unit(n[m] * (1 - k) + dirs * k), r[m] * (1 - k[:, 0]) + rough * k[:, 0]
        # the yellow skin over the beak, the corner of the mouth, the lids
        spots = .5 + .5 * noise(D, .0035, 41)
        for share, col, rough in ((self.cere, lin(C["cere"][0]) * (1 - .14 * spots)[:, None], .50), (self.gape, np.broadcast_to(lin(C.get("gape", "#8a5f30")), c.shape), .6), (self.lids, lin(C["lid"]) * (.8 + .5 * spots)[:, None], .55), (self.nostril, np.broadcast_to(lin(C["nostril"]), c.shape), .6)):
            k = share[:, None]
            c, r = c * (1 - k) + col * k, r * (1 - share) + rough * share
            n = unit(n * (1 - k) + M * k)
        return c, n, r

    @staticmethod
    def scaled(C, plates, D, toe, M, hollow):
        e = .0006
        up = np.where(abs(M[:, 1:2]) < .9, np.array([[0, 1., 0]]), np.array([[1., 0, 0]]))
        T = unit(np.cross(up, M))
        B = np.cross(M, T)
        h, own, round_ = plates.ask(D, toe)
        hx, hy = plates.ask(D + T * e, toe)[0], plates.ask(D + B * e, toe)[0]
        deep = .0015 * (1 - .25 * toe)
        n = unit(M - T * ((hx - h) / e * deep)[:, None].clip(-1.5, 1.5) - B * ((hy - h) / e * deep)[:, None].clip(-1.5, 1.5))
        low, mid, top, dirt = (lin(C[k]) for k in ("gap", "mid", "top", "dirt"))
        t = np.clip(h, 0, 1)[:, None]
        c = low * (1 - ramp(t, .05, .45)) + mid * ramp(t, .05, .45)
        c = c + (top - c) * ramp(t, .55, 1.0) * (.65 + .35 * own[:, 1:2])
        c = c * (.90 + .16 * own[:, :1])
        behind = ramp(round_, 1.5, 2.8)[:, None]
        c = c * (1 - .42 * behind) * (1 - .50 * np.clip(hollow, 0, 1) ** .8)[:, None]                         # the folds at the knuckles are dark
        low_ = (ramp(.10 - D[:, 1], 0, .10) * .35 + .30 * ramp(noise(D, .05, 44), .1, .9))[:, None]
        c = c * (1 - low_) + dirt * low_ * (.4 + .6 * t)
        return c, n, np.clip(.60 - .10 * h + .06 * own[:, 2], .3, .9)

    def bare(self, D):
        cere, gape, lids, nostril = plumage.bald(D)
        self.nostril = ramp(nostril, -.0012, .0012)
        rag = .004 * noise(D, .009, 5)
        return ramp(cere + rag, -.003, .003), ramp(gape + .5 * rag, -.0025, .0025), ramp(lids, -.003, .004)


# ------------------------------------------------------------------------------------------------------------------- hair
LION_WAYS = [((0, 1.72, -.40), (0, 0, -1)), ((0, 1.70, -1.05), (0, -.12, -1)), ((.30, 1.42, -.30), (0, -.28, -1)), ((.32, 1.48, -.95), (0, -.70, -.70)), ((.34, 1.12, -.95), (0, -1, -.30)), ((.30, 1.08, -.62), (0, -1, -.15)), ((.26, 1.06, -.36), (0, -.35, -1)), ((0, .98, -.30), (0, -.1, -1)),
             ((.32, .80, -.82), (0, -.85, -.55)), ((.28, .56, -1.20), (0, -1, .05)), ((.26, .32, -1.22), (0, -1, .12)), ((.26, .13, -1.05), (0, -.45, 1)), ((.26, .08, -.86), (0, -.25, 1)), ((.09, 1.10, -.85), (0, -1, -.35)), ((.22, 1.02, -1.22), (0, -1, -.12)), ((.36, 1.30, .15), (0, -.35, -1)),
             ((0, .92, .25), (0, 0, -1))]
#          place, length, how far it stands off
LION_LONG = [((0, 1.72, -.40), .020, .22), ((0, 1.70, -1.05), .018, .20), ((.30, 1.42, -.40), .019, .20), ((.32, 1.45, -.98), .018, .18), ((.30, 1.05, -.62), .022, .25), ((.26, 1.05, -.40), .034, .30), ((0, .98, -.30), .048, .34), ((0, 1.03, -.70), .044, .32), ((.09, 1.10, -.85), .024, .25),
             ((.30, .85, -.80), .015, .18), ((.22, 1.02, -1.26), .050, .32), ((.24, 1.28, -1.36), .046, .30), ((.28, .56, -1.14), .012, .18), ((.27, .50, -1.32), .038, .30), ((0, 1.47, -1.37), .040, .30), ((.09, 1.40, -1.40), .036, .28), ((.26, .30, -1.22), .012, .18), ((.26, .10, -.95), .012, .22), ((.26, .05, -.82), .010, .22), ((.36, 1.30, .15), .022, .26), ((0, .92, .25), .030, .3)]
TAILS = np.array([shape.rig(True).at(n) for n in TAIL] + [shape.rig(True).tip[shape.rig(True).i(TAIL[-1])]])


def on_tail(X):
    """-> how far along the tail (0..1), which way it runs there."""
    a, b = TAILS[:-1], TAILS[1:]
    L = np.linalg.norm(b - a, axis=1)
    s0 = np.r_[0, np.cumsum(L)]
    t = np.clip(((X[:, None] - a) * (b - a)).sum(2) / L ** 2, 0, 1)
    d = np.linalg.norm(X[:, None] - a - t[..., None] * (b - a), axis=2)
    k = d.argmin(1)
    i = np.arange(len(X))
    return (s0[k] + t[i, k] * L[k]) / s0[-1], ((b - a) / L[:, None])[k]


def sampled(P, F, N, D, much, n, rng):
    """n places on the skin, as thick as `much` says a corner: place, normal, place as drawn, the three corners and their shares."""
    a = np.linalg.norm(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), axis=1) * much[F].mean(1)
    f = F[rng.choice(len(F), n, p=a / a.sum())]
    b = rng.random((n, 2))
    b = np.where(b.sum(1, keepdims=True) > 1, 1 - b, b)
    b = np.c_[1 - b.sum(1), b][..., None]
    return (P[f] * b).sum(1), unit((N[f] * b).sum(1)), (D[f] * b).sum(1), f, b


def rosettes(C, c, d, leg, off):
    """A black panther's: broken rings, darker than the coat, their middle a little lighter; small full spots down the legs."""
    rng = np.random.default_rng(31)
    q = np.unique(np.round(np.c_[np.abs(d[:, 0]), d[:, 1:]] / .012).astype(int), axis=0) * .012
    q = q[rng.permutation(len(q))]
    small = ramp(1.00 - q[:, 1], -.05, .25) * (q[:, 2] < -.35)
    keep, t = np.ones(len(q), bool), cKDTree(q)
    for i in range(len(q)):                                                                              # one here, none too near it
        if keep[i]:
            near = np.array(t.query_ball_point(q[i], .098 - .052 * small[i]))
            keep[near[near > i]] = False
    q, small = q[keep], small[keep]
    X = np.c_[np.abs(d[:, 0]), d[:, 1:]] + .010 * np.stack([noise(d, .035, 51 + i) for i in range(3)], 1)
    far, j = cKDTree(q).query(X, workers=8)
    size = (.034 - .019 * small[j]) * (.85 + .3 * rng.random(len(q)))[j]
    ring = 1 - ramp(np.abs(far - size) / (.0115 - .004 * small[j]), .5, 1.)
    ring = ring * ramp(noise(X, .028, 61), -.55, -.15)                                                   # broken here and there
    full = 1 - ramp(far / size, .75, 1.05)
    dark = np.where(small[j] > .5, full, ring) * (1 - .85 * ramp(off, .3, .8))
    inside = np.where(small[j] > .5, 0, 1 - ramp(far / size, .45, .85)) * (1 - ramp(off, .3, .8))
    c = c * (1 - .42 * inside[:, None]) + lin(C[1]) * .42 * inside[:, None]
    return c * (1 - .84 * dark[:, None]) + lin(C[0]) * .84 * dark[:, None]


HAUNCH, UNDER_HIP = (np.array([.30, 1.52, -.98]), np.array([.30, .26, .34])), (np.array([.26, 1.12, -.52]), np.array([.24, .30, .13]))          # where, and how far it reaches


def fur(C, P, F, N, D, R, n, rng, longer=1., stands=1.):
    """The lion's hair: -> dict(X [n, 5, 3], n, colour, wide, long)."""
    X, M, d, f, b = sampled(P, F, N, D, R.lion * (1 + 1.5 * R.paw + .6 * R.tailed), n, rng)
    side = np.sign(d[:, :1])
    pick = lambda a: (a[f] * b[..., 0]).sum(1)  # noqa: E731
    tail, hind, paw = pick(R.tailed), pick(R.hind), pick(R.paw)
    way = plumage.mixed(d, np.array([a for a, _ in LION_WAYS], float), unit(np.array([w for _, w in LION_WAYS], float)), .2)
    way[:, 0] *= side[:, 0]
    at, along = on_tail(d)
    k = ramp(tail, .25, .7)[:, None]
    way = unit(way) * (1 - k) + along * k
    # locks: the coat parts a little in broad soft waves, and hairs lean to the lead of their lock
    A = np.cross(M, unit(way))
    way = unit(way) + A * (.26 * noise(d, .055, 11) + .16 * noise(d, .018, 12) + rng.normal(0, .09, n))[:, None]
    way = unit(way - M * (way * M).sum(1, keepdims=True))
    q = plumage.mixed(d, np.array([a for a, *_ in LION_LONG], float), np.array([v for _, *v in LION_LONG], float), .14)
    long = 2.6 * (q[:, 0] * (1 - k[:, 0]) + k[:, 0] * (.015 + .03 * ramp(at, .72, .95)))
    loose = shape.flank(d)
    long = longer * long * rng.uniform(.7, 1.2, n) * (1 - .45 * loose)                                                    # short where a leg that reaches back draws the skin out
    lift = stands * q[:, 1] * rng.uniform(.6, 1.3, n)
    c = field(d, C["lion"], .2)
    t = np.stack([np.interp(at, [a for a, _ in C["tail"]], [lin(h)[i] for _, h in C["tail"]]) for i in range(3)], 1)
    c = c * (1 - k) + t * k
    inner = np.clip(-M[:, 0] * side[:, 0], 0, 1) * ramp(hind, .3, .7)                                                      # the inside of the legs is pale
    c = c * (1 - .45 * inner[:, None]) + lin(C.get("inner", "#e8d3a8")) * .45 * inner[:, None]
    if "rosette" in C:
        c = rosettes(C["rosette"], c, d, hind, np.maximum(tail, paw))
    lead_ = np.c_[(d * unit(way)).sum(1) * (.16 + .30 * loose), (d * A).sum(1), (d * M).sum(1) * .5]                                      # streaks that run with the coat
    body = (1 - ramp(tail, .25, .7)) * (1 - paw)
    top = ramp(np.linalg.norm((np.c_[np.abs(d[:, 0]), d[:, 1:]] - HAUNCH[0]) / HAUNCH[1], axis=1), 1., .25) * body                       # the warm light place on the haunch
    fold = ramp(np.linalg.norm((np.c_[np.abs(d[:, 0]), d[:, 1:]] - UNDER_HIP[0]) / UNDER_HIP[1], axis=1), 1., .2) * body                  # and the darker fold in front of the thigh
    c = c * (1 + np.array([.16, .13, .06]) * top[:, None]) * (1 - np.array([.20, .24, .28]) * fold[:, None])
    c = c * (1 + .13 * noise(d, .16, 21) + .10 * noise(d, .045, 22) + .36 * noise(lead_, .0080, 23) + .16 * noise(lead_, .020, 24) + rng.normal(0, .17, n))[:, None]
    dice = rng.random(n)
    c = c * np.where(dice < .16 * (1 - paw), .66, np.where(dice > .90, 1.22, 1.))[:, None]
    s = np.array([0, .25, .5, .75, 1.])
    line = X[:, None] + way[:, None] * (long[:, None] * s)[..., None] + M[:, None] * (lift * long)[:, None, None] * (s * (1.35 - .55 * s))[None, :, None]
    e, lead = cKDTree(line[:, 0][::9]).query(X, k=1, workers=8)
    pull = (line[::9][lead][:, 4] - line[:, 4]) * np.where(e < .014, .42, 0)[:, None]
    line = line + pull[:, None] * (s ** 1.6)[None, :, None]
    return dict(X=line, n=M, colour=np.clip(c, 0, 1), wide=rng.uniform(.0030, .0050, n), long=long, D=d)


def down(C, P, F, N, D, much, near, size, barbs, rng, dim=1., plain=1., soft=.16):
    """Small feathers that lie on the skin like tiles, each told as its shaft and its barbs, as strands. near: how far apart; size: (long, half wide)."""
    area = (np.linalg.norm(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), axis=1) / 2 * much[F].mean(1)).sum()
    X, M, d, f, b = sampled(P, F, N, D, much, min(int(4 * area / near ** 2) + 50, 120000), rng)
    keep = np.ones(len(X), bool)                                                                          # no two too close
    t = cKDTree(X)
    for i, j in t.query_pairs(near):
        if keep[i] and keep[j]:
            keep[j] = False
    X, M, d = X[keep], M[keep], d[keep]
    m = len(X)
    way = plumage.ways(d, M)
    A = np.cross(M, way)
    way = unit(way + A * rng.normal(0, .10, m)[:, None])
    A = np.cross(M, way)
    L, W = size[0] * rng.uniform(.85, 1.15, m), size[1] * rng.uniform(.9, 1.1, m)
    c = field(d, C["plume"], soft)
    c[:, :3] *= (1 - .62 * stern(d))[:, None]
    c, edged = c[:, :3] * dim * (1 + rng.normal(0, .08, m))[:, None], c[:, 3] * plain
    s = np.array([0, .25, .5, .75, 1.])
    S0 = np.linspace(.02, .90, barbs)
    out = []
    for sign in (1, -1, 0):
        k = barbs if sign else 1
        s0 = np.tile(S0 if sign else np.array([0.]), (m, 1))
        if sign:
            reach = plumage.outline(np.clip(s0 + .16, 0, 1), .45) * W[:, None]
            go = (reach / .72)[..., None] * s                                                              # barbs leave the shaft at a slant
            x, y = s0[..., None] * L[:, None, None] + go * .70, sign * go * .72
        else:
            x, y = np.broadcast_to(s, (m, 1, 5)) * L[:, None, None] * .97, np.zeros((m, 1, 5))
        h = .0012 + (x / L[:, None, None]) * .0070 * (size[0] / .03) ** .5 - np.abs(y) * .10 + (.0008 if not sign else 0)
        line = X[:, None, None] + way[:, None, None] * x[..., None] + A[:, None, None] * y[..., None] + M[:, None, None] * h[..., None]
        shade = 1 - edged[:, None] * .52 * (1 - ramp(np.abs(y[..., -1]) / W[:, None] + .55 * ramp(s0, .55, .95), .25, 1.0)) if sign else 1 - .45 * edged[:, None]
        col = c[:, None] * (shade * (1 + rng.normal(0, .05, (m, k))))[..., None]
        out.append(dict(X=line.reshape(-1, 5, 3), n=np.repeat(M, k, 0), colour=col.reshape(-1, 3), wide=np.full(m * k, L.mean() / barbs * 1.25 if sign else .0011), long=np.repeat(L, k), D=np.repeat(d, k, 0)))
    return {a: np.concatenate([q[a] for q in out]) for a in out[0]}


# ------------------------------------------------------------------------------------------------------------------- scales
class Scales:
    """Plates across the front of the shank and the top of the toes, small round ones elsewhere. A place is told by how far along the limb it is and how far round it: there the plates are cells round scattered middles."""

    def __init__(self):
        e, w, g = LEG_F[1], LEG_F[2], LEG_F[3]
        self.lines = [np.array([e, e * .5 + w * .5, w, g * .85 + w * .15, g])]
        for name, *_ in TALONS:
            p0, p1, p2, _ = toe_points(name)
            self.lines.append(np.array([g * .4 + p0 * .6, p0, p1, p2, p2 + unit(p2 - p1) * .06]))
        rng = np.random.default_rng(9)
        self.sets = []
        for i in range(len(self.lines)):
            ls = .0300 if i == 0 else .0120
            a, b = np.meshgrid(np.arange(-3, 60), np.arange(-22, 23), indexing="ij")
            P = np.stack([a * ls * .87, (b + .5 * (a % 2)) * ls], -1).reshape(-1, 2) + rng.normal(0, .15 * ls, (a.size, 2))
            at = np.arange(-2, 60) * .0270 + rng.normal(0, .0030, 62)                                             # the broad plates across a toe: where each lies along it
            self.sets.append((ls, P, cKDTree(P), rng.random((len(P), 3)), at, rng.random((62, 3))))

    def place(self, D, toe):
        X = np.c_[abs(D[:, 0]), D[:, 1:]]
        best, out = np.full(len(X), 9.), np.zeros((len(X), 5))
        for i, L in enumerate(self.lines):
            seg = np.linalg.norm(np.diff(L, axis=0), axis=1)
            s0 = np.r_[0, np.cumsum(seg)]
            for k in range(len(seg)):
                a, d = L[k], (L[k + 1] - L[k]) / seg[k]
                t = (X - a) @ d
                t = np.clip(t, 0 if k else -.05, seg[k] if k + 1 < len(seg) else seg[k] + .05)
                v = X - a - t[:, None] * d
                r = np.linalg.norm(v, axis=1)
                far = r * (1. if i else 1.0) + (.06 * (1 - toe) if i else .06 * toe)
                m = far < best
                up = unit(np.array([0, .25, 1.]) if i == 0 else np.array([0, 1., 0.]))
                up = unit(up - d * (up @ d))
                w = np.arctan2(v @ np.cross(d, up), v @ up)
                best = np.where(m, far, best)
                out[m] = np.stack([np.full(len(X), i), s0[k] + t, w, r, np.zeros(len(X))], 1)[m]
        return out

    def ask(self, D, toe):
        """-> height of the plate 0..1, its own random numbers [n, 3], how broad it is."""
        q = self.place(D, toe)
        hi, own, rho = np.zeros(len(D)), np.zeros((len(D), 3)), np.zeros(len(D))
        for i, (ls, P, tree, rnd, at, mine) in enumerate(self.sets):
            m = np.flatnonzero(q[:, 0] == i)
            if not len(m):
                continue
            w, r = q[m, 2], np.full(len(m), .105 if i == 0 else .046)
            front = np.radians(62 if i == 0 else 66)
            k = .72 if i == 0 else .22                                                                    # in front the measure is stretched: plates
            y = np.sign(w) * r * (k * np.minimum(abs(w), front) + 1.15 * np.maximum(abs(w) - front, 0))
            Q = np.stack([q[m, 1], y], 1)
            d, j = tree.query(Q, k=3)
            gap = np.minimum((d[:, 1] ** 2 - d[:, 0] ** 2) / (2 * np.linalg.norm(P[j[:, 0]] - P[j[:, 1]], axis=1)), (d[:, 2] ** 2 - d[:, 0] ** 2) / (2 * np.linalg.norm(P[j[:, 0]] - P[j[:, 2]], axis=1)))
            hi[m] = ramp(gap, .0, .075 * ls) * (.62 + .38 * np.clip(1 - (d[:, 0] / (.62 * ls)) ** 2, 0, 1)) + .16 * np.clip((P[j[:, 0], 0] - Q[:, 0]) / ls, -1, 1)
            own[m], rho[m] = rnd[j[:, 0]], abs(w)
            if i:                                                                                         # on top of a toe one plate reaches across, the lower edge of each a little over the next
                on = abs(w) < front
                s = Q[on, 0]
                a = np.clip(np.searchsorted((at[1:] + at[:-1]) / 2, s), 1, len(at) - 2)
                lo, hi_ = (at[a - 1] + at[a]) / 2, (at[a] + at[a + 1]) / 2
                gap = np.minimum(np.minimum(s - lo, hi_ - s), (front - abs(w[on])) * r[on])
                hi[m[on]] = ramp(gap, 0, .0036) * (.55 + .45 * np.sin(np.pi * np.clip((s - lo) / (hi_ - lo), 0, 1)) ** .7)
                own[m[on]] = mine[a]
        return hi, own, rho
