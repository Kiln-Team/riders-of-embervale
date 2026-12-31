# SPDX-License-Identifier: MIT
"""Paints the pictures of the gryphon's effects, vfx/gryphon/*.png, out of arithmetic. What plays them: blocks/gryphon.vfx.json (effect_blocks.py), shaders/gryphon.hlsl. The nest is a model: nest_model.py.

  python3 art/gryphon/effects.py [name ...]

feather  one of its own: ivory, a dark bar, a golden tip; 4 x 4 pictures of it turning about its quill
wind     a breath of wind: fine lines along one bow, drawn from below and gone from below, 4 x 4
line     one soft line, pointed at both ends
rake     what one foot leaves in the air: three cuts beside each other, bent
star     the flash where they strike
stone    a splinter of rock, 4 x 4 pictures of it tumbling
dust     a cloud of stone dust that opens and thins, 4 x 4
soft     a soft round spot"""
import sys
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "art/vfx"))
import make_textures as t  # noqa: E402

t.OUT = ROOT / "packs/heights" / "vfx/gryphon"


def step(a, b, v):
    return t.smooth((v - a) / (b - a))


def noise(x, y, seed, sx, sy=None, z=0.0, octaves=4):
    sy = sy or sx
    return t.fbm(np.stack([x * sx + 3.1, y * sy + 5.7, np.full_like(x, z)], -1), t.lattice(seed), octaves)


def edge(x, y, k=8):
    return np.clip((1 - np.maximum(np.abs(x), np.abs(y))) * k, 0, 1)


def feather():
    """Points up. Bowed like the edge of a wing, one vane narrower than the other, split here and there, with loose down at the quill."""
    n, frames = 128 * 4, []
    x, y = t.grid(n)
    splits = [(.34, .9, 1), (.55, .8, -1), (.71, 1., 1), (.83, .8, -1)]
    for k in range(16):
        turn = 2 * np.pi * (k + .5) / 16
        flat, side = np.cos(turn), np.sin(turn)
        s = np.clip((y + .92) / 1.84, 0, 1)                                                # 0 at the quill, 1 at the tip
        spine = .15 * np.sin(np.pi * s * .9) * flat - .13 * flat * s + .20 * (s - .5) ** 2 * side - .03 * side
        thin = .10 + .90 * abs(flat)
        d = (x - spine) / thin
        lead = np.sign(flat) * d > 0                                                           # the narrow vane is always the same one
        wide = np.where(lead, .13, .25) * step(.10, .36, s) * np.sqrt(np.clip(1 - step(.62, 1.0, s) ** 1.6, 0, 1))
        u = np.abs(d) / np.maximum(wide, 1e-4)
        b = s - .16 * np.abs(d) / .25                                                       # a barb leaves the quill low and ends higher
        cut = np.zeros_like(x)
        for at, deep, which in splits:
            cut = np.maximum(cut, np.exp(-((b - at) / .008) ** 2) * step(1 - deep * .75, 1, u) * ((np.sign(flat) * d * which) > 0))
        ragged = 1 + .10 * (noise(x * 0 + 1, b, 5, 1, 34) - .5) * 2
        vane = np.clip((ragged - u) * np.maximum(wide, 0) * thin * n / 3.0, 0, 1) * (wide > .004) * (1 - .9 * cut)
        r = noise(x, y, 9, 13, 13)
        down = np.exp(-((s - .20) / .070) ** 2) * np.exp(-(d / .085) ** 2) * (.45 + .75 * step(.35, .60, r))
        quill = np.clip(1.7 - np.abs(x - spine) * n / (5.5 - 3.5 * s), 0, 1) * (s > .004) * (s < .95)
        ivory, brown, gold = (np.array(c) for c in ((.80, .72, .58), (.17, .095, .04), (.98, .60, .11)))
        bar, tip = step(.50, .56, b + .02 * (r - .5)), step(.66, .70, b + .02 * (r - .5))
        c = (ivory * (1 - bar[..., None]) + brown * bar[..., None]) * (1 - tip[..., None]) + gold * tip[..., None]
        barbs = .90 + .10 * np.sin(150 * b)
        shade = (1.0 if flat > 0 else .72) * (1 - .20 * np.clip(d / .25, -1, 1) * np.sign(side)) * barbs * (1 - .15 * cut)
        c = c * shade[..., None]
        c = np.where((quill > .5)[..., None], np.array([.88, .80, .64]) * (.7 + .3 * abs(flat)), c)
        a = np.clip(np.maximum(np.maximum(vane, down), quill), 0, 1) * edge(x, y, 20)
        frames.append(t.half(t.half(np.dstack([c, a]))))
    t.save("feather", t.sheet(frames))


