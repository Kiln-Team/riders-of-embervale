# SPDX-License-Identifier: MIT
"""blocks/salamander.vfx.json: the salamander's own effects. python3 art/salamander/effect_blocks.py
What the shader's numbers mean: shaders/salamander.hlsl. The pictures: effects.py. Every glow is "emissive": as bright in the picture at noon as at midnight."""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OVER = [0, .29, .57, .86, .86, .57, .29, 0]                    # one comes as the one before it goes: together always the same
SHELL = (1.25, 1.42, 2.35, 1.12)                               # half its width, height and length, and how high its middle is: round the animal and its rider
STANDS = 2.0                                                   # seconds a foot may be on its print: the hind one steps where the front one stood


def look(*user):
    return {"file": "shaders/build/salamander.spv", "constants": list(user)}


def pic(name, **more):
    return dict(texture=f"vfx/salamander/{name}.png", sampler="clamp", **more)


def sheet(name, fps=None):
    return pic(name, flipbook={"columns": 4, "rows": 4, **({"fps": fps} if fps else {})})


def hot(intensity, color):
    return dict(blend="additive", emissive=1, intensity=intensity, color=color)


def lies(name, size, *user, **more):
    """A picture on the rock."""
    return dict(speed=0, mesh="quad-xz", faceCamera=False, size=size, shader=look(0, *user), **pic(name), **more)


def once(seconds, alpha):
    return dict(burst=1, maxCount=1, lifetime=seconds, alpha=alpha)


def always(seconds=4):
    return dict(rate=2 / seconds, maxCount=4, lifetime=seconds, alpha=OVER)


