# SPDX-License-Identifier: MIT
"""Closes the small tears of a finished model, every level of it:

  python3 art/kit/model/backs.py turtle models/mounts/turtle/turtle.glb models/mounts/turtle/turtle_lod1.glb ...

A sculpt is open here and there by a finger's or a hand's breadth, and a surface that is seen from behind isn't drawn: one looks through the animal. This looks at it from all round, in the poses that
open it most (POSES), and closely at the places that are known (NEAR), and gives every triangle whose back can be seen a second side. Nothing moves, and nothing that was seen changes. A model that has
had this already is left alone, and so is one that is only seen from far off. Last of all steps: after art/croc/mouth.py."""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))
from kit import body, glb, make  # noqa: E402

LIMITS = 6000, 16000, 40000, 90000                             # triangles of a whole model, by level
SIZE = 320                                                     # pixels of one look


def nearest(S, Z, F, away):
    """The triangle in front at every pixel, or -1."""
    a, b, c = (S[F[:, k]] for k in range(3))
    lo = np.clip(np.ceil(np.minimum(np.minimum(a, b), c) - .5), 0, SIZE).astype(int)
    hi = np.clip(np.floor(np.maximum(np.maximum(a, b), c) - .5) + 1, 0, SIZE).astype(int)
    s = np.maximum(hi - lo, 0)
    m, area = s[:, 0] * s[:, 1], (b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (b[:, 1] - a[:, 1]) * (c[:, 0] - a[:, 0])
    t = np.flatnonzero((m > 0) & (np.abs(area) > 1e-9))
    i = np.repeat(t, m[t])
    k = np.arange(len(i)) - np.repeat(np.cumsum(m[t]) - m[t], m[t])
    x, y = lo[i, 0] + k % s[i, 0], lo[i, 1] + k // s[i, 0]
    px, py = x + .5, y + .5
    u = ((px - a[i, 0]) * (c[i, 1] - a[i, 1]) - (py - a[i, 1]) * (c[i, 0] - a[i, 0])) / area[i]
    v = ((b[i, 0] - a[i, 0]) * (py - a[i, 1]) - (b[i, 1] - a[i, 1]) * (px - a[i, 0])) / area[i]
    q = (u >= 0) & (v >= 0) & (u + v <= 1)
    i, x, y, u, v = i[q], x[q], y[q], u[q], v[q]
    z = Z[F[i, 0]] * (1 - u - v) + Z[F[i, 1]] * u + Z[F[i, 2]] * v
    z += 5e-4 * away[i]                                        # where two sides lie in one place the front one is seen
    pix = y * SIZE + x
    o = np.lexsort((z, pix))
    first = np.r_[True, np.diff(pix[o]) != 0]
    out = np.full(SIZE * SIZE, -1)
    out[pix[o][first]] = i[o][first]
    return out


def look(a, e):
    """The direction to look from: degrees round from ahead to its left, and up."""
    a, e = np.radians(a), np.radians(e)
    return np.array([np.sin(a) * np.cos(e), np.sin(e), np.cos(a) * np.cos(e)])


ROUND = [look(22.5 * i + up, up) for up in (-8, 12, 38) for i in range(16)]
# {animal: [(the joint it is on, the place in the standing animal, metres round it, directions)]}
NEAR = {"turtle": [("trunk", [0, .85, 1.45], .62, [look(6 * i + 1.2 * k, up) for k, up in enumerate((-6, 2, 9, 16, 25)) for i in range(-13, 14)])],          # over the head one sees through the rim to its far side
        "croc": [("head", [s * .22, .86, 2.10], .42, [look(s * (6 + 12 * i), up) for up in (-35, -15, 0, 15, 35) for i in range(13)]) for s in (1, -1)] +          # the corners of the mouth
                [("neck", [0, .75, 1.62], .55, [look(20 * i, up) for up in (-45, -20, 0, 20) for i in range(18)])]}                                                 # and where head and body meet


def poses_of(key):
    """[the moves of the joints]: standing, and what opens the skin most."""
    rig = make.rig_of(key)
    if key == "croc":
        out = []
        for jaw in (0, 20, 37):
            b = rig.Trunk()
            b.jaw = jaw
            out.append(body.pose_trunk(rig, b)[0])
        return out
    import importlib.util as iu
    spec = iu.spec_from_file_location(f"{key}_clips", Path(__file__).resolve().parents[2] / key / "clips.py")          # python has a module called turtle too
    m = iu.module_from_spec(spec)
    spec.loader.exec_module(m)
    held = m.clips(rig)["shell"]().frames
    return [{}, held[0], held[120]]


def close(path, poses, near):
    doc, blob = glb.read(path)
    if doc["asset"].get("extras", {}).get("backs"):
        print(f"{Path(path).name}: done already")
        return
    if sum(doc["accessors"][p["indices"]]["count"] for p in doc["meshes"][0]["primitives"]) < 30000:
        print(f"{Path(path).name}: left as it is, it is only seen from far off")
        return
    names = [doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"]]
    parts, first, P_, F_ = [], [], [], []
    n = 0
    for p in doc["meshes"][0]["primitives"]:
        g = lambda k, r=False: glb.numbers(doc, blob, p["attributes"][k], r)  # noqa: E731
        F = glb.numbers(doc, blob, p["indices"]).reshape(-1, 3).astype(int)
        parts.append((doc["materials"][p["material"]], g("POSITION").astype(float), g("JOINTS_0").astype(int), g("WEIGHTS_0", True).astype(float), F, p))
        first.append(sum(len(q[4]) for q in parts[:-1]))
        F_.append(F + n)
        n += len(parts[-1][1])
    F = np.concatenate(F_)
    seen = np.zeros(len(F), int)
    for pose in poses:
        B = np.array([pose.get(k, np.eye(4)) for k in names])
        P = np.concatenate([np.einsum("nab,nb->na", np.einsum("nk,nkab->nab", w, B[J])[:, :3], np.c_[V, np.ones(len(V))]) for _, V, J, w, _, _ in parts])
        looks = [(d, (P.min(0) + P.max(0)) / 2, np.linalg.norm(np.ptp(P, 0)) / 2) for d in ROUND]
        for on, at, far, dirs in near:
            M = next((m for j, m in pose.items() if j.startswith({"trunk": "spine", "neck": "neck_00", "head": "head"}[on])), np.eye(4))
            looks += [(d, M[:3, :3] @ at + M[:3, 3], far) for d in dirs]
        nn = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
        for d, mid, big in looks:
            x = np.cross([0, 1, 0], d)
            x /= np.linalg.norm(x)
            y = np.cross(d, x)
            q = (P - mid) / big * SIZE / 2
            away = nn @ d < 0
            i = nearest(np.stack([q @ x + SIZE / 2, SIZE / 2 - q @ y], 1), -(P - mid) @ d, F, away)
            i = i[i >= 0]
            np.add.at(seen, i[away[i]], 1)
    for (m, *_), a, b in zip(parts, first, [*first[1:], len(F)]):
        if m.get("doubleSided") or m["name"] == "fern":        # leaves are thin, and there are thousands of them
            seen[a:b] = 0
    room = next(n for n in LIMITS if len(F) <= n) - len(F)     # the most visible ones first, as many as the level has room for
    order = np.argsort(-seen, kind="stable")
    seen[order[max(min(room, int((seen >= 3).sum())), 0):]] = 0
    new, said = {}, []
    for (m, V, J, w, f, p), a in zip(parts, first):
        k = f[seen[a:a + len(f)] >= 1]
        if not len(k):
            continue
        # corners of its own with the normal turned round, so that its light is right
        c, i = np.unique(k, return_inverse=True)
        i = i.reshape(k.shape)[:, ::-1] + len(V)
        for name, acc in p["attributes"].items():
            x = glb.numbers(doc, blob, acc)
            new[acc] = np.concatenate([x, -x[c] if name == "NORMAL" else x[c]]).astype(x.dtype)
        x = glb.numbers(doc, blob, p["indices"])
        assert len(V) + len(c) < 65536
        new[p["indices"]] = np.concatenate([x.ravel(), i.ravel()]).astype("<u2" if x.dtype.itemsize < 4 else "<u4")
        said.append(f"{m['name']} {len(k)} of {len(f)}")
    write(path, doc, blob, new)
    print(f"{Path(path).name}: a second side for {', '.join(said)}; {len(F)} -> {len(F) + int((seen > 0).sum())} triangles")


def write(path, doc, blob, new):
    out = bytearray()
    for i, a in enumerate(doc["accessors"]):
        v = doc["bufferViews"][a["bufferView"]]
        x = new[i].tobytes() if i in new else blob[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]]
        out.extend(b"\0" * (-len(out) % 4))
        v["byteOffset"], v["byteLength"] = len(out), len(x)
        out.extend(x)
        if i in new:
            a["count"] = len(new[i])
    doc["asset"].setdefault("extras", {})["backs"] = "art/kit/model/backs.py"
    glb.write(path, doc, bytes(out))


if __name__ == "__main__":
    for f in sys.argv[2:]:
        close(f, poses_of(sys.argv[1]), NEAR.get(sys.argv[1], []))
