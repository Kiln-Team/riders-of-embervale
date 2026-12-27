# SPDX-License-Identifier: MIT
"""The fox's coats. `masks` says what a place on the animal is (back, flank, cheeks and breast, stockings, tail tip, ears ...), the same for every coat; COATS says which colours that has. A new coat is a new table.
A colour belongs to a strand, not to a place: whole hairs and whole locks fall to one side of an edge or the other, so an edge is as ragged as fur. All colours are linear light."""
import numpy as np

import coat
import head as H2
from coat import unit
from fur import STEPS
from head import ramp

A = np.array
BLACK, SOOT = A([.010, .0075, .006]), A([.030, .016, .010])
COATS = {
    # under: the wool at the root; main: the hair; tip: its last third; dark: how many hairs end black; grizzle: how many have a pale ring before a dark tip
    'red': {
        'back': dict(under=(.20, .120, .066), main=(.180, .0315, .0055), tip=(.215, .0400, .0068), dark=.42, grizzle=.12),
        'flank': dict(under=(.38, .270, .165), main=(.370, .090, .0170), tip=(.430, .122, .0260), dark=.10, grizzle=.07),
        'white': dict(under=(.40, .375, .34), main=(.80, .765, .69), tip=(.84, .81, .75), dark=.0, grizzle=.0),
        'belly': dict(under=(.40, .36, .30), main=(.74, .66, .53), tip=(.78, .71, .59), dark=.0, grizzle=.0),
        'stocking': dict(under=(.030, .017, .011), main=tuple(BLACK), tip=(.014, .010, .008), dark=.0, grizzle=.0),
        'tail': dict(under=(.28, .180, .100), main=(.290, .068, .0125), tip=(.310, .078, .0140), dark=.30, grizzle=.05),
        'band': dict(under=(.16, .080, .040), main=(.130, .036, .0100), tip=tuple(SOOT), dark=.70, grizzle=.0),
        'tailtip': dict(under=(.55, .52, .47), main=(.83, .80, .73), tip=(.86, .84, .79), dark=.0, grizzle=.0),
        'earback': dict(under=(.020, .013, .010), main=tuple(BLACK), tip=(.013, .010, .008), dark=.0, grizzle=.0),
        'earin': dict(under=(.60, .46, .36), main=(.76, .67, .53), tip=(.80, .73, .61), dark=.0, grizzle=.0),
        'earcup': dict(under=(.44, .235, .185), main=(.56, .36, .285), tip=(.62, .44, .35), dark=.0, grizzle=.0),
        'muzzle': dict(under=(.22, .13, .075), main=(.290, .098, .0280), tip=(.310, .115, .0340), dark=.05, grizzle=.06),
        'socket': dict(under=(.14, .060, .026), main=(.190, .044, .0100), tip=(.200, .048, .0110), dark=.10, grizzle=.0),
        'smudge': dict(under=(.055, .028, .018), main=(.088, .036, .0165), tip=(.105, .043, .0190), dark=.22, grizzle=.0),
        'line': dict(under=(.030, .014, .009), main=(.034, .013, .0070), tip=(.040, .015, .0080), dark=.0, grizzle=.0),
        'whisker': (.020, .015, .012), 'earskin': (.36, .155, .125), 'earskin_out': (.016, .012, .010), 'iris': (1.45, 1.95, 1.30)},          # iris: the same amber, more golden, for beside orange it looks brown
    'arctic': {          # white with a little warmth: ivory on back and tail, the wool below a cool grey. Not bluer: on snow the sky does that by itself. Dark are only nose, lids (game.rimmed), mouth line and whiskers
        'back': dict(under=(.27, .28, .305), main=(.70, .600, .465), tip=(.805, .725, .605), dark=.0, grizzle=.0),
        'flank': dict(under=(.28, .30, .335), main=(.745, .725, .685), tip=(.845, .83, .795), dark=.0, grizzle=.0),
        'white': dict(under=(.32, .34, .38), main=(.80, .775, .72), tip=(.87, .85, .80), dark=.0, grizzle=.0),
        'belly': dict(under=(.25, .275, .32), main=(.69, .69, .69), tip=(.785, .785, .785), dark=.0, grizzle=.0),
        'stocking': dict(under=(.32, .33, .35), main=(.66, .645, .615), tip=(.75, .735, .705), dark=.0, grizzle=.0),
        'tail': dict(under=(.265, .275, .30), main=(.71, .615, .485), tip=(.81, .735, .625), dark=.0, grizzle=.0),
        'band': dict(under=(.25, .265, .29), main=(.66, .585, .48), tip=(.77, .705, .61), dark=.0, grizzle=.0),
        'tailtip': dict(under=(.33, .35, .385), main=(.82, .805, .765), tip=(.88, .87, .835), dark=.0, grizzle=.0),
        'earback': dict(under=(.36, .365, .38), main=(.72, .675, .605), tip=(.81, .77, .71), dark=.0, grizzle=.0),
        'earin': dict(under=(.56, .50, .48), main=(.80, .75, .71), tip=(.85, .81, .775), dark=.0, grizzle=.0),
        'earcup': dict(under=(.58, .42, .39), main=(.74, .585, .55), tip=(.80, .69, .66), dark=.0, grizzle=.0),
        'muzzle': dict(under=(.44, .44, .45), main=(.79, .755, .695), tip=(.84, .81, .755), dark=.0, grizzle=.0),
        'socket': dict(under=(.36, .355, .36), main=(.62, .585, .53), tip=(.72, .69, .64), dark=.0, grizzle=.0),
        'smudge': dict(under=(.40, .395, .395), main=(.64, .61, .56), tip=(.73, .70, .655), dark=.0, grizzle=.0),
        'line': dict(under=(.25, .235, .22), main=(.36, .335, .305), tip=(.46, .435, .40), dark=.0, grizzle=.0),
        'whisker': (.60, .58, .55), 'earskin': (.62, .42, .395), 'earskin_out': (.46, .44, .42), 'iris': (.58, .52, .54), 'deep': .75, 'lively': 1.6},
}
# read off the photograph of a real fox from the side, on the real head's outline (z, y in head lengths; head.carry brings the heights into the written measures):
# the upper edge of the white: throat, up round the corner of the mouth, along over the upper lip to the nose; the cheek above it is orange
EDGE = A([(.05, -.330), (.20, -.290), (.32, -.235), (.40, -.185), (.46, -.140), (.50, -.092), (.54, -.070), (.60, -.080), (.66, -.092), (.72, -.086), (.78, -.066), (.89, -.026), (.97, -.040)])
TEAR = A([(.592, .064), (.620, .050), (.650, .026), (.685, .000)])          # from the inner corner of the eye down into the smudge
STREAK = A([(.490, .098), (.455, .092), (.415, .078)])          # from the outer corner back
SMUDGE = ((.703, -.022), (.052, .066), 24.)          # the darker place on the snout's side between eye and whiskers: middle, half sizes, how far it leans (degrees)
real = lambda pts: np.stack([pts[:, 0], H2.carry(pts[:, 1], pts[:, 0], True)], 1)          # noqa: E731


