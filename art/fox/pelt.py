# SPDX-License-Identifier: MIT
"""The fox in its winter coat, drawn as fur and not as shingles: the leopard's way (art/leopard/pelt.py) with the fox's own strands. Skin, face, eyes, tack and joints are those of the finished fox.glb.

  python3 art/fox/pelt.py grow | layers | strips | hung | files          one after the other, from the root of the worktree; works in $PELT_OUT, needs $FORGE (art/kit/film/tool) for `grow`

grow    the strands of whole.py, longer and standing higher where a winter coat is full (`winter`), in every coat's colours                              -> strands.npz
layers  two thin copies of the skin, each a little farther out, that show only the strands passing at their height; one picture for every coat         -> layers.npz, [arctic_]layer_1, _2, _face.png
strips  which strands lead a strip of hair, its shape, and its field of the strips' picture. Both coats share one model, so the colour can't come from
        the model's corners as the leopard's does: the strips are sorted into kinds of colour (red and white together), every field of the picture is
        drawn with real hairs of its kind, and the corners only say how light a strip is                                                                -> strips.npz, [arctic_]fur_albedo.png, fur_normal.png
hung    the strips as parts of the model, once with room for the saddle and once without                                                                -> hung.npz, hung_bare.npz
files   fox.glb and fox_wild.glb"""
import json
import os
import sys
import time
from multiprocessing import get_context
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.spatial import cKDTree

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path[:0] = [str(HERE), str(ROOT / "art"), str(ROOT / "art/kit/film")]
from kit import glb  # noqa: E402

OUT = Path(os.environ.get("PELT_OUT", "out/mounts/fox/work/fur/out"))
MODEL = ROOT / "models/mounts/fox"
CORES = int(os.environ.get("CORES", len(os.sched_getaffinity(0))))
T0 = time.time()
STEPS = np.array([0., .18, .42, .70, 1.])                                 # where a strand's points sit (fur.py)
THICK = np.array([.8, 1., .92, .62, .10])                                 # of a strand, along it (fur.py)
COATS = ("red", "arctic")
MANY = 2                                                                  # layers over the body: the cushion, and where the fur is full a thin sheet of single hairs over it (the soft halo)
HALO = (1.32, .045)                                                       # how far out that sheet lies (1: the cushion), and where: a cushion at least so thick
WOOL = .82                                                                # how closed the cushion is between the hairs
BRUSH = (.92, .250)                                                       # the same for the brush
PUFF = (.72, .150)                                                        # the cushion: how much of the fur's height, at most how much of it
STAND = .55                                                               # how much more the full parts stand off
DEEP = {"coat": .78, "face": .88}                                         # how light the skin's own picture is where fur stands over it
WIND = (0, 1.2, 4.5)                                                      # metres a second, from the tail to the head: hair that lies back is lifted by it and looks full
KIND = ("ear", "face", "cheek", "ruff", "breast", "belly", "body", "limb", "breech", "tail")
EAR, FACE, CHEEK, RUFF, BREAST, BELLY, BODY, LIMB, BREECH, TAIL = range(10)


def say(*a):
    print(f"PELT {time.time() - T0:4.0f} s", *a, flush=True)


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


def ramp(x, lo, hi):
    t = np.clip((x - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c < .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)


def picture(path, a):
    Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype("u1")).save(path)


def bleed(A, have, times):
    A, have = A.copy(), have.copy()
    for _ in range(times):
        for ax, by in ((0, 1), (0, -1), (1, 1), (1, -1)):
            at = np.nonzero(~have & np.roll(have, by, ax))
            A[at], have[at] = A[tuple((k - by) % A.shape[ax] if i == ax else k for i, k in enumerate(at))], True
    return A


def spread(A, F, rounds, keep=.4):
    """Evens a value out over the skin."""
    i, j, n = F.ravel(), F[:, [1, 2, 0]].ravel(), len(A)
    i, j = np.r_[i, j], np.r_[j, i]
    count = np.maximum(np.bincount(i, minlength=n), 1)[:, None]
    B = A.reshape(n, -1).astype(float)
    for _ in range(rounds):
        B = keep * B + (1 - keep) * np.stack([np.bincount(i, B[j, k], n) for k in range(B.shape[1])], 1) / count
    return B.reshape(A.shape)


def raster(UV, size):
    """For every texel the triangle that owns it (-1: none) and its shares."""
    own, S = np.full((size, size), -1, "i4"), np.zeros((size, size, 2), "f4")
    U = UV * size - .5
    for t in range(len(U)):
        a, b, d = U[t]
        lo, hi = np.floor(U[t].min(0)).astype(int).clip(0, size - 1), np.ceil(U[t].max(0)).astype(int).clip(0, size - 1)
        x, y = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1))
        det = (b[0] - a[0]) * (d[1] - a[1]) - (d[0] - a[0]) * (b[1] - a[1])
        if abs(det) < 1e-9:
            continue
        s = ((x - a[0]) * (d[1] - a[1]) - (d[0] - a[0]) * (y - a[1])) / det
        r = ((b[0] - a[0]) * (y - a[1]) - (x - a[0]) * (b[1] - a[1])) / det
        m = (s > -1e-3) & (r > -1e-3) & (s + r < 1.001)
        own[y[m], x[m]] = t
        S[y[m], x[m]] = np.stack([s[m], r[m]], 1)
    return own, S


def parts_of(path):
    """A finished file's parts: P N UV F J W by name."""
    doc, blob = glb.read(path)
    out = {}
    for p in doc["meshes"][0]["primitives"]:
        a = {k: glb.numbers(doc, blob, i, k == "WEIGHTS_0") for k, i in p["attributes"].items()}
        out[doc["materials"][p["material"]]["name"]] = dict(P=a["POSITION"].astype(float), N=a["NORMAL"].astype(float), UV=a["TEXCOORD_0"].astype(float), J=a["JOINTS_0"].astype(int), W=a["WEIGHTS_0"].astype(float), F=glb.numbers(doc, blob, p["indices"]).reshape(-1, 3).astype(int))
    return out


# ------------------------------------------------------------------------------------------------------------------------- the strands
def winter(c, P, N, D, v):
    """What the cold adds to the coat's rules (bodycoat.fields): length and stand where it is long already. Muzzle, brow and stockings stay short and smooth."""
    import bodycoat
    out = np.where(P[:, :1] < 0, -1., 1.) * np.array([1., 0, 0]) + np.array([0, 1., 1.])
    Q, M = P * out, N * out
    x, y, z = Q.T
    hy, hz = v["h"][:, 1], v["h"][:, 2]
    d, t, _ = bodycoat.near(Q, bodycoat.lines(c)[2])
    tail = ramp(-z, .95, 1.15) * ramp(.22 - d, 0, .05)
    ruff = np.exp(-((hz + .12) / .30) ** 2) * ramp(.22 - hy, 0, .25)
    breast = ramp(M[:, 2], .10, .65) * ramp(z, .50, .80) * ramp(y, .95, 1.10)
    belly = ramp(-M[:, 1], .05, .60) * ramp(1.62 - y, 0, .20) * ramp(y, .85, 1.0)
    breech = ramp(-M[:, 2], .05, .60) * ramp(-z, .45, .75) * ramp(y, .62, .80) * (1 - tail)
    cheek = v["cheek"] * v["face"]
    hx = np.abs(v["h"][:, 0])
    frame = v["face"] * ramp(.47 - hz, 0, .13) * ramp(.10 - hy, 0, .10) * ramp(hx, .10, .17)          # the ruff of the cheeks starts right behind the eye and frames the face
    v["long"] = v["long"] + .075 * frame * ramp(.13 - v["long"], 0, .06)
    full = np.maximum.reduce([.70 * ruff, .70 * breast, .52 * belly, .80 * breech, .50 * cheek, .45 * frame, .42 * tail, np.full(len(P), .17)]) * (1 - v["face"] * (1 - np.maximum(cheek, frame)))
    full = full * ramp(v["long"], .045, .11)
    v["long"] = v["long"] * (1 + full)
    v["lift"] = v["lift"] * (1 + .9 * full) + STAND * np.maximum.reduce([ruff, breast, .55 * belly, breech, cheek, frame, .30 * tail, np.full(len(P), .30)]) * ramp(full, .05, .30)
    soft = np.maximum(ramp(full, 0, .15), frame)                          # wet hair gathers into points, fluffy hair hardly gathers at all
    v["lock"], v["tuft"] = v["lock"] * (1 - .75 * soft), v["tuft"] * (1 - .60 * soft)
    return v


def combed(im, own, m):
    """The outside of the ears' foot, red coat: white with hard orange flecks, like paint that comes off. Drawn out along the hairs, orange, white and black run into each other there."""
    from scipy.ndimage import gaussian_filter, map_coordinates
    F, at, mid, look = m["F"], np.arange(len(m["P"])), m["P"][m["F"]].mean(1), unit(m["N"][m["F"]].mean(1))
    while True:                                                           # which corners hang together in the picture
        low = at.copy()
        np.minimum.at(low, F.ravel(), np.repeat(at[F].min(1), 3))
        low = low[low]
        if (low == at).all():
            break
        at = low
    size, out = len(im), im.copy()
    piece = np.where(own >= 0, at[F[:, 0]][np.maximum(own, 0)], -1)
    lin = np.where(im < .04045, im / 12.92, ((im + .055) / 1.055) ** 2.4)
    done = set()
    for side, spot, rim in [(q, *z) for q in (1, -1) for z in (((.397, 2.0, 1.492), 0), ((.420, 2.036, 1.566), 0), ((.469, 2.092, 1.509), 1))]:          # the outside, the corner in front, and the rim's own narrow strip
        spot = np.array(spot) * [side, 1, 1]
        k = np.argmin(np.linalg.norm(mid - spot, axis=1) + (0 if rim else .3 * (look @ unit(np.array([.9 * side, .1, .25])) < .3)))
        here = piece == at[F[k, 0]]
        if at[F[k, 0]] in done:
            continue
        done.add(at[F[k, 0]])
        ys, xs = np.nonzero(here)
        y0, x0 = max(ys.min() - 14, 0), max(xs.min() - 14, 0)
        box = slice(y0, ys.max() + 15), slice(x0, xs.max() + 15)
        c, l, h = im[box], lin[box], here[box].astype("f4")
        full = bleed(np.where(here[box][..., None], l, 0), here[box], 14)
        blur = lambda a, r: gaussian_filter(a, r)  # noqa: E731
        light = blur(full.mean(-1), 1.)
        gy, gx = np.gradient(light)
        xx, yy, xy = blur(gx * gx, 9), blur(gy * gy, 9), blur(gx * gy, 9)                              # which way the hairs lie: across the steepest change
        turn = .5 * np.arctan2(2 * xy, xx - yy) + np.pi / 2
        dx, dy = np.cos(turn), np.sin(turn)
        iy, ix = np.mgrid[:h.shape[0], :h.shape[1]].astype("f4")
        got, sum_ = 0, 0
        for far, share in ((0, .30), (3, 1.), (6, .95), (10, .85), (15, .65), (21, .42), (28, .22)):    # drawn out along the hairs: each colour ends in thin points inside the other
            for q in (far, -far) if far else (0,):
                y_, x_ = iy + dy * q, ix + dx * q
                k_ = [map_coordinates(full[..., n], [y_, x_], order=1, mode="nearest") for n in range(3)]
                got, sum_ = got + share * np.stack(k_, -1), sum_ + share
        soft = srgb(np.clip(.78 * got / sum_ + .22 * full, 0, 1))
        if rim:                                                                                         # a strip two fingers wide has no room for hairs: its colours only change slowly along it, the hair strips stand over it
            t = blur(h, 13) + 1e-6
            soft = srgb(np.clip(.90 * np.stack([blur(l[..., n] * h, 13) / t for n in range(3)], -1) + .10 * full, 0, 1))
        new = np.where(here[box][..., None], soft, 0)
        out[box] = np.where((bleed(here[box][..., None].astype("f4"), here[box], 12)[..., 0] > .5)[..., None] & (here | (own < 0))[box][..., None], bleed(new, here[box], 12), c)
        say("ear", side, "rim" if rim else "piece", "at", np.round([xs.mean() / size, ys.mean() / size], 3), int(here.sum()), "texels")
    return out


