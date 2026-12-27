"""ferns.py FILE.npz: what grows and lies on the turtle's shell. The thick blades of the clay become real fronds: a thin arched stem with pairs of narrow leaves, longest a third of the way up; some are young and small, some old,
brown and hanging. Between them, in the moss, tufts of grass and dead leaves. horn.tone: 0 fresh green, 1 withered; 2 a dead leaf."""
import sys

import numpy as np

PAIRS, SIDES = 15, 6


def unit(v):
    return v / (np.linalg.norm(v, axis=-1, keepdims=True) + 1e-12)


def frond(P, r, size=1., old=0.):
    n = (len(P) - 1) // SIDES
    mid = np.concatenate([P[:n * SIDES].reshape(n, SIDES, 3).mean(1), P[-1:]])
    long = np.linalg.norm(np.diff(mid, axis=0), axis=1).sum()
    out = mid[-1] - mid[0]
    out[1] = 0
    out = unit(out + r.normal(0, .25, 3) * (1, 0, 1) * np.linalg.norm(out))
    long *= r.uniform(1.15, 1.60) * size
    # an arch: it rises, leans out, its tip hangs
    m = 12
    a = np.radians(np.linspace(r.uniform(70, 84) - 34 * old, r.uniform(-35, 5) - 40 * old, m))
    line = mid[0] + np.concatenate([[np.zeros(3)], np.cumsum((np.cos(a)[:, None] * out + np.sin(a)[:, None] * (0, 1, 0)) * long / m, 0)])
    s = np.linspace(0, 1, m + 1)
    at = lambda u: np.stack([np.interp(u, s, line[:, k]) for k in range(3)], -1)  # noqa: E731
    side = unit(np.cross(out, (0, 1., 0)))
    V, F, L = [], [], []
    wide = long * .012
    for j, u in enumerate(s):          # the stem, three-sided
        d = unit(at(min(u + .05, 1)) - at(max(u - .05, 0)))
        up = unit(np.cross(side, d))
        for k in range(3):
            w = 2.094 * k
            V.append(at(u) + (side * np.cos(w) + up * np.sin(w)) * wide * (1.05 - u)), L.append(.25 * u)
        if j:
            b = 3 * (j - 1)
            for k in range(3):
                q, e = b + k, b + (k + 1) % 3
                F += [(q, e, e + 3), (q, e + 3, q + 3)]
    for i in range(PAIRS):
        u = .14 + .83 * i / (PAIRS - 1)
        size = long * .34 * np.sin(np.pi * np.clip((u + .10) / 1.12, 0, 1) ** .75) * (1 - .25 * u) + long * .02
        d = unit(at(min(u + .05, 1)) - at(max(u - .05, 0)))
        up = unit(np.cross(side, d))
        up = up if up[1] > 0 else -up
        for g in (1, -1):
            if old and r.uniform() < .16:              # a withered frond has lost some of its leaves
                continue
            t = unit(side * g + d * r.uniform(.30, .55) + up * (r.uniform(.02, .28) - .5 * old))
            b = at(u + .012 * g)
            z = size * r.uniform(.85, 1.12)
            c = unit(np.cross(t, up)) * z * .135
            tip = b + t * z - np.array([0, 1., 0]) * z * (r.uniform(.12, .34) + .35 * old)
            q = len(V)
            half = b + t * z * .42 + up * z * .03
            V += [b, half + c, tip, half - c, half - up * z * .035]
            L += [.35, .7, 1., .7, .5]
            F += [(q, q + 1, q + 4), (q + 1, q + 2, q + 4), (q + 4, q + 2, q + 3), (q, q + 4, q + 3)]
    return np.array(V), np.array(F), np.array(L)


def grass(at, up, r):
    """A tuft: narrow blades out of one place, bent over, some of them dry."""
    V, F, L, T = [], [], [], []
    for _ in range(r.integers(7, 15)):
        a, long = r.uniform(0, 6.28), r.uniform(.05, .15)
        o = unit(np.array([np.cos(a), 0, np.sin(a)]) * r.uniform(.25, .9) + up)
        side = unit(np.cross(o, (np.sin(a), .1, -np.cos(a))))
        side = unit(np.cross(o, side))
        side = unit(np.cross(o, (0, 1., 0)) + 1e-3)
        b, q, dry = at + r.normal(0, .010, 3) * (1, 0, 1) - up * .006, len(V), float(r.uniform() < .35)
        for j, u in enumerate((0, .35, .7)):
            c = b + o * long * u + np.array([np.cos(a), -.55, np.sin(a)]) * long * .45 * u * u
            V += [c - side * .0022 * (1 - .5 * u), c + side * .0022 * (1 - .5 * u)]
            L += [.2 + u, .2 + u]
        V.append(b + o * long * .96 + np.array([np.cos(a), -.75, np.sin(a)]) * long * .45), L.append(1.)
        F += [(q, q + 1, q + 3), (q, q + 3, q + 2), (q + 2, q + 3, q + 5), (q + 2, q + 5, q + 4), (q + 4, q + 5, q + 6)]
        T += [dry * r.uniform(.6, 1)] * 7
    return np.array(V), np.array(F), np.array(L), np.array(T)


