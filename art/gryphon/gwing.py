# SPDX-License-Identifier: MIT
"""The gryphon's wing: the pegasus's (art/pegasus/wing.py) under the same joint names, with the same controls, so that every beat made for the one works on the other. It stands lower and further back, on the
gryphon's shoulder, its hand is an eagle's, spread in fingers, and closed it lies along a rounder flank. Pure numpy.

Left wing, model space of the game (x = the horse's left, y = up, z = forward), metres, degrees. The right wing is the mirror image.
The model is built with the wings spread as in a glide; that is the bind pose too. A frame is (d, n, f): along the bone or feather,
out of the upper side, towards the leading edge.

`pose(**controls)` -> {joint: 4 x 4}, how far each joint has moved from the bind pose, both sides. Controls: see DEFAULTS."""
import numpy as np

X = np.diag([-1., 1, 1, 1])


def unit(v):
    v = np.asarray(v, float); return v / np.linalg.norm(v)


def rot(axis, deg):
    a = unit(axis); t = np.radians(deg); K = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]]); return np.eye(3) + np.sin(t) * K + (1 - np.cos(t)) * K @ K


def frame(d, n):
    d = unit(d); n = np.asarray(n, float); n = unit(n - d * (n @ d)); return np.stack([d, n, np.cross(d, n)], 1)


def aim(back, up=0.0):
    """Direction in the open wing: degrees back from straight out, degrees up."""
    a, e = np.radians([back, up]); return np.array([np.cos(e) * np.cos(a), np.sin(e), -np.cos(e) * np.sin(a)])


def rotvec(R):
    c = np.clip((np.trace(R) - 1) / 2, -1, 1); t = np.arccos(c); v = np.array([R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1]])
    s = np.linalg.norm(v)
    if s < 1e-9:
        return np.zeros(3) if c > 0 else np.pi * unit(np.sqrt(np.maximum(np.diag(R) + 1, 0)))
    return v / s * t


def expm(v):
    t = np.linalg.norm(v); return np.eye(3) if t < 1e-12 else rot(v, np.degrees(t))


def turn(F, G, low=-90):
    """How frame G turns against F: degrees about F's upper axis (positive = towards the trailing edge), from `low` up, and what is left."""
    R = F.T @ G; d = R[:, 0]; a = np.degrees(np.arctan2(-d[2], d[0])); a = (a - low) % 360 + low; return a, rot([0, 1, 0], a).T @ R          # about n (y): x goes to -z = back


def halfway(F, G, low=-90):
    """The helper joint between two bones: half the turn, half of what is left."""
    a, r = turn(F, G, low); return F @ rot([0, 1, 0], a / 2) @ expm(rotvec(r) / 2)


def smooth(x):
    x = np.clip(x, 0, 1); return x * x * (3 - 2 * x)


# ------------------------------------------------------------------------------------------------------------------------- the open wing
S = np.array([.245, 1.700, -.040])                                 # shoulder joint, behind the rider's hips: the legs hang down before the wings
CARRIER = "spine_003"                                              # what of the back carries both wings; the seat is on it too, so rider and wings never come nearer to each other
LEN = dict(arm=.88, fore=1.08, hand=.55)
AIM = dict(arm=(11, 12, 6), fore=(-6, 5, 4), hand=(4, 1, 1))      # back, up, leading edge up
NP, NS, NT = 10, 13, 5


def bones():
    F = {}
    for k, (b, u, tw) in AIM.items():
        d = aim(b, u); F[k] = rot(d, -tw) @ frame(d, [0, 1, 0])
    E = S + LEN['arm'] * F['arm'][:, 0]; W = E + LEN['fore'] * F['fore'][:, 0]; H = W + LEN['hand'] * F['hand'][:, 0]; return F, E, W, H


