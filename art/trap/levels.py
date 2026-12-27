# SPDX-License-Identifier: MIT
"""blender -b --python levels.py -- <work folder> <out folder> shape <set> | bake <set> <kind> <size> <run> <of how many> | models <set>: the trap for the game, out of the sculpt (trap.npz, net-0..3.npz). First the shapes of a set (post, bait, core), then its pictures, each kind (albedo, orm, normal, glow) in a run of its own so that they can go side by side, then the files. A set's shapes are kept in low-<set>.blend.
Ropes are made again along their own lines and wear one picture that repeats (cords.py). All the rest is made of fewer triangles, laid out on one picture for each set, and what the sculpt and its paint (paint.py) look like is baked onto it.
Seven models come out, each with four levels: post_a, post_b (their origin: the middle of the foot), core_a, core_b (the middle of the core), bait (the foot of the stake), net (between the posts, on the ground), and with the set lies net_lies, the net on level ground (its middle; lying.py)."""
import math
import os
import sys
import time
import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import paint
W = sys.argv[sys.argv.index('--') + 1:]; WORK, OUT, DO, SET = W[:4]; KIND, SIZE, RUN, RUNS = (W[4], *[int(x) for x in W[5:8]]) if DO == 'bake' else ('', 0, 0, 1)
D = np.load(WORK + '/trap.npz'); PL = np.load(WORK + '/places.npz'); A = np.asarray; HALF = 6.375
NAMES, WHAT = [str(n) for n in D['names']], [str(w) for w in D['what']]; CORDS = ('rope', 'cord', 'strapcord', 'net', 'pale')
B = lambda V: np.stack([V[:, 0], -V[:, 2], V[:, 1]], 1)          # y up here, z up there
FOOT = A([HALF, 0, 0]); KNOT, STAKE = PL['knot'], A([0., 0., 15.])


# ---------------------------------------------------------------------------------------------------------------- meshes
def mesh(name, V, F, uv=None, mats=(), smooth=True):
    """V as the sculpt has it; uv: for each corner of each triangle."""
    me = bpy.data.meshes.new(name); V = B(A(V, float)); me.vertices.add(len(V)); me.vertices.foreach_set('co', V.astype(np.float32).ravel()); me.loops.add(len(F) * 3); me.loops.foreach_set('vertex_index', A(F, np.int32).ravel()); me.polygons.add(len(F)); me.polygons.foreach_set('loop_start', np.arange(0, len(F) * 3, 3, dtype=np.int32)); me.update(calc_edges=True)
    l = me.uv_layers.new(name='uv')
    if uv is not None: l.data.foreach_set('uv', A(uv, np.float32).ravel())
    me.polygons.foreach_set('use_smooth', np.full(len(F), smooth)); [me.materials.append(m) for m in mats]; me.validate(); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); return o


def part(i): F = D[f'{i}.F']; return D[f'{i}.V'].astype(float), F[:, ::-1] if NAMES[i].startswith('knot.rag') else F, D[f'{i}.uv']          # the rag is inside out in the sculpt
def room(V, F): q = V - V.mean(0); return float((q[F[:, 0]] * np.cross(q[F[:, 1]], q[F[:, 2]])).sum() / 6)          # under 0: inside out


def only(*objects):
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in objects]; bpy.context.view_layer.objects.active = objects[0]


def joined(objects, name):
    objects = [o for o in objects if o]
    if len(objects) > 1: only(*objects); bpy.ops.object.join()
    o = objects[0]; o.name = o.data.name = name; return o


def fewer(o, share, weld=1e-4):
    only(o); m = o.modifiers.new('w', 'WELD'); m.merge_threshold = weld; bpy.ops.object.modifier_apply(modifier='w')
    if share < 1: m = o.modifiers.new('d', 'DECIMATE'); m.ratio = share; m.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier='d')
    return o


