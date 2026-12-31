# SPDX-License-Identifier: MIT
"""What the salamander's coats differ in: colours (as a screen shows them), where the spots lie, where the skin is torn, how that glows. paint.py puts it on."""
import numpy as np


def lin(*c):
    c = np.asarray(c, "f4") / 255
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4).astype("f4")


class Ember:
    """The first one, as in the picture: near black with a violet tinge, amber spots, a tan belly, cracks of lava low on its sides."""
    NAME, SEED = "ember", 20
    BACK, HIGH, FLECK, RUST, FLANK, BELLY = lin(58, 49, 56), lin(116, 106, 120), lin(206, 202, 214), lin(104, 50, 32), lin(190, 104, 52), lin(208, 166, 126)
    HAND, PAD, LIP, LIPS, RIM, MOUTH = lin(112, 80, 66), lin(182, 146, 132), lin(116, 86, 74), (lin(100, 74, 64), lin(152, 110, 84)), lin(94, 78, 78), (lin(196, 112, 104), lin(92, 26, 28))
    SPOT = lin(252, 172, 46), lin(230, 118, 18)
    CHAR, SCORCH, MELT, CRACK = lin(32, 23, 25), lin(128, 34, 14), lin(206, 104, 48), (lin(236, 128, 26), lin(150, 32, 8))
    EYE, LOOK = (lin(255, 206, 78), lin(226, 148, 30), lin(120, 58, 14)), (1.0, .02, .10)

    WARM = 1.                                                                                         # how much of the warmth below the cracks the skin shows
    FINE, CHARRED = 1., .62                                                                           # how wide the small cracks are; how dark the whole torn band
    PLATES = (.205, .105)                                                                             # metres from crack to crack, big ones and small ones
    TAPER = 0.                                                                                        # how much thinner the cracks get away from the net's middle
    SCARS = ((1, .0125, [(-.955, 77), (-1.035, 61), (-1.145, 45)], [(.31, .045)]), (1, .0165, [(-.985, 87), (-1.115, 64), (-1.275, 37)], [(.17, .035), (.70, .055)]), (1, .0110, [(-1.165, 72), (-1.205, 65), (-1.265, 59)], []),
             (-1, .0140, [(1.50, 66), (1.41, 45), (1.35, 20)], [(.62, .05)]), (-1, .0135, [(-1.80, 74), (-1.93, 47), (-2.13, 26)], [(.27, .04), (.66, .035)]),
             (1, .0115, [(-2.42, 60), (-2.52, 36), (-2.55, 16)], [(.55, .06)]))          # old cuts: side, half as wide in the middle (metres), where they run (z, degrees up), where they leave off (share of the way, half as long)
    SOOT, CLOUDS = None, None                                                                         # burnt along every crack: (metres wide, how black); dark clouds in the back's colour: (bumps a metre, from, to, how dark)

    NET = [(1.60, 2, 14, 0), (1.40, 2, 20, .75), (1.20, -2, 30, 1), (.95, -12, 24, 1), (.50, -14, 22, 1), (.05, -21, 17, .95), (-.40, -15, 21, 1), (-.80, 6, 36, 1), (-1.15, 0, 26, 1), (-1.48, 2, 30, 1), (-1.95, -10, 21, .95), (-2.5, -5, 23, .9),
           (-3.1, -8, 18, .7), (-3.6, -8, 15, 0)]                                                     # the veins: along the body the net's middle and half its height in degrees up from straight out, and how strong it is

    @staticmethod
    def spots(r, side):
        """(z, degrees up, half as wide) down one side."""
        j = lambda q: r.uniform(-q, q)
        out = [(1.735 + j(.01), 38 + j(4), .036), (1.645, 45 + j(4), .062), (1.575, 38 + j(3), .058), (1.46, 53 + j(4), .070), (1.44, 25 + j(4), .034), (1.32 + j(.02), 37 + j(4), .046), (1.22, 47 + j(5), .052), (1.12 + j(.02), 31 + j(4), .036)]          # behind the eye and on the neck
        out = [(z, up, size * 1.12) for z, up, size in out] + [(1.88 + j(.02), 74 + j(6), .030), (1.60 + j(.03), 78 + j(4), .040)]          # one or two on the back of the head
        z, k = 1.06, 0
        while z > -3.86:
            size = np.interp(-z, [-1.5, -1.0, 1.2, 2.4, 3.9], [.062, .090, .097, .075, .032]) * r.uniform(.72, 1.28)
            up = np.interp(-z, [-1.5, -1.1, 1.4, 3.9], [44, 50, 54, 58]) + r.uniform(-11, 11) + (9 if k % 2 else -5)
            out.append((z + r.uniform(-.03, .03), up, size))
            if r.random() < .40:
                out.append((z + r.uniform(-.09, .09), up - r.uniform(24, 34), size * r.uniform(.35, .6) * (-1 if -1.70 < z < -.45 else 1)))          # behind the saddle only the big ones: quiet skin round the blanket
            z -= size * r.uniform(2.5, 3.6) + .035
            k += 1
        return out

    @staticmethod
    def glow(hot, fire, halo, spot, haze):
        """What the glow picture holds: the strokes, deep red at their edge and yellow-orange in the middle; red that sinks into the plates; the warm lower side; the spots as embers."""
        a = fire[:, None] * (lin(188, 26, 2) * (1 - hot[:, None]) + lin(255, 142, 26) * hot[:, None])
        return a + (halo * (1 - fire))[:, None] * lin(140, 18, 2) + (haze * (1 - fire))[:, None] * lin(104, 32, 6) + spot[:, None] * lin(150, 72, 12) * .45


