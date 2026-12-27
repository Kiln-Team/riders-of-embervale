# SPDX-License-Identifier: MIT
"""A film of clips that follow each other, with the way the body takes through the world: the great leap from the hold to the landing, with its rider.

  python3 art/leopard/tale.py OUT.mp4 [--sheets] [--up 10] [--ahead 3.5]

The arc is the mod's: its own speed up against 25 m/s^2, no faster down than 20 m/s (src/Leaping.cs)."""
import argparse
import os
import subprocess
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, str(Path(__file__).resolve().parent))
import film  # noqa: E402
import see  # noqa: E402

W, H, FPS, G, MOST = 1280, 720, 60, 25.0, 20.0
SAT = {"leap_gather": "saddle_leap_gather", "leap_spring": "saddle_leap_spring", "leap_fly": "saddle_leap_spring", "leap_land": "saddle_leap_land", "leap_land_hard": "saddle_leap_land_hard", "idle": "saddle"}
film.SAT.update({k: v for k, v in SAT.items() if k != "leap_fly"})


def arc(high):
    """Metres up at every picture from the take-off until it is down again."""
    y, v, out = 0.0, (2 * G * high) ** .5, [0.0]
    while y >= 0 or len(out) < 3:
        for _ in range(4):
            v = max(v - G / FPS / 4, -MOST)
            y += v / FPS / 4
        out.append(max(y, 0.0))
    return np.array(out)


def told(high, ahead, hold, after=1.6, lands="leap_land"):
    """-> cast, bones of every picture with the way they go, {what begins: at which picture}"""
    import ridden
    c = see.clay(see.CLAY)
    rig = film.rig_of("leopard")
    makers = see.clips.of(rig)
    ridden.saddle(c, (0, 1.60, .08), .27)
    way = arc(high)
    got = {n: makers[n]().frames for n in ("idle", "leap_gather", "leap_spring", "leap_fly", lands)}
    seat = {n: ridden.places(SAT[n], "leopard")[:2] for n in ("idle", "leap_gather", "leap_spring", lands)}
    air = len(got["leap_spring"]) - 1
    rows, marks, z = [], {}, 0.0                                     # (clip, picture in it, picture of the rider's clip, y, z)

    def go(name, n, pick, rider, where):
        marks[name] = len(rows)
        for i in range(n):
            y, zz = where(i)
            rows.append((name, min(pick(i), len(got[name]) - 1), rider, min(pick(i) if name != "leap_fly" else air + i, len(seat[rider][0]) - 1), y, zz))
    go("idle", round(.5 * FPS), lambda i: i, "idle", lambda i: (0, 0))
    go("leap_gather", round(hold * FPS), lambda i: i, "leap_gather", lambda i: (0, 0))
    go("leap_spring", min(air, len(way)), lambda i: i, "leap_spring", lambda i: (way[i], ahead * i / FPS))
    go("leap_fly", max(len(way) - air, 0), lambda i: i % (len(got["leap_fly"]) - 1), "leap_spring", lambda i: (way[air + i], ahead * (air + i) / FPS))
    far = ahead * (len(way) - 1) / FPS
    go(lands, len(got[lands]) - 1, lambda i: i, lands, lambda i: (0, far))
    go("idle", round((after - 1) * FPS), lambda i: i, "idle", lambda i: (0, far))
    more = {k: ridden.add(c, *seat[k]) if j == 0 else ridden.moves(*seat[k]) for j, k in enumerate(seat)}
    B, move = [], np.zeros((len(rows), 3))
    for i, (name, k, rider, r, y, zz) in enumerate(rows):
        B.append({**got[name][k], **more[rider][r]})
        move[i] = 0, y, zz
    B = c.bones(B)
    # a new clip takes over within a few pictures, as the game's graph does it
    out = B.copy()
    begins = [i for i in range(1, len(rows)) if rows[i][0] != rows[i - 1][0]]
    for i in begins:
        n = {"leap_spring": 4, "leap_fly": 9, lands: 3}.get(rows[i][0], 12)
        for j in range(n):
            if i + j < len(rows):
                w = (j + 1) / (n + 1)
                w = w * w * (3 - 2 * w)
                out[i + j] = out[i - 1] * (1 - w) + B[i + j] * w
    out[:, :, :3, 3] += move[:, None]
    return c, out, move, marks


