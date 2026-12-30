#!/usr/bin/env python3
"""The one table of the sound cues: the horse's here, those of the other animals and the dragon's feet in animals.py. Run after voice.py:

    python3 -I art/sound/cues.py

It writes the soundcook steps into assets/cook.json (the other tools' steps stay as they are), the sound list docs/SOUNDS.md and the
sound part of CREDITS.md, then the clips' sound events (events.py). A cue's takes are the horse's own voice (audio/, voice.py), the bell struck
by bell.py, the finished files of audio/dragon/ (one of them made out of another by lastcall.py), audio/mounts/ (the turtle, the wild leopard and the fox) and audio/dive/ (Orbital Strike's, out of our mod More Spells) and audio/music/ (music.py brings its pieces in), which nothing changes here, or
recordings the game itself has: those are named by their GUID (game.json), so nothing of the game is in this repository or the package.
The legendary armours bring their own cues: "sounds" in art/armour/l*.effects.json.
"""
import json
import re
from pathlib import Path
from typing import NamedTuple

import sys
sys.path.insert(0, str(Path(__file__).resolve().parent))
import animals  # noqa: E402
import bell  # noqa: E402
import events  # noqa: E402
import music  # noqa: E402
import voice  # noqa: E402

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
NAMESPACE = "708fcb13-886f-5dac-899b-604966a7c2ee"  # uuid5(Kiln's namespace, "kiln-warhorse:sounds"); never change it

VOICE, BELL, DRAGON, MOUNTS, DIVE, MUSIC, GAME = "voice", "bell", "dragon", animals.OWN, "dive", "music", animals.GAME
# the files of audio/dragon/ and audio/mounts/: a take is called dragon.<file>, mounts.<file>
FILES = {f"{kind}.{f.stem}": f"{kind}/{f.stem}" for kind in (DRAGON, MOUNTS) for f in sorted((ROOT / "audio" / kind).glob("*.wav"))}
# the files of audio/dive/, byte for byte those of More Spells: long ones as FLAC, and the two that are heard without a place in the world in stereo
STRIKE = {f"{DIVE}.{f.stem}": f for f in sorted((ROOT / "audio" / DIVE).iterdir())}
# the files of audio/music/: the pieces that src/Music/score.json names; none of them there: no cues either, and the game's own music plays on
PIECES = {f"{MUSIC}.{name}": f for name, f in music.there().items()}
IN_STEREO = {f"{DIVE}.blow", f"{DIVE}.front", *PIECES}
TAKES = {t: t for t in (*voice.TAKES, *bell.TAKES)} | FILES | {t: f"{t.split('.')[0]}/{f.stem}" for t, f in (STRIKE | PIECES).items()}  # take: its file in audio/
CLIP, CODE = "clip event", "C#"
WAITS = "nobody yet: it waits for its animation in the game"


class Cue(NamedTuple):
    kind: str           # VOICE, BELL, DRAGON and MOUNTS: takes of audio/; GAME: takes of game.json
    takes: str          # a regex over their names
    volume: float       # linear, as the game's own cues
    pitch: float        # playback speed
    vary: float         # pitch +-
    near: float         # metres: full volume up to here ...
    far: float          # ... and silent from here
    at_once: int        # this many of the cue at one time, for all horses together
    who: str
    where: str
    when: str
    loops: bool = False # it goes on until the code ends it; with far = 0 without a place in the world: in the ears of who hears it


