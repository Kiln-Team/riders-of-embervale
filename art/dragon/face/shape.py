"""shape.py OUT [levels]: the few points that move in her face, all levels, both colours: the nostril opens deeper and its rim is smooth, the lining of the upper lid stays under the lid, the tongue has a soft outline and dips into the floor, the eye has its larger place on the picture. Same triangles, corners, shares, joints."""
import sys; from net import *; from teeth import pieces; from poke import pose; import poke
sm=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1)); unit=lambda v: v/np.maximum(np.linalg.norm(v,axis=-1,keepdims=True),1e-12)
CUT=np.array([[0.176,6.016,9.282],[0.201,5.971,9.345],[0.192,5.92,9.383],[0.165,5.895,9.388]]); OUT=np.array((.67,.47,.58)); OUT/=np.linalg.norm(OUT); EYE_AT=(1428,309,480)       # the eye's new place: x, y from the top, side, in 2048
def weld(P): u,w=np.unique(np.round(P,5),axis=0,return_inverse=True); return w.reshape(-1),len(u)
def geo(P,F,w,n): v=np.cross(P[F[:,1]]-P[F[:,0]],P[F[:,2]]-P[F[:,0]]); o=np.zeros((n,3)); [np.add.at(o,w[F[:,k]],v) for k in range(3)]; return unit(o)
def turned(N,a,b):   # each direction N turned as a turns into b
    v=np.cross(a,b); c=(a*b).sum(1); k=1/np.maximum(1+c,1e-3); return N*c[:,None]+np.cross(v,N)+v*((v*N).sum(1)*k)[:,None]
def finish(z,p,P1):
    P,N,T,F=z[p+'.P'].astype(float),z[p+'.N'].astype(float),z[p+'.T'].astype(float),z[p+'.F'].astype(int); w,n=weld(P); g0,g1=geo(P,F,w,n)[w],geo(P1,F,w,n)[w]; ch=((g0-g1)**2).sum(1)>1e-10; N1=np.where(ch[:,None],unit(turned(N,g0,g1)),N); t=turned(T[:,:3],g0,g1); t=unit(t-N1*(t*N1).sum(1,keepdims=True)); T1=T.copy(); T1[ch,:3]=t[ch]
    for q,v in (('P',P1),('N',N1),('T',T1)): z[p+'.'+q]=np.where((ch|(np.abs(P1-P).max(1)>0))[:,None],v,z[p+'.'+q].astype(float)).astype(z[p+'.'+q].dtype)
def nose(P,F,w,n,rounds):
    X=np.zeros((n,3)); X[w]=P; e=np.vstack([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]); e=np.unique(np.sort(w[e],1),axis=0); e=e[e[:,0]!=e[:,1]]; Y=X.copy()
    def line(q):
        a,d=CUT[:-1],CUT[1:]-CUT[:-1]; v=q[:,None]-a[None]; t=np.clip((v*d).sum(2)/(d*d).sum(1),0,1); g=v-t[...,None]*d; D=np.linalg.norm(g,axis=2); i=D.argmin(1); k=np.arange(len(q)); return D[k,i],g[k,i],(i+t[k,i])/3,d[i]
    for s in (1,-1):
        M=np.array((s,1,1)); near=np.flatnonzero((np.linalg.norm(X*M-CUT.mean(0),axis=1)<.17)&(X[:,0]*s>.02)); D,_,al,_=line(X[near]*M); a=np.zeros(n); a[near]=(1-sm(.050,.085,D))*(1-.75*sm(.5,.8,al)); on=np.flatnonzero(a>0); 
        for _ in range(rounds):
            for lam in (.55,-.30):
                su=np.zeros((n,3)); ct=np.zeros(n); np.add.at(su,e[:,0],Y[e[:,1]]); np.add.at(su,e[:,1],Y[e[:,0]]); np.add.at(ct,e[:,0],1); np.add.at(ct,e[:,1],1); Y[on]+=lam*a[on,None]*(su[on]/np.maximum(ct[on],1)[:,None]-Y[on])
        q=Y[near]*M; D,g,al,d=line(q); ta=unit(d); y=unit(OUT-ta*(ta@OUT)[:,None]); x=np.cross(y,ta); gx,gy=(g*x).sum(1),(g*y).sum(1); k=np.exp(-((gx+.018)/.021)**2)*sm(.012,-.012,gy)*sm(-.10,-.02,gy)*(1-sm(.20,.52,al)); q=q-OUT*(.050*k)[:,None]; Y[near]=q*M
    return Y[w]
