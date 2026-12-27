# SPDX-License-Identifier: MIT
"""What each thing of the trap is made of, as nodes for Cycles: on the sculpt for pictures, and the same nodes are baked onto the models of the game. Nothing here depends on where one looks from, for that can't be baked.
Colours are how much light comes back, linear. The game's own things were the measure: celestium is a dark blue-green metal with an oily shimmer and lines like in water, its fittings are old bronze."""
import math
import os
import bpy

TEX = os.environ.get('TEX', '')          # our dragon's textures
POINT = []          # not empty: how pointed a place is comes from the corners themselves (levels.py), for while baking Cycles doesn't know it
GLASS = [0., 1.]          # how low and how high the flask's glass is; look.py says it


class N:
    """A material, written down shortly. Whatever is given to an input may be a number, a colour or what another node gives."""
    def __init__(s, name):
        s.m = bpy.data.materials.new(name); s.m.use_nodes = True; s.t = s.m.node_tree; s.b = next(n for n in s.t.nodes if n.type == 'BSDF_PRINCIPLED'); s.geo = s.new('ShaderNodeNewGeometry'); s.pos = s.geo.outputs['Position']; s.uv = s.new('ShaderNodeUVMap').outputs[0]
        x = s.new('ShaderNodeSeparateXYZ', s.pos); s.x, s.y, s.z = x.outputs; x = s.new('ShaderNodeSeparateXYZ', s.uv); s.u, s.v = x.outputs[0], x.outputs[1]

    def new(s, kind, *into, **props):
        n = s.t.nodes.new(kind)
        for k, v in props.items(): setattr(n, k, v)
        for i, v in enumerate(into):
            if v is not None: s.put(n.inputs[i], v)
        return n

    def put(s, i, v):
        if hasattr(v, 'is_output'): s.t.links.new(v, i)
        else: i.default_value = (*v, 1.) if isinstance(v, tuple) and len(v) == 3 and i.type == 'RGBA' else v

    def set(s, **kw):
        for k, v in kw.items(): s.put(s.b.inputs[k.replace('_', ' ')], v)
        return s.m

    def do(s, op, a, b=None, c=None): return s.new('ShaderNodeMath', a, b, c, operation=op).outputs[0]
    def add(s, a, b): return s.do('ADD', a, b)
    def mul(s, a, b): return s.do('MULTIPLY', a, b)
    def sub(s, a, b): return s.do('SUBTRACT', a, b)
    def inv(s, a): return s.sub(1., a)
    def step(s, a, lo, hi, to0=0., to1=1.): n = s.new('ShaderNodeMapRange', a, lo, hi, to0, to1, interpolation_type='SMOOTHSTEP'); return n.outputs[0]

    def mix(s, f, a, b, mode='MIX'):
        n = s.t.nodes.new('ShaderNodeMix'); n.data_type = 'RGBA'; n.blend_type = mode; n.clamp_factor = True; s.put(n.inputs[0], f); s.put(n.inputs[6], a); s.put(n.inputs[7], b); return n.outputs[2]

    def ramp(s, f, *stops):
        n = s.new('ShaderNodeValToRGB', f); e = n.color_ramp.elements
        while len(e) < len(stops): e.new(.5)
        for q, (at, c) in zip(e, stops): q.position = at
        for q, (at, c) in zip(e, stops): q.color = (*c, 1.)
        return n.outputs[0]

    def noise(s, scale, detail=4., rough=.55, bent=0., at=None, squash=None):
        v = at or s.pos
        if squash: v = s.new('ShaderNodeVectorMath', v, squash, operation='MULTIPLY').outputs[0]
        n = s.new('ShaderNodeTexNoise'); s.put(n.inputs['Vector'], v)
        for k, q in (('Scale', scale), ('Detail', detail), ('Roughness', rough), ('Distortion', bent)): s.put(n.inputs[k], q)
        return n.outputs[0]

    def cells(s, scale, feature='F1', at=None): n = s.new('ShaderNodeTexVoronoi', feature=feature); s.put(n.inputs['Vector'], at or s.pos); s.put(n.inputs['Scale'], scale); return n
    def hidden(s, far, samples=8): n = s.new('ShaderNodeAmbientOcclusion', samples=samples); s.put(n.inputs['Distance'], far); return s.inv(n.outputs['AO'])          # 0: open, 1: deep between other things

    def edges(s, r):
        """1 where it is bent sharply outwards: there it is worn."""
        b = s.new('ShaderNodeBevel', samples=6); s.put(b.inputs['Radius'], r); d = s.new('ShaderNodeVectorMath', b.outputs[0], s.geo.outputs['Normal'], operation='DOT_PRODUCT').outputs['Value']; return s.step(s.inv(d), .015, .16)

    def bump(s, h, far, much=1., under=None):
        n = s.new('ShaderNodeBump'); s.put(n.inputs['Strength'], much); s.put(n.inputs['Distance'], far); s.put(n.inputs['Height'], h)
        if under: s.put(n.inputs['Normal'], under)
        return n.outputs[0]

    def earth(s, colour, rough, metal=None, up=.55, much=1.):
        """Splashed earth on whatever stands on the ground."""
        f = s.mul(s.step(s.add(s.z, s.mul(s.sub(s.noise(5., 5.), .5), up * 1.5)), up, .02), much); fine = s.noise(38., 4.); e = s.ramp(fine, (.3, (.045, .032, .021)), (.7, (.115, .083, .055)))
        return s.mix(f, colour, e), s.add(s.mul(rough, s.inv(f)), s.mul(f, .93)), None if metal is None else s.mul(metal, s.inv(f))


