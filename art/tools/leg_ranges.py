#!/usr/bin/env python3
# SPDX-License-Identifier: MIT
"""Measure each mount's leg hinge ranges (degrees relative to skeleton rest), reach limits,
and standing foot heights from all active clips (every state where the foot solver runs,
i.e. not in feet.off, across both tame and bare graphs), plus a small safety margin, and
write them into native/leg_ranges.json and optionally blocks/*.animations.json.

Axis convention (matches native/leg_solver_api.h and native/leg_walk.h):
  - Rig space: +X right, +Y up, +Z forward (glTF positions mirrored in X).
  - One fixed unit hinge axis per joint in rest rig space (`axis`):
      * Sagittal legs (horse, pegasus, leopard, fox): [-1, 0, 0] (+deg rotates child forward).
      * Sprawling ball-hip legs (croc, turtle, scorpion): normalize(cross(seg0, seg1)) at rest.
  - Carried with the parent joint above it on every frame:
      axis_now = cur_parent_body_rot * conj(rest_parent_body_rot) * axis_rest.
  - Signed planar bend (degrees):
      atan2(axis_now . (in x out), in . out) after projecting `in` and `out` perpendicular to axis_now.
  - Output ranges are written as degrees RELATIVE TO SKELETON REST (`range_rel_deg = [lo - rest, hi - rest]`),
    so Kiln reconstructs the exact absolute limits at load by adding each joint's rest bend.

Usage:
  python3 art/tools/leg_ranges.py                  # generate native/leg_ranges.json
  python3 art/tools/leg_ranges.py --check          # verify native/leg_ranges.json matches clips
  python3 art/tools/leg_ranges.py --apply-blocks   # also stamp into blocks/*.animations.json feet (Kiln 33.43+)
"""
import argparse
import json
import math
import struct
import subprocess
import sys
from pathlib import Path
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
OUT_JSON = ROOT / "native" / "leg_ranges.json"

CODES = {5121: np.dtype("|u1"), 5122: np.dtype("<i2"), 5123: np.dtype("<u2"), 5125: np.dtype("<u4"), 5126: np.dtype("<f4")}
WIDE = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}

# Baseline locomotion/idle clip names used to measure standing end-joint floor Y so level
# ground stays untouched across idle and all gaits without letting crouch/jump-gather clips
# drag the standing floor below normal gait stance.
FLOOR_CLIPS = {
    "idle", "walk", "trot", "canter", "gallop", "run", "sprint",
    "walk_loop", "trot_loop", "canter_loop", "gallop_loop",
}

