#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""stars.py [--check] [--say] [--poses] : where the painted stars on her wings are while the wings move, in few enough numbers for an effect (blocks/dragon-night.vfx.json, out/dragon/armour/fx/NIGHT.md).

The skin between her fingers hangs on joints that have no slot, so no effect can ride on it. But where it is follows from the joints that have one: for every figure of stars six numbers say it, and each of
the six is a sum over the turns and places of five slots, seen from a sixth, the one it hangs on (whichever of them does best). Learnt from every clip she has with a rider or on the ground, and from poses halfway between two of them.
Writes shaders/night_stars.hlsli (the stars, and what each of the six numbers does to them) and src/Dragon/Show/NightStars.Made.cs (how the six come from the slots). MODELS=folder with dragon.glb and
the clips, else models/. --poses writes tests/WarHorse.Tests/NightStars.poses.json as well: a few poses with the slots and the painted stars in them, which the code has to find again."""
import base64, json, os, re, sys
from pathlib import Path
import numpy as np
sys.path.insert(0, str(Path(__file__).resolve().parent))
from pose import Glb, Clip, Body
ROOT = Path(__file__).resolve().parents[4]; MODELS = Path(os.environ.get('MODELS', ROOT / 'models')); MADE = 0.75          # DragonNumbers.MadeAt
MIRROR = np.diag([-1., 1, 1])                                # the game has x the other way round, a joint's own x too
CLIPS = {'dragon-ride-clips.glb': 1., 'dragon-aim-clips.glb': 1., 'dragon-stand-fire-clips.glb': .5, 'dragon-ground-clips.glb': .5}
# slot, joint: on her left; her right has the same joints
SIDES = {'L': [('Generic14', 'wing_finger3_2_L'), ('Chest', 'spine_004'), ('HandL', 'wing_forearm_L'), ('HandPalmL', 'wing_finger1_3_L'), ('Generic12', 'wing_finger2_3_L'), ('Generic18', 'wing_finger4_2_L')],
         'R': [('Generic15', 'wing_finger3_2_R'), ('Chest', 'spine_004'), ('HandR', 'wing_forearm_R'), ('HandPalmR', 'wing_finger1_3_R'), ('Generic13', 'wing_finger2_3_R'), ('Generic19', 'wing_finger4_2_R')]}
# From the tips of her wings inwards, left and right in turn: so they light up. Then the way of the shooting star, along the first finger of each wing.
FIGURES = [('croc', 'L'), ('dragon', 'R'), ('turtle', 'L'), ('leopard', 'R'), ('fox', 'L'), ('scorpion', 'R'), ('pegasus', 'L'), ('horse', 'R'), ('shoots_left', 'L'), ('shoots_right', 'R')]
NUMBERS, WAY = 6, 9

def poses(body):
    out, weight, name = [], [], []; locals_ = []
    for f, w in CLIPS.items():
        g = Glb(MODELS / f)
        for a in g.j['animations']:
            if a['name'].startswith('aim_'): continue        # laid over others
            c = Clip(g, a['name'])
            for t in np.linspace(0, c.length, 9)[:-1]: locals_.append(c.at(t)); out.append(body.world(locals_[-1])); weight.append(w); name.append(a['name'])
    r = np.random.default_rng(7)
    for _ in range(500):                                     # the game goes over from one clip to the next
        i, k = r.integers(len(locals_), size=2); q = {}
        for key, v in locals_[i].items():
            u = locals_[k].get(key, v); m = v + (u if key[1] != 'rotation' or np.dot(u, v) >= 0 else -u); q[key] = m / np.linalg.norm(m) if key[1] == 'rotation' else m / 2
        out.append(body.world(q)); weight.append(.4); name.append(f'{name[i]}+{name[k]}')
    return np.array(out), np.array(weight), name

def in_game(M):                                              # a joint as its slot shows it: turned and moved, no size, x mirrored, in the metres of the game
    u, _, v = np.linalg.svd(M[:, :3, :3]); out = np.zeros_like(M); out[:, 3, 3] = 1; out[:, :3, :3] = MIRROR @ (u @ v) @ MIRROR; out[:, :3, 3] = M[:, :3, 3] @ MIRROR * MADE; return out

def way(body, side):
    """The first finger from the wrist to its tip, a little over the bone: nine places, each on the joint it lies on."""
    J = [f'wing_finger1_{i}_{side}' for i in (1, 2, 3, 4)]; g = body.g; tip = 0.
    for p in g.j['meshes'][0]['primitives']:
        a = p['attributes']; on = np.array([body.id[J[3]] == g.j['skins'][0]['joints'][k] for k in range(len(g.j['skins'][0]['joints']))]); w = (g.get(a['WEIGHTS_0']) * on[g.get(a['JOINTS_0']).astype(int)]).sum(1)
        if (w > .5).any(): q = np.c_[g.get(a['POSITION'])[w > .5], np.ones((w > .5).sum())] @ body.inv[body.id[J[3]]].T; tip = max(tip, float(np.abs(q[:, 0]).max()))
    long = [abs(float(body.nodes[body.id[j]]['translation'][0])) for j in J[1:]] + [tip]; ends = np.cumsum([0] + long); out = []
    for t in np.linspace(.02, .995, WAY) * ends[-1]:
        i = min(int(np.searchsorted(ends, t, 'right') - 1), 3); sign = 1. if i == 3 else np.sign(body.nodes[body.id[J[i + 1]]]['translation'][0]); out.append((J[i], [sign * (t - ends[i]), .16 * (1 - t / ends[-1]) + .05, 0]))
    return out

def sickle(body):
    """The moon behind the seat (night.py, moon): nine places along the middle of it and how broad it is there, on the joint of the seat."""
    low, belly, wide, lean, z, y0 = .26, .30, 1.14, .25, 2.31, 5.801; t = np.linspace(-.93, .93, 9) * np.pi / 2; top = low - belly + wide; y = np.stack([top - wide * np.cos(t), top - (top - low) * np.cos(t)], 1)
    P = np.stack([wide * np.sin(t), y.mean(1) - (low - belly), .10 * np.sin(t) ** 2], 1); P = np.stack([P[:, 0], P[:, 1] * np.cos(lean) + P[:, 2] * np.sin(lean), P[:, 2] * np.cos(lean) - P[:, 1] * np.sin(lean)], 1) + [0, y0 + low - belly, z]
    J = in_game(body.rest[body.id['neck_005']][None])[0]; return np.c_[(P @ MIRROR * MADE - J[:3, 3]) @ J[:3, :3], (y[:, 1] - y[:, 0]) * MADE]

def learn(F, Y, w, lam=1e-4):
    m, s = F.mean(0), F.std(0) + .02; G = np.c_[np.ones(len(F)), (F - m) / s]; L = lam * np.eye(G.shape[1]) * len(F); L[0, 0] = 0; C = np.linalg.solve(G.T @ (w[:, None] * G) + L, G.T @ (w[:, None] * Y))
    C = np.concatenate([C[:1] - (m / s) @ C[1:], C[1:] / s[:, None]]); mean = np.average(np.c_[np.ones(len(F)), F] @ C, axis=0, weights=w)          # Y = [1, F] C
    fit = (np.c_[np.ones(len(F)), F] @ C - mean) * np.sqrt(w)[:, None]; V = np.linalg.svd(fit, full_matrices=False)[2][:NUMBERS]; big = np.abs(V).max(1); V = V / big[:, None]          # the greatest move of a star is 1 for a number of 1 metre
    T = C @ np.linalg.pinv(V); T[0] -= mean @ np.linalg.pinv(V); return mean, V, T.T

def snorm(v, wide, off=0.):
    q = np.clip(np.round((np.asarray(v) - off) / wide * 511), -511, 511).astype(int) + 512; return int(q[0] | q[1] << 10 | q[2] << 20)

def quat(m):                                                 # x, y, z, w
    v = np.linalg.eigh(np.array([[m[0, 0] - m[1, 1] - m[2, 2], 0, 0, 0], [m[1, 0] + m[0, 1], m[1, 1] - m[0, 0] - m[2, 2], 0, 0], [m[2, 0] + m[0, 2], m[2, 1] + m[1, 2], m[2, 2] - m[0, 0] - m[1, 1], 0], [m[2, 1] - m[1, 2], m[0, 2] - m[2, 0], m[1, 0] - m[0, 1], m[0, 0] + m[1, 1] + m[2, 2]]]))[1][:, -1]; return v

def some_poses(B, stars):
    """She as the game shows her, somewhere in the world, turned and in two sizes: what the code is told of the slots, and where the painted stars are then."""
    out = []
    for i, (f, clip, t, yaw, size) in enumerate([('ride', 'ride_glide', .4, .7, 1.), ('ride', 'ride_beat', .3, -2.1, 1.), ('ride', 'ride_beat', .8, 2.9, 1.3), ('ride', 'ride_burst', .2, 0., 1.), ('aim', 'burn_hover', .5, 1.4, .8), ('ground', 'waits', 1., -.6, 1.)]):
        W = B.world(Clip(Glb(MODELS / f'dragon-{f}-clips.glb'), clip).at(t)); c, s = np.cos(yaw), np.sin(yaw); turn = np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]]); at = np.array([5230.25 + 40 * i, 310.5, -1875.75])
        slots = {}
        for _, J in SIDES.items():
            for name, j in J: q = in_game(W[B.id[j]][None])[0]; slots[name] = [*(at + turn @ q[:3, 3] * size).round(4).tolist(), *quat(turn @ q[:3, :3]).round(6).tolist()]
        where = {}
        for f_, _ in FIGURES[:8]:
            P = np.array([sum(q * (W[B.id[j]] @ B.inv[B.id[j]] @ np.array([*s_['at'], 1]))[:3] for j, q in s_['joints'].items()) / sum(s_['joints'].values()) for s_ in stars[f_]['stars']]); where[f_] = (at + (P @ MIRROR * MADE * size) @ turn.T).round(3).tolist()
        out.append(dict(clip=clip, seconds=t, size=size, slots=slots, stars=where))
    return out

def main():
    B = Body(MODELS / 'dragon.glb'); stars = json.loads((ROOT / 'models/mounts/dragon/armour/night-stars.json').read_text()); M, w, name = poses(B); fam = np.array([sum(map(ord, re.split('_left|_right', n)[0])) % 5 for n in name])
    slot = {j: in_game(M[:, B.id[j]]) for s in SIDES.values() for _, j in s}; head, one, two, top, lines, cs, preview = [], [], [], [], [], [], {}; first = far = 0; missing = None
    for n, (f, side) in enumerate(FIGURES):
        if f in stars:
            S = stars[f]['stars']; P = np.array([sum(q * (M[:, B.id[j]] @ B.inv[B.id[j]] @ np.array([*s['at'], 1]))[:, :3] for j, q in s['joints'].items()) / sum(s['joints'].values()) for s in S]); at = np.array([s['at'] for s in S]); L = stars[f]['lines']
            # From the star nearest to the tip of the wing along the lines, by their length; what no line reaches comes by the way the bird flies.
            begin = int(np.abs(at[:, 0]).argmax()); D = np.full(len(S), np.inf); D[begin] = 0
            for _ in S:
                for a, b in L: d = np.linalg.norm(at[a] - at[b]); D[a], D[b] = min(D[a], D[b] + d), min(D[b], D[a] + d)
            D = np.where(np.isfinite(D), D, np.linalg.norm(at - at[begin], axis=1)); D /= D.max()
            joins = np.bincount(np.array(L).ravel(), minlength=len(S)); r = np.random.default_rng(100 + n); bright = np.clip(.35 + .16 * joins + .35 * r.random(len(S)), 0, 1); bright = bright / bright.max()
            ranks = np.argsort(np.argsort(-bright + np.array([9. * bool(s.get('missing')) for s in S])))
            kind = [(round(d * 255), round(b * 255), int(k), int(bool(s.get('missing')))) for d, b, k, s in zip(D, bright, ranks, S)]
        else:
            nodes = way(B, side); P = np.array([(M[:, B.id[j]] @ np.array([*v, 1]))[:, :3] for j, v in nodes]); L = []; kind = [(round(i / (WAY - 1) * 255), 255, i, 0) for i in range(WAY)]
        P = P @ MIRROR * MADE; tries = []
        for A in SIDES[side]:
            order = [A] + [x for x in SIDES[side] if x != A]; inv = np.linalg.inv(slot[A[1]]); Q = (np.einsum('pij,spj->psi', inv[:, :3, :3], P) + inv[:, None, :3, 3]).reshape(len(M), -1); F = np.concatenate([(inv @ slot[j])[:, :3, :].reshape(len(M), -1) for _, j in order[1:]], 1)
            mean, V, T = learn(F, Q, w); e = np.linalg.norm((mean + (np.c_[np.ones(len(M)), F] @ T.T) @ V - Q).reshape(len(M), -1, 3), axis=2); tries.append((float((np.sqrt((np.minimum(e, .5) ** 2).mean(1)) * w).sum()), order, Q, F))
        _, order, Q, F = min(tries, key=lambda x: x[0])
        if '--say' in sys.argv:
            e = np.zeros((len(M), len(P)))
            for k in range(5):
                t = fam == k; mean, V, T = learn(F[~t], Q[~t], w[~t]); e[t] = np.linalg.norm((mean + (np.c_[np.ones(t.sum()), F[t]] @ T.T) @ V - Q[t]).reshape(t.sum(), -1, 3), axis=2)
            open_ = np.array([n.startswith(('ride_', 'burn_')) and '+' not in n for n in name]); print(f'{f:13s} on {order[0][1]:18s} clips it has not seen, riding: mean {e[open_].mean() * 100:.1f} cm, 95 of 100 under {np.quantile(e[open_], .95) * 100:.1f}, worst {e[open_].max() * 100:.0f}', end='   ')
        mean, V, T = learn(F, Q, w); score = np.c_[np.ones(len(M)), F] @ T.T; e = np.linalg.norm((mean + score @ V - Q).reshape(len(M), -1, 3), axis=2)
        if '--say' in sys.argv: print(f'all: mean {e.mean() * 100:.1f} cm, 95 of 100 under {np.quantile(e, .95) * 100:.1f}, worst {e.max() * 100:.0f} ({name[e.max(1).argmax()]})')
        most = np.abs(score).max(0) * 1.1; c = mean.reshape(-1, 3); middle = (c.min(0) + c.max(0)) / 2; wide = float(np.abs(c - middle).max()) * 1.001
        head.append((*middle, wide)); table = [[snorm(p, wide, middle)] + [snorm(V[k].reshape(-1, 3)[i], 1.) for k in range(NUMBERS)] for i, p in enumerate(c)]
        one += [t[:4] for t in table]; two += [t[4:] + [d | b << 8 | m << 24] for t, (d, b, _, m) in zip(table, kind)]; best = {k: i for i, (_, _, k, _) in enumerate(kind)}; top.append(sum(best[k] << 8 * k for k in range(4)))
        lost = next((i for i, k in enumerate(kind) if k[3]), None); missing = missing if lost is None else lost; lines += [a | b << 8 for a, b in L]; preview[f] = (first, len(c), far, len(L)); first += len(c); far += len(L)
        blob = base64.b64encode(np.concatenate([most, T.ravel()]).astype('<f4').tobytes()).decode(); cs.append(f'        new("{f}", {n}, [{", ".join("Slot." + s for s, _ in order)}], [{", ".join(str(best[k]) for k in range(6))}],\n            "{blob}"),')
    F1 = lambda v: f'{v:.4f}f'; rows = lambda v, k: ',\n    '.join(', '.join(f'{x}u' for x in v[i:i + k]) for i in range(0, len(v), k))
    fours = lambda v: ',\n    '.join(', '.join('uint4(' + ', '.join(f'{x}u' for x in q) + ')' for q in v[i:i + 4]) for i in range(0, len(v), 4))
    hlsl = f'''// Made by art/dragon/armour/fx/stars.py: don't change it here. The stars on her wings, as seen from the slot each figure hangs on, in the metres of the game.
static const uint Figures = {len(FIGURES)}u, Numbers = {NUMBERS}u, WayPoints = {WAY}u;
// {", ".join(f"{i} {f}" for i, (f, _) in enumerate(FIGURES))}: the middle and how far from it the farthest star is
static const float4 Middle[{len(FIGURES)}] = {{ {", ".join("float4(" + ", ".join(map(F1, h)) + ")" for h in head)} }};
// first star, how many, first line, how many
static const uint4 Of[{len(FIGURES)}] = {{ {", ".join("uint4(" + ", ".join(f"{x}u" for x in preview[f]) + ")" for f, _ in FIGURES)} }};
// The four brightest stars of each figure, a byte each; and which one is missing in the dragon
static const uint Top[{len(top)}] = {{ {", ".join(f"{t}u" for t in top)} }};
static const uint Lost = {missing}u;
// Of each star: where it is, then what each of the six numbers adds to it, three times ten bits each; last when its turn comes along the lines, 0 to 255, how bright it is, and 1 on top if it is the missing one.
// Two reads and no loop: every read brings a copy of its table along, and Kiln stops a loop after a few passes.
static const uint4 StarA[{len(one)}] = {{
    {fours(one)} }};
static const uint4 StarB[{len(two)}] = {{
    {fours(two)} }};
// The moon behind the seat, seen from the joint the seat is on: along the middle of it from horn to horn, and how broad it is there
static const float4 Moon[9] = {{ {", ".join("float4(" + ", ".join(map(F1, m)) + ")" for m in sickle(B))} }};
// Of each line: the two stars it joins
static const uint Line[{len(lines)}] = {{
    {rows(lines, 20)} }};
'''
    code = f'''// Made by art/dragon/armour/fx/stars.py: don't change it here.
using Kiln;

namespace WarHorse;

internal static partial class NightStars
{{
    private static NightFigure[] Made() =>
    [
{chr(10).join(cs)}
    ];
}}
'''
    if '--poses' in sys.argv: (ROOT / 'tests/WarHorse.Tests/NightStars.poses.json').write_text('{"about": "Made by art/dragon/armour/fx/stars.py --poses", "poses": [\n' + ',\n'.join(json.dumps(p, separators=(',', ':')) for p in some_poses(B, stars)) + '\n]}\n')
    bad = False
    for path, text in ((ROOT / 'shaders/night_stars.hlsli', hlsl), (ROOT / 'src/Dragon/Show/NightStars.Made.cs', code)):
        if '--check' in sys.argv: bad |= not path.exists() or path.read_text() != text
        else: path.write_text(text); print(path.relative_to(ROOT), len(text))
    if bad: sys.exit('shaders/night_stars.hlsli or NightStars.Made.cs is not what stars.py makes')
if __name__ == '__main__': main()
