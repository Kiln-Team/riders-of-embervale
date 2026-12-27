"""Read a skinned glb into numpy: primitives, joints, clips."""
import json,struct,numpy as np
CT={5121:'u1',5122:'<i2',5123:'<u2',5125:'<u4',5126:'<f4'}; NC={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}
def read(p):
    b=open(p,'rb').read(); n=struct.unpack('<I',b[12:16])[0]; J=json.loads(b[20:20+n]); B=b[28+n:]
    def acc(i):
        a=J['accessors'][i]; v=J['bufferViews'][a['bufferView']]; c=NC[a['type']]; d=np.dtype(CT[a['componentType']]); o=v.get('byteOffset',0)+a.get('byteOffset',0); st=v.get('byteStride',d.itemsize*c)
        if st==d.itemsize*c: r=np.frombuffer(B,d,a['count']*c,o).reshape(a['count'],c)
        else: r=np.stack([np.frombuffer(B,d,c,o+k*st) for k in range(a['count'])])
        return r/np.iinfo(d).max if a.get('normalized') else r
    return J,acc
def mesh(p):
    J,acc=read(p); s=J['skins'][0]; names=[J['nodes'][i]['name'] for i in s['joints']]; ibm=acc(s['inverseBindMatrices']).reshape(-1,4,4).transpose(0,2,1); out=[]
    for q in next(m for m in J['meshes'])['primitives']:
        a=q['attributes']; out.append(dict(mat=J['materials'][q['material']]['name'],P=acc(a['POSITION']),N=acc(a['NORMAL']),UV=acc(a['TEXCOORD_0']),J=acc(a['JOINTS_0']).astype(int),W=acc(a['WEIGHTS_0']).astype(float),I=acc(q['indices']).reshape(-1,3).astype(int)))
    return out,names,ibm
def q2m(q):
    x,y,z,w=np.moveaxis(q,-1,0); n=x*x+y*y+z*z+w*w; s=2/n; R=np.empty(q.shape[:-1]+(3,3))
    R[...,0,0]=1-s*(y*y+z*z);R[...,0,1]=s*(x*y-z*w);R[...,0,2]=s*(x*z+y*w);R[...,1,0]=s*(x*y+z*w);R[...,1,1]=1-s*(x*x+z*z);R[...,1,2]=s*(y*z-x*w);R[...,2,0]=s*(x*z-y*w);R[...,2,1]=s*(y*z+x*w);R[...,2,2]=1-s*(x*x+y*y); return R
class Clips:
    """clip(name, t in 0..1 or seconds) -> {joint: world matrix}, glTF space"""
    def __init__(self,p):
        self.J,self.acc=read(p); self.par=[-1]*len(self.J['nodes'])
        for i,n in enumerate(self.J['nodes']):
            for c in n.get('children',[]): self.par[c]=i
        self.an={a['name']:a for a in self.J['animations']}; self.cache={}
    def length(self,n): return max(float(self.acc(s['input']).max()) for s in self.an[n]['samplers'])
    def track(self,name,node):
        """(places, turns) of a node by number, a row for every frame. The file has one key of a joint that stands still, and none where it stands as in the skeleton (art/anim/smaller.py)."""
        a=self.an[name]; N=self.J['nodes'][node]; g={'translation':np.array([N.get('translation',(0,0,0))],float),'rotation':np.array([N.get('rotation',(0,0,0,1))],float)}; n=max(self.J['accessors'][s['input']]['count'] for s in a['samplers'])
        for c in a['channels']:
            if c['target']['node']==node: g[c['target']['path']]=self.acc(a['samplers'][c['sampler']]['output']).astype(float)
        return tuple(np.repeat(x,n,0) if len(x)==1 else x for x in (g['translation'],g['rotation']))
    def world(self,name,t):
        a=self.an[name]; N=self.J['nodes']; T=[np.array(n.get('translation',[0,0,0]),float) for n in N]; R=[np.array(n.get('rotation',[0,0,0,1]),float) for n in N]; S=[np.array(n.get('scale',[1,1,1]),float) for n in N]
        if name not in self.cache: self.cache[name]=[(c['target'],self.acc(a['samplers'][c['sampler']]['input']).ravel(),self.acc(a['samplers'][c['sampler']]['output'])) for c in a['channels']]
        for tg,x,y in self.cache[name]:
            i=min(np.searchsorted(x,t),len(x)-1); j=max(i-1,0); k=0 if x[i]==x[j] else np.clip((t-x[j])/(x[i]-x[j]),0,1); u,v=y[j].astype(float),y[i].astype(float)
            if tg['path']=='rotation':
                if u@v<0: v=-v
                z=u*(1-k)+v*k; R[tg['node']]=z/np.linalg.norm(z)
            elif tg['path']=='translation': T[tg['node']]=u*(1-k)+v*k
            else: S[tg['node']]=u*(1-k)+v*k
        W={}
        def w(i):
            if i in W: return W[i]
            M=np.eye(4); M[:3,:3]=q2m(R[i])*S[i]; M[:3,3]=T[i]; W[i]=M if self.par[i]<0 else w(self.par[i])@M; return W[i]
        return {n['name']:w(i) for i,n in enumerate(N)}
def skin(prims,names,ibm,world=None):
    out=[]
    M=np.eye(4)[None].repeat(len(names),0) if world is None else np.stack([world[n] for n in names])@ibm
    for q in prims:
        T=np.einsum('vk,vkij->vij',q['W'],M[q['J']]); P=np.einsum('vij,vj->vi',T[:,:3,:3],q['P'])+T[:,:3,3]; N=np.einsum('vij,vj->vi',T[:,:3,:3],q['N']); N/=np.maximum(np.linalg.norm(N,axis=1,keepdims=True),1e-9); out.append((P,N))
    return out
