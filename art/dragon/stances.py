# SPDX-License-Identifier: MIT
"""The chosen dragon's poses. The wing is set bone by bone as a turned frame (along the bone, and which way the wing's upper side looks), so that nothing twists by chance."""
import numpy as np
from rig import A, nose_up, to_left, lean_left, turn, reach, unit, between
from poses import at, line
from shape import NECK, TAIL

UP, AHEAD = A((0, 1, 0.)), A((0, 0, 1.)); S = np.diag((-1, 1, 1.))


def frame(d, n): x = unit(d); z = unit(np.cross(x, n)); return np.stack([x, np.cross(z, x), z], 1)
def turned(rest, d, n): return frame(d, n) @ frame(rest, UP).T
def over(u, v, n): return between(v, u) @ A(n, float)                                       # which side of the upper arm is up when the forearm's is n: no twist in the elbow, however high it stands
def ang(d): return np.degrees(np.arctan2(d[2], d[0]))


def fingers(r, hand, want):
    """Turns in the wing's own plane: want[k] = the angle of each of the four bones of finger k, measured from straight on along the forearm (0) back to folded against it (-180)."""
    fa = ang(r.dir('wing_forearm_L')); t = {'wing_hand_L': to_left(-hand)}
    for k in range(4):
        was = hand
        for j in range(4): n = f'wing_finger{k+1}_{j+1}_L'; g = fa + want[k][j] - ang(r.dir(n)); t[n] = to_left(-(g - was)); was = g
    return t


FAN = A([(24, 19, 12, 4), (31, 28, 22, 14), (36, 37, 32, 25), (40, 47, 43, 36)], float)     # how steeply the four bones of each finger rise behind a wrist that stands on the ground


def fan(r, D, hand, lift, wide, air=None):
    """The wing of a dragon that stands on its wrist: a half-open fan behind the forearm, the finger next to the body highest, the foremost one lowest, none across the forearm. D: how the forearm is turned."""
    fa = np.radians(ang(r.dir('wing_forearm_L')) - 90); v = D @ r.dir('wing_forearm_L'); b = D @ A((np.cos(fa), 0, np.sin(fa))); R = np.hypot(v[1], b[1]); H = np.radians(33 + lift + (FAN - 33) * wide); d = np.degrees(np.arctan2(b[1], -v[1]) + np.arccos(np.clip(np.sin(H) / R, -1, 1))); low = A((17, 13, 9, 5.))[:, None] * (1, .6, .6, .6)
    if air is not None: w = np.clip((-v[1] - .10) / .28, 0, 1); w = w * w * (3 - 2 * w); d = w * d + (1 - w) * A(air, float)[:, None]      # a hand in the air: the forearm no longer says where up is, the fan stays half shut behind it
    return fingers(r, hand, np.maximum(d, low) - 180)


def lay(r, hand, want, out):
    """A folded wing, finger by finger: want as in `fingers`, out: how far each of the four joints turns away from the body (> 0) or round it (< 0)."""
    t = fingers(r, hand, want)
    for k in range(4):
        for j in range(4): n = f'wing_finger{k+1}_{j+1}_L'; t[n] = t[n] @ turn(unit(np.cross(r.dir(n), UP)), out[j])
    return t


def blink(r, shut):
    """Both lids turn about the line through the eye's corners. shut: 0 open, 1 closed."""
    o = r.dir('eye_L'); u = r.R[:, 1]; ax = unit(np.cross(o, u)); a = {'eyelid_upper_L': turn(ax, -46 * shut), 'eyelid_lower_L': turn(ax, 24 * shut)}; return {**a, **{k[:-1] + 'R': S @ v @ S for k, v in a.items()}}


