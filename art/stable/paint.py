# SPDX-License-Identifier: MIT
"""What the pieces of a stable are made of, as nodes for Cycles that are baked onto the models. Colours are how much light comes back, linear. The measure is the game's early villages: heavy brown wood gone grey on top, dark iron with rust at its nails, moss
where it stays wet; broad strokes, light edges and dark grooves, as if painted.
Every solid brings along (make.py): `place` where it stands in the finished piece, `grain` the same in the wood's own axes (z: the way it grew, 0 0: its heart), `bent` how much of an edge (over 0) or a groove (under 0) it is, near and broad."""
import bpy


class N:
    """A material, written down shortly. Whatever is given to an input may be a number, a colour or what another node gives."""
    def __init__(s, name):
        s.m = bpy.data.materials.new(name); s.m.use_nodes = True; s.t = s.m.node_tree; s.b = next(n for n in s.t.nodes if n.type == 'BSDF_PRINCIPLED'); s.out = next(n for n in s.t.nodes if n.type == 'OUTPUT_MATERIAL'); s.geo = s.new('ShaderNodeNewGeometry')
        s.pos, s.grain = s.new('ShaderNodeAttribute', attribute_name='place').outputs['Vector'], s.new('ShaderNodeAttribute', attribute_name='grain').outputs['Vector']; s.x, s.y, s.z = s.apart(s.pos); s.near, s.broad, s.id = s.apart(s.new('ShaderNodeAttribute', attribute_name='bent').outputs['Vector']); s.up = s.apart(s.new('ShaderNodeAttribute', attribute_name='way').outputs['Vector'])[2]

    def apart(s, v): return s.new('ShaderNodeSeparateXYZ', v).outputs

    def new(s, kind, *into, **props):
        n = s.t.nodes.new(kind)
        for k, v in props.items(): setattr(n, k, v)
        for i, v in enumerate(into):
            if v is not None: s.put(n.inputs[i], v)
        return n

    def put(s, i, v):
        if hasattr(v, 'is_output'): s.t.links.new(v, i)
        else: i.default_value = (*v, 1.) if isinstance(v, tuple) and len(v) == 3 and i.type == 'RGBA' else v

    def do(s, op, a, b=None, c=None): return s.new('ShaderNodeMath', a, b, c, operation=op).outputs[0]
    def add(s, a, b): return s.do('ADD', a, b)
    def mul(s, a, b): return s.do('MULTIPLY', a, b)
    def sub(s, a, b): return s.do('SUBTRACT', a, b)
    def inv(s, a): return s.sub(1., a)
    def most(s, a, b): return s.do('MAXIMUM', a, b)
    def step(s, a, lo, hi, to0=0., to1=1.): return s.new('ShaderNodeMapRange', a, lo, hi, to0, to1, interpolation_type='SMOOTHSTEP').outputs[0]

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

    def bump(s, h, far, much=1.):
        n = s.new('ShaderNodeBump'); s.put(n.inputs['Strength'], much); s.put(n.inputs['Distance'], far); s.put(n.inputs['Height'], h); return n.outputs[0]

    def says(s, colour, rough, metal, normal):
        """For the bake, one thing at a time as light; and all together for a picture."""
        s.told = dict(albedo=colour, rough=rough, metal=metal); b = s.b.inputs; s.put(b['Base Color'], colour); s.put(b['Roughness'], rough); s.put(b['Metallic'], metal); s.put(b['Normal'], normal); return s

    def tell(s, what):
        if what == 'normal': s.t.links.new(s.b.outputs[0], s.out.inputs[0]); return
        e = s.t.nodes.get('told') or s.t.nodes.new('ShaderNodeEmission'); e.name = 'told'
        for l in list(e.inputs[0].links): s.t.links.remove(l)
        if what == 'surface': s.put(e.inputs[0], s.new('ShaderNodeCombineColor', 1., s.told['rough'], s.told['metal']).outputs[0])
        else: s.put(e.inputs[0], s.told.get(what, (0., 0., 0.)))          # only embers have a glow of their own
        s.t.links.new(e.outputs[0], s.out.inputs[0])


