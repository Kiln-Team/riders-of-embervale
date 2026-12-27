/* SPDX-License-Identifier: MIT
   The inner loop of raster.py: nearest triangle per pixel, with cut-out textures. gcc -O3 -march=native -shared -fPIC raster.c -o raster_loop.lib -lm */
#include <math.h>
void raster(int w, int h, int nt, const double *S, const double *d, const double *iw, const int *I, const double *UV, const float *tex, int tw, int th, int two, float cut, int pi, double near, float *Z, int *PR, int *TR, float *BC) {
  for (int t = 0; t < nt; t++) {
    int a = I[3*t], b = I[3*t+1], c = I[3*t+2]; if (!(d[a] > near && d[b] > near && d[c] > near)) continue;
    double ax = S[2*a], ay = S[2*a+1], bx = S[2*b], by = S[2*b+1], cx = S[2*c], cy = S[2*c+1], ar = (bx-ax)*(cy-ay) - (by-ay)*(cx-ax);
    if (fabs(ar) < 1e-9 || (!two && ar >= 0)) continue;
    int x0 = (int)fmax(0, ceil(fmin(ax, fmin(bx, cx)) - .5)), x1 = (int)fmin(w-1, floor(fmax(ax, fmax(bx, cx)) - .5)), y0 = (int)fmax(0, ceil(fmin(ay, fmin(by, cy)) - .5)), y1 = (int)fmin(h-1, floor(fmax(ay, fmax(by, cy)) - .5));
    for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) {
      double px = x + .5, py = y + .5, u = ((bx-px)*(cy-py) - (by-py)*(cx-px)) / ar, v = ((cx-px)*(ay-py) - (cy-py)*(ax-px)) / ar, q = 1 - u - v; if (u < -1e-6 || v < -1e-6 || q < -1e-6) continue;
      u *= iw[a]; v *= iw[b]; q *= iw[c]; double n = u + v + q; u /= n; v /= n; q /= n; float z = (float)(u*d[a] + v*d[b] + q*d[c]); long k = (long)y*w + x; if (z >= Z[k]) continue;
      if (tex) {
        double tu = (u*UV[2*a] + v*UV[2*b] + q*UV[2*c])*tw - .5, tv = (u*UV[2*a+1] + v*UV[2*b+1] + q*UV[2*c+1])*th - .5; int i = (int)floor(tv), j = (int)floor(tu); double fy = tv - i, fx = tu - j; i = ((i % th) + th) % th; j = ((j % tw) + tw) % tw; int i1 = (i+1) % th, j1 = (j+1) % tw;
        double al = (tex[4L*(i*(long)tw+j)+3]*(1-fx) + tex[4L*(i*(long)tw+j1)+3]*fx)*(1-fy) + (tex[4L*(i1*(long)tw+j)+3]*(1-fx) + tex[4L*(i1*(long)tw+j1)+3]*fx)*fy; if (al <= cut) continue;
      }
      Z[k] = z; PR[k] = pi; TR[k] = t; BC[3*k] = (float)u; BC[3*k+1] = (float)v; BC[3*k+2] = (float)q;
    }
  }
}

/* Which edges go through which triangles. E: n edges (6 doubles), T: m triangles (9 doubles); own: group numbers, a pair with equal numbers is skipped (-1: never).
   Writes up to max hits: edge, triangle, share along the edge. A grid of `cell` metres keeps it quick. */
#include <stdlib.h>
#include <string.h>
static int hit(const double *e, const double *t, double *s) {
  double d[3], a[3], b[3], p[3], q[3], r[3]; for (int k = 0; k < 3; k++) { d[k] = e[3+k]-e[k]; a[k] = t[3+k]-t[k]; b[k] = t[6+k]-t[k]; r[k] = e[k]-t[k]; }
  p[0] = d[1]*b[2]-d[2]*b[1]; p[1] = d[2]*b[0]-d[0]*b[2]; p[2] = d[0]*b[1]-d[1]*b[0]; double det = a[0]*p[0]+a[1]*p[1]+a[2]*p[2]; if (fabs(det) < 1e-14) return 0;
  double u = (r[0]*p[0]+r[1]*p[1]+r[2]*p[2])/det; if (u < 0 || u > 1) return 0; q[0] = r[1]*a[2]-r[2]*a[1]; q[1] = r[2]*a[0]-r[0]*a[2]; q[2] = r[0]*a[1]-r[1]*a[0];
  double v = (d[0]*q[0]+d[1]*q[1]+d[2]*q[2])/det; if (v < 0 || u+v > 1) return 0; double w = (b[0]*q[0]+b[1]*q[1]+b[2]*q[2])/det; if (w < 0 || w > 1) return 0; *s = w; return 1;
}
int cross(int n, const double *E, const int *oe, int m, const double *T, const int *ot, double cell, int max, int *he, int *ht, double *hs) {
  double lo[3] = {1e9,1e9,1e9}, hi[3] = {-1e9,-1e9,-1e9}; for (int i = 0; i < 3*m; i++) for (int k = 0; k < 3; k++) { double v = T[3*i+k]; if (v < lo[k]) lo[k] = v; if (v > hi[k]) hi[k] = v; }
  long g[3]; for (int k = 0; k < 3; k++) g[k] = (long)((hi[k]-lo[k])/cell)+1; long N = g[0]*g[1]*g[2]; int *cnt = calloc(N+1, sizeof(int)); int *item = 0; int *seen = malloc(m*sizeof(int)); memset(seen, -1, m*sizeof(int)); int c = 0;
  for (int pass = 0; pass < 2; pass++) {
    for (int i = 0; i < m; i++) { long a[3], b[3]; for (int k = 0; k < 3; k++) { double x = T[9*i+k], y = T[9*i+3+k], z = T[9*i+6+k]; a[k] = (long)((fmin(x,fmin(y,z))-lo[k])/cell); b[k] = (long)((fmax(x,fmax(y,z))-lo[k])/cell); }
      for (long x = a[0]; x <= b[0]; x++) for (long y = a[1]; y <= b[1]; y++) for (long z = a[2]; z <= b[2]; z++) { long q = (x*g[1]+y)*g[2]+z; if (!pass) cnt[q+1]++; else item[cnt[q]++] = i; } }
    if (!pass) { for (long q = 0; q < N; q++) cnt[q+1] += cnt[q]; item = malloc((cnt[N]+1)*sizeof(int)); } else { for (long q = N; q > 0; q--) cnt[q] = cnt[q-1]; cnt[0] = 0; }
  }
  for (int i = 0; i < n && c < max; i++) { const double *e = E+6*i; long a[3], b[3]; int out = 0; for (int k = 0; k < 3; k++) { double x = fmin(e[k],e[3+k]), y = fmax(e[k],e[3+k]); if (y < lo[k] || x > hi[k]) out = 1; a[k] = (long)((fmax(x,lo[k])-lo[k])/cell); b[k] = (long)((fmin(y,hi[k])-lo[k])/cell); } if (out) continue;
    for (long x = a[0]; x <= b[0]; x++) for (long y = a[1]; y <= b[1]; y++) for (long z = a[2]; z <= b[2]; z++) { long q = (x*g[1]+y)*g[2]+z; for (int j = cnt[q]; j < cnt[q+1]; j++) { int t = item[j]; double s; if (seen[t] == i) continue; seen[t] = i; if (oe[i] >= 0 && oe[i] == ot[t]) continue; if (hit(e, T+9*t, &s) && c < max) { he[c] = i; ht[c] = t; hs[c] = s; c++; } } } }
  free(cnt); free(item); free(seen); return c;
}
