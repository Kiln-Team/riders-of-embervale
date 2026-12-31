"""The sounds of the Fire Salamander: which recordings (ROWS), at which moment of which clip (HEARD), and what its code plays (SOUNDS, SIGNS). heights.py turns them into the cues and the clip events of the content pack.

A big moist amphibian, friendly: deep soft croaks and low throat notes, a hiss like water on hot stone. Its voice is in audio/mounts/salamander/; everything else is the game's own, one recording for one thing.
Levels as in animals.py: paws under the horse's walk (-42 dB), a landing at -31, a cry of pain -24, no call over the whinny (-20).
"""
from animals import CLIP, CODE, GAME, OWN, VOICE, Row

ROWS = {
    # ---- its voice
    "salamander-call": Row(OWN, r"salamander\.call-", 0.47, 1, 0.03, 8, 90, 2, 0.290, CODE, "the head", "it answers its owner's call: the deep rolling croak, rising, in one breath"),
    "salamander-flees": Row(OWN, r"salamander\.flees-", 0.36, 1, 0.03, 8, 90, 2, 0.045, CODE, "the head", "wild: the word to run, short"),
    "salamander-greets": Row(OWN, r"salamander\.greets-", 0.19, 1, 0.04, 3, 35, 2, 0.154, CODE, "the head", "calm: a word for somebody it knows"),
    "salamander-trusts": Row(OWN, r"salamander\.trusts-", 0.25, 1, 0.03, 3, 32, 2, 0.093, CODE, "the head", "it trusts somebody, or enjoys their care: one long, deep, soft croak"),
    "salamander-chirp": Row(OWN, r"salamander\.chirp-", 0.12, 1, 0.05, 2, 20, 2, 0.026, CLIP, "the head", "it looks about, or lies at rest: two low, wet throat notes, the second one shorter"),
    "salamander-hiss": Row(OWN, r"salamander\.hiss-", 0.17, 0.8, 0.04, 4, 45, 2, 0.130, "clip event, C#", "the head", "keep off: water on hot stone"),
    "salamander-hurt": Row(OWN, r"salamander\.hurt-", 0.28, 0.95, 0.08, 4, 45, 2, 0.060, CLIP, "the head", "it is hit: one short bark"),
    "salamander-dies": Row(OWN, r"salamander\.dies-", 0.22, 0.95, 0.03, 4, 45, 2, 0.335, CLIP, "the head", "it falls: a groan that sinks"),
    "salamander-breath": Row(GAME, r"enemy_vukamama_breath_0[1236]\Z", 0.1, 0.82, 0.05, 1, 12, 2, 0.130, CLIP, "the head", "it stands, clings to a wall or rests: a breath"),
    "salamander-blow": Row(GAME, r"enemy_vukamama_breath_0[4578]\Z", 0.16, 0.88, 0.05, 2, 22, 2, 0.091, CODE, "the head", "it is out of breath: one hard breath"),
    # ---- its feet
    "salamander-pad": Row(GAME, r"enemy_mushroom_footstep_walk_0[2-7]\Z", 0.093, 0.82, 0.1, 2, 24, 8, 0.048, CLIP, "the foot", "walk, turns, side steps, backing: a broad soft pad comes down"),
    "salamander-peel": Row(GAME, r"player_footstep_wet_walk_", 0.069, 0.78, 0.08, 1, 14, 8, 0.122, CLIP, "the foot", "the same: the moist pad peels off again, a light smack"),
    "salamander-trot": Row(GAME, r"enemy_mushroom_footstep_walk_0[2-7]\Z", 0.12, 0.8, 0.1, 2, 30, 8, 0.049, CLIP, "the foot", "trot"),
    "salamander-run": Row(GAME, r"enemy_mushroom_footstep_walk_0[2-7]\Z", 0.22, 0.75, 0.1, 3, 45, 8, 0.052, CLIP, "the foot", "gallop, its hurried run, stop, landing at a run"),
    "salamander-leap": Row(GAME, r"Enemy_vukah_elite_whoosh_", 0.15, 0.78, 0.06, 3, 40, 3, 0.227, CLIP, "the middle of the body", "it leaves the ground, or lets go of a wall"),
    "salamander-land": Row(GAME, r"player_pet_yak_bodyfall_", 0.18, 0.95, 0.05, 3, 45, 3, 0.045, "clip event, C#", "the chest", "it lands: its whole soft weight; or lies down in its den"),
    "salamander-falls": Row(GAME, r"enemy_lizard_melee_bodyfall_", 0.3, 0.9, 0.05, 3, 48, 3, 0.223, CLIP, "the chest", "it falls in death"),
    # ---- on the wall
    "salamander-grip": Row(GAME, r"player_footstep_bedrock_", 0.058, 0.82, 0.08, 2, 28, 8, 0.006, CLIP, "the foot", "climbing: a pad on rock, drier"),
    "salamander-grit": Row(GAME, r"FS_pebbles_flipflops_walk_", 0.054, 0.9, 0.1, 1, 16, 6, 0.014, CLIP, "the foot", "the same, fore feet only: small grit under it"),
    "salamander-slap": Row(GAME, r"player_footstep_bedrock_", 0.15, 0.7, 0.06, 3, 40, 4, 0.006, CLIP, "the foot", "it takes hold of the wall, or of the edge above"),
    "salamander-slip": Row(GAME, r"terrain_rake_flatten_stone_", 0.12, 0.85, 0.06, 3, 40, 2, 0.014, CLIP, "the middle of the body", "it slips on the wall, and catches itself"),
    # ---- its heat
    "salamander-print": Row(GAME, r"fire_extinguish_torch_small_", 0.07, 0.85, 0.08, 2, 26, 4, 0.149, CODE, "the print", "a burning footprint: a short sizzle"),
    "salamander-shield": Row(GAME, r"player_respawn_fire_", 0.41, 0.85, 0.03, 4, 45, 2, 0.372, CLIP, "the middle of the body", "the heat shield rises: a glow that swells, a low held roar for the seconds it lasts"),
    "salamander-shield-out": Row(GAME, r"fire_extinguish_torch_medium_", 0.13, 0.72, 0.05, 3, 40, 2, 0.141, CLIP, "the middle of the body", "the shield goes out"),
    "salamander-vent": Row(GAME, r"lava_ambience_sizzle_cave_oneshot_", 0.84, 0.85, 0.06, 5, 60, 2, 0.380, CODE, "the vent", "the hot vent of its den, every few seconds (the code plays it at a third of this)"),
    "salamander-douse": Row(GAME, r"fire_extinguish_torch_large_", 0.39, 0.8, 0.05, 4, 45, 2, 0.112, CODE, "the stone", "water on the hot stone, while it is tamed: a long, soft hiss of steam"),
    "salamander-updraft": Row(GAME, r"ancient_construct_steam_", 0.17, 0.75, 0.05, 4, 55, 2, 0.136, CLIP, "the middle of the body", "hot air shoots up under it"),
    "salamander-rises": Row(GAME, r"enemy_fog_dragon_glide_", 0.14, 0.9, 0.05, 3, 45, 2, 0, CLIP, "the middle of the body", "the same: the air goes on rising, a slow swell"),
    # ---- its fight
    "salamander-bite": Row(GAME, r"hit_bite_on_flesh_", 0.098, 0.7, 0.05, 3, 35, 2, 0.053, CLIP, "the head", "its mouth closes"),
    "salamander-swing": Row(GAME, r"Enemy_vukah_elite_whoosh_", 0.16, 0.9, 0.05, 3, 40, 2, 0.197, CLIP, "the middle of the body", "its tail goes round"),
    "salamander-hits": Row(GAME, r"weapon_blunt_hit_on_armor_flesh_", 0.23, 0.8, 0.05, 4, 50, 3, 0.069, CODE, "the creature struck", "bite or tail: the blow lands on somebody"),
    # ---- in the water
    "salamander-paddle": Row(GAME, r"player_water_swim_idle_", 0.11, 0.85, 0.1, 2, 22, 6, 0.229, CLIP, "the middle of the body", "swimming: each stroke of its tail"),
    "salamander-tread": Row(GAME, r"player_water_swim_idle_", 0.057, 0.75, 0.1, 1, 14, 4, 0.260, CLIP, "the middle of the body", "afloat on the spot"),
    "salamander-swims": Row(GAME, r"player_water_swim_dash_0", 0.053, 0.85, 0.06, 4, 45, 6, 0.052, CLIP, "the middle of the body", "swimming fast: each stroke"),
    "salamander-under": Row(GAME, r"croc_underwater_sprint_", 0.18, 0.92, 0.06, 4, 40, 4, 0.099, CLIP, "the middle of the body", "under water: each stroke"),
    "salamander-dives": Row(GAME, r"enemy_crocodile_big dive_attack_plash_", 0.32, 0.95, 0.04, 5, 60, 2, 0.063, CODE, "the animal", "it goes under"),
    "salamander-surfaces": Row(GAME, r"player_water_jump_out_", 0.28, 0.82, 0.05, 5, 50, 2, 0.026, CODE, "the animal", "it comes up"),
}

