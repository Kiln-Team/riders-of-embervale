# SPDX-License-Identifier: MIT
"""The bolt thrower at a post of the trap: thrower.py paint | model | clips | wire. By the smith of the posts: dark wood in black iron, bronze where it turns, one crescent as the posts carry it, a little of the Ancients' blue.
It stands on the ground in the axis it turns about; the bolt lies along +z, PIVOT over the ground. What turns: `turn` (base, drum, cranks, grips, lantern), in it `tilt` (stock, bow, slider, breech). The player's hands hold on to what doesn't tilt, so they stay where they are however high it aims."""
from forge import *
import chain as C

SIZE = (4096, 2048); PIVOT = A((0, 1.30, 0.)); PX = 700.
GRIP, CRANK, ARM = A((.36, 1.20, -1.00)), A((.37, 1.02, -.86)), .15          # where a hand holds on, where the crank turns, how long it is; the left ones are the same with -x
REST, DRAWN, TAIL = .62, -.23, -.25          # the slider: string slack, string drawn; and where the bolt's tail lies all the while
DRUM = A((0, .80, .60)); SLIDE = PIVOT + (0, .085, REST); TIP = A((1.30, 1.40, .60)); BLOCK = .98
LIMB = [(.30, 1.295, .98), (.52, 1.30, 1.055), (.82, 1.32, 1.05), (1.08, 1.35, .90), (1.24, 1.38, .70), (1.31, 1.405, .585)]; ELBOW = (.36, .70)          # along the arm of the bow: where it bends besides at its foot
# name, what it hangs on, where it turns about (metres, as it stands, looking ahead). `heading` and `aim` have only the two angles from outside; what shakes or sinks of it is `turn` and `tilt`. `coil`: the chain on the drum, that gets thinner as it runs out
JOINTS = [('root', None, (0, 0, 0)), ('heading', 'root', (0, 0, 0)), ('turn', 'heading', (0, 0, 0)), ('drum', 'turn', DRUM), ('coil', 'drum', DRUM), ('feed', 'turn', (0, 1.0, .3)), ('crank_r', 'turn', CRANK), ('crank_l', 'turn', CRANK * (-1, 1, 1)), ('ratchet', 'turn', (.40, 1.30, 0)), ('grip_r', 'turn', GRIP - (0, .16, .02)), ('grip_l', 'turn', (GRIP - (0, .16, .02)) * (-1, 1, 1)), ('mast', 'turn', (-.36, .98, -.30)), ('lantern', 'mast', (-.44, 2.44, .10)), ('flame', 'lantern', (-.44, 2.235, .10)),
          ('aim', 'turn', PIVOT), ('tilt', 'aim', PIVOT), ('roller', 'tilt', PIVOT + (0, -.105, 1.25)), ('slider', 'tilt', SLIDE), ('embers', 'tilt', PIVOT)]
_at, _way, _ = along(LIMB)
for _s, _x in (('r', 1), ('l', -1)): JOINTS += [(f'bow_{_s}1', 'tilt', A(LIMB[0]) * (_x, 1, 1)), (f'bow_{_s}2', f'bow_{_s}1', _at(A(ELBOW[0])) * (_x, 1, 1)), (f'bow_{_s}3', f'bow_{_s}2', _at(A(ELBOW[1])) * (_x, 1, 1)), (f'tip_{_s}', f'bow_{_s}3', TIP * (_x, 1, 1))]
JOINTS = [(n, u, A(p, float)) for n, u, p in JOINTS]; J = {n: i for i, (n, *_) in enumerate(JOINTS)}; PLACE = {n: p for n, _, p in JOINTS}
def joints(): return [(n, u, p - (PLACE[u] if u else 0), I3) for n, u, p in JOINTS]


# ------------------------------------------------------------------------------------------------------------------ the pieces
UP, SIDE, AHEAD = I3[1], I3[0], I3[2]; X_ = A([[0, 1, 0], [-1, 0, 0], [0, 0, 1.]]); Z_ = A([[1, 0, 0], [0, 0, -1], [0, 1, 0.]])          # what is turned round y laid along x, along z
def rope_round(f, a, b, thick, hand=1):
    """Rope wound round a beam from a to b (0..1 of it), turn beside turn."""
    def g(U, V): v = a + (b - a) * V; s = v * f.long; q = ((s / (2 * thick) - hand * U) % 1) * 2 - 1; P = f(U, v); c = f(U * 0 + .125, v) * .5 + f(U * 0 + .625, v) * .5; o = P - c; end = sm(np.minimum(V, 1 - V) * (b - a) * f.long, 0, thick); return P + unit(o) * ((thick * (.45 + 1.05 * np.sqrt(np.maximum(1 - q * q, 0))) + .001) * end - .002 * (1 - end))[..., None]
    g.long = (b - a) * f.long; g.pitch = 2 * thick; g.hand = hand; return g


