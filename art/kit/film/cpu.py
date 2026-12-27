# SPDX-License-Identifier: MIT
"""Draws a scene (scene.py) on the processor, for a machine without a graphics card and without Blender:

  python3 art/kit/film/cpu.py <scene.npz> <folder> [--view side eyes] [--from 0 --to 901 --every 1] [--size 960 540] [--rays 3] [--most 900]

Pictures that are in the folder already are left alone, so a run that had to stop goes on where it was. Last line: LEFT <how many are missing>.
"""
import argparse
import shutil
import subprocess
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent

SUN = .55, .80, -.25                    # where the light comes from as the film begins


def drawer(out):
    exe = out / "draw"
    if not exe.exists():
        cc = next(c for c in ("g++-14", "g++", "clang++") if shutil.which(c))
        subprocess.run([cc, "-O3", "-march=native", "-ffast-math", "-std=c++17", "-pthread", "-o", str(exe), str(HERE / "draw.cpp")], check=True)
    return exe


def lay_out(scene, to):
    """The scene as plain files for draw.cpp."""
    q = np.load(scene)
    P, J, W, F, C, hide, n = [], [], [], [], [], {"side": [], "eyes": []}, 0
    for k in sorted({k[:-2] for k in q.files if k.endswith(".J")}):
        p, j, w, f = q[f"{k}.P"], q[f"{k}.J"], q[f"{k}.W"], q[f"{k}.F"]
        P.append(p)
        J.append(np.pad(j.astype("i4"), ((0, 0), (0, 4 - j.shape[1]))))
        W.append(np.pad(w.astype("f4"), ((0, 0), (0, 4 - w.shape[1]))))
        F.append(f + n)
        C.append(np.tile(q[f"{k}.colour"], (len(f), 1)))
        hide["side"].append(np.zeros(len(f), "u1"))
        hide["eyes"].append(q[f"{k}.head"].astype("u1") if f"{k}.head" in q.files else np.zeros(len(f), "u1"))
        n += len(p)
    put = lambda name, x, kind: np.ascontiguousarray(np.concatenate(x) if isinstance(x, list) else x).astype(kind).tofile(to / name)
    put("P", P, "<f4"), put("J", J, "<i4"), put("W", W, "<f4"), put("F", F, "<i4"), put("C", C, "<f4"), put("bones", q["bones"], "<f4")
    put("SP", q["stones.P"], "<f4"), put("SF", q["stones.F"], "<i4"), put("SC", np.tile((.30, .29, .27), (len(q["stones.F"]), 1)), "<f4")
    for v in hide:
        put(f"hide.{v}", hide[v], "u1"), put(f"cam.{v}", q[v], "<f4")
    # the light goes round with the camera at the side, or an animal that turns would show its shadow
    to_it = q["side"][:, 0:3] - q["side"][:, 3:6]
    a = np.arctan2(to_it[:, 0], to_it[:, 2])
    a -= a[0]
    x, y, z = np.array(SUN) / np.linalg.norm(SUN)
    put("sun", np.stack([x * np.cos(a) + z * np.sin(a), np.full(len(a), y), z * np.cos(a) - x * np.sin(a)], 1), "<f4")
    return len(q["bones"])


def small(p):
    Image.open(p).save(p.with_suffix(".jpg"), quality=86)
    p.unlink()


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("scene")
    ap.add_argument("out", type=Path)
    ap.add_argument("--view", nargs="+", default=["side", "eyes"])
    ap.add_argument("--from", type=int, default=0, dest="first")
    ap.add_argument("--to", type=int, default=10 ** 9)
    ap.add_argument("--every", type=int, default=1)
    ap.add_argument("--size", type=int, nargs=2, default=[960, 540])
    ap.add_argument("--rays", type=int, default=3)
    ap.add_argument("--most", type=float, default=900)
    a = ap.parse_args()
    t = time.time()
    a.out.mkdir(parents=True, exist_ok=True)
    exe = drawer(a.out)
    n = min(lay_out(a.scene, a.out), a.to)
    print(f"READY {time.time() - t:.1f} s", flush=True)
    left, begun, done = 0, time.time(), 0
    step = 48 * a.every
    with ThreadPoolExecutor(4) as pool:
        for v in a.view:
            for i in range(a.first, n, step):
                want = [j for j in range(i, min(i + step, n), a.every) if not (a.out / f"{v}-{j:05d}.jpg").exists()]
                if not want:
                    continue
                if time.time() - t > a.most:
                    left += len(want)
                    continue
                subprocess.run([str(exe), str(a.out), v, *map(str, a.size), str(a.rays), str(want[0]), str(min(i + step, n)), str(a.every)], check=True)
                list(pool.map(small, sorted(a.out.glob(f"{v}-*.ppm"))))
                done += len(want)
    print(f"DREW {done} in {time.time() - begun:.0f} s, {(time.time() - begun) / max(done, 1):.2f} s each")
    print(f"LEFT {left}")


if __name__ == "__main__":
    main()
