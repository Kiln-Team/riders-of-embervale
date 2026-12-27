# SPDX-License-Identifier: MIT
"""A rider strikes with a sword, an axe, a club (src/SaddleFight.cs): cuts of our own, for one hand and for two.

The game's cuts turn the whole body, feet and all, and wring a rider who sits. Here the pelvis stays in the saddle and everything above it strikes: the eyes go to the foe, the chest winds up, goes ahead
of the arm and leans out over the side, the arm follows, the blade comes last and fastest, and then the weight has to be caught again. A cut from the right passes down the horse's right side and comes up
over its neck, one from the left down the left side, one from above beside the neck. The left hand keeps the reins, short, while one hand strikes; both hands stay on a long shaft.

The game lays these over the riding clip through a mask of its own, which gives the back only part of the way: `through` draws the back so much further that the rest of it is what was meant.

Every number is ours. Ways are degrees (aside, to the right; up, beyond 90 back over the head)."""
import math

import numpy as np

import rider
from rider import ARM, SPINE, Rx, turn, unit

FPS = 60
FIRST = SPINE[0]
# How a shaft lies in a fist: which way it points by the wrist's own axes, and where it goes through.
BLADE = {1: np.array([0.0, -1.0, 0.0]), -1: np.array([0.0, 1.0, 0.0])}
GRIP = {1: np.array([.081, .024, -.015]), -1: np.array([.100, -.032, -.029])}
HANGS = 95.0                                                  # degrees about the forearm from the elbow's bend to a hand that hangs by itself
EASES = 85.0                                                  # degrees an elbow goes round at most
REACHED = {1: 95, -1: 65}                                     # the joint of each hand that says where the other one belongs: where the game asks for it, it is there already


def cross(a, b):
    return np.array([a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]])


def way(aside, up):
    a, u = math.radians(aside), math.radians(up)
    return np.array([math.cos(u) * math.sin(a), math.sin(u), math.cos(u) * math.cos(a)])


class Way:
    """Through (seconds, values) keys. It holds still between two equal keys and doesn't swing past one that turns back; everywhere else it is round, as a limb goes."""

    def __init__(self, keys, soft=0.0):
        x, y = np.array([k[0] for k in keys], float), np.array([k[1:] for k in keys], float)
        m = np.zeros_like(y)
        if len(x) > 2:
            h = np.diff(x)
            d = np.diff(y, axis=0) / h[:, None]
            m[1:-1] = (d[:-1] * h[1:, None] + d[1:] * h[:-1, None]) / (h[:-1] + h[1:])[:, None]
            fast = np.linalg.norm(d, axis=1)
            most = 2.2 * np.minimum(fast[:-1], fast[1:])                  # out of a hold it starts slowly, however fast it is right after
            m[1:-1] *= np.minimum(1, most / np.maximum(np.linalg.norm(m[1:-1], axis=1), 1e-9))[:, None]
        self.x, self.y, self.m, self.soft = x, y, m, soft

    def raw(self, t):
        x, y, m = self.x, self.y, self.m
        if t <= x[0]:
            return y[0]
        if t >= x[-1]:
            return y[-1]
        i = int(np.searchsorted(x, t, "right")) - 1
        h = x[i + 1] - x[i]
        s = (t - x[i]) / h
        return (2 * s ** 3 - 3 * s ** 2 + 1) * y[i] + (s ** 3 - 2 * s ** 2 + s) * h * m[i] + (3 * s ** 2 - 2 * s ** 3) * y[i + 1] + (s ** 3 - s ** 2) * h * m[i + 1]

    def __call__(self, t):
        if not self.soft:
            return self.raw(t)
        return sum(k * self.raw(t + (i - 2) * self.soft / 2) for i, k in enumerate((1, 4, 6, 4, 1))) / 16


OUT = (.75, -.35, -.55)                                       # an elbow out and back
HIGH, CROSS = (.89, .25, -.39), (.80, -.52, -.12)             # the same of an arm that is up, and of one across the body


def elbow(aside, up):
    """Which way an elbow goes by itself, by where the hand is."""
    a, b = rider.smooth((up + 10) / 45), rider.smooth((-aside - 5) / 60)
    return unit(np.array(OUT) * (1 - a) * (1 - b) + np.array(HIGH) * a + np.array(CROSS) * b * (1 - a))


class Move:
    """Everything has its own times, because a blow goes through a body: the eyes first, then the chest, the arm after it, the blade last and fastest; and afterwards the weight has to be caught.
    chest: (seconds, bow, turn, lean): bow is ahead, turn to the right, lean to the left. arm, drawn for the right one: (seconds, aside, up, how far of its length). blade: (seconds, aside, up).
    look: where the eyes go, (seconds, aside, up). hits: from when to when the game counts a hit. hands: `right`; `left`, the mirror of it; `both`, each with a blade, one the mirror of the other; `two` on one shaft.
    other: what the other arm does meanwhile, if it has neither the reins nor lies on the thigh: held, its arm, blade and elbow, not mirrored; or moving, (seconds, aside, up, how far, blade aside, up), drawn for the right one. bend: the elbow, if not by itself.
    on, off: seconds from the seat into the move and back again; on 0: it begins where the blow before it ends, and the game goes over to it in a tenth of a second; off 0: it is held.
    apart: from the right hand to the left one on a shaft. meets: when the blade meets what stands there; the body feels it. seconds: how long it is."""

    def __init__(self, chest, arm, blade, look=None, hits=(0, 0), hands="right", on=0, off=.34, soft=.02, apart=.25, other=None, bend=None, meets=0, seconds=None):
        self.tracks = dict(chest=chest, arm=arm, blade=blade, look=look or [(0, 0, 0)])
        self.hits, self.hands, self.two, self.on, self.off, self.apart, self.other = hits, hands, hands == "two", on, off, apart, other
        self.seconds = seconds or max(k[-1][0] for k in self.tracks.values())
        self.soft, self.meets = soft, meets
        self.chest = Way(chest, 2 * soft)
        self.arm, self.blade, self.look = Way([(t, *way(a, u), f) for t, a, u, f in arm], soft), Way([(t, *way(a, u)) for t, a, u in blade], soft), Way(self.tracks["look"], .1)
        self.others = Way([(t, *way(a, u), f, *way(*b), *elbow(a, u)) for t, a, u, f, *b in other], .06) if isinstance(other, list) else None
        self.bend = Way([(t, *unit(np.array(v))) for t, *v in bend] if bend else [(t, *elbow(a, u)) for t, a, u, _ in arm], .06)

    def at(self, t):
        """-> the chest, which way the hand is from the shoulder, how far, which way the blade points, the elbow"""
        a = self.arm(t)
        return self.chest(t), unit(a[:3]), float(a[3]), unit(self.blade(t)), unit(self.bend(t))

    def own(self, t):
        """How much of it is the move, and how much the seat."""
        return rider.smooth(t / self.on if self.on else 1.0) * (rider.smooth((self.seconds - t) / self.off) if self.off else 1.0)


def still(chest, arm, blade, **more):
    """One picture, held."""
    return Move([(0, *chest), (.5, *chest)], [(0, *arm), (.5, *arm)], [(0, *blade), (.5, *blade)], on=0, off=0, **more)


