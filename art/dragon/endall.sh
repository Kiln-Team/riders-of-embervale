#!/usr/bin/env bash
# endall.sh: the whole performance, every picture, in three parts one after the other -> out/dragon/end/look/{f1,f2,f3}/film.mp4 and sheets
cd "$(dirname "$0")"; export FILM=1
./endpc.sh f1 "1.5-8.3:fall 8.3-10.2:side" 8 300 8 | tail -1; ./endpc.sh f2 "10.2-16:near" 8 300 8 | tail -1; ./endpc.sh f3 "16-18.9:side 18.9-21.59:hunter" 8 300 8 | tail -1
