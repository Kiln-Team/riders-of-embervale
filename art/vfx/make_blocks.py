#!/usr/bin/env python3
"""Writes blocks/vfx.json: every effect of the horse from a few shared pieces, so that one kind of dust is one kind of dust everywhere.

    python3 art/vfx/make_blocks.py
"""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]

# Nothing tells a clip's event what the hoof stands on, so one dust has to do for grass, sand, stone, snow, planks and a ford: grey with a breath of
# warmth. Browner is a mistake on snow and in water, greyer looks like smoke on a road. The crumbs are dark and few.
DUST = ["#b4ada1", "#aaa398", "#a19b91"]
# A few small puffs on open ground: in the ground's own colour nobody sees them.
PALE = ["#c5bba9", "#d1c9ba"]
EARTH = ["#4a4036", "#3c342d"]
STONE = ["#8b857c", "#77716a"]
EMBER = {"keys": [[0, "#ffd9a0"], [0.35, "#ffa24a"], [0.75, "#ff6a1e"], [1, "#a82a08"]]}

HOOF, BODY = 0.10, 0.46      # how far the ground lies below a hoof's joint and below a lying horse's


def ground(low, high, drop, patch, swirl=0.0, fine=1.0, back=0.0, bounce=0.0):
    return {"file": "shaders/build/ground.spv", "constants": [low, high, drop, patch, swirl, fine, back, bounce]}


def embers(mode, ring, back, half, turn=0.0, low=0.0, swirl=0.0, width=0.32):
    return {"file": "shaders/build/embers.spv", "constants": [mode, ring, back, half, turn, low, swirl, width]}


def dust(burst, size, alpha, life, speed, patch, throw=(8, 45), drop=HOOF, back=0.0, **more):
    """Puffs that open quickly, hang and thin out."""
    a, b = size
    p = {"burst": burst, "lifetime": life, "speed": speed, "drag": 3.2, "spread": "sphere", "gravity": 0.10,
         "size": {"keys": [[0, a], [0.14, a + (b - a) * 0.55], [0.45, a + (b - a) * 0.82], [1, b]]},
         "alpha": {"keys": [[0, alpha * 0.55], [0.08, alpha], [0.35, alpha * 0.62], [0.7, alpha * 0.22], [1, 0]]},
         "color": DUST, "roll": [-28, 28], "spin": [-14, 14], "lit": True, "depthFade": 0.35,
         "texture": "vfx/puff.png", "flipbook": {"columns": 4, "rows": 4}, "sampler": "clamp",
         "shader": ground(*throw, drop, patch, swirl=0.9, fine=0.9, back=back)}
    p.update(more)
    return p


def veil(burst, size, alpha, life, patch=0.3, drop=HOOF, speed=(0.6, 1.8), throw=(4, 26), back=0.3):
    """What hangs in the air afterwards and joins one hoofbeat to the next: few, wide, thin."""
    a, b = size
    p = dust(burst, size, alpha, life, list(speed), patch, throw=throw, drop=drop, back=back, drag=1.5)
    p["size"] = {"keys": [[0, a], [0.3, a + (b - a) * 0.5], [1, b]]}
    p["alpha"] = {"keys": [[0, 0], [0.16, alpha], [0.5, alpha * 0.55], [1, 0]]}
    p["spin"] = [-8, 8]
    return p


def clods(burst, size, life, speed, throw=(30, 70), drop=HOOF, back=0.0, color=None, patch=0.08, **more):
    """Crumbs of earth that fly, tumble, land and are gone."""
    p = {"burst": burst, "lifetime": life, "speed": speed, "spread": "sphere", "gravity": -9.8, "drag": 0.25,
         "size": {"keys": [[0, size], [0.85, size], [1, 0]]}, "color": color or EARTH, "roll": [0, 360], "spin": [-420, 420], "lit": True,
         "texture": "vfx/clod.png", "flipbook": {"columns": 4, "rows": 4, "fps": 22}, "sampler": "clamp",
         "shader": ground(*throw, drop, patch, back=back, bounce=0.28)}
    p.update(more)
    return p


def breath(rate, alpha, size, speed, life, duration):
    """Out of a nostril, along the joint's own y: outward and forward. Fast and slow puffs together draw it out; if they all stopped at the same place they would pile up into a white ball."""
    a, b = size
    return {"rate": rate, "duration": duration, "lifetime": life, "speed": speed, "spread": {"cone": 15}, "drag": 1.5, "gravity": 0.16,
            "size": {"keys": [[0, a], [0.3, a + (b - a) * 0.6], [1, b]]},
            "alpha": {"keys": [[0, alpha * 0.6], [0.08, alpha], [0.35, alpha * 0.5], [0.7, alpha * 0.16], [1, 0]]},
            "color": "#dfe4ea", "roll": [0, 360], "spin": [-25, 25], "lit": True, "depthFade": 0.12,
            "texture": "vfx/puff.png", "flipbook": {"columns": 4, "rows": 4}, "sampler": "clamp"}


# For the ones that end on the horse's outline: they stay bright until the last moment.
def until_there(metres):
    return {"keys": [[0, 0], [0.12, metres], [0.90, metres], [1, 0]]}