def build(r, q, pitch=0., move=(0, 0, 0), neck=None, head=None, neck_yaw=0., head_turn=None, tail=None, tail_yaw=0., jaw=None, feet=None, wrists=None, elbow=(.55, .30, -1), tops=((1, .45, .10), (1, .14, .32)), hand=-34, want=None, wings=None, legs=None, toes=(0, 0), lids=0., extra={}, fans=((0, 1), (0, 1)), folded=None, knee=(.30, .1, 1.)):
    """Angles in the world for neck and tail, sideways per joint; feet and wrists as places on the ground, left and right; fans: how high and how wide each standing wing's fan is held."""
    t = {'pelvis': nose_up(pitch)}; aims = {}
    if neck is not None: n, was = line(NECK, q['neck_up'], neck, pitch); t.update(n); t['head'] = nose_up((neck[-1] if head is None else head) - q['pitch'] - was)
    if neck is not None and np.any(neck_yaw): y = np.cumsum(np.broadcast_to(neck_yaw, 12)); aims.update({k: to_left(a) @ nose_up(b - c) for k, a, b, c in zip(NECK, y, neck, q['neck_up'])}); aims['head'] = to_left(y[-1]) @ nose_up((neck[-1] if head is None else head) - q['pitch'])
    if head_turn is not None: t['head'] = head_turn @ t['head']
    if tail is not None: n, _ = line(TAIL, q['tail_up'], tail, -pitch, -1); t.update(n)
    if tail is not None and np.any(tail_yaw): y = np.cumsum(np.broadcast_to(tail_yaw, 16)); aims.update({k: to_left(a) @ nose_up(c - b) for k, a, b, c in zip(TAIL, y, tail, q['tail_up'])})
    if jaw is not None: t['jaw'] = nose_up(q['jaw'] - jaw)
    if jaw is not None and 0 < jaw < 14: up = min(1., jaw / 3); t.update(tongue_1=nose_up(8 * up), tongue_2=nose_up(-5 * up), tongue_3=nose_up(-3 * up))      # the tongue fills a mouth that is only a little open
    if lids: t.update(blink(r, lids))
    both = lambda F, s: F if s == 'L' else {k[:-1] + 'R': S @ v @ S for k, v in F.items()}
    if want is not None and want != 'open': F = fingers(r, hand, want); t.update(F); t.update(both(F, 'R'))
    t.update(extra); M = r.pose(t, move=move)
    for i, side in enumerate('LR'):
        X = A((1 if side == 'L' else -1, 1, 1.)); Z = np.diag(X)
        if feet is not None:
            a, b, c = q['leg']; ball = A(feet[i], float) * X + r.tip[r.i('hind_foot_' + side)] - (0, r.sink, 0); ank = ball + (r.at('hind_foot_' + side) - r.tip[r.i('hind_foot_' + side)]); u, v, _ = reach(at(r, M, 'thigh_' + side), ank, a, b, A(knee, float) * X); aims.update({'thigh_' + side: u, 'lower_leg_' + side: v, 'hind_foot_' + side: ball - ank}); aims.update({f'toe{k}_{j}_{side}': nose_up(-toes[i] * j / 2) for k in (1, 2, 3, 4) for j in (1, 2, 3)})
        if legs is not None: aims.update({k + side: Z @ A(v, float) for k, v in zip(('thigh_', 'lower_leg_', 'hind_foot_'), legs)})
        if wings is not None: (u, n), (v, m) = wings; aims['wing_arm_' + side] = Z @ turned(r.dir('wing_arm_L'), A(u, float), n) @ Z; aims['wing_forearm_' + side] = Z @ turned(r.dir('wing_forearm_L'), A(v, float), m) @ Z
        if wrists is not None:
            w = A(wrists[i], float) * X; u, v, _ = reach(at(r, M, 'wing_arm_' + side), w, *q['arm'], A(elbow, float) * X); D = turned(r.dir('wing_forearm_L'), v * X, tops[1]); aims['wing_arm_' + side] = Z @ turned(r.dir('wing_arm_L'), u * X, over(u * X, v * X, tops[1]) if tops[0] is None else tops[0]) @ Z; aims['wing_forearm_' + side] = Z @ D @ Z; t.update(both(lay(r, hand, *folded[i]) if folded else fan(r, D, hand, *fans[i]), side))
    return r.pose(t, aims, move=move)