def rain(m, much=1.):
    """What the rain has washed down over the years: thin dark streaks, from top to bottom."""
    return m.mul(m.mul(m.step(m.noise(1., 5., .62, .15, squash=(13., 13., .85)), .50, .70), m.step(m.noise(1.7, 3.), .34, .60)), much)


def steel(name='steel'):
    """Celestium: nearly black, blue and green, with a film like oil on water; the lines in it are seen in the shine more than in the colour."""
    m = N(name); big, mid, fine = m.noise(1.1, 3., .5, .8), m.noise(7., 6., .62), m.noise(75., 4.); far = m.noise(1.5, 3., .45, 1.3, squash=(1., 1., .55)); lines = m.do('POWER', m.do('ABSOLUTE', m.do('SINE', m.mul(far, 70.))), 3.)
    dent = m.new('ShaderNodeTexVoronoi', feature='SMOOTH_F1'); m.put(dent.inputs['Vector'], m.pos); m.put(dent.inputs['Scale'], 17.); dent = dent.outputs['Distance']
    c = m.ramp(big, (.30, (.016, .060, .050)), (.46, (.020, .056, .066)), (.60, (.022, .040, .074)), (.72, (.044, .036, .066))); c = m.mix(m.mul(lines, m.step(mid, .35, .65, .05, .26)), c, (.070, .190, .200)); c = m.mix(m.step(mid, .46, .74, 0., .65), c, (.017, .028, .032))
    worn_, deep = m.mul(m.edges(.022), m.step(mid, .30, .50)), m.hidden(.11); scratch = m.mul(m.step(m.noise(1., 3., .7, 0., squash=(60., 60., 5.)), .66, .74), m.step(m.noise(3.1, 4.), .44, .58)); c = m.mix(m.do('MAXIMUM', m.mul(worn_, .9), m.mul(scratch, .60)), c, (.36, .50, .52))
    dirt = m.do('MAXIMUM', m.mul(m.step(deep, .20, .62), m.step(m.noise(15., 5.), .30, .60, .5, 1.)), rain(m, .72)); dirt = m.do('MAXIMUM', dirt, m.mul(m.step(m.noise(4.3, 7., .68), .52, .63), .72)); c = m.mix(dirt, c, m.ramp(fine, (.3, (.022, .019, .015)), (.7, (.060, .050, .038))))
    r = m.add(m.add(.20, m.mul(mid, .26)), m.sub(m.mul(lines, .09), m.mul(worn_, .10))); r = m.add(m.mul(r, m.inv(dirt)), m.mul(dirt, .84)); c, r, metal = m.earth(c, r, m.sub(1., m.mul(dirt, .85)), .55, .95)
    return m.set(Base_Color=c, Roughness=r, Metallic=metal, Normal=m.bump(m.add(m.add(m.mul(mid, .7), m.mul(dent, .9)), m.sub(m.mul(m.step(lines, .55, .95), -.30), m.mul(scratch, .5))), .005, .75))