def sparks_of_flame(metres, glow, **more):
    p = {"spread": "sphere", "size": {"keys": [[0, 0], [0.10, metres], [0.7, metres * 0.8], [1, 0]]}, "color": EMBER, "intensity": glow, "emissive": 1,
         "texture": "vfx/ember.png", "sampler": "clamp", "blend": "additive"}
    p.update(more)
    return p


E = {}

# ---- hooves ---------------------------------------------------------------------------------------------------------------------
E["hoof-walk"] = {"cullDistance": [20, 30], "particles": [
    dust(3, (0.13, 0.52), 0.50, [0.7, 1.1], [0.4, 1.0], 0.09, color=PALE)]}
E["hoof-trot"] = {"cullDistance": [30, 45], "particles": [
    dust(4, (0.12, 0.74), 0.44, [0.8, 1.2], [0.8, 2.2], 0.10, back=0.3, throw=(5, 40)),
    clods(2, 0.030, [0.45, 0.7], [1.4, 2.6], back=0.5)]}
E["hoof-canter"] = {"cullDistance": [40, 55], "particles": [
    dust(5, (0.16, 0.95), 0.42, [0.8, 1.3], [1.3, 4.2], 0.12, throw=(4, 40), back=0.5),
    veil(1, (0.40, 1.60), 0.20, [1.2, 1.6]),
    clods(3, 0.040, [0.5, 0.85], [2.2, 4.0], back=0.62)]}
# Four beats in half a second: each effect that is still there when the horse is long gone is one more for the game to run. None lasts longer than 1.6 s.
E["hoof-gallop"] = {"cullDistance": [45, 65], "particles": [
    dust(8, (0.20, 1.25), 0.50, [0.8, 1.4], [1.8, 6.5], 0.18, throw=(3, 40), back=0.6),
    veil(2, (0.60, 2.20), 0.24, [1.2, 1.6]),
    clods(6, 0.044, [0.5, 1.0], [3.0, 6.2], throw=(22, 70), back=0.66)]}
E["hoof-skid"] = {"cullDistance": [40, 55], "particles": [
    dust(0, (0.18, 1.10), 0.46, [0.9, 1.5], [0.9, 3.0], 0.14, throw=(4, 32), rate=22, duration=0.36),
    veil(1, (0.50, 1.80), 0.20, [1.3, 1.9]),
    clods(0, 0.034, [0.4, 0.7], [1.8, 3.6], throw=(15, 45), rate=16, duration=0.3)]}

# ---- landing, rear, kick, fall ----------------------------------------------------------------------------------------------------
E["land-dust"] = {"cullDistance": [40, 55], "particles": [
    dust(8, (0.24, 1.25), 0.50, [0.9, 1.5], [1.8, 4.4], 0.20, throw=(3, 26)),
    veil(1, (0.60, 2.10), 0.20, [1.4, 2.1]),
    clods(5, 0.038, [0.4, 0.7], [2.0, 3.8], throw=(25, 60), patch=0.16)]}
# Seven hundred kilos on two hooves, a hand's breadth apart in time: two rings of dust that run into one another and out past the horse on every side,
# earth thrown to its knees, stones skipping ahead, and a cloud that hangs.
E["rear-slam"] = {"cullDistance": [50, 70], "particles": [
    dust(20, (0.34, 1.90), 0.62, [1.0, 1.8], [6.0, 9.6], 0.34, throw=(1, 9), drag=2.7),
    dust(7, (0.36, 1.80), 0.50, [0.9, 1.5], [2.2, 4.4], 0.26, throw=(35, 75)),
    veil(4, (1.10, 3.30), 0.22, [1.6, 2.6], patch=0.8),
    clods(9, 0.055, [0.6, 1.0], [4.2, 7.4], throw=(16, 42), color=STONE, patch=0.24),
    clods(9, 0.075, [0.6, 1.0], [3.2, 5.6], throw=(38, 72), patch=0.18)]}
E["kick-dirt"] = {"cullDistance": [40, 55], "particles": [
    dust(7, (0.20, 1.15), 0.52, [0.9, 1.4], [2.0, 6.0], 0.14, throw=(8, 48), back=0.6),
    veil(1, (0.60, 2.00), 0.20, [1.4, 2.1]),
    clods(9, 0.050, [0.6, 1.0], [3.6, 7.0], throw=(24, 62), back=0.74),
    clods(6, 0.026, [0.5, 0.8], [3.0, 6.0], throw=(30, 70), back=0.6)]}