def tail_line(c):
    r = c.rig
    k = [r.i(n) for n in r.names if n.startswith('tail_')]
    return np.array([r.head[i] for i in k] + [r.tip[k[-1]]], float)


def ear_places(c, P):
    """For places on either ear: 1 inside or 0 on the back, v (foot to tip), a (inner to outer edge)."""
    e = c.ear
    v, a = (g.ravel() for g in np.meshgrid(np.linspace(-.1, 1, 60), np.sin(np.linspace(-1, 1, 41) * np.pi / 2), indexing='ij'))
    p, n = e['surf'](v, a)
    S = np.concatenate([p - n * (e['thick'](v, a) * .5)[:, None], p + n * (e['thick'](v, a) * .5)[:, None]])          # first the inside, then the back
    Q = np.abs(P) * (1, 0, 0) + P * (0, 1, 1)
    at = np.concatenate([((Q[i:i + 500, None] - S) ** 2).sum(-1).argmin(1) for i in range(0, len(Q), 500)])
    return np.stack([(at < len(v)).astype(float), v[at % len(v)], a[at % len(v)]], 1)


def in_bowl(c, R):
    """0 to 1: roots on the head that stand inside an ear's opening: their hair belongs to the ear's inside."""
    e = c.ear
    Q = np.abs(R) * (1, 0, 0) + R * (0, 1, 1) - e['o']
    v = Q @ e['X'] / e['long']
    at = np.clip(v, -.1, .9)
    back, a, b = (e['surf'](at, np.full(len(at), s))[0] - e['o'] for s in (0., -1., 1.))
    rim = (a + b) / 2
    deep = ((Q - back) @ e['Z']) / np.maximum((rim - back) @ e['Z'], 1e-3)          # 0 at the back wall, 1 at the opening
    side = np.abs((Q - rim) @ e['S']) / np.maximum(np.abs((b - a) @ e['S']) / 2, 1e-3)
    return ramp(v, -.16, -.06) * ramp(.60 - v, 0, .1) * ramp(deep, -.1, .1) * ramp(1.25 - deep, 0, .2) * ramp(1.02 - side, 0, .2)


