# Pegasus: how it is made

The pegasus is the finished war horse plus two wings, made by code: `models/warhorse*.glb` in, `models/pegasus*.glb` out. The horse's joints keep name, order and bind pose; 76 wing joints (38 a side) come after its 88. Everything here is our own work, nothing was taken from outside.

On the ground it plays the horse's own clips with wings, by the horse's own graph under another name (`blocks/pegasus.animations.json`). Its flight is in the same graph: more states, whose clips come from a second file. What the mod has to do for each of them stands in `src/AirLooks.cs`, with the numbers in `src/AirTables.cs`. The creature itself doesn't fly until `flies.py on` is run, because Kiln 33.27 and older refuse a creature with those settings.

## Which horse it is made from
From the horse at commit `cfb1987`, not from the one in `models/` today. Since then the horse's legs were made for the game's foot solver: other axes in its leg joints, four joints more for its soles, 22 clips more for hills. The pegasus has none of that, and a cook reads only its own files (`models/pegasus*.glb`, `models/pegasus-ground-clips.glb`). Only the clips in the water (`WET` in `anim/ground.py`: `swim`, `tread`, `wade`) come from today's `models/warhorse-clips.glb`, for the older horse can't swim. To write those again, get that horse and name it in `HORSE`; without it `make.py` and `anim/ground.py` stop:

    mkdir -p <flat horse>; git archive cfb1987 art blocks models src | tar x -C <flat horse>
    export HORSE=<flat horse>

The clips then come out byte for byte as they are here, but for two kinds that are made from finished clips: the hind legs, and the clips in water. Those files are smaller than they were (`art/anim/armour_joints.py` ends with `art/anim/smaller.py`), and a new run reads the rounded numbers. So do the models, but only on the computer they were made on: on another one the four files came out with another length. The blocks and the recipe are written from today's horse, without `HORSE`; `make_blocks.py` leaves out what only the foot solver needs (`FEET`, `ALONG`).

## Run it
    cd art/pegasus
    ./paint.sh <horse atlas.json> <horse bake dir> <scratch dir>   # coat and cloth from the horse's bakes, feathers from code -> models/textures
    python3 feather_tex.py ../../models/textures                   # the feathers alone
    python3 make.py [0 1 2 3]                                      # models/pegasus.glb, pegasus_lod1..3.glb
    python3 check.py [pose ...]                                    # what goes through what, in the proof poses
    python3 anim/write_clips.py ground                             # models/pegasus-ground-clips.glb
    python3 ../anim/write_recipe.py                                # the skeleton and clip steps of both animals in assets/cook.json
    python3 make_blocks.py                                         # blocks/pegasus.*.json, its creature, its clearance, its model step
    python3 flies.py [on | off]                                    # whether the creature may fly: `on` needs Kiln 33.28; without a word it says which

The wild one, see below: `wild.py`, `anim/write_clips.py wild`, `make_blocks.py wild`, `../anim/bare_graph.py blocks`.

Then cook as for the horse (`art/README.md`): the cook, then `art/anim/turn_graph.py`.

Pictures: `python3 photo/scenes.py [name ...]` poses the model and writes plain triangles, then `blender -b --factory-startup -t 2 --python photo/photo.py -- <shot ...>` draws them. Without Blender, by the small renderer: `python3 look/one.py <out.png> <pose> <direction>` (one picture), `python3 look/poses_sheet.py <out.png>` (all proof poses), `python3 look/film.py <out dir> 0 180` (frames of the turntable, 30 a second). `JOBS` is the number of processes. `PEGASUS_WORK` is the scratch folder (default `out/pegasus/work` beside the repository).

The rider in pictures and checks is a figure made from the game's skeleton. It stays in the scratch folder, never here; without it everything still runs, minus the rider.

## The files
| File | What |
|---|---|
| `wing.py` | Bones and feathers of the open wing, the folded wing, the joints, and `pose(...)`: controls in, joint moves out |
| `quill.py` | Outlines of the nine kinds of feather and their places in the texture; shared by mesh and painter |
| `feathers.py` | The mesh of one wing for each level, with joint weights |
| `feather_tex.py`, `coat_tex.py`, `coats.py` | The painters and the liveries (`pearl`) |
| `barding.py` | Cuts the horse's plates and cloth back where the wing grows and folds |
| `portrait.py` | The picture of this look in the horse window and the HUD |
| `make.py` | Puts it together: barding, swollen shoulder, short feathers over the seam, wings, skin, glb |
| `poses.py`, `check.py` | The eleven proof poses and their measurements |
| `look/` | A small renderer for single pictures, the pose sheet and the turntable, and `scene.tilt`, the one control that turns the whole animal, seat included, about (0, 1.80, 0.23) |
| `photo/` | Scenes, cameras, light and Blender materials of the pictures |