# Follows the hoof through the air: a smear of dust along its path, and the earth that was on it coming off.
E["kick-swing"] = {"cullDistance": [30, 45], "particles": [
    {"rate": 64, "duration": 0.17, "lifetime": [0.24, 0.40], "speed": [0.1, 0.5], "spread": "sphere", "size": {"keys": [[0, 0.16], [0.3, 0.34], [1, 0.62]]},
     "alpha": {"keys": [[0, 0.44], [0.35, 0.26], [1, 0]]}, "color": DUST, "lit": True, "roll": [0, 360], "depthFade": 0.1,
     "texture": "vfx/puff.png", "flipbook": {"columns": 4, "rows": 4}, "sampler": "clamp"},
    {"rate": 60, "duration": 0.17, "lifetime": [0.5, 0.8], "speed": [0.3, 1.5], "spread": "sphere", "gravity": -9.8, "size": {"keys": [[0, 0.036], [0.85, 0.036], [1, 0]]},
     "color": EARTH, "lit": True, "roll": [0, 360], "spin": [-420, 420], "texture": "vfx/clod.png", "flipbook": {"columns": 4, "rows": 4, "fps": 22},
     "sampler": "clamp"}]}
E["fall-dust"] = {"cullDistance": [45, 65], "particles": [
    dust(15, (0.40, 2.10), 0.58, [1.3, 2.2], [3.0, 6.2], 0.85, throw=(1, 16), drop=BODY, drag=2.6),
    dust(5, (0.35, 1.60), 0.40, [1.2, 1.9], [0.8, 2.2], 0.75, throw=(35, 75), drop=BODY),
    veil(3, (1.10, 3.40), 0.20, [2.2, 3.3], patch=0.9, drop=BODY),
    clods(9, 0.040, [0.5, 0.9], [2.4, 5.0], throw=(18, 50), drop=BODY, patch=0.85)]}

# ---- breath -----------------------------------------------------------------------------------------------------------------------
E["breath"] = {"cullDistance": [12, 18], "particles": [breath(16, 0.20, (0.05, 0.40), [0.4, 1.4], [0.6, 1.2], 0.7)]}
E["breath-hard"] = {"cullDistance": [16, 24], "particles": [breath(26, 0.17, (0.06, 0.46), [0.8, 2.4], [0.5, 1.0], 0.32)]}

# ---- the Flame -----------------------------------------------------------------------------------------------------------------------
# What glows of itself has "emissive": 1: the camera's exposure is taken out, so it is as bright in the picture at noon as at midnight. Without it
# embers drown in daylight and dazzle at night. Keep the big ones at an intensity of 1 to 2.4 and the crumbs under 4, as More Spells has them.
# The ones with "blend": "alpha" cover what is behind them: added light alone is nothing against a bright sky, and many on top of each other never
# get brighter than one.

# The armoured horse of models/warhorse.glb, measured: height of the back, half the length of the body, half its width.
HORSE = dict(back=2.10, half=1.25, width=0.60)


def flames(size, life, mode, ring=0.0, hollow=0.0, alpha=0.8, glow=2.0, swirl=0.4, speed=(0.3, 0.8), **more):
    """Licks of flame standing on their feet: they don't roll."""
    p = {"lifetime": life, "speed": list(speed), "spread": "sphere",
         "size": {"keys": [[0, size * 0.5], [0.3, size], [1, size * 1.2]]}, "alpha": {"keys": [[0, 0], [0.12, alpha], [0.68, alpha * 0.8], [1, 0]]},
         "color": ["#ffd08a", "#ff9a3c", "#e8581a"], "intensity": glow, "emissive": 1, "texture": "vfx/wisp.png", "flipbook": {"columns": 4, "rows": 4},
         "sampler": "clamp", "blend": "alpha", "depthFade": 0.2, "shader": embers(mode, ring, **HORSE, low=hollow, swirl=swirl)}
    p.update(more)
    return p


def haze(burst, size, alpha, life, mode, ring=0.0, speed=(0.3, 1.0), **more):
    """Smoke with the Flame still in it: it glows, cools to brown and is gone."""
    a, b = size
    p = {"burst": burst, "lifetime": life, "speed": list(speed), "spread": "sphere", "drag": 1.6, "gravity": 0.15,
         "size": {"keys": [[0, a], [0.35, a + (b - a) * 0.6], [1, b]]}, "alpha": {"keys": [[0, 0], [0.14, alpha], [0.45, alpha * 0.6], [1, 0]]},
         "color": {"keys": [[0, "#ffb765"], [0.3, "#e98a44"], [0.65, "#9c6a4a"], [1, "#6f5a4b"]]}, "intensity": 1.0, "emissive": 1,
         "roll": [0, 360], "spin": [-16, 16], "texture": "vfx/puff.png", "flipbook": {"columns": 4, "rows": 4}, "sampler": "clamp",
         "depthFade": 0.5, "shader": embers(mode, ring, **HORSE, swirl=0.5)}
    p.update(more)
    return p


def kicked_up(burst, delay):
    """The first strides: a horse that comes out at a gallop leaves a cloud where it stood."""
    return dust(burst, (0.40, 2.10), 0.50, [0.9, 1.7], [2.4, 5.4], 0.9, throw=(2, 26), drop=0.0, delay=delay)


FLASH = {"color": "#ffb468", "brightness": 4.0, "radius": 10, "flicker": 0.22, "fog": 0.35, "offset": [0, 1.4, 0]}