def masks(c, R, N, tip, j, ear=None):
    """R: roots, N: the skin's direction, tip: where the hair ends, j [n, 2]: -.5 to .5, one number for the lock, one for the hair; ear: (inside, v, a), nan off the ears. -> {zone: 0 to 1}, later ones lie over earlier ones."""
    h = H2.headco(c, R)
    x, y, z = np.abs(R[:, 0]), R[:, 1], R[:, 2]
    hx, hy, hz = np.abs(h[:, 0]), h[:, 1], h[:, 2]
    outward = N[:, 0] * np.where(R[:, 0] < 0, -1, 1)
    wave = (np.sin(R @ A([23., 11, 17]) * (1, )) + np.sin(R @ A([-13., 27, 19]) + 1.3) + np.sin(R @ A([31., -17, 29]) + 2.1)) / 3          # an edge wanders by itself, then lock by lock, then hair by hair
    g = .5 * wave + .9 * j[:, 0] + .45 * j[:, 1]
    of_head = ramp(hz, -.10, .06) * ramp(hy, -.40, -.26)
    # ---- the trunk
    out = {'flank': np.ones(len(R)), 'back': ramp(N[:, 1] + .24 * g, .02, .62)}
    high = ramp(y + .22 * g + .16 * ramp(z, .30, -.45), 1.40, 1.80) * ramp(z + .55 * g, -.62, .40)          # shoulders and neck are deep in colour far down their sides, and run out towards the flank lock by lock
    out['back'] = np.maximum(out['back'], .75 * high)
    line = tail_line(c)
    d, _ = H2.along(R[:, 1:], line[:, 1:])
    on_tail = ramp(.20 - np.hypot(d, x), 0, .04) * ramp(-z, .96, 1.10)
    out['tail'] = on_tail * (1 - .65 * ramp(N[:, 1] + .14 * g, .25, .80))          # its top is as deep as the back
    ahead = N @ unit(A([0, -.60, .80]))
    ahead = ahead + .34 * ramp(hy, -.16, -.24) * ramp(hz, -.42, -.12) * ramp(.72 - outward, 0, .30)          # the throat is white round to its sides, the neck beside it orange
    bib = ramp(ahead + .20 * g, .16, .46) * ramp(z, .52, .74) * np.maximum(ramp(.24 - x, 0, .07), ramp(y, 1.42, 1.55) * ramp(.34 - x, 0, .07)) * ramp(.80 - outward + .10 * g, 0, .30) * (1 - of_head)          # no white on the shoulder itself
    low = ramp(-N[:, 1] + .16 * g, .34, .62) * ramp(z, -.80, -.62) * ramp(y, .92, 1.02) * (1 - on_tail)
    thigh = ramp(-outward + .12 * g, .18, .46) * ramp(-z, .12, .24) * ramp(y + .05 * g, .62, .76) * (1 - on_tail)
    out['belly'] = np.maximum(low, thigh) * (1 - of_head)
    # ---- the head
    edge = np.interp(hz, *real(EDGE).T)
    out['muzzle'] = ramp(hz, .58, .72) * of_head
    gap = coat.at_eye(c, R)[0]
    out['socket'] = np.exp(-(np.maximum(gap - .10, 0) / .30) ** 2) * of_head
    out['white'] = np.minimum(1, bib + ramp(edge + .016 * g * (1 + 2.2 * ramp(hz, .50, .20)) - hy, -.010, .012) * of_head)
    dl, s = H2.along(np.stack([hz, hy], 1), real(TEAR))
    d2, s2 = H2.along(np.stack([hz, hy], 1), real(STREAK))
    k = np.radians(SMUDGE[2])
    u, w = hz - SMUDGE[0][0], H2.carry(hy, hz) - SMUDGE[0][1]
    out['smudge'] = ramp(1.25 + .30 * g - np.hypot((u * np.cos(k) + w * np.sin(k)) / SMUDGE[1][0], (w * np.cos(k) - u * np.sin(k)) / SMUDGE[1][1]), 0, .85) * ramp(hx, .045, .080) * of_head * .62
    out['line'] = np.maximum(np.maximum(ramp(.021 - .006 * s + .012 * g - dl, 0, .020) * ramp(hx, .030, .055) * (.80 - .62 * s), ramp(.012 - .006 * s2 + .008 * g - d2, 0, .013) * ramp(hx, .10, .13) * (.55 - .50 * s2)), ramp(.155 - gap, 0, .055)) * of_head
    # ---- stockings: higher outside than inside, and up in a point at the front of the hind leg
    fore = ramp(1.00 + .17 * ramp(outward, .15, .85) + .05 * ramp(N[:, 2], .2, .9) + .13 * g - y, -.045, .045) * ramp(z, .36, .46) * np.maximum(ramp(x, .065, .105), ramp(.94 - y, 0, .06))
    hind = ramp(.60 + .27 * ramp(N[:, 2] + .25 * outward, .25, .95) + .06 * ramp(outward, .3, .9) + .11 * g - y, -.045, .045) * ramp(-z, .10, .20) * (1 - on_tail)
    out['stocking'] = np.maximum(fore, hind)
    # ---- the tail's end: a hair is what it is out to its tip
    end = -tip[:, 2] + .10 * (tip[:, 1] - 1.1) + .13 * g
    out['band'] = ramp(end, 2.04, 2.26) * on_tail * .85
    out['tailtip'] = ramp(end, 2.31, 2.41) * on_tail
    out['earin'] = in_bowl(c, R) * (1 - on_tail)
    if ear is not None:
        bowl = out['earin']
        e = ~np.isnan(ear[:, 1])
        inside, v, a = np.nan_to_num(ear).T
        for k in out:
            out[k] = np.where(e, 0, out[k])
        out['flank'] = np.where(e, 1, out['flank'])
        out['back'] = np.where(e, ramp(v + .14 * g, .06, .30), out['back'])          # its foot has the colour of the head round it, then deeper, then black
        out['earback'] = e * (inside < .6) * ramp(v + .12 * g, .14, .30)
        out['earin'] = np.where(e, (inside > .4) * np.where(inside < .6, 1. * (j[:, 1] > .38), 1.), bowl)
        out['earin'] = np.maximum(out['earin'], e * ramp(a + .20 * g, .50, .80) * ramp(.20 - v + .16 * g, 0, .10) * .75)          # pale tufts where the outer edge runs into the fur
        out['earcup'] = e * (inside > .6) * ramp(1 - np.abs(a), .12, .42) * ramp(1 - v, .04, .22) * .68
    return out