YAK, DEER, BRUSH = "player_pet_yak_footstep_", "animal_deer_galopp_", "animal_deer_footstep_"
BONES, CHAINS, BLADES = "enemy_skeleton_armor_foley_", "enemy_fogger_berseker_foley_chains_", "block_blade_blade_"
LEATHER, PLATE = "npc_huntress_leather_foley_", "player_foley_armour_plate_"
FLAP, FEATHERS = "enemy_fog_dragon_flap_", "enemy_vulture_wing_"
CUES = {
    # Weight is a yak's hoof, the brushed grass a deer's. In the faster gaits the fore hooves carry the weight and the hind hooves the grass.
    "hoof-walk": Cue(GAME, YAK, 0.055, 1.06, 0.08, 2, 25, 8, CLIP, "the hoof", "walk, backing, side steps and turns: hind hooves"),
    "hoof-walk-heavy": Cue(GAME, YAK, 0.080, 0.94, 0.08, 2, 27, 8, CLIP, "the hoof", "the same gaits: fore hooves"),
    "hoof-grass": Cue(GAME, BRUSH, 0.085, 0.86, 0.09, 1, 18, 8, CLIP, "the hoof", "the same gaits: the grass under each hoof"),
    "hoof-trot": Cue(GAME, DEER, 0.115, 0.95, 0.08, 2, 32, 8, CLIP, "the hoof", "trot: hind hooves"),
    "hoof-trot-heavy": Cue(GAME, YAK, 0.115, 0.92, 0.08, 2, 34, 8, CLIP, "the hoof", "trot: fore hooves"),
    "hoof-canter": Cue(GAME, DEER, 0.140, 0.90, 0.08, 3, 40, 8, CLIP, "the hoof", "canter: hind hooves"),
    "hoof-canter-heavy": Cue(GAME, YAK, 0.140, 0.88, 0.08, 3, 42, 8, CLIP, "the hoof", "canter: fore hooves"),
    "hoof-gallop": Cue(GAME, DEER, 0.150, 0.90, 0.08, 3, 50, 8, CLIP, "the hoof", "gallop: hind hooves; the jump's push-off"),
    "hoof-gallop-heavy": Cue(GAME, YAK, 0.160, 0.86, 0.08, 3, 55, 8, CLIP, "the hoof", "gallop: fore hooves"),
    "tack-walk": Cue(GAME, LEATHER, 0.30, 0.95, 0.08, 1, 14, 4, CLIP, "the saddle (`seat`)", "walk: leather, once a stride"),
    "tack-trot": Cue(GAME, PLATE, 0.090, 0.92, 0.08, 1, 16, 4, CLIP, "the saddle (`seat`)", "trot: the plates, once a stride"),
    "tack-canter": Cue(GAME, PLATE, 0.110, 0.90, 0.08, 1, 20, 4, CLIP, "the saddle (`seat`)", "canter: the plates, once a stride; pulling up"),
    "tack-gallop": Cue(GAME, PLATE, 0.135, 0.86, 0.08, 1, 22, 4, CLIP, "the saddle (`seat`)", "gallop: the plates, once a stride; landing, the fall in death"),
    "tack-shift": Cue(GAME, LEATHER, 0.55, 0.90, 0.08, 1, 12, 3, "clip event, C#", "the saddle (`seat`); the horse", "a shift of weight; a foot in the stirrup; leaving the seat"),
    # An animal that wears nothing, a pegasus without an armour or a wild one, has none of the "tack-" cues: the player's screen turns all of them down there (src/Sounds).
    # A tamed horse in plain tack wears no plates. The player's screen plays these where a clip starts the plates' cue of the same gait, which it turns down (src/Sounds).
    # As loud as those: the loudest twentieth of a second of the leather's takes lies 10 dB under that of the plates'.
    "leather-trot": Cue(GAME, LEATHER, 0.30, 0.94, 0.08, 1, 16, 4, CODE, "the saddle (`seat`)", "trot, in plain tack: leather in place of the plates"),
    "leather-canter": Cue(GAME, LEATHER, 0.35, 0.92, 0.08, 1, 20, 4, CODE, "the saddle (`seat`)", "canter, in plain tack: the same"),
    "leather-gallop": Cue(GAME, LEATHER, 0.42, 0.90, 0.08, 1, 22, 4, CODE, "the saddle (`seat`)", "gallop, in plain tack: the same"),
    "stirrup": Cue(GAME, PLATE, 0.070, 1.15, 0.08, 1, 12, 3, CODE, "the horse", "the iron, as a foot goes into it"),
    "mount": Cue(GAME, "sfx_ui_item_fog_leather_armor_", 0.30, 0.96, 0.05, 1, 18, 3, CODE, "the horse", "the rider sits down in the saddle"),
    "boots": Cue(GAME, "FS_grass_boots_walk_", 0.15, 1.00, 0.08, 1, 15, 4, CODE, "the rider", "each step of the walk up to the stirrup"),
    "dismount": Cue(GAME, "player_land_grassland_soft_", 0.34, 1.00, 0.05, 1, 18, 3, CODE, "the rider", "both boots land on the ground"),
    "land": Cue(GAME, "enemy_ogre_fs_walk_", 0.26, 0.90, 0.07, 3, 45, 3, CLIP, "the chest", "touching down after a jump or fall"),
    "rear-stomp": Cue(GAME, "player_heavy_attack_2h_ground_impact_", 0.30, 0.92, 0.06, 3, 45, 3, CLIP, "the fore hoof", "the fore hooves come down after rearing"),
    "bodyfall": Cue(GAME, "enemy_heavy_bodyfall_", 0.29, 0.94, 0.05, 3, 40, 3, CLIP, "the chest", "the armoured body hits the ground"),
    "hoof-hit": Cue(GAME, "hit_kick_on_armor_", 0.45, 0.94, 0.08, 3, 50, 4, CODE, "the creature struck", "a kick or a rearing blow lands"),
    "trample-hit": Cue(GAME, "weapon_blunt_hit_on_armor_flesh_", 0.36, 0.96, 0.08, 3, 50, 4, CODE, "the creature struck", "the horse tramples something"),
    "breath": Cue(VOICE, "blow", 0.075, 0.82, 0.06, 1, 12, 3, CLIP, "the muzzle (`nose_L`)", "standing and grazing: a quiet breath"),
    "breath-heavy": Cue(VOICE, "blow", 0.20, 0.90, 0.05, 2, 22, 3, CODE, "the horse", "it pulls up after four seconds or more of gallop"),
    "snort": Cue(VOICE, "blow", 0.24, 0.97, 0.05, 2, 28, 3, "clip event, C#", "the muzzle (`nose_L`)", "looking around, on the alert; after a long gallop (C#, from the horse)"),
    "whinny": Cue(VOICE, "whinny", 0.60, 0.92, 0.03, 6, 90, 2, CODE, "the horse", "called, and coming: the answer to the horn, or to a call without it"),
    "nicker": Cue(VOICE, "nicker", 0.26, 0.94, 0.04, 2, 28, 3, CODE, "the horse", "it has come and stands by its owner, somebody has sat up or got off, or it was helped up; never while it whinnies or blows"),
    "squeal": Cue(VOICE, "squeal", 0.36, 0.86, 0.05, 5, 60, 2, CLIP, "the head (`skull`)", "rearing"),
    "pain": Cue(VOICE, "pain", 0.32, 0.86, 0.05, 4, 45, 2, CLIP, "the head (`skull`)", "it is hit"),
    "kick-grunt": Cue(VOICE, "huff", 0.18, 0.92, 0.06, 2, 25, 2, CLIP, "the head (`skull`)", "winding up a kick: a short hard breath"),
    # A wild horse under its first rider. Each of the four was chosen out of two.
    "buck-land": Cue(GAME, "player_pet_yak_bodyfall_0[13]$", 0.30, 0.98, 0.04, 3, 45, 3, CLIP, "the chest", "bucking: it comes down on its fore hooves"),
    "buck-grunt": Cue(VOICE, "huff.2", 0.34, 0.80, 0.04, 3, 40, 2, CLIP, "the head (`skull`)", "bucking: it throws up its hindquarters"),
    "buck-squeal": Cue(VOICE, "shriek", 0.36, 0.72, 0.03, 5, 60, 2, CLIP, "the head (`skull`)", "bucking: it goes up on its hind legs"),
    "rider-thud": Cue(GAME, "enemy_scavenger_die_bodyfall_0[12]$", 0.34, 1.00, 0.04, 3, 40, 3, CODE, "the rider", "a wild horse has thrown them, and they land in the grass"),
    "jump-effort": Cue(VOICE, "huff", 0.16, 0.96, 0.06, 2, 25, 2, CLIP, "the head (`skull`)", "the push-off of a jump: the same"),
    "death-groan": Cue(VOICE, "blow", 0.28, 0.66, 0.03, 3, 35, 2, CLIP, "the head (`skull`)", "it falls: a long breath out"),
    # What two of the armours let one hear, on each player's own game, by what the horse's clips say (src/Sounds/ArmorSounds.cs).
    "bell-cracked": Cue(BELL, "bell", 0.20, 1.00, 0.04, 3, 45, 4, CODE, "the horse", "tier 2: about once a second at a gallop, softer at a trot and canter; hard as it lands, kicks or comes down"),
    "armor-scales": Cue(GAME, BONES, 0.070, 1.20, 0.08, 1, 20, 4, CODE, "the horse", "tier 4: the scales slide, once a stride at a canter and gallop, softly at a trot"),
    "armor-scales-long": Cue(GAME, CHAINS, 0.110, 0.95, 0.06, 2, 28, 2, CODE, "the horse", "tier 4: all of them at once, as it rears"),
    "armor-swords": Cue(GAME, BLADES, 0.050, 0.70, 0.05, 1, 18, 2, CODE, "the horse", "tier 4: a sword in its back shivers, now and then at a gallop, always as it lands or kicks"),
    # Two layers, turned up and down with the speed (src/AirRush.cs). The first is the very wind the game plays while a player glides, there at 0.22.
    "air-rush": Cue(GAME, "tool_glider_glide_loop", 0.60, 1.00, 0.0, 0, 0, 2, CODE, "the listener", "flying: the deep wind, from 5 m/s on, in full at 45", True),
    "air-roar": Cue(GAME, "amb_loop_wind_strong_forest_night", 0.45, 1.20, 0.0, 0, 0, 2, CODE, "the listener", "flying: the bright wind on top of it, from 17 m/s on; a gust with every hard beat and in a roll", True),
    "war-horn-a": Cue(GAME, "scavenger_mage_horn_blow_01", 0.62, 0.92, 0.0, 15, 250, 4, CODE, "the player blowing it", "the war horn: one long blast"),
    # A beat of the wings is two layers that begin together: a fog dragon's for the weight, and seven decibels under it a vulture's for the feathers.
    "wing-beat": Cue(GAME, FLAP, 0.291, 0.95, 0.05, 3, 55, 8, CLIP, "the middle of the body", "flying: a beat of the steady flap, and of a landing"),
    "wing-beat-feathers": Cue(GAME, FEATHERS, 0.129, 0.80, 0.04, 3, 55, 8, CLIP, "the middle of the body", "the same beat: the feathers"),
    "wing-strong": Cue(GAME, FLAP, 0.581, 0.95, 0.05, 3, 55, 4, CLIP, "the middle of the body", "flying: the strong beat upward, off the ground or out of the water"),
    "wing-strong-feathers": Cue(GAME, FEATHERS, 0.257, 0.80, 0.04, 3, 55, 4, CLIP, "the middle of the body", "the same beat: the feathers"),
    "wing-hard": Cue(GAME, FLAP, 0.412, 0.95, 0.05, 3, 55, 8, "clip event, C#", "the middle of the body", "flying: a beat of the hard flap; once more (C#) with the first stroke of a boost, which is the louder for it"),
    "wing-hard-feathers": Cue(GAME, FEATHERS, 0.182, 0.80, 0.04, 3, 55, 8, "clip event, C#", "the middle of the body", "the same beat: the feathers; once more (C#) with the first stroke of a boost"),
    "wing-hover": Cue(GAME, FLAP, 0.260, 0.95, 0.05, 3, 55, 8, CLIP, "the middle of the body", "flying: a beat on the spot"),
    "wing-hover-feathers": Cue(GAME, FEATHERS, 0.115, 0.80, 0.04, 3, 55, 8, CLIP, "the middle of the body", "the same beat: the feathers"),
    "wing-glide": Cue(GAME, "enemy_fog_dragon_glide_", 0.298, 0.90, 0.05, 3, 55, 4, CLIP, "the middle of the body", "flying: the air along the still wings, a slow swell"),
    # The wild dragon. The files are about equally loud, so these numbers are what is loud on a visit: the fire's lighting, its strike and the landing first, the wings well under them.
    # Lighting, burning and going out are one breath cut in three: the same volume and pitch, and none of them varies.
    "dragon-roar": Cue(DRAGON, r"dragon\.roar\Z", 0.80, 1.00, 0.02, 50, 150, 2, CODE, "above", "the dragon comes, and warns whom it has chosen"),
    "dragon-tips": Cue(DRAGON, r"dragon\.tips-", 0.50, 1.00, 0.04, 50, 150, 2, CODE, "above", "the dragon tips over into its dive"),
    "dragon-fire-start": Cue(DRAGON, r"dragon\.fire-start-", 1.00, 1.00, 0.0, 50, 150, 2, CODE, "the dragon", "the first flame leaves its mouth"),
    "dragon-fire": Cue(DRAGON, r"dragon\.fire-loop\Z", 1.00, 1.00, 0.0, 50, 150, 2, CODE, "the dragon", "under it from 0.35 s on: as long as it breathes fire", True),
    "dragon-fire-end": Cue(DRAGON, r"dragon\.fire-end\Z", 1.00, 1.00, 0.0, 50, 150, 2, CODE, "the dragon's mouth", "the last flame leaves its mouth"),
    "dragon-passes": Cue(DRAGON, r"dragon\.passes-", 0.60, 1.00, 0.04, 50, 150, 2, CODE, "the dragon's mouth", "it rushes past, right after its fire or without any"),
    "dragon-beat": Cue(DRAGON, r"dragon\.beat-", 0.30, 1.00, 0.04, 50, 150, 4, CODE, "above", "each time its wings push hardest"),
    "dragon-pain": Cue(DRAGON, r"dragon\.pain-", 0.60, 1.00, 0.04, 50, 150, 2, CODE, "above", "a hard blow hits it"),
    # The only warning a hunter gets: at full strength to beyond where she can hear one run (45 m, HuntNumbers.RunHeard), and she growls with her mouth shut, so mostly below 200 Hz.
    "dragon-growl": Cue(DRAGON, r"dragon\.growl-", 1.00, 1.00, 0.02, 60, 150, 2, CODE, "the dragon", "she eats, and has half noticed a hunter"),
    "dragon-burst": Cue(DRAGON, r"dragon\.burst-", 1.00, 1.00, 0.04, 15, 75, 2, CODE, "the burning ground", "its fire strikes the ground"),
    # Her fight on the ground: what no clip of hers can say, for it goes by who is where (src/Dragon/Show/SpitHeard.cs, DragonFeels.cs) or by what she means to do (HuntMind.Begins). The rest is in animals.py (HERS).
    "dragon-spat": Cue(GAME, r"midboss_01_attack_breath_impact_0[123]\Z", 0.95, 0.80, 0.04, 18, 120, 4, CODE, "where it comes down", "what she has spat bursts; the one that comes down nearest leads, with dragon-burst under it, the others are softer"),
    "dragon-spat-far": Cue(DRAGON, r"dragon\.booms-", 1.00, 1.00, 0.06, 18, 120, 4, CODE, "where it comes down", "the same from more than 18 m away: only what is dull in it gets that far"),
    "dragon-slap": Cue(GAME, r"enemy_fog_dragon_flap_0[247]\Z", 1.00, 0.72, 0.03, 15, 90, 2, CODE, "whoever it strikes", "her wing or her tail has struck this player: a low slap"),
    "dragon-snarl": Cue(DRAGON, r"dragon\.snarls-", 0.80, 1.00, 0.05, 20, 110, 2, CODE, "the dragon", "she draws back for a quick blow: a bite, a claw, a kick"),
    "dragon-draws": Cue(DRAGON, r"dragon\.snarls-", 1.00, 0.80, 0.04, 25, 130, 2, CODE, "the dragon", "she draws herself up for a heavy one: a slam, a leap, a lash, a gust, her fire"),
    "dragon-beat-skin": Cue(DRAGON, r"dragon\.flex-", 0.30, 1.00, 0.06, 6, 45, 4, CODE, "above", "a beat of her wings close by: their skin flexes"),
    "dragon-thrown": Cue(GAME, r"enemy_ogre_fs_walk_0[1-46-9]\Z", 0.85, 0.80, 0.05, 6, 55, 4, CODE, "whoever she has thrown", "they come down on the ground"),
    "dragon-grass": Cue(DRAGON, r"dragon\.grass\Z", 0.45, 1.00, 0.0, 5, 45, 2, CODE, "the burning ground", "from then on until the ground has burnt out", True),
    "dragon-dies": Cue(DRAGON, r"dragon\.dies\Z", 0.90, 1.00, 0.02, 50, 150, 2, CODE, "above", "the last blow: its last call"),
    "dragon-lands": Cue(DRAGON, r"dragon\.lands-", 1.00, 1.00, 0.03, 20, 100, 2, CODE, "the ground", "its body strikes the ground"),
    # Where the fire of a tamed one comes down (src/Dragon/Own/FireHeard.cs). Its rider has to hear the blow from 80 m up, so it is at full strength to 60 m.
    "dragon-blow": Cue(GAME, r"IO_tnt_explosion_0[1-5]\Z", 1.00, 0.95, 0.04, 60, 200, 2, CODE, "where its fire comes down", "a tamed one's fire strikes the ground or a wall"),
    "dragon-wall": Cue(GAME, r"midboss_01_pillar_destruction_0[1-3]\Z", 0.90, 1.00, 0.05, 60, 200, 2, CODE, "the wall", "a wall gives way to it, twice a second at most"),
    "dragon-crackle": Cue(GAME, r"fire_loop_small_05\Z", 0.70, 1.00, 0.0, 10, 70, 4, CODE, "the burning ground", "what a tamed one's fire has left burning, one for every 18 m of it", True),
    # What comes back of her wind as she flies low (src/Dragon/Own/OwnWash.cs): a rumble without a tone, 97 % of it under 80 Hz as it is, and the hiss of a waterfall. For everybody near by, from where she is.
    "dragon-low-ground": Cue(GAME, "amb_loop_sphere_dark_rumble_01", 0.75, 1.30, 0.0, 30, 110, 2, CODE, "the dragon", "she flies low over the ground: it rumbles, the louder the lower and the faster", True),
    "dragon-low-water": Cue(GAME, "amb_waterfall_medium_loop_close", 0.38, 0.92, 0.0, 30, 110, 2, CODE, "the dragon", "she flies low over the water: it hisses", True),
    # The harpoon throwers at the posts and their chains (src/Dragon/Show/HarpoonShow.cs says when; the table in out/dragon/chains/CHAINS.md). As loud to one another as in the scene they were mixed for. The two
    # chains that burst one after the other have a take each, and how loud each of them is is said by the code: so nothing is left to the dice there.
    "harpoon-wakes": Cue(DRAGON, r"dragon\.harpoon-wakes-", 0.55, 1.00, 0.03, 10, 60, 2, CODE, "the thrower", "a harpoon thrower throws off its cover as she takes to the air"),
    "harpoon-winds": Cue(DRAGON, r"dragon\.harpoon-winds-", 0.55, 1.00, 0.03, 6, 40, 2, CODE, "the thrower", "somebody winds it"),
    "harpoon-shoots": Cue(DRAGON, r"dragon\.harpoon-shoots-", 0.93, 1.00, 0.03, 20, 120, 2, CODE, "the thrower", "the shot; whoever shoots hears it at the click"),
    "harpoon-runs": Cue(DRAGON, r"dragon\.harpoon-runs-", 0.44, 1.00, 0.03, 10, 60, 2, CODE, "the thrower", "the chain runs out behind the bolt; it stops as that is home"),
    "harpoon-hits": Cue(DRAGON, r"dragon\.harpoon-hits-", 0.83, 1.00, 0.03, 30, 150, 2, CODE, "the place on her", "the bolt is home"),
    "harpoon-tight": Cue(DRAGON, r"dragon\.harpoon-tight-", 0.97, 1.00, 0.02, 25, 150, 2, CODE, "the foot of the post", "a fifth of a second later: the chain is tight"),
    "harpoon-strains": Cue(DRAGON, r"dragon\.harpoon-strains-", 0.74, 1.00, 0.03, 15, 90, 2, CODE, "the thrower", "she jerks at a chain that holds her"),
    "harpoon-pulls": Cue(DRAGON, r"dragon\.harpoon-pulls-", 0.60, 1.00, 0.02, 25, 120, 2, CODE, "the thrower", "both winches tear her down, one a third of a second after the other"),
    "harpoon-falls": Cue(DRAGON, r"dragon\.harpoon-falls-", 0.60, 1.00, 0.04, 12, 60, 2, CODE, "half way along the chain", "a miss: the chain comes down on the ground; softer where it only falls out of her"),
    "harpoon-whips": Cue(DRAGON, r"dragon\.harpoon-whips-", 0.64, 1.00, 0.02, 20, 90, 2, CODE, "the middle of its strip", "a burst chain lashes back over the ground; its end strikes 0.45 s into this"),
    "harpoon-tears": Cue(DRAGON, r"dragon\.harpoon-tears-1\Z", 1.00, 1.00, 0.0, 50, 200, 2, CODE, "the place on her", "she tears free, or bursts them in her rage: the first chain"),
    "harpoon-tears-too": Cue(DRAGON, r"dragon\.harpoon-tears-2\Z", 1.00, 1.00, 0.0, 50, 200, 2, CODE, "the place on her", "and the second one"),
    "harpoon-breaks": Cue(DRAGON, r"dragon\.harpoon-breaks-", 0.90, 1.00, 0.03, 18, 90, 2, CODE, "the thrower", "a thrower is smashed: by her fire, or as its chain bursts"),
    # Her dive strikes as More Spells' Orbital Strike does: its sounds, as loud as there. src/Dragon/Show/Dive.cs plays those with a place in the world; the two without one are played to each player by what they see then.
    "dive-fall": Cue(DIVE, r"dive\.fall\Z", 0.415, 1.00, 0.0, 130, 700, 1, CODE, "above", "the dragon's dive: the air tears, a second and a half before she strikes"),
    "dive-break": Cue(DIVE, r"dive\.break\Z", 0.718, 1.00, 0.0, 130, 700, 1, CODE, "the ground", "the dragon's dive: the ground breaks under her"),
    "dive-rolling": Cue(DIVE, r"dive\.rolling\Z", 0.461, 1.00, 0.0, 130, 700, 1, CODE, "the ground", "the dragon's dive: and it rolls away over the land"),
    "dive-stone": Cue(DIVE, r"dive\.stone-", 0.158, 1.00, 0.06, 35, 170, 8, CODE, "the ground", "the dragon's dive: what it threw up comes down, far out"),
    "dive-blow": Cue(DIVE, r"dive\.blow\Z", 0.368, 1.00, 0.0, 0, 0, 1, CODE, "the listener", "the dragon's dive: the blow itself, for whoever is near"),
    "dive-front": Cue(DIVE, r"dive\.front\Z", 0.525, 1.00, 0.0, 0, 0, 1, CODE, "the listener", "the dragon's dive: its front goes over them"),
    # Her last charge and her way up (src/Dragon/Show/ChargeSeen.cs), as the film of it has them: how loud each is in which second stands there, and so does how it fades with the way to her on the ground. Their full strength
    # reaches 280 m because she is heard from 240 m up, wherever the picture is taken from by then.
    "rage-breath": Cue(DRAGON, r"dragon\.breaths-2\Z", 1.00, 1.00, 0.0, 280, 700, 2, CODE, "the dragon", "her last charge: she stands there and breathes heavily"),
    "rage-gasp": Cue(DRAGON, r"dragon\.breaths-4\Z", 1.00, 1.00, 0.0, 280, 700, 1, CODE, "the dragon", "her last charge: she draws breath for her roar"),
    "rage-draws": Cue(DRAGON, r"dragon\.breaths-3\Z", 1.00, 0.80, 0.0, 280, 700, 1, CODE, "the dragon", "her last charge: one last breath before she springs"),
    "rage-growl": Cue(DRAGON, r"dragon\.growl-[23]\Z", 1.00, 1.00, 0.0, 280, 700, 2, CODE, "the dragon", "her last charge: she growls as the glow runs out under her skin"),
    "rage-tail": Cue(DRAGON, r"dragon\.scrapes-", 1.00, 1.00, 0.0, 280, 700, 2, CODE, "the ground", "her last charge: her tail drags over the earth"),
    "rage-claws": Cue(DRAGON, r"dragon\.scrapes-", 1.00, 0.80, 0.10, 280, 700, 4, CODE, "the ground", "her last charge: her claws plough the ground as she winds herself up"),
    "rage-groan-1": Cue(DRAGON, r"dragon\.growl-1\Z", 1.00, 0.80, 0.0, 280, 700, 1, CODE, "the dragon", "her last charge: she groans at the first pull"),
    "rage-groan-2": Cue(DRAGON, r"dragon\.growl-1\Z", 1.00, 0.70, 0.0, 280, 700, 1, CODE, "the dragon", "her last charge: deeper at the second"),
    "rage-groan-3": Cue(DRAGON, r"dragon\.growl-1\Z", 1.00, 0.60, 0.0, 280, 700, 1, CODE, "the dragon", "her last charge: and deepest at the third"),
    "rage-skin": Cue(DRAGON, r"dragon\.flex-", 1.00, 1.00, 0.0, 280, 700, 3, CODE, "the dragon", "her last charge: the skin of her wings flexes as they rise"),
    "rage-lands": Cue(DRAGON, r"dragon\.lands-", 1.00, 1.00, 0.0, 280, 700, 2, CODE, "the ground", "her last charge: she comes down, her hands strike the ground, and she springs off it"),
    "rage-bursts": Cue(DRAGON, r"dragon\.burst-", 1.00, 1.00, 0.0, 280, 700, 3, CODE, "the ground, the dragon", "her last charge: the blast of her roar, and of both strokes of her wings"),
    "rage-booms": Cue(DRAGON, r"dragon\.booms-", 1.00, 1.00, 0.0, 280, 700, 2, CODE, "the ground, the dragon", "her last charge: what is deep in those two strokes"),
    "rage-wings": Cue(DRAGON, r"dragon\.swings-", 1.00, 1.00, 0.0, 280, 700, 3, CODE, "the dragon", "her way up: her wings sweep down"),
    "rage-snarl": Cue(DRAGON, r"dragon\.snarls-1\Z", 1.00, 1.00, 0.0, 280, 700, 1, CODE, "the dragon", "her way up: she snarls as she leaves the ground"),
    "rage-roar": Cue(DRAGON, r"dragon\.roar\Z", 1.00, 1.00, 0.0, 280, 700, 1, CODE, "the dragon", "her way up: she roars with the second stroke"),
    "rage-lights": Cue(DRAGON, r"dragon\.fire-start-1\Z", 1.00, 1.00, 0.0, 280, 700, 1, CODE, "the dragon", "her way up: and catches fire"),
    "rage-rushes": Cue(DRAGON, r"dragon\.passes-1\Z", 1.00, 1.00, 0.0, 280, 700, 1, CODE, "the dragon", "her way up: she rushes away from the ground"),
    "rage-tips": Cue(DRAGON, r"dragon\.tips-1\Z", 1.00, 1.00, 0.0, 280, 700, 1, CODE, "the dragon", "the top: she tips over"),
    "rage-fire": Cue(DRAGON, r"dragon\.fire-loop\Z", 0.47, 0.90, 0.0, 280, 700, 1, CODE, "the dragon", "all the way up and down: she burns, the louder the nearer her blow (src/Dragon/Show/DiveSeen.cs)", True),
    # Somebody finishes a beaten dragon (src/Dragon/Show/FinishSeen.cs). The file says when each is loudest; the code begins it so much earlier.
    "finish-wakes": Cue(DRAGON, r"dragon\.growl-2\Z", 0.34, 0.80, 0.0, 14, 150, 1, CODE, "the dragon's head", "the end of a beaten dragon: her eye opens"),
    "finish-breath": Cue(GAME, r"enemy_fog_dragon_hiss_04\Z", 0.26, 0.55, 0.0, 14, 150, 1, CODE, "the dragon's head", "the end of a beaten dragon: her heavy breath blows over the ground"),
    "finish-steps": Cue(GAME, r"player_land_stone_heavy_03\Z", 0.95, 0.78, 0.05, 14, 150, 2, CODE, "the dragon's head", "the end of a beaten dragon: a boot on her jaw, and one on her cheek"),
    "finish-fire": Cue(GAME, r"fire_loop_small_03\Z", 0.46, 0.85, 0.0, 14, 150, 1, CODE, "the dragon", "the end of a beaten dragon: the last flames between her teeth, as loud as they are", True),
    "finish-gathers": Cue(GAME, r"enemy_scavenger_flamethrower_anticipation_02\Z", 0.34, 0.80, 0.0, 14, 150, 1, CODE, "the dragon's head", "the end of a beaten dragon: her fire gathers once more"),
    "finish-spear": Cue(GAME, r"whoosh_sabre02\Z", 0.42, 0.80, 0.0, 14, 150, 1, CODE, "the dragon's head", "the end of a beaten dragon: the spear comes down"),
    "finish-enters": Cue(GAME, r"weapon_blunt_hit_hard_flesh_01\Z", 0.80, 0.85, 0.0, 14, 150, 1, CODE, "the dragon's head", "the end of a beaten dragon: it strikes home"),
    "finish-crack": Cue(GAME, r"mine_stone_finish_03\Z", 0.62, 0.80, 0.0, 14, 150, 1, CODE, "the dragon's head", "the end of a beaten dragon: her scales crack"),
    "finish-bursts": Cue(GAME, r"midboss_01_mouth_explosion\Z", 0.52, 0.90, 0.0, 14, 150, 1, CODE, "the dragon's head", "the end of a beaten dragon: her fire bursts out between her teeth"),
    "finish-calls": Cue(DRAGON, r"dragon\.calls\Z", 0.52, 0.92, 0.0, 14, 150, 1, CODE, "the dragon's head", "the end of a beaten dragon: her last call, out of the way of her wings (lastcall.py)"),
    "finish-wings": Cue(DRAGON, r"dragon\.lands-1\Z", 0.40, 0.90, 0.0, 14, 150, 1, CODE, "the dragon's head", "the end of a beaten dragon: both wings come down, and her weight"),
    "finish-far": Cue(GAME, r"enemy_fog_dragon_land_hard_03\Z", 0.62, 0.85, 0.0, 14, 150, 1, CODE, "the dragon's head", "the end of a beaten dragon: her right wing falls: a dull thud behind her"),
    "finish-near": Cue(GAME, r"enemy_ogre_slam_impact_02\Z", 0.34, 0.72, 0.0, 14, 150, 1, CODE, "the dragon's head", "the end of a beaten dragon: her left wing falls, before them: the heavy one"),
    "finish-out": Cue(GAME, r"fire_extinguish_torch_large_01\Z", 0.40, 0.80, 0.0, 14, 150, 1, CODE, "the dragon's head", "the end of a beaten dragon: the last glow goes out"),
    # What her rider hears in the air (mounts/own/dragon.json, src/Dragon/Own/OwnInTheAir.cs): the pegasus's two winds, deeper and louder, and what the air does to her.
    # Her wing beats come to -20 dB in their loudest twentieth of a second; the shuddering of a pull-out to -16, the blow under it to -9: music and voices need room above it.
    "dragon-wind": Cue(GAME, "tool_glider_glide_loop", 0.85, 0.76, 0.0, 0, 0, 2, CODE, "the listener", "riding her: the deep wind, by her speed; it stops short before the first stroke of a boost", True),
    "dragon-wind-roar": Cue(GAME, "amb_loop_wind_strong_forest_night", 0.85, 0.92, 0.0, 0, 0, 2, CODE, "the listener", "riding her: the roar on top of it from about 45 m/s on, in a dive a scream", True),
    "dragon-wing-skin": Cue(DRAGON, r"dragon\.skin\Z", 0.55, 1.00, 0.0, 0, 0, 2, CODE, "the listener", "riding her: the skin of her wings strains, by the load of a bank or a pull-out", True),
    "dragon-wing-boom": Cue(GAME, "enemy_skeleton_elite_shockwave", 0.64, 0.80, 0.03, 80, 240, 2, CODE, "the dragon", "she opens her wings out of a deep dive: the blow, by how deep and fast it was"),
    "dragon-wing-shudder": Cue(GAME, "enemy_fog_dragon_mighty_wings_attack_", 0.71, 0.85, 0.04, 80, 240, 2, CODE, "the dragon", "the same moment: the air rolls off her wings"),
    "dragon-wing-surge": Cue(GAME, "enemy_fog_dragon_lift_off_", 0.95, 0.80, 0.04, 60, 220, 2, CODE, "the dragon", "the first stroke of a boost"),
    "dragon-wings-shut": Cue(GAME, "enemy_fog_dragon_glide_", 0.55, 0.80, 0.04, 40, 160, 2, CODE, "the dragon", "she shuts her wings and falls into a dive"),
    # The last act of her fight (src/Dragon/Show/RedSky.cs). Nothing of her own is in it, so that nobody takes a meteor for her breath. The roar and the hum are steady, 17 and 21 dB under full scale in the
    # middle; the blow is at 9 in its loudest twentieth of a second, the thunder at 17: it comes from beyond the hills. At once: each of a far one's thunders is loud for 3 s, and one comes every second.
    "dragon-sky": Cue(GAME, r"player_fog_meteor_charge_loop\Z", 0.80, 0.80, 0.0, 0, 0, 1, CODE, "the listener", "the last act: the red sky burns, the louder the redder", True),
    "dragon-meteor-air": Cue(GAME, r"player_gem_skill_fog_meteor_flametrail_01\Z", 1.00, 0.85, 0.0, 40, 200, 4, CODE, "the meteor", "the last act: a meteor comes down near them, louder and louder", True),
    "dragon-meteor-blow": Cue(GAME, r"IO_tnt_explosion_0[1-5]\Z", 1.00, 0.72, 0.06, 40, 200, 4, CODE, "where it strikes", "a meteor strikes, or bursts in the air as she is beaten"),
    "dragon-meteor-stones": Cue(GAME, r"midboss_01_pillar_destruction_0[1-3]\Z", 0.60, 0.90, 0.06, 15, 110, 3, CODE, "where it strikes", "the same moment: the stones it throws up"),
    "dragon-thunder": Cue(GAME, r"amb_thunder_distant_0[1-6]\Z", 1.00, 0.90, 0.06, 130, 200, 6, CODE, "far off", "a meteor has struck beyond the hills: as much later as sound needs"),
    # Her storm (src/Dragon/Show/Storm.cs): two winds that swell with each gust (one file is a tornado from below, the other its thin top), the ring of fire the nearer one is to it, and her beat, a second before its front is there.
    "storm-wind": Cue(GAME, r"IO_desert_tornado_updraft_loop_02\Z", 1.00, 0.86, 0.0, 0, 0, 2, CODE, "the listener", "the dragon's storm: the wind, all the time and four times as loud in a gust", True),
    "storm-howl": Cue(GAME, r"IO_desert_tornado_updraft_loop_01\Z", 1.00, 1.22, 0.0, 0, 0, 2, CODE, "the listener", "the dragon's storm: what howls on top of it in a gust", True),
    "storm-fire": Cue(GAME, r"totem_fire_loop\Z", 0.60, 0.78, 0.0, 0, 0, 2, CODE, "the listener", "the dragon's storm: the ring of fire, by how near one is to it", True),
    "storm-beat": Cue(GAME, "enemy_fog_dragon_mighty_wings_attack_", 0.55, 0.76, 0.04, 60, 220, 3, CODE, "the dragon", "the dragon's storm: her wings beat, and a front of wind leaves her"),
    "storm-lights": Cue(GAME, r"cast_spell_fireball_whoosh_0[1-3]\Z", 0.95, 0.66, 0.03, 100, 240, 2, CODE, "the dragon", "the dragon's storm: far out the ring of fire lights up"),
}