# Embers run in low over the ground from all sides, climb what will be the legs and the barrel, and burst into flame in the shape of the horse: out of
# that it comes, 0.45 s after the start (a little later in a joined player's game: the flames cover 0.4 to 0.8 s). Then dust, and sparks in the air.
E["arrive-gather"] = {"cullDistance": [90, 130], "particles": [
    sparks_of_flame(0.105, 2.4, rate=520, duration=0.22, lifetime=[0.40, 0.62], speed=0, size=until_there(0.105), blend="alpha",
                    shader=embers(0, 4.8, **HORSE, turn=2.2, low=0.26, swirl=0.22)),
    sparks_of_flame(0.044, 3.8, rate=300, duration=0.30, lifetime=[0.36, 0.58], speed=0, align="velocity", stretch=0.022, size=until_there(0.044),
                    shader=embers(0, 4.0, **HORSE, turn=1.6, low=0.14, swirl=0.12)),
    flames(0.60, [0.25, 0.45], 3, ring=1.9, rate=95, duration=0.32, delay=0.06, alpha=0.7),
    flames(1.10, [0.34, 0.58], 2, burst=40, rate=280, duration=0.20, delay=0.30, alpha=0.95, speed=(0.8, 2.0), depthFade=0.04),
    haze(20, (0.9, 2.3), 0.62, [0.5, 1.1], 2, delay=0.32, depthFade=0.12),
    kicked_up(13, 0.46),
    sparks_of_flame(0.055, 3.6, burst=60, delay=0.46, lifetime=[0.5, 1.3], speed=[1.6, 4.4], gravity=-1.2, drag=1.3,
                    shader=embers(2, 0, **HORSE, swirl=1.6))],
    "light": {**FLASH, "lifetime": 1.5, "fadeIn": 0.40, "fadeOut": 0.85}}
# When nobody said beforehand where the horse will appear, its body is there first and gallops off at once: embers that gather then build an
# empty horse behind it. So it springs out of them instead.
E["arrive-burst"] = {"cullDistance": [90, 130], "particles": [
    flames(1.10, [0.24, 0.50], 2, burst=40, rate=220, duration=0.16, alpha=0.95, speed=(0.8, 2.0), depthFade=0.04),
    haze(20, (0.9, 2.3), 0.62, [0.5, 1.1], 2, depthFade=0.12),
    kicked_up(13, 0.0),
    sparks_of_flame(0.070, 3.6, burst=90, lifetime=[0.45, 1.20], speed=[1.4, 4.2], gravity=-1.0, drag=1.4, shader=embers(2, 0, **HORSE, swirl=1.6)),
    sparks_of_flame(0.036, 3.8, burst=50, lifetime=[0.35, 0.75], speed=[2.4, 5.6], gravity=0.6, drag=2.4, align="velocity", stretch=0.022,
                    shader=embers(2, 0, **HORSE, swirl=0.8))],
    "light": {**FLASH, "lifetime": 1.1, "fadeIn": 0.05, "fadeOut": 0.9}}
E["arrive-trail"] = {"cullDistance": [90, 130], "particles": [
    sparks_of_flame(0.066, 3.4, rate=100, duration=1.5, lifetime=[0.6, 1.4], speed=[0.3, 1.0], gravity=0.35, drag=1.2, shader=embers(2, 0, **HORSE, swirl=1.5)),
    flames(0.70, [0.28, 0.50], 2, rate=30, duration=0.9, alpha=0.6)]}
# The same way back: the horse is embers, they sink and run off over the ground. No light: a horse sent home in a camp at night must not flash.
E["leave-scatter"] = {"cullDistance": [70, 100], "particles": [
    flames(0.90, [0.26, 0.46], 2, burst=26, alpha=0.7, speed=(0.4, 1.2)),
    sparks_of_flame(0.075, 3.4, burst=130, lifetime=[0.60, 1.10], speed=0, size={"keys": [[0, 0.070], [0.55, 0.062], [1, 0]]},
                    shader=embers(1, 4.0, **HORSE, turn=1.8, low=0.20, swirl=0.22)),
    sparks_of_flame(0.036, 3.8, burst=40, lifetime=[0.55, 0.90], speed=0, size={"keys": [[0, 0.040], [0.6, 0.034], [1, 0]]}, align="velocity", stretch=0.020,
                    shader=embers(1, 3.2, **HORSE, turn=1.4, low=0.12, swirl=0.12)),
    dust(6, (0.35, 1.70), 0.36, [0.9, 1.5], [0.8, 2.2], 0.9, throw=(3, 24), drop=0.0)]}
# Over a fallen horse, until it is up or gone: the Flame hasn't let go of it. Also how its rider finds it in high grass.
E["downed-embers"] = {"cullDistance": [55, 80], "particles": [
    sparks_of_flame(0.080, 3.4, rate=11, lifetime=[1.6, 2.8], speed=[1.0, 2.0], gravity=0.10, drag=0.40, shader=embers(3, 1.7, **HORSE, swirl=0.7)),
    sparks_of_flame(0.135, 2.2, rate=20, lifetime=[1.6, 2.8], speed=[1.1, 2.2], gravity=0.10, drag=0.38, blend="alpha", shader=embers(3, 1.7, **HORSE, swirl=0.7)),
    flames(0.90, [0.7, 1.1], 3, ring=1.7, hollow=0.55, rate=18, alpha=0.85, speed=(0.1, 0.3), depthFade=0.06),
    haze(0, (0.6, 1.9), 0.42, [1.6, 2.4], 3, ring=0.9, speed=(1.6, 2.4), rate=4.5, drag=0.30, depthFade=0.12)]}
