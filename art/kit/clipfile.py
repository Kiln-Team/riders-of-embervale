# SPDX-License-Identifier: MIT
"""Reads a file of clips back, as the game would: where every joint stands at any picture. For checks: they look at the file, not at the numbers it was made from."""
import numpy as np

from . import glb
from .space import mat, slerp


class File:
    def __init__(self, path, rig):
        self.doc, self.blob = glb.read(path)
        self.rig = rig
        self.names = [a["name"] for a in self.doc["animations"]]
        self.nodes = self.doc["nodes"]
        self.parent = {c: i for i, n in enumerate(self.nodes) for c in n.get("children", [])}

    def data(self, i):
        x = glb.numbers(self.doc, self.blob, i, real=True)
        return x if x.shape[1] > 1 else x[:, 0]

    def worlds(self, clip, joints, fps=60, only=None):
        """joint -> [frame, 4, 4] at 60 frames a second, linear between keys; `only`: just these frames."""
        an = self.doc["animations"][self.names.index(clip)]
        tr = {}
        end = 0.0
        for c in an["channels"]:
            s = an["samplers"][c["sampler"]]
            tr[(c["target"]["node"], c["target"]["path"])] = (self.data(s["input"]), self.data(s["output"]))
            end = max(end, float(self.data(s["input"])[-1]))
        n = round(end * fps)
        out = {j: [] for j in joints}
        idx = {j: next(i for i, m in enumerate(self.nodes) if m.get("name") == j) for j in joints}

        def local(i, t):
            node = self.nodes[i]
            v = {"translation": np.array(node.get("translation", [0, 0, 0]), float), "rotation": np.array(node.get("rotation", [0, 0, 0, 1]), float)}
            for p in v:
                if (i, p) in tr:
                    x, y = tr[(i, p)]
                    k = int(np.clip(np.searchsorted(x, t, "right") - 1, 0, len(x) - 2)) if len(x) > 1 else 0
                    w = 0.0 if len(x) < 2 else float(np.clip((t - x[k]) / (x[k + 1] - x[k]), 0, 1))
                    a, b = y[k], y[min(k + 1, len(y) - 1)]
                    v[p] = a + (b - a) * w if p == "translation" else slerp(a.astype(float), b.astype(float), w)
            M = np.eye(4)
            M[:3, :3] = mat(v["rotation"]) * np.array(node.get("scale", [1, 1, 1]), float)
            M[:3, 3] = v["translation"]
            return M
        for f in range(n + 1) if only is None else only:
            memo = {}

            def world(i):
                if i not in memo:
                    memo[i] = (world(self.parent[i]) if i in self.parent else np.eye(4)) @ local(i, f / fps)
                return memo[i]
            for j in joints:
                out[j].append(world(idx[j]))
        return {j: np.array(v) for j, v in out.items()}
