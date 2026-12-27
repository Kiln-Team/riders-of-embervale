# SPDX-License-Identifier: MIT
"""looks.py: writes blocks/harpoon.vfx.json, what flies when a bolt leaves, strikes, its chain snaps tight, glows and bursts (shaders/harpoon.hlsl says what each number is).

    python3 art/harpoon/looks.py

No picture of its own: all of them are in the package for the dragon already."""
import json
from pathlib import Path

HOME = Path(__file__).resolve().parents[2]
DROP, HALO, SPOT, FLASH, SPARK, SHAKEN, GROUND, CRUMB, LEFT, FAN, DRUM, EMBER, SPRAY = range(1, 14)
DUST, IRON, RUST = ["#a89b80", "#94866c", "#b5a88e"], ["#2b2624", "#3a302a", "#4a3a2e"], ["#8a7a68", "#7c6552", "#9c8d7a"]


def keys(*k): return {'keys': [list(x) for x in k]}
def layer(kind, n, life, picture, user, **more):
    puff = picture in ('puff', 'clod'); u = [kind, *user] + [0] * (7 - len(user))
    return {'burst': n, 'maxCount': n, 'lifetime': life, 'speed': 0, 'size': 1, 'color': '#ffffff', **({} if puff else {'intensity': 3, 'emissive': 1}), 'texture': f'vfx/{picture}.png', **({'flipbook': {'columns': 4, 'rows': 4, **({'fps': .01} if picture == 'clod' else {})}} if puff else {}), 'sampler': 'clamp', **more, 'shader': {'file': 'shaders/build/harpoon.spv', 'constants': u}}
hot = lambda kind, n, life, user, picture='ember', **more: layer(kind, n, life, picture, user, **{'blend': 'additive', 'align': 'velocity', **more})
dust = lambda kind, n, life, user, colors, thick, **more: layer(kind, n, life, 'puff', user, color=colors, lit=True, roll=[0, 360], spin=[-24, 24], depthFade=.4, alpha=thick, **more)
crumbs = lambda kind, n, life, user, colors=IRON, **more: layer(kind, n, life, 'clod', user, color=colors, lit=True, roll=[0, 360], spin=[-600, 600], **more)
light = lambda color, bright, far, life=None, **more: {'color': color, 'brightness': bright, 'radius': far, **({'lifetime': life} if life else {}), 'fog': .2, **more}


def drops(n, pieces, late, aside, up, falls, thick, runs, life, halo, spot, splash):
    """Molten iron: each drop with its tail, the light round its head, and the spot it leaves on the ground."""
    many = n + pieces / 100; flat = dict(align='none', mesh='quad-xz', spinAxis=[0, 1, 0])
    return [hot(SPOT, n, life, [n, 0, aside, up, falls, spot, runs], 'coals', flipbook={'columns': 2, 'rows': 2, 'fps': .01}, intensity=3.4, **flat), hot(SPOT, n, life, [n, 0, aside, up, falls, spot * .8, runs], 'legend-l4/glow', intensity=1.1, alpha=.4, **flat),
        hot(HALO, n, life, [n, late, aside, up, falls, halo, runs], 'legend-l4/glow', align='none', intensity=1.1, alpha=.32), hot(SPRAY, n * splash, life, [n + splash / 100, 0, aside, up, falls, .03, runs], intensity=4), hot(DROP, n * pieces, life, [many, late, aside, up, falls, thick, runs], intensity=3.4, blend='alpha')]


