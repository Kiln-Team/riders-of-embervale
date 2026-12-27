# SPDX-License-Identifier: MIT
"""The scorpion's shot in the promo film, 2.5 s: it breaks out of the sand. The claws shoot up at the cut and come down on the sand; the arms pull the front of the body out, the legs step out one
after another and lift the rest; the tail tears loose last and comes over the back. Then it stands.

  python3 art/scorpion/film.py <clay.npz> <out.npz>"""
import math
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit import make  # noqa: E402
from kit.act import Curve  # noqa: E402
from kit.film import shot  # noqa: E402
from kit.film.shot import back, onto, put, spring, two_bones, way  # noqa: E402
from kit.limb import spin  # noqa: E402
from kit.space import Ry, Rz, about, at, euler, smooth, unit  # noqa: E402

DEEP = 1.76                                                       # so far down nothing of it is seen
TAIL = [f"tail_{i:03d}" for i in range(1, 7)] + ["sting"]
UP = 26, 62, 81, 99, 133, 167, 205                                # the tail over the back: degrees up from straight back, joint by joint
LIES = (-30, 0), (-36, 2), (-10, 5), (0, 8), (0, 12), (4, 14), (16, 16)     # and in the sand: degrees up, and round to its right

BODY = dict(y=[(-.35, -DEEP), (.16, -DEEP), (.40, -1.44), (.62, -.84), (.86, -.20), (1.04, .045), (1.24, -.045), (1.46, .012), (1.72, -.03), (1.95, 0), (2.5, .006)],
            z=[(-.35, -.10), (.3, -.10), (.62, .06), (.95, 0), (2.5, 0)],
            pitch=[(-.35, 0), (.14, 0), (.36, 9), (.58, 15), (.78, 9), (1.02, -1.5), (1.20, -2.2), (1.45, 3.0), (1.74, -2.4), (1.98, .3), (2.14, 0), (2.5, .3)],
            roll=[(-.35, 0), (.10, 0), (.34, -5), (.60, 3.5), (.84, -1.5), (1.05, 0), (2.5, 0)],
            yaw=[(-.35, 3), (.2, 3), (.46, -3), (.78, 2), (1.1, 0), (2.5, 0)])
# the wrists, where the world has them: up out of the sand, down onto it, there while the body comes up, and off it into the guard
WRIST = dict(l=dict(x=[(-.35, .72), (0, .76), (.22, 1.02), (.46, 1.14), (.80, 1.14), (1.12, 1.10), (1.45, 1.00), (2.5, 1.00)],
                    y=[(-.35, -1.35), (-.14, -1.02), (0, -.62), (.17, -.06), (.27, .10), (.46, .15), (.72, .17), (.98, .98), (1.22, 1.66), (1.48, 1.54), (1.76, 1.60), (2.1, 1.57), (2.5, 1.58)],
                    z=[(-.35, 1.72), (0, 1.74), (.22, 1.90), (.46, 2.26), (.78, 2.26), (1.12, 2.22), (1.45, 2.24), (2.5, 2.24)]),
             r=dict(x=[(-.35, .70), (.07, .74), (.30, 1.00), (.55, 1.20), (.88, 1.22), (1.20, 1.26), (1.52, 1.26), (2.5, 1.26)],
                    y=[(-.35, -1.35), (-.06, -1.02), (.08, -.62), (.25, -.02), (.35, .12), (.55, .17), (.80, .17), (1.06, .84), (1.30, 1.42), (1.56, 1.32), (1.82, 1.37), (2.15, 1.34), (2.5, 1.35)],
                    z=[(-.35, 1.70), (.08, 1.72), (.30, 1.88), (.55, 2.22), (.86, 2.22), (1.20, 2.12), (1.52, 2.10), (2.5, 2.06)]))
# where the claw points: up out of the sand, laid on it, then up again; round to its own outside. The right one stands wide, so that one sees the head between them from the front and right
HAND = dict(l=dict(up=[(-.35, 74), (.10, 80), (.24, 66), (.46, -9), (.78, -13), (1.02, 6), (1.26, 36), (1.52, 25), (1.80, 28), (2.5, 27)], side=[(-.35, 0), (.2, 6), (.46, 16), (.8, 18), (1.28, 34), (1.6, 27), (2.5, 27)],
                   roll=[(-.35, 0), (.8, 0), (1.35, 50), (2.5, 50)]),
            r=dict(up=[(-.35, 72), (.18, 78), (.33, 64), (.55, -9), (.86, -13), (1.10, 6), (1.35, 34), (1.61, 23), (1.88, 26), (2.5, 25)], side=[(-.35, 0), (.28, 5), (.55, 30), (.9, 34), (1.36, 48), (1.7, 42), (2.5, 42)],
                   roll=[(-.35, 0), (.9, 0), (1.45, 72), (2.5, 72)]))
