# SPDX-License-Identifier: MIT
"""Clay films of the fox's movements above the horse's, seen by the same camera, both with a rider (the leopard's film.py for another animal).

  python3 art/fox/ridefilm.py OUT.mp4 walk:side:3.5 walk:quarter:2.5 gallop:side:2.4 gallop:quarter:2 gallop:side:3:0.25     clip : camera : seconds [: how fast]
  python3 art/fox/ridefilm.py OUT.jpg gallop:close:0,.1,.2 walk:withers:0,.5 [--size 900 700] [--cols 3]                    stills: clip : camera : phases of the stride, or seconds of a clip that has none"""
import argparse
import os
import subprocess
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "art"), str(ROOT / "art/leopard")]
os.environ["LEOPARD_OUT"] = os.environ.get("FOX_OUT", "out/mounts/fox/ride")          # where see.py looks for the clay
import see  # noqa: E402

W, H, FPS = 1280, 480, 60
VIEWS = {"side": ((10.8, 1.65, -.55), (0, 1.38, -.55), 48), "quarter": ((6.0, 1.9, 7.3), (0, 1.55, -.25), 52), "back": ((4.6, 2.3, -7.6), (0, 1.25, -.2), 48), "front": ((1.8, 2.1, 10), (0, 1.45, 0), 50),
         "near": ((5.6, 1.35, .2), (0, 1.15, .1), 50), "top": ((3.2, 8.5, -.6), (0, 1.1, -.6), 48),
         "withers": ((2.6, 2.6, 2.6), (0, 1.55, .45), 38), "blades": ((4.2, 2.05, 3.4), (0, 1.35, .75), 34), "paw": ((1.9, .55, 2.6), (.25, .22, .85), 32), "armpit": ((3.4, 1.5, .1), (.2, 1.2, .35), 26), "over": ((.9, 3.4, 1.9), (0, 1.6, .55), 26), "hip": ((3.6, 2.2, -3.6), (0, 1.3, -.8), 38)}
PAINTED = os.environ.get("PAINTED", "1") == "1"          # 0: grey clay without its hair, to see the body work
SAT = {"walk": "saddle_walk", "trot": "saddle_trot", "canter": "saddle_canter", "gallop": "saddle_gallop", "idle": "saddle", "trot_fast_left": "saddle_trot_left", "trot_fast_right": "saddle_trot_right", "canter_fast_left": "saddle_canter_left", "canter_fast_right": "saddle_canter_right",
       **{n: "saddle_" + n for n in ("walk_left", "walk_right", "gallop_left", "gallop_right", "swim", "tread", "stop", "jump", "leap", "land", "land_run", "leap_gather", "leap_spring", "leap_land", "leap_land_hard", "alert", "hit")}}