# How loud each is now, when it begins and when it ends stands in src/Music/score.json and nowhere else: the cue leaves the file as it is. Three at once: one goes out under its own beginning, and one is begun unheard.
CUES |= {f"{MUSIC}-{t.split('.', 1)[1]}": Cue(MUSIC, rf"{re.escape(t)}\Z", 1.00, 1.00, 0.0, 0, 0, 3, CODE, "the listener", "the music: " + music.WHEN[t.split(".", 1)[1].split("-")[0]]) for t in PIECES}
CUES |= {name: Cue(r.kind, r.takes, r.volume, r.pitch, r.vary, r.near, r.far, r.at_once, r.who, r.where, r.when) for name, r in animals.ROWS.items()}

MOMENTS = {"arrive": "it comes", "mount": "its rider sits up", "stop": "it pulls up from a gallop", "kick": "it kicks", "rear": "it rears"}


def of_armours(game):
    """The cues of the legendary armours, out of the files their makers wrote."""
    found, names = {}, {guid: name for name, guid in game.items()}
    called = json.loads((ROOT / "i18n" / "en.json").read_text(encoding="utf-8"))
    for file in sorted((ROOT / "art" / "armour").glob("*.effects.json")):
        doc = json.loads("".join(line for line in file.read_text(encoding="utf-8").splitlines(True) if not line.lstrip().startswith("//")))
        for one in doc.get("sounds", []):
            missing = [guid for guid in one["game"] if guid not in names]
            if missing or one["cue"] in CUES or one["cue"] in found:
                raise SystemExit(f"{file.name}, {one['cue']}: " + (f"game.json has no name for {missing[0]}" if missing else "there is a cue of this name already"))
            loops = one.get("loop", False)
            when = f"from {one['from']:g} m/s on, in full at {one['full']:g}" if loops else f"in place of `{one['instead_of']}`" if "instead_of" in one else MOMENTS[one["when"]]
            found[one["cue"]] = Cue(GAME, "|".join(rf"{re.escape(names[guid])}\Z" for guid in one["game"]), one["volume"], one.get("pitch", 1.0), one.get("vary", 0.0),
                                    one.get("near", 0), one.get("far", 0), 2 if loops else 3, CODE, "the listener" if loops else "the horse", f"{called['armor/' + doc['armour']]}: {when}", loops)
    return found