def wind():
    """Upright: the way it blows is up. Fine lines beside each other run along one bow: they are drawn from below, and go out from below."""
    n, frames = 128 * 3, []
    x, y = t.grid(n)
    lines = [(-.13, .55, .05, .75), (-.05, .85, .12, .95), (.0, 1., 0, 1.), (.07, .7, .18, .8), (.16, .45, .02, .6)]      # how far beside, how bright, how late, how long
    s = (y + 1) / 2
    bow = .46 * np.sin(np.pi * (1.35 * s - .30)) * (.35 + .65 * s) - .12
    for k in range(16):
        age = k / 15
        v = np.zeros_like(x)
        for off, bright, late, long in lines:
            head, foot = 1.25 * step(0, .75, age + .18 - late * .5) * (.55 + .45 * long), 1.10 * step(.25, 1.18, age + .05 * bright)
            way = bow + off * (.30 + .9 * np.sin(np.pi * np.clip(s, 0, 1)) ** 2) + .05 * np.sin(4 * s + 9 * off + 1.5 * age)
            body = np.clip((s - foot) / .38, 0, 1) * np.clip((head - s) / .16, 0, 1) * np.clip((1 - s) / .12, 0, 1) * np.clip(s / .06, 0, 1)
            w = (.010 + .020 * bright) * (.35 + .65 * np.sqrt(body))
            v = np.maximum(v, bright * body ** .8 * (np.exp(-((x - way) / w) ** 2) + .13 * np.exp(-np.abs(x - way) / .07)))
        v = np.clip(v, 0, 1) * edge(x, y, 8)
        c = np.dstack([np.ones_like(v), .93 + .07 * v, .80 + .20 * v, v])
        frames.append(c.reshape(128, 3, 128, 3, 4).mean((1, 3)))
    t.save("wind", t.sheet(frames))


def line():
    n, m = 32, 256
    x, y = np.meshgrid((np.arange(n) + .5) / n * 2 - 1, -((np.arange(m) + .5) / m * 2 - 1))
    long = np.clip(1 - np.abs(y), 0, 1)
    core, halo = np.exp(-(x / .16) ** 2), .30 * np.exp(-(np.abs(x) / .42) ** 1.5)
    v = np.clip((core + halo) * step(0, .75, long), 0, 1) * np.clip((1 - np.abs(x)) * 4, 0, 1)
    t.save("line", np.dstack([np.ones_like(v), .86 + .14 * core, .55 + .45 * core, v]))


def rake():
    """Three cuts from the upper left to the lower right, the middle one the longest, each a sharp edge outside and torn inside."""
    n = 256 * 2
    x, y = t.grid(n)
    a, b = (x + y) * .7071, (y - x) * .7071                                                # b runs along the cut
    torn = noise(a, b, 44, 9, 2.4)
    v, hot = np.zeros_like(x), np.zeros_like(x)
    for off, long, start in ((-.34, .74, .06), (0, .98, 0), (.33, .70, -.10)):
        s = (b - start) / long
        way = off + .18 * s ** 2 * (1 if off <= 0 else .8) + .04 * s
        wide = .085 * np.clip(1 - np.abs(s) ** 2.2, 0, 1)
        d = (a - way) / np.maximum(wide, 1e-3)
        cut = step(1.05, .75, d) * step(-1.5, -.1, d - 1.1 * (torn - .5)) * (np.abs(s) < 1)
        v = np.maximum(v, cut * (.55 + .45 * step(-.2, .7, d)))
        hot = np.maximum(hot, cut * step(.1, .9, d))
        v = np.maximum(v, .22 * np.exp(-np.abs(d) / 1.2) * np.clip(1 - np.abs(s) ** 2, 0, 1))
    v = v * edge(x, y, 8)
    t.save("rake", t.half(np.dstack([np.ones_like(v), .70 + .30 * hot, .24 + .72 * hot ** 1.5, v])))


