# SPDX-License-Identifier: MIT
"""Moves in the air that are more than one look going over into another: into the fast dive and out of it, one strong beat upward, off the ground out of a leap, and a blow taken in the air. Written in the controls of fly.py, part by part: the head knows first, the arm of the wing goes before its hand, the hind legs and the tail come last.
They are built like the clips of fly.py, so tail, mane and tack swing through them by their own weight; before the first picture the animal has flown on for a while in the look it comes from.
link.py knows them by name (`own`) and gives them out with its other links."""
import copy

import numpy as np

import fly

D, S, bump, mix = dict, fly.R.smooth, fly.R.bump, fly.mix
BEFORE = 1.5                                                       # seconds flown before the clip, for hair and tack
ARM, HAND = ('raise_', 'sweep', 'twist', 'fore_up', 'fore_twist', 'elbow'), ('wrist', 'hand_up', 'hand_twist', 'fan', 'fan_back', 'slat', 'bend', 'thumb')
HEAD = ('neck', 'neck_yaw', 'neck_roll', 'crest', 'head', 'head_yaw', 'head_roll', 'jaw', 'ear_l', 'ear_r', 'ear_l_yaw', 'ear_r_yaw')


def over(A, B, head, body, arm, fold, hand, trail, fore, hind, tail):
    """From look A to look B, each part by its own share."""
    q = copy.deepcopy(A); of = lambda k: arm if k in ARM else hand if k in HAND else fold if k == 'fold' else trail
    for k in fly.R.Trunk.FIELDS:
        setattr(q.b, k, mix(getattr(A.b, k), getattr(B.b, k), head if k in HEAD else body))
    q.tilt = fly.blend(A.tilt, B.tilt, body); q.L, q.R = ({k: mix(a.get(k, 0.), b.get(k, 0.), of(k)) for k in {*a, *b}} for a, b in ((A.L, B.L), (A.R, B.R)))
    q.legs = {k: fly.blend(A.legs[k], B.legs[k], fore if k[1] == 'f' else hind) for k in A.legs}; q.tail, q.swish, q.wind = mix(A.tail, B.tail, tail), mix(A.swish, B.swish, tail), mix(A.wind, B.wind, body); q.steady = None; return q


def tuck(t, turn, climb, a, b, end):
    """Out of the glide into the fast dive. A last breath of air under the wings lifts them a hand's breadth, then the arms draw in and the hands snap back along the flank; the neck reaches out, and the legs follow the fall late."""
    q = over(a(t), b(t - end), S(t, .02, .50), S(t, .10, .75), S(t, .16, .72), S(t, .20, .74), S(t, .30, .84), S(t, .24, .80), S(t, .14, .62), S(t, .26, .92), S(t, .20, .95)); up = bump(t, .0, .17, .20, .46); shut = bump(t, .60, .76, .78, .98)
    for W in (q.L, q.R):
        fly.add(W, raise_=6. * up - 2.5 * shut, sweep=-3. * up, bend=5. * up, trail=3. * up, thumb=5. * up, fold=.035 * shut, wrist=3. * shut)
    q.b.y += .010 * up - .014 * bump(t, .22, .46, .5, .9); q.b.neck += 4. * up; q.b.head -= 3. * up; q.b.pitch -= 1.4 * bump(t, .18, .42, .46, .9)
    for k, leg in q.legs.items():
        leg['fy'] += (.05 if k[1] == 'f' else .03) * bump(t, .1, .34, .36, .8)
    return q


