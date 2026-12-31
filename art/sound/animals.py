#!/usr/bin/env python3
"""The sounds of the animals that aren't horses, of the dragon's feet and of the net of a dragon trap: which recordings (ROWS) and at which moment of which clip (HEARD).

cues.py takes ROWS into its table, events.py puts what `events` says into each animal's clips step of assets/cook.json, and art/kit/game.py asks here
too, so an animal that is brought in anew is heard at once. Times come from models/mounts/KEY/KEY.footfalls.json and models/dragon-flight.json.

Levels: each cue's loudest twentieth of a second, as an ear weighs it (curve A), against the horse's: its walk lies at -42 dB, trot -39, gallop -36, a
landing -31, its breath -39, its nicker -30, a cry of pain -24, its whinny -20. Paws lie under it, a turtle's feet over it, voices beside it.
And no call is more than 3 dB over the whinny in its peak, or in its loudest twentieth with the bass in full: that holds the roars of leopard and croc and the turtle's call down.
"""
import json
import uuid
from pathlib import Path
from typing import NamedTuple

ROOT = Path(__file__).resolve().parents[2]
NAMESPACE = uuid.UUID("708fcb13-886f-5dac-899b-604966a7c2ee")   # as in cues.py
GAME, OWN, DRAGON = "game", "mounts", "dragon"                                      # recordings the game itself has (game.json); files of audio/mounts/
CLIP, CODE = "clip event", "C#"


class Row(NamedTuple):
    kind: str
    takes: str      # a regex over their names
    volume: float   # linear
    pitch: float    # playback speed
    vary: float
    near: float     # metres: full volume up to here ...
    far: float      # ... and silent from here
    at_once: int
    lead: float     # seconds from a take's start to its strike, played at this pitch: its event comes that much sooner
    who: str
    where: str
    when: str