def trunk(i, every, round_):
    """A trunk is a net of rings, and it stays one: each corner is the middle of those it stands for."""
    V, F, uv = part(i); s = int(np.argmax(uv[:, 0] > .9999)) + 1; n = (len(V) - 2) // s; G = V[:n * s].reshape(n, s, 3)[:, :-1]; s -= 1; ks = max(3, min(round_, s)); y = G[:, :, 1].mean(1); far = np.cumsum(np.where(y > 4.4, .5, 1.)); r = np.unique(np.searchsorted(far, np.linspace(far[0], far[-1], max(2, int(math.ceil(far[-1] / every)) + 1)) - 1e-6).clip(0, n - 1)); r[0], r[-1] = 0, n - 1; a = np.round(np.arange(ks) * s / ks).astype(int); hr, ha = max(0, every // 4), max(0, s // ks // 4)
    P = np.zeros((len(r), ks, 3))
    for d in range(-hr, hr + 1):
        for e in range(-ha, ha + 1): P += G[np.clip(r + d, 0, n - 1)][:, (a + e) % s]
    P /= (2 * hr + 1) * (2 * ha + 1); P[0], P[-1] = G[0][a], G[-1][a]; h = uv[:n * (s + 1)].reshape(n, s + 1, 2)[r, 0, 1]; T, U = [], []; at = lambda j, k: j * ks + k % ks; size = np.linalg.norm(np.diff(np.vstack([P[len(r) // 2], P[len(r) // 2][:1]]), axis=0), axis=1).sum(); cut = max(1, round((h[-1] - h[0]) / 2.7)); strip = lambda j: min(j * cut // (len(r) - 1), cut - 1); high = [P.reshape(len(r), ks, 3)[A([strip(j) for j in range(len(r) - 1)] + [cut - 1]) == q][:, :, 1].mean() > 4.6 for q in range(cut)]; lay = lambda a, b, j: ((a + strip(j) * (size + .2)) * (.62 if high[strip(j)] else 1.) + 20 * strip(j), b * (.62 if high[strip(j)] else 1.))          # a long one lies in pieces beside itself, and what is high up gets less room
    for j in range(len(r) - 1):
        for k in range(ks): q = [(j, k), (j, k + 1), (j + 1, k + 1), (j + 1, k)]; c = [at(*x) for x in q]; u = [lay(x[1] / ks * size, h[x[0]], j) for x in q]; T += [[c[0], c[1], c[2]], [c[0], c[2], c[3]]]; U += [[u[0], u[1], u[2]], [u[0], u[2], u[3]]]
    P = P.reshape(-1, 3); tops = []
    for end, m, sg in ((0, V[-2], 1), (len(r) - 1, V[-1], -1)):
        c = len(P); P = np.vstack([P, m]); b = np.arange(ks); R = size / 6.283
        for k in range(ks):
            x, y = at(end, k), at(end, k + 1); f = [y, x, c] if sg > 0 else [x, y, c]; g = lambda k: (math.cos(6.283 * k / ks) * R - 3 * R * (1 + (sg > 0)) - .5, math.sin(6.283 * k / ks) * R); T.append(f); z = (-3 * R * (1 + (sg > 0)) - .5, 0.); U.append([g(k + 1), g(k), z] if sg > 0 else [g(k), g(k + 1), z])
    T, U = A(T), A(U); return (P, T, U) if (room(P, T) > 0) == (room(V, F) > 0) else (P, T[:, ::-1], U[:, ::-1])


# ---------------------------------------------------------------------------------------------------------------- ropes
COLUMN = dict(net=0, pale=1, rope=2, cord=2, strapcord=3)
def column(uv, what): return np.stack([(COLUMN[what] + .012 + .976 * uv[..., 0]) / 4, uv[..., 1] / 4], -1)          # cords.py: four ropes side by side, each as long as four times round it


def fewer_points(P, far):
    """Leaves out what is nearer than this to the straight line."""
    keep = np.zeros(len(P), bool); keep[[0, -1]] = True; todo = [(0, len(P) - 1)]
    while todo:
        a, b = todo.pop()
        if b - a < 2: continue
        d = P[b] - P[a]; L = np.linalg.norm(d); q = P[a + 1:b] - P[a]; off = np.linalg.norm(q - np.outer(q @ d / max(L, 1e-9) ** 2, d), axis=1) if L > 1e-6 else np.linalg.norm(q, axis=1); i = int(off.argmax())
        if off[i] > far: keep[a + 1 + i] = True; todo += [(a, a + 1 + i), (a + 1 + i, b)]
    return P[keep]


def bent(P):
    """As shapes.frames, for a line whose places are not evenly far apart: at each bend the ring stands in the middle between both ways."""
    d = np.diff(P, axis=0); d /= np.maximum(np.linalg.norm(d, axis=1, keepdims=True), 1e-9); T = np.vstack([d[:1], d[:-1] + d[1:], d[-1:]]); T /= np.maximum(np.linalg.norm(T, axis=1, keepdims=True), 1e-9); U = np.zeros_like(P); a = np.eye(3)[np.abs(T[0]).argmin()]; U[0] = a - T[0] * (a @ T[0]); U[0] /= np.linalg.norm(U[0])
    for i in range(1, len(P)): u = U[i - 1] - T[i] * (U[i - 1] @ T[i]); n = np.linalg.norm(u); U[i] = u / n if n > 1e-6 else U[i - 1]
    return T, U, np.cross(T, U)


def ropes(name, start, level, side=0, look=None, far=None):
    import shapes
    shapes.frames, tube = bent, shapes.tube
    Vs, Fs, Us, k = [], [], [], 0; sides, far_ = ((5, .22), (4, .5), (3, 1.2), (3, 3.0))[level]; far = far or far_
    for i, (n, w) in enumerate(zip(D['line_names'], D['line_what'])):
        if not str(n).startswith(start): continue
        P, r = D[f'line{i}.P'].astype(float), float(D[f'line{i}.r'][0]); w = str(w)
        if str(n).startswith(('knot', 'pegs')) and side and (P[:, 0].mean() >= 0) != (side > 0): continue
        w = {'strapcord': 'strapcord'}.get(paint.kind(str(n), w), w)
        if level and r < (.015, .015, .03, .05)[level] or level > 1 and len(P) < 4: continue
        thin = r < .02; P = fewer_points(P, far * r); V, F, uv = tube(P, r * (1.05, 1.12, 1.25, 1.35)[level], max(3, sides - thin), level < 2); Vs.append(V); Us.append(column(uv, w)[F]); Fs.append(F + k); k += len(V)
    return mesh(name, np.concatenate(Vs), np.concatenate(Fs), np.concatenate(Us), [look]) if Vs else None


# ---------------------------------------------------------------------------------------------------------------- what is baked
def big(i): V = D[f'{i}.V']; return float(np.linalg.norm(V.max(0) - V.min(0)))
def pick(*starts, but=()): return [i for i, n in enumerate(NAMES) if n.startswith(starts) and not n.startswith(but or ('?',)) and WHAT[i] not in CORDS]


def low(i, share, floor=40):
    """One part with fewer triangles. What lies in the ground nobody sees; rivets are only painted on."""
    V, F, uv = part(i)
    if big(i) < .075: return None
    F = F[(V[F][:, :, 1] > (-.45 if NAMES[i].endswith(('.shoe', '.foot')) else -.10)).any(1)]          # on a slope one sees what stands in the ground
    if not len(F): return None
    o = mesh("low", V, F); return fewer(o, 1 if len(F) <= 110 else max(share, floor / len(F)))


def wood(i, every, round_):
    P, T, U = trunk(i, every, round_); k = (P[T][:, :, 1] > (-.95 if NAMES[i].startswith('pegs') or '.brace' in NAMES[i] else -.12)).any(1); return mesh('low', P, T[k], U[k])


def same(a, b):
    """The parts of the second post that are the first one's, seen in a mirror."""
    out, own = [], []
    for i, j in zip(a, b):
        V, Q = D[f'{i}.V'], D[f'{j}.V']; (out if V.shape == Q.shape and np.abs(V * [-1, 1, 1] - Q).max() < .004 else own).append((i, j))
    return out, own


def groups(set_):
    """name of a piece -> (its low model, the parts of the sculpt that are baked onto it)"""
    G = {}
    def g(name, lows, highs): lows = [o for o in lows if o]; G[name] = (joined(lows, name), highs)
    if set_ == 'post':
        for s in 'ab':
            p = f'post_{s}'; t = [i for i, n in enumerate(NAMES) if n == p]; g(f'trunk_{s}', [wood(t[0], 7, 32)] + [flat(o) for o in (low(i, .12) for i in t[1:]) if o], t)
        a, b = [pick('post_a.' + k) for k in ('shoe', 'head', 'bands', 'brace', 'stones')], [pick('post_b.' + k) for k in ('shoe', 'head', 'bands', 'brace', 'stones')]; share = dict(shoe=.24, head=.11, bands=.11, brace=.25, stones=.05)
        for k, x, y in zip(share, a, b):
            both, own = same(x, y) if len(x) == len(y) else ([], list(zip(x, y))); mine = {i for i, _ in both} if k in ('shoe', 'head') else set(x)          # what is alike is baked once
            f = lambda i: wood(i, 24, 7) if WHAT[i] == 'wood' and big(i) > .3 else low(i, share[k])
            print(k, 'alike', len(both), 'own', len(own), flush=True)
            if k in ('shoe', 'head'):
                g(f'{k}_ab', [f(i) for i, _ in both], [i for i, _ in both])
                if own: g(f'{k}_a', [f(i) for i, _ in own], [i for i, _ in own]); g(f'{k}_b', [f(j) for _, j in own], [j for _, j in own])
            elif k == 'bands': g('bands_a', [f(i) for i in x], x); g('bands_b', [f(i) for i in y], y)
            else: g(f'{k}_ab', [f(i) for i in x], x)
        q = pick('pegs'); right = [i for i in q if D[f'{i}.V'][:, 0].mean() > -.5 and WHAT[i] in ('wood', 'steel')]; g('pegs_ab', [wood(i, 24, 7) if WHAT[i] == 'wood' and len(D[f'{i}.V']) > 1500 else low(i, .12) for i in right], right)
    if set_ == 'bait':
        t = [i for i in pick('bait.stake', 'bait.cross')]; g('stake', [wood(i, 8, 16) if len(D[f'{i}.V']) > 3000 else flat(low(i, .15)) for i in t], t)
        t = pick('bait.foot'); g('foot', [low(i, .42) for i in t], t); t = pick('bait.bands'); g('irons', [low(i, .26) for i in t], t)
        t = [i for i in pick('bait.flask') if WHAT[i] != 'glass']; g('cage', [low(i, .24) for i in t], t)
        t = [i for i in pick('bait.head') if WHAT[i] == 'dragon' or WHAT[i] == 'flesh']; g('head', [low(i, .17) for i in t], t); t = [i for i in pick('bait.head') if WHAT[i] == 'horn']; g('horns', [low(i, .10) for i in t], t)
        side = lambda i: D[f'{i}.V'][:, 0].mean() > 0
        t = [i for i in pick('knot.cage', 'knot.upper', 'knot.lower') if side(i)]; g('claws', [low(i, .24) for i in t], t); t = [i for i in pick('knot.rag') if side(i)]; g('rag', [low(i, .16) for i in t], t)
        t = [i for i in pick('net.weights') if WHAT[i] == 'steel'][:1]; g('bar', [low(t[0], .045)], t); t = [i for i in pick('net.hem') if WHAT[i] == 'steel'][:1]; g('toggle', [low(t[0], .5)], t)
    if set_ == 'core':
        t = [i for i in pick('knot.core') if D[f'{i}.V'][:, 0].mean() > 0]; g('ball', [low(i, .05 if len(D[f'{i}.F']) > 9000 else .30) for i in t], t); t = [i for i in pick('bait.flask') if WHAT[i] == 'glass']; g('glass', [low(i, .7) for i in t], t)
    return G


def flat(o):
    """Lays a piece out by itself; what lies there as a ring or a bow is cut, for in its middle nothing else would find room."""
    only(o); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=.001, area_weight=.4); bpy.ops.object.mode_set(mode='OBJECT'); l = o.data.uv_layers[0].data
    ix = np.zeros(len(l), np.int32); o.data.loops.foreach_get('vertex_index', ix); ix = ix.reshape(-1, 3); uv = np.zeros(len(l) * 2, np.float32); l.foreach_get('uv', uv); uv = uv.reshape(-1, 3, 2)
    for turn in range(3):
        up = list(range(len(uv))); first = {}
        def top(a):
            while up[a] != a: up[a] = up[up[a]]; a = up[a]
            return a
        q = np.round(uv * 1e5).astype(int)
        for f in range(len(uv)):
            c = [(int(ix[f, k]), int(q[f, k, 0]), int(q[f, k, 1])) for k in range(3)]
            for a, b in ((0, 1), (1, 2), (2, 0)): e = (min(c[a], c[b]), max(c[a], c[b])); up[top(f)] = top(first.setdefault(e, f))
        lab = np.array([top(f) for f in range(len(uv))]); e, g = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]; area = np.abs(e[:, 0] * g[:, 1] - e[:, 1] * g[:, 0]) / 2; cut = 0
        for i in np.unique(lab):
            w = np.flatnonzero(lab == i); lo, hi = uv[w].min((0, 1)), uv[w].max((0, 1)); size = hi - lo
            if len(w) < 8 or area[w].sum() > .34 * size.prod(): continue
            m = uv[w].mean(1) > (lo + hi) / 2; long = size.max() > 2.5 * size.min(); part_ = m[:, int(size.argmax())] * 1 if long else m[:, 0] * 2 + m[:, 1]; uv[w, :, 0] += (part_ * 3. + 5 * (turn + 1) + 40 * (cut + 1))[:, None]; cut += 1
        if not cut: break
        uv[..., 0] -= uv[..., 0].min()
    l.foreach_set('uv', uv.astype(np.float32).ravel()); return o


def lay_out(G, margin=.0009):
    """All pieces of a set on one picture. Trunks keep their one seam."""
    for o, _ in G.values():
        o.data.uv_layers[0].name = 'uv'; trunky = o.name.startswith(('trunk', 'stake'))
        if trunky: continue
        flat(o)
    for o, _ in G.values():          # as many places on the picture for a square metre everywhere, more for the bait's head
        me = o.data; uv = np.zeros(len(me.loops) * 2, np.float32); me.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 3, 2); co = np.zeros(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', co); ix = np.zeros(len(me.loops), np.int32); me.loops.foreach_get('vertex_index', ix); P = co.reshape(-1, 3)[ix].reshape(-1, 3, 3)
        a3 = np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1).sum(); e, f = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]; a2 = np.abs(e[:, 0] * f[:, 1] - e[:, 1] * f[:, 0]).sum(); k = math.sqrt(a3 / a2) * dict(head=1.5, horns=1.25, cage=1.3, pegs_ab=.7, stones_ab=.5, brace_ab=.7, bar=.8, trunk_a=1.45, trunk_b=1.45, head_ab=.55, head_a=.55, head_b=.55, bands_a=.8, bands_b=.8).get(o.name, 1.); me.uv_layers[0].data.foreach_set('uv', (uv * k).ravel())
    only(*[o for o, _ in G.values()]); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.pack_islands(rotate=True, rotate_method='CARDINAL', scale=True, margin_method='FRACTION', margin=margin, shape_method='CONCAVE'); bpy.ops.uv.seams_from_islands(mark_seams=True, mark_sharp=True); bpy.ops.object.mode_set(mode='OBJECT')


def tris(o): return len(o.data.polygons)


def full(G):
    s = 0.
    for o, _ in G.values(): uv = np.zeros(len(o.data.loops) * 2, np.float32); o.data.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 3, 2); e, f = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]; s += np.abs(e[:, 0] * f[:, 1] - e[:, 1] * f[:, 0]).sum() / 2
    return s