# Around a horse that gathers its legs (it stands after 1.7 s): flames run round it on the ground, embers climb with it, and it shakes the last ones off.
E["revive-rise"] = {"cullDistance": [70, 100], "particles": [
    flames(1.05, [0.45, 0.80], 3, ring=1.9, hollow=0.45, rate=46, duration=1.35, alpha=0.8),
    sparks_of_flame(0.085, 3.4, rate=80, duration=1.5, lifetime=[0.8, 1.5], speed=[1.6, 3.6], gravity=0.4, drag=0.8, shader=embers(3, 1.7, **HORSE, swirl=1.0)),
    sparks_of_flame(0.130, 2.2, rate=55, duration=1.5, lifetime=[0.8, 1.4], speed=[1.6, 3.4], gravity=0.4, drag=0.8, blend="alpha",
                    shader=embers(3, 1.7, **HORSE, swirl=0.9)),
    haze(10, (0.8, 2.4), 0.40, [1.0, 1.7], 3, ring=1.4, speed=(0.8, 1.8), delay=0.15),
    sparks_of_flame(0.065, 3.6, burst=50, delay=1.55, lifetime=[0.6, 1.3], speed=[0.8, 2.4], gravity=-0.6, drag=1.2, shader=embers(2, 0, **HORSE, swirl=1.4))],
    "light": {**FLASH, "brightness": 3.0, "radius": 8, "lifetime": 2.0, "fadeIn": 0.4, "fadeOut": 1.1, "offset": [0, 1.2, 0]}}

# ---- blows ------------------------------------------------------------------------------------------------------------------------
# At the feet of a trampled body.
E["trample-hit"] = {"cullDistance": [40, 55], "particles": [
    dust(7, (0.22, 1.20), 0.50, [0.8, 1.3], [1.6, 4.4], 0.20, throw=(5, 45), drop=0.0),
    dust(4, (0.18, 0.80), 0.36, [0.5, 0.9], [1.4, 3.0], 0.15, throw=(-10, 50), drop=-0.75),
    clods(6, 0.044, [0.5, 0.9], [2.8, 5.4], throw=(25, 65), drop=0.0, patch=0.2)]}
# At the chest of what a hoof hit: dust out of cloth and hide, and a quick hard spray that says where.
E["blow-hit"] = {"cullDistance": [40, 55], "particles": [
    dust(9, (0.20, 1.15), 0.62, [0.50, 0.95], [2.4, 6.0], 0.10, throw=(-30, 55), drop=0.0, drag=4.2),
    {"burst": 9, "lifetime": [0.12, 0.22], "speed": [4.5, 8.0], "spread": "sphere", "drag": 5.0, "align": "velocity", "stretch": 0.05,
     "size": {"linear": [0.045, 0.02]}, "alpha": {"keys": [[0, 0.75], [1, 0]]}, "color": "#efe6d6", "lit": True, "texture": "vfx/streak.png",
     "sampler": "clamp"},
    clods(5, 0.026, [0.35, 0.6], [2.2, 4.4], throw=(0, 60), drop=0.0, patch=0.05)]}
# Hoof iron on steel. Only with blow-hit, only on what the game itself calls armoured.
E["steel-sparks"] = {"cullDistance": [40, 55], "particles": [
    {"burst": 16, "lifetime": [0.18, 0.50], "speed": [2.5, 7.0], "spread": "sphere", "gravity": -9.0, "drag": 1.6, "align": "velocity", "stretch": 0.036,
     "size": {"linear": [0.014, 0.007]}, "color": {"keys": [[0, "#fff0cf"], [0.4, "#ffc064"], [1, "#e0561a"]]}, "alpha": {"keys": [[0, 1], [0.7, 0.8], [1, 0]]},
     "intensity": 4.0, "emissive": 1, "texture": "vfx/streak.png", "sampler": "clamp", "blend": "additive"},
    {"burst": 1, "lifetime": 0.09, "speed": 0, "size": {"linear": [0.34, 0.20]}, "alpha": {"linear": [0.7, 0]}, "color": "#ffdca0", "intensity": 2.6, "emissive": 1,
     "texture": "vfx/ember.png", "sampler": "clamp", "blend": "additive"}]}

