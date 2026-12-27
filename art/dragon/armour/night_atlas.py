# SPDX-License-Identifier: MIT
"""Where every piece of the Stolen Night lies in its picture: numpy only, so the painter, the writer and the drawing program agree."""
import numpy as np

from .sheets import place, tight

PX, DENSITY = 2048, 366
#        piece: metres along it, metres across, how much larger than that in the picture
SIZE = {"ring": (6.5, .30, 1.15), "degrees": (6.5, .115, 1.15), "hoop": (6.5, .185, 1.2), "hoop2": (6.5, .16, 1.2), "cord": (6.5, .10, 1.1),
        "moon": (3.55, .32, 1.35), "moon_back": (3.55, .32, 1.35), "breast0": (4.73, 1.30, .69), "breast1": (4.32, .49, .70), "breast2": (3.24, .335, .70), "wane": (4.33, .485, .83),
        "pad": (1.20, 1.36, 1.25), "strap": (1.39, .152, 1.0), "frame": (1.55, .25, 1.35), "arc": (1.12, .27, 1.7), "arc_back": (1.12, .27, .8), "sky": (.62, .82, 1.7), "pointer": (1.43, .24, 1.2),
        "arm": (.90, .16, 1.0), "claw": (.42, .18, 1.0), "boss": (.40, .20, 1.0), "bud": (.28, .26, 1.0), "cuff": (1.10, .19, 1.0), "star": (.16, .20, 1.3), "rim": (1.6, .05, 1.0), "rim_stone": (1.6, .05, 1.0), "ray": (1.30, .22, 1.0),
        "world": (.62, .31, 1.3), "red": (.72, .36, 1.2), "sun": (.50, .25, 1.3), "pale": (.90, .20, 1.3), "sky_iron": (1.70, .85, .95)}
TWICE = {"ring": 2, "degrees": 2}                                                              # runs round twice: the same half circle again
ATLAS = tight({k: (w * z, h * z, k) for k, (w, h, z) in SIZE.items()}, PX, DENSITY, 5)

# pieces that run out into points: how wide they are at a place along them, so that nothing in the picture is squeezed
_t = lambda u: np.abs(2 * np.clip(u, 0, 1) - 1)
SLIM = {"breast0": lambda u: 1 - _t(u) ** 1.7, "breast1": lambda u: np.maximum(np.cos(_t(u) * np.pi / 2), 0) ** .75, "moon": lambda u: np.cos(_t(u) * np.pi / 2), "wane": lambda u: 1 - _t(u) ** 2}
SLIM["breast2"], SLIM["moon_back"] = SLIM["breast1"], SLIM["moon"]


def name(mat, isl):
    """The picture's piece for a piece of the armor."""
    if isl.startswith("wane"):
        return "wane"
    return "rim_stone" if isl == "rim" and mat == "silver" else isl


def lay(mat, isl, uv):
    """0 to 1 on a piece of the armor -> 0 to 1 in the picture"""
    n, uv = name(mat, isl), np.array(uv, float)
    if n in SLIM:
        k = {"wane0": 1., "wane1": .62, "wane2": .37, "wane3": .21, "wane4": .10}.get(isl, 1.)       # the thinner the sickle, the less of the stone it shows
        uv[:, 1] = .5 + (uv[:, 1] - .5) * SLIM[n](uv[:, 0]) * k
    if n in TWICE:
        uv[:, 0] *= TWICE[n]
    return place(ATLAS, n, uv)
