"""Spellbound Barding (l2): how the plates are broken, and the signs that hold them. Numbers only, no Blender: the model (l2.py) and the painter (l2_paint.py) read the same cracks from here, so engraving and silver edge run on from piece to piece.
A plate lies in metres: u to the right 0 ... w, v down 0 ... h. A cell is a convex piece: corners in order, and for each side (corner i to i + 1) whether it is the plate's own edge or a crack."""
import functools
import math

import numpy as np

GAP = .0050          # half a crack, metres: every piece ends this far before the line of the break
GAPS = dict(mask=.0070, chest=.0150, croup=.0065)          # mask: a finger of light; breast: two to three fingers, so that by day too one sees that nothing but the spell holds it
gap = lambda name: GAPS.get(name, GAP)
# plate: seed, about how many square metres a piece has (small where it was hit: at `hit`, share of w and h), how much smaller there, how far that reaches
PLATES = dict(chest=(28, .060, (.34, .45), .40, .30), croup=(23, .094, (.75, .52), .20, .36), neckL=(5, .030, None, 1, 1), neckR=(8, .030, None, 1, 1), flankL=(3, .046, None, 1, 1), flankR=(14, .046, None, 1, 1), mask=(31, .026, None, 1, 1), mask_bold=(31, .026, (.62, .30), .30, .22),
              wing_upper=(41, .040, None, 1, 1), wing_fore=(43, .046, (.30, .5), .4, .30), wing_hand=(47, .024, None, 1, 1))
# the size of each plate in metres, on the horse: the pegasus is a little fuller there, its plates are the same ones stretched by a few per cent, so cracks and picture stay together
SIZE = dict(chest=(1.92, .369), croup=(2.372, .817), neckL=(.70, .150), neckR=(.70, .150), flankL=(.783, .273), flankR=(.783, .273), mask=(.189, .604), mask_bold=(.317, .573), wing_upper=(.547, .353), wing_fore=(.900, .332), wing_hand=(.451, .218))
LOST = dict(chest=[(.61, .15)], croup=[(.27, .34), (.66, .86)], mask=[(.12, .88)], mask_bold=[(.30, .84)], neckL=[(.55, .5)], neckR=[(.32, .5)], wing_fore=[(.66, .4)])          # pieces that are gone: drawn in light only (share of w and h, the piece that lies there)
WHOLE = dict(chest=[(.18, .55)])          # a piece that stays in one: with the crack through it the gaps on the horse's right read as the letter A
HOLD = dict(chest=(4, .34), croup=(6, .46), neckL=(1, 1), neckR=(1, 1), flankL=(1, 1), flankR=(1, 1), mask=(1, 1), mask_bold=(0, 1), wing_upper=(1, 1), wing_fore=(2, .3), wing_hand=(0, 1))          # how many signs hold a plate together, and how far apart they stand
SHINE = dict(mask=.42)          # the mask's breaks shine all along, not only where the sign grips
FREE = dict(chest=((.5, .52), .20), croup=((.5, .47), .24), mask=((.5, .20), .10))          # no sign over the drawing in the middle
# the mask doesn't break at random: one long crack from the nose over the brow, the others run back from it like the wake of a ship (ends in shares of w and h)
CUTS = dict(mask=[((.36, 1), (.60, 0)), ((.518, .34), (0, .12)), ((.442, .66), (0, .42)), ((.545, .23), (1, .06)), ((.468, .55), (1, .33)), ((.408, .80), (1, .62)), ((0, .72), (.385, .90))])
CHINA = ('croup', (.795, .60))          # the piece the spell never found: the arch-mage's breakfast plate fits to a hair


def area(P):
    x, y = P[:, 0], P[:, 1]; return .5 * abs(float(x @ np.roll(y, -1) - y @ np.roll(x, -1)))


def middle(P):
    x, y = P[:, 0], P[:, 1]; c = x * np.roll(y, -1) - np.roll(x, -1) * y; a = c.sum(); return np.array([((x + np.roll(x, -1)) * c).sum(), ((y + np.roll(y, -1)) * c).sum()]) / (3 * a) if abs(a) > 1e-12 else P.mean(0)


def split(P, E, p, d):
    """Cut the cell (P, E) along the line through p in direction d. -> two cells and the cut's two ends, or None."""
    n = np.array([-d[1], d[0]]); s = (P - p) @ n; k = len(P); A, B, cut = ([], []), ([], []), []
    for i in range(k):
        j = (i + 1) % k; side = A if s[i] >= 0 else B; side[0].append(P[i]); side[1].append(E[i])
        if (s[i] >= 0) != (s[j] >= 0):
            q = P[i] + (P[j] - P[i]) * (s[i] / (s[i] - s[j])); cut.append(q); other = B if side is A else A
            side[0].append(q); side[1].append(False); other[0].append(q); other[1].append(E[i])          # the new side of this half is the cut; the old side goes on in the other half
    return ((np.array(A[0]), A[1]), (np.array(B[0]), B[1]), cut) if len(cut) == 2 and len(A[0]) > 2 and len(B[0]) > 2 else None