def unfurl(t, turn, climb, a, b, end):
    """Out of the fast dive back into the glide. The head comes up and looks ahead, the arms open against the wind, the hands flick out, and then the whole weight hangs in the wings: the tips bend high, the body sinks between them, the legs swing forward, and it eases off."""
    q = over(a(t), b(t - end), S(t, .0, .46), S(t, .06, .80), S(t, .05, .58), S(t, .08, .64), S(t, .20, .78), S(t, .14, .74), S(t, .16, .86), S(t, .20, .98), S(t, .24, 1.10)); load = bump(t, .26, .62, .68, 1.24); late = bump(t, .36, .74, .80, 1.30); flick = bump(t, .10, .34, .38, .72)
    for W in (q.L, q.R):
        fly.add(W, raise_=9. * load, bend=13. * load, trail=7. * load, twist=5. * bump(t, .12, .42, .52, .96), hand_up=-7. * flick + 3. * load, slat=9. * flick, thumb=12. * bump(t, .16, .44, .58, 1.1), fan=.05 * load); W['slat'] = max(W['slat'], 0.)
    q.b.y -= .034 * late; q.b.pitch += 1.5 * load; q.b.chest += 1.6 * load; q.b.loin += 3. * late; q.b.neck += 7. * bump(t, .08, .44, .56, 1.15); q.b.head -= 5. * bump(t, .14, .50, .62, 1.2)
    for k, leg in q.legs.items():
        x = bump(t, .32, .70, .78, 1.32); leg['fy'] -= (.07 if k[1] == 'f' else .05) * x; leg['fz'] += (.03 if k[1] == 'f' else .11) * x; leg['curl'] -= 9 * x
    return q


AGAIN, FLAP = .84, fly.STATES['flap'][1] / fly.BEATS['flap']       # the next strong beat may follow so soon: this one is then where that one begins, so many of them are one long movement
BEAT = ((-1., .02 - 1 / FLAP), (0., .02), (.21, .275), (.38, .50), (.57, .735), (.86, 1.), (.92, 1 + .06 / FLAP), (3., 1 + 2.14 / FLAP))   # seconds -> where in a beat the wings are (stroke.py) in the one strong beat
PRESS = (.14, .62)                                                 # seconds in which its wings carry the body up: it comes on and dies away without an edge, and is at its strongest half way


def track(rows, t):
    """Through the rows (time, value) without a corner and without turning back; straight on before the first and after the last."""
    x, y = np.array(rows, float).T; h = np.diff(x); d = np.diff(y) / h; m = np.r_[d[0], [0. if a * b <= 0 else 3 * (g + k) / ((2 * k + g) / a + (k + 2 * g) / b) for a, b, g, k in zip(d, d[1:], h, h[1:])], d[-1]]
    if t <= x[0] or t >= x[-1]:
        i = 0 if t <= x[0] else -1; return float(y[i] + m[i] * (t - x[i]))
    i = int(np.searchsorted(x, t, 'right')) - 1; s = (t - x[i]) / h[i]; return float((2 * s**3 - 3 * s**2 + 1) * y[i] + (s**3 - 2 * s**2 + s) * h[i] * m[i] + (3 * s**2 - 2 * s**3) * y[i + 1] + (s**3 - s**2) * h[i] * m[i + 1])