MOVES = dict(
    # Three cuts of one chain. The first winds up behind the right shoulder, goes down past the horse's right side and comes up over its neck.
    right=Move(chest=[(0, 2, 10, 0), (.08, -4, 44, 2), (.155, -6, 58, -12), (.22, 9, 40, -23), (.28, 36, 7, -45), (.34, 46, -21, -46), (.52, 42, -16, -38), (.68, 18, -15, -18), (.86, 0, -4, 3), (1, 4, 2, -1), (1.12, 3, 0, 0)],
               arm=[(0, 73, -25, .76), (.09, 88, -9, .8), (.17, 105, -27, .896), (.215, 100, -44, .97), (.25, 75, -55, .96), (.285, 34, -50, .927), (.32, 13, -37, .97), (.36, 10, -21, .934), (.52, 10, -24, .96), (.68, 18, -25, .868), (.88, 43, -30, .774), (1.12, 22, -45, .77)],
               blade=[(0, 27, 61), (.09, 127, 64), (.17, 165, 39), (.215, 137, -5), (.25, 107, -28), (.285, 74, -32), (.32, 51, -37), (.36, 52, -18), (.52, 51, -23), (.68, 63, 6), (.88, 7, 49), (1.12, 0, 55)],
               look=[(0, 30, -14), (.06, 58, -28), (.22, 50, -34), (.36, 26, -26), (.55, 14, -18), (.8, 0, -6), (1.12, 0, 0)], meets=.275, hits=(.22, .37)),
    # The second begins there, over the left shoulder, and goes the same way back.
    left=Move(chest=[(0, 31, -16, -29), (.08, 5, -42, -12), (.155, -4, -58, 4), (.22, 14, -46, 28), (.28, 38, -25, 47), (.34, 56, -4, 51), (.52, 48, 0, 43), (.68, 22, 2, 20), (.86, 4, 4, -4), (1, 4, -2, 2), (1.14, 3, 0, 0)],
              arm=[(0, 13, -24, .92), (.07, -9, -4, .79), (.145, -69, 0, .789), (.19, -78, -14, .864), (.225, -66, -28, .902), (.26, -44, -31, .95), (.295, -32, -21, .959), (.34, -20, -7, .97), (.52, -11, -5, .943), (.68, 20, -12, .879), (.9, 34, -38, .78), (1.14, 50, -44, .77)],
              blade=[(0, 59, -11), (.07, 29, 43), (.145, -144, 51), (.19, -145, 13), (.24, -137, -46), (.275, -100, -61), (.305, -84, -43), (.345, -66, -41), (.52, -76, -29), (.68, -42, 23), (.9, 20, 56), (1.14, 20, 55)],
              look=[(0, 0, -20), (.05, -50, -26), (.22, -48, -34), (.36, -24, -26), (.55, -12, -18), (.8, 0, -6), (1.14, 0, 0)], meets=.275, hits=(.22, .40), on=0),
    # The third is the big one: up over the head, the back bends to it, and down beside the neck with everything behind it.
    down=Move(chest=[(0, 35, 1, 32), (.1, 4, 27, 12), (.2, -20, 36, -2), (.3, -22, 31, -4), (.36, -19, 28, -16), (.42, 13, 14, -14), (.48, 51, -18, -33), (.56, 58, -14, -35), (.74, 54, -14, -30), (.94, 24, -8, -10), (1.11, -3, 4, 3), (1.26, 3, 0, 0)],
              arm=[(0, 4, -8, .914), (.1, 18, 11, .892), (.2, 46, 51, .865), (.3, 48, 69, .911), (.345, 40, 52, .883), (.385, 37, 18, .902), (.42, 36, -11, .949), (.46, 44, -36, .97), (.52, 67, -55, .964), (.74, 65, -59, .94), (.94, 66, -47, .875), (1.26, 41, -50, .79)],
              blade=[(0, -60, -4), (.1, -38, 56), (.2, 0, 118), (.3, 20, 158), (.345, 16, 133), (.385, -141, 91), (.42, 10, 41), (.46, 10, 0), (.5, 10, -18), (.56, 9, -21), (.74, 10, -19), (.94, 42, 14), (1.26, 1, 41)],
              look=[(0, 0, -14), (.06, 26, -22), (.5, 28, -34), (.8, 16, -26), (1, 4, -8), (1.26, 0, 0)], meets=.47, hits=(.37, .52), on=0),
    # With all they have: they gather for it, up, held there a moment longer than one likes, and down; and then they have to pull themselves back into the saddle.
    heavy=Move(chest=[(0, 4, 4, 0), (.16, 10, -4, 1), (.46, -14, 26, -1), (.7, -24, 34, 2), (.88, -27, 36, 3), (.9, -14, 26, -4), (.97, 14, 6, -16), (1.05, 44, -14, -24), (1.13, 55, -20, -27), (1.36, 51, -18, -23), (1.6, 30, -8, -12), (1.82, -4, 4, 2), (2, 3, 0, 0)],
               arm=[(0, 50, -34, .8), (.16, 58, -44, .8), (.46, 84, 33, .82), (.7, 103, 39, .833), (.88, 48, 55, .909), (.9, 42, 47, .884), (.95, 38, 17, .907), (1, 38, -21, .95), (1.05, 55, -51, .97), (1.13, 100, -54, .939), (1.38, 94, -51, .961), (1.62, 67, -61, .881), (2, 46, -50, .78)],
               blade=[(0, 30, 66), (.16, 38, 50), (.46, 16, 124), (.7, 12, 138), (.88, 10, 145), (.9, 12, 143), (.94, -18, 98), (.98, 11, 48), (1.02, 11, 8), (1.05, 6, -18), (1.13, -4, -39), (1.38, -1, -42), (1.62, 18, -3), (2, 0, 39)],
               look=[(0, 0, 0), (.3, 26, -14), (1.2, 28, -34), (1.6, 5, -8), (1.9, 0, 0)], meets=1.05, hits=(.98, 1.10), on=0),
    # With both hands on a long shaft: the same chain, but the weight goes ahead and pulls the rider after it.
    right_both=Move(chest=[(0, 4, 6, 0), (.14, -6, 44, -3), (.27, -8, 58, -4), (.34, 10, 42, -28), (.41, 34, 3, -46), (.49, 48, -22, -27), (.72, 29, -21, -21), (.9, 18, -16, -17), (1.1, -3, -6, 8), (1.28, 2, 2, 0), (1.42, 4, 2, 0)],
                    arm=[(0, 27, -18, .774), (.18, 51, -3, .766), (.27, 53, -14, .774), (.34, 33, -26, .906), (.41, 24, -33, .966), (.47, 12, -27, .97), (.54, 16, -21, .97), (.72, 6, -21, .94), (.92, -9, -13, .84), (1.15, -17, -18, .8), (1.42, -16, -24, .8)],
                    blade=[(0, 36, 48), (.18, 152, 58), (.27, 155, 30), (.34, 132, -10), (.385, 109, -32), (.43, 87, -34), (.48, 66, -34), (.54, 57, -31), (.72, 66, -26), (.92, 44, 14), (1.15, 22, 54), (1.42, 5, 58)],
                    look=[(0, 24, -12), (.08, 56, -26), (.36, 46, -34), (.52, 22, -26), (.76, 12, -18), (1, 0, -6), (1.42, 0, 0)], meets=.42, hits=(.32, .55), hands="two", on=0, off=.40),
    left_both=Move(chest=[(0, 14, -10, -11), (.11, 4, -44, 2), (.22, -6, -58, 6), (.31, -4, -58, 12), (.38, 12, -46, 30), (.46, 36, -22, 46), (.54, 48, 3, 33), (.78, 40, 17, 46), (.97, 18, 18, 27), (1.2, 4, 4, -3), (1.36, 2, -2, 1), (1.5, 3, -1, 1)],
                   arm=[(0, -5, -17, .902), (.1, -22, -2, .85), (.2, -66, 8, .836), (.29, -94, 6, .77), (.38, -82, -14, .85), (.45, -59, -34, .93), (.51, -56, -24, .97), (.58, -35, -23, .97), (.78, -25, -18, .97), (.97, -6, -14, .942), (1.22, 12, -14, .76), (1.5, -6, -29, .741)],
                   blade=[(0, 40, 3), (.1, 9, 49), (.2, -112, 75), (.29, -160, 46), (.38, -136, -16), (.44, -106, -55), (.5, -87, -53), (.55, -79, -51), (.61, -76, -27), (.78, -75, -17), (.97, -50, 10), (1.22, 6, 56), (1.5, -2, 57)],
                   look=[(0, 0, -20), (.07, -50, -26), (.4, -46, -34), (.56, -24, -26), (.8, -14, -20), (1.1, 0, -6), (1.5, 0, 0)], meets=.47, hits=(.38, .65), hands="two", on=0, off=.40, apart=.21),
    down_both=Move(chest=[(0, 15, 17, 23), (.14, -15, 34, 4), (.3, -30, 28, 1), (.37, -14, 16, -4), (.44, 16, 7, -19), (.54, 53, -8, -25), (.63, 60, -17, -25), (.86, 56, -12, -18), (1.06, 30, 2, -20), (1.28, -7, 3, 0), (1.46, 3, -1, 1)],
                   arm=[(0, -3, -18, .927), (.16, 12, 14, .702), (.32, 21, 64, .808), (.36, 5, 54, .854), (.43, 10, 22, .929), (.5, 21, -11, .952), (.58, 27, -44, .914), (.66, 68, -58, .847), (.85, 32, -45, .97), (1.06, 32, -19, .928), (1.46, 3, -20, .73)],
                   blade=[(0, -46, 15), (.16, 45, 105), (.32, 12, 152), (.36, 12, 134), (.42, -17, 85), (.47, 27, 49), (.52, 28, 22), (.58, 12, -15), (.66, 22, -42), (.85, 33, -12), (1.04, 49, 22), (1.22, 47, 43), (1.46, 12, 68)],
                   look=[(0, 0, -14), (.08, 22, -20), (.6, 24, -34), (.9, 14, -24), (1.15, 4, -8), (1.46, 0, 0)], meets=.58, hits=(.42, .67), hands="two", on=0, off=.40),
    heavy_both=Move(chest=[(0, 4, 4, 0), (.174, 12, -6, -3), (.445, -14, 20, 0), (.6, -28, 33, -1), (.705, -31, 30, 5), (.77, -18, 22, 0), (.908, 17, 9, -11), (1.01, 44, -8, -23), (1.122, 60, -14, -28), (1.426, 57, -15, -24), (1.737, 36, -8, -13), (1.957, 5, 9, 3), (2.138, 2, 0, 0)],
                    arm=[(0, 21, -15, .717), (.174, 31, -8, .748), (.445, 40, 46, .744), (.6, 33, 60, .83), (.696, 16, 60, .807), (.759, 6, 58, .833), (.886, 4, 24, .911), (.96, 20, 2, .917), (1.03, 26, -24, .95), (1.133, 34, -45, .939), (1.496, 60, -54, .925), (1.757, 44, -50, .76), (2.138, 32, -5, .713)],
                    blade=[(0, 20, 58), (.174, 34, 49), (.445, 18, 112), (.6, 12, 147), (.696, 10, 157), (.759, 15, 145), (.875, -15, 106), (.93, 3, 57), (.98, 11, 20), (1.03, 12, -8), (1.09, 13, -21), (1.165, 17, -32), (1.496, 28, -40), (1.757, 23, 3), (2.138, 25, 57)],
                    look=[(0, 0, 0), (.35, 18, -12), (1.16, 20, -34), (1.75, 4, -8), (2.05, 0, 0)], meets=1.12, hits=(.97, 1.28), hands="two", on=0, off=.44),
    # To a side: the first cut goes forward along it (`right`, `left`), this is the way back, over the horse's neck and down on the same side, and the third comes from above, out of the saddle after it.
    back_right=Move(chest=[(0, 31, -16, -29), (.08, 12, -44, -14), (.15, -2, -54, -6), (.215, 14, -12, -31), (.275, 34, 26, -44), (.34, 40, 46, -46), (.52, 33, 50, -41), (.68, 12, 34, -12), (.86, 2, 12, 2), (1, 3, 2, 1), (1.14, 3, 0, 0)],
                    arm=[(0, 13, -24, .92), (.08, 4, -6, .882), (.155, 9, 0, .862), (.21, 27, -11, .86), (.26, 60, -25, .93), (.31, 88, -29, .97), (.37, 106, -31, .97), (.45, 111, -53, .899), (.56, 83, -65, .95), (.72, 107, -46, .848), (.92, 134, -46, .731), (1.14, 50, -44, .77)],
                    blade=[(0, 59, -11), (.08, 25, 50), (.155, -73, 44), (.2, -49, 39), (.235, 5, 34), (.27, 26, 10), (.31, 28, -30), (.36, 90, -83), (.42, 186, -37), (.56, 153, -10), (.74, 247, 34), (.94, -141, 28), (1.14, 20, 55)],
                    look=[(0, 50, -20), (.06, 66, -28), (.36, 84, -32), (.55, 80, -28), (.8, 30, -8), (1.14, 0, 0)], meets=.285, hits=(.22, .40), on=0),
    back_left=Move(chest=[(0, 35, 1, 32), (.08, 10, 40, 13), (.15, 0, 49, 4), (.215, 13, 14, 26), (.275, 34, -24, 46), (.34, 41, -46, 48), (.52, 36, -46, 40), (.68, 12, -30, 12), (.86, 2, -8, -2), (1, 3, 0, 0), (1.14, 3, 0, 0)],
                   arm=[(0, 4, -8, .914), (.08, 18, 2, .895), (.155, 43, -2, .95), (.21, 40, -13, .961), (.26, 18, -16, .94), (.31, -13, -26, .964), (.37, -48, -41, .939), (.44, -64, -39, .89), (.56, -68, -31, .87), (.72, -61, -3, .78), (.92, -31, -30, .75), (1.14, 22, -45, .77)],
                   blade=[(0, -60, -4), (.08, -30, 53), (.155, 89, 52), (.2, 50, 48), (.235, -7, 32), (.27, -51, 6), (.31, -82, -36), (.36, -123, -48), (.42, -145, -33), (.56, -150, -29), (.72, -162, 34), (.94, -50, 66), (1.14, 0, 55)],
                   look=[(0, -50, -20), (.06, -66, -28), (.36, -84, -32), (.55, -80, -28), (.8, -30, -8), (1.14, 0, 0)], meets=.285, hits=(.22, .40), on=0),
    down_right=Move(chest=[(0, 23, 43, -27), (.1, 0, 52, -7), (.2, -18, 54, 6), (.3, -26, 54, 10), (.36, -10, 44, -8), (.42, 18, 32, -34), (.48, 38, 22, -52), (.56, 44, 18, -53), (.74, 40, 16, -50), (.94, 16, 10, -16), (1.12, -2, 4, 5), (1.28, 3, 0, 0)],
                    arm=[(0, 104, -24, .97), (.12, 111, 4, .85), (.26, 97, 54, .891), (.33, 76, 41, .92), (.38, 78, 14, .942), (.43, 75, -21, .933), (.48, 58, -49, .961), (.56, 25, -53, .95), (.72, 26, -52, .952), (.94, 53, -54, .836), (1.28, 47, -43, .76)],
                    blade=[(0, 169, -8), (.12, 181, 59), (.26, 78, 144), (.33, 96, 126), (.37, 163, 88), (.41, 126, 44), (.45, 110, 7), (.48, 102, -26), (.53, 76, -38), (.6, 68, -35), (.72, 70, -31), (.94, 72, 0), (1.1, 46, 33), (1.28, -2, 45)],
                    look=[(0, 60, -20), (.06, 66, -22), (.5, 70, -36), (.8, 60, -28), (1, 18, -8), (1.28, 0, 0)], meets=.47, hits=(.37, .52), on=0),
    down_left=Move(chest=[(0, 25, -39, 27), (.1, 0, -34, 4), (.2, -18, -18, -6), (.3, -26, -10, -10), (.36, -9, -19, 6), (.42, 17, -30, 33), (.48, 36, -42, 51), (.56, 46, -46, 53), (.74, 40, -44, 48), (.94, 16, -18, 16), (1.12, -2, 0, -5), (1.28, 3, 0, 0)],
                   arm=[(0, -67, -24, .851), (.12, -51, 10, .866), (.26, -11, 53, .856), (.33, -1, 45, .911), (.38, -20, 30, .922), (.43, -33, -1, .928), (.48, -30, -21, .97), (.56, -23, -15, .961), (.72, -30, -11, .963), (.94, -7, -10, .875), (1.1, 5, -23, .8), (1.28, 30, -48, .78)],
                   blade=[(0, -153, -20), (.12, -168, 50), (.26, -38, 138), (.33, -78, 124), (.37, -181, 86), (.41, -112, 43), (.45, -106, 4), (.48, -106, -30), (.53, -79, -48), (.6, -67, -51), (.72, -67, -53), (.94, -83, -3), (1.1, -45, 48), (1.28, 0, 50)],
                   look=[(0, -60, -20), (.06, -66, -22), (.5, -70, -36), (.8, -60, -28), (1, -18, -8), (1.28, 0, 0)], meets=.47, hits=(.37, .52), on=0),
    back_both_right=Move(chest=[(0, 24, -19, -20), (.11, 5, -46, -10), (.22, -2, -54, 5), (.3, -1, -26, -7), (.37, 19, 16, -31), (.45, 43, 36, -48), (.54, 33, 40, -49), (.76, 29, 48, -43), (.97, 20, 41, -25), (1.2, 3, 13, 6), (1.36, 5, 0, 1), (1.5, 3, -1, 1)],
                         arm=[(0, 0, -18, .902), (.11, -34, -3, .844), (.205, -51, 3, .866), (.275, -30, 6, .97), (.335, 8, -9, .849), (.395, 19, -36, .938), (.465, 82, -50, .969), (.54, 58, -46, .97), (.76, 60, -47, .97), (.97, 56, -9, .8), (1.22, 37, -12, .73), (1.5, 0, -16, .734)],
                         blade=[(0, 58, -12), (.11, 21, 54), (.205, -69, 58), (.265, -40, 42), (.31, 17, 37), (.35, 28, 27), (.395, 81, -15), (.455, 126, -29), (.53, 115, -20), (.76, 127, -24), (.97, 140, 30), (1.22, 41, 62), (1.5, -11, 57)],
                         look=[(0, 50, -20), (.08, 66, -28), (.54, 84, -32), (.8, 78, -26), (1.1, 24, -8), (1.5, 0, 0)], meets=.43, hits=(.38, .65), hands="two", on=0, off=.40, apart=.21),
    back_both_left=Move(chest=[(0, 32, 18, 41), (.11, 5, 44, 20), (.22, -2, 52, 0), (.3, 4, 34, 7), (.37, 24, 6, 36), (.45, 38, -27, 48), (.54, 38, -44, 46), (.76, 34, -44, 40), (.97, 15, -34, 32), (1.2, -2, -6, 4), (1.36, 0, 0, 1), (1.5, 3, -1, 1)],
                        arm=[(0, -23, -26, .966), (.11, 16, -9, .856), (.205, 39, -6, .872), (.275, 30, -10, .915), (.335, -2, -13, .956), (.395, -37, -32, .97), (.465, -74, -41, .96), (.54, -95, -29, .916), (.76, -84, -39, .88), (.97, -98, -2, .82), (1.22, -26, 5, .74), (1.5, -11, -32, .73)],
                        blade=[(0, -67, -8), (.11, -33, 53), (.205, 72, 70), (.265, 44, 61), (.31, -17, 42), (.35, -46, 3), (.395, -81, -29), (.455, -124, -48), (.53, -146, -39), (.76, -148, -30), (.97, -160, 32), (1.22, -34, 70), (1.5, -9, 60)],
                        look=[(0, -50, -20), (.08, -66, -28), (.54, -84, -32), (.8, -78, -26), (1.1, -24, -8), (1.5, 0, 0)], meets=.43, hits=(.38, .65), hands="two", on=0, off=.40, apart=.21),
    down_both_right=Move(chest=[(0, 18, 38, -21), (.14, -6, 54, 2), (.3, -24, 54, 12), (.39, -12, 46, 0), (.47, 16, 46, -30), (.55, 36, 40, -46), (.64, 46, 36, -52), (.86, 42, 34, -43), (1.06, 11, 17, -21), (1.28, -2, 4, 0), (1.5, 3, -1, 1)],
                         arm=[(0, 55, -7, .785), (.16, 41, 15, .806), (.32, 24, 51, .81), (.39, 20, 39, .858), (.44, 39, 17, .872), (.5, 53, -17, .89), (.56, 38, -43, .952), (.64, 20, -44, .916), (.82, 28, -35, .926), (1.06, 5, -27, .78), (1.5, -23, -30, .758)],
                         blade=[(0, 138, 36), (.16, 75, 103), (.32, 58, 144), (.39, 70, 126), (.43, 194, 86), (.475, 119, 50), (.52, 107, 9), (.56, 95, -15), (.64, 76, -32), (.82, 70, -8), (1.06, 60, 30), (1.28, 47, 48), (1.5, 10, 59)],
                         look=[(0, 60, -20), (.08, 66, -22), (.6, 70, -36), (.9, 60, -28), (1.2, 18, -8), (1.5, 0, 0)], meets=.56, hits=(.42, .67), hands="two", on=0, off=.40),
    down_both_left=Move(chest=[(0, 12, -31, 24), (.14, -6, -31, 1), (.3, -24, -30, -12), (.39, -12, -34, 0), (.47, 16, -38, 28), (.55, 31, -35, 46), (.64, 34, -35, 49), (.86, 40, -38, 48), (1.06, 18, -8, 28), (1.28, -7, 6, 5), (1.5, 3, -1, 1)],
                        arm=[(0, -94, 1, .83), (.16, -54, 14, .837), (.32, -49, 51, .824), (.39, -37, 32, .907), (.44, -48, 14, .924), (.5, -66, -2, .965), (.56, -65, -20, .97), (.64, -58, -27, .966), (.82, -51, -42, .955), (1.06, -33, -30, .773), (1.5, -9, -7, .797)],
                        blade=[(0, -159, 39), (.16, -190, 75), (.32, -60, 150), (.39, -90, 130), (.43, -109, 98), (.475, -107, 57), (.52, -100, 7), (.56, -90, -38), (.64, -74, -55), (.82, -58, -77), (1.06, -94, -34), (1.28, -48, 58), (1.5, -19, 57)],
                        look=[(0, -60, -20), (.08, -66, -22), (.6, -70, -36), (.9, -60, -28), (1.2, -18, -8), (1.5, 0, 0)], meets=.56, hits=(.42, .67), hands="two", on=0, off=.40),
    # The heavy blow beside the horse, on the side they look to: out of the saddle with it, as far as the reins and the knees hold.
    heavy_right=Move(chest=[(0, 3, 6, 0), (.16, 8, -6, 3), (.46, -10, 36, 4), (.7, -16, 48, 9), (.88, -18, 50, 10), (.9, -8, 46, 0), (.97, 12, 36, -20), (1.05, 30, 26, -38), (1.13, 36, 22, -45), (1.38, 33, 20, -41), (1.62, 20, 14, -22), (1.82, 0, 4, 5), (2, 3, 0, 0)],
                     arm=[(0, 52, -34, .8), (.16, 60, -44, .8), (.46, 96, 34, .82), (.7, 97, 82, .9), (.88, 74, 53, .864), (.9, 74, 43, .836), (.95, 76, 12, .887), (1, 78, -25, .944), (1.05, 74, -53, .959), (1.13, 102, -59, .951), (1.38, 93, -57, .961), (1.62, 32, -41, .83), (2, 57, -51, .78)],
                     blade=[(0, 40, 64), (.16, 50, 50), (.46, 60, 120), (.7, 64, 149), (.88, 66, 136), (.9, 72, 133), (.94, 19, 91), (.98, 108, 44), (1.02, 86, 9), (1.05, 90, -11), (1.13, 60, -20), (1.38, 53, -5), (1.62, 98, -10), (1.8, 51, 27), (2, 0, 40)],
                     look=[(0, 0, 0), (.25, 62, -14), (1.2, 66, -30), (1.6, 20, -8), (1.9, 0, 0)], meets=1.05, hits=(.98, 1.10), on=0),
    heavy_left=Move(chest=[(0, 3, -4, 0), (.16, 8, 6, -3), (.46, -10, 8, -5), (.7, -18, 12, -8), (.88, -20, 12, -9), (.9, -8, 0, 1), (.97, 12, -24, 20), (1.05, 30, -42, 36), (1.13, 37, -47, 42), (1.38, 34, -45, 39), (1.62, 20, -24, 20), (1.82, 0, 0, -4), (2, 3, 0, 0)],
                    arm=[(0, 20, -34, .78), (.16, 30, -40, .78), (.46, 50, 44, .8), (.7, 73, 70, .88), (.88, -1, 67, .909), (.9, -6, 60, .864), (.95, -23, 30, .892), (1, -34, -2, .95), (1.05, -34, -23, .961), (1.13, -39, -17, .966), (1.38, -29, -16, .951), (1.62, -9, -10, .865), (1.8, 9, -26, .8), (2, 31, -48, .78)],
                    blade=[(0, -10, 64), (.16, -8, 52), (.46, -20, 116), (.7, -30, 142), (.88, -34, 141), (.9, -46, 124), (.94, -211, 84), (.98, -102, 44), (1.02, -88, 4), (1.05, -93, -27), (1.13, -75, -58), (1.38, -71, -55), (1.62, -87, 2), (1.8, -50, 50), (2, -1, 45)],
                    look=[(0, 0, 0), (.25, -62, -14), (1.2, -66, -30), (1.6, -20, -8), (1.9, 0, 0)], meets=1.05, hits=(.98, 1.10), on=0),
    heavy_both_right=Move(chest=[(0, 3, 5, 0), (.174, 9, -8, 4), (.445, -10, 34, 4), (.6, -18, 46, 9), (.705, -20, 48, 11), (.77, -10, 44, 2), (.908, 12, 46, -18), (1.01, 33, 42, -39), (1.111, 40, 40, -47), (1.426, 37, 36, -43), (1.737, 22, 12, -24), (1.957, 0, 4, 6), (2.138, 3, 0, 0)],
                          arm=[(0, -22, -21, .694), (.174, 21, -28, .684), (.445, 46, 33, .8), (.6, 16, 50, .808), (.705, 13, 39, .855), (.77, 16, 41, .864), (.886, 36, 30, .928), (.96, 50, -4, .914), (1.03, 59, -30, .95), (1.122, 33, -36, .96), (1.496, 6, -37, .92), (1.757, -3, -44, .747), (2.138, -11, -31, .705)],
                          blade=[(0, 40, 58), (.174, 58, 40), (.445, 52, 98), (.6, 58, 144), (.705, 40, 143), (.77, 60, 131), (.875, 239, 79), (.93, 134, 56), (.98, 114, 24), (1.03, 100, 9), (1.09, 101, -8), (1.165, 89, -19), (1.496, 65, -11), (1.757, 66, 16), (1.947, 52, 57), (2.138, 12, 55)],
                          look=[(0, 0, 0), (.3, 62, -14), (1.16, 66, -30), (1.75, 20, -8), (2.05, 0, 0)], meets=1.12, hits=(.97, 1.28), hands="two", on=0, off=.44),
    heavy_both_left=Move(chest=[(0, 3, -4, 0), (.174, 9, 8, -4), (.445, -10, -16, -4), (.6, -18, -26, -8), (.705, -20, -28, -10), (.77, -10, -32, 0), (.908, 12, -36, 18), (1.01, 33, -38, 37), (1.111, 40, -39, 45), (1.426, 37, -37, 41), (1.737, 22, -20, 22), (1.957, 0, -4, -6), (2.138, 3, 0, 0)],
                         arm=[(0, 11, -7, .761), (.174, 6, -7, .721), (.445, -30, 32, .809), (.6, -31, 54, .858), (.705, -40, 53, .885), (.852, -52, 13, .862), (.908, -55, 13, .91), (.97, -64, -5, .965), (1.03, -65, -20, .97), (1.111, -58, -27, .966), (1.476, -47, -33, .935), (1.757, -35, -21, .773), (2.138, -27, -6, .817)],
                         blade=[(0, 7, 59), (.174, -14, 62), (.445, -56, 96), (.6, -60, 151), (.705, -29, 125), (.852, -115, 114), (.897, -98, 100), (.945, -107, 57), (.99, -100, 12), (1.03, -94, -19), (1.111, -76, -45), (1.476, -62, -68), (1.757, -84, -35), (1.977, -45, 64), (2.138, 2, 49)],
                         look=[(0, 0, 0), (.3, -62, -14), (1.16, -66, -30), (1.75, -20, -8), (2.05, 0, 0)], meets=1.12, hits=(.97, 1.28), hands="two", on=0, off=.44),
    # A blade in each hand, and short ones: the body goes down beside the horse after the hand, each on its own side; at last both together.
    knife_right=Move(chest=[(0, 2, 10, 2), (.06, -6, 28, 3), (.12, 14, 25, -24), (.18, 40, 8, -51), (.28, 50, -4, -57), (.42, 42, -12, -42), (.56, 16, -18, -10), (.72, 4, -10, 3), (.86, 0, 2, 2), (1, 3, 0, 0)],
                     arm=[(0, 104, -2, .72), (.07, 96, -5, .776), (.12, 84, -26, .9), (.16, 66, -52, .97), (.21, 35, -63, .95), (.3, 24, -56, .934), (.42, 40, -53, .97), (.56, 26, -29, .836), (.74, 16, -34, .76), (1, 41, -46, .78)],
                     blade=[(0, 53, 68), (.07, 122, 69), (.12, 111, 17), (.16, 106, -37), (.21, 87, -36), (.3, 73, -34), (.42, 47, -3), (.58, -36, 28), (.76, -34, 46), (1, 0, 40)],
                     look=[(0, 30, -20), (.05, 56, -34), (.35, 48, -36), (.6, 5, -10), (1, 0, 0)], meets=.17, hits=(.12, .42), on=0, off=.30,
                     other=[(0, 5, -20, .80, -50, 40), (.12, 40, -20, .74, -10, 62), (.30, 62, -14, .72, 40, 66), (.50, 70, -24, .72, 50, 60), (1.0, 44, -42, .72, 8, 48)]),
    knife_left=Move(chest=[(0, 8, 14, 2), (.06, -3, 28, 4), (.12, 14, 25, -24), (.18, 40, 8, -48), (.28, 50, -4, -56), (.42, 42, -9, -44), (.56, 16, -18, -10), (.72, 4, -10, 3), (.86, 0, 2, 2), (1, 3, 0, 0)],
                    arm=[(0, 90, 4, .74), (.07, 90, -5, .781), (.12, 84, -26, .9), (.16, 66, -52, .954), (.21, 42, -64, .97), (.3, 24, -53, .954), (.42, 36, -53, .914), (.56, 20, -30, .836), (.74, 16, -31, .76), (1, 41, -46, .78)],
                    blade=[(0, 33, 70), (.07, 140, 72), (.12, 111, 15), (.16, 104, -31), (.21, 87, -42), (.3, 78, -42), (.42, 55, -3), (.58, -33, 33), (.76, -38, 47), (1, 0, 40)],
                    look=[(0, 30, -20), (.05, 56, -34), (.35, 48, -36), (.6, 5, -10), (1, 0, 0)], meets=.17, hits=(.12, .42), hands="left", on=0, off=.30,
                    other=[(0, 5, -20, .80, -50, 40), (.12, 40, -20, .74, -10, 62), (.30, 62, -14, .72, 40, 66), (.50, 70, -24, .72, 50, 60), (1.0, 44, -42, .72, 8, 48)]),
    knives=Move(chest=[(0, 6, 0, 0), (.2, -14, 0, 0), (.4, -31, 0, 0), (.47, -20, 0, 0), (.56, 16, 0, 0), (.66, 55, -2, 0), (.76, 60, -3, 0), (.92, 61, 2, 0), (1.12, 28, -6, 0), (1.32, -5, 1, 0), (1.5, 3, 0, 0)],
                arm=[(0, 70, -20, .8), (.2, 80, 30, .8), (.4, 54, 66, .88), (.48, 67, 44, .9), (.55, 62, 2, .95), (.61, 55, -34, .97), (.67, 43, -54, .97), (.8, 31, -58, .934), (.92, 46, -58, .97), (1.14, 70, -42, .916), (1.5, 37, -46, .744)],
                blade=[(0, 30, 66), (.2, 36, 104), (.4, 24, 150), (.48, 28, 130), (.54, 44, 80), (.6, 67, 14), (.66, 92, -27), (.8, 88, -41), (.92, 95, -37), (1.14, 30, 28), (1.5, 7, 22)],
                look=[(0, 0, -12), (.3, 0, -10), (.8, 0, -34), (1.15, 0, -8), (1.5, 0, 0)], meets=.66, hits=(.53, .88), hands="both", on=0),
    # Held for as long as the key is: the forearm with the shield across the chest, the sword ready beside it; the sword alone, slanting across; the long shaft, both fists before the chest.
    guard=still((8, 8, 1), (92, -46, .80), (30, 34), bend=[(0, *OUT)], other=((16, -12, .60), (-100, 78), (-.85, -.40, .20))),
    guard_single=still((8, 12, 1), (8, -16, .70), (-62, 34), bend=[(0, *OUT)]),
    guard_both=still((8, 8, 1), (-6, -20, .74), (64, 58), bend=[(0, *OUT)], hands="two"),
)


