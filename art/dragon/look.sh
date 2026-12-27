# look.sh <film> <out> <every> <columns> <rows> <width> [crop w:h:x:y]: a drawn film on sheets, every n-th picture
n=$1; o=$2; shift 2; c=${5:+crop=$5,}; mkdir -p $OUT; ffmpeg -v error -y -framerate 60 -i work/film/$n/p/%05d.jpg -vf "${c}select='not(mod(n\,$1))',scale=$4:-1,tile=$2x$3:padding=3:color=0x202020" -fps_mode passthrough -q:v 3 $OUT/$o-%02d.jpg; ls $OUT
