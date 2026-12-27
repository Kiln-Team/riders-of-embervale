# SPDX-License-Identifier: MIT
"""How a gait goes on a hill. A body that goes along the ground has its legs at right angles to it, like a table: uphill it seems to lean back, downhill to fall on its nose. So the
feet stand elsewhere under it. A horse's stand further back uphill, the weight goes over the forehand, the neck reaches forward and down, and the knees come up. Downhill they stand
further ahead, the hind legs come in under the body, the weight goes back and the head comes up.

Each clip is for a steep hill; the graph blends between it and the gait on level ground by how steep it is (its input "slope", src/HorseSprings.cs). The feet land and leave in the
same moments and go as far, for the speed stays the same and the rider sits the same stride, and the saddle moves as on level ground.

The description, "hills", for each way: `ahead`, how far ahead the feet of a row stand of where they do on level ground, metres; `high`, how much higher they come up, of all; `body`, degrees.
`toe`: where a leg folds or stretches to reach the ground, the solver turns the whole foot along with the leg above it. Uphill a horse's forelegs fold, for the ground rises towards them: a foot
lands on its heel and then stands on its toe. Degrees over the toe on a steep hill, at the shares `stance` of the stance, as measured. The clip turns the foot back by as much."""
import copy

from .gait import Gait

WAYS = "up", "down"


def turned_back(rig, way, gait, k):
    hills = rig.animal["hills"]
    t = hills[way].get("toe", {}).get(gait, {})
    degrees = t.get(k) or t.get(rig.legs[k].row)
    return tuple(zip(hills["stance"], degrees)) if degrees else ()


def on_a_hill(g, gait, way):
    """The gait `g` on a steep hill, way "up" or "down"."""
    hill, straight = g.rig.animal["hills"][way], g.body

    def body(ph, b):
        if straight:
            straight(ph, b)
        for k, x in hill["body"].items():
            setattr(b, k, getattr(b, k) + x)
    feet = {}
    for k, f in g.feet.items():
        f = copy.copy(f)
        f.lead = f.bias + hill["ahead"][g.rig.legs[k].row]
        f.H = tuple(h * (1 + hill["high"]) for h in f.H)
        f.level = turned_back(g.rig, way, gait, k)
        feet[k] = f
    return Gait(g.rig, g.T, g.v, feet, body=body, drop=g.drop, vx=g.vx, like=g)