BONE, ELBOW, WRIST, TIP = bones()
ROOT = S + np.array([-.13, -.05, -.02])                            # the shoulder blade's joint, inside the body
ROLL = 4.5                                                         # each feather lies on the next like a roof tile
P_AT = np.array([.016 + .0587 * i for i in range(NP)])             # along the hand, P1 first
P_AIM = np.array([79.2, 75.2, 69.5, 62, 53.5, 44.5, 35, 25, 14.5, 4.])
P_ARM = np.array([.80, .45, .18] + [0] * 7)                         # how much a primary still lies in the forearm's plane: the wing's surface runs on over the wrist
P_LEN = np.array([1.27, 1.33, 1.41, 1.50, 1.60, 1.69, 1.74, 1.73, 1.63, 1.44])
S_AT = np.array([1.035 - .0825 * i for i in range(NS)])            # along the forearm from the elbow, S1 (at the wrist) first
S_AIM = np.linspace(80, 91, NS)
S_LEN = np.linspace(1.24, 1.05, NS)
T_AT = np.array([.835, .745, .655, .565, .475])                    # along the upper arm from the shoulder
T_AIM = np.array([91.5, 92, 92, 92, 91])
T_LEN = np.array([.96, .91, .84, .76, .66])
NC = 3
C_AT = np.array([1.15, .53, -.10])                                 # the controls of the arm feathers, along the forearm
# Feathers sit all over the arm, but each must turn about its own root when the wing closes. Joints that turn alike and lie far apart do that:
# a feather's shares of them add up to its root's place. K1-3 carry the coverts of the forearm, U1-3 those of the upper arm; the third lies far in front.
# U4 takes over next to the elbow: closed, the upper arm leads outwards, and feathers flat on it would stand off the wing there.
T_PIV = (-.20, .95); K_AT = ((1.15, -.045), (-.10, -.045), (.53, .90)); U_AT = ((-.20, -.05), (.95, -.05), (.38, .90)); U4_AT = (.80, .03); FLEX = range(4, NP)      # the primaries with a joint for the tip


def flight_frame(bone, back, up=0.0, roll=ROLL, arm=0.):
    """A flight feather's frame in the open wing: `back` in plan view, lying in the plane of its bone."""
    n = unit(BONE[bone][:, 1] * (1 - arm) + BONE['fore'][:, 1] * arm); d = aim(back); d = d - n * (d @ n); F = frame(d, n); return rot(F[:, 0], -roll) @ rot(F[:, 2], up) @ F


def flights():
    """Every flight feather: name, base, frame, length, joint weights by name."""
    out = []; nu = lambda b: BONE[b][:, 1]; f = lambda b: BONE[b][:, 2]
    for i in range(NP):
        F = flight_frame('hand', P_AIM[i], arm=P_ARM[i]); p = WRIST + BONE['hand'][:, 0] * P_AT[i] - f('hand') * (.018 + .024 * P_ARM[i]) - nu('hand') * .006
        out.append(dict(kind='P', i=i, base=p, F=F, L=P_LEN[i], ctl={f'P{i + 1}': 1.}))
    for i in range(NS):
        b = np.clip(np.interp(-S_AT[i], -C_AT, np.arange(NC)), 0, NC - 1); k = min(int(b), NC - 2); t = b - k
        F = flight_frame('fore', S_AIM[i]); p = ELBOW + BONE['fore'][:, 0] * S_AT[i] - f('fore') * .045 - nu('fore') * .008
        out.append(dict(kind='S', i=i, base=p, F=F, L=S_LEN[i], ctl={f'C{k + 1}': 1 - t, f'C{k + 2}': t}))
    for i in range(NT):
        F = flight_frame('arm', T_AIM[i]); p = S + BONE['arm'][:, 0] * T_AT[i] - f('arm') * .05 - nu('arm') * .004
        out.append(dict(kind='T', i=i, base=p, F=F, L=T_LEN[i], ctl=dict(zip(('T2', 'T'), ((T_PIV[1] - T_AT[i]) / (T_PIV[1] - T_PIV[0]), (T_AT[i] - T_PIV[0]) / (T_PIV[1] - T_PIV[0]))))))
    return out


# ------------------------------------------------------------------------------------------------------------------------- the joints
# name -> (parent, frame, place); no parent: CARRIER
def joints():
    J = {}
    J['base'] = (None, BONE['arm'], ROOT); J['arm'] = ('base', BONE['arm'], S)
    J['elbow'] = ('arm', halfway(BONE['arm'], BONE['fore'], -300), ELBOW); J['fore'] = ('elbow', BONE['fore'], ELBOW)
    J['wrist'] = ('fore', halfway(BONE['fore'], BONE['hand']), WRIST); J['hand'] = ('wrist', BONE['hand'], WRIST)
    J['thumb'] = ('hand', flight_frame('hand', 2, 4, 0), WRIST + BONE['hand'][:, 0] * .02 + BONE['hand'][:, 2] * .035 + BONE['hand'][:, 1] * .012)
    fl = flights()
    for q in fl[:NP]:
        n = f"P{q['i'] + 1}"; J[n] = ('hand', q['F'], q['base'])
        if q['i'] in FLEX:
            J[n + 't'] = (n, q['F'], q['base'] + q['F'][:, 0] * q['L'] * .46)
    on = lambda b, at, x: {'fore': ELBOW, 'arm': S}[b] + BONE[b][:, 0] * at + BONE[b][:, 2] * x - BONE[b][:, 1] * .008
    for k in range(NC):
        F = flight_frame('fore', np.interp(-C_AT[k], -S_AT, S_AIM)); p = on('fore', C_AT[k], -.045); J[f'C{k + 1}'] = ('fore', F, p); J[f'C{k + 1}t'] = (f'C{k + 1}', F, p + F[:, 0] * .55)
    F = flight_frame('arm', 92); J['T'], J['T2'] = ('arm', F, on('arm', T_PIV[1], -.05)), ('arm', F, on('arm', T_PIV[0], -.05))
    for k in range(3):
        J[f'K{k + 1}'] = ('fore', flight_frame('fore', 86, roll=0), on('fore', *K_AT[k])); J[f'U{k + 1}'] = ('arm', flight_frame('arm', 90, roll=0), on('arm', *U_AT[k]))
    J['U4'] = ('arm', flight_frame('arm', 90, roll=0), on('arm', *U4_AT)); return J


