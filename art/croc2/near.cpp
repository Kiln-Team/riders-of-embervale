// near: seeds on a surface, and the three nearest seeds of every point. One core.  near seed DIR | near three DIR   (P f4x3, R f4 | S f4x3, M f4x3 stretch of every point -> I i4x3, D f4x3)
#include <cstdio>
#include <vector>
#include <string>
#include <cmath>
#include <unordered_map>
#include <cstdint>
template<class T>std::vector<T> rd(std::string f){FILE*q=fopen(f.c_str(),"rb");fseek(q,0,2);long n=ftell(q);rewind(q);std::vector<T>v(n/sizeof(T));if(fread(v.data(),1,n,q)!=(size_t)n)std::abort();fclose(q);return v;}
template<class T>void wr(std::string f,std::vector<T>&v){FILE*q=fopen(f.c_str(),"wb");fwrite(v.data(),sizeof(T),v.size(),q);fclose(q);}
int main(int c,char**a){std::string D=std::string(a[2])+"/";auto P=rd<float>(D+"P");int n=P.size()/3;
 if(a[1][0]=='s'){auto R=rd<float>(D+"R");float m=1e9;for(float r:R)if(r>0&&r<m)m=r;float g=0;for(float r:R)if(r>g)g=r;g*=1.0001f;std::unordered_map<int64_t,std::vector<int>>H;auto key=[&](int x,int y,int z){return ((int64_t)(x+100000)<<42)|((int64_t)(y+100000)<<21)|(z+100000);};std::vector<int>out;
  for(int i=0;i<n;i++){if(R[i]<=0)continue;float*p=&P[3*i];int x=std::floor(p[0]/g),y=std::floor(p[1]/g),z=std::floor(p[2]/g);bool ok=true;for(int d=0;d<27&&ok;d++){auto it=H.find(key(x+d%3-1,y+d/3%3-1,z+d/9-1));if(it==H.end())continue;for(int j:it->second){float*q=&P[3*j];float e=(p[0]-q[0])*(p[0]-q[0])+(p[1]-q[1])*(p[1]-q[1])+(p[2]-q[2])*(p[2]-q[2]);float r=.5f*(R[i]+R[j]);if(e<r*r){ok=false;break;}}}
   if(ok){H[key(x,y,z)].push_back(i);out.push_back(i);}}wr(D+"I",out);return 0;}
 auto S=rd<float>(D+"S");int m=S.size()/3;float g=atof(a[3]);std::unordered_map<int64_t,std::vector<int>>H;auto key=[&](int x,int y,int z){return ((int64_t)(x+100000)<<42)|((int64_t)(y+100000)<<21)|(z+100000);};
 for(int i=0;i<m;i++)H[key(std::floor(S[3*i]/g),std::floor(S[3*i+1]/g),std::floor(S[3*i+2]/g))].push_back(i);
 std::vector<int>I(3*n,-1);std::vector<float>E(3*n,1e9f);for(int i=0;i<n;i++){float*p=&P[3*i];int x=std::floor(p[0]/g),y=std::floor(p[1]/g),z=std::floor(p[2]/g);float*e=&E[3*i];int*o=&I[3*i];for(int d=0;d<27;d++){auto it=H.find(key(x+d%3-1,y+d/3%3-1,z+d/9-1));if(it==H.end())continue;for(int j:it->second){float*q=&S[3*j];float r=(p[0]-q[0])*(p[0]-q[0])+(p[1]-q[1])*(p[1]-q[1])+(p[2]-q[2])*(p[2]-q[2]);if(r<e[0]){e[2]=e[1];o[2]=o[1];e[1]=e[0];o[1]=o[0];e[0]=r;o[0]=j;}else if(r<e[1]){e[2]=e[1];o[2]=o[1];e[1]=r;o[1]=j;}else if(r<e[2]){e[2]=r;o[2]=j;}}}for(int k=0;k<3;k++)e[k]=std::sqrt(e[k]);}
 wr(D+"I",I);wr(D+"D",E);}