ROWS = {
    # ---- the leopard
    "leopard-step": Row(GAME, r"enemy_steppescat_footsteps_", 0.068, 1, 0.08, 2, 22, 8, 0.05, CLIP, "the foot", "walk, backing, side steps, turns, a paw set down as it stands"),
    "leopard-brush": Row(GAME, r"player_pet_FS_generic_small_", 0.17, 0.85, 0.08, 1, 14, 8, 0.035, CLIP, "the foot", "the same: the ground brushed by a paw"),
    "leopard-trot": Row(GAME, r"enemy_steppescat_footsteps_", 0.086, 0.97, 0.08, 2, 28, 8, 0.052, CLIP, "the foot", "trot"),
    "leopard-run": Row(GAME, r"enemy_steppescat_footsteps_", 0.15, 0.92, 0.08, 3, 45, 8, 0.054, CLIP, "the foot", "canter, gallop, landing at a run, stop: each paw"),
    "leopard-rush": Row(GAME, r"wolf_run_0[4-7]\Z", 0.057, 0.85, 0.08, 2, 30, 8, 0.047, CLIP, "the foot", "the same: the grass the hind paws tear"),
    "leopard-leap": Row(GAME, r"Enemy_vukah_elite_whoosh_", 0.15, 0.85, 0.06, 3, 40, 3, 0.212, CLIP, "the middle of the body", "it leaves the ground: jump, leap, the great leap"),
    "leopard-effort": Row(GAME, r"enemy_steppescat_roar_short_0[28]\Z", 0.2, 1, 0.05, 3, 40, 2, 0.4, CLIP, "the head", "the spring of the great leap: a short grunt"),
    "leopard-land": Row(GAME, r"animal_deer_bodyfall_", 0.2, 0.95, 0.06, 3, 40, 3, 0.011, CLIP, "the chest", "it lands"),
    "leopard-falls": Row(GAME, r"enemy_sabertooth_bodyfall_", 0.22, 1, 0.05, 3, 50, 3, 0.12, CLIP, "the chest", "it falls in death"),
    "leopard-purr": Row(GAME, r"player_pet_cat_purr_loop_01\Z", 0.25, 0.62, 0.03, 1, 8, 2, 0.113, CLIP, "the head", "it stands, stretches or kneads: only heard beside it"),
    "leopard-moan": Row(GAME, r"enemy_steppescat_moan_", 0.24, 1, 0.04, 3, 35, 2, 0.2, CODE, "the head", "calm: a word for somebody it knows, or that it trusts"),
    "leopard-growl": Row(GAME, r"enemy_steppescat_roar_short_0[1359]\Z", 0.24, 1, 0.04, 4, 40, 2, 0.36, CLIP, "the head", "angry: something is near"),
    "leopard-roar": Row(GAME, r"enemy_steppescat_roar_0", 0.47, 1, 0.03, 8, 90, 2, 0.18, CODE, "the head", "it answers its owner's call; the word to run"),
    "leopard-hurt": Row(GAME, r"enemy_steppescat_hit_", 0.51, 1, 0.05, 4, 45, 2, 0.13, CLIP, "the head", "it is hit"),
    "leopard-dies": Row(GAME, r"enemy_steppescat_death_", 0.75, 1, 0.03, 4, 45, 2, 0.35, CLIP, "the head", "it falls"),
    "leopard-blow": Row(GAME, r"enemy_vukamama_breath_0[4578]\Z", 0.15, 1.05, 0.06, 2, 22, 2, 0.086, CODE, "the head", "it is out of breath: one hard breath"),
    "leopard-snow": Row(GAME, r"player_footstep_terrain_snow_walk_", 0.083, 0.82, 0.08, 2, 24, 8, 0.024, CLIP, "the foot", "wild, stalking: each paw set down in the snow, softly"),
    "leopard-tread": Row(GAME, r"player_footstep_terrain_snow_sprint_", 0.076, 0.9, 0.08, 2, 28, 6, 0.022, CLIP, "the foot", "wild: the hind paws tread before the great leap; a paw set down after a blow, or as it sits down"),
    "leopard-tread-hard": Row(GAME, r"player_footstep_terrain_snow_sprint_", 0.12, 0.8, 0.06, 3, 32, 4, 0.025, CLIP, "the foot", "the same: the third and fourth, firmer"),
    "leopard-press": Row(GAME, r"player_footstep_terrain_snow_sprint_0[36]\Z", 0.14, 1.2, 0.04, 3, 32, 2, 0.045, CLIP, "the foot", "the same: the last one, firm and short, for after it there is silence"),
    "leopard-skid": Row(GAME, r"player_footsteps_deepsnow_run_", 0.11, 0.9, 0.08, 3, 42, 5, 0.033, CLIP, "the foot", "wild: it whirls round, each paw in the snow"),
    "leopard-spray": Row(GAME, r"terrain_rake_flatten_snow_0[1-4]\Z", 0.11, 1.05, 0.06, 3, 40, 2, 0.076, CLIP, "the middle of the body", "the same: the snow its paws throw up, or that it shakes off"),
    "leopard-breath": Row(GAME, r"enemy_vukamama_breath_0[1236]\Z", 0.11, 0.95, 0.06, 1, 10, 2, 0.126, CLIP, "the head", "wild: it lies in wait, or sits and watches"),
    "leopard-warns": Row(GAME, r"enemy_steppescat_roar_short_0[15]\Z", 0.47, 0.8, 0.04, 15, 70, 1, 0.338, CODE, "the head", "wild, once before its first leap at somebody: a low growl that tells them where it is"),
    "leopard-hiss": Row(OWN, r"mounts\.leopard-hiss-", 0.29, 1, 0.04, 4, 45, 2, 0.03, CLIP, "the head", "wild: keep off"),
    "leopard-spit": Row(OWN, r"mounts\.leopard-spit-", 0.26, 1, 0.05, 4, 45, 2, 0.02, CLIP, "the head", "the same, under the blow of its paw"),
    "leopard-snarl": Row(GAME, r"enemy_steppescat_roar_short_0[146]\Z", 0.29, 1.25, 0.05, 4, 40, 1, 0.115, CLIP, "the head", "wild, with somebody on her back: a short snarl as she throws herself round; or in a fright"),
    "leopard-swing": Row(GAME, r"Enemy_vukah_elite_whoosh_", 0.095, 1.25, 0.06, 2, 28, 2, 0.144, CLIP, "the fore paw", "the same: the paw goes through the air"),
    "leopard-sniff": Row(GAME, r"player_pet_dog_sniff_02\Z", 0.12, 0.85, 0.05, 1, 12, 1, 0.365, CLIP, "the head", "it eats out of somebody's hand: first it sniffs at the meat; or at their face, as it steps off them"),
    "leopard-bite": Row(GAME, r"hit_bite_on_flesh_", 0.068, 0.75, 0.06, 2, 18, 1, 0.053, CLIP, "the head", "the same: its teeth in the meat"),
    "leopard-pull": Row(GAME, r"enemy_steppescat_roar_short_0[46]\Z", 0.11, 0.8, 0.05, 2, 22, 2, 0.287, CLIP, "the head", "the same: it pulls, with a short low growl"),
    "leopard-chew": Row(GAME, r"player_pet_eat_0[14]\Z", 0.39, 1.2, 0.05, 1, 12, 1, 0.183, CLIP, "the head", "the same: it chews"),
    "leopard-chuff": Row(OWN, r"mounts\.leopard-chuff-", 0.35, 1, 0.04, 3, 22, 1, 0.07, CLIP, "the head", "the same: the friendly snort through the nose; as it rubs against somebody"),
    "leopard-purrs": Row(GAME, r"player_pet_cat_purr_loop_01\Z", 0.44, 0.62, 0.02, 2, 14, 2, 0.113, CLIP, "the head", "it has eaten out of somebody's hand, and sits with them; or rubs against them"),
    "paw-hit": Row(GAME, r"enemy_bat_scratch_", 0.23, 0.75, 0.06, 3, 45, 4, 0.107, CODE, "the creature struck", "the paws of a leopard or a fox, or a scorpion's claws and sting, strike somebody"),
    # ---- the fox
    "fox-step": Row(GAME, r"rabbit_footstep_", 0.075, 0.9, 0.08, 1, 16, 8, 0.056, CLIP, "the foot", "walk, backing, side steps, turns"),
    "fox-trot": Row(GAME, r"rabbit_footstep_", 0.11, 0.85, 0.08, 2, 22, 8, 0.059, CLIP, "the foot", "trot"),
    "fox-run": Row(GAME, r"enemy_wolf_run_", 0.12, 1.05, 0.08, 3, 38, 8, 0.057, CLIP, "the foot", "canter, gallop, landing at a run, stop: each paw"),
    "fox-rush": Row(GAME, r"wolf_run_0[4-7]\Z", 0.051, 1, 0.08, 2, 28, 8, 0.04, CLIP, "the foot", "the same: the grass the hind paws tear"),
    "fox-leap": Row(GAME, r"Enemy_vukah_elite_whoosh_", 0.11, 1.15, 0.06, 3, 32, 3, 0.157, CLIP, "the middle of the body", "it leaves the ground: jump, leap, pounce"),
    "fox-land": Row(GAME, r"player_jump_impact_gras_0", 0.23, 1, 0.06, 2, 30, 3, 0.01, CLIP, "the chest", "it lands"),
    "fox-pounce": Row(GAME, r"bodyfall_small_", 0.14, 1, 0.06, 3, 38, 3, 0.01, CLIP, "the chest", "nose and fore paws strike the ground after the great leap; it falls in death"),
    "fox-sniff": Row(GAME, r"player_pet_dog_sniff_02\Z", 0.1, 0.85, 0.05, 1, 12, 2, 0.365, CLIP, "the head", "it looks round: its nose works"),
    "fox-whine": Row(GAME, r"amb_fox_whine_steppes_0[1246]\Z", 0.24, 0.85, 0.04, 2, 30, 2, 0.212, CODE, "the head", "calm: a word for somebody it knows, or that it trusts"),
    "fox-call": Row(GAME, r"amb_fox_whine_steppes_0[35]\Z", 0.62, 0.92, 0.03, 6, 80, 2, 0.141, CODE, "the head", "it answers its owner's call; the word to run"),
    "fox-chatter": Row(GAME, r"amb_honeybadger_0[1235]\Z", 0.28, 0.82, 0.05, 3, 35, 2, 0.293, CLIP, "the head", "angry: something is near"),
    "fox-hurt": Row(GAME, r"amb_jackal_squawk_", 0.46, 0.8, 0.05, 4, 45, 2, 0.075, CLIP, "the head", "it is hit: a yelp"),
    "fox-dies": Row(GAME, r"amb_fox_whine_steppes_0[26]\Z", 0.37, 0.7, 0.03, 4, 40, 2, 0.486, CLIP, "the head", "it falls"),
    "fox-blow": Row(GAME, r"enemy_vukamama_breath_0[4578]\Z", 0.12, 1.5, 0.06, 2, 18, 2, 0.06, CODE, "the head", "it is out of breath: one short breath"),
    "fox-pant": Row(GAME, r"player_pet_dog_pant_", 1, 0.85, 0.04, 1, 12, 2, 0.176, CODE, "the head", "it stands again after a long run: it pants"),
    "fox-tug": Row(GAME, r"player_cloth_move0", 0.61, 0.95, 0.06, 2, 20, 2, 0.095, CLIP, "the head", "its taming game: it pulls at a pack, the cloth"),
    "fox-tug-leather": Row(GAME, r"player_leather_foley_", 0.76, 0.85, 0.06, 2, 16, 3, 0.071, CLIP, "the head", "the same: the leather, at both tugs"),
    "fox-free": Row(GAME, r"prop_fabric_hit_default_", 0.2, 1.1, 0.05, 2, 24, 2, 0.027, CLIP, "the head", "the same: what it pulls at comes free"),
    "fox-chuckle": Row(OWN, r"mounts\.fox-chuckle-\d", 0.13, 0.88, 0.04, 3, 40, 2, 0.057, CLIP, "the head", "the same: it is off with it, or was found: pleased with itself"),
    "fox-chuckle-hid": Row(OWN, r"mounts\.fox-chuckle-hid-", 0.073, 0.88, 0.04, 5, 45, 1, 0.045, CODE, "the head", "the same: nobody has found it for a while: a chuckle out of the thicket"),
    "fox-yip": Row(GAME, r"amb_fox_whine_steppes_0[12]\Z", 0.31, 1.4, 0.05, 3, 40, 2, 0.079, CLIP, "the head", "the same: it was found, a surprised yip"),
    "fox-shake": Row(GAME, r"player_pet_fat_bird_baby_flutter_", 0.18, 1.15, 0.06, 2, 22, 2, 0.078, CLIP, "the middle of the body", "the same: it shakes itself, coat and ears"),
    "fox-boot": Row(GAME, r"FS_boots_forest_run_", 0.46, 0.85, 0.06, 2, 22, 2, 0.047, CLIP, "the head", "the same: the boot falls on the ground"),
    "fox-scrape": Row(GAME, r"terrain_rake_flatten_dirt_", 0.044, 0.85, 0.06, 2, 16, 2, 0.012, CLIP, "the head", "the same: it pushes the boot with its nose"),
    "fox-digs": Row(GAME, r"terrain_rake_flatten_dirt_", 0.098, 1.15, 0.08, 2, 30, 4, 0.009, CLIP, "the foot", "it digs: each stroke of a fore paw"),
    "fox-uproots": Row(GAME, r"harvest_resource_bush_small_", 0.66, 0.95, 0.06, 2, 34, 2, 0.053, CLIP, "the head", "the same: what it has its teeth in comes loose, with roots and earth"),
    "fox-breath": Row(GAME, r"enemy_vukamama_breath_0[1236]\Z", 0.094, 1.35, 0.06, 1, 10, 2, 0.089, CLIP, "the head", "it sits: a breath"),
    "fox-dives-leaves": Row(GAME, r"terrain_block_talltree_foliage_place_", 0.28, 0.82, 0.05, 4, 48, 2, 0.037, CODE, "the middle of the body", "the same: it dives into big leaves"),
    "fox-dives-snow": Row(GAME, r"player_snowball_impact_", 0.24, 0.72, 0.05, 4, 42, 2, 0.014, CODE, "the middle of the body", "the same: it dives into a snow drift: a soft thump"),
    "fox-stirs-leaves": Row(GAME, r"amb_forest_leaves_0[2-6]\Z", 0.44, 0.95, 0.06, 4, 24, 2, 0.284, CODE, "the middle of the body", "the same: hidden, each twitch of its tail: a very soft rustle, by which one finds it"),
    "fox-stirs-snow": Row(GAME, r"player_footstep_terrain_snow_walk_", 0.066, 0.7, 0.08, 4, 22, 2, 0.029, CODE, "the middle of the body", "the same in a snow drift: a little snow gives way"),
    "fox-out-leaves": Row(GAME, r"tool_terraforming_overgrowth_plants_", 0.2, 0.9, 0.06, 3, 36, 2, 0.022, CODE, "the middle of the body", "the same: it comes out of the leaves"),
    "fox-out-snow": Row(GAME, r"terrain_rake_flatten_snow_0[1-4]\Z", 0.14, 1, 0.06, 3, 36, 2, 0.08, CODE, "the middle of the body", "the same: it comes out of the snow"),
    # ---- the scorpion
    "scorpion-tick": Row(GAME, r"wildlife_scorpion_walk_", 0.71, 0.8, 0.12, 2, 24, 16, 0.012, CLIP, "the foot", "each of its eight legs, at a walk and standing"),
    "scorpion-tick-run": Row(GAME, r"wildlife_scorpion_walk_", 1, 0.75, 0.12, 3, 38, 16, 0.013, CLIP, "the foot", "the same at a run"),
    "scorpion-foot": Row(GAME, r"enemy_wildlife_giant_spider_walk_", 0.054, 0.85, 0.1, 2, 24, 8, 0.024, CLIP, "the foot", "walk: the weight, on the two middle pairs"),
    "scorpion-foot-run": Row(GAME, r"enemy_wildlife_giant_spider_walk_", 0.11, 0.8, 0.1, 3, 40, 8, 0.025, CLIP, "the foot", "run: the same"),
    "scorpion-leap": Row(GAME, r"enemy_wildlife_giant_spider_jump_", 0.13, 0.95, 0.05, 3, 38, 3, 0.116, CLIP, "the middle of the body", "it leaves the ground"),
    "scorpion-land": Row(GAME, r"enemy_wildlife_giant_spider_land_", 0.15, 0.95, 0.05, 3, 45, 3, 0.105, CLIP, "the chest", "it lands"),
    "scorpion-claws": Row(GAME, r"wildlife_scorpion_claws_", 0.2, 0.9, 0.05, 4, 50, 3, 0.033, CLIP, "the head", "both claws strike"),
    "scorpion-tail": Row(GAME, r"enemy_02_attack_02_whoosh_", 0.15, 0.85, 0.05, 4, 45, 3, 0.165, CLIP, "the middle of the body", "the tail comes over"),
    "scorpion-sting": Row(GAME, r"wildlife_scorpion_attack_B_", 0.24, 0.85, 0.05, 4, 50, 3, 0.047, CLIP, "the head", "the sting strikes"),
    "scorpion-rattle": Row(GAME, r"enemy_wildlife_giant_spider_idle_0[13]\Z", 0.32, 0.9, 0.04, 3, 30, 2, 0.367, CODE, "the head", "calm: it has come, or trusts somebody"),
    "scorpion-hiss": Row(GAME, r"wildlife_scorpion_attack_0", 0.23, 0.8, 0.05, 4, 40, 2, 0.375, CLIP, "the head", "angry: something is near; it struggles with the sting stuck"),
    "scorpion-call": Row(GAME, r"wildlife_scorpion_attack_0", 0.64, 0.72, 0.03, 6, 80, 2, 0.417, CODE, "the head", "it answers its owner's call; the word to run"),
    "scorpion-hurt": Row(GAME, r"enemy_stinger_hit_voice_", 0.31, 0.8, 0.05, 4, 45, 2, 0.137, CLIP, "the head", "it is hit"),
    "scorpion-shell": Row(GAME, r"wildlife_crab_hit_", 0.5, 0.8, 0.06, 3, 40, 3, 0.025, CLIP, "the head", "a blow on its shell, or on its claws held up before it"),
    "scorpion-dies": Row(GAME, r"wildlife_scorpion_die_", 0.7, 0.75, 0.03, 4, 45, 2, 0.107, CLIP, "the head", "it falls"),
    "scorpion-falls": Row(GAME, r"wildlife_scorpion_bodyfall_", 0.33, 0.92, 0.05, 3, 45, 3, 0.098, CLIP, "the chest", "its body, then its tail, strike the ground"),
    "scorpion-sign": Row(OWN, r"mounts\.scorpion-sign-", 0.66, 1, 0.03, 10, 50, 3, 0.005, CODE, "the head", "wild, in the fight: a dry rattle, ever louder, as long as its raised tail trembles"),
    "scorpion-warns-left": Row(OWN, r"mounts\.scorpion-warns-left-", 0.49, 1, 0.04, 12, 50, 2, 0.01, CLIP, "the third foot on the left", "wild, with somebody on its back: a deep, coarse hiss, and then it stabs at them from the left"),
    "scorpion-warns-right": Row(OWN, r"mounts\.scorpion-warns-right-", 0.46, 1, 0.04, 12, 50, 2, 0.015, CLIP, "the third foot on the right", "the same from the right: a sharp, high hiss"),
    "scorpion-sand": Row(GAME, r"hit_tool_pickaxe_on_sand_0", 0.42, 0.75, 0.05, 4, 45, 2, 0.02, CLIP, "the head", "wild: its sting misses, and goes deep into the sand"),
    "scorpion-strains": Row(GAME, r"enemy_stinger_hit_voice_", 0.16, 0.65, 0.05, 4, 36, 2, 0.169, CLIP, "the head", "the same: it pulls at the sting that is stuck"),
    "scorpion-tears": Row(GAME, r"terrain_teardown_sand_big_0", 0.44, 0.85, 0.05, 4, 45, 2, 0.05, CLIP, "the head", "the same: the sting tears loose, and the sand flies"),
    "scorpion-wakes": Row(GAME, r"wildlife_scorpion_attack_0", 0.51, 0.8, 0.05, 8, 50, 2, 0.375, CLIP, "the head", "wild: somebody has come too near, and it gets up"),
    # ---- the croc
    "croc-step": Row(GAME, r"enemy_croc_footstep_\d", 0.041, 0.92, 0.08, 2, 28, 8, 0.043, CLIP, "the foot", "walk, backing, side steps, turns"),
    "croc-belly": Row(GAME, r"enemy_03_dig_run_0[2-6]\Z", 0.065, 1.05, 0.08, 2, 22, 4, 0.105, CLIP, "the middle of the body", "walk, turns, trot: belly and tail drag, once a stride"),
    "croc-trot": Row(GAME, r"enemy_croc_footstep_\d", 0.059, 0.95, 0.08, 2, 34, 8, 0.042, CLIP, "the foot", "trot"),
    "croc-run": Row(GAME, r"enemy_croc_footstep_\d", 0.093, 0.92, 0.08, 3, 48, 8, 0.043, CLIP, "the foot", "gallop, landing at a run, stop"),
    "croc-leap": Row(GAME, r"enemy_croc_jump_whoosh_attack_", 0.12, 1, 0.05, 3, 40, 3, 0.07, CLIP, "the middle of the body", "it leaves the ground"),
    "croc-land": Row(GAME, r"enemy_croc_footstep_land_0[14578]\Z", 0.16, 1, 0.05, 3, 48, 3, 0.08, CLIP, "the chest", "it lands"),
    "croc-falls": Row(GAME, r"enemy_croc_bodyfall_", 0.19, 1, 0.05, 3, 48, 3, 0.17, CLIP, "the chest", "it falls in death"),
    "croc-breath": Row(GAME, r"enemy_croc_breath_", 0.059, 0.9, 0.05, 1, 14, 2, 0.089, CLIP, "the head", "it stands: a breath; it pulls up out of breath"),
    "croc-rumble": Row(GAME, r"croc_growl_rattle_0[1-4]\Z", 0.16, 0.95, 0.04, 3, 38, 2, 0.042, CODE, "the head", "calm: it has come, or trusts somebody"),
    "croc-hiss": Row(GAME, r"enemy_croc_tense_0[24]\Z", 0.099, 0.92, 0.04, 4, 40, 2, 0.076, CLIP, "the head", "angry: something is near"),
    "croc-roar": Row(GAME, r"croc_land_taunt_", 0.61, 0.95, 0.03, 8, 90, 2, 0.116, CODE, "the head", "it answers its owner's call; the word to run"),
    "croc-hurt": Row(GAME, r"enemy_croc_hit_", 0.22, 0.95, 0.05, 4, 45, 2, 0.063, CLIP, "the head", "it is hit"),
    "croc-dies": Row(GAME, r"enemy_croc_die_0", 0.21, 0.92, 0.03, 4, 45, 2, 0.207, CLIP, "the head", "it falls"),
    "croc-snap": Row(GAME, r"enemy_croc_attack_snap_0[34]\Z", 0.47, 0.95, 0.04, 4, 50, 3, 0.2, CODE, "the creature struck", "its jaws close on somebody"),
    "croc-swim-fast": Row(GAME, r"croc_whoosh_lucas_|player_water_swim_dash_0[23]\Z", 0.11, 0.9, 0.07, 4, 45, 6, 0.067, CLIP, "the middle of the body", "swimming fast: each stroke of the tail"),
    "croc-under": Row(GAME, r"croc_underwater_sprint_", 0.15, 0.92, 0.06, 4, 40, 4, 0.13, CLIP, "the middle of the body", "under water: each stroke of the tail"),
    "croc-clap": Row(GAME, r"prop_bone_hit_big_default_0[123]\Z", 0.33, 0.85, 0.04, 4, 50, 3, 0.024, CLIP, "the head", "its jaws clap shut, dry and hard: the teeth"),
    "croc-jaws": Row(GAME, r"weapon_block_blunt_wood_0[456]\Z", 0.18, 0.7, 0.04, 4, 50, 3, 0.086, CLIP, "the head", "the same: the hollow of its mouth"),
    "croc-catch": Row(GAME, r"weapon_block_blunt_wood_0[456]\Z", 0.071, 0.8, 0.04, 3, 30, 2, 0.075, CLIP, "the head", "it catches the meat it has tossed: its teeth again, softer"),
    "croc-meal": Row(GAME, r"tool_pickaxe_hit_terrain_mud_0[12378]\Z", 0.14, 0.8, 0.06, 2, 24, 1, 0.062, CODE, "before its head, on the ground", "somebody lays raw meat down for it on the bank: soft and wet"),
    "croc-wet": Row(GAME, r"hit_bite_on_flesh_", 0.14, 0.7, 0.06, 2, 26, 2, 0.057, CLIP, "the head", "it eats: it throws the meat about in its jaws"),
    "croc-gulp": Row(GAME, r"terrain_mud_bubble_vfx_pop_0[1-3]\Z", 0.42, 0.75, 0.06, 2, 20, 3, 0.093, CLIP, "the head", "the same: it swallows"),
    "croc-growl": Row(GAME, r"croc_growl_rattle_0[12]\Z", 0.2, 0.9, 0.04, 4, 45, 2, 0.03, CLIP, "the head", "it is about to roll, or strains: a deep rattle"),
    "croc-slide": Row(GAME, r"croc_mud_layered_0[1368]\Z", 0.18, 0.85, 0.05, 3, 40, 2, 0.06, CLIP, "the middle of the body", "its belly over the bank, as it pushes itself off or wrenches at something"),
    "croc-plunge": Row(GAME, r"player_impact_water_0[1-3]\Z", 0.42, 0.75, 0.05, 4, 55, 1, 0.067, CLIP, "the middle of the body", "it goes into the water, backwards"),
    "croc-swirl": Row(GAME, r"enemy_lizard_melee_attack_whoosh_underwater_0", 0.3, 0.65, 0.05, 4, 45, 2, 0.092, CLIP, "the middle of the body", "it rolls: the water it takes round with it"),
    "croc-turns": Row(GAME, r"enemy_lizard_melee_attack_whoosh_underwater_0", 0.27, 0.95, 0.05, 4, 45, 3, 0.063, CLIP, "the middle of the body", "over and over in the water: each time round"),
    "croc-lurks": Row(GAME, r"enemy_croc_underwater_lurk_oneshot_0[2-5]\Z", 0.1, 0.9, 0.04, 3, 30, 2, 0.3, CLIP, "the head", "under water with somebody on its back, before the next roll"),
    "croc-bubbles": Row(GAME, r"player_water_swim_underwater_sprint_0[356]\Z", 0.14, 1, 0.05, 3, 40, 1, 0.03, CLIP, "the head", "a long breath out under water: it gives up"),
    "croc-bubble": Row(GAME, r"Terrain_vfx_bubbles_mud_0[1-6]\Z", 0.13, 0.7, 0.08, 2, 30, 4, 0.071, CLIP, "the head", "a little air after a roll; the big bubbles as it gives up"),
    "croc-gasps": Row(GAME, r"enemy_croc_breath_0[1246]\Z", 0.14, 0.8, 0.05, 3, 34, 1, 0.125, CLIP, "the head", "it has come up: one hard breath"),
    "croc-rises": Row(GAME, r"player_water_jump_out_0", 0.19, 0.8, 0.05, 3, 40, 1, 0.03, CLIP, "the middle of the body", "it comes up, and the water runs off its back"),
    # ---- in the water, for all of them
    "dive": Row(GAME, r"enemy_crocodile_big dive_attack_plash_", 0.36, 1, 0.04, 5, 60, 2, 0.06, CODE, "the animal", "it goes under"),
    "surface": Row(GAME, r"player_water_jump_out_", 0.39, 0.85, 0.05, 5, 50, 2, 0.024, CODE, "the animal", "it comes up"),
    "paddle": Row(GAME, r"player_water_swim_idle_", 0.11, 0.85, 0.1, 2, 22, 6, 0.259, CLIP, "the middle of the body", "swimming: each stroke, any of the five"),
    "tread": Row(GAME, r"player_water_swim_idle_", 0.064, 0.75, 0.1, 1, 14, 4, 0.293, CLIP, "the middle of the body", "afloat on the spot"),
    # ---- the turtle
    "turtle-step": Row(GAME, r"enemy_lizard_huge_footstep_", 0.12, 0.82, 0.06, 3, 40, 8, 0.061, CLIP, "the foot", "walk and its hurried walk, stop: one heavy foot"),
    "turtle-ground": Row(GAME, r"enemy_ogre_foley_", 0.055, 0.8, 0.08, 2, 20, 6, 0.05, CLIP, "the foot", "the same: the ground gives under each foot"),
    "turtle-land": Row(GAME, r"player_pet_yak_bodyfall_", 0.28, 0.72, 0.05, 4, 55, 3, 0.056, CLIP, "the chest", "it lands"),
    "turtle-falls": Row(GAME, r"enemy_lizard_huge_bodyfall_sand_", 0.26, 1, 0.05, 4, 55, 3, 0.27, CLIP, "the chest", "it falls in death"),
    "turtle-shell": Row(GAME, r"prop_shell_big_place_|prop_shell_big_teardown_0[12]\Z", 0.34, 0.72, 0.06, 3, 40, 3, 0.069, CLIP, "the chest", "a blow on its shell; it lands"),
    "turtle-breath": Row(OWN, r"mounts\.turtle-breath-", 0.058, 0.92, 0.04, 1, 14, 2, 0.239, CLIP, "the head", "it stands: a long breath; it pulls up out of breath"),
    "turtle-sigh": Row(OWN, r"mounts\.turtle-breath-", 0.14, 1, 0.04, 3, 32, 2, 0.22, CODE, "the head", "calm: it has come, or trusts somebody"),
    "turtle-hiss": Row(OWN, r"mounts\.turtle-hiss-", 0.16, 0.95, 0.04, 4, 40, 2, 0.158, CLIP, "the head", "angry: something is near"),
    "turtle-call": Row(OWN, r"mounts\.turtle-groan-", 0.48, 0.8, 0.03, 8, 85, 2, 0.15, CODE, "the head", "it answers its owner's call; the word to run"),
    "turtle-hurt": Row(OWN, r"mounts\.turtle-groan-", 0.33, 1, 0.05, 4, 45, 2, 0.12, CLIP, "the head", "it is hit"),
    "turtle-dies": Row(OWN, r"mounts\.turtle-groan-", 0.3, 0.72, 0.03, 4, 45, 2, 0.167, CLIP, "the head", "it falls"),
    "turtle-swim-fast": Row(GAME, r"player_water_swim_dash_0", 0.082, 0.8, 0.06, 4, 45, 6, 0.05, CLIP, "the middle of the body", "swimming fast: each stroke of the flippers"),
    "turtle-sleeps": Row(OWN, r"mounts\.turtle-breath-", 0.1, 0.78, 0.03, 3, 30, 1, 0.282, CLIP, "the head", "it sleeps, an island in the water: one slow, deep breath, by which one finds it"),
    "turtle-laps": Row(GAME, r"amb_water_lap_0[125]\Z", 0.2, 0.95, 0.05, 2, 24, 2, 0.4, CLIP, "the middle of the body", "the same: the water laps at its shell"),
    "turtle-bite": Row(GAME, r"mine_plant_juicy_0", 0.079, 0.8, 0.06, 2, 18, 2, 0, CLIP, "the head", "it eats water plants: its beak closes on them"),
    "turtle-tears": Row(GAME, r"harvest_item_algae_underwater_0[123]\Z", 0.14, 0.9, 0.05, 2, 22, 1, 0.22, CLIP, "the head", "the same: it tears them off"),
    "turtle-chews": Row(GAME, r"mine_plant_juicy_0", 0.044, 0.65, 0.08, 1, 14, 2, 0, CLIP, "the head", "the same: it chews, four times"),
    "turtle-snort": Row(GAME, r"player_pet_yak_idle_snort_0[157]\Z", 0.25, 0.8, 0.04, 3, 36, 1, 0.212, CLIP, "the head", "it wakes, and blows"),
    "turtle-runs": Row(GAME, r"player_water_jump_out_0", 0.15, 0.7, 0.05, 3, 34, 1, 0.03, CLIP, "the middle of the body", "the same: it rises, and the water runs off its shell"),
    "turtle-grunt": Row(OWN, r"mounts\.turtle-word-", 0.15, 0.72, 0.03, 2, 26, 1, 0.167, CLIP, "the head", "it trusts somebody: a low, short word, and it tips its shell for them"),
    # ---- the dragon
    "dragon-step": Row(GAME, r"enemy_vukamama_footstep_0[1-4]\Z", 0.34, 0.88, 0.05, 12, 90, 6, 0.034, CLIP, "the foot", "on the ground: each hind foot"),
    "dragon-hand": Row(GAME, r"midboss_01_footstep_", 0.23, 0.85, 0.05, 10, 70, 6, 0.012, CLIP, "the wing hand", "on the ground: each wing hand"),
    "dragon-touch": Row(GAME, r"enemy_fog_dragon_land_hard_", 0.91, 0.92, 0.04, 15, 110, 2, 0.076, CLIP, "the middle of the body", "her feet take her weight as she comes down softly"),
    "dragon-sinks": Row(GAME, r"enemy_lizard_huge_bodyfall_sand_", 0.17, 0.75, 0.04, 10, 60, 2, 0.36, CLIP, "the chest", "her breast comes down to the ground"),
    # At home. The air, weight and water all stop by the edge of the stable. No loops, even in her sleep.
    "dragon-roost-hand": Row(DRAGON, r"dragon\.roost-hand-", .23, 1, 0, 5, 27, 4, .08, CLIP, "the wing hand", "she puts a hand into the straw"),
    "dragon-roost-settle": Row(DRAGON, r"dragon\.roost-settle\Z", .30, 1, 0, 5, 27, 3, .14, CLIP, "the chest", "she sinks onto her breast"),
    "dragon-roost-lift": Row(DRAGON, r"dragon\.roost-lift\Z", .19, 1, 0, 5, 27, 3, .13, CLIP, "the chest", "she pushes herself up"),
    "dragon-roost-chin": Row(DRAGON, r"dragon\.roost-hand-", .085, 1, 0, 5, 27, 3, .08, CLIP, "the head", "her chin settles beside her hand"),
    "dragon-roost-in": Row(DRAGON, r"dragon\.roost-in-", .088, 1, 0, 5, 27, 3, 0, CLIP, "her mouth", "in her sleep, while her ribs rise"),
    "dragon-roost-out": Row(DRAGON, r"dragon\.roost-out-", .135, 1, 0, 5, 27, 3, 0, CLIP, "her mouth", "asleep she breathes out, sometimes with a low rumble"),
    "dragon-roost-nose": Row(DRAGON, r"dragon\.roost-nose-[123]\Z", .085, 1, 0, 5, 27, 3, 0, "clip event and C#", "her mouth", "awake she breathes through her nose"),
    "dragon-roost-murmur": Row(DRAGON, r"dragon\.roost-nose-", .11, 1, 0, 5, 27, 3, 0, "clip event and C#", "her mouth", "one breath in four can carry a growl"),
    "dragon-roost-yawn": Row(DRAGON, r"dragon\.roost-yawn\Z", .30, 1, 0, 5, 27, 3, .22, CLIP, "her mouth", "she sighs as she falls asleep and yawns on waking"),
    "dragon-roost-lap": Row(DRAGON, r"dragon\.roost-lap-", .065, 1, 0, 5, 27, 4, .08, CLIP, "her mouth", "she laps at the water"),
    "dragon-roost-bite": Row(DRAGON, r"dragon\.roost-bite-", .038, 1, 0, 5, 27, 3, .35, CLIP, "her mouth", "she takes a mouthful from the trough"),
    "dragon-roost-swallow": Row(DRAGON, r"dragon\.roost-swallow\Z", .08, 1, 0, 5, 27, 3, .16, CLIP, "her throat", "she lifts her head and swallows"),
    # What each blow of hers on the ground says (HERS below). Deep, all of it, and each another one: one hears which of them comes.
    "dragon-swing": Row(DRAGON, r"dragon\.swings-", 0.80, 1.00, 0.03, 15, 95, 2, 0.72, CLIP, "the wing's hand", "her wing sweeps over the ground: a rush that grows until it is there"),
    "dragon-lays": Row(GAME, r"enemy_fog_dragon_flap_0[247]\Z", 0.50, 0.66, 0.04, 12, 80, 3, 0.02, CLIP, "the wing's hand", "the wing slaps down on the ground at the end of it, and both of them after her gust"),
    "dragon-slam": Row(GAME, r"enemy_ogre_slam_impact_0[13]\Z", 0.62, 0.66, 0.03, 20, 140, 2, 0.02, CLIP, "the chest", "both her hands strike the ground at once: one deep thump"),
    "dragon-spits": Row(DRAGON, r"dragon\.spits-", 1.00, 1.00, 0.04, 20, 120, 3, 0.0, CLIP, "her mouth", "a gob of fire leaves her throat"),
    "dragon-gust": Row(GAME, r"enemy_fog_dragon_lift_off_0[123]\Z", 1.00, 0.95, 0.03, 20, 130, 1, 0.25, CLIP, "the chest", "the wind of both her wings strikes, a moment before the wings do"),
    "dragon-coughs": Row(DRAGON, r"dragon\.coughs-", 0.90, 1.00, 0.03, 20, 120, 1, 0.0, CLIP, "her head", "struck in the throat she chokes on her fire: one deep cough"),
    "dragon-breathes": Row(DRAGON, r"dragon\.breaths-[12]\Z", 0.50, 1.00, 0.07, 6, 42, 1, 0.05, CLIP, "her mouth", "she lies beaten and still breathes: a long breath, and silence after it"),
    "dragon-breathes-short": Row(DRAGON, r"dragon\.breaths-[34]\Z", 0.42, 1.00, 0.09, 6, 42, 1, 0.05, CLIP, "her mouth", "the same, every other one: a short breath"),
    "dragon-jaws": Row(GAME, r"weapon_block_blunt_wood_0[456]\Z", 0.58, 0.55, 0.04, 10, 70, 2, 0.155, CLIP, "her mouth", "her jaws clap shut in a bite: the hollow of her mouth, low and hard"),
    "dragon-teeth": Row(GAME, r"prop_bone_hit_big_default_0[123]\Z", 0.45, 0.50, 0.04, 8, 55, 2, 0.08, CLIP, "her mouth", "the same moment: her teeth"),
    "dragon-tail": Row(DRAGON, r"dragon\.scrapes-", 0.60, 1.00, 0.05, 10, 75, 1, 0.05, CLIP, "the tail", "her tail has come down after a lash, and drags over the earth"),
    # ---- the trap for her (TRAP below). Beside her own: her landing out of the sky lies at -19 dB, her feet as she comes down softly at -26, a step at -29; the net on her at -19, all of it bursting at -15, a bar at -26.
    "trap-core": Row(GAME, r"enemy_lizard_huge_attack_obsidian_shatter_", 0.71, 0.92, 0.04, 15, 120, 1, 0.02, CLIP, "the nearer post", "the core bursts: glass, and a deep crack in it"),
    "trap-post": Row(GAME, r"enemy_scavenger_crossbow_shot_", 0.4, 0.55, 0.04, 12, 100, 2, 0.1, CLIP, "the head of the post", "a post snaps back as it is let go, and the rope tears out of its wheel"),
    "trap-wheel": Row(GAME, r"trap_spike_move_0[13]\Z", 0.55, 0.8, 0.05, 8, 60, 2, 0.29, CLIP, "the head of the post", "its wheel runs"),
    "trap-net": Row(GAME, r"teardown_building_metal_large_", 0.65, 0.8, 0.05, 15, 120, 2, 0.09, CLIP, "her back", "the net strikes her, ropes and iron; it bursts: its iron"),
    "trap-net-weight": Row(GAME, r"place_building_metal_big_", 0.86, 0.75, 0.04, 15, 120, 2, 0.11, CLIP, "her back", "the net strikes her, or the ground: how heavy it is"),
    "trap-bar": Row(GAME, r"weapon_blunt_hit_hard_metal_", 0.17, 0.8, 0.08, 10, 90, 6, 0.035, CLIP, "the bar", "a bar of the net drives into the ground: a deep blow"),
    "trap-bar-ring": Row(GAME, r"shield_metal_medium_hit_", 0.2, 0.7, 0.08, 10, 90, 6, 0.12, CLIP, "the bar", "the next one: it rings"),
    "trap-scrap": Row(GAME, r"prop_metal_large_", 0.33, 0.78, 0.08, 10, 90, 6, 0.08, CLIP, "the bar", "another: it rattles; a strip or rag of the net lands with its bars"),
    "trap-hem": Row(GAME, r"enemy_fog_tentacle_slam_", 0.47, 0.8, 0.05, 10, 90, 4, 0.15, CLIP, "the hem", "the hem slaps down, or a rag"),
    "trap-creak": Row(GAME, r"cage_rope_stress_", 1.0, 0.65, 0.05, 12, 70, 2, 0.71, CLIP, "the chest", "she heaves, and the ropes creak"),
    "trap-creak-deep": Row(GAME, r"IO_ladder_creak_0[12457]\Z", 0.6, 0.55, 0.05, 12, 80, 2, 0.14, CLIP, "the chest", "the same, as they are tightest: the wood of it"),
    "trap-rope": Row(GAME, r"enemy_scavenger_whip_crack_0", 0.4, 0.7, 0.08, 12, 100, 6, 0.09, CLIP, "the rope", "a rope gives"),
    "trap-earth": Row(GAME, r"terrain_teardown_sand_big_", 0.48, 0.8, 0.06, 8, 60, 4, 0.03, CLIP, "the bar", "a bar is torn out of the ground"),
    "trap-tears": Row(GAME, r"block_straw_roof_teardown_big_", 0.83, 0.7, 0.05, 12, 100, 3, 0.09, CLIP, "the rent", "thick ropes tear, strand by strand"),
    "trap-bursts": Row(GAME, r"enemy_scav_deepforest_earthcracker_", 0.73, 0.95, 0.03, 20, 120, 2, 0.18, CLIP, "her back", "all of it bursts, as she tears loose: the blow under it"),
    "trap-bursts-ropes": Row(GAME, r"prop_wood_destruction_large_", 0.73, 0.8, 0.05, 20, 120, 2, 0.01, CLIP, "her back", "the same, and as it comes off a beaten one: the ropes"),
}  # end of ROWS

