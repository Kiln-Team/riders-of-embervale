# SPDX-License-Identifier: MIT
"""The whole fox as the game could draw it: a thin skin with the fur painted on it along the real strands' directions, and strips of hair (cards) laid along them where it is long.
Runs in Blender (it thins and unfolds the skin):  blender -b --factory-startup --python-exit-code 1 --python light.py -- WORK BUILD VIEW ...
Writes WORK/light.npz (skins with pictures, cards) and WORK/shots.json: every view of whole.py as light-VIEW, and as full-VIEW with all strands for the views named in FULL.
SKIN, EAR, HIDE: triangles of the head, an ear, the body; CARDS: strips. PER, BODY: see whole.py."""
import json
import os
import sys
import time

import bpy
import numpy as np
from mathutils.kdtree import KDTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
work, name, *views = sys.argv[sys.argv.index('--') + 1:]
sys.argv = ['whole.py', work, name, *views]
import whole as wh  # noqa: E402  builds the animal and its strands
import coat  # noqa: E402
import head as H2  # noqa: E402
import skins  # noqa: E402
from coat import unit  # noqa: E402
from head import ramp  # noqa: E402
if wh.COATS:
    import paint  # noqa: E402

SKIN, EAR, HIDE, CARDS = (int(os.environ.get(k, v)) for k, v in (('SKIN', 6400), ('EAR', 600), ('HIDE', 14000), ('CARDS', 8300)))
ATLAS, GAIN = 2048, float(os.environ.get('GAIN', .62))
THIN = float(os.environ.get('THIN', .006))          # how much finer the kept places stay
LID = .080          # the dark line round the eye ends here (coat.at_eye)
FILL = float(os.environ.get('FILL', .95))          # how much of the coat's height the smooth skin fills; the strips lie on it
STRIP = float(os.environ.get('STRIP', 1.10))          # part of a strip's light goes through it: lighter hair on it, so that it matches the painted fur beside it
SMALL = int(os.environ.get('SMALL', 1))          # 2: pictures of half the size, for a quick look
LAYOUT = np.load(os.environ['LAYOUT']) if os.environ.get('LAYOUT') else None          # an earlier light.npz: a further coat for the models made from it
T0 = time.time()
rng = np.random.default_rng(4)
c, q = wh.c, wh.q
X, thick_ = coat.lie(q)
hairC = {k: np.load(f'{work}/whole.{k}.npz')['hair.C'] for k in wh.COATS}          # painted: every strand's colours; the skins and strips take theirs from the strands that end there
dyes = {k: {'iris': np.array(paint.COATS[k]['iris'], 'f4')} for k in wh.COATS}
albedo = lambda v: .92 * np.asarray(v, 'f4') ** float(os.environ.get('LIKE', .76))          # noqa: E731  a hair's own colour -> how light a coat of such hairs looks as one surface


def hair_colour(k, who, t):
    """Coat k: the colour of strands `who` [n] at t [steps] of what one sees of them (0: where they come out of the coat, 1: the tip) -> [n, steps, 3]."""
    C, w = hairC[k][who], np.clip(np.asarray(t) * 2, 0, 2)[None, :, None]
    return albedo(np.where(w < 1, C[:, 2:3] * (1 - w) + C[:, 3:4] * w, C[:, 3:4] * (2 - w) + C[:, 4:5] * (w - 1)))




# ---------------------------------------------------------------------------------------------- the thin skins
def thinned(parts):
    """[(P, F, triangles, keep)] -> one mesh, thinned, unfolded: P, F, UV [triangles, 3, 2]. keep (0 to 1 a corner, or None): where it stays finer."""
    obs = []
    for P_, F_, want, keep in parts:
        used, F_ = np.unique(F_, return_inverse=True)
        P_, F_ = P_[used], F_.reshape(-1, 3)
        for goal in ((want * 4, want) if keep is not None else (want,)):          # first evenly, then sparing the fine places
            me = bpy.data.meshes.new('m')
            me.from_pydata(P_.tolist(), [], F_.tolist())
            ob = bpy.data.objects.new('m', me)
            bpy.context.scene.collection.objects.link(ob)
            m = ob.modifiers.new('d', 'DECIMATE')
            m.use_collapse_triangulate = True
            m.ratio = min(1., goal / len(F_))
            if keep is not None and goal == want:
                g = ob.vertex_groups.new(name='thin')
                tree_ = KDTree(len(used))
                for i, p in enumerate(P0_):
                    tree_.insert(p, i)
                tree_.balance()
                k_ = np.array([keep[used[tree_.find(p)[1]]] for p in P_])
                for i, v_ in enumerate(k_):
                    g.add([i], float(1 - v_), 'REPLACE')
                m.vertex_group, m.vertex_group_factor = 'thin', THIN
            me2 = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
            if goal != want:
                P0_ = P_
                P_ = np.array([v.co[:] for v in me2.vertices])
                F_ = np.array([p.vertices[:] for p in me2.polygons])
                bpy.data.objects.remove(ob)
        ob.modifiers.clear()
        ob.data = me2
        obs.append(ob)
    for ob in bpy.context.scene.objects:
        ob.select_set(ob in obs)
    bpy.context.view_layer.objects.active = obs[0]
    if len(obs) > 1:
        bpy.ops.object.join()
    ob = obs[0]
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.quads_convert_to_tris()
    bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=.003)
    bpy.ops.object.mode_set(mode='OBJECT')
    me = ob.data
    V = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get('co', V)
    I = np.empty(len(me.loops), int)
    me.loops.foreach_get('vertex_index', I)
    U = np.empty(len(me.loops) * 2)
    me.uv_layers.active.data.foreach_get('uv', U)
    bpy.data.objects.remove(ob)
    return V.reshape(-1, 3), I.reshape(-1, 3), U.reshape(-1, 3, 2)


some = rng.permutation(len(X))[:520000]
tree = KDTree(len(some))
for i, p in enumerate(q['root'][some]):
    tree.insert(p, i)
tree.balance()
ends = KDTree(len(some))          # where the strands come to the surface
for i, p in enumerate(X[some, 3]):
    ends.insert(p, i)
ends.balance()


def raster(UV, size):
    """Which triangle owns each texel (-1: none)."""
    own = np.full((size, size), -1, int)
    for t, uv in enumerate(UV * size - .5):
        lo, hi = np.floor(uv.min(0)).astype(int).clip(0, size - 1), np.ceil(uv.max(0)).astype(int).clip(0, size - 1)
        x, y = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1))
        a, b, d = uv
        det = (b[0] - a[0]) * (d[1] - a[1]) - (d[0] - a[0]) * (b[1] - a[1])
        if abs(det) < 1e-9:
            continue
        s = ((x - a[0]) * (d[1] - a[1]) - (d[0] - a[0]) * (y - a[1])) / det
        r = ((b[0] - a[0]) * (y - a[1]) - (x - a[0]) * (b[1] - a[1])) / det
        m = (s > -.02) & (r > -.02) & (s + r < 1.02)
        own[y[m], x[m]] = t
    return own


