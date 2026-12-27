# SPDX-License-Identifier: MIT
"""Clay films of the leopard's movements above the horse's, seen by the same camera, both with a rider.

  python3 art/leopard/film.py OUT.mp4 walk:side:3.5 walk:quarter:2.5 gallop:side:2.4 gallop:quarter:2 gallop:side:3:0.25     clip : camera : seconds [: how fast]
  python3 art/leopard/film.py OUT.jpg gallop:close:0,.1,.2 walk:withers:0,.5 [--size 900 700] [--cols 3]                    stills: clip : camera : phases of the stride, or seconds of a clip that has none"""
import argparse
import os
import subprocess
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, str(Path(__file__).resolve().parent))
import see  # noqa: E402

W, H, FPS = 1280, 480, 60
VIEWS = {"up_l": ((3.6, 2.0, 3.6), (0, 1.35, .1), 42), "up_r": ((-3.6, 2.0, 3.6), (0, 1.35, .1), 42), "side": ((10.8, 1.65, -.55), (0, 1.38, -.55), 48), "quarter": ((6.0, 1.9, 7.3), (0, 1.55, -.25), 52), "back": ((4.6, 2.3, -7.6), (0, 1.25, -.2), 48), "front": ((1.3, 1.7, 9), (0, 1.3, 0), 40),
         "near": ((5.6, 1.35, .2), (0, 1.15, .1), 50), "top": ((.02, 9.5, -.86), (0, 1.1, -.86), 42), "over_side": ((3.2, 8.5, -.6), (0, 1.1, -.6), 48), "round": ((6.6, 7.4, -5.6), (0, .7, 0), 44),
         "bend": ((3.4, 2.7, 4.6), (0, 1.35, .35), 40), "bend_in": ((-3.4, 2.7, 4.6), (0, 1.35, .35), 40), "withers": ((2.6, 2.6, 2.6), (0, 1.55, .45), 38), "blades": ((4.2, 2.05, 3.4), (0, 1.35, .75), 34), "paw": ((1.9, .55, 2.6), (.25, .22, .85), 32), "armpit": ((3.4, 1.5, .1), (.2, 1.2, .35), 26), "over": ((.9, 3.4, 1.9), (0, 1.6, .55), 26), "hip": ((3.6, 2.2, -3.6), (0, 1.3, -.8), 38)}
SAT = {n: f"saddle_{n}" for g in ("walk", "trot", "canter", "gallop") for n in (g, g + "_left", g + "_right")} | {f"{g}_fast_{w}": f"saddle_{g}_{w}" for g in ("trot", "canter") for w in ("left", "right")} | {"idle": "saddle", "swim": "saddle_swim", "tread": "saddle_tread", "idle_stretch": "saddle_idle_stretch", "idle_knead": "saddle_idle_knead"} | {n: f"saddle_{n}" for n in ("jump", "leap", "land", "land_run", "stop", "swim_left", "swim_right", "leap_gather", "leap_spring", "leap_land")}


PAINTED = "--painted" in sys.argv                                    # the game's own model instead of clay


def rig_of(who):
    a = see.animal.load(who)
    return see.body.Rig(str(see.ROOT / a["model"]["file"]), a)


def cast(who, name, bare=False):
    """(cast, bones over the whole clip, metres a second)"""
    import ridden
    name, _, sat = name.partition("+")                                       # idle+saddle_up_l0: with another of the rider's clips than its own
    sat = sat or SAT.get(name)
    if who == "horse":
        frames, rig = see.horse_clip(name)
        c, q = see.horse(), rig.animal["gaits"][name]
        v = q["speed"]
    else:
        rig = rig_of(who)
        if PAINTED:
            import shown
            c = shown.cast()
        else:
            c = see.clay(see.CLAY)
        if name == "rest":
            return c, c.bones([{}, {}]), 0
        clip = see.clips.of(rig)[name]()
        frames, v = clip.frames, clip.speed[1]
        c.turn = clip.speed[2]
        if not bare:
            if not (PAINTED and len(c.painted) > 3):                          # until its own saddle is on it
                ridden.saddle(c, (0, 1.63 if PAINTED else 1.60, .08), .30 if PAINTED else .27)
    if not bare and sat:
        P, R, _ = ridden.places(sat, who)
        more = ridden.add(c, P, R)
        n = len(more) if "+" in sat or sat.startswith(("saddle_up", "saddle_down")) else min(len(frames), len(more))
        frames = [{**frames[i % len(frames)], **more[i]} for i in range(n)]
    return c, c.bones(frames), v