# ---- a pegasus in the air ----------------------------------------------------------------------------------------------------------
# The line behind the tip of a wing (shaders/trail.hlsl). Each player's own game plays it, one for each tip, and tells it every picture where the
# camera is and how strong it is to be (src/AirTrails.cs). A loop that is over sooner than any picture, with a burst of one: exactly one piece for
# every picture. The strongest line lasts 0.46 s: 128 pieces are enough for 270 pictures a second. Three emitters: in a curve each lays a third.
# The block's own alpha is 0: the shader gives it.
E["tip-streak"] = {"cullDistance": [70, 95], "particles": [
    {"burst": 1, "loop": True, "duration": 0.001, "lifetime": 0.46, "speed": 0, "drag": 0, "size": 0.05, "alpha": 0, "color": "#ffffff", "lit": True,
     "align": "velocity", "texture": "vfx/line.png", "sampler": "clamp", "maxCount": 128,
     "shader": {"file": "shaders/build/trail.spv", "constants": [0.05, 0.12, 0.16, 0.46, 0.65, 0.0032, third]}} for third in (0, 1, 2)]}

# The air (shaders/air.hlsl). What flies off a pegasus takes the flight's speed from code, in the number "speed": see there. All four begin on each
# player's own screen, by what it draws (src/AirBursts.cs).
MIST = ["#e8edf4", "#dbe2ec", "#f1f4f8"]
PRESS, RING, FEATHER, SHEET, ASIDE = range(5)


def air(what, keeps, swirl, fine, low, high, a, b):
    return {"file": "shaders/build/air.spv", "constants": [what, keeps, swirl, fine, low, high, a, b]}


def mist(size, alpha, life, shader, **more):
    a, b = size
    p = {"lifetime": life, "speed": 1, "spread": "sphere", "drag": 3.0,
         "size": {"keys": [[0, a], [0.18, a + (b - a) * 0.5], [0.5, a + (b - a) * 0.8], [1, b]]},
         "alpha": {"keys": [[0, 0], [0.10, alpha], [0.4, alpha * 0.6], [0.75, alpha * 0.18], [1, 0]]},
         "color": MIST, "roll": [0, 360], "spin": [-40, 40], "lit": True, "depthFade": 0.7,
         "texture": "vfx/mist.png", "flipbook": {"columns": 4, "rows": 4}, "sampler": "clamp", "shader": shader}
    p.update(more)
    return p


def feathers(burst, keeps, **more):
    """They come loose white, and glow out as they sail down: that is the pegasus's own."""
    p = {"burst": burst, "lifetime": [1.5, 2.8], "speed": 1, "spread": "sphere", "drag": 1.3, "gravity": -1.9,
         "size": {"keys": [[0, 0.17], [0.8, 0.17], [1, 0.10]]}, "alpha": {"keys": [[0, 0], [0.04, 1], [0.72, 0.95], [1, 0]]},
         "color": {"keys": [[0, "#f6f8ff"], [0.45, "#fff2d6"], [0.75, "#ffcf87"], [1, "#ff9440"]]}, "intensity": 1.1, "emissive": 1,
         "roll": [0, 360], "texture": "vfx/feather.png", "flipbook": {"columns": 4, "rows": 4, "fps": 11}, "sampler": "clamp",
         "shader": air(FEATHER, keeps, 0.5, 0.5, 0.3, 1.8, 0.7, 3.0)}
    p.update(more)
    return p


# The one strong beat: air thrown down under both wings, a ring that runs out below the body, a few feathers. It swells with the push of the wings, which
# is at its hardest .12 seconds after this begins (src/AirLooks.cs: Pressed).
E["wing-press"] = {"cullDistance": [70, 95], "particles": [
    mist((0.90, 3.10), 0.50, [0.45, 0.85], air(PRESS, 0.55, 1.8, 0.6, 5.5, 10.5, 0.5, 3.4), burst=2, rate=72, duration=0.27),
    mist((0.70, 2.50), 0.44, [0.42, 0.72], air(RING, 0.60, 0.8, 0.7, 7.0, 9.5, 0.9, 3.0), burst=12, delay=0.14, drag=3.2),
    {"rate": 55, "delay": 0.05, "duration": 0.20, "lifetime": [0.14, 0.26], "speed": 1, "spread": "sphere", "drag": 1.0, "align": "velocity", "stretch": 0.070,
     "size": 0.040, "alpha": {"keys": [[0, 0], [0.2, 0.60], [1, 0]]}, "color": "#eef3f9", "lit": True, "texture": "vfx/streak.png", "sampler": "clamp",
     "shader": air(PRESS, 0.70, 0, 0, 11, 17, 0.9, 3.5)},
    feathers(4, 0.35, delay=0.10)]}
# Out of the fast dive the wings open, and the air tears off their upper side for a moment.
E["dive-flash"] = {"cullDistance": [70, 95], "particles": [
    mist((0.80, 2.70), 0.66, [0.26, 0.52], air(SHEET, 0.86, 1.0, 0.8, 0.2, 1.6, 0.4, 3.4), burst=12, rate=130, duration=0.13, drag=0.7),
    feathers(2, 0.45)]}
# Every beat of the hover: a soft push, no more.
E["wing-breath"] = {"cullDistance": [40, 50], "particles": [
    mist((0.80, 2.60), 0.30, [0.50, 0.90], air(PRESS, 0.8, 1.2, 0.6, 2.6, 5.2, 0.8, 3.2), burst=9, drag=2.4)]}
