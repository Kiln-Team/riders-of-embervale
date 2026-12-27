"""air.py: writes blocks/dragon-air.vfx.json, the air round a dragon in flight (shaders/gale.hlsl says what each number is).

    python3 art/dragon/fx/air.py

No picture of its own: mist, puff, streak and line are in the package for the pegasus and the dragon's fire already."""
import json
import math
from pathlib import Path

HOME = Path(__file__).resolve().parents[3]
STAND, CLING, STREAM, TIP, CONE, RING, PRESS, THROWN = range(8)


def part(what, alpha, wide, long=0.0, more=(0, 0, 0), rate=0.0, burst=0, seconds=0.0, lives=1.0, picture="mist", fades=0.8, **other):
    """A layer. `rate` a second for as long as it lasts, or `burst` at once and `rate` for `seconds`."""
    longest = max(lives) if isinstance(lives, (list, tuple)) else lives
    p = {"lifetime": lives, "speed": 0, "size": 1.0, "alpha": 0, "color": "#ffffff", "lit": True}
    if burst:
        p["burst"] = burst
    if rate:
        p["rate"] = rate
    if seconds:
        p["duration"] = seconds
    p.update({"align": "velocity"} if long else {"roll": [0, 360], "spin": [-25, 25]})
    if fades:
        p["depthFade"] = fades
    p["texture"] = f"vfx/{picture}.png"
    if picture in ("mist", "puff"):
        p["flipbook"] = {"columns": 4, "rows": 4}
    p.update({"sampler": "clamp", "shader": {"file": "shaders/build/gale.spv", "constants": [what, alpha, *wide, long, *more]}, **other})
    p["maxCount"] = burst + math.ceil(rate * (min(longest, seconds) if seconds else longest)) + 2
    return p


EFFECTS = {
    # what stands in her way: shreds of mist as long as she is, a few long lines, and grit
    "dragon-air-rush": ([45, 60], [
        part(STAND, 0.62, (3.6, 6.0), 21, (8, 24, 66), rate=38, lives=1.9),
        part(STAND, 0.80, (0.09, 0.09), 9.0, (6, 18, 52), rate=34, lives=1.7, picture="line", fades=0),
        part(STAND, 0.95, (0.07, 0.07), 1.1, (5, 15, 44), rate=70, lives=1.5, picture="streak", fades=0)]),
    # vapour off the upper side of her wings: what clings to them, and what streams off behind
    "dragon-air-pour": ([240, 300], [
        part(CLING, 0.95, (2.4, 5.6), 0, (11.0, 0, 0), rate=115, lives=[0.45, 0.75]),
        part(STREAM, 0.88, (2.2, 5.6), 11, (0.55, 2.0, 1.3), rate=100, lives=[0.9, 1.6])]),
    # thick lines off the tips, one layer for each wing
    "dragon-air-tips": ([240, 300], [
        *(part(TIP, 0.60, (1.3, 4.8), 0, (side, 1.0, 1.4), rate=75, lives=[1.6, 2.3]) for side in (-1, 1)),
        *(part(TIP, 0.80, (0.9, 1.9), 0, (side, 0.4, 2.0), rate=95, lives=[0.6, 0.9]) for side in (-1, 1))]),
    # the cone of a dive, from before her shoulders to behind her tail
    "dragon-air-cone": ([240, 300], [
        part(CONE, 0.80, (2.4, 5.6), 9, (4.6, -17.0, 7.0), rate=125, lives=[0.42, 0.62]),
        part(CONE, 0.50, (2.6, 6.0), 0, (4.2, -13.0, 6.4), rate=60, lives=[0.42, 0.62]),
        part(STREAM, 0.50, (1.2, 3.6), 10, (0.5, 2.2, 0.8), rate=30, lives=[0.7, 1.1])]),
    # her wings slam open: a ring that runs outwards across her way, a thinner one before it, and what is torn off her wings
    "dragon-air-opens": ([240, 300], [
        part(RING, 1.00, (3.6, 9.0), 0, (4, 24, 50), burst=50, lives=[1.4, 2.2]),
        part(RING, 0.55, (1.8, 5.0), 0, (6, 34, 40), burst=40, lives=[0.7, 1.0]),
        part(CLING, 1.00, (3.0, 6.4), 0, (9.0, 0, 0), burst=34, rate=70, seconds=0.4, lives=[0.45, 0.85]),
        part(STREAM, 0.90, (2.0, 6.0), 12, (0.45, 2.2, 1.6), rate=75, seconds=0.7, lives=[1.3, 2.2])]),
    # a stroke presses the air down under both wings
    "dragon-air-press": ([160, 200], [
        part(PRESS, 0.60, (2.6, 8.5), 0, (22, 0.5, 2.4), burst=22, rate=110, seconds=0.16, lives=[0.7, 1.15], picture="puff"),
        part(TIP, 0.60, (1.2, 4.0), 0, (-1, 1.6, 1.6), rate=80, seconds=0.3, lives=[0.6, 0.9]),
        part(TIP, 0.60, (1.2, 4.0), 0, (1, 1.6, 1.6), rate=80, seconds=0.3, lives=[0.6, 0.9])]),
    # the first stroke of a boost throws a wall of air back, past her rider
    "dragon-air-thrown": ([120, 160], [
        part(THROWN, 0.70, (3.4, 7.0), 9, (0.22, 9, 1.6), burst=40, lives=[0.6, 1.1]),
        part(THROWN, 0.75, (1.8, 4.0), 12, (0.1, 5, 1.5), burst=18, rate=80, seconds=0.25, lives=[0.6, 1.0]),
        part(THROWN, 0.80, (0.07, 0.07), 8, (0.0, 4, 1.0), burst=10, rate=90, seconds=0.25, lives=[0.35, 0.6], picture="line", fades=0)]),
}

if __name__ == "__main__":
    out = {"format": 1, "vfx": {name: {"cullDistance": cull, "particles": parts} for name, (cull, parts) in EFFECTS.items()}}
    text = json.dumps(out, indent=2)
    (HOME / "blocks/dragon-air.vfx.json").write_text(text + "\n")
    for name, (_, parts) in EFFECTS.items():
        print(f"{name}: at most {sum(p['maxCount'] for p in parts)}")