def surge_up(t, turn, climb, a, b, end):
    """One strong beat upward, asked for by a key. It swells: the first picture has the wings level and on their way up, they are at the top after .21 s and go down in a third of a second, deeper than in any flapping, the wave running out to the tips;
    the body hangs back, then is carried past, the legs are dragged and drawn up on top, and the wings float up until the next beat, flapping or gliding takes over."""
    p = track(BEAT, t); q = b((p - 1) * FLAP); w = S(t, -.04, .20) * (1 - S(t, .52, end + .02)); begun = S(t, -.12, .13); shut = mix(.55, 1., S(t, .32, .56)); push = bump(t, .12, .36, .42, .72); top = bump(t, .50, .82, .88, end + .55); W0 = fly.stroke.STILL
    for W in (q.L, q.R):                                           # it begins half way between open wings and wings that come up from the last beat: both are near, whichever it follows
        for k, g in dict(raise_=.24, fore_up=.20, bend=.40, hand_up=.15, trail=.45, twist=.35, sweep=.45).items():
            W[k] = W0.get(k, 0.) + (W[k] - W0.get(k, 0.)) * (1 + g * w)
        for k in W:
            W[k] = W0.get(k, 0.) + (W[k] - W0.get(k, 0.)) * begun * (shut if k in ('fold', 'wrist') else 1.)
        fly.add(W, fan=.05 * push, thumb=8. * push, sweep=-4. * push, twist=-3. * push)
    q.b.y += -.045 * push + .055 * top; q.b.z -= .02 * push; q.b.pitch += 2.2 * push - 1.6 * top; q.b.chest += 3. * push - 1.2 * top; q.b.loin += -4.6 * push + 4.5 * top
    q.b.neck += -8. * bump(t, .08, .34, .46, .80) + 6. * top; q.b.head += 7. * bump(t, .08, .34, .46, .80) - 5. * top; q.b.crest += 3. * top; q.steady = None
    for k, leg in q.legs.items():
        f = k[1] == 'f'; drag, tuck = bump(t, .16, .46, .54, .92), bump(t, .56, .92, 1.0, end + .70); leg['fy'] += (-.10 if f else -.15) * drag + (.05 if f else .07) * tuck; leg['fz'] += (-.05 if f else -.16) * drag + (.03 if f else .06) * tuck; leg['curl'] += (-14 if f else -10) * drag + 9 * tuck
    q.tail += 9. * bump(t, .18, .46, .54, 1.0) - 10. * top; q.wind += 6. * push; return q


def hit_air(t, turn, climb, a, b, end):
    """Struck in the air, for a moment only. The blow drives it down and to the right: the head flies up and round to where it hurts, the right wing gives way, the legs strike out each in its own moment; then both wings catch it
    with one deep beat, the right one late, and it shakes the blow off into flapping. The blow is there before the first picture, so that the fade into the clip is the blow; what follows it flows like every other beat."""
    beat = ((-1., .20 - 1 / FLAP), (0., .20), (.13, .285), (.25, .36), (.40, .52), (.60, .735), (1., 1.), (1.07, 1 + .07 / FLAP), (3., 1 + 2. / FLAP))      # seconds -> where in a beat the wings are, as in BEAT
    late = .055 * (1 - S(t, .56, end)); q = b((track(beat, t) - 1) * FLAP); q.R = b((track(beat, t - late) - 1) * FLAP).R
    blow, give, back = bump(t, -.03, .09, .13, .42), bump(t, -.03, .12, .18, .48), bump(t, .20, .50, .60, 1.04); w = S(t, .04, .30) * (1 - S(t, .58, end)); W0 = fly.stroke.STILL
    for W, g in ((q.L, .22), (q.R, .30)):                          # the catching beat is deeper than those of flapping
        for k in ('raise_', 'fore_up', 'bend', 'trail', 'twist'):
            W[k] = W0.get(k, 0.) + (W[k] - W0.get(k, 0.)) * (1 + g * w)
    fly.add(q.R, raise_=-22. * give, sweep=-7. * give, fold=.10 * give, wrist=16. * give, hand_up=-6. * give, twist=-7. * give, trail=-4. * give); fly.add(q.L, raise_=(3. - 11. * max(turn, 0.)) * blow, sweep=(3. + 8. * max(turn, 0.)) * blow, bend=5. * blow, fan=.05 * back); fly.add(q.R, fan=.06 * back, thumb=7. * back)
    for W in (q.L, q.R):
        W['fold'] = min(max(W.get('fold', 0.), 0.), 1.); W['wrist'] = max(W.get('wrist', 0.), 0.); fly.add(W, thumb=6. * back)
    B = q.b; B.y += -.085 * blow + .040 * back; B.z -= .030 * blow; B.roll += 12. * blow - 4.5 * back; B.pitch += 5.5 * blow - 3.2 * back
    B.chest += 3.0 * blow - 2.6 * back; B.loin += 6. * blow - 5. * back; B.chest_yaw += -2.5 * blow; B.loin_yaw += 4. * blow
    head, shake = bump(t, -.02, .13, .19, .46), bump(t, .34, .58, .68, 1.10); wag = np.sin(2 * np.pi * (t - .36) / .30)
    B.neck += 24. * head - 9. * back; B.head += 5. * head - 4. * back; B.crest += 3. * head; B.neck_yaw += -17. * head * (1 - max(turn, 0.)); B.head_yaw += -15. * head; B.head_roll += 7. * head + 4. * shake * wag; B.neck_roll += 3. * shake * wag; B.jaw += 15. * head
    B.ear_l += 26. * max(head, back * .8); B.ear_r += 26. * max(head, back * .8); q.steady = None
    for k, leg in q.legs.items():                                  # each strikes out in its own moment
        f = k[1] == 'f'; n = dict(lf=0., rf=.05, lh=.07, rh=.02)[k]; kick, draw = bump(t, .0 + n, .13 + n, .18 + n, .42 + n), bump(t, .26 + n, .52 + n, .62 + n, 1.06)
        leg['fy'] += (.10 if f else -.09) * kick + (.03 if f else .06) * draw; leg['fz'] += (.13 if f else -.20) * kick + (-.03 if f else .10) * draw; leg['curl'] += (-20 if f else -16) * kick + (12 if f else 10) * draw
    q.tail += -20. * blow + 7. * back; q.swish += 26. * bump(t, .04, .20, .28, .62) - 14. * bump(t, .40, .64, .72, 1.12); return q


