#!/usr/bin/env python3
"""Films the horse with its effects, outside the game: the real cooked Kiln particles, on the anim lane's clips, over a stand-in meadow.

    KILN_SRC=<Kiln sources> KILN_OUT=<folder with libvfxgpu.so> VFX_STAGE=<Kiln's vfx-preview folder> \\
      python3 art/vfx/preview/film.py --cooked DIR --clips warhorse-clips.glb --model warhorse.glb --out DIR \\
      gallop:side:day gallop:hoof:night ...        [--size 960x540] [--sheet] [--video]

The light, the meadow and the colours are ours. What the game's own light and air make of the effects isn't known from this."""
import argparse
import os
import subprocess
import sys
import time
from pathlib import Path

sys.path.insert(0, os.environ["VFX_STAGE"])
sys.path.insert(1, str(Path(__file__).resolve().parent))

import numpy as np  # noqa: E402
from PIL import Image  # noqa: E402

import horse as hr  # noqa: E402
import scenes  # noqa: E402
import sim  # noqa: E402
from preview import label  # noqa: E402
from show import look_at  # noqa: E402
from stage import Stage  # noqa: E402


def travel(speed, t):
    """Metres gone at time t."""
    if isinstance(speed, (int, float)):
        return speed * t
    xs = np.linspace(0, max(t, 0), 200)
    return float(np.trapezoid(np.interp(xs, [s[0] for s in speed], [s[1] for s in speed]), xs)) if t > 0 else speed[0][1] * t


class Scene:
    def __init__(self, name, clips):
        s = {**scenes.GAITS, **scenes.ONCE, **getattr(scenes, "CODE", {})}[name]
        self.s, self.clips = s, clips
        self.loops = name in scenes.GAITS or s.get("loops")
        self.length = clips.seconds(s["clip"])
        self.events = []
        if not s.get("quiet"):
            for k in range(int(s["seconds"] / self.length) + 1 if self.loops else 1):
                self.events += [(k * self.length + t, *rest) for t, *rest in scenes.clip_events(s["clip"])]
        for t, effect, *more in s.get("plays", []):
            self.events.append((t, effect, more[0] if more else None, more[1] if len(more) > 1 else False))
        self.follows = any(isinstance(e[2], tuple) and e[3] for e in self.events)
        self.events.sort(key=lambda e: e[0])

    def where(self, t):
        m = np.eye(4)
        m[2, 3] = travel(self.s["speed"], t) - self.s.get("start", 0)
        return m

    def time(self, t):
        if "hold" in self.s:
            return self.s["hold"]
        return t % self.length if self.loops else min(max(t, 0), self.length)

    def world(self, t):
        return self.clips.pose(self.s["clip"], self.time(t))

    def place(self, t, slot):
        w = self.where(t)
        if isinstance(slot, tuple):     # a place: fixed, or beside the horse when attached
            return tuple(w[:3, 3] * self.follows + slot[:3]), slot[3] if len(slot) > 3 else (0, 0, 0, 1)
        if slot is None:
            return tuple(w[:3, 3]), (0, 0, 0, 1)
        return self.clips.slot(self.s["clip"], self.time(t), slot, w)


