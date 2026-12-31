"""The sounds of the Gryphon: which recordings (ROWS), at which moment of which clip (HEARD, WINGS), and what its code plays (SOUNDS, PARTS). heights.py turns them into the cues and the clip events of the content pack.

An eagle's cry with a lion's chest under it, a low purr when it trusts, short clicks of the beak; talons before, paws behind. Its voice is in audio/mounts/gryphon/; everything else is the game's own.
Its wings are the pegasus's recordings, slower and so deeper: more wing, more weight.
Levels as in animals.py: paws under the horse's walk (-42 dB), a landing at -31, a cry of pain -24, no call over the whinny (-20).
"""
from animals import CLIP, CODE, GAME, OWN, VOICE, Row

FLAP, FEATHERS = r"enemy_fog_dragon_flap_", r"enemy_vulture_wing_"
ROWS = {
    # ---- its voice
    "gryphon-cry": Row(OWN, r"gryphon\.cry-", 0.46, 1, 0.03, 10, 100, 2, 0.207, CODE, "the head", "it answers its owner's call: one falling eagle's cry with the chest's rasp in it from the first note"),
    "gryphon-flees": Row(OWN, r"gryphon\.flees-", 0.2, 0.82, 0.03, 10, 100, 2, 0.115, CODE, "the head", "wild: the word to fly"),
    "gryphon-scolds": Row(OWN, r"gryphon\.scolds-", 0.14, 0.92, 0.04, 6, 70, 1, 0.103, CLIP, "the head", "its talons missed the ledge and shut on nothing: one short, annoyed cry"),
    "gryphon-greets": Row(OWN, r"gryphon\.greets-", 0.32, 1, 0.04, 3, 30, 2, 0.189, CODE, "the head", "calm: a short, low purr for somebody it knows"),
    "gryphon-trusts": Row(OWN, r"gryphon\.trusts-", 0.34, 1, 0.03, 3, 30, 2, 0.310, CODE, "the head", "it trusts somebody, or enjoys their care: the long purr"),
    "gryphon-warns": Row(OWN, r"gryphon\.warns-", 0.19, 0.95, 0.04, 4, 45, 2, 0.308, CODE, "the head", "wild: keep off, a quiet growl deep in the chest"),
    "gryphon-growl": Row(OWN, r"gryphon\.warns-", 0.12, 0.9, 0.04, 3, 35, 1, 0.325, CLIP, "the head", "angry: something is near; the same growl, quieter"),
    "gryphon-click": Row(GAME, r"wildlife_crab_claw_attack_", 0.14, 0.75, 0.08, 2, 22, 2, 0.334, CLIP, "the head", "its beak, short and dry"),
    "gryphon-click-soft": Row(GAME, r"wildlife_crab_claw_attack_", 0.069, 0.75, 0.08, 2, 22, 2, 0.334, CLIP, "the head", "the second clap of its beak, right after the first"),
    "gryphon-hurt": Row(OWN, r"gryphon\.hurt-", 0.27, 0.92, 0.05, 4, 45, 2, 0.058, CLIP, "the head", "it is hit"),
    "gryphon-dies": Row(OWN, r"gryphon\.dies-", 0.22, 1, 0.03, 4, 45, 2, 0.049, CLIP, "the head", "it falls: the growl of its chest sinks and gives out"),
    "gryphon-breath": Row(GAME, r"enemy_vukamama_breath_0[1236]\Z", 0.11, 0.92, 0.05, 1, 12, 2, 0.116, CLIP, "the head", "it stands or rests: a breath"),
    "gryphon-blow": Row(GAME, r"enemy_vukamama_breath_0[4578]\Z", 0.16, 0.95, 0.05, 2, 22, 2, 0.084, CODE, "the head", "it is out of breath: one hard breath"),
    "gryphon-hiss": Row(GAME, r"enemy_vukamama_breath_0[4578]\Z", 0.18, 1.2, 0.06, 2, 25, 2, 0.067, CLIP, "the head", "at the nest, its wings over somebody: it hisses at what comes near"),
    # ---- its feet
    "gryphon-talon": Row(GAME, r"enemy_rat_footstep_0", 0.05, 0.72, 0.08, 2, 24, 6, 0.033, CLIP, "the fore foot", "walk, turns, side steps, trot: talons click on the ground"),
    "gryphon-scrape": Row(GAME, r"wildlife_crab_footstep_", 0.12, 0.7, 0.08, 1, 14, 4, 0.017, CLIP, "the fore foot", "at a walk only: and scrape a little"),
    "gryphon-paw": Row(GAME, r"enemy_steppescat_footsteps_", 0.068, 0.88, 0.08, 2, 24, 6, 0.055, CLIP, "the hind foot", "the same: a lion's soft paw"),
    "gryphon-talon-run": Row(GAME, r"enemy_rat_footstep_0", 0.087, 0.68, 0.08, 3, 40, 6, 0.035, CLIP, "the fore foot", "canter, gallop, stop, landing at a run"),
    "gryphon-paw-run": Row(GAME, r"enemy_steppescat_footsteps_", 0.17, 0.82, 0.08, 3, 48, 6, 0.059, CLIP, "the hind foot", "the same"),
    "gryphon-leap": Row(GAME, r"Enemy_vukah_elite_whoosh_", 0.17, 0.78, 0.06, 3, 42, 3, 0.227, CLIP, "the middle of the body", "it leaves the ground, or springs off a cliff"),
    "gryphon-land": Row(GAME, r"player_pet_yak_bodyfall_", 0.23, 0.85, 0.05, 3, 50, 3, 0.050, "clip event, C#", "the chest", "it lands"),
    "gryphon-settles": Row(GAME, r"player_pet_yak_bodyfall_", 0.052, 0.9, 0.05, 1, 14, 2, 0.047, CLIP, "the chest", "it lies down again in its nest, softly"),
    "gryphon-falls": Row(GAME, r"enemy_sabertooth_bodyfall_", 0.25, 0.9, 0.05, 3, 52, 3, 0.127, CLIP, "the chest", "it falls in death, or out of the air"),
    # ---- its wings: as loud as the pegasus's to an ear, and deeper; two layers for one beat as there
    "gryphon-wing-beat": Row(GAME, FLAP, 0.22, 0.88, 0.05, 4, 65, 8, 0.165, CLIP, "the middle of the body", "flying: a beat of the steady flap, and of a landing"),
    "gryphon-wing-beat-feathers": Row(GAME, FEATHERS, 0.13, 0.68, 0.04, 4, 65, 8, 0.177, CLIP, "the middle of the body", "the same beat: the feathers"),
    "gryphon-wing-strong": Row(GAME, FLAP, 0.53, 0.82, 0.05, 4, 65, 4, 0.177, CLIP, "the middle of the body", "flying: the strong beat upward, off the ground, the water or a cliff"),
    "gryphon-wing-strong-feathers": Row(GAME, FEATHERS, 0.22, 0.68, 0.04, 4, 65, 4, 0.177, CLIP, "the middle of the body", "the same beat: the feathers"),
    "gryphon-wing-hard": Row(GAME, FLAP, 0.46, 0.82, 0.05, 4, 65, 8, 0.177, "clip event, C#", "the middle of the body", "flying: a beat of the hard flap; once more (C#) with the first stroke of a boost"),
    "gryphon-wing-hard-feathers": Row(GAME, FEATHERS, 0.17, 0.68, 0.04, 4, 65, 8, 0.177, "clip event, C#", "the middle of the body", "the same beat: the feathers"),
    "gryphon-wing-hover": Row(GAME, FLAP, 0.22, 0.88, 0.05, 4, 65, 8, 0.165, CLIP, "the middle of the body", "flying: a beat on the spot"),
    "gryphon-wing-hover-feathers": Row(GAME, FEATHERS, 0.11, 0.68, 0.04, 4, 65, 8, 0.177, CLIP, "the middle of the body", "the same beat: the feathers"),
    "gryphon-wing-glide": Row(GAME, r"enemy_fog_dragon_glide_", 0.34, 0.75, 0.05, 4, 65, 4, 0, CLIP, "the middle of the body", "soaring: the air along the wide still wings, a slow swell"),
    "gryphon-wing-fold": Row(GAME, r"tool_glider_unfold_0", 0.21, 0.8, 0.05, 3, 45, 3, 0.177, CLIP, "the middle of the body", "the wings are folded or flung open"),
    "gryphon-air-rush": Row(GAME, r"tool_glider_glide_loop\Z", 0.63, 0.85, 0, 0, 0, 2, 0, CODE, "the listener", "flying: the deep wind, from 5 m/s on, in full at 45"),
    "gryphon-air-roar": Row(GAME, r"amb_loop_wind_strong_forest_night\Z", 0.45, 1.05, 0, 0, 0, 2, 0, CODE, "the listener", "flying: the bright wind on top of it, from 17 m/s on"),
    # ---- its strike out of the air
    "gryphon-stoops": Row(GAME, r"enemy_fog_dragon_mighty_wings_flyby_", 0.21, 0.9, 0.04, 6, 80, 2, 0, CLIP, "the middle of the body", "it folds into the dive: the air rushes up"),
    "gryphon-hits": Row(GAME, r"enemy_bat_scratch_", 0.21, 0.65, 0.05, 4, 55, 3, 0.109, CODE, "the creature struck", "talons or beak strike somebody"),
    "gryphon-swing": Row(GAME, r"Enemy_vukah_elite_whoosh_", 0.19, 1, 0.06, 3, 36, 2, 0.177, CLIP, "the fore foot", "the talons go through the air, on the ground or in the strike"),
    # ---- on the cliff
    "gryphon-ledge": Row(GAME, r"terrain_block_stone_single_teardown_", 0.14, 0.8, 0.05, 4, 50, 2, 0.037, CLIP, "the fore foot", "its talons catch the edge of a cliff"),
    "gryphon-grit": Row(GAME, r"terrain_stone_shovel_pileup", 0.13, 0.95, 0.06, 3, 36, 2, 0, CLIP, "the middle of the body", "the same, just after: grit falls"),
    # ---- its nest
    "gryphon-shelters": Row(GAME, r"tool_glider_unfold_0", 0.23, 0.62, 0.04, 3, 35, 2, 0.228, CLIP, "the middle of the body", "at the nest: it holds its wings over somebody"),
    "gryphon-tears": Row(GAME, r"hit_bite_on_flesh_", 0.069, 0.7, 0.06, 2, 22, 2, 0.053, CLIP, "the head", "it eats raw meat: its beak tears at it"),
    "gryphon-swallows": Row(GAME, r"player_pet_eat_0[14]\Z", 0.3, 0.9, 0.05, 1, 12, 1, 0.245, CLIP, "the head", "the same: it swallows"),
    # ---- in the water
    "gryphon-paddle": Row(GAME, r"player_water_swim_idle_", 0.11, 0.85, 0.1, 2, 22, 6, 0.229, CLIP, "the middle of the body", "swimming: each stroke"),
    "gryphon-tread": Row(GAME, r"player_water_swim_idle_", 0.057, 0.75, 0.1, 1, 14, 4, 0.260, CLIP, "the middle of the body", "afloat on the spot"),
}

