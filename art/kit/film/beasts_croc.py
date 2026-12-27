# SPDX-License-Identifier: MIT
"""How the crocodile built anew (art/croc2) looks. The same call as beasts.croc:

    import beasts_croc
    beast_kit.painted(beast, body, beasts_croc.croc, CLIP, spark, damp)

An old one that has lain in black water for years: dark olive on skull and back, ochre and cream towards the jaws, dark blotches; cracks and pits full of dirt, the tops of the bone rubbed pale; green slime where it lies
flat, grey mud in the hollows, a rim of scum where the water stands; a dull gold eye with a thin upright slit; teeth yellow and brown at the root. The colours are those of the dry animal: the scene's water makes them dark and
shining. The broad colours lie on the corners, the fine relief is worked out from the place on the resting animal."""
import numpy as np

from beasts import Corners, Look, eyeball, put, slots, smooth


def A(*x):
    return np.array(x, float)


def waves(P, *k):
    """Broad uneven patches, about -1..1."""
    return sum(w * np.sin(P @ np.array(q, float) + 7. * w * i) for i, (w, q) in enumerate(k))


def water(z):
    """How high the water stands on the resting animal when it lies still at the end: the head is lifted a little."""
    head = .900 - .1495 * (z - 2.291)
    return head + (.985 - head) * smooth(z, 1.95, 1.45)


