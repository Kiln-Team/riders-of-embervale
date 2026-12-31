# SPDX-License-Identifier: MIT
"""The gryphon's graph, played outside the game: the finished files of clips and the finished block, state by state with their fades, blends inside blends, smoothing and layers, by the numbers the mod's own code told it.

A ride is a text file, a line for each step of the mod: seconds, turn, climb, legs_turn, legs_climb, place (3), the body's turn in the world (4), its lean (4), velocity (3), speed, path, look, seat."""
import json
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path[:0] = [p for p in (str(HERE.parent),) if p not in sys.path]
from kit import glb  # noqa: E402

FPS = 60
PACK = ROOT / "packs" / "heights"
OURS = "kiln-warhorse:"
NAMES = {"Glide": "glide", "Soar": "soar", "Flap": "flap", "FlapHard": "flap_hard", "Hover": "hover", "Brake": "brake", "Stoop": "stoop", "HoverOff": "hover_off", "Harder": "harder", "Easier": "easier", "ReinIn": "rein_in",
         "Tuck": "tuck", "Unfurl": "unfurl", "SurgeUp": "surge_up", "SurgeAgain": "surge_again", "HitAir": "hit_air", "HitAirAgain": "hit_air_again", "RollLeft": "roll_left", "RollRight": "roll_right", "LeapFly": "leap_fly",
         "TakeOff": "takeoff", "Landing": "landing", "TakeOffRun": "takeoff_run", "TouchDownRun": "touchdown_run", "WaterOff": "water_off", "WaterIn": "water_in", "Crash": "crash", "CrashDown": "crash_down"}


# ------------------------------------------------------------------------------------------------------------------------- turns and places
def unit(q):
    return q / np.linalg.norm(q, axis=-1, keepdims=True)


def times(a, b):
    ax, ay, az, aw = np.moveaxis(a, -1, 0)
    bx, by, bz, bw = np.moveaxis(b, -1, 0)
    return np.stack([aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx, aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz], -1)


def back(q):
    return q * np.array([-1, -1, -1, 1.0])


def near(a, b, w):
    """From turn a to turn b, straight, the shorter way."""
    b = np.where((a * b).sum(-1, keepdims=True) < 0, -b, b)
    return unit(a + (b - a) * w)


def mats(T, Q):
    x, y, z, w = np.moveaxis(Q, -1, 0)
    M = np.zeros((*Q.shape[:-1], 4, 4))
    M[..., 0, 0], M[..., 0, 1], M[..., 0, 2] = 1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)
    M[..., 1, 0], M[..., 1, 1], M[..., 1, 2] = 2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)
    M[..., 2, 0], M[..., 2, 1], M[..., 2, 2] = 2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)
    M[..., :3, 3], M[..., 3, 3] = T, 1
    return M


class Files:
    """All clips of some files, as (places, turns) at 60 pictures a second in the order of the skeleton."""

    def __init__(self, *paths):
        self.at, self.had = {}, {}
        for path in paths:
            doc, blob = glb.read(path)
            for a in doc["animations"]:
                self.at[a["name"]] = (doc, blob, a)
        doc = next(iter(self.at.values()))[0]
        self.nodes = doc["nodes"]
        self.names = [n.get("name") for n in self.nodes]
        self.i = {n: i for i, n in enumerate(self.names)}
        self.up = [-1] * len(self.nodes)
        for i, n in enumerate(self.nodes):
            for c in n.get("children", []):
                self.up[c] = i
        self.order = []
        todo = list(range(len(self.nodes)))
        while todo:
            now = [j for j in todo if self.up[j] < 0 or self.up[j] in self.order]
            self.order += now
            todo = [j for j in todo if j not in now]
        self.rest = (np.array([n.get("translation", [0, 0, 0]) for n in self.nodes], float), np.array([n.get("rotation", [0, 0, 0, 1]) for n in self.nodes], float))

    def clip(self, name):
        if name not in self.had:
            doc, blob, a = self.at[name]
            read = lambda i: glb.numbers(doc, blob, i, real=True).astype(float)
            ends = {}
            for s in a["samplers"]:
                ends.setdefault(s["input"], read(s["input"])[:, 0])
            last = max(x[-1] for x in ends.values())
            n = round(last * FPS)
            t = np.arange(n + 1) / FPS
            T, Q = (np.repeat(x[None], n + 1, 0) for x in self.rest)
            for c in a["channels"]:
                s = a["samplers"][c["sampler"]]
                x, y, j = ends[s["input"]], read(s["output"]), c["target"]["node"]
                if len(x) < 2:
                    v = np.repeat(y[:1], n + 1, 0)
                else:
                    k = np.clip(np.searchsorted(x, t, "right") - 1, 0, len(x) - 2)
                    w = np.clip((t - x[k]) / (x[k + 1] - x[k]), 0, 1)[:, None]
                    v = y[k] + (y[k + 1] - y[k]) * w if c["target"]["path"] == "translation" else near(y[k], y[k + 1], w)
                (T if c["target"]["path"] == "translation" else Q)[:, j] = v
            self.had[name] = (T, unit(Q))
        return self.had[name]

    def seen(self, name, t, loop):
        """The clip at these seconds."""
        T, Q = self.clip(name)
        n = len(T) - 1
        f = np.mod(t * FPS, n) if loop else np.clip(t * FPS, 0, n)
        i = np.minimum(f.astype(int), n - 1)
        w = (f - i)[:, None, None]
        return T[i] + (T[i + 1] - T[i]) * w, near(Q[i], Q[i + 1], w)

    def stands(self, T, Q):
        """Where every joint stands in the body."""
        M = mats(T, Q)
        W = np.empty_like(M)
        for j in self.order:
            W[:, j] = M[:, j] if self.up[j] < 0 else W[:, self.up[j]] @ M[:, j]
        return W


