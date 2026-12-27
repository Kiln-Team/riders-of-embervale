# SPDX-License-Identifier: MIT
"""How the mod steers the looks: the numbers the test flight uses and write_clips.py hands on in models/flight.json. One place, so that film, measurements and mod agree."""
import math

import fly
import link
import stroke

FADE = dict(flap=.90, glide=.80, flap_hard=.60, hover=.85, brake=.60, stoop=.45,       # seconds of the blend into a state
            takeoff=.32, landing=.50, crash=.07, crash_down=.07, takeoff_run=.45, touchdown_run=.45, gallop_slow=.55, idle=.35, walk=.35, trot=.35, canter=.35, canter_slow=.35, gallop=.35, hover_off=.30, harder=.35, easier=.35, rein_in=.30, tuck=.25, unfurl=.25, surge_up=.40, leap_fly=.24, water_off=.22, water_in=.18, hit_air=.10, roll_left=.12, roll_right=.12)
# A straight fade has a corner where it begins and where it ends, as sharp as the two pictures are far apart then. So it ends as the wing goes through level: the strong beat's on the way down, the first beat's of the flapping on the way up again. Out of the glide the first beat swells with it.
LEAN = dict(surge_up=.50, hit_air=.50)                                           # seconds in which the mod goes over into the lean of a look, where that isn't its FADE: out of the hover the nose has 16 degrees to come down
CURVE = 'Linear'                                                   # how the weight runs over that time: as Kiln cooks every state, so that films and measurements show what the game will. The engine knows softer ones (out/pegasus/KILN-ASK.md, 2)
SEAT = .38                                                         # seconds in which the rider goes over from one seat to the next: Kiln's own number for a pose is .15, too short here
CURVES = dict(Linear=lambda s: s, SmoothStep=lambda s: s * s * (3 - 2 * s), SmootherStep=lambda s: s * s * s * (s * (6 * s - 15) + 10))
LEAVE = (.80, .98)                                                 # the part of a beat in which the wings may stop beating: rising, nearly level
HOVER = dict(turnRateAtTurn1=90., riseAtClimb1=5., sinkAtClimbMinus1=4.)      # degrees a second, metres a second: how fast the hovering clips look
# What to show when. Speeds in m/s, a first proposal that only flying can prove. hold: stay at least this long, or the animal flutters between two looks
WHEN = dict(
    hover=dict(show='slower than 4 and no wish to go faster', hold=1.1),
    flap=dict(show='4 to 15, or climbing', hold=1.5),
    flap_hard=dict(show='the player asks for speed, or climbs with the reins loose; until 20', hold=1.2),
    glide=dict(show='faster than 9 and neither climbing nor asking for speed; every dive', hold=1.5),
    brake=dict(show='the player reins in from more than 6; ends in hover below 4', hold=.6),
    stoop=dict(show='downhill and faster than 25, until slower than 22 or level', hold=.8))
REIN, SPRING = 5., dict(turn=4.2, climb=3.6)                       # per second: the rein gives way first, then a critically damped spring. No jump in value, in speed or in what pulls
BANK, BEATS = dict(fly.BANK, **{s: fly.BANK[q['b']] for s, q in link.LINKS.items()}), fly.BEATS


def weight(since, state):
    """How much of a state shows, `since` seconds after it began."""
    return CURVES[CURVE](min(max(since / FADE[state], 0.), 1.))


def turn_of(state, speed, rate):
    """`turn` of a turn that looks right for its speed (m/s) and turn rate (degrees a second, right is +)."""
    return max(-1., min(1., math.degrees(math.atan(speed * math.radians(rate) / 9.81)) / BANK[state]))


def climb_of(nose):
    """`climb` for a nose this many degrees above (+) or below level flight. A dive is twice as steep as a climb: work with degrees and divide last, or the animal jerks as it passes through level."""
    return max(-1., min(1., nose / fly.PITCH[1 if nose > 0 else -1]))


def beat(t, state='flap'):
    """Where in a beat (0 to 1) a flapping state stands t seconds after it began."""
    T = fly.STATES[state][1] / BEATS[state]; return (t % T) / T