def stand(r, q):
    """On its wrists, the neck low and forward in an S, ready to strike; the left wrist and the right foot are ahead."""
    return build(r, q, 6, (0, .36, .05), neck=[-4, 6, 15, 18, 14, 5, -5, -11, -13, -11, -7, -4], head=-11, tail=[-25, -26, -23, -17, -10, -2, 5, 10, 13, 13, 11, 8, 4, 0, -4, -6], tail_yaw=-2.2, jaw=3, feet=((.05, 0, -.10), (.05, 0, .55)), wrists=((2.05, .26, 2.70), (1.95, .26, 1.70)), elbow=(.75, .12, -1))


def spread(r, q):
    """Sitting up on its hind legs with the wings open: a threat."""
    return build(r, q, 36, (0, -.12, .10), neck=[60, 68, 72, 68, 57, 42, 26, 12, 3, -2, -4, -4], head=-9, tail=[-34, -33, -29, -22, -14, -6, -1, 2, 4, 4, 3, 2, 0, 0, 0, 0], tail_yaw=2.6, jaw=20, feet=((.22, 0, .30), (.20, 0, -.20)), hand=0, want='open', wings=(((1, .92, -.22), (-.46, .52, -.72)), ((1, .62, .26), (-.36, .42, -.83))), extra=bow(r, 1.6))


def roar(r, q):
    """Roaring at somebody before it: the neck drawn up, the mouth wide open."""
    return build(r, q, 7, (0, .30, 0), neck=[34, 46, 52, 50, 40, 26, 10, -4, -12, -14, -11, -8], head=-13, tail=[-22, -21, -18, -13, -7, -2, 3, 6, 9, 10, 9, 6, 2, -1, -3, -3], tail_yaw=3.4, jaw=44, feet=((.10, 0, .05), (.08, 0, -.25)), wrists=((2.25, .26, 2.45), (2.20, .26, 2.15)), elbow=(.95, .22, -.8), fans=((6, 1.35), (6, 1.35)))


def glide(r, q):
    """Gliding: neck and tail long, legs laid back, the wings a little up and bowed."""
    return build(r, q, 2, (0, 1.6, 0), neck=[10, 12, 12, 9, 5, 1, -2, -4, -5, -5, -4, -3], head=-5, tail=[-4, -4, -3, -2, -1, 0, 1, 2, 2, 2, 1, 1, 0, 0, 0, 0], jaw=2, hand=0, want='open', legs=((.22, -.42, -.80), (.02, -.10, -1), (0, -.25, -1)), wings=(((1, .20, -.36), (-.18, 1, .06)), ((1, .10, .34), (-.08, 1, .03))), extra=bow(r, 2.4))


def walk(r, q):
    """On its wing wrists: the right wrist and the left foot carry, the left wrist swings forward."""
    return build(r, q, 7, (.10, .40, .15), neck=[0, 10, 17, 18, 12, 3, -6, -11, -12, -10, -6, -4], head=-10, neck_yaw=1.2, tail=[-19, -17, -14, -10, -6, -2, 2, 5, 7, 8, 7, 5, 2, 0, -1, -1], tail_yaw=1.8, jaw=4, feet=((.02, 0, -.55), (.02, .34, .75)), toes=(0, 26), wrists=((2.15, .74, 3.55), (1.95, .26, .95)), elbow=(.80, .15, -1), fans=((-6, .8), (2, 1.)))


def crouch(r, q):
    """Low on bent limbs, looking down at a person right before it."""
    return build(r, q, -2, (0, -.85, -.10), neck=[46, 58, 58, 46, 26, 2, -22, -42, -55, -60, -58, -52], head=-46, tail=[-8, -6, -3, 0, 2, 3, 3, 2, 1, 0, 0, 0, 0, 0, 0, 0], tail_yaw=3.2, jaw=9, feet=((.42, 0, .55), (.40, 0, .25)), wrists=((3.05, .26, 2.75), (3.00, .26, 2.35)), elbow=(.75, .55, -.9), fans=((-8, .9), (-8, .9)))


