"""python3 art/model/armours/l2_vfx.py: writes the pictures of the Spellbound Barding's effects (vfx/legend-l2/) and the effects themselves (blocks/legend-l2.vfx.json, art/armour/l2.effects.json).
Everything here is something the book does: letters rise from the page and become splinters again, a circle opens under every hoof, the wing writes a line into the sky. Light on black, for additive."""
import json
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

import l2_cells as cells
from l2_paint import Pen, circle, text

HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.join(HERE, '..', '..', '..'); OUT = os.path.join(ROOT, 'vfx', 'legend-l2')
CUT = {'texture': 'vfx/legend-l2/splinter.png', 'flipbook': {'columns': 4, 'rows': 2}, 'sampler': 'clamp', 'blend': 'additive', 'emissive': 1}
SIGN = {'texture': 'vfx/legend-l2/signs.png', 'flipbook': {'columns': 4, 'rows': 4, 'fps': 2.2}, 'sampler': 'clamp', 'blend': 'additive', 'emissive': 1}
PAGE = {'texture': 'vfx/legend-l2/page.png', 'flipbook': {'columns': 4, 'rows': 4, 'fps': 14}, 'sampler': 'clamp', 'blend': 'alpha', 'lit': True}
DOT = {'texture': 'vfx/legend-l2/dot.png', 'sampler': 'clamp', 'blend': 'additive', 'emissive': 1}          # without a picture the game draws a hard-edged square
VIOLET = ['#ffffff', '#cfc4ff', '#7c68ff', '#3a28c0']


def glowing(m, wide, k=.9):
    """A white line with its own shine round it. m: PIL 'L'."""
    a = np.asarray(m, 'f4') / 255; b = np.asarray(m.filter(ImageFilter.GaussianBlur(wide)), 'f4') / 255; c = np.asarray(m.filter(ImageFilter.GaussianBlur(wide * 2.6)), 'f4') / 255; return np.clip(a + b * k + c * k * .7, 0, 1)


def rgb(a, path):
    v = (np.clip(a, 0, 1) * 255 + .5).astype('u1'); Image.fromarray(np.dstack([v] * 3) if v.ndim == 2 else v).save(path, optimize=True)


