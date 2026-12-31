# SPDX-License-Identifier: MIT
"""How one rides the gryphon in the air, on its perch and in its fights; on the ground it is ridden as a horse is. art/anim/rider.py asks (`others`).

  saddle_air_*           a seat for every look of the flight. The parts are the pegasus's (art/pegasus/anim/seat.py), solved on what this back does. The game leans the rider's place with the
                         animal, so a lean isn't in here; only on the way up from the ground and down to it the clip carries it itself, and the rider with it.
  saddle_air_perch*      its back lies half a metre lower and further ahead there than the rider's place: the seat goes with it
  saddle_air_strike*     the fall onto a prey: flat on the neck, both fists shut, and through the blow
  saddle_talons, saddle_beak
  bare_air_*             the way home from the nest without a saddle (out/mounts/two/notes/GRY-BARE.md): a hand lower, the legs round the barrel and trailing, both hands in the feathers of the neck

What plays once ends still: the picture it ends with stays for another second."""
import math
import sys
import types
from pathlib import Path

import numpy as np

HOLDS = 1.0                                                        # seconds the last picture stays
BACK = np.array([0, -.048, .018])                                  # from the seat in the saddle to the bare back
FEATHERS = np.array([.085, 1.985, .500])                           # the wrist of a hand that holds the feathers over the withers
MANE = np.array([.115, 2.045, .735])                               # and further up the neck, in the fall
DIVES = np.array([.109, 2.020, .685])                              # the same, a hand nearer: in the dive, for a player's arms
GRIP = np.array([.085, 1.980, .383])                               # the wrist of a fist that is closed on the pommel's rim (top y 1.955 at z .42)
HANGS = np.array([.430, 1.120, .215])                              # the ball of a foot that hangs beside the barrel


LOW = ("saddle_gallop", "saddle_air_stoop", "saddle_air_offrun", "saddle_air_hard_down")          # so far forward that the arms have no room before the pommel


def along(st, sc, s, far=.37, gives=.30):
    """The wrist of a hand in the feathers of the neck. It runs up and down the neck with the stride, as a jockey's hands do: the chest rocks, and the arm keeps about `far` metres from shoulder to wrist."""
    a = np.radians(sc.cp + np.zeros(st.n))
    shoulder = sc.pelvis + np.stack([np.full(st.n, s * .17), .44 * np.cos(a), .44 * np.sin(a)], 1)
    side = [s, 1, 1]
    low, high = (st.at(p * side + [0, 0, .03 * (s > 0)], st.withers) for p in (FEATHERS, MANE))
    at = lambda u: low + (high - low) * u[:, None]
    u = np.zeros(st.n)
    for _ in range(12):
        d = np.linalg.norm(at(u) - shoulder, axis=1)
        up = (np.linalg.norm(at(u + .01) - shoulder, axis=1) - d) / .01
        want = far + gives * (np.linalg.norm(at(np.full(st.n, .5)) - shoulder, axis=1) - far)
        u = np.clip(u + (want - d) / np.maximum(up, .08), 0, 1.25)
    return st.soft(at(u), .03)


def over(r, out):
    """There are no reins: a hand that would hold them, over the pommel, is closed on its rim, or in the feathers further up where they lie on the neck. What reaches further stays as it is."""
    def held(part, low):
        def sits(st, stride):
            sc = part(st, stride)
            for s in (-1, 1):
                far = np.linalg.norm(sc.hand[s] - st.at(r.REIN[s]), axis=1)
                w = r.smooth_all(far, .20, .30)[:, None]
                to = (st.at(DIVES * [s, 1, 1] + [0, 0, .03 * (s > 0)], st.joint("neck_002")) if low == "still" else along(st, sc, s)) if low else st.at(GRIP * [s, 1, 1])
                sc.hand[s] = sc.hand[s] * w + to * (1 - w)
                if low:
                    sc.elbow[s] = np.array([s * .62, -.50, .42])
            return sc
        sits.__dict__.update(vars(part))
        return sits
    return {n: (clips, part if n.startswith(("bare", "saddle_air_strike")) else held(part, n.startswith(LOW) and ("still" if "stoop" in n else "runs")), loop) for n, (clips, part, loop) in out.items()}


