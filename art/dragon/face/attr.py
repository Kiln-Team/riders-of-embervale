"""attr.py: what every corner of the head's skin knows for the painter -> in/*.npy: how far inside the mouth it lies (metres from the rim of the lips, + inside), how closed in it is at the nostrils"""
from net import *; from teeth import near, pieces; import os
def weld(P): return np.unique(np.round(P,5),axis=0,return_inverse=True)[1].reshape(-1)
def rim(h):
    """the rim of her left lips: upper lip from the front to the corner, lower lip back to the front"""
    P,F=h.P,h.F; up,lo=[],[]; T=P[F]; pt=np.abs(h.part[F[:,0]]); pos=T[:,:,0].min(1)>-1e-3
    for z0 in np.arange(7.70,9.56,.02):
        for q,out in (((2,5),up),((3,4),lo)):
            m=pos&np.isin(pt,q)&(T[:,:,2].min(1)<z0)&(T[:,:,2].max(1)>z0); e=[]
            for p in T[m]:
                d=p[:,2]-z0
                for k in range(3):
                    a,b=k,(k+1)%3
                    if d[a]*d[b]<0: e.append(p[a]+(p[b]-p[a])*d[a]/(d[a]-d[b]))
            if len(e)<4: continue
            e=np.array(e); e=e[(e[:,1]<6.0)&((e[:,1]>5.6)|(z0>8.1))] if out is up else e
            if out is up: s=e[:,1]+0*e[:,0]; k=np.argsort(s)[:3]
            else: k=np.argsort(-e[:,1])[:3]
            out.append(np.r_[e[k,:2].mean(0),z0])
    up,lo=np.array(up),np.array(lo); return up,lo
def sm(a,n=5): p=np.pad(a,((n,n),(0,0)),mode='edge'); k=np.ones(2*n+1)/(2*n+1); return np.stack([np.convolve(p[:,i],k,'valid') for i in range(3)],1)
def seg(p,L):
    a,b=L[:-1],L[1:]; d=b-a; q=p[:,None]-a[None]; t=np.clip((q*d).sum(2)/np.maximum((d*d).sum(1),1e-12),0,1); D=np.linalg.norm(q-t[...,None]*d,axis=2); i=D.argmin(1); return D[np.arange(len(p)),i],i+t[np.arange(len(p)),i]
def inside(h,up,lo):
    P=np.abs(h.P*[1,0,0])+h.P*[0,1,1]; w=weld(h.P); n=w.max()+1; lim=np.full(len(P),-1.); q=np.abs(h.part); z=P[:,2]
    u=np.isin(q,(2,5)); lim[u]=np.interp(z[u],up[:,2],up[:,0]); l=np.isin(q,(3,4)); lim[l]=np.interp(z[l],lo[:,2],lo[:,0]); lim[z<7.70]=.35; lim[z<7.2]=-1; free=P[:,0]<lim; free[l&(z>lo[-1,2])]=False; free[u&(z>up[-1,2])]=False
    f=np.zeros(n,bool); f[w]=True; np.logical_and.at(f,w,free); seed=np.zeros(n,bool); seed[w[(q==5)&(P[:,0]<.1)]]=1; seed[w[(q==4)&(P[:,0]<.1)&(z>7.4)]]=1; seed&=f; E=w[h.F]
    while True:
        t=seed[E].any(1); s=seed.copy(); s[E[t]]=True; s&=f
        if (s==seed).all(): break
        seed=s
    return seed[w]
if __name__=='__main__':
    os.makedirs('in',exist_ok=True); h=Head(); up,lo=rim(h); up,lo=sm(up),sm(lo); C=np.array((.36,5.745,7.655)); L=np.vstack([up[::-1],[up[0]*.45+C*.55],C[None],[lo[0]*.45+C*.55],lo]); L=np.vstack([[[0,up[-1,1],up[-1,2]+.02]],L,[[0,lo[-1,1],lo[-1,2]+.02]]]); print('rim',len(L),L[[1,len(up),len(up)+2,-2]].round(3))
    ins=inside(h,up,lo); d,_=seg(np.c_[np.abs(h.P[:,0]),h.P[:,1:]],L); sd=np.where(ins,d,-d); print('inside corners',ins.sum(),{int(k):(int((ins&(h.part==k)).sum()),int((h.part==k).sum())) for k in np.unique(h.part)})
    np.save('in/rim.npy',L.astype('f4')); np.savez('attr.npz',sd=sd,ins=ins,L=L,C=C)
    import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt; f,ax=plt.subplots(2,3,figsize=(21,12)); T=h.P[h.F]; s=sd[h.F]
    for a,z0 in zip(ax.flat,(7.66,7.69,7.72,7.8,7.99,9.3)):
        for i in np.flatnonzero((T[:,:,2].min(1)<z0)&(T[:,:,2].max(1)>z0)&(T[:,:,0].mean(1)>-.02)&(T[:,:,0].max(1)<.7)):
            p,q=T[i],T[i,:,2]-z0; e=[p[k]+(p[(k+1)%3]-p[k])*q[k]/(q[k]-q[(k+1)%3]) for k in range(3) if q[k]*q[(k+1)%3]<0]
            if len(e)==2: v=s[i].mean(); a.plot([e[0][0],e[1][0]],[e[0][1],e[1][1]],color='crimson' if v>.012 else 'orange' if v>-.0 else '0.4',lw=2)
        a.set_aspect('equal'); a.set_title(str(z0)); a.set_ylim(4.7,6.2)
    plt.tight_layout(); plt.savefig('attr.png',dpi=50)
