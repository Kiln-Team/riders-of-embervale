import sys, time, numpy as np
from skin import *
t=time.time(); P,F,U,V,a=build(quick=True); N=normals(P,F); print(len(P),len(F),time.time()-t)
d=form(P,N,U,a,1); l,h=lips(U,a); P=P+N*(d+l)[:,None]; P[:,1]-=h
o,r,f,la=opening(P); print('eye skin',(o<1).sum())
np.savez(sys.argv[1], **{'clay.P':P.astype('f4'),'clay.F':F.astype('i4')})