def lids(z,l):
    """with the eye shut the lining of the lid lies under the lid, not through it"""
    k_='dragon_head'; h=Head.__new__(Head); h.P,h.N,h.F,h.J,h.W=[z[k_+'.'+q].astype(float if q in 'PNW' else int) for q in 'PNFJW']; w,n=weld(h.P); E,er=poke.E,poke.er; H=poke.H; R,X=[poke.Q['stand@3.'+q].astype(float) for q in 'RX']; P=h.P.copy(); iH=poke.iH; r0=None; c0=R[iH]@(E-H[iH])+X[iH]; lidj=[poke.names.index(a) for a in ('eyelid_upper_L','eyelid_lower_L')]; share=(np.isin(h.J,lidj)*h.W).sum(1); total=0
    for it in range(4):
        Y=(pose(P,h.J,h.W,'stand@3')-c0); r=np.linalg.norm(Y,axis=1); r0=r if r0 is None else r0; near=r<er*1.7; F=h.F[near[h.F].all(1)]; T=Y[F]; nn=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]); front=(nn*T.mean(1)).sum(1)>0; g=np.zeros((n,3)); [np.add.at(g,w[F[:,k]],nn) for k in range(3)]; g=unit(g)[w]; inner=np.flatnonzero(near&((g*Y).sum(1)<-.35*r)&(share>.08)&(r>er*.75)); A=T[front]; e1,e2=A[:,1]-A[:,0],A[:,2]-A[:,0]; moved=0
        for i in inner:
            q=Y[i]/r[i]; p=np.cross(q,e2); det=(e1*p).sum(1); iv=1/np.where(np.abs(det)<1e-14,1e-14,det); s=-A[:,0]; u=(s*p).sum(1)*iv; gg=np.cross(s,e1); v=(gg@q)*iv; t=(e2*gg).sum(1)*iv; m=(u>=-.02)&(v>=-.02)&(u+v<=1.02)&(t>er*.7)&(t<er*1.6)
            if not m.any(): continue
            to=max(t[m].max()-.004,r0[i]-.010)
            if r[i]<=to: continue
            M=sum(h.W[i,c]/h.W[i].sum()*R[h.J[i,c]] for c in range(4)); P[i]+=np.linalg.inv(M)@(q*(to-r[i])); moved+=1
        o=np.zeros((n,3)); c=np.zeros(n); np.add.at(o,w,P); np.add.at(c,w,1); P=(o/c[:,None])[w]; total+=moved
        if not moved: break
    d=P-h.P; side=h.P[:,0]>0; m={tuple(k):i for i,k in enumerate(np.round(h.P[side]*[-1,1,1],4))}; idx=np.flatnonzero(side); 
    for i in np.flatnonzero(~side):                                     # the right eye as the left one
        j=m.get(tuple(np.round(h.P[i],4)))
        if j is not None and np.abs(d[idx[j]]).max()>0: P[i]=h.P[i]+d[idx[j]]*[-1,1,1]
    print('   lining of the lid: moved',total,'farthest %.4f m'%np.linalg.norm(P-h.P,axis=1).max()); return P
TW=None
def tongue(P,k):
    global TW; q=P[k]
    if TW is None: zs=np.arange(7.30,9.13,.02); TW=zs,np.array([np.abs(q[np.abs(q[:,2]-a)<.022,0]).max() if (np.abs(q[:,2]-a)<.022).any() else 0 for a in zs])
    zs,w0=TW; aim=np.interp(zs,(7.3,8.50,8.62,8.72,8.82,8.92,9.02,9.12),(1,1,1,1,1,1,1,1)); want=np.interp(zs,(8.50,8.62,8.74,8.86,8.98,9.12),(.107,.0965,.0845,.0725,.0610,.0480)); f=np.where((zs>8.55)&(w0>0),np.minimum(want/np.maximum(w0,.01),1.12),1.); f=np.convolve(np.pad(f,2,mode='edge'),np.ones(5)/5,'valid'); P=P.copy(); z=q[:,2]; P[k,0]*=np.interp(z,zs,f)*(1-.22*(1-sm(7.32,7.62,z))); P[k,1]-=.135*(1-sm(7.33,7.74,z)); return P
def main(out,levels):
    import os; os.makedirs(out,exist_ok=True); R=np.load('horn.rows.npy')
    for l in levels:
        for b in ('','b'):
            z=dict(np.load(B+f'hips/work/lv-t24/lod{l}{b}.npz',allow_pickle=True)); same={k:v.copy() for k,v in z.items()}; p='dragon_head'; P,F=z[p+'.P'].astype(float),z[p+'.F'].astype(int); w,n=weld(P); P1=nose(P,F,w,n,{0:6,1:1,2:0,3:0}[l]); print(l,b,'nostril: farthest %.3f m'%np.linalg.norm(P1-P,axis=1).max(),(np.linalg.norm(P1-P,axis=1)>1e-5).sum(),'corners')
            if l<1: P1+=lids(z,l)-P
            finish(z,p,P1); p='dragon_horn'; P=z[p+'.P'].astype(float); pc=pieces(z,R); k=np.concatenate([k for r,k in pc if R[r,4]==5]); finish(z,p,tongue(P,k)); uv=z[p+'.uv'].astype(float)
            for r,k in pc:
                if R[r,4]==4: a=(uv[k,0]*2048-R[r,0])/R[r,2]; c=((1-uv[k,1])*2048-R[r,1])/R[r,3]; uv[k]=np.c_[(EYE_AT[0]+a*EYE_AT[2])/2048,1-(EYE_AT[1]+c*EYE_AT[2])/2048]
            z[p+'.uv']=uv.astype(z[p+'.uv'].dtype); np.savez(f'{out}/lod{l}{b}.npz',**z); print('   changed:',[k for k in z if not np.array_equal(z[k],same[k])])
if __name__=='__main__': main(sys.argv[1],[int(c) for c in (sys.argv[2] if len(sys.argv)>2 else '0123')])