E = {}
E["salamander-print"] = dict(cullDistance=[70, 90], particles=[
    lies("print-soot", .80, .05, 0, 0, STANDS, color="#ffffff", **once(8, [.95, 1, 1, 1, 1, .95, .7, 0])),
    lies("spark", 1.9, .05, 0, .25, STANDS, **hot(1.0, "#ff6a1c"), **once(4.5, [.42, .36, .27, .18, .11, .06, .02, 0])),
    lies("print-rim", .80, .07, 0, .40, STANDS, **hot(3.6, ["#ffdca8", "#ffb45c", "#ff8e36", "#f86420", "#d84010", "#9c2406"]), **once(6, [1, 1, .72, .44, .24, .11, .04, 0])),
    lies("print-last", .80, .07, 0, .55, STANDS, **hot(2.0, ["#ff9040", "#ff6a20", "#f04a10", "#c83208", "#8c1c04"]), **once(8, [0, .30, .70, .80, .62, .40, .18, 0])),
    lies("print-hot", .80, .07, 0, 0, STANDS, **hot(3.4, ["#fff2d8", "#ffc070", "#ff8a30", "#ff5a14", "#e03a08", "#b02404"]), **once(2.6, [1, .80, .48, .27, .14, .07, .03, 0])),
])
E["salamander-embers"] = dict(cullDistance=[40, 55], particles=[
    dict(burst=11, maxCount=11, lifetime=[.5, 1.7], shape={"disc": .22}, spread="up", speed=[.5, 2.4], drag=1.9, size={"linear": [.060, .016]}, alpha=[1, 1, .95, .85, .7, .5, .25, 0],
         align="velocity", stretch=.03, shader=look(1, 2.6, .9, .5), **hot(3.6, ["#ffe2a8", "#ffa040", "#ff6418", "#b82c04"]), **pic("spark")),
    dict(burst=2, maxCount=2, lifetime=[.9, 1.6], shape={"disc": .12}, spread="up", speed=[.25, .6], drag=1.0, size={"linear": [.22, .85]}, alpha=[0, .26, .24, .19, .13, .08, .03, 0], roll=[0, 360],
         spin=[-25, 25], color="#4a423c", lit=True, depthFade=.15, shader=look(1, .5, .5, 0), **sheet("steam")),
])
E["salamander-shield"] = dict(cullDistance=[70, 90], light=dict(color="#ff8a3a", brightness=3.2, radius=6, offset=[0, 1.6, .4], fadeIn=.25, fadeOut=.7, lifetime=4, flicker=.12, fog=.4), particles=[
    dict(burst=72, maxCount=72, lifetime=[3.6, 4], speed=0, size=2.1, alpha=[0, .55, .58, .56, .54, .50, .38, 0], align="velocity", depthFade=.35, shader=look(2, .23, .45, 0, *SHELL),
         **hot(2.2, ["#ffc078", "#ffa850", "#ff983f", "#ff8432"]), **sheet("wisp", 11)),
    dict(burst=24, maxCount=24, lifetime=[.8, 1.2], speed=0, size={"linear": [1.5, 2.9]}, alpha=[0, .50, .56, .46, .32, .19, .08, 0], align="velocity", depthFade=.35, shader=look(2, .55, .9, 0, *SHELL),
         **hot(2.6, ["#ffcc88", "#ffa448", "#ff7a24"]), **sheet("wisp", 16)),
    dict(burst=34, maxCount=34, lifetime=[2.2, 4], speed=0, size={"linear": [.075, .030]}, alpha=[0, 1, 1, .95, .9, .8, .5, 0], align="velocity", stretch=.022, shader=look(2, .34, .9, 1, *SHELL),
         **hot(3.6, ["#ffe2a8", "#ffa040", "#ff6418"]), **pic("spark")),
])
E["salamander-vent"] = dict(cullDistance=[70, 95], light=dict(color="#ff7a28", brightness=2.8, radius=4.5, offset=[0, .35, 0], flicker=.16, fog=.5), particles=[
    lies("spark", 2.3, .05, 0, 0, color="#0c0705", **{**always(), "alpha": [round(.8 * x, 3) for x in OVER]}),
    lies("spark", 2.6, .06, 0, .4, **hot(1.1, "#ff5c14"), **{**always(), "alpha": [round(.5 * x, 3) for x in OVER]}),
    lies("crack", 1.7, .08, 0, .45, **hot(4.0, "#ffd0a0"), **always()),
    dict(rate=9, maxCount=20, lifetime=[.9, 2.2], shape={"box": [.55, .02, .10]}, spread="up", speed=[.3, 1.1], drag=.7, size={"linear": [.055, .014]}, alpha=[0, 1, 1, .9, .75, .55, .28, 0],
         align="velocity", stretch=.03, shader=look(1, 1.6, .7, .5), **hot(3.6, ["#ffe2a8", "#ffa040", "#ff6418", "#b82c04"]), **pic("spark")),
    dict(rate=5, maxCount=12, lifetime=[1.5, 2.3], shape={"box": [.50, .02, .10]}, spread="up", speed=[.5, .9], drag=.25, size={"linear": [.55, 1.25]}, alpha=[0, .30, .34, .30, .23, .15, .07, 0],
         align="velocity", shader=look(1, .7, .35, 0), **hot(1.3, ["#ffc890", "#ffb070", "#e8a884"]), **sheet("wisp", 8)),
    dict(rate=2.4, maxCount=9, lifetime=[2.6, 3.6], shape={"box": [.45, .02, .08]}, spread="up", speed=[.35, .7], drag=.2, size={"linear": [.30, 1.7]}, alpha=[0, .20, .24, .21, .16, .10, .04, 0],
         roll=[0, 360], spin=[-14, 14], color="#d8d2ca", lit=True, depthFade=.25, shader=look(1, .35, .22, 0), **sheet("steam")),
])
E["salamander-steam"] = dict(cullDistance=[60, 80], particles=[
    lies("spark", 1.8, .06, 0, 0, **hot(2.2, "#ff7a30"), **once(.7, [1, .75, .5, .32, .18, .09, .03, 0])),
    dict(burst=30, maxCount=30, lifetime=[1.4, 3.6], shape={"disc": .35}, spread={"cone": 30}, speed=[.9, 6.4], drag=2.3, size={"keys": [[0, .30], [.25, 1.3], [1, 3.0]]},
         alpha=[0, .34, .31, .24, .17, .10, .04, 0], roll=[0, 360], spin=[-40, 40], color="#eef2f4", lit=True, depthFade=.3, shader=look(1, .9, .55, 0), **sheet("steam")),
    dict(burst=26, maxCount=26, lifetime=[.9, 1.9], shape={"disc": .45}, spread="outward", speed=[.8, 3.8], drag=2.6, size={"keys": [[0, .30], [.3, 1.1], [1, 2.0]]},
         alpha=[0, .27, .24, .18, .12, .07, .03, 0], roll=[0, 360], spin=[-50, 50], color="#e6ecef", lit=True, depthFade=.3, shader=look(1, .6, .3, 0), **sheet("steam")),
    dict(burst=26, maxCount=26, lifetime=[.35, .8], shape={"disc": .25}, spread={"cone": 62}, speed=[2.2, 5.0], gravity=-9.8, size={"linear": [.050, .022]}, alpha=[1, 1, .95, .9, .75, .55, .3, 0],
         align="velocity", stretch=.035, color="#dcefff", intensity=1.5, lit=True, **pic("drop")),
])
E["salamander-updraft"] = dict(cullDistance=[140, 180], light=dict(color="#ff8a3a", brightness=3.5, radius=12, offset=[0, 1.2, 0], fadeIn=.4, fadeOut=1.5, lifetime=8, flicker=.10, fog=.6), particles=[
    lies("spark", 17, .15, 0, .3, **hot(.9, "#ff7a2c"), **once(8, [0, .42, .42, .40, .36, .30, .18, 0])),
    dict(speed=0, mesh="quad-xz", faceCamera=False, burst=1, maxCount=1, lifetime=1.3, size={"linear": [1.5, 21]}, alpha=[.9, .75, .58, .42, .28, .16, .07, 0], shader=look(0, .15, 0, 0), **hot(2.0, "#ffb060"), **pic("ring")),
    dict(rate=34, duration=7, maxCount=150, lifetime=[3.2, 4.4], speed=0, size={"keys": [[0, .10], [.5, .085], [1, .03]]}, alpha=[0, 1, 1, 1, .9, .75, .45, 0], align="velocity", stretch=.030,
         shader=look(3, 6.6, .45, 8.5), **hot(3.6, ["#ffe2a8", "#ffb050", "#ff8428", "#e04c0c"]), **pic("spark")),
    dict(rate=24, duration=7, maxCount=106, lifetime=[3.4, 4.4], speed=0, size={"linear": [4.2, 9.5]}, alpha=[0, .17, .22, .21, .18, .13, .06, 0], align="velocity",
         shader=look(3, 6.4, .22, 7.6, .34), **hot(1.4, ["#ffc080", "#ffb878", "#ffc898", "#ffd8b4"]), **sheet("wisp", 4)),
    dict(rate=8, duration=7, maxCount=24, lifetime=[2.2, 2.9], speed=0, size={"linear": [3.6, 8.0]}, alpha=[0, .50, .54, .46, .34, .21, .09, 0], align="velocity",
         shader=look(3, 4.6, .20, 6.4, .42), **hot(2.0, ["#ffa450", "#ffac60", "#ffb878", "#ffc898"]), **sheet("wisp", 5)),
    dict(rate=7, duration=7, maxCount=33, lifetime=[3.8, 4.6], speed=0, size={"linear": [3.0, 9.0]}, alpha=[0, .09, .13, .13, .11, .08, .03, 0], roll=[0, 360], spin=[-18, 18],
         color="#f0dcc8", lit=True, depthFade=1.0, shader=look(3, 6.2, .5, 6.0), **sheet("steam")),
])
DROP = dict(speed=0, size=.060, color="#e4f3fa", intensity=2.0, lit=True, align="velocity", stretch=.022, **pic("drop"))