def islands(G, UV):
    """The piece of the unfolded skin each triangle belongs to."""
    up = np.arange(len(G))

    def top(i):
        while up[i] != i:
            up[i] = up[up[i]]
            i = up[i]
        return i
    seen = {}
    for t in range(len(G)):
        for j in range(3):
            a, b = (G[t, j], *np.round(UV[t, j], 5)), (G[t, (j + 1) % 3], *np.round(UV[t, (j + 1) % 3], 5))
            k = (a, b) if a < b else (b, a)
            if k in seen:
                up[top(t)] = top(seen[k])
            else:
                seen[k] = t
    return np.array([top(t) for t in range(len(G))])


def bleed(A_, have, times=10):          # colour runs on past the edges of the pieces, or the seams show
    A_, have = A_.copy(), have.copy()
    for _ in range(times):
        for ax, by in ((0, 1), (0, -1), (1, 1), (1, -1)):
            at = np.nonzero(~have & np.roll(have, by, ax))          # only the few new places are copied, not the whole picture
            from_ = [(k - by) % A_.shape[ax] if i == ax else k for i, k in enumerate(at)]
            A_[at], have[at] = A_[tuple(from_)], True
    return A_


def soft(A_, times=1):
    for _ in range(times):
        for ax in (0, 1):
            A_ = (np.roll(A_, 1, ax) + 2 * A_ + np.roll(A_, -1, ax)) / 4
    return A_


def bump(H_, k):
    gy, gx = np.gradient(H_)
    n = np.stack([-gx * k, -gy * k, np.ones_like(H_)], -1)
    return n / np.linalg.norm(n, axis=-1, keepdims=True) * .5 + .5


TINT = coat.GREY / coat.GREY.max()


def hollow(P, F, rounds=14):
    """How deep a place lies between its neighbours, in metres: the splits between the toes."""
    i, j, V_ = F.ravel(), F[:, [1, 2, 0]].ravel(), P
    count = np.maximum(np.bincount(i, minlength=len(P)), 1)
    for _ in range(rounds):
        V_ = np.stack([np.bincount(i, V_[j, k], len(P)) for k in range(3)], 1) / count[:, None]
    return ((V_ - P) * coat.normals(P, F)[0]).sum(1)


def fine_normals(Q, Nq, P, F):
    """The thick skin's directions for the thin one's corners, or its triangles show in the light."""
    N, t = coat.normals(P, F)[0], KDTree(len(P))
    for i, p in enumerate(P):
        t.insert(p, i)
    t.balance()
    got = Nq.copy()
    for i, (p, n) in enumerate(zip(Q, Nq)):
        near = [N[j] / (d + .002) for _, j, d in t.find_n(p, 9) if N[j] @ n > .35]
        if near:
            got[i] = np.sum(near, 0)
    return unit(got)


