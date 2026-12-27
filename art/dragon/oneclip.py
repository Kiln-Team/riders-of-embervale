"""oneclip.py OLD.glb NEW.glb name=clip.npz ... [--joints=wing_finger,wing_skin,wing_thumb]: single clips of a clip file made anew, only the joints whose names begin like that; every other clip keeps its bytes. Then reads both files back and compares."""
import sys
import json, struct, numpy as np
def skeleton(glb):
    b = open(glb, 'rb').read(); n, = struct.unpack_from('<I', b, 12); g = json.loads(b[20:20 + n]); N = g['nodes']; par = np.full(len(N), -1)
    for i, x in enumerate(N):
        for c in x.get('children', []): par[c] = i
    J = g['skins'][0]['joints']; assert J == list(range(len(J))); return [N[i]['name'] for i in J], par[:len(J)]
def rot(q, v): t = 2 * np.cross(q[..., :3], v); return v + q[..., 3:] * t + np.cross(q[..., :3], t)
def mul(a, b): return np.concatenate([a[..., 3:] * b[..., :3] + b[..., 3:] * a[..., :3] + np.cross(a[..., :3], b[..., :3]), a[..., 3:] * b[..., 3:] - (a[..., :3] * b[..., :3]).sum(-1, keepdims=True)], -1)
def world(Q, X, par):
    Q = Q.astype(float); Q = Q / np.linalg.norm(Q, axis=-1, keepdims=True); P = np.zeros(X.shape); R = np.zeros(Q.shape)
    order = []; todo = [i for i in range(len(par)) if par[i] < 0]
    while todo: i = todo.pop(); order.append(i); todo += [j for j in range(len(par)) if par[j] == i]
    for i in order:
        p = par[i]
        if p < 0: R[:, i], P[:, i] = Q[:, i], X[:, i]
        else: R[:, i], P[:, i] = mul(R[:, p], Q[:, i]), P[:, p] + rot(R[:, p], X[:, i].astype(float))
    return R, P
WIDE = {5122: 2, 5126: 4}; MANY = dict(SCALAR=1, VEC3=3, VEC4=4, MAT4=16)
def load(p): b = open(p, 'rb').read(); n, = struct.unpack_from('<I', b, 12); g = json.loads(b[20:20 + n]); m, = struct.unpack_from('<I', b, 20 + n); return g, b[28 + n:28 + n + m]
def raw(g, d, i): a = g['accessors'][i]; v = g['bufferViews'][a['bufferView']]; assert 'byteStride' not in v; o = v.get('byteOffset', 0) + a.get('byteOffset', 0); return d[o:o + a['count'] * WIDE[a['componentType']] * MANY[a['type']]]
def arr(g, d, i): a = g['accessors'][i]; x = np.frombuffer(raw(g, d, i), '<i2' if a['componentType'] == 5122 else '<f4').reshape(a['count'], -1).astype(float); return np.maximum(x / 32767, -1) if a['componentType'] == 5122 else x
def slerp(p, q, w): d = (p * q).sum(-1, keepdims=True); q = np.where(d < 0, -q, q); d = np.clip(np.abs(d), 0, 1); o = np.arccos(d); s = np.sin(o); f = s > 1e-5; r = p * np.where(f, np.sin((1 - w) * o) / np.where(f, s, 1), 1 - w) + q * np.where(f, np.sin(w * o) / np.where(f, s, 1), w); return r / np.linalg.norm(r, axis=-1, keepdims=True)
def between(v, k, turns, n):
    i = np.arange(n); a = np.clip(np.searchsorted(k, i, 'right') - 1, 0, len(k) - 2); w = ((i - k[a]) / (k[a + 1] - k[a]))[:, None]; return slerp(v[a], v[a + 1], w) if turns else v[a] * (1 - w) + v[a + 1] * w