def arm(p, s, at, pole, hand):
    """An arm to a wrist's place. The forearm takes its share of what the fist turns about it, from where a hand hangs by itself. -> how far of the arm's length, metres off, degrees turned from there, which way the forearm points."""
    _, sh, ut, el, ft, ha, helper = ARM[s]
    b = p.b
    l1, l2 = np.linalg.norm(b.t[ut]) + np.linalg.norm(b.t[el]), np.linalg.norm(b.t[ft]) + np.linalg.norm(b.t[ha])
    S = p.P[sh]
    d = at - S
    far = np.linalg.norm(d)
    L = min(max(far, abs(l1 - l2) + .08), .985 * (l1 + l2))
    u = unit(d)
    n = unit(pole - u * (pole @ u))
    c = (l1 * l1 + L * L - l2 * l2) / (2 * l1 * L)
    E, H = S + u * l1 * c + n * l1 * math.sqrt(max(0.0, 1 - c * c)), S + u * L
    u1, u2 = unit(E - S), unit(H - E)
    p.set(sh, rider.frame(u1, u2))
    p.set(ut)
    p.set(el, rider.frame(u2, -u1))
    q = rider.quat(p.W[el].T @ hand)
    about = (math.degrees(2 * math.atan2(q[0], q[3])) + s * HANGS + 180) % 360 - 180
    p.L[ft] = Rx(.55 * about)
    p.set(ft)
    p.set(ha, hand)
    p.set(helper, P=p.P[el])
    return far / (l1 + l2), np.linalg.norm(at - p.P[ha]), about, u2


