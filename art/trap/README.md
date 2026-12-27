# The trap for a dragon

Made by scripts, not by hand: change a number, run it again. State: grey, waiting for a yes before it is painted.

| File | What it does | Needs |
|---|---|---|
| `shapes.py` | the tools: ropes that pull tight round things, trunks, forged bands, blades, prisms | numpy |
| `trap.py OUT [head.npz] [lies.npz]` | builds everything: `trap.npz` (as fine as it gets), `net-0..3.npz` (the net's four levels for the game), `places.npz` (where core, bait and ropes are), with `lies.npz` also `net-lies.npz` | numpy, 10 s |
| `pose.py` | our dragon in one moment of a clip, and her head alone (the bait) | numpy |
| `drape.py` (in Blender) | the net falls on her in that pose; no rope may run through her | Blender |
| `look.py` (in Blender) | clay pictures; `VIEWS` has the places to stand | Blender |

The origin lies between the feet of the posts, z runs to the bait, metres.

**`HER` at the top of `trap.py` is how big the dragon is built, against her first size (0.75).** Net, posts, bait and free ground follow it. What a player uses stays: the cores hang 2.6 m high.

## What it is
- Two raw tropical trunks, leaning in, 12.75 m apart, 9 m to the wheel and 9.8 m to the tips of the horns. Six-sided celestium feet with claws, celestium bands, on top the thrower: a crescent of two blades with a wheel in it.
- The head rope runs over both wheels down to a **core** on each side, held between two claws, chained to the foot. Break a core and its claws let go: its force throws the net forward, 10 m, onto the dragon.
- The net: leather rope with a dull coat, 16 ropes down and 23 across, celestium bars at the front hem and at the back one. Behind, pegs hold it open.
- The bait, 15 m before the posts: the young dragon's head and a flask of Vorgoth's essence.

## Triangles of the net
| Level | Triangles | From about |
|---|---|---|
| 0 | 51,324 | near by |
| 1 | 16,144 | 18 m |
| 2 | 4,548 | 40 m |
| 3 | 708 | 80 m, ropes painted on |