LEAPT, LATE = .20, .02                                             # seconds of the horse's leap that are over when this takes it on; how much later than in surge_up the first beat comes


def leap_fly(rig, x, y, b, share, seconds):
    """Out of the horse's own leap into the air: trunk and legs come from its clip and go over into flying, while the wings, half open in the leap, are thrown up and the first strong beat goes under it before it would come down. (frames, tilts)"""
    import blend, ground, wing
    J, L = ground.ready(['leap' + fly.SIDE[x]])['leap' + fly.SIDE[x]]; g = blend.Graph(()); frames, _, looks = build(rig, lambda t: surge_up(t - LATE, float(x), float(y), None, b, BEAT[5][0]), seconds); order = [J.index(j) for j in g.names]; k = g.names.index('root'); out, tilts = [], []
    for i, (f, q) in enumerate(zip(frames, looks)):
        t = i / fly.FPS; w = share(t); A = L[min(i + round(LEAPT * fly.FPS), len(L) - 1)][order]; B = np.linalg.inv(fly.tilt_of(q)) @ np.array([f[j] for j in g.names]); B[k] = np.eye(4); m = g.moves(blend.fade(*(tuple(z[0] for z in g.local((M @ g.rest)[None])) for M in (A, B)), w))
        open_ = ground.smooth(ground.OPEN['leap'], t + LEAPT); v = S(t, .0, .20); m.update(wing.pose(*(fly.blend(open_, c, v) for c in (q.L, q.R)), body=m['spine_006'])); a = fly.R.about(fly.R.PIVOT, fly.R.euler(q.tilt['pitch'] * w, 0., q.tilt['roll'] * w)); a[1, 3] = 0.; m = {j: a @ X for j, X in m.items()}; m['root'] = a; out.append(m); tilts.append(a)
    return out, tilts


def build(rig, make, seconds):
    """make(t) -> the look at time t, also before 0. (frames, tilts, looks)"""
    n, early = round(seconds * fly.FPS), round(BEFORE * fly.FPS); looks = [make((i - early) / fly.FPS) for i in range(early + n + 1)]; frames = fly.shapes(rig, looks, False); tilts = [fly.tilt_of(q) for q in looks]; return [{j: M @ X for j, X in f.items()} for f, M in zip(frames, tilts)][early:], tilts[early:], looks[early:]


# ------------------------------------------------------------------------------------------------------------------------- the roll
ROLLS, ROUND, OVER = dict(roll_left=-1, roll_right=1), .80, 1.35     # clip -> side; seconds in which the mod turns the body once round; the clip's length
DRAWN = D(fly.stroke.STILL, fold=.84, raise_=15., sweep=4., twist=4., fore_up=9., hand_up=3., wrist=8., fan=.34, fan_back=9., bend=5., trail=0., thumb=0.)
TUCKED = D(lf=D(fy=.93, fz=.17, r=2.0, curl=86, blade=3), rf=D(fy=.95, fz=.10, r=2.0, curl=90, blade=1), lh=D(fy=.70, fz=-.42, curl=66), rh=D(fy=.74, fz=-.32, curl=72))


