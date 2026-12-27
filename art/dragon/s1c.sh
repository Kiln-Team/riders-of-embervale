# the settled design, in three jobs (each leaves its pictures in work/pics): s1c.sh is the net and the stance, s1d.sh the open wings, s1e.sh the head and the sheet
. src/net.sh; export NET=work/net; O2=$OUT; mkdir -p work/pics; OUT=$PWD/work/pics; SIZE="1500 1000" VIEWS=quarter,side,front . src/stance.sh stand || exit 1; OUT=$O2; T stance
bl src/pics.py $OUT/s1c.jpg 2 1250 833 "" work/pics/stand_quarter.npy work/pics/stand_side.npy work/pics/stand_front.npy
