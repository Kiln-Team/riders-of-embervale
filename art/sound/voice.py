#!/usr/bin/env python3
"""Cuts the horse's own voice out of three recordings and writes every file of audio/.

    python3 -I art/sound/voice.py RECORDINGS

RECORDINGS is a folder with the files of sources.json (their pages are named there; each is checked by its hash). Needs numpy and
ffmpeg. A take is the recording itself: cut, a high-pass under the voice, a fade at each end, one gain. No noise gate, no filter above.
Everything else the horse sounds like is the game's own and is named in game.json, not shipped (cues.py).
"""
import hashlib
import io
import json
import subprocess
import sys
import wave
import zipfile
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
RATE = 48_000
LEVEL, PEAK = -20.0, -1.5   # dBFS: active RMS, the level of the game's animal voices, and the loudest sample allowed

# take: (recording, file inside it, from s, to s, fade in s, fade out s)
MARE = "SoundsDatabase/99004-Horse-{}.wav"                   # one horse: its calls and their low ends
OTHER = "SoundsDatabase/99021-Horse-{}.wav"
WILD = "SoundsDatabase/{}-PrzewalskiHorse-AgonisticInteractions-Negative-{}.wav"
TAKES = {
    "whinny.1": ("ungulates", MARE.format("GroupReunion-Positive-3031"), 0.00, 2.30, 0.05, 0.30),
    "whinny.2": ("ungulates", MARE.format("GroupReunion-Positive-2992"), 0.38, 2.19, 0.10, 0.25),
    "whinny.3": ("ungulates", MARE.format("GroupSeparation-Negative-3104"), 0.20, 2.76, 0.12, 0.25),
    "whinny.4": ("ungulates", MARE.format("GroupReunion-Positive-3133"), 0.15, 2.96, 0.12, 0.25),
    "whinny.5": ("ungulates", MARE.format("IndividualReunion-Positive-3181"), 2.45, 5.00, 0.15, 0.25),
    "whinny.6": ("ungulates", MARE.format("GroupSeparation-Negative-3165"), 0.83, 3.56, 0.05, 0.25),
    "nicker.1": ("ungulates", OTHER.format("GroupSeparation-Negative-3047"), 0.80, 2.40, 0.12, 0.30),
    "nicker.2": ("ungulates", OTHER.format("GroupReunion-Positive-3001"), 0.85, 2.20, 0.12, 0.30),
    "nicker.3": ("ungulates", OTHER.format("GroupReunion-Positive-3093"), 1.40, 2.62, 0.12, 0.30),
    "nicker.4": ("ungulates", MARE.format("GroupSeparation-Negative-3104"), 1.60, 2.76, 0.12, 0.30),
    "nicker.5": ("ungulates", MARE.format("GroupSeparation-Negative-3176"), 2.60, 3.98, 0.12, 0.35),
    "squeal.1": ("ungulates", WILD.format("99061", "2087"), 0.78, 1.37, 0.06, 0.12),
    "squeal.2": ("ungulates", WILD.format("99041", "2330"), 0.12, 1.30, 0.06, 0.25),
    "squeal.3": ("ungulates", WILD.format("99041", "1947"), 0.15, 1.20, 0.06, 0.25),
    "squeal.4": ("ungulates", WILD.format("99028", "1557"), 0.05, 1.05, 0.05, 0.30),
    "shriek.1": ("ungulates", WILD.format("99065", "1897"), 0.02, 0.92, 0.05, 0.22),
    "pain.1": ("ungulates", WILD.format("99061", "1044"), 0.02, 0.80, 0.03, 0.20),
    "pain.2": ("ungulates", WILD.format("99041", "2645"), 0.03, 0.80, 0.03, 0.25),
    "pain.3": ("ungulates", WILD.format("99041", "2046"), 0.14, 0.92, 0.04, 0.25),
    "blow.1": ("santorini", None, 3.08, 3.76, 0.05, 0.16),
    "blow.2": ("santorini", None, 15.42, 16.02, 0.02, 0.18),
    "blow.3": ("santorini", None, 89.86, 90.40, 0.02, 0.18),
    "blow.4": ("essen", None, 59.10, 59.98, 0.03, 0.25),
    "blow.5": ("essen", None, 60.38, 61.18, 0.05, 0.25),
    "huff.1": ("santorini", None, 72.79, 73.12, 0.01, 0.14),
    "huff.2": ("santorini", None, 3.16, 3.70, 0.04, 0.20),
}