| `anim/at_home.py` | Lies down, rests, sleeps, gets up, naps, drinks, eats: the horse's clips of `art/anim/resting.py` with wings (`models/pegasus-care-clips.glb`) |
| `wild.py`, `wild_mane.py` | The wild one's body without tack, and its mane |

## The wild pegasus
A body without a strap on it, a wild animal's day, and a graph that doesn't jingle. Nothing of it touches the tame one: other files, the same skeleton, joint for joint, so a creature that is won only changes its model.

    export PEGASUS_WORK=<scratch> HORSE=<flat horse> PEGASUS_SKELETON=<models/pegasus.glb without the armours' joints: art/anim/armour_joints.py --off>
    python3 coat_tex.py <bare horse's bake> <bake> <scratch> wild  # coat_pearl_wild.png, hoof_pearl_wild.png: whole where the tack lay on the other one
    python3 wild.py [0 1 2 3]                                      # models/wild_pegasus.glb, _lod1..3; then art/anim/armour_joints.py and art/tools/round_looks.py
    python3 anim/unbroken.py; python3 anim/fling.py                # its 19 clips and the one in the air into the scratch folder
    python3 anim/write_clips.py wild; python3 ../anim/armour_joints.py ../../models/pegasus-wild-clips.glb     # never `ground` or `air` for this: those files are accepted as they are
    python3 anim/write_beats.py [CLIP ...]                         # when its wings press; write_recipe.py puts their sounds by it
    python3 make_blocks.py wild; python3 ../anim/write_recipe.py; python3 ../anim/bare_graph.py blocks
    python3 anim/seat_bare.py scores; python3 anim/seat_bare.py poses; python3 anim/seat_bare.py write; python3 ../rider_clips.py --also bare_air      # its first rider in the air
    KILN_CANDIDATE_ROOT=<Kiln checkout> python3 ../anim/turn_graph.py            # after the cook

- **`anim/unbroken.py`**: the wild horse's clips joint for joint (`models/warhorse-clips.glb`), to the frame, with wings that take part. Its rider on the ground is the horse's (`art/anim/bareback.py`), so no throw may be longer or shorter than the horse's.
- **`anim/fling.py`**: `flings`, 1.1 s between two throws in the air, in which it wants its rider off. Only the wild graph has it (`models/pegasus-wild.json`). Roll and nose of the body belong to the signs of the throws, so there is next to nothing of them in it.
- **`anim/seat_bare.py`**: a twin without a saddle for every seat of `anim/seat.py`, the ways to lean against a throw, and two that have no twin: `bare_air_flings`, for `flings`, and `bare_air_falls`, the drop, which is timed to the figure in `src/Wild/Air`: change one and the other has to follow.
- **`pegasus-bare`**, its graph, is the tame one with the states of the wild clips and `flings` and without the layer of the hind legs: that one needs two numbers more, and a wild animal has none to spare. `art/anim/bare_graph.py` gives its clips second ids whose events set off no leather and no plates.

## Wing controls
`wing.pose(left={...}, right={...}, body=<move of spine_006>, **both)`, degrees unless said otherwise. All start at the glide.

`fold` 0 to 1 · `raise_` up/down · `sweep` back · `twist` leading edge up · `root` share the shoulder blade takes · `elbow`, `fore_up`, `fore_twist` · `wrist`, `hand_up`, `hand_twist` · `fan` spread of the primaries (1 = glide), `fan_back`, `slat` each primary about its shaft, `bend` primary tips · `trail` arm feathers up, `sec`, `spread_sec` · `thumb` · `tert`, `tert_up`

## The flight clips
    cd art/pegasus
    python3 anim/fly.py                                            # builds every clip into the scratch folder (about a minute); only what changed
    python3 anim/seat.py                                           # the rider's seat for each clip
    python3 anim/write_clips.py air                                # models/pegasus-air-clips.glb and flight.json; `numbers`: flight.json alone
    python3 anim/write_seats.py                                    # the rider's poses in the air: art/poses/clip_rider_saddle_air_*.bin; then art/rider_clips.py
    python3 anim/write_looks.py                                    # src/AirTables.cs from flight.json
    python3 anim/hind.py                                           # models/pegasus-hind-clips.glb and pegasus-hind.json, the hind legs up there; after every change of the clips above
    python3 anim/ground.py                                         # the horse's own clips with wings
    python3 anim/clear.py first 60                                 # what the wings touch along the test flight; clear.py <state> <frames> for single places
    python3 anim/jolts.py                                          # what jerks along the test flight
    python3 anim/flight_film.py <dir> ride 0 1200                  # frames of the test flight, 30 a second; `beside` is the second camera

