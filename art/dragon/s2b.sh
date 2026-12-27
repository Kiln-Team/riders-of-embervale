# s2b.sh <name> <pose:view,view> ...: the same pictures in both sets of colours, side by side
n=$1; shift; L=(); for j in "$@"; do py src/stance.py work ref $OUT ${j%%:*} > /dev/null || exit 1; done
for t in 1 2; do mkdir -p work/pics2/t$t; TONE=$t SIZE="${SIZE:-1300 867}" SAMPLES=${SAMPLES:-72} bl src/shots.py work/low/lod0.npz work/models/textures/dragon work ref work/pics2/t$t "$@" || exit 1; done
for j in "$@"; do for v in $(echo ${j#*:} | tr , ' '); do for t in 1 2; do L+=("work/pics2/t$t/${j%%:*}_$v.png|$([ $t = 1 ] && echo "A  basalt, dark grey, wings of smoky brown" || echo "B  iron brown, wings like weathered copper")"); done; done; done
bl src/pics.py $OUT/$n.jpg 2 1300 867 "" "${L[@]}"