# What rushes past, for who sits on it (shaders/rush.hlsl). It runs while the flight is fast enough; the shader lets as many through as the speed is worth,
# and keeps the middle of the picture clear.
LINES, SHREDS, VAPOUR, GUST = range(4)


def rush(what, near, far, ahead, alpha, wide, long, full=45):
    return {"file": "shaders/build/rush.spv", "constants": [what, near, far, ahead, alpha, wide, long, full]}


E["air-rush"] = {"cullDistance": [30, 40], "particles": [
    {"rate": 98, "lifetime": 1.5, "speed": 0, "size": 0.05, "alpha": 0, "color": "#ffffff", "lit": True, "align": "velocity", "texture": "vfx/line.png",
     "sampler": "clamp", "shader": rush(LINES, 2.6, 8.5, 26, 0.80, 0.034, 3.0)},
    {"rate": 14, "lifetime": 1.5, "speed": 0, "size": 1.0, "alpha": 0, "color": "#ffffff", "lit": True, "align": "velocity", "depthFade": 0.6,
     "texture": "vfx/mist.png", "flipbook": {"columns": 4, "rows": 4}, "sampler": "clamp", "shader": rush(SHREDS, 4.0, 10.0, 28, 0.32, 1.7, 5.5)}]}
# The first stroke of a boost: for half a second lines shoot past the rider, faster than the flight.
E["boost-gust"] = {"cullDistance": [30, 40], "particles": [
    {"rate": 112, "lifetime": [0.26, 0.42], "speed": 0, "size": 0.05, "alpha": 0, "color": "#ffffff", "lit": True, "align": "velocity", "texture": "vfx/line.png",
     "sampler": "clamp", "shader": rush(GUST, 2.4, 6.5, 20, 0.85, 0.042, 4.6)}]}
E["dive-vapour"] = {"cullDistance": [60, 80], "particles": [
    {"rate": 135, "lifetime": [0.18, 0.34], "speed": 0, "size": 1.0, "alpha": 0, "color": "#ffffff", "lit": True, "roll": [0, 360], "spin": [-60, 60], "depthFade": 0.3,
     "texture": "vfx/mist.png", "flipbook": {"columns": 4, "rows": 4}, "sampler": "clamp", "shader": rush(VAPOUR, 0.40, 1.60, 0, 0.32, 1.50, 0)},
    # The veil: wide, faint, long, at the edges of the picture.
    {"rate": 13, "lifetime": 1.1, "speed": 0, "size": 1.0, "alpha": 0, "color": "#ffffff", "lit": True, "align": "velocity", "depthFade": 0.6,
     "texture": "vfx/mist.png", "flipbook": {"columns": 4, "rows": 4}, "sampler": "clamp", "shader": rush(SHREDS, 3.4, 8.0, 24, 0.15, 3.0, 9.0)}]}

# ---- a pegasus close to the ground --------------------------------------------------------------------------------------------------
# The server begins these where the ground is, turned the way the flight goes, in that ground's colour (src/AirDust.cs): so they are white here.
WHITE = ["#ffffff", "#f1f1f1", "#e4e4e4"]


def aside(low, high):
    return air(ASIDE, 0, 0.9, 0.9, 0, 0, low, high)


def gust(p, color=WHITE):
    """Dust that wings raise: wider and softer than under a hoof, in torn wisps, and it stays longer before it thins out."""
    top = max(k[1] for k in p["alpha"]["keys"])
    return p | {"texture": "vfx/mist.png", "roll": [0, 360], "spin": [-36, 36], "depthFade": 0.5, "color": color,
                "alpha": {"keys": [[0, top * 0.4], [0.08, top], [0.42, top * 0.66], [0.75, top * 0.24], [1, 0]]}}


E["air-wash"] = {"cullDistance": [70, 95], "particles": [
    gust(dust(10, (0.80, 3.60), 0.90, [0.8, 1.6], [4.5, 11.0], 0, drag=2.3, shader=aside(5, 32))),
    gust(veil(2, (1.80, 4.80), 0.50, [1.2, 2.0]) | {"speed": [1.4, 3.4], "shader": aside(10, 40)}),
    clods(6, 0.050, [0.5, 0.9], [4.0, 8.5], color="#8d8d8d") | {"shader": aside(24, 64)}]}
# Over water: spray torn off to both sides, and a mist that hangs behind.
E["air-spray"] = {"cullDistance": [70, 95], "particles": [
    gust(dust(12, (0.45, 2.30), 0.40, [0.5, 1.0], [4.0, 9.5], 0, drag=2.3, shader=aside(10, 48)), MIST),
    {"burst": 36, "lifetime": [0.35, 0.80], "speed": [4.5, 10.5], "spread": "sphere", "gravity": -9.8, "drag": 0.6, "align": "velocity", "stretch": 0.018,
     "size": {"linear": [0.080, 0.036]}, "alpha": {"keys": [[0, 0.9], [0.7, 0.7], [1, 0]]}, "color": "#f2f7fc", "lit": True, "texture": "vfx/streak.png",
     "sampler": "clamp", "shader": aside(24, 66)}]}