LOOKS = {
    'harpoon-melts': dict(says='The chain bursts in molten iron, from her to the thrower in half a second (chain_melts). At her end of it, forward: along the chain to the thrower.', light=light('#ff8a38', 22, 26, .9, fadeIn=.03, fadeOut=.8, offset=[0, 0, 4]), particles=[
        hot(FLASH, 22, 1.1, [22, 0, 0, 0, 0, .26, .5], 'legend-l4/glow', intensity=2.2),
        *drops(54, 5, .030, 11, 6.5, 9.8, .20, .5, 3.4, .75, 1.3, 5),
        hot(SPARK, 150, [.7, 1.7], [0, 1.0, 19, 9, .92, .05, .5], intensity=4),
        crumbs(CRUMB, 26, 1.7, [0, 0, 6, 9.8, 0, .13, .5]),
        dust(SHAKEN, 14, [1.2, 2.0], [14, 1.6, 2.2, -.5, .5, 1.9, .5], ['#4a423c', '#5a4f46'], .30)]),
    'harpoon-glows': dict(says='The chain gets hot until it bursts (chain_strains with harpoon-heat): iron drips off it, embers rise. At her end, forward: along the chain. number1: seconds until it bursts.', light=light('#ff5a1e', 5, 11, None, flicker=.2, fadeIn=4.0, fadeOut=.2, offset=[0, 0, 5]), particles=[
        *drops(26, 4, .03, .5, .3, 9.8, .085, -1, 4.5, .32, .5, 4), hot(EMBER, 60, 4.5, [0, 0, 0, 1.3, .62, .035, 0], align='none', intensity=3.5)]),
    'harpoon-tears': dict(says='The chain tears where she wrenches at it (chain_bursts, chain_tears): sparks and iron out of the first metres of it. At her end, forward: along the chain.', light=light('#ffb060', 12, 10, .22, fadeIn=.01, fadeOut=.2), particles=[
        hot(FLASH, 1, .3, [1, 0, 0, 0, 0, 1.5, 0], 'legend-l4/glow', align='none', intensity=3.5), hot(SPARK, 70, [.35, 1.0], [3, 1.4, 17, 9.8, .82, .045, 0], intensity=4),
        crumbs(CRUMB, 26, 1.8, [3, 0, 8, 9.8, 0, .11, 0]), dust(SHAKEN, 26, [.5, 1.1], [26, 2.2, 1.6, .3, .2, .75, .12], RUST, .34)]),
    'harpoon-tight': dict(says='The chain snaps tight (chain_snaps; and both of them as they pull her down): rust and dust fly off all of it at once, and off the ground where it lay. At the thrower\'s front roller, forward: along the chain to her.', light=light('#ffc070', 9, 8, .16, fadeIn=.01, fadeOut=.14), particles=[
        dust(SHAKEN, 96, [.8, 1.7], [96, 2.4, 2.4, .5, .40, 1.5, .09], ['#a08468', '#8c6a4c', '#b39a80'], .62), crumbs(CRUMB, 34, 1.4, [0, 0, 3.4, 9.8, 0, .06, .09], ['#5b4636', '#3f342c', '#6e5340']),
        dust(GROUND, 40, [1.0, 1.9], [40, 1.9, 3.2, 1.3, 7, 2.6, .16], DUST, .55), hot(SPARK, 34, [.25, .7], [1.6, 1.6, 11, 9.8, .8, .035, .09], intensity=4)]),
    'harpoon-strikes': dict(says='The bolt goes into her: scales and sparks fly back out of the wound. At the bolt\'s place on her, forward: the way the bolt goes.', light=light('#ffd090', 14, 11, .2, fadeIn=.01, fadeOut=.18), particles=[
        hot(FLASH, 1, .25, [1, 0, 0, 0, 0, 2.2, 0], 'legend-l4/glow', align='none', intensity=3.5), hot(FAN, 90, [.3, .95], [1.15, 1.3, 25, 9.8, .88, .06, 1], intensity=4),
        crumbs(FAN, 26, [.9, 1.7], [.95, .35, 10.5, 9.8, 0, 0, 1], ['#241d1b', '#3a2a24', '#5a463a'], size=.32), dust(FAN, 14, [.6, 1.3], [1.2, 2.4, 7, -.3, 0, 0, 1], RUST, keys((0, 0), (.08, .6), (1, 0)), size=keys((0, .5), (.3, 1.7), (1, 3.0)))]),
    'harpoon-shoots': dict(says='A bolt leaves the thrower, and what it leaves behind on its way. At the point of the bolt in its rail, forward: the way it goes; number0: metres it flies, number1: metres a second, number2: how much faster it falls each second.', light=light('#ffb060', 8, 7, .16, fadeIn=.01, fadeOut=.14), particles=[
        layer(LEFT, 30, 1.6, 'streak', [30, 0, 0, 0, 0, .10, 0], align='velocity', color='#d8dde2', alpha=.42, emissive=.25, intensity=1.1), hot(FAN, 26, [.2, .55], [.5, 2.2, 15, 9.8, .8, .028, -1], intensity=4),
        dust(FAN, 8, [.5, 1.0], [.9, 3, 5, -.4, 0, 0, -1], DUST, keys((0, 0), (.08, .42), (1, 0)), size=keys((0, .25), (.3, .9), (1, 1.5))), hot(SPARK, 22, [.4, 1.1], [0, 1.2, 1.4, 5, .62, .03, .45], intensity=3.4)]),
    'harpoon-drum': dict(says='The chain runs off the drum: sparks from under it, for number1 seconds. At the middle of the drum, forward: the way the thrower points, level.', light=light('#ffae58', 7, 6, None, flicker=.6, fadeIn=.03, fadeOut=.1), particles=[
        hot(DRUM, 120, 1.25, [.7, .9, 9.5, 9.8, .84, .024, .30], intensity=4.2), dust(FAN, 7, [.6, 1.1], [1.4, 2.4, 1.8, -.6, 0, 0, 1], RUST, keys((0, 0), (.1, .22), (1, 0)), size=keys((0, .25), (1, 1.0)))]),
}


if __name__ == '__main__':
    block = {}
    for n, e in LOOKS.items():
        for p in e['particles']:
            if p.get('align') == 'none': del p['align']
        block[n] = {'cullDistance': [240, 300], 'light': e['light'], 'particles': e['particles']}
    out = ['{', '  "format": 1,', '  "comment": "The harpoons of the Dragon Trap: what flies when a bolt leaves, strikes, its chain snaps tight, glows and bursts in molten iron. Written by art/harpoon/looks.py: change it there; shader: shaders/harpoon.hlsl. No picture of its own.",', '  "vfx": {']
    for k, (n, v) in enumerate(block.items()):
        out += [f'    // {LOOKS[n]["says"]}', f'    "{n}": {{ "cullDistance": {json.dumps(v["cullDistance"])}, "light": {json.dumps(v["light"])}, "particles": [', *(f'        {json.dumps(p)}' + (',' if i < len(v['particles']) - 1 else ' ] }' + (',' if k < len(block) - 1 else '')) for i, p in enumerate(v['particles']))]
    (HOME / 'blocks/harpoon.vfx.json').write_text('\n'.join([*out, '  }', '}', '']))
    print({n: sum(p['burst'] for p in v['particles']) for n, v in block.items()})