def film(bank, stage, drawn, scene, name, view, sky, o):
    began = time.time()
    s, v = scene.s, scenes.VIEWS[view]
    stage.set(sky, [0, 0, 0], [(*s["person"], 0)] if "person" in s else [])
    first = s.get("first", 0)
    stills = [first + (s["seconds"] - first) * (k + 0.5) / 6 for k in range(6)] if "stills" not in s else s["stills"]
    if o.stills:
        stills = [float(x) for x in o.stills.split(",")]
    out, reel = Path(o.out) / f"{name}-{view}" , None
    out = out.with_name(out.name + ("-night" if sky == "night" else ""))
    if o.video:
        reel = subprocess.Popen(["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", o.size, "-r", "30", "-i", "-", "-c:v", "libx264",
                                 "-preset", "veryfast", "-crf", "20", "-pix_fmt", "yuv420p", "-movflags", "+faststart", f"{out}.mp4"], stdin=subprocess.PIPE)
    events, live, cells, peak, busiest = list(scene.events), [], [], 0, {}
    end = s["seconds"] if o.video else max(stills) + 0.02
    for frame in range(int(end * 30) + 1):
        t = frame / 30
        at = scene.where(t)[:3, 3]
        if v.get("still"):      # the camera stands where the scene began
            at = scene.where(0)[:3, 3] * v.get("at", 1)
        eye = tuple(at * (0, 1, 1) + v["eye"])
        q = look_at(eye, at * (0, 1, 1) + v["target"])
        records, lights = [], []
        for now in (t - 1 / 60, t):
            while events and events[0][0] <= now + 1e-9:
                when, effect, slot, attach = events.pop(0)
                if effect not in bank.effects or (o.only and o.only not in effect):
                    continue
                pos, rot = scene.place(when, slot)
                live.append((bank.play(effect, pos, rot, seed=7 + len(live) + frame * 13), slot, attach))
            records, lights = [], []
            for item in list(live):
                w, slot, attach = item
                if attach and not w.stopped:
                    w.move(*scene.place(now, slot))
                r, l = w.tick(eye, q)
                records.append(r)
                lights += l
                busiest[w.name] = max(busiest.get(w.name, 0), w.peak)
                if w.age > 0.5 and not w.alive:
                    w.close()
                    live.remove(item)
        records = np.concatenate(records) if records else np.zeros((0, sim.RECORD), np.uint8)
        peak = max(peak, len(records))
        wanted = any(round(x * 30) == frame for x in stills)
        if (reel and t >= first) or wanted:
            drawn.put(scene.world(t), scene.where(t))
            drawn.shown = s.get("shown", (0, 99))[0] <= t < s.get("shown", (0, 99))[1]
            picture = stage.frame(t, (eye, q, v["fov"]), records, lights, (20, 0, 0, 0, 0), [])
            if reel and t >= first:
                reel.stdin.write(picture.tobytes())
            if wanted:
                cells.append(label(Image.fromarray(picture), f"{name} {t:.2f} s"))
    if reel:
        reel.stdin.close()
        reel.wait()
    if o.sheet and cells:
        w, h = cells[0].size
        columns = min(3, len(cells))
        sheet = Image.new("RGB", (w * columns, h * -(-len(cells) // columns)))
        for i, c in enumerate(cells):
            sheet.paste(c, (i % columns * w, i // columns * h))
        sheet.save(f"{out}.png")
    for w, _, _ in live:
        w.close()
    print(f"{out.name}: {time.time() - began:.1f} s, most sprites at once {peak}, per effect {busiest}", flush=True)


def main():
    a = argparse.ArgumentParser()
    a.add_argument("films", nargs="+")
    for n in ("cooked", "clips", "model", "out"):
        a.add_argument("--" + n, required=True)
    a.add_argument("--size", default="960x540")
    a.add_argument("--stills", default="")
    a.add_argument("--only", default="")
    a.add_argument("--sheet", action="store_true")
    a.add_argument("--video", action="store_true")
    o = a.parse_args()
    Path(o.out).mkdir(parents=True, exist_ok=True)
    clips = hr.Clips(o.clips)
    films = [(f.split(":") + ["day"])[:3] for f in o.films]
    made = {n: Scene(n, clips) for n, _, _ in films}
    bank = sim.Bank(o.cooked)
    names = {e[1] for m in made.values() for e in m.events if e[1] in bank.effects}
    bank.start(sorted(names) or sorted(bank.effects)[:1])
    stage = Stage(*map(int, o.size.split("x")), "day", [0, 0, 0])
    stage.textures(bank)
    drawn = hr.Drawn(stage, hr.Mesh(o.model, clips))
    for n, view, sky in films:
        film(bank, stage, drawn, made[n], n, view, sky, o)
    sys.stdout.flush()
    os._exit(0)     # without the driver's own goodbye: it can trip over its compile threads (seen once, driver 620.85)


if __name__ == "__main__":
    main()
