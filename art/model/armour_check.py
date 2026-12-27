"""Does the armour go through anything, in any clip? blender -b <armour>.blend --python armour_check.py -- <clips folder> <out.json> [samples] [clip,...] [figure folder]
The clips are KIT/data/clips (*.npz: how far each joint has moved from the bind pose). One with W has a rider, who is KIT/figure.py's own figure.

  bend    a hard piece that doesn't move as one solid (mm)
  coat    coat that was under armour or tack and comes out through it (% of the covered points, mm); 'standing' = it is out already when the horse stands
  soft    the armour's soft pieces coming out through its hard ones (%, mm)
  sunk    armour that a leg or the neck has gone into, more than it does when the horse stands (%, mm)
  tack    saddle, stirrups, bridle that the armour swallows and that are free when it stands (%)
  reins   reins hidden under the armour, mane or coat (%)
  rider   armour inside the rider (%, mm); what is loose may touch, not run through
  pierce  the one piece that is worst off: how much of it is more than 3 cm inside the rider (%). A small spike through the rider is lost in the other numbers, not here
  view    how much of the way ahead the armour hides in the picture of the player's camera (%), 6 degrees to both sides of the middle: a wall there is wrong, horns and a halo are fine
Parts marked loose (fur, plumes, fringe) may mingle with coat, tack and reins: only 'soft', 'rider' and 'view' look at them. Nothing here minds how tall, wide or far off the body a thing is.
At rest: how much of the eyes and ears is covered, how high things stand over the poll, how low the hem hangs, and what the rider sees over the head."""
import glob
import json
import os
import sys

sys.dont_write_bytecode = True; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import armour_float
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

C = np.array([[1, 0, 0, 0], [0, 0, -1, 0], [0, 1, 0, 0], [0, 0, 0, 1.]])
LIMIT = dict(bend=36, coat=1.0, soft=1.0, sunk=1.0, tack=2.0, reins=7.0, rider=1.0, pierce=10.0, view=20.0)          # today's armour stays below all of these: see KIT/README.md
MM = dict(coat=45, soft=45, sunk=60, rider=30)
# The saddle camera of the mod (src/SaddleCamera.cs, SaddlePolicy.CameraBounds, Kiln's BodyFraming.Orbit): 7.80 m from a point 1.65 m over the horse's feet. The player turns it freely; 12 degrees down is our guess at how they hold it.
CAM = Vector((0, 7.80 * np.cos(np.radians(12)), 1.65 + 7.80 * np.sin(np.radians(12))))
RAYS = [Vector((np.sin(a) * np.cos(e), -np.cos(a) * np.cos(e), np.sin(e))) for a in np.radians(np.linspace(-6, 6, 25)) for e in np.radians(np.linspace(-9, 2, 23))]          # from the ground some 13 m ahead to just over the horizon
SIX = [Vector(v) for v in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1))]
SMALL = ('_riv', 'rivets', '_edge', '_top', '_side', 'bead', 'cord')          # trims follow their plate, they aren't measured for bending