def round_(P):
    """How plump a cell is: 1 a square, near 0 a splinter."""
    q = np.linalg.eigvalsh(np.cov((P - P.mean(0)).T)); return math.sqrt(max(q[0], 0) / max(q[1], 1e-12))


@functools.lru_cache(None)
def fracture(name):
    """-> cells [(corners, sides)], cracks [(end, end)]"""
    seed, size, hit, small, reach = PLATES[name]; r = np.random.default_rng(seed); w, h = SIZE[name]; C = [(np.array([[0, 0], [w, 0], [w, h], [0, h]], float), [True] * 4)]; cracks = []; made = []
    want = lambda P: size * (1 if hit is None else small + (1 - small) * min(1., np.hypot(*(middle(P) - np.array(hit) * [w, h])) / (reach * max(w, h))) ** 1.3)
    for a, z in CUTS.get(name, ()):
        a, z = np.array(a) * [w, h], np.array(z) * [w, h]; i = at(C, (a + z) / 2); s = split(*C[i], (a + z) / 2, (z - a) / np.linalg.norm(z - a)); C[i:i + 1] = [s[0], s[1]]; cracks.append((s[2][0], s[2][1]))
    for _ in range(400 if name not in CUTS else 0):
        x = [area(P) / want(P) for P, _ in C]; i = int(np.argmax(x))
        if x[i] < 1.45: break
        P, E = C[i]; m = middle(P); q, V = np.linalg.eigh(np.cov((P - P.mean(0)).T)); long_, best = V[:, 1], None
        for _ in range(24):          # across the longer way, a little askew; near the blow the cracks run towards it
            a = r.normal(90, 24) if hit is None or r.random() < .6 else 0; d = np.array([[math.cos(math.radians(a)), -math.sin(math.radians(a))], [math.sin(math.radians(a)), math.cos(math.radians(a))]]) @ long_
            if a == 0: d = np.array(hit) * [w, h] - m; d = d / max(np.linalg.norm(d), 1e-9); t = math.radians(r.normal(0, 14)); d = np.array([d[0] * math.cos(t) - d[1] * math.sin(t), d[0] * math.sin(t) + d[1] * math.cos(t)])
            s = split(P, E, m + r.normal(0, .16, 2) * math.sqrt(area(P)), d)
            if s is None: continue
            f = min(area(s[0][0]), area(s[1][0])) / area(P); g = min(round_(s[0][0]), round_(s[1][0])); v = min(f, .42) + .55 * min(g, .55) - (1 if f < .18 or g < .16 else 0)
            if best is None or v > best[0]: best = (v, s)
        if best is None: break
        s = best[1]; made.append((C[i], s[0], s[1], len(cracks))); C[i:i + 1] = [s[0], s[1]]; cracks.append((s[2][0], s[2][1]))
    for q in WHOLE.get(name, ()):          # taken back at the end, so that all the others break as before
        for was, a, b, k in reversed(made):
            i = next((i for i, c in enumerate(C) if c is a), None)
            if i is not None and i + 1 < len(C) and C[i + 1] is b and at([was], np.array(q) * [w, h], sure=True) == 0: C[i:i + 2] = [was]; cracks[k] = None; break
        else: raise ValueError(f'{name}: no single crack at {q}')
    cracks = [c for c in cracks if c]
    return [tidy(P, E) for P, E in C], cracks


def tidy(P, E, least=.020):
    """Sides too short to survive the gap become a corner."""
    P, E = P.copy(), list(E)
    while len(P) > 3:
        d = np.linalg.norm(np.roll(P, -1, 0) - P, axis=1); i = int(np.argmin(d)); j = (i + 1) % len(P)
        if d[i] >= least: break
        P[j] = (P[i] + P[j]) / 2 if not (E[i - 1] or E[j]) else P[i] if E[i - 1] else P[j]; P = np.delete(P, i, 0); del E[i]
    return P, E


def at(C, p, sure=False):
    """The cell in which p lies; the nearest one if it lies in none (sure: then None)."""
    for i, (P, _) in enumerate(C):
        d = np.roll(P, -1, 0) - P; q = p - P; s = d[:, 0] * q[:, 1] - d[:, 1] * q[:, 0]
        if (s >= 0).all() or (s <= 0).all(): return i
    return None if sure else int(np.argmin([np.linalg.norm(middle(P) - p) for P, _ in C]))


def special(name, C):
    """Which cells are lost, and which one is the breakfast plate."""
    w, h = SIZE[name]; lost = {at(C, np.array(p) * [w, h]) for p in LOST.get(name, [])}; china = at(C, np.array(CHINA[1]) * [w, h]) if name == CHINA[0] else None; return lost - {china}, china


