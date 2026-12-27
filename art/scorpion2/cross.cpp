// SPDX-License-Identifier: MIT
// cross.cpp: where do parts of the animal pass through one another? Every edge against every triangle of another group, picture by picture.
//   cross <folder> <groups> ; the folder: P0 (N 3) f4 at rest, F (M 3) i4, J (N 4) i4, W (N 4) f4, B (pictures joints 3 4) f4, G (N) i4 group of every corner, A (groups groups) i4: 1 = these two may touch
// prints: picture groupA groupB edges x y z (the middle of the crossings), and how far the farthest edge end lies behind the surface
#define main see_main
#include "see.cpp"
#undef main
#include <map>
#include <set>
int main(int,char**a){std::string D=std::string(a[1])+"/";int G=atoi(a[2]),joints=atoi(a[3]);auto P0=raw<V>(D+"P0");auto F=raw<I>(D+"F");auto J=raw<int>(D+"J"),g=raw<int>(D+"G"),ok=raw<int>(D+"A");auto W=raw<float>(D+"W"),B=raw<float>(D+"B");int N=P0.size(),T=B.size()/(joints*12);
 std::vector<std::pair<int,int>> E;{std::vector<uint64_t> e;for(auto&f:F)for(auto q:{std::pair<int,int>(f.a,f.b),{f.b,f.c},{f.c,f.a}})e.push_back((uint64_t)std::min(q.first,q.second)<<32|(uint32_t)std::max(q.first,q.second));std::sort(e.begin(),e.end());e.erase(std::unique(e.begin(),e.end()),e.end());for(auto q:e)E.push_back({(int)(q>>32),(int)(uint32_t)q});}
 std::vector<V> P(N);for(int t=0;t<T;t++){const float*b=&B[(size_t)t*joints*12];for(int i=0;i<N;i++){V s;for(int k=0;k<4;k++){float w=W[i*4+k];if(w<=0)continue;const float*m=b+J[i*4+k]*12;V p=P0[i];s=s+V(m[0]*p.x+m[1]*p.y+m[2]*p.z+m[3],m[4]*p.x+m[5]*p.y+m[6]*p.z+m[7],m[8]*p.x+m[9]*p.y+m[10]*p.z+m[11])*w;}P[i]=s;}
  n.clear();build(P,F);struct R{int c=0;V s;float deep=0;};std::map<int,R> out;
  for(auto&e:E){V o=P[e.first],d=P[e.second]-o;int ga=g[e.first];auto in=[](float x){return 1/(std::fabs(x)<1e-12f?1e-12f:x);};V v(in(d.x),in(d.y),in(d.z));int st[96],sp=0;st[sp++]=0;while(sp){const Node&q=n[st[--sp]];if(box(q,o,v,1.f)>1e29f)continue;if(!q.count){st[sp++]=q.left;st[sp++]=q.left+1;continue;}
    for(int i=q.left;i<q.left+q.count;i++){int gb=g[F[id[i]].a];if(gb==ga||ok[ga*G+gb])continue;V p=cross(d,E2[i]);float det=dot(E1[i],p);if(std::fabs(det)<1e-16f)continue;float r=1/det;V s=o-A[i];float u=dot(s,p)*r;if(u<0||u>1)continue;V w=cross(s,E1[i]);float y=dot(d,w)*r;if(y<0||u+y>1)continue;float h=dot(E2[i],w)*r;if(h<0||h>1)continue;R&k=out[std::min(ga,gb)*G+std::max(ga,gb)];k.c++;k.s=k.s+o+d*h;V fn=norm(cross(E1[i],E2[i]));k.deep=std::max(k.deep,std::max(-dot(o-A[i],fn),-dot(o+d-A[i],fn)));}}}
  for(auto&k:out)printf("%d %d %d %d %.3f %.3f %.3f %.3f\n",t,k.first/G,k.first%G,k.second.c,k.second.s.x/k.second.c,k.second.s.y/k.second.c,k.second.s.z/k.second.c,k.second.deep);fflush(stdout);}}
