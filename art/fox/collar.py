# SPDX-License-Identifier: MIT
"""The neck's hair, from behind the ears to the shoulder. Every strip there hung stiffly on the place of its root; when the head tilts or bends, the strips drift apart, and between them one saw bare skin and the lining behind the cheek.
Three cures: the strips that are there go with the skin under them, row by row (at rest no corner moves). In the poses of `WHEN` it is measured where skin shows, and there long strips are laid between hair and skin, in rounds: lay, measure again, lay. They lie in the red only, from end to end; the white of face, throat and breast is left alone. And the lining under
red hair has the calm colour of the hair round it, dark red or orange, not one of its own for every triangle.

  python3 art/fox/collar.py IN.glb OUT.glb LEVEL          after tufts.py, on each of the eight models; ONCE: a second time lays a second layer"""
import struct
import sys
import zlib
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE.parent), str(HERE)]
import tame  # noqa: E402
import tufts  # noqa: E402
from kit import clips, glb, make  # noqa: E402
from neck import nearest, written  # noqa: E402

COUNT, WIDE, LONG = (285, 150, 80, 0), (.085, .11, .15, 0), (.25, .25, .23, 0)          # new strips a level, how wide, how long
FROM, TO = .86, 1.66                                                                             # the neck, along the animal: from the shoulder to behind the ears
ROUNDS = 5
RISE = (.003, .009, .016, .012)                                                                  # how far over the skin a new strip lies, from its root to its tip

SINK = .010
SPOTS = ((.12305, .58008), (.18164, .33398))                                                      # in the face's pictures: calm places, dark red and orange in the red coat's, both light in the arctic one's
WHEN = {"sit_watch": (1.6, 4.3), "found": (2.15, 2.3, 2.42, 2.6, 3.35), "lay_down": (.9, 2.2), "look_back": (1.6, 2.4), "snatch": (.7,), "gallop": (.1, .42, .7), "canter_fast": (.2, .5), "turn_left": (.3, .6), "turn_right": (.3, .6), "idle_look": (1., 2.2), "swim_left": (.4,)}
CELL = .012                                                                                      # metres; the grid in which it is looked up what covers what


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