def star():
    n = 128 * 2
    x, y = t.grid(n)
    r, a = np.hypot(x, y), np.arctan2(y, x)
    g = np.random.default_rng(6)
    v = np.exp(-(r / .24) ** 1.5) + .30 * np.exp(-(r / .52) ** 2)
    for _ in range(15):
        at, long, w = g.uniform(-np.pi, np.pi), g.uniform(.45, .98), g.uniform(.030, .075)
        d = np.angle(np.exp(1j * (a - at)))
        v = np.maximum(v, np.exp(-(d * r / (w * np.clip(1 - r / long, .02, 1))) ** 2) * step(long, long * .25, r) * (np.abs(d) < 1.2) * .95)
    v = np.clip(v, 0, 1) * edge(x, y, 8)
    t.save("star", t.half(np.dstack([np.ones_like(v), .72 + .28 * v, .30 + .66 * v ** 1.6, v])))


def stone():
    """A lump with flat, sharp breaks, lit from above, as it tumbles."""
    n, frames = 64 * 3, []
    g = np.random.default_rng(23)
    N = g.normal(size=(15, 3))
    N /= np.linalg.norm(N, axis=1, keepdims=True)
    far = g.uniform(.52, .74, 15)
    N, far = np.concatenate([N, np.eye(3), -np.eye(3)]), np.r_[far, [.78] * 6]                       # it keeps inside its picture
    x, y = t.grid(n)
    for k in range(16):
        turn, tip = 2 * np.pi * k / 16, .5
        R = np.array([[1, 0, 0], [0, np.cos(turn), -np.sin(turn)], [0, np.sin(turn), np.cos(turn)]]) @ np.array([[np.cos(tip), -np.sin(tip), 0], [np.sin(tip), np.cos(tip), 0], [0, 0, 1]])
        M = N @ R.T
        front, back, face = np.full(x.shape, 9.), np.full(x.shape, -9.), np.zeros(x.shape, int)
        for i, (m, d) in enumerate(zip(M, far)):                                              # what lies inside of all its flat breaks
            rest = d - m[0] * x - m[1] * y
            z = rest / (m[2] if abs(m[2]) > 1e-4 else 1e-4)
            if m[2] > 0:
                face = np.where(z < front, i, face)
                front = np.minimum(front, z)
            else:
                back = np.maximum(back, z)
        inside = np.clip((front - back) * 14, 0, 1)
        lit = .50 + .42 * M[face][..., 1] + .20 * M[face][..., 2] + .10 * M[face][..., 0]
        grain = noise(x + .37 * face, y + .21 * face, 51, 7)
        v = np.clip(lit * (.72 + .50 * grain) * .46, .02, 1)
        frames.append(np.dstack([v * 1.04, v, v * .92, inside]))
    from PIL import Image
    out = []
    for f in frames:                                                                           # colour weighted by what covers it, or the rim turns dark
        w = np.maximum(f[..., 3:], 1e-4)
        ch = [np.asarray(Image.fromarray((f[..., i] * (w[..., 0] if i < 3 else 1)).astype("f4")).resize((64, 64), Image.BOX)) for i in range(4)]
        out.append(np.dstack([ch[i] / np.maximum(ch[3], 1e-4) for i in range(3)] + [ch[3]]))
    t.save("stone", t.sheet(out))


def dust():
    t.save("dust", t.sheet(t.puff(seed=203)))


def soft():
    x, y = t.grid(64)
    r = np.hypot(x, y)
    t.save("soft", np.dstack([np.ones((64, 64, 3)), np.exp(-(r / .45) ** 2) * np.clip((1 - r) * 4, 0, 1)]))


ALL = {f.__name__: f for f in (feather, wind, line, rake, star, stone, dust, soft)}
if __name__ == "__main__":
    for name in sys.argv[1:] or ALL:
        ALL[name]()
