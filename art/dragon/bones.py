# SPDX-License-Identifier: MIT
"""The joints beyond the plain skeleton: eyes, lids, tongue, throat, breath, loose spikes, tail vane and the skins of the wings. Called by shape.skeleton before the right side is mirrored."""
import numpy as np
from rig import A, unit, curve, turn
from skull import warp

Y = lambda *v: A(v, float)
SKINS = [(k, u, .5, f'wing_skin{k + 1}_{i + 1}_L') for k in (0, 1, 2) for i, u in enumerate((.28, .52, .75, .96))] + [(3, u, v, f'wing_skin4_{i + 1}_L') for i, (u, v) in enumerate([(u, v) for v in (.34, .70) for u in (.28, .52, .75, .96)])] + [(4, u, 1., f'wing_skin5_{i + 1}_L') for i, u in enumerate((.25, .50, .75))]      # panel, along, across, joint
SPIKES = (.24, .36, .48, .60, .72, .84)                                                   # loose spikes along the neck


def edges(r, q):
    """The two bones or lines every panel of the left wing hangs between, from the wrist outwards (the front skin: from the neck to the wrist)."""
    T = A(q['trunk'], float); top, bot, wide = (lambda z, k=k: float(np.interp(z, T[:, 0], T[:, k])) for k in (1, 2, 3)); at = r.at; sh, el, wr = at('wing_arm_L'), at('wing_forearm_L'), at('wing_hand_L'); g = q['arm_r']; side = lambda f, h, z: Y(wide(z) * f, top(z) - (top(z) - bot(z)) * h, z)
    fing = [curve([wr] + P, 80) for P in r.fing]; back = curve([wr, wr + (el - wr) * .5 + Y(0, -.02, -.04) * g, el + Y(-.02, 0, -.10) * g, sh + (el - sh) * .45 + Y(0, -.10, -.12) * g, side(1.02, .44, .42), side(1.0, .50, -.10), side(1.0, .50, -.70), side(1.02, .52, -1.30), side(1.10, .50, -1.80), Y(.46, top(-2.3) - .46, -2.45), Y(.40, top(-2.3) - .58, -3.35)], 80)
    root = Y(wide(1.95) * .50, top(1.95) - .66, 1.84); lead = curve([root, sh + Y(-.12, .0, .16), sh + (el - sh) * .22 + Y(0, .02, .12) * g, sh + (el - sh) * .55 + Y(0, .03, .11) * g, el + Y(0, .03, .10) * g, el + (wr - el) * .5 + Y(0, .02, .07) * g, wr + Y(.02, .03, .06) * g], 80); free = curve([root, root * .72 + wr * .28 + Y(0, .02, -.10), root * .35 + wr * .65 + Y(0, .02, -.16), wr + Y(.04, .02, .09) * g], 80)
    return [(fing[0], fing[1]), (fing[1], fing[2]), (fing[2], fing[3]), (fing[3], back), (lead, free)]


def edge_cut(k, v, sc): return 1 - (sc * (1., .95, 1.05, .85, 0)[k] * np.clip(4 * v * (1 - v), 0, 1))      # how far the free edge is drawn in between two bones


def spot(E, k, u, v, sc):
    a, b = E[k]; t = u * edge_cut(k, v, sc) * 79; f = lambda C: A([np.interp(t, np.arange(80), C[:, j]) for j in range(3)]); return f(a) * (1 - v) + f(b) * v


def more(r, q):
    s = q['head_l'] / 1.9; J = turn((1, 0, 0), q['jaw']); hinge = Y(0, -.08, .10); H = lambda *p: r.h0 + r.R @ (warp(p)[0] * s); D = lambda *p: H(*(J @ (A(p, float) - hinge) + hinge)); o = unit((.90, .06, .42)); E = Y(.258, .166, .665)
    r.add('eye_L', 'head', H(*E), H(*(E + o * .06))); r.add('eyelid_upper_L', 'head', H(*E), H(*(E + unit(o + Y(0, .45, 0)) * .07))); r.add('eyelid_lower_L', 'head', H(*E), H(*(E + unit(o - Y(0, .45, 0)) * .07))); r.add('lip_corner_L', 'head', H(.24, -.10, .38), H(.29, -.10, .38))
    r.add('mouth_fire', 'head', H(0, -.27, 1.02), H(0, -.355, 1.36))                       # in the open mouth, its x axis along the jet, a little below the line of the upper jaw
    r.chain([f'tongue_{i}' for i in (1, 2, 3, 4)], 'jaw', [D(0, -.215, .28), D(0, -.170, .66), D(0, -.152, 1.02), D(0, -.146, 1.32), D(0, -.112, 1.62)]); r.add('throat_1', 'jaw', D(0, -.34, .40), D(0, -.44, .40)); at = lambda n, t: r.head[r.i(n)] * (1 - t) + r.tip[r.i(n)] * t
    r.add('throat_2', 'neck_012', at('neck_012', .3) - Y(0, .30, 0), at('neck_012', .3) - Y(0, .42, 0)); r.add('throat_3', 'neck_010', at('neck_010', .3) - Y(0, .32, 0), at('neck_010', .3) - Y(0, .45, 0)); T = A(q['trunk'], float); mid = lambda z: float(np.interp(z, T[:, 0], (T[:, 1] + T[:, 2]) / 2)); w = lambda z: float(np.interp(z, T[:, 0], T[:, 3])); r.add('ribs_L', 'spine_003', Y(w(.1) * .55, mid(.1), .1), Y(w(.1), mid(.1), .1)); r.add('belly', 'spine_001', Y(0, mid(-.9), -.9), Y(0, mid(-.9) - .5, -.9))
    NP = A([r.at(f'neck_{i:03d}') for i in range(1, 13)] + [r.tip[r.i('neck_012')]])
    for i, t in enumerate(SPIKES): k = min(11, int(t * 12)); p = A([np.interp(t * 12, np.arange(13), NP[:, j]) for j in range(3)]); d = unit(NP[k + 1] - NP[k]); up = unit(np.cross(d, (1, 0, 0))); up = up if up[1] > 0 else -up; b = p + up * .42; r.add(f'spike_{i + 1}', f'neck_{k + 1:03d}', b, b + up * .30 - d * .28)
    TP = A([r.at(f'tail_{i:03d}') for i in range(1, 17)] + [r.tip[r.i('tail_016')]]); tp = lambda t: A([np.interp(t * 16, np.arange(17), TP[:, j]) for j in range(3)]); r.rays = []
    for i, (t, l, a) in enumerate(((.835, .98, 44), (.895, .92, 34), (.950, .66, 23))): p = tp(t); d = Y(np.sin(np.radians(a)), .02, -np.cos(np.radians(a))); r.rays.append([p, p + d * l * .5 + Y(0, .02, 0), p + d * l + Y(-.05, -.01, -.06)]); r.add(f'vane_{i + 1}_L', f'tail_{min(16, int(t * 16) + 1):03d}', p, r.rays[-1][-1])
    r.edges = edges(r, q); sc = q['scallop']; bone = lambda k, u: f'wing_finger{k + 1}_{int(np.clip(np.searchsorted((.30, .57, .81), u) + 1, 1, 4))}_L'
    for k, u, v, n in SKINS: p = spot(r.edges, k, u, v, sc); e = spot(r.edges, k, min(1.05, u + .12), v, sc); r.add(n, bone(k, u) if k < 3 else (bone(3, u) if v < .5 else ('wing_forearm_L' if u < .5 else 'spine_002' if u < .8 else 'pelvis')) if k == 3 else ('wing_arm_L' if u < .5 else 'wing_forearm_L'), p, e)