def fur_on(tag, parts, TEX, number, reach_most, face=None, given=None, deep=None, raised=None):
    """One thin skin with the strands' way, length and lift read off the animal and painted into its picture. face: (P, F, D) of the fine head, whose eyes, nose and mouth are asked texel by texel. given: (way, length) at every corner of the only part, already lifted to its undercoat. deep: (P, 0 to 1, which triangles): places painted darker. raised: how far every corner of the parts is lifted, None = by its hair."""
    if LAYOUT is not None and raised is None:          # thinned and laid out, the same skin comes out a little different each time: a further coat is painted on the very skin the model has
        Q, G, UV = LAYOUT[f'{tag}.P'].astype(float), LAYOUT[f'{tag}.F'].astype(int), LAYOUT[f'{tag}.UV'].astype(float)
    else:
        Q, G, UV = thinned(parts)
    if LAYOUT is not None:
        assert np.array_equal(G, LAYOUT[f'{tag}.F']), (tag, 'is not the same skin')
        UV = LAYOUT[f'{tag}.UV'].astype(UV.dtype)
    Nq, _ = coat.normals(Q, G)
    way, long, lift, bare = np.zeros_like(Q), np.zeros(len(Q)), np.zeros(len(Q)), np.ones(len(Q), bool)
    if given:
        dense = KDTree(len(parts[0][0]))
        for i, p in enumerate(parts[0][0]):
            dense.insert(p, i)
        dense.balance()
        k = np.array([dense.find(p)[1] for p in Q])
        way, long, bare = given[0][k], given[1][k], ~bare
    for i, (p, n) in enumerate(zip(Q, Nq) if not given else ()):
        near = [(j, d) for _, j, d in tree.find_n(p, 14) if q['n'][some[j]] @ n > .25 and d < .035]
        if near:
            k = some[[j for j, _ in near]]
            way[i], long[i], lift[i], bare[i] = unit(q['d'][k].mean(0)), q['long'][k].mean(), q['lift'][k].mean(), False
    way = unit(way - Nq * (way * Nq).sum(1, keepdims=True))
    Q0, off = Q.copy(), np.cumsum([0] + [len(p_[0]) for p_ in parts])
    PP_, FF_ = np.concatenate([p_[0] for p_ in parts]), np.concatenate([p_[1] + o_ for p_, o_ in zip(parts, off)])
    if raised is not None:          # the undercoat: long hair doesn't start at the skin
        t_ = KDTree(len(PP_))
        for i, p in enumerate(PP_):
            t_.insert(p, i)
        t_.balance()
        k = np.array([t_.find(p)[1] for p in Q])
        own_ = np.isnan(raised[k, 0])
        Q = Q + np.where(own_[:, None], Nq * (np.minimum(.30 * long * np.clip(lift, 0, 1), .034) * ~bare)[:, None], np.nan_to_num(raised[k]))
        PP_ = PP_ + np.nan_to_num(raised)
        Nq, _ = coat.normals(Q, G)
    Nfine = fine_normals(Q, Nq, PP_, FF_)
    own, isle = raster(UV, TEX), islands(G, UV)
    tri = Q[G]
    area = np.linalg.norm(np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]), axis=1) / 2
    hairy = ~bare[G].all(1)
    bald, exact = np.zeros((TEX, TEX), 'f4'), np.zeros((TEX, TEX, 3), 'f4')          # bald: 0 hair to 1 bare skin
    exact[:] = (.24, .23, .21)
    exacts = {k: np.full((TEX, TEX, 3), .24, 'f4') for k in hairC}
    if face:
        P, F, D = face
        fine = KDTree(len(P))
        for i, p in enumerate(P):
            fine.insert(p, i)
        fine.balance()
        colour_, (Nf, _), hf, gap = skins.colours(c, P, F, D), coat.normals(P, F), H2.headco(c, P), coat.at_eye(c, P)[0]
        bare_fine = (np.linalg.norm(np.stack([np.abs(hf[:, 0]), hf[:, 1] - H2.NOSE[1], hf[:, 2] - H2.NOSE[2]], 1) / np.array([1., .85, .80]), axis=1) < .046) | (coat.mouth_of(D, hf, Nf @ c.hy) > .35) | (gap < .045)
        colour_ = np.where(gap[:, None] < .17, np.array([.24, .23, .21]), colour_)          # the lids' dark line is asked at the texel itself
        colours_ = {}
        for k in hairC:
            base = paint.skin_colours(c, P, Nf, k)
            colours_[k] = np.where(gap[:, None] < .17, base, skins.colours(c, P, F, D, base=base))
        close = (bare_fine | (gap < .16))[np.array([fine.find(p)[1] for p in Q0])]
        yy, xx = np.nonzero((own >= 0) & close[G[np.maximum(own, 0)]].any(-1))
        t_ = own[yy, xx]
        A2, B2, C2 = (UV[t_, j] * TEX - .5 for j in range(3))
        det_ = (B2[:, 0] - A2[:, 0]) * (C2[:, 1] - A2[:, 1]) - (C2[:, 0] - A2[:, 0]) * (B2[:, 1] - A2[:, 1])
        sa = ((xx - A2[:, 0]) * (C2[:, 1] - A2[:, 1]) - (C2[:, 0] - A2[:, 0]) * (yy - A2[:, 1])) / det_
        ra = ((B2[:, 0] - A2[:, 0]) * (yy - A2[:, 1]) - (xx - A2[:, 0]) * (B2[:, 1] - A2[:, 1])) / det_
        where_ = Q0[G[t_, 0]] * (1 - sa - ra)[:, None] + Q0[G[t_, 1]] * sa[:, None] + Q0[G[t_, 2]] * ra[:, None]
        near4 = [fine.find_n(p_, 4) for p_ in where_]
        hit, w4 = np.array([[j for _, j, _ in v] for v in near4]), 1 / (np.array([[d for *_, d in v] for v in near4]) + 5e-4)
        w4 /= w4.sum(1, keepdims=True)
        gap_t = coat.at_eye(c, where_)[0]
        lid = ramp(LID - gap_t, 0, .045)
        bald[yy, xx] = np.maximum((bare_fine[hit] * w4).sum(1) * (gap_t > .17), ramp(LID + .02 - gap_t, 0, .05))
        exact[yy, xx] = (colour_[hit] * w4[..., None]).sum(1) * (1 - lid[:, None]) + np.array([.018, .014, .012]) * lid[:, None]
        for k in hairC:
            exacts[k][yy, xx] = (colours_[k][hit] * w4[..., None]).sum(1) * (1 - lid[:, None]) + np.array([.018, .014, .012]) * lid[:, None]
    naked = bald > .6
    texels = np.count_nonzero(own >= 0)
    print(f'LIGHT {time.time() - T0:.0f} s {tag}: {len(G)} triangles {corners(G, UV)} corners, picture {TEX}, {texels / TEX ** 2:.2f} used, {1000 / np.sqrt(texels / area.sum()):.2f} mm a texel')
    pick = np.searchsorted(np.cumsum(area * hairy), rng.random(number) * (area * hairy).sum()).clip(0, len(G) - 1)
    b = rng.random((number, 2))
    b = np.where(b.sum(1, keepdims=True) > 1, 1 - b, b)
    b = np.c_[1 - b.sum(1), b]
    on = lambda A_: np.einsum('nk,nk...->n...', b, A_[G[pick]])          # noqa: E731
    spot3 = on(Q).astype('f4')          # small locks: the hairs round one lean to it, and one lock is a little lighter, higher than the next
    first = rng.choice(number, number // 70, replace=False)
    locks = KDTree(len(first))
    for i, p in enumerate(spot3[first]):
        locks.insert(p, i)
    locks.balance()
    mine = np.array([locks.find(p)[1] for p in spot3])
    apart_ = np.sqrt((area * hairy).sum() / len(first))
    w3 = unit(on(way) + .10 * rng.normal(size=(number, 3)) + .30 * (spot3[first][mine] - spot3) / apart_)
    lock_ = rng.random(len(first))[mine]
    e1, e2 = tri[pick, 1] - tri[pick, 0], tri[pick, 2] - tri[pick, 0]          # a way on the skin -> a way in the picture
    g11, g12, g22 = (e1 * e1).sum(1), (e1 * e2).sum(1), (e2 * e2).sum(1)
    r1, r2 = (w3 * e1).sum(1), (w3 * e2).sum(1)
    det = np.maximum(g11 * g22 - g12 ** 2, 1e-14)
    s1, s2 = (g22 * r1 - g12 * r2) / det, (g11 * r2 - g12 * r1) / det
    uv0 = np.einsum('nk,nkj->nj', b, UV[pick])
    duv = s1[:, None] * (UV[pick, 1] - UV[pick, 0]) + s2[:, None] * (UV[pick, 2] - UV[pick, 0])
    reach = np.minimum(np.maximum(on(long) * .9, .015), reach_most) * rng.uniform(.7, 1.2, number)
    along0 = rng.random(number)          # the picked place is anywhere on the hair, not its root: else every piece of the picture is thin where hair would come in from its neighbour
    tone, layer, steps = rng.uniform(.84, 1.0, number) * (.95 + .08 * lock_), np.linspace(0, 1, number), 40
    colour, height, painted = np.full((TEX, TEX), .30, 'f4'), np.zeros((TEX, TEX), 'f4'), np.zeros((TEX, TEX), bool)
    dyed = {k: np.full((TEX, TEX, 3), .1, 'f4') for k in hairC}
    if hairC:
        if face:          # an ear is thin: only hair of the same side
            near = np.array([[i for _, i, _ in ends.find_n(p, 5)] for p in spot3])
            same = (q['n'][some[near]] * unit(on(Nq))[:, None]).sum(-1) > .15
            who = some[near[np.arange(number), same.argmax(1)]]
        else:
            who = some[np.array([ends.find(p)[1] for p in spot3])]
    for lo in range(0, number, 50000):
        s = slice(lo, lo + 50000)
        t = np.linspace(0, 1, steps)
        line = uv0[s, None] + duv[s, None] * (reach[s, None] * (t - along0[s, None]))[..., None]
        px = np.floor(line * TEX).astype(int).clip(0, TEX - 1)
        o_ = own[px[..., 1], px[..., 0]]
        ok = (o_ >= 0) & ~naked[px[..., 1], px[..., 0]] & (isle[np.maximum(o_, 0)] == isle[pick[s]][:, None])
        v = tone[s, None] * (.80 + .20 * t ** .7)
        z = .55 * t + .30 * layer[s, None] + .15 * lock_[s, None]
        y_, x_ = px[..., 1][ok], px[..., 0][ok]
        for k in hairC:
            dyed[k][y_, x_] = (hair_colour(k, who[s], t) * (v / .90)[..., None])[ok]
        colour[y_, x_], height[y_, x_], painted[y_, x_] = np.broadcast_to(v, ok.shape)[ok], np.broadcast_to(z, ok.shape)[ok], True
    share = ((own >= 0) & hairy[np.maximum(own, 0)]) | (own < 0)          # wherever hair grows, also where no line happened to pass
    shade = np.ones((TEX, TEX), 'f4')
    if deep:
        t_low = deep[2](Q0[G])
        yy, xx = np.nonzero((own >= 0) & t_low[np.maximum(own, 0)])
        t_ = own[yy, xx]
        A2, B2, C2 = (UV[t_, j] * TEX - .5 for j in range(3))
        det_ = (B2[:, 0] - A2[:, 0]) * (C2[:, 1] - A2[:, 1]) - (C2[:, 0] - A2[:, 0]) * (B2[:, 1] - A2[:, 1])
        sa = ((xx - A2[:, 0]) * (C2[:, 1] - A2[:, 1]) - (C2[:, 0] - A2[:, 0]) * (yy - A2[:, 1])) / det_
        ra = ((B2[:, 0] - A2[:, 0]) * (yy - A2[:, 1]) - (xx - A2[:, 0]) * (B2[:, 1] - A2[:, 1])) / det_
        spot = Q0[G[t_, 0]] * (1 - sa - ra)[:, None] + Q0[G[t_, 1]] * sa[:, None] + Q0[G[t_, 2]] * ra[:, None]
        feet = np.flatnonzero(deep[2](deep[0][:, None]))
        kd = KDTree(len(feet))
        for i, p in enumerate(deep[0][feet]):
            kd.insert(p, i)
        kd.balance()
        shade[yy, xx] = 1 - deep[1][feet[[kd.find(p)[1] for p in spot]]]
        shade = soft(bleed(shade, own >= 0, 4), 2)
        print(f'LIGHT {tag}: {np.count_nonzero(t_low)} triangles in feet or ears, {1 - deep[1].max():.2f} darkest')
    fur_ = soft(bleed(colour, painted, 24), 1)[..., None] * TINT.astype('f4') * GAIN * shade[..., None]
    b_ = np.where(share, bald, 1)[..., None]
    pic = fur_ * (1 - b_) + exact * b_
    for k in hairC:
        f_ = soft(bleed(dyed[k], painted, 24), 1) * shade[..., None]
        dyes[k][f'{tag}.tex'] = np.concatenate([bleed(f_ * (1 - b_) + exacts[k] * b_, own >= 0), np.ones((TEX, TEX, 1), 'f4')], -1).astype('f2')
    assert LAYOUT is None or np.abs(Q - LAYOUT[f'{tag}.P']).max() < 1e-4, (tag, 'does not lie where the kept one lies')
    nrm = bump(np.where(share, soft(bleed(height, painted, 24), 1), .5) * (1 - bald) + .5 * bald, .8)
    return {f'{tag}.P': Q, f'{tag}.F': G, f'{tag}.UV': UV, f'{tag}.N': Nfine, f'{tag}.tex': np.concatenate([bleed(pic, own >= 0), np.ones((TEX, TEX, 1), 'f4')], -1), f'{tag}.nrm': nrm}, len(G), corners(G, UV)


corners = lambda G_, U_: len(np.unique(np.c_[G_.ravel(), np.round(U_.reshape(-1, 2), 5)], axis=0))          # noqa: E731
bpy.ops.wm.read_factory_settings(use_empty=True)
stiff = c.stiff(wh.M0)
eP, eF = stiff.pop('earbowl')
hP, hF, hD = wh.pieces[1]
gap_ = coat.at_eye(c, hP)[0]
bP, bF, _ = wh.got['body']
bF = bF[~wh.inside(bP[bF].mean(1), wh.boxes[0], .016)]
paws = ramp(.20 - bP[:, 1], 0, .06)


def aprons(ks=(1.07, 1.15, 1.30, 1.55, 1.95), n=30):
    """The skin from the ring of the lid out to the face: in the clay there is a gap there down to the ball, which only hair hid."""
    C, f, sl, ul = c.lids
    rb, w = c.eye_at[1], np.arange(n) / n * 2 * np.pi
    t = np.cos(w)
    h = np.where(w <= np.pi, H2.lid_top(t), H2.lid_low(t))
    P = np.concatenate([C + unit(f + sl * np.tan(t * H2.HALF * min(k, 1.7))[:, None] + ul * (h * k)[:, None]) * rb * r for k, r in zip(ks, (1.020, 1.035, 1.045, 1.065, 1.085))])
    a = (np.arange(len(ks) - 1)[:, None] * n + np.arange(n)).ravel()
    b = (np.arange(len(ks) - 1)[:, None] * n + (np.arange(n) + 1) % n).ravel()
    F = np.concatenate([np.stack([a, b, b + n], 1), np.stack([a, b + n, a + n], 1)])
    if (np.cross(P[F[0, 1]] - P[F[0, 0]], P[F[0, 2]] - P[F[0, 0]]) @ f) < 0:
        F = F[:, ::-1]
    return np.concatenate([P, P * (-1, 1, 1)]), np.concatenate([F, F[:, ::-1] + len(P)])


# ---------------------------------------------------------------------------------------------- the coat's outer surface
bN, hN = coat.normals(bP, bF)[0], coat.normals(hP, hF)[0]


def spread(A_, F, times, keep=.3):          # evens a value out over the skin
    i, j, n_ = F.ravel(), F[:, [1, 2, 0]].ravel(), len(A_)
    count = np.maximum(np.bincount(i, minlength=n_), 1)
    A_ = A_.reshape(n_, -1)
    for _ in range(times):
        A_ = keep * A_ + (1 - keep) * np.stack([np.bincount(i, A_[j, k], n_) for k in range(A_.shape[1])], 1) / count[:, None]
    return A_


def coat_top(share=.80, seeds=14000, taken=260000):
    """How high the real coat stands over the skin, at every corner of body and head: the strands' points round a place, the height that `share` of them stay under."""
    AP, AN = np.concatenate([bP, hP]), np.concatenate([bN, hN])
    at = rng.choice(len(AP), seeds, replace=False)
    t = KDTree(seeds)
    for i, p in enumerate(AP[at]):
        t.insert(p, i)
    t.balance()
    k = rng.choice(np.flatnonzero(q['stiff'] > .5), taken, replace=False)
    pts, nk = X[k][:, 2:].reshape(-1, 3), np.repeat(q['n'][k], 3, 0)
    s_ = np.array([t.find(p)[1] for p in pts])
    h = ((pts - AP[at][s_]) * AN[at][s_]).sum(1)
    ok = ((nk * AN[at][s_]).sum(1) > .2) & (h > 0)
    s_, h = s_[ok], h[ok]
    o = np.lexsort((h, s_))
    s_, h = s_[o], h[o]
    count = np.bincount(s_, minlength=seeds)
    begin = np.r_[0, np.cumsum(count)[:-1]]
    top = np.where(count > 4, h[np.minimum(begin + (share * count).astype(int), len(h) - 1)], np.nan)
    out = np.zeros(len(AP))
    for i, (p, n) in enumerate(zip(AP, AN)):
        near = [(top[j], 1 / (d + .003)) for _, j, d in t.find_n(p, 6) if AN[at[j]] @ n > .3 and top[j] == top[j]]
        if near:
            out[i] = sum(a * w for a, w in near) / sum(w for _, w in near)
    return spread(out[:len(bP)], bF, 20)[:, 0], spread(out[len(bP):], hF, 25)[:, 0]


bT, hT = coat_top()
print('LIGHT the coat stands over the skin, m: body', np.percentile(bT, (5, 25, 50, 75, 95)).round(3), 'head', np.percentile(hT, (5, 25, 50, 75, 95)).round(3))
aP, aF = aprons()
# the undercoat: the smooth skin is lifted into the coat, up to FILL of its height, and the tail's thin core grows to nearly its full round shape. What the player sees as volume is this skin
hh_ = H2.headco(c, hP)
calm = ramp(gap_, .07, .26) * (1 - ramp(coat.mouth_of(hD, hh_, hN @ c.hy), .08, .5)) * ramp(np.linalg.norm(np.stack([np.abs(hh_[:, 0]), hh_[:, 1] - H2.NOSE[1], hh_[:, 2] - H2.NOSE[2]], 1), axis=1), .05, .13)          # not at the eyes, the mouth and the nose
hU = spread((FILL * hT * calm)[:, None] * hN, hF, 8)


def filled(P, F, where, rounds=120):
    """Hollows filled up from outside, hills left alone: a coat closes over the crease between a leg and the trunk."""
    P = P.copy()
    for k in range(rounds):
        if k % 12 == 0:
            N = coat.normals(P, F)[0]
        P += N * (np.maximum(((spread(P, F, 1, 0) - P) * N).sum(1), 0) * where)[:, None]
    return P


hU = filled(hP + hU, hF, calm * ramp(.40 - hh_[:, 2], 0, .15)) - hP
bv = wh.bodycoat.fields(c, bP, bN, np.full((len(bP), 12), 9., 'f4'))
nb_ = len(bP)
mean = coat.lie(dict(root=bP, n=bv['N'], d=bv['way'], long=bv['long'], wide=np.full(nb_, .001), lift=bv['lift'], lock=np.zeros(nb_), lead=np.arange(nb_), phase=np.zeros(nb_), stiff=np.ones(nb_), jaw=np.zeros(nb_, int), colour=np.ones((nb_, 3))))[0]
in_tail = (ramp(-bP[:, 2], 1.02, 1.30) * ramp(bP[:, 1], .70, .85))[:, None]
tail_go = mean[:, 3] - mean[:, 0]
up_ = (FILL * bT * (1 - .7 * paws))[:, None] * bN * (1 - in_tail) + (tail_go + bN * (tail_go * bN).sum(1, keepdims=True) * float(os.environ.get('TAIL', .32))) * in_tail
up_ = spread(up_, bF, 25)          # no step where long hair ends, as at the hock, no pits at the tip of the tail
shell = filled(bP + up_, bF, ramp(bP[:, 1], .62, .90))

# the ear's cup is dark under its down
e = c.ear
gv, ga = (g_.ravel() for g_ in np.meshgrid(np.linspace(-.1, 1, 60), np.sin(np.linspace(-1, 1, 41) * np.pi / 2), indexing='ij'))
gp, gn = e['surf'](gv, ga)
cup_t = KDTree(2 * len(gv))
for s_ in (0, 1):          # 0 the inside, 1 the back
    for i, p in enumerate(gp + gn * (e['thick'](gv, ga) * (s_ - .5))[:, None]):
        cup_t.insert(p, i + s_ * len(gv))
cup_t.balance()
at_ = np.array([cup_t.find(p)[1] for p in eP * np.c_[np.sign(eP[:, 0]), np.ones((len(eP), 2))]])
inside_, at_ = at_ < len(gv), at_ % len(gv)
cup = inside_ * ramp(gv[at_], .02, .30) * ramp(1 - np.abs(ga[at_]), .02, .34) * ramp(1 - gv[at_], .02, .16)
none = lambda k: np.zeros(k)          # noqa: E731
z1, n1, k1 = fur_on('pelt', [(hP, hF, SKIN, .9 * ramp(.40 - gap_, 0, .12)), (eP, eF, 2 * EAR, None), (aP, aF, len(aF), None)], 3072 // SMALL, 1100000 // SMALL ** 2, .034, (hP, hF, hD),
                    raised=np.concatenate([hU, np.full((len(eP), 3), np.nan), np.zeros((len(aP), 3))]), deep=(np.concatenate([hP, eP, aP]), np.concatenate([none(len(hP)), float(os.environ.get('CUP', .30 if hairC else .62)) * cup, none(len(aP))]), lambda v: v[..., 1].max(1) > eP[:, 1].min()))
z2, n2, k2 = fur_on('hide', [(shell, bF, HIDE, .92 * paws)], 4096 // SMALL, 1900000 // SMALL ** 2, .060, given=(bv['way'], bv['long']), deep=(shell, .55 * ramp(hollow(bP, bF), .0012, .0055) * paws, lambda v: v[..., 1].max(1) < .26))

# ---------------------------------------------------------------------------------------------- the picture on the cards
FAM = paint.FAMILIES if wh.COATS else ('grey',)
COLS = [(k + a) / len(FAM) for k in range(len(FAM)) for a in (0., .36, .72)] + [1.]          # every family of hair has two full strips and a thin one
STRIPS = list(zip(COLS[:-1], COLS[1:]))
kin = paint.family(c, q, X) if wh.COATS else np.zeros(len(X), int)


def atlas(high=ATLAS):
    """Plush: very many fine hairs of all lengths, hardly drawn together, thinning evenly to nothing at the tip and the sides; nearly one lightness, for the light and shade come from the coat's shape.
    Painted: every hair of a strip is a real strand of its family, black tips and all."""
    across = high * (2 if len(FAM) > 1 else 1) // (1 if len(FAM) > 1 else 2)
    al, co, he = (np.zeros((high, across), 'f4') for _ in range(3))
    whose, how = np.zeros((high, across), np.int64), np.zeros((high, across), 'f4')
    for n_, (u0, u1) in enumerate(STRIPS):
        w, thin = (u1 - u0) * across, n_ % 3 == 2
        count, clumps, shortest = int((1.15 if thin else 2.3) * w), 5 if thin else 7, (.34, .30, .28)[n_ % 3]
        pool = np.flatnonzero((kin == n_ // 3) & (q['long'] > .04) & (q['stiff'] > .5))
        pool = pool if len(pool) else np.arange(len(X))
        if hairC:          # no strand from the edge of its zone, which already has its neighbour's colour
            seen = np.log(next(iter(hairC.values()))[pool, 3].clip(.004))
            off = np.abs(seen - np.median(seen, 0)).max(1)
            pool = pool[off < max(np.quantile(off, .30), .45)]
        cc, cl_ = rng.uniform(.18, .82, clumps), rng.uniform(.86, 1.0, clumps)
        t = np.linspace(0, 1, 2400)
        for k in range(count):
            r = np.clip(rng.normal(.5, .21), .04, .96)          # most hair in the middle: no edge anywhere
            g = int(np.argmin(np.abs(cc - r) + rng.normal(0, .07, clumps)))
            side = abs(r - .5) * 2
            ln = np.clip(cl_[g] * (1 - .42 * side ** 1.5) * (shortest + (1 - shortest) * rng.random() ** .85), .15, .985)
            x = r + (cc[g] - r) * .20 * t ** 1.5 + .020 * np.sin(rng.uniform(0, 6.28) + t * 4) * t + rng.normal(0, .03) * t
            thick = rng.uniform(1.7, 2.7) * (1 - .60 * t ** 1.5)
            v = rng.uniform(.90, 1.0) * (.93 + .07 * t)
            px, py = u0 * across + x.clip(.02, .98) * w, t * ln * (high - 1)
            begin, me_ = .02 + .34 * rng.random() ** .8 * (.60 + .40 * side), pool[rng.integers(len(pool))]          # no edge and no lighter end where a strip begins, or a coat of them looks like feathers
            came = ((t * ln - begin) / .13).clip(0, 1)
            thin_ = (1 - .70 * t ** 3) * came * came * (3 - 2 * came)
            for o in np.arange(-2, 3):
                cover = np.clip(thick / 2 + .5 - np.abs(o + .5 - (px % 1)), 0, 1) * thin_
                m = (cover > .02) & (t * ln > begin)
                X_, Y_ = (np.floor(px[m]) + o).astype(int).clip(0, across - 1), py[m].astype(int)
                a0 = al[Y_, X_]
                co[Y_, X_] = np.where(a0 + cover[m] > 0, co[Y_, X_] * (1 - cover[m]) + v[m] * cover[m], v[m]) if k else v[m]
                top_ = cover[m] > .35
                whose[Y_[top_], X_[top_]], how[Y_[top_], X_[top_]] = me_, np.maximum(t[m][top_], .40)
                al[Y_, X_] = np.maximum(a0, cover[m])
                he[Y_, X_] = he[Y_, X_] * (1 - cover[m]) + (k / count + .15) * cover[m]
    have = al > .05
    col, nrm = np.where(have, np.maximum(co, .80), 0), bump(soft(he), .55).astype('f4')
    for name_ in hairC:
        C, w_ = hairC[name_][whose[have]], (how[have] * 2)[:, None]
        got = np.zeros((high, across, 3), 'f4')
        got[have] = albedo(np.where(w_ < 1, C[:, 2] * (1 - w_) + C[:, 3] * w_, C[:, 3] * (2 - w_) + C[:, 4] * (w_ - 1))) * (col[have] / .92)[:, None] * STRIP
        dyes[name_]['cards.tex'] = np.concatenate([bleed(soft(bleed(got, have, 6)), have, 40), al[..., None]], -1).clip(0, .97).astype('f2')
    return np.concatenate([(bleed(col, have, 40)[..., None] * TINT * GAIN * STRIP), al[..., None]], -1).astype('f4'), nrm


hairs, hairs_n = atlas()

# ---------------------------------------------------------------------------------------------- the cards
O = (X - X[:, :1]) / q['long'][:, None, None]


def around(k_):
    """How the coat lies round one strand: the mean of its neighbours that look the same way."""
    near = [j for _, j, d in tree.find_n(q['root'][k_], 40) if q['n'][some[j]] @ q['n'][k_] > .5]
    return O[some[near]].mean(0) if len(near) > 5 else O[k_]


# the smooth skin the strips lie on, and the way it looks: every strip is lit like the coat under it, not like paper
hullP = np.concatenate([shell, hP + hU])
hullN = np.concatenate([unit(spread(coat.normals(shell, bF)[0], bF, 12)), unit(spread(coat.normals(hP + hU, hF)[0], hF, 16))])
otree = KDTree(len(hullP))
for i, p in enumerate(hullP):
    otree.insert(p, i)
otree.balance()


print(f'LIGHT {time.time() - T0:.0f} s, now the strips')


def on_hull(Pk, nk):
    """-> how high every place is over the smooth skin, and which way the skin looks there."""
    h, N_ = np.zeros(len(Pk)), np.array(nk, float)
    for i, (p, n) in enumerate(zip(Pk, nk)):
        near = [(j, d) for _, j, d in otree.find_n(p, 8) if hullN[j] @ n > -.2]
        if near:
            j, w_ = [j for j, _ in near], np.array([1 / (d + .02) for _, d in near])
            N_[i] = w_ @ hullN[j]
            w_ = w_ ** 3
            h[i] = w_ @ ((p - hullP[j]) * hullN[j]).sum(1) / w_.sum()
    return h, unit(N_)


ear_hair = (q['stiff'] > .2) & (q['stiff'] < .5)
hq = H2.headco(c, q['root'])
tail_ = ramp(-q['root'][:, 2], 1.02, 1.36) * (q['root'][:, 1] > .8)
neck_ = ramp(-hq[:, 2], -.02, .16) * (1 - ear_hair)          # everything behind the cheeks
cand = np.flatnonzero((q['long'] > np.where(neck_ > .5, .034, .055)) & (q['stiff'] > .5))          # the ears have only painted hair and a soft rim
cand = rng.permutation(cand)[:110000]
cl, tl, nk, low = q['long'][cand], tail_[cand], neck_[cand], q['root'][cand, 1]
print('LIGHT hair length where strips can grow, m:', np.percentile(cl, (5, 25, 50, 75, 95)).round(3))
much = np.maximum(ramp(cl, *(float(v) for v in os.environ.get('LONG', '.135 .185').split())), tl)          # 0 the plain coat of back, flanks and legs: short, flat, dense; 1 the long locks of ruff, breast, thigh hem and tail
first_ = np.where(tl > .5, .42, .42 - .12 * much)          # a strip starts where the hair comes out of the smooth skin
reach_ = 1.10 * rng.uniform(.78, 1.25, len(cand)) * (.082 * (1 - much) + np.maximum((1.12 - first_) * cl, .082) * much)
end_ = np.minimum(first_ + reach_ / cl, 2.0)
reach_ = (end_ - first_) * cl
wide = (.050 * (1 - much) + np.clip(.030 + .30 * cl, .055, .110) * much) * np.where((low < .95) & (tl < .5), .80, 1) * np.where(nk < .5, .85, 1)
apart = np.where(tl > .5, .95, 1 - .10 * much) * np.where(nk < .5, .90, 1)


def throw(k):
    """Cards that keep their distance: k times the root of their size."""
    left, got = np.ones(len(cand), bool), []
    R = X[cand, 2].astype('f4')          # measured in the coat, not at the root: the tail's core is thin, its fur is not
    size = (k * apart) ** 2 * wide * reach_
    for i in range(len(cand)):
        if not left[i]:
            continue
        got.append(i)
        left &= ((R - R[i]) ** 2).sum(1) > size[i]
        if len(got) > CARDS * 1.3:
            break
    return np.array(got)


lo, hi = .20, 1.6
for _ in range(9):
    mid = (lo + hi) / 2
    got = throw(mid)
    lo, hi = (mid, hi) if len(got) > CARDS else (lo, mid)
got = throw(hi)
g = cand[got]
m = len(g)
nn = q['n'][g]
C0 = np.stack([.85 * around(k_) + .15 * O[k_] for k_ in g])
far_ = np.concatenate([C0, C0[:, -1:] + (C0[:, -1:] - C0[:, -2:-1]) * 3.5], 1)          # a strand's line, longer than itself
steps_, ts = np.r_[coat.fur.STEPS, 2.05], coat.fur.STEPS
at_ = first_[got][:, None] + (end_ - first_)[got][:, None] * ts
C_ = np.stack([np.stack([np.interp(a, steps_, l_[:, j]) for j in range(3)], 1) for a, l_ in zip(at_, far_)])
C_ = q['root'][g][:, None] + C_ * q['long'][g][:, None, None]
# down onto the smooth skin: it starts a little under it, and its tip stands off by what its place allows
mg, tg = much[got], tl[got]
fin = (rng.random(m) < float(os.environ.get('FIN', .16))) & (mg < .5)          # some stand off a little: the soft edge of the outline
off_ = np.where(fin, rng.uniform(.020, .034, m), rng.uniform(.004, .015, m)) * (1 - mg) + rng.uniform(.018, .055, m) * mg
off_ = off_ * (1 - .65 * tg * ramp(nn[:, 1], -.25, .45))          # on top of the tail they lie down, or one looks under them from the side
endz = shell[:, 2].min()
off_ = off_ + .30 * ramp(endz + .22 - C_[:, -1, 2], 0, .22)          # the tail's tip runs on past the skin
h_, Nh = on_hull(C_.reshape(-1, 3), np.repeat(nn, 5, 0))
h_, Nh = h_.reshape(m, 5), Nh.reshape(m, 5, 3)
floor = np.interp(ts, [0, .18, .5, 1], [-.010, .001, .004, .006]) + rng.uniform(0, .004, m)[:, None]
C_ = C_ + Nh * (np.clip(h_, floor, floor + off_[:, None] * ts ** 1.2) - h_)[..., None]
T = unit(np.gradient(C_, axis=1))
S = unit(np.cross(T, Nh))
B = unit(np.cross(S, T))
edge_ = (tg > .5) & (nn[:, 1] < 0) & (rng.random(m) < .06)
roll = np.radians(np.where(edge_, rng.choice((-1, 1), m) * rng.uniform(30, 60, m), rng.uniform(-7, 7, m)))[:, None, None]
S = S * np.cos(roll) + B * np.sin(roll)
W = (wide[got] * rng.uniform(.85, 1.2, m))[:, None] * np.array([.85, 1.0, 1.08, 1.08, 1.0])
VV = np.stack([C_ - S * W[..., None] / 2, C_ + S * W[..., None] / 2], 2)          # card, step, side
NN = on_hull(VV.reshape(-1, 3), np.repeat(Nh.reshape(-1, 3), 2, 0))[1].reshape(VV.shape)
kin_g = kin[g]
if hairC:          # which colour it has is asked where it is seen, not where it grows: most of what lies there, or it stands out as a patch
    some = rng.choice(np.flatnonzero(q['stiff'] > .5), 200000)
    kt = KDTree(len(some))
    for i, p in enumerate(X[some, 3]):
        kt.insert(p, i)
    kt.balance()
    near_k = np.array([[f_[1] for f_ in kt.find_n(p, 40)] for p in C_[:, 2]])
    votes = np.stack([(kin[some][near_k] == f_).mean(1) for f_ in range(len(FAM))], 1)
    votes[np.arange(m), kin_g] += .12
    kin_g = votes.argmax(1)
    print('LIGHT strips with another colour than their root:', int((kin_g != kin[g]).sum()), 'of', m)
strip = 3 * kin_g + rng.choice(3, m, p=(.38, .38, .24))
beyond = ramp(endz + .30 - C_[:, :, 2], 0, .30)[..., None, None]          # past the end of the tail's skin a strip is lit like the round tail before it
NN = unit(NN * (1 - beyond) + nn[:, None, None] * beyond)

# the ears' rims: short soft hair straight out over the edge
rims, rows_ = [], []
for a_ in (-1., 1.):
    fine_v = np.linspace(-.04, .999, 500)
    p_ = e['surf'](fine_v, np.full(500, a_))[0]
    run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p_, axis=0), axis=1))]
    n_ = int(run[-1] / .0095)
    row = np.arange(n_) % 2          # every other one is the back's black hair, the ones between are the inside's white
    v_ = np.interp((np.arange(n_) + .5) / n_ * run[-1], run, fine_v)
    p0, nb = e['surf'](v_, np.full(n_, a_))
    o1 = unit(p0 - e['surf'](v_, np.full(n_, a_ * .9))[0])
    tip_ = ramp(v_, .86, 1.0)[:, None]
    go = unit(o1 * (.80 - .4 * tip_) + e['X'] * (.62 + .7 * tip_) + rng.normal(0, .05, (n_, 3)) + nb * np.where(row, -.30, .22)[:, None])
    along_ = unit(np.gradient(p0, axis=0))
    ln = np.where(row, .85, 1) * rng.uniform(.026, .038, n_) * (1 + .6 * ramp(.5 - v_, 0, .4))
    side_ = unit(along_ - go * (along_ * go).sum(1, keepdims=True))
    line = p0[:, None] + nb[:, None] * np.where(row, -.004, .005)[:, None, None] - go[:, None] * .014 + go[:, None] * (ln[:, None] * np.array([0, .5, 1.]))[..., None] + nb[:, None] * (rng.normal(0, .005, n_)[:, None] * np.array([.6, .8, 1.]))[..., None]
    wd = .058 * np.array([1, 1.1, 1.0])          # broad, so that they run into each other: narrow ones look like stitches
    pair = np.stack([line - side_[:, None] * wd[None, :, None] / 2, line + side_[:, None] * wd[None, :, None] / 2], 2)
    rows_.append(row)
    rims.append((pair, np.broadcast_to(unit(o1 * .7 + nb * .5)[:, None, None], pair.shape)))
