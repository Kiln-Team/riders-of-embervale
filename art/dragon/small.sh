# small.sh <name> <first> <last> <step>: a piece of a played scene, small and in bright light, on sheets of 7 by 9 to look at every picture
n=$1; D=work/film/$n; P=$D/s$4; mkdir -p $OUT; rm -rf "${P:?}"; SIZE="${SIZE:-576 324}" SAMPLES=${SAMPLES:-6} PLAIN=1 bl src/draw.py $D/scene.npz work/low work/models/textures/dragon $P $2 $3 $4 | grep -vE "use_nodes" | tail -3; ls $P | wc -l
ffmpeg -v error -y -pattern_type glob -i "$P/*.jpg" -vf "scale=300:-1,tile=7x9:padding=2:color=0x202020" -q:v 3 $OUT/$n-$2-%02d.jpg; rm -rf "${P:?}"; ls $OUT
