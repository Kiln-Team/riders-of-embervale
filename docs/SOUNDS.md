# The sounds of the horse, the other animals and the dragon

Written by `art/sound/cues.py`; change the table there, and `art/sound/animals.py` for the other animals and the dragon's feet, not here.

Seven kinds of takes. **The game's own** recordings give the hooves, the leather and plates, the blows, the falls, the horn, what the fire of a tamed dragon breaks, the feet of every other
animal and of the dragon, and the voices of all animals but the horse and the turtle: a cue names
them by their GUID, and the player's game plays them. No file of the game is in this repository or the package. **The horse's voice** is a
real horse, in `audio/` (mono, 48 kHz, 16 bit), at its natural length: Kiln 0.2.0-dev.33.27 or newer plays mod sounds longer than a second.
**The cracked bell** of the tier 2 armour is arithmetic, in `audio/` too (`art/sound/bell.py`). **The dragon's**, and those of the harpoon throwers, are finished files in `audio/dragon/`,
**the turtle's voice**, the wild leopard's hiss and friendly snort, the fox's chuckle and the scorpion's warnings (the rattle before its tail, the two hisses) in `audio/mounts/`. **The blow of the dragon's dive** is Orbital Strike's, out of our mod More Spells, in `audio/dive/`.
**The music** of the dragon fight, of the ride that tames a dragon and of the pegasus's taming is in `audio/music/` (stereo). A piece in layers has a file for each: drums and bass, guitars, orchestra. When which of them
plays, and how loud, stands in `src/Music/score.json`; the player's own volume for music counts for all of it.

**Volume** and **Pitch** (playback speed) are the cue's own values. **Far** is where it starts to fade and where it is gone, in metres.
**At once** is the cue's `maxCount`, for all horses together. Only the winds, the tones of the legendary armours, the dragon's storm and her fire loop; all but the fire have no place in the world.