def leaf(at, up, r):
    """A dead leaf: folded a little along its middle, its tip and one side curled up."""
    x = unit(np.cross(up, r.normal(size=3)))
    y = np.cross(up, x)
    long, wide, V, L = r.uniform(.035, .085), r.uniform(.20, .32), [], []
    s = np.linspace(0, 1, 6)
    curl, fold = r.uniform(.05, .45), r.uniform(.10, .45)
    for u in s:
        w = long * wide * np.sin(np.pi * min(1, u * .93 + .05)) ** .8
        m = at + up * (.004 + curl * long * (u - .35) ** 2) + x * long * (u - .5) + y * long * .06 * np.sin(4 * u + long * 90)
        V += [m - y * w + up * w * fold, m, m + y * w + up * w * fold * r.uniform(.5, 1.8)]
        L += [.8, .3, .8]
    F = [f for j in range(5) for k in (0, 1) for q in (3 * j + k,) for f in ((q, q + 1, q + 4), (q, q + 4, q + 3))]
    return np.array(V), np.array(F), np.array(L), np.full(len(V), 2.)


def main():
    q = dict(np.load(sys.argv[1]))
    P, F, J, W, L = (q["horn." + k] for k in ("P", "F", "J", "W", "long"))
    shell = [str(n) for n in q["names"]].index("shell")
    top = np.arange(len(P))
    for _ in range(200):
        new = top.copy()
        np.maximum.at(new, F.ravel(), np.repeat(top[F].max(1), 3))
        if (new == top).all():
            break
        top = new
    out, start, a, many = [], 0, 0, [0, 0, 0]

    def lay(x, f, lo, tone, jw=None):
        nonlocal start
        n = len(x)
        jw = jw or (np.tile(np.array([[shell, 0, 0, 0]], J.dtype), (n, 1)), np.tile(np.array([[1, 0, 0, 0]], W.dtype), (n, 1)))
        out.append((x, f + start, lo, *jw, tone))
        start += n
    for z, e in enumerate(np.unique(top) + 1):
        x, f, lo = P[a:e].astype(float), F[(F >= a).all(1) & (F < e).all(1)] - a, L[a:e]
        if J[a, 0] == shell and e - a == 43:
            g = np.random.default_rng(400 + z)
            old = float(g.uniform() < .24)
            x, f, lo = frond(x, g, (g.uniform(.80, 1.15) if old else np.clip(np.exp(g.normal(-.12, .36)), .42, 1.55)), old)
            lay(x, f, lo, np.full(len(x), g.uniform(.72, 1.) if old else float(np.clip(g.normal(.26, .20), 0, .62))))
            many[0] += 1
        else:
            lay(x, f, lo, np.zeros(len(x)), (J[a:e], W[a:e]))
        a = e
    # grass and leaves lie where moss is, on the top and in the seams
    C, m = q["clay.P"].astype(float), q["clay.moss"].astype(float)
    r = np.random.default_rng(77)
    on = np.where((m > .55) & (C[:, 1] > 1.2))[0]
    if len(on):
        low = np.where(m > .02)[0]
        for n, make in ((130, grass), (150, leaf)):
            for i in r.choice(on, min(n, len(on)), replace=False):
                near = low[np.abs(C[low] - C[i]).max(1) < .03]
                if len(near) < 12:
                    continue
                d = C[near] - C[near].mean(0)
                up = np.linalg.eigh(d.T @ d)[1][:, 0]
                up = up if up[1] > 0 else -up
                if up[1] < .45:
                    continue
                lay(*make(C[i], up, r))
                many[1 + (make is leaf)] += 1
    for k, v in zip(("P", "F", "long", "J", "W", "tone"), zip(*out)):
        q["horn." + k] = np.concatenate(v).astype(q["horn." + k].dtype if "horn." + k in q else "f4")
    np.savez_compressed(sys.argv[1], **q)
    print("on the shell:", many[0], "fronds,", many[1], "tufts of grass,", many[2], "leaves;", len(q["horn.F"]), "triangles in the part; all", sum(len(v) for k, v in q.items() if k.endswith(".F") and not k.startswith("stones")))


main()