def ground(m, c, r, up=.30, much=.85):
    """Earth splashed up from the ground."""
    f = m.mul(m.step(m.add(m.z, m.mul(m.sub(m.noise(6., 5.), .5), up * 1.5)), up, .0), much); return m.mix(f, c, m.ramp(m.noise(40., 4.), (.3, (.050, .036, .023)), (.7, (.115, .082, .052)))), m.add(m.mul(r, m.inv(f)), m.mul(f, .92))


def moss(m, c, r, where, much=.9):
    """`where`: 0 to 1, how much it likes the place."""
    grow = m.mul(m.step(m.add(m.noise(4.2, 8., .68), m.mul(m.sub(where, .5), .42)), .53, .63), m.step(where, .05, .4)); green = m.ramp(m.noise(26., 5., .7), (.28, (.030, .042, .010)), (.55, (.082, .105, .022)), (.78, (.175, .185, .050))); return m.mix(m.mul(grow, much), c, green), m.add(m.mul(r, m.inv(grow)), m.mul(grow, .95)), grow


def wood(name, dark=(.052, .029, .016), mid=(.135, .078, .043), light=(.235, .148, .086), grey=(.265, .232, .188), old=1., green=1., wet=0.):
    """Rings and fibres stand in the wood itself, so that a cut end shows the rings its sides run along with."""
    m = N(name); gx, gy, gz = m.apart(m.grain); shift = m.mul(m.id, 7.3); at = m.new('ShaderNodeCombineXYZ', m.add(gx, shift), gy, m.add(m.mul(gz, .045), shift)).outputs[0]
    warp = m.mul(m.sub(m.noise(5., 3., .5, 0., at), .5), .05); far = m.add(m.do('SQRT', m.add(m.mul(gx, gx), m.mul(gy, gy))), warp); ring = m.do('POWER', m.do('ABSOLUTE', m.do('SINE', m.mul(far, 150.))), .7); fibre = m.noise(95., 5., .65, 0., at); streak = m.noise(19., 5., .6, .4, at); patch = m.noise(2.3, 4., .55, .6)
    tone = m.add(m.add(m.mul(streak, .55), m.mul(fibre, .24)), m.mul(ring, .16)); c = m.ramp(tone, (.30, dark), (.48, mid), (.66, light)); c = m.mix(m.step(patch, .40, .70, 0., .45), c, tuple(q * .62 for q in mid)); each = m.sub(m.mul(m.do('FRACT', m.mul(m.id, 5.77)), .5), .25)
    c = m.mix(m.do('ABSOLUTE', each), c, m.mix(m.step(each, -.01, .01), (.10, .050, .026), (.26, .19, .125)))
    sun = m.mul(m.mul(m.step(m.up, -.25, .85), m.step(m.noise(3.1, 6., .62), .26, .58)), .86 * old); c = m.mix(sun, c, m.mix(m.step(tone, .36, .60), tuple(q * .52 for q in grey), grey))
    edge = m.mul(m.step(m.near, .10, .55), m.step(m.noise(9., 5., .65), .28, .56)); c = m.mix(m.mul(edge, .72), c, (.40, .285, .180)); groove = m.most(m.step(m.near, -.06, -.50), m.mul(m.step(m.broad, -.10, -.7), .6)); c = m.mix(m.mul(groove, .88), c, (.016, .010, .007))
    slit = m.step(m.do('ABSOLUTE', m.sub(m.noise(30., 4., .55, 0., at), .5)), .018, .002); slit = m.mul(slit, m.step(m.noise(6., 3.), .42, .62)); c = m.mix(m.mul(slit, .8), c, (.018, .011, .007)); r = m.add(.70, m.mul(streak, .20))
    if wet:          # where water has stood and run over the rim: dark and a little shiny
        w = m.mul(m.step(m.add(m.do('ABSOLUTE', m.y), m.mul(m.sub(m.noise(9., 4.), .5), .06)), .305, .255), m.step(m.z, .10, .2)); line = m.step(m.add(m.z, m.mul(m.sub(m.noise(11., 4.), .5), .05)), .735, .675); w = m.mul(w, line); run = m.mul(m.step(m.noise(1., 4., .6, .1, squash=(9., 9., .8)), .54, .68), m.step(m.z, .1, .5)); w = m.most(w, m.mul(run, .55)); c = m.mix(m.mul(w, .82), c, m.mix(m.step(m.z, .52, .70), (.012, .014, .009), (.040, .038, .018))); r = m.sub(r, m.mul(w, .42))
    like = m.add(m.add(m.mul(m.step(m.up, -.1, .9), .50), m.mul(m.step(m.z, .70, .05), .68)), m.mul(m.mul(m.step(m.broad, .1, -.5), m.step(m.do('ABSOLUTE', m.y), .24, .31) if wet else 1.), .40)); c, r, grow = moss(m, c, r, m.mul(like, green)); c, r = ground(m, c, r)
    return m.says(c, r, 0., m.bump(m.sub(m.add(m.add(m.mul(tone, .8), m.mul(m.mul(grow, m.noise(120., 4.)), 1.3)), m.mul(fibre, .25)), m.mul(slit, .9)), .010, .75))


