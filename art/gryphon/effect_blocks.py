# SPDX-License-Identifier: MIT
"""blocks/gryphon.vfx.json: the gryphon's own effects. python3 art/gryphon/effect_blocks.py
What the shader's numbers mean: shaders/gryphon.hlsl. The pictures: effects.py; the nest: nest_model.py."""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def look(*user):
    return {"file": "shaders/build/gryphon.spv", "constants": list(user)}


def pic(name, **more):
    return dict(texture=f"vfx/gryphon/{name}.png", sampler="clamp", **more)


def sheet(name, fps=None):
    return pic(name, flipbook={"columns": 4, "rows": 4, **({"fps": fps} if fps else {})})


def keys(*pairs):
    return {"keys": [list(p) for p in pairs]}


GOLD = dict(color=["#fff0c0", "#ffd070", "#ffb038"], blend="additive", emissive=1, intensity=2.4)
FEATHER = dict(roll=0, emissive=.8, intensity=1.5, **sheet("feather", 9))


def feathers(up, turns, out, size, **more):
    return dict(speed=0, size=size, color="#ffffff", alpha=keys((0, 0), (.08, 1), (.82, 1), (1, 0)), shader=look(1, up, turns, out, .8, 1, 1.5), **FEATHER, **more)


def ribbons(up, turns, out, size, alpha, **more):
    return dict(speed=0, align="velocity", size=size, color=["#fff2cc", "#ffe09a"], emissive=.9, intensity=1.7, alpha=[alpha, alpha, alpha, .8 * alpha, .5 * alpha, 0], shader=look(2, up, turns, out, .7, .42, .8), **sheet("wind"), **more)


def specks(up, turns, out, **more):
    return dict(speed=0, size=[.17, .07], alpha=[0, 1, 1, .8, .5, 0], shader=look(1, up, turns, out, 0, 1, 3), **GOLD, **pic("soft"), **more)


def swing(seconds, **more):
    """The lines off the tips of its wings: two tips, three lines, fourteen pieces."""
    return dict(burst=84, maxCount=84, lifetime=seconds, speed=0, align="velocity", **more)