OPEN = dict(l=[(-.35, 0), (-.02, 0), (.13, 20), (.34, 22), (.50, 5), (.95, 4), (1.26, 34), (1.56, 23), (1.66, 22), (1.95, 26), (2.5, 25)], r=[(-.35, 0), (.06, 0), (.21, 20), (.42, 20), (.58, 5), (1.02, 4), (1.36, 34), (1.68, 23), (1.78, 22), (2.05, 26), (2.5, 25)])
LANDS = dict(l1=.56, r1=.68, l2=.64, r2=.75, r3=.80, l3=.87, r4=.88, l4=.95)     # when each foot comes down on the sand
STANDS = dict(l1=(.14, -.10), r1=(.16, -.20), l2=(.04, -.20), r2=(0, -.26), l3=(0, .14), r3=(.06, .10), l4=(.10, -.12), r4=(.04, -.16))    # how far out and ahead of its rest: nobody stands square


def tail():
    """Every joint's way, [pictures, joints, (up, side)]: pulled from the root, each joint after the one before it; what has weight comes late and goes a little too far."""
    t, out = shot.seconds(), []
    for i, (u, (l, s)) in enumerate(zip(UP, LIES)):
        a = np.array([smooth(x, 1.00 + .030 * i, 1.52 + .036 * i) for x in t])
        lift = np.array([smooth(x, .70, 1.05) for x in t]) * (6, 8, 3, 0, 0, 0, 0)[i]          # the rump takes its root along
        out.append(spring(np.stack([l + (u - l) * a + lift * (1 - a), s * (1 - a)], 1), 17 - .9 * i, .60))
    return np.array(out).transpose(1, 0, 2)


