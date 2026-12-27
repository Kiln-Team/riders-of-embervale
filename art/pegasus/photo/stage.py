# SPDX-License-Identifier: MIT
"""The stage of the War Horse gallery (sky, ground, grass, far ridges, air, lamps), taken over from the horse's own picture script so both animals stand in the same light."""
import math

import bpy
import numpy as np
from mathutils import Vector


def fog(nt,sh,F):
    """mix a shader into the air's colour with the distance from the camera"""
    if not F: return sh
    cd=nt.nodes.new('ShaderNodeCameraData'); mp=nt.nodes.new('ShaderNodeMath'); mp.operation='DIVIDE'; mp.inputs[1].default_value=-F['d']; nt.links.new(cd.outputs['View Distance'],mp.inputs[0]); ex=nt.nodes.new('ShaderNodeMath'); ex.operation='EXPONENT'; nt.links.new(mp.outputs[0],ex.inputs[0]); iv=nt.nodes.new('ShaderNodeMath'); iv.operation='SUBTRACT'; iv.inputs[0].default_value=1; nt.links.new(ex.outputs[0],iv.inputs[1]); mx=nt.nodes.new('ShaderNodeMixShader'); nt.links.new(iv.outputs[0],mx.inputs[0]); nt.links.new(sh,mx.inputs[1]); e=nt.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value=(*F['c'],1); nt.links.new(e.outputs[0],mx.inputs[2]); return mx.outputs[0]


