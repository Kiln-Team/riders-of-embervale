from net import *; from teeth import *; from PIL import Image; import shape
T='models/textures/dragon/'; R=np.load('horn.rows.npy'); h=Head(); V,n=skin(h); keep=V[:,:,2].min(1)>7.; V,n=V[keep],n[keep]; z=h.z; P,uv=z['dragon_horn.P'].astype(float),z['dragon_horn.uv'].astype(float); I,S=[],[]
for r,k in pieces(z,R):
    if r<0 or R[r,4]!=2 or P[k,0].mean()<0: continue
    v=1-((1-uv[k,1])*2048-R[r,1])/R[r,3]; u=(uv[k,0]*2048-R[r,0])/R[r,2]; s,_,_=near(P[k],V,n); vs=[a for a in np.unique(np.round(v,3))]; rows=[]
    for a in vs: m=np.abs(v-a)<.0008; o=np.argsort(u[m]); rows.append(np.interp(np.linspace(0,1,17),u[m][o],s[m][o]))
    rows=np.array(rows); g=np.linspace(0,1,33); S.append(np.stack([np.interp(g,vs,rows[:,j]) for j in range(17)],1)); I.append(r)
np.save('in/tooth.i.npy',np.array(I,'<i4')); np.save('in/tooth.s.npy',np.array(S,'<f4')); np.save('in/eye.at.npy',np.array(shape.EYE_AT,'<i4')); print(len(I),'teeth',len(set(I)))
for q in ('albedo','normal','orm'): np.save(f'in/horn_{q}.npy',np.asarray(Image.open(T+f'horn_{q}.png').convert('RGB')))
