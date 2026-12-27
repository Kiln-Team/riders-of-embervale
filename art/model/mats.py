"""Preview materials in Blender, wired like the game's: albedo x tint, ORM, normal. mats.apply('bay', texture dir)"""
try:
    import bpy
except ImportError:                 # make_blocks.py only wants the table
    bpy = None

import importlib
import os

from liveries import LIVERIES
from looks import EYE, LOOKS, ROUGH


TWO_SIDED = ('WH_Steel', 'WH_Brass', 'WH_Leather', 'WH_Cloth', 'WH_Hair', 'WH_TuftF', 'WH_TuftR', 'WH_Feather', 'AR_Main', 'AR_Soft', 'AR_Fine')           # open shells: the far flanchard, the reins and the breast plate from below show their inside


def lin(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]; return [x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4 for x in c]


def table(key):
    """material -> (albedo, tint, orm or None, normal or None, roughness, extra). `key`: a livery, or 'wild:' and one of looks.py, or 'tack:' and a livery: the same horse tamed, brushed, in the metal and leather of its livery; or an armour and a coat: 't5/bay', 't4.crimson/grey'."""
    if '/' in key:
        worn, coat = key.split('/'); name, _, colour = worn.partition('.'); b = table('wild:' + coat); own = importlib.import_module('armours.' + name).COLOURS[colour]
        for m, s in own.items():
            b[m] = table(s)[m] if isinstance(s, str) else (s['albedo'], s.get('tint', '#ffffff'), s.get('orm'), s.get('normal'), s.get('roughness', .6), {'kind': s.get('kind', 'metal'), 'alpha': m in ('AR_Soft', 'WH_Feather'), **({'glow': s['glow'], 'strength': s.get('strength', 1.)} if s.get('glow') else {})})
        return b
    if key.startswith('tack:'):
        t = table('wild:' + key[5:]); L = table(key[5:]); return t | {'WH_Coat': (*t['WH_Coat'][:4], L['WH_Coat'][4], {}), **{m: L[m] for m in ('WH_Steel', 'WH_Brass', 'WH_Leather')}}
    if key.startswith('wild:'):
        L = LOOKS[key[5:]]; b = table('bay')
        return b | {'WH_Coat': (f"coat_{L['coat']}", L['tint'], None, 'coat_normal', ROUGH, {}), 'WH_Hoof': ('hoof_albedo', L['hoof'], None, 'hoof_normal', .72, {}), 'WH_Eye': ('eye_albedo', EYE, None, None, .06, {}), 'WH_Mouth': b['WH_Mouth'], **{m: ('hair_albedo', L[k] if L.get(k) else L['hair'], 'hair_orm', 'hair_normal', .5, {'alpha': True}) for m, k in (('WH_Hair', 'hair'), ('WH_TuftF', 'fore'), ('WH_TuftR', 'hind'))}}
    L = LIVERIES[key]
    return {'WH_Coat': (f'coat_{key}', '#ffffff', None, 'coat_normal', .56, {}), 'WH_Hoof': ('hoof_albedo', L['hoof'], None, 'hoof_normal', .62, {}), 'WH_Eye': ('eye_albedo', '#ffffff', None, None, .06, {}),
            'WH_Mouth': ('mouth_albedo', '#ffffff', None, None, .45, {}), 'WH_Hair': ('hair_albedo', L['hair'], 'hair_orm', 'hair_normal', .5, {'alpha': True}), 'WH_Steel': ('metal_albedo', L['steel'], 'metal_orm', 'metal_normal', .4, {}),
            'WH_Brass': ('metal_albedo', L['brass'], 'metal_orm', 'metal_normal', .4, {}), 'WH_Leather': ('leather_albedo', L['leather'], 'leather_orm', 'leather_normal', .6, {}), 'WH_Cloth': (f'cloth_{key}', '#ffffff', 'cloth_orm', 'cloth_normal', .9, {})}


def apply(key, d):
    def img(n, data):
        p = f'{d}/../../art/full/models/textures/{n}.png'; i = bpy.data.images.load(p if os.path.exists(p) else f'{d}/{n}.png', check_existing=True)      # in full quality where the one that ships is rounded
        if data:
            i.colorspace_settings.name = 'Non-Color'
        return i
    for m in list(bpy.data.materials):
        t = table(key).get(m.name.split('.')[0])
        if not t:
            continue
        m.use_backface_culling = m.name.split('.')[0] not in TWO_SIDED                       # as the game draws it: a hole is a hole here too
        alb, tint, orm, nrm, rough, x = t; m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); N = nt.nodes.new; Lk = nt.links.new
        o, b = N('ShaderNodeOutputMaterial'), N('ShaderNodeBsdfPrincipled'); Lk(b.outputs[0], o.inputs[0]); T = N('ShaderNodeTexImage'); T.image = img(alb, False); mx = N('ShaderNodeMix'); mx.data_type = 'RGBA'; mx.blend_type = 'MULTIPLY'; mx.inputs[0].default_value = 1
        c = [i for i in mx.inputs if i.type == 'RGBA']; Lk(T.outputs[0], c[0]); c[1].default_value = (*lin(tint), 1); Lk([q for q in mx.outputs if q.type == 'RGBA'][0], b.inputs['Base Color']); b.inputs['Roughness'].default_value = rough
        if orm:
            q = N('ShaderNodeTexImage'); q.image = img(orm, True); s = N('ShaderNodeSeparateColor'); Lk(q.outputs[0], s.inputs[0]); Lk(s.outputs[1], b.inputs['Roughness']); Lk(s.outputs[2], b.inputs['Metallic'])
        if nrm:
            q = N('ShaderNodeTexImage'); q.image = img(nrm, True); k = N('ShaderNodeNormalMap'); Lk(q.outputs[0], k.inputs[1]); Lk(k.outputs[0], b.inputs['Normal'])
        if x.get('glow'):
            q = N('ShaderNodeTexImage'); q.image = img(x['glow'], False); Lk(q.outputs[0], b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value = x['strength']
        if x.get('alpha'):
            Lk(T.outputs[1], b.inputs['Alpha']); m.surface_render_method = 'DITHERED'