def iron(name):
    """Forged by hand and left out in the rain: nearly black, rust round the nails and in the grooves, bright where it is rubbed."""
    m = N(name); big, mid, fine = m.noise(5., 5., .6), m.noise(26., 5., .62), m.noise(110., 4.); c = m.ramp(mid, (.30, (.060, .056, .052)), (.55, (.125, .115, .105)), (.75, (.200, .185, .165))); edge = m.mul(m.step(m.near, .12, .55), m.step(big, .30, .52)); c = m.mix(m.mul(edge, .85), c, (.46, .43, .39))
    rust = m.most(m.mul(m.step(m.near, .0, -.30), .95), m.mul(m.step(m.noise(7., 8., .74), .45, .57), .92)); rust = m.mul(rust, m.inv(m.mul(edge, .7))); c = m.mix(rust, c, m.ramp(fine, (.3, (.060, .022, .010)), (.55, (.150, .058, .022)), (.75, (.250, .110, .045)))); r = m.add(m.add(.50, m.mul(mid, .22)), m.sub(m.mul(rust, .34), m.mul(edge, .12))); c, r = ground(m, c, r, .22, .7)
    return m.says(c, r, m.mul(m.mul(m.inv(m.mul(rust, .92)), m.step(m.z, .02, .16)), .85), m.bump(m.add(m.mul(mid, .7), m.mul(m.mul(rust, fine), .7)), .004, .8))


def water(name):
    """The game draws no water of ours, so this is still, dark water: nearly a mirror, greener and lighter at the edge where one sees the wood below."""
    m = N(name); edge = m.most(m.step(m.do('ABSOLUTE', m.y), .10, .262), m.step(m.do('ABSOLUTE', m.x), .72, .955)); c = m.mix(m.mul(m.mul(edge, edge), .85), (.006, .017, .016), (.034, .042, .020)); c = m.mix(m.step(m.noise(3., 4.), .45, .75, 0., .4), c, (.014, .032, .030)); film = m.mul(m.step(m.noise(7., 7., .7), .57, .66), m.step(edge, .3, .9)); c = m.mix(m.mul(film, .75), c, (.085, .110, .026)); wave = m.noise(5., 2., .4, .5)
    return m.says(c, m.add(.045, m.mul(film, .6)), 0., m.bump(m.add(wave, m.mul(film, .15)), .010, .35))


def leaf(name): m = N(name); return m.says(m.ramp(m.noise(9., 4.), (.35, (.16, .075, .020)), (.65, (.34, .20, .055))), .6, 0., m.bump(m.noise(60., 3.), .002, .5))


def grain(name):
    """Oats and barley, each corn a little hill with a colour of its own."""
    m = N(name); v = m.new('ShaderNodeTexVoronoi'); m.put(v.inputs['Vector'], m.new('ShaderNodeVectorMath', m.pos, (1., 1.7, 1.), operation='MULTIPLY').outputs[0]); m.put(v.inputs['Scale'], 62.); far = v.outputs['Distance']; own = m.apart(v.outputs['Color'])[0]
    c = m.ramp(own, (.0, (.30, .165, .050)), (.35, (.50, .310, .105)), (.7, (.66, .455, .185)), (1., (.76, .60, .32))); c = m.mix(m.step(far, .30, .62), c, (.075, .040, .014)); c = m.mix(m.step(m.noise(4., 4.), .5, .75, 0., .4), c, (.32, .20, .075)); c = m.mix(m.mul(m.step(m.broad, .0, -1.), .7), c, (.05, .03, .012)); return m.says(c, .62, 0., m.bump(m.inv(far), .006, .9))


