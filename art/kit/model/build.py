# SPDX-License-Identifier: MIT
"""The game's model out of a film's animal: far fewer triangles, laid out flat, the film's own paint baked onto it.

  blender -b --factory-startup --python-exit-code 1 --python art/kit/model/build.py -- <key> <film.npz> <clay.npz> <work> [--do low,bake,levels] [--size 1.0] [--rays 16]

film.npz: the painted animal (parts with P, F, J, W and what the paint asks for). clay.npz: the same animal with the weights the clips are made with (film/soft.py). What belongs to one animal says
art/<key>/model.py: GROUPS {name: pixels}, LEVELS [(name, share, {piece: share})], pieces(q), paint(o, clip, path).
A piece: part, faces (which of the part's), n triangles, group, density (1 = as sharp as its surroundings) and how it is cut open: "tube" (regions by `region`, and along the belly), "halves" (by
`region`), "smart" (Blender's own way: small things).
  low     <work>/low.npz: every piece with its layout; prints how full the pictures are
  bake    <work>/<group>.<what>.npy: colour, normal, rough, ao; what no ray has hit has alpha 0 (pictures.py fills it)
  levels  <work>/<level>.npz: P, N, T, uv, J, W, F for each group (glbs.py writes the files)"""
import argparse
import importlib.util
import sys
import time
import types
from pathlib import Path

import bpy
import numpy as np
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

ART = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ART), str(ART / "kit/film")]
from kit.model.nodes import Net  # noqa: E402

sys.modules["ground"] = types.SimpleNamespace(Net=Net)             # the film's paint asks for it by this name

ap = argparse.ArgumentParser()
for k in ("key", "film", "clay", "work"):
    ap.add_argument(k)
ap.add_argument("--do", default="low,bake,levels")
ap.add_argument("--size", type=float, default=1.0)
ap.add_argument("--rays", type=int, default=16)
ap.add_argument("--only", default="")
o = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
spec = importlib.util.spec_from_file_location("animal_game", ART / o.key / "model.py")
A = importlib.util.module_from_spec(spec)
spec.loader.exec_module(A)
work = Path(o.work)
work.mkdir(parents=True, exist_ok=True)
T0 = time.time()
say = lambda *x: print(f"{time.time() - T0:6.1f} s", *x, flush=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene


# ------------------------------------------------------------------------------------------------ meshes
def mesh(name, P, F, uv=None, N=None):
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(P))
    me.vertices.foreach_set("co", np.asarray(P, "f4").ravel())
    me.loops.add(F.size)
    me.loops.foreach_set("vertex_index", np.asarray(F, "i4").ravel())
    me.polygons.add(len(F))
    me.polygons.foreach_set("loop_start", np.arange(0, F.size, 3, "i4"))
    me.update(calc_edges=True)
    me.polygons.foreach_set("use_smooth", np.ones(len(F), bool))
    if uv is not None:
        me.uv_layers.new(name="UVMap").data.foreach_set("uv", np.asarray(uv, "f4").ravel())
    if N is not None:
        me.normals_split_custom_set_from_vertices(np.asarray(N, "f4"))
    ob = bpy.data.objects.new(name, me)
    sc.collection.objects.link(ob)
    return ob


def gone(ob):
    me = ob.data
    bpy.data.objects.remove(ob)
    if isinstance(me, bpy.types.Mesh) and not me.users:
        bpy.data.meshes.remove(me)


def fewer(P, F, n, uv=None):
    if n >= len(F):
        return (P, F, uv)
    ob = mesh("fewer", P, F, uv)
    m = ob.modifiers.new("d", "DECIMATE")
    m.ratio, m.use_collapse_triangulate = n / len(F), True
    e = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    X, T = np.empty(len(e.vertices) * 3, "f4"), np.empty(len(e.loops), "i4")
    e.vertices.foreach_get("co", X)
    e.loops.foreach_get("vertex_index", T)
    U = None
    if uv is not None:
        U = np.empty(len(e.loops) * 2, "f4")
        e.uv_layers[0].data.foreach_get("uv", U)
        U = U.reshape(-1, 3, 2)
    gone(ob)
    return X.reshape(-1, 3).astype(float), T.reshape(-1, 3), U