def takes_of(cue, game):
    rx = re.compile(cue.takes)
    return sorted(n for n in (game if cue.kind == GAME else TAKES) if rx.match(n))


def steps(game):
    out = [{"tool": "soundcook", "op": "sound", "name": name, "src": f"../audio/{file}{(STRIKE | PIECES)[name].suffix if name in STRIKE or name in PIECES else '.wav'}", "channels": "stereo" if name in IN_STEREO else "mono"} for name, file in TAKES.items()]
    for name, cue in CUES.items():
        takes = takes_of(cue, game)
        if not takes:
            raise SystemExit(f"{name}: no takes match {cue.takes}")
        step = {"tool": "soundcook", "op": "cue", "name": name}
        if cue.kind == GAME:
            step["comment"] = "the game's own: " + ", ".join(takes)
        step |= {"sounds": [game[t] if cue.kind == GAME else t for t in takes], "scene": "Music" if cue.kind == MUSIC else "Sfx"}
        step |= {"positional": {"min": cue.near, "max": cue.far}} if cue.far else {"playScene": "Music" if cue.kind == MUSIC else "Ambience"}
        if cue.loops:
            step["loop"] = True
        step |= {"volume": cue.volume, "volumeRandomness": 0.0 if cue.loops or not cue.vary and cue.kind == DRAGON or cue.kind in (DIVE, MUSIC) else round(cue.volume * 0.1, 3), "pitch": cue.pitch, "pitchRandomness": cue.vary,
                 "maxCount": cue.at_once, "stealingMode": "Furthest"}
        if len(takes) >= 3:
            step["avoidRepeatingLastX"] = 3 if len(takes) >= 6 else 2 if len(takes) >= 5 else 1
        out.append(step)
    unused = set(TAKES) - {t for c in CUES.values() if c.kind != GAME for t in takes_of(c, game)}
    if unused:
        raise SystemExit(f"takes no cue plays: {sorted(unused)}")
    return out