def grow():
    """Two minutes; the machine keeps the strands ($KEPT) while what they are made of stays the same."""
    import bodycoat
    import hashlib
    import inspect
    import shutil
    seal = hashlib.sha256((inspect.getsource(winter) + str(STAND) + inspect.getsource(grow) + "".join((HERE / f"{k}.py").read_text() for k in ("whole", "coat", "bodycoat", "paint", "shapes", "head"))).encode()).hexdigest()[:16]
    kept = Path(os.environ["KEPT"]) if os.environ.get("KEPT") else None
    if kept and (kept / seal).exists():
        [shutil.copyfile(kept / f"{k}.npz", OUT / f"{k}.npz") for k in ("strands", "under")]
        return say("the strands of", seal, "were there")
    plain = bodycoat.fields

    def fields(c, P, N, D):
        v = plain(c, P, N, D)
        return winter(c, P, N, D, v) if bodycoat.FLOW else v              # not while the plain rules are being evened out
    bodycoat.fields = fields
    work = OUT / "whole"
    work.mkdir(parents=True, exist_ok=True)
    os.environ |= dict(PER=os.environ.get("PER", "110000"), BODY=".0055", COAT="", JOBS=str(CORES))
    sys.argv = ["whole.py", str(work), "e", "side"]
    import whole as wh
    import paint
    from fur import Fur
    c, q = wh.c, wh.q
    n = len(q["long"])
    f = Fur({"fur." + k: v for k, v in q.items() if k not in ("jaw", "ear")} | {"fur.J": np.zeros((n, 1), int), "fur.W": np.ones((n, 1))}, 0.)
    I = np.eye(4)[None, :3]
    X, nn = f.at(I)
    full = f.at(I, .7, WIND)[0]
    calm = np.interp(q["long"], (.08, .16, .30), (0, .35, .85))[:, None, None]         # long hair would be blown upright: only a little of it
    X, full = X + nn[:, None] * .0027, full * (1 - calm) + X * calm + nn[:, None] * .0027
    say(n, "strands")
    P, N = q["root"], q["n"]
    side = np.where(P[:, 0] < 0, -1, 1)
    x, y, z = np.abs(P[:, 0]), P[:, 1], P[:, 2]
    h = wh.H2.headco(c, P)
    face = ramp(h[:, 2], -.10, .06) * ramp(h[:, 1], -.52, -.36)
    tail = (ramp(.24 - bodycoat.near(P * np.c_[side, side * 0 + 1, side * 0 + 1], bodycoat.lines(c)[2])[0], 0, .05) * ramp(-z, .98, 1.12)) > .5
    lg = q["long"]
    fore = (z > .25) & (z < 1.0) & (y < 1.02) & (N[:, 1] > -.75)
    hind = (z < -.05) & (y < 1.18) & ~tail & ~((N[:, 1] < -.45) & (y > 1.0))
    r = np.full(n, BODY)
    r[(z > .55) | (h[:, 2] > -.62)] = RUFF
    r[(N[:, 2] > .30) & (z > .55)] = BREAST
    r[(N[:, 1] < -.35) & (z < .60)] = BELLY
    r[(fore | hind)] = BREECH
    r[(fore | hind) & (lg < .075)] = LIMB
    r[tail] = TAIL
    r[face > .5] = CHEEK
    r[(face > .5) & (lg < .050)] = FACE
    r[~np.isnan(q["ear"][:, 1])] = EAR
    say({k: int((r == i).sum()) for i, k in enumerate(KIND)})
    colour = {k: paint.strand_colours(c, q, X, k) for k in COATS}
    gap = np.minimum(wh.coat.at_eye(c, P)[0], 9.)
    leather = wh.H2.in_leather(h)
    G, GF = wh.got["flow"][:2]                                             # a coarse skin for pictures of the strands themselves
    E, EF = c.stiff(wh.M0)["earbowl"][:2]
    G, GF = np.concatenate([G, E]), np.concatenate([GF, EF + len(G)])
    at = cKDTree(P).query(G, workers=CORES)[1]
    np.savez(OUT / "under.npz", P=G.astype("f4"), F=GF.astype("i4"), **{k: (.6 * colour[k][at, 1]).astype("f4") for k in COATS})
    np.savez(OUT / "strands.npz", X=X.astype("f4"), full=full.astype("f4"), root=P.astype("f4"), n=N.astype("f4"), long=lg.astype("f4"), wide=q["wide"].astype("f4"), stiff=q["stiff"].astype("f4"), region=r.astype("i1"), family=paint.family(c, q, X).astype("i1"),
             inside=np.nan_to_num(q["ear"][:, 0]).astype("f4"), gap=gap.astype("f4"), leather=np.asarray(leather, "f4"), **{"C." + k: v.astype("f4") for k, v in colour.items()})
    if kept:
        kept.mkdir(parents=True, exist_ok=True)
        [f.unlink() for f in kept.glob("*")]
        [shutil.copyfile(OUT / f"{k}.npz", kept / f"{k}.npz") for k in ("strands", "under")]
        (kept / seal).touch()
    say("grown; mean length", round(float(lg.mean()), 3), {k: round(float(lg[r == i].mean()), 3) for i, k in enumerate(KIND) if (r == i).any()})


def welded(P, F):
    """Corners in one place as one: whose place each corner is, places, triangles, which places lie at an open edge."""
    one = np.unique(np.round(P * 1e4).astype(int), axis=0, return_inverse=True)[1].ravel()
    n, G = one.max() + 1, one[F]
    V = np.zeros((n, 3))
    V[one] = P
    e = np.sort(np.stack([G, np.roll(G, -1, 1)], -1).reshape(-1, 2), 1)
    e, times = np.unique(e[e[:, 0] != e[:, 1]], axis=0, return_counts=True)
    edge = np.zeros(n, bool)
    edge[e[times == 1].ravel()] = True
    i, j = np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]]
    count = np.maximum(np.bincount(i, minlength=n), 1)[:, None]

    def round_(A):
        return np.stack([np.bincount(i, A[j, c], n) for c in range(A.shape[1])], 1) / count

    def ways(W):
        f, M = np.cross(W[G[:, 1]] - W[G[:, 0]], W[G[:, 2]] - W[G[:, 0]]), np.zeros((n, 3))
        [np.add.at(M, G[:, a], f) for a in range(3)]
        return unit(M), f
    return one, V, G, edge, round_, ways


def evened(parts, ears):
    """The skin of the finished fox has ledges where its hair was filled in: in the brush (from the saddle one saw into it), and the head's skin sits on the neck like a cap, 9 cm high at the nape. Under real fur
    they go: the brush is evened out and 3 cm thinner, it is hair and not a bulb with hair on it; the cap's edge comes down to the neck."""
    coat, face = parts["coat"], parts["face"]

    def put(p, one, V, U, ways, much):
        """The places' new positions as the part's corners, with directions that fit where it changed."""
        new, f = ways(U)
        P, N = p["P"], p["N"]
        w = np.clip(much, 0, 1)[one][:, None]
        p["P"], p["N"] = np.where(w > 0, U[one], P), np.where(w > 0, unit(N * (1 - w) + new[one] * w), N)
        return int(((ways(V)[1] * f).sum(1) < 0).sum())
    one, V, G, _, round_, ways = welded(coat["P"], coat["F"])
    z = V[:, 2]
    brush = ramp(-z, 1.30, 1.65)
    W = V.copy()
    for _ in range(14):
        W = W + brush[:, None] * .6 * (round_(W) - W)
    U = W - ways(W)[0] * (.030 * ramp(-z, 1.35, 1.75))[:, None]
    over = put(coat, one, V, U, ways, 2 * brush)
    moved = np.linalg.norm(U - V, axis=1)[brush > .9].mean()
    # the cap's edge
    one, V, G, edge, round_, ways = welded(face["P"], face["F"])
    M = ways(V)[0]
    t = coat["P"][coat["F"]]
    S = np.concatenate([(t * np.array(b)[None, :, None]).sum(1) for b in ((1, 0, 0), (0, 1, 0), (0, 0, 1), (.5, .5, 0), (0, .5, .5), (.5, 0, .5), (.34, .33, .33), (.66, .17, .17), (.17, .66, .17), (.17, .17, .66))])
    SN = np.repeat(unit(np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]))[None], 10, 0).reshape(-1, 3)
    k = np.flatnonzero(edge & (V[:, 1] > 1.75) & (V[:, 2] < 1.40) & (cKDTree(ears).query(V)[0] > .04))
    if len(k):
        d, a = cKDTree(S).query(V[k])
        down = ramp(V[k, 1], 1.75, 1.95) * ramp(M[k, 1], .05, .40) * (1 - ramp(d, .11, .17))          # not at the sides, where it stands off for the ruff
        D, fix = np.zeros_like(V), (V[:, 2] > 1.46) | (V[:, 1] < 1.60)
        want = (S[a] + SN[a] * .006 - V[k]) * down[:, None]
        for _ in range(400):
            D = round_(D)
            D[k], D[fix] = want, 0
        over += put(face, one, V, V + D, ways, np.linalg.norm(D, axis=1) / .01)
        # what lies under it stays under it
        far, _ = cKDTree(V[k]).query(coat["P"])
        hid = (coat["P"][:, 2] > V[k, 2].min()) & (coat["P"][:, 1] > 1.80) & (coat["N"][:, 1] > .1) & (cKDTree(face["P"]).query(coat["P"])[0] < .10) & (coat["P"][:, 2] > np.interp(np.abs(coat["P"][:, 0]), *(np.sort(np.abs(V[k, 0])), V[k, 2][np.argsort(np.abs(V[k, 0]))])))
        coat["P"] = coat["P"] - coat["N"] * (.04 * ramp(far, .005, .08) * hid)[:, None]
        say("skin evened out: the brush by", round(100 * moved, 1), "cm; the cap's edge comes down", (100 * np.percentile(np.linalg.norm(want, axis=1)[down > .5], (5, 50, 95))).round(1).tolist(), "cm in", int((down > .5).sum()), "places; turned over", over)


