# stance.sh <pose>: the dragon in a pose; pictures stay as .npy in $OUT for pics.py. With NET=work/net the finished sculpt takes the pose by its weights, else the plain clay is posed.
P=$1; W=work/st_$P; py src/stance.py work ref $OUT $P || exit 1
if [ -n "$NET" ]; then forge sculpt $NET/w $NET/w $NET/clay.txt $NET/seeds.npy $W/body ${STEP:-.0085} -30 -30 -30 30 30 30 $W/pose.npy; else forge skin $W/clay.txt $W/body ${CELL:-.018} 0; fi || exit 1
forge skin $W/tongue.txt $W/tongue .010 0 && forge look $W/look.txt
