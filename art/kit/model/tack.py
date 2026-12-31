# SPDX-License-Identifier: MIT
"""What every animal's saddle needs besides its own pieces: the body it lies on, tubes and cords, the picture its islands lie on, weights, the levels, the files. An animal's art/<key>/tack.py is the script:

    from kit.model import tack as t
    t.begin("croc", middle=.80, along=(-.6, 1.6), joint="spine_005")
    ... t.T the body to lie on, t.dip, t.foot, t.hand out of the description's "seat"; pieces out of forge.Part ...
    t.run(parts)

  blender -b --factory-startup --python-exit-code 1 --python art/<key>/tack.py -- <film.npz> <clay.npz> <work>
-> <work>/tack_lod0..3.npz (P, N, uv, J, W, F of "leather"), <work>/tack.json (where its islands lie on the picture), <work>/leather_ao.npy
Space while it is built: forge's (x to the animal's left, -y ahead, z up)."""
import json
import math
import sys
from pathlib import Path

import bmesh
import bpy
import numpy as np

ART = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ART), str(ART / "model")]
import forge as f  # noqa: E402
from forge import R, Part, resample, spline  # noqa: E402

film, clay, work = sys.argv[sys.argv.index("--") + 1:][:3]
work = Path(work)
work.mkdir(parents=True, exist_ok=True)
LODS = [("lod0", 1.0), ("lod1", .5), ("lod2", .3), ("lod3", .14)]
PX, L = 2048, "WH_Leather"                                         # pixels it is painted with
f.ATLAS[L] = "leather"
to_game, to_forge = (lambda P: np.stack([P[..., 0], P[..., 2], -P[..., 1]], -1)), (lambda P: np.stack([P[..., 0], -P[..., 2], P[..., 1]], -1))
soft = np.load(clay)
names = [str(n) for n in soft["names"]]


def begin(key, middle, along, joint, mesh=None, on=None):
    """middle: the height the rays start from; along: from where to where on the animal (z); joint: what the saddle hangs on; mesh: the file whose skin it lies on, else the film's;
    on: which of its corners that skin is, where it isn't simply the largest piece."""
    global ZC, SPAN, JOINT, T, body, dip, foot, hand, near
    ZC, SPAN, JOINT = middle, along, joint
    drafts = [ART.parent / f"mounts/drafts/{key}.json", *sorted(ART.parent.glob(f"packs/*/mounts/drafts/{key}.json"))]          # an animal of a content pack has its own there
    s = json.loads(next((d for d in drafts if d.is_file()), drafts[0]).read_text())["seat"]
    dip, foot, hand = (to_forge(np.array(s[k], float)) for k in ("dip", "foot", "hand"))
    bpy.ops.wm.read_factory_settings(use_empty=True)
    body = trunk(np.load(mesh or film), on)
    T = f.Target(*(x.tolist() for x in body))
    P = soft["clay.P"]
    m = (P[:, 2] > SPAN[0] + .1) & (P[:, 2] < SPAN[1] - .1)
    m[np.arange(len(m)) % 5 > 0] = False
    near = P[m].astype(float), soft["clay.J"][m], soft["clay.W"][m]


def trunk(q, on=None):
    """The body without its legs: the largest piece of the skin."""
    P, F = q["clay.P"].astype(float), q["clay.F"]
    if on is not None:
        F = F[on(q)[F].all(1)]
    lab = np.arange(len(P))
    while True:
        m = lab[F].min(1)
        new = lab.copy()
        np.minimum.at(new, F.ravel(), np.repeat(m, 3))
        new = new[new]
        if (new == lab).all():
            break
        lab = new
    big = np.bincount(lab[F[:, 0]]).argmax() if on is not None else np.bincount(lab).argmax()
    F = F[lab[F[:, 0]] == big]
    c = P[F].mean(1)
    F = F[(c[:, 2] > SPAN[0]) & (c[:, 2] < SPAN[1])]
    used, T = np.unique(F, return_inverse=True)
    return to_forge(P[used]), T.reshape(-1, 3)


def over(S, y, x):
    """How high the pad lies at y, x to the left."""
    P = S.P.reshape(-1, 3)
    d = (P[:, 1] - y) ** 2 + (P[:, 0] - x) ** 2
    i = np.argsort(d)[:6]
    w = 1 / (d[i] + 1e-6)
    return float((P[i, 2] * w).sum() / w.sum())