# Wings that lift or catch it right above the ground: a ring that runs out on every side.
E["air-blast"] = {"cullDistance": [80, 110], "particles": [
    gust(dust(22, (1.00, 4.20), 0.92, [1.0, 1.9], [8.0, 13.0], 1.1, throw=(2, 14), drop=0.0, drag=2.4)),
    gust(dust(7, (0.80, 3.20), 0.80, [0.9, 1.6], [2.4, 5.2], 0.8, throw=(30, 74), drop=0.0)),
    gust(veil(3, (2.00, 5.20), 0.44, [1.6, 2.5], patch=1.6, drop=0.0)),
    clods(13, 0.055, [0.6, 1.0], [4.6, 8.6], throw=(14, 48), drop=0.0, color="#8d8d8d", patch=1.0)]}
# Into the ground (the look crash): earth and dust in a heavy ring, stones, and where there is grass, torn turf. The feathers come from each player's own screen.
E["air-crash"] = {"cullDistance": [90, 120], "particles": [
    gust(dust(22, (1.10, 5.00), 1.00, [1.1, 2.2], [9.0, 15.5], 1.2, throw=(3, 18), drop=0.0, drag=2.3)),
    gust(dust(9, (0.90, 4.00), 0.95, [1.0, 1.9], [3.4, 7.6], 0.9, throw=(36, 80), drop=0.0)),
    gust(veil(3, (2.40, 6.20), 0.46, [2.0, 3.1], patch=1.8, drop=0.0)),
    clods(16, 0.095, [0.8, 1.4], [5.0, 10.5], throw=(28, 70), drop=0.0, color="#6f6f6f", patch=1.0)]}
E["air-turf"] = {"cullDistance": [60, 80], "particles": [
    clods(14, 0.10, [0.8, 1.5], [4.0, 9.0], throw=(30, 72), drop=0.0, color="#6c8a3e", patch=0.9)]}
# Through the water's face: water thrown up all round, most of it drops, and a low ring that runs out. Little mist, and gone in half a second: the rider's camera flies through it.
E["air-splash"] = {"cullDistance": [80, 110], "particles": [
    gust(dust(6, (0.50, 2.00), 0.42, [0.35, 0.65], [4.0, 7.5], 0.8, throw=(44, 80), drop=0.0, drag=2.6, gravity=-3.0), MIST),
    gust(dust(9, (0.60, 2.40), 0.40, [0.5, 0.9], [5.5, 9.5], 1.1, throw=(3, 14), drop=0.0, drag=2.6), MIST),
    {"burst": 35, "lifetime": [0.5, 1.15], "speed": [4.5, 11.0], "spread": "sphere", "gravity": -9.8, "drag": 0.4, "align": "velocity", "stretch": 0.016,
     "size": {"linear": [0.120, 0.050]}, "alpha": {"keys": [[0, 0.95], [0.7, 0.75], [1, 0]]}, "color": "#f2f7fc", "lit": True, "texture": "vfx/streak.png",
     "sampler": "clamp", "shader": ground(42, 82, 0.0, 0.9)}]}
# What it brought up runs off its belly, its legs and its wings: around the middle of its body, which is where the mod puts it.
E["air-drips"] = {"cullDistance": [40, 55], "particles": [
    {"burst": 9, "lifetime": [0.4, 0.8], "speed": [0.1, 0.7], "spread": "sphere", "shape": {"box": [1.0, 0.9, 2.2]}, "gravity": -9.8,
     "drag": 0.3, "align": "velocity", "stretch": 0.020, "size": {"linear": [0.034, 0.020]}, "alpha": {"keys": [[0, 0], [0.1, 0.85], [0.8, 0.6], [1, 0]]},
     "color": "#eaf2f9", "lit": True, "texture": "vfx/streak.png", "sampler": "clamp"},
    {"burst": 4, "lifetime": [0.4, 0.8], "speed": [0.1, 0.7], "spread": "sphere", "shape": {"box": [6.0, 0.7, 0.9]}, "gravity": -9.8,
     "drag": 0.3, "align": "velocity", "stretch": 0.020, "size": {"linear": [0.030, 0.018]}, "alpha": {"keys": [[0, 0], [0.1, 0.80], [0.8, 0.5], [1, 0]]},
     "color": "#eaf2f9", "lit": True, "texture": "vfx/streak.png", "sampler": "clamp"}]}
E["feathers-loose"] = {"cullDistance": [60, 80], "particles": [feathers(7, 0.12, lifetime=[1.8, 3.2])]}


def most(p):
    """Particles of a block alive at once if each lives its longest. Kiln would keep room for sixteen times as many (a play may ask for "count" 16, ours never for more than 1)."""
    life = max(p["lifetime"]) if isinstance(p["lifetime"], list) else p["lifetime"]
    return int(p.get("burst", 0) + p.get("rate", 0) * min(life, p.get("duration", life)) + 2)


for effect in E.values():
    for part in effect["particles"]:
        part.setdefault("maxCount", most(part))

(ROOT / "blocks/vfx.json").write_text(json.dumps({"format": 1, "vfx": E}, indent=1) + "\n")
print(len(E), "effects")