def main():
    clay, to = sys.argv[1:3]
    rig = make.rig_of("scorpion")
    p, T = rig.p, tail()
    C = lambda table: {k: Curve(v, .05) for k, v in table.items()}
    body, wrist, hand, opens = C(BODY), {s: C(WRIST[s]) for s in "lr"}, {s: C(HAND[s]) for s in "lr"}, C(OPEN)
    frames, worst = [], {}
    for f, t in enumerate(shot.seconds()):
        b = {k: c(t) for k, c in body.items()}
        shake = 1.1 * math.sin(2 * math.pi * 6.5 * (t - 1.10)) * math.exp(-5 * max(t - 1.10, 0)) * smooth(t, 1.10, 1.18)      # it shakes the sand off
        breath = .008 * math.sin(2 * math.pi * (t - 1.9) / 2.2) * smooth(t, 1.85, 2.2)
        trunk = about(rig.pivot, euler(b["pitch"], b["yaw"], b["roll"] + shake), (0, b["y"] + breath, b["z"]))
        out = {j: trunk for j in rig.names}
        out[rig.animal["skeleton"]["root"]] = np.eye(4)
        head = trunk @ about(p["head"], euler(-.45 * b["pitch"] + 5 * smooth(t, .3, .6) * (1 - smooth(t, .8, 1.2)), 0, 0))
        out["head"] = head
        for s, k in (("L", 1), ("R", -1)):
            chew = 9 * smooth(t, 1.15, 1.3) * (1 - smooth(t, 1.5, 1.8)) + 2.5 * math.sin(2 * math.pi * t * 1.4 + k) * smooth(t, 1.2, 1.6)
            out[f"jaw_{s}"] = head @ about(p[f"jaw_{s}"], Ry(k * chew))
        # the tail hangs on the body, its joints on each other
        M, R = trunk, np.eye(3)
        lean = np.array(Rz(-15 * smooth(t, 1.10, 1.70)))                                    # over the head, not behind the right claw
        for i, j in enumerate(TAIL):
            q, e = p[j], p[TAIL[i + 1]] if i < 6 else p[j] + back(UP[6])
            to_ = lean @ back(*T[f, i])
            R = onto(R @ unit(e - q), to_) @ R
            at_ = at(trunk, q) if i == 0 else at(M, q)
            M = put(q, trunk[:3, :3] @ R, at_)
            out[j] = M
        for s, k in (("L", 1), ("R", -1)):
            w, h = wrist[s.lower()], hand[s.lower()]
            S, E, W = (p[f"claw_{i}_{s}"] for i in (1, 2, 3))
            s0 = at(trunk, S)
            free = smooth(t, .70 + (s == "R") * .08, 1.05)
            pole = np.array([k * (1.0 - .7 * free), .55 + .5 * free, -.1 + .35 * free])      # the elbow out to the side, later up
            e1, w1 = two_bones(s0, s0 + (E - S), s0 + (W - S), np.array([k * w["x"](t), w["y"](t), w["z"](t)]), pole)
            out[f"claw_1_{s}"] = put(S, onto(trunk[:3, :3] @ (E - S), e1 - s0) @ trunk[:3, :3], s0)
            out[f"claw_2_{s}"] = put(E, onto(trunk[:3, :3] @ (W - E), w1 - e1) @ trunk[:3, :3], e1)
            tip = unit(np.array([k * (.43 - .86), 1.46 - 1.27, 3.31 - 2.36]))
            aim = way(h["up"](t), k * h["side"](t))
            H = put(W, spin(aim, k * h["roll"](t)) @ onto(trunk[:3, :3] @ tip, aim) @ trunk[:3, :3], w1)
            out[f"claw_3_{s}"] = H
            # the finger opens in the plane of the claw
            q = p[f"claw_finger_{s}"]
            across = unit(np.cross(tip, q - W))
            out[f"claw_finger_{s}"] = H @ about(q, spin(across, opens[s.lower()](t)))
            worst["arm"] = max(worst.get("arm", 0), float(np.linalg.norm(w1 - np.array([k * w["x"](t), w["y"](t), w["z"](t)]))))
        for key, leg in rig.legs.items():
            on, off = LANDS[key], LANDS[key] - .40
            a = smooth(t, off, on)
            F = leg.F + np.array([leg.side * STANDS[key][0], 0, STANDS[key][1]])
            deep = -DEEP - .10
            y = deep + (0 - deep) * smooth(t, off, on - .15) + .34 * math.sin(math.pi * min(max((t - on + .22) / .22, 0), 1)) ** 1.2 * (1 if t < on else 0)
            x = F * [1, 0, 1] - np.array([leg.side * .10, 0, 0]) * (1 - smooth(t, on - .24, on))
            s0 = at(trunk, leg.S)
            pts, R, ang, far, bend = leg.solve(s0, np.array([x[0], y if t < on else 0.0, x[2]]), leg.axis)
            leg.place(out, pts, R, pts[-1], np.eye(3))
            worst["leg"] = max(worst.get("leg", 0), far)
        frames.append(out)
    a = 28 * math.pi / 180
    t = shot.seconds()
    u = np.array([smooth(x, -.25, 2.05) for x in t])[:, None]
    d, h = 5.6 + 4.2 * u, .30 + .70 * u
    film = shot.camera(np.c_[-math.sin(a) * d + .30, h, math.cos(a) * d + .5], np.c_[0 * u + .30, .85 + .95 * u, 0 * u + .5], 41.1)
    side = shot.camera((-11.5, 2.0, .2), (0, 1.75, .2), 36)
    names, B, head = shot.write(to, clay, frames, film, side)
    print(len(B), "pictures; arm short by", round(worst["arm"], 3), "m; leg stretched", round(worst["leg"], 3), "; most sudden", shot.jumps(names, B, head))
    q = np.load(to)
    for x in (-.35, -.05, 0, .1, .2, .3, .45, .6, .8, 1.0, 1.3, 1.6, 1.9, 2.4):
        P = shot.bent(q, shot.BEFORE + round(x * 60), every=5)
        print(f"{x:5.2f} s  highest {P[:, 1].max():5.2f} at x {P[P[:, 1].argmax()][0]:5.2f} z {P[P[:, 1].argmax()][2]:5.2f}  above the sand {100 * (P[:, 1] > 0).mean():3.0f} %  wide {P[P[:, 1] > -.05][:, 0].min() if (P[:, 1] > -.05).any() else 0:5.2f} .. {P[P[:, 1] > -.05][:, 0].max() if (P[:, 1] > -.05).any() else 0:5.2f}")


if __name__ == "__main__":
    main()
