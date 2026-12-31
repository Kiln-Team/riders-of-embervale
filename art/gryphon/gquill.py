# SPDX-License-Identifier: MIT
"""The shapes of the feathers: outline, place in the texture, curvature. Shared by the mesh (feathers.py) and the painter (feather_tex.py)."""
import numpy as np

PX = 2048
# kind: cells (x, y, w, h in px of the 2048 texture, root of the feather at the top), length and width in metres the cell stands for
CELLS = {
    'PO': ([(0, 0, 276, 2048), (276, 0, 276, 2048)], 1.79, .240), 'PI': ([(552, 0, 276, 2048)], 1.50, .235),
    'S': ([(828, 0, 250, 1310), (1078, 0, 250, 1310)], 1.19, .195), 'T': ([(1328, 0, 260, 1310)], .98, .175),
    'G': ([(828, 1318, 200, 730), (1028, 1318, 200, 730), (1228, 1318, 200, 730)], .50, .150), 'A': ([(1428, 1318, 160, 730)], .42, .092),
    'M': ([(1588, 0, 230, 430), (1818, 0, 230, 430)], .29, .140), 'L': ([(1588, 430, 230, 290), (1818, 430, 230, 290)], .185, .125),
    'C': ([(1588, 1318, 230, 480), (1818, 1318, 230, 480)], .33, .150),
}
TILE = (1588, 724, 460, 588)                                       # plumage for the arm under the feathers
TILE_M = (.50, .64)
# kind: share of the width before the shaft, bare quill, where the tip begins to round, how round (2 = ellipse), slant of the tip, narrowing of the outer half
FORM = {'PO': dict(o=.27, bare=.055, tip=.74, p=1.55, slant=.05, cut=(.50, .66, .52, .50)), 'PI': dict(o=.27, bare=.05, tip=.86, p=2.0, slant=.05, cut=None), 'S': dict(o=.32, bare=.045, tip=.77, p=1.75, slant=.05, cut=None),
        'T': dict(o=.42, bare=.04, tip=.48, p=1.60, slant=.04, cut=None), 'G': dict(o=.40, bare=.03, tip=.60, p=1.75, slant=.02, cut=None), 'A': dict(o=.30, bare=.04, tip=.70, p=1.7, slant=.05, cut=None),
        'M': dict(o=.47, bare=.02, tip=.40, p=1.70, slant=0, cut=None), 'L': dict(o=.5, bare=.02, tip=.34, p=1.70, slant=0, cut=None), 'C': dict(o=.5, bare=.03, tip=.36, p=1.65, slant=0, cut=None)}
FILL = .93                                                         # the feather fills this much of the cell's width


def ss(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def outline(kind, s):
    """Half widths before and behind the shaft at s (0 root, 1 tip), as shares of the cell's width."""
    q = FORM[kind]; s = np.asarray(s, float); o = q['o'] * FILL; r = (1 - q['o']) * FILL
    grow = np.maximum(np.sin(np.clip((s - q['bare']) / .30, 0, 1) * np.pi / 2) ** .72, .035 * (s < 1)); a, b = o * grow, r * grow * (.80 + .20 * ss(.05, .40, s))
    if q['cut']:
        s0, s1, ka, kb = q['cut']; e = ss(s0, s1, s); a = a * (1 - e * (1 - ka)); b = b * (1 - e * (1 - kb))
    def tip(t0):
        t = np.clip((s - t0) / (1 - t0), 0, 1); return np.maximum(1 - t ** q['p'], 0) ** (1 / q['p'])
    return a * tip(q['tip'] - q['slant'] * 1.6), b * tip(q['tip'] + q['slant'])


def shaft(kind):
    """Where the shaft runs in the cell, share of the width from the leading edge."""
    return .5 * (1 - FILL) + FORM[kind]['o'] * FILL


def uv(kind, v, s, t):
    """Texture place of a point: s along the feather, t across in shares of the width from the shaft, + towards the leading edge."""
    c = CELLS[kind][0]; x, y, w, h = c[v % len(c)]; return np.stack([(x + (shaft(kind) - np.asarray(t)) * w) / PX, (y + 2 + np.asarray(s) * (h - 6)) / PX], -1)
