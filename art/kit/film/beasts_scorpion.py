# SPDX-License-Identifier: MIT
"""How the scorpion built anew (art/scorpion2) looks. The same call as beasts.scorpion:

    import beasts_scorpion
    beasts_scorpion.scorpion(o, beast, CLIP, sand=1.)          # o: kit.mesh('beast', animal(0.), beast.F)
    beasts_scorpion.loose(sand, beast, CLIP, layer, 'sand', mats, animal, beast.F, 3, True)          # in place of sand.show(...): no sand on hairs, thorns and grains

An old animal of the desert: dark, dull horn with darker keels, their grains rubbed pale and smooth; pale skin in the joints; hands red-brown, their fingers near black and polished; bulb and sting amber that lets a little
light through; scratches; the sand it broke out of in every furrow, under every rim and between the grains, and as a film where it can lie.
The broad colours lie on the corners. The fine relief is the sculpt's own rule (scorpion2/see.cpp), worked out in the plate's own directions, so that it follows every plate and stays on it in every movement.
Where sand can lie is worked out once, on the standing animal: it doesn't wander over the horn when a limb turns."""
import numpy as np

from beasts import SAND, Corners, Look, put, slots, smooth

STANDS = 1.9          # own second at which it stands; what looks up then carries the film of sand


def A(*x):
    return np.array(x, float)


def upward(clip, t):
    """How far every corner looks up on the animal at own second t."""
    X, F = clip(t), clip.F
    n = np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]])
    N = np.stack([np.bincount(F.ravel(), np.repeat(n[:, k], 3), len(X)) for k in range(3)], 1)
    return N[:, 2] / np.maximum(np.linalg.norm(N, axis=1), 1e-12)


def sand_on(clip, path):
    """Where the scene's own loose sand may lie, for every corner: (never: hairs, thorns, teeth, eyes, grains, joints, the insides of plates; how thick 0..1: it runs out towards rims and torn edges)."""
    c, F = Corners(clip, path), clip.F
    P, g = c.P, c.get
    ends = c.on('tail', 'sting', 'claw_3', 'claw_finger', 'leg1_3', 'leg2_3', 'leg3_3', 'leg4_3')
    never = ~c.part('clay') | (g('own') != .5) | (g('under') > .5) | ends
    n = sum(w * np.sin(P @ np.array(k) + w * 9) for w, k in ((.5, (7, 3, 5)), (.45, (-6, 9, 8)), (.4, (15, -11, 9)), (.35, (9, 21, -17)), (.3, (-31, 18, 23)), (.25, (41, 33, -29))))
    q = n + .5 * g('pit')
    lay = np.where(c.on('leg', 'claw', 'jaw'), smooth(q, .15, .60), smooth(n, -1.5, -.5))          # on what is steep only patches stay; nothing on the tail: it whips upright, and there patches looked cut out
    lay = np.where((g('open') > .5) & ~never & (g('horny') < .1) & (g('scar') < .5), lay, 0.)
    E = np.unique(np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1), axis=0)
    m = np.maximum(np.bincount(E.ravel(), minlength=len(P)), 1)
    for _ in range(14):          # about a hand's breadth: a heap runs out flat, it has no cliff at its edge
        lay = np.minimum(lay, .35 * lay + .65 * (np.bincount(E[:, 0], lay[E[:, 1]], len(P)) + np.bincount(E[:, 1], lay[E[:, 0]], len(P))) / m)
    return never, lay


def loose(sand, clip, path, layer, *a):
    """In place of sand.show(name, mats, skin, F, layer, ...): a = the same words without `layer`. Loose sand made for a smooth body turned every hair into a thick roll."""
    never, lay = sand_on(clip, path)
    lies = sand._lies
    sand._lies = lambda k, P, N: lies(k, P, N) * lay
    name, mats, skin, F, *more = a
    return sand.show(name, mats, skin, F, np.where(never, -1, layer), *more)


