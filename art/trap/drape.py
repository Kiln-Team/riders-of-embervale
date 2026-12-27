# SPDX-License-Identifier: MIT
"""blender -b --python drape.py -- <dragon.body.npz> <out lies.npz> [seconds]: the net falls on our dragon and comes to rest. She stands still for it; every rope keeps its length, stays outside of her and on the ground.
lies.npz: the way of each rope of the net, as trap.py takes it."""
import sys
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

W = sys.argv[sys.argv.index('--') + 1:]; LONG = float(W[2]) if len(W) > 2 else 7.
COLS, DOWN, BACK, FINE, MESH = 16, 9, 13, 6, .034; ROWS = DOWN + BACK + 1          # as in trap.py
ACROSS, ALONG, MID, HIGH, THICK = .66, .70, 10.3, 6.6, MESH + .016          # the size of a mesh, over which place it comes down, from how high, and how far a rope's middle stays off her


def main():
    b = np.load(W[0]); tree = BVHTree.FromPolygons([Vector(v) for v in b['V'].tolist()], b['F'].tolist(), epsilon=0.); g = np.random.default_rng(4)
    knots = np.arange(COLS * ROWS).reshape(ROWS, COLS); n = knots.size; down = np.zeros((COLS, (ROWS - 1) * FINE + 1), int); across = np.zeros((ROWS, (COLS - 1) * FINE + 1), int)
    for i in range(COLS):
        for v in range(ROWS):
            down[i, v * FINE] = knots[v, i]
            if v < ROWS - 1: down[i, v * FINE + 1:(v + 1) * FINE] = np.arange(n, n + FINE - 1); n += FINE - 1
    for v in range(ROWS):
        for i in range(COLS):
            across[v, i * FINE] = knots[v, i]
            if i < COLS - 1: across[v, i * FINE + 1:(i + 1) * FINE] = np.arange(n, n + FINE - 1); n += FINE - 1
    P = np.zeros((n, 3)); u, w = np.linspace(-.5, .5, across.shape[1]) * (COLS - 1) * ACROSS, (np.arange(down.shape[1]) / FINE - (ROWS - 1) / 2) * ALONG
    for i in range(COLS): P[down[i]] = np.stack([0 * w + u[i * FINE], HIGH - .05 * np.abs(w), MID + w], 1)
    for v in range(ROWS): P[across[v]] = np.stack([u, HIGH - .05 * np.abs(w[v * FINE]) - .012 * u ** 2, 0 * u + MID + w[v * FINE]], 1)
    P[:, 1] += .15 * np.sin(P[:, 0] * .8) * np.cos(P[:, 2] * .6) + g.normal(size=n) * .01; P[:, 1] += np.where(np.abs(P[:, 0]) > 3.7, -.45, 0); heavy = np.ones(n); heavy[across[0]] = heavy[across[-1]] = .45
    for i in (0, 2, 3, 5, 7, 8, 10, 12, 13, 15): heavy[knots[-1, i]] = .10
    for i in (1, 4, 7, 8, 11, 14): heavy[knots[0, i]] = .14
    pairs = []
    for L, s in ((down, ALONG), (across, ACROSS)):
        for k in (0, 1): j = np.arange(k, L.shape[1] - 1, 2); pairs.append((L[:, j].ravel(), L[:, j + 1].ravel(), s / FINE))
    next_to = {k: [] for k in range(n)}
    for a, c, _ in pairs:
        for x, y in zip(a.tolist(), c.tolist()): next_to[x].append(y); next_to[y].append(x)
    R = np.full(n, THICK); R[across[BACK]] = .068; R[across[0]] = R[across[-1]] = R[down[0]] = R[down[-1]] = .064; R = R.tolist()          # the ropes at its edges are thicker
    dt = 1 / 60; vel = np.zeros_like(P); vel[:, 1] = -4; safe = P.copy(); steps = int(LONG / dt); touch = np.zeros(n, bool)

    def out(P, safe, close=None):
        """Outside of her, and not through anything on the way there."""
        for k in (range(n) if close is None else close):
            a, p = Vector(safe[k]), Vector(P[k]); d = p - a; l = d.length
            if l > 1e-6:
                hit, nor, _, far = tree.ray_cast(a, d / l, l + R[k] * .5)
                if hit is not None:
                    nor = nor if nor.dot(d) < 0 else -nor; p = hit + nor * R[k]; touch[k] = True
            q, nor, _, far = tree.find_nearest(p, R[k] * 1.5)
            if q is not None and far < R[k]: o = p - q; o = o / far if far > 1e-5 else nor; o = o if o.dot(a - q) >= 0 else -o; p = q + o * R[k]; touch[k] = True
            P[k] = p
        return P

    ways = [Vector(w) for w in ((0, -1, 0), (0, 1, 0), (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1))]

    def inside(p):
        """In her flesh: whichever way it looks, it looks out of her. Under a wing it isn't, that is one thin skin."""
        for w in ways:
            h, u, _, _ = tree.ray_cast(p, w, 4.)
            if h is None or u.dot(w) <= 0: return False
        return True

    def freed(P, close):
        """What got caught inside of her comes out where it is nearest."""
        got = 0
        for k in close:
            p = Vector(P[k])
            if inside(p): q, u, _, _ = tree.find_nearest(p); P[k] = q + u * R[k]; got += 1
        return got

    def between(P, near, tell=False):
        """The rope from one point to the next doesn't run through her either: over a ridge both are pushed up until it is free. How many ran through."""
        bad, kinds, cross = 0, [], {}
        for a, c, _ in pairs:
            for x, y in zip(a.tolist(), c.tolist()):
                if x not in near and y not in near: continue
                p, q = Vector(P[x]), Vector(P[y]); d = q - p; l = d.length
                if l < 1e-6: continue
                d /= l; h, u, _, _ = tree.ray_cast(p, d, l)
                if h is None: continue
                j, v, _, _ = tree.ray_cast(q, -d, l)
                if j is None: continue
                kinds.append((round(l, 3), round((h - p).length, 3), round((j - q).length, 3), round((h - j).length, 3), [round(z, 2) for z in h], round(abs(u.dot(v)), 2)) if tell else 0)
                u = u if u.dot(d) < 0 else -u; v = v if v.dot(d) > 0 else -v; up = u + v
                if up.length < .25:          # a wing's skin between them, no ridge
                    for k in (x, y): cross.setdefault(k, []).append((h, u if u.y > 0 else -u))
                    continue
                bad += 1; up.normalize(); m = (h + j) / 2; o, _, _, far = tree.ray_cast(m, up, .5); far = far if o is not None else (h - j).length / 2
                for k in (x, y): P[k] += np.array(up) * (min(far, .3) * .6 + R[k] * .5)
        for k, hits in cross.items():          # one that is alone on the wrong side of the skin comes back: the net came from above
            h, u = hits[0]
            if len(hits) >= max(2, len(next_to[k]) - 1) and (Vector(P[k]) - h).dot(u) < 0: P[k] = h + u * R[k]
        if tell: print('skins and ridges:', len(kinds), 'ridges', bad, *kinds[:40], sep='\n   ')
        return bad

    lo, hi = b['V'].min(0) - .4, b['V'].max(0) + .4
    for t in range(steps):
        if t % 6 == 0: q = np.nonzero(((P > lo) & (P < hi)).all(1))[0]; close = [int(k) for k in q if tree.find_nearest(Vector(P[k]), .8)[0] is not None]
        touch[:] = False; vel[:, 1] -= 9.8 * dt; vel *= .992 if t < steps * .5 else .97; s = np.linalg.norm(vel, axis=1); vel *= np.minimum(1, 7 / np.maximum(s, 1e-6))[:, None]; old = P.copy(); P = P + vel * dt
        for k in range(30):
            for a, c, long in pairs:
                d = P[c] - P[a]; l = np.maximum(np.linalg.norm(d, axis=1), 1e-9); e = np.maximum(l - long, 0) + np.minimum(l - long * .9, 0) * .3; m = heavy[a] + heavy[c]; q = d * (e / l / m)[:, None]; P[a] += q * heavy[a][:, None]; P[c] -= q * heavy[c][:, None]
            P[:, 1] = np.maximum(P[:, 1], MESH)
            if k in (14, 29): P = out(P, safe, close); P[:, 1] = np.maximum(P[:, 1], MESH)
        if t > steps * .4 and t % 10 == 0:          # a place that got caught on the wrong side of a spike lets go of it
            for a, c, long in pairs:
                x = np.nonzero(np.linalg.norm(P[c] - P[a], axis=1) > long * 1.5)[0]
                for k in x:
                    for e in (a[k], c[k]):
                        q = next_to[int(e)]
                        if len(q) > 1: P[e] = P[q].mean(0)
        if t > steps * .45: ran = (t % 5 == 0 and freed(P, close)) + between(P, set(close))
        safe = P.copy(); vel = (P - old) / dt; low = P[:, 1] < MESH * 1.2; vel[low] *= [.25, 1, .25]; vel[touch] *= .55
        if t % 60 == 59: print(f'{(t + 1) / 60:.0f} s: moves {np.linalg.norm(vel, axis=1).mean():.2f} m/s, pulled longer by {np.mean(np.concatenate([np.maximum(np.linalg.norm(P[c] - P[a], axis=1) / long - 1, 0) for a, c, long in pairs])) * 100:.1f} % on average, {max((np.linalg.norm(P[c] - P[a], axis=1) / long).max() for a, c, long in pairs) * 100 - 100:.0f} % at most, {touch.sum()} on her, {low.sum()} on the ground, {ran if t > steps * .45 else 0} run through her', flush=True)
    near = set(close)
    for k in range(60):          # at rest: only out of her, and no longer than they are
        ran = freed(P, close) + between(P, near)
        for a, c, long in pairs: d = P[c] - P[a]; l = np.maximum(np.linalg.norm(d, axis=1), 1e-9); q = d * (np.maximum(l - long * 1.08, 0) / l * .25)[:, None]; P[a] += q; P[c] -= q
        P = out(P, P.copy(), close); P[:, 1] = np.maximum(P[:, 1], MESH)
        if k > 20 and not ran: break
    print(f'at rest: {between(P.copy(), near, True)} pieces of {sum(len(a) for a, _, _ in pairs)} run through her, {k + 1} rounds')
    D, X = P[down], P[across]; H = X[BACK]; e = []          # the head rope's ends trail over the ground
    for k, sg in ((0, -1), (-1, 1)):
        p = H[k]; q = np.linspace(0, 1, 16)[1:, None]; long = 2.0 + p[1]; e.append(np.concatenate([p[:1] + sg * q * long, np.maximum(p[1] * (1 - q * 2.2), .055), p[2:] - 1.2 * q ** 1.5 + .22 * np.sin(q * 7 + sg)], 1))
    np.savez(W[1], down=D, across=X, head=np.vstack([e[0][::-1], H, e[1]])); print('it lies: x', P[:, 0].min().round(1), P[:, 0].max().round(1), 'y to', P[:, 1].max().round(1), 'z', P[:, 2].min().round(1), P[:, 2].max().round(1))


main()