class Groom:
    """The strands beside the finished fox's skin: how high they stand over it, corner by corner."""

    def __init__(self):
        z = np.load(OUT / "strands.npz")
        for k in z.files:
            setattr(self, k.replace("C.", "C_"), z[k])
        self.C = {k: z["C." + k] for k in COATS}
        self.old = parts_of(MODEL / "fox.glb")
        evened(self.old, self.root[(self.region == EAR)])
        # the skin, corner by corner and densely between them
        self.skin, o = {}, 0
        for k in ("coat", "face"):
            p = self.old[k]
            self.skin[k] = slice(o, o + len(p["P"]))
            o += len(p["P"])
        self.P, self.N, self.J, self.W = (np.concatenate([self.old[k][a] for k in ("coat", "face")]) for a in ("P", "N", "J", "W"))
        self.F = np.concatenate([self.old["coat"]["F"], self.old["face"]["F"] + self.skin["face"].start])
        self.one = np.unique(np.round(self.P * 1e4).astype(int), axis=0, return_inverse=True)[1].ravel()          # corners in one place are one place
        t = self.P[self.F]
        m = np.clip(np.ceil(np.linalg.norm(t - np.roll(t, 1, 1), axis=-1).max(1) / .009), 1, 16).astype(int)
        S, SN, SI = [], [], []
        for k in np.unique(m):
            b = np.array([(i, j, k - i - j) for i in range(k + 1) for j in range(k + 1 - i)]) / k
            f = self.F[m == k]
            S.append(np.einsum("sk,fkc->fsc", b, self.P[f]).reshape(-1, 3)), SN.append(np.einsum("sk,fkc->fsc", b, self.N[f]).reshape(-1, 3))
            SI.append(f[:, b.argmax(1)].reshape(-1))
        self.S, self.SN, self.SI = np.concatenate(S), unit(np.concatenate(SN)), np.concatenate(SI)          # places, their directions, the corner next to each
        self.tS = cKDTree(self.S)
        self.tP = cKDTree(self.P)
        self.top, self.high = self.heights(self.full)
        self.liken()
        self.cushion()

    def cushion(self):
        """A winter coat is a dense cushion of which one sees the last few centimetres as hairs. puff: how far over the skin the cushion's outside lies at every corner, evened out; round: which way it looks there."""
        G, n = self.one[self.F], self.one.max() + 1
        V, E = np.zeros((n, 3)), np.zeros(n)
        free = (1 - self.bare(self.P))
        brush = ramp(-self.P[:, 2], 1.25, 1.65)
        much, most = PUFF[0] + (BRUSH[0] - PUFF[0]) * brush, PUFF[1] + (BRUSH[1] - PUFF[1]) * brush
        much = much * (1 - .55 * ramp(-self.P[:, 2], 2.15, 2.75))          # the brush dissolves towards its end: hair, not a ball with hair on it
        V[self.one], E[self.one] = self.P, np.clip(self.top, 0, most) * much * free
        E = np.minimum(E, .42 * self.grown)                                # long hair of the breast hangs past the leg: it doesn't make the leg thick
        short, A = E < .010, np.zeros(n)
        A[self.one] = free * ramp(self.P[:, 1], 1.55, 1.75) * ramp(self.P[:, 2], .55, .75)
        E = np.where(short, E, np.maximum(spread(E, G, 14), A * spread(E, G, 60)))          # no valley between the ruff and the withers: a winter fox has nearly no neck
        E = np.where(short, E, spread(E, G, 4))
        A[self.one] = self.black * ramp(1.25 - self.P[:, 1], 0, .10) * (1 - brush)
        A = ramp(spread(A, G, 5), .15, .75)
        E = E * (1 - A) + np.minimum(E, .012) * A                          # the black legs stay slender: a cushion there stands behind the leg like a ribbon, only strips hang from it
        self.legs = A[self.one]
        i = unit(np.stack([np.bincount(self.one, self.N[:, k], n) for k in range(3)], 1))
        U = V + i * E[:, None]
        f = np.cross(U[G[:, 1]] - U[G[:, 0]], U[G[:, 2]] - U[G[:, 0]])
        M = np.zeros((n, 3))
        [np.add.at(M, G[:, a], f) for a in range(3)]
        M = unit(spread(unit(M), G, 6))
        w = ramp(E, .006, .025)[:, None]
        self.puff, self.round, self.join = E[self.one], unit(self.N * (1 - w[self.one]) + M[self.one] * w[self.one]), np.zeros(len(self.P))
        a, b = self.skin["coat"], self.skin["face"]
        F, edge = self.one[self.F[self.F[:, 0] >= b.start]], np.zeros(n, bool)          # the head's skin ends on the neck: there its cushion comes to lie on the neck's, and looks the same way
        e, times = np.unique(np.sort(np.stack([F, np.roll(F, -1, 1)], -1).reshape(-1, 2), 1), axis=0, return_counts=True)
        edge[e[times == 1].ravel()] = True
        rim = self.P[b][edge[self.one[b]] & (self.P[b][:, 2] < 1.62)]
        out = self.P[a] + self.N[a] * self.puff[a][:, None]
        d, j = cKDTree(out).query(self.P[b] + self.N[b] * self.puff[b][:, None], k=6, workers=CORES)
        q = 1 / (d + .004)
        q = (q / q.sum(1, keepdims=True))[..., None]
        on = (1 - ramp(cKDTree(rim).query(self.P[b])[0], .02, .15)) * (d[:, 0] < .12)
        goal = (((out[j] * q).sum(1) - self.P[b]) * self.N[b]).sum(1) + .005
        self.puff[b] = np.clip(self.puff[b] * (1 - on) + goal * on, 0, .20)
        self.round[b] = unit(self.round[b] * (1 - on[:, None]) + (self.round[a][j] * q).sum(1) * on[:, None])
        self.join[b] = on
        say("the head's cushion laid onto the neck's in", int((on > .5).sum()), "corners, mm between them before", (1000 * np.percentile(np.abs(goal - .005 - E[self.one][b])[on > .5], (50, 95))).round(0).tolist() if (on > .5).any() else 0)
        low = self.legs > .5
        say("slender legs:", int(low.sum()), "corners, up to", self.P[low, 1].max().round(2) if low.any() else 0, "m, from z", self.P[low, 2].min().round(2) if low.any() else 0)
        say("the cushion's outside over the skin, mm", {k: (1000 * np.percentile(self.puff[s], (5, 50, 95))).round(1).tolist() for k, s in self.skin.items()})

    def liken(self):
        """The colours of today's coat are finished. A hair's own colour is deeper than a coat of such hairs looks as one surface (light.py, `albedo`), so every family of hairs is brought to what today's pictures show where it grows, coat by coat."""
        from PIL import Image as I_
        lin = lambda a: np.where(a < .04045, a / 12.92, ((a + .055) / 1.055) ** 2.4)  # noqa: E731
        rng = np.random.default_rng(3)
        some = rng.permutation(np.flatnonzero((self.region != EAR) & (self.stiff > .5)))[:400000]
        at = self.SI[self.tS.query(self.X[some, 2], workers=CORES)[1]]
        side = at >= self.skin["face"].start
        uv = np.concatenate([self.old[k]["UV"] for k in ("coat", "face")])[at]
        fam = self.family[some].astype(int)
        for c in COATS:
            tex = [lin(np.asarray(I_.open(ROOT / f"models/textures/fox/{'' if c == 'red' else c + '_'}{k}_albedo.png").convert("RGB"), "f4") / 255) for k in ("coat", "face")]
            if c == "red":
                tex[1] = lin(mended(self))
            pix = [np.clip((uv * t.shape[0]).astype(int), 0, t.shape[0] - 1) for t in tex]
            T = np.where(side[:, None], tex[1][pix[1][:, 1], pix[1][:, 0]], tex[0][pix[0][:, 1], pix[0][:, 0]])
            C = self.C[c].copy()
            for k, w in ((0, .88), (1, .82), (2, .65)):                   # the pale wool at the roots would be a pale edge where a strip begins
                C[:, k] += w * (.9 * C[:, 3] - C[:, k])
            C = .92 * C.clip(.001, 1) ** .76
            if c == "red":                                                # how light the skin's own picture is at every corner
                u = np.concatenate([self.old[k]["UV"] for k in ("coat", "face")])
                e = np.arange(len(u)) >= self.skin["face"].start
                px = [np.clip((u * t.shape[0]).astype(int), 0, t.shape[0] - 1) for t in tex]
                q = np.where(e[:, None], tex[1][px[1][:, 1], px[1][:, 0]], tex[0][px[0][:, 1], px[0][:, 0]])
                self.pale, self.black = q.min(-1), q.max(-1) < .07
            for k in range(self.family.max() + 1):
                m, all_ = fam == k, self.family == k
                if m.sum() < 200:
                    continue
                want, have = np.median(T[m], 0), C[some[m]][:, 2:].mean((0, 1))
                f = want / have
                f = np.exp(np.log(f.clip(.4, 2.5)) * .9) * (np.array(MORE[k]) if c == "red" else 1.18)
                mean = have * f
                C[all_] = C[all_] * f
                C[all_] /= np.maximum(C[all_].mean(-1, keepdims=True) / (1.55 * mean.mean()), 1)          # the few pale hairs would be white dashes
                C[all_] += .55 * (mean * (C[all_].mean(-1, keepdims=True) / mean.mean()) ** .5 - C[all_])           # single black and pale hairs, cut into short pieces, read as scales
                say(c, "family", k, int(m.sum()), "today", want.round(3), "hair", have.round(3))
            mixed = ~np.isin(self.family, (3, 4, 5, 7))                       # a red hair may end dark; where a strip ends all its hairs end, and that would be a blotch
            C[mixed, 4] += .7 * (C[mixed, 3] - C[mixed, 4])
            ears = self.region == EAR
            C[ears] = .92 * self.C[c][ears].clip(.001, 1) ** .85
            self.C[c] = C.clip(.004, .95)
        self.fold()
        self.plain = {c: self.C[c].copy() for c in COATS}
        self.mingle()

    def fold(self):
        """Two white patches of the red coat, taken into the colour of the hair beside them. The belly's long white hairs sweep back into the fold before the thigh and lie on its orange side; and the white of the
        ear's inside had grown round its foot onto the crown behind."""
        C, X, n = self.C["red"], self.X, self.n
        x, y, z = np.abs(X[..., 0]), X[..., 1], X[..., 2]
        mid = C[:, 2:].mean(1)
        white, red = mid.min(1) > .20, (mid[:, 0] > 2.2 * mid[:, 2]) & (mid[:, 0] > .15)
        thigh = (x > .14) & (z > -.60) & (z < .04) & (y > 1.10) & (y < 1.66)
        side = (x > .15) & (z > -.48) & (z < -.05) & (y > 1.17 + .35 * np.clip(z + .20, 0, 1)) & (y < 1.66)
        crown = (x > .05) & (x < .34) & (y > 1.98) & (y < 2.36) & (z > 1.20) & (z < 1.62) & (n[:, 2] < .25)[:, None]
        for name, near, here in (("the fold before the thigh", thigh[:, 3], side[:, 1:].any(1)), ("the crown behind the ears", crown[:, 2], crown[:, 1:].any(1))):
            bad, good = np.flatnonzero(here & white), np.flatnonzero(near & red)
            j = good[cKDTree(X[good, 3]).query(X[bad, 3], k=40, workers=CORES)[1][np.arange(len(bad)), np.random.default_rng(5).integers(0, 40, len(bad))]]
            C[bad], self.family[bad] = C[j], self.family[j]
            say(name + ":", len(bad), "white hairs take the colour of", len(good))

    def mingle(self):
        """Where two colours meet the hairs of both reach into each other: a hair may have the colours of one a little farther off, the longer it is the farther."""
        rng = np.random.default_rng(8)
        k = np.flatnonzero((self.region != EAR) & (self.region != FACE) & (self.stiff > .5) & (self.family != 5) & (self.gap > .4))
        far = np.clip(.20 * self.long[k], .006, .045)[:, None]
        way = rng.normal(size=(len(k), 3))
        way -= self.n[k] * (way * self.n[k]).sum(1, keepdims=True)
        j = k[cKDTree(self.root[k]).query(self.root[k] + way * far * .8, workers=CORES)[1]]
        j = np.where((self.n[j] * self.n[k]).sum(1) > .5, j, k)
        for c in COATS:
            self.C[c][k] = self.C[c][j]
        self.family[k] = self.family[j]

    def over(self, p, n=None, k=1):
        """Places p over the skin: how high, the nearest place of it, whether that looks the same way as n."""
        at = self.tS.query(p, workers=CORES)[1]
        return ((p - self.S[at]) * self.SN[at]).sum(-1), at

    def heights(self, X):
        """top: how far over the skin the strands reach at every corner (nine of ten; it may lie below the skin where that was filled later); high: the same as the new fur uses it, never less than hair of that length needs."""
        k = np.flatnonzero(self.region != EAR)
        k = k[np.random.default_rng(1).random(len(k)) < .7]
        p, nk = X[k][:, 1:].reshape(-1, 3), np.repeat(self.n[k], 4, 0)
        h, at = self.over(p)
        ok = ((nk * self.SN[at]).sum(1) > .1) & (np.abs(h) < .30)
        to, h = self.one[self.SI[at[ok]]], h[ok]
        o = np.lexsort((h, to))
        to, h = to[o], h[o]
        n = self.one.max() + 1
        count = np.bincount(to, minlength=n)
        first = np.r_[0, np.cumsum(count)[:-1]]
        top = np.where(count > 5, h[np.minimum(first + (.93 * count).astype(int), len(h) - 1)], 0)
        L = np.bincount(self.one[self.SI[self.tS.query(self.root[k], workers=CORES)[1]]], self.long[k], n)
        m = np.bincount(self.one[self.SI[self.tS.query(self.root[k], workers=CORES)[1]]], minlength=n)
        G = self.one[self.F]
        has = count > 5
        w = has.astype(float) + 1e-6
        long = spread(L, G, 6) / np.maximum(spread(m.astype(float), G, 6), 1e-6)
        top = spread(top * w, G, 5) / spread(w, G, 5)
        self.grown = long
        seen = spread(has.astype(float), G, 3)
        high = np.clip(np.maximum(top, .10 * long), .0015, np.interp(long, (.02, .06, .15, .30, .50), (.003, .013, .036, .062, .110))) * ramp(seen, .25, .7)
        say("strands over the skin, mm", {k: (1000 * np.percentile(high[self.one][s], (5, 50, 95))).round(1).tolist() for k, s in self.skin.items()}, "their real tops", {k: (1000 * np.percentile(top[self.one][s], (5, 50, 95))).round(1).tolist() for k, s in self.skin.items()})
        return top[self.one], high[self.one]

    def bare(self, P):
        """0 to 1: eyelids, nose, lips and ears take no layers."""
        short = np.flatnonzero(self.region == FACE)
        d, j = cKDTree(self.X[short][:, 1]).query(P, workers=CORES)
        ears = cKDTree(self.X[self.region == EAR][:, 1]).query(P, workers=CORES)[0]
        head = (P[:, 2] > 1.25) & (P[:, 1] > 1.5)
        gap, lea = np.where(d < .03, self.gap[short][j], 9), np.where(d < .03, self.leather[short][j], 9)
        return head * np.maximum.reduce([ramp(d, .015, .035) * (P[:, 2] > 1.95), ramp(.16 - gap, 0, .06), ramp(1.10 - lea, 0, .06), ramp(.030 - ears, 0, .015) * (P[:, 1] > 1.95)])