rim_P, rim_N = (np.concatenate([r[i] for r in rims]) for i in (0, 1))
rim_P, rim_N = np.concatenate([rim_P, rim_P * (-1, 1, 1)]), np.concatenate([rim_N, rim_N * (-1, 1, 1)])

dark_ = np.tile(np.concatenate(rows_) == 0, 2)
u = np.array(STRIPS)[np.r_[strip, (np.where(dark_, FAM.index('stocking'), FAM.index('white')) * 3 if wh.COATS else 0) + rng.choice(3, len(rim_P))]]
u = np.where(rng.random(len(u))[:, None] < .5, u, u[:, ::-1])
long_ = reach_[got] > .125          # the others bend little: one step fewer
z, groups = {**z1, **z2}, {}
for name_, what in (('cards', ((VV[~long_][:, [0, 1, 3, 4]], NN[~long_][:, [0, 1, 3, 4]], u[:m][~long_], ts[[0, 1, 3, 4]]),)), ('cards2', ((VV[long_], NN[long_], u[:m][long_], ts), (rim_P, rim_N, u[m:], np.array([.24, .60, 1.]))))):          # two groups: the game takes 65,535 corners in each
    PC, NC, FC, UC, o_ = [], [], [], [], 0
    for pts, nrm_, u_, at in what:
        k_, st = len(pts), len(at)
        idx = np.arange(k_ * st * 2).reshape(k_, st, 2) + o_
        o_ += k_ * st * 2
        PC.append(pts.reshape(-1, 3)), NC.append(nrm_.reshape(-1, 3))
        for i in range(st - 1):
            a_, b_, d_, e_ = idx[:, i, 0], idx[:, i, 1], idx[:, i + 1, 1], idx[:, i + 1, 0]
            A0, B0, D0, E0 = (np.stack([u_[:, s_], np.full(k_, at[k] * .996 + .002)], 1) for s_, k in ((0, i), (1, i), (1, i + 1), (0, i + 1)))
            FC += [np.stack([a_, b_, d_], 1), np.stack([a_, d_, e_], 1)]
            UC += [np.stack([A0, B0, D0], 1), np.stack([A0, D0, E0], 1)]
    PC, NC, FC, UC = (np.concatenate(v) for v in (PC, NC, FC, UC))
    z.update({f'{name_}.P': PC, f'{name_}.F': FC, f'{name_}.UV': UC, f'{name_}.N': NC, f'{name_}.tex': hairs, f'{name_}.nrm': hairs_n})
    groups[name_] = (len(FC), corners(FC, UC))
    z[f'{name_}.n'] = np.array([(len(w_[0]), len(w_[3])) for w_ in what])          # how many strips, with how many steps each: game.py takes fewer of them for the coarser levels
    print(f'LIGHT {name_}: {sum(len(w_[0]) for w_ in what)} strips, {len(FC)} triangles {groups[name_][1]} corners')

