# piece.sh <key> <the scene's sum> <seconds at most> <every n-th>: draws in $KILN_KEEP; when nothing is left, the films go to $KILN_OUT/r
set -o pipefail; a=$1 P=pics/$1-$2 O=$KILN_OUT/r n=$4
nice -n 10 blender -b --factory-startup --python-exit-code 1 --python src/draw.py -- "$a.scene.npz" "$P" "$3" "$n" 2>&1 | grep -E "READY|DREW|LEFT|Error|error|File|line" | tee last.txt || exit 1
grep -q "^LEFT" last.txt || exit 1
grep -q "^LEFT 0" last.txt || exit 0
for v in side eyes; do
  if [ "$n" = 1 ]; then ffmpeg -v error -y -framerate 60 -i "$P/$v-%05d.jpg" -c:v libx264 -preset medium -crf 19 -pix_fmt yuv420p -movflags +faststart "$O/$a-$v.mp4" || exit 1; s=30; else s=1; fi
  ffmpeg -v error -y -pattern_type glob -i "$P/$v-*.jpg" -vf "select=not(mod(n\,$s)),scale=400:-1,tile=5x7:padding=3:color=0x202020" -frames:v 1 -q:v 3 "$O/$a-$v.jpg" || exit 1
done
echo "FILM $a done"
