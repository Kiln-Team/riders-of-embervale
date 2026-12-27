# SPDX-License-Identifier: MIT
"""Where a piece of the net is slit so that it can lie flat: from every opening to the rim, and tubes with a closed end along their whole length, on the side nobody looks at."""
import heapq
import numpy as np


def slits(P, F, N, fc, cuts):
    """cuts: piece -> the side its slit runs on, or None (then only openings are joined to the rim). -> pairs of corners"""
    n = len(P); seam = set(); e = np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); es = np.sort(e, 1)
    for c in np.unique(fc):
        side = cuts.get(int(c)); d = np.array(side or (0, -1, 0), float); d /= np.linalg.norm(d); cost = 1.02 - N @ d; tri = F[fc == c]; u, k = np.unique(np.sort(np.vstack([tri[:, [0, 1]], tri[:, [1, 2]], tri[:, [2, 0]]]), 1), axis=0, return_counts=True); adj, bed, left = {}, {}, set(); ln = np.linalg.norm(P[u[:, 0]] - P[u[:, 1]], axis=1); w = ln * (.06 + (cost[u[:, 0]] + cost[u[:, 1]]) ** 2)
        for (a, b), l, q, z in zip(u.tolist(), ln.tolist(), w.tolist(), k.tolist()):
            adj.setdefault(a, []).append((b, q, l)); adj.setdefault(b, []).append((a, q, l))
            if z == 1: bed.setdefault(a, []).append((b, l)); bed.setdefault(b, []).append((a, l)); left |= {a, b}
        loops = []
        while left:
            st = [left.pop()]; g = set(st)
            while st:
                for y, _ in bed[st.pop()]:
                    if y in left: left.discard(y); g.add(y); st.append(y)
            loops.append((sum(l for a in g for _, l in bed[a]) / 2, g))
        loops.sort(key=lambda x: -x[0])

        def walk(src, dst=None, flat=False):
            D = {v: 0. for v in src}; prev = {}; h = [(0., v) for v in src]; heapq.heapify(h)
            while h:
                x, v = heapq.heappop(h)
                if x > D.get(v, 1e9): continue
                if dst and v in dst:
                    while v in prev: seam.add((min(v, prev[v]), max(v, prev[v]))); v = prev[v]
                    return D
                for y, q, l in adj[v]:
                    q = x + (l if flat else q)
                    if q < D.get(y, 1e9): D[y] = q; prev[y] = v; heapq.heappush(h, (q, y))
            return D
        if not loops: print('SLIT', int(c), 'has no rim'); continue
        done = set(loops[0][1])
        for l, g in loops[1:]:
            if l > .20: walk(done, g); done |= g
        if side and not [1 for l, _ in loops[1:] if l > .20] and loops[0][0] < 4: D = walk(loops[0][1], None, True); walk(loops[0][1], {max(D, key=D.get)})
        # a tunnel through the piece (a bridge of skin): cut it open too, by the shortest ways round it
        g = 2 - len(loops) - (len(adj) - len(u) + len(tri))
        if g > 0:
            D = {v: 0. for v in done}; prev = {}; h = [(0., v) for v in done]; heapq.heapify(h)
            while h:
                x, v = heapq.heappop(h)
                if x > D[v]: continue
                for y, _, l in adj[v]:
                    if x + l < D.get(y, 1e9): D[y] = x + l; prev[y] = v; heapq.heappush(h, (x + l, y))
            tree = {(min(a, b), max(a, b)) for a, b in prev.items()}; by = {}; up = list(range(len(tri)))
            def top(a):
                while up[a] != a: up[a] = up[up[a]]; a = up[a]
                return a
            for i, t in enumerate(tri.tolist()):
                for a, b in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])): by.setdefault((min(a, b), max(a, b)), []).append(i)
            rest = []
            for (a, b), fs in sorted(by.items(), key=lambda q: -(D[q[0][0]] + D[q[0][1]] + np.linalg.norm(P[q[0][0]] - P[q[0][1]]))):
                if len(fs) != 2 or (a, b) in tree or (a, b) in seam: continue
                i, j = top(fs[0]), top(fs[1])
                if i != j: up[i] = j
                else: rest.append((a, b))
            for a, b in rest:
                seam.add((a, b))
                for v in (a, b):
                    while v in prev: seam.add((min(v, prev[v]), max(v, prev[v]))); v = prev[v]
            print('SLIT', int(c), 'has', g // 2, 'tunnel(s), cut near', [tuple(P[a].round(2).tolist()) for a, _ in rest])
    return np.array(sorted(seam), 'i4').reshape(-1, 2)