def main():
    a = sys.argv[sys.argv.index('--') + 1:]; ns = int(a[2]) if len(a) > 2 else 6; files = {os.path.basename(p)[:-4]: p for p in sorted(glob.glob(a[0] + '/*.npz'))}; only = [c for c in (a[3].split(',') if len(a) > 3 and a[3] != '-' else files) if c in files]; fig = None
    if len(a) > 4:
        sys.path.insert(0, os.path.join(a[4], '..', '..')); import figure; fig = figure.Figure(a[4])
    rig = bpy.data.objects['WH_Rig']; bn = [b.name for b in rig.data.bones]; ix = {n: i for i, n in enumerate(bn)}; S = {}
    for o in bpy.data.objects:
        if o.type != 'MESH' or not (o.name.startswith('T_') or o.name in ('WH_Body', 'WH_Hair')) or not len(o.data.polygons):
            continue
        me = o.data; n = len(me.vertices); P = np.empty(n * 3); me.vertices.foreach_get('co', P); N = np.empty(n * 3); me.vertices.foreach_get('normal', N); W = np.zeros((n, len(bn))); g = [ix.get(v.name) for v in o.vertex_groups]
        for v in me.vertices:
            for q in v.groups:
                if g[q.group] is not None:
                    W[v.index, g[q.group]] = q.weight
        W /= np.maximum(W.sum(1, keepdims=True), 1e-9); use = np.nonzero(W.any(0))[0]
        S[o.name] = dict(P=P.reshape(-1, 3), N=N.reshape(-1, 3), W=W[:, use], use=use, F=[tuple(p.vertices) for p in me.polygons], mi=np.array([p.material_index for p in me.polygons]), slots=[s.material.name.split('.')[0] for s in o.material_slots], own=o.get('group') == 'armour', loose=bool(o.get('loose')), rooted=bool(o.get('rooted')), wings=o.get('wings', ''), hard=bool(o.get('hard')), top=[bn[use[k]] for k in W[:, use].argmax(1)])
    B = S['WH_Body']; own = [k for k in S if S[k]['own']]; hard = [k for k in own if S[k]['hard']]; soft = [k for k in own if not S[k]['hard']]; gear = [k for k in S if k.startswith('T_') and not S[k]['own']]; reins = [k for k in gear if k.startswith('T_reins')]
    loose = ('T_reins', 'T_rein_studs', 'T_stirrup', 'T_leathers', 'T_bit', 'T_shank', 'T_headstall', 'T_buckle', 'T_boss'); firm = [k for k in own if not S[k]['loose']]; cover = [k for k in firm if not S[k]['rooted']]; lid = [k for k in cover + gear if not k.startswith(loose)]; vis = [k for k in gear if not k.startswith(('T_reins', 'T_rein_studs', 'T_pad', 'T_girth', 'T_flap', 'T_leathers'))]
    print('PARTS', len(hard), 'hard', len(soft), 'soft', len(gear), 'tack')

    def skin(s, M):
        T = np.einsum('vb,bij->vij', s['W'], M[s['use']]); N = np.einsum('vij,vj->vi', T[:, :3, :3], s['N']); return np.einsum('vij,vj->vi', T[:, :3, :3], s['P']) + T[:, :3, 3], N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)

    def tree(names, Q):
        V, F, n = [], [], 0
        for k in names:
            V.append(Q[k][0]); F += [tuple(i + n for i in f) for f in S[k]['F']]; n += len(Q[k][0])
        return BVHTree.FromPolygons(np.concatenate(V).tolist(), F) if V else None

    def cast(t, p, n, d, lift=.001):
        p, n = Vector(p), Vector(n); return t.ray_cast(p + n * lift, n, d) if t else (None,) * 4

    def lies(a, b):
        """Does the piece lie along the coat there, as a plate or cloth does? A horn that grows out of the head stands across it, and that is no fault."""
        return abs(float(np.dot(a, b))) > .5

    def points(names, most, seed=1):
        L = [(k, i) for k in names for i in range(len(S[k]['P']))]; r = np.random.default_rng(seed); return [L[i] for i in sorted(r.choice(len(L), min(most, len(L)), replace=False))] if L else []

    def into(t, p, reach):
        """How deep p is inside a closed body, in metres; 0 outside."""
        p = Vector(p); h = t.find_nearest(p, reach)
        if h[0] is None or (p - h[0]).dot(h[1]) >= 0:
            return 0.
        if h[3] > .02:                                # far from the skin the nearest point alone can lie (at the rim of the mouth, at a sharp fold): from inside, the skin is seen from behind on most sides
            n = sum(q[0] is not None and q[1].dot(d) > 0 for d in SIX for q in (t.ray_cast(p, d, 2.),))
            if n < 4:
                return 0.
        return h[3]
    def ahead_of(to_all, *front):
        """The rays from the player's camera to the way ahead that meet the armour before the rider or the horse."""
        bad = []
        for d in RAYS:
            h = to_all.ray_cast(CAM, d) if to_all else (None,) * 4
            if h[0] is not None and all((q := x.ray_cast(CAM, d))[0] is None or q[3] > h[3] for x in front):
                bad.append((0., PART(to_all, h[2]), [round(v, 2) for v in h[0]], ''))
        return bad

    def PART(_, face):
        for k in own:
            face -= len(S[k]['F'])
            if face < 0:
                return k[2:]
    I = np.eye(4)[None].repeat(len(bn), 0); Q0 = {k: skin(S[k], I) for k in S}; coat_ids = [i for i, n in enumerate(B['slots']) if n.startswith('WH_Coat')]; coat = sorted({i for f, m in zip(B['F'], B['mi']) if m in coat_ids for i in f})
    t_lid, t_hard, t_own, t_body = tree(lid, Q0), tree(hard, Q0), tree(firm, Q0), tree(['WH_Body'], Q0); r = np.random.default_rng(3)
    under = [i for i in coat if cast(t_lid, *[q[i] for q in Q0['WH_Body']], .10)[0] is not None]; under = sorted(r.choice(under, min(1800, len(under)), replace=False).tolist())
    # a soft piece is open on both sides: its outside is where the horse isn't
    for k in soft:
        P, N = Q0[k]; d = [1 if (h := t_body.find_nearest(Vector(p)))[0] is None or (Vector(p) - h[0]).dot(Vector(n)) >= 0 else -1 for p, n in zip(P, N)]; S[k]['N'] = S[k]['N'] * np.array(d)[:, None]; Q0[k] = skin(S[k], I)
    lined = [(k, i) for k, i in points(soft, 4000) if cast(t_hard, Q0[k][0][i], Q0[k][1][i], .10)[0] is not None][:1400]
    mine = points(firm, 2600); fluff = points([k for k in own if S[k]['loose']], 1200); deep0 = [into(t_body, Q0[k][0][i], .15) for k, i in mine]; pins = {k: [int(i) for i in np.linspace(0, len(S[k]['P']) - 1, min(24, len(S[k]['P']))).astype(int)] for k in firm if len(S[k]['P']) >= 8 and not any(s in k for s in SMALL)}; seen = [(k, i) for k, i in points(vis, 1500) if cast(t_own, Q0[k][0][i], Q0[k][1][i], .08)[0] is None]
    line = [(k, i) for k in reins for i in range(len(S[k]['P'])) if Q0[k][1][i] @ [np.sign(Q0[k][0][i][0]), 0, .3] > .5]
    # at rest
    rest = {}; P, N = Q0['WH_Body']
    for name, pick in (('eyes', [i for f, m in zip(B['F'], B['mi']) if B['slots'][m].startswith('WH_Eye') for i in f]), ('ears', [i for i in coat if B['top'][i].startswith('ear_')])):
        pick = sorted(set(pick)); rest[name + ' covered %'] = round(100 * sum(cast(t_own, P[i], N[i], .15)[0] is not None for i in pick) / max(1, len(pick)), 1)
    A = np.concatenate([Q0[k][0] for k in own]) if own else np.zeros((1, 3)); head = A[A[:, 1] < -1.40]; rest.update({'over the poll cm': round(100 * float((head[:, 2].max() if len(head) else 2.522) - 2.522), 1), 'lowest cm': round(100 * float(A[:, 2].min()), 1), 'half width cm': round(100 * float(np.abs(A[:, 0]).max()), 1)})
    rows, bends = [], {}; inside = lambda P: (np.abs(P[:, 0]) > .14) & (P[:, 1] > -1.02) & (P[:, 1] < -.55) & (P[:, 2] > np.interp(-P[:, 1], (.55, .66, .76, .86, .95, 1.03), (1.76, 1.77, 1.79, 1.82, 1.85, 1.88))) & (P[:, 2] < 2.08)
    rest['in the wing place, unmarked'] = ', '.join(k[2:] for k in own if not S[k]['wings'] and inside(Q0[k][0]).sum() > 2) or 'nothing'; rest['left off for wings'] = ', '.join(k[2:] for k in own if S[k]['wings'] == 'True') or 'nothing'

    def note(kind, clip, t, bad, total):
        if total:
            w = max(bad, default=(0, '', None, '')); rows.append(dict(kind=kind, clip=clip, t=round(float(t), 2), share=round(100 * len(bad) / max(total, 400), 2), mm=round(1000 * w[0], 1), part=w[1], at=w[2], joint=w[3]))
    where = lambda k, i: (k[2:] if k.startswith('T_') else 'coat', [round(float(v), 2) for v in Q0[k][0][i]], S[k]['top'][i])
    P, N = Q0['WH_Body']; t_cover = tree(cover, Q0); o = [i for i in coat if cast(t_cover, P[i], N[i], .30, .0005)[0] is None and (h := cast(t_cover, P[i], -N[i], .03, 0.))[0] is not None and h[3] > .001 and lies(h[1], N[i])]; b = [(cast(t_cover, P[i], -N[i], .03, 0.)[3], *where('WH_Body', i)) for i in o]          # out already when it stands
    note('coat', 'standing', 0, b, sum(cast(t_cover, P[i], N[i], .10)[0] is not None for i in coat) if a[1].endswith('0.json') else 0)
    for c in only:
        z = np.load(files[c], allow_pickle=True); names, full = (armour_float.moves(z['names'], z['M'], (len(z['M']) - 1) / float(z['fps']), clip=c) if 'turn_head' in bn else ([str(n) for n in z['names']], z['M'])); at = [names.index(n) if n in names else names.index('root') for n in bn]; nf = len(full)
        for t in np.linspace(0, 1, ns, endpoint=c in ('death', 'fall', 'rise')):
            f = round((nf - 1) * t); M = np.einsum('ab,jbc,dc->jad', C, full[f][at].astype(float), C); Q = {k: skin(S[k], M) for k in S}; tl, th, to, tb = tree(lid, Q), tree(hard, Q), tree(firm, Q), tree(['WH_Body'], Q)
            for k in hard:
                if any(s in k for s in SMALL):
                    continue
                X, Y = Q0[k][0], Q[k][0]
                for side in (1, -1):
                    m = X[:, 0] * side >= -1e-6
                    if m.sum() < 8 or (side < 0 and (X[:, 0] > 1e-6).all()):
                        continue
                    x0, y0 = X[m] - X[m].mean(0), Y[m] - Y[m].mean(0); U, _, Vt = np.linalg.svd(x0.T @ y0); R = U @ np.diag([1, 1, np.sign(np.linalg.det(U @ Vt))]) @ Vt; e = 1000 * float(np.linalg.norm(x0 @ R - y0, axis=1).max())
                    if e > bends.get(k, (0,))[0]:
                        bends[k] = (e, c, round(float(t), 2))

            def through(pts, tr):
                bad = []
                for k, i in pts:
                    p, n = Q[k][0][i], Q[k][1][i]
                    if cast(tr, p, n, .30, .0005)[0] is None:
                        h = cast(tr, p, -n, .08, 0.)
                        if h[0] is not None and h[3] > .002 and lies(h[1], n):
                            bad.append((h[3], *where(k, i)))
                return bad
            note('coat', c, t, through([('WH_Body', i) for i in under], tl), len(under)); note('soft', c, t, through(lined, th), len(lined))
            bad = []
            for (k, i), d0 in zip(mine, deep0):
                d = into(tb, Q[k][0][i], .15)
                if d > max(.010, d0 + .006):
                    bad.append((d, *where(k, i)))
            note('sunk', c, t, bad, len(mine)); note('tack', c, t, [(0., *where(k, i)) for k, i in seen if cast(to, Q[k][0][i], Q[k][1][i], .06)[0] is not None], len(seen))
            stuck = []
            tr = tree(firm + ['WH_Body', *(['WH_Hair'] if 'WH_Hair' in S else [])], Q); note('reins', c, t, [(0., *where(k, i)) for k, i in line if cast(tr, Q[k][0][i], Q[k][1][i], .08)[0] is not None], len(line))
            if fig and 'W' in z:
                X = [x @ C[:3, :3].T for x in fig.points(z['W'][f].astype(float))]; F, n = [], 0
                for q, x in zip(fig.parts, X):
                    F.append(q['I'] + n); n += len(x)
                tf = BVHTree.FromPolygons(np.concatenate(X).tolist(), np.concatenate(F).tolist())
                for k, L in pins.items():
                    b = [d for i in L if (d := into(tf, Q[k][0][i], .15)) > .03]; stuck.append((len(b) / len(L), max(b, default=0.), k))
                note('rider', c, t, [(d, *where(k, i)) for k, i in mine if (d := into(tf, Q[k][0][i], .10)) > .010] + [(d, *where(k, i)) for k, i in fluff if (d := into(tf, Q[k][0][i], .12)) > .050], len(mine) + len(fluff))
                note('view', c, t, ahead_of(tree(own, Q), tf, tb), len(RAYS)) if c not in ('saddle_rear', 'saddle_kick') else None
                if c == 'saddle' and f == 0:
                    eye = np.concatenate([x for q, x in zip(fig.parts, X) if q['k'] == 'R_head']).mean(0) + [0, -.10, .03]; ahead = np.concatenate([Q[k][0] for k in own]) - eye if own else np.zeros((0, 3)); ahead = ahead[ahead[:, 1] < -.6]
                    rest['highest seen from the saddle, degrees under the horizon'] = round(float(np.degrees(np.arctan2(-ahead[:, 2], -ahead[:, 1]).min())), 1) if len(ahead) else None
            if stuck:
                q = max(stuck); rows.append(dict(kind='pierce', clip=c, t=round(float(t), 2), share=round(100 * q[0], 1), mm=round(1000 * q[1], 1), part=q[2][2:], at=None, joint=''))
        w = [x for x in rows if x['clip'] == c]; best = {k: max((x for x in w if x['kind'] == k), key=lambda x: x['share'], default=None) for k in LIMIT if k != 'bend'}; print(f'MOVE {c:22s} ' + ' | '.join(f"{k} {v['share']:.1f}% {v['mm']:.0f}mm" for k, v in best.items() if v), flush=True)
    rows += [dict(kind='bend', clip=c, t=t, share=round(e, 1), mm=round(e, 1), part=k[2:], at=None, joint='') for k, (e, c, t) in bends.items()]; json.dump(dict(rest=rest, rows=rows), open(a[1], 'w'))


if __name__ == '__main__':
    main()
