# How to add a mount

A mount is **one description** (`mounts/<key>.json`), **one model** and **its clips**. No new class, no copied script. Run everything from the mod's folder, with Python 3 and numpy.
Finished examples to copy from: `horse.json` (hooves) and the drafts in `mounts/drafts/`: `leopard.json` and `fox.json` (paws, a spine that bends, a soft tail), `scorpion.json` (eight legs, a stiff body), `croc.json` and `turtle.json` (short legs, at home in the water).

Every animal made with this kit is written in `mounts/drafts/<key>.json`, and stays there: that file is the one the kit reads and the one to change. The mod takes `mounts/*.json` only: `art/kit/game.py` makes that one out of the draft and `<key>.code.json` when step 6 finds nothing missing. Never change it by hand.

## A new content pack

Use `packs/<folder>/` as the root for **all** of the new mounts' files. The scripts stay in this repository's `art/`. A player installs the resulting `.kiln` beside Riders of Embervale on both client and server and restarts. Keep the pack id, mount keys, coat keys, pet prefixes, herd maps and rider numbers for the life of the save.

1. Start with the manifest and recipe in `packs/heights/`. Set a new id, name and version in `kiln.mod.json`. Keep `side: both`, `clients: mod`, API 0.2.85, the required Kiln and Riders dependencies and no entry assembly. Beside it lies the pack's own icon, `mod-icon.png` (256 pixels square, clear around it; `art/portraits/pack_icon.py` drew the one of Heights). In `assets/cook.json` put the same id in `mod`, a fresh UUID in `guidNamespace`, the existing player skeleton input and an empty `steps` array.
2. Write `riders.json`, for example `{"pack":1,"mounts":["dusk"],"effects":[],"sounds":[]}`. List just the pack's own effect and sound names. Supply `i18n/{en,de,fr}.json` in the same format as the main mod, starting with `{}`. Include each animal's words and its moves. The kit adds its coat names. Never replace a main-mod line.
3. Follow the steps below inside the pack. Give each animal its own `mounts/drafts/KEY.json`, `KEY.code.json` and skeleton. Use a unique order after the built-ins, a free one-digit `rider.short` (1–9), and distinct creature names. Use `--pack "$p"` on the kit's commands. Put the finished meshes, levels, animal and rider clips, measurements and footfalls in `models/mounts/KEY/`. Put armour descriptions in `art/armour/mounts/`, textures under `models/textures/`, sounds under `audio/mounts/KEY/` and effects and materials under `blocks/`. Make each coat's two stable and two HUD images with `art/kit/portrait.py --pack "$p" KEY COAT PICTURE.png`.
4. For each animal with sounds put its soundcook steps in `mounts/drafts/KEY.audio.json` inside the pack. Use the pack recipe's `guidNamespace`, then `steps` with paths relative to `assets/` such as `../audio/mounts/dusk/call.wav`. Put the cue names in `riders.json` under `sounds`. The kit replaces all the pack's sound steps from the drafts on each run. A discarded take drops out of the package too.
5. Run these from the repository root, substituting the folder and keys. Generate all animals together. The kit qualifies custom graph states and inputs for the main mod. The pack owns its creatures, models and foot solvers. Kiln uses flight for wall climbing and diving too. The kit gives each coat with `parts.clings`, `parts.swims.dive` or `parts.flies` a grounded flight body. Check that both the tame and wild creatures have `ai.flight` and that every graph they use has `flightRoles`. When adding a movement that needs flight, update `animal.needs_flight` and the independent checks in `pack.py`.

```bash
p=packs/example
python3 art/kit/make.py --pack "$p" dusk --out "$p/models/mounts/dusk"
python3 art/rider_clips.py --pack "$p" --animal dusk --poses /path/to/rider-poses
# For a rig with the foot solver, order the finished body and clips before rounding.
python3 art/kit/leg_order.py --pack "$p" dusk
python3 art/kit/leg_order.py --pack "$p" dusk --check
python3 art/tools/round_looks.py --pack "$p"
python3 art/kit/game.py --pack "$p" dusk
python3 art/kit/blocks.py --pack "$p"
python3 art/tools/join_mount_armours.py --pack "$p"
python3 art/kit/test_pack.py
python3 art/kit/pack.py "$p" --check
python3 art/kit/pack.py "$p" --cook /path/to/server-archive --out dist/example-1.0.0.kiln
```

An effect that uses `prop:<pack-id>.<name>` needs a matching template in the pack's `content/` and a model step in `assets/cook.json`. A prop without collision, such as the Gryphon nest, has no skeleton. Give its `ModelResource.model` the ID derived by Kiln from the pack id, `model` and the step name. The pack check follows these references and includes the prop and its levels.

