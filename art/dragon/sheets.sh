# sheets.sh <name> <every n-th picture> <starting with>: more sheets from pictures that are already drawn, so that every single one gets looked at
n=$1; e=$2; f=$3; mkdir -p $OUT; ffmpeg -v error -y -framerate 60 -i work/film/$n/p/%05d.jpg -vf "select='eq(mod(n\,$e)\,$f)',scale=320:-1,tile=8x10:padding=2:color=0x202020" -fps_mode passthrough -q:v 3 $OUT/$n-$e-$f-%02d.jpg; ls -la $OUT