def trim(name='trim'):
    """Old bronze: brown and dull, green where water stands, bright only where hands and ropes have been."""
    m = N(name); big, mid = m.noise(3., 5.), m.noise(20., 6., .62); c = m.ramp(big, (.30, (.105, .056, .024)), (.52, (.190, .110, .046)), (.72, (.265, .165, .072))); c = m.mix(m.step(mid, .44, .68, 0., .6), c, (.060, .034, .018)); worn_, deep = m.mul(m.edges(.012), m.step(mid, .34, .56)), m.hidden(.08)
    c = m.mix(m.mul(worn_, .9), c, (.62, .44, .22)); green = m.mul(m.step(m.add(deep, m.mul(rain(m), .35)), .10, .40), m.step(m.noise(6., 6., .65), .46, .60)); c = m.mix(m.mul(green, .75), c, m.ramp(mid, (.35, (.040, .085, .066)), (.65, (.115, .200, .150)))); dirt = m.do('MAXIMUM', m.step(deep, .30, .72), rain(m, .6)); c = m.mix(dirt, c, (.024, .016, .010))
    r = m.add(m.add(.36, m.mul(mid, .26)), m.sub(m.mul(green, .3), m.mul(worn_, .14))); r = m.add(m.mul(r, m.inv(dirt)), m.mul(dirt, .86)); metal = m.sub(1., m.do('MINIMUM', m.add(m.mul(green, .8), m.mul(dirt, .85)), 1.)); c, r, metal = m.earth(c, r, metal, .48, .95)
    return m.set(Base_Color=c, Roughness=r, Metallic=metal, Normal=m.bump(mid, .004, .7))


def wood(name='wood', wide=9., fast=1.):
    """Tropical wood that has stood outside: red brown inside, silver grey where sun and rain get at it, dark in its cracks and below the iron, moss where it stays wet."""
    m = N(name); a = m.mul(m.u, 2 * math.pi); q = m.new('ShaderNodeCombineXYZ', m.mul(m.do('COSINE', a), wide), m.mul(m.do('SINE', a), wide), m.mul(m.v, fast)).outputs[0]; grain = m.noise(2.6, 7., .64, 0., at=q); fibre = m.noise(11., 4., .7, 0., at=q); broad = m.noise(.9, 4., .55, .5)
    c = m.ramp(grain, (.28, (.034, .018, .011)), (.44, (.092, .047, .026)), (.60, (.165, .090, .050)), (.78, (.235, .150, .090))); c = m.mix(m.step(broad, .35, .65, 0., .7), c, (.066, .034, .020))
    high = m.step(m.new('ShaderNodeAttribute', attribute_name='point').outputs['Fac'] if POINT else m.geo.outputs['Pointiness'], .485, .530); grey = m.mul(m.mul(high, m.step(m.noise(1.9, 6., .62), .34, .56)), m.step(fibre, .30, .60, .35, .88)); c = m.mix(grey, c, m.ramp(fibre, (.3, (.120, .105, .086)), (.7, (.275, .245, .205)))); crack = m.do('MAXIMUM', m.step(m.do('ABSOLUTE', m.sub(m.noise(6.5, 7., .60, 0., at=q), .5)), .016, .0), m.mul(m.step(m.do('ABSOLUTE', m.sub(m.noise(19., 5., .6, 0., at=q), .5)), .020, .0), .6)); c = m.mix(m.mul(crack, .85), c, (.012, .008, .006)); deep = m.hidden(.18); c = m.mix(m.step(deep, .16, .66, 0., .95), c, (.012, .008, .006)); c = m.mix(rain(m, .40), c, (.026, .019, .014))
    side = m.new('ShaderNodeVectorMath', m.geo.outputs['Normal'], (-.62, .72, .35), operation='DOT_PRODUCT').outputs['Value']; wet = m.do('MAXIMUM', m.step(side, -.35, .6), m.step(deep, .10, .45, 0., .75)); moss = m.mul(m.mul(m.step(m.noise(3.0, 8., .70), .44, .56), wet), m.step(m.z, 7.5, .6, .22, 1.)); green = m.ramp(m.noise(55., 4.), (.3, (.028, .036, .009)), (.7, (.120, .130, .036))); c = m.mix(m.mul(moss, .92), c, green)
    r = m.add(m.add(.66, m.mul(grain, .2)), m.mul(moss, .12)); c, r, _ = m.earth(c, r, None, 1.0, .9); return m.set(Base_Color=c, Roughness=r, Specular_IOR_Level=.35, Normal=m.bump(m.sub(m.add(m.add(grain, m.mul(fibre, .5)), m.mul(m.mul(moss, m.noise(110., 3.)), 1.0)), m.mul(crack, .8)), .024, .8))


