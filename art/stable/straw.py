# SPDX-License-Identifier: MIT
"""blender -b --factory-startup -P straw.py -- <out folder>: the two pictures all straw is made of, drawn from real stalks seen from above. straw_* is a floor of it that repeats every METRES; straw_tufts_* are eight bunches with nothing between them (a cutout), four across and two down."""
import os
import sys
import bpy
import numpy as np

sys.path[:0] = [os.path.dirname(os.path.abspath(__file__)), os.environ.get('PYLIB', '')]
import paint
from make import half, mesh, note, save, say, spread, to_srgb
METRES, SIZE = 1.1, 1024


def stalks(at, way, long, wide, bend, seed, rise=0.):
    """Flat halved straws, a little bent, with a fold down the middle. at: their middles; way: degrees on the ground; one row of corners each 1/6 of the way."""
    r = np.random.default_rng(seed); n = len(at); t = np.linspace(-.5, .5, 7); a = np.radians(way); d, s = np.stack([np.cos(a), np.sin(a), 0 * a], 1), np.stack([-np.sin(a), np.cos(a), 0 * a], 1); up = np.array([0, 0, 1.])
    line = at[:, None] + d[:, None] * (t * long[:, None])[..., None] + s[:, None] * (bend[:, None] * (t ** 2 * 4 - .33) * long[:, None])[..., None] + up * (rise * (t + .5) * long[:, None] if np.ndim(rise) else 0. * t * long[:, None])[..., None]
    w = wide[:, None] * np.interp(t, [-.5, -.44, .40, .5], [.7, 1., .9, .35]); tilt = r.uniform(-.35, .35, n)[:, None, None]; V = np.stack([line - (s[:, None] + up * tilt) * w[..., None], line + up * wide[:, None, None] * .75, line + (s[:, None] + up * tilt) * w[..., None]], 2).reshape(-1, 3)
    q = np.array([[6 - 6 + k * 3 + j, k * 3 + j + 3, k * 3 + j + 4, k * 3 + j + 1] for k in range(6) for j in (0, 1)]); q = (q[None] + np.arange(n)[:, None, None] * 21).reshape(-1, 4); F = np.concatenate([q[:, [0, 1, 2]], q[:, [0, 2, 3]]]); own = np.repeat(np.arange(n), 21); g = np.stack([np.tile([-1., 0, 1.], n * 7) * np.repeat(wide, 21), 0. * own, (np.tile(np.repeat(t, 3), n) + r.uniform(0, 9, n)[own]) * long[own]], 1); return V, F, own, g


def heap(name, V, F, own, g, deep, seed):
    o = mesh(name, V, F, smooth=False); r = np.random.default_rng(seed); note(o, 'place', V); note(o, 'grain', g); note(o, 'way', np.tile([0, 0, 1.], (len(V), 1))); note(o, 'bent', np.stack([0 * own, deep, r.uniform(0, 1, own.max() + 1)[own]], 1)); o.data.materials.append(paint.of('straw').m); return o


def shoot(what, x, y, wide, high, px, py, samples):
    """Straight down on a piece of the ground."""
    sc = bpy.context.scene; cam = sc.camera; cam.location = (x, y, 5); cam.data.ortho_scale = max(wide, high); sc.render.resolution_x, sc.render.resolution_y = px, py; sc.cycles.samples = samples; path = f'/tmp/stable-{what}.exr'; sc.render.filepath = path; bpy.ops.render.render(write_still=True); i = bpy.data.images.load(path); i.colorspace_settings.name = 'Non-Color'; a = np.zeros(px * py * 4, np.float32); i.pixels.foreach_get(a); bpy.data.images.remove(i); os.remove(path); return a.reshape(py, px, 4)[::-1]


def passes(x, y, wide, high, px, py):
    """What the bake would say, but as pictures: colour, surface, where it looks, how open it is."""
    out = {}; m = paint.of('straw'); t = m.t
    for what in ('albedo', 'surface', 'way', 'open'):
        if what in ('albedo', 'surface'): m.tell(what)
        else:
            e = t.nodes.get('told'); [t.links.remove(l) for l in list(e.inputs[0].links)]
            if what == 'way': v = t.nodes.new('ShaderNodeVectorMath'); v.operation = 'MULTIPLY_ADD'; v.inputs[1].default_value = v.inputs[2].default_value = (.5, .5, .5); f = t.nodes.new('ShaderNodeVectorMath'); f.operation = 'MULTIPLY'; t.links.new(m.geo.outputs['Normal'], v.inputs[0]); t.links.new(v.outputs[0], e.inputs[0])
            else: q = t.nodes.new('ShaderNodeAmbientOcclusion'); q.inputs['Distance'].default_value = .035; q.samples = 3; t.links.new(q.outputs['AO'], e.inputs[0])
        out[what] = shoot(what, x, y, wide, high, px, py, 12 if what == 'open' else 32)
    return out


