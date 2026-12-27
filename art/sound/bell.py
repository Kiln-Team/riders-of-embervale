#!/usr/bin/env python3
"""Strikes the cracked bell of the tier 2 armour and writes audio/bell.1.wav to bell.4.wav. Arithmetic only: no recording, nothing of the game's.

    python3 -I art/sound/bell.py [FOLDER]

A cast copper bell as big as a bucket, split up one side and held together with staples: it clanks. Its low tone is there twice, a little apart,
because the crack makes the two halves swing differently (that is the hoarseness); the lips of the crack beat on each other for the first
tenth of a second; and nothing rings on: after 0.7 s it is dead. Same input, same sound.
"""
import math
import random
import struct
import sys
import wave
from pathlib import Path

RATE = 48_000
SECONDS = 0.85
LEVEL, PEAK = -20.0, -1.5       # dBFS: active RMS and the loudest sample allowed, as in voice.py

# Each tone: times the low one, how loud, and the seconds in which it falls to a third.
TONES = ((0.52, 0.30, 0.050), (1.000, 1.00, 0.115), (1.083, 0.85, 0.100), (1.49, 0.60, 0.080), (1.94, 0.70, 0.070), (2.07, 0.60, 0.062),
         (2.71, 0.75, 0.052), (3.42, 0.65, 0.042), (3.55, 0.50, 0.038), (4.55, 0.60, 0.032), (6.10, 0.45, 0.024), (8.30, 0.35, 0.016))
# Each take: the low tone in Hz, how loud the crack rattles, and the start of the dice (the clapper never hits the same spot).
TAKES = {
    "bell.1": (348, 0.55, 11),
    "bell.2": (341, 0.80, 23),
    "bell.3": (355, 0.40, 37),
    "bell.4": (345, 0.65, 58),
}


def strike(low, crack, seed):
    dice = random.Random(seed)
    tones = [(2 * math.pi * low * times * (1 + dice.uniform(-0.006, 0.006)), loud * dice.uniform(0.7, 1.3), fall, dice.uniform(0, 0.6))
             for times, loud, fall in TONES]
    out, before, rough, dull = [], 0.0, 0.0, 0.0
    for i in range(int(SECONDS * RATE)):
        t = i / RATE
        tone = sum(loud * math.exp(-t / fall) * math.sin(turn * t + at) for turn, loud, fall, at in tones)
        noise = dice.uniform(-1, 1)
        rough += 0.30 * (noise - rough)                 # much duller than plain noise ...
        dull += 0.30 * (rough - dull)
        hiss, before = dull - before, before + 0.08 * (dull - before)       # ... and nothing deep in it
        # The two lips meet once in every swing of the low tone, as long as it swings wide enough.
        lips = max(0.0, math.sin(tones[1][0] * t + tones[1][3]) - 0.35) * math.exp(-t / 0.060)
        clapper = math.exp(-t / 0.0040)
        y = tone + 20 * crack * hiss * lips + 8 * hiss * clapper
        out.append(math.tanh(1.1 * y + 0.35) - math.tanh(0.35))      # it can't swing freely to one side: hoarse
    # No thump under the bell, no click at its ends.
    slow, end = 0.0, len(out)
    for i, y in enumerate(out):
        slow += (y - slow) * 2 * math.pi * 90 / RATE
        out[i] = (y - slow) * min(1, i / (0.0008 * RATE)) * min(1, (end - 1 - i) / (0.15 * RATE))
    return out


def active(y):
    """The level of what can be heard, in dBFS: the pieces of 50 ms above -50 dBFS, as SoundAssetTests and soundcook count it."""
    size = RATE // 20
    power = [sum(v * v for v in y[i:i + size]) / size for i in range(0, len(y), size)]
    loud = [p for p in power if p > 1e-5]
    return 10 * math.log10(sum(loud) / len(loud))


def main():
    folder = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parents[2] / "audio"
    for name, of in TAKES.items():
        y = strike(*of)
        for _ in range(4):                                  # the louder it is, the more of its end counts
            gain = min(10 ** ((LEVEL - active(y)) / 20), 10 ** (PEAK / 20) / max(map(abs, y)))
            y = [v * gain for v in y]
        with wave.open(str(folder / f"{name}.wav"), "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(RATE)
            w.writeframes(struct.pack(f"<{len(y)}h", *(round(v * 32767) for v in y)))
        print(f"{name}: {len(y) / RATE:.2f} s, {active(y):.1f} dBFS, peak {20 * math.log10(max(map(abs, y))):.1f}")


if __name__ == "__main__":
    main()