def scorpion(o, clip, path, sand=1., edge=1.):
    """sand: how much painted sand lies on it; edge: how much of a sun behind it comes through its thin edges (0: none)."""
    c = Corners(clip, path)
    P, n = c.P, len(c.P)
    g = c.get
    mix = lambda a, b, k: a + (b - a) * np.broadcast_to(np.asarray(k, float), n)[:, None]  # noqa: E731
    keel, rim, scar, dot, tone, soft, horny, bulb, under, long = (np.clip(g(k), 0, 1) for k in ('keel', 'rim', 'scar', 'dot', 'tone', 'soft', 'horny', 'bulb', 'under', 'long'))
    clay, skin, claw, hair = c.part('clay'), c.part('shell'), c.part('claw'), c.part('snag')
    body, tail, sting, arm, hand, legs, jaw = c.on('spine', 'pelvis', 'root', 'head'), c.on('tail'), c.on('sting'), c.on('claw_1', 'claw_2'), c.on('claw_3', 'claw_finger'), c.on('leg'), c.on('jaw')

    # the horn, limb by limb
    back, flank, brown, red, straw, ink, amber, pale = A(.056, .034, .021), A(.165, .098, .049), A(.105, .056, .030), A(.150, .054, .023), A(.268, .176, .092), A(.0150, .0098, .0084), A(.225, .084, .021), A(.350, .235, .135)
    T = np.tile(brown, (n, 1))
    T[body] = mix(back * 1., flank, np.maximum(under * .8, smooth(P[:, 1], .95, .62)))[body]
    far = np.zeros(n)
    order = [q for q in c.names if q.startswith('tail')]
    for i, j in enumerate(order):
        k = c.on(j)
        far[k] = (i + np.clip(c.along(j), 0, 1)[k]) / len(order)
    T[tail] = mix(back * 1.45, back * .62 + red * .16, smooth(far, .15, .95))[tail]
    T[arm] = (.55 * brown + .45 * red)[None]
    T[hand] = red * .92
    for i in '1234':
        for s in 'LR':
            for j, a, z in (('1', brown * 1.05, straw * .80), ('2', straw * .92, straw * .74), ('3', straw * .86, brown * .80)):
                k = c.on(f'leg{i}_{j}_{s}')
                T[k] = mix(np.tile(a, (n, 1)), z, smooth(c.along(f'leg{i}_{j}_{s}'), .1, 1.))[k]
    T[jaw] = A(.190, .095, .036)
    T = mix(T, mix(np.tile(amber, (n, 1)), A(.085, .030, .012), smooth(c.along('sting'), .10, .50)), bulb * sting)
    T *= (.80 + .42 * tone)[:, None]                                                     # no two plates and no two grains alike
    T = mix(T, T * A(.40, .36, .34), .80 * smooth(keel, .15, .85) * clay * (1 - .6 * bulb))          # darker keels
    T = mix(T, T * A(.62, .55, .50), .55 * rim * clay)
    T = mix(T, ink, smooth(horny, .04, .72) * np.where(sting, .93, 1.))
    T[skin] = mix(np.tile(A(.215, .120, .062), (n, 1)), A(.120, .060, .031), .55 * under + .35 * tone)[skin]
    T[claw] = mix(T * .62, ink, smooth(long, .10, .62))[claw]
    T[claw & hand] = ink * 1.5
    T[hair] = mix(np.tile(A(.090, .045, .020), (n, 1)), A(.40, .245, .115), smooth(long, .1, .9))[hair]
    # what comes out where it is rubbed: paler horn below the dark skin of it, on fingers and thorns only a brown gleam
    dark = np.maximum(np.maximum(smooth(horny, .1, .7), claw * 1.), .45 * bulb)
    worn = mix(T * 1.9 + pale * .52, T * 2.6 + A(.040, .023, .013), dark)
    T, worn = np.clip(T, .003, .9), np.clip(worn, .004, .9)

    up = upward(clip, STANDS)
    glow = np.where(clay, .34 * bulb * (1 - .72 * smooth(horny, .1, .9)), 0.) + .14 * skin + np.where(claw, .10 * smooth(long, .55, 1.), 0.) + .05 * smooth(horny, .5, 1.) * hand + .10 * rim * clay * (1 - horny)
    thin = np.clip(np.where(clay, .90 * bulb + .85 * smooth(horny, .1, .6) + .75 * smooth(keel, .2, .8) + .50 * rim + .55 * dot, 0.) + .95 * claw + .30 * skin, 0, 1)          # where light gets through at the edge
    relief = np.where(clay, (1 - .85 * horny) * (1 - .45 * rim) * (1 - .7 * dot) * (1 - .6 * scar), np.where(skin, .5, 0.))
    slick = np.clip(np.where(clay, .85 * horny + .40 * bulb, np.where(claw, .85, np.where(skin, .12, 0.))) + .18 * jaw, 0, 1)
    feet = legs * (1 - smooth(P[:, 1], .08, .85))                                         # it stood in it up to there
    lies = np.clip(.60 + .40 * smooth(up, -.35, .45) + .25 * feet, 0, 1) * (1 - .55 * slick) * (1 - .80 * dot)
    film = np.clip(smooth(up, .30, .95) * (.62 + .30 * body + .25 * legs - .10 * hand) + .75 * feet, 0, 1) * (1 - .60 * slick) * (1 - .70 * dot)
    wear = np.clip(.55 + .70 * dot + .55 * keel + .35 * rim + .25 * hand * (1 - horny), 0, 1.2) * np.where(dot > 0, .25 + .95 * g('own') ** 1.3, 1.) * clay + .80 * claw
    for k, v in dict(rest=P, tint=T, worn=worn, grain=np.stack([g('grain0'), g('grain1'), g('grain2')], 1), big=g('big'), relief=relief, slick=slick, glow=glow, thin=thin, lies=lies, film=film, wear=wear, scar=scar,
                     nook=np.clip(g('nook'), -.6, .8), pit=np.clip(g('pit'), -.6, .8), soft=skin * 1.).items():
        put(o, k, v)

    def horn():
        k = Look('scorpion.horn')
        m, step = k.math, k.step
        v, G, slick, nook, pit = k.at('rest', True), k.at('grain', True), k.at('slick'), k.at('nook'), k.at('pit')
        cloud, mid, fine = k.noise(v, 3.1, 4.), k.noise(v, 17., 4.), k.noise(v, 120., 3.)
        # the sculpt's fine relief, in metres
        hill = lambda q, z: m('SUBTRACT', 1., m('MINIMUM', m('POWER', k.cells(q, z), 2.), 1.))  # noqa: E731
        h1, h2 = hill(G, 1.), hill(k.vec('ADD', G, (5., 9., 2.)), 2.4)
        big, relief = k.at('big'), k.at('relief')
        h = m('MULTIPLY', m('ADD', m('MULTIPLY', m('MULTIPLY', h1, big), .0032 * 1.7), m('MULTIPLY', h2, .0012 * 1.7)), relief)          # a little deeper than in the grey viewer: the camera sees the side the sky lights evenly
        h = m('MULTIPLY_ADD', m('MULTIPLY', fine, m('MULTIPLY_ADD', slick, -.8, 1.)), .0008, h)
        crack = m('MULTIPLY', m('SUBTRACT', 1., step(k.cells(G, 1., 'DISTANCE_TO_EDGE'), .015, .15)), m('MINIMUM', m('MULTIPLY_ADD', big, 1.1, .12), 1.))          # 1 in the cracks between the small hills
        crack2 = m('MULTIPLY', m('SUBTRACT', 1., step(k.cells(k.vec('ADD', G, (5., 9., 2.)), 2.4, 'DISTANCE_TO_EDGE'), .01, .16)), .45)
        low = m('MULTIPLY', m('MAXIMUM', crack, crack2), relief)
        # colour: clouds and stains, from plate to plate and within one
        t = m('MULTIPLY', step(cloud, .30, .70, .52, 1.60), step(mid, .30, .70, .74, 1.28))
        c0 = k.vec('SCALE', k.at('tint', True), scale=t)
        c0 = k.mix(m('MULTIPLY', step(k.noise(k.vec('ADD', v, (7., 3., 1.)), 6.5, 5.), .54, .70), .34), c0, k.vec('MULTIPLY', c0, (1.45, 1.05, .72)))          # rusty stains
        c0 = k.mix(m('MULTIPLY', low, .80), c0, k.vec('SCALE', c0, scale=.28))
        # rubbed: the tops of grains, keels and rims; uneven
        rub = m('MULTIPLY_ADD', mid, .55, m('MULTIPLY', fine, .45))
        top = m('MAXIMUM', step(m('MULTIPLY', nook, -1.), .10, .34), m('MULTIPLY', step(m('MULTIPLY', pit, -1.), .16, .38), .7))
        top = m('MULTIPLY', m('MULTIPLY', top, k.at('wear')), step(rub, .33, .54))
        top = m('MAXIMUM', top, m('MULTIPLY', m('MULTIPLY', step(h1, .84, .97), relief), m('MULTIPLY', step(m('MULTIPLY', cloud, m('MULTIPLY_ADD', fine, .9, .55)), .42, .60), .34)))
        # scratches: fine streaks in three directions, only in places; and the sculpt's own scars
        streaks = None
        for i, (a, s) in enumerate((((.8, .5, .33), 130.), ((-.5, .75, .43), 170.), ((.1, -.6, .79), 150.))):
            a = np.array(a) / np.linalg.norm(a)
            along = k.vec('SCALE', tuple(a), scale=k.vec('DOT_PRODUCT', v, tuple(a)))
            q = k.vec('ADD', k.vec('SCALE', k.vec('SUBTRACT', v, along), scale=s), k.vec('SCALE', along, scale=5.))
            line = m('MULTIPLY', step(k.noise(q, 1., 0.), .735, .80), step(k.noise(k.vec('ADD', v, (3. * i, 1., 8.)), 4.6, 2.), .50, .62))
            streaks = line if streaks is None else m('MAXIMUM', streaks, line)
        marks = m('MAXIMUM', m('MULTIPLY', streaks, m('SUBTRACT', .62, m('MULTIPLY', k.at('soft'), .62))), m('MULTIPLY', k.at('scar'), step(rub, .30, .56, .35, .85)))
        c1 = k.mix(m('MULTIPLY', m('MAXIMUM', top, marks), .82), c0, k.vec('SCALE', k.at('worn', True), scale=step(mid, .3, .7, .82, 1.16)))
        # what lies deep is dark ...
        deep = m('MAXIMUM', step(nook, .06, .34), m('MULTIPLY', step(pit, .04, .30), .8))
        c2 = k.mix(m('MULTIPLY', deep, .66), c1, k.vec('SCALE', c1, scale=.22))
        # ... and full of sand: in furrows, under rims, between grains, then as a film on what looks up
        loose = m('MULTIPLY_ADD', cloud, .55, m('MULTIPLY_ADD', mid, .50, m('MULTIPLY', fine, .35)))          # about .7
        fill = m('MULTIPLY', m('MULTIPLY_ADD', low, .36, deep), k.at('lies'))
        grit = k.noise(v, 420., 2.)
        loose = m('MULTIPLY_ADD', m('SUBTRACT', grit, .5), .28, loose)          # its edge is grains, not a line
        fill = m('MULTIPLY', step(fill, .14, .56), step(loose, .46, .74))
        thin = m('MULTIPLY', m('MULTIPLY', k.at('film'), step(loose, .56, .80)), m('MULTIPLY_ADD', low, .60, .40))
        thin = m('MULTIPLY', thin, m('SUBTRACT', 1., m('MULTIPLY', top, .75)))
        lie = m('MULTIPLY', m('MAXIMUM', fill, m('MULTIPLY', thin, .62)), sand * .90, clamp=True)
        c3 = k.mix(lie, c2, k.vec('SCALE', SAND, scale=step(grit, .30, .70, .62, 1.12)))
        # dull horn, polish where it is rubbed, dry sand
        r = m('MULTIPLY_ADD', mid, .16, m('MULTIPLY_ADD', slick, -.32, .43))
        r = m('MULTIPLY_ADD', m('MULTIPLY', top, m('SUBTRACT', 1., m('MULTIPLY', slick, .6))), -.16, r)
        r = m('MULTIPLY_ADD', low, .16, r)
        r = m('MAXIMUM', r, m('MULTIPLY', marks, .55))
        r = m('MAXIMUM', r, m('MULTIPLY', lie, .93))
        h = m('MULTIPLY_ADD', m('MULTIPLY', lie, m('ADD', .6, grit)), .0011, h)          # the sand fills the cracks and has a grain of its own
        h = m('MULTIPLY_ADD', marks, -.0009, h)
        clean = m('SUBTRACT', 1., lie)
        glow = m('MULTIPLY', k.at('glow'), clean)
        bump = k.bump(h, 1., 1.)
        k.set(Base_Color=c3, Roughness=r, Specular_IOR_Level=m('MULTIPLY_ADD', clean, .40, .10), Coat_Weight=m('MULTIPLY', clean, m('MULTIPLY_ADD', slick, .75, m('MULTIPLY', top, .18))), Coat_Roughness=.16, Normal=bump)
        k.set(Subsurface_Weight=glow, Subsurface_Scale=.10)
        k.b.inputs['Subsurface Radius'].default_value = (1., .34, .09)
        # a thin edge seen against the sun: the horn is dark, but what gets through it is warm. Real light through real depth, so it shows only where the sun stands behind
        q, f, v_ = k.N('ShaderNodeSubsurfaceScattering'), k.N('ShaderNodeLayerWeight'), k.N('ShaderNodeValue')
        v_.name, v_.outputs[0].default_value = 'edge', .72 * edge
        f.inputs['Blend'].default_value = .5
        q.inputs['Scale'].default_value, q.inputs['Radius'].default_value, q.inputs['Color'].default_value = .07, (1., .36, .10), (.95, .35, .10, 1.)
        k.put(q.inputs['Normal'], bump)
        far = m('MULTIPLY', m('MULTIPLY', k.at('thin'), clean), m('MULTIPLY', step(f.outputs['Facing'], .45, .95), v_.outputs[0]), clamp=True)
        end = next(x for x in k.nt.nodes if x.type == 'OUTPUT_MATERIAL')
        k.L(k.shade(far, k.b.outputs[0], q.outputs[0]), end.inputs[0])
        return k.m

    def bristle():
        k = Look('scorpion.hair')
        t = k.at('tint', True)
        k.set(Base_Color=t, Roughness=.38, Specular_IOR_Level=.5)
        q = k.N('ShaderNodeBsdfTranslucent')
        k.put(q.inputs['Color'], k.vec('SCALE', t, scale=1.5 + .7 * min(edge, 1.)))
        end = next(x for x in k.nt.nodes if x.type == 'OUTPUT_MATERIAL')
        k.L(k.shade(.45 + .15 * min(edge, 1.), k.b.outputs[0], q.outputs[0]), end.inputs[0])
        return k.m

    e = Look('scorpion.eye')
    eye = e.set(Base_Color=(.006, .005, .005), Roughness=.07, Specular_IOR_Level=.7, Coat_Weight=1., Coat_Roughness=.03)
    main = horn()
    slots(o, clip, {p: dict(eye=eye, snag=bristle()).get(p, main) if p in ('eye', 'snag') else main for p in clip.parts})
