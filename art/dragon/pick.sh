# pick.sh <name> <columns> <width> <picture ...>: single drawn pictures side by side
n=$1; c=$2; w=$3; shift 3; mkdir -p $OUT; L=; k=0; for i in "$@"; do L="$L -i work/film/$n/p/$(printf %05d $i).jpg"; k=$((k+1)); done; ffmpeg -v error -y $L -filter_complex "concat=n=$k:v=1,scale=$w:-1,tile=${c}x$(( (k+c-1)/c )):padding=3" -frames:v 1 -q:v 2 $OUT/pick.jpg