AT = {"gryphon-scolds": VOICE, "gryphon-swing": "FootL", "gryphon-ledge": "FootL"}
WALK = {"fore": ["gryphon-talon", "gryphon-scrape"], "hind": ["gryphon-paw"]}
RUN = {"fore": ["gryphon-talon-run"], "hind": ["gryphon-paw-run"]}
CRASH = {"bodyfall": ["gryphon-falls"], "grunt": ["gryphon-hurt"], "feet:2-": ["gryphon-paw"]}
HEARD = {
    "walk": WALK, "turn": WALK, "strafe": WALK,
    "trot": {"fore": ["gryphon-talon"], "hind": ["gryphon-paw"]},
    "canter": RUN, "gallop": RUN, "stop": RUN, "takeoff_run": RUN, "touchdown_run": RUN,
    "jump": {"takeoff": ["gryphon-leap"]},
    "leap": {"takeoff": ["gryphon-leap"]},
    "takeoff": {"takeoff": ["gryphon-leap"]},
    "land": {"landing": ["gryphon-land"]},
    "land_run": {"landing": ["gryphon-land"], "fore:1-": ["gryphon-talon-run"], "hind": ["gryphon-paw-run"]},
    "landing": {"hind": ["gryphon-paw-run"], "landing": ["gryphon-land"]},
    "idle": {"exhale": ["gryphon-breath"]},
    "idle_look": {"@1.0": ["gryphon-wing-fold"], "@2.2": ["gryphon-click"], "@2.36": ["gryphon-click-soft"], "@4.9": ["gryphon-wing-fold"], "exhale": ["gryphon-breath"]},
    "alert": {"exhale:0": ["gryphon-growl"], "@3.6": ["gryphon-click"], "@3.78": ["gryphon-click-soft"]},
    "talons": {"@.33": ["gryphon-swing"], "fore": ["gryphon-talon-run"]},
    "beak": {"hit": ["gryphon-click"]},
    "strike_in": {"@.20": ["gryphon-stoops"], "@.30": ["gryphon-wing-fold"]},
    "strike_hit": {"hit": ["gryphon-swing"], "@.47": ["gryphon-wing-beat", "gryphon-wing-beat-feathers"], "@.60": ["gryphon-swing"]},      # it strikes; the foreleg drives out and lets go
    "strike_out": {"@.15": ["gryphon-wing-fold"], "@.63": ["gryphon-wing-hard", "gryphon-wing-hard-feathers"]},
    "tuck": {"@.35": ["gryphon-stoops"], "@.50": ["gryphon-wing-fold"]},
    "unfurl": {"@.36": ["gryphon-wing-fold"]},
    "perch_in": {"@.18": ["gryphon-wing-hard", "gryphon-wing-hard-feathers"], "landing": ["gryphon-ledge"], "@.82": ["gryphon-grit"], "@.95": ["gryphon-wing-hover-feathers"], "fore:1": ["gryphon-talon-run"], "hind": ["gryphon-paw-run"], "exhale": ["gryphon-breath"]},      # it brakes; one claw holds, then the other; the beats are where the wings go down fastest
    "perch": {"@1.75": ["gryphon-wing-fold"]},
    "perch_look": {"@1.5": ["gryphon-breath"], "@3.9": ["gryphon-click"], "@4.06": ["gryphon-click-soft"]},
    "perch_over": {"fore": ["gryphon-talon-run"], "hind": ["gryphon-paw"], "@.55": ["gryphon-grit"], "exhale": ["gryphon-breath"]},
    "perch_spring": {"takeoff": ["gryphon-leap"], "@.42": ["gryphon-grit"], "@.58": ["gryphon-wing-strong", "gryphon-wing-strong-feathers"]},
    "crash": CRASH, "crash_down": CRASH,
    "hit": {"grunt": ["gryphon-hurt"]},
    "death": {"grunt": ["gryphon-dies"], "bodyfall": ["gryphon-falls"]},
    "swim": {"stroke": ["gryphon-paddle"]},
    "tread": {"stroke": ["gryphon-tread"]},
    "nest_rest": {"exhale": ["gryphon-breath"], "click": ["gryphon-click-soft"]},
    "nest_shield": {"exhale:0": ["gryphon-hiss"], "exhale:1": ["gryphon-breath"]},
    "nest_shield_in": {"open": ["gryphon-shelters"], "exhale": ["gryphon-hiss"], "fore": ["gryphon-talon"]},
    "nest_fold": {"close": ["gryphon-wing-fold"], "exhale": ["gryphon-breath"], "fore": ["gryphon-talon"], "hind": ["gryphon-paw"]},
    "eat_meat": {"graze_pull": ["gryphon-tears"], "chew": ["gryphon-swallows"], "exhale": ["gryphon-breath"]},
    "dip": {"exhale": ["gryphon-breath"]},
    "dip_in": {"fore": ["gryphon-talon"], "hind": ["gryphon-paw"], "exhale": ["gryphon-breath"]},
    "dip_out": {"exhale": ["gryphon-breath"], "bodyfall": ["gryphon-settles"]},
    "circle_back": {"@.30": ["gryphon-wing-hard", "gryphon-wing-hard-feathers"], "@.31": ["gryphon-swing"], "@.60": ["gryphon-scolds"], "@.98": ["gryphon-wing-hard", "gryphon-wing-hard-feathers"], "@1.82": ["gryphon-wing-beat", "gryphon-wing-beat-feathers"]},      # measured in the clip: the wings' fastest strokes down
}
STILL = ("fall", "idle_winded", "stoop", "strike", "soar", "roll", "still")          # there is the wind (src/AirRush.cs), or the code says it
# Its flight has the pegasus's clips, lengths and beats (WINGS in events.py, models/wingbeats.json): the same, with its own sounds. These have none there.
BEATS = "gryphon-"

SOUNDS = {
    "answers": "gryphon-cry", "greets": "gryphon-greets", "trusts": "gryphon-trusts", "flees": "gryphon-flees", "warns": "gryphon-warns", "blows": "gryphon-blow", "snorts": False,
    "lands": "gryphon-land", "hits": "gryphon-hits",
    "on_clips": {"beats": ["gryphon-wing-beat", "gryphon-wing-strong", "gryphon-wing-hard", "gryphon-wing-hover"]},
}
PARTS = {"flies": {"marks": {
    "wind": {"rush": "gryphon-air-rush", "roar": "gryphon-air-roar"},
    "beats": {"stroke": ["gryphon-wing-hard", "gryphon-wing-hard-feathers"],
              "hushed": ["gryphon-wing-hard", "gryphon-wing-hard-feathers", "gryphon-wing-beat", "gryphon-wing-beat-feathers", "gryphon-wing-hover", "gryphon-wing-hover-feathers"]}}}}
NAMED = {}
