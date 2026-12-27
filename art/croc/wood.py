"""wood.py FILE.npz: the dead stumps on the crocodile's back as wood: bark in long ridges, a knot or two, a splintered top. Keeps every stump's place, lean, thickness and joint."""
import sys

import numpy as np

ROUND, LONG = 48, 30


def smooth(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def rough(th, s, r, terms=7, low=2, high=9, along=2.2):
    """Soft noise on a stump: closed around it, `along` as quick over its length."""
    v = 0
    for _ in range(terms):
        v = v + np.sin(r.integers(low, high) * th * r.choice((-1, 1)) + r.uniform(-along, along) * s + r.uniform(0, 6.3))
    return v / terms ** .5


def stump(P, long, m, r):
    n = (len(P) - 1) // m
    R, lo = P[:n * m].reshape(n, m, 3), long[:n * m].reshape(n, m)
    k = int(np.flatnonzero(lo.max(1) < .84)[-1]) + 1          # rings of the trunk; the others were the old top
    R = R[:k]
    mid = R.mean(1)
    # finer: round by its waves, along by a smooth curve through the rings
    a = np.linspace(0, 1, ROUND, endpoint=False)
    c = np.fft.rfft(R, axis=1)
    c[:, 4:] = 0          # the old corners go
    th = 2 * np.pi * a
    fine = np.real(c[:, :1] / m + 2 / m * np.einsum("kwx,wa->kax", c[:, 1:4], np.exp(1j * np.outer(np.arange(1, 4), th))))
    s = np.linspace(0, k - 1, LONG)
    i = np.clip(s.astype(int), 0, k - 2)
    f = (s - i)[:, None, None]
    g = np.concatenate([[2 * fine[0] - fine[1]], fine, [2 * fine[-1] - fine[-2]]])
    A, B, C, D = g[i], g[i + 1], g[i + 2], g[i + 3]
    X = .5 * (2 * B + (C - A) * f + (2 * A - 5 * B + 4 * C - D) * f ** 2 + (3 * B - A - 3 * C + D) * f ** 3)
    ax = X.mean(1)
    way = np.gradient(ax, axis=0)
    way /= np.linalg.norm(way, axis=1, keepdims=True)
    out = X - ax[:, None]
    wide = np.linalg.norm(out, axis=2, keepdims=True)
    out = out / wide
    w = wide.mean()
    u = np.linspace(0, 1, LONG)[:, None]
    T = th[None] + .22 * rough(th[None], u, r, 4, 1, 3)
    # bark: ridges that wander up the trunk, cracked across here and there
    ridge = 1 - np.abs(rough(T, 1.5 * u, r, 5, 5, 10, 3.5))
    crack = smooth(rough(T, u, r, 6, 3, 8, 26), .9, 1.7)
    d = .15 * np.clip(ridge, -.6, 1) - .13 * crack + .10 * rough(th[None], 2 * u, r, 4, 1, 4)
    d = d + .30 * (1 - smooth(u, 0, .22)) * (1 + .5 * np.sin(5 * th[None] + r.uniform(0, 6)))          # it spreads where it stands
    for _ in range(r.integers(1, 3)):          # knots: where a branch was
        t0, u0, q = r.uniform(0, 6.28), r.uniform(.30, .80), r.uniform(.8, 1.2)
        away = np.sqrt((2 * np.sin((th[None] - t0) / 2)) ** 2 + ((u - u0) * 4.5) ** 2) / (.55 * q)
        d = d + .42 * q * np.exp(-away ** 4) - .30 * q * np.exp(-(away / .5) ** 4)
    X = X + out * (d[..., None] * w)
    # the top: torn off, long splinters on one side
    h = .55 + .55 * np.sin(th + r.uniform(0, 6.3)) + .55 * np.abs(rough(th, 0, r, 6, 4, 12)) + r.uniform(0, .45, ROUND)
    h = np.clip(h, .05, None) * wide[-1].mean() * 1.15
    e, eo, tip = X[-1], out[-1], way[-1]
    rows = [X.reshape(-1, 3)]
    l = [np.repeat(.02 + .78 * u[:, 0], ROUND)]  # noqa: E741
    sharp = wide[-1].mean()
    for share, inn, lv in ((.45, .06, .84), (.8, .16, .88), (1., .30, .93), (.62, .42, 1.), (.05, .60, 1.)):
        rows.append(e + tip * (h * share)[:, None] - eo * (inn * sharp + (0 if share else 0)))
        l.append(np.full(ROUND, lv))
    rows.append((e.mean(0) - tip * .25 * sharp)[None])
    l.append(np.ones(1))
    P = np.concatenate(rows)
    q = LONG + 5
    i = np.arange(q * ROUND).reshape(q, ROUND)
    a, b, c_, d_ = i[:-1], np.roll(i, -1, 1)[:-1], np.roll(i, -1, 1)[1:], i[1:]
    F = np.concatenate([np.stack([a, b, c_], -1).reshape(-1, 3), np.stack([a, c_, d_], -1).reshape(-1, 3), np.stack([i[-1], np.roll(i[-1], -1), np.full(ROUND, q * ROUND)], -1)])
    return P, F, np.concatenate(l)


def main():
    q = dict(np.load(sys.argv[1]))
    P, F, L = q["snag.P"].astype(float), q["snag.F"], q["snag.long"]
    top = np.arange(len(P))          # a stump's points lie together: the highest point its triangles reach from each point
    for _ in range(200):
        new = top.copy()
        np.maximum.at(new, F.ravel(), np.repeat(top[F].max(1), 3))
        if (new == top).all():
            break
        top = new
    cuts = [0] + [int(v) + 1 for v in np.unique(top)]
    out, start = [], 0
    for z, (a, b) in enumerate(zip(cuts[:-1], cuts[1:])):
        t = F[(F >= a).all(1) & (F < b).all(1)] - a
        m = int(np.unique(t[(t == 0).any(1)])[2]) + 1          # the first point's neighbours: 1, the ring's last, the next ring
        x, f, lo = stump(P[a:b], L[a:b], m, np.random.default_rng(70 + z))
        out.append((x, f + start, lo, np.repeat(q["snag.J"][a:a + 1], len(x), 0), np.repeat(q["snag.W"][a:a + 1], len(x), 0)))
        start += len(x)
    for k, v in zip(("P", "F", "long", "J", "W"), zip(*out)):
        o = q["snag." + k].dtype
        q["snag." + k] = np.concatenate(v).astype(o)
    np.savez_compressed(sys.argv[1], **q)
    print("wood:", len(out), "stumps,", len(q["snag.F"]), "triangles; all parts", sum(len(v) for k, v in q.items() if k.endswith(".F") and not k.startswith("stones")))


main()