def roll(t, s, a):
    """Once round the long axis to the side s (1: right), out of the glide and into it. The turning itself is not in here, the mod orders it. The wing on the outside presses and the other one lifts: that throws the body round. Then both are drawn in and the legs pulled up, as a skater does;
    three quarters round the wings open again, now the other one presses, and the turning is caught."""
    q = a(t); w = S(t, .02, .22) * (1 - S(t, .46, .92)); throw, catch = bump(t, .0, .10, .14, .30), bump(t, .46, .68, .74, 1.12); b = q.b
    for V, side in ((q.L, 1), (q.R, -1)):
        o = s * side; V.update(fly.blend(V, DRAWN, w)); fly.add(V, raise_=o * (-24. * throw + 17. * catch) + 4. * catch, twist=o * (-8. * throw + 9. * catch), bend=(10. if o > 0 else -3.) * throw + (4. if o > 0 else 15.) * catch, sweep=-3. * catch, trail=5. * catch, thumb=9. * catch, fan=.05 * catch, fold=.03 * w * o); V['fold'] = min(max(V['fold'], 0.), 1.)
    lead, hold = bump(t, .0, .16, .24, .56), bump(t, .50, .70, .76, 1.10)      # the head goes first, and is level again first
    b.neck_roll += s * (15. * lead + 11. * hold); b.head_roll += s * (13. * lead + 10. * hold); b.neck_yaw += -s * 7. * lead; b.head_yaw += -s * 8. * lead; b.chest_yaw += -s * 2.5 * lead; b.loin_yaw += s * 3.5 * lead
    b.neck += -9. * w + 5. * hold; b.head += 11. * w - 4. * hold; b.crest += 2. * w; b.loin += 7. * w; b.chest += -1.5 * w; b.y += -.020 * w + .016 * throw - .030 * hold
    for k in q.legs:
        v = S(t, .0 if k[1] == 'f' else .05, .24 if k[1] == 'f' else .30) * (1 - S(t, .50, .98 if k[1] == 'f' else 1.10)); q.legs[k] = fly.blend(q.legs[k], TUCKED[k], v); q.legs[k]['fx'] = q.legs[k].get('fx', 0.) - s * .05 * throw
    q.swish += -s * (30. * lead - 24. * bump(t, .40, .66, .74, 1.15)); q.tail += 10. * w - 6. * hold; q.wind += 7. * w; q.steady = None; return q


def rolls(names):
    """{clip: (joint names, moves, tilt)}, kept in the scratch folder like the others. There is no lean in them."""
    import hashlib, inspect, os
    k = hashlib.sha256(repr((OVER, ROLLS, DRAWN, TUCKED, fly.key('glide'), [inspect.getsource(f) for f in (roll, build)])).encode()).hexdigest()[:12]; out = {}
    for n in names:
        f = os.path.join(fly.KEEP, f'{n}.npz')
        if not os.path.exists(f) or str(np.load(f)['key']) != k:
            rig = fly.rig(); T = fly.STATES['glide'][1]; level = lambda t: (lambda q: (q.tilt.update(pitch=0., roll=0., yaw=0., lift=0.), q)[1])(fly.glide(t % T, T, 0., 0.)); F, tilt, _ = build(rig, lambda t: roll(t, ROLLS[n], level), OVER); np.savez(f + f'.{os.getpid()}.part.npz', key=k, names=rig.names, M=np.array([[g[j] for j in rig.names] for g in F]), tilt=np.array(tilt)); os.replace(f + f'.{os.getpid()}.part.npz', f)
        z = np.load(f); out[n] = ([str(x) for x in z['names']], z['M'], z['tilt'])
    return out