z = {k: a.astype('i4' if k.endswith(('.F', '.n')) else 'f2' if k.endswith(('.tex', '.nrm')) else 'f4') for k, a in z.items()}
whisk = np.flatnonzero(q['stiff'] < .2)
z['hair.X'], z['hair.r'] = X[whisk], thick_[whisk]
for k in hairC:
    dyes[k]['hair.C'] = hairC[k][whisk]
hard = 0
for k, (Pk, Fk) in stiff.items():
    me = bpy.data.meshes.new(k)
    me.from_pydata(Pk.tolist(), [], Fk.tolist())
    ob = bpy.data.objects.new(k, me)
    bpy.context.scene.collection.objects.link(ob)
    m_ = ob.modifiers.new('d', 'DECIMATE')
    m_.use_collapse_triangulate, m_.ratio = True, {'nose': .30, 'liner': .34, 'lowliner': .34, 'iris': .25, 'limbal': .25, 'claw': .30}.get(k, .13)
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    z[f'{k}.P'], z[f'{k}.F'] = np.array([v.co[:] for v in me.vertices], 'f4'), np.array([p.vertices[:] for p in me.polygons], 'i4')
    hard += len(me.polygons)
    print('LIGHT hard part', k, len(Fk), '->', len(me.polygons))
np.savez(f'{work}/light.npz', **z)
zones = {'coat': mg < .5, 'long locks of ruff, breast and hem': (mg >= .5) & (tg < .5), 'tail': tg >= .5}
nc, kc = (sum(v[i] for v in groups.values()) for i in (0, 1))
print(f'LIGHT strips:', ', '.join(f'{k} {np.count_nonzero(v)}' for k, v in zones.items()), f', {len(rim_P)} on the rims of the ears')
print(f'LIGHT whole fox {n1 + n2 + nc} triangles {k1 + k2 + kc} corners; eyes, nose, mouth, claws and pads {hard} triangles more: {n1 + n2 + nc + hard}; strands in the full version {len(X)}')

full = os.environ.get('FULL', '').split()
shots = json.load(open(f'{work}/shots.json'))
for k, v in dyes.items():
    np.savez(f'{work}/light.{k}.npz', **v)
json.dump([dict(t, name='full-' + t['name']) for t in shots if t['name'].split('-')[-1] in full] + [dict(t, name='light-' + t['name'], scene='light') for t in shots]
          + [dict({a: b for a, b in t.items() if a != 'coat'}, name=f'mask-{k}-' + t['name'].split('-')[-1], scene=v, mask=True, hide=['ground']) for t in shots if t['name'].split('-')[-1] in os.environ.get('MASK', '').split() and t.get('coat') in (None, *wh.COATS[:1]) for k, v in (('full', 'whole'), ('light', 'light'))], open(f'{work}/shots.json', 'w'))
