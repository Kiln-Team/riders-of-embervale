# SPDX-License-Identifier: MIT
"""A rider aims a bow or a staff (src/SaddleAim.cs), in two layers of our own.

Seats: one stride of each riding clip, legs and pelvis untouched, with an upright back and the arms at rest, always the same. There is one for each third of the stride to begin with, so that
the body goes over into it in step with the horse and nothing starts anew when an aim begins or ends.

Holds: only what changes from the waist up with a weapon raised, one still clip for one way to look: aside (degrees, to the right) and up. The game lays it over the seat joint by joint:
turn = hold @ seat, place = hold + seat. Because every seat has the same back and arms, every hold fits every pace.

Casts: the same for a spell that lasts as long as its key is held. Not a still picture but one that lives, over and over.

Turns: a wand is not aimed but swung, and the game's own swing plays over whatever the legs do, straight ahead. A turn at the waist on top of it all takes it to the side the rider looks to.

Every number is ours."""
import math

import numpy as np

import rider
from rider import ARM, SPINE, Rx, Ry, turn, unit

ASIDE = (-90, -60, -30, 0, 30, 60, 90)
UP = (-30, 0, 35)
FIRST = 10                                                    # the first joint of the back: below it everything stays as it is
PIVOT = np.array([0.0, .47, .02])                             # between the shoulders, from the pelvis: a weapon goes round this


class Hold:
    """One weapon, looking straight ahead and level. Wrists from the pivot (metres; x right, y up, z ahead), the way each hand points, the elbows' way out and how far the fingers close.
    chest: how it stands to the mark, and how far it can turn from the horse's nose to either side: beyond that the arms do the rest."""

    def __init__(self, chest, head, left, right, limits, slump=2.0, reach=(8.0, 0.0), shrug=(2.0, 2.0)):
        self.chest, self.head, self.hand, self.limits, self.slump = chest, head, {-1: left, 1: right}, limits, slump
        self.reach, self.shrug = {-1: reach[0], 1: reach[1]}, {-1: shrug[0], 1: shrug[1]}


def hand(at, x, z, elbow, grip, level=False):
    """level: it goes round with the look, but not up and down with it."""
    return dict(at=np.array(at, float), x=unit(np.array(x, float)), z=unit(np.array(z, float)), elbow=np.array(elbow, float), grip=grip, level=level)


FREE = hand((-.38, -.35, .12), (-.32, -.42, .85), (-.62, .76, .12), (-.85, -.15, -.45), .30, level=True)     # open and low beside the hip
HOLDS = dict(
    # The bow upright in the left fist, arm all but straight; two fingers of the right hand on the string in front of the cheek, that elbow back and level.
    bow=Hold(chest=(4.0, 58.0, 0.0), head=(3.0, 4.0, 0.0), limits=(-62.0, 84.0),
             left=hand((.13, .02, .55), (.12, .04, 1), (-1, .30, .10), (-.80, -.45, .10), .95),
             right=hand((.14, .04, -.09), (-.05, .22, 1), (.30, .92, -.20), (.70, .10, -.80), .62)),
    # One hand, ready to thrust or lift. The elbow stays by the ribs, the free hand where it will be during the cast.
    staff=Hold(chest=(5.0, 4.0, 0.0), head=(4.0, 3.0, 0.0), limits=(-65.0, 70.0), reach=(-4.0, 6.0), left=FREE,
               right=hand((.36, .00, .32), (.17, .20, .96), (.78, .61, -.17), (-.21, -.96, -.14), .92)),
)

CASTS = dict(
    # A beam, a stream of bolts: the staff in the right hand alone, thrust at the mark at the height of the shoulder.
    beam=Hold(chest=(9.0, 8.0, 0.0), head=(4.0, 3.0, 0.0), limits=(-74.0, 86.0), slump=3.0, reach=(-4.0, 12.0), left=FREE,
              right=hand((.36, .025, .42), (.26, -.12, .95), (.46, .88, -.02), (.01, -.90, -.10), .92)),
    # A shield, a healing light round oneself: the staff held high over the right shoulder. It has no up and down.
    high=Hold(chest=(-2.0, -5.0, 0.0), head=(-4.0, 3.0, 0.0), limits=(-78.0, 84.0), slump=.5, reach=(-4.0, 6.0), shrug=(2.0, 11.0), left=FREE,
              right=hand((.32, .33, .19), (.18, .83, .53), (.74, .22, -.63), (.90, .05, .20), .92, level=True)),
)
# How a cast lives: metres and degrees at most, over two seconds that end as they begin. The hand with the staff pushes and gives, the back answers, the free hand floats.
BEAT, STRAIN = 12, dict(push=(.005, .013, .016), wrist=5.0, back=1.6, free=(.006, .017, .012))
SLOW = 10                                                     # so many times slower than drawn they are played (SaddleAim.CastSpeed), and
LASTS, LEAVES, FPS = 120, .3, 60                              # they go on for so many seconds. The game lets go of a layer so many seconds before its clip ends, slow or not


