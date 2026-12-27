# SPDX-License-Identifier: MIT
"""The tracks of the wild snow leopard: one stride from above, four prints, she walks up the picture.

  python3 art/leopard/tracks.py models/textures/leopard/tracks.png

The picture is 0.8 m wide and 1.6 m long, one stride: laid end to end the prints go on evenly. A cat of the mountains: wide round prints, four toes, no claws, the edges soft with fur; the fore paws are the bigger ones,
and the hind paw comes down ahead of the fore paw of its own side.

It is worked out from how deep the snow is pressed. The picture holds only what light does with that: a dark blue where it is in shadow and white where it catches the light, both see-through, so the prints take the
colour of the ground they lie on. The light comes from ahead and a little from her left."""
import math
import random
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageMath

WIDE, LONG, POINTS = .8, 1.6, 640                               # metres, metres, points a metre
FINE = 2                                                         # drawn so many times finer
# across from the middle line, + to her left; how far up; its size; degrees the toes point outwards
PRINTS = (("lf", .160, .215, 1.0, 6), ("lh", .125, .525, .90, 2), ("rf", -.160, 1.015, 1.0, 5), ("rh", -.130, 1.330, .90, 4))
# a fore paw of the left side, metres from its middle: (outwards, ahead, half as wide, half as long, turned, how deep). The toe beside the inner one is the longest, as in a hand
TOES = ((-.082, .020, .025, .036, 24, .85), (-.032, .080, .027, .040, 8, 1.0), (.030, .074, .027, .039, -8, 1.0), (.080, .010, .024, .035, -26, .8))
PAD = ((-.060, -.030), (-.036, -.004), (-.012, .008), (.012, .006), (.036, -.006), (.060, -.034), (.068, -.062), (.058, -.086), (.036, -.088), (.020, -.080), (0, -.090), (-.020, -.080), (-.036, -.088), (-.058, -.084), (-.068, -.058))
SHADE, LIGHT = (46, 58, 84), (246, 249, 253)


def soft(points, times=3):
    """Cuts the corners of an outline."""
    for _ in range(times):
        points = [p for a, b in zip(points, points[1:] + points[:1]) for p in (tuple(.75 * x + .25 * y for x, y in zip(a, b)), tuple(.25 * x + .75 * y for x, y in zip(a, b)))]
    return points


def toe(cx, cy, rx, ry, turned, n=40):
    """The outline of a toe: a drop, narrower in front."""
    c, s, out = math.cos(math.radians(turned)), math.sin(math.radians(turned)), []
    for a in (2 * math.pi * i / n for i in range(n)):
        x, y = rx * math.cos(a) * (1 - .22 * math.sin(a)), ry * math.sin(a)
        out.append((cx + c * x - s * y, cy + s * x + c * y))
    return out


def grain(size, cell, dice):
    """Uneven snow, in lumps of `cell` points."""
    w, h = size[0] // cell + 2, size[1] // cell + 2
    n = Image.new("L", (w, h))
    n.putdata([dice.randrange(256) for _ in range(w * h)])
    return n.resize(size, Image.BICUBIC)


def blur(im, metres):
    return im.filter(ImageFilter.GaussianBlur(metres * POINTS * FINE))


def count(what, **images):
    return ImageMath.lambda_eval(what, **images)


