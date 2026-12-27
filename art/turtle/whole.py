# SPDX-License-Identifier: MIT
"""The whole bogback for the film out of its sculpted pieces, under the names the scene asks for: clay (head, neck, belly, legs, tail and the shell, all one part), eye, lid, horn (the ferns), and three parts the scene
counts on that have nothing of their own any more (claw, shell, rim: one tiny triangle each, inside the body).  whole.py HEAD.npz EYES.npz SHELL.npz HULL.npz OLD.npz OUT.npz"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE), os.path.join(os.path.dirname(HERE), "kit", "film")]
import bogback  # noqa: E402
import head as H_  # noqa: E402
import marks  # noqa: E402

A = np.asarray
WORDS = dict(beak=0., horn=0., moss=0., seam=.2, grown=0., hump=0., bite=0., plate=-1., claw=0., hard=0., collar=0., leg=0., hx=9., hy=9., hz=9., lips=0., lipd=0., lipk=0., lipm=0., hornt=0., pit=0., dip=0.)          # what the paint wants to know of a point, and what it is where a piece says nothing


def normals(P, F):
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
    N = np.stack([np.bincount(F.ravel(), np.repeat(n[:, j], 3), len(P)) for j in range(3)], 1)
    return N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12)


def ferns(old, top):
    """The fronds of the old file, set down on the new shell. top(x, z): how high the shell is there."""
    P, F, J, W, L = (old["horn." + k] for k in ("P", "F", "J", "W", "long"))
    shell = [str(n) for n in old["names"]].index("shell")
    k = J[:, 0] == shell
    P, L = P.astype(float).copy(), L.copy()
    # one frond after the other: points that hang together
    who = np.arange(len(P))
    for _ in range(400):
        new = who.copy()
        np.minimum.at(new, F.ravel(), np.repeat(who[F].min(1), 3))
        if (new == who).all():
            break
        who = new
    keep = np.zeros(len(P), bool)
    for w in np.unique(who[k]):
        m = who == w
        foot = P[m][L[m].argsort()[:3]].mean(0)
        P[m, 1] += top(foot[0], foot[2]) - .015 - foot[1]
        keep |= m
    to = np.cumsum(keep) - 1
    F = to[F[keep[F].all(1)]]
    return P[keep], F, L[keep]


def main():
    head, eyes, shell, hull, old, to = sys.argv[1:]
    old = np.load(old)
    r, q = bogback.rig()
    names = list(r.names)
    i = names.index
    z = {"names": np.array(names), "head": np.array(r.head), "tip": np.array(r.tip), "parent": np.array([-1 if p is None else p for p in r.parent]), "seat": old["seat"]}
    P, F, J, W, D, X, at = [], [], [], [], [], {k: [] for k in WORDS}, 0
    top = None
    for f in (head, hull, shell):
        s = np.load(f)
        n = len(s["clay.P"])
        P.append(s["clay.P"]), F.append(s["clay.F"] + at), D.append(s["clay.det"].reshape(n, -1))
        if f == shell:
            J.append(np.tile(A([i("shell"), 0, 0, 0], "i2"), (n, 1))), W.append(np.tile(A([1., 0, 0, 0], "f4"), (n, 1)))
            Q = s["clay.P"][s["clay.P"][:, 1] > 1.1]
            top = lambda x, y, Q=Q: float(Q[np.argsort(np.hypot(Q[:, 0] - x, Q[:, 2] - y))[:12], 1].max())  # noqa: E731
        else:
            J.append(s["clay.J"]), W.append(s["clay.W"])
        more = {k[5:]: s[k] for k in s.files}
        Q = s["clay.P"].astype(float)
        more["pit"], more["dip"] = marks.deep(Q, s["clay.F"], normals(Q, s["clay.F"]), (8, 60))
        if f == head:
            low = (s["clay.W"] * (s["clay.J"] == i("jaw"))).sum(1) > .5
            more |= marks.head(r, Q, more["beak"], more["horn"], low)
        for k, v in WORDS.items():
            X[k].append(np.asarray(more[k], "f4") if k in more else np.full(n, v, "f4"))
        at += n
    P, F = np.vstack(P).astype("f4"), np.vstack(F).astype("i4")
    z |= {"clay.P": P, "clay.F": F, "clay.J": np.vstack(J).astype("i2"), "clay.W": np.vstack(W).astype("f4"), "clay.N": normals(P.astype(float), F).astype("f4"), "clay.det": np.vstack(D).astype("f4"), "clay.colour": old["clay.colour"]}
    z |= {"clay." + k: np.concatenate(v) for k, v in X.items()}
    e = np.load(eyes)

    def part(name, L, **more):
        """L: (P, F, joint on the left) one after the other; what stands on the right hangs on the right joint."""
        P, F, J, at = [], [], [], 0
        for p, f, j in L:
            k = np.unique(f)
            m = np.full(len(p), -1)
            m[k] = np.arange(len(k))
            p = p[k]
            P.append(p), F.append(m[f] + at), J.append(np.where(p[:, 0] > 0, i(j + "_L"), i(j + "_R")) if j != "shell" else np.full(len(p), i(j)))
            at += len(p)
        n = at
        z.update({name + ".P": np.vstack(P).astype("f4"), name + ".F": np.vstack(F).astype("i4"), name + ".J": np.c_[np.concatenate(J), np.zeros((n, 3))].astype("i2"), name + ".W": np.tile(A([1., 0, 0, 0], "f4"), (n, 1)),
                  name + ".colour": old[name + ".colour"], name + ".N": normals(np.vstack(P).astype(float), np.vstack(F)).astype("f4"), **{f"{name}.{k}": A(v, "f4") for k, v in more.items()}})
    ball = np.vstack([e["pupil.F"], e["iris.F"], e["eye.F"]])
    _, one, to_ = np.unique((e["eye.P"] * 1e6).round().astype(np.int64), axis=0, return_index=True, return_inverse=True)          # at the ball's poles many points lie on one place: one of them is enough, else a dark dot is seen there
    ball = one[to_.ravel()][ball]
    ball = ball[(ball[:, 0] != ball[:, 1]) & (ball[:, 1] != ball[:, 2]) & (ball[:, 2] != ball[:, 0])]
    part("eye", [(e["eye.P"], ball, "eye")], long=np.zeros(len(np.unique(ball))))
    C, er, eo, eu, ea = H_.eye(r)                                          # where on the ball a point lies, seen along its own line of sight: towards the beak, up, out; 1 = the ball's radius
    v = z["eye.P"].astype(float) * np.c_[np.sign(z["eye.P"][:, 0]), np.ones((len(z["eye.P"]), 2))] - C
    z.update({"eye.lx": (v @ ea / er / .985).astype("f4"), "eye.ly": (v @ eu / er / .985).astype("f4"), "eye.lz": (v @ eo / er / .985).astype("f4")})
    part("lid", [(e[f"lid_{w}.P"], e[f"lid_{w}.F"], f"lid_{w}") for w in ("up", "low")], long=np.zeros(len(e["lid_up.P"]) + len(e["lid_low.P"])))
    v = (z["lid.P"].astype(float) * np.c_[np.sign(z["lid.P"][:, 0]), np.ones((len(z["lid.P"]), 2))] - C) / er
    w = np.repeat([0, 1], [len(np.unique(e["lid_up.F"])), len(np.unique(e["lid_low.F"]))])
    z["lid.away"] = np.where(w == 0, v @ eu - H_.edge("up", np.clip(v @ ea, -1, 1)), H_.edge("low", np.clip(v @ ea, -1, 1)) - v @ eu).astype("f4")          # how far a point lies from its lid's edge, in the ball's radii
    p, f, l_ = ferns(old, top)
    part("horn", [(p, f, "shell")], long=l_)
    for n in ("claw", "shell", "rim"):
        o = old[n + ".P"].astype(float).mean(0)
        j = "shell"
        part(n, [(o + .001 * A([(0, 0, 0), (1, 0, 0), (0, 0, 1.)]) - ((0, .05, 0) if n == "rim" else (0, 0, 0)), A([(0, 1, 2)]), j)], long=np.zeros(3))
    np.savez(to, **z)
    print("bogback:", len(P), "points of skin and shell,", len(F), "triangles; all parts", sum(len(v) for k, v in z.items() if k.endswith(".F")), "triangles; box", P.min(0).round(2), P.max(0).round(2))


main()
