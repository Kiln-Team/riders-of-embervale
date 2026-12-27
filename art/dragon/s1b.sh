# the settled design: the body in its stance beside a horse with its rider, and the head from three sides
SIZE="1500 1000" . src/stance.sh stand || exit 1
export HEADONLY=1; W=work/rest; SIZE="1100 733" RAYS=32 py src/rest.py work $OUT face,side,front,eye,back,above || exit 1; . $W/box.sh
forge skin $W/clay.txt $W/head .0065 1 $HEADBOX && forge skin $W/tongue.txt $W/tongue .006 1 $HEADBOX && forge look $W/look.txt || exit 1
bl src/pics.py $OUT/s1b.jpg 3 1000 667 "" "$OUT/stand_quarter.npy|standing, beside a horse with its rider" "$OUT/stand_side.npy|from the side" "$OUT/stand_black.npy|outline" "$OUT/stand_high.npy|high" "$OUT/stand_front.npy|front" "$OUT/stand_behind.npy|behind" "$OUT/stand_head.npy|head in the stance" "$OUT/face.npy|head" "$OUT/side.npy|side" "$OUT/front.npy|front" "$OUT/eye.npy|eye" "$OUT/back.npy|crown"; rm -f "${OUT:?}"/*.npy