# Mount definitions:
#   (mount_key, skeleton_name, block_files_and_graphs, sprawling, mount_tuning, pair_profiles)
# Every chain uses the exact cooked feet.legs from blocks/*.animations.json so Kiln's
# LegPlans.Prepare and native leg_frame.h layout check match the cooked ikChains 1:1.
# Hinge ranges and reach limits are measured across every active clip of every listed graph
# (+ ~1% margin on reach and >=4 deg / 1% margin on hinges).
MOUNT_SPECS = [
    ("horse", "warhorse",
     [("blocks/animations.json", "warhorse-moves"), ("blocks/bare.animations.json", "warhorse-bare")],
     False,
     {
         "lift_threshold_m": 0.102,
         "land_threshold_m": 0.092,
         "max_ground_delta_m": 2.4,
         "ray_start_above_m": 2.4,
         "ray_max_down_m": 5.0,
     },
     [
         {"fold_weights": [1.0, -1.45], "stance_distal_fold_scale": 0.45},
         {"fold_weights": [-1.0, 1.20], "stance_distal_fold_scale": 0.92},
     ]),
    ("pegasus", "pegasus",
     [("blocks/pegasus.animations.json", "pegasus-moves"), ("blocks/pegasus-bare.animations.json", "pegasus-bare")],
     False,
     {
         "lift_threshold_m": 0.102,
         "land_threshold_m": 0.092,
         "max_ground_delta_m": 2.4,
         "ray_start_above_m": 2.4,
         "ray_max_down_m": 5.0,
     },
     [
         {"fold_weights": [1.0, -1.45], "stance_distal_fold_scale": 0.45},
         {"fold_weights": [-1.0, 1.20], "stance_distal_fold_scale": 0.92},
     ]),
    ("leopard", "leopard",
     [("blocks/leopard.animations.json", "leopard-moves")],
     False,
     {
         "swing_clearance_m": 0.05,
         "max_extra_lift_m": 0.19,
         # Leopard idle dips f_toe_L to 0.0826 and r_toe_R to 0.0785 while locomotion stance is 0.100:
         # offset lift/land above the idle floor so idle stays untouched on level ground and gait
         # swing still triggers ~2.4 cm above locomotion stance (0.100 m).
         "lift_threshold_m": 0.048,
         "land_threshold_m": 0.036,
         "lock_phase": 0.64,
         "max_fold_deg_per_s": 320.0,
         "max_aim_deg_per_s": 200.0,
         "max_foot_deg_per_s": 115.0,
         "max_target_up_m": 0.38,
         "max_target_down_m": 0.34,
         "stance_xz_lock": 0.55,
         "max_stance_pull_m": 0.16,
         "foot_smooth_rate": 25.0,
         "swing_arc_smooth": 0.8,
         "crest_lift_taper": 0.48,
         "stance_release_phase": 0.28,
         "max_fold_delta_deg": 45.0,
         "clip_fold_speed_share": 0.16,
         "min_fold_deg_per_s": 140.0,
         "max_ground_delta_m": 2.2,
         "ray_start_above_m": 2.2,
         "ray_max_down_m": 4.6,
     },
     [
         {"fold_weights": [1.0, -0.35], "stance_distal_fold_scale": 0.25,
          "max_hip_swing_deg": 34.0, "max_foot_pitch_deg": 20.0, "max_foot_roll_deg": 12.0,
          "tuning": {"lift_threshold_m": 0.044, "land_threshold_m": 0.032,
                     "max_target_down_m": 0.34, "max_fold_deg_per_s": 320.0,
                     "min_fold_deg_per_s": 140.0, "clip_fold_speed_share": 0.16}},
         {"fold_weights": [-1.0, 1.00], "stance_distal_fold_scale": 0.85,
          "max_hip_swing_deg": 36.0, "max_foot_pitch_deg": 20.0, "max_foot_roll_deg": 12.0,
          "tuning": {"max_target_down_m": 0.34, "max_fold_deg_per_s": 320.0,
                     "min_fold_deg_per_s": 140.0, "clip_fold_speed_share": 0.15}},
     ]),
    ("fox", "fox",
     [("blocks/fox.animations.json", "fox-moves")],
     False,
     {
         "swing_clearance_m": 0.045,
         "max_extra_lift_m": 0.18,
         "lift_threshold_m": 0.024,
         "land_threshold_m": 0.014,
         "lock_phase": 0.64,
         "max_fold_deg_per_s": 220.0,
         "max_aim_deg_per_s": 200.0,
         "max_foot_deg_per_s": 115.0,
         "max_target_up_m": 0.68,
         "max_target_down_m": 0.25,
         "stance_xz_lock": 0.55,
         "max_stance_pull_m": 0.15,
         "foot_smooth_rate": 30.0,
         "swing_arc_smooth": 0.8,
         "crest_lift_taper": 0.48,
         "stance_release_phase": 0.28,
         "max_fold_delta_deg": 85.0,
         "clip_fold_speed_share": 0.16,
         "min_fold_deg_per_s": 55.0,
         "max_ground_delta_m": 2.0,
         "ray_start_above_m": 2.0,
         "ray_max_down_m": 4.2,
     },
     [
         {"fold_weights": [1.0, -0.45], "stance_distal_fold_scale": 0.25,
          "max_hip_swing_deg": 34.0, "max_foot_pitch_deg": 20.0, "max_foot_roll_deg": 12.0,
          "tuning": {"max_target_down_m": 0.24, "max_fold_deg_per_s": 420.0,
                     "min_fold_deg_per_s": 300.0, "clip_fold_speed_share": 0.16}},
         {"fold_weights": [-1.0, 0.90], "stance_distal_fold_scale": 0.85,
          "max_hip_swing_deg": 36.0, "max_foot_pitch_deg": 20.0, "max_foot_roll_deg": 12.0,
          "tuning": {"max_target_down_m": 0.27, "max_fold_deg_per_s": 320.0,
                     "min_fold_deg_per_s": 160.0, "clip_fold_speed_share": 0.15}},
     ]),
    ("croc", "croc",
     [("blocks/croc.animations.json", "croc-moves")],
     True,
     {
         "swing_clearance_m": 0.04,
         "max_extra_lift_m": 0.11,
         "plan_ahead_s": 0.37,
         "lift_threshold_m": 0.02,
         "land_threshold_m": 0.012,
         "target_smooth_rate": 10.0,
         "lock_phase": 0.52,
         "max_fold_deg_per_s": 210.0,
         "max_aim_deg_per_s": 170.0,
         "max_foot_deg_per_s": 30.0,
         "max_target_up_m": 0.25,
         "max_target_down_m": 0.34,
         "ray_start_above_m": 1.8,
         "ray_max_down_m": 3.8,
         "stance_xz_lock": 0.5,
         "max_stance_pull_m": 0.14,
         "max_ground_delta_m": 2.0,
         "foot_smooth_rate": 20.0,
         "stance_ground_rate": 6.0,
         "swing_arc_smooth": 0.74,
         "crest_lift_taper": 0.55,
         "stance_release_phase": 0.28,
         "foot_align_phase": 0.42,
         "foot_slope_weight": 0.55,
         "clip_fold_speed_share": 0.15,
         "min_fold_deg_per_s": 48.0,
         "max_fold_delta_deg": 60.0,
     },
     [
         {"ankle_index": 2, "fold_weights": [1.0, -0.15], "stance_distal_fold_scale": 0.90,
          "max_hip_swing_deg": 32.0, "max_foot_pitch_deg": 18.0, "max_foot_roll_deg": 13.0,
          "tuning": {"plan_ahead_s": 0.36, "max_target_up_m": 0.25, "max_target_down_m": 0.34,
                     "max_fold_deg_per_s": 215.0, "max_aim_deg_per_s": 168.0, "max_foot_deg_per_s": 34.0}},
         {"ankle_index": 2, "fold_weights": [1.0, -0.20], "stance_distal_fold_scale": 0.90,
          "max_hip_swing_deg": 32.0, "max_foot_pitch_deg": 18.0, "max_foot_roll_deg": 13.0,
          "tuning": {"plan_ahead_s": 0.38, "max_target_up_m": 0.23, "max_target_down_m": 0.32,
                     "max_fold_deg_per_s": 205.0, "max_aim_deg_per_s": 170.0, "max_foot_deg_per_s": 26.0}},
     ]),
    ("turtle", "turtle",
     [("blocks/turtle.animations.json", "turtle-moves")],
     True,
     {
         "swing_clearance_m": 0.035,
         "max_extra_lift_m": 0.09,
         "plan_ahead_s": 0.39,
         "lift_threshold_m": 0.018,
         "land_threshold_m": 0.01,
         "target_smooth_rate": 9.0,
         "lock_phase": 0.52,
         "max_fold_deg_per_s": 170.0,
         "max_aim_deg_per_s": 155.0,
         "max_foot_deg_per_s": 24.0,
         "max_target_up_m": 0.21,
         "max_target_down_m": 0.3,
         "ray_start_above_m": 1.5,
         "ray_max_down_m": 3.4,
         "stance_xz_lock": 0.5,
         "max_stance_pull_m": 0.12,
         "max_ground_delta_m": 1.6,
         "foot_smooth_rate": 18.0,
         "stance_ground_rate": 5.5,
         "swing_arc_smooth": 0.78,
         "crest_lift_taper": 0.55,
         "stance_release_phase": 0.28,
         "foot_align_phase": 0.42,
         "foot_slope_weight": 0.7,
         "clip_fold_speed_share": 0.14,
         "min_fold_deg_per_s": 42.0,
         "max_fold_delta_deg": 52.0,
     },
     [
         {"ankle_index": 2, "fold_weights": [1.0, -0.10], "stance_distal_fold_scale": 0.90,
          "max_hip_swing_deg": 30.0, "max_foot_pitch_deg": 18.0, "max_foot_roll_deg": 13.0,
          "tuning": {"plan_ahead_s": 0.38, "max_target_up_m": 0.21, "max_target_down_m": 0.3,
                     "max_foot_deg_per_s": 24.0}},
         {"ankle_index": 2, "fold_weights": [1.0, -0.15], "stance_distal_fold_scale": 0.90,
          "max_hip_swing_deg": 31.0, "max_foot_pitch_deg": 18.0, "max_foot_roll_deg": 13.0,
          "tuning": {"plan_ahead_s": 0.4, "max_target_up_m": 0.21, "max_target_down_m": 0.3,
                     "max_foot_deg_per_s": 26.0}},
     ]),
    ("scorpion", "scorpion",
     [("blocks/scorpion.animations.json", "scorpion-moves")],
     True,
     {
         "swing_clearance_m": 0.05,
         "max_extra_lift_m": 0.18,
         "plan_ahead_s": 0.28,
         "lift_threshold_m": 0.032,
         "land_threshold_m": 0.02,
         "target_smooth_rate": 12.0,
         "lock_phase": 0.74,
         "max_fold_deg_per_s": 235.0,
         "max_aim_deg_per_s": 165.0,
         "max_foot_deg_per_s": 120.0,
         "blend_in_s": 0.22,
         "blend_out_s": 0.14,
         "level_deadzone_m": 0.008,
         "max_target_up_m": 0.85,
         "max_target_down_m": 0.85,
         "ray_start_above_m": 2.4,
         "ray_max_down_m": 5.0,
         "stance_xz_lock": 0.55,
         "max_stance_pull_m": 0.16,
         "foot_smooth_rate": 24.0,
         "stance_ground_rate": 8.0,
         "max_ground_delta_m": 2.4,
         "swing_arc_smooth": 0.75,
         "crest_lift_taper": 0.68,
         "stance_release_phase": 0.24,
         "foot_align_phase": 0.35,
         "foot_slope_weight": 0.0,
         "clip_fold_speed_share": 0.15,
         "min_fold_deg_per_s": 36.0,
         "max_fold_delta_deg": 68.0,
     },
     [
         {"fold_weights": [1.0, 0.15], "stance_distal_fold_scale": 0.95, "max_hip_swing_deg": 45.0, "max_foot_pitch_deg": 12.0, "max_foot_roll_deg": 10.0,
          "tuning": {"max_target_up_m": 0.92, "max_target_down_m": 0.82, "max_fold_deg_per_s": 240.0, "max_aim_deg_per_s": 185.0, "clip_fold_speed_share": 0.15, "min_fold_deg_per_s": 38.0, "max_fold_delta_deg": 68.0, "max_stance_pull_m": 0.16, "crest_lift_taper": 0.68}},
         {"fold_weights": [1.0, 0.15], "stance_distal_fold_scale": 0.95, "max_hip_swing_deg": 45.0, "max_foot_pitch_deg": 12.0, "max_foot_roll_deg": 10.0,
          "tuning": {"max_target_up_m": 0.74, "max_target_down_m": 0.7, "max_fold_deg_per_s": 100.0, "max_aim_deg_per_s": 130.0, "clip_fold_speed_share": 0.12, "min_fold_deg_per_s": 18.0, "max_fold_delta_deg": 48.0, "max_stance_pull_m": 0.13, "crest_lift_taper": 0.7}},
         {"fold_weights": [1.0, 0.15], "stance_distal_fold_scale": 0.95, "max_hip_swing_deg": 45.0, "max_foot_pitch_deg": 12.0, "max_foot_roll_deg": 10.0,
          "tuning": {"max_target_up_m": 0.74, "max_target_down_m": 0.7, "max_fold_deg_per_s": 125.0, "max_aim_deg_per_s": 155.0, "clip_fold_speed_share": 0.12, "min_fold_deg_per_s": 22.0, "max_fold_delta_deg": 50.0, "max_stance_pull_m": 0.13, "crest_lift_taper": 0.7}},
         {"fold_weights": [1.0, 0.15], "stance_distal_fold_scale": 0.95, "max_hip_swing_deg": 45.0, "max_foot_pitch_deg": 12.0, "max_foot_roll_deg": 10.0,
          "tuning": {"max_target_up_m": 0.92, "max_target_down_m": 0.98, "max_fold_deg_per_s": 255.0, "max_aim_deg_per_s": 175.0, "clip_fold_speed_share": 0.15, "min_fold_deg_per_s": 40.0, "max_fold_delta_deg": 68.0, "max_stance_pull_m": 0.16, "crest_lift_taper": 0.72}},
     ]),
]

