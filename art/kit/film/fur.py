# SPDX-License-Identifier: MIT
"""Real hair on a moving animal, in plain numbers: every strand has a root on the resting skin, a normal and a way it lies, a length, a lock it belongs to. `Fur.at` gives all strands in one moment: they ride on
the skin (the joints' weights of their root), lie as they do, gather into locks, hang a little and bend in the wind. Nothing depends on the moment before, and the same second always gives the same hair.

Used by beasts.py (Blender's hair curves) and by the clay pictures."""
import numpy as np

STEPS = np.array([0., .18, .42, .70, 1.])          # where a strand's points sit along its length


def unit(v):
    return v / np.maximum(np.sqrt((v * v).sum(-1, keepdims=True)), 1e-9)


class Fur:
    def __init__(self, q, gusts=1., only=None):
        """q: the animal's npz. gusts: how unsteady the wind is (0: a steady one). only: which strands."""
        pick = slice(None) if only is None else only
        g = lambda k: q["fur." + k][pick]  # noqa: E731
        self.root, self.n, self.d = (g(k).astype("f4") for k in ("root", "n", "d"))
        self.J, self.W = g("J").astype(int), g("W").astype("f4")
        self.long, self.wide, self.lift, self.lock, self.phase, self.stiff = (g(k).astype("f4") for k in ("long", "wide", "lift", "lock", "phase", "stiff"))
        self.colour, self.lead, self.gusts = g("colour").astype("f4"), g("lead").astype(int), gusts
        if only is not None:          # who lost its leader leads itself
            new = np.full(len(q["fur.long"]), -1)
            new[only] = np.arange(len(self.long))
            lead = new[self.lead]
            self.lead = np.where(lead < 0, np.arange(len(lead)), lead)

    def matrices(self, B):
        """B: joints, 3, 4 -> one per strand."""
        B = B.astype("f4").reshape(len(B), 12)
        M = np.zeros((len(self.root), 12), "f4")
        for k in range(self.J.shape[1]):
            M += self.W[:, k:k + 1] * B[self.J[:, k]]
        return M.reshape(-1, 3, 4)

    def at(self, B, t=0., wind=(0, 0, 0)):
        """-> points (strands, 5, 3) in the animal's space and the skin's normal under each strand. wind: metres a second in the animal's space."""
        M = self.matrices(B)
        R = np.einsum("nij,nj->ni", M[:, :, :3], self.root) + M[:, :, 3]
        n = unit(np.einsum("nij,nj->ni", M[:, :, :3], self.n))
        d = unit(np.einsum("nij,nj->ni", M[:, :, :3], self.d))
        L = self.long[:, None]
        w = np.asarray(wind, "f4")
        fast = float(np.linalg.norm(w))
        soft = np.clip(self.long / .11, 0, 1.5) ** 1.35 * self.stiff          # long hair gives way, short hair hardly
        if fast > .01:
            e = w / fast
            # gusts run over the body with the wind; every lock shivers in its own time
            s = R @ e
            p = self.phase
            g = 1 + self.gusts * (.30 * np.sin(2 * np.pi * (1.15 * t - s / 2.3) + .8 * np.sin(3 * R[:, 1] + 1.)) + .16 * np.sin(2 * np.pi * (2.9 * t - s / 1.1) + 2.1 + p * .35))
            shiver = self.gusts * np.stack([np.sin(2 * np.pi * 3.4 * t + p), np.sin(2 * np.pi * 4.3 * t + 1.7 * p + 1.), np.sin(2 * np.pi * 2.9 * t + 2.3 * p + 2.)], 1).astype("f4")
            lee = n @ e          # 1: the skin looks where the wind goes, -1: into the wind
            push = (fast / 8.) ** 1.3 * g * soft * (.62 + .30 * lee)
            blow = push[:, None] * e + (.075 * min(fast / 8., 1.5) * soft)[:, None] * shiver
        X = np.empty((len(R), len(STEPS), 3), "f4")
        x = R - n * .003
        X[:, 0] = x
        up = self.lift[:, None]
        hang = np.array([0, -1., 0], "f4") * (.30 * np.clip(L / .12, 0, 1.3))
        for k in range(1, len(STEPS)):
            u = (STEPS[k] + STEPS[k - 1]) / 2
            way = d * (.55 + .45 * u) + n * up * (1.75 - 1.75 * u) + hang * u
            if fast > .01:
                way = way + blow * (.25 + 1.15 * u)
                into = (way * n).sum(1, keepdims=True)
                way = way - n * np.minimum(into - .10 * (1 - u), 0)          # pressed against the skin, never into it
            x = x + unit(way) * L * (STEPS[k] - STEPS[k - 1])
            X[:, k] = x
        # locks: the tips of neighbours come together
        c = self.lock[:, None]
        for k in range(1, len(STEPS)):
            X[:, k] += (X[self.lead, k] - X[:, k]) * c * STEPS[k] ** 1.25
        return X, n

    def widths(self):
        """Radius at every point: full from the root on, thin at the tip."""
        return self.wide[:, None] * .5 * np.array([.8, 1., .92, .62, .10], "f4")
