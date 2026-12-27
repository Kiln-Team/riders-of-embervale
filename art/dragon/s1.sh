# the first sheet, on the Mac: sculpt every idea in three poses, then draw it
W=work; py src/sheet1.py $W ref $OUT || exit 1
while read k c h; do forge skin $W/s1/$k.txt $W/s1/$k $c $h || exit 1; done < $W/s1/jobs.txt
py -c "
import numpy as np
P,F=np.load('$W/s1/man.P.npy'),np.load('$W/s1/man.F.npy');n=len(P);F2=np.vstack([F,F[:,::-1]+n]);np.save('$W/s1/man.F.npy',F2.astype('i4'));P=np.vstack([P,P*(-1,1,1)])
for k in open('$W/s1/men.txt').read().split(): np.save(f'$W/s1/{k}_man.P.npy',(P+np.load(f'$W/s1/{k}_man.npy')*(1,0,1)).astype('f4'))"
forge look $W/s1/look.txt
L=(); for k in plunger bull heron viper; do for p in "side|standing" "fly|flying, from below" "clay|beside a horse with its rider" "head|head, with a man of 1.80 m"; do f=${p%%|*}; L+=("$OUT/${k}_$f.npy|$k: ${p#*|}"); done; done
bl src/pics.py $OUT/sheet1.jpg 4 640 427 "${TITLE:-Four ideas for the dragon}" "${L[@]}"; rm -f "${OUT:?}"/*.npy