def face_picture():
    """The face's picture, red, green, blue as light. Plain Python: the Mac has no PIL, and tufts' reader wants four channels."""
    data, at, packed = (tufts.ROOT / "models/textures/fox/face_albedo.png").read_bytes(), 8, b""
    while at < len(data):
        n, kind = struct.unpack(">I4s", data[at:at + 8])
        if kind == b"IHDR":
            wide, high, *form = struct.unpack(">IIBBBBB", data[at + 8:at + 8 + n])
            assert form == [8, 2, 0, 0, 0], form
        packed += data[at + 8:at + 8 + n] if kind == b"IDAT" else b""
        at += 12 + n
    raw = np.frombuffer(zlib.decompress(packed), np.uint8).reshape(high, wide * 3 + 1)
    a = np.zeros((high + 1, wide, 3), np.uint8)
    for y in range(high):
        how, line, up = raw[y, 0], raw[y, 1:].reshape(wide, 3), a[y]
        if how < 3:                                                                              # as it is, by its left neighbour, by the one above
            a[y + 1] = (line, np.cumsum(line, 0, np.uint8), line + up)[how]
            continue
        for k in range(3):
            x, u, left, corner, out = line[:, k].tolist(), up[:, k].tolist(), 0, 0, []
            for i in range(wide):
                b = u[i]
                if how == 3:
                    left = (x[i] + (left + b) // 2) & 255
                else:
                    p, q, r = abs(b - corner), abs(left - corner), abs(left + b - 2 * corner)
                    left = (x[i] + (left if p <= q and p <= r else b if q <= r else corner)) & 255
                corner = b
                out.append(left)
            a[y + 1, :, k] = out
    a = a[1:] / 255
    return np.where(a < .04045, a / 12.92, ((a + .055) / 1.055) ** 2.4)


def main(src, dst, level):
    h = tufts.Hair(src)
    doc, blob = h.doc, h.blob
    names = [doc["nodes"][i]["name"] for i in doc["skins"][0]["joints"]]
    prims = {doc["materials"][p["material"]]["name"]: p for p in doc["meshes"][0]["primitives"]}
    get = lambda p, k: glb.numbers(doc, blob, p["attributes"][k], k == "WEIGHTS_0")  # noqa: E731

    def held(p):
        J, W = get(p, "JOINTS_0").astype(int), get(p, "WEIGHTS_0").astype(float)
        D = np.zeros((len(J), len(names)))
        np.add.at(D, (np.arange(len(J))[:, None], J), W)
        return D / D.sum(1, keepdims=True)

    # the lining between head and neck: under red hair it gets that hair's colour and sinks a little, for in many poses it lay outside the hair
    face = prims["face"]
    lined, U = get(face, "POSITION").astype(float), get(face, "TEXCOORD_0").copy()
    F = glb.numbers(doc, blob, face["indices"]).reshape(-1, 3).astype(int)
    lining = F[np.abs(U[F] - U[F][:, :1]).max((1, 2)) < 1e-6]
    if len(lining):
        round_ = np.flatnonzero((h.mid[:, 2] > FROM) & (h.mid[:, 2] < TO) & (h.mid[:, 1] > 1.10) & (h.mid[:, 1] < 2.16))
        j = nearest(h.mid[round_], lined[lining].mean(1), 8)[1]
        isred = (h.pale[round_][j] < .30).mean(1) > .6
        red, others = lining[isred], np.setdiff1d(F, lining)
        light = np.median(h.colour[round_][j][isred][:, :, 0], 1)
        which = np.abs(tufts.spot(face_picture(), np.array(SPOTS))[:, 0][None] - light[:, None]).argmin(1)
        for i, x in enumerate(SPOTS):
            U[np.setdiff1d(red[which == i], others)] = x
        place = np.unique(lined.round(5), axis=0, return_inverse=True)[1].ravel()                 # corners at one place move together: no cracks
        down = np.zeros((place.max() + 1, 3))
        np.add.at(down, place[lining].ravel(), np.repeat(np.cross(lined[lining[:, 1]] - lined[lining[:, 0]], lined[lining[:, 2]] - lined[lining[:, 0]]), 3, 0))
        fixed = np.isin(np.arange(place.max() + 1), place[np.setdiff1d(F, red)])                 # where it meets the skin or the white it stays
        move = np.setdiff1d(red, others)
        move = move[~fixed[place[move]]]
        lined[move] -= SINK * unit(down[place[move]])
        print("lining triangles", len(lining), "under red hair", len(red), "dark and orange", np.bincount(which, minlength=2).tolist(), "| corners sunk", len(move), "of", len(np.unique(red)))

    # the skin of the neck, the lining too: places all over its triangles, ways, joints, how much each stands for. What hangs on ears, eyes and jaw is left out
    ears = [i for i, x in enumerate(names) if x.startswith(("ear", "eye", "jaw"))]
    S, N, D, A = [], [], [], []
    for k in ("coat", "face"):
        P, F = lined if k == "face" else get(prims[k], "POSITION").astype(float), glb.numbers(doc, blob, prims[k]["indices"]).reshape(-1, 3).astype(int)
        d, c = held(prims[k]), P[F].mean(1)
        F = F[(c[:, 2] > FROM - .15) & (c[:, 2] < TO + .12) & (c[:, 1] > .9) & (d[:, ears].sum(1)[F].max(1) < .2)]
        area = np.linalg.norm(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), axis=1) / 2
        flat = unit(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]))
        long = np.linalg.norm(P[F] - P[np.roll(F, 1, 1)], axis=2).max(1)
        fine = np.clip(np.ceil(long / .018), 1, 7).astype(int)
        for m in np.unique(fine):
            q = F[fine == m]
            w = np.array([(3 * a + 1, 3 * b + 1, 3 * (m - 1 - a - b) + 1) for a in range(m) for b in range(m - a)]) / (3 * m)
            S.append(np.einsum("sk,fkc->fsc", w, P[q]).reshape(-1, 3)), D.append(np.einsum("sk,fkj->fsj", w, d[q]).reshape(-1, len(names)))
            N.append(np.repeat(flat[fine == m], len(w), 0)), A.append(np.repeat(area[fine == m] / len(w), len(w)))
    S, N, D, A = (np.concatenate(x) for x in (S, N, D, A))

    def under(X, k=8):
        """The joints of the skin under these places."""
        d, j = nearest(S, X, k)
        w = 1 / (d + .004) ** 2
        return (D[j] * (w / w.sum(1, keepdims=True))[..., None]).sum(1)

    def ground(X, reach=.03):
        """The skin's outside at these places, and which way is out: of the skin near by, the outermost."""
        d, j = nearest(S, X, 60)
        w = np.exp(-(d / reach) ** 2) + 1e-9
        n = unit((N[j] * w[..., None]).sum(1))
        h_ = ((S[j] - X[:, None]) * n[:, None]).sum(-1)
        side = np.linalg.norm(S[j] - X[:, None] - h_[..., None] * n[:, None], axis=-1)
        return X + n * np.where(side < .022, h_, -9).max(1).clip(-.08, .08)[:, None], n

    # the strips that are there
    J0 = held(h.prim)
    size, first = np.bincount(h.own), np.full(h.n, len(h.P))
    np.minimum.at(first, h.own, np.arange(len(h.P)))
    rows = np.bincount(size).argmax() // 2
    root = J0[first]
    head = root[:, [i for i, x in enumerate(names) if x.startswith(("ear", "eye", "jaw"))]].sum(1) > .2
    here = np.flatnonzero((size == 2 * rows) & (h.mid[:, 2] > FROM) & (h.mid[:, 2] < TO) & (h.mid[:, 1] > 1.10) & (h.mid[:, 1] < 2.16) & ~head)
    at = first[here][:, None] + np.arange(2 * rows)
    X = h.P[at].reshape(len(here), rows, 2, 3)
    flow = under(X.mean(2).reshape(-1, 3)).reshape(len(here), rows, -1)
    v = h.UV[at].reshape(len(here), rows, 2, 2)[:, :, 0, 1]
    v = (v - v[:, :1]) / np.maximum(v[:, -1:] - v[:, :1], 1e-9)                                  # how far along the strip a row is
    edge = np.clip((h.mid[here, 2] - FROM) / .12, 0, 1) * np.clip((TO - h.mid[here, 2]) / .10, 0, 1)          # towards shoulder and face it goes over into the old way
    bend = (v * edge[:, None])[..., None]
    D1 = root[here][:, None] * (1 - bend) + flow * bend
    J0[at] = np.repeat(D1, 2, 1).reshape(len(here), 2 * rows, -1)
    turned = np.abs(D1[:, -1] - root[here]).sum(1) / 2
    print(Path(src).name, "strips on the neck", len(here), "rows", rows, "| share of the joints that changes at the tip: middle", round(float(np.median(turned)), 3), "most", round(float(turned.max()), 3))

    # the poses
    rig = make.rig_of("fox")
    makers = clips.of(rig) | tame.clips(rig)
    poses = {}
    for k, ts in WHEN.items():
        c = makers[k]()
        for t in ts:
            f = c.frames[min(round(t * 60), len(c.frames) - 1)]
            poses[f"{k} {t}"] = np.array([f.get(x, np.eye(4)) for x in names]).reshape(-1, 16)

    def hang(C, G, low_, along, least):
        """Strips (middle line, way out, joints a row) go with the skin under them; or, where root and tip part and the skin sinks between them, they hang from one to the other like a bridge: if that lifts them on the whole and nowhere sinks them deeper than `least`."""
        high = low_[:, :1] * (1 - along[..., None]) + low_[:, -1:] * along[..., None]
        lift = []
        for B in poses.values():
            M, M2 = ((z.reshape(-1, len(names)) @ B).reshape(*C.shape[:2], 4, 4) for z in (low_, high))
            go = lambda M_: np.einsum("nrij,nrj->nri", M_[..., :3, :3], C) + M_[..., :3, 3]  # noqa: E731
            lift.append(((go(M2) - go(M)) * unit(np.einsum("nrij,nrj->nri", M[..., :3, :3], G))).sum(-1)[:, 1:-1])
        lift = np.array(lift)
        if not lift.size:                                                                        # only root and tip: a bridge anyway
            return low_, np.zeros(len(C), bool)
        yes = (lift.min((0, 2)) > -least) & (lift.clip(-.03, .03).mean((0, 2)) > .0005)
        return np.where(yes[:, None, None], high, low_), yes

    D1, yes = hang(X.mean(2), ground(X.mean(2).reshape(-1, 3))[1].reshape(len(here), rows, 3), D1, v, .008)
    J0[at] = np.repeat(D1, 2, 1).reshape(len(here), 2 * rows, -1)
    print("of the strips that are there", yes.sum(), "hang like a bridge")
    pat = np.array([(a, b) for a in np.linspace(.12, .88, 9) for b in np.linspace(0, .85, 21)])          # the middle of a strip: its edges and its end are thin

    def bare(strips_P, strips_D):
        """For every pose how bare each place of the skin is: of five ways out (straight, and four aslant), how many meet no hair. Strips: [n, rows, 2, 3] and [n, rows, joints]."""
        row = np.minimum((pat[:, 1] * (rows - 1)).astype(int), rows - 2)
        t = pat[:, 1] * (rows - 1) - row
        out = {}
        for k, B in poses.items():
            M = (strips_D.reshape(-1, len(names)) @ B).reshape(len(strips_P), rows, 1, 4, 4)
            Q = (M[..., :3, :3] @ strips_P[..., None])[..., 0] + M[..., :3, 3]
            line = Q[:, :, 0, None] * (1 - pat[:, 0, None]) + Q[:, :, 1, None] * pat[:, 0, None]          # [n, rows, places, 3]
            i = np.arange(len(pat))
            H = (line[:, row, i] * (1 - t)[:, None] + line[:, row + 1, i] * t[:, None]).reshape(-1, 3)
            M = (D @ B).reshape(-1, 4, 4)
            X, G = np.einsum("nij,nj->ni", M[:, :3, :3], S) + M[:, :3, 3], unit(np.einsum("nij,nj->ni", M[:, :3, :3], N))
            low = X.min(0) - .3
            size_ = np.ceil((X.max(0) + .3 - low) / CELL).astype(int)
            cell = lambda Y: tuple(np.clip(((Y - low) / CELL).astype(int), 0, size_ - 1).T)  # noqa: E731,B023
            hair, skin = np.zeros(size_, bool), np.zeros(size_, bool)
            hair[cell(H)], skin[cell(X)] = True, True
            a = unit(np.cross(G, np.where(np.abs(G[:, :1]) < .8, (1.0, 0, 0), (0, 1.0, 0))))
            b = np.cross(G, a)
            free = np.zeros(len(X))
            for go in (G, G + a, G - a, G + b, G - b):
                go, open_ = unit(go), np.ones(len(X), bool)
                for s_ in np.arange(0, .11, .009):
                    open_ &= ~hair[cell(X + go * s_)]
                for s_ in np.arange(.03, .26, .009):
                    open_ &= ~skin[cell(X + go * s_)]
                free += open_ / 5
            out[k] = free
        return out

    inside = (S[:, 2] > FROM + .06) & (S[:, 2] < TO - .02) & (S[:, 1] < 2.12) & (S[:, 1] > 1.05)
    before = bare(h.P[at].reshape(len(here), rows, 2, 3), D1)
    # which colour one sees at a place, at rest: the hair there, and where none lies the skin of the face
    w = np.array([(i, j, 4 - i - j) for i in range(5) for j in range(5 - i)]) / 4
    near = h.F[(h.mid[h.own[h.F[:, 0]]][:, 2] > FROM - .25) & (h.mid[h.own[h.F[:, 0]]][:, 1] > .8)]
    c = tufts.spot(tufts.picture("hair_albedo.png"), np.einsum("sk,fkc->fsc", w, h.UV[near]).reshape(-1, 2))
    Y, solid = np.einsum("sk,fkc->fsc", w, h.P[near]).reshape(-1, 3), c[:, 3] > .5
    P_, U_, F_ = get(prims["face"], "POSITION").astype(float), get(prims["face"], "TEXCOORD_0"), glb.numbers(doc, blob, prims["face"]["indices"]).reshape(-1, 3).astype(int)
    F_ = F_[(np.abs(U_[F_] - U_[F_][:, :1]).max((1, 2)) > 1e-6) & (P_[F_].mean(1)[:, 2] > FROM - .1)]
    e = tufts.spot(face_picture(), np.einsum("sk,fkc->fsc", w, U_[F_]).reshape(-1, 2))
    Y = np.concatenate([Y[solid], np.einsum("sk,fkc->fsc", w, P_[F_]).reshape(-1, 3)])
    pale = np.concatenate([c[solid, 2] / np.maximum(c[solid, 0], 1e-3), e[:, 2] / np.maximum(e[:, 0], 1e-3)]) > .40
    heavy = np.r_[np.ones(solid.sum()), np.full(len(e), .25)]
    # (a grid of 8 mm: how much of what lies there is white)
    low, G8 = Y.min(0) - .1, .008
    dims = np.ceil((Y.max(0) + .1 - low) / G8).astype(int)
    k = np.ravel_multi_index(((Y - low) / G8).astype(int).T, dims)
    field = np.stack([np.bincount(k, heavy, dims.prod()), np.bincount(k, heavy * pale, dims.prod())]).reshape(2, *dims)
    for _ in range(3):
        for ax in (1, 2, 3):
            field = field / 2 + np.roll(field, 1, ax) / 4 + np.roll(field, -1, ax) / 4

    def white(X_, G_):
        """The white share of what lies on and over these places of the skin (hair stands up to 4 cm off it)."""
        f = sum(field[(slice(None), *np.clip(((X_ + G_ * up - low) / G8).astype(int), 0, dims - 1).T)] for up in (0, .012, .024, .036))
        return f[1] / np.maximum(f[0], 1e-9)

    # the new ones
    n = COUNT[level]
    parts = dict(P=[h.P], N=[get(h.prim, "NORMAL").astype(float)], UV=[h.UV], D=[J0], F=[h.F])
    if n:
        T = X.mean(2)
        way = unit(T[:, -1] - T[:, 0])
        long = np.linalg.norm(np.diff(T, axis=1), axis=2).sum(1)
        share, tone = np.median(v, 0), h.pale[here]
        rng = np.random.default_rng(11)
        fine = 13

        def lay(R, go, L, half):
            """Strips with their middle at R, laid along the skin step by step -> middle line and way out, a row each; and whether a strip lies in the red from end to end."""
            C, G = np.empty((len(R), fine, 3)), np.empty((len(R), fine, 3))
            x, g = ground(R)
            for _ in range(5):                                                                   # back to where it has its root: the place found is its middle
                x, g = ground(x - unit(go - (go * g).sum(1, keepdims=True) * g) * (L * .45 / 5)[:, None])
            for i in range(fine):
                C[:, i], G[:, i] = x, g
                x, g = ground(x + unit(go - (go * g).sum(1, keepdims=True) * g) * (L / (fine - 1))[:, None])
            side = unit(np.cross(unit(np.gradient(C, axis=1)), G))
            f = np.stack([white((C + side * (half * s_)[:, None, None]).reshape(-1, 3), G.reshape(-1, 3)).reshape(len(R), fine) for s_ in (-1, 0, 1)], 1).reshape(len(R), -1)
            row = lambda Z: np.stack([np.stack([np.interp(share, np.linspace(0, 1, fine), Z[a, :, b]) for b in range(3)], 1) for a in range(len(R))])  # noqa: E731
            return row(C), unit(row(G)), f.max(1) < .30

        now, got, banned, thick = before, dict(P=[], N=[], UV=[], D=[]), np.zeros(len(S), bool), np.zeros(len(S))
        have = lambda k: np.concatenate(got[k]) if got[k] else None  # noqa: E731
        red_ = white(S, N) < .5                                                                  # the white of face, throat and breast is left alone
        cm = lambda q: {k: round(float((x * A * inside * red_).sum()) * 1e4) for k, x in q.items()}  # noqa: E731
        story, crossing, short, bridge = [cm(now)], 0, 0, 0
        for turn in range(ROUNDS):
            need = n * (turn + 1) // ROUNDS - sum(len(x) for x in got["P"])
            E = sum(x ** 1.5 for x in now.values()) * A * inside * red_
            E = E / E.sum() + (.12 if turn == 0 else .02) * A * inside * red_ / (A * inside * red_).sum()      # a little everywhere
            E *= .35 ** thick                                                                    # where some lie already and it is still bare, more of them don't help: no heaps
            see = np.flatnonzero(E > 0)
            q = E * ~banned
            may = rng.choice(len(S), min(1200, int((q > 0).sum())), False, q / q.sum())
            d, j = nearest(T[:, 0], S[may], 10)
            w = np.exp(-(d / .06) ** 2) + 1e-9
            go = unit((way[j] * w[..., None]).sum(1) / w.sum(1, keepdims=True) + rng.normal(0, .07, (len(may), 3)))
            L = LONG[level] * rng.uniform(.85, 1.15, len(may)) * np.interp((long[j] * w).sum(1) / w.sum(1), (.08, .20), (.55, 1))
            half = WIDE[level] / 2 * rng.uniform(.85, 1.15, len(may))
            a, b, g = S[may].astype("f4"), S[see].astype("f4"), go.astype("f4")
            ahead = g @ b.T - (g * a).sum(1)[:, None]
            aside = np.maximum((a ** 2).sum(1)[:, None] + (b ** 2).sum(1) - 2 * a @ b.T - ahead ** 2, 0)
            cover = np.exp(-aside / (WIDE[level] * .42) ** 2 - (ahead / (LONG[level] * .38)) ** 2)          # what a strip with its middle here would cover
            left, pick, lies = E[see].astype("f4"), [], {}
            for _ in range(min(need * 2, len(may))):                                             # twice as many as wanted: some will cross the line
                i = int((cover @ left).argmax())
                pick.append(i)
                left = left * (1 - .75 * cover[i])
                lies[len(pick) - 1] = cover[i].copy()
                cover[i] = 0
            pick = np.array(pick)
            C, G, good = lay(S[may[pick]], go[pick], L[pick], half[pick])
            crossing += (~good).sum()
            for _ in range(4):                                                              # one that crosses: shorter and narrower
                k = np.flatnonzero(~good)
                if len(k):
                    L[pick[k]] *= .75
                    half[pick[k]] *= .88
                    C[k], G[k], good[k] = lay(S[may[pick[k]]], go[pick[k]], L[pick[k]], half[pick[k]])
                    short += good[k].sum()
            banned[may[pick[~good]]] = True
            k = np.flatnonzero(good)[:need]
            C, G, half = C[k], G[k], half[pick[k]]
            m = len(k)
            for x in k:
                thick[see] += lies[x]
            C = C + G * np.interp(share, (0, .18, .70, 1), RISE)[None, :, None]
            side = unit(np.cross(unit(np.gradient(C, axis=1)), G))
            P = np.stack([C - side * half[:, None, None], C + side * half[:, None, None]], 2)
            # each looks like one of the red strips beside it
            d = np.linalg.norm(T.mean(1)[None] - C.mean(1)[:, None], axis=2) + (tone > .22) * 9.0
            like = np.argsort(d, 1)[np.arange(m), rng.integers(0, 4, m)]
            joints, yes = hang(C, G, under(C.reshape(-1, 3)).reshape(m, rows, -1), np.repeat(share[None], m, 0), .015)
            bridge += yes.sum()
            for k, x in dict(P=P, N=G, UV=h.UV[at[like]], D=joints).items():
                got[k].append(x)
            now = bare(np.concatenate([X, have("P")]), np.concatenate([D1, have("D")]))
            story.append(cm(now))
        P, G, joints = have("P"), have("N"), have("D")
        n = len(P)
        i = np.arange(n * rows * 2).reshape(n, rows, 2)
        a, b, c, e = i[:, :-1, 0], i[:, :-1, 1], i[:, 1:, 1], i[:, 1:, 0]
        F = np.concatenate([np.stack([a, b, c], -1).reshape(-1, 3), np.stack([a, c, e], -1).reshape(-1, 3)])
        old, C = (X[:, 0, 1] - X[:, 0, 0], X[:, 1].mean(1) - X[:, 0].mean(1)), P.mean(2)
        print("the old strips look outwards:", round(float(((np.cross(*old) * ground(T[:, 0])[1]).sum(1) > 0).mean()), 3), "the new ones:", round(float(((np.cross(P[:, 0, 1] - P[:, 0, 0], C[:, 1] - C[:, 0]) * G[:, 0]).sum(1) > 0).mean()), 3))
        for k, x in dict(P=P.reshape(-1, 3), N=np.repeat(G, 2, 1).reshape(-1, 3), UV=have("UV").reshape(-1, 2), D=np.repeat(joints, 2, 1).reshape(-1, len(names)), F=F + len(h.P)).items():
            parts[k].append(x)
        print("crossed the line of the colours", crossing, "of them shortened", short, "| hang like a bridge", bridge)
        print("bare skin in the red, square centimetres, round by round:", {k: [x[k] for x in story] for k in story[0]})
    q = {k: np.concatenate(x) for k, x in parts.items()}
    assert len(q["P"]) <= 65535 and np.isfinite(q["P"]).all(), len(q["P"])
    J, W = four(q["D"])
    kept = np.setdiff1d(np.arange(len(h.P)), at.ravel())                                         # hair elsewhere keeps its numbers to the last digit
    J[kept], W[kept] = get(h.prim, "JOINTS_0")[kept], glb.numbers(doc, blob, h.prim["attributes"]["WEIGHTS_0"])[kept]
    att = h.prim["attributes"]
    written(Path(dst), doc, blob, {att["POSITION"]: q["P"].astype("<f4"), att["NORMAL"]: unit(q["N"]).astype("<f4"), att["TEXCOORD_0"]: q["UV"].astype("<f4"), att["JOINTS_0"]: J, att["WEIGHTS_0"]: W, h.prim["indices"]: q["F"].astype("<u2").reshape(-1, 1),
                                    face["attributes"]["TEXCOORD_0"]: U.astype("<f4"), face["attributes"]["POSITION"]: lined.astype("<f4")})
    print("new strips", n, "corners of the hair", len(h.P), "->", len(q["P"]), "triangles", len(h.F), "->", len(q["F"]))


def four(D):
    """-> joints, weights as whole numbers of 65535, four a corner (as game.py writes them)."""
    J = np.argsort(-D, 1, kind="stable")[:, :4]
    W = np.take_along_axis(D, J, 1).astype(float)
    W = np.where(W < .012, 0, W)
    W = W / np.maximum(W.sum(1, keepdims=True), 1e-9)
    I = np.floor(W * 65535 + .5).astype(int)
    I[:, 0] += 65535 - I.sum(1)
    return np.where(I > 0, J, 0).astype("u1"), I.astype("<u2")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2], int(sys.argv[3]))
