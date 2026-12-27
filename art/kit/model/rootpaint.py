#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""The trunk's scales run out over the legs: paint for what roots.py has grown.

  python3 art/kit/model/rootpaint.py croc models/mounts/croc/croc.glb models/textures/croc [--out DIR]

The legs were painted with scales of their own, paler, flat and with sharp joints, up to the line where they leave the trunk: a leg in grey was one with the body, painted it looked stuck on. Here, for each spot
of a leg's paint, by how far it lies outside the trunk (`paint` in art/<key>/roots.json, metres):
  scales   up to the first number the flank's own scales, relief and roughness: laid on flat from `sides` sides, each with a piece of the flank of its own (`from`: windows of the picture, left, top, right, bottom, in
           2048ths, where the scales are clean), as large as they are there. Where two sides meet the higher scale wins, so whole scales overlap and there is no seam; so it does with the leg's own scales, that take
           over up to the second number
  tone     the colour of the flank (`beside`: so much of it from the very place beside the spot, the rest the clean pieces' own), less and less up to the second number, joints as soft as the flank's
  shade    the dark spot that the leg threw on the trunk, and the trunk on the leg, when the shade was baked: it had an edge where the leg stood then. Not darker than this near the root
The relief is turned over from its directions on the flank's picture to the leg's. Nothing else on the pictures changes, and the places on them stay. It starts from the pictures as they were baked, and says so in
the finished ones: a second time is refused."""
import argparse
import json
import sys
import time
from pathlib import Path

import numpy as np
from PIL import Image, PngImagePlugin

sys.path.insert(0, str(Path(__file__).resolve().parent))
LIGHT = np.array([.3, .59, .11])
from roots import ART, Glb, Mesh, blend, ease, near, outside  # noqa: E402


def frames(P, uv, F):
    """Of each triangle: its directions to the right and up on the picture, on the animal, a metre long, and square to its face."""
    e, d = P[:, 1:] - P[:, :1], (uv[F][:, 1:] - uv[F][:, :1]) * [1, -1]
    det = d[:, 0, 0] * d[:, 1, 1] - d[:, 0, 1] * d[:, 1, 0]
    det = np.where(np.abs(det) < 1e-14, 1e-14, det)[:, None]
    T = (e[:, 0] * d[:, 1, 1:2] - e[:, 1] * d[:, 0, 1:2]) / det
    B = (e[:, 1] * d[:, 0, 0:1] - e[:, 0] * d[:, 1, 0:1]) / det
    one = lambda x: x / np.maximum(np.linalg.norm(x, axis=1, keepdims=True), 1e-12)
    n = one(np.cross(e[:, 0], e[:, 1]))
    T = one(T - n * (T * n).sum(1, keepdims=True))
    return T, one(B - n * (B * n).sum(1, keepdims=True) - T * (B * T).sum(1, keepdims=True))


def spots(uv, F, size):
    """Every spot of the picture that lies in one of the triangles: (row, column, triangle, its shares of the three corners)."""
    out = []
    X = uv[F] * size - .5
    for k, t in enumerate(X):
        lo, hi = np.floor(t.min(0)).astype(int), np.ceil(t.max(0)).astype(int)
        x, y = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1))
        x, y = x.ravel(), y.ravel()
        a, b = t[1] - t[0], t[2] - t[0]
        det = a[0] * b[1] - a[1] * b[0]
        if abs(det) < 1e-9:
            continue
        p = np.c_[x, y] - t[0]
        s, r = (p[:, 0] * b[1] - p[:, 1] * b[0]) / det, (a[0] * p[:, 1] - a[1] * p[:, 0]) / det
        q = (s >= -.02) & (r >= -.02) & (s + r <= 1.02) & (x >= 0) & (y >= 0) & (x < size) & (y < size)
        out.append(np.c_[y[q], x[q], np.full(q.sum(), k), 1 - s[q] - r[q], s[q], r[q]])
    a = np.concatenate(out)
    _, i = np.unique(a[:, 0] * size + a[:, 1], return_index=True)
    a = a[i]
    return a[:, 0].astype(int), a[:, 1].astype(int), a[:, 2].astype(int), a[:, 3:]


def blur(x, wide):
    r = np.arange(-round(3 * wide), round(3 * wide) + 1)
    k = np.exp(-(r / wide) ** 2 / 2)
    for a in (0, 1):
        x = np.apply_along_axis(lambda v: np.convolve(np.pad(v, len(r) // 2, "reflect"), k / k.sum(), "valid"), a, x)
    return x


def sample(im, uv):
    n, w = im.shape[:2]
    x, y = np.clip(uv[:, 0] * w - .5, 0, w - 1.001), np.clip(uv[:, 1] * n - .5, 0, n - 1.001)
    i, j = y.astype(int), x.astype(int)
    a, b = (y - i)[:, None], (x - j)[:, None]
    return (im[i, j] * (1 - b) + im[i, j + 1] * b) * (1 - a) + (im[i + 1, j] * (1 - b) + im[i + 1, j + 1] * b) * a


def soft(im, on, wide):
    """The picture without what is finer than `wide` spots, and of what lies on the island only."""
    def run(x, axis):
        r = max(1, round(wide / 1.7))
        for _ in range(3):
            c = np.cumsum(np.concatenate([np.zeros_like(x.take([0], axis)), x], axis), axis)
            n = x.shape[axis]
            hi, lo = np.minimum(np.arange(n) + r + 1, n), np.maximum(np.arange(n) - r, 0)
            x = c.take(hi, axis) - c.take(lo, axis)
        return x / (2 * r + 1) ** 3
    w = run(run(on.astype(float), 0), 1)
    return np.stack([run(run(im[..., k] * on, 0), 1) for k in range(im.shape[2])], -1) / np.maximum(w, 1e-6)[..., None]


class Flank:
    """Clean pieces of the trunk's picture without their broad colours, to be laid on elsewhere; past their edge they run back like in a mirror."""

    def __init__(self, pics, tone, windows, dots):
        self.bits = []
        for x0, y0, x1, y1 in (np.round(np.array(w) * dots).astype(int) for w in windows):
            cut = lambda im: im[y0:y1, x0:x1]
            fine = cut(pics["albedo"]) - cut(tone)
            high = blur(fine @ LIGHT, 1.2 * dots)
            self.bits.append((fine, cut(pics["normal"]) * 2 - 1, cut(pics["orm"]), (high - high.mean()) / high.std()))
        self.colour = np.mean([tone[y0:y1, x0:x1].mean((0, 1)) for x0, y0, x1, y1 in (np.round(np.array(w) * dots).astype(int) for w in windows)], 0)
        self.rough = np.sqrt(np.mean([(b[0] ** 2).mean((0, 1)) for b in self.bits], 0)) @ LIGHT

    def at(self, k, x, y):
        """Spot (x to the right, y down) of piece k: fine colours, slopes to the right and up, roughness and so on, height."""
        fine, turn, orm, high = self.bits[k % len(self.bits)]
        h, w = high.shape
        fold = lambda q, n: (n - 1) - np.abs(np.mod(q, 2 * (n - 1)) - (n - 1))
        sign = lambda q, n: np.where(np.mod(q, 2 * (n - 1)) < n - 1, 1., -1.)
        uv = np.c_[(fold(x, w) + .5) / w, (fold(y, h) + .5) / h]
        f, t, o, z = (sample(i if i.ndim == 3 else i[..., None], uv) for i in (fine, turn, orm, high))
        slope = -t[:, :2] / np.maximum(t[:, 2:], .2) * np.c_[sign(x, w), sign(y, h)]
        return f, slope, o, z[:, 0]


class Skin:
    """The trunk's outer skin."""

    def __init__(self, m, uv, FC, P, on):
        self.F = FC[on[m.of[FC]].all(1)]
        self.X = P[m.of[self.F]]


def lay(g, says, pics, say=print):
    """pics: {"albedo", "normal", "orm"}: (n, n, 3), 0 to 1. They are changed in place."""
    want, began = says["paint"], time.time()
    m = Mesh(g, says["skin"])
    P, size = m.P, pics["albedo"].shape[0]
    N = m.normals(P)
    uv = g.read(m.p["attributes"]["TEXCOORD_0"]).astype(float)
    FC = g.read(m.p["indices"]).astype(int).reshape(-1, 3)
    name, many = np.unique(m.piece, return_counts=True)
    trunk = m.piece == name[many.argmax()]
    outer, _ = outside(P, N, trunk)
    skin = Skin(m, uv, FC, P, outer)
    island = np.zeros((size, size), bool)
    r, c, _, _ = spots(uv, FC[trunk[m.of[FC]].all(1)], size)
    island[r, c] = True
    old = {k: v.copy() for k, v in pics.items()}
    dots = size / 2048
    tone = soft(old["albedo"], island, want["even"] * dots)
    flank = Flank(old, tone, want["from"], dots)
    e = uv[skin.F]
    large = np.abs(np.cross(np.c_[e[:, 1] - e[:, 0], np.zeros(len(e))], np.c_[e[:, 2] - e[:, 0], np.zeros(len(e))])[:, 2])
    real = np.linalg.norm(np.cross(skin.X[:, 1] - skin.X[:, 0], skin.X[:, 2] - skin.X[:, 0]), axis=1)
    metre = np.sqrt(large.sum() / real.sum()) * size                    # so many spots of the picture are a metre of trunk
    done, legs, jobs = np.zeros((size, size), bool), np.zeros((size, size), bool), []
    for leg in says["legs"]:
        for side in "LR":
            a = g.at[f"{leg['from']}_{side}"]
            own = [i for i, j in enumerate(g.joints) if any(j == f"{n}_{side}" for n in leg["joints"])]
            share = [m.W[m.piece == n][:, own].sum() if n != name[many.argmax()] else 0 for n in name]
            limb = m.piece == name[int(np.argmax(share))]
            jobs.append((leg["from"] + "_" + side, a, limb, leg.get("painted", 1.)))
            r, c, _, _ = spots(uv, FC[limb[m.of[FC]].all(1)], size)
            legs[r, c] = True
    even = soft(old["albedo"], legs, want["even"] * dots)
    joints = np.sqrt((((old["albedo"] - even)[legs]) ** 2).mean(0)) @ LIGHT
    less = min(1., flank.rough / joints)
    high_l = blur((old["albedo"] - even) @ LIGHT * legs, 1.2 * dots)
    high_l = high_l / high_l[legs].std()
    under = np.zeros(len(P), bool)                                        # what the legs hide of the trunk: its colours aren't the flank's beside them
    for _, a, limb, _ in jobs:
        t = np.flatnonzero(outer & (np.linalg.norm(P - a, axis=1) < 1.3))
        l = np.flatnonzero(limb)
        d, k = near(P[t], P[l])
        under[t] |= (((P[t] - P[l][k]) * N[l][k]).sum(1) < .01) & (d < .3)
    place = np.zeros(len(P), int)
    place[m.of] = np.arange(len(m.of))
    shown = np.flatnonzero(outer & ~under)
    shown_tone = sample(tone, uv[place[shown]])
    for n, (what, a, limb, far_on) in enumerate(jobs):
        l = np.flatnonzero(limb)
        t = np.flatnonzero(outer & (np.linalg.norm(P - a, axis=1) < 1.3))
        d, k = near(P[l], P[t])
        out, foot = np.full(len(P), 9.), P.copy()
        out[l] = ((P[l] - P[t][k]) * N[t][k]).sum(1)
        foot[l] = P[l] - N[t][k] * out[l, None]
        foot[l] = m.even(foot, limb, 3)[l]
        round_ = m.even(N, limb, 4)
        round_ /= np.maximum(np.linalg.norm(round_, axis=1, keepdims=True), 1e-9)
        F = FC[limb[m.of[FC]].all(1)]
        lo, hi = np.array(want["scales"]) * far_on
        F = F[(out[m.of[F]] < max(want["tone"][1] * far_on, hi) + .03).any(1)]
        row, col, tri, by = spots(uv, F, size)
        at = lambda x: (by[:, :, None] * x[m.of[F]][tri]).sum(1)
        p, o, way = at(P), at(out[:, None])[:, 0], at(round_)
        T, B = (x[tri] for x in frames(P[m.of[F]], uv, F))
        # the sides it is laid on from: as different from each other as can be, then each in the middle of what it has
        v = np.unique(m.of[F])
        v = v[out[v] > -.05]
        ways = [round_[v][0]]
        while len(ways) < want["sides"]:
            ways.append(round_[v][(round_[v] @ np.array(ways).T).max(1).argmin()])
        ways = np.array(ways)
        for _ in range(20):
            mine = (round_[v] @ ways.T).argmax(1)
            ways = np.array([round_[v][mine == i].sum(0) if (mine == i).any() else ways[i] for i in range(len(ways))])
            ways /= np.linalg.norm(ways, axis=1, keepdims=True)
        best = np.full(len(p), -9.)
        fine, rise, orm, high = np.zeros((len(p), 3)), np.zeros((len(p), 3)), np.zeros((len(p), 3)), np.zeros(len(p))
        rng = np.random.default_rng(17 + n)
        for i, z in enumerate(ways):
            up = np.array([0, 1., 0]) if abs(z[1]) < .9 else np.array([0, 0, 1.])
            up = up - z * (up @ z)
            up /= np.linalg.norm(up)
            right = np.cross(up, z)
            shift = rng.uniform(0, 4000, 2)
            q = (way @ z) > .3
            f, s, r, h = flank.at(rng.integers(9), (p[q] - a) @ right * metre + shift[0], -((p[q] - a) @ up) * metre + shift[1])
            score = (way[q] @ z) * want["sharp"] + h
            w = q.copy()
            w[q] = score > best[q]
            on = w[q]
            best[w], fine[w], rise[w], orm[w], high[w] = score[on], f[on], (s[:, :1] * right + s[:, 1:] * up)[on], r[on], h[on]
        relief = np.c_[-(rise * T).sum(1), -(rise * B).sum(1), np.ones(len(p))]
        relief = relief / np.linalg.norm(relief, axis=1, keepdims=True) / 2 + .5
        some = shown[np.linalg.norm(P[shown] - a, axis=1) < 1.3]
        beside = np.zeros(P.shape)
        beside[l] = blend(foot[l], P[some], shown_tone[np.isin(shown, some)], .06)
        beside = at(m.even(beside, limb, 6)) * want["beside"] + flank.colour * (1 - want["beside"])
        was, mid = old["albedo"][row, col], even[row, col]
        w = (1 - ease(o, *(np.array(want["tone"]) * far_on)))[:, None]
        ground = mid * (1 - w) + beside * w
        # where the leg's own scales take over the higher one wins as well
        k = ((o - (lo + hi) / 2) / (hi - lo) * 6 + high_l[row, col] - high)
        k = (1 - ease(k, -.35, .35))[:, None]
        k = np.where((o < lo)[:, None], 1., np.where((o > hi)[:, None], 0., k))
        own = 1 - (1 - less) * w
        new = {"albedo": ground + fine * k + (was - mid) * own * (1 - k), "normal": relief * k + old["normal"][row, col] * (1 - k), "orm": orm * k + old["orm"][row, col] * (1 - k)}
        x = new["normal"] * 2 - 1
        new["normal"] = x / np.linalg.norm(x, axis=1, keepdims=True) / 2 + .5
        new["orm"][:, 0] = old["orm"][row, col, 0]                      # how deep a spot lies is the leg's own matter
        new["orm"][:, 0] = np.maximum(new["orm"][:, 0], want["shade"] * (1 - ease(o, .05, .20)))
        for x in pics:
            pics[x][row, col] = np.clip(new[x], 0, 1)
        done[row, col] = True
        # the leg's shade on the trunk
        FT = FC[(outer & (np.linalg.norm(P - a, axis=1) < .9))[m.of[FC]].all(1)]
        r, c, tri, by = spots(uv, FT, size)
        far = np.linalg.norm((by[:, :, None] * P[m.of[FT]][tri]).sum(1) - a, axis=1)
        pics["orm"][r, c, 0] = np.maximum(pics["orm"][r, c, 0], want["shade"] * (1 - ease(far, .5, .8)))
        say(f"  {time.time() - began:.0f} s {what}: {len(row)} spots, {(k[:, 0] > .5).mean():.2f} of them the trunk's scales, {metre:.0f} spots a metre; joints {less:.2f} as sharp as they were")
    # what lies round an island on the picture is seen from afar: it goes with its edge
    full = island | legs
    r, c, _, _ = spots(uv, FC, size)
    full[r, c] = True
    edge = done.copy()
    for _ in range(round(12 * dots)):
        grown = edge.copy()
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            z = np.roll(edge, (dy, dx), (0, 1)) & ~grown & ~full
            for x in pics:
                pics[x][z] = np.roll(pics[x], (dy, dx), (0, 1))[z]
            grown |= z
        edge = grown
    return done


def main():
    ask = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ask.add_argument("key"), ask.add_argument("model", type=Path), ask.add_argument("pictures", type=Path), ask.add_argument("--out", type=Path)
    o = ask.parse_args()
    says, g = json.loads((ART / o.key / "roots.json").read_text()), Glb(o.model)
    if not g.doc.get("extras", {}).get("roots"):
        sys.exit("its legs have no roots yet: roots.py first")
    files = {k: o.pictures / f"{says['skin']}_{k}.png" for k in ("albedo", "normal", "orm")}
    pics = {}
    for k, f in files.items():
        im = Image.open(f)
        if im.info.get("roots"):
            sys.exit(f"{f}: the trunk's scales run over the legs already; start from the picture as it was baked")
        pics[k] = np.asarray(im.convert("RGB")).astype(float) / 255
    first = {k: v.copy() for k, v in pics.items()}
    lay(g, says, pics)
    say = PngImagePlugin.PngInfo()
    say.add_text("roots", "art/kit/model/rootpaint.py")
    (o.out or o.pictures).mkdir(parents=True, exist_ok=True)
    for k, f in files.items():
        x = np.floor(np.clip(pics[k], 0, 1) * 255 + .5).astype("u1")
        x = np.where(pics[k] == first[k], np.floor(first[k] * 255 + .5).astype("u1"), x)
        print(f.name, f"{(x != np.floor(first[k] * 255 + .5)).any(2).mean():.3f} of it is new")
        Image.fromarray(x).save((o.out or f.parent) / f.name, pnginfo=say, optimize=True)


if __name__ == "__main__":
    main()