# ------------------------------------------------------------------------------------------------------------------------- the layers
def told(X, C, long):
    """Strands as rows of places, none farther from the next than 5 mm -> places, ways, share along the strand, whose, colours."""
    Y, D, H, W = [], [], [], []
    for lo, hi, m in ((0, .03, 6), (.03, .06, 12), (.06, .10, 20), (.10, .16, 32), (.16, .25, 50), (.25, 9, 84)):
        k = np.flatnonzero((long >= lo) & (long < hi))
        t = (np.arange(m) + .5) / m
        i = np.clip(np.searchsorted(STEPS, t) - 1, 0, 3)
        w = ((t - STEPS[i]) / (STEPS[i + 1] - STEPS[i]))[None, :, None]
        Y.append((X[k][:, i] * (1 - w) + X[k][:, i + 1] * w).reshape(-1, 3).astype("f4"))
        D.append(unit(X[k][:, i + 1] - X[k][:, i]).reshape(-1, 3).astype("f4"))
        H.append(np.tile(t, len(k)).astype("f4")), W.append(np.repeat(k, m).astype("i4"))
    return np.concatenate(Y), np.concatenate(D), np.concatenate(H), np.concatenate(W)


def shine(t):
    """A strand is dark at its root and light from its middle on."""
    return .76 + .28 * ramp(t, 0, .60)


S = {}
#       fur shades itself: how much lighter its hairs are than today's flat pictures, family by family (paint.FAMILIES), so that the whole looks as it did
MORE = ((1.12, 1.02, 1.02), (1.12, 1.02, 1.0), (1.16, 1.06, 1.06), (1.2, 1.2, 1.2), (1.2, 1.2, 1.2), (1.6, 1.6, 1.6), (1.4, 1.5, 1.7), (1.15, 1.15, 1.15))


def one_piece(i):
    """Which strands pass at these texels of a layer: colours, alpha."""
    A, M, reach = S["A"][i], S["M"][i], S["reach"][i]
    d, j = S["tree"].query(A, k=16, distance_upper_bound=.014)
    gone = ~np.isfinite(d)
    j = np.where(gone, 0, j)
    v = S["Y"][j] - A[:, None]
    gone |= S["long"][S["W"][j]] > 2.4 * S["grown"][i][:, None] + .03          # hair that only hangs past here grows elsewhere
    high = (v * M[:, None]).sum(-1)
    side = v - M[:, None] * high[..., None]
    D = S["D"][j]
    D = unit(D - M[:, None] * (D * M[:, None]).sum(-1, keepdims=True))
    along = (side * D).sum(-1)
    off = np.linalg.norm(side - D * along[..., None], axis=-1)
    w, t, tx = S["W"][j], S["H"][j], S["tx"]
    r = S["wide"][w] * .5 * np.interp(t, STEPS, THICK) * S["bold"]
    a = np.clip((r + tx / 2 - off) / np.minimum(tx, 2 * r + 1e-5), 0, 1) * np.minimum(2 * r / tx, 1)
    a = a * (1 - ramp(np.abs(along), .0032, .0056)) * (1 - ramp(np.abs(high) - reach[:, None], 0, .0015)) * ~gone
    k = (.35 * a + .10 * np.exp(-(off / .0045) ** 2) + 1e-4 * np.exp(-off / .003)) * np.exp(np.clip(high, -.012, .012) / .005) * ~gone
    s = np.clip(np.searchsorted(STEPS, t) - 1, 0, 3)
    u = ((t - STEPS[s]) / (STEPS[s + 1] - STEPS[s]))[..., None]
    total = np.maximum(k.sum(1), 1e-12)[:, None]
    C = [((S[c][w, s] * (1 - u) + S[c][w, s + 1] * u) * (shine(t) * k)[..., None]).sum(1) / total for c in COATS]
    return i.start, np.concatenate(C, 1).astype("f4"), (1 - np.prod(1 - .999 * a, 1) ** .75).astype("f4"), k.sum(1) > 1e-9


def layers(size=2048):
    import saddle
    g, out = Groom(), {}
    for part, many in (("coat", MANY), ("face", 1)):
        own_skin = g.skin[part]
        m = g.old[part]
        body = np.flatnonzero((g.region != EAR) & (g.stiff > .5) & ~((g.family == 5) & (g.root[:, 1] > 1.55) & (g.root[:, 2] > 1.2)))          # the dark line at the eye is in the face's own picture, and thin
        one_skin(g, part, m, many, size, g.puff[own_skin], g.round[own_skin], g.grown[g.one][own_skin], body, saddle.covered, out)
    np.savez(OUT / "layers.npz", **out)
    mend(g)


def mend(g):
    """face_albedo.png: today's, without the white band on the crown behind each ear (the hair of the ear's inside had been painted over its foot)."""
    picture(OUT / "face_albedo.png", mended(g))


def ear():
    """The head's picture by itself, from the head as it was (it needs no hair)."""
    class Head:
        old = parts_of(MODEL / "fox.glb")
    mend(Head)


def mended(g):
    T = np.asarray(Image.open(ROOT / "models/textures/fox/face_albedo.png").convert("RGB"), "f4") / 255
    m, size = g.old["face"], T.shape[0]
    own, sh = raster(m["UV"][m["F"]], size)
    yy, xx = np.nonzero(own >= 0)
    t, s = m["F"][own[yy, xx]], sh[yy, xx]
    b = np.c_[1 - s.sum(1), s][..., None]
    A, M, C = (m["P"][t] * b).sum(1), unit((m["N"][t] * b).sum(1)), T[yy, xx]
    x, y, z = np.abs(A[:, 0]), A[:, 1], A[:, 2]
    crown = (x > .07) & (x < .32) & (y > 2.02) & (y < 2.34) & (z > 1.24) & (z < 1.58) & (M[:, 2] < .30)              # what looks up or back: the ear's inside looks ahead
    white = C.min(1) > .30
    bad, good = np.flatnonzero(crown & white), np.flatnonzero(~white & (C[:, 0] > .40) & (C[:, 0] > 1.9 * C[:, 2]) & (M[:, 1] > .3) & (y > 2.0) & (z < 1.6))
    d, j = cKDTree(A[good]).query(A[bad], k=60, workers=CORES)
    C = C.copy()
    C[bad] = C[good][j[np.arange(len(bad)), np.random.default_rng(1).integers(0, 60, len(bad))]] * .5 + C[good][j].mean(1) * .5
    im, have = T.copy(), np.zeros((size, size), bool)
    im[yy, xx], have[yy, xx] = C, True
    im = combed(im, own, m)
    near = np.zeros((size, size), bool)
    near[yy[bad], xx[bad]] = True
    near = bleed(near[..., None].astype("f4"), near, 10)[..., 0] > .5
    im = np.where((near & ~have)[..., None], bleed(im, have, 10), im)
    say("the white band behind the ears:", len(bad), "texels from", len(good), "orange ones, at most", round(1000 * float(d.max())), "mm away")
    return im