def strands(m, k):
    q = m.add(m.mul(m.u, k), m.mul(m.v, k * .87)); return m.do('POWER', m.do('ABSOLUTE', m.do('SINE', m.mul(q, math.pi))), .5), q


def rope(name, k=3., dark=(.030, .016, .008), light=(.235, .140, .066), pale=(.42, .30, .17), grease=.40):
    """Leather and fibre, laid in strands and greased; where it rubs it is pale."""
    m = N(name); h, q = strands(m, k); hair = m.do('ABSOLUTE', m.do('SINE', m.mul(m.add(m.mul(q, 7.), m.mul(m.v, 5.)), math.pi))); spot = m.noise(7., 4.); c = m.mix(m.step(h, .30, .90), dark, light); c = m.mix(m.step(spot, .40, .68, 0., .6), c, (light[0] * .42, light[1] * .38, light[2] * .36)); near = m.hidden(.13)
    wear = m.mul(m.mul(m.step(near, .14, .40), m.step(h, .52, .95)), m.step(m.noise(19., 5.), .30, .54)); wear = m.do('MAXIMUM', wear, m.mul(m.mul(m.step(m.noise(2.6, 5.), .56, .70), m.step(h, .80, 1.)), .75)); c = m.mix(m.mul(wear, .95), c, pale); c = m.mix(m.mul(m.step(near, .45, .90), .8), c, (.010, .006, .004))
    r = m.add(m.add(grease, m.mul(spot, .18)), m.mul(wear, .30)); c, r, _ = m.earth(c, r, None, .22, .8); return m.set(Base_Color=c, Roughness=r, Specular_IOR_Level=.55, Normal=m.bump(m.add(h, m.mul(hair, .13)), .012 if k > 4 else .014, .8))


def leather(name, size=60.):
    """The water reptile's: small shields of a red brown, dark between them."""
    m = N(name); a = m.cells(size); e = m.cells(size, 'DISTANCE_TO_EDGE'); rim = m.step(e.outputs['Distance'], .02, .20); tone = m.new('ShaderNodeSeparateColor', a.outputs['Color']).outputs[0]; c = m.mix(rim, (.040, .013, .008), m.mix(tone, (.120, .038, .022), (.225, .080, .044))); near = m.hidden(.07); wear = m.mul(m.edges(.006), m.step(m.noise(24., 4.), .40, .62)); c = m.mix(m.mul(wear, .6), c, (.36, .19, .115)); c = m.mix(m.step(near, .30, .75, 0., .85), c, (.012, .005, .004))
    r = m.add(m.mul(m.noise(30., 3.), .18), m.mix(rim, (.70,) * 3, (.47,) * 3)); c, r, _ = m.earth(c, r, None, .16, .8); return m.set(Base_Color=c, Roughness=r, Specular_IOR_Level=.4, Normal=m.bump(rim, .0032, .7))


def core(name='core'):
    """The old core in magma gel: a black crust that has burst everywhere, and in the cracks it is orange, white only where they are widest."""
    m = N(name); n = m.noise(4.4, 6., .56, 1.5); hot = m.step(n, .47, .66); thin = m.mul(m.do('POWER', m.do('ABSOLUTE', m.do('SINE', m.mul(m.noise(3.1, 4., .5, 1.2), 34.))), 12.), .42); lit = m.do('MAXIMUM', hot, thin); crust = m.noise(26., 6., .65)
    c = m.ramp(lit, (.0, (.80, .060, .002)), (.35, (1., .190, .006)), (.70, (1., .360, .030)), (1., (1., .620, .190))); return m.set(Base_Color=m.ramp(crust, (.3, (.008, .006, .006)), (.7, (.060, .044, .038))), Emission_Color=c, Emission_Strength=m.add(m.mul(m.do('POWER', lit, 1.4), 5.2), .05), Roughness=m.step(crust, .3, .7, .45, .85), Normal=m.bump(m.sub(m.mul(crust, .4), lit), .014, .9))