def fist(s, blade, along):
    """The hand around a shaft: the blade as it is to point, the wrist bent no more than that takes."""
    x = unit(along - blade * (along @ blade))
    y = BLADE[s][1] * blade
    return np.column_stack([x, y, cross(x, y)])


def grab(p, s, blade, pole, wrist=None, shaft=None, eased=None):
    """A hand on the shaft, either the wrist at a place or the fist on a point of it. The straighter the arm, the more its elbow goes round with the fist: a forearm turns only so far.
    eased: how far, if that is known already."""
    S = p.P[ARM[s][1]]
    f, ease = unit((wrist if wrist is not None else shaft) - S), eased or 0.0
    for i in range(10):
        before = ease
        H = fist(s, blade, f)
        at = wrist if wrist is not None else shaft - H @ GRIP[s]
        u = unit(at - S)
        n = unit(pole - u * (pole @ u))
        e = math.radians(ease)
        *off, f = arm(p, s, at, n * math.cos(e) + cross(u, n) * math.sin(e), H)
        if eased is not None:
            if i > 3:
                break
        elif i < 9:
            straight = rider.smooth((off[0] - .70) / .25)
            ease += .7 * (EASES * math.tanh((ease + off[2]) * (.35 + .4 * straight) / EASES) - ease)
            if i > 2 and abs(ease - before) < .3:
                break
    return off + [ease]


