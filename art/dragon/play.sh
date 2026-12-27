# play.sh <name> <clip[:seconds] ...>: the clips one after the other as the game plays them, and where they jerk; film.sh and join.sh <name> then draw it
n=$1; shift; D=work/film/$n; mkdir -p $D; py src/play.py work/clips $D/scene.npz "$@" && py src/jolts.py $D/scene.npz
