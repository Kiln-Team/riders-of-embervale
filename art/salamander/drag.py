# SPDX-License-Identifier: MIT
"""The salamander's tail in a corner between two faces: how it comes off the ground as the animal goes up a rock.

It is thick, heavy and wet, so nobody poses it: it is let go. A chain in the plane of the walk hangs from the hips, with the weight of each link, a stiffness that falls with its thickness, the ground it lies and drags on
and the rock it comes to hang against. What the hips do is given, the rest is weight: the root comes up first, what still lies is dragged to the foot of the rock, the tip leaves last, swings in and comes to rest."""
import math

import numpy as np

STIFF = .30                                                    # m^3 at STIFF_AT thick: how far a bend spreads over it, cubed
STIFF_AT = .30
EASES = .10                                                    # seconds in which a bend gives way
RUBS = .55                                                     # friction on the ground, and what is left of it on the wet rock
WET = .15
FOLDS = np.radians(np.r_[40, 38, 34, 30, np.full(12, 27)])     # what a joint gives before skin lies on skin

HARD = 30


def path(rows, fps, on=(0, 0, 0), rests=False):
    """A quiet way through the pictures (metres towards the rock, metres up, the way straight back is), as a function of the seconds; before them it comes as in the first two, or it `rests`, after them it goes on by `on` a second."""
    X = np.asarray(rows, float)
    n, wide = 8, 1.6
    first, last = (X[1] - X[0]) * (not rests), np.asarray(on, float) / fps
    first[2] = 0

    def at(t):
        i = t * fps
        k = np.arange(int(math.floor(i)) - n + 1, int(math.floor(i)) + n + 1)
        w = np.exp(-.5 * ((k - i) / wide) ** 2)
        Y = X[np.clip(k, 0, len(X) - 1)] + np.minimum(k, 0)[:, None] * first + np.maximum(k - len(X) + 1, 0)[:, None] * last
        return w @ Y / w.sum()
    return at


def follows(meant, fps, quick, eases=.72, fine=20):
    """[picture, link] radians that each link means to point to -> where it points: it comes after, each as `quick` (radians a second) as it is, and swings a little past."""
    X = np.asarray(meant, float)
    q, v, out = X[0].copy(), np.zeros(X.shape[1]), [X[0].copy()]
    dt = 1 / fps / fine
    for a, b in zip(X, X[1:]):
        for i in range(fine):
            to = a + (b - a) * (i + 1) / fine
            v += dt * (quick ** 2 * (to - q) - 2 * eases * quick * v)
            q = q + dt * v
        out.append(q.copy())
    return np.array(out)