ORDER = ('flank', 'back', 'tail', 'muzzle', 'socket', 'smudge', 'belly', 'white', 'line', 'stocking', 'band', 'tailtip', 'earback', 'earin', 'earcup')


def of_strands(c, q, X, rng):
    n = len(X)
    j = np.stack([(rng.random(n) - .5)[q['lead']], rng.random(n) - .5], 1)
    return masks(c, q['root'], q['n'], X[:, -1], j, q.get('ear'))


FAMILIES = ('back', 'flank', 'tail', 'white', 'belly', 'stocking', 'band', 'tailtip')          # what the game's strips of hair are sorted into


def family(c, q, X, seed=11):
    """Which of FAMILIES every strand belongs to, whatever the coat."""
    m, left, best, got = of_strands(c, q, X, np.random.default_rng(seed)), np.ones(len(X)), np.zeros(len(X)), np.zeros(len(X), int)
    of = dict(muzzle='back', socket='back', smudge='back', line='stocking', earback='stocking', earin='white', earcup='white')
    for k in reversed(ORDER):
        if k in m:
            w = left * m[k]
            got = np.where(w > best, FAMILIES.index(of.get(k, k)), got)
            best, left = np.maximum(best, w), left * (1 - m[k])
    return got


def strand_colours(c, q, X, name, seed=11):
    """[strand, 5, 3]: the colour of every strand at its five points."""
    n, rng = len(X), np.random.default_rng(seed)
    pal = COATS[name]
    m = of_strands(c, q, X, rng)
    under, main, tip = (np.zeros((n, 3)) for _ in range(3))
    dark, grizzle = np.zeros(n), np.zeros(n)
    pick = rng.random(n)
    for k in ORDER:
        if k not in m:
            continue
        w = m[k]
        if k in ('white', 'belly', 'stocking', 'tailtip', 'earback', 'earin', 'line'):          # a hair is one or the other, it is not mixed
            w = np.clip((w * 1.16 - pick) / .16, 0, 1)          # where a zone isn't, none of its hairs, and where it is whole, no others
        w = w[:, None]
        p = pal[k]
        under, main, tip = under * (1 - w) + A(p['under']) * w, main * (1 - w) + A(p['main']) * w, tip * (1 - w) + A(p['tip']) * w
        dark, grizzle = dark * (1 - w[:, 0]) + p['dark'] * w[:, 0], grizzle * (1 - w[:, 0]) + p['grizzle'] * w[:, 0]
    lock, warm = rng.normal(size=n)[q['lead']], rng.normal(size=n)[q['lead']]
    light = np.exp(.15 * lock.clip(-2, 2) + .08 * rng.normal(size=n).clip(-2, 2))[:, None]
    shift = np.exp(np.outer((.09 * warm + .05 * rng.normal(size=n)).clip(-.25, .25), (0, 1., 1.3)))          # redder and more golden locks
    pale = main.min(1, keepdims=True) > .3
    shift = np.where(pale, 1 + (shift - 1) * .15, shift)
    light = np.where(pale, 1 + (light - 1) * pal.get('lively', .45), light)
    main, tip = main * light * shift, tip * light * shift
    glint = (rng.random(n) < pal.get('glint', .075))[:, None] & ~pale          # one hair in thirteen is lighter: that is how one sees that it is hair
    main, tip = np.where(glint, main * 1.35 + (.055, .040, .026), main), np.where(glint, tip * 1.5 + (.10, .075, .050), tip)
    t = STEPS
    wool = pal.get('deep', .45)          # how far up the wool's colour shows
    C = np.stack([under * .75, under, under * wool + main * (1 - wool), main, tip], 1)
    u = rng.random(n)
    on_head = (ramp(H2.headco(c, q['root'])[:, 2], -.02, .12) * (q['stiff'] > .5))
    dark = dark * (1 - .80 * on_head)          # no black hairs in the face and at the crown, where a row of them would draw a line
    hq = H2.headco(c, q['root'])
    crown = ramp(hq[:, 1], .13, .20) * on_head * ramp(q['long'], .045, .13)          # the standing hair of the crown shades itself: a little lighter, and it reads as one with the forehead
    main, tip = (v * (1 + .22 * crown)[:, None] for v in (main, tip))
    d, r = u < dark, (u >= dark) & (u < dark + grizzle)
    C[d, 3], C[d, 4] = main[d] * .50, SOOT * .7
    C[r, 3], C[r, 4] = (.50, .37, .22), main[r] * .35
    short = np.maximum(ramp(q['long'], .045, .018), .85 * on_head)[:, None, None]          # short hair shows no wool, nor does the face: no dark spots in the cheeks
    C = C * (1 - short) + np.stack([main * .9, main, main, main, C[:, 4]], 1) * short
    C[q['stiff'] < .2] = pal['whisker']
    assert len(t) == 5
    return C.clip(.002, .93).astype('f4')


