# levels.sh: the four levels beside each other in small views, drawn on the processor
Q=(); for j in stand spread; do py src/stance.py work ref $OUT $j > /dev/null || exit 1; done
for n in 0 1 2 3; do P=work/pics3/l$n; mkdir -p $P; CPU=1 SIZE="900 600" SAMPLES=24 bl src/shots.py work/low/lod$n.npz work/models/textures/dragon work ref $P stand:quarter,face spread:quarter || exit 1; done
for v in stand_quarter stand_face spread_quarter; do for n in 0 1 2 3; do Q+=("work/pics3/l$n/$v.png|level $n"); done; done; bl src/pics.py $OUT/levels.jpg 4 900 600 "" "${Q[@]}"