# ---------------------------------------------------------------------------------------------------------------- what is heard in which clip
# Clips by the gait or thing they are named after (`kin`). In each: a moment -> the cues it starts.
#   feet, fore, hind, middle   each foot, only those before or behind, or the two middle pairs of eight, where it comes down
#   first      the first foot of each stride, for what sounds once a stride
#   stroke     once a stride in the water
#   anything else is a moment out of the footfalls' file ("grunt", "landing", ...)
# With :0 behind it only the first of them in the clip, with :1 only the second, with :2- the third and all after it.
#   @ and seconds: just then, for what the file has no moment for (the four chews of a beak)
VOICE, TRUNK, MIDDLE = "Head", "Chest", "Pelvis"
SLOT = {"dig": "FootL", "grunt": VOICE, "exhale": VOICE, "blow": VOICE, "hit": TRUNK, "landing": TRUNK, "bodyfall": TRUNK, "headfall": TRUNK, "takeoff": MIDDLE, "stroke": MIDDLE, "first": MIDDLE,
        "hiss": VOICE, "growl": VOICE, "sniff": VOICE, "bite": VOICE, "graze_pull": VOICE, "chew": VOICE, "chuff": VOICE, "purr": VOICE, "swing": "FootR", "snow": MIDDLE,
        "tug": VOICE, "free": VOICE, "chuckle": VOICE, "yip": VOICE, "whine": VOICE, "shake": TRUNK, "drop": VOICE, "scrape": VOICE}