J = joints()
ORDER = ['base', 'arm', 'elbow', 'fore', 'wrist', 'hand', 'thumb'] + [n for i in range(NP) for n in (f'P{i + 1}', f'P{i + 1}t') if n in J] + [n for i in range(NC) for n in (f'C{i + 1}', f'C{i + 1}t')] + ['K1', 'K2', 'K3', 'T', 'T2', 'U1', 'U2', 'U3', 'U4']
PLAIN = dict(base='root', arm='arm', elbow='elbow', fore='forearm', wrist='wrist', hand='hand', thumb='thumb', T='tertial', T2='tertial_root', **{f'K{k}': f'covert{k}' for k in (1, 2, 3)}, **{f'U{k}': f'shoulder{k}' for k in (1, 2, 3, 4)})


def NAME(j, side):
    n = PLAIN.get(j) or (f'primary{int(j[1:].rstrip("t")):02d}' if j[0] == 'P' else f'secondary{j[1]}') + ('_tip' if j[-1] == 't' else ''); return f'wing_{n}_{side}'


PARENT = {NAME(j, s): (CARRIER if J[j][0] is None else NAME(J[j][0], s)) for s in 'LR' for j in ORDER}
JOINTS = [NAME(j, s) for s in 'LR' for j in ORDER]

# ------------------------------------------------------------------------------------------------------------------------- the folded wing
# directions and upper sides of the folded parts; every place follows from the lengths
FOLD = dict(arm=((.360, .120, -.930), (.92, .36, .0)), fore=((-.080, -.260, 1.02), (.96, .27, .0)), hand=((.075, -.120, -.535), (.97, .22, .0)), thumb=((.03, -.10, -.55), (1, .1, 0)))


def fold_frames():
    G = {k: frame(d, n) for k, (d, n) in FOLD.items()}
    for i in range(NP):                                            # P1 lies outside, P10 innermost and lowest
        t = i / (NP - 1); G[f'P{i + 1}'] = frame([-.015 - .125 * t, .078 - .092 * t, -1], [1, .32 + .20 * t, 0])         # a broad fan: the inner ones a little flatter over the back and lower, so from behind one sees feathers, not a bundle of points
    for k in range(NC):                                            # C1 at the wrist
        t = k / (NC - 1); G[f'C{k + 1}'] = frame([-.030 - .100 * t, .035 - .095 * t, -1], [1, .38 + .10 * t, 0])
    G['T'] = frame([-.12, -.07, -1], [1, .52, 0]); return G


def fold_table():
    G = fold_frames(); out = {}
    W0 = {j: J[j][1] for j in ORDER}
    for j, p in (('arm', None), ('fore', 'arm'), ('hand', 'fore'), ('thumb', 'hand')) + tuple((f'P{i + 1}', 'hand') for i in range(NP)) + tuple((f'C{k + 1}', 'fore') for k in range(NC)):
        A0, A1 = (W0[p], G[p]) if p else (W0['base'], W0['base']); low = -300 if j == 'fore' else -90; out[j] = (turn(A0, W0[j], low), turn(A1, G[j], low))                     # the forearm closes forwards
    for j, p, a in (('K', 'fore', 163.), ('U', 'arm', 3.)):            # coverts stay flat on their bone
        t = turn(W0[p], W0[j + '1']); out[j] = (t, (a, t[1]))
    out['U4'] = (turn(W0['arm'], W0['U4']), turn(G['arm'], frame([-.05, .02, -1], [1, .40, 0])))
    return out, G


TABLE, FOLDED = fold_table()