def stone(name, soot=0.):
    """Grey field stone, light on its edges, lichen on top; soot: burnt black by a dragon, paler where the soot has worn off."""
    m = N(name); a, b, f = m.noise(2.6, 5., .6), m.noise(11., 6., .62), m.noise(60., 4.); shift = m.sub(m.do('FRACT', m.mul(m.id, 5.77)), .5); tone = m.add(m.add(m.mul(a, .5), m.mul(b, .5)), m.mul(shift, .16)); c = m.ramp(tone, (.30, (.090, .086, .080)), (.50, (.190, .182, .168)), (.70, (.330, .315, .285))); c = m.mix(m.step(m.noise(1.7, 3.), .45, .7, 0., .45), c, (.215, .165, .115))
    edge = m.mul(m.step(m.near, .10, .5), m.step(b, .32, .56)); c = m.mix(m.mul(edge, .45), c, (.36, .345, .31)); groove = m.most(m.step(m.near, -.08, -.5), m.mul(m.step(m.broad, -.12, -.7), .6)); c = m.mix(m.mul(groove, .85), c, (.022, .019, .016)); r = m.add(.74, m.mul(b, .18)); grow = 0.
    if soot:          # dark stone, the fire's soot drawn up it in tongues, ash lying on it
        c = m.mix(.50, c, m.ramp(tone, (.30, (.030, .029, .030)), (.70, (.120, .112, .104)))); tongue = m.noise(1.5, 4., .5, .3, squash=(1., 1., .34)); s = m.step(m.add(m.mul(tongue, 1.1), m.mul(m.step(m.z, 1.9, .0), .42)), .56, .96); s = m.mul(s, m.inv(m.mul(edge, .45))); c = m.mix(m.mul(s, .90), c, m.ramp(b, (.3, (.014, .013, .013)), (.7, (.040, .035, .032)))); ash = m.mul(m.mul(m.step(m.up, .55, .95), m.step(m.noise(2.6, 4., .5), .46, .62)), .42); c = m.mix(ash, c, (.27, .255, .235)); h = m.add(m.mul(b, .7), m.mul(f, .3))
    else: c, r, grow = moss(m, c, r, m.add(m.mul(m.step(m.up, .1, .9), .55), m.mul(m.step(m.z, .4, .0), .25))); c, r = ground(m, c, r, .14); h = m.add(m.add(m.mul(b, .7), m.mul(f, .3)), m.mul(grow, .8))
    return m.says(c, r, 0., m.bump(h, .010, .8))


def bone(name, horn=0):
    """Old bone: pale where the weather got to it, brown in its hollows, scorched on one side. Horn: dark, its tip nearly black."""
    m = N(name); a, b, f = m.noise(3.2, 5., .6), m.noise(16., 5., .6), m.noise(70., 4.); tone = m.add(m.mul(a, .5), m.mul(b, .5)); c = m.ramp(tone, (.30, (.070, .050, .032)), (.52, (.130, .098, .066)), (.72, (.215, .172, .120))) if horn else m.ramp(tone, (.28, (.215, .150, .088)), (.50, (.400, .315, .210)), (.72, (.560, .480, .355)))
    edge = m.mul(m.step(m.near, .12, .55), m.step(b, .30, .55)); c = m.mix(m.mul(edge, .6), c, (.24, .20, .15) if horn else (.66, .59, .47)); groove = m.most(m.step(m.near, -.05, -.5), m.mul(m.step(m.broad, -.05, -.6), .8)); c = m.mix(m.mul(groove, .85), c, (.040, .024, .014)); s = m.mul(m.step(m.add(m.noise(1.9, 5., .6), m.mul(m.up, -.12)), .52, .68), .75); c = m.mix(s, c, (.030, .024, .020)); c, r = ground(m, c, m.add(.62, m.mul(b, .2)), .12, .7); return m.says(c, r, 0., m.bump(m.add(m.mul(b, .6), m.mul(f, .4)), .006, .7))


