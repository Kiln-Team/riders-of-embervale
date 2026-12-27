# SPDX-License-Identifier: MIT
"""Plays the clips as the game's graph does: every joint against its parent, a blend by `turn` that holds a blend by `climb` in each of its places, states that fade into one another. For looking and measuring; the game uses its own."""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE]
import fly
import ground
import link
import stand

R = fly.R


def quats(M):
    """(..., 3, 3) -> (..., 4), x y z w; the larger half of the formula each time."""
    m = lambda i, j: M[..., i, j]; q = np.stack([np.stack([1 + m(0, 0) - m(1, 1) - m(2, 2), m(1, 0) + m(0, 1), m(2, 0) + m(0, 2), m(2, 1) - m(1, 2)], -1), np.stack([m(1, 0) + m(0, 1), 1 - m(0, 0) + m(1, 1) - m(2, 2), m(2, 1) + m(1, 2), m(0, 2) - m(2, 0)], -1),
                                                 np.stack([m(2, 0) + m(0, 2), m(2, 1) + m(1, 2), 1 - m(0, 0) - m(1, 1) + m(2, 2), m(1, 0) - m(0, 1)], -1), np.stack([m(2, 1) - m(1, 2), m(0, 2) - m(2, 0), m(1, 0) - m(0, 1), 1 + m(0, 0) + m(1, 1) + m(2, 2)], -1)], -2)
    d = np.stack([q[..., i, i] for i in range(4)], -1); q = np.take_along_axis(q, d.argmax(-1)[..., None, None], -2)[..., 0, :]; return q / np.linalg.norm(q, axis=-1, keepdims=True)


def mats(q):
    x, y, z, w = np.moveaxis(q, -1, 0); return np.stack([np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], -1), np.stack([2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], -1), np.stack([2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)], -1)], -2)


def fade(a, b, w):
    """Between two local poses (places, turns)."""
    if w <= 0 or w >= 1:
        return a if w <= 0 else b
    s = np.sign((a[1] * b[1]).sum(-1, keepdims=True)); q = a[1] * (1 - w) + b[1] * np.where(s == 0, 1, s) * w; return a[0] * (1 - w) + b[0] * w, q / np.linalg.norm(q, axis=-1, keepdims=True)


class Graph:
    """pose(state, seconds, turn, climb) -> local pose; moves(local pose) -> {joint: 4 x 4 move from the bind pose}"""

    def __init__(self, states=('glide', 'flap')):
        r = self.rig = fly.rig(); doc, _ = R.glb.read(os.path.join(fly.horsekit.MODELS, 'pegasus.glb')); up = {c: i for i, n in enumerate(doc['nodes']) for c in n.get('children', [])}; at = {j: k for k, j in enumerate(r.joints)}
        self.names, self.par = r.names, [at.get(up.get(j), -1) for j in r.joints]; self.rest = np.stack([r.rest[n] for n in r.names]); self.inv = np.linalg.inv(self.rest); self.order = []; todo = list(range(len(self.par)))
        while todo:                                                # parents first
            now = [j for j in todo if self.par[j] < 0 or self.par[j] in self.order]; self.order += now; todo = [j for j in todo if j not in now]
        self.base = np.stack([np.eye(4) if p >= 0 else self.rest[j] @ np.linalg.inv(self.rest[j]) for j, p in enumerate(self.par)]); C = fly.ready([n for s in states if s in fly.STATES for n in fly.names(s).values()]); self.clip = {n: self.local(M @ self.rest) for n, (_, M, _) in C.items()}; self.once = set()
        for n, (_, M, _) in link.ready([n for s in states if s in link.LINKS for n in link.names(s).values()]).items():
            self.clip[n] = self.local(M @ self.rest); self.once.add(n)
        for s in states:                                           # looks of one clip each: moves from and to the ground, gaits
            if s not in fly.STATES and s not in link.LINKS:
                J, M = (stand.ready([s]) if s in stand.MOVES else ground.ready([s]))[s][:2]; self.clip[s] = self.local(M[:, [J.index(j) for j in self.names]] @ self.rest)
                if s in stand.MOVES or not (s in ground.RUN or ground.steps(s)['loop']):
                    self.once.add(s)

    def local(self, W):
        p = np.array(self.par); U = np.where((p >= 0)[None, :, None, None], W[:, np.maximum(p, 0)], np.eye(4)); L = np.linalg.inv(U) @ W; return L[..., :3, 3], quats(L[..., :3, :3])

    def at(self, clip, t):
        T, Q = self.clip[clip]; n = len(T) - 1; f = min(t * fly.FPS, n - 1e-6) if clip in self.once else (t * fly.FPS) % n; i = int(f); return fade((T[i], Q[i]), (T[i + 1], Q[i + 1]), f - i)

    def pose(self, state, t, turn=0., climb=0.):
        if state not in fly.STATES and state not in link.LINKS:
            return self.at(state, t)
        X, Y, N = link.grid(state)

        def two(places, v):
            v = min(max(v, places[0]), places[-1]); i = min(int(np.searchsorted(places, v, 'right')) - 1, len(places) - 2) if len(places) > 1 else 0; return (places[i], places[min(i + 1, len(places) - 1)], 0. if len(places) < 2 else (v - places[i]) / (places[i + 1] - places[i]))
        a, b, w = two(X, turn); c, d, u = two(Y, climb); side = lambda x: fade(self.at(N[x, c], t), self.at(N[x, d], t), u); return fade(side(a), side(b), w) if w > 0 else side(a)

    def moves(self, pose):
        L = np.zeros((len(self.par), 4, 4)); L[:, :3, :3] = mats(pose[1]); L[:, :3, 3] = pose[0]; L[:, 3, 3] = 1; W = np.empty_like(L)
        for j in self.order:
            W[j] = L[j] if self.par[j] < 0 else W[self.par[j]] @ L[j]
        return dict(zip(self.names, W @ self.inv))


if __name__ == '__main__':
    g = Graph()                                                    # a clip played alone has to come out as it went in; between two clips no bone may get shorter
    C = fly.ready(['flap_climb_left']); J, M, _ = C['flap_climb_left']; m = g.moves(g.pose('flap', 20 / 60, -1, 1)); print('one clip back, worst', max(np.abs(m[j] - M[20, i]).max() for i, j in enumerate(J)))
    p = lambda m, j: R.at(m[j], g.rig.p[j]); pairs = [('spine_005', 'neck_001'), ('neck_001', 'neck_004'), ('neck_004', 'skull'), ('spine_002', 'spine_005'), ('thigh_L', 'lower_leg_L'), ('lower_leg_L', 'hind_foot_L'), ('forearm_L', 'forefoot_L'), ('wing_arm_L', 'wing_forearm_L'), ('wing_forearm_L', 'wing_hand_L')]
    for s, t in (('glide', 1.), ('flap', .1), ('flap', .5)):
        worst = {}
        for x in (-1, -.5, 0, .5, 1):
            for y in (-1, -.75, -.5, -.25, 0, .5, 1):
                m = g.moves(g.pose(s, t, x, y))
                for a, b in pairs:
                    k = np.linalg.norm(p(m, a) - p(m, b)) / np.linalg.norm(g.rig.p[a] - g.rig.p[b]); worst.setdefault(a + '-' + b, []).append((round(k, 3), x, y))
        print(s, t, {k: min(v) for k, v in worst.items()})