DEFAULTS = dict(fold=0.,          # 0 open, 1 closed along the flank
                raise_=0.,        # the whole wing up (+) or down (-) at the shoulder
                sweep=0.,         # the whole wing back (+) or forward (-)
                twist=0.,         # leading edge up (+) or down (-)
                root=.35,         # how much of the shoulder's move the shoulder blade makes
                elbow=0.,         # more bend (+) at the elbow, the forearm goes forward
                fore_up=0.,       # the forearm up (+) or down against the upper arm
                fore_twist=0.,
                wrist=0.,         # more bend (+) at the wrist, the hand goes back
                hand_up=0., hand_twist=0.,
                fan=1.,           # how far the primaries are spread, 1 as in the glide
                fan_back=0.,      # all primaries further back (+)
                slat=0.,          # every primary turned about its own shaft, leading edge up (+)
                bend=0.,          # primaries bent up (+) or down, degrees at the tip of the longest
                trail=0.,         # arm feathers bent up (+) or down
                sec=0.,           # arm feathers turned back towards the elbow (+)
                spread_sec=0.,
                thumb=0.,         # thumb feathers off the edge
                tert=0., tert_up=0.,
                perk=0.)          # the closed wing as a bird on a rock carries it: everything from the elbow on turned up at the front, degrees; the wrist stands over the back, the feathers hang down past the rump
PERK = 35.                        # so much of it at rest
CLEAR = dict(sweep=-3., fore_up=-5., fore_twist=-4.)                    # and the whole of it so far off the flank that the haunch stays under the feathers


def perked(c, much=1.0):
    """The controls of a wing on the ground: the more it is closed, the more it is carried like that."""
    k = much * float(smooth((c.get('fold', 0.) - .35) / .6)); return {**c, 'perk': c.get('perk', 0.) + PERK * k, **{a: c.get(a, 0.) + v * k for a, v in CLEAR.items()}}


def blend(t0, t1, w):
    (a, A), (b, B) = t0, t1; return rot([0, 1, 0], a + (b - a) * w) @ expm(rotvec(A) * (1 - w) + rotvec(B) * w)


def side_pose(c):
    """World frames of the left wing's joints for one set of controls."""
    c = {**DEFAULTS, **c}; f = float(np.clip(c['fold'], -.15, 1)); op = 1 - f; R, P = {}, {}
    # the arm: folding runs in the plane of the wing, the shoulder's own moves come on top of it, in the horse's axes
    top = rot([0, 0, 1], c['raise_']) @ rot([0, 1, 0], c['sweep'])
    B0 = J['base'][1]; A = top @ B0 @ blend(*TABLE['arm'], f) @ rot([1, 0, 0], -c['twist'])
    w = c['root']; mv = rotvec(A @ B0.T); mv = mv * w * (1 - .55 * f); R['base'] = expm(mv) @ B0; P['base'] = J['base'][2]
    P['arm'] = P['base'] + expm(mv * .5) @ (S - ROOT); R['arm'] = A

    def bend(j, flex, up, tw):
        return rot([0, 1, 0], flex) @ blend(*TABLE[j], f) @ rot([0, 0, 1], up) @ rot([1, 0, 0], -tw)

    P['elbow'] = P['fore'] = P['arm'] + A[:, 0] * LEN['arm']; R['fore'] = rot([1, 0, 0], -c['perk']) @ A @ bend('fore', -c['elbow'], c['fore_up'], c['fore_twist']); R['elbow'] = halfway(A, R['fore'], -300)
    P['wrist'] = P['hand'] = P['elbow'] + R['fore'][:, 0] * LEN['fore']; R['hand'] = R['fore'] @ bend('hand', c['wrist'], c['hand_up'], c['hand_twist']); R['wrist'] = halfway(R['fore'], R['hand'])
    H = R['hand']; at = lambda j, p: P[p] + R[p] @ (J[p][1].T @ (J[j][2] - J[p][2]))
    P['thumb'] = at('thumb', 'hand'); R['thumb'] = H @ rot([0, 1, 0], -c['thumb']) @ rot([0, 0, 1], c['thumb'] * .5) @ blend(*TABLE['thumb'], f)
    for i in range(NC):
        n = f'C{i + 1}'; M = rot([0, 1, 0], c['sec'] + c['spread_sec'] * (i - 1)) @ blend(*TABLE[n], f); P[n] = at(n, 'fore')
        R[n] = R['fore'] @ M @ rot([0, 0, 1], c['trail'] * .35); P[n + 't'] = P[n] + R[n] @ (J[n][1].T @ (J[n + 't'][2] - J[n][2])); R[n + 't'] = R[n] @ rot([0, 0, 1], c['trail'] * .65)
    for i in range(NP):
        n = f'P{i + 1}'; t0, t1 = TABLE[n]; mid = 46.; back = mid + (t0[0] - mid) * c['fan'] + c['fan_back']; M = blend((back, t0[1]), t1, f)
        k = c['bend'] * (P_LEN[i] / P_LEN.max()) * (.15 + .85 * (i / (NP - 1)) ** .8); P[n] = at(n, 'hand')
        fx = .30 if i in FLEX else .55; R[n] = H @ M @ rot([0, 0, 1], k * fx) @ rot([1, 0, 0], -c['slat'] * op * (.4 + .6 * i / (NP - 1)))
        if i < 3:                                                 # the first ones lean on the arm feathers, so no step opens at the wrist
            Q = R['C1'] @ (J['C1'][1].T @ J[n][1]); R[n] = R[n] @ expm(rotvec(R[n].T @ Q) * (.55, .32, .14)[i] * (1 - f) ** .5)
        if i in FLEX:
            P[n + 't'] = P[n] + R[n] @ (J[n][1].T @ (J[n + 't'][2] - J[n][2])); R[n + 't'] = R[n] @ rot([0, 0, 1], k * .70)
    for g, b in (('K', 'fore'), ('U', 'arm')):
        q = R[b] @ rot([0, 1, 0], c['sec'] * .8 if g == 'K' else c['tert']) @ blend(*TABLE[g], f)
        for k in '123':
            P[g + k], R[g + k] = at(g + k, b), q
    P['U4'], R['U4'] = at('U4', 'arm'), A @ rot([0, 1, 0], c['tert']) @ blend(*TABLE['U4'], f)
    # the inner feathers sit on the upper arm but lie on the arm feathers: they take a turn between the two
    t0, t1 = turn(J['fore'][1], J['T'][1]), turn(FOLDED['fore'], FOLDED['T']); byf = R['fore'] @ blend(t0, t1, f); t0, t1 = turn(J['arm'][1], J['T'][1]), turn(FOLDED['arm'], FOLDED['T']); bya = A @ blend(t0, t1, f)
    q = bya @ expm(rotvec(bya.T @ byf) * (.35 + .45 * min(max(c['perk'], 0.) / PERK, 1.))) @ rot([0, 1, 0], c['tert']) @ rot([0, 0, 1], c['tert_up'] + c['trail'] * .4)
    for n, a in (('T', -4.), ('T2', 8.)):                         # closed, they open like a hand of cards, or only the outermost would show
        P[n], R[n] = at(n, 'arm'), q @ rot([0, 1, 0], a * smooth((f - .5) * 2))
    return R, P