def normals(P, F):
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    N = np.stack([np.bincount(F.ravel(), np.repeat(n[:, k], 3), len(P)) for k in range(3)], 1)
    return N / np.maximum(np.linalg.norm(N, axis=1), 1e-12)[:, None]


def calm(P, F, rounds=5):
    """How the skin faces at each triangle, without its scales and wrinkles."""
    N = normals(P, F)
    for _ in range(rounds):
        f = N[F].sum(1)
        N = np.stack([np.bincount(F.ravel(), np.repeat(f[:, k], 3), len(P)) for k in range(3)], 1)
        N /= np.maximum(np.linalg.norm(N, axis=1), 1e-12)[:, None]
    n = N[F].sum(1)
    return n / np.maximum(np.linalg.norm(n, axis=1), 1e-12)[:, None]


class Nearest:
    """Where a place lies on a mesh: the three corners round it and their shares."""

    def __init__(self, P, F):
        self.P, self.F = np.asarray(P, float), np.asarray(F)
        self.tree = BVHTree.FromPolygons(self.P.tolist(), self.F.tolist(), all_triangles=True)

    def __call__(self, X):
        f, at = np.empty(len(X), int), np.empty((len(X), 3))
        for i, x in enumerate(X):
            at[i], _, f[i], _ = self.tree.find_nearest(x)
        t = self.F[f]
        a, b, c = (self.P[t[:, k]] for k in range(3))
        n = np.cross(b - a, c - a)
        d = np.maximum((n * n).sum(1), 1e-18)
        w = np.stack([(np.cross(c - b, at - b) * n).sum(1), (np.cross(a - c, at - c) * n).sum(1), (np.cross(b - a, at - a) * n).sum(1)], 1) / d[:, None]
        w = np.clip(w, 0, 1)
        return t, w / np.maximum(w.sum(1, keepdims=True), 1e-9)


def weights(near, J, W, n, X, most=4):
    """Joints and shares at the places X, out of the mesh that has them."""
    t, w = near(X)
    H = np.zeros((len(X), n), "f4")
    for k in range(3):
        for q in range(J.shape[1]):
            np.add.at(H, (np.arange(len(X)), J[t[:, k], q].astype(int)), W[t[:, k], q] * w[:, k])
    j = np.argsort(-H, 1)[:, :most]
    v = np.take_along_axis(H, j, 1)
    v[v < .01] = 0
    v /= v.sum(1, keepdims=True)
    return np.where(v > 0, j, 0).astype("u1"), v.astype("f4")


# ------------------------------------------------------------------------------------------------ laid out flat
def islands(F, seam_pairs):
    """Which of the pieces each triangle is on, when the mesh is cut along the seams: seam_pairs(f, g) says for two neighbours whether there is a cut between them."""
    e = np.sort(np.stack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]], 1).reshape(-1, 2), 1)
    of = np.repeat(np.arange(len(F)), 3)
    i = np.lexsort((e[:, 1], e[:, 0]))
    e, of = e[i], of[i]
    same = (e[1:] == e[:-1]).all(1)
    f, g, edge = of[:-1][same], of[1:][same], e[1:][same]
    cut = seam_pairs(f, g)
    lab = np.arange(len(F))
    f1, g1 = f[~cut], g[~cut]
    while True:
        m = np.minimum(lab[f1], lab[g1])
        new = lab.copy()
        np.minimum.at(new, f1, m), np.minimum.at(new, g1, m)
        new = new[new]
        if (new == lab).all():
            return np.unique(lab, return_inverse=True)[1], edge[cut], (f, g)
        lab = new


