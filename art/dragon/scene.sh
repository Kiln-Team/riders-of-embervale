# scene.sh [name]: works out the twenty seconds and looks for jerks (no graphics chip needed); the scene also goes to out/dragon/scene for a drawing on the PC
D=work/film/${1:-first}; mkdir -p $D $OUT; py src/film.py $D/new.npz && mv $D/new.npz $D/scene.npz && cp $D/scene.npz $OUT/ && py src/jolts.py $D/scene.npz