def name(weapon, aside, up=None):
    """saddle_aim_bow_l60_d30, saddle_aim_staff_0_0, saddle_aim_high_r90"""
    side = f"{'l' if aside < 0 else 'r'}{abs(aside)}" if aside else "0"
    return f"saddle_aim_{weapon}_{side}" + ("" if up is None else f"_{chr(117) if up > 0 else chr(100)}{abs(up)}" if up else "_0")


# A swing: as far as the chest turns with it from the horse's nose, and how much of that each joint of the back does. The head and the arm that swings go the rest of the way.
TURNED, SHARES = (-55.0, 62.0), (.10, .26, .46, .68, .88, 1.0)
TURNING = {name("turn", a): a for a in ASIDE if a}
CLIPS = {name(w, a, u): (w, a, u) for w in HOLDS for a in ASIDE for u in UP}
CASTING = {name("beam", a, u): ("beam", a, u) for a in ASIDE for u in UP} | {name("high", a): ("high", a, 0) for a in ASIDE}
LOWER = "saddle_aim_lower"                                    # nothing at all: the way back into the seat


def living(h, beat):
    """A cast at one beat of BEAT. The first one is the cast itself."""
    a = 2 * math.pi * beat / BEAT
    one, two, slow = math.sin(2 * a), math.sin(4 * a), math.sin(a)       # once a second, twice, and once in two
    push, free = np.array(STRAIN["push"]), np.array(STRAIN["free"])
    right, left = dict(h.hand[1]), dict(h.hand[-1])
    right["at"] = right["at"] + push * [slow, one, .7 * one + .3 * two]
    roll = turn(STRAIN["wrist"] * .5 * two, 0, STRAIN["wrist"] * one)
    right["x"], right["z"] = roll @ right["x"], roll @ right["z"]
    left["at"] = left["at"] + free * [one, slow, -one]
    p, y, r = h.chest
    return Hold((p + STRAIN["back"] * one, y + STRAIN["back"] * slow, r), h.head, left, right, h.limits, h.slump, (h.reach[-1], h.reach[1]), (h.shrug[-1], h.shrug[1]))


STAFF, BOW = 94, 64                                         # HandR, HandL in the player's slotBoneIndexMapping


def grip(p, weapon, aside, up):
    """The hand follows the forearm. The weapon can turn in the fist, as in the game's channel poses.
    In the model the staff's head is along HandR's +Y. At rest in the skeleton that is the wrist's -Y,
    but in the forward channel it is nearly the wrist's +X. Leaving that joint alone points the beam across the rider."""
    for s in (-1, 1):
        _, _, _, el, _, ha, _ = ARM[s]
        hand = p.W[ha]
        along = unit(p.P[ha] - p.P[el])
        bend = math.degrees(math.acos(np.clip(along @ hand[:, 0], -1, 1)))
        if bend > 18:
            x = rider.turned(along, unit(np.cross(along, hand[:, 0])), 18)
            p.set(ha, rider.frame(x, hand[:, 2]))
        if weapon == "bow" and s == -1:
            p.set(BOW, hand @ p.b.L[BOW])                   # keep the bow upright as the wrist straightens
    if weapon == "bow":
        return
    # Bring the head in towards the sight line, leaving the foot outside the elbow and thigh.
    # At full right keep the foot higher to clear the back of a broad mount.
    if weapon == "staff":
        lift = 20 + .15 * up - 6 * max(0, aside - 60) / 30
        side = -.75 + .20 * max(0, -aside - 30) / 60
    elif weapon == "beam":
        lift, side = 10 + .32 * up, -.10 - .22 * math.sin(math.radians(abs(aside)))
    else:
        lift, side = 80, -.43
    wrist = ARM[1][5]
    axis = Ry(aside) @ Rx(-lift) @ unit(np.array([side, 0, 1.]))
    frame = rider.frame(axis, p.W[wrist][:, 2])[:, [2, 0, 1]]    # +Y down the shaft, +X across the palm
    p.set(STAFF, frame, p.P[wrist] + p.W[wrist] @ [.09, .01, -.034])


