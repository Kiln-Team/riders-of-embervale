#!/usr/bin/env bash
# endpc.sh <name> "<part> ..." [cols] [width] [rows]: works out the scene here and draws it on the PC's card, in the film's line; -> out/dragon/end/look/<name>/
cd "$(dirname "$0")"; D=out/dragon; n=$1; [ "$(awk '/MemAvailable/{print int($2/1048576)}' /proc/meminfo)" -ge 20 ] || { echo "less than 20 GB of memory free"; exit 75; }
rm -rf "$D/end/look/${n:?}"; mkdir -p "$D/end/look/$n"; OMP_NUM_THREADS=1 nice -n 19 python3 -B endscene.py "$D/end/${WORK:-work}" "$D/scenes/end_$n/scene.npz" $2 || exit 1
SCENE=end_$n WAIT=${WAIT:-1500} ./pc.sh "end/look/$n" "endlook.sh end_$n ${3:-4} ${4:-480} ${5:-6} ${FILM:-}"