# ---------------------------------------------------------------------------------------------------------------- the bake
def told(m, what):
    """The material says one thing about itself as light, so that it can be written down."""
    t = m.node_tree; b = next(n for n in t.nodes if n.type == 'BSDF_PRINCIPLED'); out = next(n for n in t.nodes if n.type == 'OUTPUT_MATERIAL'); e = t.nodes.get('told') or t.nodes.new('ShaderNodeEmission'); e.name = 'told'
    def give(i, to):
        i = b.inputs[i]; v = i.default_value
        if i.is_linked: t.links.new(i.links[0].from_socket, to)
        else: to.default_value = tuple(v) if hasattr(v, '__len__') and to.type == 'RGBA' else (v[0] if hasattr(v, '__len__') else v)
    for l in list(e.inputs[0].links) + list(e.inputs[1].links): t.links.remove(l)
    e.inputs[1].default_value = 1.
    if what == 'normal': t.links.new(b.outputs[0], out.inputs[0]); return
    if what == 'albedo': give('Base Color', e.inputs[0])
    if what == 'glow': give('Emission Color', e.inputs[0]); give('Emission Strength', e.inputs[1])
    if what == 'orm':
        c = t.nodes.get('orm') or t.nodes.new('ShaderNodeCombineColor'); c.name = 'orm'; ao = t.nodes.get('open') or t.nodes.new('ShaderNodeAmbientOcclusion'); ao.name = 'open'; ao.samples = 12; ao.inputs['Distance'].default_value = .45; t.links.new(ao.outputs['AO'], c.inputs[0]); give('Roughness', c.inputs[1]); give('Metallic', c.inputs[2]); t.links.new(c.outputs[0], e.inputs[0])
    t.links.new(e.outputs[0], out.inputs[0])


