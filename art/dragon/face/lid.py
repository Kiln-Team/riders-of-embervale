from net import *; import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt, sys
Q=np.load('../../mac/job/poses.npz'); H=Q['H']; sys.path.insert(0,'art/dragon')
import show; r=show.dragon().rig; names=list(r.names); c=show.dragon(); E=c.G(c.eye[0][None])[0]*c.size; er=c.eye[4]*c.q['head_l']/1.9*c.size; print('eye',E.round(3),'radius',round(er,4),'mouth_fire',(np.asarray(r.head)[names.index('mouth_fire')]*c.size).round(3))
h=Head(); z=h.z
def pose(P,J,W,k):
    R,X=Q[k+'.R'].astype(float),Q[k+'.X'].astype(float); W=W/W.sum(1,keepdims=True); return sum(W[:,i,None]*(np.einsum('nab,nb->na',R[J[:,i]],P-H[J[:,i]])+X[J[:,i]]) for i in range(4))
D=np.zeros((len(h.P),len(names))); np.add.at(D,(np.arange(len(h.P))[:,None],h.J),h.W); used=[(names[i],round(D[:,i].sum(),1)) for i in np.argsort(-D.sum(0)) if D[:,i].sum()>.5]; print(used)
hp,hj,hw=[z['dragon_horn.'+q].astype(float if q!='J' else int) for q in 'PJW']; ball=np.abs(np.linalg.norm(hp-E,axis=1)-er)<.004; print('ball corners',ball.sum())
iH=names.index('head'); near=np.flatnonzero(np.linalg.norm(h.P-E,axis=1)<er*1.6)
for k in ('stand@1','stand@3','dazed@3.5'):
    if k+'.R' not in Q: print(k,'no'); continue
    X=pose(h.P,h.J,h.W,k); c0=Q[k+'.R'][iH]@(E-H[iH])+Q[k+'.X'][iH]; B_=pose(hp[ball],hj[ball],hw[ball],k); d=np.linalg.norm(X[near]-c0,axis=1); print(k,'ball radius',np.linalg.norm(B_-c0,axis=1).min().round(4),np.linalg.norm(B_-c0,axis=1).max().round(4),'nearest lid corners',np.sort(d)[:14].round(4))
    T=np.flatnonzero(np.isin(h.F,near).all(1)); G=X[h.F[T]]; m=[]; 
    for a in np.linspace(0,1,7):
        for b in np.linspace(0,1-a,max(1,int(round((1-a)*6))+1)): m.append(np.linalg.norm(G[:,0]*a+G[:,1]*b+G[:,2]*(1-a-b)-c0,axis=1))
    m=np.min(m,0); print('   triangles under the ball',(m<er).sum(),'under 1.01',(m<er*1.01).sum(),'deepest',(er-m.min()).round(4))
# jaw share round the corner, seen from the side
f,ax=plt.subplots(1,3,figsize=(22,8)); jw=D[:,names.index('jaw')]; m=(h.P[:,0]>.2)&(h.P[:,2]>7.1)&(h.P[:,2]<8.1)&(h.P[:,1]>5.2)&(h.P[:,1]<6.2); s=ax[0].scatter(h.P[m,2],h.P[m,1],c=jw[m],cmap='coolwarm',s=22,marker='o'); plt.colorbar(s,ax=ax[0]); ax[0].set_aspect('equal'); ax[0].grid(alpha=.3)
X=pose(h.P,h.J,h.W,'roar_ground@1.5'); R=Q['roar_ground@1.5.R'][iH]; Y=(X-Q['roar_ground@1.5.X'][iH])@R+H[iH]; tri=h.F[np.isin(h.F,np.flatnonzero(m)).all(1)]; ax[1].triplot(h.P[:,2],h.P[:,1],tri,lw=.5); ax[1].set_aspect('equal'); ax[2].triplot(Y[:,2],Y[:,1],tri,lw=.5); ax[2].set_aspect('equal'); plt.tight_layout(); plt.savefig('corner.png',dpi=62)
np.savez('eye.npz',E=E,er=er,names=np.array(names))
