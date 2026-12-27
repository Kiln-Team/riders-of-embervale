# SPDX-License-Identifier: MIT
"""White tufts in the red side: pale strips of belly, breast and throat that lie at the edge of the red coat come up through it when the body bends (landing, shake, bow). Such a strip takes the spot in the picture, and so the colour, of the nearest strip of the
coat's main colour. Only spots in the picture change: no corner moves, both coats and all levels alike.

  python3 art/fox/tufts.py IN.glb OUT.glb          after game.py and neck.py, or wild.py; a second time changes nothing much"""
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path[:0] = [str(HERE.parent), str(HERE), str(HERE.parent / "vfx")]
import cut_feathers  # noqa: E402
from kit import glb  # noqa: E402
from neck import nearest  # noqa: E402


def pieces(F, n):
    """Which strip each corner belongs to: corners that hang together."""
    own = np.arange(n)
    while True:
        low = own.copy()
        np.minimum.at(low, F.ravel(), np.repeat(own[F].min(1), 3))
        low = low[low]
        if (low == own).all():
            return np.unique(own, return_inverse=True)[1]
        own = low


def picture(name):
    wide, rows = cut_feathers.read(ROOT / "models/textures/fox" / name)                          # plain Python: not every machine has PIL
    a = np.frombuffer(b"".join(rows), np.uint8).reshape(-1, wide, 4) / 255
    a[..., :3] = np.where(a[..., :3] < .04045, a[..., :3] / 12.92, ((a[..., :3] + .055) / 1.055) ** 2.4)
    return a


def spot(a, uv):
    h, w = a.shape[:2]
    return a[np.clip((uv[:, 1] % 1 * h).astype(int), 0, h - 1), np.clip((uv[:, 0] % 1 * w).astype(int), 0, w - 1)]


class Hair:
    def __init__(self, path):
        self.doc, self.blob = glb.read(path)
        prims = {self.doc["materials"][p["material"]]["name"]: p for p in self.doc["meshes"][0]["primitives"]}
        self.prim = prims["hair"]
        get = lambda p, k: glb.numbers(self.doc, self.blob, p["attributes"][k]).astype(float)  # noqa: E731
        self.P, self.UV = get(self.prim, "POSITION"), get(self.prim, "TEXCOORD_0")
        self.F = glb.numbers(self.doc, self.blob, self.prim["indices"]).reshape(-1, 3).astype(int)
        self.own = pieces(self.F, len(self.P))
        self.n = self.own.max() + 1
        size = np.bincount(self.own)
        self.mid = np.stack([np.bincount(self.own, self.P[:, k]) / size for k in range(3)], 1)
        # the colour of a strip: many places on its triangles, the opaque ones
        a = picture("hair_albedo.png")
        w = np.array([(i, j, 6 - i - j) for i in range(7) for j in range(7 - i)]) / 6
        c = spot(a, np.einsum("sk,fkc->fsc", w, self.UV[self.F]).reshape(-1, 2))
        o = np.repeat(self.own[self.F[:, 0]], len(w))
        s = np.bincount(o, c[:, 3], self.n) + 1e-9
        self.colour = np.stack([np.bincount(o, c[:, 3] * c[:, k], self.n) / s for k in range(3)], 1)
        self.pale = self.colour[:, 2] / self.colour[:, 0]                                         # white hair has as much blue as red; the red coat hardly any


    def posed(self, f, names):
        B = np.array([f.get(k, np.eye(4)) for k in names])
        J, W = (glb.numbers(self.doc, self.blob, self.prim["attributes"][k], k[0] == "W").astype(float) for k in ("JOINTS_0", "WEIGHTS_0"))
        M = np.einsum("nk,nkij->nij", W, B[J.astype(int)])
        P = np.einsum("nij,nj->ni", M[:, :3, :3], self.P) + M[:, :3, 3]
        size = np.bincount(self.own)
        return np.stack([np.bincount(self.own, P[:, k]) / size for k in range(3)], 1)


WHEN = {"found": np.arange(1.0, 4.4, .12), "snatch": np.arange(.1, 1.3, .15), "lay_down": np.arange(.3, 2.6, .25), "look_back": (0, .8, 1.6, 2.2, 2.4), "gallop": np.arange(0, .9, .1), "canter": (0, .3, .6, .9), "leap_gather": (.3, .5), "leap_spring": (.1, .25), "leap_fly": (.3,), "leap_land": (.05, .15, .3), "turn_left": (.3,), "turn_right": (.3,), "swim": (.3,), "sit_watch": (0, 1.6, 4.4), "whirl_off_left": np.arange(.1, .85, .12), "whirl_off_right": (.2, .35)}
NEAR, SHARE = 12, .42                                                                            # of that many strips round it, so large a share red: a tuft