def pointed(o):
    """As Cycles tells it for a picture: how the edges at a corner lean against its normal, once smoothed."""
    me = o.data; co = np.zeros(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3); no = np.zeros_like(co).ravel(); me.vertices.foreach_get('normal', no); no = no.reshape(-1, 3); e = np.zeros(len(me.edges) * 2, np.int32); me.edges.foreach_get('vertices', e); e = e.reshape(-1, 2)
    d = co[e[:, 1]] - co[e[:, 0]]; d /= np.maximum(np.linalg.norm(d, axis=1, keepdims=True), 1e-9); add = lambda at, what: np.stack([np.bincount(at, what[:, k], len(co)) for k in range(what.shape[1])], 1); n = np.bincount(e.ravel(), minlength=len(co)); s = add(e[:, 0], d) - add(e[:, 1], d); raw = np.where(n > 0, np.arccos(np.clip((no * s).sum(1) / np.maximum(n, 1), -1, 1)) / np.pi, 0)
    out = (raw + np.bincount(e[:, 0], raw[e[:, 1]], len(co)) + np.bincount(e[:, 1], raw[e[:, 0]], len(co))) / (n + 1); a = me.attributes.new('point', 'FLOAT', 'POINT'); a.data.foreach_set('value', out.astype(np.float32)); return o