def cord(line, up, n):
    if f.LOD[0] < .2:
        return
    x = resample(np.concatenate([line, up], 1), R(n, 4))
    u = x[:, 3:] / np.linalg.norm(x[:, 3:], axis=1, keepdims=True)
    a = np.linspace(-.75, math.pi + .75, 5 if f.LOD[0] > .4 else 4)
    Part("cord", L, "seat", mirror=True).sweep(x[:, :3], np.stack([np.cos(a), np.sin(a)], 1) * .0055, "cord", up=u)


def tube(name, path, r, isl, n, sides, skin="seat"):
    """A round thing along points, as thick as r says along the way; its ends come to a point."""
    P = spline(np.array(path, float), R(n, 4))
    k = np.linspace(0, 1, len(P))
    r = np.interp(k, np.linspace(0, 1, len(r)), r)
    m = max(4, R(sides, 4))
    a = np.linspace(0, 2 * math.pi, m + 1)
    p = Part(name, L, skin, mirror=True)
    p.sweep(P, np.stack([np.cos(a), np.sin(a)], 1) * r.max(), isl, scale=r / r.max())
    return P


# ------------------------------------------------------------------------------------------------ joined
def pack():
    lo, hi = 200., 3000.
    for _ in range(12):
        d = (lo + hi) / 2
        try:
            f.pack("leather", PX, d)
            lo = d
        except RuntimeError:
            hi = d
    d = lo * .995
    rect, _ = f.pack("leather", PX, d)
    return dict(px=PX, density=d, rect={k: list(v) for k, v in rect.items()}, size={k[1]: v for k, v in f.ISLANDS.items()})


def weights(near, X):
    (P, J, W), n = near, len(names)
    from mathutils.kdtree import KDTree
    if not hasattr(weights, "tree"):
        weights.tree = KDTree(len(P))
        for i, p in enumerate(P):
            weights.tree.insert(p, i)
        weights.tree.balance()
    H = np.zeros((len(X), n))
    for a, x in enumerate(X):
        for _, i, d in weights.tree.find_n(x, 24):
            np.add.at(H[a], J[i].astype(int), W[i] / (d + .02) ** 2)
    return H


def most(H):
    j = np.argsort(-H, 1)[:, :4]
    v = np.take_along_axis(H, j, 1)
    v[v < .02 * v[:, :1]] = 0
    v /= v.sum(1, keepdims=True)
    return np.where(v > 0, j, 0).astype("u1"), v.astype("f4")


def objects(atlas, near):
    """Each half as one mesh: uv, sharp edges, weights as a table beside it."""
    size, px, d, swap = atlas["size"], atlas["px"], atlas["density"], np.array([names.index(n[:-2] + {"_L": "_R", "_R": "_L"}[n[-2:]]) if n[-2:] in ("_L", "_R") else i for i, n in enumerate(names)])
    out = []
    for right in (False, True):
        bm = bmesh.new()
        uv, H = bm.loops.layers.uv.new("UVMap"), []
        for p in f.PARTS:
            if not p.V:
                continue
            V = np.concatenate(p.V)
            V[np.abs(V[:, 0]) < .0045, 0] = 0
            h = weights(near, to_game(V)) if p.skin == "near" else np.eye(len(names))[np.full(len(V), names.index(JOINT))]
            if right:
                V, h = V * [-1, 1, 1], h[:, swap]
            ext = {}
            for T, I in zip(p.T, p.I):
                e = ext.setdefault(I, [0, 0])
                e[0], e[1] = max(e[0], *(t[0] for t in T)), max(e[1], *(t[1] for t in T))
            vs = [bm.verts.new(v) for v in V]
            H.append(h)
            for F, T, I in zip(p.F, p.T, p.I):
                w, hh, o = size[I]
                if not (o.get("band") or o.get("disc")):                                              # a coarser level measures its islands a little shorter
                    T = [(t[0] * w / ext[I][0], t[1] * hh / ext[I][1]) for t in T]
                if right:
                    F, T = F[::-1], T[::-1]
                try:
                    face = bm.faces.new([vs[i] for i in F])
                except ValueError:
                    continue
                face.smooth = True
                r = atlas["rect"][I]
                for lp, t in zip(face.loops, T):
                    c = (t[0] * d / px, (r[1] + t[1] * d) / px) if o.get("band") else ((r[0] + t[1] * d) / px, (r[1] + t[0] * d) / px) if len(r) == 5 else ((r[0] + t[0] * d) / px, (r[1] + t[1] * d) / px)
                    lp[uv].uv = c[0], 1 - c[1]
        me = bpy.data.meshes.new("tack")
        bm.to_mesh(me)
        bm.free()
        ob = bpy.data.objects.new("tack-right" if right else "tack-left", me)
        bpy.context.scene.collection.objects.link(ob)
        out.append((ob, np.concatenate(H)))
    return out


