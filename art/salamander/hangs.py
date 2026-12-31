# SPDX-License-Identifier: MIT
"""What hangs on what in the salamander's finished files (order.py), and by that what goes along with a bend of its back (clips.py)."""

# The middle of the back (spine_003 and spine_004), the seat, the ribs and the cloth stand on the root, and so do the marks under its feet.
ON = {"spine_005": ["spine_006"], "spine_006": ["neck_001", "shoulder_?", "upper_arm_?", "arm_root_?", "elbow_?"],
      "neck_001": ["neck_002"], "neck_002": ["neck_003"], "neck_003": ["neck_004"], "neck_004": ["head"],
      "head": ["jaw", "throat", "eye_?", "lid_up_?", "lid_low_?", "lid_up_half_?", "lid_low_half_?"],
      "spine_002": ["spine_001"], "spine_001": ["pelvis"], "pelvis": ["tail_001", "pelvis_hip_?", "thigh_?", "hip_root_?", "knee_?"],
      "f_toe_?": [f"f_{part}{i}_?" for i in range(1, 6) for part in ("toe", "pad")], "r_toe_?": [f"r_{part}{i}_?" for i in range(1, 6) for part in ("toe", "pad")]}
UP = {joint.replace("?", side): on.replace("?", side) for on, joints in ON.items() for joint in joints for side in ("LR" if "?" in joint else "-")}
# These hang so from the start: the tail (the draft's "hang") and the legs (art/kit/leg_order.py).
CHAINS = [[f"tail_{i:03d}" for i in range(1, 17)], *([p.replace("?", side) for p in leg] for side in "LR" for leg in (("upper_arm_?", "forearm_?", "forefoot_?", "f_toe_?"), ("thigh_?", "lower_leg_?", "hind_foot_?", "r_toe_?")))]


def behind(joint):
    """This joint and all that hang on it."""
    up = UP | {b: a for chain in CHAINS for a, b in zip(chain, chain[1:])}
    out = [joint]
    for j in out:
        out += [child for child, on in up.items() if on == j]
    return out
