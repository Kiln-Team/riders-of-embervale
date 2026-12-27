#!/bin/bash
# paint_all.sh <atlas.json> <bake dir> <out dir> [job ...]   jobs: metal leather cloth coat-normal coat hair small. FINAL=1 writes the smallest PNGs, MAX=3 is how many run at once.
cd "$(dirname "$0")"; A=$1; B=$2; O=$3; shift 3; J=${*:-metal leather cloth coat-normal coat hair small}
export MALLOC_MMAP_MAX_=0 MALLOC_TRIM_THRESHOLD_=68719476736 OMP_NUM_THREADS=2 PYTHONDONTWRITEBYTECODE=1 COATS=${COATS:-bay,black,grey,chestnut,cream}
for j in $J; do ( s=$(date +%s); case $j in
  metal) python3 paint_metal.py "$A" "$B" "$O";; leather) python3 paint_leather.py "$A" "$B" "$O";; cloth) python3 paint_cloth.py "$A" "$B" "$O" $COATS;;
  coat-normal) python3 paint_coat.py "$B" ../textures/coat_normal.png "$O" normal;; coat) python3 paint_coat.py "$B" - "$O" $COATS;; hair) python3 hair_tex.py "$O";; small) python3 paint_small.py ../textures "$O";;
  esac || echo "FAILED $j"; echo "$j $(( $(date +%s) - s )) s" ) & while [ "$(jobs -rp | wc -l)" -ge "${MAX:-3}" ]; do wait -n; done; done; wait
