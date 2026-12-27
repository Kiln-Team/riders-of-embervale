# SPDX-License-Identifier: MIT
"""Does a rider of a person's size fit on her, at the size she is made for the game (seat.HER), in every movement of hers?

  python3 riderfit.py take <folder of her clips> <out.npz> [names, * allowed]      her neck, back and spikes in the seat's frame, ten pictures a second (small; needs her clips)
  python3 riderfit.py check <folder of riding.py> <her clip|the rider's clip> ... with TAKES="a.npz b.npz" [LEAN="spike_5:55:.75 ..."] [EVERY=1]
Per pair: her skin, scales and spikes inside trunk, neck or head of the rider (how many corners, how deep, which bone, when); how deep knees, shins and feet go into her and how far the lowest of them is off her."""
import glob, os, sys
from fnmatch import fnmatch
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
STEP, FPS = 6, 60; V = np.array


def rig():
    import clips, play, show; r = show.dragon().rig; return clips, play, show, r


def take(W, out, names):
    clips, play, show, r = rig(); Z = show.dragon().size; k = r.i(clips.SEAT['joint']); J = [i for i, n in enumerate(r.names) if n.startswith(('spine_', 'neck_', 'spike_', 'head', 'clavicle', 'wing_arm'))]; o = {'names': V([r.names[j] for j in J])}; A0 = r.rest()[k][:3, :3]; h = r.head[k] * Z
    for f in sorted(glob.glob(f'{W}/*.npz')):
        n = os.path.basename(f)[:-4]
        if names and not any(fnmatch(n, x) for x in names): continue
        z = np.load(f); M = play.matrices(z['Q'][::STEP].astype(float), z['X'][::STEP].astype(float)); a = M[:, k, :3, :3] @ A0; f_, u = a[:, :, 0], a[:, :, 1]; f_ = f_ / np.linalg.norm(f_, axis=1)[:, None]; u = u / np.linalg.norm(u, axis=1)[:, None]; rt = np.cross(f_, u); p = np.einsum('tab,b->ta', M[:, k, :3, :3], h) + M[:, k, :3, 3]
        N = np.stack([rt, u, f_], 1); T = np.zeros((len(M), len(J), 3, 4)); T[..., :3] = np.einsum('tab,tjbc->tjac', N, M[:, J][..., :3, :3]); T[..., 3] = np.einsum('tab,tjb->tja', N, M[:, J][..., :3, 3] - p[:, None]); o[n] = T.astype('f4')
        if 'spines' in z.files: o['+' + n] = np.repeat(z['spines'], len(z['Q']), 0)[::STEP].astype('f4') if len(z['spines']) == 1 else z['spines'][::STEP].astype('f4')      # what a rider's fire adds to two spines (aim.py)
        # in the axes of the joint that carries the rider: right, up, ahead
    np.savez_compressed(out, **o); print(sum(k[0] != '+' for k in o) - 1, 'clips', round(os.path.getsize(out) / 1e6, 1), 'MB')


