# SPDX-License-Identifier: MIT
"""Gives the turtle a tongue, in the finished model of every level:

  python3 art/turtle/tongue.py models/mounts/turtle/turtle.glb models/mounts/turtle/turtle_lod1.glb ...
  python3 art/turtle/tongue.py --paint models/textures/turtle

With the beak open one looked into an empty hollow. A tortoise's tongue is short, broad and thick, grown on to the floor of the mouth, with a rounded tip that doesn't reach the beak. It hangs on the jaw as
the floor does, and the part of the floor that lies under it goes, so the model gets no heavier. Its picture lies on a corner of the head's that no part of the model used (--paint).
All the rest of the mouth is flesh that turns into the inside of the horn, as far as the beak's lower cutting edge and the foot of the upper one (EDGES): the surface is cut along them, so the border is a line and no row of teeth.
And at the left corner of the mouth some points of the lip stood out by up to a centimetre and caught the light: they go back to where their neighbours are. A model that has a tongue already is left alone;
one that is only seen from far off gets none. After art/turtle/rigid.py."""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit import glb  # noqa: E402

PATCH = 1756 / 2048, 1052 / 2048, 188 / 2048, 268 / 2048       # left, top, width, height in the head's picture; above its root, below its tip
FLESH = 1756 / 2048, 1344 / 2048, 188 / 2048, 156 / 2048       # the same for floor and palate, seen from above; above the throat, below the beak
ROOM = .19, 1.93, 2.47                                         # metres: half as wide as that picture, from where to where
WITHIN = (1.90, 2.06, 2.14, 2.22, 2.30, 2.38, 2.42), (.168, .168, .150, .122, .092, .070, .040)         # how far to either side the flesh goes, by metres ahead; what is outside of it is the beak's horn
MID = 2.05                                                     # metres ahead: from here the two cutting edges are told, by degrees to the side and metres out
EDGES = {True: ((0, 4, 7, 11, 15.3, 22.8, 33.6, 60, 90, 120), (.396, .389, .374, .346, .316, .274, .240, .200, .205, .215)),          # the lower one: the middle of its rim
         False: ((0, 10, 20, 30, 43, 66, 80, 90, 100, 120), (.432, .405, .345, .298, .262, .236, .236, .250, .262, .280))}          # the upper one: its inner foot, where the palate begins; further back the fold under the lip
FOLD = (1.95, 2.05, 2.15, 2.25, 2.29, 2.32), (.912, .920, .928, .936, .942, .990)               # by metres ahead: how low the fold between upper lip and jaw goes; in front of it the mouth is open
ALONG = 2.02, 2.385                                            # metres ahead: root and tip
HALF = (0, .12, .35, .60, .80, .92, .975, 1), (.112, .118, .108, .086, .066, .046, .026, 0)          # how wide on either side, metres, from root to tip
TALL = (0, .15, .45, .75, .93, 1), (.022, .034, .043, .040, .028, .004)                            # and how high it stands on the floor
GRID = {"": (14, 10), "_lod1": (10, 7), "_lod2": (6, 5)}
NOOK = (.200, .310), (.880, .965), (1.945, 2.150)              # x, y, z: the left corner


def floor_of(P, F, jaw):
    """The triangles of the lower jaw one looks down on."""
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    n /= np.linalg.norm(n, axis=1)[:, None] + 1e-12
    c = P[F].mean(1)
    return jaw[F].all(1) & (n[:, 1] > .5) & (c[:, 1] > .86) & (c[:, 1] < .92) & (np.abs(c[:, 0]) < .2) & (c[:, 2] > 1.93) & (c[:, 2] < 2.45)


def beyond(P, jaw):
    """Metres outside of the cutting edge, seen from above; less than nothing inside."""
    deg, out = np.degrees(np.arctan2(np.abs(P[:, 0]), P[:, 2] - MID)), np.hypot(P[:, 0], P[:, 2] - MID)
    t = np.arange(0, 181.0)
    w = np.exp(-(np.arange(-9, 10) / 2) ** 2)
    line = {k: np.convolve(np.interp(np.abs(np.arange(-9, 190.0)), *e), w / w.sum(), "valid") for k, e in EDGES.items()}
    low, up = out - np.interp(deg, t, line[True]), out - np.interp(deg, t, line[False])
    return np.where(jaw, np.minimum(low, np.maximum(up, np.interp(P[:, 2], *FOLD) - P[:, 1])), up)