def essence(name='glass'):
    """Vorgoth's: a dark red that is lit from inside, pale threads in it, and black above."""
    m = N(name); t = m.new('ShaderNodeMapRange', m.z, GLASS[0], GLASS[1], 0., 1.).outputs[0]; cloud = m.noise(9., 5., .6, 1.2); lit = m.step(m.add(t, m.mul(m.sub(cloud, .5), .7)), .62, .10); web = m.mul(m.step(m.cells(21., 'DISTANCE_TO_EDGE', m.new('ShaderNodeVectorMath', m.pos, m.new('ShaderNodeVectorMath', m.new('ShaderNodeTexNoise', None, None, 14.).outputs[1], (.05, .05, .05), operation='MULTIPLY').outputs[0], operation='ADD').outputs[0]).outputs['Distance'], .060, .0), m.step(m.noise(7., 3.), .44, .60))
    c = m.mix(lit, (.012, .006, .014), m.mix(cloud, (.075, .002, .004), (.300, .008, .007))); c = m.mix(m.mul(web, .5), c, (.30, .20, .30)); e = m.mix(m.mul(web, .55), m.mix(cloud, (.55, .004, .004), (1., .035, .012)), (.62, .30, .46)); return m.set(Base_Color=c, Roughness=.13, Coat_Weight=1., Coat_Roughness=.04, Emission_Color=e, Emission_Strength=m.mul(m.do('POWER', lit, 1.8), .17))


def flesh(name='flesh'): m = N(name); n = m.noise(40., 5.); return m.set(Base_Color=m.ramp(n, (.3, (.030, .008, .006)), (.7, (.130, .034, .024))), Roughness=.62, Normal=m.bump(n, .006, .8))
def stone(name='stone'): m = N(name); n = m.noise(12., 7., .65); c = m.ramp(n, (.3, (.060, .054, .046)), (.7, (.215, .195, .165))); c, r, _ = m.earth(c, .86, None, .12, .8); return m.set(Base_Color=c, Roughness=r, Normal=m.bump(n, .012, .8))


def skin(name, piece, young=False):
    """Our dragon's own textures. The young one's head: the same skin in the colours the game gives it, a grey mauve with horns of a blue slate; dead, so nothing in it glows."""
    m = N(name); uv = m.uv; tex = lambda what, data=True: m.new('ShaderNodeTexImage', uv, image=image(f'{piece}_{what}.png', data)); a, orm, nor = tex('albedo', False), tex('orm'), tex('normal'); q = m.new('ShaderNodeSeparateColor', orm.outputs[0]); c = a.outputs[0]; k = dict(Roughness=q.outputs[1], Metallic=q.outputs[2])
    if piece == 'head': glow = tex('glow', False).outputs[0]
    if piece == 'wing': k['Alpha'] = a.outputs[1]
    if young:
        # brightness alone tells skin from teeth: what is pale is bone, and hers is ochre
        grey = m.new('ShaderNodeRGBToBW', c).outputs[0]; own = m.mix(.35, grey, c); spot = m.noise(9., 5., .6)
        if piece == 'horn': c = m.mix(.15, m.mix(m.step(m.z, 1.62, 1.78), m.ramp(grey, (.02, (.050, .030, .014)), (.25, (.205, .140, .066)), (.60, (.400, .300, .165))), m.ramp(grey, (.02, (.018, .021, .030)), (.22, (.070, .080, .105)), (.60, (.185, .195, .215)))), own)
        else: c = m.mix(.20, m.ramp(grey, (.01, (.020, .016, .017)), (.09, (.088, .073, .075)), (.24, (.215, .182, .178)), (.46, (.330, .265, .200)), (.70, (.430, .320, .170))), own); c = m.mix(m.step(spot, .48, .68, 0., .45), c, (.070, .052, .066))
        if piece == 'head': g = m.new('ShaderNodeRGBToBW', glow).outputs[0]; c = m.mix(m.step(g, .02, .25), c, (.085, .022, .020))
        c = m.mix(m.mul(m.hidden(.10), .7), c, (.020, .009, .009)); k['Roughness'] = m.do('MAXIMUM', q.outputs[1], .60); k['Specular_IOR_Level'] = .32
    elif piece == 'head': k |= dict(Emission_Color=m.mix(1., glow, (.22, .055, .01), 'MULTIPLY'), Emission_Strength=1.)
    n = m.new('ShaderNodeNormalMap', 1., nor.outputs[0]); return m.set(Base_Color=c, Normal=n.outputs[0], **k)