# How much of a stride a foot stands, as in mounts/salamander.json: then its pad peels off ("lifts").
STANDS = {"walk": .6346, "walk_back": .6346, "turn": .6346}
AT = {"salamander-bite": VOICE, "salamander-slap": "FootL"}
WALK = {"feet": ["salamander-pad"], "lifts": ["salamander-peel"]}
RUN = {"feet": ["salamander-run"]}
CLIMB = {"feet": ["salamander-grip"], "fore": ["salamander-grit"]}
HEARD = {
    "walk": WALK, "walk_back": WALK, "turn": WALK,
    "strafe": {"feet": ["salamander-pad"]},
    "trot": {"feet": ["salamander-trot"]},
    "gallop": RUN, "scurry": RUN, "stop": RUN,
    "jump": {"takeoff": ["salamander-leap"]},
    "leap": {"takeoff": ["salamander-leap"]},
    "land": {"landing": ["salamander-land"]},
    "land_run": {"landing": ["salamander-land"], "feet:1-": ["salamander-run"]},
    "idle": {"exhale": ["salamander-breath"]},
    "idle_look": {"@1.6": ["salamander-chirp"], "exhale": ["salamander-breath"]},
    "alert": {"exhale:0": ["salamander-hiss"]},
    "climb": CLIMB, "climb_fast": CLIMB, "climb_turn": CLIMB,
    "climb_idle": {"exhale": ["salamander-breath"]},
    "climb_in": {"slap": ["salamander-slap"], "hind": ["salamander-grip"]},
    "climb_in_air": {"slap": ["salamander-slap"]},
    "climb_over": {"slap:0": ["salamander-slap"], "feet:1-": ["salamander-grip"]},
    "climb_off": {"takeoff": ["salamander-leap"]},
    "climb_slip": {"scrape": ["salamander-slip"], "feet": ["salamander-grip"]},
    "shield_in": {"@.05": ["salamander-shield"]},
    "shield_out": {"@.05": ["salamander-shield-out"]},
    "updraft_in": {"hiss": ["salamander-updraft"]},
    "updraft": {"@.10": ["salamander-rises"]},
    "bite": {"hit": ["salamander-bite"]},
    "tail": {"whoosh": ["salamander-swing"]},
    "cool_flare": {"hiss": ["salamander-hiss"], "feet": ["salamander-pad"]},
    "cool_in": {"feet": ["salamander-pad"], "bodyfall": ["salamander-land"], "exhale": ["salamander-breath"]},
    "cool_low": {"feet": ["salamander-pad"], "exhale": ["salamander-breath"]},
    "cool_rest": {"exhale": ["salamander-breath"], "@3.4": ["salamander-chirp"]},
    "cool_watch": {"exhale": ["salamander-breath"]},
    "hit": {"grunt": ["salamander-hurt"]},
    "death": {"grunt": ["salamander-dies"], "bodyfall": ["salamander-falls"]},
    "swim": {"stroke": ["salamander-paddle"]},
    "swim_fast": {"stroke": ["salamander-swims"]},
    "low_swim": {"stroke": ["salamander-tread"]},
    "tread": {"stroke": ["salamander-tread"]},
    "dive": {"stroke": ["salamander-under"]},
}
# Nobody hears these: held still, or the code says it (the shield's roar outlasts its loop, the breath after a run, the prints).
STILL = ("bend", "fall", "idle_winded", "low", "still", "tail_along", "tail_calm", "tail_down", "tail_in", "shield", "updraft_out", "trail")

SOUNDS = {
    "answers": "salamander-call", "greets": "salamander-greets", "trusts": "salamander-trusts", "flees": "salamander-flees", "warns": "salamander-hiss", "blows": "salamander-blow", "snorts": False,
    "lands": "salamander-land", "hits": "salamander-hits", "dives": "salamander-dives", "surfaces": "salamander-surfaces",
}
PARTS = {"herds": {"cools": {"signs": {"hiss": "salamander-vent"}}}}
NAMED = {"salamander-print": "parts.heat.trail", "salamander-douse": "parts.herds.cools.signs"}      # its description names them there itself (salamander.code.json)