def main(src, dst):
    import tame
    from kit import clips, make
    h = Hair(src)
    white, red = (h.pale > .42) & (h.colour.mean(1) > .16), (h.pale < .25) & (h.colour[:, 0] > .10)
    body = (h.mid[:, 2] > -1.05) & ~((h.mid[:, 2] > .95) & (h.mid[:, 1] > 1.72))                  # not the tail's tip and not the cheeks: there white and red meet as they should
    print(Path(src).name, "strips", h.n, "white", white.sum(), "of them on the body", (white & body).sum(), "red", red.sum(), "dark", (~white & ~red).sum())
    rig = make.rig_of("fox")
    makers = clips.of(rig) | tame.clips(rig)
    names = [h.doc["nodes"][i]["name"] for i in h.doc["skins"][0]["joints"]]
    look = np.flatnonzero(white & body)
    near = {"at rest": nearest(h.mid, h.mid[look], NEAR + 1)[1]}
    for n, ts in WHEN.items():
        if n in makers:
            c = makers[n]()
            for t in ts:
                X = h.posed(c.frames[min(round(t * 60), len(c.frames) - 1)], names)
                near[f"{n} {t:.2f}"] = nearest(X, X[look], NEAR + 1)[1]
    was, stays = red.copy(), white[near["at rest"]].sum(1) - 1 >= .75 * NEAR                         # deep in the white at rest: stays white, else the throat gets red flecks
    for turn in range(4):                                                                        # what has become red may leave a single white one between: once more, until the edge is clean
        most = np.max([red[j].sum(1) for j in near.values()], 0) / NEAR
        new = look[(most > (SHARE if not turn else .5)) & ~stays & ~red[look]]
        print("  time", turn + 1, "white ones among red ones:", len(new))
        red[new] = True
        if not len(new):
            break
    J, W = (glb.numbers(h.doc, h.blob, h.prim["attributes"][k], k[0] == "W").astype(float) for k in ("JOINTS_0", "WEIGHTS_0"))
    first_, size_ = np.full(h.n, len(h.P)), np.bincount(h.own)
    np.minimum.at(first_, h.own, np.arange(len(h.P)))
    held = np.array([names[int(j[np.argmax(w)])] for j, w in zip(J[first_], W[first_])])
    N = glb.numbers(h.doc, h.blob, h.prim["attributes"]["NORMAL"]).astype(float)
    n_ = np.stack([np.bincount(h.own, N[:, k]) / size_ for k in range(3)], 1)
    x, y, z = np.abs(h.mid[:, 0]), h.mid[:, 1], h.mid[:, 2]
    leg = np.isin(held, ["thigh_L", "thigh_R", "lower_leg_L", "lower_leg_R"]) & ((n_[:, 0] * np.sign(h.mid[:, 0]) > -.35) | (n_[:, 2] > .45))          # the thigh is white on its inside only: its front edge comes up when it sits
    neck = (x > .12) & (z > .75) & (z < 1.5) & (y > .93 + (z - .81) * .755 + .06)                 # and the throat below a line from the corner of the mouth to the elbow
    print("  by their place: thigh", int((leg & white & body & ~red).sum()), "side of the neck", int((neck & white & body & ~red).sum()))
    red |= white & body & (leg | neck)
    out = n_[:, 0] * np.sign(h.mid[:, 0])                                                       # how far a strip looks away from the middle
    bib = (z > .30) & ((out < -.3) | ((held == "spine_006") & (out < .55) & (z > .58) & (y < 1.16)))                             # the breast stays white right down to the legs, and the legs' inner sides: one sees it when the fox sits
    print("  white ones the breast keeps:", int((bib & red & ~was).sum()))
    red &= ~bib | was
    tuft, red = np.flatnonzero(red & ~was), was
    first = np.full(h.n, len(h.P))
    np.minimum.at(first, h.own, np.arange(len(h.P)))
    size = np.bincount(h.own)
    A, R = tuft, np.flatnonzero(red)
    j = nearest(h.mid[R], h.mid[A], min(40, len(R)))[1]
    d = np.linalg.norm(h.mid[R[j]] - h.mid[A][:, None], axis=-1)
    UV = h.UV.copy()
    done = 0
    for i, (a, q, e) in enumerate(zip(A, R[j], d)):
        q = q[np.argsort(e)]
        q = q[size[q] == size[a]]
        if len(q):
            r = q[i % min(3, len(q))]                                                            # one of the three nearest, so that neighbours don't all get the same strand
            UV[first[a]:first[a] + size[a]] = h.UV[first[r]:first[r] + size[a]]
            done += 1
    assert all((h.own[first[a]:first[a] + size[a]] == a).all() for a in A), "a strip's corners don't lie together"
    acc = h.doc["accessors"][h.prim["attributes"]["TEXCOORD_0"]]
    view = h.doc["bufferViews"][acc["bufferView"]]
    at = view.get("byteOffset", 0) + acc.get("byteOffset", 0)
    blob, new = bytearray(h.blob), UV.astype("<f4").tobytes()
    assert acc["componentType"] == 5126 and view.get("byteStride", 8) == 8 and len(new) == 8 * acc["count"]
    blob[at:at + len(new)] = new
    glb.write(Path(dst), h.doc, bytes(blob))
    print("given the colour of a red one:", done, "of", len(tuft), "| by place: throat", int((h.mid[A, 2] > .95).sum()), "breast and elbow", int(((h.mid[A, 2] > .25) & (h.mid[A, 2] <= .95)).sum()), "flank and thigh", int((h.mid[A, 2] <= .25).sum()))


if __name__ == "__main__":
    main(*sys.argv[1:3])