def drips(x, z, high, every, first, ring):
    """A drop that falls to one point, and the small ring it makes there."""
    falls = (2 * high / 9.8) ** .5
    return [dict(rate=1 / every, delay=first, maxCount=2, lifetime=round(falls, 3), shader=look(4, 9.8, 1, 0, 0, x, high, z), **DROP),
            dict(speed=0, mesh="quad-xz", faceCamera=False, rate=1 / every, delay=round(first + falls, 3), maxCount=3, lifetime=1.3, size={"keys": [[0, .05], [.3, ring * .55], [1, ring]]}, roll=[0, 360],
                 alpha=[.85, .75, .60, .44, .29, .16, .06, 0], color="#e4f3fa", intensity=2.0, lit=True, shader=look(0, .06, 1, 0, 0, x, 0, z), **pic("ripple"))]


# Played twice: on the wall, where it is a stain that runs down, and on the ground below, where the drops fall into what stands there. Each half leaves out what belongs to the other.
E["salamander-seep"] = dict(cullDistance=[45, 60], particles=[
    lies("wet", 4.4, .05, 2, 0, 0, 0, 0, -1.9, color="#ffffff", lit=True, **always(6)),
    dict(rate=1.5, maxCount=6, lifetime=[2.0, 2.6], shape={"box": [.05, .02, .05]}, shader=look(4, 1.25, 0, 0, 0, 0, .05, .10), **{**DROP, "size": .05, "alpha": [0, .8, .9, .9, .9, .8, .5, 0]}),
    dict(rate=.75, delay=.4, maxCount=2, lifetime=[1.0, 1.1], shader=look(4, 9.8, 0, 0, 0, 0, .06, -4.0), **DROP),
    lies("puddle", 2.4, .04, 1, 0, color="#ffffff", lit=True, **always(6)),
    *drips(.06, -.10, 1.1, 1.35, 0, .62), *drips(-.30, .12, .9, 2.3, .7, .44),
])
E["salamander-den-print"] = dict(cullDistance=[70, 95], particles=[
    lies("print-soot", .80, .05, 0, 0, color="#ffffff", **always()),
    lies("spark", 1.5, .05, 0, .4, **hot(.8, "#ff5a14"), **{**always(), "alpha": [round(.34 * x, 3) for x in OVER]}),
    lies("print-rim", .80, .07, 0, .55, **hot(2.8, "#ff7a26"), **always()),
    lies("print-last", .80, .07, 0, .60, **hot(1.8, "#ff5a18"), **always()),
])

if __name__ == "__main__":
    out = ["{", ' "format": 1,', ' "vfx": {']
    for i, (n, e) in enumerate(E.items()):
        rows = ",\n".join("    " + json.dumps(p) for p in e["particles"])
        head = "".join(f"   {json.dumps(k)}: {json.dumps(v)},\n" for k, v in e.items() if k != "particles")
        out.append(f'  "{n}": {{\n{head}   "particles": [\n{rows}\n   ]\n  }}' + ("," if i < len(E) - 1 else ""))
    (ROOT / "packs/heights" / "blocks/salamander.vfx.json").write_text("\n".join(out) + "\n }\n}\n", encoding="utf-8")
    print(len(E), "effects;", {n: sum(p["maxCount"] for p in e["particles"]) for n, e in E.items()})