def world(w0,sc):
    w=bpy.data.worlds.new('W'); sc.world=w; w.use_nodes=True; nt=w.node_tree; nt.nodes.clear(); N,K=nt.nodes.new,nt.links.new; o=N('ShaderNodeOutputWorld'); tc=N('ShaderNodeTexCoord'); sp=N('ShaderNodeSeparateXYZ'); K(tc.outputs['Generated'],sp.inputs[0]); lp=N('ShaderNodeLightPath'); mx=N('ShaderNodeMixShader'); K(lp.outputs['Is Camera Ray'],mx.inputs[0]); K(mx.outputs[0],o.inputs[0])
    for i,key in ((1,'env'),(2,'sky')):
        e=w0[key]; mr=N('ShaderNodeMapRange'); mr.inputs[1].default_value=-1; K(sp.outputs[2],mr.inputs[0]); rp=N('ShaderNodeValToRGB'); K(mr.outputs[0],rp.inputs[0]); el=rp.color_ramp.elements; st=e['ramp']; el[0].position=st[0][0]; el[0].color=(*st[0][1],1); el[1].position=st[-1][0]; el[1].color=(*st[-1][1],1)
        for p,c in st[1:-1]: el.new(p).color=(*c,1)
        col=rp.outputs[0]
        if e.get('glow'):                                                                                       # a warm place low in the sky
            g=e['glow']; dp=N('ShaderNodeVectorMath'); dp.operation='DOT_PRODUCT'; K(tc.outputs['Generated'],dp.inputs[0]); dp.inputs[1].default_value=Vector(g['dir']).normalized(); pw=N('ShaderNodeMath'); pw.operation='POWER'; cl=N('ShaderNodeMath'); cl.operation='MAXIMUM'; cl.inputs[1].default_value=0; K(dp.outputs['Value'],cl.inputs[0]); K(cl.outputs[0],pw.inputs[0]); pw.inputs[1].default_value=g['p']; ad=N('ShaderNodeMix'); ad.data_type='RGBA'; ad.blend_type='ADD'; ins=[q for q in ad.inputs if q.type=='RGBA']; K(pw.outputs[0],ad.inputs[0]); K(col,ins[0]); ins[1].default_value=(*g['c'],1); col=[q for q in ad.outputs if q.type=='RGBA'][0]
        if e.get('cloud'):
            c=e['cloud']; mp=N('ShaderNodeMapping'); mp.inputs['Scale'].default_value=c.get('scale',(1.2,1.2,7)); mp.inputs['Location'].default_value=c.get('at',(0,0,0)); K(tc.outputs['Generated'],mp.inputs[0]); nz=N('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value=c.get('s',2.2); nz.inputs['Detail'].default_value=9; nz.inputs['Roughness'].default_value=.58; K(mp.outputs[0],nz.inputs['Vector']); cr=N('ShaderNodeValToRGB'); cr.color_ramp.elements[0].position=c.get('lo',.48); cr.color_ramp.elements[1].position=c.get('hi',.72); K(nz.outputs[0],cr.inputs[0]); sc_=N('ShaderNodeMath'); sc_.operation='MULTIPLY'; sc_.inputs[1].default_value=c['k']; K(cr.outputs[0],sc_.inputs[0]); m2=N('ShaderNodeMix'); m2.data_type='RGBA'; m2.blend_type=c.get('mode','MIX'); ins=[q for q in m2.inputs if q.type=='RGBA']; K(sc_.outputs[0],m2.inputs[0]); K(col,ins[0]); ins[1].default_value=(*c['c'],1); col=[q for q in m2.outputs if q.type=='RGBA'][0]
        bg=N('ShaderNodeBackground'); K(col,bg.inputs[0]); bg.inputs[1].default_value=e.get('k',1); K(bg.outputs[0],mx.inputs[i])


def ground(g,sc,F):
    n=260; s=g.get('size',160); u=np.linspace(-1,1,n); u=np.sign(u)*np.abs(u)**2.2*s; X,Y=np.meshgrid(u,u); rnd=np.random.default_rng(4); Z=np.zeros_like(X)
    for k in range(7): f=.12*1.9**k; a=rnd.uniform(0,6.28,4); Z+=g.get('bump',.05)/(1.55**k)*(np.sin(X*f*math.cos(a[0])+Y*f*math.sin(a[0])+a[1])*np.sin(X*f*math.sin(a[2])-Y*f*math.cos(a[2])+a[3]))
    near=np.exp(-((X/3.2)**2+(Y/4.5)**2)); Z*=1-near*.93; r=np.hypot(X,Y); Z+=np.clip((r-25)/60,0,1)**1.5*g.get('rise',0)*(.6+.4*np.sin(X*.021+1)*np.cos(Y*.017)); V=np.stack([X,Y,Z],-1).reshape(-1,3); i=np.arange(n*n).reshape(n,n); Q=np.stack([i[:-1,:-1],i[:-1,1:],i[1:,1:],i[1:,:-1]],-1).reshape(-1,4); me=bpy.data.meshes.new('Ground'); me.from_pydata(V.tolist(),[],Q.tolist()); [setattr(p,'use_smooth',True) for p in me.polygons]; o=bpy.data.objects.new('Ground',me); sc.collection.objects.link(o)
    m=bpy.data.materials.new('Ground'); me.materials.append(m); m.use_nodes=True; nt=m.node_tree; N,K=nt.nodes.new,nt.links.new; b=next(x for x in nt.nodes if x.type=='BSDF_PRINCIPLED'); ou=next(x for x in nt.nodes if x.type=='OUTPUT_MATERIAL'); tc=N('ShaderNodeTexCoord'); a=N('ShaderNodeTexNoise'); a.inputs['Scale'].default_value=.9; a.inputs['Detail'].default_value=12; a.inputs['Roughness'].default_value=.62; K(tc.outputs['Object'],a.inputs['Vector']); r=N('ShaderNodeValToRGB'); r.color_ramp.elements[0].position=.33; r.color_ramp.elements[1].position=.70; r.color_ramp.elements[0].color=(*g['c0'],1); r.color_ramp.elements[1].color=(*g['c1'],1); K(a.outputs[0],r.inputs[0]); src=r.outputs[0]
    if g.get('side'):
        sx=N('ShaderNodeSeparateXYZ'); K(tc.outputs['Object'],sx.inputs[0]); ab=N('ShaderNodeMath'); ab.operation='ABSOLUTE'; K(sx.outputs[0],ab.inputs[0]); mr=N('ShaderNodeMapRange'); mr.inputs[1].default_value=1.2; mr.inputs[2].default_value=2.4; K(ab.outputs[0],mr.inputs[0]); mm=N('ShaderNodeMix'); mm.data_type='RGBA'; ii=[q for q in mm.inputs if q.type=='RGBA']; K(mr.outputs[0],mm.inputs[0]); K(src,ii[0]); ii[1].default_value=(*g['side'],1); src=[q for q in mm.outputs if q.type=='RGBA'][0]
    K(src,b.inputs['Base Color']); b.inputs['Roughness'].default_value=g.get('rough',.9)
    b.inputs['Specular IOR Level'].default_value=g.get('spec',.12)
    f=N('ShaderNodeTexNoise'); f.inputs['Scale'].default_value=16; f.inputs['Detail'].default_value=9; f.inputs['Roughness'].default_value=.66; K(tc.outputs['Object'],f.inputs['Vector']); v=N('ShaderNodeTexVoronoi'); v.inputs['Scale'].default_value=11; K(tc.outputs['Object'],v.inputs['Vector']); ad=N('ShaderNodeMath'); ad.operation='MULTIPLY_ADD'; ad.inputs[1].default_value=-.5; K(v.outputs['Distance'],ad.inputs[0]); K(f.outputs[0],ad.inputs[2]); q=N('ShaderNodeBump'); q.inputs['Strength'].default_value=g.get('grain',.6); q.inputs['Distance'].default_value=.05; K(ad.outputs[0],q.inputs['Height']); K(q.outputs[0],b.inputs['Normal']); K(fog(nt,b.outputs[0],F),ou.inputs[0])
    return V.reshape(n,n,3),u


def grass(g,sc,F,H,u):
    rnd=np.random.default_rng(11); col=[]; m=bpy.data.materials.new('Grass'); m.use_nodes=True; nt=m.node_tree; N,K=nt.nodes.new,nt.links.new; b=next(x for x in nt.nodes if x.type=='BSDF_PRINCIPLED'); ou=next(x for x in nt.nodes if x.type=='OUTPUT_MATERIAL'); at=N('ShaderNodeAttribute'); at.attribute_name='tint'; r=N('ShaderNodeValToRGB'); r.color_ramp.elements[0].color=(*g['c0'],1); r.color_ramp.elements[1].color=(*g['c1'],1); K(at.outputs['Fac'],r.inputs[0]); K(r.outputs[0],b.inputs['Base Color']); b.inputs['Roughness'].default_value=.7; b.inputs['Specular IOR Level'].default_value=.2; tr=N('ShaderNodeBsdfTranslucent'); K(r.outputs[0],tr.inputs[0]); mx=N('ShaderNodeMixShader'); mx.inputs[0].default_value=.45; K(b.outputs[0],mx.inputs[1]); K(tr.outputs[0],mx.inputs[2]); K(fog(nt,mx.outputs[0],F),ou.inputs[0])
    for k in range(7):
        n=g.get('n',520); p=rnd.uniform(-.55,.55,(n,2)); hgt=g.get('h',.26)*rnd.uniform(.45,1.25,n); a=rnd.uniform(0,6.28,n); ln=rnd.uniform(.1,.75,n); w=rnd.uniform(.0025,.0055,n); dx,dy=np.cos(a),np.sin(a); V=[];Q=[];Tn=[]
        for i in range(n):
            o=len(V); s=np.array([-dy[i],dx[i],0])*w[i]; d=np.array([dx[i],dy[i],0]); c=np.array([*p[i],0])
            for t,ww in ((0,1),(.45,.85),(.8,.5)): q=c+d*hgt[i]*ln[i]*t*t+np.array([0,0,hgt[i]*t*(1-.22*ln[i]*t)]); V+=[q-s*ww,q+s*ww]
            V.append(c+d*hgt[i]*ln[i]+np.array([0,0,hgt[i]*(1-.25*ln[i])])); Q+=[(o,o+1,o+3,o+2),(o+2,o+3,o+5,o+4),(o+4,o+5,o+6)]; Tn+=[rnd.uniform()]*7
        me=bpy.data.meshes.new(f'Tuft{k}'); me.from_pydata(np.array(V).tolist(),[],Q); at=me.attributes.new('tint','FLOAT','POINT'); at.data.foreach_set('value',np.array(Tn,'f4')); me.materials.append(m); col.append(me)
    def hz(x,y): i=np.clip(np.searchsorted(u,x)-1,0,len(u)-2); j=np.clip(np.searchsorted(u,y)-1,0,len(u)-2); fx=(x-u[i])/(u[i+1]-u[i]); fy=(y-u[j])/(u[j+1]-u[j]); z=H[...,2]; return (z[j,i]*(1-fx)+z[j,i+1]*fx)*(1-fy)+(z[j+1,i]*(1-fx)+z[j+1,i+1]*fx)*fy
    x0,x1,y0,y1=g['area']; st=g.get('step',.8); c=0
    for x in np.arange(x0,x1,st):
        for y in np.arange(y0,y1,st):
            px,py=x+rnd.uniform(-.3,.3),y+rnd.uniform(-.3,.3); tr=abs(px-.25*math.sin(py*.35)-g.get('trackx',0)); 
            if tr<g.get('track',0)*(1+.35*rnd.uniform(-1,1)): continue
            o=bpy.data.objects.new('t',col[rnd.integers(7)]); s=g.get('big',1)*rnd.uniform(.6,1.15)*(1 if tr>g.get('track',0)*1.6 else .6); o.scale=(g.get('big',1),g.get('big',1),s); o.location=(px,py,hz(px,py)-.01); o.rotation_euler[2]=rnd.uniform(0,6.28); sc.collection.objects.link(o); c+=1
    print('tufts',c)


def ridges(R,sc):
    rnd=np.random.default_rng(R.get('seed',5)); cx,cy=R['at']
    for d,h,c,spike in R['rows']:
        n=2400; a=np.linspace(-math.pi,math.pi,n); z=np.zeros(n)
        for k in range(1,8): z+=np.sin(a*(1.7*k+.3)+rnd.uniform(0,6.28))/k**1.1
        z=h*(.62+.22*z); tr=np.zeros(n); q=0
        for k in range(1,60): z+=h*.045/k*np.sin(a*(9*k+rnd.uniform(0,8))+rnd.uniform(0,6.28))
        while spike and q<n-3: wd=rnd.integers(3,7); hh=spike*rnd.uniform(.35,1); tr[q:q+wd]=np.maximum(tr[q:q+wd],hh*(1-np.abs(np.linspace(-1,1,wd)))[:len(tr[q:q+wd])]); q+=rnd.integers(2,5)
        z=np.maximum(z+tr,.2); a=a+R.get('turn',0); V=[(cx+d*math.sin(x),cy-d*math.cos(x),-3) for x in a]+[(cx+d*math.sin(x),cy-d*math.cos(x),q) for x,q in zip(a,z)]; me=bpy.data.meshes.new('Ridge'); me.from_pydata(V,[],[(i,i+1,n+i+1,n+i) for i in range(n-1)]); m=bpy.data.materials.new('Ridge'); m.use_nodes=True; nt=m.node_tree; nt.nodes.clear(); e=nt.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value=(*c,1); o=nt.nodes.new('ShaderNodeOutputMaterial'); nt.links.new(e.outputs[0],o.inputs[0]); me.materials.append(m); ob=bpy.data.objects.new('Ridge',me); ob.visible_shadow=False; ob.visible_diffuse=False; ob.visible_glossy=False; sc.collection.objects.link(ob)


def light(l,sc):
    d=bpy.data.lights.new('L',l['type']); d.energy=l['k']; d.color=l.get('c',(1,1,1)); o=bpy.data.objects.new('L',d); sc.collection.objects.link(o)
    if l['type']=='SUN': d.angle=l.get('size',.02); o.rotation_euler=Vector(l['dir']).to_track_quat('-Z','Y').to_euler(); return
    o.location=l['loc']
    if l['type']=='AREA': d.shape='RECTANGLE'; s=l['size']; d.size,d.size_y=s if isinstance(s,list) else (s,s); o.rotation_euler=(Vector(l['to'])-Vector(l['loc'])).to_track_quat('-Z','Y').to_euler()
    else: d.shadow_soft_size=l.get('size',.3)
    o.visible_camera=False
    if l.get('nogloss'): o.visible_glossy=False