def lookback(r, q):
    """The neck turned back over the left shoulder."""
    return build(r, q, 4, (0, .32, .05), neck=[44, 56, 60, 54, 44, 32, 20, 10, 2, -4, -8, -10], neck_yaw=[7, 11, 14, 16, 17, 17, 17, 16, 14, 12, 9, 6], head=-10, tail=[-20, -18, -15, -11, -7, -3, 1, 4, 6, 7, 7, 5, 3, 1, 0, 0], tail_yaw=-3.0, jaw=5, feet=((.05, 0, .05), (.05, 0, .35)), wrists=((2.10, .26, 2.35), (2.05, .26, 1.95)), elbow=(.75, .12, -1))


AIR = dict(neck=[10, 12, 12, 9, 5, 1, -2, -4, -5, -5, -4, -3], head=-5, tail=[-4, -4, -3, -2, -1, 0, 1, 2, 2, 2, 1, 1, 0, 0, 0, 0], jaw=2, hand=0, want='open', legs=((.22, -.42, -.80), (.02, -.10, -1), (0, -.25, -1)))


def bow(r, deg, shape=(.6, 1., 1.2, 1.4), who=(1., 1., .9, .75)):
    """Every finger bends a little up (> 0) or down at each of its joints, out of the wing's plane: the outer joints most, the finger next to the body least. deg: a number, or something that says it for a finger and a joint."""
    t = {}
    for k in range(4):
        for j in range(4): d = r.dir(f'wing_finger{k+1}_{j+1}_L'); t[f'wing_finger{k+1}_{j+1}_L'] = turn(unit(np.cross(d, UP)), (deg(k, j) if callable(deg) else deg) * shape[j] * who[k])
    return {**t, **{k[:-1] + 'R': S @ m @ S for k, m in t.items()}}


DOWN = .58                                                                                # the part of a beat the way down takes: slow and heavy; the way up is quicker


def phase(s):
    """Where in the circle a beat is (0 the top, half round the bottom), for a time from 0 to 1. Even at the seam, so that a clip loops."""
    return 2 * np.pi * (s - (DOWN - .5) * (1 - np.cos(2 * np.pi * s)) / 1.93)


def beat(r, q, s, force=1.):
    """One beat of the wings. Down: the arm leads, the forearm follows, the front edge tips down, the air bends every finger up. Up: elbow and wrist draw in, the fingers close a little and trail, the skin hangs slack. The body sinks and lifts against it, the wave runs on through neck and tail, and the neck gives way so that the head stays quiet."""
    f = phase(s); co = lambda lag=0.: np.cos(f - np.radians(lag)); si = lambda lag=0.: np.sin(f - np.radians(lag)); rad = np.radians; up = max(0., -si(-6)) ** 1.6 * force; push = max(0., si(6)) ** 1.3 * force; F = force
    ea, ef = 10 + 35 * F * co(), 6 + 33 * F * co(24) - 13 * up; wa, wf = 15 + 8 * F * co() + 15 * up, -18 + 5 * F * co(20) - 24 * up; tilt = .05 + .16 * push - .10 * up
    def bone(e, w): e, w = rad(e), rad(w); return (np.cos(e) * np.cos(w), np.sin(e), -np.cos(e) * np.sin(w)), (-np.sin(e), np.cos(e), tilt)
    fa = ang(r.dir('wing_forearm_L')); close = A((1., .80, .60, .42)) * (3 + 31 * up); want = [[(ang(r.dir(f'wing_finger{k+1}_{j+1}_L')) - fa + 180) % 360 - 180 - close[k] * (1 + .10 * j) for j in range(4)] for k in range(4)]
    a, b = fingers(r, 0, want), bow(r, lambda k, j: F * (8.4 * si(8 + 13 * j + 7 * k) + 1.0) + 1.2 * (1 - F)); ex = {}      # the bend runs outwards along each finger, and from the front finger to the last
    for n, m in a.items(): m = m @ b[n] if n in b else m; ex[n] = m; ex[n[:-1] + 'R'] = S @ m @ S
    i, j = np.arange(12), np.arange(16); A_ = dict(AIR); A_.update(neck=A(AIR['neck']) + F * 5. * si(-8) + F * 3.2 * np.cos(f - rad(35 + 8 * i)) * (1 - i / 11.) ** .7, tail=A(AIR['tail'], float) + F * (1.6 + .30 * j) * np.cos(f - rad(60 + 17 * j)), legs=tuple(tuple(A(v) + (0, F * .05 * co(70 + 40 * n), 0)) for n, v in enumerate(AIR['legs'])))
    return build(r, q, 4 + 2.6 * F * co(50), (0, 1.65 - .55 * F * si(-8), 0), **A_, wings=(bone(ea, wa), bone(ef, wf)), extra=ex)