SAMPLES = dict(albedo=36, orm=24, normal=16, glow=16)
NEAR = dict(post=('post', 'knot', 'pegs', 'ropes'), bait=('bait', 'knot', 'post_a'), core=('bait.flask', 'bait.cords', 'knot'))          # what is there for its shadow while a set is baked


def bake(set_, G, what):
    t0 = time.time(); paint.POINT.append(1); sc = bpy.context.scene; high, mats = {}, {}; glass = [i for i, w in enumerate(WHAT) if w == 'glass']; h = np.concatenate([D[f'{i}.V'][:, 1] for i in glass]); paint.GLASS[:] = [float(h.min()), float(h.max())]; wanted = {i for _, x in G.values() for i in x}
    piece = {i: k for k, (_, x) in G.items() for i in x}; lots = {}
    for i, (n, w) in enumerate(zip(NAMES, WHAT)):          # the net isn't there, for it will fall
        if i in wanted or n.startswith(NEAR[set_]) and not n.startswith('net.') and (set_ == 'post' or D[f'{i}.V'][:, 0].mean() > -4): lots.setdefault((piece.get(i, ''), paint.kind(n, w), bool(D['smooth'][i])), []).append(i)
    for (g, k, smooth), ix in lots.items():          # few and large: each object costs time in each bake
        if k not in mats: mats[k] = paint.of(k); told(mats[k], what)
        Vs, Fs, Us, c = [], [], [], 0
        for i in ix: V, F, uv = part(i); u = uv[F]; Vs.append(V); Fs.append(F + c); Us.append(np.stack([u[..., 0], 1 - u[..., 1]], -1) if '.' in k else u); c += len(V)
        high.setdefault(g, []).append(mesh(f'high {g} {k}', np.concatenate(Vs), np.concatenate(Fs), np.concatenate(Us), [mats[k]], smooth)); 'wood' in k and pointed(high[g][-1])
    for o, _ in G.values(): o.visible_camera = o.visible_diffuse = o.visible_glossy = o.visible_shadow = o.visible_transmission = o.visible_volume_scatter = False
    img = bpy.data.images.new(what, SIZE, SIZE, alpha=True, float_buffer=True); img.colorspace_settings.name = 'Non-Color'; img.generated_color = (0, 0, 0, 0); sc.cycles.samples = SAMPLES[what]; look = bpy.data.materials.new('to ' + what); look.use_nodes = True; n = look.node_tree.nodes.new('ShaderNodeTexImage'); n.image = img; look.node_tree.nodes.active = n
    for name, (o, ix) in list(G.items())[RUN::RUNS]:
        o.data.materials.clear(); o.data.materials.append(look); bpy.ops.object.select_all(action='DESELECT'); [h.select_set(True) for h in high[name]]; o.select_set(True); bpy.context.view_layer.objects.active = o; far = .10 if name.startswith('trunk') else .05
        bpy.ops.object.bake(type='NORMAL' if what == 'normal' else 'EMIT', use_selected_to_active=True, cage_extrusion=far * .6, max_ray_distance=far * 1.5, margin=0, use_clear=False, normal_space='TANGENT'); print(name, f'{time.time() - t0:.0f} s', flush=True)
    px = np.zeros(SIZE * SIZE * 4, np.float32); img.pixels.foreach_get(px); np.save(f'{WORK}/{set_}_{what}.{RUN}.npy', px.reshape(SIZE, SIZE, 4)[::-1]); print('baked', set_, what, flush=True)