# ------------------------------------------------------------------------------------------------------------------------- the graph
def late(x, seconds, dt=1 / FPS):
    """The game's smoothing of a blend's number: it begins where the number is, and comes nearer by dt / seconds of what is left."""
    if seconds <= 0:
        return x
    out, at = np.empty_like(x), x[0]
    for i, v in enumerate(x):
        out[i] = at = at + (v - at) * min(dt / seconds, 1.0)
    return out


class Graph:
    def __init__(self, block, files, only=None):
        self.g, self.f = block, files
        self.only = only                                                                     # names of the layers that play; None: all of them

    def state(self, name):
        return self.g["states"].get(OURS + name) or self.g["states"].get(name)

    def item(self, item, t, loop, numbers):
        """A clip or a blend, for seconds t with the numbers of those moments."""
        if isinstance(item, str):
            return self.f.seen(item, t, loop)
        if "clip" in item:
            return self.f.seen(item["clip"], t, loop)
        b = item["blend"]
        rows = sorted((float(k), v) for k, v in b["clips"].items())
        x = np.clip(late(numbers[b["input"].removeprefix(OURS)], b.get("smoothing", .2)), rows[0][0], rows[-1][0])
        at = np.array([r[0] for r in rows])
        k = np.clip(np.searchsorted(at, x, "right") - 1, 0, max(len(rows) - 2, 0))
        T = Q = None
        parts = {i: self.item(rows[i][1], t, loop, numbers) for i in sorted({*k, *np.minimum(k + 1, len(rows) - 1)})}
        some = next(iter(parts.values()))
        T, Q = np.empty_like(some[0]), np.empty_like(some[1])
        for i in set(k):
            m = k == i
            j = min(i + 1, len(rows) - 1)
            w = ((x[m] - at[i]) / (at[j] - at[i]) if j > i else np.zeros(m.sum()))[:, None, None]
            T[m] = parts[i][0][m] + (parts[j][0][m] - parts[i][0][m]) * w
            Q[m] = near(parts[i][1][m], parts[j][1][m], w)
        return T, Q

    def added(self, item, t, loop, numbers, still):
        T, Q = self.item(item, t, loop, numbers)
        return T - still[0], times(back(still[1])[None], Q)

    def through(self, states, shows, way):
        """One machine: shows(state, seconds, slice) -> what a state shows; way(state) -> seconds and curve of the fade into it."""
        n = len(states)
        cuts = [0] + [i for i in range(1, n) if states[i] != states[i - 1]] + [n]
        out = None
        for a, b in zip(cuts[:-1], cuts[1:]):
            fade, curve = way(states[a])
            nxt = way(states[b])[0] if b < n else 0
            e = min(n, b + int(np.ceil(nxt * FPS)) + 1)
            t = np.arange(e - a) / FPS
            now = shows(states[a], t, slice(a, e))
            if out is None:
                out = [np.empty((n, *x.shape[1:])) for x in now]
                w = np.ones(e - a)
            else:
                w = np.clip(t / max(fade, 1e-6), 0, 1)
                w = w * w * (3 - 2 * w) if curve == "SmoothStep" else w
            m = w < 1
            i = np.arange(a, e)
            if m.any():
                u = w[m][:, None, None]
                out[0][i[m]] += (now[0][m] - out[0][i[m]]) * u
                out[1][i[m]] = near(out[1][i[m]], now[1][m], u)
            out[0][i[~m]], out[1][i[~m]] = now[0][~m], now[1][~m]
        return out

    def pose(self, states, numbers):
        """states: a name for each picture. numbers: {input: one for each picture}. -> places and turns of all joints, each from the one it hangs on"""
        n, J = len(states), len(self.f.nodes)
        cut = lambda s: {k: v[s] for k, v in numbers.items()}
        way = lambda s: (self.state(s)["blendIn"], self.state(s).get("blendCurve", "Linear"))
        T, Q = self.through(states, lambda s, t, i: self.item(self.state(s), t, self.state(s)["loop"], cut(i)), way)
        for layer in self.g.get("layers", []):
            if self.only is not None and layer["name"] not in self.only:
                continue
            bones = layer.get("bones")
            weight = np.zeros(J)
            for b in bones:
                weight[self.f.i[b]] = bones[b] if isinstance(bones, dict) else 1
            still = [x[0] for x in self.f.clip(layer["reference"])]
            if "states" in layer:
                mine = {k.removeprefix(OURS): v for k, v in layer["states"].items()}
                zero = lambda m: (np.zeros((m, J, 3)), np.tile([0, 0, 0, 1.0], (m, J, 1)))
                dT, dQ = self.through(states, lambda s, t, i: self.added(mine[s], t, mine[s].get("loop", self.state(s)["loop"]), cut(i), still) if s in mine else zero(len(t)),
                                       lambda s: (mine.get(s, {}).get("blendIn", way(s)[0]), mine.get(s, {}).get("blendCurve", way(s)[1])))
            else:
                dT, dQ = self.added({k: layer[k] for k in ("clip", "blend") if k in layer}, np.arange(n) / FPS, layer.get("loop", False), numbers, still)
            on = weight > 0
            T[:, on] += dT[:, on] * weight[on][:, None]
            Q[:, on] = times(Q[:, on], near(np.tile([0, 0, 0, 1.0], (n, on.sum(), 1)), dQ[:, on], weight[on][:, None]))
        return T, Q