def soften(v, by=3.0):
    k = np.exp(-.5 * (np.arange(-9, 10) / by) ** 2)
    return np.convolve(np.pad(v, 9, mode="edge"), k / k.sum(), mode="valid")


PHI, SWING = np.radians(np.arange(0, 360, 5.0)), np.radians(np.arange(-90, 91, 10.0))
POLE = unit(np.array([-.75, -.55, -.25]))                     # the left elbow, out and down


def holds(body, held, r1, r2, phi=PHI, swing=SWING):
    """What each way to hold the shaft with the left hand costs in one picture: a bent wrist, a wrung forearm, an elbow out of its way or in the chest. held: the shoulder, the point on the shaft, which
    way the shaft points, the chest (place and turn). r1, r2: across the shaft. -> by the turn of the hand about the shaft and the elbow's about the arm."""
    S, on, b, (C, D) = held
    _, sh, ut, el, ft, ha, _ = ARM[-1]
    l1, l2 = np.linalg.norm(body.t[ut]) + np.linalg.norm(body.t[el]), np.linalg.norm(body.t[ft]) + np.linalg.norm(body.t[ha])
    one = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)
    dot = lambda a, b: (a * b).sum(-1)
    x = (np.cos(phi)[:, None] * r1 + np.sin(phi)[:, None] * r2)[:, None]                              # the hand: x along it, y the shaft
    y = np.broadcast_to(BLADE[-1][1] * b, x.shape)
    z = np.cross(x, y)
    d = on - (x * GRIP[-1][0] + y * GRIP[-1][1] + z * GRIP[-1][2]) - S
    far = np.linalg.norm(d, axis=-1)
    L, u = np.clip(far, abs(l1 - l2) + .08, .985 * (l1 + l2)), one(d)
    n = one(POLE - u * dot(u, POLE)[..., None])
    n = n * np.cos(swing)[None, :, None] + np.cross(u, n) * np.sin(swing)[None, :, None]
    c = (l1 * l1 + L * L - l2 * l2) / (2 * l1 * L)
    E = S + u * (l1 * c)[..., None] + n * (l1 * np.sqrt(np.maximum(0, 1 - c * c)))[..., None]
    H = np.broadcast_to(S + u * L[..., None], E.shape)
    u1, u2 = one(E - S), one(H - E)
    ez = one(-u1 - u2 * dot(-u1, u2)[..., None])                                                      # the forearm's own axes, as rider.frame has them
    ey = np.cross(ez, u2)
    m = lambda e, h: dot(e, np.broadcast_to(h, e.shape))
    about = np.degrees(2 * np.arctan2(m(ez, y) - m(ey, z), 1 + m(u2, x) + m(ey, y) + m(ez, z)))
    about = np.abs((about - HANGS + 180) % 360 - 180)
    bend = np.degrees(np.arccos(np.clip(m(u2, x), -1, 1)))
    over = lambda v, most, by: (np.maximum(0, v - most) / by) ** 2
    cost = (bend / 45) ** 2 + over(bend, 60, 12) + (about / 100) ** 2 + over(about, 110, 12) + 200 * (about > 155) + (np.degrees(swing) / 70)[None] ** 2
    cost = cost + over(np.broadcast_to(far, cost.shape), .96 * (l1 + l2), .02)
    for q in (E, E * .5 + H * .5, H):                                                                 # not through the chest
        o = (q - C) @ D
        cost = cost + (np.maximum(0, .19 - np.sqrt((o[..., 0] / 1.15) ** 2 + (o[..., 2] / .95) ** 2)) / .04) ** 2 * (np.abs(o[..., 1]) < .3)
    return cost