class Her:
    """Her corners round the seat, posed from a take, in the rider's frame and at the game's size."""
    def __init__(s, low):
        clips, play, show, r = rig(); import seat; s.K = seat.HER; s.r, s.clips, s.Z = r, clips, show.dragon().size; L = np.load(low); k = r.i(clips.SEAT['joint']); s.names = None; P, J, W, F, N, T, c = [], [], [], [], [], [], 0
        at = r.head[k] * s.Z + r.rest()[k][:3, :3] @ V((*clips.SEAT['at'][:2], 0.))
        for part in ('dragon_body', 'dragon_head', 'dragon_horn'):
            p = L[part + '.P'].astype(float); P.append(p); J.append(L[part + '.J']); w = L[part + '.W'].astype(float); W.append(w / np.maximum(w.sum(1, keepdims=True), 1e-9)); N.append(L[part + '.N'].astype(float)); T += [part[7:]] * len(p)
        P, J, W, N, T = np.concatenate(P), np.concatenate(J), np.concatenate(W), np.concatenate(N), V(T); near = np.linalg.norm(P - at, axis=1) < 3.6; new = np.cumsum(near) - 1; hf = L['dragon_horn.F'].astype(int) + int((T != 'horn').sum()); s.F = new[hf[near[hf].all(1)]]; s.P, s.J, s.W, s.N, s.T = P[near], J[near], W[near], N[near], T[near]; s.own = s.J[np.arange(len(s.J)), s.W.argmax(1)]; a = np.radians(clips.SEAT['pitch']); s.at = V((0, clips.SEAT['at'][1], clips.SEAT['at'][0])); s.D = V(((1, 0, 0), (0, np.cos(a), -np.sin(a)), (0, np.sin(a), np.cos(a))))
        s.G = r.rest().copy(); s.G[:, :3, 3] *= s.Z; s.Gi = np.linalg.inv(s.G); rq, rx = clips.ridden(); s.spikes = {}
        import play as pl
        for n in clips.RIDDEN: i = r.i(n); x, y, z, w = rq[0][i].astype(float); L4 = np.eye(4); L4[:3, :3] = V(((1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)), (2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)), (2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)))); L4[:3, 3] = rx[0][i]; L4[:3, :3] = L4[:3, :3] * clips.SMALLER.get(n, 1.); s.spikes[i] = s.G[r.parent[i]] @ L4 @ s.Gi[i]; s.L4 = getattr(s, 'L4', {}); s.L4[i] = L4
        from rig import turn, unit
        for x in os.environ.get('LEAN', '').split():                                       # another way of drawing a spike in, only to try it here
            n, lean, deep = x.split(':'); i = r.i(n); p = r.parent[i]; o = r.head[i]; up = np.cross(unit(r.tip[p] - r.head[p]), (1., 0, 0)); up = unit(up if up[1] > 0 else -up); R = turn((1, 0, 0), -float(lean)); T4 = np.eye(4); T4[:3, :3] = R; T4[:3, 3] = (o - R @ o) * s.Z - up * float(deep); s.spikes[i] = T4

    def pose(s, T, names, more=None):
        """T: one picture of a take -> corners, normals"""
        ix = {s.r.names.index(n): i for i, n in enumerate(names)}; B = np.zeros((len(s.r.names), 3, 4)); B[:, :3, :3] = np.eye(3)
        for j, i in ix.items(): B[j] = T[i]
        if more is not None:
            import aim
            for n, q in zip(aim.SPINES, more): i = s.r.i(n); D = np.eye(4); D[:3, :3] = aim.mats(q.astype(float)); s.spikes[i] = s.G[s.r.parent[i]] @ s.L4[i] @ D @ s.Gi[i]
        for i, M in s.spikes.items(): p = B[s.r.parent[i]]; B[i, :, :3] = p[:, :3] @ M[:3, :3]; B[i, :, 3] = p[:, :3] @ M[:3, 3] + p[:, 3]
        v = np.einsum('vk,vkb->vb', s.W, np.einsum('vkab,vb->vka', B[s.J][..., :3], s.P) + B[s.J][..., 3]); m = np.einsum('vab,vb->va', B[s.own][..., :3], s.N); return (v - s.at) @ s.D.T * s.K, m @ s.D.T


BETWEEN = V([(1 - a - b, a, b) for a in np.arange(0, 1.01, .2) for b in np.arange(0, 1.01 - a, .2)])      # places on a face of a spike: it is long and has few corners


