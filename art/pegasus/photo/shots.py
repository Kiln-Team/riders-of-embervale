# SPDX-License-Identifier: MIT
"""The pictures: which pose, where the camera stands, which light. The light setups (dusk, dawn, dark hall) are those of the horse's gallery. Blender axes: the horse looks along -Y, its left is +X."""
import math

D = dict
SUN, SUN2 = (-.55, .83, .10), (.62, .76, .085)
DUSK = D(env=D(ramp=[(0, (.03, .028, .02)), (.48, (.09, .075, .06)), (.505, (.75, .42, .22)), (.56, (.62, .42, .34)), (.70, (.26, .30, .44)), (1, (.10, .16, .34))], k=.75, glow=D(dir=SUN, p=60, c=(3.2, 1.7, .7))),
         sky=D(ramp=[(0, (.10, .07, .05)), (.497, (.26, .11, .05)), (.515, (.40, .165, .06)), (.55, (.21, .115, .09)), (.62, (.075, .080, .13)), (.8, (.03, .045, .10)), (1, (.02, .03, .08))], k=.8, glow=D(dir=SUN, p=18, c=(.62, .24, .055)), cloud=D(k=.55, c=(.42, .17, .09), s=2.0, scale=(1, 1, 8), lo=.50, hi=.74)))
DAWN = D(env=D(ramp=[(0, (.03, .032, .03)), (.48, (.08, .085, .085)), (.505, (.62, .58, .50)), (.56, (.50, .54, .60)), (.70, (.24, .32, .46)), (1, (.10, .17, .32))], k=.85, glow=D(dir=SUN2, p=60, c=(2.6, 2.0, 1.3))),
         sky=D(ramp=[(0, (.06, .07, .08)), (.497, (.17, .16, .16)), (.515, (.27, .22, .17)), (.55, (.115, .155, .22)), (.64, (.040, .075, .150)), (.8, (.020, .040, .090)), (1, (.02, .035, .08))], k=.85, glow=D(dir=SUN2, p=44, c=(.80, .42, .11)), cloud=D(k=.6, c=(.25, .22, .22), s=1.9, scale=(1, 1, 8), at=(3, 1, 0), lo=.50, hi=.76)))
MEADOW = D(c0=(.022, .020, .014), c1=(.070, .060, .042), rough=.95, grain=.8, bump=.16, size=260, rise=5, side=(.022, .027, .013))
GRASS = D(c0=(.018, .030, .012), c1=(.090, .095, .045), h=.30, n=520, step=.75, track=1.25)
ENV = [(0, (.03, .026, .022)), (.44, (.06, .05, .045)), (.53, (.28, .25, .22)), (.66, (.95, .92, .86)), (.80, (.30, .36, .48)), (1, (.22, .30, .48))]


def ridge(at, seed=9, turn=0.):
    return D(at=at, seed=seed, turn=turn, rows=[(420, 64, (.088, .100, .130), 0), (300, 34, (.055, .064, .085), 0), (190, 14, (.026, .032, .042), 0)])


def sun(k, d, c=(1, .60, .32)):
    return D(type='SUN', dir=[-d[0], -d[1], -d[2] - .10], k=k, c=c, size=.025)


def hall(k=.42, glow=None, floor=(.018, .019, .025), hor=(.018, .019, .025), top=(.006, .007, .010)):
    s = D(ramp=[(0, floor), (.495, floor), (.505, hor), (.60, [(a + b) / 2 for a, b in zip(top, hor)]), (.8, top), (1, top)], k=1)
    if glow:
        s['glow'] = glow
    return D(env=D(ramp=ENV, k=k), sky=s)


def meadow(cam, pose, world=DAWN, s=SUN2, k=10, **x):
    left = cam['eye'][0] > 0; a = [-26, 9, -9, 34] if left else [-9, 27, -9, 34]; b = [-75, 30, 34, 95] if left else [-30, 75, 34, 95]
    return D(res=[1920, 1080], cam=cam, animals=[D(pose=pose)], ground=MEADOW, grass=[D(GRASS, area=a), D(GRASS, area=b, step=1.9, big=2.0)], ridges=ridge((4 if left else -4, -6), turn=math.atan2(cam['target'][0] - cam['eye'][0], cam['eye'][1] - cam['target'][1])), fog=D(d=380, c=(.12, .125, .14)), world=world, lights=[sun(k, s)] + x.pop('lamps', []), exposure=x.pop('exposure', .3), **x)


