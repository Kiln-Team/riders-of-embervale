# film.sh <name> <first> <last> [step]: draws a piece of the scene that scene.sh made (400 pictures are about three minutes on the Mac); with a step only an overview. join.sh puts the pieces together
n=$1; shift; L=work/low; X=work/models/textures/dragon; D=work/film/$n; P=$D/p${3:+$3}; mkdir -p $OUT; [ -z "$3" ] || rm -rf "${P:?}"
SIZE="${SIZE:-1280 720}" SAMPLES=${SAMPLES:-8} bl src/draw.py $D/scene.npz $L $X $P "$@" | grep -vE "use_nodes" || exit 1
[ -z "$3" ] || ffmpeg -v error -y -pattern_type glob -i "$P/*.jpg" -vf "scale=480:-1,tile=6x6:padding=3:color=0x202020" -q:v 3 $OUT/$n-all-%02d.jpg