def ride(path, start=0.0, end=1e9):
    """A recorded ride at 60 pictures a second: states and numbers, places, turns."""
    rows = [x.split() for x in Path(path).read_text().splitlines()]
    V = np.array([[float(v) for v in r[:21]] for r in rows])
    V[:, [5, 9, 10, 13, 14, 16]] *= -1                                                       # the game's x goes to the right, the model's to the left
    t = np.arange(max(V[0, 0], start), min(V[-1, 0], end), 1 / FPS)
    k = np.clip(np.searchsorted(V[:, 0], t + 1e-9, "right") - 1, 0, len(V) - 2)
    w = np.clip((t - V[k, 0]) / (V[k + 1, 0] - V[k, 0]), 0, 1)[:, None]
    X = V[k] + (V[k + 1] - V[k]) * w
    for a in (8, 12):
        X[:, a:a + 4] = near(V[k, a:a + 4], V[k + 1, a:a + 4], w)
    return dict(t=t, states=[NAMES[rows[i][21]] for i in k], numbers=dict(turn=X[:, 1], climb=X[:, 2], legs_turn=X[:, 3], legs_climb=X[:, 4]), place=X[:, 5:8], turned=X[:, 8:12], lean=X[:, 12:16], velocity=X[:, 16:19], speed=X[:, 19], path=X[:, 20],
                seats=[rows[i][22] if len(rows[i]) > 22 else "" for i in k])


def graph(pack=PACK, only=None):
    block = json.loads((pack / "blocks" / "gryphon.animations.json").read_text())["animations"]["gryphon-moves"]
    folder = pack / "models" / "mounts" / "gryphon"
    return Graph(block, Files(*[p for p in (folder / "gryphon-clips.glb", folder / "gryphon-hang-clips.glb") if p.exists()]), only)
