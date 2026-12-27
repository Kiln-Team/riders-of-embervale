# SPDX-License-Identifier: MIT
"""What the game makes of the chain: its graph (lines.graph) played by the four numbers, out of the clips' file or out of the cooked clips. The sums are those of src/Dragon/Show/ChainLooks.cs. Game's axes."""
import bisect
from forge import *
import chain as C, lines as LN
from her import Glb as File


class Played:
    def __init__(s, path=None):
        g = File(str(path or ROOT / 'models/harpoon/chain-clips.glb')); s.names = [n['name'] for n in g.nodes]; keep, s.all = {}, {}; get = lambda i: keep.setdefault(i, g.read(i).astype(float))
        for a in g.j['animations']:
            c = {}
            for ch in a['channels']:
                q = a['samplers'][ch['sampler']]; k = ch['target']['path']; v = get(q['output']); v = v * (-1, 1, 1) if k == 'translation' else v * (1, -1, -1, 1) if k == 'rotation' else v; c.setdefault(k, {})[ch['target']['node']] = (get(q['input'])[:, 0], v)
            s.all[a['name']] = c
        s.stack = {}; s.wave = {}
        s.first = s.names.index('own_000')
        for n in s.all:          # as whole pictures: (time, joint, 3 / 4 / 1), only for the joints a clip has
            if n.startswith(('line_', 'still')) or n[:-3] in LN.RUNS or n.startswith(tuple(LN.BURSTS)): c = s.all[n]; J = sorted(j for j in c['translation'] if j < s.first or n.startswith(tuple(LN.BURSTS))); t = c['translation'][J[0]][0]; s.stack[n] = (t, np.stack([c['translation'][j][1] for j in J], 1), np.stack([c['rotation'][j][1] for j in J], 1), np.stack([c['scale'][j][1][:, 0] for j in J], 1) if J[0] in c.get('scale', ()) else None)

    @staticmethod
    def between(x, at):
        i = int(np.clip(bisect.bisect_right(at, x) - 1, 0, len(at) - 2)); return i, float(np.clip((x - at[i]) / (at[i + 1] - at[i]), 0, 1))
    @staticmethod
    def mix(a, b, f): q = b[1] * np.where((a[1] * b[1]).sum(-1, keepdims=True) < 0, -1, 1); q = a[1] * (1 - f) + q * f; return a[0] * (1 - f) + b[0] * f, q / np.linalg.norm(q, axis=-1, keepdims=True), None if a[2] is None else a[2] * (1 - f) + b[2] * f
    def clip(s, n, t):
        T, p, q, z = s.stack[n]
        if len(T) == 2: return p[0], q[0], None if z is None else z[0]
        i, f = s.between(t, list(T)); return s.mix((p[i], q[i], None if z is None else z[i]), (p[i + 1], q[i + 1], None if z is None else z[i + 1]), f)

    def line(s, long, slack):
        i, f = s.between(long, C.LONG); j, g = s.between(slack, C.SLACK); one = lambda k: s.mix(s.clip(f'line_{k:03d}_{j}', 0), s.clip(f'line_{k:03d}_{j + 1}', 0), g); return s.mix(one(i), one(i + 1), f)

    def pose(s, turn_, tilt, long, slack, runs=()):
        """-> places, turns (matrices) and sizes of the bolt and all links, seen from the creature. runs: (which, second in it, how much of it is there)."""
        p, q, z = s.line(long, slack); R = turn(q); still = s.clip('still', 0); back = turn(still[1])
        for what, t, much in runs:
            loop = LN.RUNS[what][2]; t = t % LN.RUNS[what][1] if loop else min(t, LN.RUNS[what][1]); i, f = s.between(long, LN.WAVES); w = s.mix(s.clip(f'{what}_{LN.WAVES[i]:02d}', t), s.clip(f'{what}_{LN.WAVES[i + 1]:02d}', t), f); p = p + (w[0] - still[0]) * much; D = np.einsum('nji,njk->nik', back, turn(w[1])); d = quat(D); d = d * np.sign(d[:, 3:]); d = A((0, 0, 0, 1.)) * (1 - much) + d * much; R = R @ turn(d / np.linalg.norm(d, axis=1, keepdims=True))
        def bend(name, x, at, axis):
            i, f = s.between(x, at); c = s.all; q = [c[f'{name}_{at[k] if at[k] < 180 else -180}']['rotation'][s.names.index(name)][1][0] for k in (i, i + 1)]; q[1] = q[1] * (1 if q[0] @ q[1] >= 0 else -1); q = q[0] * (1 - f) + q[1] * f; return turn(q / np.linalg.norm(q))
        s.last = z; M = bend('turn', turn_, [*LN.TURNS, 180], 1) @ bend('tilt', tilt, list(LN.TILTS), 0); return p @ M.T, M @ R, z


    def own(s, heat=None, burst=None, long=None, tilt=0.):
        """What the links' own joints do: places, turns, sizes. heat: chainHeat, of the creature that glows; burst: (which, second in it)."""
        n = C.LINKS; p, R, z = np.stack([0 * C.AT, 0 * C.AT, C.AT], -1), C.SPIN, np.ones(n)
        if heat is None and long is not None: i, f = s.between(long, C.LONG); h = lambda k: A([c[s.first + o][1][0, 0] if s.first + o in c else 1. for c in (s.all[f'line_{k:03d}_0']['scale'],) for o in range(n)]); z = h(i) * (1 - f) + h(i + 1) * f
        if heat is not None: i, f = s.between(heat * n, LN.HEATS); g = lambda h: A([s.all[f'heat_{h:03d}']['scale'][s.names.index(o)][1][0, 0] for o in C.OWNS]); z = g(i) * (1 - f) + g(i + 1) * f
        if burst is not None: t = min(burst[1], LN.BURSTS[burst[0]][0]); i, f = s.between(tilt, LN.FALLS); p, q, z = s.mix(s.clip(f'{burst[0]}_{LN.FALLS[i]}', t), s.clip(f'{burst[0]}_{LN.FALLS[i + 1]}', t), f); R = turn(q)
        return (p, R, z) if len(p) > n else (np.r_[p, [[0, 0, 0]]], np.concatenate([R, [I3]]), np.r_[z, 1.])

    @staticmethod
    def joints(line_, own):
        """Both together, from joint 3 on: bolt, links' places, links."""
        p, R, z = line_; a, S, k = own; b = np.r_[np.repeat(np.arange(1, len(p)), 2), 0]; zz = z[b]; return np.concatenate([p, p[b] + np.einsum('nij,nj->ni', R[b], a) * zz[:, None]]), np.concatenate([R, R[b] @ S]), np.concatenate([z, zz * k])