def across(b, r1=np.array([1.0, 0, 0])):
    r1 = unit(r1 - b * (b @ r1))
    return r1, cross(b, r1)


def along(body, held):
    """How the left hand goes round a shaft and its elbow about the arm, over a whole move: in each picture alone the best way to hold it can be another one than just before, and the hand would jump.
    -> (the hand's x axis, how far the elbow goes round) for each picture."""
    frame = [across(held[0][2])]
    for h in held[1:]:
        frame.append(across(h[2], frame[-1][0]))
    costs = [holds(body, h, *f) for h, f in zip(held, frame)]
    # The way through all pictures that costs least, a quick turn of the hand or the elbow included.
    k, q = np.arange(len(PHI)), np.arange(len(SWING))
    a, e = (np.minimum(k, len(PHI) - k) * 5 / 9.0) ** 2, (q * 10 / 9.0) ** 2
    A, G = a[(k[:, None] - k) % len(PHI)], e[np.abs(q[:, None] - q)]
    best, back = costs[0], []
    for cost in costs[1:]:
        to = best[None] + A[:, :, None]                                                               # to a turn of the hand, from each, for each elbow
        i = to.argmin(1)
        to = np.take_along_axis(to, i[:, None], 1)[:, 0][:, None] + G[None]
        j = to.argmin(2)
        best = np.take_along_axis(to, j[:, :, None], 2)[:, :, 0] + cost
        back.append((i, j))
    way = [np.unravel_index(best.argmin(), best.shape)]
    for i, j in reversed(back):
        f, w = way[-1]
        way.append((i[f, j[f, w]], j[f, w]))
    way = np.array(way[::-1])
    turns, elbows = soften(np.unwrap(PHI[way[:, 0]])), soften(SWING[way[:, 1]])
    return [(math.cos(v) * r1 + math.sin(v) * r2, w) for (r1, r2), v, w in zip(frame, turns, elbows)]