def painted(model="models/mounts/fox/fox.glb", coat="models/textures/fox"):
    """The fox as the game has it, in plain colours taken from its pictures: the coat's outer surface instead of the thin body under it, so one sees how much hair there is where hands and tail are. Its strips of hair are left out."""
    from PIL import Image
    doc, blob = see.glb.read(see.ROOT / model)
    c = see.Cast(doc["nodes"][j]["name"] for j in doc["skins"][0]["joints"])
    for m in doc["meshes"]:
        for p in m["primitives"]:
            a, name = p["attributes"], doc["materials"][p["material"]]["name"].split("_")[-1].lower()
            if "hair" in name:
                continue
            P, J, W, UV, F = (see.glb.numbers(doc, blob, i, real=r) for i, r in ((a["POSITION"], False), (a["JOINTS_0"], False), (a["WEIGHTS_0"], True), (a["TEXCOORD_0"], True), (p["indices"], False)))
            F = F.reshape(-1, 3).astype(int)
            pic = Image.open(see.ROOT / coat / f"{name}_albedo.png").convert("RGB")
            pic = np.asarray(pic.resize((pic.width // 32, pic.height // 32), Image.BOX) if name in ("coat", "face") else pic, float) / 255          # single hairs in it would spot the big triangles
            h, w = pic.shape[:2]
            uv = UV[F].mean(1) % 1.0
            rgb = pic[(uv[:, 1] * h).astype(int).clip(0, h - 1), (uv[:, 0] * w).astype(int).clip(0, w - 1)] ** 2.2
            centre = rgb[np.random.default_rng(3).choice(len(rgb), min(9, len(rgb)), replace=False)]          # a handful of colours: the renderer has one for each piece
            for _ in range(12):
                near = ((rgb[:, None] - centre[None]) ** 2).sum(2).argmin(1)
                centre = np.array([rgb[near == i].mean(0) if (near == i).any() else centre[i] for i in range(len(centre))])
            for i in range(len(centre)):
                if (near == i).any():
                    c.add(P, F[near == i], J, W, tuple(centre[i]))
    return c


def cast(who, name, bare=False):
    """(cast, bones over the whole clip, metres a second)"""
    import ridden
    if who == "horse":
        frames, rig = see.horse_clip(name)
        c, q = see.horse(), rig.animal["gaits"][name]
        v = q["speed"]
    else:
        a = see.animal.load(who)
        rig = see.body.Rig(str(see.ROOT / a["model"]["file"]), a)
        c = painted() if PAINTED else see.clay(see.CLAY)
        if name == "rest":
            return c, c.bones([{}, {}]), 0
        climbs = name.startswith(("saddle_up", "saddle_down"))          # getting on and off goes on beside an animal that stands
        clip = see.clips.of(rig)["idle" if climbs else name]()
        frames, v = clip.frames, clip.speed[1]
        if not bare and not PAINTED:
            ridden.saddle(c, (0, 1.86, .08), .27)
    if not bare and (name in SAT or name.startswith("saddle_")):
        P, R, _ = ridden.places(SAT.get(name, name), who)
        more = ridden.add(c, P, R)
        if who != "horse" and climbs:
            frames = [frames[i % (len(frames) - 1)] for i in range(len(more))]
        n = min(len(frames), len(more))
        frames = [{**frames[i], **more[i]} for i in range(n)]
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
    M[:, :, 2, 3] += z[:, None] * 1.0
    label = Image.new("RGBA", (W, H))
    font = next((ImageFont.truetype(f, 20) for f in ("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", "/usr/share/fonts/TTF/DejaVuSans.ttf") if os.path.exists(f)), ImageFont.load_default(20))
    words = f"{'our horse' if who == 'horse' else 'fox'}: {name}, {v:.1f} m/s" + (f", {1 / fast:.0f} times slower" if fast != 1 else "")
    ImageDraw.Draw(label).text((100, 12), words, fill=(20, 24, 30, 255), font=font)
    label = np.asarray(label, float)
    k = label[..., 3:] / 255
    s = stage.Stage(c, (W, H))
    return np.stack([(s.picture(m, see.stand(VIEWS[view], z=q)) * (1 - k) + label[..., :3] * k).astype("u1") for m, q in zip(M, z)])


def stills(a):
    import stage
    pics, tags = [], []
    for s in a.shots:
        name, view, at = s.split(":")
        c, B, _ = cast("fox", name, a.bare)
        n, st = len(B) - 1, stage.Stage(c, tuple(a.size))
        a_gait = next((q for q in see.animal.load("fox")["gaits"].values() if name.split("_")[0] == q["clip"]), None)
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
    ap.add_argument("--bare", action="store_true", help="stills without rider and saddle")
    a = ap.parse_args()
    if a.out.suffix == ".jpg":
        return stills(a)
    rows, jobs = ["fox"] if a.alone else ["fox", "horse"], []
    for s in a.shots:
        name, view, seconds, *fast = s.split(":")
        jobs += [(who, name, view, float(seconds), float(fast[0]) if fast else 1.0) for who in rows]
    way = subprocess.Popen(["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H * len(rows)}", "-r", str(FPS), "-i", "-", "-c:v", "libx264", "-crf", "17", "-preset", "medium",
                            "-threads", "4", "-pix_fmt", "yuv420p", "-movflags", "+faststart", str(a.out)], stdin=subprocess.PIPE)
    with ProcessPoolExecutor(a.jobs, max_tasks_per_child=1) as ex:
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