def image(name, data):
    i = bpy.data.images.get(name) or bpy.data.images.load(f'{TEX}/{name}', check_existing=True); i.name = name; i.colorspace_settings.name = 'Non-Color' if data else 'sRGB'; return i


MADE = dict(steel=steel, trim=trim, wood=wood, thinwood=lambda n: wood(n, 6.5, 2.6), rope=lambda n: rope(n), net=lambda n: rope(n, 5., (.012, .008, .006), (.098, .062, .042), (.300, .165, .090), .46), pale=lambda n: rope(n, 3., (.050, .030, .016), (.300, .205, .110), (.46, .35, .22), .55), cord=lambda n: rope(n, 3., (.030, .018, .010), (.210, .135, .070), (.38, .28, .17), .5), strap=lambda n: leather(n, 48.), strapcord=lambda n: leather(n, 85.), core=core, glass=essence, flesh=flesh, stone=stone, coat=lambda n: gel(n))


def gel(name='coat'):
    m = N(name); n = m.noise(9., 6., .6, .8); c = m.ramp(n, (.35, (.010, .008, .008)), (.65, (.050, .038, .034))); return m.set(Base_Color=c, Roughness=m.step(n, .3, .7, .35, .75), Normal=m.bump(n, .008, .8))


def kind(name, what):
    """Which paint a part wears. What is wound around the posts holds them together: the reptile's leather."""
    if name.startswith('dragon.'): return 'our.' + name.split('.')[1]
    if name.startswith('bait.head.') and what in ('dragon', 'horn', 'wing'): return 'young.' + name.split('.')[-1]
    if what == 'wood' and not name.startswith(('post_a.', 'post_b.')) and name not in ('post_a', 'post_b') or '.brace' in name and what == 'wood': return 'thinwood'
    return 'strapcord' if '.wound' in name and what in ('rope', 'cord') else what


def of(what):
    if '.' in what: who, piece = what.split('.'); return skin(what, piece, who == 'young')
    return MADE[what](what)


# ---- where it stands, for the pictures

def soil(name='ground'):
    m = N(name); a, b = m.noise(.55, 6., .6, .6), m.noise(9., 7., .62); worn = m.new('ShaderNodeAttribute', attribute_name='worn').outputs['Fac']; g = m.ramp(b, (.30, (.020, .024, .009)), (.70, (.075, .080, .030))); e = m.ramp(b, (.28, (.032, .022, .014)), (.62, (.110, .078, .050)), (.80, (.185, .145, .100))); f = m.do('MAXIMUM', worn, m.step(a, .54, .66)); return m.set(Base_Color=m.mix(f, g, e), Roughness=.94, Specular_IOR_Level=.25, Normal=m.bump(b, .035, .9))


def blades(name='grass'):
    m = N(name); r = m.new('ShaderNodeAttribute', attribute_name='each').outputs['Fac']; far = m.noise(.25, 3.); c = m.ramp(r, (.0, (.050, .075, .018)), (.45, (.090, .120, .030)), (.8, (.150, .150, .050)), (1., (.260, .215, .110))); c = m.mix(m.step(far, .4, .65, 0., .45), c, (.170, .150, .060)); c = m.mix(m.step(m.v, .75, .0, 0., .8), c, (.018, .020, .008)); return m.set(Base_Color=c, Roughness=.62, Specular_IOR_Level=.3)


def height(x, z):
    import numpy as np
    y = .05 * np.sin(x * .31 + 1) * np.sin(z * .27) - .02; far = np.maximum(np.hypot(x, z - 8) - 42, 0); return y + .0016 * far ** 2 * (.6 + .4 * np.sin(x * .06 + z * .05))


