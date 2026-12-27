# SPDX-License-Identifier: MIT
"""Hind legs of another shape, out of one small file: where their joints lie at rest, how long thigh, shin and foot are, how high the hips stand, what of the foot touches the ground. With LEGSHAPE=<file> every script here stands on those legs; without it nothing changes.
legshape.py take <folder of the shapes> <A, B or C> <out.json>: from the modeller's <v>-joints.json (joints, claws, sole, stance) and <v>-footskin.json
legshape.py today <out.json>: today's legs written the same way, to see that nothing changes when they come out of a file
legshape.py says <file.json ...>: what lies in such files, or in <v>-joints.json"""
import json, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
A = np.asarray
HERE = os.path.dirname(os.path.abspath(__file__))
STANDS, HIPS = 2.105, 2.797                                                                 # metres of her model: how high the hip joint is in the mod's `stand`, from which the modeller counts, and in heavy.py's
LEG = 1.158, 1.348, .974                                                                    # today's thigh, shin, foot down to the ball
TOES = [f'toe{a}_{j}_L' for a in (1, 2, 3, 4) for j in (1, 2, 3)]
NOW = json.load(open(os.environ['LEGSHAPE'])) if os.environ.get('LEGSHAPE') else None
LONG = sum(NOW['L']) / sum(LEG) if NOW else 1.                                              # how long the whole leg is, and the foot alone, against today's
FOOT = NOW['L'][2] / LEG[2] if NOW else 1.
RISE = NOW['hips'] - HIPS if NOW else 0.                                                    # so much higher her hips stand on them


def wear(c):
    """The skeleton gets these legs: joints, lengths, tips, on both sides."""
    if NOW is None: return c
    r, Z = c.rig, c.size; J = {k: A(v, float) / Z for k, v in NOW['J'].items()}; ball = A(NOW['Ba'], float) / Z; nxt = {'thigh_L': J['lower_leg_L'], 'lower_leg_L': J['hind_foot_L'], 'hind_foot_L': ball, **{f'toe{a}_{j}_L': J[f'toe{a}_{j + 1}_L'] for a in (1, 2, 3, 4) for j in (1, 2)}}
    for k, v in J.items():
        i = r.i(k); tip = nxt[k] if k in nxt else v + A(NOW['claws'][k], float) / Z if k in NOW.get('claws', {}) else r.tip[i] + v - r.head[i]
        for s, n in ((1, k), (-1, k[:-1] + 'R')): m = r.i(n); f = A((s, 1, 1.)); r.head[m], r.tip[m] = v * f, tip * f
    c.q = dict(c.q, leg=tuple(v / Z for v in NOW['L'])); r.sink = NOW['g'] / Z; return c


# what the skin and the claws of a shape bear, tried by the modeller (A: 26 December). bends: degrees from one bone to the next, foot to toe first, [opened, closed] for the front toes, then for the hind one; near: thigh and shin together, the ankle's distance from the hip as a part of both, never less (.42 is a knee of 50 degrees); fold: what a step over the ground may use of it (.50 is 60 degrees)
BEARS = dict(A=dict(bends=[[[25, 32], [16, 35], [17, 25]], [[14, 36], [12, 22], [12, 26]]], near=.45, fold=.50))


def take(folder, v, out):
    d = json.load(open(f'{folder}/{v}-joints.json')); s = {k: p for k, p in json.load(open(f'{folder}/{v}-footskin.json'))['points'].items() if k.endswith('_L')}; J, st = d['J'], d['stand']; assert set(s) == {'hind_foot_L', *TOES}
    claws = {k: (A(c['tip']) - J[k]).tolist() for k, c in d['claws'].items()}; far = max(np.linalg.norm(A(s[k]) - claws[k], axis=1).min() for k in claws); assert far < .02, f'the claws of the skin are not those of the joints: {far:.3f} m'
    json.dump(dict(name=v, J=J, Ba=d['Ba'], L=d['L'], g=d['sole']['stand'], hips=STANDS + st['lift'], ball=d['Ba'][1] - d['sole']['stand'], heel=st['pitch'], feet=st['feet'], skin=s, claws=claws, **BEARS[v]), open(out, 'w')); says(out)


def today(out):
    import show; c = show.dragon(); r, Z, q = c.rig, c.size, c.q; s = {k: v for k, v in json.load(open(f'{HERE}/footskin.json'))['points'].items() if k.endswith('_L')}; J = {k: (A(r.at(k)) * Z).tolist() for k in ('thigh_L', 'lower_leg_L', 'hind_foot_L', *TOES)}
    json.dump(dict(name='today', J=J, g=float(r.sink * Z), Ba=(A(r.tip[r.i('hind_foot_L')]) * Z).tolist(), L=[float(v * Z) for v in q['leg']], hips=HIPS, ball=.14, skin=s, claws={k: (A(r.tip[r.i(k)] - r.at(k)) * Z).tolist() for k in TOES if k.endswith('_3_L')}), open(out, 'w')); says(out)


def says(*files):
    for p in files:
        d = json.load(open(p)); L = d['L']; f = A(d['Ba']) - d['J']['hind_foot_L']; print(f"{d.get('name', os.path.basename(p))}: thigh {L[0]:.2f}, shin {L[1]:.2f}, foot {L[2]:.2f} m, thigh and shin {sum(L[:2]) / sum(LEG[:2]):.2f} of today's; the foot lies {np.degrees(np.arctan2(-f[1], f[2])):.0f} degrees steep at rest; its ball {d['Ba'][1] - d['g']:.2f} m over the sole; hips at rest {d['J']['thigh_L'][1] - d['g']:.2f} m up" + (f", standing {d['hips']:.2f}" if 'hips' in d else ''))


if __name__ == '__main__': dict(take=take, today=today, says=says)[sys.argv[1]](*sys.argv[2:])