# ---------------------------------------------------------------------------------------------------------------- the models
LOOK = {}
def look(name): LOOK.setdefault(name, None) or LOOK.update({name: bpy.data.materials.new(name)}); return LOOK[name]


def copy(o, mirror=False):
    c = o.copy(); c.data = o.data.copy(); bpy.context.scene.collection.objects.link(c)
    if mirror: from mathutils import Matrix; c.data.transform(Matrix.Diagonal((-1, 1, 1, 1))); c.data.flip_normals()
    return c


def model(name, pieces, start, at, side=0, extra=None, shares=(1, .42, .14, .045)):
    """Its four levels as files."""
    said = []
    for level, share in enumerate(shares):
        os_ = []
        for o, set_, mirror in pieces:
            c = copy(o, mirror); c.data.materials.clear(); c.data.materials.append(look('trap_' + set_))
            if share < 1 and tris(c) * share > 6 or level: fewer(c, max(share, 8 / tris(c)), 0) if share < 1 else None
            os_.append(c)
        os_.append(ropes('ropes', start, level, side, look('trap_cords'))) if start else None; os_ = [o for o in os_ if o]
        if extra: os_ += extra(level)
        o = joined(os_, name if not level else f'{name}_lod{level}'); o.data.validate(); from mathutils import Matrix; o.data.transform(Matrix.Translation([-x for x in B(A(at, float)[None])[0]])); only(o); said.append((tris(o), len(o.data.vertices))); bpy.ops.export_scene.gltf(filepath=f'{OUT}/{o.name}.glb', export_format='GLB', use_selection=True, export_tangents=True, export_normals=True, export_yup=True, export_animations=False, export_apply=False, export_image_format='NONE', export_materials='EXPORT'); bpy.data.objects.remove(o)
    print(name, 'triangles', [a for a, _ in said], flush=True)


