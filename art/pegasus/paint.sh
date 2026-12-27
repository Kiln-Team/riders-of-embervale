#!/bin/bash
# Paints everything the pegasus does not share with the horse: paint.sh <horse atlas.json> <horse bake dir> <scratch dir>
cd "$(dirname "$0")"; export OMP_NUM_THREADS=1 PYTHONDONTWRITEBYTECODE=1
python3 coat_tex.py "$1" "$2" "$3" coat & python3 coat_tex.py "$1" "$2" "$3" cloth & wait; python3 feather_tex.py ../../models/textures