def cut(raw, F, jaw):
    """The mouth's triangles that a cutting edge runs through, cut in three along it -> the corners' numbers, how far beyond the edge each lies, and the triangles."""
    P = raw["POSITION"].astype(float)
    d = beyond(P, jaw)
    # in the fold no single corner stands against nearly all around it
    _, one, at = np.unique(np.round(P, 4), axis=0, return_index=True, return_inverse=True)
    at = at.ravel()
    G, q = at[F], d[one]
    E = np.concatenate([G[:, [0, 1]], G[:, [1, 2]], G[:, [2, 0]]])
    E = np.concatenate([E, E[:, ::-1]])
    fold = (P[one, 2] < FOLD[0][-2] + .02) & (P[one, 2] > FOLD[0][0] - .02) & (np.abs(P[one, 0]) > .10) & (P[one, 1] > .88)
    many = np.maximum(np.bincount(E[:, 0], minlength=len(q)), 1)
    for _ in range(3):
        for way, most in ((1, .5), (-1, .85)):                 # first what stands out of the flesh, then what juts into the horn
            alone = fold & (way * q > 0) & (np.bincount(E[:, 0], (way * q[E[:, 1]] < 0).astype(float), len(q)) / many >= most)
            q = np.where(alone, np.bincount(E[:, 0], np.clip(way * q[E[:, 1]], -.02, 0), len(q)) / many * way, q)
    d = q[at]
    d[np.abs(d) < 4e-4] = 0                                    # no slivers
    s = np.sign(d)
    high = (P[:, 1] > .885) & (P[:, 1] < 1.0) & (P[:, 2] > 1.88) & (np.abs(P[:, 0]) < .32)          # the edges lie high; the chin below them stays whole
    parts = np.stack([(s[F[:, k]] * s[F[:, (k + 1) % 3]] < 0) & high[F[:, k]] & high[F[:, (k + 1) % 3]] for k in range(3)], 1)          # told by the side, so that both its triangles agree
    hit = np.flatnonzero(parts.any(1))
    made, more, new = {}, [], []

    def on(a, b):
        a, b = min(a, b), max(a, b)
        if (a, b) not in made:
            made[a, b] = len(P) + len(more)
            more.append((a, b, d[a] / (d[a] - d[b])))
        return made[a, b]
    for i in hit:
        k = next(k for k in range(3) if parts[i, k] and not parts[i, (k + 1) % 3])
        a, b, c_ = F[i, k], F[i, (k + 1) % 3], F[i, (k + 2) % 3]          # the side a-b is cut, b-c is not
        q = on(a, b)
        if parts[i, (k + 2) % 3]:                              # and c-a too
            r = on(c_, a)
            new += [(a, q, r), (q, b, c_), (q, c_, r)]
        else:
            new += [(a, q, c_), (q, b, c_)]
    A, B, t = (np.array(x) for x in zip(*more))
    out = {}
    for name, v in raw.items():
        if name in ("JOINTS_0", "WEIGHTS_0"):
            continue
        x = v[A] * (1 - t)[:, None] + v[B] * t[:, None]
        if name == "NORMAL":
            x /= np.linalg.norm(x, axis=1)[:, None] + 1e-12
        out[name] = np.concatenate([v, x.astype(v.dtype)])
    J, W = raw["JOINTS_0"], raw["WEIGHTS_0"].astype(float)
    Q, U = np.zeros((len(A), 4), int), np.zeros((len(A), 4), int)
    for i, (a, b, u) in enumerate(more):
        w = {}
        for j, x in [*zip(J[a], W[a] * (1 - u)), *zip(J[b], W[b] * u)]:
            w[int(j)] = w.get(int(j), 0) + x
        top = sorted(w.items(), key=lambda e: -e[1])[:4]
        x = np.floor(np.array([e[1] for e in top]) / sum(e[1] for e in top) * 65535).astype(int)
        x[0] += 65535 - x.sum()
        Q[i, :len(top)], U[i, :len(top)] = [e[0] if y else 0 for e, y in zip(top, x)], x
    out["JOINTS_0"], out["WEIGHTS_0"] = np.concatenate([J, Q]).astype(J.dtype), np.concatenate([raw["WEIGHTS_0"], U]).astype(raw["WEIGHTS_0"].dtype)
    P, new = out["POSITION"].astype(float), np.array(new, int)
    new = new[np.linalg.norm(np.cross(P[new[:, 1]] - P[new[:, 0]], P[new[:, 2]] - P[new[:, 0]]), axis=1) > 1e-8]
    return out, np.concatenate([d, np.zeros(len(more))]), np.concatenate([np.delete(F, hit, 0), new]), len(hit)