def knotted(V, uv, sides, K):
    """The picture is laid along a rope of the net so that it begins anew at each knot: there it is worn pale."""
    C = V.reshape(-1, sides + 1, 3)[:, :-1].mean(1); s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))]; v = uv.reshape(-1, sides + 1, 2)[:, 0, 1].astype(float); a, b = C[:-1], C[1:]; d = b - a; t = np.clip(((K[:, None] - a) * d).sum(-1) / np.maximum((d * d).sum(-1), 1e-9), 0, 1); far = np.linalg.norm(a + t[..., None] * d - K[:, None], axis=-1); j = far.argmin(1); i = np.arange(len(K)); near = far[i, j] < .10; at = np.sort((s[j] + t[i, j] * np.diff(s)[j])[near])
    if len(at) < 2: return uv
    at = at[np.r_[True, np.diff(at) > .25]]; per = np.interp(at, s, v) / 4; n = np.r_[0, np.cumsum(np.maximum(1, np.round(np.diff(per))))]; k = np.interp(s, at, n); k = np.where(s < at[0], n[0] - (at[0] - s) / max(s[-1], 1e-6) * v[-1] / 4, np.where(s > at[-1], n[-1] + (s - at[-1]) / max(s[-1], 1e-6) * v[-1] / 4, k)); out = uv.reshape(-1, sides + 1, 2).copy(); out[..., 1] = k[:, None] * 4; return out.reshape(-1, 2)


def laid(V0, V):
    """How a thing was turned, stretched and set down to become another of the same kind."""
    q = np.c_[V0, np.ones(len(V0))]; M = np.linalg.lstsq(q, V, rcond=None)[0]; return M, float(np.abs(q @ M - V).max())


def stands(i):
    """Where a bar is and how it is turned. Its picture places are its own metres, across and along; its corners come in another order in each."""
    V, _, uv = part(i); x = uv.astype(float); m = np.linalg.lstsq(np.c_[x, np.ones(len(x))], V, rcond=None)[0]; a, c = (m[k] / np.linalg.norm(m[k]) for k in (0, 1)); return np.stack([a, np.cross(c, a), c]), m[2], x.std(0)


def steel(name, i, level):
    """One of the net's bars or toggles: the low one of the bait's picture, laid where this one is."""
    if name == 'bar':
        (R0, p0, s0), (R1, p1, s1) = FIRST[name][1], stands(i); k = np.diag([s1[0] / s0[0], s1[0] / s0[0], s1[1] / s0[1]]); M = np.vstack([R0.T @ k @ R1, np.zeros(3)]); M[3] = p1 - p0 @ M[:3]; V = part(i)[0]; q = np.c_[FIRST[name][0], np.ones(len(FIRST[name][0]))] @ M; off = float(max(np.abs(q.min(0) - V.min(0)).max(), np.abs(q.max(0) - V.max(0)).max()))
    else: M, off = laid(FIRST[name][0], part(i)[0])
    c = copy(BAR[name]); c.data.materials.clear(); c.data.materials.append(look('trap_bait')); q = np.zeros(len(c.data.vertices) * 3); c.data.vertices.foreach_get('co', q); q = q.reshape(-1, 3); q = np.stack([q[:, 0], q[:, 2], -q[:, 1]], 1); c.data.vertices.foreach_set('co', B(np.c_[q, np.ones(len(q))] @ M).astype(np.float32).ravel())
    if np.linalg.det(M[:3]) < 0: c.data.flip_normals()
    if off > .012: print(name, i, f'is {off:.3f} off', flush=True)
    if level: fewer(c, max(.02, 14 / tris(c)), 0) if tris(c) > 14 else None
    return c