CROC = {"hit": VOICE, "blow": MIDDLE}   # its own are other moments: the jaws, and the water it throws round
AT = {"scorpion-warns-left": "Generic06", "scorpion-warns-right": "Generic08", "scorpion-tears": VOICE, "croc-gulp": VOICE, "croc-bubble": VOICE, "turtle-chews": VOICE}   # where one sound comes from, whatever its moment says; else, at given seconds, the middle of the body. The two warnings: the third foot on that side, the farthest out
FEET = ("FootL", "FootR", "FootRL", "FootRR", "Generic06", "Generic08", "Generic10", "Generic12")   # the slot of each foot, in the order of the legs (art/kit/game.py)
FOUR, EIGHT = ("lf", "rf", "lh", "rh"), ("l1", "r1", "l2", "r2", "l3", "r3", "l4", "r4")
WATER = {"swim": {"stroke": ["paddle"]}, "tread": {"stroke": ["tread"]}}
HEARD = {
    "leopard": WATER | {
        "walk": {"feet": ["leopard-step", "leopard-brush"]},
        "trot": {"feet": ["leopard-trot", "leopard-brush"]},
        "gallop": {"feet": ["leopard-run"], "hind": ["leopard-rush"]},
        "idle": {"feet": ["leopard-step"], "exhale:0": ["leopard-purr"]},
        "idle_stretch": {"feet": ["leopard-step"], "exhale:0": ["leopard-purr"]},
        "idle_knead": {"feet": ["leopard-step", "leopard-brush"], "exhale:0": ["leopard-purr"]},
        "alert": {"exhale:0": ["leopard-growl"]},
        "jump": {"takeoff": ["leopard-leap"]},
        "leap_spring": {"takeoff": ["leopard-leap", "leopard-effort"]},
        "land": {"landing": ["leopard-land"]},
        "leap_land": {"landing": ["leopard-land"], "feet": ["leopard-run"]},
        "leap_land_hard": {"landing": ["leopard-land"], "feet": ["leopard-run"]},
        "land_run": {"landing": ["leopard-land"], "feet": ["leopard-run"]},
        "pounce_spring": {"takeoff": ["leopard-leap"]},          # no voice: she would warn it
        "pounce_push": {"takeoff": ["leopard-leap"]},
        "pounce_run": {"takeoff": ["leopard-leap"], "feet": ["leopard-run"]},   # `feet`: her last steps out of the gallop
        "pounce_hit": {"hit": ["leopard-land"], "grunt": ["leopard-growl"], "feet": ["leopard-step"]},
        "pounce_rake": {"grunt": ["leopard-growl"], "landing": ["leopard-land"], "feet": ["leopard-step"]},
        "pounce_miss": {"landing": ["leopard-land"], "feet": ["leopard-run"], "hind": ["leopard-rush"]},
        "idle_watch": {"feet": ["leopard-step"]},                # and no purr: she has seen something
        # The wild one, and how she is won.
        "stalk": {"feet": ["leopard-snow"]},
        "crouch": {"exhale": ["leopard-breath"]},
        "crouch_wiggle": {"feet:0": ["leopard-tread"], "feet:1": ["leopard-tread"], "feet:2": ["leopard-tread-hard"], "feet:3": ["leopard-tread-hard"], "feet:4-": ["leopard-press"]},   # and nothing at all after the last paw, no breath either: the silence says she is about to leap
        "whirl": {"feet": ["leopard-skid"], "snow": ["leopard-spray"], "exhale": ["leopard-effort"]},
        "throw": {"growl": ["leopard-snarl"], "swing": ["leopard-swing"], "landing": ["leopard-land"], "exhale": ["leopard-blow"], "feet": ["leopard-run"], "hind": ["leopard-rush"]},   # somebody on her back who can't hold on
        "hiss": {"hiss:0": ["leopard-hiss"], "hiss:1": ["leopard-spit"], "swing": ["leopard-swing"], "feet": ["leopard-tread-hard"], "exhale": ["leopard-breath"]},
        "sit_down": {"feet": ["leopard-tread"], "exhale": ["leopard-breath"]},
        "sit_up": {"feet": ["leopard-tread"], "exhale": ["leopard-breath"]},
        "sit_watch": {"exhale": ["leopard-breath"]},             # after she has eaten, the code has her purr (Call.Purrs)
        "eat_hand": {"feet": ["leopard-tread"], "sniff": ["leopard-sniff"], "bite": ["leopard-bite"], "graze_pull": ["leopard-pull"], "chew:0": ["leopard-chew"], "chuff": ["leopard-chuff"], "purr": ["leopard-purrs"]},
        "step_off": {"feet": ["leopard-snow"], "exhale": ["leopard-breath"]},
        "startle": {"grunt": ["leopard-snarl"], "takeoff": ["leopard-leap"], "landing": ["leopard-land"], "feet": ["leopard-tread-hard"], "snow": ["leopard-spray"], "exhale": ["leopard-blow"]},
        "shake": {"snow": ["leopard-spray"], "exhale": ["leopard-breath"]},
        "rub": {"feet": ["leopard-snow"], "chuff": ["leopard-chuff"], "purr": ["leopard-purrs"], "exhale": ["leopard-breath"]},   # her fur along somebody's clothes (`stroke`) stays silent: the purr is over it
        "hit": {"grunt": ["leopard-hurt"]},
        "death": {"grunt": ["leopard-dies"], "bodyfall": ["leopard-falls"]},
    },
    "fox": WATER | {
        "walk": {"feet": ["fox-step"]},
        "trot": {"feet": ["fox-trot"]},
        "gallop": {"fore": ["fox-run"], "hind": ["fox-run", "fox-rush"]},
        "idle": {"feet": ["fox-step"]},
        "idle_look": {"exhale:0": ["fox-sniff"]},
        "alert": {"exhale:0": ["fox-chatter"]},
        "jump": {"takeoff": ["fox-leap"]},
        "leap_spring": {"takeoff": ["fox-leap"]},
        "land": {"landing": ["fox-land"]},
        "leap_land": {"landing": ["fox-land", "fox-pounce"], "feet": ["fox-trot"]},
        "leap_land_hard": {"landing": ["fox-land", "fox-pounce"], "feet": ["fox-trot"]},
        "land_run": {"landing": ["fox-land"], "feet": ["fox-run"]},
        "hit": {"grunt": ["fox-hurt"]},
        "death": {"grunt": ["fox-dies"], "bodyfall": ["fox-pounce"]},
        # The thief's game. What it does to leaves or to snow (fox-dives-, -stirs-, -out-) the code plays: both coats share these clips, and only the code knows the thicket.
        "snatch": {"tug": ["fox-tug", "fox-tug-leather"], "free": ["fox-free", "fox-tug-leather"], "feet": ["fox-trot"]},
        "whirl": {"chuckle": ["fox-chuckle"], "feet": ["fox-run"]},
        "dive_in": {"landing": ["fox-land"], "exhale": ["fox-breath"], "chuckle": ["fox-chuckle"]},
        "look_back": {"exhale": ["fox-breath"], "feet": ["fox-trot"]},   # its whine is the code's: every other round
        "found": {"yip": ["fox-yip"], "landing": ["fox-land"], "shake": ["fox-shake"], "chuckle": ["fox-chuckle"], "feet": ["fox-step"]},
        # At work with its rider: its nose, and what it digs up. One take of the sniffing holds three.
        "scent": {"sniff:0": ["fox-sniff"], "sniff:3": ["fox-sniff"], "feet": ["fox-step"]},
        "scent_walk": {"sniff:0": ["fox-sniff"], "sniff:3": ["fox-sniff"], "feet": ["fox-step"]},
        "dig": {"dig": ["fox-digs"], "sniff:0": ["fox-sniff"]},
        "dig_find": {"tug": ["fox-breath"], "free": ["fox-uproots"], "shake": ["fox-shake"], "chuckle": ["fox-chuckle"], "feet": ["fox-step"]},
        "lay_down": {"drop": ["fox-boot"], "scrape": ["fox-scrape"], "whine": ["fox-whine"], "feet": ["fox-step"]},
        "sit_watch": {"exhale": ["fox-breath"], "feet": ["fox-step"]},
    },
    "scorpion": WATER | {
        "walk": {"feet": ["scorpion-tick"], "middle": ["scorpion-foot"]},
        "gallop": {"feet": ["scorpion-tick-run"], "middle": ["scorpion-foot-run"]},
        "idle": {"feet": ["scorpion-tick"]},
        "alert": {"feet": ["scorpion-tick"], "exhale:0": ["scorpion-hiss"]},
        "jump": {"takeoff": ["scorpion-leap"]},
        "land": {"landing": ["scorpion-land"], "feet": ["scorpion-tick-run"], "middle": ["scorpion-foot-run"]},
        "land_run": {"landing": ["scorpion-land"], "feet": ["scorpion-tick-run"]},
        "claws": {"blow": ["scorpion-claws"], "feet": ["scorpion-tick-run"]},
        "sting": {"blow": ["scorpion-tail", "scorpion-sting"], "feet": ["scorpion-tick-run"]},
        "sting_miss": {"blow": ["scorpion-tail", "scorpion-sand"], "grunt": ["scorpion-strains"], "feet": ["scorpion-tick-run"]},   # no hiss as it draws back: `sting` has none, and it would tell which of the two comes
        "sting_strike": {"blow": ["scorpion-tail", "scorpion-sting"], "feet": ["scorpion-tick-run"]},                                 # sting_ready before it is silent: the code starts scorpion-sign with the trembling
        "sting_strike_miss": {"blow": ["scorpion-tail", "scorpion-sand"], "grunt": ["scorpion-strains"], "feet": ["scorpion-tick-run"]},
        "sting_stuck": {"grunt": ["scorpion-hiss"]},
        "sting_free": {"grunt": ["scorpion-strains"], "@.50": ["scorpion-tears"], "feet": ["scorpion-tick"]},
        "stab_left": {"exhale": ["scorpion-warns-left"], "blow": ["scorpion-tail"]},     # only the air: what it strikes comes from the code
        "stab_right": {"exhale": ["scorpion-warns-right"], "blow": ["scorpion-tail"]},
        "guard_hit": {"grunt": ["scorpion-shell"]},
        "lie_down": {"feet": ["scorpion-tick"], "bodyfall": ["scorpion-foot-run"]},
        "get_up": {"grunt": ["scorpion-wakes"], "feet": ["scorpion-tick"]},
        "hit": {"grunt": ["scorpion-hurt", "scorpion-shell"]},
        "death": {"grunt": ["scorpion-dies"], "bodyfall": ["scorpion-falls"]},
    },
    "croc": WATER | {
        "walk": {"feet": ["croc-step"], "first": ["croc-belly"]},
        "trot": {"feet": ["croc-trot"], "first": ["croc-belly"]},
        "gallop": {"feet": ["croc-run"]},
        "idle": {"exhale:0": ["croc-breath"]},
        "alert": {"exhale:0": ["croc-hiss"]},
        "jump": {"takeoff": ["croc-leap"]},
        "land": {"landing": ["croc-land"]},
        "land_run": {"landing": ["croc-land"], "feet": ["croc-run"]},
        "swim_fast": {"stroke": ["croc-swim-fast"]},
        "dive": {"stroke": ["croc-under"]},
        "hit": {"grunt": ["croc-hurt"]},
        "death": {"grunt": ["croc-dies"], "bodyfall": ["croc-falls"]},
        # Meat at the water's edge, and a ride without a saddle: `hit` is its jaws, `blow` the water it throws round.
        "meat_in": {"takeoff": ["croc-belly"], "hit:0": ["croc-clap", "croc-jaws"], "hit:1": ["croc-wet", "croc-catch"], "bodyfall": ["croc-belly"]},
        "meat": {"hit": ["croc-wet"], "exhale": ["croc-breath"]},
        "meat_out": {"hit": ["croc-clap", "croc-jaws"], "@.78 1.08 1.42": ["croc-gulp"], "exhale": ["croc-breath"]},
        "buck_in": {"grunt": ["croc-hiss"], "takeoff": ["croc-slide"], "blow": ["croc-plunge"]},
        "buck_set": {"exhale": ["croc-lurks"]},
        "buck": {"grunt:0": ["croc-growl"], "blow:0": ["croc-swirl", "croc-under"], "blow:1": ["croc-under"], "grunt:1": ["croc-growl"], "exhale": ["croc-bubble"]},
        "buck_won": {"grunt": ["croc-growl"], "exhale:0": ["croc-bubbles"], "@1.15 1.45 1.7 2.05 2.45": ["croc-bubble"], "exhale:1": ["croc-rises", "croc-gasps"]},
        # The death roll, on land and in the water, and its jaws shut on nothing. In the water it goes round three times.
        "roll": {"takeoff": ["croc-leap"], "hit": ["croc-clap", "croc-jaws"], "grunt": ["croc-growl"], "blow": ["croc-slide"], "exhale": ["croc-breath"]},
        "roll_miss": {"takeoff": ["croc-leap"], "hit": ["croc-clap", "croc-jaws"], "exhale": ["croc-breath"]},
        "roll_water_miss": {"takeoff": ["croc-under"], "hit": ["croc-clap", "croc-jaws"], "exhale": ["croc-breath"]},
        "roll_water": {"takeoff": ["croc-under"], "hit": ["croc-clap", "croc-jaws"], "grunt": ["croc-growl"], "@.55": ["croc-under"], "@.55 1.44 2.35": ["croc-turns"], "exhale": ["croc-breath"]},
        "roll_water_slip": {"takeoff": ["croc-under"], "hit": ["croc-clap", "croc-jaws"], "grunt": ["croc-growl"], "@.55": ["croc-turns", "croc-under"], "exhale": ["croc-breath"]},
    },
    "turtle": WATER | {
        "walk": {"feet": ["turtle-step", "turtle-ground"]},
        "trot": {"feet": ["turtle-step", "turtle-ground"]},
        "idle": {"exhale:0": ["turtle-breath"]},
        "alert": {"exhale:0": ["turtle-hiss"]},
        "jump": {"exhale:0": ["turtle-breath"]},
        "stop": {"feet": ["turtle-step", "turtle-ground"]},
        "land": {"landing": ["turtle-land", "turtle-shell"]},
        "land_run": {"landing": ["turtle-land", "turtle-shell"], "feet": ["turtle-step"]},
        "swim_fast": {"stroke": ["turtle-swim-fast"]},
        "hit": {"grunt": ["turtle-hurt", "turtle-shell"]},
        "death": {"grunt": ["turtle-dies"], "bodyfall": ["turtle-falls", "turtle-shell"]},
        # A huff as it draws in, and its shell comes down on the ground.
        "shell": {"exhale:0": ["turtle-breath"], "bodyfall": ["turtle-shell"]},
        "shell_hit": {"grunt": ["turtle-shell"]},
        "shell_water_hit": {"grunt": ["turtle-shell"]},
        # An island asleep in the water; it eats without waking, wakes, and trusts somebody.
        "doze": {"exhale": ["turtle-sleeps"], "@.4 4.6": ["turtle-laps"]},
        "doze_eat": {"exhale": ["turtle-breath"], "graze_pull:0": ["turtle-bite"], "graze_pull:1": ["turtle-tears"], "@2.15 2.75 3.35 3.95": ["turtle-chews"], "@.4": ["turtle-laps"]},
        "wake": {"exhale:0": ["turtle-snort"], "@1.6": ["turtle-runs"], "exhale:1": ["turtle-breath"]},
        "trust": {"exhale": ["turtle-breath"], "grunt": ["turtle-grunt"], "@3.1": ["tread"]},
    },
}
SAME = {"canter": "gallop", "run": "gallop", "stop": "gallop", "leap": "jump", "strafe": "walk", "turn": "walk", "claw": "claws", "doze_peek": "doze_eat"}   # a clip that sounds like another
OWN_KIN = ("scent_walk", "dig_find", "leap_spring", "leap_land_hard", "leap_land", "leap_fly", "leap_gather", "land_run", "idle_stretch", "idle_knead", "idle_look", "idle_winded", "swim_fast", "sting_miss", "sting_ready", "sting_strike_miss", "sting_strike", "sting_stuck", "stab_left", "stab_right",
           "sting_free", "guard_hit", "tail_down", "pounce_spring", "pounce_push", "pounce_run", "pounce_fly", "pounce_hit", "pounce_rake", "pounce_miss", "idle_watch", "crouch_wiggle", "sit_down", "sit_up", "sit_watch", "eat_hand", "step_off", "look_back", "lay_down", "lie_down", "get_up", "shell_hit", "shell_water_hit",
           "meat_in", "meat_out", "dive_in", "buck_in", "buck_set", "buck_won", "roll_miss", "roll_water_miss", "roll_water_slip", "roll_water", "doze_eat", "doze_peek")
