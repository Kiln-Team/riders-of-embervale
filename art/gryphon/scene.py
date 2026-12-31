# SPDX-License-Identifier: MIT
"""Films in clay of several clips one after the other, with the way the game carries the body between them: on a cliff, out of the air, onto a mark.

  python3 art/gryphon/scene.py MODEL.npz OUT.npz perch [--from 0] [--seconds 20] [--off 9]          a name out of SCENES; then art/kit/film/draw.py -- OUT.npz FOLDER, VIEWS="side eyes ..."

A scene is a list of shots: dict(clip, start, end: seconds in the clip, world: second of the clip -> 4x4 the animal's space into the world, fade: seconds it takes over from the shot before)."""
import argparse
import math
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path[:0] = [p for p in (str(HERE), str(HERE.parent)) if p not in sys.path]
import cling  # noqa: E402
import strike  # noqa: E402
import up  # noqa: E402
from air import PIVOT  # noqa: E402
from kit import clips, make  # noqa: E402
from kit.film import beside, figure as figure_, sitting  # noqa: E402
from kit.gait import FPS  # noqa: E402
from kit.space import Ry, Rz, bump, mat, quat, slerp, smooth as S  # noqa: E402

HIGH = 4.0                                                                # how high above the ground the place of a held perch is


def moved(p, deg=0.0, yaw=0.0):
    M = cling.nose(deg)
    M[:3, :3] = Ry(yaw) @ M[:3, :3]
    M[:3, 3] = p
    return M


def approach(way, v, seconds, touch=cling.TOUCH):
    """PerchPath.At and the lean on the way: second of the clip perch_in -> world."""
    way, v = np.array(way, float), np.array(v, float)

    def world(t, nose=21.0):
        u = min(max((t - touch + seconds) / seconds, 0), 1)
        p = -way + way * (u * u * (3 - 2 * u)) + v * (seconds * u * (1 - u) ** 2)
        return moved(p, nose + (cling.PITCH - nose) * S(t, 0, cling.PITCHED))
    return world


def perch():
    way, v = (0, .35, 5.6), (0, -.2, 7.2)
    T = max(.5, 1.9 * math.hypot(*way) / 7)
    goes = approach(way, v, T)
    still = lambda t: moved((0, 0, 0), cling.PITCH)
    return [dict(clip="hover", start=0, end=T - cling.TOUCH, world=lambda t: goes(t - (T - cling.TOUCH)), fade=0), dict(clip="perch_in", start=0, end=cling.HOLDS, world=goes, fade=.15), dict(clip="perch", start=0, end=4, world=still, fade=.1),
            dict(clip="perch_look", start=0, end=3, world=still, fade=.2)]


def spring():
    still = lambda t: moved((0, 0, 0), cling.PITCH)
    out = lambda t: moved(cling.sprung(t), cling.PITCH + (20 - cling.PITCH) * S(t, .38, .90))
    end = cling.sprung(.9)
    return [dict(clip="perch_look", start=5.5, end=6, world=still, fade=0), dict(clip="perch_spring", start=0, end=.9, world=out, fade=.12), dict(clip="flap", start=0, end=1.4, world=lambda t: moved(end + np.array([0, 5.0 * t - .5 * t * t, 2.2 * t * t]), 20 - 6 * S(t, 0, 1)), fade=.2)]


def over():
    still = lambda t: moved((0, 0, 0), cling.PITCH)
    end = cling.climbed(1.6)
    return [dict(clip="perch_look", start=5.6, end=6, world=still, fade=0), dict(clip="perch_over", start=0, end=1.6, world=cling.climbed, fade=.12), dict(clip="idle", start=0, end=.8, world=lambda t: end, fade=.2)]


def stoop(before=.7):
    """Out of the glide onto a mark that stands on the ground, and away. Second 0 is where the talons hit."""
    down, up, speed = -46.0, 24.0, 27.0
    T0, T1 = -(strike.HITS + before + strike.FOLDS + .4), strike.HIT + strike.AWAY - strike.HITS + .6
    t = np.arange(T0, T1 + 1, 1 / 240)
    ang = np.array([down * S(x, T0 + .4, T0 + 1.05) if x < 0 else up * S(x, .08, .34) for x in t])
    nose = np.array([down * S(x, T0 + .4, T0 + 1.05) + (up - down) * S(x, -.02, .42) for x in t])
    v = np.array([speed * (.72 + .28 * S(x, T0, T0 + 1.2)) * (1 - .85 * bump(x, -.01, .02, .07, .16)) * (1 - .5 * S(x, .2, 1.5)) for x in t])
    y, z = np.cumsum(v * np.sin(np.radians(ang))) / 240, np.cumsum(v * np.cos(np.radians(ang))) / 240
    y, z = y - np.interp(0, t, y), z - np.interp(0, t, z)

    def world(x):
        return moved((0, np.interp(x, t, y) + 2.15 - HIGH, np.interp(x, t, z) - 1.45), .85 * np.interp(x, t, nose))
    a, b, c = T0, T0 + .4, T0 + .4 + strike.FOLDS
    d, e, f = -strike.HITS, strike.HIT - strike.HITS, strike.HIT + strike.AWAY - strike.HITS
    of = lambda start: (lambda u: world(start + u))
    return [dict(clip="glide", start=0, end=.4, world=of(a), fade=0), dict(clip="strike_in", start=0, end=strike.FOLDS, world=of(b), fade=.12), dict(clip="strike", start=0, end=before, world=of(c), fade=.1), dict(clip="strike_hit", start=0, end=strike.HIT, world=of(d), fade=.04),
            dict(clip="strike_out", start=0, end=strike.AWAY, world=of(e), fade=.1), dict(clip="flap", start=0, end=.6, world=of(f), fade=.15)]


