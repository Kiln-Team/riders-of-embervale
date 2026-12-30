#!/usr/bin/env bash
# icon.sh <picture of look.py's view "icon"> <name>: the item's picture, art/icons/stable/<name>.png (512) and icons/stable/<name>.png (256, what the mod loads)
set -e; cd "$(dirname "$0")/../.."; magick "$1" -trim +repage -resize 470x470 -background none -gravity center -extent 512x512 -modulate 116,112 -sigmoidal-contrast 3x45% "art/icons/stable/$2.png"; magick "art/icons/stable/$2.png" -filter Lanczos -resize 256x256 "icons/stable/$2.png"
