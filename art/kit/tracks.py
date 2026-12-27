#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""The prints of a big cat for the effect of its tracks (blocks/leopard.vfx.json, shaders/tracks.hlsl): vfx/leopard-tracks.png, eight prints seen from above, the way they were walked up. Above four of a front paw, below
four of a hind paw; the first two of each row are left ones. Each cell is CELL metres wide and holds all of its print: the paw pressed in, the wall round it, what it has thrown up and dragged, and the frost that lies
round it. The frost is what one sees on rock and grass, and the dark of the paw is what one sees on snow: so one picture does for every ground.

  python3 art/kit/tracks.py"""
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
CELL, SIDE, FINER = 0.8, 512, 2          # metres, pixels of a cell, drawn so many times finer
N = SIDE * FINER
METRE = N / CELL


def softened(field, metres):
    """Blurred by so many metres."""
    sigma = metres * METRE
    wave = np.fft.fftfreq(2 * N)[:, None] ** 2 + np.fft.rfftfreq(2 * N)[None, :] ** 2
    whole = np.pad(field, ((0, N), (0, N)), mode="symmetric")
    return np.fft.irfft2(np.fft.rfft2(whole) * np.exp(-2 * (np.pi * sigma) ** 2 * wave), whole.shape)[:N, :N]


def noise(dice, size, octaves=4):
    """Smooth, about -1 to 1; `size`: metres of its largest lumps. Each finer layer is turned, or one would see the grid."""
    out, weight, total = np.zeros((N, N)), 1.0, 0.0
    at = (np.arange(N) + 0.5) / METRE - CELL / 2
    for _ in range(octaves):
        cells, turn = int(np.ceil(1.5 * CELL / size)) + 3, dice.uniform(0, 2 * np.pi)
        grid = dice.uniform(-1, 1, (cells, cells))
        u = (at[None, :] * np.cos(turn) - at[:, None] * np.sin(turn)) / size + cells / 2 - 0.5
        v = (at[None, :] * np.sin(turn) + at[:, None] * np.cos(turn)) / size + cells / 2 - 0.5
        i, j = np.floor(u).astype(int), np.floor(v).astype(int)
        s, t = u - i, v - j
        s, t = s * s * (3 - 2 * s), t * t * (3 - 2 * t)
        i, j = np.clip(i, 0, cells - 2), np.clip(j, 0, cells - 2)
        out += weight * 1.35 * ((grid[j, i] * (1 - s) + grid[j, i + 1] * s) * (1 - t) + (grid[j + 1, i] * (1 - s) + grid[j + 1, i + 1] * s) * t)
        total, weight, size = total + weight, weight * 0.55, size / 2.1
    return out / total


def oval(x, y, cx, cy, wide, long_, turn=0.0, power=2.2):
    """0 in the middle of an oval, 1 on its edge."""
    s, c = np.sin(np.radians(turn)), np.cos(np.radians(turn))
    u, v = (x - cx) * c - (y - cy) * s, (x - cx) * s + (y - cy) * c
    return (np.abs(u / (wide / 2)) ** power + np.abs(v / (long_ / 2)) ** power) ** (1 / power)


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


# `behind`, `ahead`: whether it dragged there. The hind foot lands just before the front one: between the two there is no room, and what the one stirs mustn't lie over the other (the game averages what lies over each other).
# Toes of a left front paw, from the inside (right) to the outside: across, along (metres), wide, long, turned. A cat's lie in a bow that leans, the second one farthest ahead; no claws.
FORE = dict(toes=((0.084, 0.044, 0.062, 0.078, 26), (0.034, 0.092, 0.064, 0.086, 8), (-0.032, 0.084, 0.064, 0.084, -10), (-0.086, 0.028, 0.060, 0.076, -30)),
            pad=(0.176, 0.118, -0.036), foot=(0.290, 0.286, 0.010), behind=1.0, ahead=0.0)
HIND = dict(toes=((0.070, 0.050, 0.054, 0.072, 20), (0.029, 0.096, 0.056, 0.080, 6), (-0.027, 0.090, 0.056, 0.078, -8), (-0.072, 0.038, 0.053, 0.070, -24)),
            pad=(0.146, 0.106, -0.034), foot=(0.250, 0.278, 0.012), behind=0.0, ahead=1.0)


def paw(kind, left, seed):
    """Heights, metres: under 0 is pressed in. And how much of the ground round it is stirred, 0 to 1."""
    dice = np.random.default_rng(seed)
    at = (np.arange(N) + 0.5) / METRE - CELL / 2
    x, y = np.meshgrid(at, -at)                                  # y: the way it was walked, up
    x = x if left else -x
    # Fur and loose ground: no edge is a clean one.
    x = x + 0.0075 * noise(dice, 0.055)
    y = y + 0.0075 * noise(dice, 0.055)
    wide, long_, up = kind["foot"]
    foot = oval(x, y, 0, up, wide * 1.04, long_ * 1.04, power=2.5) + 0.05 * noise(dice, 0.07)
    height = -0.026 * step(1.14, 0.66, foot)                     # the whole foot, with the fur between the toes
    for cx, cy, w, l, turn in kind["toes"]:
        toe = oval(x, y, cx + dice.normal(0, 0.0025), cy + dice.normal(0, 0.003), w, l, turn + dice.normal(0, 3))
        height = np.minimum(height, -0.022 - dice.uniform(0.016, 0.024) * step(1.25, 0.35, toe))
    w, l, up = kind["pad"]
    # The large pad: broad behind, with three lobes there, and two in front.
    pad = np.minimum.reduce([oval(x, y, 0, up + 0.010, w * 0.74, l * 0.86, power=2.4), oval(x, y, w * 0.30, up - 0.012, w * 0.44, l * 0.74, -14), oval(x, y, -w * 0.30, up - 0.012, w * 0.44, l * 0.74, 14), oval(x, y, 0, up - 0.018, w * 0.42, l * 0.72)])
    height = np.minimum(height, -0.022 - 0.021 * step(1.22, 0.45, pad))
    # What it pushed up: a broken wall, most of it behind and to the outside; crumbs beyond.
    way = np.arctan2(x, -y)
    more = 0.65 + 0.35 * np.cos(way - 0.6)
    lumps = np.clip(0.5 + 0.9 * noise(dice, 0.035), 0, 1.4)
    height += 0.015 * more * lumps * step(0.98, 1.12, foot) * step(1.62, 1.14, foot)
    crumbs = np.clip(noise(dice, 0.022, 3) - 0.22, 0, 1) * step(2.35, 1.15, foot)
    height += 0.022 * crumbs * step(1.04, 1.2, foot)
    # It comes in low and leaves low: a front foot drags before it lands, a hind foot as it is lifted. So one step hangs together with the next, and one sees a line where the single print is too small to see.
    across = np.abs(x - 0.014 * np.sin(11 * y + dice.uniform(0, 6))) / ((0.074 + 0.026 * noise(dice, 0.06)) * (1 - 0.62 * step(0.12, 0.40, np.abs(y))))
    way_ = kind["behind"] * step(-0.41, -0.22, y + 0.04 * noise(dice, 0.04)) * step(-0.08, -0.15, y) + kind["ahead"] * step(0.41, 0.22, y + 0.04 * noise(dice, 0.04)) * step(0.10, 0.16, y)
    drag = step(1.0, 0.35, across) * way_ * np.clip(0.80 + 0.35 * noise(dice, 0.05), 0, 1)
    height -= 0.014 * drag * step(0.95, 1.1, foot)
    height += 0.0016 * noise(dice, 0.02, 3)
    ragged = foot + 0.40 * noise(dice, 0.10) + 0.34 * noise(dice, 0.03)
    stirred = step(1.95, 1.05, ragged) * (kind["ahead"] + kind["behind"] * step(0.21, 0.12, y + 0.05 * noise(dice, 0.05))) * (kind["behind"] + kind["ahead"] * step(-0.21, -0.12, y + 0.05 * noise(dice, 0.05)))
    stirred = np.maximum(stirred, 0.8 * way_ * step(1.9, 0.9, across + 0.5 * noise(dice, 0.03)))
    edge = np.maximum(np.abs(at)[None, :], np.abs(at)[:, None])
    rim = step(0.395, 0.35, edge)
    return height, stirred * rim, foot, drag * rim, dice


FROST, SHADE, DEEP = np.array((208, 217, 229)) / 255, np.array((100, 111, 130)) / 255, np.array((34, 40, 54)) / 255


def cell(kind, left, seed):
    height, stirred, foot, drag, dice = paw(kind, left, seed)
    # How open each place is to the sky: what lies lower than what is round it is darker. Three widths, so walls, toes and the whole paw each count.
    hollow = sum(w * np.clip((softened(height, s) - height) / d, -0.6, 1.4) for s, d, w in ((0.006, 0.006, 0.30), (0.018, 0.013, 0.40), (0.05, 0.020, 0.30)))
    gy, gx = np.gradient(height, 1 / METRE)
    # The sun stands anywhere: only a little of a light from ahead, enough to read as pressed in and not as painted.
    slope = np.clip((gy * 0.8 + gx * 0.35) * 0.9, -0.5, 0.5)
    dark = np.clip(0.52 * hollow + 0.62 * slope + 0.56 * step(1.14, 0.60, foot) + 0.62 * drag * step(0.95, 1.1, foot) + 0.05 * noise(dice, 0.03), 0, 1)
    light = np.clip(-1.1 * hollow - 0.5 * slope, 0, 1)
    colour = FROST[None, None] * (1 - step(0.0, 0.45, dark)[..., None]) + SHADE[None, None] * step(0.0, 0.45, dark)[..., None]
    k = step(0.40, 1.0, dark)[..., None]
    colour = colour * (1 - k) + DEEP[None, None] * k
    colour = np.clip(colour + 0.24 * light[..., None], 0, 1)
    inside = step(1.10, 0.92, foot)
    # Frost stands in small tufts, thinner the farther out.
    tufts = noise(dice, 0.016, 2) + 0.6 * noise(dice, 0.06, 2)
    frost = stirred * np.clip(0.42 + 0.40 * stirred + 0.95 * tufts, 0.0, 1)
    seen = np.clip(np.maximum(np.maximum(0.40 * frost, 0.86 * drag), inside * (0.74 + 0.24 * step(0.1, 0.8, dark))), 0, 1)
    seen = np.maximum(seen, np.clip(0.9 * light * stirred, 0, 0.9))
    out = np.dstack([colour, seen])
    out[..., :3] *= seen[..., None]                               # smaller with its colours weighed by how much of them is seen
    small = out.reshape(SIDE, FINER, SIDE, FINER, 4).mean((1, 3))
    small[..., :3] = np.where(small[..., 3:] > 1e-3, small[..., :3] / np.maximum(small[..., 3:], 1e-3), FROST)
    return (np.clip(small, 0, 1) * 255 + 0.5).astype(np.uint8)


def sheet():
    with ProcessPoolExecutor(4) as several:
        cells = list(several.map(cell, [FORE] * 4 + [HIND] * 4, [True, True, False, False] * 2, [3, 10, 17, 24, 103, 110, 117, 124]))
    return Image.fromarray(np.vstack([np.hstack(cells[:4]), np.hstack(cells[4:])]), "RGBA")


if __name__ == "__main__":
    to = Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "vfx/leopard-tracks.png"
    sheet().save(to, optimize=True)
    print(f"wrote {to}, {to.stat().st_size >> 10} KiB")