def croc(o, clip, path, spark=(0, 0, 1)):
    """spark: where in the film's space the small bright spot in the eye comes from."""
    c = Corners(clip, path)
    P, n, g = c.P, len(c.P), c.get
    mix = lambda a, b, k: a + (b - a) * np.broadcast_to(np.asarray(k, float), n)[:, None]  # noqa: E731
    clay, lid, snag, claw = c.part('clay'), c.part('lid'), c.part('snag'), c.part('claw')
    bone, jaw, crack, plate, keel, tone, scale, band, pit, worm, dot, hollow = (np.clip(g(k), -1, 1) for k in ('bone', 'jaw', 'crack', 'plate', 'keel', 'tint', 'scale', 'lipband', 'pit', 'worm', 'grain', 'hollow'))
    a, z, x, y = g('a', 9.), P[:, 2], np.abs(P[:, 0]), P[:, 1]
    head = (clay & (g('u') > 1.88)) | lid
    N = np.zeros((n, 3))
    f = P[clip.F]
    q = np.cross(f[:, 1] - f[:, 0], f[:, 2] - f[:, 0])
    N = np.stack([np.bincount(clip.F.ravel(), np.repeat(q[:, k], 3), n) for k in range(3)], 1)
    up = N[:, 1] / np.maximum(np.linalg.norm(N, axis=1), 1e-12)
    big = waves(P, (.5, (5, 3, 4)), (.45, (-6, 8, 7)), (.4, (13, -9, 8)), (.3, (9, 21, -15)))
    small = waves(P, (.45, (31, 18, -23)), (.4, (-41, 33, 29)), (.35, (57, -38, 44)), (.3, (-73, 61, 52)))

    dark, olive, ochre, cream, horn = A(.050, .048, .028), A(.098, .090, .046), A(.190, .152, .070), A(.360, .295, .165), A(.082, .074, .048)
    # from the back down to the belly, from the skull down to the jaws
    T = mix(np.tile(dark, (n, 1)), olive, smooth(a + .35 * big, .9, 2.0))
    T = mix(T, ochre, smooth(a + .40 * big, 1.9, 3.0) * (.75 + .25 * head))
    T = mix(T, cream, smooth(a + .30 * big, 3.0, 4.2) * .85)
    T = mix(T, ochre * .92, .55 * band * head)
    T = mix(T, olive * 1.15, .45 * head * smooth(z, 2.35, 3.2) * (a < 2.2))
    T = mix(T, T * A(.30, .29, .30), .85 * clay * smooth(small + .8 * big, .50, .85) * smooth(a, 4.6, 2.4) * (1 - .5 * bone))          # dark blotches
    T = mix(T, horn * (.75 + .6 * tone)[:, None], .8 * plate)
    T = T * (.74 + .52 * tone * scale + .26 * (1 - scale))[:, None]
    T = T * np.where(head, 3.30, 2.80)[:, None]          # the haze behind it is bright and the light from our side weak: darker, nothing but its outline would be left
    # the lids: dark folds, yellow towards the edge
    far, fold = g('far'), np.clip(g('fold'), 0, 1)
    L_ = mix(np.tile(A(.260, .215, .100), (n, 1)), A(.700, .520, .190), smooth(far, 7., .5) * (1 - .35 * g('up')))
    T = np.where(lid[:, None], L_ * (.85 + .3 * np.clip(g('grain'), 0, 1))[:, None], T)
    T = mix(T, ochre * 2.5, clay * smooth(g('o', 9.), 1.9, 1.05) * .55 * smooth(up, .55, -.1))          # paler below the eye
    low = np.clip(np.where(clay, np.maximum(np.maximum(crack * .95, worm * .55), np.maximum(pit * .9, smooth(hollow, .10, .60))), np.where(lid, np.maximum(fold, .55 * (1 - g('grain'))), 0.)), 0, 1)
    worn = np.clip(smooth(-hollow, .12, .60) * (.35 + .5 * bone + .55 * plate + .2 * jaw) + .75 * keel, 0, 1) * clay
    w = water(z)
    over = y - w
    line = clay * np.exp(-((over - .010 - .006 * small) / .009) ** 2)                                                # scum where the water stands
    flat = smooth(up, .35, .85) * smooth(over, .0, .06)
    moss = np.clip(clay * flat * (.85 * (1 - head) + .45 * head * smooth(z, 2.5, 1.95)) + snag * .0, 0, 1)
    mud = np.clip(clay * (smooth(over, .10, .015) * .55 + .60 * smooth(hollow, .05, .5) * flat), 0, 1)
    weed = g('weed')
    for k, v in dict(rest=P, tint=np.clip(T, .002, .9), low=low, worn=worn, moss=moss, mud=mud, line=line, dot=dot, bone=np.maximum(bone, .8 * jaw) * clay + .5 * lid, plate=plate, hard=np.clip(np.maximum(plate, bone * .5), 0, 1), long=g('long'), weed=weed, tooth=g('tooth'),
                     look=eyeball(c)[4], lower=1 - g('up')).items():
        put(o, k, v)

    # ------------------------------------------------ skin
    k = Look('croc.skin')
    m, step = k.math, k.step
    v, low_, bone_, plate_ = k.at('rest', True), k.at('low'), k.at('bone'), k.at('plate')
    cloud, mid, fine = k.noise(v, 5.5, 4.), k.noise(v, 31., 4.), k.noise(v, 190., 4.)
    warp = k.vec('ADD', v, k.vec('SCALE', k.vec('SUBTRACT', k.swirl(v, 60.), (.5, .5, .5)), scale=.010))
    net = m('SUBTRACT', 1., step(k.cells(warp, 118., 'DISTANCE_TO_EDGE'), .02, .16))                  # leather: small uneven fields, 8 mm
    net2 = m('SUBTRACT', 1., step(k.cells(warp, 300., 'DISTANCE_TO_EDGE'), .02, .20))
    some = step(k.noise(v, 14., 3.), .36, .60)
    pore = m('MULTIPLY', m('SUBTRACT', 1., step(k.cells(warp, 92.), .10, .24)), step(k.noise(v, 21., 2.), .44, .56))          # dark pores
    furrow = k.noise(k.vec('MULTIPLY', v, (210., 210., 42.)), 1., 4.)
    lines = m('MULTIPLY', m('MULTIPLY_ADD', net, .75, m('MULTIPLY', net2, .35)), m('MULTIPLY_ADD', some, .7, .3))
    c0 = k.vec('SCALE', k.at('tint', True), scale=m('MULTIPLY', step(cloud, .30, .70, .60, 1.45), step(mid, .30, .70, .66, 1.38)))
    c0 = k.mix(m('MULTIPLY', step(k.noise(k.vec('ADD', v, (3., 7., 1.)), 11., 5.), .52, .66), .40), c0, k.vec('MULTIPLY', c0, (1.35, 1.02, .66)))          # brown stains
    c0 = k.vec('SCALE', c0, scale=step(fine, .30, .70, .80, 1.20))
    c1 = k.mix(m('MULTIPLY', k.at('worn'), step(m('MULTIPLY_ADD', mid, .6, m('MULTIPLY', fine, .4)), .36, .58)), c0, k.vec('ADD', k.vec('SCALE', c0, scale=1.65), (.110, .098, .064)))
    dirt = m('MAXIMUM', m('MULTIPLY', low_, .86), m('MAXIMUM', m('MULTIPLY', lines, .46), m('MULTIPLY', m('MAXIMUM', k.at('dot'), m('MULTIPLY', pore, bone_)), .80)))
    c2 = k.mix(dirt, c1, k.vec('MULTIPLY', c1, (.17, .16, .15)))
    slime = m('MULTIPLY', k.at('moss'), step(m('MULTIPLY_ADD', cloud, .5, m('MULTIPLY', mid, .5)), .44, .60), clamp=True)
    c3 = k.mix(m('MULTIPLY', slime, .80), c2, k.mix(fine, (.075, .120, .024), (.240, .320, .070)))
    wetmud = m('MULTIPLY', k.at('mud'), step(m('MULTIPLY_ADD', mid, .7, m('MULTIPLY', fine, .3)), .42, .62), clamp=True)
    c4 = k.mix(m('MULTIPLY', wetmud, .72), c3, k.vec('SCALE', (.440, .360, .230), scale=step(fine, .3, .7, .7, 1.2)))
    c5 = k.mix(m('MULTIPLY', k.at('line'), step(mid, .34, .56)), c4, (.620, .600, .300))
    r = m('MULTIPLY_ADD', fine, .22, .40)
    r = m('MULTIPLY_ADD', dirt, .22, r)
    r = m('MULTIPLY_ADD', k.at('worn'), -.10, r)
    r = m('MAXIMUM', r, m('MULTIPLY', m('MAXIMUM', slime, wetmud), .88))
    h = m('MULTIPLY', lines, -.00085)
    h = m('MULTIPLY_ADD', fine, .0011, h)
    h = m('MULTIPLY_ADD', m('MULTIPLY', pore, bone_), -.0010, h)
    h = m('MULTIPLY_ADD', m('MULTIPLY', furrow, plate_), .0030, h)
    h = m('MULTIPLY_ADD', mid, .0032, h)
    h = m('MULTIPLY_ADD', m('MULTIPLY', slime, k.noise(v, 420., 3.)), .0022, h)
    skin = k.set(Base_Color=c5, Roughness=r, Specular_IOR_Level=.45, Normal=k.bump(h, 1., 1.))

    # ------------------------------------------------ eye: `Emission Strength` is the only number to turn
    k = Look('croc.eye')
    m, step = k.math, k.step
    fw, hi, _ = k.xyz(k.at('look', True))
    v = k.at('rest', True)
    d = m('MAXIMUM', m('SQRT', m('ADD', m('MULTIPLY', fw, fw), m('MULTIPLY', hi, hi))), .02)
    q = m('MAXIMUM', m('SUBTRACT', 1., m('POWER', m('MULTIPLY', m('ABSOLUTE', hi), 1 / .74), 2.)), 0.)
    gap = m('SUBTRACT', m('ABSOLUTE', m('ADD', fw, m('MULTIPLY', m('SUBTRACT', k.noise(v, 300., 3.), .5), .030))), m('MULTIPLY', m('POWER', q, .8), .082))          # the slit: thin, pointed, its edge a little ragged
    slit = step(gap, .010, -.006)
    ray = k.N('ShaderNodeCombineXYZ')
    for s_, x_ in zip(ray.inputs, (m('MULTIPLY', m('DIVIDE', fw, d), 7.), m('MULTIPLY', m('DIVIDE', hi, d), 7.), m('MULTIPLY', d, 2.2))):
        k.put(s_, x_)
    veins, net, spots = k.noise(ray.outputs[0], 2.1, 6.), k.cells(k.vec('ADD', v, k.vec('SCALE', k.swirl(v, 220.), scale=.004)), 260., 'DISTANCE_TO_EDGE'), k.noise(v, 170., 4.)
    gold = k.mix(step(gap, .0, .26), (.800, .600, .170), (.400, .315, .070))
    gold = k.mix(step(d, .40, .78), gold, (.130, .108, .034))
    gold = k.vec('SCALE', gold, scale=m('MULTIPLY', step(veins, .34, .66, .30, 1.55), m('MULTIPLY', step(spots, .34, .62, .55, 1.15), step(net, .0, .12, .50, 1.05))))
    gold = k.mix(step(d, .76, .90), gold, (.010, .008, .005))          # a dark ring, and beyond it hardly any white
    iris = k.mix(slit, gold, (.0012, .0012, .001))
    iris = k.vec('SCALE', iris, scale=m('MULTIPLY', step(hi, .44, -.16, .10, 1.), step(d, .30, .84, 1., .42)))          # the lid's shadow on it
    to = np.asarray(spark, float) / np.linalg.norm(spark)
    dot_ = k.vec('DOT_PRODUCT', k.vec('NORMALIZE', k.N('ShaderNodeTexCoord').outputs['Reflection']), tuple(to))
    lit = m('MULTIPLY', step(dot_, .9930, .9980), step(k.noise(v, 260., 2.), .25, .55, .65, 1.))
    k.set(Base_Color=iris, Roughness=.30, Specular_IOR_Level=.25, Coat_Weight=1., Coat_Roughness=.015)
    k.set(Emission_Color=k.vec('ADD', iris, k.vec('SCALE', (1., 1., .88), scale=m('MULTIPLY', lit, 9.))), Emission_Strength=.34)
    eye = k.m

    k = Look('croc.rim')
    rim = k.set(Base_Color=k.mix(k.at('lower'), (.020, .014, .010), k.mix(k.noise(k.at('rest', True), 300., 3.), (.150, .085, .052), (.460, .290, .160))), Roughness=.26, Specular_IOR_Level=.6)

    # ------------------------------------------------ dead wood, weed and leaves
    k = Look('croc.snag')
    m, step = k.math, k.step
    v, lo, is_ = k.at('rest', True), k.at('long'), k.at('weed')
    bark, rot = k.noise(k.vec('MULTIPLY', v, (75., 10., 75.)), 1., 6.), k.noise(v, 13., 4.)
    c0 = k.mix(step(bark, .32, .64), (.034, .027, .020), (.400, .325, .225))
    c0 = k.mix(m('MULTIPLY', step(rot, .50, .66), .75), c0, k.mix(bark, (.060, .100, .022), (.230, .310, .070)))
    c0 = k.mix(m('MULTIPLY', step(lo, .84, .98), step(k.noise(k.vec('MULTIPLY', v, (110., 7., 110.)), 1., 4.), .34, .60, .25, 1.)), c0, (.560, .430, .250))          # where it broke
    c0 = k.mix(step(lo, 1.0, 1.12), c0, (.010, .008, .006))          # hollow and black inside
    c0 = k.vec('SCALE', c0, scale=step(lo, .0, .30, .50, 1.))
    strand = k.mix(k.noise(v, 45., 3.), (.060, .110, .020), (.280, .380, .070))
    leaf = k.mix(lo, (.120, .220, .036), (.340, .430, .090))
    green = k.mix(step(is_, 1.4, 1.6), strand, leaf)
    snag_ = k.set(Base_Color=k.mix(step(is_, .4, .6), c0, green), Roughness=.72, Specular_IOR_Level=.4, Normal=k.bump(m('MULTIPLY', bark, step(is_, .6, .4)), .008, 1.))

    # ------------------------------------------------ teeth and claws
    k = Look('croc.eye.tooth')          # the second word keeps the scene's water from darkening them: teeth are wet and pale
    m, step = k.math, k.step
    v, lo = k.at('rest', True), k.at('long')
    streak = k.noise(k.vec('MULTIPLY', v, (420., 38., 420.)), 1., 3.)
    ivory = k.mix(step(m('MULTIPLY_ADD', m('SUBTRACT', streak, .5), .5, lo), .22, .62), (.360, .215, .090), (.900, .790, .560))
    ivory = k.vec('SCALE', ivory, scale=step(streak, .30, .66, .62, 1.12))
    nail = k.mix(lo, (.060, .052, .038), (.020, .017, .013))
    claw_ = k.set(Base_Color=k.mix(k.at('tooth'), nail, ivory), Roughness=.22, Specular_IOR_Level=.5, Coat_Weight=.6, Coat_Roughness=.05, Normal=k.bump(streak, .0010, .6))
    slots(o, clip, {p: dict(eye=eye, rim=rim, snag=snag_, claw=claw_).get(p, skin) for p in clip.parts})
    return o
