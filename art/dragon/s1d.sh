export NET=work/net; O2=$OUT; OUT=$PWD/work/pics; for p in spread:front,quarter glide:below,black; do SIZE="1500 1000" STEP=.0115 VIEWS=${p#*:} . src/stance.sh ${p%:*} || exit 1; done; OUT=$O2
bl src/pics.py $OUT/s1d.jpg 2 1250 833 "" work/pics/spread_front.npy work/pics/spread_quarter.npy work/pics/glide_below.npy work/pics/glide_black.npy
