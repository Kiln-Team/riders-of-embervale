#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""rock.py: the burning rocks of the dragon's meteor: two shapes (models/rocks/rock_a, rock_b, each with two simpler ones), one set of pictures for both (models/textures/rocks), and vfx/rock.png, the flat
picture that stands in for them until a player's game has learned the models. Everything is worked out here, nothing is drawn by hand: python3 -I art/rocks/rock.py [pictures] [models] [flat], all three without a
word. The wiring is art/rocks/wire.py.

A rock is a ball whose skin lies at r(way): cut flat by planes, as stone breaks, and rough. Its pictures go round it as a map goes round the earth (u: way round, v: from its top to its foot).
Then art/tools/round_looks.py on models/rocks/*.glb and the two pictures that are no light: what ships is rounded, art/full keeps the rest. Only then the cook."""
import json
import math
import struct
import sys
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SIZE = 512
# seed, planes, how they are pressed (x, y, z), so many steps round and down for each model: about 420, 150 and 50 triangles
ROCKS = {'rock_a': (11, 13, (1.0, .86, .93)), 'rock_b': (29, 10, (1.0, .72, .84))}
STEPS = [(20, 11), (12, 7), (8, 4)]
unit = lambda v: v / np.linalg.norm(v, axis=-1, keepdims=True)


def ways(u, v):
    """Where on the ball a place of the map lies. glTF's axes."""
    lon, lat = u * 2 * math.pi, v * math.pi
    return np.stack([np.sin(lat) * np.cos(lon), np.cos(lat), np.sin(lat) * np.sin(lon)], -1)


def lattice(p, seed):
    """Smooth noise in space, -1 to 1."""
    i = np.floor(p).astype(np.int64); f = p - i; f = f * f * (3 - 2 * f); out = 0
    for c in range(8):
        o = np.array([c & 1, c >> 1 & 1, c >> 2 & 1]); q = i + o
        h = (q[..., 0] * 374761393 + q[..., 1] * 668265263 + q[..., 2] * 2147483647 + seed * 1274126177) & 0xffffffff
        h = ((h ^ (h >> 13)) * 1274126177) & 0xffffffff; h = (h ^ (h >> 16)) / 0xffffffff * 2 - 1
        w = np.where(o, f, 1 - f).prod(-1); out = out + h * w
    return out


def rough(p, seed, octaves): return sum(lattice(p * 2 ** k, seed + k) / 2 ** k for k in range(octaves)) / 1.8


def shape(d, seed, planes, press):
    """Metres from the middle, at size 1 about .5: the nearest of the planes, their edges a little worn."""
    rnd = np.random.default_rng(seed); n = unit(rnd.normal(size=(planes, 3))); h = rnd.uniform(.34, .52, planes)
    c = d @ n.T; far = np.where(c > .05, h / np.maximum(c, .05), 9)
    r = -np.log(np.exp(-70 * np.minimum(far, .58)).sum(-1)) / 70
    r = np.minimum(r, .58) + .022 * rough(d * 2.9, seed, 2)
    return (d * r[..., None]) * np.array(press)


def cracks(d):
    """How near a crack is (1: in it), and a number of the piece one is on: the seams between spots strewn over the ball, bent, so that no seam is straight."""
    q = d + .16 * np.stack([rough(d * 3.1, 70 + k, 3) for k in range(3)], -1); q = unit(q)
    rnd = np.random.default_rng(5); spots = unit(rnd.normal(size=(17, 3))); far = 1 - q @ spots.T
    order = np.argsort(far, -1)[..., :2]; a, b = (np.take_along_axis(far, order[..., k:k + 1], -1)[..., 0] for k in (0, 1))
    gap = np.sqrt(np.maximum(b, 0)) - np.sqrt(np.maximum(a, 0))
    broad = .030 + .030 * rough(d * 2.0, 90, 2)          # some seams are wide, some have nearly closed
    return np.clip(1 - gap / np.maximum(broad, .006), 0, 1), order[..., 0]


def pictures():
    u, v = np.meshgrid((np.arange(SIZE) + .5) / SIZE, (np.arange(SIZE) + .5) / SIZE); d = ways(u, v)
    seam, piece = cracks(d); grain, blotch = rough(d * 9, 40, 4), rough(d * 2.6, 50, 3)
    # Burnt black stone, a little brown where it broke, and ash grey on some pieces.
    tone = np.random.default_rng(3).uniform(.75, 1.25, 17)[piece]
    base = np.array([.062, .054, .049]) * (1 + .55 * grain + .5 * blotch)[..., None] * tone[..., None] + np.array([.045, .030, .020]) * np.clip(blotch, 0, 1)[..., None]
    base = base * (1 - .6 * seam[..., None])
    # In the seams it is still molten: nearly white in the middle of the widest, then orange, dark red at their edge.
    heat = np.clip(seam * (1.15 + .5 * rough(d * 5, 60, 2)), 0, 1); halo = np.clip(cracks_wide(d) * .35, 0, .35)
    q = np.maximum(heat, halo); red, green, blue = np.clip(q * 1.9, 0, 1), np.clip((q - .28) * 1.25, 0, 1) ** 1.3, np.clip((q - .75) * 2.2, 0, 1) ** 1.6 * .55
    glow = np.stack([red, green, blue], -1) * np.clip(q * 2.4, 0, 1)[..., None]
    # Its skin: the seams lie deep, the rest is pitted.
    high = -.030 * np.clip(seam * 1.6, 0, 1) + .010 * grain + .006 * rough(d * 22, 80, 2)
    across, down = np.gradient(high, axis=1) * SIZE / (2 * math.pi * .5 * np.maximum(np.sin(v * math.pi), .12)), np.gradient(high, axis=0) * SIZE / (math.pi * .5)
    normal = unit(np.stack([-across, down, np.ones_like(high)], -1))
    out = ROOT / 'models/textures/rocks'; out.mkdir(parents=True, exist_ok=True)
    srgb = lambda c: np.where(c <= .0031308, c * 12.92, 1.055 * np.clip(c, 1e-6, 1) ** (1 / 2.4) - .055)
    save = lambda name, a: Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(out / f'{name}.png', optimize=True)
    save('rock_albedo', srgb(base)); save('rock_glow', srgb(glow)); save('rock_normal', normal * .5 + .5)


def cracks_wide(d):
    q = unit(d + .16 * np.stack([rough(d * 3.1, 70 + k, 3) for k in range(3)], -1)); spots = unit(np.random.default_rng(5).normal(size=(17, 3)))
    far = np.sqrt(np.maximum(np.sort(1 - q @ spots.T, -1)[..., :2], 0)); return np.clip(1 - (far[..., 1] - far[..., 0]) / .16, 0, 1) ** 2


def mesh(name, level):
    seed, planes, press = ROCKS[name]; across, down = STEPS[level]
    u, v = np.meshgrid(np.arange(across + 1) / across, np.arange(down + 1) / down); uv = np.stack([u, v], -1).reshape(-1, 2).astype(np.float32)
    d = ways(uv[:, 0], uv[:, 1]); p = shape(d, seed, planes, press); e = 1e-3
    # The way out of its skin, from its neighbours on the real shape, so that a simple one is shaded like a fine one.
    a = unit(np.cross(d, np.where(np.abs(d[:, 1:2]) < .9, [[0, 1., 0]], [[1., 0, 0]]))); b = np.cross(d, a); big = .06
    ring = lambda w: shape(unit(d + big * w), seed, planes, press)
    n = unit(np.cross(ring(a) - ring(-a), ring(b) - ring(-b))); n = np.where((n * d).sum(-1, keepdims=True) < 0, -n, n)
    faces = []
    for i in range(down):
        for j in range(across):
            q = i * (across + 1) + j; r = q + across + 1
            if i: faces.append((q, q + 1, r))
            if i < down - 1: faces.append((q + 1, r + 1, r))
    f = np.array(faces); c = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]]); wrong = (c * p[f].mean(1)).sum(-1) < 0; f[wrong] = f[wrong][:, ::-1]
    return p.astype(np.float32), n.astype(np.float32), uv, f.astype(np.uint16)


def write(path, p, n, uv, f):
    parts, views, at = [], [], 0
    for a, target in ((p, 34962), (n, 34962), (uv, 34962), (f.reshape(-1), 34963)):
        b = a.tobytes(); b += b'\0' * (-len(b) % 4); views.append({'buffer': 0, 'byteOffset': at, 'byteLength': a.nbytes, 'target': target}); parts.append(b); at += len(b)
    j = {'asset': {'version': '2.0', 'generator': 'art/rocks/rock.py'}, 'scene': 0, 'scenes': [{'nodes': [0]}], 'nodes': [{'mesh': 0, 'name': path.stem}],
         'meshes': [{'primitives': [{'attributes': {'POSITION': 0, 'NORMAL': 1, 'TEXCOORD_0': 2}, 'indices': 3, 'material': 0}]}], 'materials': [{'name': 'rock', 'pbrMetallicRoughness': {'metallicFactor': 0, 'roughnessFactor': .95}}],
         'accessors': [{'bufferView': 0, 'componentType': 5126, 'count': len(p), 'type': 'VEC3', 'min': p.min(0).tolist(), 'max': p.max(0).tolist()}, {'bufferView': 1, 'componentType': 5126, 'count': len(n), 'type': 'VEC3'},
                       {'bufferView': 2, 'componentType': 5126, 'count': len(uv), 'type': 'VEC2'}, {'bufferView': 3, 'componentType': 5123, 'count': f.size, 'type': 'SCALAR'}], 'bufferViews': views, 'buffers': [{'byteLength': at}]}
    t = json.dumps(j, separators=(',', ':')).encode(); t += b' ' * (-len(t) % 4); b = b''.join(parts); path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(struct.pack('<III', 0x46546C67, 2, 28 + len(t) + len(b)) + struct.pack('<II', len(t), 0x4E4F534A) + t + struct.pack('<II', len(b), 0x004E4942) + b)


def flat(name='rock_a', size=256, turn=.6, k=2):
    """The rock as one sees it: each point of the picture looks along z until it meets the skin."""
    open_ = lambda n: np.asarray(Image.open(ROOT / f'models/textures/rocks/{n}.png').convert('RGB')) / 255.; plain = lambda a: np.where(a > .04045, ((a + .055) / 1.055) ** 2.4, a / 12.92)
    base, glow = plain(open_('rock_albedo')), plain(open_('rock_glow')); seed, planes, press = ROCKS[name]
    y, x = np.mgrid[0:size * k, 0:size * k]; x, y = ((x + .5) / size / k - .5) * 1.12, (.5 - (y + .5) / size / k) * 1.12; c, s = math.cos(turn), math.sin(turn)
    place = lambda z: np.stack([x * c + z * s, y, -x * s + z * c], -1)
    # How far out of the skin a place is, by its own way from the middle.
    def out(z): w = place(z); return np.linalg.norm(w, axis=-1) - np.linalg.norm(shape(unit(w + 1e-9), seed, planes, press), axis=-1)
    front, back = np.full(x.shape, .62), np.full(x.shape, np.nan)
    for z in np.linspace(.5, -.2, 15): back = np.where(np.isnan(back) & (out(np.full(x.shape, z)) < 0), z, back)
    there = ~np.isnan(back); back = np.where(there, back, 0.); front = back + .05 + .001
    for _ in range(9): m = (front + back) / 2; inside = out(m) < 0; front, back = np.where(inside, front, m), np.where(inside, m, back)
    d = unit(place(back)); u, v = (np.arctan2(d[..., 2], d[..., 0]) / 2 / math.pi) % 1, np.arccos(np.clip(d[..., 1], -1, 1)) / math.pi; i, j = np.minimum((v * SIZE).astype(int), SIZE - 1), np.minimum((u * SIZE).astype(int), SIZE - 1)
    gy, gx = np.gradient(np.where(there, back, 0)); n = unit(np.stack([-gx * size * k / 1.12, gy * size * k / 1.12, np.ones_like(gx)], -1)); lit = np.clip(n @ unit(np.array([-.4, .75, .55])), 0, 1)
    col = base[i, j] * (.8 + 3.0 * lit)[..., None] + glow[i, j] * 1.1; less = lambda q: q.reshape(size, k, size, k, -1).mean((1, 3))
    a = less(there.astype(float)[..., None]); col = np.clip(less(col * there[..., None]) / np.maximum(a, 1e-3), 0, 1)
    col = np.where(col <= .0031308, col * 12.92, 1.055 * np.maximum(col, 1e-6) ** (1 / 2.4) - .055); out_ = (np.dstack([col, a]) * 255 + .5).astype(np.uint8)
    out_[out_[..., 3] == 0] = (30, 24, 20, 0)          # empty and even: BC7 makes an odd one one step of 255 thick, and at night one sees the square
    Image.fromarray(out_).save(ROOT / 'vfx/rock.png', optimize=True)


if __name__ == '__main__':
    asked = sys.argv[1:] or ['pictures', 'models', 'flat']
    if 'pictures' in asked: pictures()
    if 'models' in asked:
        for name in ROCKS:
            for k in range(len(STEPS)):
                p, n, uv, f = mesh(name, k); path = ROOT / 'models/rocks' / f'{name}{"_lod" + str(k) if k else ""}.glb'; write(path, p, n, uv, f); print(path.name, len(p), 'corners', len(f), 'triangles', np.round(np.ptp(p, axis=0), 2), 'm')
    if 'flat' in asked: flat()
