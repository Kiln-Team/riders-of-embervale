# SPDX-License-Identifier: MIT
"""The fox in plain clay on its joints, with the volume of its hair, to look at gaits before there is a game model:  python3 art/fox/rideclay.py TOOL WORK OUT.npz [cell]
The hair is only a thicker skin here: ruff, breast, thighs and the bushy tail."""
import sys
from collections import defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "art"), str(ROOT / "art/fox")]
import shapes  # noqa: E402
from kit.film import clay as K  # noqa: E402

DARK = dict(nose=(.02, .018, .016), spark=(.8, .8, .8), whisker=(.1, .09, .08), pad=(.06, .05, .045), gum=(.20, .09, .09), tongue=(.30, .16, .15), liner=(.02, .015, .013), iris=(.42, .24, .05), earbowl=(.16, .15, .14), limbal=(.05, .03, .01))
plain = shapes.body


def body(name):
    c = plain(name)
    r = c.rig
    V = shapes.V
    shapes.rope(c, r.tail, "pelvis", [(0, .12, .12, .13), (.10, .14, .13, .16), (.30, .20, .18, .24), (.55, .25, .22, .29), (.78, .24, .21, .27), (.92, .17, .15, .18), (1, .05, .05, .05)], .08, 60, into=(0, -.05, -.02))
    c.add([V(0, 1.62, .98), V(0, 1.42, 1.02), V(0, 1.24, .92)], [.20, .20, .15], [.18, .17, .14], [.18, .17, .14], on=["neck_001", "spine_006"], k=.08, n=12, label=2)          # breast
    c.add([V(0, 1.80, 1.08), V(0, 1.72, 1.20)], [.25, .23], [.19, .17], [.24, .22], on=["neck_001", "neck_002"], k=.08, n=8, label=2)          # ruff
    return c


def main():
    tool, work, out, *more = sys.argv[1:]
    shapes.body = body
    K.COLOURS = defaultdict(lambda: (.27, .26, .245), K.COLOURS | DARK)
    sys.argv = ["clay.py", str(ROOT / "art/fox"), "shapes.e", tool, work, out, *more]
    K.main()


if __name__ == "__main__":
    main()