FEET = ((6.35, 0, 1.75), (-6.35, 0, 1.75), (0, 15, 1.0), (0, 5, 2.2), (0, 8, 2.4), (8.6, -4., .5), (-8.6, -4., .5), (0, -5.3, .6))


def worn(x, z):
    """0: grass grows, 1: trodden earth."""
    import numpy as np
    w = np.zeros_like(x); wave = .45 * np.sin(x * 2.1 + z * .7) + .35 * np.sin(z * 2.9 - x * .8) + .25 * np.sin(x * 5.3 + 1) * np.sin(z * 4.7)
    for a, b, r in FEET: w = np.maximum(w, 1 - np.clip((np.hypot(x - a, z - b) + wave * .5 - r * .62) / (r * .75), 0, 1))
    return w


def meadow(collection, many=int(os.environ.get('GRASS', 700000))):
    import numpy as np
    g = np.random.default_rng(5); n = 321; q = np.linspace(-75, 95, n); X, Z = np.meshgrid(q, q, indexing='ij'); X, Z = X.ravel(), Z.ravel(); i = np.arange(n * n).reshape(n, n); F = np.stack([i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[1:, :-1]], -1).reshape(-1, 4)

    def put(name, V, F, mat, **at):
        me = bpy.data.meshes.new(name); me.vertices.add(len(V)); me.vertices.foreach_set('co', V.astype(np.float32).ravel()); k = F.shape[1]; me.loops.add(F.size); me.loops.foreach_set('vertex_index', F.astype(np.int32).ravel()); me.polygons.add(len(F)); me.polygons.foreach_set('loop_start', np.arange(0, F.size, k, dtype=np.int32)); me.update(calc_edges=True); me.polygons.foreach_set('use_smooth', np.ones(len(F), bool))
        for key, v in at.items():
            if key == 'uv': u = me.uv_layers.new(); u.data.foreach_set('uv', v[F.ravel()].astype(np.float32).ravel())
            else: me.attributes.new(key, 'FLOAT', 'POINT').data.foreach_set('value', v.astype(np.float32))
        o = bpy.data.objects.new(name, me); collection.objects.link(o); me.materials.append(mat); return o
    fine = np.concatenate([np.linspace(-75, -14, 60, endpoint=False), np.linspace(-14, 26, 401), np.linspace(26, 95, 60)[1:]]); m = len(fine); X, Z = [a.ravel() for a in np.meshgrid(fine, fine, indexing='ij')]; i = np.arange(m * m).reshape(m, m); F = np.stack([i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[1:, :-1]], -1).reshape(-1, 4); put('ground', np.stack([X, -Z, height(X, Z)], 1), F, soil(), worn=worn(X, Z))
    # near the trap and where one stands to look at it grass is thick, far away there is less of it
    r = 62 * g.random(many) ** .75; a = g.random(many) * 2 * np.pi; x, z = r * np.cos(a) + 3, r * np.sin(a) + 9; k = (g.random(many) > worn(x, z) * 1.02) & (np.sin(x * .55 + 1.3 * np.sin(z * .33)) + np.sin(z * .61 + x * .2) + g.normal(size=many) * .8 > -1.5); x, z, r = x[k], z[k], r[k]; n = len(x)
    clump = .6 + .4 * np.sin(x * 1.7 + 2 * np.sin(z * 1.1)) * np.sin(z * 1.9); h = (.09 + .20 * g.random(n) ** 1.6) * (.7 + .8 * clump) * (1 + r / 60); a = g.random(n) * 2 * np.pi; side = np.stack([np.cos(a), np.sin(a)], 1) * (.0035 + r[:, None] * .00022); lean = np.stack([np.cos(a * 7), np.sin(a * 7)], 1) * (h * (.25 + .6 * g.random(n)))[:, None]; foot = np.stack([x, z], 1); y = height(x, z) - .01; V, U = [], []
    for t in (0., .45, .8):
        for s in (-1, 1): p = foot + lean * t ** 2 + side * s * (1 - t * .75); V.append(np.stack([p[:, 0], -p[:, 1], y + h * (t - .18 * t * t)], 1)); U.append(np.stack([np.full(n, (s + 1) / 2), np.full(n, t)], 1))
    p = foot + lean; V.append(np.stack([p[:, 0], -p[:, 1], y + h * .82], 1)); U.append(np.stack([np.full(n, .5), np.ones(n)], 1)); b = np.arange(n)[:, None]; tri = np.concatenate([np.array([[0, 1, 3], [0, 3, 2], [2, 3, 5], [2, 5, 4], [4, 5, 6]])[None] * n + b[:, None] * 1], 1).reshape(-1, 3); put('grass', np.concatenate(V), tri, blades(), uv=np.concatenate(U), each=np.tile(g.random(n), 7)); print('blades', n, flush=True)


