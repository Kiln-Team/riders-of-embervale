# SPDX-License-Identifier: MIT
"""The wild fox: the finished fox without its saddle, hair over the whole back; fox_bare.glb and its three levels, on the same pictures, for both coats.

  python3 art/fox/wild.py LIGHTFOLDER CLAY.npz OUTFOLDER          (as for game.py; the shapes of light.npz are enough)

Skin, face and eyes are those of models/mounts/fox, so it is the same animal to the corner. What the saddle had taken away comes back: the strips of hair under it, and at the two far levels the skin that was pressed in there."""
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE.parents[0]), str(HERE)]
import game  # noqa: E402
import saddle  # noqa: E402
from kit import glb  # noqa: E402

MOST = 63200                                                                                     # corners the hair may have: as much as the saddled fox was allowed (65,535 is the end)


def parts_of(path):
    doc, blob = glb.read(path)
    out = {}
    for p in doc["meshes"][0]["primitives"]:
        g = lambda k: glb.numbers(doc, blob, p["attributes"][k], True).astype(float)  # noqa: E731
        J, W = glb.numbers(doc, blob, p["attributes"]["JOINTS_0"]).astype(int), g("WEIGHTS_0")
        D = np.zeros((len(J), len(doc["skins"][0]["joints"])), "f4")
        np.add.at(D, (np.arange(len(J))[:, None], J), W)
        out[doc["materials"][p["material"]]["name"]] = dict(P=g("POSITION"), N=g("NORMAL"), UV=g("TEXCOORD_0"), D=D, F=glb.numbers(doc, blob, p["indices"]).reshape(-1, 3).astype(int))
    return out


def risen(q, level, fine, sunk):
    """The coat's skin where game.py had pressed it in under the saddle, up again."""
    deep = (.022, .052)[level - 2]
    P = q["P"] + q["N"] * deep
    under = saddle.covered(P)
    if level == 3:                                                                               # there whole triangles went down, with corners outside: they lie well below the fine skin
        near = fine[0].query(q["P"], k=4)[1]
        off = ((q["P"][:, None] - fine[1][near]) * q["N"][:, None]).sum(-1).mean(1)
        under |= (off < -.55 * deep) & (np.abs(q["P"][:, 2]) < 1.0) & (q["P"][:, 1] > .85)
    where = np.where(under[:, None], P, q["P"])
    return q | dict(P=np.where(under[:, None], sunk(where, q["N"], .014 * (1, .9, .35, 0)[level]), q["P"])), int(under.sum())


def main(light, clay, out):
    z = game.Light(np.load(light / "light.npz"))
    doc0, blob0 = glb.read(game.ROOT / "mounts/drafts/fox.glb")
    order = [doc0["nodes"][i]["name"] for i in doc0["skins"][0]["joints"]]
    w8 = game.Weights(clay, order)
    groups = game.strips({k: z[k] for k in z.files if k.startswith("cards")})
    sunk = game.Sunk(groups, z.bare)
    fine = game.cKDTree(z["hide.P"]), z["hide.P"].astype(float)
    nowhere = lambda P: np.zeros(len(P), bool)  # noqa: E731
    out.mkdir(parents=True, exist_ok=True)
    for level in range(4):
        end = f"_lod{level}" if level else ""
        parts = parts_of(game.MOD / f"fox{end}.glb")
        had = {k: len(p["F"]) for k, p in parts.items()}
        for k in ("cloth", "leather"):
            parts.pop(k, None)
        if level > 1:
            parts["coat"], n = risen(parts["coat"], level, fine, sunk)
            print("corners of the skin up again:", n)
        again = game.laid(level, groups, w8, saddle.covered)
        old = parts["hair"]
        print(f"level {level}: the hair as game.py lays it is the hair of fox{end}.glb:", len(again["P"]) == len(old["P"]) and float(np.abs(again["P"] - old["P"]).max().round(5)))
        parts["hair"] = game.laid(level, groups, w8, nowhere)
        n = len(parts["hair"]["P"])
        if n > MOST:                                                                             # too many for one part: a few leave from where hair is thickest and nobody sees one missing
            parts["hair"] = fewer(parts["hair"], n - MOST)
        game.put_together(out / f"fox_bare{end}.glb", doc0, blob0, parts)
        print(f"level {level}: triangles", {k: (had.get(k, 0), len(p["F"])) for k, p in parts.items()}, "together", sum(len(p["F"]) for p in parts.values()), "was", sum(had.values()), "corners of the hair", n, "->", len(parts["hair"]["P"]), flush=True)


def fewer(q, much):
    """Whole strips out of the hair, evenly, from tail, belly, flank and thigh; back and face keep all of theirs."""
    F, n = q["F"], len(q["P"])
    own = np.arange(n)
    while True:                                                                                  # corners that hang together are one strip
        low = own.copy()
        np.minimum.at(low, F.ravel(), np.repeat(own[F].min(1), 3))
        low = low[low]
        if (low == own).all():
            break
        own = low
    ids, own, size = np.unique(own, return_inverse=True, return_counts=True)
    mid = np.stack([np.bincount(own, q["P"][:, k]) / size for k in range(3)], 1)
    may = np.flatnonzero(((mid[:, 1] < 1.62) | (mid[:, 2] < -1.15)) & (mid[:, 2] < .85) & ~saddle.covered(mid))
    may = np.random.default_rng(3).permutation(may)
    gone = may[:np.searchsorted(np.cumsum(size[may]), much) + 1]
    assert size[gone].sum() >= much and len(gone) < .3 * len(may), ("too many strips", much, len(gone), len(may))
    print("strips left out:", len(gone), "of", len(may), "at tail, belly, flank and thigh, of", len(ids), "in all")
    stay = ~np.isin(own, gone)
    to = np.cumsum(stay) - 1
    return {k: q[k][stay] for k in ("P", "N", "UV", "D")} | {"F": to[F[stay[F].all(1)]]}


if __name__ == "__main__":
    main(*(Path(a) for a in sys.argv[1:4]))