def net(level):
    """The net where it hangs, or lies. Near by its ropes are the sculpt's own with fewer corners, knots and all; farther off those of trap.py. All wear the picture of all ropes, the steel the bait's."""
    import shapes
    shapes.frames = bent; K = PL['across'][:, ::6].reshape(-1, 3); k = 0; Vs, Fs, Us, out = [], [], [], []
    def add(V, F, uv, w): nonlocal k; Vs.append(V); Fs.append(F + k); Us.append(column(uv, w)[F]); k += len(V)
    for name in STEEL: out += [steel(name, i, level) for i in (pick('net.weights') if name == 'bar' else pick('net.hem')) if WHAT[i] == 'steel'] if level < 3 and (name == 'bar' or not level) else []
    if not level:
        for i, (n, w) in enumerate(zip(NAMES, WHAT)):
            if w != 'net' or not n.startswith(('net.down', 'net.across', 'net.hem')): continue
            V, _, uv = part(i); s = int(np.argmax(uv[:, 0] > .9999)) + 1; G = V[:(len(V) - 2) // s * s].reshape(-1, s, 3)[:, :-1]; C = G.mean(1); r = float(np.linalg.norm(G - C[:, None], axis=2).mean()); hem = r > .04; P = fewer_points(C, (.42 if not hem else .30) * r); V, F, uv = shapes.tube(P, r * 1.05, 6 if hem else 5); ring = (7 if hem else 6); m = len(P) * ring; uv[:m] = knotted(V[:m], uv[:m], ring - 1, K); uv[-1, 1] = uv[m - 1, 1]; uv[-2, 1] = uv[0, 1]; add(V, F, uv, 'net')
        return out + [ropes('weights', ('net.weights', 'net.head'), 0, look=look('trap_cords'), far=.42), mesh('ropes', np.concatenate(Vs), np.concatenate(Fs), np.concatenate(Us), [look('trap_cords')])]
    d = np.load(f'{WORK}/net-{level}.npz')
    for i, (n, w) in enumerate(zip(d['names'], d['what'])):
        V, F, uv = d[f'{i}.V'].astype(float), d[f'{i}.F'], d[f'{i}.uv']; n, w = str(n), str(w)
        if n.endswith('.3'):          # far off it is a cloth with holes
            m = V.reshape(-1, 16, 3); q = np.stack(np.meshgrid(np.arange(m.shape[0]), np.arange(16), indexing='ij')[::-1], -1).reshape(-1, 2); out.append(mesh('far', V, F, q[F], [look('trap_mesh')])); continue
        if w == 'steel': continue
        if n.endswith('.knots'): c = V.mean(0); uv = np.stack([.5 + (V[:, 0] - c[0]) * 3, (V[:, 1] - c[1]) * 3], -1)
        elif w == 'net': uv = knotted(V, uv, int(np.argmax(uv[:, 0] > .9999)), K)
        add(V, F, uv, w)
    return out + [mesh('ropes', np.concatenate(Vs), np.concatenate(Fs), np.concatenate(Us), [look('trap_cords')])]


STEEL = {'bar': next(i for i in pick('net.weights') if WHAT[i] == 'steel'), 'toggle': next(i for i in pick('net.hem') if WHAT[i] == 'steel')}
FIRST = {k: (part(i)[0], stands(i) if k == 'bar' else None) for k, i in STEEL.items()}; BAR = {}
def kept(set_):
    """The shapes of a set as they were made, and which parts of the sculpt belong to each."""
    with bpy.data.libraries.load(f'{WORK}/low-{set_}.blend') as (there, here): here.objects = list(there.objects)
    for o in here.objects: bpy.context.scene.collection.objects.link(o)
    return {o.name: (o, list(o['parts'])) for o in here.objects}


def main():
    global D, PL, NAMES, WHAT, WORK
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.render.engine = 'CYCLES'; pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'OPTIX'; pr.get_devices(); os.makedirs(OUT, exist_ok=True)
    for d in pr.devices: d.use = d.type == 'OPTIX'
    sc.cycles.device = 'CPU'; sc.render.threads_mode = 'FIXED'; sc.render.threads = 8          # a bake is mostly reading in; the card's memory belongs to those who draw
    if DO == 'shape':
        G = groups(SET); lay_out(G); print(SET, {k: tris(o) for k, (o, _) in G.items()}, f'{full(G):.0%} of the picture used', flush=True)
        for o, x in G.values(): o['parts'] = x
        bpy.ops.wm.save_as_mainfile(filepath=f'{WORK}/low-{SET}.blend'); return
    if DO == 'bake': bake(SET, kept(SET), KIND); return
    bpy.ops.preferences.addon_enable(module='io_scene_gltf2')
    if SET == 'post':
        P = {k: o for k, (o, _) in kept('post').items()}; both = [(P[k], 'post') for k in P if k.endswith('_ab')]
        for c, side in (('a', 1), ('b', -1)): model(f'post_{c}', [(o, s, side < 0) for o, s in both] + [(P[k], 'post', False) for k in P if k.endswith('_' + c)], (f'post_{c}.', 'pegs'), FOOT * [side, 1, 1], side)
    if SET == 'bait':
        P, Q = [{k: o for k, (o, _) in kept(s).items()} for s in ('bait', 'core')]; BAR.update(bar=P['bar'], toggle=P['toggle'])
        for c, side in (('a', 1), ('b', -1)): model(f'core_{c}', [(P['claws'], 'bait', side < 0), (P['rag'], 'bait', side < 0), (Q['ball'], 'core', side < 0)], ('knot.',), KNOT * [side, 1, 1], side)
        model('bait', [(P[k], 'bait', False) for k in ('stake', 'foot', 'irons', 'cage', 'head', 'horns')] + [(Q['glass'], 'core', False)], ('bait.',), STAKE)
        model('net', [], (), A([0., 0., 0.]), 0, net)
    if SET == 'lies':          # the same net in another place: its ropes run elsewhere, its steel is the same
        P = {k: o for k, (o, _) in kept('bait').items()}; BAR.update(bar=P['bar'], toggle=P['toggle']); WORK += '/flat'; D, PL = np.load(WORK + '/trap.npz'), np.load(WORK + '/places.npz'); NAMES, WHAT = [str(n) for n in D['names']], [str(w) for w in D['what']]; X = PL['across']
        model('net_lies', [], (), A([0., 0., (X[..., 2].min() + X[..., 2].max()) / 2]), 0, net)


main()