def inside(P, F, jaw, d):
    """The triangles of the mouth: what hangs together with its floor without going over a cutting edge."""
    _, at = np.unique(np.round(P, 4), axis=0, return_inverse=True)
    G, c = at.ravel()[F], P[F].mean(1)
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    may = (d[F].max(1) < 1e-5) & (c[:, 2] > 1.88) & (c[:, 1] > .84) & (c[:, 1] < 1.0)
    got = may & floor_of(P, F, jaw)
    E = np.sort(np.concatenate([G[:, [0, 1]], G[:, [1, 2]], G[:, [2, 0]]]), 1)
    _, e = np.unique(E, axis=0, return_inverse=True)
    e = e.ravel().reshape(3, -1)
    while True:
        lit = np.zeros(e.max() + 1, bool)
        lit[e[:, got].ravel()] = True
        more = may & lit[e].any(0)
        if (more == got).all():
            return np.flatnonzero(got & (np.linalg.norm(n, axis=1) > 0))
        got = more


def shape(nu, nv):
    """Places over a flat floor, corners in the picture, triangles: a cushion with a shallow furrow down its middle; its rim goes under the floor."""
    u, v = np.meshgrid(np.sin(np.linspace(0, np.pi / 2, nu)) ** .9, np.sin(np.linspace(-np.pi / 2, np.pi / 2, nv)), indexing="ij")
    half = np.interp(u, *HALF)
    x, z = half * v, ALONG[0] + (ALONG[1] - ALONG[0]) * u
    round_ = np.sqrt(np.clip(1 - np.abs(v) ** 2.6, 0, 1))
    y = -.008 + (np.interp(u, *TALL) + .008) * round_ - .006 * np.exp(-(v / .16) ** 2) * np.interp(u, [0, .2, .8, 1], [0, 1, .6, 0])
    i = np.arange(nu * nv).reshape(nu, nv)
    a, b, c, d = i[:-1, :-1].ravel(), i[:-1, 1:].ravel(), i[1:, 1:].ravel(), i[1:, :-1].ravel()
    F = np.concatenate([np.stack([a, c, b], 1), np.stack([a, d, c], 1)])
    uv = np.stack([PATCH[0] + PATCH[2] * (.5 + .48 * x / max(HALF[1])), PATCH[1] + PATCH[3] * (.02 + .96 * u)], -1)
    return np.stack([x, y, z], -1).reshape(-1, 3), uv.reshape(-1, 2), F


def normals(P, F):
    n, q = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), np.zeros_like(P)
    for k in range(3):
        np.add.at(q, F[:, k], n)
    return q / (np.linalg.norm(q, axis=1)[:, None] + 1e-12)


def nook(P, N, F):
    """The left corner of the mouth: what stands out goes back between its neighbours, a centimetre at most."""
    _, one, at = np.unique(np.round(P, 4), axis=0, return_index=True, return_inverse=True)
    at = at.ravel()
    X, G = P[one].copy(), at[F]
    G = G[(G[:, 0] != G[:, 1]) & (G[:, 1] != G[:, 2]) & (G[:, 2] != G[:, 0])]
    E = np.unique(np.sort(np.concatenate([G[:, [0, 1]], G[:, [1, 2]], G[:, [2, 0]]]), 1), axis=0)
    mid = np.array([np.mean(r) for r in NOOK])
    off = np.abs(X - mid) / np.array([np.ptp(r) / 2 for r in NOOK])
    w = np.clip((1 - off.max(1)) / .25, 0, 1)[:, None]         # the edge of the place stays where it is
    first = X.copy()
    for _ in range(6):
        S, c = np.zeros_like(X), np.zeros(len(X))
        for a, b in ((0, 1), (1, 0)):
            np.add.at(S, E[:, a], X[E[:, b]])
            np.add.at(c, E[:, a], 1)
        X += .5 * w * (S / np.maximum(c, 1)[:, None] - X)
        d = X - first
        X = first + d * np.minimum(1, .010 / np.maximum(np.linalg.norm(d, axis=1), 1e-9))[:, None]
    moved = np.linalg.norm(X - first, axis=1) > 1e-5
    near = moved.copy()
    near[E[moved[E].any(1)].ravel()] = True
    n = normals(X, G)
    P, N, k = P.copy(), N.copy(), near[at]
    P[k] = X[at[k]]
    same = (N[k] * n[at[k]]).sum(1) > 0                        # second sides keep looking the other way
    N[k] = n[at[k]] * np.where(same, 1, -1)[:, None]
    return P, N, int(moved.sum()), float(np.linalg.norm(X - first, axis=1).max() * 100)


