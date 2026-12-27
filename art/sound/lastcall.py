#!/usr/bin/env python3
"""The last call of a dragon somebody finishes: her own cry as she dies (audio/dragon/dies.wav, which stays as it is), made for that scene. Run when the scene's seconds change:

    python3 -I art/sound/lastcall.py

It writes audio/dragon/calls.wav. The cry begins 0.17 s after the blow and is loudest over a second later, just as both her wings come down (FinishSeen: 5.90 and 6.16 s of the scene). Here it falls away before they do, stays under both
of them, and comes back only as the end of a breath. And it is darker: what is shrill in it goes.
"""
import struct
import wave
from pathlib import Path

import numpy as np

AUDIO = Path(__file__).resolve().parent.parent.parent / "audio" / "dragon"
RATE = 48_000
PITCH = 0.92  # what the cue plays it at (cues.py, "finish-calls")
# seconds after it begins, as it is heard: decibels
GOES = [(0, 0), (0.60, 0), (1.08, -8), (1.24, -17), (1.85, -17), (2.35, -11), (3.10, -15), (4.10, -34), (4.35, -80)]
TOP = 650, 0.36  # hertz from which it is softer, and how much of what is far above that stays


def main():
    with wave.open(str(AUDIO / "dies.wav")) as f:
        assert (f.getframerate(), f.getnchannels(), f.getsampwidth()) == (RATE, 1, 2)
        x = np.frombuffer(f.readframes(f.getnframes()), "<i2") / 32768
    x = x[: int(GOES[-1][0] * PITCH * RATE)]
    hertz = np.fft.rfftfreq(len(x) * 2, 1 / RATE)
    x = np.fft.irfft(np.fft.rfft(x, len(x) * 2) * (TOP[1] + (1 - TOP[1]) / (1 + (hertz / TOP[0]) ** 2)))[: len(x)]
    heard = np.arange(len(x)) / RATE / PITCH
    # softly from one row to the next
    at, much = np.array(GOES, float).T
    i = np.clip(np.searchsorted(at, heard, "right") - 1, 0, len(at) - 2)
    u = np.clip((heard - at[i]) / (at[i + 1] - at[i]), 0, 1)
    x *= 10 ** ((much[i] + (much[i + 1] - much[i]) * u * u * (3 - 2 * u)) / 20)
    x[:96] *= np.linspace(0, 1, 96)
    x[-480:] *= np.linspace(1, 0, 480)
    x *= 0.85 / np.abs(x).max()
    data = (x * 32767).round().astype("<i2").tobytes()
    head = struct.pack("<4sI4s4sIHHIIHH4sI", b"RIFF", 36 + len(data), b"WAVE", b"fmt ", 16, 1, 1, RATE, RATE * 2, 2, 16, b"data", len(data))
    (AUDIO / "calls.wav").write_bytes(head + data)
    print(f"calls.wav: {len(x) / RATE:.2f} s, heard for {len(x) / RATE / PITCH:.2f} s")


if __name__ == "__main__":
    main()