Put one armour description per item in `$p/art/armour/mounts/KEY-ITEM.json`. All coats wear the same item. When vertices carry a coat’s colours, put its own mesh and levels in `model.coats`, keyed by the full coat name. For example, see `packs/heights/art/armour/mounts/gryphon-l2.json`. The default and alternate models share `pixelSizes`. The join checks the bones, materials and level count for every coat. Include the light maps named under `emissive.map` too.

To reuse fur or cloth, give the material's local block name as its value in the armour description. Heights uses `"gryphon.armour.t1.soft": "salamander.armour.t1.soft"` because both models use the same fur sheet. Kiln looks up raw material GUIDs in the game's archive. A material from another mod cannot be resolved there. Check the material names on every level with `pack.py --check` before the client cook.

Keep the unrounded originals in `$p/art/full` for the next pass. The download includes only files the pack uses. Run the round, game, blocks and armour commands again with `--check` after generating the pack. When rebuilding a model, pass `--pack "$p"` to `art/kit/model/glbs.py` and `art/kit/model/untack.py` too.

The solver needs leg chains even when the rest of the rig already has wings or a tail in chains. The leg tool reads the pack draft, leaves the rider alone and skips files already ordered. If other joints use Generic02 through Generic05, assign the soles separate slots in `skeleton.sole_slots`. Include any compiled shader named by an effect, for example `shaders/build/dusk.spv`.

Use the rider tools with the skeleton environment in step 7. The cook uses a temporary copy and a separate server archive. The ZIP includes the generated `assets/assets.json` beside the recipe and leaves the local `assets/cooked/` files behind. Omit `--cook` only if the folder already has a current asset list. Run the normal main project pack separately. It excludes `packs/**`. Check the horn and stable with the pack, without it, then after reinstalling. A saved mount must rest while its pack is absent and return with its name, needs and gear.

For the two-packs integration run, `python3 art/kit/trial.py --kiln /path/to/kiln --sdk /path/to/sdk` sends the committed revision to the shared runner. Supply the directory with both Kiln.Sdk and Kiln.Api packages. Add `--version VERSION` for a feed containing several versions. The runner compares the main archive with beta.7 and cooks both unpacked downloads in temporary folders. Read `summary.json` and the cook logs in the printed directory. A dedicated server skips client meshes. Use `--fox` for a smaller rehearsal. This uses a copy of the built-in fox and checks the Heights sounds separately. The fox archive is only a cook test and reuses the original animal's keys.

The packaged DLL must load the pack, release it and load it again. Every new rider pose must have a matching cooked clip.

For the client check on the shared PC, run `python3 art/kit/client_trial.py /path/to/trial-output --kiln /path/to/kiln --vfx-rev KILN_COMMIT`. Use the source commit matching that SDK. This runs through the balancer and requires Bubblewrap. The worker reads the game archives through a read-only mount, uses its own Kiln data directory and stops if a game starts. It checks the packaged models, clips, sounds and unchanged inputs. The native VFX builder checks both mods together. See `vfx.json` for the effect and material budgets and `summary.json` for the texture estimate including fallback sprites. A client cook cannot show how the result looks in game.

## The steps
**1. Shape in clay.** Strokes hung on joints; a plain grey body is enough to go on with all other steps. Decide the seat now: the rider needs the horse's width between the knees (stirrups 0.56 m from the middle).

**2. Skeleton.** A list of joints, where each stands and where its bone ends, and `skeleton.write` (`art/kit/skeleton.py`) makes the `.glb`. No mesh needed. Every joint hangs on `root`, only a soft tail hangs in itself. Each foot gets a `sole`. The game's foot solver wants a leg's joints to point their -x axis down the bone; `skeleton.write` does that.

**3. Description.** Copy the nearest draft and change it, in this order:

| Section | What stands in it |
|---|---|
| `skeleton` | chains (loin, chest, neck, head, tail: which joint takes which share of a bend), rows of legs, each leg's joints and how thick it is (`thick`, half of it at each joint) |
| `seat` | the rider's place, the lowest point of the saddle, feet, hands. `sits`: a gait that is sat like another one: `{"gallop": "canter"}`. `bare`: the place in the clips of the saddle where the animal is ridden without one (the pegasus without an armour): lower by the height of the saddle, and at least a centimetre ahead or behind |
| `step`, `gaits` | what a foot does in the air; speeds, when each foot lands and leaves (shares of a stride), waves of the body |
| `turns`, `hills`, `paces` | turning, slopes, backing up, sideways, on the spot |
| `stand`, `stop`, `leap`, `water` | standing, pulling up, over something, swimming |
| `loose` | what follows by itself: tail, straps, cloth |
| `poses` | poses the game lays over a gait (`tail_down`) |
| `room` | how high and wide it is with its rider, what can be hit, the box for camera and drawing |
| `mounting` | times and ways of getting on and off |
| `missing` | which of its clips stands in for one it doesn't have: `{"trot": "walk"}` |

