# SPDX-License-Identifier: MIT
"""How the four animals look (ART): the paint for lands_kit.Clip's meshes. Runs in Blender beside kit.py and ground.py.

    beast = L.Clip(CLIP, nose)                                    # as before; parts as before
    o = kit.mesh('beast', animal(0.), beast.F)
    beasts.scorpion(o, beast, CLIP)                               # materials, and what they need to know of every corner

Nothing is a picture: the broad colours lie on the corners, everything finer is worked out from the place on the resting animal (`rest`), so it stays on the skin in every movement and is sharp at any distance."""
import bpy
import numpy as np

import kit
from ground import Net


def smooth(x, a, b):
    k = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return k * k * (3 - 2 * k)


def put(o, name, X):
    """One value, a way or a colour for every corner."""
    X = np.asarray(X, "f4")
    kind = "FLOAT" if X.ndim == 1 else "FLOAT_VECTOR"
    a = o.data.attributes.get(name) or o.data.attributes.new(name, kind, "POINT")
    a.data.foreach_set("value" if X.ndim == 1 else "vector", X.ravel())


class Corners:
    """What the npz says of every corner of the clip's mesh, part after part."""

    def __init__(self, clip, path):
        q = np.load(path)
        self.q, self.parts, self.n = q, clip.parts, [len(q[p + ".P"]) for p in clip.parts]
        self.of = np.repeat(np.arange(len(self.n)), self.n)
        self.P, self.names, self.lead, self.head = clip.P, clip.names, clip.lead, clip.head
        self.tip = q["tip"].astype(float)
        W = np.sort(clip.W, 1)
        self.soft = np.clip(W[:, -2] / np.maximum(W[:, -1], 1e-6), 0, 1)                      # 1 where two joints share the skin evenly

    def get(self, key, other=0.):
        return np.concatenate([self.q[f"{p}.{key}"].astype(float) if f"{p}.{key}" in self.q.files else np.full(n, other) for p, n in zip(self.parts, self.n)])

    def part(self, *names):
        return np.isin(self.of, [i for i, p in enumerate(self.parts) if p in names])

    def on(self, *begins):
        return np.isin(self.lead, [i for i, n in enumerate(self.names) if n.startswith(begins)])

    def along(self, joint):
        """0 at the joint, 1 at the end of its bone."""
        i = self.names.index(joint)
        d = self.tip[i] - self.head[i]
        return (self.P - self.head[i]) @ d / (d @ d)