def pieces():
    out = []; g = np.random.default_rng(8); S4 = square_u(); round_u = lambda a, b, c, d: [None if k is None else n_(k) for k in (a, b, c, d)]
    def add(name, what, f, joint, u, v, at=PIVOT * 0, R=I3, **more): out.append(piece(name, what, f, None, u, v, at=[(J[joint], R, at)] if not isinstance(at, list) else [(J[joint], r, x) for r, x in at], **{'bend': 40, **more}))
    def both(name, what, f, joint, u, v, **more):          # and the same on the left
        two = joint if isinstance(joint, tuple) else (joint, joint); add(name, what, f, two[0], u, v, **more); m = {**more, 'sheet': more.get('sheet', name)}; at = m.pop('at', PIVOT * 0); at = [(r, A(x) * (-1, 1, 1)) for r, x in at] if isinstance(at, list) else A(at) * (-1, 1, 1); assert 'R' not in m
        if 'skin' in m: m['skin'] = m.pop('skin_l')
        add(name + '_l', what, mirrored(f), two[1], u, v, at=at, **m)
    def turned_x(name, what, P, joint, at, sides=0, u=(20, 14, 9, 6), eps=(0, .009, .03, .09), flat=None, **more):          # a wheel, its outline (r, x), x outwards; on both sides
        f = spun(P, sides, flat); two = joint if isinstance(joint, tuple) else (joint, joint); u = flats_u(sides) if sides else round_u(*u); h = lambda U, V, f=f: f(U, V) @ A([[0, -1., 0], [1, 0, 0], [0, 0, 1]]) * (1, 1, 1); h.__dict__.update(f.__dict__); add(name, what, h, two[0], u, rows(f, eps), at=at, **more); add(name + '_l', what, mirrored(h), two[1], u, rows(f, eps), at=A(at) * (-1, 1, 1), sheet=more.get('sheet', name), **{k: v for k, v in more.items() if k != 'sheet'})

    # ---- the foot: six-sided, with claws into the ground
    f = spun(bevel([(.70, -.30), (.70, .055), (.655, .10), (.565, .215), (.535, .235), (.535, .30), (.505, .345), (.40, .36), (.345, .33), (.335, -.02)], .010), 6, lambda r, y: sm(r, .52, .56)); add('foot', 'celest', f, 'root', flats_u(6)[:1] + [n_(12), n_(6), n_(6)], rows(f), out=lambda m: m - np.c_[unit(m * (1, 0, 1)) * .44, 0 * m[:, 0]][:, :3] - A((0, .02, 0)), bend=30, fine=.62)
    f = spun([(.578, .200), (.592, .206), (.597, .222), (.592, .238), (.560, .246)], 6); add('foot_rim', 'bronze', f, 'root', flats_u(6), rows(f, (0, .02, .05, None)), bend=30)
    P = lambda a: [A((np.cos(a) * r, y, np.sin(a) * r)) for r, y in ((.50, .15), (.72, .275), (.93, .265), (1.07, .13), (1.13, -.05), (1.14, -.26))]
    claw = beam([A((r, y, 0.)) for r, y in ((.50, .15), (.72, .275), (.93, .265), (1.07, .13), (1.13, -.05), (1.14, -.26))], line((0, .078), (.3, .070), (.7, .046), (1, .010)), line((0, .070), (.3, .062), (.7, .042), (1, .009)), AHEAD, 4.); ways = [np.radians(a) for a in (30, 90, 150, 210, 270, 330)]
    add('claw', 'iron', claw, 'root', [n_(14), n_(8), n_(6), n_(4)], rims(claw, (14, 7, 4, 3)), at=[(ry(a), (0, 0, 0)) for a in ways], bend=60); c_ = beam([A((r, y, 0.)) for r, y in ((.735, .262), (.80, .287))], .088, .080, AHEAD, 4., .012); add('claw_ring', 'bronze', c_, 'root', [n_(14), n_(8), n_(6), None], rims(c_, (1, 1, 1, None)), at=[(ry(a), (0, 0, 0)) for a in ways], bend=60)
    boss = spun([(.060, -.02), (.060, .008), (.052, .016), (.040, .012), (.034, .012), (.026, .026), (.010, .034), (0, .035)]); w6 = [ry(a) @ rz(-np.radians(52)) for a in [np.radians(k) for k in (0, 60, 120, 180, 240, 300)]]
    add('boss', 'bronze', boss, 'root', round_u(16, 10, 6, None), rows(boss, (0, .01, .03, None)), at=[(R, R @ A((0, 0, 0)) + ry(np.radians(k)) @ A((.528, .158, 0))) for R, k in zip(w6, (0, 60, 120, 180, 240, 300))], fine=1.3)

    # ---- what turns: a toothed ring, four legs, the ties between them
    f = spun(bevel([(.36, .335), (.36, .475), (.535, .475), (.545, .45), (.545, .365), (.50, .350)], .008)); add('ring', 'iron', f, 'turn', round_u(40, 26, 14, 8), rows(f), out=lambda m: m - unit(m * (1, 0, 1)) * .45 - A((0, .41, 0)), fine=.75)
    tooth = beam([(.535, .41, 0), (.585, .41, 0)], .022, .030, AHEAD, 8., .008); add('tooth', 'iron', tooth, 'turn', [S4[1], S4[2], None, None], [L(0, .8, .84, 1), L(0, .8, 1), None, None], at=[(ry(a), (0, 0, 0)) for a in TAU * np.arange(32) / 32], bend=30, fine=3.)
    for k, z in (('fore', 1), ('hind', -1)):
        leg = beam([(.315, .47, .33 * z), (.29, .85, .20 * z), (.285, 1.29, .045 * z)], .056, .046, AHEAD, 9., .008); both(f'leg_{k}', 'wood', leg, 'turn', S4, rims(leg, (5, 3, 1, 1)), bend=30); shoe = beam([(.3155, .455, .334 * z), (.312, .60, .292 * z)], .066, .056, AHEAD, 9., .010); both(f'shoe_{k}', 'iron', shoe, 'turn', S4, rims(shoe, (1, 1, 1, None)), bend=30)
        band = beam([(.2935, .82, .211 * z), (.2905, .885, .186 * z)], .064, .054, AHEAD, 9., .008); both(f'leg_band_{k}', 'iron', band, 'turn', S4, rims(band, (1, 1, None, None)), bend=30); w = rope_round(leg, .60, .78, .0085, z); both(f'leg_rope_{k}', 'rope', w, 'turn', round_u(20, 10, 6, None), [n_(56), n_(12), n_(3), None], bend=50, fine=1.2)
        rivet = spun([(.013, -.004), (.013, .004), (.009, .010), (0, .012)]); both(f'rivet_{k}', 'iron', lambda U, V, r=rivet: r(U, V) @ X_.T @ A([[1, 0, 0], [0, 1, 0], [0, 0, 1.]]), 'turn', round_u(8, 5, None, None), [rows(rivet, (0,))[0], L(0, .5, 1), None, None], at=[(I3, A(p)) for p in ((.369, .505, .345 * z), (.366, .565, .335 * z), (.346, .852, .20 * z))], sheet='rivet')
    tie = beam([(-.31, .60, .30), (.31, .60, .30)], .026, .026, UP, 8.); add('tie', 'iron', tie, 'turn', S4, rims(tie, (2, 1, 1, 1)), bend=30)
    turned_x('hub', 'iron', bevel([(.055, .225), (.105, .235), (.125, .250), (.125, .345), (.105, .360), (.058, .366), (.050, .405), (0, .412)], .007), 'turn', PIVOT, u=(26, 16, 10, 6)); turned_x('hub_ring', 'bronze', [(.124, .278), (.137, .283), (.141, .298), (.137, .313), (.124, .318)], 'turn', PIVOT, u=(26, 16, 10, 6), eps=(0, .012, .03, None))
    f = spun(bevel([(.052, -.018), (.150, -.018), (.150, .018), (.052, .018)], .004)); m = lambda U, V, f=f: f(U, V) * np.stack([1 + 0 * U] * 3, -1)          # the ratchet: teeth like a saw's
    def ratchet(U, V, f=f): P = f(U, V); r = np.hypot(P[..., 0], P[..., 2]); q = (U * 16) % 1; k = np.where(r > .12, 1 - .17 * q, 1.); return np.stack([P[..., 0] * k, P[..., 1], P[..., 2] * k], -1) @ A([[0, -1., 0], [1, 0, 0], [0, 0, 1]])
    add('ratchet', 'bronze', ratchet, 'ratchet', [np.unique(np.r_[np.arange(17) / 16, np.arange(16) / 16 + .0605]), np.unique(np.r_[np.arange(17) / 16, np.arange(16) / 16 + .0605]), n_(12), n_(6)], rows(f, (0, .008, .02, .05)), at=PLACE['ratchet'] * (0, 1, 1) + (.385, 0, 0), bend=25)
    pawl = beam([(.385, 1.50, -.02), (.385, 1.475, -.075), (.385, 1.415, -.105)], .016, .012, SIDE, 5.); add('pawl', 'iron', pawl, 'turn', [n_(8), n_(6), None, None], rims(pawl, (4, 2, None, None)))

    # ---- the player's side: two arms back from the hind legs, a crank and a grip on each
    arm = beam([(.325, .86, -.17), (.355, .90, -.42), (.366, .965, -.70), (.366, 1.03, -.90), (.360, 1.105, -1.01), (.360, 1.17, -1.03)], line((0, .040), (.4, .032), (1, .021)), line((0, .030), (.4, .024), (1, .019)), UP, 5.); both('arm', 'iron', arm, 'turn', [n_(14), n_(8), n_(6), n_(4)], rims(arm, (16, 8, 4, 2)), bend=50)
    grip = beam([(.360, 1.075, -.985), (.360, 1.14, -1.015), (.359, 1.21, -1.010), (.357, 1.275, -.985)], .0225, .0225, SIDE, 2.); both('grip', 'leather', rope_round(grip, .06, .92, .0075), ('grip_r', 'grip_l'), round_u(18, 10, 6, 4), [n_(60), n_(14), n_(3), n_(1)], bend=60, fine=2.2); knob = spun([(.012, -.030), (.024, -.024), (.028, -.012), (.031, .002), (.026, .018), (.012, .028), (0, .030)]); both('knob', 'bronze', knob, ('grip_r', 'grip_l'), round_u(14, 8, 6, None), rows(knob, (0, .012, .03, None)), at=A((.356, 1.292, -.977)), bend=60, fine=1.6)
    turned_x('crank_hub', 'bronze', bevel([(.040, -.045), (.058, -.040), (.058, .012), (.046, .022), (.030, .030), (.022, .052), (0, .056)], .004), ('crank_r', 'crank_l'), CRANK, u=(18, 10, 6, 5), fine=1.4)
    for k, a in enumerate((0, TAU / 3, 2 * TAU / 3)): sp = beam([(.030, 0, 0), (.036, ARM * .55, .012), (.034, ARM, 0)], line((0, .017), (.6, .011), (1, .015)), .009, AHEAD, 5.); R = rx(a); both(f'spoke_{k}', 'iron', lambda U, V, sp=sp, R=R: sp(U, V) @ R.T, ('crank_r', 'crank_l'), [n_(8), n_(6), n_(4), None], rims(sp, (4, 2, 1, None)), at=CRANK, sheet='spoke', bend=50)
    wheel = spun([(ARM - .012, -.012), (ARM + .010, -.013), (ARM + .016, 0), (ARM + .010, .013), (ARM - .012, .012), (ARM - .017, 0), (ARM - .012, -.012)]); turned_x('wheel', 'iron', [(r, y + .034) for r, y in ((ARM - .012, -.012), (ARM + .010, -.013), (ARM + .016, 0), (ARM + .010, .013), (ARM - .012, .012), (ARM - .017, 0), (ARM - .012, -.012))], ('crank_r', 'crank_l'), CRANK, u=(36, 22, 12, 8), eps=(0, .01, .02, .03), out=lambda m: m - unit(m * (0, 1, 1)) * ARM - A((.034, 0, 0)) * np.sign(m[:, :1]), bend=70)
    turned_x('handle', 'wood', [(.010, .030), (.0165, .046), (.0190, .070), (.0205, .105), (.0195, .140), (.0165, .160), (.008, .168), (0, .169)], ('crank_r', 'crank_l'), CRANK + (0, ARM, 0), u=(14, 9, 6, 4), eps=(0, .02, .05, .09), bend=60, fine=1.8)

    # ---- the drum before it, with the chain on it; the chain's way up to the breech
    f = spun(bevel([(.055, -.300), (.276, -.292), (.288, -.285), (.288, -.262), (.276, -.255), (.125, -.245), (.105, -.23), (.105, .23), (.125, .245), (.276, .255), (.288, .262), (.288, .285), (.276, .292), (.055, .300)], .005)); add('drum', 'iron', lambda U, V, f=f: f(U, V) @ X_.T, 'drum', round_u(34, 20, 12, 7), rows(f), at=DRUM, out=lambda m: np.c_[m[:, 0] * 0 + np.sign(m[:, 0]) * (np.abs(m[:, 0]) - .273) * (np.hypot(m[:, 1], m[:, 2]) > .13), m[:, 1:] * np.where(np.hypot(m[:, 1], m[:, 2]) > .13, .25, 1.)[:, None]])
    turned_x('drum_ring', 'bronze', [(.288, .256), (.299, .259), (.303, .2735), (.299, .288), (.288, .291)], 'drum', DRUM, u=(34, 20, 12, None), eps=(0, .01, .02, None)); turned_x('drum_boss', 'bronze', [(.092, .292), (.092, .306), (.080, .316), (.060, .318), (.052, .330), (0, .334)], 'drum', DRUM, u=(20, 12, 8, None), eps=(0, .012, .03, None))
    holes = spun([(.030, -.003), (.030, .004), (.024, .007), (.018, .003), (0, .002)]); both('drum_nut', 'bronze', lambda U, V: holes(U, V) @ X_.T, 'drum', round_u(10, 6, None, None), [holes.rows, L(0, .5, 1), None, None], at=[(I3, DRUM + (.292, .19 * np.cos(a), .19 * np.sin(a))) for a in TAU * np.arange(6) / 6])
    chain_u, chain_v = [n_(6), n_(5), n_(4), None], None; Q = {p['name']: p for p in C.pieces() if p['what'] in ('link', 'stud')}; vv = Q['link_0']['v'][1:] + [None]; places = {k: [] for k in range(4)}; studs = []
    per, across_, n = 9, .150, 21          # nine links go round once: so beside a link that lies flat there is always one that stands
    for i in range(n): a = TAU * (i + .5) / per; x = -across_ + 2 * across_ * i / (n - 1); c_, s_ = np.cos(a), np.sin(a); T = unit(A((2 * across_ / n / .151, -s_, c_))); o = A((0, c_, s_)); b = np.cross(o, T); R = np.stack([b, np.cross(T, b), T], 1) @ rz(np.radians(90 * (i % 2) + g.uniform(-9, 9))); at = (J['coil'], R, DRUM + A((x, 0, 0)) + o * .214); places[i % 4].append(at); studs.append(at)
    way, d, long_ = along([(.10, 1.01, .66), (.05, 1.045, .46), (.0, 1.085, .22), (.0, 1.21, .03)]); m = int(round(long_ / (C.PITCH / 1)))
    for i in range(m + 1): v = i * C.PITCH / long_; T = d(A(min(v, 1.))); b = unit(np.cross(UP, T)); R = np.stack([b, np.cross(T, b), T], 1) @ rz(np.radians(45 + 90 * (i % 2))); at = (J['feed'], R, way(A(min(v, 1.))) + T * max(v - 1, 0) * long_); places[i % 4].append(at); studs.append(at)
    for k in range(4): q = Q[f'link_{k}']; out.append(dict(q, name=f'coil_{k}', sheet='coil_0', box=None, at=places[k], u=chain_u, v=vv, what='link'))
    out.append(dict(Q['stud'], name='coil_stud', sheet='coil_stud', box=None, at=studs, u=[n_(6), n_(4), None, None], v=[L(0, .2, .5, .8, 1), L(0, 1), None, None]))
    br = beam([(.330, .66, .26), (.340, .72, .42), (.338, .80, .60)], line((0, .045), (1, .036)), .014, UP, 6.); both('bracket', 'iron', br, 'turn', [n_(10), n_(8), n_(4), None], rims(br, (6, 3, 2, None)), bend=50); turned_x('bracket_eye', 'iron', bevel([(.030, .318), (.058, .322), (.062, .334), (.058, .356), (.034, .362), (0, .364)], .004), 'turn', DRUM, u=(18, 10, 6, None), eps=(0, .01, .03, None))

    # ---- the mast with the crew's lantern
    mast = beam([(-.335, .88, -.255), (-.375, 1.05, -.315), (-.43, 1.45, -.345), (-.452, 1.90, -.330), (-.450, 2.25, -.235), (-.443, 2.47, -.07), (-.440, 2.50, .055), (-.440, 2.455, .125), (-.440, 2.425, .085)], line((0, .022), (.25, .017), (.8, .013), (1, .006)), line((0, .022), (.25, .017), (.8, .013), (1, .006)), SIDE, 3.); add('mast', 'iron', mast, 'mast', [n_(10), n_(7), n_(5), n_(4)], rims(mast, (30, 14, 7, 4)), bend=60)
    w = rope_round(mast, .16, .24, .0065); add('mast_rope', 'rope', w, 'mast', round_u(12, 8, 5, None), [n_(40), n_(8), n_(2), None], bend=60, fine=1.4); L0 = PLACE['flame']
    top = spun(bevel([(.0, .118), (.014, .116), (.018, .102), (.030, .092), (.078, .066), (.092, .052), (.092, .044), (.070, .042), (0, .042)], .003), 6, lambda r, y: sm(r, .022, .04)); add('lantern_top', 'bronze', top, 'lantern', flats_u(6), rows(top, (0, .01, .03, .05)), at=L0 + (0, .035, 0), bend=30, fine=1.6); low = spun(bevel([(0, -.085), (.030, -.108), (.040, -.100), (.078, -.090), (.086, -.080), (.086, -.066), (.064, -.060), (0, -.060)], .003), 6, lambda r, y: sm(r, .022, .04)); add('lantern_low', 'iron', low, 'lantern', flats_u(6), rows(low, (0, .01, .03, .05)), at=L0, bend=30, fine=1.6)
    for k in range(6): a = TAU * k / 6; bar = beam([(.074 * np.cos(a), -.075, .074 * np.sin(a)), (.090 * np.cos(a), .0, .090 * np.sin(a)), (.074 * np.cos(a), .085, .074 * np.sin(a))], .0055, .0055, (np.sin(a), 0, -np.cos(a)), 4.); add(f'lantern_bar_{k}', 'iron', bar, 'lantern', [n_(6), n_(4), n_(3), None], rims(bar, (5, 2, 1, None)), at=L0, sheet='lantern_bar', bend=60)
    r_ = beam([(0, .135, 0), (0, .150, .022), (0, .175, .026), (0, .195, 0), (0, .175, -.026), (0, .150, -.022), (0, .135, 0)], .005, .005, SIDE, 2.); add('lantern_eye', 'iron', r_, 'lantern', [n_(6), n_(4), None, None], rims(r_, (12, 6, None, None)), at=L0, bend=60)
    fl = spun([(0, -.062), (.026, -.052), (.040, -.018), (.036, .022), (.018, .058), (0, .074)], 5); add('flame', 'flame', fl, 'flame', [n_(10), n_(5), n_(5), n_(4)], rows(fl, (0, 0, .03, .04)), at=L0, bend=20, fine=1.5)

    # ---- the stock: two beams, a floor, rails, straps, and the breech the chain goes into
    p = PIVOT; at = lambda *P: [p + A(q) for q in P]
    st = beam(at((.190, -.022, -.36), (.190, -.022, 1.10)), .068, .040, UP, 10., .008); both('stock', 'wood', st, 'tilt', S4, rims(st, (10, 4, 1, 1)), bend=30); rail = beam(at((.166, .054, -.34), (.166, .054, 1.13)), .024, .0095, SIDE, 6., .006); both('rail', 'iron', rail, 'tilt', S4, rims(rail, (3, 1, 1, 1)), bend=40)
    fl_ = beam(at((0, -.075, -.36), (0, -.075, .98)), .158, .010, SIDE, 12., .006); add('floor', 'iron', fl_, 'tilt', S4, rims(fl_, (3, 1, 1, 1)), bend=30, fine=.55)
    for k, z in enumerate((-.20, .20, .44, .74)): s_ = beam(at((.240, .062, z), (.240, .0, z), (.236, -.070, z), (.200, -.104, z), (.10, -.108, z), (0, -.108, z), (-.10, -.108, z), (-.200, -.104, z), (-.236, -.070, z), (-.240, .0, z), (-.240, .062, z)), .036 if k else .050, .009, AHEAD, 6., .006); add(f'strap_{k}', 'iron', s_, 'tilt', S4, rims(s_, (18, 10, 4, None)), sheet='strap', bend=40); both(f'nail_{k}', 'bronze', lambda U, V, r=spun([(.015, -.004), (.015, .004), (.010, .010), (0, .012)]): r(U, V) @ X_.T, 'tilt', round_u(9, 5, None, None), [n_(3), L(0, .5, 1), None, None], at=[(I3, p + A((.248, y, z))) for y in (.030, -.040)], sheet='nail')
    for k, (a, b) in enumerate(((.33, .39), (.58, .665))): w = rope_round(st, (a + .36) / 1.46, (b + .36) / 1.46, .0085, 1 - 2 * k); both(f'stock_rope_{k}', 'rope', w, 'tilt', round_u(20, 10, 6, None), [n_(int((b - a) / .017 * 7)), n_(8), n_(2), None], bend=50, fine=1.2)
    o = p + (0, .085, 0); f = spun(bevel([(0, -1.10), (.060, -1.10), (.078, -1.082), (.082, -1.05), (.150, -1.015), (.188, -.96), (.203, -.90), (.203, -.40), (.222, -.385), (.222, -.335), (.208, -.318), (.176, -.318), (.166, -.335), (.166, -.72), (0, -.72)], .006), 8, lambda r, y: sm(r, .11, .15)); add('breech', 'iron', lambda U, V, f=f: f(U, V) @ Z_.T, 'tilt', flats_u(8)[:1] + [n_(16), n_(8), n_(8)], rows(f), at=o, bend=30, out=lambda m: np.where((np.hypot(m[:, 0], m[:, 1]) < .172)[:, None] & (m[:, 2] > -.76)[:, None], np.c_[-m[:, :2], (m[:, 2] < -.70) * 1.], np.c_[m[:, :2], (m[:, 2] + .6) * .3]))
    for k, z in enumerate((-.90, -.655, -.46)): f_ = spun([(.200, z - .019), (.214, z - .016), (.2185, z - .008), (.2185, z + .008), (.214, z + .016), (.200, z + .019)], 8); add(f'breech_ring_{k}', 'bronze', lambda U, V, f_=f_: f_(U, V) @ Z_.T, 'tilt', flats_u(8)[:1] + [n_(16), n_(8), None], rows(f_, (0, .008, .02, None)), at=o, sheet='breech_ring', bend=30)
    f = spun(bevel([(.105, .0), (.140, .004), (.140, .030), (.118, .060), (.100, .064), (.092, .05), (.092, .0)], .004)); add('throat', 'bronze', lambda U, V, f=f: f(U, V) * (1, -1, 1), 'tilt', round_u(22, 14, 8, None), rows(f, (0, .01, .03, None)), at=p + (0, -.078, .0), out=lambda m: m - unit(m * (1, 0, 1)) * .115 + A((0, .03, 0)))
    side_ = beam(at((.222, -.03, -.92), (.232, -.02, -.60), (.238, -.012, -.30), (.240, -.008, .04)), line((0, .020), (.15, .034), (1, .046)), .010, UP, 6., .008); both('tongue', 'iron', side_, 'tilt', S4, rims(side_, (8, 4, 2, 1)), bend=40)

    # ---- the bow: a yoke under the stock, two arms of black steel with bronze edges, the string, the slider that draws it
    yoke = beam(at((.350, -.006, BLOCK), (.285, -.030, BLOCK - .004), (.225, -.110, BLOCK - .01), (.10, -.150, BLOCK - .012), (0, -.156, BLOCK - .012), (-.10, -.150, BLOCK - .012), (-.225, -.110, BLOCK - .01), (-.285, -.030, BLOCK - .004), (-.350, -.006, BLOCK)), line((0, .050), (.25, .075), (.5, .085), (.75, .075), (1, .050)), line((0, .052), (.2, .048), (.5, .040), (.8, .048), (1, .052)), AHEAD, 5., .012); add('yoke', 'celest', yoke, 'tilt', [n_(16), n_(10), n_(6), n_(4)], rims(yoke, (22, 12, 6, 4)), bend=50)
    limb = beam(LIMB, line((0, .058), (.15, .066), (.45, .052), (.8, .030), (1, .013)), line((0, .026), (.35, .019), (.8, .011), (1, .007)), UP, 3.2, .010, ridge=.35)
    def skin(a): i = [J[f'bow_{a}{k}'] for k in (1, 2, 3)]; return lambda U, V: (np.where(V < .53, i[0], i[1]), np.where(V < .53, i[1], i[2]), np.where(V < .53, sm(V, ELBOW[0] - .15, ELBOW[0] + .15), sm(V, ELBOW[1] - .15, ELBOW[1] + .15)))
    def shifted(f, a, b): h = lambda U, V: f(U, a + (b - a) * V); h.long = f.long * (b - a); return h
    part = lambda a, b, s_: (lambda U, V: skin(s_)(U, a + (b - a) * V)); both('bow', 'iron', limb, 'tilt', [n_(16), n_(10), n_(6), n_(4)], rims(limb, (20, 11, 6, 4)), skin=skin('r'), skin_l=skin('l'), bend=50)
    for k, sg in (('up', 1), ('low', -1)):
        def edge(U, V, sg=sg): v = .03 + .80 * V; P = limb(U * 0 + (.25 * 0 + (0 if sg > 0 else .5)), v); Q_ = limb(U * 0 + (.25 if sg > 0 else .75), v) - limb(U * 0 + (.75 if sg > 0 else .25), v); a = U * TAU; r = .0085 * (1 - .45 * V) * np.sqrt(np.clip(np.minimum(V, 1 - V) / .012, 0, 1)); o1 = unit(P - _at(v)); o2 = unit(Q_); return P + (o1 * np.cos(a)[..., None] + o2 * np.sin(a)[..., None]) * r[..., None]
        both(f'bow_edge_{k}', 'bronze', edge, 'tilt', round_u(8, 6, 4, None), [L(0, .004, .012, *np.linspace(.012, .988, 17), .996, 1), L(0, .012, *np.linspace(.012, .988, 9), 1), L(0, *np.linspace(.012, .988, 5), 1), None], skin=part(.03, .83, 'r'), skin_l=part(.03, .83, 'l'), sheet=f'bow_edge', bend=70)
    for k, (a, b, h) in enumerate(((.10, .215, 1), (.47, .53, -1))): w = rope_round(limb, a, b, .0075, h); both(f'bow_rope_{k}', 'rope', w, 'tilt', round_u(18, 10, 6, None), [n_(int((b - a) * limb.long / .015 * 7)), n_(10), n_(3), None], skin=part(a, b, 'r'), skin_l=part(a, b, 'l'), bend=50, fine=1.3)
    end = SLIDE + (.168, .010, -.055); both('string', 'cord', beam([TIP + (-.012, 0, .0), end], .0125, .0125, UP, 2., .004), 'tilt', round_u(8, 6, 4, 3), [L(0, .006, .994, 1), L(0, .006, .994, 1), L(.006, .994), L(.006, .994)], skin=lambda U, V: (J['tip_r'] + 0 * V, J['slider'] + 0 * V, V), skin_l=lambda U, V: (J['tip_l'] + 0 * V, J['slider'] + 0 * V, V), bend=70, fine=1.6)
    cup = beam([TIP + (-.030, 0, .035), TIP + (.004, 0, -.004), TIP + (.012, 0, -.045)], line((0, .020), (.5, .024), (1, .008)), line((0, .012), (.5, .015), (1, .006)), UP, 4.); both('cup', 'bronze', cup, ('tip_r', 'tip_l'), [n_(10), n_(6), n_(4), None], rims(cup, (6, 3, 2, None)), bend=60, fine=1.4)
    q = SLIDE; sl = beam([q + A((.166, -.004, -.075)), q + A((.166, -.004, .085))], .031, .024, SIDE, 7., .010); both('slider', 'iron', sl, 'slider', S4, rims(sl, (1, 1, 1, 1)), bend=30); arch = beam([q + A(a) for a in ((.170, .0, 0), (.168, .075, 0), (.135, .148, 0), (.06, .180, 0), (0, .186, 0), (-.06, .180, 0), (-.135, .148, 0), (-.168, .075, 0), (-.170, .0, 0))], line((0, .046), (.5, .030), (1, .046)), .012, AHEAD, 5.); add('arch', 'iron', arch, 'slider', [n_(12), n_(8), n_(4), n_(4)], rims(arch, (22, 12, 6, 4)), bend=50)
    hook = beam([q + A((.150, .015, -.06)), q + A((.120, .018, -.035)), q + A((.085, .012, .0)), q + A((.062, .012, .045))], line((0, .020), (.6, .016), (1, .006)), line((0, .014), (.6, .011), (1, .005)), UP, 4.); both('hook', 'bronze', hook, 'slider', [n_(8), n_(6), n_(4), None], rims(hook, (6, 3, 2, None)), bend=60); crest = beam([q + A((0, .180, -.02)), q + A((0, .215, .0)), q + A((0, .232, .045))], .015, .010, SIDE, 4.); add('crest', 'bronze', crest, 'slider', [n_(8), n_(6), None, None], rims(crest, (5, 2, None, None)), bend=60)

    # ---- in front: the crescent of the posts, small, and the roller the chain runs over
    t = np.linspace(-1, 1, 25); a_ = np.radians(270 + 136 * t); r_c = .272 + .055 * np.abs(t) ** 3.2; cres = beam([p + A((np.cos(x) * r, .10 + np.sin(x) * r, 1.075)) for x, r in zip(a_, r_c)], lambda v: .047 * (1 - .80 * np.abs(2 * v - 1) ** 1.6) * np.interp(np.abs(2 * v - 1), (.93, 1), (1, .15)), lambda v: .0135 * np.interp(np.abs(2 * v - 1), (.8, 1), (1, .35)), (1, 0, 0), 3.4, .006)
    mid = p + A((0, .10, 1.075))
    def crescent(U, V): P = cres(U, V); c = P.mean(1, keepdims=True) if P.shape[1] > 1 else P; return P
    # its width lies outwards from its own middle, so its side turns with it
    def ringed(U, V): v = V * 2 - 1; w = .047 * (1 - .80 * np.abs(v) ** 1.6) * np.interp(np.abs(v), (.93, 1), (1, .12)); h = .0135 * np.interp(np.abs(v), (.8, .97, 1), (1, .5, 0)); a = U * TAU; c, d = np.cos(a), np.sin(a); r = (np.abs(c) ** 3 + np.abs(d) ** 3) ** (-1 / 3); x = np.radians(270 + 136 * v); R = .272 + .055 * np.abs(v) ** 3.2 + r * c * w; return np.stack([np.cos(x) * R, np.sin(x) * R, r * d * h * (1 - .35 * np.abs(np.clip(r * c, -1, 1)))], -1)
    add('crescent', 'celest', ringed, 'tilt', [n_(14), n_(8), n_(6), n_(4)], [L(0, .003, .01, *np.linspace(.02, .98, 40), .99, .997, 1), n_(24), n_(12), n_(8)], at=mid, bend=50)
    for k, sg in (('out', 1), ('in', -1)):
        def lip(U, V, sg=sg): v = (V * 2 - 1) * .93; w = .047 * (1 - .80 * np.abs(v) ** 1.6) * .94; x = np.radians(270 + 136 * v); R = .272 + .055 * np.abs(v) ** 3.2 + sg * w; a = U * TAU; k = .0072 * np.sqrt(np.clip(np.minimum(V, 1 - V) / .008, 0, 1)); return np.stack([np.cos(x) * (R + k * np.cos(a)), np.sin(x) * (R + k * np.cos(a)), k * np.sin(a) * 1.5], -1)
        add(f'crescent_{k}', 'bronze', lip, 'tilt', round_u(8, 5, 4, None), [L(0, .003, *np.linspace(.008, .992, 40), .997, 1), n_(24), n_(12), None], at=mid, bend=70)
    c0 = PLACE['roller']; f = spun(bevel([(0, -.150), (.050, -.150), (.056, -.141), (.156, -.139), (.169, -.132), (.169, -.060), (.155, -.045), (.086, -.036), (.075, -.018), (.075, .018), (.086, .036), (.155, .045), (.169, .060), (.169, .132), (.156, .139), (.056, .141), (.050, .150), (0, .150)], .004)); add('roller', 'iron', lambda U, V, f=f: f(U, V) @ X_.T, 'roller', round_u(30, 18, 12, 7), rows(f, (0, .01, .03, .06)), at=c0, out=lambda m: np.c_[m[:, 0] * (np.abs(m[:, 0]) > .1) + np.where(np.abs(m[:, 0]) < .1, 0, 0), m[:, 1:]])
    turned_x('roller_ring', 'bronze', [(.118, .1385), (.120, .147), (.128, .151), (.136, .147), (.138, .1385)], 'roller', c0, u=(26, 16, 10, None), eps=(0, .01, .02, None)); fork = beam([p + A(q) for q in ((.205, -.055, 1.00), (.206, -.080, 1.12), (.194, -.105, 1.25))], line((0, .055), (1, .040)), .013, UP, 6.); both('fork', 'iron', fork, 'tilt', S4, rims(fork, (5, 3, 1, 1)), bend=50); turned_x('fork_eye', 'bronze', bevel([(.030, .178), (.050, .180), (.056, .190), (.052, .214), (.030, .222), (0, .224)], .004), 'tilt', c0, u=(18, 10, 6, None), eps=(0, .01, .03, None), fine=1.3)

    # ---- what glows as it is loaded: a row of signs let into the inner edge of each rail
    for k, z in enumerate(np.linspace(-.10, 1.0, 12)): s_ = beam([PIVOT + A((.1445, .0668, z - (.030 if k % 3 else .016))), PIVOT + A((.1445, .0668, z + (.030 if k % 3 else .016)))], .0042 if k % 3 else .0070, .0022, SIDE, 4., .003); both(f'sign_{k}', 'flame', s_, 'embers', [n_(6), n_(4), None, None], [L(0, .1, .9, 1), L(.1, .9), None, None], sheet='sign')
    return packed(out, SIZE, PX)


