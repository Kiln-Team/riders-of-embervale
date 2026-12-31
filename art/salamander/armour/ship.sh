#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
# One armor into the mod's files: bash art/salamander/armour/ship.sh KEY PYTHON [cores]   (PYTHON: one with numpy, scipy and Pillow). The models of all four levels, the pictures at their final size.
set -e; cd "$(dirname "$0")/../.."; key=$1 py=$2; t=$(mktemp -d)
FINAL=1 nice -n 19 "$py" -B -m salamander.armour.${key}_paint "$t"
nice -n 19 "$py" -B -m salamander.armour.write "$key" ../packs/heights
for f in "$t"/armour_${key}_*.png; do cmp -s "$f" ../packs/heights/models/textures/salamander/$(basename "$f") || cp "$f" ../packs/heights/models/textures/salamander/; done
rm -rf "$t"; du -cb ../packs/heights/models/textures/salamander/armour_${key}_* ../packs/heights/models/mounts/salamander/armour/${key}* | tail -1
