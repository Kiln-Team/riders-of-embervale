# SPDX-License-Identifier: MIT
"""The pegasus's flight scripts (art/pegasus/anim), read as they are, with the gryphon's wing in place of theirs: `fly`, `swoop`, `link`, `stroke`, `ground`. Their looks know no rig: air.py gives them the gryphon's body."""
import sys
from pathlib import Path

ART = Path(__file__).resolve().parents[1]
sys.path[:0] = [p for p in (str(ART / "pegasus/anim"), str(ART / "pegasus"), str(ART / "gryphon"), str(ART)) if p not in sys.path]
sys.dont_write_bytecode = True
import gwing  # noqa: E402

sys.modules["wing"] = gwing
CLASH = "rig", "look", "follow"                                        # names the dragon's clay scripts (shape.py) use too: each side keeps its own
theirs = {n: sys.modules.pop(n) for n in CLASH if n in sys.modules}
import fly  # noqa: E402,F401
import ground  # noqa: E402,F401
import link  # noqa: E402,F401
import stroke  # noqa: E402,F401
import swoop  # noqa: E402,F401

for n in CLASH:
    sys.modules.pop(n, None)
sys.modules.update(theirs)