def welded_normals(P, F, cos):
    """A normal for each corner of each triangle: of all triangles that meet there and don't bend away too far."""
    X = P[F]
    n = np.cross(X[:, 1] - X[:, 0], X[:, 2] - X[:, 0])
    l = np.linalg.norm(n, axis=1, keepdims=True)
    u = n / np.maximum(l, 1e-12)
    key = np.unique(np.round(X.reshape(-1, 3) * 2e4).astype(np.int64), axis=0, return_inverse=True)[1].reshape(-1)
    order = np.argsort(key, kind="stable")
    cut = np.flatnonzero(np.diff(key[order])) + 1
    N = np.empty((len(key), 3))
    for g in np.split(order, cut):
        t = g // 3
        near = (u[t] @ u[t].T) > cos
        s = near @ n[t]
        N[g] = s / np.maximum(np.linalg.norm(s, axis=1, keepdims=True), 1e-12)
    return N


def file(path, obs):
    P, N, U, J, W, F, n = [], [], [], [], [], [], 0
    for ob, H in obs:
        me = ob.data
        me.calc_loop_triangles()
        tri = np.array([t.loops[:] for t in me.loop_triangles])
        vert = np.array([l.vertex_index for l in me.loops])
        X = np.array([v.co[:] for v in me.vertices])
        uv = np.array([d.uv[:] for d in me.uv_layers[0].data])
        area = np.linalg.norm(np.cross(X[vert[tri[:, 1]]] - X[vert[tri[:, 0]]], X[vert[tri[:, 2]]] - X[vert[tri[:, 0]]]), axis=1)
        tri = tri[area > 1e-9]
        no = welded_normals(X, vert[tri], math.cos(math.radians(40)))
        c, t = vert[tri].ravel(), uv[tri].reshape(-1, 2)
        key = np.c_[c, np.round(t * 65536).astype(np.int64), np.round(no * 200).astype(np.int64)]
        _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
        j, w = most(H[c[first]])
        P.append(X[c[first]]), N.append(no[first]), U.append(t[first]), J.append(j), W.append(w), F.append(inv.reshape(-1, 3) + n)
        n += len(first)
    out = dict(P=to_game(np.concatenate(P)).astype("f4"), N=to_game(np.concatenate(N)).astype("f4"), uv=np.concatenate(U).astype("f4"), J=np.concatenate(J), W=np.concatenate(W), F=np.concatenate(F).astype("u4"))
    np.savez(path, names=np.array(names), **{"leather." + k: v for k, v in out.items()})
    print("TACK", path.name, len(out["F"]), "triangles", len(out["P"]), "corners", out["P"].min(0).round(2), out["P"].max(0).round(2), flush=True)


def shadows(obs, T):
    """How much sky each place of the left half sees, with the right half and the body beside it."""
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device, sc.cycles.samples = "CPU", 24
    sc.render.threads_mode, sc.render.threads = "FIXED", 3
    sc.world = sc.world or bpy.data.worlds.new("w")
    sc.world.light_settings.distance = .22
    me = bpy.data.meshes.new("body")
    me.from_pydata(T[0].tolist(), [], T[1].tolist())
    bpy.context.scene.collection.objects.link(bpy.data.objects.new("body", me))
    im = bpy.data.images.new("ao", 1024, 1024, float_buffer=True, alpha=False)
    m = bpy.data.materials.new("m")
    m.use_nodes = True
    t = m.node_tree.nodes.new("ShaderNodeTexImage")
    t.image = im
    m.node_tree.nodes.active = t
    ob = obs[0][0]
    ob.data.materials.append(m)
    for x in bpy.context.selected_objects:
        x.select_set(False)
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    sc.render.bake.margin = 8
    bpy.ops.object.bake(type="AO")
    b = np.empty(1024 * 1024 * 4, "f4")
    im.pixels.foreach_get(b)
    np.save(work / "leather_ao.npy", b.reshape(1024, 1024, 4)[::-1, :, 0].astype("f2"))


def run(parts):
    atlas = None
    for name, share in LODS:
        f.LOD[0] = share
        f.PARTS.clear()
        if atlas is None:
            f.ISLANDS.clear()
        parts()
        if atlas is None:
            atlas = pack()
            (work / "tack.json").write_text(json.dumps({"leather": atlas}))
            print("PICTURE", round(atlas["density"]), "pixels a metre,", len(atlas["rect"]), "islands")
        obs = objects(atlas, near)
        file(work / f"tack_{name}.npz", obs)
        if name == "lod0":
            shadows(obs, body)
        for ob, _ in obs:
            bpy.data.objects.remove(ob)
    print("done")
