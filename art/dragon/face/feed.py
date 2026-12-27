"""feed.py: writes in/ for facepaint: net, what its corners know, teeth, and the pictures as they are now (once)"""
from net import *; from teeth import pieces; import os, sys
from PIL import Image; Image.MAX_IMAGE_PIXELS=None
sys.path.insert(0,'art/dragon')
TEX='models/textures/dragon/'
sm=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
h=Head('lv/lod0.npz'); a=np.load('attr.npz'); e=np.load('eye.npz'); import show; c=show.dragon(); G=lambda p: c.G(np.atleast_2d(np.array(p,float)))*c.size
cut=G([(.128,.148,1.660),(.146,.120,1.716),(.140,.086,1.752),(.120,.068,1.758)]); print('nostril',cut.round(3))
# how closed in: rays from each corner of the skin near the nostril
Pm=h.P; near=np.flatnonzero((np.linalg.norm(Pm-cut.mean(0),axis=1)<.20)&(h.part==2)); T=Pm[h.F]; near_t=np.linalg.norm(T.mean(1)-cut.mean(0),axis=1)<.42; T=T[near_t]; e1,e2=T[:,1]-T[:,0],T[:,2]-T[:,0]; rng=np.random.default_rng(1); g=(np.arange(72)+.5)/72; ph=np.arange(72)*2.39996; op=np.ones(len(Pm))
for i in near:
    n=h.N[i]/np.linalg.norm(h.N[i]); t=np.cross(n,(0,1,0) if abs(n[1])<.9 else (1,0,0)); t/=np.linalg.norm(t); b=np.cross(n,t); r=np.sqrt(g); D=t*(r*np.cos(ph))[:,None]+b*(r*np.sin(ph))[:,None]+n*np.sqrt(1-g)[:,None]; o=Pm[i]+n*.004; s=o-T[:,0]; q=np.cross(s,e1); p=np.cross(D[:,None],e2[None]); det=(e1*p).sum(2); iv=1/np.where(np.abs(det)<1e-14,1e-14,det); u=(s*p).sum(2)*iv; v=(D@q.T)*iv; t_=(e2*q).sum(1)[None]*iv; hit=((u>=0)&(v>=0)&(u+v<=1)&(t_>1e-4)&(t_<.30)).any(1); op[i]=1-hit.mean()
from attr import weld
w=weld(Pm); m=np.full(w.max()+1,1.); np.minimum.at(m,w,op); op=m[w]
R=np.array([op,np.ones(len(op))]); mirror={tuple(k):i for i,k in enumerate(np.round(Pm[near]*[-1,1,1],3))}
from collections import defaultdict
rp=np.flatnonzero((h.part==-2)&(np.linalg.norm(Pm*[-1,1,1]-cut.mean(0),axis=1)<.21)); D=((Pm[rp][:,None]*[-1,1,1]-Pm[near][None])**2).sum(2); op[rp]=np.where(D.min(1)<.02**2,op[near][D.argmin(1)],1)
nos=1-sm(.44,.74,op); ax=np.linalg.norm(np.c_[np.abs(Pm[:,0]),Pm[:,1:]]-cut.mean(0),axis=1); nos*=1-sm(.12,.17,ax); print('nostril corners',(nos>.5).sum(),'openness',np.percentile(op[near],(0,10,25,50,90)).round(2))
E,er=e['E'],float(e['er']); d=np.linalg.norm(np.c_[np.abs(Pm[:,0]),Pm[:,1:]]-E,axis=1)/er; lid=(1-sm(1.02,1.13,d))*(np.abs(h.part)==2); print('lid corners',(lid>.3).sum())
R_=np.load('horn.rows.npy'); z=h.z; hp,uv=z['dragon_horn.P'].astype(float),z['dragon_horn.uv'].astype(float); teeth=[]
for r,k in pieces(z,R_):
    if r<0 or R_[r,4]!=2 or hp[k,0].mean()<0: continue
    v=1-((1-uv[k,1])*2048-R_[r,1])/R_[r,3]; vs=[x for x in np.unique(np.round(v,3))]; q=[]
    for x in vs: m=np.abs(v-x)<.0008; ce=hp[k[m]].mean(0); q.append(np.r_[ce,np.linalg.norm(hp[k[m]]-ce,axis=1).mean()])
    q=(q+[q[-1]]*7)[:7]; teeth.append(np.array(q))
teeth=np.array(teeth); print('teeth',teeth.shape)
os.makedirs('in',exist_ok=True); os.makedirs('out',exist_ok=True); sv=lambda n,x,t='<f4': np.save(f'in/{n}.npy',np.ascontiguousarray(np.asarray(x,t)))
sv('P',h.P); sv('F',h.F,'<i4'); sv('uv',h.uv); sv('part',h.part,'<i4'); sv('A',np.c_[a['sd'],nos,lid]); sv('teeth',teeth.reshape(len(teeth),-1)); sv('know',np.r_[a['C'],E,er])
if not os.path.exists('in/glow.npy') or '-p' in sys.argv:
    for n in ('albedo','albedo2','normal','orm'): sv(n,np.asarray(Image.open(TEX+f'head_{n}.png').convert('RGB')),'u1')
    sv('glow',np.asarray(Image.open(TEX+'head_glow.png').convert('L')),'u1'); g=np.asarray(Image.open(TEX+'head_glow.png')); print('glow grey in all three',(g[...,0]==g[...,1]).all())
