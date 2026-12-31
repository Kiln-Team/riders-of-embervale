# The sounds of the Fire Salamander and the Gryphon

Written by `art/sound/heights.py`; change the tables `art/sound/salamander.py` and `art/sound/gryphon.py`, not this. How to read it, and the levels: [SOUNDS.md](SOUNDS.md).

Their voices were made for this mod with ElevenLabs' model for sound effects and are in `packs/heights/audio/mounts/salamander/` and `packs/heights/audio/mounts/gryphon/`, each file one stretch of one take. Everything else is
Enshrouded's own, played from the player's game: no file of the game is in this repository or the package.

## The Fire Salamander

| Cue | When | From | Takes | Volume | Pitch | Far (m) | At once | Played by |
|---|---|---|---|---|---|---|---|---|
| `salamander-call` | it answers its owner's call: the deep rolling croak, rising, in one breath | the head | 2 × `salamander.call` | 0.47 | 1 ± 0.03 | 8-90 | 2 | C# |
| `salamander-flees` | wild: the word to run, short | the head | 2 × `salamander.flees` | 0.36 | 1 ± 0.03 | 8-90 | 2 | C# |
| `salamander-greets` | calm: a word for somebody it knows | the head | 2 × `salamander.greets` | 0.19 | 1 ± 0.04 | 3-35 | 2 | C# |
| `salamander-trusts` | it trusts somebody, or enjoys their care: one long, deep, soft croak | the head | 1 × `salamander.trusts` | 0.25 | 1 ± 0.03 | 3-32 | 2 | C# |
| `salamander-chirp` | it looks about, or lies at rest: two low, wet throat notes, the second one shorter | the head | 2 × `salamander.chirp` | 0.12 | 1 ± 0.05 | 2-20 | 2 | clip event |
| `salamander-hiss` | keep off: water on hot stone | the head | 2 × `salamander.hiss` | 0.17 | 0.8 ± 0.04 | 4-45 | 2 | clip event, C# |
| `salamander-hurt` | it is hit: one short bark | the head | 2 × `salamander.hurt` | 0.28 | 0.95 ± 0.08 | 4-45 | 2 | clip event |
| `salamander-dies` | it falls: a groan that sinks | the head | 2 × `salamander.dies` | 0.22 | 0.95 ± 0.03 | 4-45 | 2 | clip event |
| `salamander-breath` | it stands, clings to a wall or rests: a breath | the head | 4 × `enemy_vukamama_breath` | 0.1 | 0.82 ± 0.05 | 1-12 | 2 | clip event |
| `salamander-blow` | it is out of breath: one hard breath | the head | 4 × `enemy_vukamama_breath` | 0.16 | 0.88 ± 0.05 | 2-22 | 2 | C# |
| `salamander-pad` | walk, turns, side steps, backing: a broad soft pad comes down | the foot | 6 × `enemy_mushroom_footstep_walk` | 0.093 | 0.82 ± 0.1 | 2-24 | 8 | clip event |
| `salamander-peel` | the same: the moist pad peels off again, a light smack | the foot | 10 × `player_footstep_wet_walk` | 0.069 | 0.78 ± 0.08 | 1-14 | 8 | clip event |
| `salamander-trot` | trot | the foot | 6 × `enemy_mushroom_footstep_walk` | 0.12 | 0.8 ± 0.1 | 2-30 | 8 | clip event |
| `salamander-run` | gallop, its hurried run, stop, landing at a run | the foot | 6 × `enemy_mushroom_footstep_walk` | 0.22 | 0.75 ± 0.1 | 3-45 | 8 | clip event |
| `salamander-leap` | it leaves the ground, or lets go of a wall | the middle of the body | 4 × `Enemy_vukah_elite_whoosh` | 0.15 | 0.78 ± 0.06 | 3-40 | 3 | clip event |
| `salamander-land` | it lands: its whole soft weight; or lies down in its den | the chest | 3 × `player_pet_yak_bodyfall` | 0.18 | 0.95 ± 0.05 | 3-45 | 3 | clip event, C# |
| `salamander-falls` | it falls in death | the chest | 4 × `enemy_lizard_melee_bodyfall` | 0.3 | 0.9 ± 0.05 | 3-48 | 3 | clip event |
| `salamander-grip` | climbing: a pad on rock, drier | the foot | 6 × `player_footstep_bedrock` | 0.058 | 0.82 ± 0.08 | 2-28 | 8 | clip event |
| `salamander-grit` | the same, fore feet only: small grit under it | the foot | 8 × `FS_pebbles_flipflops_walk` | 0.054 | 0.9 ± 0.1 | 1-16 | 6 | clip event |
| `salamander-slap` | it takes hold of the wall, or of the edge above | the foot | 6 × `player_footstep_bedrock` | 0.15 | 0.7 ± 0.06 | 3-40 | 4 | clip event |
| `salamander-slip` | it slips on the wall, and catches itself | the middle of the body | 5 × `terrain_rake_flatten_stone` | 0.12 | 0.85 ± 0.06 | 3-40 | 2 | clip event |
| `salamander-print` | a burning footprint: a short sizzle | the print | 6 × `fire_extinguish_torch_small` | 0.07 | 0.85 ± 0.08 | 2-26 | 4 | C# (`parts.heat.trail`) |
| `salamander-shield` | the heat shield rises: a glow that swells, a low held roar for the seconds it lasts | the middle of the body | 3 × `player_respawn_fire` | 0.41 | 0.85 ± 0.03 | 4-45 | 2 | clip event |
| `salamander-shield-out` | the shield goes out | the middle of the body | 6 × `fire_extinguish_torch_medium` | 0.13 | 0.72 ± 0.05 | 3-40 | 2 | clip event |
| `salamander-vent` | the hot vent of its den, every few seconds (the code plays it at a third of this) | the vent | 5 × `lava_ambience_sizzle_cave_oneshot` | 0.84 | 0.85 ± 0.06 | 5-60 | 2 | C# |
| `salamander-douse` | water on the hot stone, while it is tamed: a long, soft hiss of steam | the stone | 5 × `fire_extinguish_torch_large` | 0.39 | 0.8 ± 0.05 | 4-45 | 2 | C# (`parts.herds.cools.signs`) |
| `salamander-updraft` | hot air shoots up under it | the middle of the body | 4 × `ancient_construct_steam` | 0.17 | 0.75 ± 0.05 | 4-55 | 2 | clip event |
| `salamander-rises` | the same: the air goes on rising, a slow swell | the middle of the body | 4 × `enemy_fog_dragon_glide` | 0.14 | 0.9 ± 0.05 | 3-45 | 2 | clip event |
| `salamander-bite` | its mouth closes | the head | 5 × `hit_bite_on_flesh` | 0.098 | 0.7 ± 0.05 | 3-35 | 2 | clip event |
| `salamander-swing` | its tail goes round | the middle of the body | 4 × `Enemy_vukah_elite_whoosh` | 0.16 | 0.9 ± 0.05 | 3-40 | 2 | clip event |
| `salamander-hits` | bite or tail: the blow lands on somebody | the creature struck | 7 × `weapon_blunt_hit_on_armor_flesh` | 0.23 | 0.8 ± 0.05 | 4-50 | 3 | C# |
| `salamander-paddle` | swimming: each stroke of its tail | the middle of the body | 10 × `player_water_swim_idle` | 0.11 | 0.85 ± 0.1 | 2-22 | 6 | clip event |
| `salamander-tread` | afloat on the spot | the middle of the body | 10 × `player_water_swim_idle` | 0.057 | 0.75 ± 0.1 | 1-14 | 4 | clip event |
| `salamander-swims` | swimming fast: each stroke | the middle of the body | 3 × `player_water_swim_dash` | 0.053 | 0.85 ± 0.06 | 4-45 | 6 | clip event |
| `salamander-under` | under water: each stroke | the middle of the body | 6 × `croc_underwater_sprint` | 0.18 | 0.92 ± 0.06 | 4-40 | 4 | clip event |
| `salamander-dives` | it goes under | the animal | 3 × `enemy_crocodile_big dive_attack_plash` | 0.32 | 0.95 ± 0.04 | 5-60 | 2 | C# |
| `salamander-surfaces` | it comes up | the animal | 4 × `player_water_jump_out` | 0.28 | 0.82 ± 0.05 | 5-50 | 2 | C# |