def moves(R, P):
    """World frames -> 4 x 4 moves from the bind pose, left wing."""
    out = {}
    for j in ORDER:
        M = np.eye(4); M[:3, :3] = R[j] @ J[j][1].T; M[:3, 3] = P[j] - M[:3, :3] @ J[j][2]; out[j] = M
    return out


def pose(left=None, right=None, body=None, **both):
    """{joint name: move}. `both` drives both wings, `left`/`right` one of them on top of that; `body`: the move of CARRIER."""
    B = np.eye(4) if body is None else np.asarray(body); out = {}
    for s, own in (('L', left), ('R', right)):
        for j, M in moves(*side_pose({**both, **(own or {})})).items():
            out[NAME(j, s)] = B @ (M if s == 'L' else X @ M @ X)
    return out


def rest():
    """{joint name: 4 x 4 world bind matrix}. Every joint's x runs along the bone or feather, y out of the upper side."""
    out = {}
    for j in ORDER:
        M = np.eye(4); M[:3, :3] = J[j][1]; M[:3, 3] = J[j][2]; out[NAME(j, 'L')] = M; out[NAME(j, 'R')] = mirror(M)
    return out


def mirror(M):
    Q = X @ M; Q[:3, 2] *= -1; return Q


if __name__ == '__main__':
    np.set_printoptions(precision=3, suppress=True); print(len(JOINTS), 'joints', 'half span', max((q['base'] + q['F'][:, 0] * q['L'])[0] for q in flights()))
    M0 = pose(); print('bind error', max(np.abs(m - np.eye(4)).max() for m in M0.values()))
    for f in (0, .25, .5, .75, 1):
        R, P = side_pose(dict(fold=f)); print(f, 'elbow', P['elbow'], 'wrist', P['wrist'], 'hand end', P['hand'] + R['hand'][:, 0] * .55, 'P10 tip', P['P10'] + R['P10'][:, 0] * P_LEN[9], 'P1 tip', P['P1'] + R['P1'][:, 0] * P_LEN[0], 'S1', P['C1'] + R['C1'][:, 0] * 1.19, 'S13', P['T'] + R['T'][:, 0] * .9)