# Clips nobody hears: in the air or held still, poses, and what the server lets one hear (HorseSoundDirector: the breath after a gallop). The guard at a walk or run
# (guard_walk, guard_run) lies over that gait, whose own clip says the steps.
STILL = ("fall", "leap_fly", "leap_gather", "pounce_fly", "idle_winded", "idle_look", "guard", "lie", "stay", "still", "sting_ready", "tail_down", "low", "hide", "hush")

# The dragon on her feet: moments of models/dragon-flight.json -> cue and slot (blocks/dragon.bodies.json). Two feet that strike within a few hundredths are heard as one.
HER_FEET = {"leftFootStrikes": ("dragon-step", "FootL"), "rightFootStrikes": ("dragon-step", "FootR"), "leftHandStrikes": ("dragon-hand", "FootRL"), "rightHandStrikes": ("dragon-hand", "FootRR"),
            "breastSinks": ("dragon-sinks", "Chest"), "breastFalls": ("dragon-sinks", "Chest"), "feetStrike": ("dragon-touch", "Pelvis"),
            "jumps": ("dragon-step", "Pelvis")}                  # both feet push her off the ground
# And what a blow of hers says: clip -> (moment, which of them, so much later, cue, slot). A wing is heard at its outermost hand, the tail at its middle.
HERS = {
    "swipe_left": [("blow", 0, .18, "dragon-swing", "HandPalmL"), ("wingLies", 0, 0, "dragon-lays", "HandPalmL")],
    "swipe_right": [("blow", 0, .18, "dragon-swing", "HandPalmR"), ("wingLies", 0, 0, "dragon-lays", "HandPalmR")],
    "swipe_both": [("blow", 0, .12, "dragon-swing", "HandPalmL"), ("blow", 0, .16, "dragon-swing", "HandPalmR"), ("wingsLie", 0, 0, "dragon-lays", "HandPalmL"), ("wingsLie", 0, .03, "dragon-lays", "HandPalmR")],
    "slam": [("leftHandStrikes", 0, 0, "dragon-slam", "Chest")], "slam_again": [("leftHandStrikes", 0, 0, "dragon-slam", "Chest")],
    "spit": [("spits", 0, 0, "dragon-spits", "Generic01")], "spit_air": [("spits", 0, 0, "dragon-spits", "Generic01")], "spit_up": [("spits", i, 0, "dragon-spits", "Generic01") for i in range(3)],
    "gust": [("blow", 0, 0, "dragon-gust", "Chest"), ("wingsStrike", 0, 0, "dragon-lays", "HandPalmL"), ("wingsStrike", 0, .03, "dragon-lays", "HandPalmR")],
    "chokes": [("coughs", 0, 0, "dragon-coughs", "Head")], "net_chokes": [("coughs", 0, 0, "dragon-coughs", "Head")],
    "dazed_in": [("breathesOut", 0, 0, "dragon-breathes", "Generic01")], "dazed": [("breathesOut", 0, .3, "dragon-breathes-short", "Generic01"), ("breathesOut", 1, 0, "dragon-breathes", "Generic01")],
} | {clip: [(shuts, 0, 0, name, "Generic01") for name in ("dragon-jaws", "dragon-teeth")] for clip, shuts in (("bite", "jawsSnap"), ("bite_left", "jawsSnap"), ("bite_right", "jawsSnap"), ("snap_up", "jawsSnap"), ("lunge", "jawsSnap"), ("snap", "bites"))
} | {clip: [("tailFalls", 0, 0, "dragon-sinks", "Generic07"), ("tailFalls", 0, .08, "dragon-tail", "Generic07")] for clip in ("tail_lash_left", "tail_lash_left_back", "tail_lash_right", "tail_lash_right_back")}
ROPES = {"trap-creak": .9, "trap-creak-deep": 0}               # and as the ropes are tightest on her: so many seconds before it each begins to be heard, for they go up with her

