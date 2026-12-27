# part.sh <name> <first> <every n-th> <columns> <rows> <width> <sheets>: looks at drawn pictures while others are still being made
n=$1; mkdir -p $OUT; ffmpeg -v error -y -framerate 60 -start_number $2 -i work/film/$n/p/%05d.jpg -vf "select='not(mod(n\,$3))',scale=$6:-1,tile=$4x$5:padding=2:color=0x202020" -frames:v $7 -fps_mode passthrough -q:v 3 $OUT/from$2-%02d.jpg