# ------------------------------------------------------------------------------------------------------------------ the picture
WOOD = ((.034, .020, .0125), (.135, .080, .046), (.25, .168, .108))
def paint(p, h, w, U, V, P, N):
    k = p['what']; one = np.ones((h, w))
    if k in ('link', 'stud'):
        c, r, m, z, low = C.paint(p, h, w, U, V, P, N)
        if k == 'link': rusty = sm(N(.05, .05, 2) + .45 * N(.010, .010, 2), -.10, .75) * .62; c = mix(c, mix(IRON['crust'], IRON['rust'], np.clip(.5 + .45 * N(.007, .007, 2), 0, 1)[..., None]), rusty[..., None]) * 1.15; r, m = mix(r, .84, rusty), m * (1 - .75 * rusty)          # it lies out in the rain all year
        return c, r, m, z, low
    if k in ('rope', 'cord', 'leather'):
        f = p['f']; thick = f.pitch / 2 if hasattr(f, 'pitch') else .0105; q = (V * f.long / (2 * thick) - getattr(f, 'hand', 1) * U) % 1 if hasattr(f, 'pitch') else (V * 60) % 1; e = q * 2 - 1; strands = max(6, round(N.a / (thick * .95))); t = (U * strands + q * 1.1) % 1 if hasattr(f, 'pitch') else (U * 3 + V * f.long / .035) % 1; twist = np.sqrt(np.maximum(1 - (t * 2 - 1) ** 2, 0)); fib, big = N(.0011, .0036, 2), N(.03, .02, 2); lo, hi = ((.050, .022, .014), (.185, .088, .050)) if k == 'leather' else ((.046, .030, .018), (.180, .122, .070)) if k == 'rope' else ((.070, .050, .031), (.27, .205, .130))
        c = mix(lo, hi, np.clip(.18 + .58 * twist + .17 * fib + .14 * big, 0, 1)[..., None]); gap = np.clip(np.abs(e) ** 5, 0, 1) if hasattr(f, 'pitch') else 0 * U; c = c * (1 - .74 * gap)[..., None]; return c, np.clip(.84 + .06 * fib - (.16 * big if k == 'leather' else 0), .45, 1), 0 * U, thick * .20 * twist + .00006 * fib, 1 - .6 * gap
    if k == 'flame': return np.stack([.30 * one, .11 * one, .03 * one], -1), .4 * one, 0 * U, 0 * U, one
    out_, in_ = edges(P, p['closed']); mid = N(.05, .05, 2); f = p['f']; end = 1 - sm(np.minimum(V, 1 - V) * f.long, f.cap * .55, f.cap * 1.5) if hasattr(f, 'cap') else 0 * U; worn, hollow = np.clip((out_ * (1 - end) + .30 * end) * (.50 + .45 * np.clip(mid, -.6, 1)), 0, 1), np.clip(in_ * (1 - end), 0, 1); low = 1 - .45 * hollow
    if k == 'wood':
        warp = N(.05, .22, 2) * .0045; g, pore = N(.0024, .17, 3, .6), N(.0011, .024, 2); ring_ = np.sin((U * N.a + warp * 2.4) / .0058 * TAU / 2) * .5 + .5; fine = np.clip(.46 + .30 * g + .18 * pore, 0, 1); c = mix(WOOD[0], WOOD[1], fine[..., None]); c = mix(c, (.062, .040, .026), (.36 * ring_)[..., None]) * (1 + .22 * N(.09, .30, 2))[..., None]; crack = sm(N(.0034, .13, 2) + .35 * N(.03, .10, 1), .95, 1.25); s = N.scratches(int(120 * N.a * N.l / .05), .05, lean=.9); ends = np.exp(-np.minimum(V, 1 - V) * N.l / .035)
        c = mix(c, WOOD[2], np.clip(worn * .75 + s * .22, 0, 1)[..., None]) * (1 - .80 * crack)[..., None] * (1 - .40 * ends)[..., None]; return c, np.clip(.72 + .08 * pore - .10 * worn, .3, .95), 0 * U, .00028 * g + .00008 * pore - .0011 * crack - .0002 * s, 1 - .5 * crack - .25 * ends
    if k == 'iron':
        far = np.hypot(P[..., 0], P[..., 2]) if p['name'] == 'drum' else 0 * U; rub = sm(far, .195, .262) * sm(np.abs(P[..., 1]), .20, .24) * (.55 + .45 * np.clip(N(.05, .012, 2), -1, 1)) if p['name'] == 'drum' else 0 * U          # the drum's two discs: the chain has rubbed their edges bare
        c, r, m, z = iron(N, np.clip(worn + .80 * rub, 0, 1), hollow, 1.5, .85, 1.1); c = c * 1.25
        if p['name'] == 'drum': rim = sm(far, .259, .264) * sm(np.abs(P[..., 1]), .20, .24); B2 = bronze(N, np.clip(worn * .8 + .35 * rub, 0, 1), np.clip(hollow, 0, 1)); c, r, m, z = mix(c, B2[0] * .95, rim[..., None]), mix(r, B2[1], rim), mix(m, B2[2], rim), mix(z, B2[3], rim)
    elif k == 'celest': c, r, m, z = celestium(N, worn * .8, np.clip(hollow + .25 * np.clip(N(.12, .12, 2), 0, 1), 0, 1), .8, 1.4); C2 = iron(N, worn, hollow, 1.4); v = sm(N(.10, .12, 2) + .4 * hollow, .05, .75); c, r, m, z = mix(c, C2[0], v[..., None]), mix(r, C2[1], v), mix(m, C2[2], v), mix(z, C2[3], v)          # the blue is rubbed and burnt off in places, black iron under it
    else: c, r, m, z = bronze(N, worn * .7, np.clip(hollow + .12, 0, 1)); c = c * .80
    return c, r, m, z, low


def light(p, h, w, U, V, P, N):
    if p['what'] != 'flame': return np.zeros((h, w, 3))
    x = 1 - .5 * np.clip(N(.02, .03, 2), 0, 1) if p['name'] == 'flame' else .85 + .15 * N(.004, .01, 1); return np.stack([x, x * .50, x * .13], -1)


def model():
    P = pieces(); g = Glb(joints(), 'x')
    for level in range(4):
        M = mesh(P, level, SIZE); G = Glb(joints(), 'art/harpoon/thrower.py'); G.body('thrower', 'harpoon_thrower', M); f = G.save(ROOT / f'models/harpoon/thrower{f"_lod{level}" if level else ""}.glb'); print(f'thrower level {level}: {len(M[5])} triangles, {len(M[0])} corners, {f.stat().st_size // 1024} KB; from {np.round(M[0].min(0), 2)} to {np.round(M[0].max(0), 2)}')


if __name__ == '__main__':
    what = sys.argv[1]
    if what == 'paint': P = pieces(); pictures(P, paint, SIZE, ROOT / 'models/textures/harpoon/thrower'); glow(P, light, SIZE, ROOT / 'models/textures/harpoon/thrower_glow.png', 4)
    elif what == 'model': model()