def calmer(lab, pairs, area, rounds=6):
    """Every triangle goes with most of its neighbours: no crumbs along a cut."""
    f, g = pairs
    for _ in range(rounds):
        kinds = np.unique(lab)
        v = np.stack([np.bincount(f, (lab[g] == k), len(lab)) + np.bincount(g, (lab[f] == k), len(lab)) + 1.1 * (lab == k) for k in kinds], 1)
        lab = kinds[v.argmax(1)]
    return lab


def opened(P, F, cuts=None, method="MINIMUM_STRETCH"):
    """uv of a mesh cut along `cuts` (pairs of corners); without cuts Blender finds its own."""
    ob = mesh("flat", P, F, np.zeros((len(F), 3, 2)))
    me = ob.data
    for z in bpy.context.selected_objects:
        z.select_set(False)
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    if cuts is not None:
        ev = np.empty(len(me.edges) * 2, "i4")
        me.edges.foreach_get("vertices", ev)
        ev = np.sort(ev.reshape(-1, 2), 1).astype(np.int64)
        key = lambda e: e[:, 0] * (len(P) + 1) + e[:, 1]
        me.edges.foreach_set("use_seam", np.isin(key(ev), key(np.asarray(cuts, np.int64).reshape(-1, 2))))
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    if cuts is None:
        bpy.ops.uv.smart_project(angle_limit=1.31, island_margin=0.0, area_weight=.3, correct_aspect=False, scale_to_bounds=False)
    else:
        bpy.ops.uv.unwrap(method=method, margin=0.0, correct_aspect=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    U = np.empty(len(me.loops) * 2, "f4")
    me.uv_layers[0].data.foreach_get("uv", U)
    gone(ob)
    return U.reshape(-1, 3, 2).astype(float)


def joined(F, uv):
    """Which triangles lie together on the picture: they share a corner and its place there."""
    key = np.c_[F.ravel(), np.round(uv.reshape(-1, 2) * 1e6).astype(np.int64)]
    c = np.unique(key, axis=0, return_inverse=True)[1].reshape(-1, 3)
    lab = np.arange(c.max() + 1)
    while True:
        m = lab[c].min(1)
        new = lab.copy()
        np.minimum.at(new, c.ravel(), np.repeat(m, 3))
        new = new[new]
        if (new == lab).all():
            return np.unique(lab[c[:, 0]], return_inverse=True)[1]
        lab = new


turn = lambda U: (U[:, 1, 0] - U[:, 0, 0]) * (U[:, 2, 1] - U[:, 0, 1]) - (U[:, 1, 1] - U[:, 0, 1]) * (U[:, 2, 0] - U[:, 0, 0])


def packed(name, F, uv, isl, margin=.0016):
    """All islands of a picture side by side; their sizes to each other stay."""
    U = uv + np.stack([isl * 0.0, isl * 37.0], 1)[:, None]
    key = np.c_[F.ravel(), np.repeat(isl, 3), np.round(uv.reshape(-1, 2) * 2e5).astype(np.int64)]
    _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
    q = inv.reshape(-1, 3)
    X = U.reshape(-1, 2)[first]
    ob = mesh(name, np.c_[X * 10, 0 * X[:, 0]], q, uv)
    me = ob.data
    for z in bpy.context.selected_objects:
        z.select_set(False)
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, rotate_method="ANY", scale=True, margin_method="FRACTION", margin=margin, shape_method="CONCAVE")
    bpy.ops.object.mode_set(mode="OBJECT")
    z = np.empty(len(me.loops) * 2, "f4")
    me.uv_layers[0].data.foreach_get("uv", z)
    gone(ob)
    return z.reshape(-1, 3, 2)


q = np.load(o.film)
names = [str(n) for n in q["names"]]
PIECES = A.pieces(q)
for k, p in list(PIECES.items()):                                 # a region of a piece on another picture: a piece of its own from then on
    PIECES |= {name: {**p, "group": name, "of": k} for name in p.get("also", {}).values()}