| File | What |
|---|---|
| `anim/stroke.py` | The one beat of the wings all flapping is made from: `BEAT`, and how the body rises and nods in it. `FLOW` is the same beat with a long wave from the shoulder to the feathers: flap, hard flap and the strong beat. Hover, brake and the runs keep `BEAT` |
| `anim/fly.py` | The states: one function each of time, `turn` and `climb`; the legs in the air; the lean of the whole animal |
| `anim/ground.py` | Wings over the horse's clips: how they hang and sway, where they open (`OPEN`), take-off and touchdown at a run (`RUN`) |
| `anim/stand.py` | Up from a stand (`takeoff`) and down on the spot (`landing`): once each, written in the world and handed on with the way the body goes |
| `anim/seat.py` | The rider's seats in the air and in the moves from and to the ground, solved by the horse's `rider.py` |
| `anim/write_clips.py`, `anim/write_seats.py`, `anim/write_looks.py` | What the mod ships of all this: clips, the rider's poses, the numbers |
| `anim/link.py` | From one way of beating into another (hover to flap, flap to hard flap and back): once each, made out of the two loops, so that a straight fade does no harm |
| `anim/swoop.py` | Moves in the air written part by part, not mixed out of two loops: into the fast dive (`tuck`) and out of it (`unfurl`), and one strong beat upward for a key (`surge_up`, and the same as `surge_again`: a state that is shown already can't begin again), off the ground out of the horse's own leap (`leap_fly`), once round to either side (`roll_left`, `roll_right`; the turning is the mod's, `ROUND` seconds long, and the wings throw and catch it to that curve). `link.py` hands them out with its own |
| `anim/steer.py` | How the mod steers: blend times, when to leave a beat, how fast `turn` and `climb` follow |
| `anim/blend.py` | Plays the clips as the game's graph does, for looking and measuring |
| `anim/knees.py` | How far the forelegs' knees may fold in the air: `write_clips.py` asks it last, for every clip of the flight but the two gallops |
| `anim/hind.py` | The hind legs in the air. A layer of the graph over the finished looks: sixteen leg joints and the cloth over the thighs, nothing else |
| `anim/hind_film.py`, `anim/hind_clear.py`, `anim/hind_way.py` | Their test flight as frames (`player`: the camera of Flight Feel Full; `side`, `behind`, `croup`), what they touch, and how far each hoof goes in a look, before and after |
| `anim/clear.py`, `anim/jolts.py`, `anim/flight_film.py` | Contacts, jerks, and the test flights: `first` through glide and flap, `second` through hover, hard flap and brake |
| `anim/tour.py` | The third, `tour`: a whole ride from the ground and back, a minute long, with every change of state where the mod would make it |

The fast dive (`stoop`) has two places on `climb` only, -1 and 0, and orders the same nose and bank as the glide: between the two nothing changes in what the mod orders. The rider lies on the neck in it from the first moment to the last.

After a change of a clip: `write_clips.py air`, `write_beats.py` (when the wings press, for their sound), `write_seats.py`, `write_looks.py`, `hind.py`, then `../anim/write_recipe.py`, `../sound/events.py`, `make_blocks.py` and the cook. A new look also needs its line in `write_looks.py` (when it may be left, from where it may be entered) and in `src/AirLooks.cs`.

`turn` runs from -1 (left) to 1 (right), `climb` from -1 (dive) to 1 (climb). A clip is called `<state>[_dive | _climb][_left | _right]`; hovering it is `_sink` and `_rise`.

## The hind legs in the air
A look says in `anim/hind.py` what the horse wants of its thighs, stifles and pasterns. What the hoof does comes from weight: each part hangs from the one above it by a damped spring (`SPRING`) and is thrown by it (`THROWN`). A loop is several rounds of its look long, so its beats stay with the wings and nobody sees it begin again.

In the graph they are the layer `hind`: a machine of its own that goes by the same state as the body, with the same fades but one (`FADE`: they take longer into `brake`), and is empty wherever the legs are their clip's own (the ground, take-off, landing, water, crash). `art/anim/turn_graph.py` builds it, because Kiln's block format knows only a blend there. Both numbers they go by, `legs_turn` and `legs_climb`, are the body's, but late, and swing past it (`LATE`, `src/HindLegs.cs`). So their places lie at 1.25, further out than any flight asks for. Out of a dive they are let down instead: on its way up from below level, `legs_climb` has a slower spring that doesn't swing past (`UP`, `HindLegs.Up`), and `unfurl` and `rein_in` begin tucked and go over into the look that follows (`lets_down`).

In the hover both hang together, one a little lower and later; what they do comes from the wing beat. A sway to the side there must not go through the stride (`bank`): on the spot it reads as jogging.

- **The layer rests on the saved pose below, never on an `EmptyOverridePose`.** When a change into or out of an empty pose is broken off by the next one, the game shows the layer in full for the rest of the fade: up to 53 degrees in one picture (a landing broken off, a touch of the ground, a fall). Kiln's own `hit` layer, in every graph of ours, still has one.
- **Judge them with the camera `player`.** Its rider sees them from behind, where to and fro hardly shows: what reads there is a hoof that comes up because hock and stifle fold.
- **These are the last two places for numbers.** The engine fills twelve of a creature's sixteen, the pegasus the other four. Its slope on the ground (below, step 3) has to share one: nobody reads `climb` there.
- **A machine holds 34 changes.** Each look with legs of its own takes one, each length of fade into a look without them another.
- **The hips come from the finished clips.** When those change, run `hind.py` again.

## Things that bite
- **Bind pose = spread wing.** The model's box is the box of the open wing, and poses with raised wings leave it.
- **Coverts take the joints of what they lie on**, tip joints included (`along_flight`). Without that, the flight feathers push through them as soon as `trail` or `bend` is not 0.
- **Small feathers turn about their own roots** although no joint sits there: three joints that turn alike and lie far apart add up to any point between them (`K1-3`, `U1-3`, `T`/`T2`; `U4` takes over next to the elbow). Move those joints by hand and the feathers slide.
- **Closed wing and a body bent sideways:** `idle_look`, `turn_left` and `turn_right` bring the closed wing against the hind plates. A ground layer has to lift it there.
- **The outline is shared.** After a change in `quill.py` run both `feather_tex.py` and `make.py`, or the cut edges leave the mesh.
- **In the scripts the lean sits in the joint `root`, in the clip files `root` stands still.** The player's place follows the body, not a joint, and a clip cooked with root motion would make the body ignore the orders of its flight. So `write_clips.py` takes the lean out (`level`): in the air the mod orders it with `FlightVelocity.Attitude`, near the ground it goes into the other joints. The saddle is then at its rest place in every flight clip, so the rider needs one place only.
- **`root` keeps its height.** The game blends in straight lines: a height that is right at both sides of a turn makes a V in between, and the whole animal jolts each time the turn passes through zero.
- **The same number means the same nose angle in every state** (`PITCH` in `fly.py`). Otherwise the nose jumps when flap changes to glide in a climb or a dive.
- **The legs hang flat on `root`, the wings are a chain.** The horse's legs hang together and find the ground by the game's foot solver; the pegasus's don't yet, see below.
- **The slots `Generic02` to `Generic05` are wing joints here and the soles on the horse.** `src/HorseSprings.cs` reads soles there from every creature that names the horse's solver, so the pegasus's creature must not name it (`tests/WarHorse.Tests/LegsTests.cs`).
- **Take-off and landing count on the body's way** (`moves` in `models/flight.json`). Another speed and the hooves stand in or over the ground.
- **Work out `climb` from degrees, last.** A dive is twice as steep as a climb; a number that moves evenly turns the nose at two speeds.

## Its hooves on the ground
Today the pegasus stands on a slope or a step as the horse did before the foot solver: its body lies along the ground, its legs stay as the clip has them. What the solver would take, all in one go, for half of it draws legs sideways or not at all:

1. **Models.** `art/model/leg_order.py` on `pegasus.glb` and its three levels: the leg bones along x, four sole joints, 168 joints in all. The wings stay a chain: the script hangs every joint that is no leg on `root`, so it has to learn to leave `wing_*` alone, or the wing clips are written flat too. Simplest is to run `make.py` on today's horse (take the stop in `horsekit.py` out), and see that the joints of the soles get no skin.
2. **Clips.** `anim/ground.py` and the flight clips from the same horse, `root` still. The leg joints of the flight clips (`HANG` in `anim/fly.py`, `stand.py`) are turned about axes that lie another way then.
3. **Hills.** Wings over the horse's 22 clips `_up` and `_down`, and the gaits with their hills in `make_blocks.py` (`write_blends.gaits`, `hilly`), with the slope in the number `climb`: there is no place for a fifth.
4. **Slots.** `Generic02` to `Generic05` for the soles, as on the horse; the four of the wings move to `Generic06` to `Generic09`. Nothing in the mod reads those of the wings yet.
5. **After the cook.** `art/anim/hooves.py` for a second skeleton and graph (`NAME`, `GRAPH` and `SOLVER` are the horse's alone). The solver's number is made from the graph's name, so the pegasus's is another one. Its flying states go into `AIR`, or its legs reach for the ground below it. The settings file can be shared.
6. **The creature.** The horse's four lines and 0.8 with the pegasus's own number: `FEET` and `ALONG` in `make_blocks.py`.
7. **The mod.** `HorseSprings.Solver` is one number: it has to know both, and `InTheAir` the flying states.
8. **Cook** model, clips and graph again, then the check with the game's own code (`art/anim/solver_check` on the branch `foot-harness`) before anybody rides it: a leg that is wrong shows on a player's screen only.
