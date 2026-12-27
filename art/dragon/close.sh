# close.sh <views> <name> <columns> <step>: pictures of the finished sculpt from close by
N=work/net; forge skin $N/tongue.txt $N/tongue .007 0 && py src/close.py $N $OUT $1 $4 && . $N/close.sh || exit 1; L=(); for v in ${1//,/ }; do L+=("$OUT/$v.npy|$v"); done; bl src/pics.py $OUT/$2.jpg $3 ${CW:-1000} ${CH:-667} "" "${L[@]}"; rm -f "${OUT:?}"/*.npy