class Ash(Ember):
    """The old ones of the basalt: burnt out to pale ash like a log in the morning, black below and on the hands, charred blotches, and what still burns shows through cracks along the back."""
    NAME, SEED = "ash", 41
    BACK, HIGH, FLECK, RUST, FLANK, BELLY = lin(150, 142, 134), lin(222, 214, 202), lin(250, 248, 242), lin(112, 101, 95), lin(66, 58, 57), lin(47, 41, 41)
    HAND, PAD, LIP, LIPS, RIM, MOUTH = lin(46, 39, 39), lin(112, 88, 80), lin(74, 64, 62), (lin(66, 58, 57), lin(54, 47, 46)), lin(52, 45, 45), (lin(178, 92, 82), lin(80, 22, 24))
    SPOT = lin(44, 35, 34), lin(27, 23, 24)
    CHAR, SCORCH, MELT, CRACK = lin(38, 32, 32), lin(66, 24, 16), lin(60, 50, 49), (lin(244, 132, 34), lin(150, 30, 8))
    EYE, LOOK = (lin(255, 150, 60), lin(222, 82, 22), lin(96, 28, 10)), Ember.LOOK
    WARM = 0.
    FINE, CHARRED, TAPER = .55, .10, .55
    SOOT, CLOUDS = (.046, .96), (4.6, .10, .75, .62)
    PLATES = (.30, .150)

    NET = [(1.60, 58, 20, 0), (1.42, 58, 24, .8), (1.10, 60, 34, 1), (.70, 62, 38, 1), (.10, 60, 36, 1), (-.60, 60, 38, 1), (-1.20, 60, 38, 1), (-2.0, 60, 36, 1), (-2.9, 58, 34, .9), (-3.6, 56, 30, .5), (-3.9, 56, 26, 0)]

    @staticmethod
    def spots(r, side):
        """Few and big, and never two rows: they lie where the ash meets the black."""
        out = [(1.92, 70, .034), (1.70, 34, .050), (1.52, 24, .066), (1.30, 14, .080)] if side > 0 else [(1.74, 46, .044), (1.58, 18, .072), (1.36, 30, .060)]
        z = 1.05 + .12 * side
        while z > -3.7:
            size = np.interp(-z, [-1.5, -1.0, 1.2, 2.4, 3.9], [.080, .125, .135, .100, .040]) * r.uniform(.65, 1.35)
            out.append((z, r.uniform(-6, 52), size))
            for _ in range(r.integers(0, 3)):
                out.append((z + r.uniform(-.22, .22), r.uniform(-16, 30), size * r.uniform(.25, .6)))
            z -= size * r.uniform(2.2, 5.0) + .06
        return out

    @staticmethod
    def glow(hot, fire, halo, spot, haze):
        a = fire[:, None] * (lin(196, 30, 2) * (1 - hot[:, None]) + lin(255, 150, 34) * hot[:, None])
        return a + (halo * (1 - fire))[:, None] * lin(150, 22, 3)


COATS = {"ember": Ember, "ash": Ash}