#            sun: how high, from where, how strong, colour          sky: how high its sun is, how strong          exposure
LIGHT = dict(day=((40, 58), 4.4, (1., .94, .86), 40, .20, .30), dusk=((5., 254), 1.5, (1., .48, .20), 2.0, .16, .85), night=((38, 345), 1.0, (.58, .74, 1.), None, .030, 1.2), shroud=((52, 62), 2.6, (.74, .88, 1.), None, .55, .35))


def light(kind_, sun, world, scene):
    (up, way), much, colour, sky, strength, exposure = LIGHT[kind_]; e, a = math.radians(up), math.radians(way); to = (math.cos(e) * math.sin(a), -math.cos(e) * math.cos(a), math.sin(e))
    from mathutils import Vector
    sun.rotation_euler = Vector(to).to_track_quat('Z', 'Y').to_euler(); sun.data.energy, sun.data.color, sun.data.angle = much, colour, math.radians(.7 if kind_ != 'shroud' else 25); t = world.node_tree; t.nodes.clear(); out = t.nodes.new('ShaderNodeOutputWorld'); bg = t.nodes.new('ShaderNodeBackground'); t.links.new(bg.outputs[0], out.inputs[0]); bg.inputs[1].default_value = strength
    if sky is not None:
        s = t.nodes.new('ShaderNodeTexSky'); s.sky_type = next(k.identifier for k in s.bl_rna.properties['sky_type'].enum_items if 'SCATTERING' in k.identifier or 'NISHITA' in k.identifier); s.sun_disc = False; s.sun_elevation = math.radians(sky); s.sun_rotation = math.pi - a if kind_ == 'dusk' else a; t.links.new(s.outputs[0], bg.inputs[0])
    else: bg.inputs[0].default_value = (.10, .22, .55, 1.) if kind_ == 'night' else (.20, .36, .48, 1.)
    fog = bpy.data.objects.get('fog')
    if not fog:
        bpy.ops.mesh.primitive_cube_add(size=1, location=(0, -8, 7)); fog = bpy.context.object; fog.name = 'fog'; fog.scale = (150, 150, 17); f = bpy.data.materials.new('fog'); f.use_nodes = True; n = f.node_tree; n.nodes.clear(); o, v = n.nodes.new('ShaderNodeOutputMaterial'), n.nodes.new('ShaderNodeVolumeScatter'); v.inputs['Color'].default_value = (.52, .74, .86, 1.); v.inputs['Density'].default_value = .042; v.inputs['Anisotropy'].default_value = .25; n.links.new(v.outputs[0], o.inputs['Volume']); fog.data.materials.append(f)
    fog.hide_render = kind_ != 'shroud'; scene.cycles.volume_bounces = 3
    scene.view_settings.exposure = exposure


def bloom(scene, much=.35):
    """What a camera, and the game, make of something very bright."""
    t = bpy.data.node_groups.new('bloom', 'CompositorNodeTree'); t.interface.new_socket('Image', in_out='OUTPUT', socket_type='NodeSocketColor'); a, g, o = t.nodes.new('CompositorNodeRLayers'), t.nodes.new('CompositorNodeGlare'), t.nodes.new('NodeGroupOutput')
    for k, v in (('Type', 'Bloom'), ('Quality', 'High'), ('Threshold', 1.6), ('Strength', much), ('Size', .45)):
        if k in g.inputs: g.inputs[k].default_value = v
    t.links.new(a.outputs['Image'], g.inputs['Image']); t.links.new(g.outputs[0], o.inputs[0]); scene.compositing_node_group = t; scene.render.use_compositing = True