class Tail:
    """long: of its links; wide: from each joint, and the tip, to its skin; rest: how much each link points further up than the one before it when nothing pulls at it, the first against the hips (radians)."""

    def __init__(self, long, wide, rest):
        self.long, self.wide, self.rest = np.asarray(long, float), np.asarray(wide, float), np.asarray(rest, float)
        r = (self.wide[1:] + self.wide[:-1]) / 2
        link = r ** 2 * self.long
        self.mass = np.r_[link[1:], 0] / 2 + link / 2
        thick = self.wide[:-1]
        w = thick ** 2 * 9.81
        self.k = STIFF * (thick / STIFF_AT) ** 2 * w / self.long

    def runs(self, seconds, hips, start, lean=0.0, weight=lambda t: (0, -1.0), rate=1200, every=20, rest=None):
        """hips(t) -> (metres towards the rock, 0 at its foot; metres up; which way straight back is, radians from towards the rock, up is a quarter turn). start: the links' angles at 0. weight(t): which way
        it is pulled, towards the rock and up, of its weight. rest(t): how it means to be then, instead of `rest`. -> pictures, 60 a second:
        the links' angles."""
        n, dt = len(self.long), 1 / rate
        q, v = np.array(start, float), np.zeros(n)
        D = np.eye(n) - np.eye(n, k=-1)                                                              # a link against the one before it
        up, off = np.array([math.sin(lean), math.cos(lean)]), np.array([-math.cos(lean), math.sin(lean)])
        low = np.tril(np.ones((n, n)))
        m, wide = self.mass, self.wide[1:]
        place = lambda t: np.array(hips(t)[:2], float)
        out = [q.copy()]
        for i in range(int(round(seconds * rate))):
            t = i * dt
            e = 1 / 480
            r0, r1, r2 = place(t - e), place(t), place(t + e)
            go, pull = (r2 - r0) / (2 * e), (r2 - 2 * r1 + r0) / e ** 2
            back = hips(t)[2]
            c, s = np.cos(q), np.sin(q)
            Jx, Jy = low * (-self.long * s), low * (self.long * c)                                   # node, link
            x, y = r1[0] + low @ (self.long * c), r1[1] + low @ (self.long * s)
            ax, ay = -low @ (self.long * c * v * v) + pull[0], -low @ (self.long * s * v * v) + pull[1]
            M = Jx.T @ (m[:, None] * Jx) + Jy.T @ (m[:, None] * Jy)
            wx, wy = weight(t)
            f = Jx.T @ (m * (9.81 * wx - ax)) + Jy.T @ (m * (9.81 * wy - ay))
            turn = D @ q - np.r_[back, np.zeros(n - 1)] - (self.rest if rest is None else rest(t))
            over = np.sign(turn) * np.maximum(np.abs(turn) - FOLDS, 0)
            k = self.k * (1 + HARD * (over != 0))
            f -= D.T @ (self.k * turn + HARD * self.k * over)
            K, C = D.T @ (k[:, None] * D), D.T @ ((EASES * self.k)[:, None] * D)
            A = M * (1 + .8 * dt) + dt * C + dt * dt * K
            b = M @ v + dt * f
            for deep, N, T, hard, rub in ((wide - y, (Jy * 1, 0), (Jx * 1, 0), 1, RUBS), (wide - (x * off[0] + y * off[1]), (Jx * off[0] + Jy * off[1], 0), (Jx * up[0] + Jy * up[1], 0), .5, WET)):
                on = deep > 0
                if hard == .5:
                    on &= x * up[0] + y * up[1] > wide                                               # what lies on the ground is beside the rock
                if not on.any():
                    continue
                Jn, Jt = N[0][on], T[0][on]
                axis = np.array([0, 1.0]) if hard == 1 else off
                along = np.array([1.0, 0]) if hard == 1 else up
                kp = m[on] * (2 * math.pi * 14 * hard) ** 2
                cp = 2 * 1.0 * np.sqrt(kp * m[on])
                vn, vt = Jn @ v + go @ axis, Jt @ v + go @ along
                push = np.maximum(kp * deep[on] - cp * vn, 0)
                live = push > 0
                f_n = kp * deep[on] - cp * (go @ axis)
                A += Jn[live].T @ ((dt * cp + dt * dt * kp)[live, None] * Jn[live])
                b += dt * Jn[live].T @ f_n[live]
                drag = rub * np.minimum(push, 4 * m[on] * 9.81) / np.maximum(np.abs(vt), .08)
                A += dt * Jt.T @ (drag[:, None] * Jt)
                b -= dt * Jt.T @ (drag * (go @ along))
            v = np.linalg.solve(A, b)
            q = q + dt * v
            if (i + 1) % every == 0:
                out.append(q.copy())
        return np.array(out)

    def places(self, root, q):
        q = np.atleast_2d(q)
        root = np.broadcast_to(np.asarray(root, float), (len(q), 2))
        d = np.stack([np.cos(q), np.sin(q)], -1) * self.long[None, :, None]
        return np.concatenate([root[:, None], root[:, None] + np.cumsum(d, 1)], 1)


# ------------------------------------------------------------------------------------------------------------------- into its description
def blend(number, clips, smoothing):
    return {"blend": {"input": number, "circular": False, "smoothing": smoothing, "clips": clips}}


