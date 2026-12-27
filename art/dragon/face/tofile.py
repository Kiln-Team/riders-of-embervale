"""tofile.py OUTDIR [names]: out/*.npy -> head_*.png, several at once"""
import sys,numpy as np; from PIL import Image; from concurrent.futures import ProcessPoolExecutor
def one(n): a=np.load(f'out/{n}.npy'); a=np.repeat(a[...,None],3,2) if a.ndim==2 else a; Image.fromarray(a).save(f'{sys.argv[1]}/{"horn" if n.startswith("horn") else "head"}_{n.replace("horn_","")}.png',compress_level=int(sys.argv[2])); return n
if __name__=='__main__':
    with ProcessPoolExecutor(4) as p: print(list(p.map(one,sys.argv[3:])))
