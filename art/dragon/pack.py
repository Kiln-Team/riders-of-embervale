# SPDX-License-Identifier: MIT
"""Packs the flat pieces of the net on their pictures, inside Blender on the Mac: pack.py -- <folder>   reads P, F, charts.npy, flat.npy (forge flat), cuts.json; writes uv.npy (2 sides, triangles, 3 corners, 2) and sheet.npy (which picture each triangle is on).
cuts.json: {"<piece>": {"density": 1.0, "sheet": 0, "share": left and right use one place}}"""
import json, sys, time
import bpy
import numpy as np
W = sys.argv[sys.argv.index('--') + 1]; P, F, fc = (np.load(f'{W}/{k}.npy') for k in ('P', 'F', 'charts')); cuts = json.load(open(f'{W}/cuts.json')); n, m = len(P), len(F); T0 = time.time(); uv = np.load(f'{W}/flat.npy').reshape(m, 3, 2)
area = np.linalg.norm(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), axis=1); turn = lambda U: (U[:, 1, 0] - U[:, 0, 0]) * (U[:, 2, 1] - U[:, 0, 1]) - (U[:, 1, 1] - U[:, 0, 1]) * (U[:, 2, 0] - U[:, 0, 0]); ua = np.abs(turn(uv))
for c in np.unique(fc): x = fc == c; s = np.sqrt(area[x].sum() / max(ua[x].sum(), 1e-12)) * cuts.get(str(c), {}).get('density', 1.); uv[x] = (uv[x] - uv[x].reshape(-1, 2).mean(0)) * s * .1 + (int(c) * 3.1, 0)
sheet = np.array([cuts.get(str(int(c)), {}).get('sheet', 1) for c in fc]); out = np.zeros((2, m, 3, 2), 'f4')
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
for s in np.unique(sheet):                                                               # what both sides don't share has a place of its own for each
    x = np.where(sheet == s)[0]; fl = len(x); own = ~np.array([cuts.get(str(int(k)), {}).get('share', False) for k in fc[x]]); y = x[own]; U = np.vstack([uv[x], uv[y] * (-1, 1) + (0, 40)]); me = bpy.data.meshes.new(f'pack{s}'); tri = np.vstack([F[x], F[y] + n]); K = np.r_[fc[x], fc[y] + 100]
    # Blender finds the pieces by their edges: give every corner of a flat piece its own point, joined only where the picture is
    key = np.c_[tri.ravel(), np.repeat(K, 3), np.round(U.reshape(-1, 2) * 2e5).astype(np.int64)]; _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); q = inv.reshape(-1, 3); X = U.reshape(-1, 2)[first]; me.from_pydata(np.c_[X * 10, 0 * X[:, 0]].tolist(), [], q.tolist()); ob = bpy.data.objects.new(f'pack{s}', me); bpy.context.scene.collection.objects.link(ob); lay = me.uv_layers.new(name='UVMap'); vi = np.empty(len(me.loops), int); me.loops.foreach_get('vertex_index', vi)
    if len(vi) != q.size or (vi != q.ravel()).any(): raise SystemExit('faces were lost or turned while packing')
    lay.data.foreach_set('uv', U.astype('f4').ravel())
    for z in bpy.context.selected_objects: z.select_set(False)
    bpy.context.view_layer.objects.active = ob; ob.select_set(True); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    try: bpy.ops.uv.select_all(action='SELECT')
    except Exception as e: print('no selecting', e)
    bpy.ops.uv.pack_islands(rotate=True, rotate_method='ANY', scale=True, margin_method='FRACTION', margin=.0016, shape_method='CONCAVE'); bpy.ops.object.mode_set(mode='OBJECT'); z = np.empty(q.size * 2, 'f4'); me.uv_layers[0].data.foreach_get('uv', z); z = z.reshape(-1, 3, 2)
    out[0, x] = out[1, x] = z[:fl]; out[1, y] = z[fl:]; used = np.abs(turn(z)).sum() / 2; ar = (area[x].sum() + area[y].sum()) / 2; print('SHEETFILL', s, 'used %.2f' % used, 'area %.1f m2' % ar, 'pixels per metre at 4096: %.0f' % (4096 * np.sqrt(used / ar)), 'turned over', int((turn(z) < 0).sum()), round(time.time() - T0, 1), 's')
np.save(f'{W}/uv.npy', out); np.save(f'{W}/sheet.npy', sheet.astype('i4'))