def keys_of(v, turns, tol):                                                                   # as in clips.py
    n = len(v)
    for step in (16, 8, 4, 2):
        k = np.unique(np.r_[np.arange(0, n, step), n - 1]); u = between(v[k], k, turns, n); off = 2 * np.arccos(np.clip(np.abs((u * v).sum(1)), 0, 1)).max() if turns else np.linalg.norm(u - v, axis=1).max()
        if off < tol: return k
    return np.arange(n)
def played(g, d, clip, n):
    N = g['nodes']; Q = np.repeat(np.array([x.get('rotation', (0, 0, 0, 1)) for x in N], float)[None], n, 0); X = np.repeat(np.array([x.get('translation', (0, 0, 0)) for x in N], float)[None], n, 0); an = next(a for a in g['animations'] if a['name'] == clip)
    for c in an['channels']: s = an['samplers'][c['sampler']]; t = arr(g, d, s['input'])[:, 0]; k = np.round(t * 60).astype(int); r = c['target']['path'] == 'rotation'; (Q if r else X)[:, c['target']['node']] = between(arr(g, d, s['output']), k, r, n)
    return Q, X
def main(old, new, jobs, only=('wing_finger', 'wing_skin', 'wing_thumb')):
    g, d = load(old); names, par = skeleton(old); g0 = json.loads(json.dumps(g)); extra = {}                       # extra: number of a new accessor -> its bytes
    for job in jobs:
        clip, f = job.split('='); z = np.load(f); n = len(z['Q']); an = next(a for a in g['animations'] if a['name'] == clip); Q0, X0 = played(g0, d, clip, n); view = g['accessors'][an['samplers'][0]['output']]['bufferView']; view = max(g['accessors'][s['output']]['bufferView'] for s in an['samplers']); times = {}; had = {(c['target']['node'], c['target']['path']): c for c in an['channels']}; done = 0
        def put(x, ty, short=False, box=False):
            x = np.ascontiguousarray(np.round(np.clip(x, -1, 1) * 32767) if short else x, '<i2' if short else 'f4'); a = dict(bufferView=view, componentType=5122 if short else 5126, count=len(x), type=ty, **({'normalized': True} if short else {})); a.update(dict(min=x.min(0).tolist(), max=x.max(0).tolist()) if box else {}); g['accessors'].append(a); extra[len(g['accessors']) - 1] = x.tobytes(); return len(g['accessors']) - 1
        for i in range(len(par)):
            if not names[i].startswith(only): continue
            skin = names[i].startswith('wing_skin')
            for v, v0, w, ty, tol in ((z['Q'][:, i].astype(float), Q0[:, i], 'rotation', 'VEC4', 1.2e-3 if skin else 4e-4), (z['X'][:, i].astype(float), X0[:, i], 'translation', 'VEC3', 2e-3 if skin else 5e-4)):
                r = w == 'rotation'; c = had.get((i, w)); v = v / np.linalg.norm(v, axis=1, keepdims=True) if r else v
                if c is None: assert (np.abs(np.abs((v * v0).sum(1)) - 1).max() < 1e-6 if r else np.abs(v - v0).max() < 1.1e-4), (clip, names[i], w); continue
                k = keys_of(v, r, tol); times[len(k)] = times[len(k)] if len(k) in times else put((k / 60)[:, None], 'SCALAR', box=True); an['samplers'][c['sampler']] = dict(input=times[len(k)], output=put(v[k], ty, short=r), interpolation='LINEAR'); done += 1
        print('PUT', clip, done, 'ways of', len(an['channels']))
    used = sorted({i for a in g['animations'] for s in a['samplers'] for i in (s['input'], s['output'])} | {s['inverseBindMatrices'] for s in g['skins']}, key=lambda i: (g['accessors'][i]['bufferView'], i in extra, g['accessors'][i].get('byteOffset', 0), i)); buf = bytearray(); acc = []; to = {}; V = [dict(v) for v in g['bufferViews']]; seen = set()
    for vi in range(len(V)):
        start = len(buf)
        for i in (i for i in used if g['accessors'][i]['bufferView'] == vi):
            a = dict(g['accessors'][i]); b = extra[i] if i in extra else raw(g0, d, i); buf.extend(b'\0' * (-len(buf) % 4)); o = len(buf) - start; a.pop('byteOffset', None); a = dict(bufferView=vi, **({'byteOffset': o} if o else {}), **{k: v for k, v in a.items() if k != 'bufferView'}); buf.extend(b); to[i] = len(acc); acc.append(a)
        buf.extend(b'\0' * (-len(buf) % 4)); V[vi].update(byteOffset=start, byteLength=len(buf) - start)
    kept = [i for i, v in enumerate(V) if v['byteLength']]; assert all('bufferView' not in x for x in g.get('images', [])) or len(kept) == len(V); V = [V[i] for i in kept]; [a.update(bufferView=kept.index(a['bufferView'])) for a in acc]   # a block all of whose tracks were replaced goes
    g['accessors'], g['bufferViews'], g['buffers'] = acc, V, [dict(byteLength=len(buf))]
    for a in g['animations']:
        for s in a['samplers']: s['input'], s['output'] = to[s['input']], to[s['output']]
    for s in g['skins']: s['inverseBindMatrices'] = to[s['inverseBindMatrices']]
    j = json.dumps(g, separators=(',', ':')).encode(); j += b' ' * (-len(j) % 4); open(new, 'wb').write(struct.pack('<4sII', b'glTF', 2, 28 + len(j) + len(buf)) + struct.pack('<I4s', len(j), b'JSON') + j + struct.pack('<I4s', len(buf), b'BIN\0') + bytes(buf))
    g1, d1 = load(new); jobs = dict(j.split('=') for j in jobs); assert [a['name'] for a in g1['animations']] == [a['name'] for a in g0['animations']] and g1['nodes'] == g0['nodes'] and raw(g1, d1, g1['skins'][0]['inverseBindMatrices']) == raw(g0, d, g0['skins'][0]['inverseBindMatrices']); same = 0
    for a, b in zip(g0['animations'], g1['animations']):
        assert a['channels'] == b['channels']
        for c, s, t in zip(a['channels'], [a['samplers'][c['sampler']] for c in a['channels']], [b['samplers'][c['sampler']] for c in b['channels']]):
            eq = all(raw(g0, d, s[k]) == raw(g1, d1, t[k]) for k in ('input', 'output')); same += eq; assert eq or a['name'] in jobs and names[c['target']['node']].startswith(only), (a['name'], c)
    print('SAME', same, 'ways byte for byte;', len(g1['animations']), 'clips;', len(open(old, 'rb').read()), '->', len(open(new, 'rb').read()), 'bytes')
    for clip, f in jobs.items():
        z = np.load(f); Q, X = played(g1, d1, clip, len(z['Q'])); P = world(Q, X, par)[1]; Pz = world(z['Q'], z['X'], par)[1]; e = np.linalg.norm(P - Pz, axis=-1); i = np.unravel_index(e.argmax(), e.shape); Q0, X0 = played(g0, d, clip, len(z['Q'])); P0 = world(Q0, X0, par)[1]; a = lambda P: np.linalg.norm(np.diff(P, 2, axis=0), axis=-1) * 100
        rest = [i for i in range(len(par)) if not names[i].startswith(only)]; print('READ BACK', clip, f'file against the movement at most {e.max() * 1000:.1f} mm ({names[i[1]]}); every other joint against the old file at most {np.abs(P[:, rest] - P0[:, rest]).max() * 1000:.3f} mm'); w = lambda P: '%.0f at %.2f s (%s)' % ((lambda k: (a(P)[k], (k[0] + 1) / 60, names[k[1]]))(np.unravel_index(a(P).argmax(), a(P).shape)))
        print('   greatest change of a step, cm: old file', w(P0), '-> new file', w(P))
if __name__ == '__main__': main(sys.argv[1], sys.argv[2], [a for a in sys.argv[3:] if not a.startswith('--')], *(tuple(a[9:].split(',')) for a in sys.argv[3:] if a.startswith('--joints=')))