def skin_colours(c, P, N, name, ear=None):
    """What is under the hair: the same zones, the wool's colour, darker."""
    pal, tip = COATS[name], P + (0, -.03, -.05)
    line = tail_line(c)
    tip = tip - np.outer(ramp(.24 - H2.along(P[:, 1:], line[:, 1:])[0], 0, .05) * ramp(-P[:, 2], .96, 1.10) * .38, (0, 0, 1))
    m = masks(c, P, N, tip, np.zeros((len(P), 2)), ear)
    C = np.zeros((len(P), 3))
    for k in ORDER:
        if k in m:
            w = np.clip((m[k][:, None] - .5) / .5 + .5, 0, 1) if k in ('white', 'stocking', 'line') else m[k][:, None]
            head_ = .55 * ramp(H2.headco(c, P)[:, 2], -.05, .10)[:, None]          # under the crown's standing hair the skin is as light as the hair: no dark line where it begins
            C = C * (1 - w) + (.62 * A(pal[k]['main']) if min(pal[k]['main']) > .3 else (.55 * A(pal[k]['under']) + .15 * A(pal[k]['main'])) * (1 - head_) + 1.5 * A(pal[k]['main']) * head_) * w
    return C


def ear_skin(c, P, name):
    pal, (inside, v, a) = COATS[name], ear_places(c, P).T
    w = inside[:, None]
    foot = ramp(v, .34, .20)[:, None]          # outside, the ear's foot stands behind the crown's hair and is seen between its locks: as light as that hair
    end = ramp(v, .82, .93)[:, None]          # the hair is thin at the very tip: the skin there has its colour
    return (A(pal['earskin']) * (1 - end) + .8 * A(pal['earin']['main']) * end) * w * (1 - .25 * ramp(np.abs(a), .5, 1))[:, None] + (A(pal['earskin_out']) * (1 - foot) + .9 * A(pal['back']['main']) * foot) * (1 - w)