def pictures():
    os.makedirs(OUT, exist_ok=True)
    y, x = np.mgrid[0:64, 0:64] / 31.5 - 1; q = np.hypot(x, y); rgb(np.exp(-(q / .20) ** 2) + .40 * np.clip(1 - q, 0, 1) ** 2.4, OUT + '/dot.png')          # a mote of light: a bright grain in a soft shine
    p = Pen(4, 4, 256)          # sixteen signs, 128 px each (twelve, and four of them upside down)
    for i in range(16): p.sign(i % 12, (i % 4 + .5, i // 4 + .5), .60, .052, 0 if i < 12 else 180)
    rgb(glowing(p.im.crop((0, 0, 1024, 1024)), 13, .55).reshape(1024, 1024), OUT + '/signs.png'); im = Image.open(OUT + '/signs.png').resize((512, 512), Image.LANCZOS); im.save(OUT + '/signs.png', optimize=True)
    p = Pen(2, 2, 512); circle(p, (1, 1), .93, 0, .013); a = glowing(p.im.crop((0, 0, 1024, 1024)), 7, .40); a[0], a[-1], a[:, 0], a[:, -1] = 0, 0, 0, 0; rgb(a, OUT + '/circle.png'); Image.open(OUT + '/circle.png').resize((512, 512), Image.LANCZOS).save(OUT + '/circle.png', optimize=True)
    im = Image.new('L', (1024, 512), 0); d = ImageDraw.Draw(im); r = np.random.default_rng(5)          # eight views of a splinter as it turns: one bright facet, one dim, a hard edge
    for i in range(8):
        cx, cy = (i % 4 + .5) * 256, (i // 4 + .5) * 256; w = 46 * abs(math.cos(i * math.pi / 8 + .3)) + 12; t = np.array([(0, -104), (w, -26), (w * .7, 58), (-w * .2, 108), (-w, 20), (-w * .6, -50)]); q = t + (cx, cy); m = (cx + w * .15, cy - 6); f = [150, 235, 90, 60, 120, 200]
        for k in range(6): d.polygon([tuple(q[k]), tuple(q[(k + 1) % 6]), m], fill=int(f[(k + i) % 6] * .8))
        d.line([*map(tuple, q), tuple(q[0])], fill=255, width=5); d.line([tuple(q[0]), m, tuple(q[3])], fill=230, width=3)
    rgb(np.clip(np.asarray(im, 'f4') / 255 + .5 * np.asarray(im.filter(ImageFilter.GaussianBlur(10)), 'f4') / 255, 0, 1), OUT + '/splinter.png'); Image.open(OUT + '/splinter.png').resize((512, 256), Image.LANCZOS).save(OUT + '/splinter.png', optimize=True)
    p = Pen(.165, .235, 1600); text(p, .018, .150, .030, .215, .0115, 3, 1.9); ink = np.asarray(p.im, 'f4') / 255; H, W = ink.shape; S = np.zeros((512, 512, 4), 'f4')          # a sheet of paper in sixteen moments of a tumble
    for i in range(16):
        a = i / 16 * 2 * math.pi; ca, sa = math.cos(a), math.sin(a); b = .5 * math.sin(2 * a); y, x = np.mgrid[0:128, 0:128] / 63.5 - 1; tilt = .4 * math.sin(a + 1); X_, Y_ = x * math.cos(tilt) + y * math.sin(tilt), -x * math.sin(tilt) + y * math.cos(tilt); f = max(abs(ca), .10); u = X_ / (.60 * f) + b * (Y_ ** 2 - .4) * .5 / f * (1 - abs(ca)); v = Y_ / .84; on = (np.abs(u) < 1) & (np.abs(v) < 1)
        q = ink[((v.clip(-1, 1) + 1) / 2 * (H - 1)).astype(int), ((u.clip(-1, 1) * np.sign(ca) + 1) / 2 * (W - 1)).astype(int)]; shade = .62 + .38 * abs(ca) + .10 * u.clip(-1, 1) * sa; c = np.array([.90, .82, .66]) * shade[..., None] * (1 - .62 * q[..., None]); k = (slice(i // 4 * 128, i // 4 * 128 + 128), slice(i % 4 * 128, i % 4 * 128 + 128)); S[k][..., :3] = c; S[k][..., 3] = on
    Image.fromarray((S.clip(0, 1) * 255 + .5).astype('u1')).save(OUT + '/page.png', optimize=True)


def outline(mode, ring, turn=0., low=0., swirl=.3): return {'shader': {'file': 'shaders/build/embers.spv', 'constants': [mode, ring, 2.1, 1.25, turn, low, swirl, .62]}}          # the mod's own: a point somewhere on the horse's outline; 0 gather there, 1 scatter, 2 shed


def fade(a, top, b, high=1.): return {'keys': [[0, 0], [a, high], [top, high * .85], [1, b]]}


def effects():
    up = lambda s, a=.15, b=.7: {'keys': [[0, 0], [a, s], [b, s * .85], [1, 0]]}
    return {
        # ---- while it is worn
        'l2-letters': dict(cullDistance=[35, 50], particles=[dict(rate=6.5, maxCount=24, lifetime=[2.4, 3.4], speed=[.26, .58], drag=.22, gravity=.04, shape={'box': [.20, .03, .28]}, spread={'cone': 24}, size=up(.17), color=['#ffe9c4', '#cdb8ff', '#8a74ff', '#5a45e0'], intensity=2.2, **SIGN)]),
        'l2-heart': dict(cullDistance=[35, 50], light=dict(color='#c0b0ff', radius=3.4, brightness=.42, fadeIn=.6, fadeOut=.6, flicker=.12, fog=.25), particles=[dict(rate=6, maxCount=12, lifetime=[1.3, 2.0], speed=[.03, .10], shape={'box': [1.05, .60, .50]}, spread='sphere', size=up(.055), color=VIOLET[:3], intensity=4, **DOT)]),
        'l2-croup': dict(cullDistance=[35, 50], light=dict(color='#c0b4ff', radius=3.4, brightness=.26, fadeIn=.6, fadeOut=.6, flicker=.12, fog=.25), particles=[dict(rate=7, maxCount=14, lifetime=[1.3, 2.0], speed=[.03, .10], shape={'box': [1.15, .70, 1.0]}, spread='sphere', size=up(.055), color=VIOLET[:3], intensity=4, **DOT)]),
        # ---- while it runs and flies
        'l2-wake': dict(cullDistance=[45, 65], particles=[
            dict(rate=26, maxCount=34, lifetime=[.7, 1.3], speed=[.2, .7], drag=.6, spread='sphere', size=up(.16, .2), color=VIOLET, intensity=2.4, **SIGN, **outline(2, 0)),
            dict(rate=20, maxCount=24, lifetime=[.6, 1.2], speed=[.3, .9], drag=.4, gravity=-.6, roll=[0, 360], spin=[-160, 160], spread='sphere', size=up(.21, .12), color=['#f4f0ff', '#a79aff', '#4b3bd0'], intensity=2.0, **CUT, **outline(2, 0)),
            dict(rate=2.6, maxCount=6, lifetime=[1.4, 2.2], speed=[.3, .8], drag=.5, gravity=-.35, roll=[0, 360], spin=[-50, 50], shape={'box': [.7, .5, .5]}, spread='sphere', size=up(.34, .08, .85), alpha=fade(.08, .75, 0), **PAGE)]),
        'l2-print': dict(cullDistance=[35, 50], particles=[dict(burst=1, maxCount=2, lifetime=.85, speed=0, mesh='quad', faceCamera=False, spin=46, roll=[0, 360], size={'keys': [[0, .30], [.16, .62], [1, .70]]}, alpha=fade(.10, .30, 0, .9), color=['#d8ceff', '#9a86ff', '#4a35d8'], intensity=1.5, texture='vfx/legend-l2/circle.png', sampler='clamp', blend='additive', emissive=1)]),
        'l2-script': dict(cullDistance=[70, 100], particles=[dict(rate=24, maxCount=30, lifetime=[1.0, 1.25], speed=0, spread='sphere', size={'keys': [[0, .05], [.12, .17], [.8, .15], [1, .10]]}, alpha=fade(.06, .55, 0), color=['#ffffff', '#c3b6ff', '#5a48e0'], intensity=3.2, **{**SIGN, 'flipbook': {'columns': 4, 'rows': 4, 'fps': 7}})]),
        'l2-beat': dict(cullDistance=[45, 65], particles=[dict(burst=5, maxCount=12, lifetime=[.6, 1.0], speed=[1.5, 3.2], drag=2.0, shape={'box': [.9, .1, .5]}, spread={'cone': 30}, roll=[0, 360], spin=[-120, 120], size=up(.14, .1), color=['#f4f0ff', '#a79aff', '#4b3bd0'], intensity=2.4, **CUT)]),
        # ---- once
        'l2-gather': dict(cullDistance=[70, 100], light=dict(color='#a98bff', radius=5, brightness=2.2, lifetime=1.3, fadeIn=.45, fadeOut=.6, fog=.3), particles=[
            dict(rate=420, duration=.34, maxCount=150, lifetime=[.55, .85], speed=0, roll=[0, 360], spin=[-300, 300], spread='sphere', size={'keys': [[0, 0], [.12, .17], [.9, .15], [1, 0]]}, color=['#4b3bd0', '#a79aff', '#ffffff'], intensity=2.6, **CUT, **outline(0, 4.6, 2.4, .5, .22)),
            dict(rate=170, duration=.34, maxCount=60, lifetime=[.5, .8], speed=0, spread='sphere', size={'keys': [[0, 0], [.12, .13], [.9, .12], [1, 0]]}, color=['#5a48e0', '#c3b6ff', '#ffffff'], intensity=3.2, **SIGN, **outline(0, 3.8, 1.8, .9, .15)),
            dict(burst=1, delay=.15, maxCount=1, lifetime=1.25, speed=0, mesh='quad-xz', size={'keys': [[0, 4.6], [.35, 3.2], [1, 3.0]]}, alpha=fade(.25, .6, 0, .9), color=['#7c68ff', '#c3b6ff', '#4a35d8'], intensity=1.6, texture='vfx/legend-l2/circle.png', sampler='clamp', blend='additive', emissive=1)]),
        'l2-scatter': dict(cullDistance=[60, 90], particles=[
            dict(burst=110, maxCount=112, lifetime=[.6, 1.05], speed=0, roll=[0, 360], spin=[-260, 260], spread='sphere', size={'keys': [[0, .16], [.6, .13], [1, 0]]}, color=['#ffffff', '#a79aff', '#3a28c0'], intensity=2.4, **CUT, **outline(1, 4.2, 2.0, .5, .22)),
            dict(burst=16, maxCount=16, lifetime=[1.6, 2.8], speed=[.8, 2.2], drag=1.0, gravity=-.45, roll=[0, 360], spin=[-60, 60], spread='sphere', size=up(.25, .05, .85), alpha=fade(.05, .75, 0), **PAGE, **outline(2, 0))]),
        'l2-seal': dict(cullDistance=[45, 65], particles=[dict(burst=1, maxCount=1, lifetime=1.7, speed=0, mesh='quad', faceCamera=False, spin=30, size={'keys': [[0, 1.2], [.22, 3.3], [1, 3.6]]}, alpha=fade(.12, .5, 0, .9), color=['#d8ceff', '#9a86ff', '#4a35d8'], intensity=1.5, texture='vfx/legend-l2/circle.png', sampler='clamp', blend='additive', emissive=1)]),
        'l2-kick': dict(cullDistance=[45, 65], light=dict(color='#cfc4ff', radius=4, brightness=2.5, lifetime=.35, fadeIn=.03, fadeOut=.28, fog=.2), particles=[
            dict(burst=1, maxCount=1, lifetime=.55, speed=0, mesh='quad', faceCamera=False, spin=160, size={'keys': [[0, .4], [.25, 1.7], [1, 2.2]]}, alpha=fade(.06, .3, 0), color=['#ffffff', '#b3a4ff', '#4a35d8'], intensity=3, texture='vfx/legend-l2/circle.png', sampler='clamp', blend='additive', emissive=1),
            dict(burst=26, maxCount=26, lifetime=[.35, .8], speed=[3, 7], drag=2.4, gravity=-3, align='velocity', stretch=.02, shape={'disc': .4}, spread='sphere', size=up(.13, .05), color=['#ffffff', '#a79aff', '#4b3bd0'], intensity=3, **CUT)]),
        'l2-fall': dict(cullDistance=[45, 65], particles=[dict(burst=60, maxCount=60, lifetime=[.9, 1.8], speed=[.2, 1.0], gravity=-7, drag=.2, roll=[0, 360], spin=[-300, 300], spread='sphere', size={'keys': [[0, .16], [.8, .14], [1, 0]]}, color=['#e6e0ff', '#7c68ff', '#1d1470'], intensity=1.6, **CUT, **outline(2, 0))])}


ARMOUR = dict(format=1, armour='l2', effects=[
    dict(vfx='l2-letters', at='Chest', offset=[-.42, .60, .12], when='worn', pitch=38),
    dict(vfx='l2-heart', at='Chest', offset=[.10, 0, .45], when='worn'), dict(vfx='l2-croup', at='Pelvis', offset=[0, .30, -.10], when='worn'),
    dict(vfx='l2-wake', at='ground', when='speed', **{'from': 5, 'full': 11}, drives='count'), dict(vfx='l2-print', at='feet', offset=[0, .02, 0], when='step', **{'from': 'walk'}, pitch=90, size=1),
    dict(vfx='l2-script', at='wing_tips', when='flying', **{'from': 10, 'full': 24}, drives='count'), dict(vfx='l2-beat', at='wing_hands', when='beat', pitch=180),
    dict(vfx='l2-gather', at='ground', when='arrive'), dict(vfx='l2-gather', at='ground', when='revived'), dict(vfx='l2-scatter', at='ground', when='leave'),
    dict(vfx='l2-seal', at='ground', offset=[0, .05, 0], when='mount', pitch=90), dict(vfx='l2-seal', at='ground', offset=[0, .05, 0], when='land', pitch=90, size=1.3), dict(vfx='l2-seal', at='ground', offset=[0, .05, 0], when='stop', pitch=90),
    dict(vfx='l2-kick', at='Pelvis', offset=[0, -.55, -1.25], when='kick'), dict(vfx='l2-fall', at='ground', when='downed')],
    sounds=[
        dict(cue='l2-hum', when='speed', **{'from': .5, 'full': 7}, loop=True, game=['e6896451-afb2-4cfa-a865-2fe1a6df4cc9'], volume=.10, pitch=1),
        dict(cue='l2-ring', when='speed', **{'from': 5.5, 'full': 11}, loop=True, game=['f96266bc-c488-4334-a617-3c4d044707d5'], volume=.20, pitch=1),
        dict(cue='l2-chord', when='arrive', game=['65239f1b-0357-467a-8596-5e0b321b647f', '67d0c973-dc70-4d2f-a2a2-ddfa90c9e76d', 'ac26a6c1-2466-49e8-95ec-c8bf01bc3d0c'], volume=.40, pitch=.8, vary=.04, near=4, far=60, at='Chest'),
        dict(cue='l2-open', when='mount', game=['4651f38a-8e06-488c-997b-280d28a9b70c'], volume=.40, pitch=1, vary=.03, near=1, far=18, at='Chest', instead_of='stirrup'),
        dict(cue='l2-leaf', when='stop', game=['8dfd6369-35e4-44cb-969d-2bf8436927e5', '5b6c7ed2-c6e0-48a6-9e4d-e9efe3cdbfc1', 'ec6e2ffe-ed36-4337-a902-f7444924c111', '0ac43886-d733-4a87-8e71-2003d2dbfc9b', '267313a1-9816-48b3-9981-cbc40e58a069'], volume=.34, pitch=1, vary=.06, near=1, far=20, at='Chest'),
        dict(cue='l2-crack', when='kick', game=['7c1b9bef-86a6-4de8-8c5d-68c04323fe6c', 'e1e814f2-4e22-4313-966b-5e0eea83b5cb', '94c8b875-f862-4c9e-aca6-2089cebead01', '21e3848f-c91c-424c-9aa8-fa033c219513'], volume=.45, pitch=.9, vary=.06, near=3, far=45, at='Pelvis')])


def lay(o, depth=0, most=3):
    """JSON a person can read: one line for each small thing."""
    pad = '  ' * (depth + 1)
    if depth >= most or not isinstance(o, (dict, list)) or not o: return json.dumps(o, ensure_ascii=False)
    if isinstance(o, dict): return '{\n' + ',\n'.join(f'{pad}{json.dumps(k)}: {lay(v, depth + 1, most)}' for k, v in o.items()) + '\n' + '  ' * depth + '}'
    return '[\n' + ',\n'.join(pad + lay(v, depth + 1, most) for v in o) + '\n' + '  ' * depth + ']'


if __name__ == '__main__':
    pictures(); open(ROOT + '/blocks/legend-l2.vfx.json', 'w').write(lay(dict(format=1, vfx=effects())) + '\n'); open(ROOT + '/art/armour/l2.effects.json', 'w').write(lay(ARMOUR, most=2) + '\n'); print(len(effects()), 'effects', {n: os.path.getsize(f'{OUT}/{n}') // 1024 for n in sorted(os.listdir(OUT))}, 'KB')
