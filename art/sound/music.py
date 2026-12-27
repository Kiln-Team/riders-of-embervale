#!/usr/bin/env python3
"""Brings the pieces of the music into audio/music/, as src/Music/score.json names them, and checks that each is exactly as long as it says there:

    python3 -I art/sound/music.py <folder with the pieces>        (needs ffprobe)
    python3 -I art/sound/cues.py                                  (then their cook steps)

A piece is <name>.ogg or <name>.flac, one with layers <name>-beat, <name>-metal and <name>-grand; .ogg goes before .flac. 48 kHz, stereo. All layers of a piece have the same length to the sample, and a loop has
its bars and the seam that goes out under its own beginning. The one file of a piece with layers stays out; --full takes those along too, to compare the two in the game (/horse music ground1 full).
What lies in audio/music/ already and isn't named any more is taken out.
"""
import json
import re
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent.parent
SCORE = ROOT / "src" / "Music" / "score.json"
OUT = ROOT / "audio" / "music"
RATE = 48_000
ENDS = (".ogg", ".flac")
# For the list in docs/SOUNDS.md.
WHEN = {
    "lure": "the dragon circles, falls on the bait and eats", "ground1": "the fight on the ground, until she has been up once", "air": "she fights from the air", "ground2": "on the ground after that",
    "rage": "she charges herself up on the ground, 26 to 12 s before her blow", "dive": "she springs off for her dive, and it ends on her blow", "finale": "the last act, from her blow on", "held": "she is beaten: finish her or climb on", "win": "somebody finishes her",
    "winshort": "she dies without that scene", "lost": "she flies away", "ride": "the ride on a wild dragon", "tamed": "she is theirs", "sky_call": "a pegasus begins to trust them", "sky_ride": "it is in the sky with them",
    "sky_won": "it is theirs", "sky_lost": "it has thrown them off",
}


def score():
    """The table, without its comments."""
    text = SCORE.read_text(encoding="utf-8")
    return json.loads(re.sub(r'("(?:[^"\\]|\\.)*")|//[^\n]*', lambda m: m[1] or "", text))


def files(full=False):
    """Every file of the music: its name without the ending, and its piece."""
    out = {}
    for name, piece in score()["pieces"].items():
        layers = piece.get("layers", [])
        out |= {f"{name}-{layer}": piece for layer in layers}
        if full or not layers:
            out[name] = piece
    return out


def there():
    """What is in audio/music/: name and file. Nothing at all is right too: then the game's own music plays on."""
    found = {}
    for f in sorted(OUT.iterdir()) if OUT.exists() else []:
        if f.suffix not in ENDS or f.stem in found:
            raise SystemExit(f"{f}: neither .ogg nor .flac, or there twice")
        found[f.stem] = f
    if not found:
        return found
    missing, unknown = sorted(set(files()) - set(found)), sorted(set(found) - set(files(full=True)))
    if missing or unknown:
        raise SystemExit(f"audio/music/ isn't what score.json names; missing: {missing}, not named: {unknown}. Run art/sound/music.py")
    return found


def samples(f):
    """So many samples each ear has. Read to the end: what the head of a file says may be wrong."""
    said = subprocess.run(["ffprobe", "-v", "error", "-select_streams", "a:0", "-count_packets", "-show_entries", "stream=sample_rate,channels,duration_ts", "-of", "json", str(f)], check=True, capture_output=True, text=True)
    stream = json.loads(said.stdout)["streams"][0]
    if (int(stream["sample_rate"]), stream["channels"]) != (RATE, 2):
        raise SystemExit(f"{f}: {stream['sample_rate']} Hz with {stream['channels']} channels; it has to be {RATE} Hz in stereo")
    return int(stream["duration_ts"])


def main():
    full = "--full" in sys.argv
    where = [a for a in sys.argv[1:] if a != "--full"]
    if len(where) != 1:
        raise SystemExit(__doc__)
    folder, seam, found, wrong = Path(where[0]), score()["times"]["seam"], {}, []
    for name, piece in files(full).items():
        file = next((f for f in (folder / (name + end) for end in ENDS) if f.exists()), None)
        if file is None:
            wrong.append(f"{name}: there is no such file")
            continue
        found[name] = file
        has, bars = samples(file), round(piece["bar"] * piece["bars"] * RATE)
        if piece.get("loops"):
            if has != bars + round(seam * RATE):
                wrong.append(f"{file.name}: {has} samples; its bars and the seam are {bars + round(seam * RATE)}")
        elif name in ("rage", "dive") and has != bars:
            wrong.append(f"{file.name}: {has} samples; it ends on her {'blow' if name == 'dive' else 'launch'} after {bars}")
        elif abs(has - bars) > 2 * piece["bar"] * RATE:
            wrong.append(f"{file.name}: {has / RATE:.2f} s; the table says {bars / RATE:g}")
    if wrong:
        raise SystemExit("\n".join(["Nothing was brought in:", *wrong]))
    OUT.mkdir(parents=True, exist_ok=True)
    for f in OUT.iterdir():
        f.unlink()
    for file in found.values():
        shutil.copyfile(file, OUT / file.name)
    print(f"{len(found)} files, {sum(f.stat().st_size for f in OUT.iterdir()) / 1e6:.1f} MB, in {OUT}")


if __name__ == "__main__":
    main()