def shot(job):
    """Pictures of one animal, one after the other."""
    import stage
    who, name, view, seconds, fast = job
    c, B, v = cast(who, name)
    n = len(B) - 1
    at = np.arange(round(seconds * FPS)) * fast
    i, w = np.floor(at).astype(int), (at % 1)[:, None, None, None]
    M = B[i % n] * (1 - w) + B[(i + 1) % n] * w
    z = at / FPS * v
    if rate := np.radians(getattr(c, "turn", 0)):                              # round a turn: ground and camera stay
        a, r = at / FPS * rate - .6 * np.sign(rate), v / rate
        G = np.tile(np.eye(4), (len(at), 1, 1))
        G[:, 0, 0], G[:, 0, 2], G[:, 2, 0], G[:, 2, 2] = np.cos(a), np.sin(a), -np.sin(a), np.cos(a)
        G[:, 0, 3], G[:, 2, 3] = -r * np.cos(a), r * np.sin(a)                  # round the middle of the picture
        M, z = G[:, None] @ M, z * 0
    else:
        M[:, :, 2, 3] += z[:, None]
    label = Image.new("RGBA", (W, H))
    font = next((ImageFont.truetype(f, 20) for f in ("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", "/usr/share/fonts/TTF/DejaVuSans.ttf") if os.path.exists(f)), ImageFont.load_default(20))
    words = f"{'our horse' if who == 'horse' else os.environ.get('LEOPARD_SAYS', 'snow leopard')}: {name}, {v:.1f} m/s" + (f", {1 / fast:.0f} times slower" if fast != 1 else "")
    ImageDraw.Draw(label).text((24, 12), words, fill=(20, 24, 30, 255), font=font)
    label = np.asarray(label, float)
    k = label[..., 3:] / 255
    s = stage.Stage(c, (W, H))
    return np.stack([(s.picture(m, see.stand(VIEWS[view], z=q)) * (1 - k) + label[..., :3] * k).astype("u1") for m, q in zip(M, z)])


def stills(a):
    import stage
    pics, tags = [], []
    for s in a.shots:
        name, view, at = s.split(":")
        c, B, _ = cast("leopard", name, a.bare)
        n, st = len(B) - 1, stage.Stage(c, tuple(a.size))
        a_gait = None if "+" in name else next((q for q in see.animal.load("leopard")["gaits"].values() if name.split("_")[0] == q["clip"]), None)
        for x in map(float, at.split(",")):
            i = round((x - a_gait.get("starts", 0)) % 1 * a_gait["frames"]) if a_gait else round(x * FPS)
            pics.append(Image.fromarray(st.picture(B[i % n if a_gait else min(i, n)], see.stand(VIEWS[view], z=0)).astype("u1")))
            tags.append(f"{name} {x:g}")
    see.sheet(pics, a.cols, tags).save(a.out, quality=90)
    print(a.out)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("out", type=Path)
    ap.add_argument("shots", nargs="+")
    ap.add_argument("--jobs", type=int, default=5)
    ap.add_argument("--alone", action="store_true", help="without the horse")
    ap.add_argument("--sheets", action="store_true", help="every picture of one stride (what a clip repeats) as sheets beside the film")
    ap.add_argument("--size", type=int, nargs=2, default=(900, 700))
    ap.add_argument("--cols", type=int, default=3)
    ap.add_argument("--painted", action="store_true", help="the game's own model with its pictures")
    ap.add_argument("--bare", action="store_true", help="stills without rider and saddle")
    a = ap.parse_args()
    if a.out.suffix == ".jpg":
        return stills(a)
    rows, jobs = ["leopard"] if a.alone else ["leopard", "horse"], []
    for s in a.shots:
        name, view, seconds, *fast = s.split(":")
        jobs += [(who, name, view, float(seconds), float(fast[0]) if fast else 1.0) for who in rows]
    way = subprocess.Popen(["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H * len(rows)}", "-r", str(FPS), "-i", "-", "-c:v", "libx264", "-crf", "17", "-preset", "medium",
                            "-threads", "4", "-pix_fmt", "yuv420p", "-movflags", "+faststart", str(a.out)], stdin=subprocess.PIPE)
    with ProcessPoolExecutor(a.jobs) as ex:
        done = ex.map(shot, jobs)
        for s in a.shots:
            F = np.concatenate([next(done) for _ in rows], 1)
            way.stdin.write(F.tobytes())
            if a.sheets:
                pics = [Image.fromarray(p[:, 160:1120]).resize((480, 240 * len(rows)), Image.LANCZOS) for p in F[:60]]
                for k in range(0, len(pics), 20):
                    see.sheet(pics[k:k + 20], 4, range(k, k + 20)).save(f"{a.out.with_suffix('')}-{s.replace(':', '-')}-{k:02d}.jpg", quality=87)
    way.stdin.close()
    assert way.wait() == 0
    print(a.out)


if __name__ == "__main__":
    main()