def rise():
    """From the stand up into the air as the game carries it (up.total), ahead, and into the circle of the soaring."""
    A, B, C, E = .3, 81 / 60 + .35, 1.5, 2.0
    lift = up.total(lambda t: up.OFF * up.S(t, .56, 1.12), 0., 3.)
    t = np.arange(0, B + C + E + 1, 1 / 240)
    vy = np.where(t < B, 0, up.OFF - 3.6 * np.array([S(x, B, B + 1.6) for x in t]))
    v = np.array([11 * S(x, B - .1, B + 1.9) for x in t])
    turn = np.cumsum([34 * S(x, B + 1.0, B + 2.0) for x in t]) / 240
    x_, z_ = np.cumsum(v * np.sin(np.radians(turn))) / 240, np.cumsum(v * np.cos(np.radians(turn))) / 240
    y_ = np.cumsum(vy) / 240 + lift(B)

    def world(u):
        f = lambda a: float(np.interp(u, t, a))
        M = moved((f(x_), (float(lift(u)) if u < B else f(y_)) - HIGH, f(z_)), 9 * bump(u, B, B + .5, B + 1.0, B + 1.9), f(turn))
        roll = Rz(-26 * S(u, B + 1.0, B + 1.9))
        lean = np.eye(4)
        lean[:3, :3], lean[:3, 3] = roll, PIVOT - roll @ PIVOT
        return M @ lean
    return [dict(clip="idle", start=0, end=A, world=lambda u: world(0), fade=0), dict(clip="takeoff", start=0, end=B, world=world, fade=.15), dict(clip="hover_off", start=0, end=C - .5, world=lambda u: world(B + u), fade=.15),
            dict(clip="flap_left", start=0, end=.7, world=lambda u: world(B + C - .5 + u), fade=.2), dict(clip="soar_left", start=0, end=E - .2, world=lambda u: world(B + C + .2 + u), fade=.35)]


def one(name, seconds, world=None):
    return [dict(clip=name, start=0, end=seconds, world=world or (lambda t: moved((0, 0, 0), cling.PITCH)), fade=0)]


SCENES = dict(perch=perch, spring=spring, over=over, still=lambda: one("perch", .05), hold=lambda: one("perch", 4), look=lambda: one("perch_look", 6), catch=lambda: perch()[:2], stoop=stoop, rise=rise)
POSTS = {"stoop", "rise"}                                                     # scenes on open ground
STAY = dict(stoop=(10.5, 2.6, 7.5), rise=(6.5, 1.5, 8.0), spring=(8.5, 3.2, -4.5))             # where a camera stands that only turns after the animal


def rock(rng):
    """The cliff: an upright face and a flat top with a sharp edge, uneven a little further off."""
    P, F = [], []

    def sheet(o, a, b, n, m, out, calm):
        base = len(P)
        for i in range(n + 1):
            for j in range(m + 1):
                p = np.array(o, float) + np.array(a, float) * i / n + np.array(b, float) * j / m
                far = max(abs(p[0]) - calm[0], 0) + max(calm[1](p), 0)
                P.append(p + np.array(out, float) * (.10 * math.sin(2.1 * p[0] + 1.3 * p[1] + .7 * p[2]) - .10 + .035 * rng.normal()) * min(far, 1.6))
        for i in range(n):
            for j in range(m):
                k = base + i * (m + 1) + j
                F.extend([(k, k + 1, k + m + 2), (k, k + m + 2, k + m + 1)])
    f, l = cling.FACE, cling.LIP
    sheet((-7, -HIGH, f), (14, 0, 0), (0, l + HIGH, 0), 56, 24, (0, 0, 1), (.9, lambda p: -1.1 - p[1]))
    sheet((-7, l, f), (14, 0, 0), (0, 0, 9), 56, 36, (0, 1, 0), (.9, lambda p: p[2] - 3.4))
    return np.array(P), np.array(F)[:, ::-1]


