"""low.py: writes blocks/dragon-low.vfx.json, what a dragon who flies low drives off the ground and the water (shaders/skim.hlsl says what each number is; src/Dragon/Own/OwnWash.cs plays it).

    python3 art/dragon/fx/low.py

No picture of its own. White, grey and light: the code says the colour of the ground with each play."""
import json
from pathlib import Path

HOME = Path(__file__).resolve().parents[3]
SIDES, ROUND, LINE = range(3)
DUST, EARTH, GREEN, SPRAY = ["#ece6de", "#cfc5b8", "#b3a797"], ["#8d8378", "#6f665c", "#a0968a"], ["#e6f0a0", "#f2dc9c", "#c9d97c", "#fff2c4"], ["#f4f8fb", "#e3ebf2", "#fafcfe"]

# Metres of soft fade where spray stands in the water. They count along the look, and one looks over a lake flatly: less, and a puff is cut off as with a knife.
SOFT = 4.0


def keys(*rows):
    return {"keys": [list(r) for r in rows]}


def part(kind, burst, lives, moves, line, picture, size, alpha, color, near=2.0, grows=0, align=None, stretch=None, fades=0.8, spin=30, **other):
    """moves: outwards, upwards, share of her speed. line: how wide (or from), how high (or to)."""
    p = {"burst": burst, "maxCount": burst + 2, "lifetime": lives, "speed": 0, "size": size, "alpha": alpha, "color": color, "lit": True}
    if align:
        p["align"] = align
    if stretch:
        p["stretch"] = stretch
    if align != "velocity":
        p.update(roll=[0, 360], spin=[-spin, spin])
    if fades:
        p["depthFade"] = fades
    p["texture"] = f"vfx/{picture}.png"
    if picture in ("mist", "puff", "clod"):
        p["flipbook"] = {"columns": 4, "rows": 4}
    p.update({"sampler": "clamp", "shader": {"file": "shaders/build/skim.spv", "constants": [kind, *moves, *line, grows, near]}, **other})
    return p


def swells(a, b, c):
    return keys((0, a), (0.25, b), (1, c))


def comes(most, late=0.5, soon=0.12):
    """Its alpha. What is broad comes slowly: small and thick it would be a row of balls."""
    return keys((0, 0), (soon * 0.5, most * 0.22), (soon, most), (late, most * 0.55), (1, 0))