# Default LiveTuning values (units: metres, seconds, degrees/s; C++ names from leg_solver_api.h).
DEFAULT_TUNING = {
    "swing_clearance_m": 0.06,
    "max_extra_lift_m": 0.24,
    "plan_ahead_s": 0.45,
    "lift_threshold_m": 0.032,
    "land_threshold_m": 0.020,
    "target_smooth_rate": 10.0,
    "lock_phase": 0.75,
    "max_fold_deg_per_s": 300.0,
    "max_aim_deg_per_s": 250.0,
    "max_foot_deg_per_s": 125.0,
    "blend_in_s": 0.22,
    "blend_out_s": 0.14,
    "level_deadzone_m": 0.008,
    "max_target_up_m": 0.50,
    "max_target_down_m": 0.45,
    "ray_start_above_m": 1.15,
    "ray_max_down_m": 2.60,
    "stance_xz_lock": 0.65,
    "max_stance_pull_m": 0.24,
    "max_ground_delta_m": 1.4,
}

# Mapping from LiveTuning C++ field names to Kiln 33.43 blocks JSON camelCase names (REPORT-LEGS-2.md).
TUNING_TO_BLOCK_JSON = {
    "swing_clearance_m": "swingHeightMetres",
    "max_extra_lift_m": "maxLiftMetres",
    "plan_ahead_s": "planAheadSeconds",
    "lift_threshold_m": "liftThresholdMetres",
    "land_threshold_m": "landThresholdMetres",
    "target_smooth_rate": "targetSmoothingPerSecond",
    "lock_phase": "lockPhase",
    "max_fold_deg_per_s": "maxFoldDegreesPerSecond",
    "max_aim_deg_per_s": "maxAimDegreesPerSecond",
    "max_foot_deg_per_s": "maxFootDegreesPerSecond",
    "blend_in_s": "blendInSeconds",
    "blend_out_s": "blendOutSeconds",
    "level_deadzone_m": "levelDeadZoneMetres",
    "max_target_up_m": "maxStepUpMetres",
    "max_target_down_m": "maxStepDownMetres",
    "ray_start_above_m": "rayStartAboveMetres",
    "ray_max_down_m": "rayMaxDownMetres",
    "stance_xz_lock": "plantLock",
    "max_stance_pull_m": "maxPlantPullMetres",
    "foot_smooth_rate": "footSmoothingPerSecond",
    "stance_ground_rate": "stanceGroundRatePerSecond",
    "max_ground_delta_m": "maxGroundDeltaMetres",
    "swing_arc_smooth": "swingArcSmooth",
    "crest_lift_taper": "crestLiftTaper",
    "stance_release_phase": "stanceReleasePhase",
    "foot_align_phase": "footAlignPhase",
    "foot_slope_weight": "footSlopeWeight",
    "clip_fold_speed_share": "clipFoldSpeedShare",
    "min_fold_deg_per_s": "minFoldDegreesPerSecond",
    "max_fold_delta_deg": "maxFoldDeltaDegrees",
}