def bring(p, s, Dc, to):
    """The shoulder goes along with a hand far out, across the body or up."""
    d = Dc.T @ (to - (p.P[SPINE[-1]] + Dc @ np.array([s * .17, .14, 0])))
    ahead = np.clip(math.degrees(math.atan2(d[2], .45)) * .30 + np.clip(-s * d[0], 0, .5) * 34, -14, 28)
    p.shoulder(s, Dc, reach=float(ahead), up=float(np.clip(d[1] * 34, -13, 20)))


ASIDE = np.array([-1.0, 1.0, 1.0])                            # the mirror


def head(chest, look, held):
    """The eyes stay on the foe, the neck does what it can for that, and a little of every lean stays in it. held: how much of a chest that is held up there is."""
    bow, aside, lean = chest
    aside = aside + float(np.clip(look[0] - aside, -58, 58))
    return turn(float(np.clip(.25 * bow - look[1], bow - 48, bow + 30)) * held + .35 * bow * (1 - held), aside * held + .25 * chest[1] * (1 - held), .42 * lean)


def curls(bow):
    """A back that winds up is hollow, one that strikes is round."""
    return 2.0 + (.22 * bow if bow > 0 else .34 * bow)


HOLDS = np.array([.010, -.060, .085])                         # from where the hand lies with the reins to the front of the saddle