def blended(A, B, w, rest):
    """Between two pictures of joint moves [joints, 4, 4]."""
    out = B.copy()
    for j, p in enumerate(rest):
        R = mat(slerp(quat(A[j, :3, :3]), quat(B[j, :3, :3]), w))
        a, b = A[j, :3, :3] @ p + A[j, :3, 3], B[j, :3, :3] @ p + B[j, :3, 3]
        out[j, :3, :3], out[j, :3, 3] = R, a + (b - a) * w - R @ p
    return out


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("mesh")
    ap.add_argument("out")
    ap.add_argument("scene")
    ap.add_argument("--from", type=float, default=0, dest="first")
    ap.add_argument("--seconds", type=float, default=99)
    ap.add_argument("--off", type=float, default=9)
    ap.add_argument("--look", default="0,0,0", help="where the cameras look, from the middle of the back")
    a = ap.parse_args()
    rig = make.rig_of("gryphon", pack=make.ROOT / "packs/heights")
    parts, names = beside.flesh(a.mesh)
    all_, rest = clips.of(rig), np.array([rig.p.get(n, np.zeros(3)) for n in names + ["seat"]])
    q = np.load(a.mesh, allow_pickle=True)
    heads = {str(n): p for n, p in zip(q["names"], q["head"])}
    rest = np.array([heads.get(n, r) for n, r in zip(names + ["seat"], rest)])
    M, W, last, made = [], [], None, {}
    for s in SCENES[a.scene]():
        c = made.setdefault(s["clip"], all_[s["clip"]]())
        n, m = round((s["end"] - s["start"]) * FPS), len(c.frames) - 1
        for i in range(n):
            t = s["start"] + i / FPS
            k = round(t * FPS)
            f = c.frames[k % m if c.loop else min(k, m)]
            X = np.array([f.get(j, np.eye(4)) for j in names + ["seat"]])
            G = s["world"](t)
            if last is not None and i / FPS < s["fade"]:
                X = blended(last, X, S(i / FPS, 0, s["fade"]), rest)
            M.append(X)
            W.append(G)
        last = M[-1]
    lo, hi = round(a.first * FPS), round((a.first + a.seconds) * FPS)
    M, W = np.array(M), np.array(W)
    W[:, 1, 3] += HIGH
    B = W[:, None] @ M
    n = len(B)
    z = {}
    for k, (P, F, J, w, colour) in parts.items():
        z |= {f"{k}.P": P, f"{k}.F": F, f"{k}.J": J, f"{k}.W": w, f"{k}.colour": colour}
    figure, R = sitting.rider(B[:, -1], np.zeros(n), 0.0, FPS, rig.animal["seat"], None)
    for k, (P, F, b, colour) in figure.items():
        z |= {f"rider_{k}.P": P, f"rider_{k}.F": F, f"rider_{k}.J": np.full((len(P), 1), len(names) + b, "i2"), f"rider_{k}.W": np.ones((len(P), 1), "f4"), f"rider_{k}.colour": colour}
    bones = [B[:, :-1], R, np.tile(np.eye(4), (n, 1, 1, 1))]
    if a.scene in POSTS:
        P, F = figure_.limb((0, .25, .32), (0, 1.42, .32), .24, .17)        # the mark
        P = P + [0, 0, 0 if a.scene == "stoop" else -60]
    else:
        P, F = rock(np.random.default_rng(3))
        P[:, 1] += HIGH
    z |= {"rock.P": P.astype("f4"), "rock.F": F.astype("i4"), "rock.J": np.full((len(P), 1), len(names) + R.shape[1], "i2"), "rock.W": np.ones((len(P), 1), "f4"), "rock.colour": np.array((.17, .165, .155))}
    mid = (B[:, names.index("spine_003")] @ np.append(heads["spine_003"], 1))[:, :3]
    look = np.stack([sitting.soft(mid[:, k:k + 1], .20, FPS)[:, 0] for k in range(3)], 1) + np.array([float(x) for x in a.look.split(",")])
    cam = lambda d: np.c_[look + np.array(d, float) * a.off / 9, look, np.full(n, 38.), np.zeros(n)].astype("f4")
    views = dict(side=cam((9, .6, 0)), eyes=cam((6.6, 1.6, 5.8)), back=cam((3.2, 1.0, -8.4)), top=cam((.02, 9, -1.5)), rear=cam((0, 2.5, -8.6)), right=cam((-9, .6, 0)))
    if a.scene in STAY:
        views["stay"] = np.c_[np.tile(STAY[a.scene], (n, 1)), look, np.full(n, 46.), np.zeros(n)].astype("f4")
    np.savez(a.out, **{k: v[lo:hi] for k, v in dict(bones=np.concatenate(bones, 1)[:, :, :3].astype("f4"), way=np.zeros((n, 5)), **views).items()}, fps=FPS, **z, **{"stones.P": np.zeros((3, 3), "f4"), "stones.F": np.array([[0, 1, 2]], "i4")})
    print(a.scene, len(range(n)[lo:hi]), "pictures")


if __name__ == "__main__":
    main()
