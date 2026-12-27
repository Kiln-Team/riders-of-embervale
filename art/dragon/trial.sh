#!/usr/bin/env bash
# the trial of the build, old next to new: trial.sh <size> <rays> <build ...>; pictures in out/dragon/end/trial2/
cd "$(dirname "$0")"; D=out/dragon; T=$D/end/trial2; size=$1; rays=$2; shift 2; export OMP_NUM_THREADS=1; mkdir -p "$T"
for k in "$@"; do ( b=$k; [ "$k" = lean ] && b=; l=$D/kit/try-$k; [ "$k" = lean ] && l=$D/kit/slim; BODY=$b python3 -B trial.py "$T/$k.npz" 2>&1 | tail -2; LOW=$l LOD=${LOD:-1} TAIL=1 bash paint.sh "trial-$k" "$T/$k.npz" 0 99 1 1 "${size%% *}" "$size" "$rays" > "$T/$k.log" 2>&1; tail -3 "$T/$k.log"; for i in 1 2 3 4 5 6 7 8; do cp "$D/paint/trial-$k/sheet-0$i.jpg" "$T/$k-$i.jpg"; done ) & done; wait
