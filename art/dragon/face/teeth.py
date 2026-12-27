from net import *; import sys
def near(Q,V,N):
    """signed distance of points Q to the skin's triangles V (n,3,3): minus = inside; by the nearest triangle"""
    a,b,c=V[:,0],V[:,1],V[:,2]; C=V.mean(1); r=np.linalg.norm(V-C[:,None],axis=2).max(1); o=np.zeros(len(Q)); I=np.zeros(len(Q),int); X=np.zeros((len(Q),3))
    for i,p in enumerate(Q):
        d=np.linalg.norm(C-p,axis=1); k=np.flatnonzero(d-r<=(d+r).min()+1e-9); A,B_,C_=a[k],b[k],c[k]; ab,ac,ap=B_-A,C_-A,p-A; d1,d2=(ab*ap).sum(1),(ac*ap).sum(1); bp,cp=p-B_,p-C_; d3,d4,d5,d6=(ab*bp).sum(1),(ac*bp).sum(1),(ab*cp).sum(1),(ac*cp).sum(1); va,vb,vc=d3*d6-d5*d4,d5*d2-d1*d6,d1*d4-d3*d2; e=1e-20
        s=va+vb+vc+e; v,w=vb/s,vc/s; q=A+v[:,None]*ab+w[:,None]*ac
        m=(va<=0)&(d4-d3>=0)&(d5-d6>=0); t=((d4-d3)/(d4-d3+d5-d6+e))[:,None]; q=np.where(m[:,None],B_+t*(C_-B_),q); m=(vb<=0)&(d2>=0)&(d6<=0); q=np.where(m[:,None],A+(d2/(d2-d6+e))[:,None]*ac,q); m=(vc<=0)&(d1>=0)&(d3<=0); q=np.where(m[:,None],A+(d1/(d1-d3+e))[:,None]*ab,q)
        q=np.where(((d6>=0)&(d5<=d6))[:,None],C_,q); q=np.where(((d3>=0)&(d4<=d3))[:,None],B_,q); q=np.where(((d1<=0)&(d2<=0))[:,None],A,q); D=np.linalg.norm(q-p,axis=1); j=np.flatnonzero(D<=D.min()+1e-7); n=N[k[j]].sum(0); jj=j[0]; o[i]=D.min()*(1 if (p-q[jj])@n>=0 else -1); I[i]=k[jj]; X[i]=q[jj]
    return o,I,X
def skin(h):
    V=h.P[h.F]; n=np.cross(V[:,1]-V[:,0],V[:,2]-V[:,0]); n/=np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-12); return V,n
def pieces(z,R):
    P,F,uv=z['dragon_horn.P'].astype(float),z['dragon_horn.F'].astype(int),z['dragon_horn.uv'].astype(float); lab=islands(len(P),F); o=[]
    for a in np.unique(lab):
        k=np.flatnonzero(lab==a); q=uv[k].mean(0)*2048; q[1]=2048-q[1]; r=np.flatnonzero((R[:,0]-3<=q[0])&(q[0]<=R[:,0]+R[:,2]+3)&(R[:,1]-3<=q[1])&(q[1]<=R[:,1]+R[:,3]+3)); o.append((int(r[0]) if len(r) else -1,k))
    return o
if __name__=='__main__':
    import json,time; R=np.load('horn.rows.npy'); h=Head(); V,n=skin(h); z=h.z; P,uv=z['dragon_horn.P'].astype(float),z['dragon_horn.uv'].astype(float); keep=V[:,:,2].min(1)>7.; V,n=V[keep],n[keep]; T=[]
    for r,k in pieces(z,R):
        if r<0 or R[r,4]!=2 or P[k,0].mean()<0: continue
        v=1-((1-uv[k,1])*2048-R[r,1])/R[r,3]; o=np.argsort(v,kind='stable'); T.append((r,k[o],v[o]))
    t0=time.time(); print(len(T),'teeth on her left')
    for r,k,v in T:
        s,_,X=near(P[k],V,n); vs=np.unique(np.round(v,3)); rings=[np.abs(v-a)<.0006 for a in vs]; c=[P[k[m]].mean(0) for m in rings]; rad=[np.linalg.norm(P[k[m]]-c[i],axis=1).max() for i,m in enumerate(rings)]
        print('piece',r,'z %.2f x %.2f y %.2f'%(c[0][2],c[0][0],c[0][1]),'up' if (c[-1]-c[0])[1]>0 else 'down','length %.2f'%np.linalg.norm(c[-1]-c[0]),'rad %.3f'%rad[0],'| v: dist min..max of the first rings',[(float(vs[i]),round(float(s[m].min()),3),round(float(s[m].max()),3)) for i,m in enumerate(rings[:6])])
    print(round(time.time()-t0,1),'s')