def solve(body, seat, weapon, aside, up, beat=0, nears=np.arange(0, .40, .01)):
    """-> (local turns, places, what doesn't fit) of the whole body with this hold, over one frame of a riding clip (local turns, places)."""
    h = HOLDS[weapon] if weapon in HOLDS else living(CASTS[weapon], beat)
    p = rider.Pose(body)
    p.L, p.t = [m.copy() for m in seat[0]], seat[1].copy()
    W, P = body.fk(p.L, p.t)
    p.W, p.P = list(W), list(P)
    Dp = W[1] @ body.W[1].T
    cp, cy, cr = h.chest
    turned = float(np.clip(cy + aside, *h.limits))
    Dc = turn(cp - (.18 if weapon == "staff" else .30) * up, turned, cr)                      # leaning back to look up, forward to look down
    hp, hy, hr = h.head
    Dh = turn(hp - .85 * up, float(np.clip(aside + hy, turned - 72, turned + 72)), hr)
    q = p.P[1].copy()
    keep = p.t[1].copy()
    p.trunk(q, Dp, Dc, Dh, h.slump)                           # the pelvis comes out as it went in
    p.L[1], p.t[1] = seat[0][1].copy(), keep
    # At the far side let the eyes finish the turn. The drawing elbow needs room behind the shoulder.
    arms, lift = aside, up
    if weapon == "staff":
        arms, lift = max(aside, -73), .22 * up
    elif weapon == "bow":
        arms = min(aside, 78)
    elif weapon == "beam":
        lift = .55 * up
    A = Ry(arms) @ Rx(-lift)
    pivot = p.P[1] + PIVOT
    for near in nears:                                        # where an arm would be too short bring the weapon nearer
        off = dict(arm=0.0, hand=0.0, twist=0.0, near=near)
        for s in (-1, 1):
            g = h.hand[s]
            p.shoulder(s, Dc, reach=h.reach[s], up=h.shrug[s])
            T = Ry(arms) if g["level"] else A
            at = g["at"]
            if weapon == "bow" and s == 1:
                # Shorten the draw on a right turn so the wrist and string stay clear of the chest.
                at = at + np.clip((aside - 15) / 45, 0, 1) * np.array([.08, .035, .125]) - [0, 0, min(.02, near)]
            elif weapon == "bow" or s == 1:
                at = at - [0, 0, near]
            r, e, tw = p.arm(s, pivot + T @ at, T @ g["elbow"], T @ g["x"], T @ g["z"])
            p.fingers(s, g["grip"], thumb=.9)
            off["arm"], off["hand"], off["twist"] = max(off["arm"], r), max(off["hand"], e), max(off["twist"], abs(tw))
        if off["hand"] < .002:
            break
    grip(p, weapon, aside, up)
    return p.L, p.t, off


def cast(body, seat, weapon, aside, up):
    """-> (frames, what doesn't fit) of a cast: what lies over the seat, for as long as it LASTS."""
    near = max(solve(body, seat, weapon, aside, up, b)[2]["near"] for b in range(BEAT))        # as near at every beat as the worst one needs
    beats = [solve(body, seat, weapon, aside, up, b, [near]) for b in range(BEAT)]
    part = [over(body, seat, (L, t)) for L, t, _ in beats]
    periods = math.ceil((LASTS / SLOW + LEAVES) * FPS / BEAT)
    return part * periods + part[:1], {k: max(off[k] for *_, off in beats) for k in ("arm", "hand", "near")}


def twist(body, rest, aside):
    """The body as it sits, turned to one side from the waist up."""
    chest = float(np.clip(aside, *TURNED))
    more = aside - chest
    turns = dict(zip(SPINE, (chest * s for s in SHARES))) | {16: chest + .45 * more, 17: aside, ARM[1][0]: chest + .25 * more, ARM[1][1]: aside}
    W, _ = body.fk(*rest)
    angle, L = [0.0] * body.n, [m.copy() for m in rest[0]]
    for j in range(FIRST, body.n):
        up = body.par[j]
        angle[j] = turns.get(j, angle[up])
        L[j] = (Ry(angle[up]) @ W[up]).T @ Ry(angle[j]) @ W[j]
    return L, rest[1].copy()