def filled(s, force=1.):
    """How far the air blows the wing's skin up between its bones, as a part of the width there: panel, along (0 the wrist, 1 the free edge). The free edge follows a little later."""
    f = phase(s); return lambda k, u: force * ((.135 if k < 3 else .085) * max(0., np.sin(f - np.radians(8 + 26 * u))) ** 1.2 - .035 * max(0., -np.sin(f - np.radians(20 + 30 * u))) ** 1.5) + .022


def top(r, q): return beat(r, q, 0.)
def bottom(r, q): return beat(r, q, DOWN)


def wind(pose):
    """What `wing.follow` is told about the skin in a pose."""
    if pose.startswith('beat_'): return dict(billow=filled(int(pose[5:]) / 100))
    return {'top': dict(billow=filled(0.)), 'bottom': dict(billow=filled(DOWN)), 'glide': dict(billow=.06), 'spread': dict(billow=.07), 'dive': dict(billow=.02), 'sleep': dict(slack=.28), 'fly': dict(billow=.05), 'flyfire': dict(billow=.05), 'divefire': dict(billow=.03), 'strike': dict(billow=.10), 'beaten': dict(slack=.62)}.get(pose, dict(slack=.50))


def __getattr__(name):
    """beat_25 is a quarter through a beat, and so on."""
    if name.startswith('beat_') and name[5:].isdigit(): return lambda r, q: beat(r, q, int(name[5:]) / 100)
    raise AttributeError(name)


def dive(r, q):
    """Falling head first into the fog: wings drawn in, neck and tail one line."""
    p = -58; R = nose_up(p); w = lambda *v: tuple(R @ A(v, float)); a = dict(AIR); a.update(neck=[p + k for k in (4, 6, 6, 5, 3, 1, 0, -1, -2, -2, -2, -1)], head=p - 2, tail=[-p + k for k in (0, 1, 2, 2, 1, 0, 0, -1, -1, -1, 0, 0, 0, 1, 1, 1)], hand=-14, legs=(w(.16, -.30, -.90), w(.02, -.02, -1), w(0, -.10, -1))); a['want'] = [[-158, -161, -165, -169], [-161, -164, -167, -170], [-164, -166, -168, -170], [-167, -168, -169, -170]]
    return build(r, q, p, (0, 9.0, 0), **a, wings=((w(.42, .30, -.86), w(-.10, 1, .30)), (w(.22, -.08, .97), w(-.04, 1, .08))))


def sleep(r, q):
    """Asleep, curled up: neck and tail lie round the same side, the wings folded along the flanks with their tips drawn in behind the rump, eyes shut. The left wing lies over the tail, so it is held a little higher."""
    d = lambda a: [[-180 + a - 2 * k + j for j in range(4)] for k in range(4)]
    return build(r, q, 0, (0, -1.72, 0), neck=[-16, -36, -50, -54, -46, -32, -18, -8, -3, 0, 0, 0], neck_yaw=[0, 2, 4, 7, 12, 17, 18, 18, 18, 17, 14, 12], head=-1, tail=[-16, -27, -26, -16, -7, -3, -2, -2.5, -2.5, -2.5, -2.5, -2.5, -2.5, -2, -2, -1], tail_yaw=[-5, -7, -9, -11, -12, -13, -13, -13, -13, -13, -13, -12, -12, -12, -12, -12], jaw=0, lids=1., feet=((.62, 0, .95), (.62, 0, .95)), knee=(.35, -.25, 1), wrists=((1.75, .24, 1.70), (1.75, .24, 1.75)), elbow=(.25, 0, -1), tops=((.86, .41, .28), (.95, .31, .06)), folded=((d(27), (5, -7, -12, -12)), (d(31), (5, -8, -12, -12))))