def skin(clay, part, P):
    """Of the mesh that has the weights only what this piece is made of: where a leg goes into the trunk, no point of the trunk may hang on the leg."""
    X, F, J, W = (clay[f"{part}.{k}"] for k in ("P", "F", "J", "W"))
    lab = np.arange(len(X))
    while True:
        m = lab[F].min(1)
        new = lab.copy()
        np.minimum.at(new, F.ravel(), np.repeat(m, 3))
        new = new[new]
        if (new == lab).all():
            break
        lab = new
    t = KDTree(len(P[::3]))
    for i, x in enumerate(P[::3]):
        t.insert(x, i)
    t.balance()
    mine = [k for k in np.unique(lab[F]) if np.median([t.find(x)[2] for x in X[lab == k][::max(1, (lab == k).sum() // 40)]]) < .012]
    keep = np.isin(lab[F[:, 0]], mine)
    if not mine or keep.sum() < 4:
        keep[:] = True
    return Nearest(X, F[keep]), J, W


def seen(clay, X, T, rays=32, rings=2):
    """Which triangles anybody can see: some way out of the animal's rest leads from them to the open. Their neighbours stay too: legs and head move."""
    parts, off, P, F = [k[:-2] for k in clay.files if k.endswith(".J")], 0, [], []
    for k in parts[:1]:
        P.append(clay[k + ".P"]), F.append(clay[k + ".F"])
    tree = BVHTree.FromPolygons(P[0].astype(float).tolist(), F[0].tolist(), all_triangles=True)
    k = np.arange(rays) + .5
    up, a = np.sqrt(1 - k / rays), k * 2.39996
    D = np.stack([np.sqrt(1 - up * up) * np.cos(a), np.sqrt(1 - up * up) * np.sin(a), up], 1)
    c, N = X[T].mean(1), normals(X, T)[T].sum(1)
    N /= np.maximum(np.linalg.norm(N, axis=1), 1e-9)[:, None]
    side = np.cross(N, np.where(np.abs(N[:, :1]) > .8, [[0, 1., 0]], [[1., 0, 0]]))
    side /= np.linalg.norm(side, axis=1)[:, None]
    B = np.stack([side, np.cross(N, side), N], 1)
    ok = np.zeros(len(T), bool)
    for i in range(len(T)):
        o_ = c[i] + N[i] * .015
        for d in D @ B[i]:
            if tree.ray_cast(o_, d, 3.0)[0] is None:
                ok[i] = True
                break
    for _ in range(rings):
        v = np.zeros(len(X), bool)
        v[T[ok]] = True
        ok = v[T].any(1)
    return ok


def low():
    clay = np.load(o.clay)
    out, all_ = {}, []
    for k, p in PIECES.items():
        if "of" in p:
            continue
        P, F0 = q[p["part"] + ".P"].astype(float), q[p["part"] + ".F"][p["faces"]]
        used, F = np.unique(F0, return_inverse=True)
        P, F = P[used], F.reshape(-1, 3)
        X, T, uv = fewer(P, F, p["n"], p.get("uv"))
        if p.get("cull"):
            n = len(T)
            T = T[seen(clay, X, T)]
            v, T = np.unique(T, return_inverse=True)
            X, T = X[v], T.reshape(-1, 3)
            say(k, "can be seen:", len(T), "of", n)
        J, W = weights(*skin(clay, p["part"], P), len(names), X)
        area = np.linalg.norm(np.cross(X[T[:, 1]] - X[T[:, 0]], X[T[:, 2]] - X[T[:, 0]]), axis=1) / 2
        lab = np.zeros(len(T), int)
        if p["how"] == "given":
            pass
        elif p["how"] == "smart":
            uv = opened(X, T)
        else:
            t, w = Nearest(P, F)(X[T].mean(1))
            way = calm(X, T)                                          # not each scale's own: how the skin lies there on the whole
            at = lambda name: way if name == "N" else np.einsum("nk...,nk->n...", q[f"{p['part']}.{name}"][used][t], w)
            lab = p["region"](X[T].mean(1), at)
            _, _, pairs = islands(T, lambda f, g: np.zeros(len(f), bool))
            lab = calmer(lab, pairs, area)
            side = p["side"](X[T].mean(1), at) if "side" in p else np.zeros(len(T), int)
            leaf, cuts, _ = islands(T, lambda f, g: (lab[f] != lab[g]) | (side[f] * side[g] < 0))
            uv = opened(X, T, cuts)

            def drawn(u):                                             # how much of each leaf is drawn together: there it would have no picture
                a = np.abs(turn(u)) / 2
                even = (np.bincount(leaf, area) / np.maximum(np.bincount(leaf, a), 1e-14))[leaf]
                return np.bincount(leaf, area * (np.sqrt(a * even / np.maximum(area, 1e-14)) < .5)) / np.bincount(leaf, area)
            least = drawn(uv)
            for method in ("ANGLE_BASED", "CONFORMAL"):               # now and then a large leaf falls in on itself: that one is laid flat in another way
                if (least > .10).any():
                    other = opened(X, T, cuts, method)
                    new = drawn(other)
                    for c in np.flatnonzero((least > .10) & (new < least)):
                        say(k, f"a leaf of {area[leaf == c].sum() * 1e4:.0f} cm2 was drawn together over {100 * least[c]:.0f} % of it, laid flat {method} over {100 * new[c]:.0f} %")
                        uv[leaf == c], least[c] = other[leaf == c], new[c]
        isl = joined(T, uv)
        ua = np.abs(turn(uv)) / 2
        dens = p.get("density", 1.0)
        dens = dens(X[T].mean(1)) if callable(dens) else np.full(len(T), dens)
        for r, k_ in p.get("less", {}).items():                     # what nobody sees needs few pixels
            dens = np.where(lab == r, dens * k_, dens)
        for c in np.unique(isl) if p["how"] != "given" else ():
            m = isl == c
            wide = np.ptp(uv[m].reshape(-1, 2), 0).max() * np.sqrt(area[m].sum() / max(ua[m].sum(), 1e-14))
            if wide > 6 * np.sqrt(area[m].sum()) + .05 and p["how"] != "smart":                       # it came out as a thread: Blender's own cuts for this one
                v, t_ = np.unique(T[m], return_inverse=True)
                uv[m] = opened(X[v], t_.reshape(-1, 3))
                isl[m] = isl.max() + 1 + joined(T[m], uv[m])
                ua[m] = np.abs(turn(uv[m])) / 2
                more = np.unique(isl[m])
            else:
                more = [c]
            for c in more:
                m = isl == c
                uv[m] = (uv[m] - uv[m].reshape(-1, 2).mean(0)) * np.sqrt(area[m].sum() / max(ua[m].sum(), 1e-14)) * np.average(dens[m], weights=area[m] + 1e-12)
        isl = np.unique(isl, return_inverse=True)[1]
        N = normals(X, T)
        for r, name in {None: k, **p.get("also", {})}.items():
            m = (~np.isin(lab, list(p["also"])) if r is None else lab == r) if "also" in p else np.ones(len(T), bool)
            v, t = np.unique(T[m], return_inverse=True)
            t = t.reshape(-1, 3)
            out |= {f"{name}.P": X[v], f"{name}.F": t, f"{name}.J": J[v], f"{name}.W": W[v], f"{name}.N": N[v]}
            all_.append((name, PIECES[name]["group"], t, uv[m], np.unique(isl[m], return_inverse=True)[1], area[m]))
        dense = np.sqrt(np.abs(turn(uv)) / 2 / np.maximum(area, 1e-14)) / dens                         # a leaf that is drawn together somewhere has no picture there
        poor = area[dense < .5].sum() / area.sum()
        say(k, len(F), "->", len(T), "triangles,", len(X), "corners,", isl.max() + 1, "islands;", f"{100 * poor:.1f} % of it has less than half the pixels it should" + (" - LOOK AT ITS CUTS" if poor > .02 else ""))
        bad = np.bincount(isl, area * (dense < .5))
        for c in np.argsort(-bad)[:6 if poor > .02 else 0]:
            m = isl == c
            say(f"      a leaf of {area[m].sum() * 1e4:.0f} cm2 round {X[T[m]].mean((0, 1)).round(2).tolist()}, {np.ptp(X[T[m]].reshape(-1, 3), 0).round(2).tolist()} big, {100 * bad[c] / area[m].sum():.0f} % of it")
    for g, px in A.GROUPS.items():
        mine = [x for x in all_ if x[1] == g]
        if not mine:
            continue
        if g in getattr(A, "DRAWN", {}):
            for k, _, _, u, _, _ in mine:
                out[f"{k}.uv"] = u.astype("f4")
            continue
        off, isl, F, uv, area, n = 0, [], [], [], [], 0
        for _, _, T, u, i, a in mine:
            F.append(T + n), uv.append(u), isl.append(i + off), area.append(a)
            n, off = n + T.max() + 1, off + i.max() + 1
        U = packed(g, np.concatenate(F), np.concatenate(uv), np.concatenate(isl), 6.0 / px)
        at = 0
        for k, _, T, *_ in mine:
            out[f"{k}.uv"] = U[at:at + len(T)]
            at += len(T)
        used, ar = np.abs(turn(U)).sum() / 2, np.concatenate(area).sum()
        say("PICTURE", g, f"{px} pixels, filled {used:.2f}, {ar:.1f} m2, {px * np.sqrt(used / ar):.0f} pixels a metre, turned over {int((turn(U) < 0).sum())}, islands {off}, triangles {sum(len(x[2]) for x in mine)}")
    np.savez(work / "low.npz", **out)


# ------------------------------------------------------------------------------------------------ the paint
class Clip:
    """The film's animal as its paint asks for it."""

    def __init__(self):
        self.parts = [p for p in ("clay", "eye", "lid", "rim", "shell", "horn", "claw", "snag", "tooth", "moss", "fern", "plant") if p + ".P" in q.files]
        self.parts += [k[:-2] for k in q.files if k.endswith(".J") and k[:-2] not in self.parts]
        wide = max(q[p + ".J"].shape[1] for p in self.parts)
        pad = lambda x: np.pad(x, ((0, 0), (0, wide - x.shape[1])))
        self.many = [len(q[p + ".P"]) for p in self.parts]
        off = np.cumsum([0, *self.many])
        self.first = dict(zip(self.parts, np.cumsum([0, *[len(q[p + ".F"]) for p in self.parts]])))
        self.P = np.concatenate([q[p + ".P"] for p in self.parts]).astype(float)
        self.F = np.concatenate([q[p + ".F"].astype(int) + a for p, a in zip(self.parts, off)])
        self.which = np.repeat(np.arange(len(self.parts)), [len(q[p + ".F"]) for p in self.parts])
        self.J = np.concatenate([pad(q[p + ".J"]) for p in self.parts]).astype(int)
        self.W = np.concatenate([pad(q[p + ".W"]) for p in self.parts]).astype(float)
        self.names, self.head = names, q["head"].astype(float)
        self.lead = self.J[np.arange(len(self.J)), self.W.argmax(1)]


def part_of(ob, faces, name):
    """Some triangles of the painted animal as an object of its own, with all that its paint knows."""
    me = ob.data
    F = np.empty(len(me.loops), "i4")
    me.loops.foreach_get("vertex_index", F)
    slot = np.empty(len(me.polygons), "i4")
    me.polygons.foreach_get("material_index", slot)
    used, T = np.unique(F.reshape(-1, 3)[faces], return_inverse=True)
    P = np.empty(len(me.vertices) * 3, "f4")
    me.vertices.foreach_get("co", P)
    P = P.reshape(-1, 3)
    N = np.empty(len(me.vertices) * 3, "f4")
    me.vertex_normals.foreach_get("vector", N)
    new = mesh(name, P[used], T.reshape(-1, 3), N=N.reshape(-1, 3)[used])
    for a in me.attributes:
        if a.domain != "POINT" or a.name.startswith((".", "position")) or a.data_type not in ("FLOAT", "FLOAT_VECTOR"):
            continue
        k, w = ("value", 1) if a.data_type == "FLOAT" else ("vector", 3)
        x = np.empty(len(me.vertices) * w, "f4")
        a.data.foreach_get(k, x)
        new.data.attributes.new(a.name, a.data_type, "POINT").data.foreach_set(k, x.reshape(-1, w)[used].ravel())
    for m in me.materials:
        new.data.materials.append(m)
    new.data.polygons.foreach_set("material_index", slot[faces])
    return new


def painted():
    c = Clip()
    ob = mesh("fine", c.P, c.F)
    A.paint(ob, c, o.film)
    return ob, c


def card():
    sc.render.engine = "CYCLES"
    pr = bpy.context.preferences.addons["cycles"].preferences
    for kind in ("OPTIX", "CUDA"):
        try:
            pr.compute_device_type = kind
            pr.get_devices()
        except TypeError:
            continue
        if any(d.type == kind for d in pr.devices):
            for d in pr.devices:
                d.use = d.type == kind
            sc.cycles.device = "GPU"
            break
    say("bakes on", sc.cycles.device, [d.name for d in pr.devices if d.use])
    sc.cycles.samples, sc.cycles.use_denoising, sc.cycles.use_adaptive_sampling = o.rays, False, False
    if not sc.world:
        sc.world = bpy.data.worlds.new("w")
    sc.world.light_settings.distance = .35


def bake():
    card()
    L = np.load(work / "low.npz")
    ob, clip = painted()
    say("painted")
    fine = {k: part_of(ob, clip.first[p["part"]] + np.flatnonzero(p["faces"]) if np.asarray(p["faces"]).dtype == bool else clip.first[p["part"]] + np.asarray(p["faces"]), "fine-" + k) for k, p in PIECES.items() if "of" not in p}
    fine |= {k: fine[p["of"]] for k, p in PIECES.items() if "of" in p}
    gone(ob)
    say("in pieces")
    mat = bpy.data.materials.new("low")
    mat.use_nodes = True
    hold = mat.node_tree.nodes.new("ShaderNodeTexImage")
    mat.node_tree.nodes.active = hold
    rough = {k: mesh("low-" + k, L[k + ".P"], L[k + ".F"], L[k + ".uv"], L[k + ".N"]) for k in PIECES}
    for x in rough.values():
        x.data.materials.append(mat)
        x.hide_render = True
    b = sc.render.bake
    b.use_selected_to_active, b.use_cage, b.margin, b.use_clear, b.target = True, False, 0, False, "IMAGE_TEXTURES"
    b.normal_space = "TANGENT"
    for g, px in A.GROUPS.items():
        mine = [k for k, p in PIECES.items() if p["group"] == g]
        if not mine or (o.only and g not in o.only.split(",")):
            continue
        n = round(px * o.size)
        if g in getattr(A, "DRAWN", {}):                              # {what: (n, n, 4)}, the lowest row first, as bakes are
            for what, x in A.DRAWN[g](n).items():
                np.save(work / f"{g}.{what}.npy", x.astype("f2"))
            say("drawn", g)
            continue
        for what, kind, extra in (("colour", "DIFFUSE", dict(pass_filter={"COLOR"})), ("normal", "NORMAL", {}), ("rough", "ROUGHNESS", {}), ("ao", "AO", {})):
            im = bpy.data.images.new(f"{g}.{what}", n, n, alpha=True, float_buffer=True)
            im.colorspace_settings.name = "Non-Color" if what != "colour" else im.colorspace_settings.name
            im.generated_color = 0, 0, 0, 0
            hold.image = im
            sc.cycles.samples = o.rays * (4 if what == "ao" else 1)
            for k in mine:
                p = PIECES[k]
                for z in bpy.context.selected_objects:
                    z.select_set(False)
                fine[k].select_set(True), rough[k].select_set(True)
                rough[k].hide_render = False
                bpy.context.view_layer.objects.active = rough[k]
                b.cage_extrusion, b.max_ray_distance = p.get("cage", .012), p.get("far", .05)
                bpy.ops.object.bake(type=kind, use_selected_to_active=True, cage_extrusion=b.cage_extrusion, max_ray_distance=b.max_ray_distance, margin=0, use_clear=False, normal_space="TANGENT", **extra)
                rough[k].hide_render = True
            x = np.empty(n * n * 4, "f4")
            im.pixels.foreach_get(x)
            x = x.reshape(n, n, 4)
            np.save(work / f"{g}.{what}.npy", x.astype("f2"))
            say("baked", g, what, f"{(x[..., 3] > 0).mean():.2f} of the picture")
            bpy.data.images.remove(im)


# ------------------------------------------------------------------------------------------------ levels
def corners(P, N, F, uv, J, W):
    """Corners split where the picture is cut, with tangents as the normal map was baked."""
    ob = mesh("t", P, F, uv, N)
    me = ob.data
    me.calc_tangents(uvmap="UVMap")
    T, s = np.empty(len(me.loops) * 3, "f4"), np.empty(len(me.loops), "f4")
    me.loops.foreach_get("tangent", T)
    me.loops.foreach_get("bitangent_sign", s)
    gone(ob)
    T = T.reshape(-1, 3)
    v, u = F.ravel(), uv.reshape(-1, 2)
    key = np.c_[v, np.round(u * 65536).astype(np.int64), s > 0]
    _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
    inv = inv.reshape(-1)
    t = np.stack([np.bincount(inv, T[:, k], len(first)) for k in range(3)], 1)
    n = N[v[first]]
    t -= n * (t * n).sum(1, keepdims=True)
    l = np.linalg.norm(t, axis=1)
    bad = l < 1e-6
    t[bad] = np.cross(n[bad], [0, 1, .1])
    t /= np.maximum(np.linalg.norm(t, axis=1), 1e-9)[:, None]
    i = v[first]
    return dict(P=P[i].astype("f4"), N=n.astype("f4"), T=np.c_[t, s[first]].astype("f4"), uv=u[first].astype("f4"), J=J[i], W=W[i], F=inv.reshape(-1, 3).astype("u4"))


def levels():
    L = np.load(work / "low.npz")
    for name, share, own in A.LEVELS:
        out, tri = {}, 0
        for g in dict.fromkeys(p.get("material", p["group"]) for p in PIECES.values()):
            got = []
            for k, p in PIECES.items():
                s = own.get(k, own.get(p["group"], share))
                if p.get("material", p["group"]) != g or not s:
                    continue
                P, F, uv, N, J, W = (L[f"{k}.{x}"] for x in ("P", "F", "uv", "N", "J", "W"))
                if s < 1:
                    X, T, U = fewer(P, F, max(round(len(F) * s), 8), uv)
                    near = Nearest(P, F)
                    t, w = near(X)
                    n = (N[t] * w[..., None]).sum(1) + .5 * normals(X, T)
                    J, W = weights(near, J, W, len(names), X)
                    P, F, uv, N = X, T, U, n / np.maximum(np.linalg.norm(n, axis=1), 1e-9)[:, None]
                got.append(corners(P, N, F, uv, J, W))
            if not got:
                continue
            off = np.cumsum([0, *[len(x["P"]) for x in got]])
            for x, a in zip(got, off):
                x["F"] = x["F"] + a
            out |= {f"{g}.{c}": np.concatenate([x[c] for x in got]) for c in got[0]}
            tri += len(out[f"{g}.F"])
        np.savez(work / f"{name}.npz", names=np.array(names), **out)
        say("LEVEL", name, tri, "triangles;", {k[:-2]: (len(v), len(out[k[:-2] + ".P"])) for k, v in out.items() if k.endswith(".F")}, "(triangles, corners)")


for step in o.do.split(","):
    if step != "none":                                          # look.py only wants what stands above
        dict(low=low, bake=bake, levels=levels)[step]()
say("done")