def over(body, seat, hold):
    """What has to lie over the seat so that the hold comes out: clip = hold @ seat'."""
    L, t = [np.eye(3) for _ in range(body.n)], np.zeros((body.n, 3))
    for j in range(FIRST, body.n):
        L[j], t[j] = hold[0][j] @ seat[0][j].T, hold[1][j] - seat[1][j]
    return L, t


def laid(clip, seat):
    """The body as the game makes it of the two."""
    return [a @ b for a, b in zip(clip[0], seat[0])], clip[1] + seat[1]


def points(body, weapon, L, t):
    """-> (degrees aside, degrees up) of the equipped weapon, and the wrists."""
    W, P = body.fk(L, t)
    l, r = P[ARM[-1][5]], P[ARM[1][5]]
    d = W[BOW][:, 2] if weapon == "bow" else W[STAFF][:, 1]
    return math.degrees(math.atan2(d[0], d[2])), math.degrees(math.asin(d[1])), l, r


# ------------------------------------------------------------------------------------------------------------------- the seats under it
THIRDS = 3
#          the riding clip: how many strides it holds, and one second is 60 frames
STRIDES = dict(saddle_walk=4, saddle_trot=4, saddle_canter=4, saddle_canter_off=4, saddle_gallop=6, saddle_gallop_off=6, saddle_walk_left=4, saddle_walk_right=4, saddle_trot_left=4,
               saddle_trot_right=4, saddle_canter_left=4, saddle_canter_right=4, saddle_gallop_left=6, saddle_gallop_right=6)
ONCE = ("saddle", "saddle_jump", "saddle_leap", "saddle_land", "saddle_land_run", "saddle_land_run_off", "saddle_stop", "saddle_stop_short")
UPRIGHT = (.35, .70, 1.0, 1.0, 1.0, 1.0)                      # how far each joint of the back takes the pelvis' lean away: from the third one on the back is straight
SEATS = {f"{n.replace('saddle', 'saddle_aims', 1)}_{k}": (n, k) for n in STRIDES for k in range(THIRDS)} | {n.replace("saddle", "saddle_aims", 1): (n, 0) for n in ONCE}


def at_rest(body, frame, rest):
    """A frame of a riding clip with the back upright and everything above it as in `rest`."""
    L, t = [m.copy() for m in frame[0]], frame[1].copy()
    for j in range(FIRST, body.n):
        L[j], t[j] = rest[0][j].copy(), rest[1][j].copy()
    W, _ = body.fk(frame[0], frame[1])
    R, _ = body.fk(rest[0], rest[1])
    lean, up = W[1] @ R[1].T, W[SPINE[0] - 1] if body.par[SPINE[0]] == SPINE[0] - 1 else W[body.par[SPINE[0]]]
    for i, j in enumerate(SPINE):
        w = rider.rmix(lean, np.eye(3), UPRIGHT[i]) @ R[j]
        L[j], up = up.T @ w, w
    return L, t


def one_stride(frames, strides, third):
    """The first stride of a riding clip, beginning a third or two thirds later, closed over its last frames."""
    n = (len(frames) - 1) // strides
    out, blend = [], 10
    for i in range(n + 1):
        a = frames[i]
        w = max(0.0, (i - (n - blend)) / blend)
        w = w * w * (3 - 2 * w)
        if w > 0:                                             # the strides differ by a few millimetres: the end goes over into the beginning
            b = frames[i - n] if i == n else frames[(i - n) % (len(frames) - 1)]
            a = [rider.rmix(x, y, w) for x, y in zip(a[0], b[0])], a[1] * (1 - w) + b[1] * w
        out.append(a)
    k = round(n * third / THIRDS)
    out = out[:-1]
    out = out[k:] + out[:k]
    return out + [out[0]]


def seat(body, frames, rest, name):
    """-> the frames of one seat."""
    source, third = SEATS[name]
    part = one_stride(frames, STRIDES[source], third) if source in STRIDES else frames
    return [at_rest(body, f, rest) for f in part]
