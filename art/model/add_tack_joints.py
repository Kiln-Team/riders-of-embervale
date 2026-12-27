"""Add the six tack joints to a WarHorse glb without touching anything else (binary glTF surgery)."""
import json,struct,sys
import numpy as np
src,dst=sys.argv[1:3]
b=open(src,'rb').read(); l=struct.unpack('<I',b[12:16])[0]; j=json.loads(b[20:20+l]); B=bytearray(b[20+l+8:])
CT={5121:'u1',5123:'<u2',5125:'<u4',5126:'<f4'}; NC={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}
def acc(i):
    a=j['accessors'][i]; bv=j['bufferViews'][a['bufferView']]; o=bv.get('byteOffset',0)+a.get('byteOffset',0)
    return np.frombuffer(bytes(B),CT[a['componentType']],a['count']*NC[a['type']],o).reshape(a['count'],-1).copy()
def put(i,arr):
    a=j['accessors'][i]; bv=j['bufferViews'][a['bufferView']]; o=bv.get('byteOffset',0)+a.get('byteOffset',0)
    d=arr.astype(CT[a['componentType']]).tobytes(); B[o:o+len(d)]=d
def new(arr,ct,ty):
    while len(B)%4: B.append(0)
    d=arr.astype(CT[ct]).tobytes(); j['bufferViews'].append({'buffer':0,'byteOffset':len(B),'byteLength':len(d)}); B.extend(d)
    j['accessors'].append({'bufferView':len(j['bufferViews'])-1,'componentType':ct,'count':len(arr),'type':ty}); return len(j['accessors'])-1
# glTF space: +X the horse's left, +Y up, +Z forward. Every joint: local Y down, local Z forward, local X to the horse's right.
J=json.load(open(__import__('os').path.join(__import__('os').path.dirname(__import__('os').path.abspath(__file__)),'tack_joints.json')))
sk=j['skins'][0]; names=[j['nodes'][n]['name'] for n in sk['joints']]
root=sk['joints'][names.index('root')]
def qmul(a,b):
    ax,ay,az,aw=a; bx,by,bz,bw=b
    return np.array([aw*bx+ax*bw+ay*bz-az*by,aw*by-ax*bz+ay*bw+az*bx,aw*bz+ax*by-ay*bx+az*bw,aw*bw-ax*bx-ay*by-az*bz])
def mat(q):
    x,y,z,w=q; return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
rq=np.array(j['nodes'][root].get('rotation',[0,0,0,1.])); rt=np.array(j['nodes'][root].get('translation',[0,0,0.]))
wq=np.array([0,0,1.,0])  # world rotation of the new joints: 180 deg about Z -> Y down, X right, Z forward
ibm=acc(sk['inverseBindMatrices'])
rows=[ibm]
for n,p in J.items():
    lp=mat(rq).T@(np.array(p)-rt); lq=qmul(np.array([-rq[0],-rq[1],-rq[2],rq[3]]),wq)
    j['nodes'].append({'name':n,'translation':[round(float(x),6) for x in lp],'rotation':[float(x) for x in lq]})
    k=len(j['nodes'])-1; j['nodes'][root]['children'].append(k); sk['joints'].append(k)
    M=np.eye(4); M[:3,:3]=mat(wq); M[:3,3]=p; rows.append(np.linalg.inv(M).T.reshape(1,16))
sk['inverseBindMatrices']=new(np.concatenate(rows),5126,'MAT4')
base=len(names); idx={n:base+i for i,n in enumerate(J)}
ss=lambda t: np.clip(t,0,1)**2*(3-2*np.clip(t,0,1))
cnt={}
for pr in j['meshes'][0]['primitives']:
    m=j['materials'][pr['material']]['name']
    if m not in('WH_Leather','WH_Metal','WH_Cloth','WH_ClothTrim'): continue
    A=pr['attributes']; P=acc(A['POSITION']); W=acc(A['WEIGHTS_0']).astype(float); JN=acc(A['JOINTS_0'])
    x,y,z=P.T; ax=np.abs(x); mv=np.zeros(len(P)); tgt=np.zeros(len(P),int)
    if m in('WH_Leather','WH_Metal'):
        # the old leather strap and iron: a thin column at z 0.24..0.40
        s=(ax>0.36)&(y<1.36)&(y>1.0)&(z>0.18)&(z<0.44)&(ax>0.42) if m=='WH_Metal' else (ax>0.30)&(y<1.36)&(y>1.0)&(z>0.26)&(z<0.38)
        mv[s]=1; tgt[s]=np.where(x[s]>0,idx['stirrup_l'],idx['stirrup_r'])
    else:
        dn=ss((1.75-y)/0.35)*0.6
        f=z>0.35
        mv=dn*np.where(f,ss((z-0.45)/0.3),ss((0.25-z)/0.3)); mv[ax<0.2]=0
        tgt=np.where(f,np.where(x>0,idx['skirt_fl'],idx['skirt_fr']),np.where(x>0,idx['skirt_rl'],idx['skirt_rr']))
    s=mv>0.01; cnt[m]=int(s.sum())
    W/=W.sum(1,keepdims=True)
    for i in np.nonzero(s)[0]:
        w=W[i]*(1-mv[i]); o=np.argmin(w)
        if mv[i]>=0.999: w[:]=0; o=0
        w[o]=mv[i]; JN[i,o]=tgt[i]; w/=w.sum(); W[i]=w
        JN[i][w==0]=0
    put(A['JOINTS_0'],JN); put(A['WEIGHTS_0'],W)