# The net and the posts of a trap for her: clip -> (second, cue, slot). Seconds and places are those of art/trap/fall.py, as art/dragon/fx/net.py reads them out of the clips. art/trap/moves.py has the clips and the slots:
# on the net the joints that lie by her hands, beside her feet and behind her, and they fly with the rags; on a post Head is its wheel, Pelvis its foot. The bars strike within a tenth of a second: no two alike follow each other.
TRAP_BARS = [(1.02, "trap-bar", "HandL"), (1.03, "trap-bar-ring", "HandR"), (1.05, "trap-scrap", "FootL"), (1.07, "trap-bar", "FootR"), (1.12, "trap-bar-ring", "FootRL"), (1.14, "trap-scrap", "FootRR")]
TRAP_SLIPS = [(.04, "trap-bursts-ropes", "Chest"), (.04, "trap-net", "Chest"), (.04, "trap-rope", "HandL"), (.09, "trap-rope", "HandR"), (.92, "trap-scrap", "FootR"), (1.12, "trap-bar-ring", "FootL"), (1.42, "trap-hem", "FootRR")]
TRAP = {
    "whips": [(0, "trap-core", "Pelvis"), (.04, "trap-post", "Head"), (.25, "trap-wheel", "Head")],
    "falls": [(.93, "trap-net", "Chest"), (.95, "trap-net-weight", "Chest"), *TRAP_BARS, (1.37, "trap-hem", "Pelvis")],
    "alone": [*TRAP_BARS, (1.23, "trap-hem", "Pelvis"), (1.28, "trap-net-weight", "Chest")],
    "gives": [(.06, "trap-rope", "FootL"), (.11, "trap-rope", "FootL"), (.11, "trap-earth", "FootL"), (.16, "trap-rope", "FootL"), (.16, "trap-scrap", "FootL"), (.21, "trap-rope", "FootL"), (.21, "trap-earth", "FootL"),
              (1.37, "trap-scrap", "HandL"), (1.6, "trap-hem", "HandL"), (1.83, "trap-bar-ring", "FootL"), (2.0, "trap-bar", "HandL")],
    "bursts": [(2.36, "trap-tears", "HandL"), (2.36, "trap-rope", "HandL"), (2.74, "trap-tears", "HandR"), (2.74, "trap-rope", "HandR"), (2.95, "trap-bursts", "Chest"), (2.95, "trap-bursts-ropes", "Chest"), (2.95, "trap-net", "Chest"),
               (3.2, "trap-scrap", "FootRL"), (3.75, "trap-bar", "FootL"), (3.8, "trap-hem", "FootRR"), (4.0, "trap-bar-ring", "FootRR"), (4.4, "trap-scrap", "FootR"), (4.6, "trap-bar", "HandR")],
    "beaten": TRAP_SLIPS, "beaten_half": TRAP_SLIPS,
}
HER_LANDINGS = ("land", "land_beat")                              # the first foot of these takes her weight out of the air