def burning(name, wood_=0):
    """Charcoal, grey ash on top, still glowing in its cracks."""
    m = N(name); at = m.pos if not wood_ else m.new('ShaderNodeVectorMath', m.pos, (1., 1., 1.), operation='MULTIPLY').outputs[0]; v = m.new('ShaderNodeTexVoronoi', feature='DISTANCE_TO_EDGE'); w = m.new('ShaderNodeVectorMath', at, m.new('ShaderNodeVectorMath', m.new('ShaderNodeTexNoise').outputs[1], (.02, .02, .02), operation='MULTIPLY').outputs[0], operation='ADD').outputs[0]; m.put(v.inputs['Vector'], w); m.put(v.inputs['Scale'], 17. if not wood_ else 21.); gap = v.outputs[0]; line = m.step(gap, .065, .01)
    a, b = m.noise(9., 5.), m.noise(46., 5.); c = m.ramp(b, (.3, (.008, .007, .007)), (.7, (.040, .034, .031))); ash = m.mul(m.mul(m.step(m.up, .0, .8), m.step(a, .40, .58)), m.inv(m.mul(line, .8))); c = m.mix(m.mul(ash, .75), c, (.33, .315, .29)); hot = m.mul(m.step(m.noise(4.5, 3.), .47, .66), m.step(m.up, .95, .1)); fire = m.mul(m.most(line, m.mul(m.step(b, .60, .74), .55)), hot)
    m.says(m.mix(fire, c, (.10, .018, .004)), .88, 0., m.bump(m.add(m.mul(m.step(gap, .0, .2), .8), m.mul(b, .3)), .012, .9)); m.told['glow'] = m.ramp(fire, (.0, (0., 0., 0.)), (.25, (.10, .006, .0)), (.6, (.62, .085, .006)), (1., (1., .32, .045))); return m


def straw(name):
    """Each stalk has a colour of its own (id): gold, pale, brown, now and then still green; darker the deeper it lies."""
    m = N(name); k = m.do('FRACT', m.mul(m.id, 91.7)); c = m.ramp(m.id, (.0, (.200, .118, .036)), (.25, (.400, .262, .090)), (.50, (.560, .400, .160)), (.75, (.660, .510, .250)), (.93, (.330, .215, .085)), (.97, (.250, .260, .075))); fibre = m.noise(1., 3., .6, 0., m.grain, (900., 900., 14.)); c = m.mix(m.step(fibre, .35, .65, 0., .35), c, (.300, .185, .065)); c = m.mix(m.mul(m.step(m.broad, .0, 1.), .82), c, (.050, .028, .010))
    return m.says(c, m.add(.62, m.mul(k, .2)), 0., m.bump(fibre, .0015, .5))


LOOKS = {'burnt': lambda: stone('burnt', 1.), 'bone': lambda: bone('bone'), 'horn': lambda: bone('horn', 1), 'ember': lambda: burning('ember'), 'char': lambda: burning('char', 1), 'grain': lambda: grain('grain'), 'stone': lambda: stone('stone'), 'post': lambda: wood('post', (.044, .026, .015), (.118, .070, .040), (.215, .137, .082), old=.9, green=.95), 'shake': lambda: wood('shake', (.060, .044, .031), (.140, .102, .070), (.240, .185, .132), (.330, .305, .262), old=1.12, green=1.12), 'far_shake': lambda: wood('far_shake', (.060, .044, .031), (.140, .102, .070), (.240, .185, .132), (.330, .305, .262), old=1.12, green=.72), 'straw': lambda: straw('straw'), 'log': lambda: wood('log', wet=1., old=1.1), 'oak': lambda: wood('oak', (.040, .024, .015), (.105, .063, .037), (.190, .122, .075), green=1.05), 'plank': lambda: wood('plank'), 'manger': lambda: wood('manger', old=.7, green=.42), 'iron': lambda: iron('iron'), 'water': lambda: water('water'), 'leaf': lambda: leaf('leaf')}
MADE = {}
def of(kind): return MADE.get(kind) or MADE.setdefault(kind, LOOKS[kind]())