FILL = lambda x, k=620: D(type='AREA', loc=(x, -7, 4.8), to=(0, -.5, 2.0), k=k, size=3.2, c=(.86, .92, 1))
SHOTS = {
    'front': meadow(D(eye=(3.3, -10.6, 1.75), target=(.12, -.30, 2.66), lens=37), 'alight', world=DUSK, s=SUN, k=11, lamps=[FILL(5.5, 900)], exposure=.4),
    'sky': D(res=[1920, 1080], cam=D(eye=(-4.6, 7.4, -3.4), target=(.05, .1, 2.35), lens=36), animals=[D(pose='soar')], world=D(DAWN, sky=D(DAWN['sky'], k=1.5)), lights=[sun(9, (-.62, .76, .085)), D(type='AREA', loc=(-5, 6, -7), to=(0, 0, 2), k=1500, size=6, c=(.88, .90, 1))], exposure=.45),
    'side': meadow(D(eye=(10.6, -3.6, 1.9), target=(-.05, .05, 2.75), lens=40), 'side', world=DAWN, s=(-.62, .76, .085), lamps=[FILL(7, 900)]),
    'folded': meadow(D(eye=(6.3, -5.6, 1.25), target=(-.05, .02, 1.42), lens=50), 'stand', world=DAWN, s=(-.62, .76, .085), lamps=[FILL(5.5, 620)]),
    'ride': meadow(D(eye=(1.5, 6.4, 3.5), target=(.05, -.6, 1.95), lens=38), 'stand', world=DAWN, s=(.62, .76, .285), lamps=[D(type='AREA', loc=(5.5, 7, 5.8), to=(0, .5, 2.0), k=620, size=3.2, c=(.86, .92, 1))]),
    'close': D(res=[1920, 1080], cam=D(eye=(3.7, -3.3, 2.55), target=(.86, -.22, 2.62), lens=55, f=5.6), animals=[D(pose='alight')], fog=D(d=16, c=(.020, .021, .027)), world=hall(.5, D(dir=(-.55, .8, .03), p=9, c=(.060, .040, .030))),
               lights=[D(type='AREA', loc=(5.4, -5.2, 5.6), to=(.8, -.3, 2.6), k=560, size=1.6, c=(1, .95, .87)), D(type='AREA', loc=(-2.0, 3.6, 5.8), to=(.8, 0, 2.8), k=700, size=1.4, c=(1, .78, .55)), D(type='AREA', loc=(4.6, 3.4, 2.4), to=(.8, 0, 2.4), k=300, size=1.6, c=(.72, .84, 1))]),
    'turn': D(res=[1280, 720], cam=D(eye=(0, -13.4, 2.9), target=(0, 0, 1.86), lens=46), animals=[D(pose='stand', yaw=-38)], ground=D(c0=(.014, .012, .012), c1=(.042, .035, .032), rough=.82, grain=.75, bump=.05, size=140), fog=D(d=24, c=(.058, .061, .077)), world=hall(.55, D(dir=(0, 1, .12), p=16, c=(.050, .053, .067))),
              lights=[D(type='AREA', loc=(-6, -9, 7.5), to=(0, 0, 1.8), k=2300, size=3.6, c=(1, .95, .88)), D(type='AREA', loc=(8, -6, 3.0), to=(0, 0, 1.6), k=700, size=5, c=(.70, .82, 1)), D(type='AREA', loc=(-6.5, 7, 6), to=(-1, 0, 2.0), k=1300, size=2.6, c=(1, .86, .70)), D(type='AREA', loc=(6.5, 7, 6), to=(1, 0, 2.0), k=1300, size=2.6, c=(.80, .88, 1))], exposure=.25),
}
SHEET = D(res=[720, 540], world=hall(.75, D(dir=(0, 1, .12), p=4, c=(.050, .056, .072)), floor=(.040, .045, .058), hor=(.052, .058, .074), top=(.020, .023, .034)), exposure=.25,
          lights=[D(type='SUN', dir=[.45, .62, -.75], k=3.2, c=(1, .95, .88), size=.05), D(type='SUN', dir=[-.7, .2, -.25], k=.9, c=(.72, .83, 1), size=.4), D(type='SUN', dir=[-.2, -.8, -.5], k=1.6, c=(1, .88, .74), size=.1), D(type='SUN', dir=[-.2, -.1, 1], k=.9, c=(.80, .88, 1), size=.5)])
