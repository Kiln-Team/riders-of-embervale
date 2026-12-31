# SPDX-License-Identifier: MIT
"""What the moves of flight, cliff and strike sound like: when each foot lands and what else is heard, seconds from the start of the clip. The gaits and the clips of the kit bring their own."""
import numpy as np

from kit.space import at

FEET = dict(landing=dict(lh=[.80], rh=[.85], lf=[1.20], rf=[1.25]), crash=dict(lf=[.66, 1.50], rf=[.77, 1.66], lh=[.39, 1.44], rh=[.47, 1.58]), crash_down=dict(lf=[.64, 1.50], rf=[.74, 1.66], lh=[.10, 1.44], rh=[.14, 1.58]),
            perch_in=dict(lf=[.70], rf=[.98], lh=[1.02], rh=[1.11]), perch_over=dict(lf=[.80, 1.30], rf=[.96, 1.46], lh=[.42, .92], rh=[.51, 1.24]), talons=dict(lf=[.48, .86], rf=[.52, 1.02]))
ELSE = dict(takeoff=[("takeoff", .88), ("exhale", .95)], landing=[("landing", 1.20), ("exhale", 1.35)], crash=[("knees", .08), ("bodyfall", .11), ("grunt", .13), ("exhale", 1.18)], crash_down=[("knees", .08), ("bodyfall", .11), ("grunt", .13), ("exhale", 1.18)],
            perch_in=[("landing", .70), ("exhale", 1.25)], perch_spring=[("takeoff", .38)], perch_over=[("exhale", 1.35)], strike_hit=[("hit", .12)], talons=[("hit", .40)], beak=[("hit", .36)])
SOFT = dict(talons=(.86, 1.02), perch_over=(.42, .51), crash=(1.44, 1.50, 1.58, 1.66), crash_down=(1.44, 1.50, 1.58, 1.66))        # steps that only set a foot right


def over(rig, clip):
    if clip.name in FEET:
        clip.steps = []
        for k, times in FEET[clip.name].items():
            leg = rig.legs[k]
            for t in times:
                p = at(clip.frames[min(round(t * 60), len(clip.frames) - 1)][leg.parts[-1][0]], leg.T)
                clip.steps.append(dict(foot=k, at=t, strength=.4 if t in SOFT.get(clip.name, ()) else 1.0, pos=np.array(p)))
        clip.steps.sort(key=lambda s: s["at"])
    if clip.name in ELSE:
        clip.moments = [dict(kind=k, at=t, strength=1.0) for k, t in ELSE[clip.name]]
    return clip