# ---- what she does in the world (the owner's design). kindle, fire_l, fire_r, trapped and beaten are proven in pictures; fly, flyfire, divefire, strike, ready and launch are first drafts for whoever makes the clips, not looked at yet

def kindle(r, q):
    """The breath before the fire: neck and head drawn back, the breast out, the mouth a crack open; the glow rises in the throat."""
    return build(r, q, 9, (0, .30, -.20), neck=[46, 60, 66, 60, 44, 20, -4, -22, -32, -34, -28, -22], head=-18, tail=[-22, -21, -18, -13, -7, -2, 3, 6, 9, 10, 9, 6, 2, -1, -3, -3], tail_yaw=2.2, jaw=13, feet=((.10, 0, .05), (.08, 0, -.25)), wrists=((2.25, .26, 2.35), (2.20, .26, 2.05)), elbow=(.95, .22, -.8), fans=((4, 1.2), (4, 1.2)))


def fire(r, q, side=0.):
    """Fire from a stand. side: 1 the head swept to the left, -1 to the right; the neck turns most in its middle and the tail swings against it."""
    return build(r, q, 5, (0, .30, .10), neck=[26, 36, 40, 36, 24, 8, -8, -18, -22, -20, -16, -12], head=-11, neck_yaw=side * A([2, 3, 4, 5, 6, 6, 6, 5, 4, 3, 2, 2.]), tail=[-22, -21, -18, -13, -7, -2, 3, 6, 9, 10, 9, 6, 2, -1, -3, -3], tail_yaw=-2.6 * side, jaw=36, feet=((.10, 0, .05), (.08, 0, -.25)), wrists=((2.35, .26, 2.55), (2.30, .26, 2.25)), elbow=(.95, .22, -.8), fans=((5, 1.25), (5, 1.25)))


def fire_l(r, q): return fire(r, q, 1.)
def fire_r(r, q): return fire(r, q, -1.)


FAST = dict(AIR, neck=[3, 4, 3, 1, -1, -3, -4, -4, -4, -3, -3, -2], head=-3, tail=[-3, -2, -1, 0, 0, 0, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0])


def fly(r, q, **more):
    """Fast and straight: neck stretched low and long, the wings swept back a little and almost flat."""
    return build(r, q, -1, (0, 1.6, 0), **{**FAST, **more}, wings=(((1, .12, -.50), (-.10, 1, .08)), ((1, .06, .16), (-.05, 1, .05))), extra=bow(r, 3.0))


def flyfire(r, q):
    """Fire in fast flight, ahead and down."""
    return fly(r, q, neck=[2, 2, 0, -3, -6, -9, -11, -12, -12, -11, -10, -9], head=-10, jaw=35)


def divefire(r, q):
    """Fire in a flatter dive: the wings half drawn in, the head on its aim."""
    p = -36; R = nose_up(p); w = lambda *v: tuple(R @ A(v, float)); a = dict(AIR); a.update(neck=[p + k for k in (7, 10, 10, 8, 5, 2, 0, -2, -3, -4, -4, -3)], head=p - 5, jaw=36, tail=[-p + k for k in (0, 2, 3, 3, 2, 1, 0, -1, -1, -1, 0, 0, 0, 1, 1, 1)], hand=-8, legs=(w(.16, -.30, -.90), w(.02, -.02, -1), w(0, -.10, -1))); a['want'] = [[-112, -116, -121, -127], [-122, -126, -131, -136], [-134, -138, -142, -146], [-148, -151, -154, -157]]
    return build(r, q, p, (0, 9.0, 0), **a, wings=((w(.72, .34, -.60), w(-.22, 1, .16)), (w(.62, .05, .78), w(-.08, 1, .10))), extra={})