def one(j):
    low, D, pair, takes, every = j; import seat; from seat import LIMBS; h = Her(low); hers, his = pair.split('|'); hers, _, frm = hers.partition('@'); T = names = more = None
    for t in takes:
        z = np.load(t)
        if hers in z.files: T, names, more = z[hers].astype(float), z['names'], z['+' + hers] if '+' + hers in z.files else None
    q = np.load(f'{D}/{his}.npz'); W = q['W'].astype(float)[:, :, :3, 3] + seat.ORIGIN; A_ = q['W'].astype(float); a0 = int(float(frm or 0) * 10); n = min(len(T) - a0, 10 ** 6 if q['loop'] else (len(W) - 1) // STEP + 1); hit, legs, off = {}, (9., 0), (0., 0)
    skin = h.T != 'horn'; arms = {(2, 3): 'thigh', (3, 4): 'shin', (4, 5): 'foot', (6, 7): 'thigh', (7, 8): 'shin', (8, 9): 'foot', (40, 42): 'upper arm', (42, 44): 'forearm', (70, 72): 'upper arm', (72, 74): 'forearm'}; hurt = {}; own = h.own[h.F[:, 0]]; held = [h.r.names.index('spike_3')]; trunk = [x for x in LIMBS if x[:2] in ((1, 13), (13, 16), (16, 17))] + [(17, -1, .115, .115)]; low_ = [x for x in LIMBS if x[0] in (3, 4, 7, 8)]
    for i in range(0, n, every):
        w = i * STEP; w = w % (len(W) - 1) if q['loop'] else min(w, len(W) - 1); v, m = h.pose(T[i + a0], names, None if more is None else more[min(i + a0, len(more) - 1)]); p = W[w]; crown = p[17] + A_[w, 17, :3, 0] * .10 + A_[w, 17, :3, 2] * .02
        for a, b, ra, rb in trunk:
            s, e = p[a], crown if b < 0 else p[b]; d = e - s; u = np.clip(((v - s) @ d) / max(d @ d, 1e-9), 0, 1); g = np.linalg.norm(v - s - u[:, None] * d, axis=1) - (ra + (rb - ra) * u); c = g < -.005
            for k in np.unique(h.own[c]): x = hit.setdefault((h.r.names[k], {1: 'trunk', 13: 'breast', 16: 'neck', 17: 'head'}[a]), [0, 0., []]); y = c & (h.own == k); x[0] += int(y.sum()); x[1] = min(x[1], float(g[y].min())); x[2].append(i / 10)
        sp = np.einsum('ks,fsx->fkx', BETWEEN, v[h.F])
        for a, b, ra, rb in LIMBS:                                                          # spikes through arms, hands and legs; a fist and the spike it holds belong together
            if (a, b) not in arms: continue
            d = p[b] - p[a]; u = np.clip(((sp - p[a]) @ d) / max(d @ d, 1e-9), 0, 1); g = np.linalg.norm(sp - p[a] - u[..., None] * d, axis=2) - (ra + (rb - ra) * u); c = g.min(1) < -.008
            if arms[a, b] == 'forearm': c &= ~np.isin(own, held)
            for k in np.unique(own[c]): x = hurt.setdefault((h.r.names[k], ('left ' if a in (2, 3, 4, 40, 42) else 'right ') + arms[a, b]), [0., []]); x[0] = min(x[0], float(g[c & (own == k)].min())); x[1].append(i / 10)
        vs, ms = v[skin], m[skin]; low1 = 9.
        for a, b, ra, rb in low_:
            for u in (0, .33, .67, 1.):
                c = p[a] + (p[b] - p[a]) * u; D_ = ((vs - c) ** 2).sum(1); k = np.argpartition(D_, 5)[:5]; g = float(np.median(((c - vs[k]) * ms[k]).sum(1)) - (ra + (rb - ra) * u)); low1 = min(low1, g)
        legs = min(legs, (low1, i / 10)); off = max(off, (low1, i / 10))
    say = '; '.join(f'{b} in {x} {k[0] / max(1, len(k[2])):.0f} corners {-k[1] * 100:.0f} cm at {min(k[2]):.1f}-{max(k[2]):.1f} s' for (b, x), k in sorted(hit.items(), key=lambda t: t[1][1])[:4]); return f'{pair:34s} legs in {max(0, -legs[0]) * 100:4.1f} cm at {legs[1]:.1f}, off {max(0, off[0]) * 100:4.1f} at {off[1]:.1f} | {say or "nothing through trunk, neck, head"} | {"; ".join(f"{b} in {x} {-k[0] * 100:.0f} cm at {min(k[1]):.1f}-{max(k[1]):.1f} s" for (b, x), k in sorted(hurt.items(), key=lambda t: t[1][0])[:5]) or "no spike in arms or legs"}'


if __name__ == '__main__':
    if sys.argv[1] == 'take': take(sys.argv[2], sys.argv[3], sys.argv[4:])
    else:
        import show; D = sys.argv[2]; from multiprocessing import get_context; low = os.environ['LOW']; show.dragon(); J = [(low, D, p, os.environ['TAKES'].split(), int(os.environ.get('EVERY', 2))) for p in sys.argv[3:]]
        with get_context('fork').Pool(int(os.environ.get('JOBS', 10))) as p:
            for l in p.imap(one, J): print(l, flush=True)