def samples(data):
    """A WAV file's bytes as mono at 48 kHz."""
    with wave.open(io.BytesIO(data)) as w:
        if w.getsampwidth() != 2:
            raise SystemExit("a 16-bit WAV is expected")
        x = np.frombuffer(w.readframes(w.getnframes()), "<i2").reshape(-1, w.getnchannels()).mean(axis=1) / 32768
        rate = w.getframerate()
    if rate == RATE:
        return x
    n = int(round(len(x) * RATE / rate))
    have, want = np.fft.rfft(x), np.zeros(n // 2 + 1, complex)
    k = min(len(have), len(want))
    want[:k] = have[:k]
    return np.fft.irfft(want, n) * n / len(x)


def recording(folder, sources, key, inside, cache):
    if (key, inside) in cache:
        return cache[key, inside]
    path = folder / sources[key]["file"]
    if key not in cache:
        if not path.is_file():
            raise SystemExit(f"{path} is missing: get it from {sources[key]['page']}")
        cache[key] = path.read_bytes()
        if hashlib.sha256(cache[key]).hexdigest() != sources[key]["sha256"]:
            raise SystemExit(f"{path} is not the file sources.json names")
    if inside:
        data = zipfile.ZipFile(io.BytesIO(cache[key])).read(inside)
    else:
        raw = subprocess.run(["ffmpeg", "-v", "error", "-nostdin", "-i", str(path), "-ar", str(RATE), "-f", "s16le", "-"], check=True, capture_output=True).stdout
        channels = int(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "stream=channels", "-of", "csv=p=0", str(path)],
                                      check=True, capture_output=True, text=True).stdout.split()[0].strip(","))
        cache[key, inside] = np.frombuffer(raw, "<i2").reshape(-1, channels).mean(axis=1) / 32768
        return cache[key, inside]
    cache[key, inside] = samples(data)
    return cache[key, inside]


def high_pass(x, low=60.0, full=90.0):
    """Silent below `low` Hz, untouched above `full`: wind and rumble lie under a horse's voice."""
    pad = RATE // 4
    y = np.fft.rfft(np.concatenate([np.zeros(pad), x, np.zeros(pad)]))
    f = np.fft.rfftfreq(len(x) + 2 * pad, 1 / RATE)
    y *= 0.5 - 0.5 * np.cos(np.pi * np.clip((f - low) / (full - low), 0, 1))
    return np.fft.irfft(y, len(x) + 2 * pad)[pad:pad + len(x)]


def active(x):
    """RMS in dBFS over the 50 ms blocks above -50 dBFS, as Kiln's cook reports it."""
    blocks = [np.mean(x[i:i + 2400] ** 2) for i in range(0, len(x) - 200, 2400)]
    return 10 * np.log10(np.mean([b for b in blocks if b > 1e-5]))


def take(x, start, end, fade_in, fade_out):
    y = high_pass(x[int(start * RATE):int(end * RATE)])
    a, b = int(fade_in * RATE), int(fade_out * RATE)
    y[:a] *= np.sin(np.linspace(0, np.pi / 2, a)) ** 2
    y[-b:] *= np.cos(np.linspace(0, np.pi / 2, b)) ** 2
    gain = min(LEVEL - active(y), PEAK - 20 * np.log10(np.abs(y).max()))
    return y * 10 ** (gain / 20)


def main():
    if len(sys.argv) != 2:
        raise SystemExit(__doc__)
    folder, cache = Path(sys.argv[1]), {}
    sources = json.loads((HERE / "sources.json").read_text(encoding="utf-8"))
    out = ROOT / "audio"
    out.mkdir(exist_ok=True)
    for name, (key, inside, *cut) in TAKES.items():
        y = take(recording(folder, sources, key, inside, cache), *cut)
        with wave.open(str(out / f"{name}.wav"), "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(RATE)
            w.writeframes(np.round(y * 32767).astype("<i2").tobytes())
        print(f"{name:10s} {len(y) / RATE:.2f} s, {active(y):.1f} dBFS, peak {20 * np.log10(np.abs(y).max()):.1f}")
    for old in out.glob("*.wav"):
        if old.name[:-4] not in TAKES and not old.name.startswith("bell."):      # those are bell.py's
            old.unlink()


if __name__ == "__main__":
    main()
