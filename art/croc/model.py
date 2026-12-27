# SPDX-License-Identifier: MIT
"""The crocodile's model for the game: how it is cut into pieces, how many triangles each gets, and its paint (the film's own, with scales on the legs down to the toes). art/kit/model/build.py asks."""
import numpy as np

GROUPS = {"head": 4096, "hide": 4096, "wood": 2048}          # as baked
SIZES = {"head": 2048, "hide": 2048, "wood": 1024, "leather": 1024}          # in the package (ship.py); the leather is the saddle's (tack.py)
# level, share of the triangles of level 0, and shares of their own (0: left out)
LEVELS = [("lod0", 1, {}), ("lod1", .38, {"lid": .5, "rim": .3, "eye": .4, "wood": .30}), ("lod2", .13, {"lid": .2, "rim": 0, "eye": .15, "wood": .10, "teeth": .10}), ("lod3", .035, {"lid": 0, "rim": 0, "eye": 0, "teeth": 0, "claws": .05, "wood": .02})]
HEAD, TAIL = 1.58, -1.55                                            # where the skin is cut across: behind the jaws, behind the hips
LEGS = ("shoulder", "upper_arm", "forearm", "forefoot", "f_toe", "pelvis_hip", "thigh", "lower_leg", "hind_foot", "r_toe")


def ease(x, a, b):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def pieces_of(F, n):
    """Which connected piece each corner is on, 0 the largest."""
    lab = np.arange(n)
    while True:
        m = lab[F].min(1)
        new = lab.copy()
        np.minimum.at(new, F.ravel(), np.repeat(m, 3))
        new = new[new]
        if (new == lab).all():
            break
        lab = new
    k, inv, many = np.unique(lab, return_inverse=True, return_counts=True)
    rank = np.empty(len(k), int)
    rank[np.argsort(-many)] = np.arange(len(k))
    return rank[inv]


def under_saddle(q):
    """The stumps and the moss where the saddle lies (tack.py: from behind the shoulders to the rolled blanket): whole ones, so that none is cut."""
    P, F = q["snag.P"].astype(float), q["snag.F"]
    of = pieces_of(F, len(P))
    n = of.max() + 1
    many = np.bincount(of, minlength=n)
    in_ = np.bincount(of, (P[:, 2] > -.10) & (P[:, 2] < 1.0) & (np.abs(P[:, 0]) < .60) & (P[:, 1] > .86), n)
    return (in_ / many > .12)[of[F[:, 0]]]


def pieces(q):
    P, F = q["clay.P"].astype(float), q["clay.F"]
    names = [str(n) for n in q["names"]]
    head = q["head"].astype(float)
    of = pieces_of(F, len(P))[F[:, 0]]
    out = {"body": dict(part="clay", faces=of == 0, n=43000, how="tube", group="hide", density=lambda c: 1 + .35 * ease(c[:, 2], .3, 1.4),
                        region=lambda c, at: np.where(c[:, 2] > HEAD, 0, np.where(c[:, 2] > TAIL, 1, 2)), side=lambda c, at: np.where(np.abs(at("a")) > 4.2, np.sign(c[:, 0]), 0).astype(int))}
    for i in range(1, of.max() + 1):
        c = P[F[of == i]].mean((0, 1))
        s, row = "L" if c[0] > 0 else "R", "fore" if c[2] > 0 else "hind"
        up, low, foot = (head[names.index(f"{n}_{s}")] for n in (("upper_arm", "forearm", "forefoot") if row == "fore" else ("thigh", "lower_leg", "hind_foot")))

        def cut(c, at, foot=foot, low=low, up=up):
            """The front of a leg and its back, the foot's top and its sole with the heel, and the end that is in the trunk: five leaves that lie flat."""
            z = low[2] + (foot[2] - low[2]) * np.clip((low[1] - c[:, 1]) / (low[1] - foot[1]), 0, 1)
            leg = (c[:, 2] > z).astype(int)
            top = (c[:, 1] > np.interp(c[:, 2], [foot[2] - .07, foot[2] - .01, foot[2] + .06, foot[2] + .30], [.50, .16, .085, .045])).astype(int)
            return np.where(np.abs(c[:, 0]) < abs(up[0]) + .02, 4, np.where(c[:, 1] < foot[1] + .03, 2 + top, leg))
        out[f"{row}_{s}"] = dict(part="clay", faces=of == i, n=2700, how="halves", group="hide", density=1.0, region=cut)
    tooth = q["claw.tooth"][q["claw.F"]].mean(1) > .5
    every = lambda p: np.ones(len(q[p + ".F"]), bool)
    out |= {"teeth": dict(part="claw", faces=tooth, n=3000, how="smart", group="head", density=.9, cage=.004, far=.02), "claws": dict(part="claw", faces=~tooth, n=1300, how="smart", group="hide", density=1.0, cage=.004, far=.02),
            "lid": dict(part="lid", faces=every("lid"), n=3600, how="smart", group="head", density=1.6, cage=.002, far=.008), "rim": dict(part="rim", faces=every("rim"), n=900, how="smart", group="head", density=1.6, cage=.0015, far=.006),
            "eye": dict(part="eye", faces=every("eye"), n=1000, how="smart", group="head", density=2.6, cage=.002, far=.008), "wood": dict(part="snag", faces=~under_saddle(q), n=9000, how="smart", group="wood", density=1.0, cage=.006, far=.03)}
    return split(out)