What each number means stands at the top of the script that reads it (`gait.py`, `step.py`, `turning.py`, `stepping.py`, `leaping.py`, `swimming.py`, `follow.py`, `standing.py`).

**4. Clips.**
```bash
python3 art/kit/make.py leopard            # all clips, footfalls, leopard.made.json, then the check
python3 art/kit/make.py leopard --names walk,trot
python3 art/kit/ground.py leopard          # do feet slide or sink, do legs touch
```
A gait is good when feet slide under 5 mm, don't sink more than 4 mm, and legs stay apart. A clip of its own, made by hand, goes into `art/<key>/clips.py`: `clips(rig)` gives `{name: maker}` and wins over the kit's.

**5. Look at it moving.** The description's `film` is a ride: speeds, turns, a leap, a stop.
```bash
python3 art/kit/film/scene.py leopard <clay.npz> <folder with the saddle> leopard.scene.npz     # 15 s
python3 art/kit/film/cpu.py leopard.scene.npz pictures                                          # 3 to 5 minutes on 16 cores, no graphics card, no Blender
```
`scene.py` says how far feet slide when one gait takes over from another, and where body, head or tail jump. **Look at every picture before you show it to anybody.** Numbers miss what nobody thought of measuring.

**6. Check.**
```bash
python3 art/kit/room.py leopard --mesh <clay.npz>        # the numbers for "room"
python3 art/kit/check.py leopard --feet                  # names all that is missing
```

**7. Rider.** Needs the game's player skeleton, so only on a machine with the game, never on a rented one.
```bash
KILN_CANDIDATE_ROOT=<Kiln checkout> KILN_GAME_DIR=<game folder, only read> python3 art/make_rider_pose.py --animal leopard --out <folder>
```
It makes the clips this animal needs, and stops when a foot leaves its stirrup by more than 2 mm.

**8. Model, paint, levels, cook.** The shape and the paint are each animal's own scripts (`art/<key>/`); what comes after them is the same for all:
1. `python3 art/tools/round_looks.py <new files>` rounds models and pictures, and puts a model's triangles and points in the order that costs the graphics card least (`lean_models.py`, the same triangles); the full quality goes to `art/full/`. Pictures of light (`*_glow.png`) ship as they are. `ModelFilesTests` finds what was forgotten.
2. `assets/cook.json` gets a skeleton, the clips and one model step for each coat (and for `bare`, the same animal without its saddle, which a wild one wears).
3. Cook, and put what comes out into `assets/cooked/` and `assets/assets.json`. `AssetAndProjectTests` compares the sources with the cook's report.

**9. What it does in the game.** `parts` in `<key>.code.json`, see below. Nothing in there is needed: an animal without a part simply can't do that. Its sounds may stand in a file of their own, `<key>.sounds.json`: `game.py` lays it over `<key>.code.json`. In a pack, `sounds` in `riders.json` names every cue the pack brings itself.

**10. Armor.** For a pack, put each descriptor under `packs/<folder>/art/armour/mounts/<key>-<armor>.json`. Include the model, its levels and its own named materials and pictures in the pack. Each coat gets a model for the same armor item from Riders. Run the join on the complete pack with `--pack` as shown above. For a built-in mount put the descriptor under `art/armour/mounts/` and run
```bash
python3 art/tools/join_mount_armours.py                  # writes blocks/mounts-armour.materials.json, the model steps and "armour": {"made": [...]}
```
An armor goes on every coat of its animal. Its materials need names of their own, and one skinned model takes 32 of them.

## What the mod reads: `parts`
The code refuses a file with a number that can't be, and says which one. Clips are named as in `made.seconds`.