@functools.lru_cache(None)
def held(name):
    """The few places where a sign grips across a crack; only there the breaks shine brightly. -> [(where, along the crack, across it, the two cells)]"""
    C, cracks = fracture(name); lost, _ = special(name, C); w, h = SIZE[name]; n, apart = HOLD[name]; mid, free = FREE.get(name, ((0, 0), -1)); spots = []
    for a, z in cracks[:1] if name in CUTS else cracks:          # on the mask: on the long crack, over the bridge of the nose
        l = np.linalg.norm(z - a); d = (z - a) / max(l, 1e-9); q = np.array([-d[1], d[0]])
        for t in np.linspace(.12, .88, 13) if l > .12 else ():
            m = a + (z - a) * t; inside = lambda p: at(C, np.clip(p, .002, [w - .002, h - .002])); pair = inside(m + q * .02), inside(m - q * .02)
            if pair[0] == pair[1] or lost & set(pair) or np.linalg.norm(m - np.array(mid) * [w, h]) < free or not (.05 < m[0] < w - .05 and .05 < m[1] < h - .05): continue
            room = 0.          # how far the same two pieces lie face to face on both sides of it
            for e in (.03, .05, .07, .09):
                if all((inside(m + d * s + q * .02), inside(m + d * s - q * .02)) == pair for s in (e, -e)): room = e
            spots.append((room + .02 * min(area(C[pair[0]][0]), area(C[pair[1]][0])) / .05, m, d, q, pair))
    out = []
    for s in sorted(spots, key=lambda s: -s[0]):
        if len(out) < n and all(np.linalg.norm(s[1] - o[0]) > apart for o in out): out.append(s[1:])
    return out


def inset(P, E, g, edge=0.):
    """The cell made smaller: cracks by g, the plate's own edges by `edge`. Same number of corners; None if nothing is left."""
    k = len(P); c = middle(P); L = []
    for i in range(k):
        a, b = P[i], P[(i + 1) % k]; d = (b - a) / max(np.linalg.norm(b - a), 1e-12); n = np.array([-d[1], d[0]]); n = n if n @ (c - a) > 0 else -n; L.append((a + n * (edge if E[i] else g), d))
    out = []
    for i in range(k):
        (p, d), (q, e) = L[i - 1], L[i]; den = d[0] * e[1] - d[1] * e[0]
        if abs(den) < 1e-4: out.append(q.copy()); continue
        t = ((q[0] - p[0]) * e[1] - (q[1] - p[1]) * e[0]) / den; out.append(p + d * t)
    out = np.array(out); return out if area(out) > .15 * area(P) and all((out[(i + 1) % k] - out[i]) @ (P[(i + 1) % k] - P[i]) > 0 for i in range(k)) else None


# ---------------------------------------------------------------- the signs: our own. No zigzags and no crosses with bent arms, no forked rods: next to a crack those turn into signs nobody wants to wear.
#  Each stands across a crack like a staple: one upright, and a foot that grips on each side. Unit box, y up.
def _arc(cx, cy, r, a0, a1, n=9):
    a = np.radians(np.linspace(a0, a1, n)); return np.stack([cx + r * np.cos(a), cy + r * np.sin(a)], 1)


def _l(*p):
    return np.array(p, float)


SIGNS = [
    [_l((0, -.5), (0, .5)), _arc(0, .30, .20, 0, 180), _arc(0, -.30, .20, 180, 360)],
    [_l((0, -.5), (0, .08)), _l((-.22, .08), (0, .5), (.22, .08), (-.22, .08)), _l((-.24, -.5), (.24, -.5))],
    [_l((-.10, -.5), (-.10, .5)), _arc(-.10, .22, .28, -90, 90), _l((-.10, -.5), (.24, -.5), (.24, -.32))],
    [_l((0, -.5), (0, -.16)), _l((0, .16), (0, .5)), _arc(0, 0, .16, 0, 360, 13), _l((-.24, .5), (.24, .5)), _l((-.24, -.5), (.24, -.5))],
    [_arc(0, .27, .23, 170, 370), _l((0, .04), (0, -.5)), _arc(0, -.27, .12, 0, 360, 11)],
    [_l((0, -.5), (0, .5)), _l((-.28, .18), (.28, .34)), _l((-.28, -.34), (.28, -.18))],
    [_arc(0, .26, .24, -40, 220), _l((0, .02), (0, -.5)), _l((-.24, -.40), (0, -.5), (.24, -.40))],
    [_l((-.20, -.5), (-.20, .5)), _l((.20, -.5), (.20, .5)), _l((-.20, .16), (.20, -.16)), _l((-.20, .5), (.02, .5)), _l((.20, -.5), (-.02, -.5))],
    [_l((0, .5), (0, -.5)), _arc(.0, -.06, .26, 100, 260), _l((0, .5), (.24, .34)), _l((-.04, -.5), (.26, -.5))],
    [_l((0, -.5), (0, .5)), _l((-.24, 0), (0, .24), (.24, 0), (0, -.24), (-.24, 0)), _l((-.16, .5), (.16, .5)), _l((-.16, -.5), (.16, -.5))],
    [_arc(.10, 0, .40, 110, 250, 11), _l((-.04, .38), (.26, .5)), _l((-.04, -.38), (.26, -.5)), _l((-.02, 0), (.26, 0))],
    [_l((-.24, .5), (.24, .5), (-.24, -.5), (.24, -.5), (-.24, .5)), _l((-.10, -.36), (.10, -.36))]]