def split(out):
    """The head's own picture: the body is thinned in one piece, so that nothing gapes, and only then is its front end given to the other picture (build.py, `share`)."""
    out["body"]["also"] = {0: "head"}
    return out


# ------------------------------------------------------------------------------------------------ paint
def scales(o, clip, q):
    """What the legs' scales want to know: how much of them there is, how small they are, and how far along a toe a corner is."""
    from beasts import put
    P, n = clip.P, len(clip.P)
    names = clip.names
    clay = clip.which_corner == clip.parts.index("clay")
    leg = np.zeros(n, bool)
    leg[clay] = pieces_of(q["clay.F"], clay.sum()) > 0
    much, small, along = np.zeros(n), np.zeros(n), np.zeros(n)
    head, tip = q["head"].astype(float), q["tip"].astype(float)
    for s in "LR":
        for up, foot, toe in (("upper_arm", "forefoot", "f_toe"), ("thigh", "hind_foot", "r_toe")):
            a, f = head[names.index(f"{up}_{s}")], head[names.index(f"{foot}_{s}")]
            m = leg & (np.sign(P[:, 0]) == (1 if s == "L" else -1)) & (np.abs(P[:, 2] - a[2]) < .75)
            much[m] = ease(np.linalg.norm(P[m] - a, axis=1), .02, .30)
            small[m] = ease(P[m, 1], .42, .10)
            along[m] = np.linalg.norm((P[m] - f)[:, [0, 2]], axis=1)
    put(o, "legs", much), put(o, "legsmall", small), put(o, "toe", along)


def paint(o, clip, path):
    import beasts_croc
    from kit.model.nodes import Net
    q = np.load(path)
    clip.which_corner = np.repeat(np.arange(len(clip.parts)), clip.many)
    beasts_croc.croc(o, clip, path)
    scales(o, clip, q)
    m = next(m for m in o.data.materials if m.name.startswith("croc.skin"))
    k = Net(m.node_tree)

    def at(name, way=False):
        a = k.N("ShaderNodeAttribute")
        a.attribute_name = name
        return a.outputs["Vector" if way else "Fac"]

    def cells(v, scale, out="Distance", what="DISTANCE_TO_EDGE"):
        n = k.N("ShaderNodeTexVoronoi")
        n.feature = what
        k.put(n.inputs["Vector"], v)
        n.inputs["Scale"].default_value, n.inputs["Randomness"].default_value = scale, .62
        return n.outputs[out]
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bump = b.inputs["Normal"].links[0].from_node
    height, colour = bump.inputs["Height"].links[0].from_socket, b.inputs["Base Color"].links[0].from_socket
    v, legs, small = at("rest", True), at("legs"), at("legsmall")
    big, fine = cells(v, 33.), cells(v, 62.)
    dome = lambda d, w: k.step(d, .015, w)
    rows = k.math("ABSOLUTE", k.math("SINE", k.math("MULTIPLY", at("toe"), 3.14159 / .021)))          # plates across the toes
    rows = k.step(rows, .10, .55)
    h = k.math("ADD", k.math("MULTIPLY", dome(big, .22), k.math("SUBTRACT", 1., small)), k.math("MULTIPLY", k.math("MINIMUM", dome(fine, .20), rows), small))
    on = k.math("MULTIPLY", h, legs)
    k.put(bump.inputs["Height"], k.math("MULTIPLY_ADD", on, .0042, height))
    tint = k.xyz(cells(v, 33., "Color", "F1"))[0]
    shade = k.math("ADD", k.math("MULTIPLY", k.step(h, .05, .75, .34, 1.10), k.step(tint, 0., 1., .80, 1.22)), 0.)
    k.put(b.inputs["Base Color"], k.mix(legs, colour, k.vec("SCALE", colour, scale=shade)))
