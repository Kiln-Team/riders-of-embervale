"""net.py: her head's net (level 0) with its pieces on the picture named, and small helpers"""
import numpy as np, os
B='out/dragon/'
def islands(n,F):
    lab=np.arange(n)
    while True:
        l=lab.copy(); m=lab[F].min(1)
        for k in range(3): np.minimum.at(l,F[:,k],m)
        l=l[l]
        if (l==lab).all(): return lab
        lab=l
class Head:
    def __init__(s,f=B+'hips/work/lv-t24/lod0.npz'):
        z=np.load(f,allow_pickle=True); s.z=z; k='dragon_head.'; s.P,s.N,s.T,s.uv,s.F,s.J,s.W=[z[k+q].astype(float if q not in 'FJ' else int) for q in ('P','N','T','uv','F','J','W')]
        l=islands(len(s.P),s.F); s.part=np.zeros(len(l),'i4')     # 1 neck, 2 head, 3 jaw, 4 floor and wall of the throat, 5 palate; minus = her right side
        for a in np.unique(l):
            k=l==a; p,u=s.P[k],s.uv[k]; side=1 if p[:,0].mean()>0 else -1; q=1 if p[:,2].min()<2 else 4 if u[:,0].max()<.06 and u[:,1].max()<.2 else 5 if u[:,0].max()<.2 and u[:,1].max()<.2 else 2 if p[:,1].max()>6 else 3; s.part[k]=q*side
