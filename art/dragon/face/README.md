# Her face close up (12-24)

What made the commit "Her face close up": pictures `head_*`, `horn_*` and the few points of the eight models. Run in a folder beside the others in out/dragon (the scripts find the nets and pictures from there), on a build machine or with `tools/pc4.sh`:

1. `attr.py` (how deep in the mouth every corner of the skin lies), `lid.py`, `shape.py lv 0123` (the points that move: nostril, lining of the lid, tongue, the eye's larger place on the picture)
2. `feed.py`, `feedhorn.py`, then `facepaint . 4096` and `hornpaint .` (`clang++ -std=c++17 -O2 -march=native -ffast-math -I ../forge -pthread`)
3. `tofile.py FOLDER 9 albedo albedo2 normal orm glow horn_albedo horn_normal horn_orm`

- `feed.py` and `feedhorn.py` keep the pictures as they were before this commit in `in/`; painting twice over the new ones is not meant.
- Behind the corner of the mouth two parts of the cheek share one place on the picture (`laps.py`). Both are painted as bare skin there; scales on the one would show on the other.
- The skin above the lid turns over in the blink; the last specks on the shut lid come from there. Its shares would have to change, not the picture.
- The pupil is black as metal (blue of `horn_orm`): so the sky doesn't make it grey.
- `head_glow` is always on in the game, with or without fire.
