#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Is an animal that is finished still the same after a change of the tools? Makes its clips anew, in a folder of their own, and compares them with the ones that ship. Writes nothing in the mod.

  python3 art/kit/prove.py [--names walk,trot] [--jobs 4] [--out DIR] [--old FILE.glb] [--before 8aaedd30] [--both] [--of 2dcbc7a5,now]

Two answers: whether every number is the same byte for byte, and if not, how far the joints are apart at most, in millimetres and degrees. The clips come out of write_clips.py, without the
armours' joints, and go through armour_joints.py, as the shipped ones did. Their footfalls are compared too.

Another machine has another last digit in a sine. Most clips are rounded and don't show it, but the hair of a bucking horse's tail falls elsewhere then: on a Mac and on an AMD of another
make 8 of 123 differ with nothing changed. So those that differ are made once more on the same machine, by the tools as they were in the commit `--before`: what counts is that both make the same. --both: all of them, not only those that differ. --of: which states of the tools, commits or "now", the files as they are."""
import argparse
import json
import os
import platform
import shutil
import struct
import subprocess
import sys
import tempfile
import time
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
ANIM = ROOT / "art" / "anim"
KIND = {5126: "<f4", 5122: "<i2", 5123: "<u2"}
WIDE = {"SCALAR": 1, "VEC3": 3, "VEC4": 4}
REST = {"translation": (0, 0, 0), "rotation": (0, 0, 0, 1)}


def load(path):
    """{clip: {(joint, path): (times, values)}} as they stand in the file, and the joints' rest."""
    b = Path(path).read_bytes()
    n = struct.unpack("<I", b[12:16])[0]
    d, b = json.loads(b[20:20 + n]), b[28 + n:]

    def numbers(i):
        a = d["accessors"][i]
        v, k = d["bufferViews"][a["bufferView"]], WIDE[a["type"]]
        return np.frombuffer(b, KIND[a["componentType"]], a["count"] * k, v.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(-1, k)
    return ({a["name"]: {(d["nodes"][c["target"]["node"]]["name"], c["target"]["path"]): tuple(numbers(a["samplers"][c["sampler"]][x]) for x in ("input", "output")) for c in a["channels"]} for a in d["animations"]},
            {n["name"]: n for n in d["nodes"] if "name" in n})


def same(x, y):
    return x is not None and y is not None and all(a.dtype == b.dtype and a.tobytes() == b.tobytes() for a, b in zip(x, y))


def far(k, x, y, node):
    """The largest difference of two tracks at any key of either; a track that is left out means the joint's rest."""
    rest = (np.zeros((1, 1)), np.array([node.get(k[1], REST[k[1]])], float))
    (t, a), (u, b) = ((z[0][:, 0].astype(float), z[1] / (32767. if z[1].dtype == np.int16 else 1.)) if z is not None else (rest[0][:, 0], rest[1]) for z in (x, y))
    s = np.union1d(t, u)
    a, b = (np.stack([np.interp(s, w, z[:, i]) for i in range(z.shape[1])], 1) for w, z in ((t, a), (u, b)))
    if k[1] == "translation":
        return 1000 * float(np.linalg.norm(a - b, axis=1).max())
    a, b = (z / np.linalg.norm(z, axis=1)[:, None] for z in (a, b))
    b = b * np.where((a * b).sum(1) < 0, -1, 1)[:, None]
    return float(np.degrees(4 * np.arcsin(np.clip(np.linalg.norm(a - b, axis=1).max() / 2, 0, 1))))


def compare(old, new, nodes):
    """[(clip, tracks, tracks that differ, mm, degrees, the joint furthest off)]"""
    out = []
    for name in sorted(set(old) & set(new)):
        x, y = old[name], new[name]
        odd = [k for k in sorted(set(x) | set(y)) if not same(x.get(k), y.get(k))]
        mm, deg, who = 0., 0., ""
        for k in odd:
            d = far(k, x.get(k), y.get(k), nodes[k[0]])
            assert np.isfinite(d), (name, k)
            if k[1] == "rotation":
                deg = max(deg, d)
            elif d >= mm:
                mm, who = d, k[0]
        out.append((name, len(y), len(odd), mm, deg, who))
    return out


def make(root, names, jobs, out):
    """(clips, footfalls) as the tools under `root` make them, in `jobs` parts side by side."""
    env = dict(os.environ, PYTHONDONTWRITEBYTECODE="1", OPENBLAS_NUM_THREADS="1", OMP_NUM_THREADS="1", KIT_WORKERS="1")
    out.mkdir()
    bare, anim = out / "bare.glb", root / "art" / "anim"
    bare.write_bytes((root / "models" / "warhorse.glb").read_bytes())
    subprocess.run([sys.executable, str(anim / "armour_joints.py"), "--off", str(bare)], check=True, env=env, stdout=subprocess.DEVNULL)
    parts = [p for p in (names[i::jobs] for i in range(jobs)) if p]

    def start(i, part):
        to = out / str(i)
        say = f"{sys.executable} {anim}/write_clips.py --model {bare} --out {to} --names {','.join(part)} && {sys.executable} {anim}/armour_joints.py {to}/warhorse-clips.glb"
        return subprocess.Popen(["bash", "-c", say], env=env, stdout=open(out / f"{i}.txt", "w"), stderr=subprocess.STDOUT)
    for i, p in enumerate([start(i, part) for i, part in enumerate(parts)]):
        if p.wait():
            sys.exit((out / f"{i}.txt").read_text()[-3000:])
    clips, steps = {}, {}
    for i in range(len(parts)):
        clips |= load(out / str(i) / "warhorse-clips.glb")[0]
        steps |= json.loads((out / str(i) / "footfalls.json").read_text())["clips"]
    assert set(clips) == set(names), "clips are missing: " + ", ".join(sorted(set(names) - set(clips)))
    return clips, steps


def report(rows, than):
    odd = sorted((r for r in rows if r[2]), key=lambda r: -r[3])
    print(f"{len(rows)} clips, {len(rows) - len(odd)} the same byte for byte as {than}, {len(odd)} differ")
    if odd:
        print(f"furthest apart: {max(r[3] for r in odd):.6f} mm, {max(r[4] for r in odd):.6f} degrees")
        for n, k, d, mm, deg, who in odd[:12]:
            print(f"  {n}: {d} of {k} tracks, {mm:.6f} mm ({who}), {deg:.6f} degrees")
    return [r[0] for r in odd]


def tree(commit, out):
    """The tools as they were in a commit, or in a folder that has them (where the history isn't)."""
    if (ROOT / commit / "art").is_dir():
        return ROOT / commit
    out.mkdir()
    git = ["git", "-C", str(ROOT)]
    has = subprocess.run([*git, "ls-tree", "--name-only", commit], check=True, stdout=subprocess.PIPE, text=True).stdout.split()
    files = subprocess.run([*git, "archive", commit, *(d for d in ("art", "blocks", "src", "mounts") if d in has), "models/warhorse.glb", "models/footfalls.json"], check=True, stdout=subprocess.PIPE).stdout
    subprocess.run(["tar", "-x", "-C", str(out)], input=files, check=True)
    return out


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--names", default="")
    ap.add_argument("--jobs", type=int, default=4)
    ap.add_argument("--out", default="")
    ap.add_argument("--old", default=str(ROOT / "models" / "warhorse-clips.glb"))
    ap.add_argument("--before", default="")
    ap.add_argument("--both", action="store_true")
    ap.add_argument("--of", default="now")
    ap.add_argument("--keep", action="store_true", help="leave what it made where it is")
    a = ap.parse_args()
    began = time.time()
    out = Path(tempfile.mkdtemp(prefix="prove-", dir=a.out or os.environ.get("KILN_OUT") or None))
    old, nodes = load(a.old)
    names = a.names.split(",") if a.names else sorted(old)
    if set(names) - set(old):
        sys.exit("no such clip ships: " + ", ".join(sorted(set(names) - set(old))))
    was = json.loads((ROOT / "models" / "footfalls.json").read_text())["clips"]
    print(f"{platform.node()} {platform.machine()}, python {platform.python_version()}, numpy {np.__version__}")
    bad, then = False, {}
    root = tree(a.before, out / "before") if a.before else None
    if root and a.both:
        then, _ = make(root, names, a.jobs, out / "then")
        report(compare(old, then, nodes), f"those that ship, made by {a.before}")
    for state in a.of.split(","):
        new, steps = make(ROOT if state == "now" else tree(state, out / f"tree-{state}"), names, a.jobs, out / state)
        print(f"-- {state}, {time.time() - began:.0f} s", flush=True)
        odd = report(compare(old, new, nodes), "those that ship")
        heard = [n for n in names if was[n] != steps[n]]
        print(f"footfalls: {len(names) - len(heard)} the same, {len(heard)} differ {heard[:5] or ''}")
        if root:
            missing = [n for n in (names if a.both else odd) if n not in then]
            if missing:
                then |= make(root, missing, a.jobs, out / f"then-{state}")[0]
            if a.both or odd:
                odd = report(compare({n: then[n] for n in (names if a.both else odd)}, new, nodes), f"those of {a.before} on this machine")
        bad = bad or bool(odd or heard)
    print(f"{time.time() - began:.0f} s")
    if not a.keep:
        shutil.rmtree(out)
    sys.exit(bad)


if __name__ == "__main__":
    main()