| Cue | When | From | Takes | Volume | Pitch | Far (m) | At once | Played by |
|---|---|---|---|---|---|---|---|---|
| `hoof-walk` | walk, backing, side steps and turns: hind hooves | the hoof | 7 × `player_pet_yak_footstep` | 0.055 | 1.06 ± 0.08 | 2-25 | 8 | clip event |
| `hoof-walk-heavy` | the same gaits: fore hooves | the hoof | 7 × `player_pet_yak_footstep` | 0.08 | 0.94 ± 0.08 | 2-27 | 8 | clip event |
| `hoof-grass` | the same gaits: the grass under each hoof | the hoof | 5 × `animal_deer_footstep` | 0.085 | 0.86 ± 0.09 | 1-18 | 8 | clip event |
| `hoof-trot` | trot: hind hooves | the hoof | 5 × `animal_deer_galopp` | 0.115 | 0.95 ± 0.08 | 2-32 | 8 | clip event |
| `hoof-trot-heavy` | trot: fore hooves | the hoof | 7 × `player_pet_yak_footstep` | 0.115 | 0.92 ± 0.08 | 2-34 | 8 | clip event |
| `hoof-canter` | canter: hind hooves | the hoof | 5 × `animal_deer_galopp` | 0.14 | 0.9 ± 0.08 | 3-40 | 8 | clip event |
| `hoof-canter-heavy` | canter: fore hooves | the hoof | 7 × `player_pet_yak_footstep` | 0.14 | 0.88 ± 0.08 | 3-42 | 8 | clip event |
| `hoof-gallop` | gallop: hind hooves; the jump's push-off | the hoof | 5 × `animal_deer_galopp` | 0.15 | 0.9 ± 0.08 | 3-50 | 8 | clip event |
| `hoof-gallop-heavy` | gallop: fore hooves | the hoof | 7 × `player_pet_yak_footstep` | 0.16 | 0.86 ± 0.08 | 3-55 | 8 | clip event |
| `tack-walk` | walk: leather, once a stride | the saddle (`seat`) | 6 × `npc_huntress_leather_foley` | 0.3 | 0.95 ± 0.08 | 1-14 | 4 | clip event |
| `tack-trot` | trot: the plates, once a stride | the saddle (`seat`) | 7 × `player_foley_armour_plate` | 0.09 | 0.92 ± 0.08 | 1-16 | 4 | clip event |
| `tack-canter` | canter: the plates, once a stride; pulling up | the saddle (`seat`) | 7 × `player_foley_armour_plate` | 0.11 | 0.9 ± 0.08 | 1-20 | 4 | clip event |
| `tack-gallop` | gallop: the plates, once a stride; landing, the fall in death | the saddle (`seat`) | 7 × `player_foley_armour_plate` | 0.135 | 0.86 ± 0.08 | 1-22 | 4 | clip event |
| `tack-shift` | a shift of weight; a foot in the stirrup; leaving the seat | the saddle (`seat`); the horse | 6 × `npc_huntress_leather_foley` | 0.55 | 0.9 ± 0.08 | 1-12 | 3 | clip event, C# |
| `leather-trot` | trot, in plain tack: leather in place of the plates | the saddle (`seat`) | 6 × `npc_huntress_leather_foley` | 0.3 | 0.94 ± 0.08 | 1-16 | 4 | C# |
| `leather-canter` | canter, in plain tack: the same | the saddle (`seat`) | 6 × `npc_huntress_leather_foley` | 0.35 | 0.92 ± 0.08 | 1-20 | 4 | C# |
| `leather-gallop` | gallop, in plain tack: the same | the saddle (`seat`) | 6 × `npc_huntress_leather_foley` | 0.42 | 0.9 ± 0.08 | 1-22 | 4 | C# |
| `stirrup` | the iron, as a foot goes into it | the horse | 7 × `player_foley_armour_plate` | 0.07 | 1.15 ± 0.08 | 1-12 | 3 | C# |
| `mount` | the rider sits down in the saddle | the horse | 3 × `sfx_ui_item_fog_leather_armor_boots_equip`, `sfx_ui_item_fog_leather_armor_boots_unequip`, `sfx_ui_item_fog_leather_armor_glove_unequip` | 0.3 | 0.96 ± 0.05 | 1-18 | 3 | C# |
| `boots` | each step of the walk up to the stirrup | the rider | 8 × `FS_grass_boots_walk` | 0.15 | 1 ± 0.08 | 1-15 | 4 | C# |
| `dismount` | both boots land on the ground | the rider | 3 × `player_land_grassland_soft` | 0.34 | 1 ± 0.05 | 1-18 | 3 | C# |
| `land` | touching down after a jump or fall | the chest | 8 × `enemy_ogre_fs_walk` | 0.26 | 0.9 ± 0.07 | 3-45 | 3 | clip event |
| `rear-stomp` | the fore hooves come down after rearing | the fore hoof | 5 × `player_heavy_attack_2h_ground_impact` | 0.3 | 0.92 ± 0.06 | 3-45 | 3 | clip event |
| `bodyfall` | the armoured body hits the ground | the chest | 3 × `enemy_heavy_bodyfall` | 0.29 | 0.94 ± 0.05 | 3-40 | 3 | clip event |
| `hoof-hit` | a kick or a rearing blow lands | the creature struck | 6 × `hit_kick_on_armor_flesh`, `hit_kick_on_armor_heavy` | 0.45 | 0.94 ± 0.08 | 3-50 | 4 | C# |
| `trample-hit` | the horse tramples something | the creature struck | 7 × `weapon_blunt_hit_on_armor_flesh` | 0.36 | 0.96 ± 0.08 | 3-50 | 4 | C# |
| `breath` | standing and grazing: a quiet breath | the muzzle (`nose_L`) | 5 × voice: blow | 0.075 | 0.82 ± 0.06 | 1-12 | 3 | clip event |
| `breath-heavy` | it pulls up after four seconds or more of gallop | the horse | 5 × voice: blow | 0.2 | 0.9 ± 0.05 | 2-22 | 3 | C# |
| `snort` | looking around, on the alert; after a long gallop (C#, from the horse) | the muzzle (`nose_L`) | 5 × voice: blow | 0.24 | 0.97 ± 0.05 | 2-28 | 3 | clip event, C# |
| `whinny` | called, and coming: the answer to the call, once a horn that still sounds is over | the horse | 6 × voice: whinny | 0.6 | 0.92 ± 0.03 | 6-90 | 2 | C# |
| `nicker` | it has come and stands by its owner, somebody has sat up or got off, or it was helped up; never while it whinnies or blows | the horse | 5 × voice: nicker | 0.26 | 0.94 ± 0.04 | 2-28 | 3 | C# |
| `squeal` | rearing | the head (`skull`) | 4 × voice: squeal | 0.36 | 0.86 ± 0.05 | 5-60 | 2 | clip event |
| `pain` | it is hit | the head (`skull`) | 3 × voice: pain | 0.32 | 0.86 ± 0.05 | 4-45 | 2 | clip event |
| `kick-grunt` | winding up a kick: a short hard breath | the head (`skull`) | 2 × voice: huff | 0.18 | 0.92 ± 0.06 | 2-25 | 2 | clip event |
| `buck-land` | bucking: it comes down on its fore hooves | the chest | 2 × `player_pet_yak_bodyfall` | 0.3 | 0.98 ± 0.04 | 3-45 | 3 | clip event |
| `buck-grunt` | bucking: it throws up its hindquarters | the head (`skull`) | 1 × voice: huff.2 | 0.34 | 0.8 ± 0.04 | 3-40 | 2 | clip event |
| `buck-squeal` | bucking: it goes up on its hind legs | the head (`skull`) | 1 × voice: shriek | 0.36 | 0.72 ± 0.03 | 5-60 | 2 | clip event |
| `rider-thud` | a wild horse has thrown them, and they land in the grass | the rider | 2 × `enemy_scavenger_die_bodyfall` | 0.34 | 1 ± 0.04 | 3-40 | 3 | C# |
| `jump-effort` | the push-off of a jump: the same | the head (`skull`) | 2 × voice: huff | 0.16 | 0.96 ± 0.06 | 2-25 | 2 | clip event |
| `death-groan` | it falls: a long breath out | the head (`skull`) | 5 × voice: blow | 0.28 | 0.66 ± 0.03 | 3-35 | 2 | clip event |
| `bell-cracked` | tier 2: about once a second at a gallop, softer at a trot and canter; hard as it lands, kicks or comes down | the horse | 4 × bell: bell | 0.2 | 1 ± 0.04 | 3-45 | 4 | C# |
| `armor-scales` | tier 4: the scales slide, once a stride at a canter and gallop, softly at a trot | the horse | 6 × `enemy_skeleton_armor_foley` | 0.07 | 1.2 ± 0.08 | 1-20 | 4 | C# |
| `armor-scales-long` | tier 4: all of them at once, as it rears | the horse | 6 × `enemy_fogger_berseker_foley_chains` | 0.11 | 0.95 ± 0.06 | 2-28 | 2 | C# |
| `armor-swords` | tier 4: a sword in its back shivers, now and then at a gallop, always as it lands or kicks | the horse | 5 × `block_blade_blade_a`, `block_blade_blade_b`, `block_blade_blade_c`, `block_blade_blade_d`, `block_blade_blade_e` | 0.05 | 0.7 ± 0.05 | 1-18 | 2 | C# |
| `air-rush` | flying: the deep wind, from 5 m/s on, in full at 45 | the listener | 1 × `tool_glider_glide_loop` | 0.6 | 1 ± 0 | everywhere | 2 | C# |
| `air-roar` | flying: the bright wind on top of it, from 17 m/s on; a gust with every hard beat and in a roll | the listener | 1 × `amb_loop_wind_strong_forest_night` | 0.45 | 1.2 ± 0 | everywhere | 2 | C# |
| `war-horn-a` | the war horn: one long blast | the player blowing it | 1 × `scavenger_mage_horn_blow` | 0.62 | 0.92 ± 0 | 15-250 | 4 | C# |
| `wing-beat` | flying: a beat of the steady flap, and of a landing | the middle of the body | 8 × `enemy_fog_dragon_flap` | 0.291 | 0.95 ± 0.05 | 3-55 | 8 | clip event |
| `wing-beat-feathers` | the same beat: the feathers | the middle of the body | 7 × `enemy_vulture_wing` | 0.129 | 0.8 ± 0.04 | 3-55 | 8 | clip event |
| `wing-strong` | flying: the strong beat upward, off the ground or out of the water | the middle of the body | 8 × `enemy_fog_dragon_flap` | 0.581 | 0.95 ± 0.05 | 3-55 | 4 | clip event |
| `wing-strong-feathers` | the same beat: the feathers | the middle of the body | 7 × `enemy_vulture_wing` | 0.257 | 0.8 ± 0.04 | 3-55 | 4 | clip event |
| `wing-hard` | flying: a beat of the hard flap; once more (C#) with the first stroke of a boost, which is the louder for it | the middle of the body | 8 × `enemy_fog_dragon_flap` | 0.412 | 0.95 ± 0.05 | 3-55 | 8 | clip event, C# |
| `wing-hard-feathers` | the same beat: the feathers; once more (C#) with the first stroke of a boost | the middle of the body | 7 × `enemy_vulture_wing` | 0.182 | 0.8 ± 0.04 | 3-55 | 8 | clip event, C# |
| `wing-hover` | flying: a beat on the spot | the middle of the body | 8 × `enemy_fog_dragon_flap` | 0.26 | 0.95 ± 0.05 | 3-55 | 8 | clip event |
| `wing-hover-feathers` | the same beat: the feathers | the middle of the body | 7 × `enemy_vulture_wing` | 0.115 | 0.8 ± 0.04 | 3-55 | 8 | clip event |
| `wing-glide` | flying: the air along the still wings, a slow swell | the middle of the body | 4 × `enemy_fog_dragon_glide` | 0.298 | 0.9 ± 0.05 | 3-55 | 4 | clip event |
| `dragon-roar` | the dragon comes, and warns whom it has chosen | above | 1 × dragon: dragon\.roar\Z | 0.8 | 1 ± 0.02 | 50-150 | 2 | C# |
| `dragon-tips` | the dragon tips over into its dive | above | 2 × dragon: dragon\.tips- | 0.5 | 1 ± 0.04 | 50-150 | 2 | C# |
| `dragon-fire-start` | the first flame leaves its mouth | the dragon | 2 × dragon: dragon\.fire-start- | 1 | 1 ± 0 | 50-150 | 2 | C# |
| `dragon-fire` | under it from 0.35 s on: as long as it breathes fire | the dragon | 1 × dragon: dragon\.fire-loop\Z | 1 | 1 ± 0 | 50-150 | 2 | C# |
| `dragon-fire-end` | the last flame leaves its mouth | the dragon's mouth | 1 × dragon: dragon\.fire-end\Z | 1 | 1 ± 0 | 50-150 | 2 | C# |
| `dragon-passes` | it rushes past, right after its fire or without any | the dragon's mouth | 2 × dragon: dragon\.passes- | 0.6 | 1 ± 0.04 | 50-150 | 2 | C# |
| `dragon-beat` | each time its wings push hardest | above | 4 × dragon: dragon\.beat- | 0.3 | 1 ± 0.04 | 50-150 | 4 | C# |
| `dragon-pain` | a hard blow hits it | above | 3 × dragon: dragon\.pain- | 0.6 | 1 ± 0.04 | 50-150 | 2 | C# |
| `dragon-growl` | she eats, and has half noticed a hunter | the dragon | 3 × dragon: dragon\.growl- | 1 | 1 ± 0.02 | 60-150 | 2 | C# |
| `dragon-burst` | its fire strikes the ground | the burning ground | 2 × dragon: dragon\.burst- | 1 | 1 ± 0.04 | 15-75 | 2 | C# |
| `dragon-spat` | what she has spat bursts; the one that comes down nearest leads, with dragon-burst under it, the others are softer | where it comes down | 3 × `midboss_01_attack_breath_impact` | 0.95 | 0.8 ± 0.04 | 18-120 | 4 | C# |
| `dragon-spat-far` | the same from more than 18 m away: only what is dull in it gets that far | where it comes down | 2 × dragon: dragon\.booms- | 1 | 1 ± 0.06 | 18-120 | 4 | C# |
| `dragon-slap` | her wing or her tail has struck this player: a low slap | whoever it strikes | 3 × `enemy_fog_dragon_flap` | 1 | 0.72 ± 0.03 | 15-90 | 2 | C# |
| `dragon-snarl` | she draws back for a quick blow: a bite, a claw, a kick | the dragon | 3 × dragon: dragon\.snarls- | 0.8 | 1 ± 0.05 | 20-110 | 2 | C# |
| `dragon-draws` | she draws herself up for a heavy one: a slam, a leap, a lash, a gust, her fire | the dragon | 3 × dragon: dragon\.snarls- | 1 | 0.8 ± 0.04 | 25-130 | 2 | C# |
| `dragon-beat-skin` | a beat of her wings close by: their skin flexes | above | 3 × dragon: dragon\.flex- | 0.3 | 1 ± 0.06 | 6-45 | 4 | C# |
| `dragon-thrown` | they come down on the ground | whoever she has thrown | 8 × `enemy_ogre_fs_walk` | 0.85 | 0.8 ± 0.05 | 6-55 | 4 | C# |
| `dragon-grass` | from then on until the ground has burnt out | the burning ground | 1 × dragon: dragon\.grass\Z | 0.45 | 1 ± 0 | 5-45 | 2 | C# |
| `dragon-dies` | the last blow: its last call | above | 1 × dragon: dragon\.dies\Z | 0.9 | 1 ± 0.02 | 50-150 | 2 | C# |
| `dragon-lands` | its body strikes the ground | the ground | 2 × dragon: dragon\.lands- | 1 | 1 ± 0.03 | 20-100 | 2 | C# |
| `dragon-blow` | a tamed one's fire strikes the ground or a wall | where its fire comes down | 5 × `IO_tnt_explosion` | 1 | 0.95 ± 0.04 | 60-200 | 2 | C# |
| `dragon-wall` | a wall gives way to it, twice a second at most | the wall | 3 × `midboss_01_pillar_destruction` | 0.9 | 1 ± 0.05 | 60-200 | 2 | C# |
| `dragon-crackle` | what a tamed one's fire has left burning, one for every 18 m of it | the burning ground | 1 × `fire_loop_small` | 0.7 | 1 ± 0 | 10-70 | 4 | C# |
| `dragon-low-ground` | she flies low over the ground: it rumbles, the louder the lower and the faster | the dragon | 1 × `amb_loop_sphere_dark_rumble` | 0.75 | 1.3 ± 0 | 30-110 | 2 | C# |
| `dragon-low-water` | she flies low over the water: it hisses | the dragon | 1 × `amb_waterfall_medium_loop_close` | 0.38 | 0.92 ± 0 | 30-110 | 2 | C# |
| `harpoon-wakes` | a harpoon thrower throws off its cover as she takes to the air | the thrower | 2 × dragon: dragon\.harpoon-wakes- | 0.55 | 1 ± 0.03 | 10-60 | 2 | C# |
| `harpoon-winds` | somebody winds it | the thrower | 2 × dragon: dragon\.harpoon-winds- | 0.55 | 1 ± 0.03 | 6-40 | 2 | C# |
| `harpoon-shoots` | the shot; whoever shoots hears it at the click | the thrower | 2 × dragon: dragon\.harpoon-shoots- | 0.93 | 1 ± 0.03 | 20-120 | 2 | C# |
| `harpoon-runs` | the chain runs out behind the bolt; it stops as that is home | the thrower | 2 × dragon: dragon\.harpoon-runs- | 0.44 | 1 ± 0.03 | 10-60 | 2 | C# |
| `harpoon-hits` | the bolt is home | the place on her | 2 × dragon: dragon\.harpoon-hits- | 0.83 | 1 ± 0.03 | 30-150 | 2 | C# |
| `harpoon-tight` | a fifth of a second later: the chain is tight | the foot of the post | 2 × dragon: dragon\.harpoon-tight- | 0.97 | 1 ± 0.02 | 25-150 | 2 | C# |
| `harpoon-strains` | she jerks at a chain that holds her | the thrower | 2 × dragon: dragon\.harpoon-strains- | 0.74 | 1 ± 0.03 | 15-90 | 2 | C# |
| `harpoon-pulls` | both winches tear her down, one a third of a second after the other | the thrower | 2 × dragon: dragon\.harpoon-pulls- | 0.6 | 1 ± 0.02 | 25-120 | 2 | C# |
| `harpoon-falls` | a miss: the chain comes down on the ground; softer where it only falls out of her | half way along the chain | 2 × dragon: dragon\.harpoon-falls- | 0.6 | 1 ± 0.04 | 12-60 | 2 | C# |
| `harpoon-whips` | a burst chain lashes back over the ground; its end strikes 0.45 s into this | the middle of its strip | 2 × dragon: dragon\.harpoon-whips- | 0.64 | 1 ± 0.02 | 20-90 | 2 | C# |
| `harpoon-tears` | she tears free, or bursts them in her rage: the first chain | the place on her | 1 × dragon: dragon\.harpoon-tears-1\Z | 1 | 1 ± 0 | 50-200 | 2 | C# |
| `harpoon-tears-too` | and the second one | the place on her | 1 × dragon: dragon\.harpoon-tears-2\Z | 1 | 1 ± 0 | 50-200 | 2 | C# |
| `harpoon-breaks` | a thrower is smashed: by her fire, or as its chain bursts | the thrower | 2 × dragon: dragon\.harpoon-breaks- | 0.9 | 1 ± 0.03 | 18-90 | 2 | C# |
| `dive-fall` | the dragon's dive: the air tears, a second and a half before she strikes | above | 1 × dive: dive\.fall\Z | 0.415 | 1 ± 0 | 130-700 | 1 | C# |
| `dive-break` | the dragon's dive: the ground breaks under her | the ground | 1 × dive: dive\.break\Z | 0.718 | 1 ± 0 | 130-700 | 1 | C# |
| `dive-rolling` | the dragon's dive: and it rolls away over the land | the ground | 1 × dive: dive\.rolling\Z | 0.461 | 1 ± 0 | 130-700 | 1 | C# |
| `dive-stone` | the dragon's dive: what it threw up comes down, far out | the ground | 6 × dive: dive\.stone- | 0.158 | 1 ± 0.06 | 35-170 | 8 | C# |
| `dive-blow` | the dragon's dive: the blow itself, for whoever is near | the listener | 1 × dive: dive\.blow\Z | 0.368 | 1 ± 0 | everywhere | 1 | C# |
| `dive-front` | the dragon's dive: its front goes over them | the listener | 1 × dive: dive\.front\Z | 0.525 | 1 ± 0 | everywhere | 1 | C# |
| `rage-breath` | her last charge: she stands there and breathes heavily | the dragon | 1 × dragon: dragon\.breaths-2\Z | 1 | 1 ± 0 | 280-700 | 2 | C# |
| `rage-gasp` | her last charge: she draws breath for her roar | the dragon | 1 × dragon: dragon\.breaths-4\Z | 1 | 1 ± 0 | 280-700 | 1 | C# |
| `rage-draws` | her last charge: one last breath before she springs | the dragon | 1 × dragon: dragon\.breaths-3\Z | 1 | 0.8 ± 0 | 280-700 | 1 | C# |
| `rage-growl` | her last charge: she growls as the glow runs out under her skin | the dragon | 2 × dragon: dragon\.growl-[23]\Z | 1 | 1 ± 0 | 280-700 | 2 | C# |
| `rage-tail` | her last charge: her tail drags over the earth | the ground | 2 × dragon: dragon\.scrapes- | 1 | 1 ± 0 | 280-700 | 2 | C# |
| `rage-claws` | her last charge: her claws plough the ground as she winds herself up | the ground | 2 × dragon: dragon\.scrapes- | 1 | 0.8 ± 0.1 | 280-700 | 4 | C# |
| `rage-groan-1` | her last charge: she groans at the first pull | the dragon | 1 × dragon: dragon\.growl-1\Z | 1 | 0.8 ± 0 | 280-700 | 1 | C# |
| `rage-groan-2` | her last charge: deeper at the second | the dragon | 1 × dragon: dragon\.growl-1\Z | 1 | 0.7 ± 0 | 280-700 | 1 | C# |
| `rage-groan-3` | her last charge: and deepest at the third | the dragon | 1 × dragon: dragon\.growl-1\Z | 1 | 0.6 ± 0 | 280-700 | 1 | C# |
| `rage-skin` | her last charge: the skin of her wings flexes as they rise | the dragon | 3 × dragon: dragon\.flex- | 1 | 1 ± 0 | 280-700 | 3 | C# |
| `rage-lands` | her last charge: she comes down, her hands strike the ground, and she springs off it | the ground | 2 × dragon: dragon\.lands- | 1 | 1 ± 0 | 280-700 | 2 | C# |
| `rage-bursts` | her last charge: the blast of her roar, and of both strokes of her wings | the ground, the dragon | 2 × dragon: dragon\.burst- | 1 | 1 ± 0 | 280-700 | 3 | C# |
| `rage-booms` | her last charge: what is deep in those two strokes | the ground, the dragon | 2 × dragon: dragon\.booms- | 1 | 1 ± 0 | 280-700 | 2 | C# |
| `rage-wings` | her way up: her wings sweep down | the dragon | 2 × dragon: dragon\.swings- | 1 | 1 ± 0 | 280-700 | 3 | C# |
| `rage-snarl` | her way up: she snarls as she leaves the ground | the dragon | 1 × dragon: dragon\.snarls-1\Z | 1 | 1 ± 0 | 280-700 | 1 | C# |
| `rage-roar` | her way up: she roars with the second stroke | the dragon | 1 × dragon: dragon\.roar\Z | 1 | 1 ± 0 | 280-700 | 1 | C# |
| `rage-lights` | her way up: and catches fire | the dragon | 1 × dragon: dragon\.fire-start-1\Z | 1 | 1 ± 0 | 280-700 | 1 | C# |
| `rage-rushes` | her way up: she rushes away from the ground | the dragon | 1 × dragon: dragon\.passes-1\Z | 1 | 1 ± 0 | 280-700 | 1 | C# |
| `rage-tips` | the top: she tips over | the dragon | 1 × dragon: dragon\.tips-1\Z | 1 | 1 ± 0 | 280-700 | 1 | C# |
| `rage-fire` | all the way up and down: she burns, the louder the nearer her blow (src/Dragon/Show/DiveSeen.cs) | the dragon | 1 × dragon: dragon\.fire-loop\Z | 0.47 | 0.9 ± 0 | 280-700 | 1 | C# |
| `finish-wakes` | the end of a beaten dragon: her eye opens | the dragon's head | 1 × dragon: dragon\.growl-2\Z | 0.34 | 0.8 ± 0 | 14-150 | 1 | C# |
| `finish-breath` | the end of a beaten dragon: her heavy breath blows over the ground | the dragon's head | 1 × `enemy_fog_dragon_hiss` | 0.26 | 0.55 ± 0 | 14-150 | 1 | C# |
| `finish-steps` | the end of a beaten dragon: a boot on her jaw, and one on her cheek | the dragon's head | 1 × `player_land_stone_heavy` | 0.95 | 0.78 ± 0.05 | 14-150 | 2 | C# |
| `finish-fire` | the end of a beaten dragon: the last flames between her teeth, as loud as they are | the dragon | 1 × `fire_loop_small` | 0.46 | 0.85 ± 0 | 14-150 | 1 | C# |
| `finish-gathers` | the end of a beaten dragon: her fire gathers once more | the dragon's head | 1 × `enemy_scavenger_flamethrower_anticipation` | 0.34 | 0.8 ± 0 | 14-150 | 1 | C# |
| `finish-spear` | the end of a beaten dragon: the spear comes down | the dragon's head | 1 × `whoosh_sabre` | 0.42 | 0.8 ± 0 | 14-150 | 1 | C# |
| `finish-enters` | the end of a beaten dragon: it strikes home | the dragon's head | 1 × `weapon_blunt_hit_hard_flesh` | 0.8 | 0.85 ± 0 | 14-150 | 1 | C# |
| `finish-crack` | the end of a beaten dragon: her scales crack | the dragon's head | 1 × `mine_stone_finish` | 0.62 | 0.8 ± 0 | 14-150 | 1 | C# |
| `finish-bursts` | the end of a beaten dragon: her fire bursts out between her teeth | the dragon's head | 1 × `midboss_01_mouth_explosion` | 0.52 | 0.9 ± 0 | 14-150 | 1 | C# |
| `finish-calls` | the end of a beaten dragon: her last call, out of the way of her wings (lastcall.py) | the dragon's head | 1 × dragon: dragon\.calls\Z | 0.52 | 0.92 ± 0 | 14-150 | 1 | C# |
| `finish-wings` | the end of a beaten dragon: both wings come down, and her weight | the dragon's head | 1 × dragon: dragon\.lands-1\Z | 0.4 | 0.9 ± 0 | 14-150 | 1 | C# |
| `finish-far` | the end of a beaten dragon: her right wing falls: a dull thud behind her | the dragon's head | 1 × `enemy_fog_dragon_land_hard` | 0.62 | 0.85 ± 0 | 14-150 | 1 | C# |
| `finish-near` | the end of a beaten dragon: her left wing falls, before them: the heavy one | the dragon's head | 1 × `enemy_ogre_slam_impact` | 0.34 | 0.72 ± 0 | 14-150 | 1 | C# |
| `finish-out` | the end of a beaten dragon: the last glow goes out | the dragon's head | 1 × `fire_extinguish_torch_large` | 0.4 | 0.8 ± 0 | 14-150 | 1 | C# |
| `dragon-wind` | riding her: the deep wind, by her speed; it stops short before the first stroke of a boost | the listener | 1 × `tool_glider_glide_loop` | 0.85 | 0.76 ± 0 | everywhere | 2 | C# |
| `dragon-wind-roar` | riding her: the roar on top of it from about 45 m/s on, in a dive a scream | the listener | 1 × `amb_loop_wind_strong_forest_night` | 0.85 | 0.92 ± 0 | everywhere | 2 | C# |
| `dragon-wing-skin` | riding her: the skin of her wings strains, by the load of a bank or a pull-out | the listener | 1 × dragon: dragon\.skin\Z | 0.55 | 1 ± 0 | everywhere | 2 | C# |
| `dragon-wing-boom` | she opens her wings out of a deep dive: the blow, by how deep and fast it was | the dragon | 1 × `enemy_skeleton_elite_shockwave` | 0.64 | 0.8 ± 0.03 | 80-240 | 2 | C# |
| `dragon-wing-shudder` | the same moment: the air rolls off her wings | the dragon | 4 × `enemy_fog_dragon_mighty_wings_attack` | 0.71 | 0.85 ± 0.04 | 80-240 | 2 | C# |
| `dragon-wing-surge` | the first stroke of a boost | the dragon | 3 × `enemy_fog_dragon_lift_off` | 0.95 | 0.8 ± 0.04 | 60-220 | 2 | C# |
| `dragon-wings-shut` | she shuts her wings and falls into a dive | the dragon | 4 × `enemy_fog_dragon_glide` | 0.55 | 0.8 ± 0.04 | 40-160 | 2 | C# |
| `dragon-sky` | the last act: the red sky burns, the louder the redder | the listener | 1 × `player_fog_meteor_charge_loop` | 0.8 | 0.8 ± 0 | everywhere | 1 | C# |
| `dragon-meteor-air` | the last act: a meteor comes down near them, louder and louder | the meteor | 1 × `player_gem_skill_fog_meteor_flametrail` | 1 | 0.85 ± 0 | 40-200 | 4 | C# |
| `dragon-meteor-blow` | a meteor strikes, or bursts in the air as she is beaten | where it strikes | 5 × `IO_tnt_explosion` | 1 | 0.72 ± 0.06 | 40-200 | 4 | C# |
| `dragon-meteor-stones` | the same moment: the stones it throws up | where it strikes | 3 × `midboss_01_pillar_destruction` | 0.6 | 0.9 ± 0.06 | 15-110 | 3 | C# |
| `dragon-thunder` | a meteor has struck beyond the hills: as much later as sound needs | far off | 6 × `amb_thunder_distant` | 1 | 0.9 ± 0.06 | 130-200 | 6 | C# |
| `storm-wind` | the dragon's storm: the wind, all the time and four times as loud in a gust | the listener | 1 × `IO_desert_tornado_updraft_loop` | 1 | 0.86 ± 0 | everywhere | 2 | C# |
| `storm-howl` | the dragon's storm: what howls on top of it in a gust | the listener | 1 × `IO_desert_tornado_updraft_loop` | 1 | 1.22 ± 0 | everywhere | 2 | C# |
| `storm-fire` | the dragon's storm: the ring of fire, by how near one is to it | the listener | 1 × `totem_fire_loop` | 0.6 | 0.78 ± 0 | everywhere | 2 | C# |
| `storm-beat` | the dragon's storm: her wings beat, and a front of wind leaves her | the dragon | 4 × `enemy_fog_dragon_mighty_wings_attack` | 0.55 | 0.76 ± 0.04 | 60-220 | 3 | C# |
| `storm-lights` | the dragon's storm: far out the ring of fire lights up | the dragon | 3 × `cast_spell_fireball_whoosh` | 0.95 | 0.66 ± 0.03 | 100-240 | 2 | C# |
| `music-air-beat` | the music: she fights from the air | the listener | 1 × music: music\.air\-beat\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-air-grand` | the music: she fights from the air | the listener | 1 × music: music\.air\-grand\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-air-metal` | the music: she fights from the air | the listener | 1 × music: music\.air\-metal\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-dive` | the music: she springs off for her dive, and it ends on her blow | the listener | 1 × music: music\.dive\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-finale-beat` | the music: the last act, from her blow on | the listener | 1 × music: music\.finale\-beat\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-finale-grand` | the music: the last act, from her blow on | the listener | 1 × music: music\.finale\-grand\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-finale-metal` | the music: the last act, from her blow on | the listener | 1 × music: music\.finale\-metal\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-ground1-beat` | the music: the fight on the ground, until she has been up once | the listener | 1 × music: music\.ground1\-beat\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-ground1-grand` | the music: the fight on the ground, until she has been up once | the listener | 1 × music: music\.ground1\-grand\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-ground1-metal` | the music: the fight on the ground, until she has been up once | the listener | 1 × music: music\.ground1\-metal\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-ground2-beat` | the music: on the ground after that | the listener | 1 × music: music\.ground2\-beat\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-ground2-grand` | the music: on the ground after that | the listener | 1 × music: music\.ground2\-grand\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-ground2-metal` | the music: on the ground after that | the listener | 1 × music: music\.ground2\-metal\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-held-beat` | the music: she is beaten: finish her or climb on | the listener | 1 × music: music\.held\-beat\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-held-grand` | the music: she is beaten: finish her or climb on | the listener | 1 × music: music\.held\-grand\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-lost` | the music: she flies away | the listener | 1 × music: music\.lost\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-lure-beat` | the music: the dragon circles, falls on the bait and eats | the listener | 1 × music: music\.lure\-beat\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-lure-grand` | the music: the dragon circles, falls on the bait and eats | the listener | 1 × music: music\.lure\-grand\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-rage` | the music: she charges herself up on the ground, 26 to 12 s before her blow | the listener | 1 × music: music\.rage\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-ride-beat` | the music: the ride on a wild dragon | the listener | 1 × music: music\.ride\-beat\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-ride-grand` | the music: the ride on a wild dragon | the listener | 1 × music: music\.ride\-grand\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-ride-metal` | the music: the ride on a wild dragon | the listener | 1 × music: music\.ride\-metal\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-sky_call` | the music: a pegasus begins to trust them | the listener | 1 × music: music\.sky_call\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-sky_lost` | the music: it has thrown them off | the listener | 1 × music: music\.sky_lost\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-sky_ride-beat` | the music: it is in the sky with them | the listener | 1 × music: music\.sky_ride\-beat\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-sky_ride-grand` | the music: it is in the sky with them | the listener | 1 × music: music\.sky_ride\-grand\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-sky_won` | the music: it is theirs | the listener | 1 × music: music\.sky_won\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-tamed` | the music: she is theirs | the listener | 1 × music: music\.tamed\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-win` | the music: somebody finishes her | the listener | 1 × music: music\.win\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `music-winshort` | the music: she dies without that scene | the listener | 1 × music: music\.winshort\Z | 1 | 1 ± 0 | everywhere | 3 | C# |
| `leopard-step` | walk, backing, side steps, turns, a paw set down as it stands | the foot | 7 × `enemy_steppescat_footsteps` | 0.068 | 1 ± 0.08 | 2-22 | 8 | clip event |
| `leopard-brush` | the same: the ground brushed by a paw | the foot | 7 × `player_pet_FS_generic_small` | 0.17 | 0.85 ± 0.08 | 1-14 | 8 | clip event |
| `leopard-trot` | trot | the foot | 7 × `enemy_steppescat_footsteps` | 0.086 | 0.97 ± 0.08 | 2-28 | 8 | clip event |
| `leopard-run` | canter, gallop, landing at a run, stop: each paw | the foot | 7 × `enemy_steppescat_footsteps` | 0.15 | 0.92 ± 0.08 | 3-45 | 8 | clip event |
| `leopard-rush` | the same: the grass the hind paws tear | the foot | 4 × `wolf_run` | 0.057 | 0.85 ± 0.08 | 2-30 | 8 | clip event |
| `leopard-leap` | it leaves the ground: jump, leap, the great leap | the middle of the body | 4 × `Enemy_vukah_elite_whoosh` | 0.15 | 0.85 ± 0.06 | 3-40 | 3 | clip event |
| `leopard-effort` | the spring of the great leap: a short grunt | the head | 2 × `enemy_steppescat_roar_short` | 0.2 | 1 ± 0.05 | 3-40 | 2 | clip event |
| `leopard-land` | it lands | the chest | 3 × `animal_deer_bodyfall` | 0.2 | 0.95 ± 0.06 | 3-40 | 3 | clip event |
| `leopard-falls` | it falls in death | the chest | 4 × `enemy_sabertooth_bodyfall` | 0.22 | 1 ± 0.05 | 3-50 | 3 | clip event |
| `leopard-purr` | it stands, stretches or kneads: only heard beside it | the head | 1 × `player_pet_cat_purr_loop` | 0.25 | 0.62 ± 0.03 | 1-8 | 2 | clip event |
| `leopard-moan` | calm: a word for somebody it knows, or that it trusts | the head | 6 × `enemy_steppescat_moan` | 0.24 | 1 ± 0.04 | 3-35 | 2 | C# |
| `leopard-growl` | angry: something is near | the head | 4 × `enemy_steppescat_roar_short` | 0.24 | 1 ± 0.04 | 4-40 | 2 | clip event |
| `leopard-roar` | it answers its owner's call; the word to run | the head | 6 × `enemy_steppescat_roar` | 0.47 | 1 ± 0.03 | 8-90 | 2 | C# |
| `leopard-hurt` | it is hit | the head | 4 × `enemy_steppescat_hit` | 0.51 | 1 ± 0.05 | 4-45 | 2 | clip event |
| `leopard-dies` | it falls | the head | 4 × `enemy_steppescat_death` | 0.75 | 1 ± 0.03 | 4-45 | 2 | clip event |
| `leopard-blow` | it is out of breath: one hard breath | the head | 4 × `enemy_vukamama_breath` | 0.15 | 1.05 ± 0.06 | 2-22 | 2 | C# |
| `leopard-snow` | wild, stalking: each paw set down in the snow, softly | the foot | 10 × `player_footstep_terrain_snow_walk` | 0.083 | 0.82 ± 0.08 | 2-24 | 8 | clip event |
| `leopard-tread` | wild: the hind paws tread before the great leap; a paw set down after a blow, or as it sits down | the foot | 10 × `player_footstep_terrain_snow_sprint` | 0.076 | 0.9 ± 0.08 | 2-28 | 6 | clip event |
| `leopard-tread-hard` | the same: the third and fourth, firmer | the foot | 10 × `player_footstep_terrain_snow_sprint` | 0.12 | 0.8 ± 0.06 | 3-32 | 4 | clip event |
| `leopard-press` | the same: the last one, firm and short, for after it there is silence | the foot | 2 × `player_footstep_terrain_snow_sprint` | 0.14 | 1.2 ± 0.04 | 3-32 | 2 | clip event |
| `leopard-skid` | wild: it whirls round, each paw in the snow | the foot | 9 × `player_footsteps_deepsnow_run` | 0.11 | 0.9 ± 0.08 | 3-42 | 5 | clip event |
| `leopard-spray` | the same: the snow its paws throw up, or that it shakes off | the middle of the body | 4 × `terrain_rake_flatten_snow` | 0.11 | 1.05 ± 0.06 | 3-40 | 2 | clip event |
| `leopard-breath` | wild: it lies in wait, or sits and watches | the head | 4 × `enemy_vukamama_breath` | 0.11 | 0.95 ± 0.06 | 1-10 | 2 | clip event |
| `leopard-warns` | wild, once before its first leap at somebody: a low growl that tells them where it is | the head | 2 × `enemy_steppescat_roar_short` | 0.47 | 0.8 ± 0.04 | 15-70 | 1 | C# |
| `leopard-hiss` | wild: keep off | the head | 3 × mounts: mounts\.leopard-hiss- | 0.29 | 1 ± 0.04 | 4-45 | 2 | clip event |
| `leopard-spit` | the same, under the blow of its paw | the head | 2 × mounts: mounts\.leopard-spit- | 0.26 | 1 ± 0.05 | 4-45 | 2 | clip event |
| `leopard-snarl` | wild, with somebody on her back: a short snarl as she throws herself round; or in a fright | the head | 3 × `enemy_steppescat_roar_short` | 0.29 | 1.25 ± 0.05 | 4-40 | 1 | clip event |
| `leopard-swing` | the same: the paw goes through the air | the fore paw | 4 × `Enemy_vukah_elite_whoosh` | 0.095 | 1.25 ± 0.06 | 2-28 | 2 | clip event |
| `leopard-sniff` | it eats out of somebody's hand: first it sniffs at the meat; or at their face, as it steps off them | the head | 1 × `player_pet_dog_sniff` | 0.12 | 0.85 ± 0.05 | 1-12 | 1 | clip event |
| `leopard-bite` | the same: its teeth in the meat | the head | 5 × `hit_bite_on_flesh` | 0.068 | 0.75 ± 0.06 | 2-18 | 1 | clip event |
| `leopard-pull` | the same: it pulls, with a short low growl | the head | 2 × `enemy_steppescat_roar_short` | 0.11 | 0.8 ± 0.05 | 2-22 | 2 | clip event |
| `leopard-chew` | the same: it chews | the head | 2 × `player_pet_eat` | 0.39 | 1.2 ± 0.05 | 1-12 | 1 | clip event |
| `leopard-chuff` | the same: the friendly snort through the nose; as it rubs against somebody | the head | 2 × mounts: mounts\.leopard-chuff- | 0.35 | 1 ± 0.04 | 3-22 | 1 | clip event |
| `leopard-purrs` | it has eaten out of somebody's hand, and sits with them; or rubs against them | the head | 1 × `player_pet_cat_purr_loop` | 0.44 | 0.62 ± 0.02 | 2-14 | 2 | clip event |
| `paw-hit` | the paws of a leopard or a fox, or a scorpion's claws and sting, strike somebody | the creature struck | 4 × `enemy_bat_scratch` | 0.23 | 0.75 ± 0.06 | 3-45 | 4 | C# |
| `fox-step` | walk, backing, side steps, turns | the foot | 5 × `rabbit_footstep` | 0.075 | 0.9 ± 0.08 | 1-16 | 8 | clip event |
| `fox-trot` | trot | the foot | 5 × `rabbit_footstep` | 0.11 | 0.85 ± 0.08 | 2-22 | 8 | clip event |
| `fox-run` | canter, gallop, landing at a run, stop: each paw | the foot | 3 × `enemy_wolf_run` | 0.12 | 1.05 ± 0.08 | 3-38 | 8 | clip event |
| `fox-rush` | the same: the grass the hind paws tear | the foot | 4 × `wolf_run` | 0.051 | 1 ± 0.08 | 2-28 | 8 | clip event |
| `fox-leap` | it leaves the ground: jump, leap, pounce | the middle of the body | 4 × `Enemy_vukah_elite_whoosh` | 0.11 | 1.15 ± 0.06 | 3-32 | 3 | clip event |
| `fox-land` | it lands | the chest | 3 × `player_jump_impact_gras` | 0.23 | 1 ± 0.06 | 2-30 | 3 | clip event |
| `fox-pounce` | nose and fore paws strike the ground after the great leap; it falls in death | the chest | 3 × `bodyfall_small` | 0.14 | 1 ± 0.06 | 3-38 | 3 | clip event |
| `fox-sniff` | it looks round: its nose works | the head | 1 × `player_pet_dog_sniff` | 0.1 | 0.85 ± 0.05 | 1-12 | 2 | clip event |
| `fox-whine` | calm: a word for somebody it knows, or that it trusts | the head | 4 × `amb_fox_whine_steppes` | 0.24 | 0.85 ± 0.04 | 2-30 | 2 | C# |
| `fox-call` | it answers its owner's call; the word to run | the head | 2 × `amb_fox_whine_steppes` | 0.62 | 0.92 ± 0.03 | 6-80 | 2 | C# |
| `fox-chatter` | angry: something is near | the head | 4 × `amb_honeybadger` | 0.28 | 0.82 ± 0.05 | 3-35 | 2 | clip event |
| `fox-hurt` | it is hit: a yelp | the head | 5 × `amb_jackal_squawk` | 0.46 | 0.8 ± 0.05 | 4-45 | 2 | clip event |
| `fox-dies` | it falls | the head | 2 × `amb_fox_whine_steppes` | 0.37 | 0.7 ± 0.03 | 4-40 | 2 | clip event |
| `fox-blow` | it is out of breath: one short breath | the head | 4 × `enemy_vukamama_breath` | 0.12 | 1.5 ± 0.06 | 2-18 | 2 | C# |
| `fox-pant` | it stands again after a long run: it pants | the head | 4 × `player_pet_dog_pant` | 1 | 0.85 ± 0.04 | 1-12 | 2 | C# |
| `fox-tug` | its taming game: it pulls at a pack, the cloth | the head | 6 × `player_cloth_move` | 0.61 | 0.95 ± 0.06 | 2-20 | 2 | clip event |
| `fox-tug-leather` | the same: the leather, at both tugs | the head | 10 × `player_leather_foley` | 0.76 | 0.85 ± 0.06 | 2-16 | 3 | clip event |
| `fox-free` | the same: what it pulls at comes free | the head | 3 × `prop_fabric_hit_default` | 0.2 | 1.1 ± 0.05 | 2-24 | 2 | clip event |
| `fox-chuckle` | the same: it is off with it, or was found: pleased with itself | the head | 3 × mounts: mounts\.fox-chuckle-\d | 0.13 | 0.88 ± 0.04 | 3-40 | 2 | clip event |
| `fox-chuckle-hid` | the same: nobody has found it for a while: a chuckle out of the thicket | the head | 3 × mounts: mounts\.fox-chuckle-hid- | 0.073 | 0.88 ± 0.04 | 5-45 | 1 | C# |
| `fox-yip` | the same: it was found, a surprised yip | the head | 2 × `amb_fox_whine_steppes` | 0.31 | 1.4 ± 0.05 | 3-40 | 2 | clip event |
| `fox-shake` | the same: it shakes itself, coat and ears | the middle of the body | 4 × `player_pet_fat_bird_baby_flutter` | 0.18 | 1.15 ± 0.06 | 2-22 | 2 | clip event |
| `fox-boot` | the same: the boot falls on the ground | the head | 7 × `FS_boots_forest_run` | 0.46 | 0.85 ± 0.06 | 2-22 | 2 | clip event |
| `fox-scrape` | the same: it pushes the boot with its nose | the head | 6 × `terrain_rake_flatten_dirt` | 0.044 | 0.85 ± 0.06 | 2-16 | 2 | clip event |
| `fox-digs` | it digs: each stroke of a fore paw | the foot | 6 × `terrain_rake_flatten_dirt` | 0.098 | 1.15 ± 0.08 | 2-30 | 4 | nobody yet: it waits for its animation in the game |
| `fox-uproots` | the same: what it has its teeth in comes loose, with roots and earth | the head | 6 × `harvest_resource_bush_small` | 0.66 | 0.95 ± 0.06 | 2-34 | 2 | nobody yet: it waits for its animation in the game |
| `fox-breath` | it sits: a breath | the head | 4 × `enemy_vukamama_breath` | 0.094 | 1.35 ± 0.06 | 1-10 | 2 | clip event |
| `fox-dives-leaves` | the same: it dives into big leaves | the middle of the body | 5 × `terrain_block_talltree_foliage_place` | 0.28 | 0.82 ± 0.05 | 4-48 | 2 | C# |
| `fox-dives-snow` | the same: it dives into a snow drift: a soft thump | the middle of the body | 6 × `player_snowball_impact` | 0.24 | 0.72 ± 0.05 | 4-42 | 2 | C# |
| `fox-stirs-leaves` | the same: hidden, each twitch of its tail: a very soft rustle, by which one finds it | the middle of the body | 5 × `amb_forest_leaves` | 0.44 | 0.95 ± 0.06 | 4-24 | 2 | C# |
| `fox-stirs-snow` | the same in a snow drift: a little snow gives way | the middle of the body | 10 × `player_footstep_terrain_snow_walk` | 0.066 | 0.7 ± 0.08 | 4-22 | 2 | C# |
| `fox-out-leaves` | the same: it comes out of the leaves | the middle of the body | 7 × `tool_terraforming_overgrowth_plants` | 0.2 | 0.9 ± 0.06 | 3-36 | 2 | C# |
| `fox-out-snow` | the same: it comes out of the snow | the middle of the body | 4 × `terrain_rake_flatten_snow` | 0.14 | 1 ± 0.06 | 3-36 | 2 | C# |
| `scorpion-tick` | each of its eight legs, at a walk and standing | the foot | 8 × `wildlife_scorpion_walk` | 0.71 | 0.8 ± 0.12 | 2-24 | 16 | clip event |
| `scorpion-tick-run` | the same at a run | the foot | 8 × `wildlife_scorpion_walk` | 1 | 0.75 ± 0.12 | 3-38 | 16 | clip event |
| `scorpion-foot` | walk: the weight, on the two middle pairs | the foot | 6 × `enemy_wildlife_giant_spider_walk` | 0.054 | 0.85 ± 0.1 | 2-24 | 8 | clip event |
| `scorpion-foot-run` | run: the same | the foot | 6 × `enemy_wildlife_giant_spider_walk` | 0.11 | 0.8 ± 0.1 | 3-40 | 8 | clip event |
| `scorpion-leap` | it leaves the ground | the middle of the body | 4 × `enemy_wildlife_giant_spider_jump` | 0.13 | 0.95 ± 0.05 | 3-38 | 3 | clip event |
| `scorpion-land` | it lands | the chest | 4 × `enemy_wildlife_giant_spider_land` | 0.15 | 0.95 ± 0.05 | 3-45 | 3 | clip event |
| `scorpion-claws` | both claws strike | the head | 3 × `wildlife_scorpion_claws` | 0.2 | 0.9 ± 0.05 | 4-50 | 3 | clip event |
| `scorpion-tail` | the tail comes over | the middle of the body | 4 × `enemy_02_attack_02_whoosh` | 0.15 | 0.85 ± 0.05 | 4-45 | 3 | clip event |
| `scorpion-sting` | the sting strikes | the head | 3 × `wildlife_scorpion_attack_B` | 0.24 | 0.85 ± 0.05 | 4-50 | 3 | clip event |
| `scorpion-rattle` | calm: it has come, or trusts somebody | the head | 2 × `enemy_wildlife_giant_spider_idle` | 0.32 | 0.9 ± 0.04 | 3-30 | 2 | C# |
| `scorpion-hiss` | angry: something is near; it struggles with the sting stuck | the head | 4 × `wildlife_scorpion_attack` | 0.23 | 0.8 ± 0.05 | 4-40 | 2 | clip event |
| `scorpion-call` | it answers its owner's call; the word to run | the head | 4 × `wildlife_scorpion_attack` | 0.64 | 0.72 ± 0.03 | 6-80 | 2 | C# |
| `scorpion-hurt` | it is hit | the head | 3 × `enemy_stinger_hit_voice` | 0.31 | 0.8 ± 0.05 | 4-45 | 2 | clip event |
| `scorpion-shell` | a blow on its shell, or on its claws held up before it | the head | 6 × `wildlife_crab_hit` | 0.5 | 0.8 ± 0.06 | 3-40 | 3 | clip event |
| `scorpion-dies` | it falls | the head | 4 × `wildlife_scorpion_die` | 0.7 | 0.75 ± 0.03 | 4-45 | 2 | clip event |
| `scorpion-falls` | its body, then its tail, strike the ground | the chest | 4 × `wildlife_scorpion_bodyfall` | 0.33 | 0.92 ± 0.05 | 3-45 | 3 | clip event |
| `scorpion-sign` | wild, in the fight: a dry rattle, ever louder, as long as its raised tail trembles | the head | 3 × mounts: mounts\.scorpion-sign- | 0.66 | 1 ± 0.03 | 10-50 | 3 | C# |
| `scorpion-warns-left` | wild, with somebody on its back: a deep, coarse hiss, and then it stabs at them from the left | the third foot on the left | 3 × mounts: mounts\.scorpion-warns-left- | 0.49 | 1 ± 0.04 | 12-50 | 2 | clip event |
| `scorpion-warns-right` | the same from the right: a sharp, high hiss | the third foot on the right | 3 × mounts: mounts\.scorpion-warns-right- | 0.46 | 1 ± 0.04 | 12-50 | 2 | clip event |
| `scorpion-sand` | wild: its sting misses, and goes deep into the sand | the head | 5 × `hit_tool_pickaxe_on_sand` | 0.42 | 0.75 ± 0.05 | 4-45 | 2 | clip event |
| `scorpion-strains` | the same: it pulls at the sting that is stuck | the head | 3 × `enemy_stinger_hit_voice` | 0.16 | 0.65 ± 0.05 | 4-36 | 2 | clip event |
| `scorpion-tears` | the same: the sting tears loose, and the sand flies | the head | 5 × `terrain_teardown_sand_big` | 0.44 | 0.85 ± 0.05 | 4-45 | 2 | clip event |
| `scorpion-wakes` | wild: somebody has come too near, and it gets up | the head | 4 × `wildlife_scorpion_attack` | 0.51 | 0.8 ± 0.05 | 8-50 | 2 | clip event |
| `croc-step` | walk, backing, side steps, turns | the foot | 10 × `enemy_croc_footstep` | 0.041 | 0.92 ± 0.08 | 2-28 | 8 | clip event |
| `croc-belly` | walk, turns, trot: belly and tail drag, once a stride | the middle of the body | 5 × `enemy_03_dig_run` | 0.065 | 1.05 ± 0.08 | 2-22 | 4 | clip event |
| `croc-trot` | trot | the foot | 10 × `enemy_croc_footstep` | 0.059 | 0.95 ± 0.08 | 2-34 | 8 | clip event |
| `croc-run` | gallop, landing at a run, stop | the foot | 10 × `enemy_croc_footstep` | 0.093 | 0.92 ± 0.08 | 3-48 | 8 | clip event |
| `croc-leap` | it leaves the ground | the middle of the body | 3 × `enemy_croc_jump_whoosh_attack` | 0.12 | 1 ± 0.05 | 3-40 | 3 | clip event |
| `croc-land` | it lands | the chest | 5 × `enemy_croc_footstep_land` | 0.16 | 1 ± 0.05 | 3-48 | 3 | clip event |
| `croc-falls` | it falls in death | the chest | 3 × `enemy_croc_bodyfall` | 0.19 | 1 ± 0.05 | 3-48 | 3 | clip event |
| `croc-breath` | it stands: a breath; it pulls up out of breath | the head | 6 × `enemy_croc_breath` | 0.059 | 0.9 ± 0.05 | 1-14 | 2 | clip event |
| `croc-rumble` | calm: it has come, or trusts somebody | the head | 4 × `croc_growl_rattle` | 0.16 | 0.95 ± 0.04 | 3-38 | 2 | C# |
| `croc-hiss` | angry: something is near | the head | 2 × `enemy_croc_tense` | 0.099 | 0.92 ± 0.04 | 4-40 | 2 | clip event |
| `croc-roar` | it answers its owner's call; the word to run | the head | 5 × `croc_land_taunt` | 0.61 | 0.95 ± 0.03 | 8-90 | 2 | C# |
| `croc-hurt` | it is hit | the head | 4 × `enemy_croc_hit` | 0.22 | 0.95 ± 0.05 | 4-45 | 2 | clip event |
| `croc-dies` | it falls | the head | 4 × `enemy_croc_die` | 0.21 | 0.92 ± 0.03 | 4-45 | 2 | clip event |
| `croc-snap` | its jaws close on somebody | the creature struck | 2 × `enemy_croc_attack_snap` | 0.47 | 0.95 ± 0.04 | 4-50 | 3 | C# |
| `croc-swim-fast` | swimming fast: each stroke of the tail | the middle of the body | 5 × `croc_whoosh_lucas`, `player_water_swim_dash` | 0.11 | 0.9 ± 0.07 | 4-45 | 6 | clip event |
| `croc-under` | under water: each stroke of the tail | the middle of the body | 6 × `croc_underwater_sprint` | 0.15 | 0.92 ± 0.06 | 4-40 | 4 | clip event |
| `croc-clap` | its jaws clap shut, dry and hard: the teeth | the head | 3 × `prop_bone_hit_big_default` | 0.33 | 0.85 ± 0.04 | 4-50 | 3 | clip event |
| `croc-jaws` | the same: the hollow of its mouth | the head | 3 × `weapon_block_blunt_wood` | 0.18 | 0.7 ± 0.04 | 4-50 | 3 | clip event |
| `croc-catch` | it catches the meat it has tossed: its teeth again, softer | the head | 3 × `weapon_block_blunt_wood` | 0.071 | 0.8 ± 0.04 | 3-30 | 2 | clip event |
| `croc-meal` | somebody lays raw meat down for it on the bank: soft and wet | before its head, on the ground | 5 × `tool_pickaxe_hit_terrain_mud` | 0.14 | 0.8 ± 0.06 | 2-24 | 1 | C# |
| `croc-wet` | it eats: it throws the meat about in its jaws | the head | 5 × `hit_bite_on_flesh` | 0.14 | 0.7 ± 0.06 | 2-26 | 2 | clip event |
| `croc-gulp` | the same: it swallows | the head | 3 × `terrain_mud_bubble_vfx_pop` | 0.42 | 0.75 ± 0.06 | 2-20 | 3 | clip event |
| `croc-growl` | it is about to roll, or strains: a deep rattle | the head | 2 × `croc_growl_rattle` | 0.2 | 0.9 ± 0.04 | 4-45 | 2 | clip event |
| `croc-slide` | its belly over the bank, as it pushes itself off or wrenches at something | the middle of the body | 4 × `croc_mud_layered` | 0.18 | 0.85 ± 0.05 | 3-40 | 2 | clip event |
| `croc-plunge` | it goes into the water, backwards | the middle of the body | 3 × `player_impact_water` | 0.42 | 0.75 ± 0.05 | 4-55 | 1 | clip event |
| `croc-swirl` | it rolls: the water it takes round with it | the middle of the body | 5 × `enemy_lizard_melee_attack_whoosh_underwater` | 0.3 | 0.65 ± 0.05 | 4-45 | 2 | clip event |
| `croc-turns` | over and over in the water: each time round | the middle of the body | 5 × `enemy_lizard_melee_attack_whoosh_underwater` | 0.27 | 0.95 ± 0.05 | 4-45 | 3 | clip event |
| `croc-lurks` | under water with somebody on its back, before the next roll | the head | 4 × `enemy_croc_underwater_lurk_oneshot` | 0.1 | 0.9 ± 0.04 | 3-30 | 2 | clip event |
| `croc-bubbles` | a long breath out under water: it gives up | the head | 3 × `player_water_swim_underwater_sprint` | 0.14 | 1 ± 0.05 | 3-40 | 1 | clip event |
| `croc-bubble` | a little air after a roll; the big bubbles as it gives up | the head | 6 × `Terrain_vfx_bubbles_mud` | 0.13 | 0.7 ± 0.08 | 2-30 | 4 | clip event |
| `croc-gasps` | it has come up: one hard breath | the head | 4 × `enemy_croc_breath` | 0.14 | 0.8 ± 0.05 | 3-34 | 1 | clip event |
| `croc-rises` | it comes up, and the water runs off its back | the middle of the body | 4 × `player_water_jump_out` | 0.19 | 0.8 ± 0.05 | 3-40 | 1 | clip event |
| `dive` | it goes under | the animal | 3 × `enemy_crocodile_big dive_attack_plash` | 0.36 | 1 ± 0.04 | 5-60 | 2 | C# |
| `surface` | it comes up | the animal | 4 × `player_water_jump_out` | 0.39 | 0.85 ± 0.05 | 5-50 | 2 | C# |
| `paddle` | swimming: each stroke, any of the five | the middle of the body | 10 × `player_water_swim_idle` | 0.11 | 0.85 ± 0.1 | 2-22 | 6 | clip event |
| `tread` | afloat on the spot | the middle of the body | 10 × `player_water_swim_idle` | 0.064 | 0.75 ± 0.1 | 1-14 | 4 | clip event |
| `turtle-step` | walk and its hurried walk, stop: one heavy foot | the foot | 5 × `enemy_lizard_huge_footstep` | 0.12 | 0.82 ± 0.06 | 3-40 | 8 | clip event |
| `turtle-ground` | the same: the ground gives under each foot | the foot | 6 × `enemy_ogre_foley` | 0.055 | 0.8 ± 0.08 | 2-20 | 6 | clip event |
| `turtle-land` | it lands | the chest | 3 × `player_pet_yak_bodyfall` | 0.28 | 0.72 ± 0.05 | 4-55 | 3 | clip event |
| `turtle-falls` | it falls in death | the chest | 4 × `enemy_lizard_huge_bodyfall_sand` | 0.26 | 1 ± 0.05 | 4-55 | 3 | clip event |
| `turtle-shell` | a blow on its shell; it lands | the chest | 5 × `prop_shell_big_place`, `prop_shell_big_teardown` | 0.34 | 0.72 ± 0.06 | 3-40 | 3 | clip event |
| `turtle-breath` | it stands: a long breath; it pulls up out of breath | the head | 2 × mounts: mounts\.turtle-breath- | 0.058 | 0.92 ± 0.04 | 1-14 | 2 | clip event |
| `turtle-sigh` | calm: it has come, or trusts somebody | the head | 2 × mounts: mounts\.turtle-breath- | 0.14 | 1 ± 0.04 | 3-32 | 2 | C# |
| `turtle-hiss` | angry: something is near | the head | 2 × mounts: mounts\.turtle-hiss- | 0.16 | 0.95 ± 0.04 | 4-40 | 2 | clip event |
| `turtle-call` | it answers its owner's call; the word to run | the head | 3 × mounts: mounts\.turtle-groan- | 0.48 | 0.8 ± 0.03 | 8-85 | 2 | C# |
| `turtle-hurt` | it is hit | the head | 3 × mounts: mounts\.turtle-groan- | 0.33 | 1 ± 0.05 | 4-45 | 2 | clip event |
| `turtle-dies` | it falls | the head | 3 × mounts: mounts\.turtle-groan- | 0.3 | 0.72 ± 0.03 | 4-45 | 2 | clip event |
| `turtle-swim-fast` | swimming fast: each stroke of the flippers | the middle of the body | 3 × `player_water_swim_dash` | 0.082 | 0.8 ± 0.06 | 4-45 | 6 | clip event |
| `turtle-sleeps` | it sleeps, an island in the water: one slow, deep breath, by which one finds it | the head | 2 × mounts: mounts\.turtle-breath- | 0.1 | 0.78 ± 0.03 | 3-30 | 1 | clip event |
| `turtle-laps` | the same: the water laps at its shell | the middle of the body | 3 × `amb_water_lap` | 0.2 | 0.95 ± 0.05 | 2-24 | 2 | clip event |
| `turtle-bite` | it eats water plants: its beak closes on them | the head | 4 × `mine_plant_juicy` | 0.079 | 0.8 ± 0.06 | 2-18 | 2 | clip event |
| `turtle-tears` | the same: it tears them off | the head | 3 × `harvest_item_algae_underwater` | 0.14 | 0.9 ± 0.05 | 2-22 | 1 | clip event |
| `turtle-chews` | the same: it chews, four times | the head | 4 × `mine_plant_juicy` | 0.044 | 0.65 ± 0.08 | 1-14 | 2 | clip event |
| `turtle-snort` | it wakes, and blows | the head | 3 × `player_pet_yak_idle_snort` | 0.25 | 0.8 ± 0.04 | 3-36 | 1 | clip event |
| `turtle-runs` | the same: it rises, and the water runs off its shell | the middle of the body | 4 × `player_water_jump_out` | 0.15 | 0.7 ± 0.05 | 3-34 | 1 | clip event |
| `turtle-grunt` | it trusts somebody: a low, short word, and it tips its shell for them | the head | 3 × mounts: mounts\.turtle-word- | 0.15 | 0.72 ± 0.03 | 2-26 | 1 | clip event |
| `dragon-step` | on the ground: each hind foot | the foot | 4 × `enemy_vukamama_footstep` | 0.34 | 0.88 ± 0.05 | 12-90 | 6 | clip event |
| `dragon-hand` | on the ground: each wing hand | the wing hand | 4 × `midboss_01_footstep` | 0.23 | 0.85 ± 0.05 | 10-70 | 6 | clip event |
| `dragon-touch` | her feet take her weight as she comes down softly | the middle of the body | 3 × `enemy_fog_dragon_land_hard` | 0.91 | 0.92 ± 0.04 | 15-110 | 2 | clip event |
| `dragon-sinks` | her breast comes down to the ground | the chest | 4 × `enemy_lizard_huge_bodyfall_sand` | 0.17 | 0.75 ± 0.04 | 10-60 | 2 | clip event |
| `dragon-roost-hand` | she puts a hand into the straw | the wing hand | 2 × dragon: dragon\.roost-hand- | 0.23 | 1 ± 0 | 5-27 | 4 | clip event |
| `dragon-roost-settle` | she sinks onto her breast | the chest | 1 × dragon: dragon\.roost-settle\Z | 0.3 | 1 ± 0 | 5-27 | 3 | clip event |
| `dragon-roost-lift` | she pushes herself up | the chest | 1 × dragon: dragon\.roost-lift\Z | 0.19 | 1 ± 0 | 5-27 | 3 | clip event |
| `dragon-roost-chin` | her chin settles beside her hand | the head | 2 × dragon: dragon\.roost-hand- | 0.085 | 1 ± 0 | 5-27 | 3 | clip event |
| `dragon-roost-in` | in her sleep, while her ribs rise | her mouth | 3 × dragon: dragon\.roost-in- | 0.088 | 1 ± 0 | 5-27 | 3 | clip event |
| `dragon-roost-out` | asleep she breathes out, sometimes with a low rumble | her mouth | 3 × dragon: dragon\.roost-out- | 0.135 | 1 ± 0 | 5-27 | 3 | clip event |
| `dragon-roost-nose` | awake she breathes through her nose | her mouth | 3 × dragon: dragon\.roost-nose-[123]\Z | 0.085 | 1 ± 0 | 5-27 | 3 | clip event and C# |
| `dragon-roost-murmur` | one breath in four can carry a growl | her mouth | 4 × dragon: dragon\.roost-nose- | 0.11 | 1 ± 0 | 5-27 | 3 | clip event and C# |
| `dragon-roost-yawn` | she sighs as she falls asleep and yawns on waking | her mouth | 1 × dragon: dragon\.roost-yawn\Z | 0.3 | 1 ± 0 | 5-27 | 3 | clip event |
| `dragon-roost-lap` | she laps at the water | her mouth | 3 × dragon: dragon\.roost-lap- | 0.065 | 1 ± 0 | 5-27 | 4 | clip event |
| `dragon-roost-bite` | she takes a mouthful from the trough | her mouth | 3 × dragon: dragon\.roost-bite- | 0.038 | 1 ± 0 | 5-27 | 3 | clip event |
| `dragon-roost-swallow` | she lifts her head and swallows | her throat | 1 × dragon: dragon\.roost-swallow\Z | 0.08 | 1 ± 0 | 5-27 | 3 | clip event |
| `dragon-swing` | her wing sweeps over the ground: a rush that grows until it is there | the wing's hand | 2 × dragon: dragon\.swings- | 0.8 | 1 ± 0.03 | 15-95 | 2 | clip event |
| `dragon-lays` | the wing slaps down on the ground at the end of it, and both of them after her gust | the wing's hand | 3 × `enemy_fog_dragon_flap` | 0.5 | 0.66 ± 0.04 | 12-80 | 3 | clip event |
| `dragon-slam` | both her hands strike the ground at once: one deep thump | the chest | 2 × `enemy_ogre_slam_impact` | 0.62 | 0.66 ± 0.03 | 20-140 | 2 | clip event |
| `dragon-spits` | a gob of fire leaves her throat | her mouth | 3 × dragon: dragon\.spits- | 1 | 1 ± 0.04 | 20-120 | 3 | clip event |
| `dragon-gust` | the wind of both her wings strikes, a moment before the wings do | the chest | 3 × `enemy_fog_dragon_lift_off` | 1 | 0.95 ± 0.03 | 20-130 | 1 | clip event |
| `dragon-coughs` | struck in the throat she chokes on her fire: one deep cough | her head | 2 × dragon: dragon\.coughs- | 0.9 | 1 ± 0.03 | 20-120 | 1 | clip event |
| `dragon-breathes` | she lies beaten and still breathes: a long breath, and silence after it | her mouth | 2 × dragon: dragon\.breaths-[12]\Z | 0.5 | 1 ± 0.07 | 6-42 | 1 | clip event |
| `dragon-breathes-short` | the same, every other one: a short breath | her mouth | 2 × dragon: dragon\.breaths-[34]\Z | 0.42 | 1 ± 0.09 | 6-42 | 1 | clip event |
| `dragon-jaws` | her jaws clap shut in a bite: the hollow of her mouth, low and hard | her mouth | 3 × `weapon_block_blunt_wood` | 0.58 | 0.55 ± 0.04 | 10-70 | 2 | clip event |
| `dragon-teeth` | the same moment: her teeth | her mouth | 3 × `prop_bone_hit_big_default` | 0.45 | 0.5 ± 0.04 | 8-55 | 2 | clip event |
| `dragon-tail` | her tail has come down after a lash, and drags over the earth | the tail | 2 × dragon: dragon\.scrapes- | 0.6 | 1 ± 0.05 | 10-75 | 1 | clip event |
| `trap-core` | the core bursts: glass, and a deep crack in it | the nearer post | 5 × `enemy_lizard_huge_attack_obsidian_shatter` | 0.71 | 0.92 ± 0.04 | 15-120 | 1 | clip event |
| `trap-post` | a post snaps back as it is let go, and the rope tears out of its wheel | the head of the post | 4 × `enemy_scavenger_crossbow_shot` | 0.4 | 0.55 ± 0.04 | 12-100 | 2 | clip event |
| `trap-wheel` | its wheel runs | the head of the post | 2 × `trap_spike_move` | 0.55 | 0.8 ± 0.05 | 8-60 | 2 | clip event |
| `trap-net` | the net strikes her, ropes and iron; it bursts: its iron | her back | 6 × `teardown_building_metal_large` | 0.65 | 0.8 ± 0.05 | 15-120 | 2 | clip event |
| `trap-net-weight` | the net strikes her, or the ground: how heavy it is | her back | 4 × `place_building_metal_big` | 0.86 | 0.75 ± 0.04 | 15-120 | 2 | clip event |
| `trap-bar` | a bar of the net drives into the ground: a deep blow | the bar | 6 × `weapon_blunt_hit_hard_metal` | 0.17 | 0.8 ± 0.08 | 10-90 | 6 | clip event |
| `trap-bar-ring` | the next one: it rings | the bar | 4 × `shield_metal_medium_hit` | 0.2 | 0.7 ± 0.08 | 10-90 | 6 | clip event |
| `trap-scrap` | another: it rattles; a strip or rag of the net lands with its bars | the bar | 5 × `prop_metal_large` | 0.33 | 0.78 ± 0.08 | 10-90 | 6 | clip event |
| `trap-hem` | the hem slaps down, or a rag | the hem | 4 × `enemy_fog_tentacle_slam` | 0.47 | 0.8 ± 0.05 | 10-90 | 4 | clip event |
| `trap-creak` | she heaves, and the ropes creak | the chest | 6 × `cage_rope_stress` | 1 | 0.65 ± 0.05 | 12-70 | 2 | clip event |
| `trap-creak-deep` | the same, as they are tightest: the wood of it | the chest | 5 × `IO_ladder_creak` | 0.6 | 0.55 ± 0.05 | 12-80 | 2 | clip event |
| `trap-rope` | a rope gives | the rope | 4 × `enemy_scavenger_whip_crack` | 0.4 | 0.7 ± 0.08 | 12-100 | 6 | clip event |
| `trap-earth` | a bar is torn out of the ground | the bar | 5 × `terrain_teardown_sand_big` | 0.48 | 0.8 ± 0.06 | 8-60 | 4 | clip event |
| `trap-tears` | thick ropes tear, strand by strand | the rent | 3 × `block_straw_roof_teardown_big` | 0.83 | 0.7 ± 0.05 | 12-100 | 3 | clip event |
| `trap-bursts` | all of it bursts, as she tears loose: the blow under it | her back | 3 × `enemy_scav_deepforest_earthcracker` | 0.73 | 0.95 ± 0.03 | 20-120 | 2 | clip event |
| `trap-bursts-ropes` | the same, and as it comes off a beaten one: the ropes | her back | 3 × `prop_wood_destruction_large` | 0.73 | 0.8 ± 0.05 | 20-120 | 2 | clip event |
| `l1-chord` | Oathlight Barding: in place of `whinny` | the horse | 1 × `loot_item_Material_T7_Celesthium_Bar` | 0.34 | 1 ± 0 | 4-50 | 3 | C# |
| `l1-chord-3` | Oathlight Barding: in place of `whinny` | the horse | 1 × `loot_item_Material_T7_Celesthium_Bar` | 0.22 | 1.26 ± 0 | 4-50 | 3 | C# |
| `l1-chord-5` | Oathlight Barding: in place of `whinny` | the horse | 1 × `loot_item_Material_T7_Celesthium_Bar` | 0.18 | 1.5 ± 0 | 4-50 | 3 | C# |
| `l1-choir` | Oathlight Barding: from 8 m/s on, in full at 11 | the listener | 1 × `amb_loop_sphere_bell_drone` | 0.12 | 1 ± 0 | everywhere | 2 | C# |
| `l2-hum` | Spellbound Barding: from 0.5 m/s on, in full at 7 | the listener | 1 × `ancient_contruct_hoverpad_loop` | 0.1 | 1 ± 0 | everywhere | 2 | C# |
| `l2-ring` | Spellbound Barding: from 5.5 m/s on, in full at 11 | the listener | 1 × `amb_loop_magic_bells` | 0.2 | 1 ± 0 | everywhere | 2 | C# |
| `l2-chord` | Spellbound Barding: it comes | the horse | 3 × `loot_item_collectable_crystal` | 0.4 | 0.8 ± 0.04 | 4-60 | 3 | C# |
| `l2-open` | Spellbound Barding: in place of `stirrup` | the horse | 1 × `sfx_ui_book_open` | 0.4 | 1 ± 0.03 | 1-18 | 3 | C# |
| `l2-leaf` | Spellbound Barding: it pulls up from a gallop | the horse | 5 × `loot_book` | 0.34 | 1 ± 0.06 | 1-20 | 3 | C# |
| `l2-crack` | Spellbound Barding: it kicks | the horse | 4 × `arrow_impact_cairncrystal` | 0.45 | 0.9 ± 0.06 | 3-45 | 3 | C# |
| `l3-mantle` | Hushblade Barding: from 4 m/s on, in full at 10 | the listener | 1 × `tool_glider_glide_loop` | 0.14 | 1.2 ± 0 | everywhere | 2 | C# |
| `l3-come` | Hushblade Barding: in place of `whinny` | the horse | 3 × `enemy_fogger_banshee_cloth` | 0.4 | 1 ± 0.05 | 3-30 | 3 | C# |
| `l3-up` | Hushblade Barding: in place of `stirrup` | the horse | 4 × `player_cloth_move` | 0.55 | 1 ± 0.05 | 1-12 | 3 | C# |
| `l3-seat` | Hushblade Barding: in place of `mount` | the horse | 1 × `sfx_ui_item_fog_cloth_armor_chest_unequip` | 0.22 | 0.9 ± 0.04 | 1-12 | 3 | C# |
| `l3-down` | Hushblade Barding: in place of `dismount` | the horse | 2 × `player_cloth_move` | 0.55 | 1 ± 0.05 | 1-12 | 3 | C# |
| `l3-knife` | Hushblade Barding: it kicks | the horse | 3 × `npc_huntress_knife_sheath` | 0.5 | 1 ± 0.05 | 2-25 | 3 | C# |
| `l4-whisper` | Shroudgrown Barding: in place of `whinny` | the horse | 3 × `amb_grave_whisper` | 0.45 | 1 ± 0.04 | 6-90 | 3 | C# |
| `l4-roots` | Shroudgrown Barding: it comes | the horse | 4 × `spell_root_sprout_cast_heavy` | 0.16 | 0.85 ± 0.05 | 4-50 | 3 | C# |
| `l4-breath` | Shroudgrown Barding: in place of `breath-heavy` | the horse | 4 × `enemy_fogger_monstrosity_breath` | 0.3 | 0.85 ± 0.05 | 2-22 | 3 | C# |
| `l4-creak` | Shroudgrown Barding: in place of `mount` | the horse | 2 × `amb_wood_creaks_medium` | 0.5 | 1 ± 0.06 | 1-18 | 3 | C# |
| `l4-lantern` | Shroudgrown Barding: it rears | the horse | 2 × `NPC_collector_lantern_Wave` | 0.9 | 0.95 ± 0.04 | 2-25 | 3 | C# |
| `l4-wind` | Shroudgrown Barding: from 5 m/s on, in full at 11 | the listener | 1 × `amb_loop_wind_creaking_trees` | 0.35 | 1 ± 0 | everywhere | 2 | C# |

## Levels

They follow the game's own cues: a step of its yak plays at 0.02-0.25, a running deer at 0.05-0.08, the player's plate armour at 0.03. A cue
with a place in the world arrives at the riding camera about 11 dB quieter than one of the player's own (2D) cues of the same volume, so gear
here has higher numbers than the player's. The player's volume setting multiplies all of them.

## When a clip's sound starts

The game's takes strike some hundredths of a second after they start. `art/sound/events.py` starts each that much before its hoof lands.
A clip that is new or longer needs nothing here: run `art/anim/write_recipe.py`. It sounds like the gait, jump, landing or stop it is named
after; any other clip gets its hooves and the moments that `models/footfalls.json` has for it. `python3 -I art/sound/test_events.py` checks the rule.
A beat of the wings is heard when they press hardest on the air (`models/wingbeats.json`, by `art/pegasus/anim/write_beats.py`); which clip has which beat stands in `WINGS`.
Of clips that the graph blends only the one that is at least half there is heard, and a clip that is on its way out until then. So a beat of the boost can fall right
before the strong beat for a key; the mod silences it on each screen (`LiveBeats` in `src/AirBursts.cs`, needs `Audio.OnGameSound` of Kiln 0.2.0-dev.33.28).

## Where the voice comes from

[CREDITS.md](../CREDITS.md) names the recordings, `art/sound/voice.py` every cut.

## The ground

These are hooves, paws and claws on soft ground everywhere: a clip's event cannot tell what the horse stands on. There is no stone or wood set.