def cue(name, at, slot):
    return {"at": at - ROWS[name].lead, "sound": str(uuid.uuid5(NAMESPACE, f"cue:{name}")), "slot": slot, "volumeHint": "Pet", "comment": name}


GATHERS = "gather_"               # a gait in which the animal gathers itself for a leap: the same steps, and heard as they are


def plain(clip):
    """The clip whose steps it has: the gait it gathers itself in, and what it leads out of on the way into something else ("walk_to_trot"); out of standing, what it leads into."""
    clip = clip.removeprefix(GATHERS)
    before, to, after = clip.partition("_to_")
    return (after if before == "stand" else before) if to else clip


def kin(clip):
    """What this clip sounds like, as HEARD names it."""
    clip = plain(clip)
    for name in OWN_KIN:
        if clip == name or clip.startswith(name + "_"):
            return name
    return clip.split("_")[0]


def within(events, seconds, loops):
    """In a loop what begins before its first instant begins at the end of it; nothing on the very first or last instant."""
    for e in events:
        t = e["at"] % seconds if loops else e["at"]
        e["at"] = round(min(max(t, .005), seconds - .005), 4)
    return sorted(events, key=lambda e: e["at"])


def later(c, start):
    """What is left of a clip's footfalls when it begins so many seconds later."""
    rows = lambda v: [{**row, "at": round(row["at"] - start, 4)} for row in v if row["at"] >= start]  # noqa: E731
    return {k: rows(v) if isinstance(v, list) else v for k, v in c.items()} | {"seconds": round(c["seconds"] - start, 4)}


