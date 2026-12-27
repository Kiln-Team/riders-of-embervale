# grey.sh [stand] [head]: new shapes in plain grey: standing with its wings folded into fans, and the head. Without a word: the net first, then both
N=work/net; G=$PWD/work/pics; mkdir -p $G; O2=$OUT; W0=${*:-net stand head}; want(){ [[ " $W0 " == *" $1 "* ]]; }
if want net; then . src/net.sh; fi; export NET=work/net; N=work/net
if want stand; then OUT=$G; SIZE="1500 1000" STEP=.0105 VIEWS=quarter,side,front,behind . src/stance.sh stand || exit 1; OUT=$O2; fi
if want head; then forge skin $N/tongue.txt $N/tongue .007 0 && py src/close.py $N $G face,side,front,above ${HSTEP:-.0042} && . $N/close.sh || exit 1; fi
bl src/pics.py $OUT/grey.jpg 2 1250 833 "" "$G/stand_quarter.npy|standing, beside a horse with its rider" "$G/stand_side.npy|from the side" "$G/face.npy|the head" "$G/side.npy|the head from the side" && bl src/pics.py $OUT/more.jpg 2 1000 667 "" "$G/stand_front.npy|front" "$G/stand_behind.npy|behind" "$G/front.npy|front" "$G/above.npy|above"