def read_repo_bytes(rel_path: str) -> bytes:
    p = ROOT / rel_path
    if p.exists():
        return p.read_bytes()
    return subprocess.check_output(["git", "-C", str(ROOT), "show", f"HEAD:{rel_path}"])


def read_repo_json(rel_path: str):
    return json.loads(read_repo_bytes(rel_path).decode("utf-8"))


def read_glb_bytes(raw: bytes):
    magic, _, _ = struct.unpack_from("<4sII", raw, 0)
    if magic != b"glTF":
        raise ValueError("Not a glTF binary")
    n, _ = struct.unpack_from("<I4s", raw, 12)
    doc = json.loads(raw[20:20 + n])
    at = 20 + n
    m, _ = struct.unpack_from("<I4s", raw, at)
    return doc, raw[at + 8:at + 8 + m]


def accessor_arr(doc, blob, i):
    a = doc["accessors"][i]
    v = doc["bufferViews"][a["bufferView"]]
    dt = CODES[a["componentType"]]
    w = WIDE[a["type"]]
    arr = np.frombuffer(blob, dt, a["count"] * w, v.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(-1, w).astype(np.float64)
    return arr / np.iinfo(dt).max if a.get("normalized") else arr


def qmul(a, b):
    ax, ay, az, aw = a[..., 0], a[..., 1], a[..., 2], a[..., 3]
    bx, by, bz, bw = b[..., 0], b[..., 1], b[..., 2], b[..., 3]
    return np.stack([
        aw * bx + ax * bw + ay * bz - az * by,
        aw * by - ax * bz + ay * bw + az * bx,
        aw * bz + ax * by - ay * bx + az * bw,
        aw * bw - ax * bx - ay * by - az * bz,
    ], axis=-1)


def qconj(q):
    out = q.copy()
    out[..., :3] *= -1.0
    return out


def qrot(q, v):
    u = q[..., :3]
    w = q[..., 3:4]
    t = 2.0 * np.cross(u, v)
    return v + w * t + np.cross(u, t)


def mirror_q_x(q):
    out = q.copy()
    out[..., 1] *= -1.0
    out[..., 2] *= -1.0
    return out


def signed_angle_deg(seg_in, seg_out, axis):
    a = seg_in / np.maximum(np.linalg.norm(seg_in, axis=-1, keepdims=True), 1e-8)
    b = seg_out / np.maximum(np.linalg.norm(seg_out, axis=-1, keepdims=True), 1e-8)
    a = a - np.sum(a * axis, axis=-1, keepdims=True) * axis
    b = b - np.sum(b * axis, axis=-1, keepdims=True) * axis
    a = a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-8)
    b = b / np.maximum(np.linalg.norm(b, axis=-1, keepdims=True), 1e-8)
    return np.degrees(np.arctan2(np.sum(axis * np.cross(a, b), axis=-1), np.clip(np.sum(a * b, axis=-1), -1.0, 1.0)))


def collect_clips(node):
    out = set()
    if isinstance(node, str):
        out.add(node)
    elif isinstance(node, dict):
        if isinstance(node.get("clip"), str):
            out.add(node["clip"])
        if "blend" in node:
            for v in node["blend"].get("clips", {}).values():
                out |= collect_clips(v)
        elif isinstance(node.get("clips"), dict):
            for v in node["clips"].values():
                out |= collect_clips(v)
    return out


def build_clip_map(cook):
    cmap = {}
    for s in cook["steps"]:
        if s.get("op") != "clips":
            continue
        sk = s["skeleton"]
        gp = s["gltf"].lstrip("./")
        for ck, cv in s.get("clips", {}).items():
            short = ck[len(sk) + 1:] if ck.startswith(sk + ".") else ck
            base = short[:-5] if short.endswith(".once") else short
            an = cv.get("animation", base) if isinstance(cv, dict) else (cv if isinstance(cv, str) else base)
            cmap.setdefault(sk, {})[short] = (gp, an)
            cmap[sk][base] = (gp, an)
    return cmap


# States in feet.off that blend directly back into standing, landing or gait states
# while the planned foot solver turns back on. Their clips (and cross-fades into
# stand/land/gaits) must lie inside the declared reach and hinge limits so landing
# blends on level ground never force unwanted edits.
TRANSITION_OFF_PREFIXES = (
    "fall", "jump", "leap", "land", "touchdown", "takeoff", "pounce_fly", "pounce_spring", "buck_hop",
)
BLEND_TARGET_CLIPS = {
    "idle", "land", "land_run", "land_run_off",
    "walk", "trot", "canter", "gallop", "run", "sprint",
}