PACKED = ("salamander", "gryphon")                 # animals of a content pack: their sounds are in tables of their own (heights.py)


def heard(key):
    return key in HEARD or key in PACKED


def events(key, clip, c):
    """The sounds of one clip of an animal; `c` is what its footfalls' file says of it."""
    if key in PACKED:
        import heights
        return heights.events(key, clip, c)
    name = kin(clip)
    heard = HEARD[key].get(name) or HEARD[key].get(SAME.get(name))
    if heard is None:
        if name not in STILL:
            raise SystemExit(f"{key}, {clip}: nobody has said how it sounds (HEARD or STILL in art/sound/animals.py)")
        return []
    legs = EIGHT if "l1" in c else FOUR
    steps = [(s["at"], leg, slot) for leg, slot in zip(legs, FEET) for s in c.get(leg, [])]
    some = {"feet": legs, "fore": legs[:2], "hind": legs[2:], "middle": legs[2:6]}
    out = []
    for moment, names in heard.items():
        kind, _, which = moment.partition(":")
        if kind in some:
            when = [(t, slot) for t, leg, slot in steps if leg in some[kind]]
        elif kind.startswith("@"):
            out += [cue(name, float(t), AT.get(name, MIDDLE)) for t in kind[1:].split() for name in names]
            continue
        elif kind == "first":
            when = [(t, SLOT[kind]) for t, leg, _ in steps if leg == legs[1]]
        elif kind == "stroke":
            when = [(i * c["stride"] + .02, SLOT[kind]) for i in range(round(c["seconds"] / c["stride"]))]
        else:
            when = [(m["at"], CROC.get(kind, SLOT[kind]) if key == "croc" else SLOT[kind]) for m in c["moments"] if m["kind"] == kind]
        if which:
            n = int(which.rstrip("-"))
            when = sorted(when)[n:] if which.endswith("-") else sorted(when)[n:n + 1]
        out += [cue(name, t, AT.get(name, slot)) for t, slot in when for name in names]
    return within(out, c["seconds"], c["loop"])


def footfalls(key):
    """clip -> its steps and moments: the finished animal's, and those of the wild one where its clips are in files of their own (KEY-wild)."""
    home, out = ROOT / "models" / "mounts" / key, {}
    for path in (home / f"{key}.footfalls.json", home / f"{key}-wild.footfalls.json"):
        clips = json.loads(path.read_text(encoding="utf-8"))["clips"] if path.exists() or not out else {}
        if twice := out.keys() & clips.keys():
            raise SystemExit(f"{path.name} has clips the finished animal has too: {', '.join(sorted(twice))}")
        out |= clips
    return out


def ruled():
    """The sounds that some rule plays, whether its clip is in the game yet or not."""
    return {name for rules in HEARD.values() for moments in rules.values() for names in moments.values() for name in names} | {name for name, _ in HER_FEET.values()} | {"dragon-touch"} | {row[3] for rows in HERS.values() for row in rows}


def trap(clip):
    """The sounds of one clip of the net or a post. What strikes at once can't begin before the clip does: it comes a tenth of a second late at most."""
    return sorted((e | {"at": round(max(e["at"], .005), 4)} for e in (cue(name, t, slot) for t, name, slot in TRAP.get(clip, []))), key=lambda e: e["at"])


def roost():
    """Use the care animation's own clock and slots, including on a client joining mid-clip."""
    table = json.loads((ROOT / "models" / "dragon-care.json").read_text(encoding="utf-8"))
    out = {}
    for clip, m in table["moments"].items():
        ev = []
        for kind, name, slot in (("breastSinks", "settle", "Chest"), ("heavesUp", "lift", "Chest"),
                                 ("leftHandStrikes", "hand", "FootRL"), ("rightHandStrikes", "hand", "FootRR"),
                                 ("headTouches", "chin", "Generic01"), ("bites", "bite", "Generic01"),
                                 ("swallows", "swallow", "Generic02")):
            ev += [cue("dragon-roost-" + name, t, slot) for t in m.get(kind, [])]
        for i, t in enumerate(m.get("breathesOut", [])):
            if clip == "bed_sleep":
                # Her throat brightens from 0.4 to 3 s and from 6.4 to 9 s (glow). She breathes out just after each crest.
                ev.append(cue("dragon-roost-in", t - 2.8, "Generic01"))
                name = "out"
            elif clip == "bed_drop":
                name = "yawn"
            else:
                name = "murmur" if i == 2 else "nose"
            ev.append(cue("dragon-roost-" + name, t, "Generic01"))
        for start, _ in m.get("yawns", []):
            ev.append(cue("dragon-roost-yawn", start, "Generic01"))
        for start, end in m.get("drinks", []):
            # One sound for each full jaw stroke (dips in art/dragon/at_home.py).
            for i in range(int((end - start) / .62)):
                ev.append(cue("dragon-roost-lap", start + .62 * i, "Generic01"))
        loops = clip in table["states"]
        out[clip] = within(ev, table["states" if loops else "links"][clip]["seconds"], loops)
    return out


def dragons():
    """clip -> its sounds, for each clip of the dragon on the ground that has a foot, a hand or her breast come down, or her feet push her off, or ropes that hold her."""
    table, out = json.loads((ROOT / "models" / "dragon-flight.json").read_text(encoding="utf-8")), {}
    length = {clip: (e["seconds"], part == "states") for part in ("states", "links") for e in table[part].values() for clip in e["clips"]}
    for clip in (clip for clips in table["files"].values() for clip in clips):   # those with a rider under way to the air are in a file of their own
        if clip == "slain":                                                      # the scene in which she is finished has all its sounds itself (src/Dragon/Show/FinishSeen.cs, Heard)
            continue
        moments = table["moments"].get(clip, {})
        ev = [cue(name, t, slot) for kind, (name, slot) in HER_FEET.items() for t in moments.get(kind, [])]
        ev += [cue(name, t - early, "Chest") for t in moments.get("ropesTight", []) for name, early in ROPES.items()]
        ev += [cue(name, moments[kind][which] + later, slot) for kind, which, later, name, slot in HERS.get(clip, [])]
        if clip in HER_LANDINGS:
            ev.append(cue("dragon-touch", min(moments["leftFootStrikes"] + moments["rightFootStrikes"]), "Pelvis"))
        if ev:
            out[clip] = within(ev, *length[clip])
    return out | roost()