def saddle(chest):
    """The free hand takes hold of the saddle, reins and all, as the weight goes out of it: metres from where it lies at rest."""
    return HOLDS * rider.smooth((max(chest[0], 0) + .8 * abs(chest[2]) - 8) / 34)


def jolt(t):
    """What a hit does to a body, seconds after it: it stops for three pictures, gives, and goes on."""
    return 0.0 if t <= 0 else math.exp(-t / .055) * math.sin(min(t, .30) / .30 * 3 * math.pi) * 1.9 * rider.smooth(t / .02)


def strike(body, rest, seat, move, t, left=None, eased=None):
    """-> (the pose, set as far as the hands; what doesn't fit, by hand) of this moment of a move, over the seat at rest (local turns, places) and the same in the body (`seat`)."""
    chest, reach, far, blade, pole = move.at(t)
    if move.meets:                                            # through the back first, then the arm
        chest, far = chest - np.array([4.5, 0, 0]) * jolt(t - move.meets), far - .035 * jolt(t - move.meets - .02)
    look, (W, P) = np.array(move.look(t)), seat
    lead = -1 if move.hands == "left" else 1
    if lead < 0:
        chest, look = chest * [1, -1, -1], look * [-1, 1]
    p = rider.Pose(body)
    p.L, p.t = [m.copy() for m in rest[0]], rest[1].copy()
    p.W, p.P = list(W), list(P)
    Dc = turn(*chest)
    p.trunk(P[1].copy(), W[1] @ body.W[1].T, Dc, head(chest, look, 1.0 if move.off else 0.0), curls(chest[0]) if move.off else 2.0)
    p.L[1], p.t[1] = rest[0][1].copy(), rest[1][1].copy()
    off = {}

    def swing(s, reach, far, blade, pole):
        for _ in range(3):                                    # the shoulder goes along, and the arm starts from it
            at = p.P[ARM[s][1]] + reach * far * body.reach(s)
            bring(p, s, Dc, at)
        off[s] = grab(p, s, blade, pole, wrist=at, eased=eased and eased.get(s))

    m = ASIDE if lead < 0 else 1
    swing(lead, reach * m, far, blade * m, pole * m)
    if move.two:
        b = blade
        on = p.P[ARM[1][5]] + p.W[ARM[1][5]] @ GRIP[1] - b * move.apart
        bring(p, -1, Dc, on)
        p.held = (p.P[ARM[-1][1]].copy(), on, b, (.5 * (p.P[SPINE[-1]] + p.P[SPINE[2]]), Dc))
        if left is None:
            off[-1] = grab(p, -1, b, POLE, shaft=on)
        else:
            x, e = left
            y = BLADE[-1][1] * b
            H = np.column_stack([x, y, cross(x, y)])
            u = unit(on - H @ GRIP[-1] - p.P[ARM[-1][1]])
            n = unit(POLE - u * (POLE @ u))
            off[-1] = arm(p, -1, on - H @ GRIP[-1], n * math.cos(e) + cross(u, n) * math.sin(e), H)[:3]
    elif move.hands == "both":
        swing(-1, reach * ASIDE, far, blade * ASIDE, pole * ASIDE)
    elif isinstance(move.other, list):                        # it moves too, out on its own side: the weight against the blow
        a, o = move.others(t), ASIDE if lead > 0 else 1
        swing(-lead, unit(a[:3]) * o, float(a[3]), unit(a[4:7]) * o, unit(a[7:]) * o)
    elif move.other:
        (aside, up, ext), b, e = move.other
        swing(-lead, way(aside, up), ext, way(*b), unit(np.array(e)))
    else:                                                     # the reins, or the thigh
        at = P[ARM[-lead][5]] + (saddle(chest) if move.off else 0)
        bring(p, -lead, Dc, at)
        off[-lead] = arm(p, -lead, at, np.array([-lead * .62, -.62, -.48]), W[ARM[-lead][5]])[:3]
    return p, off


def solve(body, rest, move, t, left=None, eased=None):
    """-> (local turns, places) of the whole body in this moment of a move; and what doesn't fit."""
    seat = body.fk(*rest)
    p, off = strike(body, rest, seat, move, t, left, eased)
    for s in (1, -1):
        if move.two or move.other or move.hands in ("both", "right" if s > 0 else "left"):
            p.fingers(s, .95, thumb=.9)
    L, t_ = p.L, p.t
    k = move.own(t)
    if k < 1:
        B, _ = body.fk(L, t_)
        w = [rider.rmix(x, y, k) for x, y in zip(seat[0], B)]
        L = [rider.rmix(rest[0][j], L[j], k) if j in FINGERS else w[j] if body.par[j] < 0 else w[body.par[j]].T @ w[j] for j in range(body.n)]
        t_ = rest[1] * (1 - k) + t_ * k
    return met(body, L, t_), off


FINGERS = {*range(45, 69), *range(75, 98)}                   # they open and close in the hand, however it turns


def met(body, L, t):
    """The game can hold a hand to the other one by a joint it has for that: here it lies where that hand is."""
    L, t = [m.copy() for m in L], t.copy()
    W, P = body.fk(L, t)
    for s, j in REACHED.items():
        up, other = body.par[j], ARM[-s][5]
        L[j], t[j] = W[up].T @ W[other], W[up].T @ (P[other] - P[up])
    return L, t


def through(body, rest, pose, gives):
    """What has to go in so that `pose` comes out over the seat. gives: how much of a joint's turn the game's mask lets through."""
    A, _ = body.fk(*rest)
    B, _ = body.fk(*pose)
    out = []
    for j, (a, b) in enumerate(zip(A, B)):
        w = float(gives[j])
        if w <= 0 or w >= 1:
            out.append(b if w >= 1 else a)
            continue
        q = rider.quat(a.T @ b)
        q = q if q[3] >= 0 else -q
        half, n = math.atan2(np.linalg.norm(q[:3]), q[3]) / w, np.linalg.norm(q[:3])
        assert half < math.radians(85), f"joint {j} would have to turn {math.degrees(2 * half):.0f} degrees"
        out.append(a @ rider.mat(np.array([*(q[:3] / n * math.sin(half)), math.cos(half)])) if n > 1e-9 else a)
    return [out[j] if body.par[j] < 0 else out[body.par[j]].T @ out[j] for j in range(body.n)], pose[1].copy()


def frames(body, rest, move):
    """-> [(local turns, places)], [what doesn't fit], a frame for each 1/60 s."""
    at = [i / FPS for i in range(round(move.seconds * FPS) + 1)]
    seat = body.fk(*rest)
    first = [strike(body, rest, seat, move, t) for t in at]
    ways = along(body, [p.held for p, _ in first]) if move.two else [None] * len(at)
    elbows = {s: soften(np.array([o[s][3] for _, o in first])) for s in (1, -1) if len(first[0][1][s]) > 3 and not (move.two and s < 0)}
    out = [solve(body, rest, move, t, w, {s: float(e[i]) for s, e in elbows.items()}) for i, (t, w) in enumerate(zip(at, ways))]
    return [p for p, _ in out], [o for _, o in out]
