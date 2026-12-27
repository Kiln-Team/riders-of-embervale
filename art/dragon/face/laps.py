"""where two far apart parts of her head's skin share a place on the picture"""
from net import *
h=Head('lv/lod0.npz'); at=np.load('attr.npz'); C=at['C']; R=2048; q=h.uv*[R,-R]+[0,R]; own=np.full((R,R),-1); pairs={}; Z=h.P[h.F].mean(1); n=0
for f,t in enumerate(h.F):
    if abs(h.part[t[0]])>=4 and h.part[t[0]]<0: continue
    x=q[t]; a=np.ceil(x.min(0)-.5).astype(int); b=np.floor(x.max(0)-.5).astype(int); X,Y=np.meshgrid(np.arange(a[0],b[0]+1),np.arange(a[1],b[1]+1)); 
    if not X.size: continue
    e1,e2=x[1]-x[0],x[2]-x[0]; d=e1[0]*e2[1]-e2[0]*e1[1]
    if abs(d)<1e-9: continue
    sx,sy=X+.5-x[0,0],Y+.5-x[0,1]; u=(sx*e2[1]-e2[0]*sy)/d; v=(e1[0]*sy-sx*e1[1])/d; m=(u>=0)&(v>=0)&(u+v<=1); Xm,Ym=np.clip(X[m],0,R-1),np.clip(Y[m],0,R-1); o=own[Ym,Xm]
    for g in np.unique(o[o>=0]):
        if np.linalg.norm(Z[g]*[1,1,1]-Z[f])>.05: pairs[(g,f)]=int((o==g).sum())
    own[Ym,Xm]=f
print(len(pairs),'pairs,',sum(pairs.values())*4,'pixels of 4096')
import collections; c=collections.Counter()
for (g,f),k in pairs.items(): c[(int(h.part[h.F[g,0]]),tuple((Z[g]).round(1)),int(h.part[h.F[f,0]]),tuple(Z[f].round(1)))]+=k*4
for k,v in c.most_common(12): print(v,k)
np.save('laps.npy',np.array(sorted({i for p in pairs for i in p})))
