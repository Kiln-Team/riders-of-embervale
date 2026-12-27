# Effects

Dust, breath and embers of the War Horse: what there is, who starts it, and how to change it.

| Effect | Started by | What it is |
|---|---|---|
| `hoof-walk`, `hoof-trot`, `hoof-canter`, `hoof-gallop` | events on the gait clips | a puff per hoof, with thrown clods from the trot up |
| `hoof-skid`, `land-dust` | clips `stop`, `land`, `land_run`, `death` | a sliding hoof smokes, a landing hoof throws dust |
| `rear-slam`, `kick-dirt`, `kick-swing`, `fall-dust` | clips `rear`, `kick`, `death` | a ring of dust and stones per foreleg that runs out past the horse, dirt torn loose, dust along the kick, the body's thump |
| `breath`, `breath-hard` | clips | mist from the nostril |
| `arrive-gather` / `arrive-burst`, `arrive-trail` | `Arriving` / `Arrived` | embers run together where an announced horse will stand, flare up in its shape, and it breaks out of them (0.45 s later); a horse nobody announced springs out of the flames at once. Dust and glowing smoke stay behind, embers trail it. One light |
| `leave-scatter` | `Leaving` | a last flicker, and the horse falls apart into embers |
| `trample-hit`, `blow-hit`, `steel-sparks` | `BlowLanded` | dirt, dust, and sparks from a creature the game calls armoured |
| `downed-embers`, `revive-rise` | `Downed`, `Revived` | small flames, embers and glowing smoke over the fallen horse; when it gets up, flames run round it and embers climb with it. One light |
| `tip-streak` | each player's own game, by what it draws | the fine white line behind the tip of each wing of a flying pegasus: from 19 m/s on, at its strongest at 32, and the screw of a barrel roll |
| `wing-press` | each player's own game | a strong beat: air thrown down under both wings, a ring that runs out below the body, a few feathers that glow out as they sail down |
| `wing-breath` | each player's own game, up to 35 m away | a little air under every beat of the hover |
| `air-rush` | each player's own game, for the pegasus they ride | thin lines and shreds of mist that rush past at the edges of the picture, from 22 m/s on, more than half of them at 31, all at 45. The middle stays clear |
| `boost-gust` | the same | the first stroke of a boost: for half a second lines shoot past the rider. With it come `wing-press` and `dive-flash` at the wings, and the edges of the picture darken a little for as long as the boost lasts (Kiln's screen effects, `LiveEdge`) |
| `dive-vapour`, `dive-flash` | each player's own game | vapour over the roots of the wings in the fast dive and a thin veil of it at the edges of the picture, and what tears off the wings as they open out of it |
| `air-wash`, `air-spray` | the server, below 6 m | dust and crumbs that a low flight drives aside, in the colour of the ground; spray over water |
| the game's own water (`src/WaterPresses.cs`, no look of ours) | each player's own game, a dragon's within 55 m of the camera, a swimmer's within 45 m; the server says where there is water, at least 0.6 m deep (`WaterUnder`) | a dragon: a furrow and a wake when it flies low, a hollow and rings under its strokes, one great ring as it pulls up; an animal that swims: a furrow and its strokes. One number for each: `water.strong` in `mounts/own/dragon.json`, `SwimRipples.Strong`. The game takes 128 presses in all: there is room for two dragons and the swimmers, a third dragon leaves no wake |
| the game's own grass (`src/Dragon/Show/DragonGrass.cs`, no look of ours) | each player's own game, for a player no more than 2 m over the ground, out of what the server says of the dragon anyway | the grass goes flat outwards from a dragon who lands, takes off or hovers, from each push of the storm, the blow of a wing, a gust and the meteor, and springs back by itself. One number for all of it (`DragonGrass.Strong`), one line for each cause (`DragonGrass.Of`); at most 40 of the game's 256 |
| `air-crash`, `air-turf`, `feathers-loose` | the server; the feathers each player's own game | into the ground: a heavy ring of dust and earth, stones, torn turf where there is grass, and feathers that sail down |
| `air-splash`, `air-drips` | the server | into deep water and out of it: a crown of water, a ring, heavy drops; then water runs off it for a second or two |
| `air-blast` | the server | the ring of dust under a take-off, a landing, a touchdown at a run, and under each beat of a hover right above the ground |
| `armor-mist`, `armor-glow-near` | each player's own game, by the armour it draws | tier 5: cold mist out of the wound in the shoulder, and a violet light in it that breathes |
| `armor-feathers` | the same | tier 6: feathers come loose, none on a standing horse, four a second at a gallop, eight at once as it lands or kicks |
| `armor-embers` (`-croup` on a pegasus), `armor-glow-wide` | the same | tier 7: embers off the tips of the wings, more of them the faster it goes, and a warm light at the breast that breathes, faster at a gallop |
| `l1-heart`, `l1-flank`, `l1-motes`, `l1-wake`, `l1-print`, `l1-flare`, `l1-pinion`, `l1-dawn` | the same; `l1-dawn` the server | Oathlight: a sun in the breast that breathes, a smaller one on each haunch, a few motes; bands of light behind the haunches from a canter on, prints of light; on a pegasus the wings' front edge flares up at a hard beat; a sun on the ground as it arrives or lands |
| `l2-letters`, `l2-heart`, `l2-croup`, `l2-wake`, `l2-print`, `l2-script`, `l2-beat`, `l2-kick`, `l2-gather`, `l2-scatter`, `l2-seal`, `l2-fall` | the same; from `l2-gather` on the server | Spellbound: letters that rise from the book, sparks in the crystals, a trail of both; it gathers out of light and falls apart into it, and a seal lies on the ground as somebody sits up, as it lands and as it pulls up |
| `l3-lantern`, `l3-hem`, `l3-tail`, `l3-gilt` | the same | Hushblade: a dim lantern, smoke off the hem, more of it and a little gold dust from a canter on |
| `l4-creep`, `l4-mane`, `l4-breath`, `l4-wake`, `l4-torn`, `l4-print`, `l4-trail`, `l4-beat`, `l4-flare`, `l4-rise`, `l4-overtake`, `l4-sink` | the same; from `l4-rise` on, and `l4-flare` as it is helped up, the server | Shroudgrown: fog that lies and creeps, a lantern that breathes, small lights where a hoof stood; it wells up out of the ground, sinks into it, and rolls on under a horse that pulls up |

- **On the clips:** the events are in `assets/cook.json`, step `clips` (made by `art/anim/write_recipe.py`). They can't stand in `blocks/animations.json`: Kiln 0.2.0-dev.33.25 refuses a clip with `events` there.
- **From code:** `src/Effects/HorseEffectDirector.cs` decides, `HorseEffects.cs` plays. All of it runs on the server; Kiln passes each effect on to the players within 120 m. Every effect gets an end when it starts, and all of them are stopped when the horse goes, the world ends or the mod unloads.
- **From the screen:** `tip-streak` is the one effect the server knows nothing of. `src/AirRush.cs` reads the drawn wing tips at every picture, `src/AirTrails.cs` plays the effect and tells its
  shader (`shaders/trail.hlsl`) where the camera is, through the effect's own numbers size, speed, brightness and colour: they don't mean there what their names say. The server's amount of effects counts.
- What each player's own game draws of a flight follows that player's `FlightFeel` as well (`AirBurst.Felt`), never beyond the server's amount: Full is all of it; Calm keeps the beat, the lines at the tips, the breath of the hover and loose feathers, thins what rushes past to four tenths and leaves out vapour, flash, the lines of a boost and the dark edges; Off shows none. Dust and splashes come from the server and are the same for everyone.
- **More from the screen:** `src/AirBursts.cs` begins the bursts of a flight by the look that this screen draws and hands on the flight's speed in the number `speed` (metres per second / 4): what is
  pressed away keeps a share of it (`shaders/air.hlsl`), or it would be behind the camera before anybody saw it. `air-rush`, `boost-gust` and `dive-vapour` are told where the camera is, like the lines at the tips
  (`shaders/rush.hlsl`): nothing of them is drawn right before the eye, between the eye and the animal, or in the middle of the picture, where the rider looks and aims.
- **From the ground:** `src/AirDust.cs` runs on the server, the only one that knows how high a flight is and over what. The effects are white; code gives them the colour of earth, grass, sand, snow or stone.
- **From an armour:** the rows in `art/armour/<armour>.effects.json` say what plays, on which joint and where (metres to the left, up and ahead on the
  standing horse), when (`worn`, `breath`, `gait`, `speed`, `flying`) and in which colour. `art/tools/armor_effects.py` turns them into `src/Effects/ArmorRows.Made.cs`,
  in the axes of the joint. The effects themselves are in `blocks/armor.vfx.json`, written by
  hand. They begin when this screen draws the horse in the armour and end when it doesn't any more, or when the horse falls; the body that lies there afterwards is drawn
  in the armour and shows none of it. What lies on the ground stops in the air and in water. A light can't change its
  radius while it is on, but its `brightness` can: that is how one breathes. Reduced effects: half the number and half the light.
- **Once, at a moment:** the legendary armours (`blocks/legend-l*.vfx.json`) have rows for one hoof, one beat of the wings, a kick or a rearing: each player's own game shows them, out of the sounds of the
  horse's clips (`src/Effects/HorseSteps.cs`). Coming, going, sitting up, landing, pulling up, falling and rising are the server's to tell: `src/Effects/ArmorMoments.cs`. What lies on the ground lies as steep as that.
- **A particle stays where it was born**, and the horse goes on. For fog, embers and prints that is right. A glow on a piece of the armour has to be held on it: `shaders/held.hlsl`
  (`ArmorLegendRowsTests` holds the two apart). A light goes with the horse by itself.
- **An effect that is stopped lets its particles live to their end**, also when its horse is gone. Smoke and embers fade by that. A held glow would hang in the air as long as its block lets it
  live, which was an hour for the heart of `l1`. So `ArmorShow` counts for it, ten times a second (`number0`; `Held` in the rows, which `armor_effects.py` sets by the shader), and
  without the count the shader lets it go out in half a second. Whoever plays such an effect without counting gets it as its block says.
- **Which horses are there** says `src/HorsesInSight.cs`, for every kind: the pegasus has no foot solver, by which the others are known.
- **In `blocks/armor.vfx.json`:** two lights and not one, because a light's radius can't be turned while it is on; the row gives them their colour. Embers and
  feathers use `shaders/drift.hlsl`, whose first constant is how far out to both sides they start (0: in one place): outside of the horse, or nobody sees them
  while it stands (`ArmorRowsTests` measures it against the model). The embers have a block for the pegasus,
  because constants can't be changed from code. Of twenty feathers eight are green, seven turquoise, four coral and one is a plain goose's; gravity by drag lets them
  sink at 0.3 m/s. `maxCount` has room for a burst. A `size` is the width of the whole picture, and what
  is drawn in it is smaller: embers of 0.015 were invisible by day, 0.044 are not.
- **Strides and moments** for them come out of the sounds of the horse's own clips (`src/Effects/HorseSteps.cs`): Kiln 0.2.0-dev.33.28 or newer says which
  horse a sound belongs to. Without it the feathers have no burst, and the bell and the scales ([SOUNDS.md](SOUNDS.md)) are silent.
- **Hooves tilt, so nothing trusts the joint:** `shaders/ground.hlsl` throws in world axes and uses only the hoof's heading. `embers.hlsl` knows the armoured horse's outline: after a change to the model's size, change `HORSE` in `make_blocks.py`.

- **Light:** dust is lit by the world. Everything that glows has `"emissive": 1`, so it is as bright in the picture at noon as at midnight, at an intensity of 1 to 4. Without it embers drown in daylight and dazzle at night.
- **One dust for every hoof:** an event on a clip can't ask what the hoof stands on, so the dust is a warm grey that passes on grass, sand, stone, snow and planks, and looks like spray in a ford.
- **Room:** each particle block says its `maxCount`. Kiln would keep room for sixteen times as many in every running effect.

## Changing them

```sh
python3 art/vfx/make_textures.py [name]      # vfx/*.png, pure arithmetic
python3 art/vfx/make_blocks.py               # blocks/vfx.json
python3 art/vfx/cut_feathers.py models/textures/armour/t6_feathers.png    # vfx/feather-*.png, out of the armour's own picture
python3 art/tools/armor_effects.py           # src/Effects/ArmorRows.Made.cs after a change to an armour's rows or a model's joints
kiln-vfxcook shader build --mod .            # shaders/build/*.spv after a change to a .hlsl
```

`art/vfx/preview/` draws the real cooked effects under the animated horse, outside the game (it needs Kiln's sources and a Vulkan GPU). It is our own light and meadow: good for shape, size and timing, not for how bright the game shows them.

`tests/WarHorse.Tests/Vfx*Tests.cs` hold the names, the budgets and the endings together. One horse at the gallop has at most 168 particles in 12 running effects, if each lives its longest: none of its effects lasts longer than 1.6 s, because every hoof starts a new one.