## The Gryphon

| Cue | When | From | Takes | Volume | Pitch | Far (m) | At once | Played by |
|---|---|---|---|---|---|---|---|---|
| `gryphon-cry` | it answers its owner's call: one falling eagle's cry with the chest's rasp in it from the first note | the head | 2 × `gryphon.cry` | 0.46 | 1 ± 0.03 | 10-100 | 2 | C# |
| `gryphon-flees` | wild: the word to fly | the head | 1 × `gryphon.flees` | 0.2 | 0.82 ± 0.03 | 10-100 | 2 | C# |
| `gryphon-scolds` | its talons missed the ledge and shut on nothing: one short, annoyed cry | the head | 1 × `gryphon.scolds` | 0.14 | 0.92 ± 0.04 | 6-70 | 1 | clip event |
| `gryphon-greets` | calm: a short, low purr for somebody it knows | the head | 2 × `gryphon.greets` | 0.32 | 1 ± 0.04 | 3-30 | 2 | C# |
| `gryphon-trusts` | it trusts somebody, or enjoys their care: the long purr | the head | 1 × `gryphon.trusts` | 0.34 | 1 ± 0.03 | 3-30 | 2 | C# |
| `gryphon-warns` | wild: keep off, a quiet growl deep in the chest | the head | 2 × `gryphon.warns` | 0.19 | 0.95 ± 0.04 | 4-45 | 2 | C# |
| `gryphon-growl` | angry: something is near; the same growl, quieter | the head | 2 × `gryphon.warns` | 0.12 | 0.9 ± 0.04 | 3-35 | 1 | clip event |
| `gryphon-click` | its beak, short and dry | the head | 3 × `wildlife_crab_claw_attack` | 0.14 | 0.75 ± 0.08 | 2-22 | 2 | clip event |
| `gryphon-click-soft` | the second clap of its beak, right after the first | the head | 3 × `wildlife_crab_claw_attack` | 0.069 | 0.75 ± 0.08 | 2-22 | 2 | clip event |
| `gryphon-hurt` | it is hit | the head | 2 × `gryphon.hurt` | 0.27 | 0.92 ± 0.05 | 4-45 | 2 | clip event |
| `gryphon-dies` | it falls: the growl of its chest sinks and gives out | the head | 1 × `gryphon.dies` | 0.22 | 1 ± 0.03 | 4-45 | 2 | clip event |
| `gryphon-breath` | it stands or rests: a breath | the head | 4 × `enemy_vukamama_breath` | 0.11 | 0.92 ± 0.05 | 1-12 | 2 | clip event |
| `gryphon-blow` | it is out of breath: one hard breath | the head | 4 × `enemy_vukamama_breath` | 0.16 | 0.95 ± 0.05 | 2-22 | 2 | C# |
| `gryphon-hiss` | at the nest, its wings over somebody: it hisses at what comes near | the head | 4 × `enemy_vukamama_breath` | 0.18 | 1.2 ± 0.06 | 2-25 | 2 | clip event |
| `gryphon-talon` | walk, turns, side steps, trot: talons click on the ground | the fore foot | 8 × `enemy_rat_footstep` | 0.05 | 0.72 ± 0.08 | 2-24 | 6 | clip event |
| `gryphon-scrape` | at a walk only: and scrape a little | the fore foot | 8 × `wildlife_crab_footstep` | 0.12 | 0.7 ± 0.08 | 1-14 | 4 | clip event |
| `gryphon-paw` | the same: a lion's soft paw | the hind foot | 7 × `enemy_steppescat_footsteps` | 0.068 | 0.88 ± 0.08 | 2-24 | 6 | clip event |
| `gryphon-talon-run` | canter, gallop, stop, landing at a run | the fore foot | 8 × `enemy_rat_footstep` | 0.087 | 0.68 ± 0.08 | 3-40 | 6 | clip event |
| `gryphon-paw-run` | the same | the hind foot | 7 × `enemy_steppescat_footsteps` | 0.17 | 0.82 ± 0.08 | 3-48 | 6 | clip event |
| `gryphon-leap` | it leaves the ground, or springs off a cliff | the middle of the body | 4 × `Enemy_vukah_elite_whoosh` | 0.17 | 0.78 ± 0.06 | 3-42 | 3 | clip event |
| `gryphon-land` | it lands | the chest | 3 × `player_pet_yak_bodyfall` | 0.23 | 0.85 ± 0.05 | 3-50 | 3 | clip event, C# |
| `gryphon-settles` | it lies down again in its nest, softly | the chest | 3 × `player_pet_yak_bodyfall` | 0.052 | 0.9 ± 0.05 | 1-14 | 2 | clip event |
| `gryphon-falls` | it falls in death, or out of the air | the chest | 4 × `enemy_sabertooth_bodyfall` | 0.25 | 0.9 ± 0.05 | 3-52 | 3 | clip event |
| `gryphon-wing-beat` | flying: a beat of the steady flap, and of a landing | the middle of the body | 8 × `enemy_fog_dragon_flap` | 0.22 | 0.88 ± 0.05 | 4-65 | 8 | clip event |
| `gryphon-wing-beat-feathers` | the same beat: the feathers | the middle of the body | 7 × `enemy_vulture_wing` | 0.13 | 0.68 ± 0.04 | 4-65 | 8 | clip event |
| `gryphon-wing-strong` | flying: the strong beat upward, off the ground, the water or a cliff | the middle of the body | 8 × `enemy_fog_dragon_flap` | 0.53 | 0.82 ± 0.05 | 4-65 | 4 | clip event |
| `gryphon-wing-strong-feathers` | the same beat: the feathers | the middle of the body | 7 × `enemy_vulture_wing` | 0.22 | 0.68 ± 0.04 | 4-65 | 4 | clip event |
| `gryphon-wing-hard` | flying: a beat of the hard flap; once more (C#) with the first stroke of a boost | the middle of the body | 8 × `enemy_fog_dragon_flap` | 0.46 | 0.82 ± 0.05 | 4-65 | 8 | clip event, C# |
| `gryphon-wing-hard-feathers` | the same beat: the feathers | the middle of the body | 7 × `enemy_vulture_wing` | 0.17 | 0.68 ± 0.04 | 4-65 | 8 | clip event, C# |
| `gryphon-wing-hover` | flying: a beat on the spot | the middle of the body | 8 × `enemy_fog_dragon_flap` | 0.22 | 0.88 ± 0.05 | 4-65 | 8 | clip event |
| `gryphon-wing-hover-feathers` | the same beat: the feathers | the middle of the body | 7 × `enemy_vulture_wing` | 0.11 | 0.68 ± 0.04 | 4-65 | 8 | clip event |
| `gryphon-wing-glide` | soaring: the air along the wide still wings, a slow swell | the middle of the body | 4 × `enemy_fog_dragon_glide` | 0.34 | 0.75 ± 0.05 | 4-65 | 4 | clip event |
| `gryphon-wing-fold` | the wings are folded or flung open | the middle of the body | 7 × `tool_glider_unfold` | 0.21 | 0.8 ± 0.05 | 3-45 | 3 | clip event |
| `gryphon-air-rush` | flying: the deep wind, from 5 m/s on, in full at 45 | the listener | 1 × `tool_glider_glide_loop` | 0.63 | 0.85 ± 0 | everywhere | 2 | C# |
| `gryphon-air-roar` | flying: the bright wind on top of it, from 17 m/s on | the listener | 1 × `amb_loop_wind_strong_forest_night` | 0.45 | 1.05 ± 0 | everywhere | 2 | C# |
| `gryphon-stoops` | it folds into the dive: the air rushes up | the middle of the body | 4 × `enemy_fog_dragon_mighty_wings_flyby` | 0.21 | 0.9 ± 0.04 | 6-80 | 2 | clip event |
| `gryphon-hits` | talons or beak strike somebody | the creature struck | 4 × `enemy_bat_scratch` | 0.21 | 0.65 ± 0.05 | 4-55 | 3 | C# |
| `gryphon-swing` | the talons go through the air, on the ground or in the strike | the fore foot | 4 × `Enemy_vukah_elite_whoosh` | 0.19 | 1 ± 0.06 | 3-36 | 2 | clip event |
| `gryphon-ledge` | its talons catch the edge of a cliff | the fore foot | 4 × `terrain_block_stone_single_teardown` | 0.14 | 0.8 ± 0.05 | 4-50 | 2 | clip event |
| `gryphon-grit` | the same, just after: grit falls | the middle of the body | 3 × `terrain_stone_shovel_pileup` | 0.13 | 0.95 ± 0.06 | 3-36 | 2 | clip event |
| `gryphon-shelters` | at the nest: it holds its wings over somebody | the middle of the body | 7 × `tool_glider_unfold` | 0.23 | 0.62 ± 0.04 | 3-35 | 2 | clip event |
| `gryphon-tears` | it eats raw meat: its beak tears at it | the head | 5 × `hit_bite_on_flesh` | 0.069 | 0.7 ± 0.06 | 2-22 | 2 | clip event |
| `gryphon-swallows` | the same: it swallows | the head | 2 × `player_pet_eat` | 0.3 | 0.9 ± 0.05 | 1-12 | 1 | clip event |
| `gryphon-paddle` | swimming: each stroke | the middle of the body | 10 × `player_water_swim_idle` | 0.11 | 0.85 ± 0.1 | 2-22 | 6 | clip event |
| `gryphon-tread` | afloat on the spot | the middle of the body | 10 × `player_water_swim_idle` | 0.057 | 0.75 ± 0.1 | 1-14 | 4 | clip event |
