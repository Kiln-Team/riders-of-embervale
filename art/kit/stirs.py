# SPDX-License-Identifier: MIT
"""What the animals' moves stir up on their clips, besides the dust under their feet (art/kit/game.py, dust). How each effect looks stands in blocks/animals.vfx.json and blocks/vfx.json.

A clip doesn't know what it is played on. So here stands only what is sure to be there: water where the clip is played in water only, sand and snow where the wild animal lives, dust as the hooves
have it. A landing out of a great leap comes from the code, in the ground's own colour (src/AirDust.cs).

STIRS[animal][clip, or what its name begins with; the longest wins] = rows of
  when     a moment of the clip's footfalls file ("landing", "snow", "blow", ...: each of them), seconds, or (first, every) for a loop
  effect   its name in the blocks
  slot     which joint it starts at (the body's slots)
  offset   metres to the right, up and ahead of that joint, in the joint's own axes; None: at the joint
  attach   True: it goes on with the joint for as long as it pours"""

STING, FORE, HIND = "Generic19", ("FootL", "FootR"), ("FootRL", "FootRR")
AT_THE_NEEDLE = [0, -.6, .5]                # the joint "sting" is the tail's last, .63 m over the ground when the needle is in it


def both(when, effect, feet):
    return [(when, effect, foot, None, False) for foot in feet]


def rolls(*pours):
    """A body that turns over: chest and loins by turns."""
    return [(at, effect, ("Chest", "Pelvis")[i % 2], None, True) for i, (at, effect) in enumerate(pours)]


SPLASH = ("blow", "air-splash", "Chest", [0, -.07, -.2], False)
EYES = [0, .16, .07]                        # the water's face over the joint "head" when only the eyes look out
STIRS = {
    "croc": {
        "low": [((1, 4), "water-rings", "Head", EYES, False)],
        "low_swim": [((.5, 2.6), "water-rings", "Head", EYES, False)],
        "roll": rolls((.45, "roll-dust")),
        "roll_miss": [],
        "roll_water": rolls((.45, "roll-spray"), (.95, "roll-spray"), (1.5, "roll-spray"), (2.0, "roll-spray"), (2.5, "roll-spray")) + [(3.4, "water-runs", "Chest", [0, .2, -.4], True)],
        "roll_water_slip": rolls((.45, "roll-spray"), (.95, "roll-spray")),
        "roll_water_miss": [],
        "buck_in": [SPLASH],
        "buck_left": rolls((.55, "roll-spray"), (1.05, "roll-spray")),
        "buck_right": rolls((.55, "roll-spray"), (1.05, "roll-spray")),
        "buck_won": [(1.1, "water-runs", "Chest", [0, .2, -.4], True)],
    },
    "fox": {                                # what it does to a thicket, and the trail its nose finds, are the code's
        "dig": [("dig", "dig-earth", "Chest", [0, -.77, 1.22], False)],
        "dig_find": [("tug", "dig-earth", "Chest", [0, -.85, 1.4], False), ("free", "dig-earth", "Chest", [0, -1.07, 1.4], False),
                     ("shake", "earth-shake", "Head", None, True)],
    },
    "turtle": {
        "shell_in": [("bodyfall", "fall-dust", "Chest", [0, -.26, -.44], False)],
    },
    "scorpion": {
        "sting_miss": [("blow", "sting-sand", STING, AT_THE_NEEDLE, False)],
        "sting_strike_miss": [("blow", "sting-sand", STING, AT_THE_NEEDLE, False)],
        "sting_free": [(.50, "sting-sand", STING, AT_THE_NEEDLE, False)],
        "get_up": [(.15, "sand-runs", "Chest", [0, .33, -.5], True), (1.0, "sand-runs", "Chest", [0, .33, -.5], True)],
    },
    "leopard": {
        "whirl": both("snow", "snow-puff", HIND),
        "throw": both("landing", "snow-puff", FORE),
        "startle": both("landing", "snow-puff", FORE) + [("snow", "snow-shake", "Pelvis", None, True)],
        "shake": [("snow", "snow-shake", "Pelvis", None, True)],
    },
}


def rows(key, clip):
    kin = [k for k in STIRS.get(key, {}) if clip == k or clip.startswith(k + "_")]
    return STIRS[key][max(kin, key=len)] if kin else []


def events(key, clip, c, id_of):
    """The effects of one clip, as assets/cook.json has them; `c` is what its footfalls' file says of it, `id_of` turns a name into the effect's id."""
    out = []
    for when, effect, slot, offset, attach in rows(key, clip):
        if isinstance(when, str):
            times = [m["at"] for m in c.get("moments", []) if m["kind"] == when]
            if not times:
                raise SystemExit(f"{key}, {clip}: no moment \"{when}\" for {effect} (art/kit/stirs.py)")
        elif isinstance(when, tuple):
            times = [when[0] + i * when[1] for i in range(int((c["seconds"] - when[0] - .01) // when[1]) + 1)]
        else:
            times = [when]
        out += [{"at": round(min(max(t, .005), c["seconds"] - .005), 4), "vfx": id_of(effect), "slot": slot, **({"offset": offset} if offset else {}), "attach": attach, "comment": effect} for t in times]
    return out