def waiting(recipe):
    """The clip sounds that no clip of the recipe plays: the rules for them stand (animals.HEARD), and the clip or the code that shows it is still to come. Run this again once it has: the list then says who plays them."""
    played = {e.get("comment") for s in recipe["steps"] if s.get("op") == "clips" for c in s["clips"].values() for e in c.get("events", [])}
    late = {name for name, row in animals.ROWS.items() if row.who == animals.CLIP and name not in played}
    if late - animals.ruled():
        raise SystemExit(f"no rule plays: {sorted(late - animals.ruled())}")
    return late


def write_recipe(game):
    path = ROOT / "assets" / "cook.json"
    recipe = json.loads(path.read_text(encoding="utf-8"))
    recipe["guidNamespace"] = NAMESPACE
    # Keep later steps (including the other animals' care clips) in place when refreshing the sound bank.
    prior = recipe.get("steps", [])
    first = next((i for i, s in enumerate(prior) if s.get("tool", recipe.get("tool")) == "soundcook"), len(prior))
    later = [s for s in prior[first:] if s.get("tool", recipe.get("tool")) != "soundcook"]
    recipe["steps"] = prior[:first] + steps(game) + later
    count = events.write(recipe)
    path.write_text(json.dumps(recipe, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    # The dragon's own list of her steps, which art/dragon/game.py puts into the recipe: the same sounds, or they are gone after its next run (a test compares the two).
    hers = ROOT / "art" / "dragon" / "game" / "cook.steps.json"
    if hers.exists():
        own = json.loads(hers.read_text(encoding="utf-8"))
        events.write({"steps": own})
        hers.write_text(json.dumps(own, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    return count, waiting(recipe)


def family(name):
    return re.sub(r"_?0?\d+$", "", name)


def write_list(game, late):
    lines = [
        "# The sounds of the horse, the other animals and the dragon", "",
        "Written by `art/sound/cues.py`; change the table there, and `art/sound/animals.py` for the other animals and the dragon's feet, not here.", "",
        "Seven kinds of takes. **The game's own** recordings give the hooves, the leather and plates, the blows, the falls, the horn, what the fire of a tamed dragon breaks, the feet of every other",
        "animal and of the dragon, and the voices of all animals but the horse and the turtle: a cue names",
        "them by their GUID, and the player's game plays them. No file of the game is in this repository or the package. **The horse's voice** is a",
        "real horse, in `audio/` (mono, 48 kHz, 16 bit), at its natural length: Kiln 0.2.0-dev.33.27 or newer plays mod sounds longer than a second.",
        "**The cracked bell** of the tier 2 armour is arithmetic, in `audio/` too (`art/sound/bell.py`). **The dragon's**, and those of the harpoon throwers, are finished files in `audio/dragon/`,",
        "**the turtle's voice**, the wild leopard's hiss and friendly snort, the fox's chuckle and the scorpion's warnings (the rattle before its tail, the two hisses) in `audio/mounts/`. **The blow of the dragon's dive** is Orbital Strike's, out of our mod More Spells, in `audio/dive/`.",
        "**The music** of the dragon fight, of the ride that tames a dragon and of the pegasus's taming is in `audio/music/` (stereo). A piece in layers has a file for each: drums and bass, guitars, orchestra. When which of them",
        "plays, and how loud, stands in `src/Music/score.json`; the player's own volume for music counts for all of it.", "",
        "**Volume** and **Pitch** (playback speed) are the cue's own values. **Far** is where it starts to fade and where it is gone, in metres.",
        "**At once** is the cue's `maxCount`, for all horses together. Only the winds, the tones of the legendary armours, the dragon's storm and her fire loop; all but the fire have no place in the world.", "",
        "| Cue | When | From | Takes | Volume | Pitch | Far (m) | At once | Played by |",
        "|---|---|---|---|---|---|---|---|---|",
    ]
    for name, cue in CUES.items():
        takes = takes_of(cue, game)
        what = ", ".join(f"`{f}`" for f in dict.fromkeys(map(family, takes))) if cue.kind == GAME else f"{cue.kind}: {cue.takes}"
        lines.append(f"| `{name}` | {cue.when} | {cue.where} | {len(takes)} × {what} | {cue.volume:g} | {cue.pitch:g} ± {cue.vary:g} | {f'{cue.near:g}-{cue.far:g}' if cue.far else 'everywhere'} | {cue.at_once} | {WAITS if name in late else cue.who} |")
    lines += [
        "", "## Levels", "",
        "They follow the game's own cues: a step of its yak plays at 0.02-0.25, a running deer at 0.05-0.08, the player's plate armour at 0.03. A cue",
        "with a place in the world arrives at the riding camera about 11 dB quieter than one of the player's own (2D) cues of the same volume, so gear",
        "here has higher numbers than the player's. The player's volume setting multiplies all of them.", "",
        "## When a clip's sound starts", "",
        "The game's takes strike some hundredths of a second after they start. `art/sound/events.py` starts each that much before its hoof lands.",
        "A clip that is new or longer needs nothing here: run `art/anim/write_recipe.py`. It sounds like the gait, jump, landing or stop it is named",
        "after; any other clip gets its hooves and the moments that `models/footfalls.json` has for it. `python3 -I art/sound/test_events.py` checks the rule.",
        "A beat of the wings is heard when they press hardest on the air (`models/wingbeats.json`, by `art/pegasus/anim/write_beats.py`); which clip has which beat stands in `WINGS`.",
        "Of clips that the graph blends only the one that is at least half there is heard, and a clip that is on its way out until then. So a beat of the boost can fall right",
        "before the strong beat for a key; the mod silences it on each screen (`LiveBeats` in `src/AirBursts.cs`, needs `Audio.OnGameSound` of Kiln 0.2.0-dev.33.28).", "",
        "## Where the voice comes from", "",
        "[CREDITS.md](../CREDITS.md) names the recordings, `art/sound/voice.py` every cut.", "",
        "## The ground", "",
        "These are hooves, paws and claws on soft ground everywhere: a clip's event cannot tell what the horse stands on. There is no stone or wood set.",
    ]
    (ROOT / "docs").mkdir(exist_ok=True)
    (ROOT / "docs" / "SOUNDS.md").write_text("\n".join(lines) + "\n", encoding="utf-8")


# As More Spells' README names them.
RECORDED = [
    "- **NASA**: [Artemis II launch, pad camera site 2](https://images.nasa.gov/details/KSC-20260401-AU-LMM01-0001-Artemis_II_Live_Launch_Coverage_Pad_CS2); [Artemis II launch, South Beach](https://images.nasa.gov/details/KSC-20260401-AU-LMM01-0001-Artemis_II_Live_Launch_Coverage_South_Beach); [SpaceX Crew-13 launch, pad UCS-3 microphone](https://images.nasa.gov/details/KSC-20261001-AU-LMM01-0001-SpaceX_Crew_13_Live_Launch_Coverage_Pad_UCS3_Landing-M26153); [Falcon Heavy launch of the Roman Space Telescope: causeway and Landing Zone 2](https://images.nasa.gov/details/KSC-20260830-AU-RTD01-0001-Roman_Space_Telescope_Live_Launch_Coverage_CH1_Causeway_CH2_Landing_Zone_2-M26246); [NASA Marshall implodes historic test stands (video with sound)](https://images.nasa.gov/details/MSFC_Demolition_T_Stand_Dynamic_Test_Stand_Broll_wsound).",
    "- **National Park Service**: [Dragon's Mouth Spring](https://www.nps.gov/yell/learn/photosmultimedia/sounds-dragonsmouth.htm) (David Restivo, 2013); [Hurricane Vent, binaural](https://www.nps.gov/yell/learn/photosmultimedia/sounds-hurricanevent.htm) (Peter Comley, 2015); [Maple Fire, 1](https://www.nps.gov/yell/learn/photosmultimedia/sounds-fire.htm) (Jennifer Jerrett, 2016); [Maple Fire, 2](https://www.nps.gov/yell/learn/photosmultimedia/sounds-fire.htm) (Jennifer Jerrett, 2016).",
    "- **PDSounds.org**, through Wikimedia Commons: [Storm, Thunderbolts](https://commons.wikimedia.org/wiki/File:Storm_thunderbolts.ogg) (stephan); [Thunderstorm after hot Summer Day, 02 of 04](https://commons.wikimedia.org/wiki/File:Thunderstorm_after_hot_summer_day_17_minutes_02_of_04.ogg) (stephan); [Thunderstorm after hot Summer Day, 03 of 04](https://commons.wikimedia.org/wiki/File:Thunderstorm_after_hot_summer_day_17_minutes_03_of_04.ogg) (stephan); [Grinding and tapping Rocks](https://commons.wikimedia.org/wiki/File:Grinding_and_tapping_ro.ogg) (stilgar).",
]


def write_credits(sources):
    start, end = "<!-- sounds: written by art/sound/cues.py -->", "<!-- end of sounds -->"
    lines = [start, "## Sounds", "", "The horse's voice is cut from these recordings by `art/sound/voice.py` (cut, a high-pass, fades, one gain; played back slower in the game):", ""]
    for key, s in sources.items():
        used = sorted({n.rsplit(".", 1)[0] for n, t in voice.TAKES.items() if t[0] == key})
        lines.append(f"- **{s['title']}** by {s['author']}, <{s['page']}>, [{s['licence']['name']}]({s['licence']['url']}). Changed as described. Used for: {', '.join(used)}.")
    lines += ["", "The cracked bell is made by `art/sound/bell.py`, from no recording at all."]
    lines += ["", "The sounds of the dragon and of the harpoons, in `audio/dragon/`, were made for this mod with ElevenLabs' model for sound effects, then cut and mixed."]
    lines += ["", "The turtle's voice, the wild leopard's hiss and friendly snort, the fox's chuckle and the scorpion's warnings (the rattle before its tail, the two hisses), in `audio/mounts/`, were made the same way."]
    lines += ["", "The blow of the dragon's dive, in `audio/dive/`, is that of Orbital Strike in our own mod More Spells. Those sounds are made from recordings of real things, all in the public domain:", "", *RECORDED, "",
              "NASA and the National Park Service do not endorse this mod."]
    if PIECES:
        lines += ["", "The music of the dragon fight and of the pegasus's taming, in `audio/music/`, was made for this mod with ElevenLabs' model for music, then cut to its bars and mixed."]
    lines += ["", "All other sounds are Enshrouded's own, played from the player's game. None of its files are in this repository or the package.", "", end]
    path = ROOT / "CREDITS.md"
    text = path.read_text(encoding="utf-8")
    path.write_text(text[: text.index(start)] + "\n".join(lines) + text[text.index(end) + len(end):], encoding="utf-8")


def main():
    game = json.loads((HERE / "game.json").read_text(encoding="utf-8"))
    sources = json.loads((HERE / "sources.json").read_text(encoding="utf-8"))
    CUES.update(of_armours(game))
    named = {t for c in CUES.values() if c.kind == GAME for t in takes_of(c, game)}
    if named != set(game):
        raise SystemExit(f"game.json names sounds no cue plays: {sorted(set(game) - named)}")
    count, late = write_recipe(game)
    write_list(game, late)
    write_credits(sources)
    print(f"{len(CUES)} cues, {len(TAKES)} takes of our own, {len(game)} of the game's, {count} clip events" + (f"; {len(late)} cues wait for the code of their clips: {', '.join(sorted(late))}" if late else ""))


if __name__ == "__main__":
    main()