EFFECTS = {
    # two rolling walls of dust, low streaks that run out from under her, earth and stones, torn grass and leaves that sail on
    "dragon-air-wake": ([220, 280], [
        part(SIDES, 20, [1.0, 1.9], (9.0, 13.0, 0.26), (5.0, 1.8), "puff", swells(3.4, 6.6, 9.0), comes(1.0, 0.6, 0.28), DUST, drag=1.7, gravity=-0.6),
        part(SIDES, 5, [1.5, 2.6], (5.0, 2.5, 0.16), (9.0, 0.8), "mist", swells(3.2, 6.6, 9.5), comes(0.5), DUST, drag=1.3),
        part(SIDES, 12, [0.35, 0.6], (24, 0.8, 0.15), (-1, 0.3), "streak", 0.55, comes(0.24), DUST, align="velocity", stretch=0.10, fades=0.4, drag=1.4),
        part(SIDES, 12, [0.8, 1.5], (9, 13, 0.34), (4.0, 0.2), "clod", keys((0, 0.34), (0.85, 0.34), (1, 0)), 1.0, EARTH, near=1.0, fades=0, spin=420, drag=0.4, gravity=-9.8),
        part(SIDES, 22, [1.3, 2.6], (8, 11, 0.45), (8.0, 0.8), "clod", keys((0, 0.40), (0.85, 0.40), (1, 0)), 1.0, GREEN, near=0.6, grows=1, fades=0, spin=360, drag=1.5, gravity=-2.6)]),
    # the trough: a white wall on each side, drops that fly out of it, foam that stays on the water, and mist over all of it
    "dragon-air-trough": ([240, 300], [
        part(SIDES, 22, [0.8, 1.5], (6.5, 13.0, 0.32), (2.4, 0.8), "puff", swells(2.4, 4.6, 7.0), comes(0.9, 0.55, 0.2), SPRAY, drag=1.5, gravity=-7.0),
        part(SIDES, 40, [0.7, 1.4], (9, 16, 0.38), (3.0, 0.8), "streak", keys((0, 0.22), (1, 0.10)), keys((0, 0.9), (0.7, 0.65), (1, 0)), SPRAY, near=0.6, align="velocity", stretch=0.022, fades=0, drag=0.5, gravity=-9.8),
        part(SIDES, 10, [1.4, 2.4], (4.0, 3.5, 0.18), (6.0, 1.0), "mist", swells(3.0, 6.5, 11.0), comes(0.45), SPRAY, drag=1.2),
        part(SIDES, 12, [1.8, 2.5], (2.0, 0, 0), (4.0, 0), "foam", swells(2.6, 4.6, 7.0), comes(0.75, 0.4), SPRAY, near=0.6, align="ground", fades=0, drag=0.8)]),
    # a wing tip in the water: a thin fan straight up out of a white line
    "dragon-air-cut": ([200, 260], [
        part(LINE, 14, [0.5, 0.95], (3, 9, 0.34), (0.6, 0.3), "puff", swells(0.5, 1.4, 2.6), comes(0.75), SPRAY, near=1.0, drag=1.2, gravity=-8.0),
        part(LINE, 30, [0.6, 1.15], (5, 13, 0.42), (0.5, 0.3), "streak", keys((0, 0.12), (1, 0.05)), keys((0, 0.95), (0.7, 0.7), (1, 0)), SPRAY, near=0.6, align="velocity", stretch=0.022, fades=0, drag=0.4, gravity=-9.8),
        part(LINE, 5, [1.4, 1.8], (0.5, 0, 0), (0.6, 0), "foam", swells(0.9, 1.8, 2.8), comes(0.8, 0.4), SPRAY, near=0.6, align="ground", fades=0, drag=0.8)]),
    # a slow stroke: the ground under her blown bare, all round
    "dragon-air-bared": ([240, 300], [
        part(ROUND, 60, [1.4, 3.0], (30, 7.0, 0.45), (2.5, 11), "puff", swells(3.2, 7.5, 12.5), comes(1.0, 0.6, 0.18), DUST, drag=1.6, gravity=0.3),
        part(ROUND, 34, [0.4, 0.75], (32, 0.8, 0.3), (3, 9), "streak", 0.8, comes(0.24), DUST, align="velocity", stretch=0.10, fades=0.4, drag=1.5),
        part(ROUND, 26, [0.8, 1.5], (19, 8.5, 0.4), (3, 9), "clod", keys((0, 0.32), (0.85, 0.32), (1, 0)), 1.0, EARTH, near=1.0, fades=0, spin=420, drag=0.7, gravity=-9.8),
        part(ROUND, 44, [1.4, 2.8], (22, 9.0, 0.4), (3, 10), "clod", keys((0, 0.38), (0.85, 0.38), (1, 0)), 1.0, GREEN, near=0.6, grows=1, fades=0, spin=360, drag=1.4, gravity=-2.4)]),
    # the same over water: a ring of spray that runs outwards, and white water inside it
    "dragon-air-ringed": ([240, 300], [
        part(ROUND, 64, [1.0, 2.1], (26, 9.0, 0.4), (3, 11), "puff", swells(3.6, 6.4, 9.5), comes(0.8, 0.55, 0.30), SPRAY, fades=SOFT, drag=1.5, gravity=-5.0),
        part(ROUND, 22, [0.9, 1.9], (24, 3.0, 0.4), (4, 11), "mist", swells(5.0, 8.5, 12.0), comes(0.5, 0.5, 0.16), SPRAY, fades=SOFT, drag=1.4),
        part(ROUND, 60, [0.6, 1.2], (19, 9.0, 0.4), (5, 9), "streak", keys((0, 0.13), (1, 0.06)), keys((0, 0.9), (0.7, 0.65), (1, 0)), SPRAY, near=0.6, align="velocity", stretch=0.022, fades=0, drag=0.6, gravity=-9.8),
        part(ROUND, 16, [1.6, 2.6], (9, 0, 0.3), (1, 9), "foam", swells(1.8, 3.6, 5.6), comes(0.6, 0.4), SPRAY, near=0.6, align="ground", fades=0, drag=1.3)]),
}

if __name__ == "__main__":
    out = {"format": 1, "vfx": {name: {"cullDistance": cull, "particles": parts} for name, (cull, parts) in EFFECTS.items()}}
    (HOME / "blocks/dragon-low.vfx.json").write_text(json.dumps(out, indent=2) + "\n")
    for name, (_, parts) in EFFECTS.items():
        print(f"{name}: {sum(p['burst'] for p in parts)} pieces")