def flight(r):
    """The pegasus's seats: its file wants the pegasus's own clips and work folder beside it, and none of that is needed for the parts."""
    names = "fly crash water ground link stand swoop".split()
    put = {n: types.ModuleType(n) for n in names} | {"rider": r}
    put["fly"].BANK, put["fly"].R, put["fly"].KEEP = dict(glide=44., flap=34., flap_hard=28., hover=9., brake=24., stoop=44.), None, "/none/none"
    put["water"].LATE, put["swoop"].LATE = .05, 0.
    was, path = {n: sys.modules.get(n) for n in put}, list(sys.path)
    file = Path(__file__).resolve().parents[1] / "pegasus/anim/seat.py"
    m = types.ModuleType("gryphon_flight")
    m.__file__ = str(file)
    try:
        sys.modules.update(put)
        exec(compile(file.read_text(encoding="utf-8"), str(file), "exec"), vars(m))
    finally:
        sys.path[:] = path
        for n, x in was.items():
            sys.modules.pop(n) if x is None else sys.modules.update({n: x})
    return m


def clips(r, has):
    """{name: (its clips, part, loop)}. r: the module rider.py; has: {clip: the clip that is played for it}."""
    m = flight(r)
    r.LAP = .31                                                    # the legs hang steep here: half-way down the thigh is out of the hand's reach
    K, smooth = r.keyed, r.smooth_all
    level = m.score

    def score(state, st, turn, climb):
        """On the way up and down the clip carries the lean: the seat of the hover leans back with it."""
        sc = level(state, st, turn, climb)
        if state == "hover":
            p = st.soft(st.pitch, .05)
            sc.pp, sc.cp, sc.hp = sc.pp + p, sc.cp + p, sc.hp + p
        return sc

    def carried(part):
        def made(st, stride):
            m.score = score
            try:
                return part(st, st, 0.)
            finally:
                m.score = level
        return made

    def look(state, turn=0., climb=0.):
        return lambda st, stride: level(state, st, turn, climb)

    def on(sc, **more):
        for k, v in more.items():
            setattr(sc, k, getattr(sc, k) + v)
        return sc

    def slides(sc, w, way):
        """The hips along the back by `way` (right, up, ahead), as much as w."""
        sc.pelvis = sc.pelvis + np.einsum("nab,nb->na", sc.seat.M[:, :3, :3], np.outer(w, way))
        return sc

    # ---------------------------------------------------------------------------------------------------- the perch
    def leans(sc, st, w):
        """Its back stands sixty degrees up there. Whoever sat as on level ground would lie back between the wings: so the chest goes to the neck, over bent elbows; the hips stay in the saddle and the hands on the pommel."""
        w = w * np.ones(st.n)
        on(sc, pp=29 * w, cp=62 * w, hp=14 * w, slump=8 * w, shrug=2 * w)
        slides(sc, w, [0, .004, .012])
        for s in (-1, 1):
            sc.elbow[s] = np.asarray(sc.elbow[s]) * (1 - w[:, None]) + np.array([s * .78, -.52, -.34]) * w[:, None]
        return sc

    def catch(st, stride):
        """Back against the braking with the feet ahead, over the neck as it stands up, onto it as the talons take hold, pressed down as the hind paws come under it, and up again."""
        t = st.t
        sc = r.mixed(level("hover", st, 0., -.2), r.rest_of(st), smooth(t, .55, 1.15))
        back = K(t, (0, 0), (.16, .5), (.30, .7), (.52, 0), (9, 0))
        go = K(t, (0, 0), (.62, 0), (.80, 1), (.88, 1), (1.16, .1), (1.4, 0), (9, 0))
        deep = K(t, (0, 0), (.86, 0), (1.05, 1), (1.14, 1), (1.62, 0), (9, 0))
        on(sc, pp=-9 * back + 9 * go + 2 * deep, cp=-13 * back + 15 * go + 7 * deep, hp=9 * back - 6 * go + 7 * deep, slump=5 * go + 9 * deep, shrug=3 * back + 5 * go, reach=4 * back + 6 * go, heel=7 * back + 3 * go)
        slides(slides(sc, go, [0, .010, .035]), deep, [0, -.012, .005])
        for s in (-1, 1):
            sc.hand[s] = sc.hand[s] + np.einsum("nab,nb->na", st.M[:, :3, :3], np.outer(go, [0, -.005, .035]))
        sc.give = 1.3
        return leans(sc, st, .55 * smooth(t, .28, .66) + .45 * smooth(t, .72, 1.12))

    def clear(sc, st):
        """The right hand lies on the pommel, not on the thigh: the closed wing stands right beside that."""
        sc.on[1] = np.ones(st.n)
        sc.hand[1] = st.at(r.REIN[1] + [-.045, -.010, -.030])
        return sc

    def rests(st, stride):
        """On the ledge: one hand holds, the other lies on the pommel, and there is a lot to see down there."""
        sc = r.sit_still(st, stride)
        T = st.t[-1]
        far = np.tanh(1.8 * r.wander(T, 41, (1, 2))(st.t))
        return leans(on(clear(sc, st), hy=13 * far, cy=4 * far, hp=5 + 3 * np.abs(far)), st, 1.)

    def looks(st, stride):
        """They look where it looks, a little later and not as far."""
        sc = r.sit_still(st, stride)
        H = st.joint("head")
        yaw = np.degrees(np.unwrap(np.arctan2(H[:, 0, 2], H[:, 2, 2])))
        yaw = st.soft(yaw - yaw[0], .12, .26)
        return leans(on(clear(sc, st), hy=.42 * yaw, cy=.16 * yaw, hp=4.), st, 1.)

    def leaves(st, stride):
        """Down with it as it gathers, pressed into the saddle by the leap, light as it opens its wings."""
        t = st.t
        sc = r.mixed(r.rest_of(st), level("flap", st, 0., .3), smooth(t, .20, .85))
        dip = K(t, (0, 0), (.06, 0), (.26, 1), (.34, 1), (.48, 0), (9, 0))
        leap = K(t, (0, 0), (.32, 0), (.47, 1), (.56, 1), (.86, 0), (9, 0))
        light = K(t, (0, 0), (.55, 0), (.76, 1), (.82, 1), (1.12, 0), (9, 0))
        on(sc, pp=5 * dip + 7 * leap - 2 * light, cp=5 * dip + 12 * leap - 5 * light, hp=-9 * dip - 5 * leap + 3 * light, slump=4 * dip + 7 * leap, reach=5 * dip + 5 * leap, heel=4 * leap)
        slides(slides(sc, leap, [0, -.008, .020]), light, [0, .018, .004])
        sc.give = 1.3
        return leans(sc, st, 1 - smooth(t, .34, .74))

    def over(st, stride):
        """It pulls itself over the edge: forward over the neck with the pull, then the hips take what the hind legs give."""
        t = st.t
        sc = r.rest_of(st)
        pull = K(t, (0, 0), (.10, 0), (.50, 1), (.80, .9), (1.25, 0), (9, 0))
        push = K(t, (0, 0), (.74, 0), (.96, 1), (1.02, 1), (1.36, 0), (9, 0))
        on(sc, pp=6 * pull - .35 * st.pitch, cp=6 * pull + 5 * push - .4 * st.pitch, hp=-7 * pull + 4 * push, slump=3 * pull + 5 * push, reach=6 * pull, heel=3 * push)
        slides(sc, pull, [0, .008, .022])
        sc.give = 1.2
        return leans(sc, st, 1 - smooth(t, .45, 1.2))

    # ---------------------------------------------------------------------------------------------------- the fights
    def grips(sc, st):
        for s in (-1, 1):
            sc.hand[s] = st.at(GRIP * [s, 1, 1])
        return sc

    def clings(st):
        """For their life: flat along the neck, chin down, elbows in, both fists shut, knees dug in."""
        sc = level("stoop", st, 0., -1.)
        on(sc, pp=3., cp=6., slump=5., shrug=6., hp=4., heel=4.)
        sc.knee = np.array([.86, .10, .62])
        for s in (-1, 1):                                                                                                       # both fists in the feathers ahead of the pommel
            sc.hand[s] = st.at(MANE * [s, 1, 1] + [0, 0, .03 * (s > 0)], st.joint("neck_002"))
            sc.elbow[s] = np.array([s * .62, -.50, .42])                                                                         # told in the chest, which lies on its front: this is down
        T, t = max(st.t[-1], .3), st.t
        n = max(round(T / .15), 1)                                                                                              # the wind shakes them, whole knocks in a round
        a, b = np.sin(r.TAU * n * t / T), np.sin(r.TAU * (n + 2) * t / T + 1.1)
        return on(sc, cp=.8 * a + .5 * b, cr=.7 * b, hr=.6 * a, hp=.6 * b)

    def falls(st, stride):
        return clings(st)

    def tips(st, stride):
        return r.mixed(grips(level("glide", st, 0., -.5), st), clings(st), smooth(st.t, .04, .46))

    def blow(st, stride):
        """The talons hit: the neck comes up at them and they go into it, then the wings catch and press them deep into the saddle."""
        t = st.t
        held, w, out = clings(st), K(t, (0, 0), (.09, .85), (.18, .85), (9, .85))[:, None], np.outer(K(t, (0, .11), (.09, .11), (.18, -.035), (9, -.035)), [0, 0, 1])
        for s in (-1, 1):                                                                                                       # the neck shoots ahead under them: they keep hold of it, further back
            held.hand[s] = held.hand[s] * (1 - w) + (st.at(MANE * [s, 1, 1], st.withers) + np.einsum("nab,nb->na", st.withers[:, :3, :3], out)) * w
        sc = r.mixed(held, grips(level("flap_hard", st, 0., .6), st), smooth(t, .20, .60))
        go = K(t, (0, 0), (.07, 0), (.17, 1), (.21, 1), (.38, 0), (9, 0))
        deep = K(t, (0, 0), (.15, 0), (.28, 1), (.36, 1), (.62, 0), (9, 0))
        on(sc, pp=4 * go - 5 * deep, cp=7 * go - 8 * deep, hp=-11 * go + 11 * deep, slump=4 * go + 9 * deep, shrug=5 * go + 4 * deep, cr=4 * go, heel=5 * deep)
        slides(slides(sc, go, [0, .012, .022]), deep, [0, -.020, -.006])
        sc.give = 1.4
        return sc

    def away(st, stride):
        return grips(r.mixed(level("flap_hard", st, 0., .6), level("flap", st, 0., 0.), smooth(st.t, .25, 1.05)), st)

    def strikes(st, stride):
        """It stands up for a moment and comes down with both feet: up its neck, over the pommel, and back."""
        t = st.t
        sc = r.rest_of(st)
        steep = np.clip(-st.soft(st.pitch, .025) / 31, 0, 1)
        down = K(t, (0, 0), (.38, 0), (.56, 1), (.64, 1), (1.02, 0), (9, 0))
        on(sc, pp=9 * steep + 4 * down, cp=30 * steep - .10 * st.pitch + 14 * down, hp=-4 * steep + 5 * down, slump=3 * steep + 8 * down, reach=9 * steep + 4 * down, heel=5 * steep + 3 * down)
        slides(sc, steep, [0, .020, .050])
        for s in (-1, 1):
            far = st.at(r.REIN[s] + [s * .010, .030, .075])
            sc.hand[s] = sc.hand[s] * (1 - steep)[:, None] + far * steep[:, None]
            sc.elbow[s] = np.array([s * .60, -.66, -.46])
        sc.give = 1.2
        return sc

    def snaps(st, stride):
        """The bite: it draws back and shoots ahead, and the chest is left behind."""
        t = st.t
        sc = r.rest_of(st)
        draws = K(t, (0, 0), (.05, .4), (.14, 1), (.20, 1), (.32, 0), (9, 0))
        after = K(t, (0, 0), (.24, 0), (.40, 1), (.47, 1), (.82, 0), (9, 0))
        on(sc, cp=7 * draws + 11 * after, pp=2 * draws + 4 * after, hp=-3 * draws - 2 * after, slump=3 * after, reach=3 * draws + 7 * after, shrug=2 * after)
        slides(sc, after, [0, .004, .018])
        sc.give = 1.4
        return sc

    # ---------------------------------------------------------------------------------------------------- without a saddle
    def bare(part, ahead=0., up=0., low=7., near=0.):
        """The same part on the bare back. ahead, up: metres the feet are taken along by the wind; low: degrees the chest lies lower; near: metres the hands hold further back."""
        def sits(st, stride):
            sc = part(st, stride)
            w = np.ones(st.n)
            slides(sc, w, BACK)
            on(sc, cp=low, pp=.35 * low, slump=4., hp=-.3 * low, arch=-1., reach=4.)
            swing, bob = st.follow(st.jolt(2, .05), 9, .4), st.follow(st.jolt(1, .04), 11, .35)
            sc.supple, sc.heel, sc.fist = .05, np.zeros(st.n) - 7., np.ones(st.n)
            for s in (-1, 1):
                off = np.stack([0 * w, up + .012 * bob, ahead - .035 * swing + s * .012], 1)                                     # never both the same
                sc.toe[s] = st.at(HANGS * [s, 1, 1]) + np.einsum("nab,nb->na", st.M[:, :3, :3], off)
                sc.free[s] = np.ones(st.n)
                sc.bare[s] = np.array([s * .62, .30, 1.0])
                sc.on[s] = np.ones(st.n)
                sc.hand[s] = st.at(FEATHERS * [s, 1, 1] + [0, .006 * (s > 0) - .25 * near, .035 * (s > 0) - near], st.withers)                      # one fist a little before the other
                sc.elbow[s] = np.array([s * .70, -.55, -.42])
            return sc
        return sits

    def misses(st, stride):
        """The ledge wasn't there: the animal throws itself back, the rider goes on forward over the hold, is caught by it, and looks down at the rock they left."""
        up, on = smooth(st.t, .26, .85), smooth(st.t, 1.75, 2.6)
        sc = r.mixed(r.mixed(level("hover", st, 0., 0.), level("flap_hard", st, 0., .7), up), level("flap", st, 0., 0.), on)
        thrown, down = smooth(st.t, .20, .48) * (1 - smooth(st.t, .52, 1.05)), smooth(st.t, .75, 1.1) * (1 - smooth(st.t, 1.5, 2.15))
        sc.cp += 15 * thrown
        sc.pp += 6 * thrown
        sc.hp += -9 * thrown + 9 * down
        sc.hy += -20 * down
        sc.cy += -6 * down
        return sc

    out = {}

    def put(name, clip, part, loop=True, seconds=HOLDS):
        if clip not in has:
            return
        if not loop:
            def ends(st, stride, part=part):
                return part(st, stride)
            ends.stays = True                                                                                                    # it goes over into another pose and ends there
            part = ends
            r.bareback.SECONDS[name] = LONG[clip] + seconds
        out[name] = ((has[clip], 1),), part, loop

    for state, base in (("glide", "glide"), ("flap", "flap"), ("flap_hard", "hard"), ("hover", "hover")):
        up, down = ("_rise", "_sink") if state == "hover" else ("_climb", "_dive")
        for way, clip, turn, climb in (("", "", 0, 0), ("_left", "_left", -1, 0), ("_right", "_right", 1, 0), ("_up", up, 0, 1), ("_down", down, 0, -1)):
            put(f"saddle_air_{base}{way}", state + clip, look(state, turn, climb))
    for way, turn in (("", 0), ("_left", -1), ("_right", 1)):
        put("saddle_air_brake" + way, "brake" + way, look("brake", turn))
        put("saddle_air_stoop" + way, "stoop_dive" + way, look("stoop", turn, -1))
    put("saddle_air_offrun", "takeoff_run", lambda st, stride: r.mixed(r.two_point(st, stride), level("flap", st, 0., .6), np.full(st.n, .35)))
    put("saddle_air_downrun", "touchdown_run", lambda st, stride: r.mixed(r.sit_canter(st, stride), level("brake", st, 0., 0.), np.full(st.n, .45)))
    once = lambda name, clip, part: put(name, clip, part, False)  # noqa: E731
    surge = lambda st, stride: m.surge(st, 0., 0.)  # noqa: E731
    once("saddle_air_takeoff", "takeoff", carried(m.rise))
    once("saddle_air_landing", "landing", carried(m.settle))
    for n in ("surge", "again"):
        once("saddle_air_" + n, "surge_up", surge)
        once("bare_air_" + n, "surge_up", bare(surge, -.10, .03, 9.))
    once("saddle_air_leap", "leap_fly", lambda st, stride: r.mixed(level("flap_hard", st, 0., .7), m.surge(st, 0., 0.), smooth(st.t, 0., .35)))
    for n in ("struck", "struck_again"):
        once("saddle_air_" + n, "hit_air", lambda st, stride: m.struck(st, 0., 0.))
    once("saddle_air_crash", "crash", lambda st, stride: m.thrown(st, True))
    once("saddle_air_crash_down", "crash_down", lambda st, stride: m.thrown(st, False))
    once("saddle_air_wateroff", "water_off", lambda st, stride: m.risen(st, 0., 0.))
    once("saddle_air_waterin", "water_in", lambda st, stride: m.plunged(st))
    once("saddle_air_roll_left", "roll_left", lambda st, stride: m.rolled(st, -1))
    once("saddle_air_roll_right", "roll_right", lambda st, stride: m.rolled(st, 1))
    once("saddle_air_perch_in", "perch_in", catch)
    put("saddle_air_perch", "perch", rests)
    put("saddle_air_perch_look", "perch_look", looks)
    once("saddle_air_perch_spring", "perch_spring", leaves)
    once("saddle_air_perch_over", "perch_over", over)
    once("saddle_air_strike_in", "strike_in", tips)
    put("saddle_air_strike", "strike", falls)
    once("saddle_air_strike_hit", "strike_hit", blow)
    once("saddle_air_strike_out", "strike_out", away)
    once("saddle_air_circle_back", "circle_back", misses)
    once("saddle_talons", "talons", strikes)
    once("saddle_beak", "beak", snaps)
    put("bare_air_glide", "glide", bare(look("glide"), -.07, .02))
    put("bare_air_flap", "flap", bare(look("flap"), -.09, .03, 8.))
    put("bare_air_hard", "flap_hard", bare(look("flap_hard"), -.13, .05, 9.))
    put("bare_air_hover", "hover", bare(look("hover"), -.03, .01, 8.))
    once("bare_air_circle_back", "circle_back", bare(misses, -.08, .03, 9.))
    once("bare_air_takeoff", "takeoff", bare(carried(m.rise), -.03, .01, 6.))
    once("bare_air_landing", "landing", bare(carried(m.settle), .02, .01, 5.))
    once("bare_air_perch_in", "perch_in", bare(catch, .05, .03, 4., .035))
    put("bare_air_perch", "perch", bare(rests, 0., 0., 4., .035))
    once("bare_air_perch_spring", "perch_spring", bare(leaves, -.06, .02, 5., .040))
    return out


LONG = dict(takeoff=2.2833, landing=3.1, surge_up=1.6167, leap_fly=1.6333, hit_air=1.75, crash=2.1, crash_down=2.1, water_off=1.6667, water_in=1.9, roll_left=1.35, roll_right=1.35, perch_in=1.7, perch_spring=1.2, perch_over=1.6, circle_back=2.6,
            strike_in=.6, strike_hit=.7, strike_out=1.2, talons=1.2, beak=1.0)                                                    # seconds of what plays once