def draw():
    dice, k = random.Random(4), POINTS * FINE
    size = round(WIDE * k), round(LONG * k)
    foot, pads = Image.new("L", size, 0), Image.new("L", size, 0)
    f, p = ImageDraw.Draw(foot), ImageDraw.Draw(pads)
    for key, x, y, big, out in PRINTS:
        side, t, hind = 1 if key[0] == "l" else -1, math.radians(out), key[1] == "h"

        def place(points):
            q = [(px * big * (.94 if hind else 1.0), py * big * (1.06 if hind else 1.0)) for px, py in points]
            q = [(px * math.cos(t) + py * math.sin(t), -px * math.sin(t) + py * math.cos(t)) for px, py in q]                # the toes outwards
            return [((WIDE / 2 - (x + side * px)) * k, (LONG - (y + py)) * k) for px, py in q]                                # her left is on the left of the picture
        for cx, cy, rx, ry, a, deep in TOES:
            cx, cy = cx + dice.uniform(-.004, .004), cy + dice.uniform(-.005, .005)
            f.polygon(place(toe(cx, cy + .004, rx + .017, ry + .019, a)), fill=255)
            p.polygon(place(toe(cx, cy, rx, ry, a)), fill=int(255 * deep))
        f.polygon(place(soft([(q[0] * 1.32, q[1] * 1.22 + .004) for q in PAD])), fill=255)
        f.polygon(place(soft([(-.085, .02), (-.03, .085), (.03, .08), (.085, .01), (.07, -.06), (-.07, -.06)])), fill=255)
        p.polygon(place(soft(list(PAD))), fill=245)
        for _ in range(70):                                       # the fur between and round the toes combs the snow
            a = dice.uniform(0, 2 * math.pi)
            r, l = dice.uniform(.096, .112), dice.uniform(.012, .034)
            px, py = r * math.cos(a), -.004 + r * .98 * math.sin(a)
            f.line(place([(px, py), (px + l * math.cos(a) * .7, py + l * math.sin(a) * .7 - .004)]), fill=dice.randint(90, 220), width=round(dice.uniform(.0015, .0035) * k))
        # the toes push a little snow ahead of them as they leave
        for cx, cy, rx, ry, a, deep in TOES[1:3]:
            f.polygon(place([(cx - rx * .7, cy + ry), (cx + rx * .7, cy + ry), (cx + rx * .25, cy + ry + .040), (cx - rx * .25, cy + ry + .044)]), fill=150)
    coarse, fine = grain(size, 22, dice), grain(size, 5, dice)
    # edges that wander: the outline is moved by the lumps of the snow
    def ragged(mask, wide, much):
        return count(lambda q: q["convert"](q["min"](q["max"]((q["float"](q["m"]) + (q["float"](q["c"]) - 128) * much + (q["float"](q["n"]) - 128) * much * .5 - 88) * 255 / 80, 0), 255), "L"), m=blur(mask, wide), c=coarse, n=fine)
    foot, pads = ragged(foot, .0060, .42), ragged(pads, .0040, .30)
    # how deep: the paw's own bed with sloping walls, and in its floor the pits of toes and pad with round bottoms; a low wall of snow thrown up round it
    bed, floor, pit, bottom, wall = blur(foot, .0050), blur(foot, .0150), blur(pads, .0045), blur(pads, .0110), blur(foot, .0170)
    deep = count(lambda q: q["convert"](q["float"](q["a"]) * .30 + q["float"](q["b"]) * .22 + q["float"](q["c"]) * .18 + q["float"](q["d"]) * .30 + (q["float"](q["n"]) + q["float"](q["m"]) - 256) * .05, "L"), a=bed, b=floor, c=pit, d=bottom, n=fine, m=coarse)
    raised = count(lambda q: q["convert"](q["max"](q["float"](q["w"]) - q["float"](q["b"]) * 1.1, 0), "L"), w=wall, b=bed)
    high = count(lambda q: q["convert"](q["min"](q["max"](128 - q["float"](q["d"]) * .5 + q["float"](q["r"]) * .55, 0), 255), "L"), d=deep, r=raised)
    # the light comes over her left shoulder's side from ahead: the walls ahead lie in shadow, those behind catch it; and it is darker the deeper it is
    slope = Image.new("F", size, 0)
    for far, much in ((.0035, .55), (.0080, .45), (.0150, .30)):
        d = max(1, round(far * k))
        slope = count(lambda q: q["s"] + (q["float"](q["b"]) - q["float"](q["a"])) * much, s=slope, a=blur(ImageChops.offset(high, -round(d * .5), -d), far * .3), b=blur(ImageChops.offset(high, round(d * .5), d), far * .3))
    tone = count(lambda q: q["s"] * 1.55 + q["float"](q["d"]) * .34 - q["float"](q["r"]) * .30 - 4, s=slope, d=deep, r=raised)
    # nothing at the picture's edges and between the prints
    near = blur(foot, .020).point(lambda x: min(255, x * 4))
    dark = count(lambda q: q["convert"](q["min"](q["max"](q["t"] * 1.5, 0), 215) * q["float"](q["n"]) / 255, "L"), t=tone, n=near)
    lit = count(lambda q: q["convert"](q["min"](q["max"](q["t"] * -2.3, 0), 170) * q["float"](q["n"]) / 255, "L"), t=tone, n=near)
    pic = Image.composite(Image.new("RGB", size, SHADE), Image.new("RGB", size, LIGHT), count(lambda q: q["convert"](q["min"](q["max"](q["t"] * 40 + 128, 0), 255), "L"), t=tone))
    pic.putalpha(ImageChops.lighter(dark, lit))
    return pic.resize((size[0] // FINE, size[1] // FINE), Image.LANCZOS)


if __name__ == "__main__":
    draw().save(sys.argv[1], optimize=True)
