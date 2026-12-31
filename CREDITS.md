# Credits

<!-- horse: the model lane's part -->
## The horse

The body of the horse, its rig and the first version of its clips are based on "Horse Rigged All Gaits" by fdoss001,
<https://blendswap.com/blend/28627>, published under [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/).
We rebuilt its proportions, topology of the levels, skin and texture paint. The armor, saddle, bridle, cloth, hair, all
textures, the icons and the portraits are our own work, made by the scripts in `art/`.
<!-- end of horse -->

<!-- the other animals and the dragon: written by hand -->
## The other animals, the dragon and the armor

The fox, the snow leopard, the crocodile, the scorpion, the turtle, the dragon, the harpoons with their
chains and all armor are our own work, with no third-party files. So are the Fire Salamander and the Gryphon of the pack Heights, in `packs/heights/`.
<!-- end of the other animals -->

<!-- sounds: written by art/sound/cues.py -->
## Sounds

The horse's voice is cut from these recordings by `art/sound/voice.py` (cut, a high-pass, fades, one gain; played back slower in the game):

- **SoundsDatabase, in "Machine Learning Algorithms Can Predict Emotional Valence Across Ungulate Vocalizations" (version 8, 2025)** by Romain Adrien Lefèvre, Ciara Cleo-Rose Sypherd, Élodie Floriane Mandel-Briefer, <https://zenodo.org/records/14636641>, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Changed as described. Used for: nicker, pain, shriek, squeal, whinny.
- **Horse, Santorini, Grecja - (57) BI Horse - close encounter** by Piotrek Zyla (radio aporee ::: maps), <https://archive.org/details/aporee_49937_56951>, [Public Domain Mark 1.0](https://creativecommons.org/publicdomain/mark/1.0/). Changed as described. Used for: blow, huff.
- **Stoppenberg, Essen, Deutschland - essen, bruch street, horse stable** by Frank Schulte (radio aporee ::: maps), <https://archive.org/details/aporee_23393_27160>, [Public Domain Mark 1.0](https://creativecommons.org/publicdomain/mark/1.0/). Changed as described. Used for: blow.

The cracked bell is made by `art/sound/bell.py`, from no recording at all.

The sounds of the dragon and of the harpoons, in `audio/dragon/`, were made for this mod with ElevenLabs' model for sound effects, then cut and mixed.

The turtle's voice, the wild leopard's hiss and friendly snort, the fox's chuckle and the scorpion's warnings (the rattle before its tail, the two hisses), in `audio/mounts/`, were made the same way. So were the voices of the Fire Salamander and the Gryphon, in `packs/heights/audio/`.

The blow of the dragon's dive, in `audio/dive/`, is that of Orbital Strike in our own mod More Spells. Those sounds are made from recordings of real things, all in the public domain:

- **NASA**: [Artemis II launch, pad camera site 2](https://images.nasa.gov/details/KSC-20260401-AU-LMM01-0001-Artemis_II_Live_Launch_Coverage_Pad_CS2); [Artemis II launch, South Beach](https://images.nasa.gov/details/KSC-20260401-AU-LMM01-0001-Artemis_II_Live_Launch_Coverage_South_Beach); [SpaceX Crew-13 launch, pad UCS-3 microphone](https://images.nasa.gov/details/KSC-20261001-AU-LMM01-0001-SpaceX_Crew_13_Live_Launch_Coverage_Pad_UCS3_Landing-M26153); [Falcon Heavy launch of the Roman Space Telescope: causeway and Landing Zone 2](https://images.nasa.gov/details/KSC-20260830-AU-RTD01-0001-Roman_Space_Telescope_Live_Launch_Coverage_CH1_Causeway_CH2_Landing_Zone_2-M26246); [NASA Marshall implodes historic test stands (video with sound)](https://images.nasa.gov/details/MSFC_Demolition_T_Stand_Dynamic_Test_Stand_Broll_wsound).
- **National Park Service**: [Dragon's Mouth Spring](https://www.nps.gov/yell/learn/photosmultimedia/sounds-dragonsmouth.htm) (David Restivo, 2013); [Hurricane Vent, binaural](https://www.nps.gov/yell/learn/photosmultimedia/sounds-hurricanevent.htm) (Peter Comley, 2015); [Maple Fire, 1](https://www.nps.gov/yell/learn/photosmultimedia/sounds-fire.htm) (Jennifer Jerrett, 2016); [Maple Fire, 2](https://www.nps.gov/yell/learn/photosmultimedia/sounds-fire.htm) (Jennifer Jerrett, 2016).
- **PDSounds.org**, through Wikimedia Commons: [Storm, Thunderbolts](https://commons.wikimedia.org/wiki/File:Storm_thunderbolts.ogg) (stephan); [Thunderstorm after hot Summer Day, 02 of 04](https://commons.wikimedia.org/wiki/File:Thunderstorm_after_hot_summer_day_17_minutes_02_of_04.ogg) (stephan); [Thunderstorm after hot Summer Day, 03 of 04](https://commons.wikimedia.org/wiki/File:Thunderstorm_after_hot_summer_day_17_minutes_03_of_04.ogg) (stephan); [Grinding and tapping Rocks](https://commons.wikimedia.org/wiki/File:Grinding_and_tapping_ro.ogg) (stilgar).

NASA and the National Park Service do not endorse this mod.

The music of the dragon fight and of the pegasus's taming, in `audio/music/`, was made for this mod with ElevenLabs' model for music, then cut to its bars and mixed.

All other sounds are Enshrouded's own, played from the player's game. None of its files are in this repository or the package.

<!-- end of sounds -->

The sounds in `audio/dragon/`, `audio/mounts/` and `packs/heights/audio/` and the music in `audio/music/` are part of the mod's packages only. They are not under the MIT license and are not in the public repository.

## Effects

The textures in `vfx/` are painted from nothing by `art/vfx/make_textures.py`, the shaders in `shaders/` are written for this mod, and the effects in
`blocks/vfx.json` are made by `art/vfx/make_blocks.py`. All of it is our own work, under this repository's license. No photographs, no asset packs, nothing of
the game's.

The pictures `vfx/blast-*.png` and most of the shader `shaders/blast.hlsl`, the blow of the dragon's dive, are those of Orbital Strike in our own mod More Spells.

<!-- horse armour: written by art/tools/join_armours.py -->
## Horse armor

- Patched Hide Barding: own work, no third-party files
- Copper Barding: own work, no third-party files
- Bronze Barding: own work, no third-party files
- Steel Barding: own work, no third-party files
- The armor of 1.0.0-beta.1 in its five colors: own work, no third-party files
- Frostfang Barding: own work, no third-party files
- Sunfeather Barding: own work, no third-party files
- Emberflight Barding: own work, no third-party files
- Oathlight Barding: own work, no third-party files
- Spellbound Barding: own work, no third-party files
- Hushblade Barding: own work, no third-party files
- Shroudgrown Barding: own work, no third-party files
<!-- end of horse armour -->
