from net import *; import sys
Q=np.load('../../mac/job/poses.npz'); H=Q['H']; e=np.load('eye.npz'); E,er,names=e['E'],float(e['er']),list(e['names']); iH=names.index('head')
def pose(P,J,W,k):
    R,X=Q[k+'.R'].astype(float),Q[k+'.X'].astype(float); W=W/W.sum(1,keepdims=True); return sum(W[:,i,None]*(np.einsum('nab,nb->na',R[J[:,i]],P-H[J[:,i]])+X[J[:,i]]) for i in range(4))
def rays(h,k,n=61,wide=1.25):
    """from the middle of the ball outwards, in the head's own directions: how far out the outermost lid lies (0 = no lid there)"""
    X=pose(h.P,h.J,h.W,k); R=Q[k+'.R'][iH].astype(float); c0=R@(E-H[iH])+Q[k+'.X'][iH]; Y=(X-c0)@R; near=np.linalg.norm(Y,axis=1)<er*1.7; F=h.F[near[h.F].all(1)]; T=Y[F]; u=np.array((.90,.06,.42)); o=u/np.linalg.norm(u); f=np.cross((0,1,0),o); f/=np.linalg.norm(f); f=f if f[2]>0 else -f; up=np.cross(f,o); up=up if up[1]>0 else -up
    a=np.linspace(-wide,wide,n); A,B_=np.meshgrid(a,a); d=(o[None,None]*np.cos(A)[...,None]*np.cos(B_)[...,None]+f*np.sin(A)[...,None]*np.cos(B_)[...,None]+up*np.sin(B_)[...,None]).reshape(-1,3); out=np.zeros(len(d)); tri=np.full(len(d),-1); face=np.zeros(len(d)); e1,e2=T[:,1]-T[:,0],T[:,2]-T[:,0]; nn=np.cross(e1,e2)
    for i,q in enumerate(d):
        p=np.cross(q,e2); det=(e1*p).sum(1); iv=1/np.where(abs(det)<1e-14,1e-14,det); s=-T[:,0]; U=(s*p).sum(1)*iv; g=np.cross(s,e1); V=(g@q)*iv; t=(e2*g).sum(1)*iv; m=(U>=0)&(V>=0)&(U+V<=1)&(t>er*.6)&(t<er*1.6)
        if m.any(): j=np.flatnonzero(m)[t[m].argmax()]; out[i]=t[j]; tri[i]=j; face[i]=nn[j]@q
    return out.reshape(n,n),tri,face.reshape(n,n),F,Y,d
if __name__=='__main__':
    h=Head()
    for k in ('stand@1','stand@3','dazed@3.5'):
        t,tri,face,F,Y,d=rays(h,k); n=len(t); print(k); 
        for r in range(n-1,-1,-3): print(''.join(' ' if t[r,c]==0 else 'x' if t[r,c]<er*.93 else 'o' if t[r,c]<er else '-' if t[r,c]<er*1.02 else '.' for c in range(n)))
        b=(t>0)&(t<er); print('ball in front of the outermost lid:',b.sum(),'of',n*n,'depth max',(er-t[b]).max().round(4) if b.any() else 0)
