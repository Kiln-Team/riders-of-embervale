# net.sh: clay -> net -> scales. Leaves everything in work/net
N=work/net; mkdir -p $N; T(){ echo "TIME $1 $SECONDS s"; }
py src/make.py $N && forge skin $N/clay.txt $N/raw ${RAW:-.012} 1 && T skin && forge remesh $N/clay.txt $N/raw $N/sizes.txt $N/n 8 && T remesh || exit 1
forge labels $N/clay.txt $N/n.P.npy $N/lab.npy && forge around $N/clay.txt $N/n.P.npy $N/n.N.npy $N/ar.npy .03 .10 .30 -.12 && T labels || exit 1
py src/fields.py $N && T fields && forge sow $N/w $N/w $N/clay.txt $N/plates.npy $N/seeds.npy 7 && T sow || exit 1
py src/weights.py $N first && forge warm $N/w $N/w0.npy $N/reach.npy $N/w1.npy 160 && py src/weights.py $N last && T weights || exit 1