def write(path, doc, blob, prim, at, F):
    """The same file with other numbers for this part."""
    new = {prim["attributes"][k]: v for k, v in at.items()} | {prim["indices"]: F}
    out = bytearray()
    for i, a in enumerate(doc["accessors"]):
        v = doc["bufferViews"][a["bufferView"]]
        x = new[i].tobytes() if i in new else blob[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]]
        out.extend(b"\0" * (-len(out) % 4))
        v["byteOffset"], v["byteLength"] = len(out), len(x)
        out.extend(x)
        if i in new:
            a["count"] = len(new[i])
    a = doc["accessors"][prim["attributes"]["POSITION"]]
    a["min"], a["max"] = at["POSITION"].min(0).tolist(), at["POSITION"].max(0).tolist()
    doc["asset"].setdefault("extras", {})["tongue"] = "art/turtle/tongue.py"
    glb.write(path, doc, bytes(out))


def give(path):
    path = Path(path)
    level = path.stem.removeprefix("turtle")
    doc, blob = glb.read(path)
    if level not in GRID or "tongue" in doc["asset"].get("extras", {}):
        return print(f"{path.name}: left alone")
    names = [doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"]]
    prim = next(p for p in doc["meshes"][0]["primitives"] if doc["materials"][p["material"]]["name"] == "head")
    raw = {k: glb.numbers(doc, blob, i).copy() for k, i in prim["attributes"].items()}
    F = glb.numbers(doc, blob, prim["indices"]).reshape(-1, 3).astype(int)
    P, N, many, far = nook(raw["POSITION"].astype(float), raw["NORMAL"].astype(float), F)
    raw |= {"POSITION": P.astype("<f4"), "NORMAL": N.astype("<f4")}

    def of_jaw():
        """The corners of the lower half. Where the mouth ends the weights are mixed: there it is told by the way the surface looks, the jaw's wall outwards, the lip in and down."""
        P = raw["POSITION"].astype(float)
        _, at = np.unique(np.round(P, 4), axis=0, return_inverse=True)
        n, w = np.zeros((at.max() + 1, 3)), np.zeros(at.max() + 1)
        np.add.at(n, at.ravel(), raw["NORMAL"].astype(float))
        np.add.at(w, at.ravel(), np.where(raw["JOINTS_0"] == names.index("jaw"), raw["WEIGHTS_0"].astype(float), 0).sum(1) / raw["WEIGHTS_0"].astype(float).sum(1))
        n = (n / (np.linalg.norm(n, axis=1)[:, None] + 1e-12))[at.ravel()]
        w = (w / np.bincount(at.ravel()))[at.ravel()] > .5
        out = (n[:, 0] * P[:, 0] + n[:, 2] * (P[:, 2] - MID)) / (np.hypot(P[:, 0], P[:, 2] - MID) + 1e-9)
        return np.where((P[:, 2] < FOLD[0][-2]) & (np.abs(P[:, 0]) > .10), out > 0, w) & ~((n[:, 1] < -.3) & (P[:, 1] > .925))
    raw, off, F, parted = cut(raw, F, of_jaw())
    P, N, jaw = raw["POSITION"].astype(float), raw["NORMAL"].astype(float), of_jaw()
    under = np.flatnonzero(floor_of(P, F, jaw))
    X, uv, G = shape(*GRID[level])
    G = G[np.linalg.norm(np.cross(X[G[:, 1]] - X[G[:, 0]], X[G[:, 2]] - X[G[:, 0]]), axis=1) > 1e-7]
    c = P[F[under]].mean(1)
    d = np.linalg.norm(c[None, :, [0, 2]] - X[:, None, [0, 2]], axis=2)
    k = np.argsort(d, 1)[:, :6]
    w = 1 / (np.take_along_axis(d, k, 1) + .004) ** 2
    X[:, 1] += (c[k, 1] * w).sum(1) / w.sum(1)                 # it lies on the floor as that is
    q = P[F[under]]                                            # what it covers wholly
    u = (q[..., 2] - ALONG[0]) / (ALONG[1] - ALONG[0])
    gone = under[((u > .04) & (u < .93) & (np.abs(q[..., 0]) < .90 * np.interp(u, *HALF))).all(1)]
    J, W = np.zeros((len(X), 4), int), np.zeros((len(X), 4), int)
    J[:, 0], W[:, 0] = names.index("jaw"), 65535
    F0 = F
    # flesh for floor and palate: corners of their own
    f = np.setdiff1d(inside(P, F0, jaw, off), gone)
    c = np.unique(F0[f])
    own = np.arange(len(P) + len(X) + len(c))
    own[c] = np.arange(len(c)) + len(P) + len(X)
    F = np.concatenate([np.delete(F0, np.concatenate([gone, f]), 0), own[F0[f]], G + len(P)])
    lie = np.stack([FLESH[0] + FLESH[2] * np.clip(.5 + .5 * P[c, 0] / ROOM[0], .01, .99), FLESH[1] + FLESH[3] * np.clip((P[c, 2] - ROOM[1]) / (ROOM[2] - ROOM[1]), .01, .99)], 1)
    at = {"POSITION": np.concatenate([P, X]).astype("<f4"), "NORMAL": np.concatenate([N, normals(X, G)]).astype("<f4"), "TEXCOORD_0": np.concatenate([raw["TEXCOORD_0"], uv]),
          "JOINTS_0": np.concatenate([raw["JOINTS_0"], J]), "WEIGHTS_0": np.concatenate([raw["WEIGHTS_0"], W])}
    at = {k: np.concatenate([v, v[c]]) for k, v in at.items()}
    at["TEXCOORD_0"][-len(c):] = lie
    used = np.unique(F)
    to = np.zeros(len(at["POSITION"]), int)
    to[used] = np.arange(len(used))
    assert len(used) < 65536
    at = {k: np.ascontiguousarray(v[used].astype(raw[k].dtype)) for k, v in at.items()}
    write(path, doc, blob, prim, at, to[F].astype(glb.numbers(doc, blob, prim["indices"]).dtype).ravel())
    print(f"{path.name}: tongue of {len(G)} triangles, {len(gone)} of the floor under it gone; flesh on {len(f)}, {parted} cut along the edges; {many} places at the corner of the mouth moved, by {far:.1f} cm at most")


def paint(folder):
    """Dull rose, paler on its back, wet; fine blunt warts that point to the throat, a furrow down the middle, darker towards the throat and at the rim."""
    from PIL import Image
    folder = Path(folder)
    a, n, o = (np.asarray(Image.open(folder / f"head_{k}.png").convert("RGB"), float) / 255 for k in ("albedo", "normal", "orm"))
    g = np.random.default_rng(11)

    def noise(k):
        q = g.normal(size=(h // k + 3, w // k + 3))
        return np.asarray(Image.fromarray(q.astype("f4")).resize((w + 2 * k, h + 2 * k), Image.BICUBIC))[k:k + h, k:k + w]

    def put(c, height, orm):
        dy, dx = np.gradient(height)
        N = np.stack([-dx, dy, np.ones_like(dx)], -1)          # as the head's own: green up
        N /= np.linalg.norm(N, axis=-1, keepdims=True)
        m = 12
        for big, new in ((a, c), (n, N * .5 + .5), (o, orm)):
            big[y0 - m:y0 + h + m, x0 - m:x0 + w + m] = np.pad(np.clip(new, 0, 1), ((m, m), (m, m), (0, 0)), mode="edge")
        print("painted", x0, y0, w, h)
    ease = lambda lo, hi, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - lo) / (hi - lo), 0, 1))  # noqa: E731
    k = lambda t: np.clip(t, 0, 1)[..., None]  # noqa: E731
    pale, rose, deep = (np.array(c) for c in ((.66, .49, .42), (.50, .31, .27), (.15, .078, .070)))
    # ---- floor and palate: low folds along the beak, darker towards the throat, and the colour of the horn's inside where the beak begins
    x0, y0, w, h = (int(round(v * len(a))) for v in FLESH)
    u, v = np.meshgrid((np.arange(w) + .5) / w * 2 - 1, (np.arange(h) + .5) / h)
    z, n1, n2, n3 = ROOM[1] + (ROOM[2] - ROOM[1]) * v, noise(40), noise(12), noise(4)
    e = np.abs(u) * ROOM[0] / np.interp(z, *WITHIN)          # 1: where the horn begins
    folds = np.sin(2 * np.pi * (e * 4 + .12 * n2)) * ease(1.0, .7, e)
    c = (rose + (pale - rose) * k(.25 + .25 * n1)) * (.90 + .05 * n2 + .05 * n3 + .05 * folds)[..., None]
    horn = np.maximum(ease(.74, 1.06, e), ease(2.33, 2.44, z)) * ease(2.02, 2.12, z)
    deg, out = np.arctan2(np.abs(u) * ROOM[0], z - MID), np.hypot(u * ROOM[0], z - MID)
    d = out - np.interp(np.degrees(deg), *EDGES[True])          # layers of horn, one behind the other, along the edge
    lines = np.sin(2 * np.pi * (d / .0125 + .30 * n1)) + .7 * np.sin(2 * np.pi * (d / .0068 + .22 * n1 + .1 * n2))
    c = c + (np.array((.48, .44, .37)) * (1 + .03 * n1 + .025 * n2 + .05 * lines)[..., None] - c) * k(horn)          # the horn's own colour as it is along the edge outside: there the two meet
    c = c + (deep - c) * k(.90 * ease(2.13, 1.97, z))
    put(c, .8 * folds + .5 * n2 + .3 * n3 + .5 * lines * horn, np.stack([np.clip(.85 - .55 * ease(2.15, 1.97, z), .2, 1), np.clip(.38 + .05 * n2 + .12 * horn, .2, .65), 0 * u], -1))
    # ---- the tongue
    x0, y0, w, h = (int(round(v * len(a))) for v in PATCH)
    u, v = np.meshgrid((np.arange(w) + .5) / w * 2 - 1, (np.arange(h) + .5) / h)
    e = np.abs(u) / np.maximum(np.interp(v, HALF[0], HALF[1]) / max(HALF[1]), .05)
    n1, n2, n3 = noise(48), noise(16), noise(5)
    P = np.stack(np.meshgrid(np.arange(0, w + 9, 9.0), np.arange(0, h + 9, 6.0)), -1)          # the warts, in rows set off against each other
    P[1::2, :, 0] += 4.5
    P = (P + g.normal(0, 1.3, P.shape)).reshape(-1, 2)
    wart = np.zeros((h, w))
    yy, xx = np.mgrid[0:h, 0:w]
    for (px, py), r in zip(P, g.uniform(2.4, 3.8, len(P))):
        i, j = slice(max(int(py) - 8, 0), int(py) + 9), slice(max(int(px) - 8, 0), int(px) + 9)
        wart[i, j] = np.maximum(wart[i, j], np.exp(-(((xx[i, j] - px) / r) ** 2 + ((yy[i, j] - py) / (r * .85)) ** 2)))
    furrow = np.exp(-(u / .07) ** 2) * ease(.05, .25, v) * ease(.95, .70, v)
    c = rose + (pale - rose) * k(.35 + .30 * n1 + .35 * wart * (1 - .5 * e))
    c = c * (1 + .05 * n2 + .05 * n3 - .16 * (1 - wart) - .28 * furrow)[..., None]
    c = c + (deep - c) * k(.85 * ease(.30, .0, v) + .45 * ease(.72, 1.05, e))
    height = 1.5 * wart + .5 * n2 + .25 * n3 - 1.8 * furrow
    put(c, height, np.stack([np.clip(.95 - .25 * (1 - wart) - .35 * furrow - .5 * ease(.30, 0, v), .2, 1), np.clip(.36 + .05 * n2, .2, .6), 0 * u], -1))
    for name, x in (("albedo", a), ("normal", n), ("orm", o)):
        Image.fromarray((x * 255 + .5).astype("u1")).save(folder / f"head_{name}.png", optimize=True)


if __name__ == "__main__":
    if sys.argv[1] == "--paint":
        paint(sys.argv[2])
    else:
        for f in sys.argv[1:]:
            give(f)