def pictures(out, name, p, cut=False):
    a = p['albedo'][..., :3] / np.maximum(p['albedo'][..., 3:], 1e-3); there = p['albedo'][..., 3]; q = lambda k: spread(np.dstack([p[k][..., :3] / np.maximum(p[k][..., 3:], 1e-3), p[k][..., 3]])); there2 = half(there[..., None])[..., 0]; a = q('albedo'); ao = np.clip(q('open')[..., :1], 0, 1) ** 1.2; a = a * (.30 + .70 * ao) * (1 - (1 - ao) * np.array([0, .12, .25])); n = q('way') * 2 - 1; n[..., 2] = np.maximum(n[..., 2], .25); s = q('surface'); s[..., 0] = ao[..., 0]
    a, s, n = half(a), half(s), half(n); n /= np.linalg.norm(n, axis=-1, keepdims=True); c = to_srgb(a); save(f'{out}/textures/{name}_albedo.png', np.dstack([c, np.clip((there2 - .5) * 1.6 + .5, 0, 1)]) if cut else c); save(f'{out}/textures/{name}_orm.png', s); save(f'{out}/textures/{name}_normal.png', np.stack([n[..., 0] * .5 + .5, n[..., 1] * .5 + .5, np.ones_like(n[..., 0])], -1)); say(name, f'{there.mean():.0%} covered')


def main():
    out = sys.argv[sys.argv.index('--') + 1]; os.makedirs(out + '/textures', exist_ok=True); bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.render.engine = 'CYCLES'; pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'METAL'; pr.get_devices()
    for d in pr.devices: d.use = d.type == 'METAL'
    sc.cycles.device = 'GPU'; sc.cycles.use_denoising = False; sc.render.film_transparent = True; sc.view_settings.view_transform = 'Raw'; sc.render.image_settings.file_format = 'OPEN_EXR'; sc.render.image_settings.color_mode = 'RGBA'; sc.render.filter_size = .8; c = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); c.data.type = 'ORTHO'; sc.collection.objects.link(c); sc.camera = c
    # The floor: 3,400 stalks in a square, and the same again all round it, so that it repeats.
    r = np.random.default_rng(12); n = 3400; z = np.sort(r.uniform(0, 1, n)); at = np.c_[r.uniform(0, METRES, (n, 2)), z * .05]; swirl = 40 * np.sin(at[:, 0] / METRES * 2 * np.pi) + 40 * np.cos(at[:, 1] / METRES * 2 * np.pi); way = swirl + r.normal(0, 42, n) + 20; V, F, own, g = stalks(at, way, r.uniform(.12, .34, n), r.uniform(.0030, .0062, n), r.normal(0, .06, n), 1)
    Vs, Fs, Os, Gs = [], [], [], []
    for i in (-1, 0, 1):
        for j in (-1, 0, 1): Fs.append(F + len(Vs) * len(V)); Vs.append(V + [i * METRES, j * METRES, 0]); Os.append(own); Gs.append(g)
    own = np.concatenate(Os); o = heap('floor', np.concatenate(Vs), np.concatenate(Fs), own, np.concatenate(Gs), (1 - z)[own] ** 1.5 * .9, 2); pictures(out, 'straw', passes(METRES / 2, METRES / 2, METRES, METRES, SIZE * 2, SIZE * 2)); bpy.data.objects.remove(o)
    # The bunches: each in a field of its own, half a metre wide and high, its foot at the bottom.
    Vs, Fs, Os, Gs, Ds, k, m = [], [], [], [], [], 0, 0
    for b in range(8):
        r = np.random.default_rng(50 + b); n = [46, 34, 58, 26, 40, 52, 30, 20][b]; lying = b >= 6; z = np.linspace(0, 1, n); at = np.c_[r.normal(0, .035 if not lying else .075, n), np.full(n, .19) + r.normal(0, .025, n) if not lying else .25 + r.normal(0, .05, n), z * .02]; way = 90 + r.normal(0, 25, n) if not lying else r.uniform(-32, 32, n); long = r.uniform(.24, .40, n) if not lying else r.uniform(.18, .36, n); V, F, own, g = stalks(at, way, long, r.uniform(.0034, .0066, n), r.normal(0, .09, n), b)
        V[:, :2] = np.clip(V[:, :2], [-.243, .006], [.243, .494]); V += [b % 4 * .5 + .25, b // 4 * .5, 0]; Vs.append(V); Fs.append(F + k); Os.append(own + m); Gs.append(g); Ds.append((1 - z)[own] * .55); k += len(V); m += n
    heap('bunches', np.concatenate(Vs), np.concatenate(Fs), np.concatenate(Os), np.concatenate(Gs), np.concatenate(Ds), 3); pictures(out, 'straw_tufts', passes(1., .5, 2., 1., SIZE * 2, SIZE), True)


if __name__ == '__main__': main()