class Look(Net):
    def __init__(self, name):
        self.m = bpy.data.materials.new(name)
        self.m.use_nodes = True
        super().__init__(self.m.node_tree)
        self.b = next(n for n in self.m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")

    def at(self, name, way=False):
        a = self.N("ShaderNodeAttribute")
        a.attribute_name = name
        return a.outputs["Vector" if way else "Fac"]

    def cells(self, v, scale, what="F1", rand=1., out="Distance"):
        n = self.N("ShaderNodeTexVoronoi")
        n.feature = what
        self.put(n.inputs["Vector"], v)
        n.inputs["Scale"].default_value, n.inputs["Randomness"].default_value = scale, rand
        return n.outputs[out]

    def swirl(self, v, scale):
        n = self.N("ShaderNodeTexNoise")
        self.put(n.inputs["Vector"], v)
        n.inputs["Scale"].default_value = scale
        return n.outputs["Color"]

    def bw(self, c):
        n = self.N("ShaderNodeRGBToBW")
        self.put(n.inputs[0], c)
        return n.outputs[0]

    def bump(self, h, deep, strength=1., on=None):
        n = self.N("ShaderNodeBump")
        n.inputs["Distance"].default_value, n.inputs["Strength"].default_value = deep, strength
        self.put(n.inputs["Height"], h), self.put(n.inputs["Normal"], on)
        return n.outputs[0]

    def set(self, **k):
        for a, v in k.items():
            self.put(self.b.inputs[a.replace("_", " ")], v)
        return self.m


def slots(o, clip, mats):
    """mats: part -> material."""
    kinds = list(dict.fromkeys(mats.values()))
    for m in kinds:
        o.data.materials.append(m)
    o.data.polygons.foreach_set("material_index", np.array([kinds.index(mats[p]) for p in clip.parts], "i4")[clip.which])


# ------------------------------------------------------------------------------------------------------------------- the scorpion
SAND = (.60, .375, .160)          # the same as lands_sand.BASE


def scorpion(o, clip, path, sand=1.):
    """Dark horn plates with worn, paler ridges, sand in every furrow; hands and tail redder, fingers almost black with pale tips; bulb and sting like amber: the low sun shines through."""
    c = Corners(clip, path)
    P, n = c.P, len(c.P)
    T = np.zeros((n, 3))
    col = lambda *x: np.array(x, float)  # noqa: E731
    mix = lambda A, B, k: A + (B - A) * np.broadcast_to(np.asarray(k, float), n)[:, None]  # noqa: E731
    umber, brown, red, ink, ochre, amber = col(.052, .030, .021), col(.120, .062, .034), col(.150, .060, .030), col(.020, .012, .011), col(.36, .22, .125), col(.42, .175, .045)
    N = c.get("N", 0) if False else None  # noqa: F841
    up = np.concatenate([c.q[p + ".N"][:, 1].astype(float) if p + ".N" in c.q.files else np.zeros(k) for p, k in zip(c.parts, c.n)])
    body, tail, sting, arm, hand, legs, jaw = c.on("spine", "pelvis", "root", "head"), c.on("tail"), c.on("sting"), c.on("claw_1", "claw_2"), c.on("claw_3", "claw_finger"), c.on("leg"), c.on("jaw")
    T[body] = mix(ochre * .8, umber, smooth(up, -.55, .15))[body]
    T[body] = mix(T, brown * 1.1, .55 * smooth(np.abs(P[:, 0]), .30, .62))[body]
    order = [n_ for n_ in c.names if n_.startswith("tail")]
    far = np.zeros(n)
    for i, j in enumerate(order):
        k = c.on(j)
        far[k] = (i + np.clip(c.along(j), 0, 1)[k]) / len(order)
    T[tail] = mix(brown * .95, umber * .8, smooth(far, .35, 1.))[tail]
    bulb = c.along("sting")
    T[sting] = mix(umber, amber, smooth(bulb, .02, .16))[sting]
    T[sting] = mix(T, ink, smooth(bulb, .40, .56))[sting]
    T[arm] = mix(brown, umber, .35)[arm]
    fing = np.zeros(n)
    for s in "LR":
        k = c.on("claw_3_" + s)
        fing[k] = c.along("claw_3_" + s)[k]
        k = c.on("claw_finger_" + s)
        fing[k] = .52 + .48 * np.clip(c.along("claw_finger_" + s), 0, 1)[k]
    T[hand] = mix(red * .80, ink * 1.3, smooth(fing, .46, .78))[hand]
    for i in "1234":
        for s in "LR":
            for j, a, z in (("1", brown * 1.25, brown), ("2", brown * 1.15, umber), ("3", brown, ink)):
                k = c.on(f"leg{i}_{j}_{s}")
                T[k] = mix(a, z, smooth(c.along(f"leg{i}_{j}_{s}"), .35, 1.))[k]
    T[jaw] = red * .9
    clay = c.part("clay")
    skin = clay * smooth(c.soft, .55, .95) * (tail | arm | legs)                              # the thin skin between two shells
    T = mix(T, ochre * .75, .50 * skin)
    long = c.get("long")
    claw, thorn = c.part("claw"), c.part("shell")
    T[claw] = mix(T, ink, smooth(long, .0, .35))[claw]
    sh = claw & sting
    T[sh] = mix(amber * .30, ink, smooth(long, .05, .45))[sh]
    T[thorn] = mix(T * .9, ochre * .9, smooth(long, .25, 1.))[thorn]
    glow = np.zeros(n)
    glow[sting & clay] = (smooth(bulb, .0, .14) * (1 - .75 * smooth(bulb, .46, .62)))[sting & clay]
    glow[sh] = (.75 * (1 - .4 * smooth(long, .3, 1.)))[sh]
    glow[hand & clay] = (.10 * smooth(fing, .70, .98))[hand & clay]          # the hands are thick horn: no light through them
    glow[claw & hand] = (.22 * smooth(long, .25, .95))[claw & hand]
    glow = np.maximum(glow, .13 * skin)
    put(o, "rest", P), put(o, "tint", T), put(o, "bend", np.clip(c.get("bend"), -80, 80)), put(o, "wide", np.clip(c.get("wide"), -40, 40)), put(o, "glow", glow)
    put(o, "slick", np.where(hand, .05 + .70 * smooth(fing, .5, .80), np.where(sting, .8, np.where(claw, 1., np.where(jaw, .5, 0.)))))

    def shell(name, thorns=False):
        k = Look(name)
        v, tint, bend, slick = k.at("rest", True), k.at("tint", True), k.at("bend"), k.at("slick")
        broad, mid, fine = k.noise(v, 2.6, 3.), k.noise(v, 14., 4.), k.noise(v, 85., 3.)
        rub = k.math("MULTIPLY_ADD", mid, .8, k.math("MULTIPLY", fine, .5))                    # uneven, .1 to 1.2
        # the tone: clouds, and darker freckles
        spot = k.cells(v, 9., "SMOOTH_F1", 1.)
        c0 = k.vec("SCALE", tint, scale=k.math("MULTIPLY", k.step(broad, .25, .75, .62, 1.45), k.step(spot, .10, .55, .72, 1.12)))
        # ridges are worn down to the paler horn below, furrows are dark
        wear = k.math("MULTIPLY", k.step(bend, 9., 42.), k.step(rub, .42, .80))
        c1 = k.mix(k.math("MULTIPLY", wear, k.math("SUBTRACT", .62, k.math("MULTIPLY", slick, .42))), c0, k.mix(.45, k.vec("SCALE", tint, scale=3.2), (.34, .215, .125)))
        deep = k.step(bend, -3., -26.)
        c2 = k.mix(k.math("MULTIPLY", deep, .72), c1, (.012, .008, .006))
        # granules: small ones everywhere on the plates, none on fingers and sting
        g1, g2 = k.cells(v, 34.), k.cells(v, 88.)
        h = k.math("MULTIPLY_ADD", k.step(g1, .62, .08), k.step(broad, .40, .62), k.math("MULTIPLY", k.step(g2, .60, .10), .38))
        rough_ = k.math("SUBTRACT", 1., slick)
        h = k.math("MULTIPLY_ADD", h, k.math("MULTIPLY", rough_, .9), k.math("MULTIPLY", fine, .22))
        top = k.math("MULTIPLY", k.step(h, .55, .95), k.math("MULTIPLY", rough_, .30))          # the tips of the granules are rubbed pale too
        c3 = k.mix(top, c2, k.vec("SCALE", tint, scale=2.6))
        # sand: in the furrows, and a film on what looks up
        geo = k.N("ShaderNodeNewGeometry")
        nz = k.xyz(geo.outputs["Normal"])[2]
        film = k.math("MULTIPLY", k.step(nz, .35, .95), k.step(k.math("MULTIPLY_ADD", mid, .6, k.math("MULTIPLY", broad, .6)), .52, .78))
        lie = k.math("MAXIMUM", k.math("MULTIPLY", deep, k.step(nz, -.35, .45)), k.math("MULTIPLY", film, .55))
        lie = k.math("MULTIPLY", k.math("MULTIPLY", lie, k.step(fine, .30, .56)), sand * .85, clamp=True)
        lie = k.math("MULTIPLY", lie, k.math("SUBTRACT", 1., k.math("MULTIPLY", slick, .65)))
        c4 = k.mix(lie, c3, k.mix(fine, k.vec("SCALE", SAND, scale=.75), k.vec("SCALE", SAND, scale=1.15)))
        r = k.math("MULTIPLY_ADD", mid, .30, k.math("MULTIPLY_ADD", slick, -.16, .27))
        r = k.math("MAXIMUM", r, k.math("MULTIPLY", wear, .55))
        r = k.math("MAXIMUM", r, k.math("MULTIPLY", lie, .95))
        glow = k.at("glow")
        k.set(Base_Color=c4, Roughness=r, Specular_IOR_Level=.55, Coat_Weight=k.math("MULTIPLY", k.math("SUBTRACT", 1., lie), .35), Coat_Roughness=.22, Normal=k.bump(h, .0075, .85))
        # light that goes through: bulb, sting, finger tips, the skin at the joints
        k.set(Subsurface_Weight=k.math("MULTIPLY", glow, .95, clamp=True), Subsurface_Scale=.34)
        k.b.inputs["Subsurface Radius"].default_value = (1., .36, .10)
        k.b.inputs["Subsurface Anisotropy"].default_value = .6
        return k.m
    horn = shell("scorpion.horn")
    e = Look("scorpion.eye")
    eye = e.set(Base_Color=(.006, .005, .005), Roughness=.06, Specular_IOR_Level=.7, Coat_Weight=1., Coat_Roughness=.03)
    slots(o, clip, {p: eye if p == "eye" else horn for p in clip.parts})
    return o



# ------------------------------------------------------------------------------------------------------------------- scaly skin, for the crocodile and the turtle
def eyeball(c):
    """For every corner: how far it is from the line that looks straight out of the nearer eye, in eyeballs' radii; how high over the eye's middle and how far ahead of it, the same; and the ball's own three ways
    (forward, up, straight out), 1 long on the eye itself."""
    P, E = c.P, c.q["eye.P"].astype(float)
    ring, high, fore, own = (np.zeros(len(P)) for _ in range(4))
    look = np.zeros((len(P), 3))
    for s in (1, -1):
        e = E[E[:, 0] * s > 0]
        m = (e.max(0) + e.min(0)) / 2
        r = np.linalg.norm(e - m, axis=1).max()
        k = P[:, 0] * s >= 0
        d = (P[k] - m) / r
        ring[k], high[k], fore[k], own[k] = np.hypot(d[:, 1], d[:, 2]), d[:, 1], d[:, 2], np.linalg.norm(d, axis=1)
        look[k] = np.stack([d[:, 2], d[:, 1], d[:, 0] * s], 1)
    return ring, high, fore, own, look


def hide(k, v, tint, sizes, near=None, fold=None, seam=.35, own=.55, deep=.0045, wrinkle=1.):
    """Scales: domes with dark seams, each in a tone of its own. sizes: (the large ones, the small ones) in metres; near: 1 where the small ones are; fold: a height of folds to go with them. -> colour, height, seams."""
    w = k.vec("ADD", v, k.vec("SCALE", k.vec("SUBTRACT", k.swirl(v, 14.), (.5, .5, .5)), scale=.030))          # nothing grows in rows
    tone, line, dome = None, None, None
    for size, amp in ((sizes[0], 1.), (sizes[1], .55)):
        t, e, d = k.bw(k.cells(w, 1 / size, out="Color")), k.cells(w, 1 / size, "DISTANCE_TO_EDGE"), k.cells(w, 1 / size, "SMOOTH_F1")
        l_, d = k.step(e, .015, .13), k.math("MULTIPLY", k.step(d, .75, .10), amp)
        if tone is None:
            tone, line, dome = t, l_, d
        elif near is not None:
            tone, line, dome = (k.math("ADD", k.math("MULTIPLY", a, k.math("SUBTRACT", 1., near)), k.math("MULTIPLY", b, near)) for a, b in ((tone, t), (line, l_), (dome, d)))
    fine = k.noise(v, 260., 3.)
    h = k.math("ADD", k.math("MULTIPLY_ADD", line, .55, k.math("MULTIPLY", dome, .60)), k.math("MULTIPLY", fine, .16 * wrinkle))
    if fold is not None:
        h = k.math("MULTIPLY_ADD", fold, 2.8, h)
        line = k.math("MULTIPLY", line, k.step(fold, .0, .55, .15, 1.))
    c = k.vec("SCALE", tint, scale=k.math("MULTIPLY", k.step(line, 0., 1., seam, 1.), k.math("MULTIPLY_ADD", tone, own, 1 - own * .5)))
    c = k.vec("SCALE", c, scale=k.step(fine, .30, .70, .82, 1.14))
    return c, h, line


def croc(o, clip, path, spark=(0, 0, 1)):
    """A drowned log that looks at you: black-olive scales, mud-yellow round the eyes, a wet gold eye with an upright slit. Materials: croc.skin, croc.eye, croc.rim, croc.snag, croc.claw, each with one Principled node and
    dry (the water puts its own wetness on top). croc.eye shines a little by itself in its own colours: `Emission Strength` is the only number to turn. spark: where in the film's space the small bright spot comes from."""
    c = Corners(clip, path)
    P, n = c.P, len(c.P)
    mix = lambda A, B, k: A + (B - A) * np.broadcast_to(np.asarray(k, float), n)[:, None]  # noqa: E731
    col = lambda *x: np.array(x, float)  # noqa: E731
    ring, high, fore, own, look = eyeball(c)
    clay, lid, head = c.part("clay"), c.part("lid"), c.on("head", "jaw", "lid")
    near = head * smooth(ring, 3.6, 1.6)
    up = np.concatenate([c.q[p + ".N"][:, 1].astype(float) if p + ".N" in c.q.files else np.full(k, .6) for p, k in zip(c.parts, c.n)])
    T = mix(np.tile(col(.150, .145, .085), (n, 1)), col(.046, .049, .029), smooth(up, -.35, .45))
    T = mix(T, col(.064, .062, .034), .8 * smooth(ring, 6., 2.5) * head)
    under = head * smooth(ring, 2.3, 1.15) * smooth(high, .25, -.35)          # paler, yellow below the eye
    T = mix(T, col(.165, .140, .058), .75 * under)
    top = lid * smooth(high, .0, .35)
    T = mix(T, col(.120, .105, .046), .85 * lid)
    T = mix(T, col(.050, .047, .026), .75 * top * smooth(ring, .45, .9))
    # folds: under and behind the eye they run round it, over the lids along their edge
    ahead = np.degrees(np.arctan2(high, fore))          # 0 in front of the eye, 90 above it, -90 below
    below = smooth(ahead, 8, -25) * 1. + smooth(np.abs(ahead), 150, 172)
    fold = clay * head * smooth(ring, 1.02, 1.25) * smooth(ring, 3.1, 1.7) * np.clip(below, 0, 1)
    put(o, "rest", P), put(o, "tint", T), put(o, "near", np.where(lid, 1., near)), put(o, "ring", ring), put(o, "fold", np.where(lid, .55 * smooth(ring, .5, .8), fold)), put(o, "look", look)
    put(o, "bend", np.clip(c.get("bend"), -80, 80)), put(o, "moss", clay * (1 - head) * smooth(up, .2, .8)), put(o, "long", c.get("long"))

    k = Look("croc.skin")
    v, tint, ring_, bend = k.at("rest", True), k.at("tint", True), k.at("ring"), k.at("bend")
    broad = k.noise(v, 5., 3.)
    p = k.math("FRACT", k.math("ADD", k.math("MULTIPLY", ring_, 3.3), k.math("MULTIPLY", k.noise(v, 16., 2.), 1.7)))
    crease = k.math("MULTIPLY", k.step(k.math("ABSOLUTE", k.math("SUBTRACT", p, .5)), .24, .01), k.at("fold"))          # 1 at the bottom of a fold
    c0, h, line = hide(k, v, k.vec("SCALE", tint, scale=k.step(broad, .30, .70, .66, 1.42)), (.034, .0115), k.at("near"), k.math("SUBTRACT", 1., crease), seam=.46)
    c1 = k.mix(k.math("MULTIPLY", k.step(bend, 8., 40.), .35), c0, k.vec("SCALE", tint, scale=1.9))
    c1 = k.vec("SCALE", c1, scale=k.step(bend, -4., -30., 1., .45))
    weed = k.math("MULTIPLY", k.math("MULTIPLY", k.at("moss"), k.step(k.noise(v, 9., 5.), .50, .66)), .75)
    c2 = k.mix(weed, c1, k.mix(k.noise(v, 70., 3.), (.018, .030, .008), (.070, .095, .024)))
    skin = k.set(Base_Color=c2, Roughness=k.math("MULTIPLY_ADD", line, -.16, .74), Specular_IOR_Level=.42, Normal=k.bump(h, .0052, .95))

    k = Look("croc.eye")
    z, y, out = k.xyz(k.at("look", True))
    r = k.math("SQRT", k.math("ADD", k.math("MULTIPLY", z, z), k.math("MULTIPLY", y, y)))
    v = k.at("rest", True)
    # the slit: upright, pointed at both ends, its edge a little ragged
    q = k.math("SUBTRACT", 1., k.math("POWER", k.math("MULTIPLY", k.math("ABSOLUTE", y), 1 / .80), 2.))
    half = k.math("MULTIPLY", k.math("MAXIMUM", q, 0.), k.math("MULTIPLY_ADD", k.noise(v, 420., 2.), .030, .112))
    gap = k.math("SUBTRACT", k.math("ABSOLUTE", z), half)
    slit = k.step(gap, .012, -.006)
    # the iris: gold at the slit, darker outwards, a net of dark veins drawn out from the middle, a dark ring
    d = k.math("MAXIMUM", r, .02)
    ray = k.N("ShaderNodeCombineXYZ")
    for s_, a in zip(ray.inputs, (k.math("MULTIPLY", k.math("DIVIDE", z, d), 5.5), k.math("MULTIPLY", k.math("DIVIDE", y, d), 5.5), k.math("MULTIPLY", r, 2.6))):
        k.put(s_, a)
    veins, spots = k.noise(ray.outputs[0], 1.6, 5.), k.noise(v, 150., 4.)
    gold = k.mix(k.step(gap, .0, .22), (.74, .53, .115), (.43, .30, .058))
    gold = k.mix(k.step(r, .42, .84), gold, (.155, .115, .030))
    gold = k.vec("SCALE", gold, scale=k.math("MULTIPLY", k.step(veins, .34, .66, .34, 1.45), k.step(spots, .34, .60, .60, 1.12)))
    gold = k.mix(k.step(r, .80, .93), gold, (.012, .010, .006))
    gold = k.mix(k.step(gap, .050, .012, .0, .55), gold, (.05, .035, .012))          # a dark seam along the slit
    iris = k.mix(slit, gold, (.0015, .0015, .001))
    shade = k.step(y, .92, .20, .22, 1.)          # the upper lid shades it
    iris = k.vec("SCALE", iris, scale=shade)
    co = k.N("ShaderNodeTexCoord")
    to = np.asarray(spark, float) / np.linalg.norm(spark)
    dot = k.vec("DOT_PRODUCT", k.vec("NORMALIZE", co.outputs["Reflection"]), tuple(to))
    lit = k.math("MULTIPLY", k.step(dot, .9860, .9975), k.step(k.noise(v, 210., 2.), .25, .55, .55, 1.))
    k.set(Base_Color=iris, Roughness=.32, Specular_IOR_Level=.25, Coat_Weight=1., Coat_Roughness=.02)
    k.set(Emission_Color=k.vec("ADD", iris, k.vec("SCALE", (1., 1., .86), scale=k.math("MULTIPLY", lit, 4.5))), Emission_Strength=.45)
    eye = k.m

    rim = Look("croc.rim").set(Base_Color=(.018, .014, .010), Roughness=.34, Specular_IOR_Level=.5)
    k = Look("croc.snag")
    v = k.at("rest", True)
    lo = k.at("long")
    bark = k.noise(k.vec("MULTIPLY", v, (52., 9., 52.)), 1., 6.)
    c0 = k.mix(k.step(bark, .34, .62), (.013, .011, .008), (.088, .074, .050))
    c0 = k.mix(k.math("MULTIPLY", k.step(k.noise(v, 11., 4.), .50, .64), .7), c0, (.036, .056, .014))
    torn = k.math("MULTIPLY", k.step(lo, .82, .90), k.step(k.noise(k.vec("MULTIPLY", v, (90., 6., 90.)), 1., 4.), .30, .60, .35, 1.))          # where it broke: pale long fibres
    c0 = k.mix(torn, c0, (.200, .155, .090))
    c0 = k.vec("SCALE", c0, scale=k.step(lo, .0, .25, .45, 1.))          # dark and wet where it stands
    snag = k.set(Base_Color=c0, Roughness=.8, Specular_IOR_Level=.35, Normal=k.bump(bark, .010, 1.))
    k = Look("croc.claw")
    claw = k.set(Base_Color=k.mix(k.at("long"), (.060, .052, .038), (.020, .017, .013)), Roughness=.45)
    slots(o, clip, {p: dict(eye=eye, rim=rim, snag=snag, claw=claw).get(p, skin) for p in clip.parts})
    return o



def turtle(o, clip, path, spark=(0, 0, 1)):
    """An old rock with a head. Materials: turtle.rock (the shell), turtle.skin, turtle.horn (horns, claws, scales down the legs), turtle.fern, turtle.eye, turtle.rim; each with one Principled node, all dry."""
    c = Corners(clip, path)
    P, n = c.P, len(c.P)
    mix = lambda A, B, k: A + (B - A) * np.broadcast_to(np.asarray(k, float), n)[:, None]  # noqa: E731
    col = lambda *x: np.array(x, float)  # noqa: E731
    ring, high, fore, own, look = eyeball(c)
    clay, lid, head, jaw, stone = c.part("clay"), c.part("lid"), c.on("head", "jaw", "lid"), c.on("jaw"), c.on("shell")
    up = np.concatenate([c.q[p + ".N"][:, 1].astype(float) if p + ".N" in c.q.files else np.full(k, .5) for p, k in zip(c.parts, c.n)])
    # how much of a corner belongs to the shell: soft where it touches the skin
    W = np.concatenate([(c.q[p + ".W"] * (c.q[p + ".J"] == c.names.index("shell"))).sum(1) for p in c.parts])
    rock = clay & (W > .5)
    # the skin: grey-olive leather, warmer and paler at throat, neck and the insides of the legs
    T = mix(np.tile(col(.225, .205, .145), (n, 1)), col(.092, .092, .066), smooth(up, -.45, .5))
    T = mix(T, col(.125, .115, .072), .7 * head)
    T = mix(T, col(.205, .175, .105), .7 * head * smooth(ring, 2.4, 1.2) * smooth(high, .3, -.4))
    T = mix(T, col(.105, .092, .058), .8 * lid)
    g = np.clip(c.along("head"), 0, 1.2)
    beak = clay * np.where(jaw, 0, c.on("head")) * smooth(g + .10 * np.sin(7 * P[:, 0]), .66, .80)
    beak = np.maximum(beak, clay * jaw * smooth(np.clip(c.along("jaw"), 0, 1.2), .62, .80))
    T = mix(T, mix(np.tile(col(.150, .118, .070), (n, 1)), col(.050, .041, .030), smooth(g, .78, 1.0)), beak)
    folds = clay * c.on("neck", "collar") * 1.
    near = np.maximum(head * smooth(ring, 5.5, 2.2), .35 * c.on("neck"))
    put(o, "rest", P), put(o, "tint", T), put(o, "near", np.where(lid, 1., near)), put(o, "beak", beak), put(o, "folds", folds), put(o, "look", look), put(o, "ring", ring)
    put(o, "bend", np.clip(c.get("bend"), -80, 80)), put(o, "wide", np.clip(c.get("wide"), -30, 30)), put(o, "long", c.get("long"))

    k = Look("turtle.skin")
    v, tint, bend, beak_ = k.at("rest", True), k.at("tint", True), k.at("bend"), k.at("beak")
    broad = k.noise(v, 4., 3.)
    # across the neck: fine wrinkles, on top of the folds of the clay
    q = k.math("FRACT", k.math("MULTIPLY_ADD", k.xyz(v)[2], 21., k.math("MULTIPLY", k.noise(v, 7., 3.), 2.6)))
    crease = k.math("MULTIPLY", k.step(k.math("ABSOLUTE", k.math("SUBTRACT", q, .5)), .20, .0), k.at("folds"))
    c0, h, line = hide(k, v, k.vec("SCALE", tint, scale=k.step(broad, .30, .70, .72, 1.35)), (.040, .0165), k.at("near"), k.math("SUBTRACT", 1., crease), seam=.50, own=.40)
    c0 = k.vec("SCALE", c0, scale=k.step(bend, -3., -24., 1., .42))
    c0 = k.mix(k.math("MULTIPLY", k.step(bend, 7., 34.), .38), c0, k.vec("SCALE", tint, scale=1.9))
    c0 = k.mix(k.math("MULTIPLY", k.step(k.noise(v, 6.5, 5.), .56, .72), .45), c0, (.075, .095, .034))          # a film of green
    # the beak: horn, grown in lines, chipped at its edge
    grain = k.noise(k.vec("MULTIPLY", v, (70., 22., 9.)), 1., 4.)
    c1 = k.vec("SCALE", tint, scale=k.math("MULTIPLY", k.step(grain, .28, .70, .60, 1.35), k.step(k.noise(v, 30., 4.), .35, .60, .75, 1.10)))
    h2 = k.math("MULTIPLY", grain, .55)
    keep = k.math("SUBTRACT", 1., beak_)
    height = k.math("ADD", k.math("MULTIPLY", h, keep), k.math("MULTIPLY", h2, beak_))
    skin = k.set(Base_Color=k.mix(beak_, c0, c1), Roughness=k.math("MULTIPLY_ADD", beak_, -.28, .78), Specular_IOR_Level=.38, Normal=k.bump(height, .0060, .9))

    k = Look("turtle.rock")
    v, bend = k.at("rest", True), k.at("bend")
    geo = k.N("ShaderNodeNewGeometry")
    nz = k.xyz(geo.outputs["Normal"])[2]
    w = k.vec("ADD", v, k.vec("SCALE", k.vec("SUBTRACT", k.swirl(v, 3.2), (.5, .5, .5)), scale=.22))
    big, mid, grit = k.noise(v, 2.2, 6.), k.noise(v, 11., 6.), k.noise(v, 95., 4.)
    crack = k.step(k.cells(w, 2.1, "DISTANCE_TO_EDGE"), .0, .035)          # 0 in a crack
    crack2 = k.step(k.cells(w, 6.3, "DISTANCE_TO_EDGE"), .0, .050)
    pits = k.step(k.cells(v, 30.), .10, .34)
    stone_ = k.mix(k.step(big, .34, .66), (.150, .128, .100), (.300, .265, .210))
    stone_ = k.mix(k.step(mid, .50, .66, 0., .55), stone_, (.215, .150, .098))          # rusty patches
    stone_ = k.vec("SCALE", stone_, scale=k.math("MULTIPLY", k.step(grit, .28, .72, .70, 1.30), k.math("MULTIPLY_ADD", pits, .35, .65)))
    stone_ = k.mix(k.math("MULTIPLY", k.step(bend, 5., 26.), k.step(grit, .30, .60, .25, .65)), stone_, (.42, .385, .315))          # rubbed edges
    dark = k.math("MULTIPLY", k.math("MULTIPLY_ADD", crack, .75, .25), k.math("MULTIPLY", k.math("MULTIPLY_ADD", crack2, .35, .65), k.step(bend, -2., -20., 1., .38)))
    stone_ = k.vec("SCALE", stone_, scale=dark)
    lichen = k.math("MULTIPLY", k.step(k.cells(k.vec("ADD", v, (3.1, 0., 0.)), 7.5, "SMOOTH_F1"), .30, .22), k.step(k.noise(v, 60., 4.), .44, .54))
    stone_ = k.mix(k.math("MULTIPLY", lichen, .65), stone_, (.42, .42, .31))
    moss = k.math("MULTIPLY", k.step(k.math("ADD", k.math("MULTIPLY", nz, .42), k.math("MULTIPLY_ADD", mid, .9, k.math("MULTIPLY", big, .75))), .93, 1.12), k.step(nz, -.05, .40))
    moss = k.math("MAXIMUM", moss, k.math("MULTIPLY", k.math("SUBTRACT", 1., crack), k.step(nz, .15, .6, 0., .8)))          # it starts in the cracks
    soft = k.noise(v, 120., 3.)
    c0 = k.mix(moss, stone_, k.vec("SCALE", k.mix(k.noise(v, 9., 3.), (.050, .075, .018), (.165, .180, .045)), scale=k.step(soft, .3, .7, .65, 1.35)))
    h = k.math("ADD", k.math("MULTIPLY_ADD", crack, 1.0, k.math("MULTIPLY", crack2, .30)), k.math("ADD", k.math("MULTIPLY_ADD", mid, 1.1, k.math("MULTIPLY", grit, .30)), k.math("MULTIPLY", pits, .16)))
    h = k.math("ADD", h, k.math("MULTIPLY", moss, k.math("MULTIPLY_ADD", soft, .60, .35)))
    shell = k.set(Base_Color=c0, Roughness=.88, Specular_IOR_Level=.30, Normal=k.bump(h, .020, .9))

    k = Look("turtle.horn")
    v, long = k.at("rest", True), k.at("long")
    lines = k.noise(k.vec("MULTIPLY", v, (60., 60., 16.)), 1., 4.)
    c0 = k.mix(k.step(long, .10, .95), (.120, .096, .062), (.330, .285, .205))
    c0 = k.vec("SCALE", c0, scale=k.math("MULTIPLY", k.step(lines, .30, .70, .55, 1.30), k.step(long, .0, .22, .45, 1.)))
    horn = k.set(Base_Color=c0, Roughness=.52, Specular_IOR_Level=.42, Normal=k.bump(lines, .004, .8))
    k = Look("turtle.fern")
    v, long = k.at("rest", True), k.at("long")
    c0 = k.mix(long, (.060, .100, .022), (.240, .330, .075))
    c0 = k.vec("SCALE", c0, scale=k.step(k.noise(v, 30., 2.), .3, .7, .7, 1.25))
    fern = k.set(Base_Color=c0, Roughness=.6, Specular_IOR_Level=.35, Subsurface_Weight=.0)
    through = k.N("ShaderNodeBsdfTranslucent")          # the leaves are thin: light from behind comes through, yellower
    k.put(through.inputs["Color"], k.vec("MULTIPLY", c0, (1.55, 1.40, .90)))
    end = next(n for n in fern.node_tree.nodes if n.type == "OUTPUT_MATERIAL")
    k.L(k.shade(.42, k.b.outputs[0], through.outputs[0]), end.inputs["Surface"])

    k = Look("turtle.eye")
    z, y, out = k.xyz(k.at("look", True))
    v = k.at("rest", True)
    r = k.math("SQRT", k.math("ADD", k.math("MULTIPLY", z, z), k.math("MULTIPLY", y, y)))
    d = k.math("MAXIMUM", r, .02)
    ray = k.N("ShaderNodeCombineXYZ")
    for s_, a in zip(ray.inputs, (k.math("MULTIPLY", k.math("DIVIDE", z, d), 5.), k.math("MULTIPLY", k.math("DIVIDE", y, d), 5.), k.math("MULTIPLY", r, 2.2))):
        k.put(s_, a)
    veins = k.noise(ray.outputs[0], 1.7, 5.)
    iris = k.mix(k.step(r, .30, .72), (.42, .235, .055), (.190, .098, .026))
    iris = k.vec("SCALE", iris, scale=k.step(veins, .32, .66, .45, 1.40))
    iris = k.mix(k.step(r, .72, .82), iris, (.012, .009, .007))
    iris = k.mix(k.step(r, .27, .23), iris, (.0015, .0015, .0015))
    iris = k.vec("SCALE", iris, scale=k.step(y, .80, .15, .35, 1.))
    co = k.N("ShaderNodeTexCoord")
    dot = k.vec("DOT_PRODUCT", k.vec("NORMALIZE", co.outputs["Reflection"]), tuple(np.asarray(spark, float) / np.linalg.norm(spark)))
    k.set(Base_Color=iris, Roughness=.3, Specular_IOR_Level=.25, Coat_Weight=1., Coat_Roughness=.02, Emission_Color=k.vec("SCALE", (1., .97, .90), scale=k.step(dot, .984, .997)), Emission_Strength=1.6)
    eye = k.m
    rim = Look("turtle.rim").set(Base_Color=(.030, .022, .016), Roughness=.35, Specular_IOR_Level=.5)

    mats = [skin, shell, horn, fern, eye, rim]
    for m in mats:
        o.data.materials.append(m)
    F = clip.F
    kind = np.zeros(len(F), "i4")
    part = np.array(clip.parts)[clip.which]
    kind[(part == "clay") & rock[F].all(1)] = 1
    kind[np.isin(part, ("shell", "claw", "horn"))] = 2
    kind[(part == "horn") & stone[F].all(1)] = 3          # what grows on the shell
    kind[part == "eye"], kind[part == "rim"] = 4, 5
    o.data.polygons.foreach_set("material_index", kind)
    return o


# ------------------------------------------------------------------------------------------------------------------- the snow leopard
class Leopard:
    """Skin, eyes and real hair. The ground is at height 0, the edge of the ridge at x = -.36 on its right.

        cat = beasts.Leopard(CLIP, nose, at, WIND)          # nose: where it points in the film's space, WIND: metres a second there
        cat.place(t)                                         # own second t: everything stands where it belongs, `velocity` works for both things
        cat(t)                                               # only the points of the skin, for the snow it lies in

    many: share of the strands (1 = all). gusts: 0 for a wind without a change."""

    PARTS = ("clay", "eye", "lid", "rim", "iris", "pupil", "nostril")

    def __init__(self, path, nose, at=(0, 0, 0), wind=(0, 0, 0), many=1., gusts=1., name="leopard"):
        import fur
        import lands_kit
        self.clip = c = lands_kit.Clip(path, nose, at, self.PARTS)
        q = np.load(path)
        n = len(q["fur.long"])
        only = None if many >= 1 else np.flatnonzero(np.random.default_rng(1).random(n) < many)
        self.fur, self.F = fur.Fur(q, gusts, only), c.F
        self.fur.wide /= max(min(many, 1.), .05) ** .5
        self.wind = np.asarray(wind, float) @ c.M          # in the animal's own space
        self.skin = kit.mesh(name, c(0.), c.F)
        self.paint(q, name)
        self.grow(name + ".fur")

    def __call__(self, t):
        return self.clip(t)

    def place(self, t):
        kit.place(self.skin, self.clip(t))
        X, n = self.hair(t)
        o = self.coat
        kit.PLACED[o.name] = X.reshape(-1, 3)
        o.data.position_data.foreach_set("vector", X.ravel())
        o.data.attributes["under"].data.foreach_set("vector", n.ravel())
        o.data.update_tag()

    def hair(self, t):
        c = self.clip
        f = float(np.clip(t * c.fps + c.before, 0, len(c.B) - 1))
        i = min(int(f + 1e-6), len(c.B) - 2)
        f = max(f - i, 0.)
        X, n = self.fur.at(c.B[i] if f < 1e-3 else c.B[i] * (1 - f) + c.B[i + 1] * f, t, self.wind)
        M = c.M.astype("f4")
        return X @ M.T + c.at.astype("f4"), n @ M.T

    def grow(self, name):
        n, k = len(self.fur.long), len(self.fur.widths()[0])
        h = bpy.data.hair_curves.new(name)
        h.add_curves([k] * n)
        a = h.attributes.new("radius", "FLOAT", "POINT") if "radius" not in h.attributes else h.attributes["radius"]
        a.data.foreach_set("value", self.fur.widths().astype("f4").ravel())
        for key, X in (("tint", self.fur.colour), ("under", self.fur.n)):
            h.attributes.new(key, "FLOAT_VECTOR", "CURVE").data.foreach_set("vector", X.astype("f4").ravel())
        self.coat = o = bpy.data.objects.new(name, h)
        bpy.context.scene.collection.objects.link(o)
        k = Look(name)
        tint, under = k.at("tint", True), k.at("under", True)
        info, geo = k.N("ShaderNodeHairInfo"), k.N("ShaderNodeNewGeometry")
        root = k.step(info.outputs["Intercept"], .0, .60, .58, 1.06)
        c = k.vec("SCALE", tint, scale=root)
        # hair shades like the body it grows on, a little like itself
        nn = k.vec("NORMALIZE", k.vec("ADD", k.vec("SCALE", under, scale=.72), k.vec("SCALE", geo.outputs["Normal"], scale=.28)))
        k.set(Base_Color=c, Roughness=.62, Specular_IOR_Level=.22, Normal=nn)
        b = k.b
        through = k.N("ShaderNodeBsdfTranslucent")
        k.put(through.inputs["Color"], k.vec("SCALE", c, scale=1.15)), k.put(through.inputs["Normal"], nn)
        gloss, beam = k.N("ShaderNodeBsdfHair"), k.N("ShaderNodeBsdfHair")
        gloss.component, beam.component = "Reflection", "Transmission"          # beam: the low sun behind it goes through every hair, most of it straight on: the bright edge
        for x, u, v in ((gloss, .32, .75), (beam, .36, .55)):
            x.inputs["RoughnessU"].default_value, x.inputs["RoughnessV"].default_value = u, v
        k.put(gloss.inputs["Color"], (.55, .54, .52)), k.put(beam.inputs["Color"], k.vec("SCALE", c, scale=1.2))
        out = next(x for x in k.m.node_tree.nodes if x.type == "OUTPUT_MATERIAL")
        last = b.outputs[0]
        for share, x in ((.26, through), (.20, beam), (.06, gloss)):
            m = k.N("ShaderNodeMixShader")
            m.inputs[0].default_value = share
            k.L(last, m.inputs[1]), k.L(x.outputs[0], m.inputs[2])
            last = m.outputs[0]
        k.L(last, out.inputs["Surface"])
        h.materials.append(k.m)

    def paint(self, q, name):
        c = Corners(self.clip, "") if False else None  # noqa: F841
        o, parts, n = self.skin, self.clip.parts, self.clip.many
        T, slick, far = [], [], []
        for p, m in zip(parts, n):
            T.append(q[p + ".paint"] if p + ".paint" in q.files else np.zeros((m, 3)))
            slick.append(q["clay.nose"] if p == "clay" else np.zeros(m))
            if p in ("iris", "pupil"):          # how far from the middle of its own eye, as a share
                P = q[p + ".P"].astype(float)
                I = q["iris.P"].astype(float)
                r = np.zeros(m)
                for s in (1, -1):
                    k, j = P[:, 0] * s > 0, I[:, 0] * s > 0
                    mid = I[j].mean(0)
                    r[k] = np.linalg.norm(P[k] - mid, axis=1) / np.linalg.norm(I[j] - mid, axis=1).max()
                far.append(r)
            else:
                far.append(np.zeros(m))
        put(o, "rest", self.clip.P), put(o, "tint", np.concatenate(T)), put(o, "slick", np.concatenate(slick)), put(o, "far", np.concatenate(far))
        put(o, "shade", np.concatenate([q[p + ".shade"] if p + ".shade" in q.files else np.ones(m) for p, m in zip(parts, n)]))
        k = Look(name + ".skin")
        v, sl = k.at("rest", True), k.at("slick")
        pores = k.cells(v, 210.)
        k.set(Base_Color=k.vec("SCALE", k.at("tint", True), scale=k.step(k.noise(v, 60., 2.), .3, .7, .93, 1.07)), Roughness=k.step(sl, .3, .8, .85, .52), Specular_IOR_Level=k.step(sl, .3, .8, .15, .38), Normal=k.bump(k.math("MULTIPLY", pores, sl), .0012, .5))
        skin = k.m
        k = Look(name + ".iris")
        v, r = k.at("rest", True), k.at("far")
        rays = k.noise(k.vec("MULTIPLY", v, (150., 150., 40.)), 1., 3.)
        col = k.mix(k.step(r, .30, .75), (.40, .36, .105), (.300, .330, .120))          # warmer round the pupil, green-grey outside
        col = k.vec("SCALE", col, scale=k.step(rays, .30, .72, .62, 1.35))
        col = k.vec("SCALE", k.mix(k.step(r, .78, .97), col, (.018, .018, .014)), scale=k.math("MULTIPLY", k.at("shade"), 1.05))          # the dark ring at its edge
        iris = k.set(Base_Color=col, Roughness=.35, Coat_Weight=.55, Coat_Roughness=.03, Specular_IOR_Level=.2)
        k = Look(name + ".black")
        black = k.set(Base_Color=(.003, .003, .003), Roughness=.3, Coat_Weight=.45, Coat_Roughness=.03, Specular_IOR_Level=.05)
        k = Look(name + ".hole")
        hole = k.set(Base_Color=(.008, .006, .006), Roughness=.7, Specular_IOR_Level=.15)
        k = Look(name + ".wet")
        wet = k.set(Base_Color=(.014, .011, .010), Roughness=.4, Coat_Weight=.35, Coat_Roughness=.12, Specular_IOR_Level=.3)
        k = Look(name + ".ball")
        ball = k.set(Base_Color=(.055, .045, .035), Roughness=.2, Coat_Weight=1., Coat_Roughness=.03)
        slots(o, self.clip, {p: dict(clay=skin, lid=skin, iris=iris, pupil=black, nostril=hole, rim=wet, eye=ball)[p] for p in parts})