E = {}
# What the code calls "feathers" of the way home, at the foot of the lift and at the lip, and every second or so along a ridge the wind goes up.
E["nest-feathers"] = dict(cullDistance=[120, 145], particles=[
    ribbons(4.6, .30, 7.5, [9, 12], .95, rate=4.4, maxCount=20, lifetime=[2.6, 3.8]),
    feathers(2.7, .50, 6.5, [1.05, 1.05], rate=4.6, maxCount=48, lifetime=[7.5, 9.5]),
    specks(3.0, .60, 7, rate=14, maxCount=88, lifetime=[4.5, 6]),
])
E["rising-feathers"] = dict(cullDistance=[70, 95], particles=[
    ribbons(6.0, .36, 4.4, [6.5, 8], .95, burst=5, maxCount=5, lifetime=[1.5, 2.3]),
    feathers(4.6, .70, 4.0, [.85, .85], burst=8, maxCount=8, lifetime=[1.8, 2.5]),
    specks(5.0, .80, 4.2, burst=12, maxCount=12, lifetime=[1.4, 2.3]),
])
ROCK = dict(color=["#ece3d2", "#d8cebd"], intensity=1.3, lit=True)
E["gryphon-dust"] = dict(cullDistance=[60, 80], particles=[
    dict(burst=7, maxCount=7, lifetime=[.8, 1.7], speed=[.7, 2.6], spread="up", drag=2.4, gravity=-.9, size=keys((0, .35), (.25, 1.15), (1, 2.1)), alpha=[0, .85, .74, .55, .36, .19, .07, 0], roll=[0, 360], spin=[-40, 40],
         depthFade=.25, shader=look(4, 38, .45, .16, .8), **ROCK, **sheet("dust")),
    dict(burst=13, maxCount=13, lifetime=[1.5, 2.1], speed=[.8, 3.2], spread="up", drag=.10, gravity=-9.8, size=[.21, .21], alpha=keys((0, 1), (.9, 1), (1, 0)), roll=[0, 360], spin=[-260, 260],
         shader=look(4, 42, .75, .20, 0), color=["#d8cebc", "#d8cebc"], lit=True, **sheet("stone", 14)),
    dict(rate=26, duration=.8, delay=.06, maxCount=30, lifetime=[1.1, 1.6], speed=[.15, .7], spread="up", gravity=-9.8, size=[.075, .075], alpha=keys((0, 1), (.85, 1), (1, 0)), roll=[0, 360], spin=[-300, 300],
         shader=look(4, 8, .9, .26, 0), color="#cfc4b2", lit=True, **sheet("stone", 18)),
    dict(rate=7, duration=.7, delay=.1, maxCount=8, lifetime=[1.0, 1.6], speed=[.2, .6], spread="up", drag=.6, gravity=-2.2, size=keys((0, .25), (.4, .85), (1, 1.6)), alpha=[0, .5, .46, .34, .2, .09, 0], roll=[0, 360],
         spin=[-25, 25], depthFade=.25, shader=look(4, 5, .9, .22, .4), **ROCK, **sheet("dust")),
])
E["gryphon-strike"] = dict(cullDistance=[90, 120], light=dict(color="#ffcf80", brightness=5, radius=6, lifetime=.35, fadeIn=.02, fadeOut=.28, fog=.4), particles=[
    swing(.62, size=[.95, .95], alpha=.42, shader=look(3, .16, .34, .17), color="#fff0cc", intensity=1.6, emissive=1, blend="additive", **pic("line")),
    dict(burst=1, maxCount=1, lifetime=.20, speed=0, size=keys((0, 1.4), (.3, 3.0), (1, 3.4)), alpha=[1, .85, .35, 0], roll=[0, 360], shader=look(6, 1, .2, 0, 0, 0, 0, 0), blend="additive", emissive=1, intensity=3.4, color=["#fff6e0", "#ffc860"], **pic("star")),
    *[dict(burst=1, maxCount=1, delay=delay, lifetime=.42, speed=0, size=2.1, alpha=[1, 1, .85, .55, .28, .10, 0], roll=roll, shader=look(6, foot, .42, 0, 0, .32 * foot, up, 0), blend="additive", emissive=1, intensity=2.8,
           color=["#fff4d6", "#ffd88a", "#ff9c2c"], **pic("rake")) for foot, delay, roll, up in ((1, .01, 8, .10), (-1, .05, -14, -.05))],
    dict(burst=26, maxCount=26, lifetime=[.25, .7], speed=[4, 12], spread="outward", shape={"sphere": .2}, drag=3.2, gravity=-7, align="velocity", stretch=.030, size={"linear": [.075, .03]}, alpha=[1, 1, .9, .6, .3, 0],
         **GOLD, **pic("soft")),
    dict(burst=12, maxCount=12, lifetime=[.6, 1.2], speed=[1.6, 4.6], spread="outward", shape={"sphere": .35}, drag=3.0, size=keys((0, .35), (.3, 1.3), (1, 2.2)), alpha=[0, .38, .30, .20, .11, .05, 0], roll=[0, 360], spin=[-50, 50],
         color=["#e6dac4", "#d2c6b2"], lit=True, depthFade=.3, **sheet("dust")),
    dict(burst=7, maxCount=7, lifetime=[1.5, 2.6], speed=[2.4, 5.2], spread={"cone": 70}, shape={"sphere": .4}, drag=2.6, gravity=-1.7, size=[.42, .42], color="#ffffff", alpha=keys((0, 1), (.8, 1), (1, 0)),
         shader=look(5, 1.2, 0, 0, 1, 1), **FEATHER),
])
# The nest itself is a model (nest_model.py), a thing the pack brings (as the dragon's rocks are). The next one is there before the last one goes: they are the same, so nobody sees it. Its feathers stir in the wind.
E["nest-hollow"] = dict(cullDistance=[120, 150], particles=[
    dict(rate=1 / 6, maxCount=3, lifetime=9, speed=0, size=1, color="#ffffff", model="prop:kiln-warhorse-heights.gryphon-nest", fallbackTexture="vfx/gryphon/nest.png"),          # the picture is empty: rather no nest than a flat one
    dict(rate=.5, maxCount=4, lifetime=[4, 6], shape={"disc": 1.8}, speed=[.25, .6], spread={"cone": 40}, drag=.5, gravity=.05, size=[.34, .34], color="#ffffff", alpha=keys((0, 0), (.10, 1), (.8, 1), (1, 0)), shader=look(5, .30, 0, 0, 1, 1), **FEATHER),
])

if __name__ == "__main__":
    out = ["{", ' "format": 1,', ' "vfx": {']
    for i, (n, e) in enumerate(E.items()):
        rows = ",\n".join("    " + json.dumps(p) for p in e["particles"])
        head = "".join(f"   {json.dumps(k)}: {json.dumps(v)},\n" for k, v in e.items() if k != "particles")
        out.append(f'  "{n}": {{\n{head}   "particles": [\n{rows}\n   ]\n  }}' + ("," if i < len(E) - 1 else ""))
    (ROOT / "packs/heights" / "blocks/gryphon.vfx.json").write_text("\n".join(out) + "\n }\n}\n", encoding="utf-8")
    print(len(E), "effects;", {n: sum(p["maxCount"] for p in e["particles"]) for n, e in E.items()})