def one_skin(g, part, m, many, size, H, way, grown, body, covered, out):
    P, F, UV, J, W, N = (m[k] for k in ("P", "F", "UV", "J", "W", "N"))
    hid, held = covered(P), pressed(g, P)
    keep = H[F].max(1) > .001
    own, sh = raster(UV[F[keep]], size)
    yy, xx = np.nonzero(own >= 0)
    t, s = own[yy, xx], sh[yy, xx]
    T, b = F[keep][t], np.c_[1 - s.sum(1), s][..., None]
    A0, M, HH = (P[T] * b).sum(1), unit((N[T] * b).sum(1)), (H[T] * b[..., 0]).sum(1)
    area = np.linalg.norm(np.cross(P[F[keep][:, 1]] - P[F[keep][:, 0]], P[F[keep][:, 2]] - P[F[keep][:, 0]]), axis=1).sum() / 2
    tx = float(np.sqrt(area / len(t)))
    near = np.zeros(len(g.root), bool)
    near[body] = cKDTree(P[::3]).query(g.root[body], distance_upper_bound=.40, workers=CORES)[0] < .40
    body = np.flatnonzero(near)
    say(part, int(keep.sum()), "triangles a layer,", round(float(area), 2), "m2,", len(t), "texels of", round(1000 * tx, 2), "mm")
    Y, D, Ht, Wh = told(g.X[body], None, g.long[body])
    S.clear()
    S.update(Y=Y, D=D, H=Ht, W=Wh, wide=g.wide[body], tx=tx, bold=2.3, M=M.astype("f4"), long=g.long[body], **{c: g.plain[c][body] for c in COATS})
    dim = 1 - .08 * (g.join[g.skin[part]][T] * b[..., 0]).sum(1)[:, None]
    S["tree"] = cKDTree(Y, leafsize=24, balanced_tree=False, compact_nodes=False)
    say(len(Y), "places on", len(body), "strands")
    tones, share, wool = ((.85, 1.), (1., HALO[0]), (WOOL, 0)) if part == "coat" else ((1.,), (1.,), (WOOL,))
    S["grown"] = (grown[T] * b[..., 0]).sum(1).astype("f4")
    clear = np.ones((size, size), "f4")
    for k in range(many):
        S["A"], S["reach"] = (A0 + M * HH[:, None] * share[k]).astype("f4"), (.30 * HH + .0010).astype("f4")
        C, a, got = np.zeros((len(t), 3 * len(COATS)), "f4"), np.zeros(len(t), "f4"), np.zeros(len(t), bool)
        with get_context("fork").Pool(CORES) as pool:
            for i, *r in pool.imap_unordered(one_piece, [slice(i, i + 40000) for i in range(0, len(t), 40000)]):
                C[i:i + len(r[0])], a[i:i + len(r[0])], got[i:i + len(r[0])] = r
        if k == 0:                                                        # where no hair passes (the fold of the thigh, the brush's end) the cushion is closed with the hair of the places round it
            bald = np.flatnonzero(~got & (HH > .004))
            if len(bald):
                full = np.flatnonzero(got)[::3]
                d, j = cKDTree(A0[full]).query(A0[bald], k=12, workers=CORES)
                q = np.exp(-d / .012) * (.02 + np.clip((M[full][j] * M[bald][:, None]).sum(-1), 0, 1)) + 1e-9
                C[bald], a[bald], got[bald] = (C[full][j] * (q / q.sum(1, keepdims=True))[..., None]).sum(1), .5, True
                say("closed where no hair passes:", len(bald), "of", len(t), "texels")
        al, have = np.zeros((size, size), "f4"), np.zeros((size, size), bool)
        al[yy, xx], have[yy, xx] = (1 - (1 - a) * (1 - wool[k] * ramp(HH, .006, .025) * (1 - .12 * ramp(-A0[:, 2], 2.35, 2.75)))) * (ramp(HH, HALO[1], HALO[1] + .02) if k else ramp(HH, .0004, .0014)) * got, got          # between the hairs that pass there: wool
        clear *= 1 - al
        al = bleed(al[..., None], own >= 0, 10)[..., 0]
        name = f"layer_{k + 1}" if part == "coat" else "layer_face"
        for x, c in enumerate(COATS):
            im = np.zeros((size, size, 3), "f4")
            c_ = C[:, 3 * x:3 * x + 3]
            im[yy, xx] = c_ * (tones[k] + (.94 - tones[k]) * (k == 0) * ramp(c_.min(1), .25, .45)[:, None]) * dim                 # what lies deeper gets less light
            im = bleed(im, have, 24)
            if k == 0:                                                    # white and orange beside each other: softly, not hair against hair in blocks
                L = im
                for ax in (0, 1):
                    L = sum(np.roll(L, o, ax) * w_ for o, w_ in zip(range(-3, 4), (.06, .12, .20, .24, .20, .12, .06)))
                im = im + (L - im) * (.85 * ramp(np.abs(im - L).max(-1), .05, .16))[..., None]
            picture(OUT / f"{'' if c == 'red' else c + '_'}{name}.png", np.concatenate([srgb(im), al[..., None]], -1))
            say(name, c, "covers", round(float(a.mean()), 3), "mean colour", ((C[:, 3 * x:3 * x + 3] * a[:, None]).sum(0) / a.sum()).round(3))
        here = keep & (H[F].max(1) > HALO[1]) if k else keep
        out |= {f"{name}.{a_}": v for a_, v in (("P", P + N * (H * share[k] * (1 - .7 * held))[:, None]), ("B", P + N * (H * share[k])[:, None]), ("N", way), ("UV", UV), ("J", J), ("W", W), ("F", F[here & ~hid[F].all(1)]), ("back", F[here & hid[F].all(1)]))}
    # the skin itself is darker where the layers cover it
    r, U = max(size // 170, 3), np.clip((UV * size).astype(int), 0, size - 1)
    on, over = np.zeros((size, size), "f4"), np.zeros((size, size), "f4")
    on[yy, xx], over[yy, xx] = 1, 1 - clear[yy, xx]

    def mean(a):
        b = np.pad(a.astype(float), ((r + 1, r), (r + 1, r))).cumsum(0).cumsum(1)
        return b[2 * r + 1:, 2 * r + 1:] - b[:-2 * r - 1, 2 * r + 1:] - b[2 * r + 1:, :-2 * r - 1] + b[:-2 * r - 1, :-2 * r - 1]
    seen = spread((mean(over) / np.maximum(mean(on), 1))[U[:, 1], U[:, 0]], F, 3)
    pale = ramp(g.pale[g.skin[part]], .25, .45)                           # white fur is light deep down
    out[f"{part}.C"] = np.repeat((1 - (1 - DEEP[part]) * (1 - .85 * pale) * ramp(seen, .30, .75) * ramp(H, .0010, .0060))[:, None], 3, 1).astype("f4")
    say(part, "covered", np.percentile(seen, (5, 50, 95)).round(2), "its own skin's light under them", np.percentile(out[f"{part}.C"][:, 0], (5, 50, 95)).round(2))


# ------------------------------------------------------------------------------------------------------------------------- strips of hair
COLS, ROWS = 16, 8                                                        # of the strips' picture; every other row hangs upside down, so that thin ends meet thin ends and roots roots
HEAD = 1.20                                                               # how much lighter the picture is than the hair: the corners make up for it
#        the part of the body: how far the strips stand from each other, how wide they are (share of that), how many of a hundred stand out from the rest
GAPS = {EAR: (.0130, .95, 0), FACE: (.0210, 1.1, 0), CHEEK: (.0225, 1.40, 26), RUFF: (.0265, 1.45, 30), BREAST: (.0250, 1.50, 30), BELLY: (.0250, 1.50, 32), BODY: (.0380, 1.18, 12), LIMB: (.0215, 1.05, 0), BREECH: (.0250, 1.50, 30), TAIL: (.0150, 3.20, 18)}
LIGHT = {EAR: .80, FACE: 1.02, CHEEK: 1.04, RUFF: 1.04, BREAST: 1.05, BELLY: 1.08, BODY: 1.02, LIMB: 1., BREECH: 1.04, TAIL: 1.04}
#        where a strip begins along its hairs, and how long it is at most: what lies deeper is hidden in the cushion and only costs
START = {EAR: (0, 9), FACE: (0, 9), CHEEK: (.10, .16), RUFF: (.40, .16), BREAST: (.40, .17), BELLY: (.35, .18), BODY: (.42, .13), LIMB: (0, 9), BREECH: (.25, .13), TAIL: (.30, .25)}
FREE = (CHEEK, RUFF, BREAST, BELLY, BREECH, TAIL)                         # long hair that stands off


def apart(P, gap, first):
    """Of places P those that stand at least `gap` apart, the ones with the highest `first` before the others."""
    free, took = np.ones(len(P), bool), np.zeros(len(P), bool)
    for _ in range(16):
        k = np.flatnonzero(free)
        if len(k) < 2:
            took[k] = True
            break
        d, j = cKDTree(P[k]).query(P[k], k=min(40, len(k)), distance_upper_bound=float(gap.max()), workers=CORES)
        near = np.isfinite(d) & (d < np.minimum(gap[k][:, None], np.where(np.isfinite(d), gap[k][np.minimum(j, len(k) - 1)], 0)))
        j = np.minimum(j, len(k) - 1)
        best = (np.where(near, first[k][j], -1).max(1) <= first[k])
        took[k[best]] = True
        gone = np.zeros(len(k), bool)
        gone[j[best][near[best]]] = True
        free[k[gone | best]] = False
    return np.flatnonzero(took)


def kinds(A, many, rng):
    """k-means: which of `many` groups each row of A belongs to."""
    M = A[rng.integers(0, len(A), 1)]
    for _ in range(many - 1):                                             # the first middles far from each other
        d = cKDTree(M).query(A)[0] ** 2
        M = np.r_[M, A[rng.choice(len(A), 1, p=d / d.sum())]]
    for _ in range(30):
        i = cKDTree(M).query(A)[1]
        n = np.bincount(i, minlength=many)
        M = np.where(n[:, None] > 0, np.stack([np.bincount(i, A[:, k], many) for k in range(A.shape[1])], 1) / np.maximum(n, 1)[:, None], M)
    return i, M


def pressed(g, P):
    """0 to 1: how much the tack beside it holds the fur down."""
    import saddle
    return 1 - ramp(cKDTree(g.S[saddle.covered(g.S)]).query(P)[0], .015, .15)


def nape(g):
    """0 to 1: the nape, where the fur lies smooth and close, or the edge behind the skull shows from the saddle."""
    return ramp(g.root[:, 1], 1.80, 1.95) * ramp(g.n[:, 1], .20, .55) * ramp(g.root[:, 2], .85, 1.05)


def strips(scale=100):
    """Which strands lead a strip, its shape in five places, its kind of colour, its field of the picture -> strips.npz and the picture."""
    g, rng = Groom(), np.random.default_rng(5)
    X, n, region, long = g.full, g.n, g.region.astype(int), g.long
    gap, wide, outs = (np.array([GAPS[k][i] for k in range(len(KIND))])[region] for i in range(3))
    gap = gap * scale / 100 * np.where(region == TAIL, 1 - .52 * ramp(-g.root[:, 2], 2.05, 2.5), 1)          # seen from the saddle, the brush's end is all there is of it
    gap = gap * (1 - .32 * nape(g))
    ok = (g.stiff > .5) & (region != EAR) & (long > np.where(region == FACE, .026, .018)) & (g.gap > .24) & ~((region == FACE) & (g.root[:, 2] > 1.93)) & (g.leather > 1.05)
    ok |= (region == EAR) & (long > .050) & (g.inside > .55) & (g.family == 3)                                # the long hair of the ears' insides; their short down is in the skin's picture
    k = np.flatnonzero(ok)
    k = k[rng.random(len(k)) < np.clip(9. / (gap[k] ** 2 * 60000), .02, 1)]
    k = k[apart(g.root[k].astype(float), gap[k], rng.random(len(k)))]
    say("strips:", len(k), {o: int((region[k] == i).sum()) for i, o in enumerate(KIND)})
    # where none passes, one more: the strand whose middle comes nearest
    can = np.flatnonzero(ok & (long > .03))
    tc, want = cKDTree(X[can][:, 2]), np.flatnonzero((g.high > .006) & (g.top > -.02))
    for _ in range(1):
        L = X[k]
        d = cKDTree(np.concatenate([L[:, 1], L[:, 2], L[:, 3], .5 * (L[:, 1] + L[:, 2]), .5 * (L[:, 2] + L[:, 3])])).query(g.P[want] + g.N[want] * g.high[want][:, None] * .6, workers=CORES)[0]
        bald = want[d > .030]
        e, j = tc.query(g.P[bald] + g.N[bald] * g.high[bald][:, None] * .6, workers=CORES)
        new = np.setdiff1d(np.unique(can[j[e < .030]]), k)
        if not len(new):
            break
        new = new[apart(X[new][:, 2].astype(float), np.full(len(new), .034), rng.random(len(new)) + 2 * long[new])]
        k = np.r_[k, new]
        say("bare places", len(bald), "of", len(want), "more strips", len(new))
    # shape: the middle of the strands around it that lie as it does
    tree = cKDTree(g.root)
    j = tree.query(g.root[k], k=16, workers=CORES)[1]
    same = ((n[j] * n[k][:, None]).sum(-1) > .5) & (region[j] == region[k][:, None])
    w = (same * np.exp(-((long[j] / long[k][:, None] - 1) / .35) ** 2))[..., None, None]
    C = X[k][:, :1] + .40 * (X[k] - X[k][:, :1]) + .60 * ((X[j] - X[j][:, :, :1]) * w).sum(1) / np.maximum(w.sum(1), 1e-9)
    # its colour: that of the hairs round it that are of the same sort as most of its nearest nine
    F_ = g.family[j].astype(int)
    votes = np.stack([((F_ == s) & same)[:, :10].sum(1) for s in range(F_.max() + 1)], 1)          # an ear is thin: not the black hairs of its back
    sort = votes.argmax(1)
    pick = (F_ == sort[:, None]) & same
    pick[~pick.any(1), 0] = True
    cw = pick / pick.sum(1, keepdims=True)
    col = {c: (g.C[c][j] * cw[..., None, None]).sum(1) for c in COATS}                                          # [strip, 5, 3]
    feel = np.concatenate([srgb(col[c][:, a]) * b for c, b in (("red", 1.), ("arctic", .8)) for a, b in ((1, .35 * b), (3, b), (4, .7 * b))], 1)
    many = 36
    kind, _ = kinds(feel, many, rng)
    u = rng.random(len(k))                                                # low ones and high ones
    out = (rng.random(len(k)) < outs[k] / 100) & (long[k] > .055)
    R0 = g.root[k]
    calm = nape(g)[k]
    fold = ramp(-R0[:, 2], .25, .40) * ramp(1.42 - R0[:, 1], 0, .10) * (region[k] == BELLY)             # between belly and thigh: no wild hairs across the leg
    dark = np.stack([col[c][:, 3].mean(-1) for c in COATS], 1)[:, 0] < .06
    out &= (rng.random(len(k)) > np.maximum(calm, fold)) & ~((region[k] == TAIL) & dark)
    u = np.where(out, 1.25, u * (1 - .45 * calm))
    end = (region[k] == TAIL) * ramp(-R0[:, 2], 2.2, 2.5)                 # the brush's end stands against the sky from every side: strips turned every way round and of every length, or it ends in points
    out &= rng.random(len(k)) > end
    C = np.where(out[:, None, None], C[:, :1] + 1.12 * (C - C[:, :1]), C)
    free = np.isin(region[k], FREE)
    stray = rng.normal(size=(len(k), 3)) * np.where(free, .035, .02)[:, None] * long[k][:, None]          # no two point quite the same way, none is quite as long as the next
    C = C[:, :1] + (C - C[:, :1]) * np.where(free, rng.uniform(.84, 1.08, len(k)), rng.uniform(.9, 1.06, len(k)))[:, None, None] * (1 - end * rng.uniform(-.04, .55, len(k)))[:, None, None] + stray[:, None] * (STEPS ** 1.4)[None, :, None]
    first, most = np.array([START[a] for a in range(len(KIND))])[region[k]].T
    first = np.clip(1 - most / long[k], first, .80)
    first = np.where((region[k] == TAIL) & (g.root[k][:, 2] < -2.45), np.minimum(first, .25), first)          # the brush's very end: one looks along the hairs into it
    s_ = first[:, None] + (1 - first[:, None]) * STEPS
    a_ = np.clip(np.searchsorted(STEPS, s_) - 1, 0, 3)
    u_, row = ((s_ - STEPS[a_]) / (STEPS[a_ + 1] - STEPS[a_]))[..., None], np.arange(len(k))[:, None]
    C = C[row, a_] * (1 - u_) + C[row, a_ + 1] * u_
    # fields: every kind of colour gets as many as it has strips, at least two; a third of them thin ones, or short ones where its hair is short
    n_ = np.bincount(kind, minlength=many)
    share = np.maximum(2, np.floor(n_ / n_.sum() * (COLS * ROWS - many))).astype(int)
    while share.sum() > COLS * ROWS:
        share[share.argmax()] -= 1
    while share.sum() < COLS * ROWS:
        share[(n_ / share).argmax()] += 1
    field, fields = np.zeros(len(k), int), []
    for a in range(many):
        me = np.flatnonzero(kind == a)
        short = np.median(long[k[me]]) < .06 if len(me) else False
        thin = max(1, round(share[a] * .38))
        base = len(fields)
        fields += [(a, "short" if short else "wispy" if s < thin else "dense") for s in range(share[a])]
        wisp = out[me] | (u[me] > .72) | (rng.random(len(me)) < .65 * end[me])
        field[me] = base + np.where(wisp & (not short), rng.integers(0, thin, len(me)), rng.integers(0 if short else thin, share[a], len(me)) if share[a] > thin else 0)
    # how light it is beside the others of its kind; the kind's own colour is in the picture
    lum = np.stack([col[c][:, 3:].mean((1, 2)) for c in COATS], 1)
    mid = np.stack([np.bincount(kind, lum[:, x], many) / np.maximum(n_, 1) for x in range(2)], 1)
    gain = np.exp(np.clip(np.log(lum / mid[kind]).mean(1), -.30, .22))
    hairs = {a: j[me][pick[me]] for a in range(many) if len(me := np.flatnonzero(kind == a))}
    paint_fields(g, fields, hairs, rng)
    np.savez(OUT / "strips.npz", C=C.astype("f4"), n=n[k], long=long[k] * (1 - first), wide=(gap[k] * wide[k] * (1 + 1.5 * end) * rng.uniform(.82, 1.25, len(k)) * np.interp(long[k], (.03, .10, .30), (.8, 1, 1.12))).astype("f4"), field=field, tier=u.astype("f4"), region=region[k], roll=np.where(rng.random(len(k)) < np.maximum(end, .40 * free * (1 - calm)), rng.uniform(-1.45, 1.45, len(k)), rng.normal(0, .36, len(k))).astype("f4"),
             out=out, calm=calm.astype('f4'), pale=col["red"][:, 3].min(-1) > .30, lock=((1 - np.where(col["red"][:, 3].min(-1) > .30, .08, .24) * rng.random(len(k)) ** 1.3) * gain * (1 - .22 * fold)).astype("f4"), kind=kind)
    say("strips", len(k), "in", many, "kinds of colour; fields a kind", share.min(), "to", share.max(), {o: int((region[k] == i).sum()) for i, o in enumerate(KIND)})


def paint_fields(g, fields, hairs, rng, size=2048, SS=2):
    """fur_albedo.png for every coat, fur_normal.png: each field a lock of real hairs of one kind of colour, thin at their ends, none reaching the edge of its field."""
    w, h = size * SS // COLS, size * SS // ROWS
    n = 3 * len(COATS)
    val, al, lean = np.zeros((h * ROWS, w * COLS, n), "f4"), np.zeros((h * ROWS, w * COLS), "f4"), np.zeros((h * ROWS, w * COLS), "f4")
    t = np.linspace(0, 1, h * 2)
    s = np.clip(np.searchsorted(STEPS, t) - 1, 0, 3)
    f = ((t - STEPS[s]) / (STEPS[s + 1] - STEPS[s]))[:, None]
    for v, (kind, how) in enumerate(fields):
        count, wool, wide, low = dict(dense=(150, 60, (1.5, 2.6), .32), wispy=(60, 0, (1.4, 2.3), .30), short=(110, 34, (2.0, 3.2), .50))[how]
        x0, y0 = (v % COLS) * w, (v // COLS) * h
        who = rng.choice(hairs[kind], count)
        own = np.concatenate([g.C[c][who] for c in COATS], -1)            # [hair, 5, both coats]
        for k in range(count):
            r = float(rng.uniform(.05, .95))
            woolly = k < wool                                             # short crinkled hair underneath, that fills the gaps between the long
            ln = rng.uniform(.30, .58) if woolly else low + (.975 - low) * rng.random() ** .85          # every length: a strip thins out hair by hair and has no point
            ln = float(ln * (1 - .30 * (2 * abs(r - .5)) ** 3))
            wave, turn = (.030, 13.) if woolly else (.020, 4.5)
            x = r + (r - .5) * .06 * t + wave * np.sin(rng.uniform(0, 6.28) + t * ln * turn) * t ** .5 + rng.normal(0, .075) * t ** 1.4
            thick = SS * rng.uniform(*wide) * (1 - .80 * t ** 1.5) * (.75 + .25 * ramp(t, 0, .15))
            px, py = x.clip(.02, .98) * (w - 1), t * ln * (h - 1)
            tone = (own[k][s] * (1 - f) + own[k][s + 1] * f) * (.90 + .10 * k / count)
            a0 = rng.uniform(0, .42)
            m0 = ramp(t * ln, a0, a0 + rng.uniform(.12, .28))             # no two begin side by side: a strip has no edge where it comes out of the coat
            for o in range(-int(np.ceil(thick.max() / 2)) - 1, int(np.ceil(thick.max() / 2)) + 2):
                at = np.floor(px) + o
                d = at + .5 - px
                cover = np.clip(thick / 2 + .5 - np.abs(d), 0, 1) * np.minimum(thick, 1) * m0 * (1 - .55 * ramp(t, .55, 1)) * (ramp(x, .02, .11) * ramp(1 - x, .02, .11))
                m = (cover > .01) & (at >= 0) & (at < w)
                X_, Y_, a = at[m].astype(int) + x0, py[m].astype(int), cover[m]
                Y_ = y0 + (Y_ if v // COLS % 2 == 0 else h - 1 - Y_)
                a0 = al[Y_, X_]
                k0 = a / np.maximum(a + a0 * (1 - a), 1e-6)
                val[Y_, X_] = val[Y_, X_] * (1 - k0[:, None]) + tone[m] * k0[:, None]
                lean[Y_, X_] = lean[Y_, X_] * (1 - k0) + np.clip(d[m] / np.maximum(thick[m] / 2, .5), -1, 1) * k0
                al[Y_, X_] = np.maximum(a0, a)
    have = al > .02
    val, lean = bleed(val, have, 60), bleed(lean[..., None], have, 10)[..., 0]
    small = lambda a: a.reshape(size, SS, size, SS, -1).mean((1, 3)).squeeze()  # noqa: E731
    val, al, lean = small(val), small(al), small(lean)
    r = (np.arange(size) % (size // ROWS)) / (size // ROWS)
    r = np.where(np.arange(size) // (size // ROWS) % 2 == 0, r, 1 - r)     # 0 at the root
    for x, c in enumerate(COATS):
        a = val[..., 3 * x:3 * x + 3] * HEAD
        if c == "arctic":                                                 # white hair is light down to its root; the corners darken both coats alike
            red = val[..., :3].min(-1, keepdims=True) > .30
            a = a * np.where(red, 1.05, 1.08 + .45 * (1 - ramp(r, 0, .70))[:, None, None])
        else:
            a = a * np.where(a.min(-1, keepdims=True) > .22, 1 + (1 - ramp(r, 0, .60))[:, None, None] * np.array([.34, .30, .23]), 1)          # the shade in white fur is weak and warm
        picture(OUT / f"{'' if c == 'red' else c + '_'}fur_albedo.png", np.concatenate([srgb(a), al[..., None]], -1))
    picture(OUT / "fur_normal.png", unit(np.stack([lean * .6, 0 * lean, np.ones_like(lean)], -1)) * .5 + .5)
    say("the strips' picture covers", {q: round(float(np.mean([al[v // COLS * size // ROWS:(v // COLS + 1) * size // ROWS, v % COLS * size // COLS:(v % COLS + 1) * size // COLS].mean() for v, (_, o) in enumerate(fields) if o == q] or [0])), 2) for q in ("dense", "wispy", "short")})


def four(D):
    J = np.argsort(-D, 1, kind="stable")[:, :4]
    W = np.take_along_axis(D, J, 1).astype(float)
    W = np.where(W < .012, 0, W)
    W = W / np.maximum(W.sum(1, keepdims=True), 1e-9)
    return np.where(W > 0, J, 0), W


def facing(g, c, N, way, region):
    """Where a strip looks. One that lies on the skin looks as the skin does; one that stands up from it has no such side, and seen from its back it is lit from below and dark: so the brush's hairs look away from
    the brush's middle, and those in an ear out of the ear (it is thin: the nearest skin may be that of its back)."""
    lies = np.abs((N * way).sum(-1))
    want, much = unit(c * (1, 0, 0) + (0, .6, 0) + .8 * N), ramp(lies, .70, .92)
    t = np.flatnonzero(region == TAIL)
    if len(t):
        R = g.root[(g.region == TAIL)]
        b = np.linspace(R[:, 2].min(), R[:, 2].max(), 24)
        i = np.digitize(R[:, 2], b)
        z, y = (np.array([v[i == k].mean() for k in range(1, 24) if (i == k).sum() > 50]) for v in (R[:, 2], R[:, 1]))
        off = c[t] - np.stack([0 * c[t][..., 0], np.interp(c[t][..., 2], z, y), c[t][..., 2]], -1)
        want[t] = unit(off + (0, .03, 0))
        much[t] = np.maximum(ramp(lies[t], .45, .80), ramp(-c[t][:, :1, 2], 2.35, 2.65))
    e = np.flatnonzero(region == EAR)
    if len(e):
        k = np.flatnonzero((g.region == EAR) & (g.inside > .7))
        d, j = cKDTree(g.root[k]).query(c[e][:, 0], k=400, distance_upper_bound=.12, workers=CORES)
        j = k[np.minimum(j, len(k) - 1)]
        want[e] = unit((g.n[j] * np.isfinite(d)[..., None]).sum(1))[:, None]
        much[e] = 1
    n = N * (1 - much[..., None]) + want * much[..., None]
    n = n - way * (n * way).sum(-1, keepdims=True)
    return np.where(np.linalg.norm(n, axis=-1, keepdims=True) > .05, unit(n), N)


RIDER = (0, 3.2, -9.7)                                                    # where the player looks from


def under(c, N, way, region):
    """0 to 1: how much of a strip's underside the rider sees: hair on the back, the nape and the brush that points at the rider. The game turns the direction round on a strip's back, so it would be lit by the ground alone."""
    to = unit(np.array(RIDER) - c)
    brush = (region == TAIL)[:, None]
    return ramp(-(N * to).sum(-1), -.12, .10) * ramp((way * to).sum(-1), .60, .85) * (region != EAR)[:, None] * np.where(brush, ramp(N[..., 1], 0, .35), ramp(N[..., 1], .25, .55))


#        by level: how much farther apart the strips stand, how many pieces long they may be, which parts of the body have any, how much farther apart in the brush
LESS = {1: (2.4, 3, range(10), 1.75), 2: (3.1, 1, (CHEEK, RUFF, BREAST, BELLY, BODY, BREECH, TAIL), 3.0), 3: (6.5, 1, (CHEEK, RUFF, BREAST, BREECH, TAIL), 5.2)}


def hem(g, z):
    """The back edge of the thighs, below the brush's root: standing, the brush hides it, so hardly any strip was put there; with the hind legs under the body it lies open, a bald edge with a corner, as if cut from paper.
    Tufts of the thigh's own colours hang over it, each fixed where it grows. They come on top of the finished strips: nothing else changes."""
    x, y, a = np.abs(g.root[:, 0]), g.root[:, 1], g.root[:, 2]
    k = np.flatnonzero((g.region != TAIL) & (g.region != EAR) & (a < -.86) & (y > .98) & (y < 1.47) & (x > .04) & (x < .40) & (g.n[:, 2] < .25) & (g.n[:, 1] > -.75))
    rng = np.random.default_rng(12)
    k = k[apart(g.root[k].astype(float), np.full(len(k), .0235), rng.random(len(k)))]
    root, n, along = g.root[k].astype(float), g.n[k].astype(float), unit(g.full[k][:, 3] - g.full[k][:, 0])
    long = rng.uniform(.085, .150, len(k)) * ramp(y[k], .95, 1.10)
    S, N = g.S, g.SN                                                            # the fold between the thighs grew no hair at all: at rest as small as a hand, in the gallop drawn out to the very edge and its corner. There they stand on the skin itself, and off it
    j = np.flatnonzero((S[:, 2] > -1.17) & (S[:, 2] < -.96) & (S[:, 1] > 1.10) & (S[:, 1] < 1.30) & (np.abs(S[:, 0]) < .27) & ((N[:, 1] < -.10) | (N[:, 2] < -.25)) & (N[:, 2] < .75))
    j = j[apart(S[j], np.full(len(j), .0165), rng.random(len(j)))]
    back = np.array([0, -.35, -1.])
    root, n, along = np.r_[root, S[j]], np.r_[n, N[j]], np.r_[along, unit(back - N[j] * (N[j] @ back)[:, None])]
    fold = np.arange(len(root)) >= len(k)
    long = np.r_[long, rng.uniform(.085, .165, len(j))]
    old = np.flatnonzero((z["region"] != TAIL) & (z["region"] != EAR) & ~z["pale"])
    d, j = cKDTree(np.c_[z["C"][old][:, 0], .12 * z["n"][old]]).query(np.c_[root, .12 * n], k=5)
    j = old[j[np.arange(len(root)), rng.integers(0, 5, len(root))]]              # the looks of a strip nearby
    way = unit(np.where(fold, .60, .75)[:, None] * along + np.where(fold, .80, .55)[:, None] * n + rng.normal(0, .14, (len(root), 3)))
    t = STEPS[None, :, None]
    C = root[:, None] + long[:, None, None] * (way[:, None] * t + t ** 2 * np.where(fold, .5, 1.)[:, None, None] * np.array([0, -.42, -.12]))
    k = root
    new = {q: z[q][j] for q in z} | dict(C=C.astype("f4"), n=n.astype("f4"), long=long.astype("f4"), wide=(.030 * rng.uniform(.8, 1.3, len(k))).astype("f4"), region=np.full(len(k), BREECH), calm=np.zeros(len(k), "f4"), out=np.zeros(len(k), bool), tier=rng.random(len(k)).astype("f4"), roll=rng.normal(0, .5, len(k)).astype("f4"))
    say("tufts over the thighs' back edge:", len(k), "of", len(z["C"]), "strips")
    return {q: np.concatenate([z[q], np.asarray(new[q], z[q].dtype)]) for q in z}, len(z["C"])


def hung(bare=0, level=0):
    """The strips of strips.npz as parts of a model: P N UV C F J W, no part with more corners than one may have -> hung.npz (hung_bare.npz: also where the tack lies; _lod1 ... : fewer and wider ones)."""
    import saddle
    g = Groom()
    z, own = hem(g, dict(np.load(OUT / "strips.npz")))
    many = len(glb.read(MODEL / "fox.glb")[0]["skins"][0]["joints"])
    C, long, region = z["C"].astype(float), z["long"].astype(float), z["region"].astype(int)
    keep, short = np.ones(len(C), bool), np.ones(len(C))
    held = np.zeros(len(C))
    if not bare:
        keep, held = ~saddle.covered(C[:, 0]), pressed(g, C[:, 0])
        z["tier"], z["out"] = z["tier"] * (1 - .8 * held), z["out"] & (held < .4)
        s = np.linspace(0, 1, 11)                                         # a strip that would hang over the tack ends before it, or lies below it
        a = np.clip(np.searchsorted(STEPS, s) - 1, 0, 3)
        u = ((s - STEPS[a]) / (STEPS[a + 1] - STEPS[a]))[None, :, None]
        on = saddle.covered((C[:, a] * (1 - u) + C[:, a + 1] * u).reshape(-1, 3)).reshape(len(C), -1)
        short = np.where(on.any(1), np.clip(s[on.argmax(1)] - .02, .25, 1), 1)
    C, long = C[:, :1] + (C - C[:, :1]) * short[:, None, None], long * short
    seg = np.where(long > .17, 4, np.where(long > .070, 3, 2))
    if level:
        more, most, where, brush = LESS[level]
        more = np.where(region == TAIL, brush, more)
        gap = np.array([GAPS[k][0] for k in range(len(KIND))])[region]
        k = np.flatnonzero(keep & np.isin(region, list(where)))
        k = k[apart(C[k][:, 0], gap[k] * more[k], np.random.default_rng(3).random(len(k)) + .4 * z["out"][k] + .4 * np.minimum(z["tier"][k], 1))]
        keep, z["wide"], seg = np.isin(np.arange(len(C)), k), np.minimum(z["wide"] * more ** .9, np.maximum(z["wide"], .11)), np.minimum(seg, most)
    light = np.array([LIGHT[k] for k in range(len(KIND))])
    stand = np.where(np.isin(region, (CHEEK, RUFF)), .085, .050)          # how steeply it comes out of the cushion: the ruff frames the face
    rows, base = {k: [] for k in ("P", "N", "look", "out", "UV", "C", "bend", "root", "rootN", "F", "region", "fits")}, 0
    lost = []
    doubled = 0
    for m in (1, 2, 3, 4):
        i = np.flatnonzero((seg == m) & keep)
        if not len(i):
            continue
        s = np.linspace(.04, 1.14, m + 1)                                 # the picture thins out towards the tip: the strip is that much longer than its hairs
        a = np.clip(np.searchsorted(STEPS, s) - 1, 0, 3)
        u = ((s - STEPS[a]) / (STEPS[a + 1] - STEPS[a]))[None, :, None]
        c = C[i][:, a] * (1 - u) + C[i][:, a + 1] * u
        d, j = g.tS.query(c.reshape(-1, 3), k=6, workers=CORES)
        w = 1 / (d + .003)
        w /= w.sum(1, keepdims=True)
        N = unit((g.SN[j] * w[..., None]).sum(1)).reshape(c.shape)
        h = (((c.reshape(-1, 3)[:, None] - g.S[j]) * g.SN[j]).sum(-1) * w).sum(1).reshape(c.shape[:2])
        E = (g.puff[g.SI[j]] * w).sum(1).reshape(c.shape[:2]) * (1 - .7 * held[i][:, None])
        Nr = unit((g.round[g.SI[j]] * w[..., None]).sum(1)).reshape(c.shape)
        r = np.linspace(0, 1, m + 1)[None]
        tier, free = z["tier"][i][:, None], np.isin(region[i], FREE)[:, None]
        L_, low = long[i][:, None], np.minimum(1, E[:, :1] / .02)
        E = np.minimum(E, E[:, :1] + .30 * L_ * r + .004)                 # where rump and brush meet, a strip doesn't jump from one's cushion onto the other's
        lay = E - (.002 + .012 * low) * (1 - r) ** 2 + (.002 + (stand[i][:, None] * (1 + 4 * tier)) * L_ * (1 - .8 * held[i][:, None]) * (1 - .5 * z["calm"][i][:, None])) * r ** 1.1          # from just inside the cushion out over it
        q = np.clip(h, lay, lay + np.where((region[i] == TAIL)[:, None], .46 + .5 * ramp(-C[i][:, :1, 2], 2.2, 2.6), np.where(free, .40, .10)) * L_ * r + .002)
        q = np.where((region[i] == EAR)[:, None], h, q)
        thigh = np.isin(region[i], (BELLY, LIMB, BREECH)) & (C[i][:, 0, 2] < -.1) & (c[:, -1, 1] < 1.50)
        dark = ((g.pale[g.SI[j]] * w).sum(1).reshape(c.shape[:2])[:, -1] < .12) & (((c[:, -1, 1] < 1.05) & (C[i][:, 0, 2] > -.2)) | thigh)          # white hair of the breast hangs before a black leg, it doesn't lie on it, nor does the belly's on the thigh
        was = np.linalg.norm(np.diff(c, axis=1), axis=-1)
        edge = (i >= own)[:, None]
        c = np.where(edge[..., None], c + z["n"][i][:, None] * .6 * E[:, :1, None], c + N * (q - h)[..., None])
        now = np.linalg.norm(np.diff(c, axis=1), axis=-1)
        fits = (region[i] == EAR) | ((now < 1.7 * was + .012).all(1) & ((N[:, :1] * N).sum(-1).min(1) > -.2) & ~(dark & z["pale"][i])) | edge[:, 0]          # its tip lies nearer to another part of the body than its own, thigh and brush: laid onto that it would stand across the gap
        way = unit(np.gradient(c, axis=1))
        N = facing(g, c, N, way, region[i])
        two_ = np.isin(region[i], FREE + (EAR,)) | edge[:, 0] if level < 2 else np.isin(region[i], (TAIL,))          # what stands off is seen from both sides: a second face with the same light, or the game would turn the light round
        look = np.where((region[i] == EAR)[:, None, None], N, Nr)         # lit like the cushion they stand on
        side = unit(np.cross(N, way))
        roll = (z["roll"][i][:, None] * np.maximum(.4 + .6 * r, np.abs(z["roll"][i][:, None]) > .9))[..., None]
        flat = unit(side * np.cos(roll) + np.cross(way, side) * np.sin(roll))
        b = (z["wide"][i][:, None] * np.interp(r[0], (0, .3, 1), (.85, 1., .84)))[..., None] * flat / 2
        V, NN = np.stack([c - b, c + b], 2), unit(np.stack([look - .22 * side, look + .22 * side], 2))
        x0, y0 = (z["field"][i] % COLS) / COLS, z["field"][i] // COLS
        uu = np.stack([x0 + .0012, x0 + 1 / COLS - .0012], 1)
        uu = np.where((np.random.default_rng(m).random(len(i)) < .5)[:, None], uu[:, ::-1], uu)
        e = np.linspace(.004, .996, m + 1)[None]
        vv = (y0[:, None] + np.where((y0 % 2 == 0)[:, None], e, 1 - e)) / ROWS
        foot = np.maximum(np.where(z["pale"][i], .91, .74), np.maximum(.70 + .20 * z["calm"][i], np.where((region[i] == TAIL) & (C[i][:, 0, 2] > -1.5), .84, 0)))[:, None]
        tone = (foot + (1.02 - foot) * ramp(r, .0, .70)) * np.where(z["pale"][i][:, None], .95 + .07 * np.minimum(tier, 1), .93 + .10 * np.minimum(tier, 1)) * (z["lock"] * light[region])[i][:, None]          # dark at the root, low locks in the shade of the high ones, none quite like the next
        tone = np.where(z["out"][i][:, None], (.86 + .20 * ramp(r, 0, .5)) * np.minimum(z["lock"][i][:, None], 1.05), tone)
        rows["P"].append(V.reshape(-1, 3)), rows["N"].append(NN.reshape(-1, 3)), rows["look"].append(np.repeat(N.reshape(-1, 3), 2, 0)), rows["out"].append(rows["look"][-1])
        rows["UV"].append(np.stack([np.broadcast_to(uu[:, None], (len(i), m + 1, 2)), np.broadcast_to(vv[..., None], (len(i), m + 1, 2))], -1).reshape(-1, 2))
        rows["C"].append(np.repeat(np.clip(tone / HEAD, 0, 1).reshape(-1), 2)[:, None].repeat(3, 1))
        much = np.where(region[i] == TAIL, 1., np.where(np.isin(region[i], (CHEEK, FACE)), .35, .75))[:, None] * ~edge
        rows["bend"].append(np.repeat((r * much).reshape(-1), 2))
        rows["root"].append(np.repeat(np.repeat(c[:, :1], m + 1, 1).reshape(-1, 3), 2, 0)), rows["rootN"].append(np.repeat(np.repeat(z["n"][i][:, None], m + 1, 1).reshape(-1, 3), 2, 0))
        k = np.concatenate([[(2 * p, 2 * p + 1, 2 * p + 2), (2 * p + 1, 2 * p + 3, 2 * p + 2)] for p in range(m)])
        rows["F"].append((k[None] + (np.arange(len(i)) * 2 * (m + 1))[:, None, None]).reshape(-1, 3) + base)
        rows["region"].append(np.repeat(region[i], 2 * (m + 1)))
        base += len(i) * 2 * (m + 1)
        rows["fits"].append(np.repeat(fits, len(k))), lost.append(int((~fits).sum()))
        twice = np.flatnonzero(two_)
        if len(twice):
            pick = lambda k: rows[k][-1].reshape(len(i), 2 * (m + 1), -1)[twice]  # noqa: E731
            for a, b in (("P", (-1, 3)), ("N", (-1, 3)), ("UV", (-1, 2)), ("C", (-1, 3)), ("out", (-1, 3)), ("bend", -1), ("root", (-1, 3)), ("rootN", (-1, 3)), ("region", -1)):
                rows[a].append(pick(a).reshape(b))
            rows["look"].append(-rows["look"][-1].reshape(len(i), 2 * (m + 1), 3)[twice].reshape(-1, 3))
            rows["F"].append((k[None] + (np.arange(len(twice)) * 2 * (m + 1))[:, None, None]).reshape(-1, 3) + base)
            rows["fits"].append(np.repeat(fits[twice], len(k)))
            base += len(twice) * 2 * (m + 1)
            doubled += len(twice)
    R = {k: np.concatenate(v) for k, v in rows.items()}
    R["F"] = R["F"][R.pop("fits")]
    say("strips left out between two parts of the body:", sum(lost))
    a, b, c = (R["P"][R["F"][:, k]] for k in range(3))
    turned = (np.cross(b - a, c - a) * R["look"][R["F"][:, 0]]).sum(1) < 0
    R["F"][turned] = R["F"][turned][:, ::-1]

    def joints(P, N, k=8):
        """The skin's weights near a place, of skin that looks the same way: a thigh is not the belly."""
        d, j = g.tP.query(P, k=k, workers=CORES)
        w = 1 / (d + .004) * (.02 + np.clip((g.N[j] * N[:, None]).sum(-1), 0, 1))
        w /= w.sum(1, keepdims=True)
        D = np.zeros((len(P), many), "f4")
        for a in range(k):
            for b in range(4):
                np.add.at(D, (np.arange(len(P)), g.J[j[:, a], b]), w[:, a] * g.W[j[:, a], b])
        return D
    bend = R["bend"][:, None]
    J, W = four(joints(R["root"], R["rootN"]) * (1 - bend) + joints(R["P"], R["out"]) * bend)          # rooted in one place, and long hair lies along the skin it reaches over: so it stays closed where the back bends
    group = np.array([0, 0, 0, 0, 1, 1, 2, 2, 2, 3])[R["region"]]
    out, at = {}, 0
    for p in np.unique(group):
        F = R["F"][group[R["F"][:, 0]] == p]
        while len(F):
            use, take = np.unique(F), len(F)
            if len(use) > 65000:
                new = np.zeros(F.size, int)
                new[np.unique(F.ravel(), return_index=True)[1]] = 1
                take = int(np.searchsorted(np.cumsum(new.reshape(-1, 3).sum(1)), 65000 - 8))
                while take < len(F) and F[take].min() <= F[:take].max():      # not through the middle of a strip
                    take -= 1
            part, F = F[:take], F[take:]
            use, f = np.unique(part, return_inverse=True)
            at += 1
            out |= {f"fur_{at}.{k}": R[k][use].astype("f4") for k in ("P", "N", "UV", "C")} | {f"fur_{at}.F": f.reshape(-1, 3), f"fur_{at}.J": J[use], f"fur_{at}.W": W[use].astype("f4")}
            say("part", at, len(part), "triangles", len(use), "corners")
    np.savez(OUT / f"hung{'_bare' * bare}{f'_lod{level}' * (level > 0)}.npz", **out)
    say("together", sum(len(v) for k, v in out.items() if k.endswith(".F")), "triangles of", int(keep.sum()), "strips,", doubled, "with an underside of their own")


# ------------------------------------------------------------------------------------------------------------------------- the files
def ears_of(g, p):
    """Of today's strips those that stand on the ears."""
    F, own = p["F"], np.arange(len(p["P"]))
    while True:
        low = own.copy()
        np.minimum.at(low, F.ravel(), np.repeat(own[F].min(1), 3))
        low = low[low]
        if (low == own).all():
            break
        own = low
    ids, own, size = np.unique(own, return_inverse=True, return_counts=True)
    mid = np.stack([np.bincount(own, p["P"][:, k]) / size for k in range(3)], 1)
    ear = g.region == EAR
    d, j = cKDTree(g.X[ear][:, 2]).query(mid, workers=CORES)
    near = (d < .035) & (np.abs(g.inside[ear][j] - .5) < .1)
    near &= mid[:, 1] > 2.0                                               # the rims; the tufts are new
    say("strips of today that stay on the ears:", int(near.sum()), "of", len(ids))
    return trimmed(p | {"F": F[near[own][F].all(1)]})


def trimmed(p):
    use, f = np.unique(p["F"], return_inverse=True)
    return {k: v[use] for k, v in p.items() if k != "F"} | {"F": f.reshape(-1, 3)}


def far(g, level, bare):
    """A lighter level's own skin with the near one's light on it, and on the first of them one layer of fur."""
    import saddle
    near, raw, z = g.old, parts_of(MODEL / "fox.glb"), np.load(OUT / "layers.npz")
    old = parts_of(MODEL / f"fox_lod{level}.glb")
    rim = ears_of(g, old["hair"]) if level < 3 else None
    if level > 1:                                                         # a skin that holds when the back bends (coarse.py)
        c = np.load(OUT / "skins.npz")
        old |= {p: {k: c[f"{level}.{p}.{k}"] for k in ("P", "N", "UV", "J", "W", "F")} | {"new": True} for p in ("coat", "face")}
    tint, more = {}, {}
    for part, name in (("coat", "layer_1"), ("face", "layer_face")):
        m = old[part]
        d, j = cKDTree(raw[part]["P"]).query(m["P"], k=3)
        w = 1 / (d + .002)
        w = (w / w.sum(1, keepdims=True))[..., None]
        hid = saddle.covered(m["P"]) & (not bare)
        m["P"] = m["P"] + ((near[part]["P"] - raw[part]["P"])[j] * w).sum(1)
        up, way = ((z[f"{name}.{'B' if bare else 'P'}"].astype(float) - near[part]["P"])[j] * w).sum(1), unit((z[f"{name}.N"].astype(float)[j] * w).sum(1))
        tint[part] = (z[f"{part}.C"].astype(float)[j] * w).sum(1)
        if level == 1:
            more[name] = trimmed({"P": m["P"] + up, "N": way} | {k: m[k] for k in ("UV", "J", "W")} | {"F": m["F"][(np.linalg.norm(up, axis=1)[m["F"]].max(1) > .001) & ~hid[m["F"]].all(1)]})
        else:                                                             # farther off the skin itself is the cushion
            on = ramp(np.linalg.norm(up, axis=1), .004, .02)[:, None] * ~hid[:, None]
            m["P"], m["N"] = m["P"] + .94 * up * ~hid[:, None], unit(m["N"] * (1 - on) + way * on)
            tint[part] = .4 + .6 * tint[part]                             # no layer lights it up again
    return old, tint, more | ({"hair": rim} if rim else {})


def files(bare=0, level=0):
    """fox.glb or fox_wild.glb with the new coat, or one of their lighter levels, in $PELT_OUT."""
    g = Groom()
    if level:
        old, tint, more = far(g, level, bare)
        h = np.load(OUT / f"hung{'_bare' * bare}_lod{level}.npz")
        for n in sorted({k.split(".")[0] for k in h.files}):
            more[n] = {k: h[f"{n}.{k}"] for k in ("P", "N", "UV", "C", "F", "J", "W")}
        return model(MODEL / f"fox_lod{level}.glb", OUT / f"fox{'_wild' * bare}_lod{level}.glb", more, tint, ("cloth", "leather") if bare else (), {k: old[k] for k in ("coat", "face")})
    z, h = np.load(OUT / "layers.npz"), np.load(OUT / f"hung{'_bare' * bare}{f'_lod{level}' * (level > 0)}.npz")
    more = {"hair": ears_of(g, g.old["hair"])}
    for n in sorted({k.split(".")[0] for k in h.files}):
        more[n] = {k: h[f"{n}.{k}"] for k in ("P", "N", "UV", "C", "F", "J", "W")}
    for n in sorted({k.split(".")[0] for k in z.files if k.startswith("layer")}):
        p = {k: z[f"{n}.{k}"] for k in ("P", "N", "UV", "F", "J", "W")}
        if bare:
            p |= {"F": np.concatenate([p["F"], z[f"{n}.back"]]), "P": z[f"{n}.B"]}
        more[n] = trimmed(p)
    model(MODEL / "fox.glb", OUT / ("fox_wild.glb" if bare else "fox.glb"), more, {"coat": z["coat.C"], "face": z["face.C"]}, ("cloth", "leather") if bare else (), {k: g.old[k] for k in ("coat", "face")})


def model(src, dst, more, tint, without=(), moved=None):
    """A finished file with its hair taken out and these parts put in: {name: P N UV F J W and, if it has one, C}. tint: the colour of the corners of parts that stay."""
    doc, blob = glb.read(src)
    old = {doc["materials"][p["material"]]["name"]: p for p in doc["meshes"][0]["primitives"]}
    new = {k: doc[k] for k in ("asset", "scene", "scenes", "nodes", "skins")} | {"bufferViews": [], "accessors": [], "materials": []}
    out, prims = bytearray(), []

    def put(raw, kind, code, count, target=None, **also):
        while len(out) % 4:
            out.append(0)
        new["bufferViews"].append({"buffer": 0, "byteOffset": len(out), "byteLength": len(raw)} | ({"target": target} if target else {}))
        new["accessors"].append({"bufferView": len(new["bufferViews"]) - 1, "componentType": code, "count": count, "type": kind, **also})
        out.extend(raw)
        return len(new["accessors"]) - 1

    def again(i, target=None):                                            # byte for byte as it was
        a = doc["accessors"][i]
        v = doc["bufferViews"][a["bufferView"]]
        size = {5121: 1, 5123: 2, 5125: 4, 5126: 4}[a["componentType"]] * {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}[a["type"]]
        assert v.get("byteStride", size) == size
        o = v.get("byteOffset", 0) + a.get("byteOffset", 0)
        return put(bytes(blob[o:o + size * a["count"]]), a["type"], a["componentType"], a["count"], target, **{k: a[k] for k in ("min", "max", "normalized") if k in a})

    def colour(C):
        c = np.c_[np.clip(C, 0, 1), np.ones(len(C))]
        return put((c * 255 + .5).astype("u1").tobytes(), "VEC4", 5121, len(c), 34962, normalized=True)

    def whole(name, p, material):
        P, w = p["P"].astype("<f4"), np.round(p["W"] * 65535)
        w[np.arange(len(w)), w.argmax(1)] += 65535 - w.sum(1)
        assert len(P) <= 65535 and np.isfinite(P).all() and np.isfinite(p["N"]).all() and p["F"].max() < len(P), name
        at = {"POSITION": put(P.tobytes(), "VEC3", 5126, len(P), 34962, min=P.min(0).tolist(), max=P.max(0).tolist()), "NORMAL": put(unit(p["N"]).astype("<f4").tobytes(), "VEC3", 5126, len(P), 34962),
              "TEXCOORD_0": put(p["UV"].astype("<f4").tobytes(), "VEC2", 5126, len(P), 34962), "JOINTS_0": put(p["J"].astype("u1").tobytes(), "VEC4", 5121, len(P), 34962), "WEIGHTS_0": put(w.astype("<u2").tobytes(), "VEC4", 5123, len(P), 34962, normalized=True)}
        if "C" in p:
            at["COLOR_0"] = colour(p["C"])
        prims.append({"attributes": at, "indices": put(p["F"].astype("<u2").tobytes(), "SCALAR", 5123, p["F"].size, 34963), "material": len(new["materials"]), "mode": 4})
        new["materials"].append(material)
    new["skins"][0]["inverseBindMatrices"] = again(doc["skins"][0]["inverseBindMatrices"])
    for name, p in old.items():
        if name == "hair" or name in without:
            continue
        if name in (moved or {}) and "new" in moved[name]:
            whole(name, moved[name] | {"C": tint[name]}, doc["materials"][p["material"]])
            continue
        at = {k: again(i, 34962) for k, i in p["attributes"].items()}
        if name in (moved or {}):
            P = moved[name]["P"].astype("<f4")
            at["POSITION"] = put(P.tobytes(), "VEC3", 5126, len(P), 34962, min=P.min(0).tolist(), max=P.max(0).tolist())
            at["NORMAL"] = put(moved[name]["N"].astype("<f4").tobytes(), "VEC3", 5126, len(P), 34962)
        if name in tint:
            at["COLOR_0"] = colour(tint[name])
        prims.append({"attributes": at, "indices": again(p["indices"], 34963), "material": len(new["materials"]), "mode": 4})
        new["materials"].append(doc["materials"][p["material"]])
    for name, p in more.items():
        if len(p["F"]):
            whole(name, p, {"name": name, "pbrMetallicRoughness": {"metallicFactor": 0, "roughnessFactor": .8}, "alphaMode": "MASK"})
    new["asset"]["generator"] = "art/fox/pelt.py"
    new["meshes"] = [doc["meshes"][0] | {"primitives": prims}]
    glb.write(dst, new, bytes(out))
    F = {m["name"]: new["accessors"][p["indices"]]["count"] // 3 for m, p in zip(new["materials"], prims)}
    say(Path(dst).name, round(Path(dst).stat().st_size / 1e6, 2), "MB", sum(F.values()), "triangles", sum(new["accessors"][p["attributes"]["POSITION"]]["count"] for p in prims), "corners", len(prims), "parts", F)


def truth(many=1000000):
    """The strands themselves for a picture beside the game's fox: places as whole numbers, to be small -> truth.npz."""
    z = np.load(OUT / "strands.npz")
    k = np.sort(np.random.default_rng(1).permutation(len(z["long"]))[:many])
    lo, hi = -3.6, 2.8
    np.savez_compressed(OUT / "truth.npz", X=((z["X"][k] - lo) / (hi - lo) * 65535 + .5).astype("u2"), lo=lo, hi=hi, wide=z["wide"][k].astype("f2"), n=(z["n"][k] * 127).astype("i1"), **{c: (srgb(z["C." + c][k][:, [0, 2, 3, 4]]) * 255 + .5).astype("u1") for c in COATS}, **{"under." + a: v for a, v in np.load(OUT / "under.npz").items()})
    say("truth", len(k), "strands", round((OUT / "truth.npz").stat().st_size / 1e6, 1), "MB")


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    a = sys.argv[1:]
    globals()[a[0]](*map(int, a[1:]))