print('weighted',cnt)
# ---- carry the new joints in the old clips: they follow the blended skin motion of the body under them (no swing yet)
DRV={'stirrup':{'spine_004':.35,'spine_005':.65},'skirt_f':{'spine_006':.35,'shoulder_%s':.35,'upper_arm_%s':.30},'skirt_r':{'spine_002':.25,'pelvis_%s':.35,'thigh_%s':.40}}
rootM=np.eye(4); rootM[:3,:3]=mat(rq); rootM[:3,3]=rt; rI=np.linalg.inv(rootM)
nid={n['name']:i for i,n in enumerate(j['nodes']) if 'name' in n}
IB={n:acc(sk['inverseBindMatrices'])[i].reshape(4,4).T for i,n in enumerate(names+list(J))}
def slerpav(Q,w):
    r=Q[0]; o=np.zeros_like(r)
    for q,k in zip(Q,w): o+=np.where((q*r).sum(1,keepdims=True)<0,-q,q)*k
    return o/np.linalg.norm(o,axis=1,keepdims=True)
def matq(m):
    from math import sqrt
    out=[]
    for r in m:
        t=np.trace(r)
        if t>0: s=sqrt(t+1)*2; q=[(r[2,1]-r[1,2])/s,(r[0,2]-r[2,0])/s,(r[1,0]-r[0,1])/s,.25*s]
        else:
            i=int(np.argmax(np.diag(r))); k=(i+1)%3; h=(i+2)%3; s=sqrt(max(1+r[i,i]-r[k,k]-r[h,h],1e-12))*2; q=[0]*4
            q[i]=.25*s; q[3]=(r[h,k]-r[k,h])/s; q[k]=(r[k,i]+r[i,k])/s; q[h]=(r[h,i]+r[i,h])/s
        q=np.array(q); 
        if out and np.dot(out[-1],q)<0: q=-q
        out.append(q/np.linalg.norm(q))
    return np.array(out)
for an in j['animations']:
    ch={(c['target']['node'],c['target']['path']):c['sampler'] for c in an['channels']}
    tin=max((s['input'] for s in an['samplers']),key=lambda i:j['accessors'][i]['count']); T=acc(tin)[:,0]
    def track(node,path):
        if (node,path) not in ch: 
            return np.repeat(np.array([j['nodes'][node].get(path,{'translation':[0,0,0],'rotation':[0,0,0,1],'scale':[1,1,1]}[path])],float),len(T),0)
        s=an['samplers'][ch[(node,path)]]; t=acc(s['input'])[:,0]; v=acc(s['output']).astype(float)
        if len(t)==1: return np.repeat(v,len(T),0)
        o=np.stack([np.interp(T,t,v[:,k]) for k in range(v.shape[1])],1)
        return o/np.linalg.norm(o,axis=1,keepdims=True) if path=='rotation' else o
    def skinmats(n):
        q=track(nid[n],'rotation'); p=track(nid[n],'translation'); s=track(nid[n],'scale')
        L=np.zeros((len(T),4,4)); L[:,3,3]=1
        for i in range(len(T)): L[i,:3,:3]=mat(q[i])*s[i]; L[i,:3,3]=p[i]
        return rootM@L@IB[n]
    for n,p in J.items():
        side='L' if n.endswith('l') else 'R'; d=DRV[n[:-1] if n.startswith('skirt') else 'stirrup'] if n.startswith('stirrup') or n[:-1] in DRV else DRV[n[:7]]
        S=[(skinmats(k%side if '%' in k else k),w) for k,w in d.items()]
        P4=np.array([*p,1.]); pos=sum(w*(m@P4)[:,:3] for m,w in S)
        def rot3(m):
            u,_,vt=np.linalg.svd(m[:,:3,:3]); return u@vt
        Q=slerpav([matq(rot3(m)) for m,_ in S],[w for _,w in S])
        lt=(rI[:3,:3]@(pos-rt).T).T; lq=np.array([qmul(qmul(np.array([-rq[0],-rq[1],-rq[2],rq[3]]),q),wq) for q in Q])
        for i in range(1,len(lq)):
            if np.dot(lq[i],lq[i-1])<0: lq[i]=-lq[i]
        for path,v in (('translation',lt),('rotation',lq)):
            an['samplers'].append({'input':tin,'interpolation':'LINEAR','output':new(v,5126,'VEC3' if path=='translation' else 'VEC4')})
            an['channels'].append({'sampler':len(an['samplers'])-1,'target':{'node':nid[n],'path':path}})
while len(B)%4: B.append(0)
j['buffers'][0]['byteLength']=len(B)
js=json.dumps(j,separators=(',',':')).encode(); js+=b' '*(-len(js)%4)
with open(dst,'wb') as f:
    f.write(struct.pack('<III',0x46546C67,2,12+8+len(js)+8+len(B))); f.write(struct.pack('<II',len(js),0x4E4F534A)+js); f.write(struct.pack('<II',len(B),0x004E4942)+B)