def strike(r, q):
    """The end of a dive: the wings thrown open against the air, the hind legs swung forward, claws first."""
    toes = {f'toe{k}_{j}_{s}': nose_up((-14, -18, -24)[j - 1] if k < 4 else (30, 20, 16)[j - 1]) for k in (1, 2, 3, 4) for j in (1, 2, 3) for s in 'LR'}
    return build(r, q, 25, (0, 1.25, 0), neck=[40, 44, 38, 22, 2, -18, -34, -44, -48, -48, -46, -44], head=-42, tail=[-32, -34, -34, -32, -28, -24, -20, -16, -13, -11, -9, -7, -6, -5, -4, -4], tail_yaw=.8, jaw=24, hand=0, want='open', legs=((.26, -.50, .82), (.08, -.72, .69), (.02, -.34, .94)), wings=(((1, .82, -.24), (-.44, .56, -.68)), ((1, .50, .24), (-.34, .50, -.78))), extra={**bow(r, 6.0), **toes})


def ready(r, q):
    """Before the jump: low on bent limbs, all weight drawn back over them."""
    return build(r, q, -2, (0, -.92, -.35), neck=[14, 24, 32, 34, 28, 16, 4, -4, -5, -2, 3, 6], head=5, tail=[-6, -3, 0, 2, 4, 5, 5, 4, 3, 2, 1, 0, 0, 0, 0, 0], jaw=4, feet=((.28, 0, .35), (.28, 0, .35)), wrists=((2.45, .26, 1.95), (2.45, .26, 1.95)), elbow=(.85, .5, -.9), fans=((-4, .7), (-4, .7)))


def launch(r, q):
    """Off the ground: the hind legs have pushed, now the arms throw her up over the wrists; the wings open after that."""
    return build(r, q, 27, (0, .75, .55), neck=[38, 46, 48, 46, 41, 35, 29, 24, 20, 18, 16, 14], head=10, tail=[-32, -34, -33, -30, -26, -22, -18, -14, -11, -9, -7, -6, -5, -4, -4, -4], jaw=8, legs=((.20, -.62, -.76), (.06, -.50, -.86), (0, -.62, -.78)), wrists=((2.40, .26, 2.0), (2.40, .26, 2.0)), elbow=(.85, .1, -.9), fans=((9, .9), (9, .9)))


def trapped(r, q):
    """Caught: dragged low by the neck and the breast, the limbs braced wide against it, roaring."""
    return build(r, q, -7, (.12, -1.0, -.10), neck=[-24, -32, -28, -12, 10, 30, 40, 38, 26, 10, -4, -12], neck_yaw=[3, 5, 7, 8, 7, 3, -2, -6, -8, -7, -4, -2], head=-8, tail=[-2, 4, 10, 14, 15, 13, 9, 4, -2, -7, -10, -10, -7, -3, 0, 2], tail_yaw=[6, 8, 10, 10, 8, 4, 0, -5, -9, -11, -12, -12, -10, -8, -6, -4], jaw=41, feet=((.60, 0, .80), (.55, 0, -.45)), wrists=((3.30, .26, 2.75), (2.85, .26, 1.05)), elbow=(.9, .6, -.7), fans=((13, 1.4), (-2, 1.1)))


def beaten(r, q):
    """Beaten and spent: belly, neck and chin on the ground, wings slack; low enough for somebody to climb on from the forearm."""
    return build(r, q, 0, (0, -1.72, 0), neck=[-16, -36, -50, -54, -46, -32, -18, -8, -3, 0, 0, 0], neck_yaw=[0, 1, 2, 3, 4, 4, 3, 2, 0, -2, -3, -4], head=-1, tail=[-16, -27, -26, -16, -7, -3, -2, -2.5, -2.5, -2.5, -2.5, -2.5, -2.5, -2, -2, -1], tail_yaw=[1, 2, 3, 4, 4, 3, 2, 0, -2, -3, -4, -4, -4, -3, -3, -2], jaw=8, lids=.60, feet=((.80, 0, .95), (.85, 0, .30)), knee=(.55, -.2, 1), wrists=((4.95, .22, 1.75), (4.55, .22, .95)), elbow=(.15, -.30, -1), fans=((-21, .9), (-19, 1.0)))


HEAT = dict(kindle=5., fire=16., fire_l=16., fire_r=16., flyfire=16., divefire=16., roar=.9)      # how brightly the mask of the fire shines, for pictures; the jet itself comes above 10