def inside(x, at):
    """The number that makes the blend of two turns come out at x: it goes straight from one to the other, not round."""
    i, _ = Played.between(x, at); a, b, x = (np.radians(q) / 2 for q in (at[i], at[i + 1], x)); u, v = np.sin(x - a), np.sin(b - x); return at[i] + (at[i + 1] - at[i]) * u / (u + v)


def numbers(pivot, ahead, end):
    """ChainLine.Of: where the axes cross, which way the thrower stands (degrees), where the bolt's tail is. -> turn, tilt, long"""
    d = A(end, float) - pivot; far = np.linalg.norm(d); high = np.arcsin(np.clip(C.HIGH / max(far, .5), -1, 1)); turn_ = (np.degrees(np.arctan2(d[0], d[2])) - ahead + 180) % 360 - 180; tilt = np.degrees(np.arcsin(np.clip(d[1] / max(far, 1e-6), -1, 1)) - high); return inside(turn_, [*LN.TURNS, 180]), inside(tilt, list(LN.TILTS)), np.sqrt(max(far * far - C.HIGH ** 2, 0))


if __name__ == '__main__':
    P = Played(); g = np.random.default_rng(1); worst = 0; H = C.STRAIGHT + C.ROUND - C.THICK; first = 1 + C.PAIRS
    def apart(x, slack, runs=()):
        """The gap between a link's end and the next one's, where both are to be seen."""
        l = P.pose(*x, slack, runs); p, R, z = P.joints(l, P.own(long=x[2])); p, R, z = p[first:-1], R[first:-1], z[first:-1]; on = (z[:-1] > .99) & (z[1:] > .99); return l[0][0], np.linalg.norm((p[:-1] - R[:-1, :, 2] * H) - (p[1:] + R[1:, :, 2] * H), axis=1)[on]
    gaps = [0]
    for _ in range(200): way = unit(A((g.normal(), g.uniform(-.1, 2.2), g.normal()))); end = way * g.uniform(2, 50); b, a = apart(numbers(np.zeros(3), 0, end), 0.); worst = max(worst, np.linalg.norm(b - end)); gaps.append(a.max(initial=0))
    print('bolt off by at most', round(worst * 1000, 2), 'mm; tight: links apart by at most', round(max(gaps) * 1000, 2), 'mm')
    for sl in (.03, .10, .18, .25): off = [apart((0, 0, far), sl)[1].max(initial=0) for far in np.linspace(3, 50, 50)]; print('slack', sl, ': links apart at most', round(max(off) * 1000, 1), 'mm, half of all lengths under', round(np.median(off) * 1000, 1))
    for w in LN.RUNS: off = [apart((0, 0, far), 0., [(w, t, 1.)])[1].max(initial=0) for far in (8., 14.3, 22.7, 41.) for t in np.linspace(0, LN.RUNS[w][1], 25)]; print(w, ': links apart at most', round(max(off) * 1000, 1), 'mm')