| Part | What it gives the animal | Read by |
|---|---|---|
| `armour` | `made`: the armors there are for it; `needed`: every armor has to fit it (horse, pegasus) | `Keeping.cs` |
| `leaps` | the great leap: Jump held longer than `tap` gathers, `full` gives all of `height` and `ahead`. `running`: it gathers in the run; `lands.brakes`: it catches itself after a landing. A shorter press stays the jump every animal has | `Leaps.cs` |
| `swims` | faster afloat with Sprint, its breath there, `dive`: it goes under | `Swimmer.cs`, `Dive.cs` |
| `flies` | wings | `Air.cs`, `AirMarks.cs` |
| `moves` | what its rider does with the keys for moves (`slot` 1 to 3), see below | `KeyMoves.cs` |
| `herds` | it lives in the world and can be won, see below | `WildLife.cs` |

**A move** is a blow with `clip`, `hits_at`, `ahead`, `radius`, `strength`. It can have more:
- `over`: other clips for it as the animal walks or runs. They lie over the gait, and the legs go on.
- `after: "leap"`: no key; it falls when the great leap comes down, harder by `falls.per_metre`.
- `springs`: it leaps at an enemy ahead. What follows hangs on the blow: `fells`, `meets` or `misses`.
- `grabs`: it takes an enemy between its jaws and rolls. `way` is where the jaws are in the clip; make it out of the clip, never by hand.
- `held`: it lasts as long as the key is held (guard, shell, lying in wait). `covers` is what it keeps off, `looks` what it shows for each thing the legs do. Where `looks` has no line, the move waits.
- `holds`, `poisons`: what the blow leaves behind.

A new name for a move is a line in `KeyMoves.Lines` and in every file of `i18n/`.

**Herds:** `map` is the name its country has in the world's book, and no world forgets it: never change it. `likes` says how much it likes each biome, 0 to 1; `coats` which coat lives where; `often` how many times as often as another one a coat turns up, 1 for a coat without a number; `chance` which share of the squares it likes best has one, times the server's setting (0.6 as it comes); `spread`, for a rare one, that of so many squares each way the same share has one everywhere; `waters` that it lives at the water; `makes_do` what it is content with in the lands named there, in a square that has no meadow at all (`across`: 3 or 5 looks each way, 8 m apart). It is won
- with food and patience (`tamed`), then it bucks (`bucks`), runs with its rider (`runs`), stabs at them (`stabs`) or throws them about in the air (`soars`, which is also its day up there; it needs `flies`) until it gives up;
- or by **one** game of its own, and then it is alone (`size` 1 to 1): `hunts` (it stalks them), `steals` (it takes their boot and hides), `duels` (it fights), `baits` (it is fed at the water), `islands` (it sleeps in the water like an island).

## Rules that aren't written in the files
- **All gaits of one animal lie in one state of the graph** (`made.in_step`), mixed by the number `gait`. That is why its feet don't stumble from one gait to the next. A blend in there with fewer than two clips makes Kiln refuse the whole state.
- **The rider's states have short names**, five letters at most: the first 128 names go through Kiln's handshake. A new word in a clip's name gets its letter in `RiderStates.Short`; a test finds the ones that are too long.
- **A state of a wild one never has `sync` together with a fade.**
- **Ground that isn't loaded yet is no edge and no wall.** Kiln answers "not loaded" for the first question about a place, mostly for a few steps. Ask again (`Probe.Later`); only after a second without an answer it counts as an edge.
- **Hurt events come for every body that is part of them**, as target or as attacker. Whoever guards somebody looks at `e.Target`.

## When you change the kit itself
```bash
python3 art/kit/prove.py                                 # the horse's 123 clips, byte for byte
python3 art/kit/prove.py --before <commit>               # on another machine: old and new tools side by side
```
The horse and the pegasus are accepted as they are: a change that moves one of their bytes is wrong.

## Good to know
- **`"whole": true` in a gait:** feet land and leave exactly on a key. Without it a foot slides between two keys. The horse has it off and slides up to 42 mm in its fastest gaits; that is accepted. Switching it on would cure it, but it changes the horse's clips.
- **`starts`** is where in the stride a gait's clip begins. The game starts a clip only at its beginning and waits for the best moment of the gait before. A good `starts` makes feet slide less in the change (step 5 says how far). What is left (leopard 19 cm, horse 17 to 33 cm, for a fifth of a second) comes from the fade itself.
- **A tail remembers.** A clip that comes after another one (leap, landing, stop) must be made with the strides before it, or the tail begins at rest and jumps. The kit does that; a clip made by hand has to do it too (`leaping.follows`).
- **`fade`** stands in the description and in the graph. Change both.
- Bound into the clips: speeds, turn rates, lean, floating depth, times of stopping and mounting. Whoever changes one makes the clips anew; `made.json` carries a fingerprint, and the check says when the two don't belong together.