def is_transition_off_state(name: str) -> bool:
    return any(name == p or name.startswith(p + "_") for p in TRANSITION_OFF_PREFIXES)


def active_clips_of_block(block_file: str, graph_name: str):
    blk = read_repo_json(block_file)["animations"][graph_name]
    feet = blk["feet"]
    off = set(feet.get("off", []))
    active = set()
    transition = set()
    for topk in ("idle", "idleCombat", "walk", "run", "sprint", "fall", "dead", "hit", "stagger"):
        if topk in blk:
            clips = collect_clips(blk[topk])
            if topk not in off:
                active |= clips
            elif is_transition_off_state(topk):
                transition |= clips
    for sn, sd in blk.get("states", {}).items():
        clips = collect_clips(sd)
        if sn not in off:
            active |= clips
            if is_transition_off_state(sn):
                transition |= clips
        elif is_transition_off_state(sn):
            transition |= clips
    return feet, active | transition, transition


def qblend(a, b, t):
    dot = np.sum(a * b, axis=-1, keepdims=True)
    b2 = np.where(dot < 0.0, -b, b)
    q = (1.0 - t) * a + t * b2
    return q / np.maximum(np.linalg.norm(q, axis=-1, keepdims=True), 1e-8)


def measure_mount(mount_key, sk, block_graphs, sprawling, mount_tuning, pair_profiles, clip_map, margin_deg=4.0, reach_margin=0.01):
    primary_bf, primary_gn = block_graphs[0]
    feet, active_clips, transition_clips = active_clips_of_block(primary_bf, primary_gn)
    for bf, gn in block_graphs[1:]:
        _, more, more_tr = active_clips_of_block(bf, gn)
        active_clips |= more
        transition_clips |= more_tr

    # Use the exact cooked feet.legs chains (4 joints on every mount, matching graph_*.bin ikChains).
    chains = [list(l) for l in feet["legs"]]

    sk_path = f"assets/graphs/{sk}.skeleton.json" if sk == "warhorse" else f"assets/cooked/{sk}.skeleton.json"
    sk_j = read_repo_json(sk_path)["joints"]
    sk_names = [j["name"] for j in sk_j]
    sk_par = [j["parent"] if j["parent"] is not None else -1 for j in sk_j]
    sk_t = np.array([j["translation"] for j in sk_j], dtype=np.float64)
    sk_r = np.array([j["rotation"] for j in sk_j], dtype=np.float64)
    rp = np.zeros((len(sk_j), 3))
    rq = np.zeros((len(sk_j), 4))
    rq[:, 3] = 1.0
    for i in range(len(sk_j)):
        p = sk_par[i]
        if p < 0:
            rp[i], rq[i] = sk_t[i], sk_r[i]
        else:
            rp[i] = rp[p] + qrot(rq[p], sk_t[i])
            rq[i] = qmul(rq[p], sk_r[i])

    # Fixed rest-space unit axis per leg (one per joint; identical across interior joints of a leg).
    rest_axes = []
    rest_angs = []
    rest_foot_h_skel = []
    total_lens = []
    longest_lens = []
    for li, ch in enumerate(chains):
        idxs = [sk_names.index(n) for n in ch]
        pts = rp[idxs]
        prof = pair_profiles[min(li // 2, len(pair_profiles) - 1)]
        ankle = int(prof.get("ankle_index", len(ch) - 1))
        rest_foot_h_skel.append(float(pts[-1, 1]))
        seglens = [float(np.linalg.norm(pts[k + 1] - pts[k])) for k in range(ankle)]
        total_lens.append(float(sum(seglens)))
        longest_lens.append(float(max(seglens)))
        if not sprawling:
            ax = np.array([-1.0, 0.0, 0.0])
        else:
            c = np.cross(pts[1] - pts[0], pts[2] - pts[1])
            ax = c / max(np.linalg.norm(c), 1e-8)
        rest_axes.append(ax)
        angs = {}
        for k in range(1, len(ch) - 1):
            angs[k] = float(signed_angle_deg(pts[k] - pts[k - 1], pts[k + 1] - pts[k], ax))
        rest_angs.append(angs)

    by_glb = {}
    transition_anims = set()
    for c in sorted(active_clips):
        if c in clip_map.get(sk, {}):
            gp, an = clip_map[sk][c]
            by_glb.setdefault(gp, set()).add(an)
            if c in transition_clips:
                transition_anims.add(an)

    mins = [{k: rest_angs[li][k] for k in range(1, len(ch) - 1)} for li, ch in enumerate(chains)]
    maxs = [{k: rest_angs[li][k] for k in range(1, len(ch) - 1)} for li, ch in enumerate(chains)]
    min_reach = [1e9] * len(chains)
    max_reach = [0.0] * len(chains)
    floor_min_y = [1e9] * len(chains)
    clips_scanned = 0

    def sample_pose_extremes(lt_batch, lr_batch, order, par, nb, gq0_rig, record_floor=False):
        nf_b = lt_batch.shape[0]
        wp = np.zeros_like(lt_batch)
        wq = np.zeros_like(lr_batch)
        wq[..., 3] = 1.0
        for i in order:
            p = par[i]
            if p < 0:
                wp[:, i] = lt_batch[:, i]
                wq[:, i] = lr_batch[:, i]
            else:
                wp[:, i] = wp[:, p] + qrot(wq[:, p], lt_batch[:, i])
                wq[:, i] = qmul(wq[:, p], lr_batch[:, i])
        wp[..., 0] = -wp[..., 0]
        wq_rig = mirror_q_x(wq)
        for li, ch in enumerate(chains):
            nidxs = [nb[n] for n in ch]
            pts = wp[:, nidxs, :]
            prof = pair_profiles[min(li // 2, len(pair_profiles) - 1)]
            ankle = int(prof.get("ankle_index", len(ch) - 1))
            rch = np.linalg.norm(pts[:, ankle] - pts[:, 0], axis=-1)
            min_reach[li] = min(min_reach[li], float(rch.min()))
            max_reach[li] = max(max_reach[li], float(rch.max()))
            if record_floor:
                floor_min_y[li] = min(floor_min_y[li], float(pts[:, -1, 1].min()))
            ax0 = np.broadcast_to(rest_axes[li][None], (nf_b, 3))
            for k in range(1, len(ch) - 1):
                q_delta = qmul(wq_rig[:, nidxs[k - 1]], qconj(gq0_rig[nidxs[k - 1]])[None])
                ax_now = qrot(q_delta, ax0)
                ang = signed_angle_deg(pts[:, k] - pts[:, k - 1], pts[:, k + 1] - pts[:, k], ax_now)
                mins[li][k] = min(mins[li][k], float(ang.min()))
                maxs[li][k] = max(maxs[li][k], float(ang.max()))

    for gp, anames in sorted(by_glb.items()):
        doc, blob = read_glb_bytes(read_repo_bytes(gp))
        nodes = doc["nodes"]
        nb = {n.get("name"): i for i, n in enumerate(nodes) if "name" in n}
        par = [-1] * len(nodes)
        for i, n in enumerate(nodes):
            for c in n.get("children", []):
                par[c] = i
        order, vis = [], set()
        def dfs(u):
            if u in vis:
                return
            if par[u] >= 0:
                dfs(par[u])
            vis.add(u)
            order.append(u)
        for i in range(len(nodes)):
            dfs(i)
        bt = np.array([n.get("translation", [0, 0, 0]) for n in nodes], dtype=np.float64)
        br = np.array([n.get("rotation", [0, 0, 0, 1]) for n in nodes], dtype=np.float64)
        gq0 = np.zeros_like(br)
        gq0[:, 3] = 1.0
        for i in order:
            p = par[i]
            gq0[i] = br[i] if p < 0 else qmul(gq0[p], br[i])
        gq0_rig = mirror_q_x(gq0)

        trans_samples = []
        target_samples = []

        for anim in doc.get("animations", []):
            an = anim.get("name")
            if an not in anames:
                continue
            clips_scanned += 1
            nf = 1
            tr = {}
            for ch in anim["channels"]:
                t = ch["target"]
                if t["path"] not in ("translation", "rotation"):
                    continue
                arr = accessor_arr(doc, blob, anim["samplers"][ch["sampler"]]["output"])
                nf = max(nf, len(arr))
                tr[(t["node"], t["path"])] = arr
            lt = np.broadcast_to(bt[None], (nf, len(nodes), 3)).copy()
            lr = np.broadcast_to(br[None], (nf, len(nodes), 4)).copy()
            for (ni, pth), arr in tr.items():
                a = arr[0] if len(arr) == 1 else (arr if len(arr) == nf else arr[np.linspace(0, len(arr) - 1, nf).round().astype(int)])
                if pth == "translation":
                    lt[:, ni] = a
                else:
                    lr[:, ni] = a
            lr /= np.maximum(np.linalg.norm(lr, axis=-1, keepdims=True), 1e-8)

            sample_pose_extremes(lt, lr, order, par, nb, gq0_rig, record_floor=(an in FLOOR_CLIPS))

            # Collect representative poses from jump/fall/land clips and stand/gait targets
            # to also cover cross-fade blends when landing back onto ground states.
            pick = sorted(set(np.linspace(0, nf - 1, min(nf, 5)).round().astype(int).tolist()))
            if an in transition_anims:
                trans_samples.append((lt[pick], lr[pick]))
            if an in BLEND_TARGET_CLIPS:
                target_samples.append((lt[pick], lr[pick]))

        if trans_samples and target_samples:
            src_t = np.concatenate([x[0] for x in trans_samples], axis=0)
            src_r = np.concatenate([x[1] for x in trans_samples], axis=0)
            dst_t = np.concatenate([x[0] for x in target_samples], axis=0)
            dst_r = np.concatenate([x[1] for x in target_samples], axis=0)
            # Blend every representative jump/fall/land pose into every stand/gait pose at 25/50/75%.
            nt_s, nt_d = src_t.shape[0], dst_t.shape[0]
            a_t = np.repeat(src_t, nt_d, axis=0)
            a_r = np.repeat(src_r, nt_d, axis=0)
            b_t = np.tile(dst_t, (nt_s, 1, 1))
            b_r = np.tile(dst_r, (nt_s, 1, 1))
            for w in (0.25, 0.5, 0.75):
                sample_pose_extremes((1.0 - w) * a_t + w * b_t, qblend(a_r, b_r, w), order, par, nb, gq0_rig, record_floor=False)

    tuning_out = dict(DEFAULT_TUNING)
    tuning_out.update(mount_tuning)

    # Symmetrize L/R pairs (so a left-only clip like turn_left covers right-side mirror too),
    # add ~1% reach margin and >=margin_deg (or 1% span) hinge margin without pushing strictly
    # one-sided joints past straight (0 deg) when clear of 0 deg.
    legs_out = []
    for li, ch in enumerate(chains):
        pair_i = li // 2
        mate = li ^ 1 if (li ^ 1) < len(chains) else li
        prof = pair_profiles[min(pair_i, len(pair_profiles) - 1)]
        ankle = int(prof.get("ankle_index", len(ch) - 1))

        pair_min_r = min(min_reach[li], min_reach[mate])
        pair_max_r = max(max_reach[li], max_reach[mate])
        r_min = max(0.0, math.floor(pair_min_r * (1.0 - reach_margin) * 1000.0) / 1000.0)
        r_max = math.ceil(pair_max_r * (1.0 + reach_margin) * 1000.0) / 1000.0
        # Enforce Kiln LegPlans.Prepare reach invariants (overlap rig's possible reach).
        geom_min = max(0.0, 2.0 * longest_lens[li] - total_lens[li])
        r_min = min(r_min, math.floor(total_lens[li] * 1000.0) / 1000.0)
        r_max = max(r_max, math.ceil((geom_min + 0.002) * 1000.0) / 1000.0)
        assert 0.0 <= r_min <= r_max <= 100.0, (mount_key, li, r_min, r_max)

        # Standing end-joint floor Y: measured from idle + locomotion clips minus 2 mm quantization
        # margin so blended codec frames on level ground never dip below rest_foot_height_m.
        pair_floor_y = min(floor_min_y[li], floor_min_y[mate])
        if pair_floor_y > 1e8:
            pair_floor_y = rest_foot_h_skel[li]
        rest_foot_h = max(0.005, math.floor((pair_floor_y - 0.002) * 1000.0) / 1000.0)

        hinges_out = []
        for k in range(1, len(ch) - 1):
            raw_lo = min(mins[li][k], mins[mate][k])
            raw_hi = max(maxs[li][k], maxs[mate][k])
            m_deg = max(margin_deg, 0.01 * (raw_hi - raw_lo))
            lo = raw_lo - m_deg
            hi = raw_hi + m_deg
            # Keep strictly one-sided joints from crossing straight (0 deg) via added margin,
            # while guaranteeing at least 0.5 deg clearance for codec quantization.
            if raw_lo >= 0.5 and lo < 0.0:
                lo = 0.0
            if raw_hi <= -0.5 and hi > 0.0:
                hi = 0.0
            # Never push horse/pegasus fore knee further positive than active clips + 1 deg.
            if not sprawling and pair_i == 0 and k == 2 and mount_key in ("horse", "pegasus"):
                hi = min(hi, raw_hi + 1.0)
            rst = rest_angs[li][k]
            lo = max(-179.0, math.floor(lo * 10.0) / 10.0)
            hi = min(179.0, math.ceil(hi * 10.0) / 10.0)
            rel_lo = math.floor((lo - rst) * 10.0) / 10.0
            rel_hi = math.ceil((hi - rst) * 10.0) / 10.0
            # Ensure rest_deg + rel stays strictly within [-180, 180] (Kiln LegPlans.Prepare check).
            if rst + rel_lo < -179.5:
                rel_lo = math.ceil((-179.5 - rst) * 10.0) / 10.0
            if rst + rel_hi > 179.5:
                rel_hi = math.floor((179.5 - rst) * 10.0) / 10.0
            assert rst + rel_lo <= raw_lo - 0.05 and rst + rel_hi >= raw_hi + 0.05, (mount_key, ch[k], rst, rel_lo, rel_hi, raw_lo, raw_hi)
            fw = prof["fold_weights"][k - 1] if (k - 1) < len(prof["fold_weights"]) else 0.0
            hinges_out.append({
                "joint": ch[k],
                "axis": [round(float(x), 5) for x in rest_axes[li]],
                "rest_deg": round(rst, 2),
                "range_rel_deg": [round(rel_lo, 1), round(rel_hi, 1)],
                "range_abs_deg": [round(rst + rel_lo, 2), round(rst + rel_hi, 2)],
                "fold_weight": fw,
            })

        leg_entry = {
            "joints": ch,
            "ankle_index": ankle,
            "pair_group": pair_i,
            "side": 1 if ch[0].endswith("_R") else 0,
            "sprawling": sprawling,
            "rest_foot_height_m": round(rest_foot_h, 4),
            "reach_m": [round(r_min, 3), round(r_max, 3)],
            "max_hip_swing_deg": float(prof.get("max_hip_swing_deg", 40.0)),
            "max_foot_pitch_deg": float(prof.get("max_foot_pitch_deg", 24.0)),
            "max_foot_roll_deg": float(prof.get("max_foot_roll_deg", 14.0)),
            "stance_distal_fold_scale": prof["stance_distal_fold_scale"],
            "hinges": hinges_out,
        }
        if prof.get("tuning"):
            leg_entry["tuning"] = dict(prof["tuning"])
        legs_out.append(leg_entry)

    return {
        "skeleton": sk,
        "graph": primary_gn,
        "graphs": [gn for _, gn in block_graphs],
        "sprawling": sprawling,
        "active_clips_scanned": clips_scanned,
        "margin_deg": margin_deg,
        "reach_margin": reach_margin,
        "mode": "planned",
        "tuning": tuning_out,
        "legs": legs_out,
    }


def build_plans_block(mount_data: dict) -> dict:
    """Convert one mount's entry in native/leg_ranges.json into Kiln 33.43 feet.plans JSON."""
    mount_tuning = mount_data.get("tuning", {})
    plans = {}
    for leg in mount_data["legs"]:
        end = leg["joints"][-1]
        hinges = {}
        for h in leg["hinges"]:
            hinges[h["joint"]] = {
                "axis": h["axis"],
                "minDegrees": h["range_rel_deg"][0],
                "maxDegrees": h["range_rel_deg"][1],
                "foldWeight": h["fold_weight"],
            }
        plan = {
            "hinges": hinges,
            "ankleIndex": leg["ankle_index"],
            "pairGroup": leg["pair_group"],
            "side": leg["side"],
            "sprawling": leg["sprawling"],
            "restFootHeightMetres": leg["rest_foot_height_m"],
            "minReachMetres": leg["reach_m"][0],
            "maxReachMetres": leg["reach_m"][1],
            "maxHipSwingDegrees": leg["max_hip_swing_deg"],
            "maxFootPitchDegrees": leg["max_foot_pitch_deg"],
            "maxFootRollDegrees": leg["max_foot_roll_deg"],
            "stanceDistalFoldScale": leg["stance_distal_fold_scale"],
        }
        eff_tuning = dict(mount_tuning)
        eff_tuning.update(leg.get("tuning", {}))
        for cpp_key, val in eff_tuning.items():
            if cpp_key not in TUNING_TO_BLOCK_JSON:
                raise KeyError(f"Unknown LiveTuning field {cpp_key!r}")
            plan[TUNING_TO_BLOCK_JSON[cpp_key]] = val
        plans[end] = plan
    return plans


def _format_plans_json(plans: dict, base_indent: str) -> str:
    """Format the feet.plans JSON object cleanly under base_indent."""
    raw = json.dumps(plans, indent=2)
    lines = raw.splitlines()
    return "\n".join(lines[0:1] + [base_indent + ln for ln in lines[1:]])


def _splice_feet_block(text: str, plans: dict) -> str:
    """Surgically insert/update 'mode' and 'plans' inside the animation's 'feet' object,
    leaving every other line of the block file byte-for-byte untouched."""
    key_token = '"feet": {'
    pos = text.find(key_token)
    if pos < 0:
        raise ValueError("Could not locate '\"feet\": {' block")
    # Locate matching closing brace for the feet object.
    brace_start = text.index("{", pos)
    depth = 0
    in_str = False
    esc = False
    brace_end = -1
    for i in range(brace_start, len(text)):
        ch = text[i]
        if in_str:
            if esc:
                esc = False
            elif ch == "\\":
                esc = True
            elif ch == '"':
                in_str = False
        else:
            if ch == '"':
                in_str = True
            elif ch == "{":
                depth += 1
            elif ch == "}":
                depth -= 1
                if depth == 0:
                    brace_end = i
                    break
    if brace_end < 0:
        raise ValueError("Unmatched brace in feet block")

    # Determine line indentation of "feet": {
    line_start = text.rfind("\n", 0, pos) + 1
    outer_indent = text[line_start:pos]
    inner_indent = outer_indent + "  "

    old_feet = json.loads(text[brace_start:brace_end + 1])
    parts = [f'{inner_indent}"mode": "planned"']
    # Preserve existing key order, dropping any previous mode/plans so re-running is idempotent.
    inserted_plans = False
    for k, v in old_feet.items():
        if k in ("mode", "plans"):
            continue
        if k == "legs":
            rows = [f"{inner_indent}  " + json.dumps(leg) for leg in v]
            parts.append(f'{inner_indent}"legs": [\n' + ",\n".join(rows) + f"\n{inner_indent}]")
            parts.append(f'{inner_indent}"plans": ' + _format_plans_json(plans, inner_indent))
            inserted_plans = True
        else:
            val_lines = json.dumps(v, indent=2).splitlines()
            val_fmt = "\n".join(val_lines[0:1] + [inner_indent + ln for ln in val_lines[1:]])
            parts.append(f'{inner_indent}{json.dumps(k)}: {val_fmt}')
    if not inserted_plans:
        parts.append(f'{inner_indent}"plans": ' + _format_plans_json(plans, inner_indent))

    new_obj = "{\n" + ",\n".join(parts) + f"\n{outer_indent}}}"
    return text[:brace_start] + new_obj + text[brace_end + 1:]


def apply_blocks(data: dict):
    """Stamp feet.mode='planned' and feet.plans into all 9 animation block files.
    Preserves existing legs, along, off, settings and every other line of each file,
    then regenerates bare.animations.json and pegasus-bare.animations.json via
    art/anim/bare_graph.py blocks so they stay byte-for-byte what the cook expects."""
    bare_files = {"blocks/bare.animations.json", "blocks/pegasus-bare.animations.json"}
    for mount_key, _, block_graphs, _, _, _ in MOUNT_SPECS:
        plans = build_plans_block(data["mounts"][mount_key])
        for bf, gn in block_graphs:
            if bf in bare_files:
                continue
            path = ROOT / bf
            old_text = path.read_text(encoding="utf-8")
            new_text = _splice_feet_block(old_text, plans)
            # Validate JSON parses cleanly and preserves all non-feet keys.
            parsed = json.loads(new_text)
            assert parsed["animations"][gn]["feet"]["mode"] == "planned"
            path.write_text(new_text, encoding="utf-8")
            print(f"  Stamped {bf} ({gn})")
    subprocess.check_call([sys.executable, str(ROOT / "art/anim/bare_graph.py"), "blocks"], cwd=str(ROOT))


def generate(margin_deg=4.0, reach_margin=0.01):
    cook = read_repo_json("assets/cook.json")
    clip_map = build_clip_map(cook)
    out = {
        "format": 1,
        "comment": (
            "Measured leg hinge ranges (degrees relative to skeleton rest about each joint's fixed "
            "rest-space hinge axis, carried with the parent joint above it), hip-to-ankle reach "
            "limits (+1% margin), and standing foot heights across every active clip (non-feet.off "
            "states, including bare graphs) for all 7 non-dragon mounts, using exact cooked feet.legs "
            "chains. Generated by art/tools/leg_ranges.py; read by Kiln 33.43+ at load (no recook)."
        ),
        "live_tunable_fields": [
            "swing_clearance_m", "max_extra_lift_m", "target_smooth_rate",
            "max_fold_deg_per_s", "max_aim_deg_per_s", "max_foot_deg_per_s",
            "stance_xz_lock", "level_deadzone_m",
        ],
        "mounts": {},
    }
    for mount_key, sk, block_graphs, sprawl, mtuning, profs in MOUNT_SPECS:
        out["mounts"][mount_key] = measure_mount(
            mount_key, sk, block_graphs, sprawl, mtuning, profs, clip_map,
            margin_deg=margin_deg, reach_margin=reach_margin,
        )
    return out


def main():
    ap = argparse.ArgumentParser(description="Compute per-mount leg hinge ranges (relative to rest) and reach limits from active clips.")
    ap.add_argument("--margin", type=float, default=4.0, help="Margin in degrees added outside active clip range (default: 4.0)")
    ap.add_argument("--reach-margin", type=float, default=0.01, help="Fractional reach margin outside active clips (default: 0.01)")
    ap.add_argument("--out", type=Path, default=OUT_JSON, help="Output JSON path (default: native/leg_ranges.json)")
    ap.add_argument("--check", action="store_true", help="Exit nonzero if existing output differs from freshly measured data")
    ap.add_argument("--apply-blocks", action="store_true", help="Stamp mode='planned' and plans into all 9 blocks/*.animations.json files")
    args = ap.parse_args()

    data = generate(margin_deg=args.margin, reach_margin=args.reach_margin)
    text = json.dumps(data, indent=2) + "\n"
    if args.check:
        if not args.out.exists() or args.out.read_text(encoding="utf-8") != text:
            sys.exit(f"{args.out} is out of date; run python3 art/tools/leg_ranges.py")
        print(f"OK: {args.out} matches all 7 mounts' active clips")
        return
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(text, encoding="utf-8")
    for mk, mv in data["mounts"].items():
        print(f"  {mk:9s}: {len(mv['legs'])} legs x {len(mv['legs'][0]['joints'])} joints, {mv['active_clips_scanned']:3d} active clips, sprawl={mv['sprawling']}")
    print(f"Wrote {args.out}")
    if args.apply_blocks:
        apply_blocks(data)


if __name__ == "__main__":
    main()
