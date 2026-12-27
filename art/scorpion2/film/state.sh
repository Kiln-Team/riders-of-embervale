#!/usr/bin/env bash
# state.sh [model.npz]: a kept state of the director's film/ with my paint, my model and my trial scenes in it (for draw.py --film)
O=out/mounts/scorpion2; W=work
cp -ru $W/promo/art/promo/film/. $O/state/ && cp $W/kit-scorpion/art/kit/film/beasts_scorpion.py $O/paint/*.py $O/state/scenes/ && cp ${1:-$O/scorpion-grey2.npz} $O/state/scenes/scorpion_new.npz