def ruler(x=-3.2, z=2.0, n=12):
    """Posts beside the way, a metre each, with a gap between them; every fifth is wide."""
    P, F = [], []
    for i in range(n):
        w = .30 if (i + 1) % 5 == 0 else .10
        lo, hi = np.array([x - w, i + .04, z - w]), np.array([x + w, i + .96, z + w])
        at = len(P)
        P += [[(lo, hi)[a][0], (lo, hi)[b][1], (lo, hi)[c][2]] for a in (0, 1) for b in (0, 1) for c in (0, 1)]
        for q in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)):
            F += [(at + q[0], at + q[1], at + q[2]), (at + q[0], at + q[2], at + q[3])]
    P, F = np.array(P, float), np.array(F)
    return P[F.ravel()] + np.repeat(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), 3, 0) * 1e-3, np.arange(len(F) * 3).reshape(-1, 3)


def shot(job):
    import stage
    view, high, ahead, hold, part, fast, words = job
    c, B, move, marks = told(high, ahead, hold)
    first, last = marks["leap_gather"] - 12, len(B) - 1
    if part == "lands":
        first = marks["leap_land"] - 14
        last = marks["leap_land"] + round(1.15 * FPS)
    if part == "springs":
        first = marks["leap_spring"] - 40
        last = marks["leap_spring"] + 50
    at = np.arange(first, last, fast)
    s = stage.Stage(c, (W, H), stones=ruler() if view == "far" else None)
    label = Image.new("RGBA", (W, H))
    font = next((ImageFont.truetype(f, 22) for f in ("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",) if os.path.exists(f)), ImageFont.load_default(22))
    ImageDraw.Draw(label).text((40, 24), words, fill=(20, 24, 30, 255), font=font)
    label = np.asarray(label, float)
    k = label[..., 3:] / 255
    out = []
    path = move.copy()
    for _ in range(3):                                               # a camera that follows softly
        q = np.pad(path, ((6, 6), (0, 0)), mode="edge")
        path = sum(q[i:i + len(path)] for i in range(13)) / 13
    for x in at:
        i, w = int(x), x % 1
        M = B[i] * (1 - w) + B[min(i + 1, len(B) - 1)] * w
        _, y, z = path[i] * (1 - w) + path[min(i + 1, len(B) - 1)] * w
        if view == "far":
            cam = (25, 5.2, 3.2, 0, 6.3, 3.0, 54, 16)
        elif view == "side":
            cam = (9.6, y + 1.9, z + .9, 0, y + 1.5, z - .3, 50, 0)
        else:
            cam = (5.6, y * .92 + 1.35, z + 6.6, 0, y + 1.35, z - .1, 50, 0)
        out.append((s.picture(M, cam) * (1 - k) + label[..., :3] * k).astype("u1"))
    return np.stack(out)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("out", type=Path)
    ap.add_argument("--up", type=float, default=10)
    ap.add_argument("--ahead", type=float, default=3.5)
    ap.add_argument("--hold", type=float, default=1.5)
    ap.add_argument("--sheets", action="store_true")
    a = ap.parse_args()
    q = (a.up, a.ahead, a.hold)
    jobs = [("far", *q, "all", 1, f"Great leap, {a.up:g} m up. Each post is a metre"), ("side", *q, "all", 1, "the same, the camera goes along"), ("quarter", *q, "springs", .25, "take-off, four times slower"), ("side", *q, "lands", .25, "landing, four times slower")]
    way = subprocess.Popen(["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", str(FPS), "-i", "-", "-c:v", "libx264", "-crf", "17", "-preset", "medium", "-threads", "4", "-pix_fmt", "yuv420p", "-movflags", "+faststart", str(a.out)], stdin=subprocess.PIPE)
    with ProcessPoolExecutor(4) as ex:
        for n, F in enumerate(ex.map(shot, jobs)):
            way.stdin.write(F.tobytes())
            if a.sheets:
                pics = [Image.fromarray(p).resize((512, 288), Image.LANCZOS) for p in F]
                for k in range(0, len(pics), 30):
                    see.sheet(pics[k:k + 30], 5, range(k, k + 30)).save(f"{a.out.with_suffix('')}-{n}-{k:03d}.jpg", quality=86)
    way.stdin.close()
    assert way.wait() == 0
    print(a.out)


if __name__ == "__main__":
    main()
