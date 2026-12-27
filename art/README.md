# The horse's art: how to change it and export again

Everything the game cooks is made by scripts from one Blender file. The clips have their own scripts in `art/anim/`, sounds in `art/sound/`.
Tested with Blender 5.3 and Python 3 with numpy and Pillow, on Linux. Run everything from the mod's folder.

## What you need on disk
Blender files are over GitHub's file limit, so git ignores `art/*.blend`:

| File | What it is |
|---|---|
| `art/warhorse_base.blend` (36 MB) | The input of every script: the bare horse body, its rig and the first version's clips |
| `art/warhorse.blend` (69 MB) | To look at and try things in: every piece of tack as its own object, painted as Crimson Bay. No script reads it |

`art/model/base.py` made the base file from the CC0 horse and the first version's glb: `blender -b --python art/model/base.py -- <old warhorse.glb> <source.blend> <out.blend>`.

## Export
```bash
W=/tmp/warhorse; mkdir -p $W/lv $W/bake
# 1. all pieces, separate, with the texture layout (parts.atlas.json is written beside the blend)
blender -b art/warhorse_base.blend --python-exit-code 3 --python art/model/build.py -- $W/parts.blend
# 2. only when a shape or the texture layout changed: helper maps, then the textures
blender -b $W/parts.blend --python-exit-code 3 --python art/model/bake.py -- $W/bake 1024
FINAL=1 bash art/model/paint_all.sh $W/parts.atlas.json $W/bake $PWD/models/textures
# 3. the four levels of detail; skeleton and bind pose are copied from the shipped glb
for l in 0 1 2 3; do blender -b art/warhorse_base.blend --python-exit-code 3 --python art/model/level.py -- $l $W/lv - $PWD/models/warhorse.glb; done
cp $W/lv/warhorse.glb.new models/warhorse.glb; cp $W/lv/warhorse_lod?.glb models/
python3 art/model/leg_order.py models/warhorse.glb models/warhorse_lod?.glb
# 4. materials, body and the model steps of the recipe
python3 -B art/model/make_blocks.py
```
**The armours' own joints** (what turns, floats or hangs on them by itself: `art/model/armour_float.py`) stand behind all others, the same eighteen on horse and pegasus, and every clip moves them. Before anything that
writes the skeleton or clips anew (the clips' writers, `art/pegasus/make.py`), take them out of the files it reads: `python3 art/anim/armour_joints.py --off models/warhorse*.glb ...`. After it put them back, as the last step before the cook:
`python3 art/anim/armour_joints.py models/{warhorse,tack,wild,pegasus}{,_lod?}.glb models/*-clips.glb`. Both leave every other number as it is; `--check OLD NEW` proves it.
At the very end it packs the files of clips small (`art/anim/smaller.py`: turns in 16 bits, places in steps of .008 mm; cooked, no joint of the horse is more than .8 mm off, no wing tip more than 4.3), and from then on they can't lose the joints again: write the clips anew instead.
The rider's poses: the four scripts write them into `art/poses`, `python3 art/rider_clips.py` makes `models/rider-clips.glb` and its step in the recipe of them. Those of a wild pegasus's first rider in the air are in `art/poses/bare_air` and have a file of their own: `python3 art/rider_clips.py --also bare_air`.
**The very last step before the cook** rounds the finished models and pictures where nobody can see it, for a smaller download: `python3 art/tools/round_looks.py`. It keeps the full quality in `art/full`, where the scripts that draw look
first. Before you change a model or a picture in `models/`: `python3 art/tools/round_looks.py --off` (with the files' names, or for all), and the step again at the end. `--check` says whether all is rounded.
After a change of `blocks/animations.json`: `python3 art/anim/bare_graph.py blocks`.
Then cook as usual (`kiln cook`, or Kiln's `tools/modelcook/modelcook.py recipe assets/cook.json --update-manifest`). It takes the tools of Kiln 0.2.0-dev.33.28 or newer: older ones don't know the timed states a wild horse bucks with.
With all the armours that is more than a hundred models, ten seconds or more each. `python3 art/tools/cook_looks.py --kiln <Kiln checkout>/tools --game <game folder>` makes the models side by side, as many as the machine
has room for, and leaves the same files as that cook in one piece. It writes everything or, with a word on why, nothing.
After it run `KILN_CANDIDATE_ROOT=<Kiln checkout> python3 art/anim/turn_graph.py` (the pegasus's hind legs in the air; legs that hang together for the game's foot solver: `art/anim/hooves.py`; and the graph of a horse that wears nothing, without the sounds of tack: `art/anim/bare_graph.py`).
It writes into `assets/graphs`, and `assets/cooked` stays as the cook wrote it: Kiln cooks a package completely or not at all, so the package goes without `assets/cooked`, every player's PC cooks it anew from the recipe, and what no cook makes lies in a folder
of its own. `assets/assets.json` names our graphs last, because of two files with one id Kiln serves the later one. It has to be exactly what the cook leaves: if one of the cook's lines is missing, a player's cook writes all of its lines behind ours, and the plain graphs win. The proof, after
packing: unpack, cook, and `assets/assets.json` is the same to the byte. After an update of the game that changes how such files are laid out, make them again.
Step 3 gives the same bytes every time. `paint_all.sh` can do single jobs: `metal leather cloth coat-normal coat hair small`, and `COATS=grey` paints one livery. It runs three at a time (`MAX=3`).

## Where things are
| To change | Edit |
|---|---|
| Armour, saddle, bridle, cloth: shapes and weights | `art/model/tack.py` (geometry helpers in `forge.py`) |
| The body's build, and the room under the armour | `art/model/horse.py` |
| Mane, forelock, tail, feathering | `art/model/hair.py`, strand textures in `hair_tex.py` |
| Colours and names of the liveries | `art/model/liveries.py`, then paint and `make_blocks.py` |
| Paint: steel and brass, leather, cloth, coat, hooves and mouth | `art/model/paint_*.py` |
| How much each level keeps | `LEVELS` in `art/model/level.py`; when it takes over: `PIXELS` in `make_blocks.py` |
| Slots, colliders, bounds | `art/model/make_blocks.py` (it writes `blocks/bodies.json`) |
| How a gait turns and goes up and down hills: which clips it mixes, by which numbers | `art/anim/write_blends.py` (it writes them into `blocks/animations.json`), then `art/pegasus/make_blocks.py` and `art/anim/write_recipe.py`, and cook |
| How much room the files of clips take in the package | `art/anim/smaller.py`, the last step of `art/anim/armour_joints.py` |
| Which joints hang on which, and the four joints that mark where the hooves would stand on level ground | `art/model/leg_order.py`, `art/anim/hooves.py` |
| The eighteen joints of the armours: rings that turn, slabs that float, a lantern, ribs that breathe | how they move: `art/model/armour_float.py`; into the files: `art/anim/armour_joints.py` |
| How far the skin of the lower jaw goes with the jaw when the mouth opens. The last step after any new model of a horse: `python3 art/model/jaw.py` on all of them (`models/*.glb models/armour/*.glb`; the horn and the clips have no jaw and stay as they are) | `art/model/jaw.py`, `test_jaw.py` |
| The six joints for stirrups and cloth | `art/model/tack_joints.json`, `add_tack_joints.py` |
| How the neck plates move with the neck | `CRINET_W` in `art/model/tack.py`; find new numbers with `art/model/fit_crinet.py` when a clip bends the neck further than today's |
| How the tail's hair hangs on its five joints | `TAIL_AT` in `art/model/hair.py` |
| How far the top of the forelegs lags under the breast lames | `legs` in `build.breast` and `horse.conform` |
| How the flank's coat stays under the rearmost side plate when the thigh bends | `flank_mix` in `art/model/tack.py`, its zone in `build.breast` |
| How far the two breast lames swing out with the forelegs | `skin_lame` in `art/model/tack.py`: nothing beside the breast plate's rim, most at the lowest edge, so plates that overlap move alike |
| How the breast plates lie over each other | `lap` in `peytral`: it pushes a plate out until the top of the next one is 11 mm behind it |
| Which materials the game draws from both sides | `TWO_SIDED` in `art/model/mats.py`: thin things that can be seen from behind |

## Check it in motion
```bash
blender -b $W/parts.blend --python-exit-code 3 --python art/model/motion_check.py -- models/warhorse-clips.glb 8
```
For each clip it prints how far the plates are from stiff (mm), how much coat shows through the armour, how much cloth through the steel, and how much of the reins is hidden. Good is: plates under about 35 mm (the lowest breast lame, which swings: under about 45 mm), coat and cloth around 1 % or less of the covered points, reins 0 % (up to 7 % while grazing). It only watches coat that is covered at rest, so also look at the forelegs against the breast lames at the longest reach of canter and gallop.

## A new livery
Add it to `liveries.py`, paint `cloth` and `coat` with `COATS=<key>`, run `make_blocks.py`. It gets its own model step, and a creature block picks it with `ai.tune` `"ModelResource.model"`. It adds 4 to 5 MB to the download. Then its portrait, below.

## Icons and portraits
```bash
blender -b --factory-startup --python art/icons/make_horn.py -- art/icons/war-horn.png 512 128
magick art/icons/war-horn.png -resize 256x256 art/icons/war-horn-256.png
blender -b <level 0 as a blend> --python art/portraits/make_portraits.py -- <render dir> 48      # give level.py a blend path instead of "-" to get one
blender -b --factory-startup --python art/portraits/make_portraits.py -- <render dir> 48 bay-bare,black-bare,grey-bare,chestnut-bare,cream-bare      # in saddle and bridle alone
python3 -B art/portraits/frame.py <render dir> .                                                    # art/portraits/<key>.png and mod-icon.png
mkdir -p icons/portraits; cp art/portraits/*.png icons/portraits/; for p in art/portraits/*.png; do magick $p -filter Lanczos -resize 100x100 icons/portraits/$(basename $p .png)-small.png; done; cp art/icons/war-horn-256.png icons/war-horn.png   # what the mod loads
```

## The horn in the hand
```bash
python3 -B art/horn/make_model.py      # models/war-horn*.glb and models/textures/horn_*.png; numpy and Pillow, no Blender
```
Then cook. The model's origin is the slot of the right hand; the head of the script says how the horn lies in it and why. To hold it otherwise, change `GRIP`, `TURN` and `AT` there.

## Input pictures
`art/textures/{hoof_albedo,mouth_albedo,coat_normal}.png` come from the first version of the horse and are read by the paint scripts. The rest of that version (its scripts and textures) is in git's history.

## Sources
The horse's body is "Horse Rigged All Gaits" by fdoss001, <https://blendswap.com/blend/28627>, CC0 1.0. All tack, hair, textures and icons are our own work.