def layers(own):
    """What lies over its climb: the tail by its way to the ground, for an upright rock and one that leans; and what calms the sway in that part of it that lies."""
    n = range(len(own.AT))
    name = lambda i: "tail_along" + (f"_{i}" if i else "")
    key = lambda far: f"{own.which(far):g}"
    trail, free = {"-0.9": "trail", "0": "still"}, lambda clip: {"0": clip, key(4.2): clip}
    most = max(own.LEANS.values())
    leans = lambda clip: blend("slope", {f"{lean / most:g}": clip + end for end, lean in own.LEANS.items()}, -1)
    rows = {**trail, **{key(own.AT[i]): leans(name(i)) for i in reversed(n)}}
    down = lambda i: "tail_down" + (f"_{i}" if i else "")
    lies = {"goes": {**blend("lands", {**trail, **{key(own.AT[i]): down(i) for i in reversed(n)}}, .15), "loop": True, "blendIn": .2}}
    lies["idle"] = {**blend("lands", {"0": "still", **{key(own.AT[i]): down(i) for i in reversed(n)}}, .15), "loop": True, "blendIn": .3}
    lies |= {state: {**blend("lands", rows, SOFT), "loop": True, "blendIn": t} for state, t in (("climb", .2), ("climb_idle", .3), ("climb_turn_left", .25), ("climb_turn_right", .25), ("climb_slip", .15))}
    lies |= {state: {**blend("lands", rows, SOFT), "loop": True, "blendIn": t} for state, t in (("climb_in_air", .1), ("climb_over", .12), ("climb_off", .08))}
    lies["climb_in"] = {**leans("tail_in"), "loop": False, "blendIn": .12}
    calms = {f"{at}": blend("lands", {**free(f"tail_calm{w}_0"), **{key(own.CALMS[i]): f"tail_calm{w}_{i + 1}" for i in reversed(range(len(own.CALMS)))}}, SOFT) for at, w in ((0, ""), (1, "_fast"))}
    return lies, {"climb": {**blend("gait", calms, -1), "loop": True, "blendIn": .2}}


SOFT = .08                                                       # the graph's own smoothing of the number, seconds; the code gives it that much ahead (tail_ahead)


def main():
    """python3 art/salamander/drag.py: writes the row of poses and the table into packs/heights/mounts/drafts, and nothing else there."""
    import json
    import re
    import sys
    from pathlib import Path
    root = Path(__file__).resolve().parents[2]
    sys.path.insert(0, str(root / "art"))
    from kit import make
    from salamander import clips as own
    line = lambda x: json.dumps(x)
    draft = root / "packs/heights/mounts/drafts/salamander.json"
    text = draft.read_text()
    rows = own.poses(make.rig_of("salamander", pack=root / "packs/heights"))
    text, n = re.subn(r'  "poses": \{.*?\]\}\},\n', lambda _: '  "poses": {\n' + ",\n".join(f"    {line(k)}: {line(v)}" for k, v in rows.items()) + "\n  },\n", text, flags=re.S) if '"poses": {"' in text else \
        re.subn(r'  "poses": \{\n.*?\n  \},\n', lambda _: '  "poses": {\n' + ",\n".join(f"    {line(k)}: {line(v)}" for k, v in rows.items()) + "\n  },\n", text, flags=re.S)
    assert n == 1 and json.loads(text)["poses"] == rows, n
    draft.write_text(text)
    code = draft.with_name("salamander.code.json")
    text, (lies, calms) = code.read_text(), layers(own)

    def states(which):
        return ",\n".join(f"            {line(k)}: {line(v)}" for k, v in which.items())
    a = text.index('          "states": {\n', text.index('"name": "lies"'))
    z = text.index("\n          }\n", a)
    text = text[:a] + '          "states": {\n' + states(lies) + text[z:]
    calm = ('        {\n          "name": "calms",\n          "mode": "additive",\n          "reference": "still",\n          "bones": [' + ", ".join(line(f"tail_{i:03d}") for i in range(1, 17)) + '],\n          "states": {\n' + states(calms) + "\n          }\n        }")
    end = text.index("\n          }\n        }", text.index('"name": "lies"')) + len("\n          }\n        }")
    if '"name": "calms"' in text:
        there = text.index("\n          }\n        }", text.index('"name": "calms"')) + len("\n          }\n        }")
        text = text[:end] + ",\n" + calm + text[there:]
    else:
        text = text[:end] + ",\n" + calm + text[end:]
    table = f'"tail_ahead": 0.1, "tail_leans": {max(own.LEANS.values()):g}, "tail_tips": {line(list(own.TIPS))},\n      "tail_along": [[{own.AT[0]}, 1], [{own.FREE}, 0]]'
    text, n = re.subn(r'(?:"tail_ahead": [^\n]*\n\s+)?"tail_along": \[\[.*?\]\]', table, text)
    assert n == 1
    json.loads(text)
    code.write_text(text)


if __name__ == "__main__":
    main()
