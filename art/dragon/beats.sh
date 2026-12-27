# beats.sh: one beat of the wings in eight pictures from the front quarter and eight from the side, drawn on the processor; and the same beat as a clip on the second level (dragon_beat.glb)
P=work/pics3; mkdir -p $P; V=(); Q=(); for s in 00 14 29 44 58 70 81 91; do V+=("beat_$s:front,side"); py src/stance.py work ref $OUT beat_$s || exit 1; done
for v in front side; do for j in "${V[@]}"; do Q+=("$P/${j%%:*}_$v.png|${j:5:2} hundredths, $v"); done; done
CPU=1 SIZE="840 560" SAMPLES=${SAMPLES:-12} bl src/shots.py work/low/lod0.npz work/models/textures/dragon work ref $P "${V[@]}" && bl src/pics.py $OUT/beats.jpg 4 840 560 "" "${Q[@]}" && py src/build.py work/low $OUT/dragon_beat.glb beat
