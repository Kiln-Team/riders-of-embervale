// SPDX-License-Identifier: MIT
// What fall.py lets the net fall with: ropes that keep their length, against our dragon's moving body. cc -O3 -march=native -shared -fPIC -o fall.so fall.c -lm
#include <math.h>
#include <stdlib.h>
#include <string.h>

// The highest place of her skin over each cell of the ground. h[x*nz+z]
void roof(const float *V, const int *F, int nf, float *h, int nx, int nz, float x0, float z0, float s)
{
    for (int i = 0; i < nx * nz; i++) h[i] = -9;
    for (int f = 0; f < nf; f++) {
        const float *a = V + 3 * F[3 * f], *b = V + 3 * F[3 * f + 1], *c = V + 3 * F[3 * f + 2];
        float ax = (a[0] - x0) / s, az = (a[2] - z0) / s, bx = (b[0] - x0) / s, bz = (b[2] - z0) / s, cx = (c[0] - x0) / s, cz = (c[2] - z0) / s;
        float d = (bx - ax) * (cz - az) - (cx - ax) * (bz - az);
        int lx = (int)ceilf(fminf(ax, fminf(bx, cx)) - .5f), hx = (int)floorf(fmaxf(ax, fmaxf(bx, cx)) + .5f), lz = (int)ceilf(fminf(az, fminf(bz, cz)) - .5f), hz = (int)floorf(fmaxf(az, fmaxf(bz, cz)) + .5f);
        for (int x = lx < 0 ? 0 : lx; x <= hx && x < nx; x++)
            for (int z = lz < 0 ? 0 : lz; z <= hz && z < nz; z++) {
                float y;
                if (fabsf(d) > 1e-6f) {
                    float u = ((bx - x) * (cz - z) - (cx - x) * (bz - z)) / d, v = ((cx - x) * (az - z) - (ax - x) * (cz - z)) / d, w = 1 - u - v;
                    if (u < -.3f || v < -.3f || w < -.3f) continue;
                    u = fmaxf(u, 0); v = fmaxf(v, 0); w = fmaxf(w, 0); y = (u * a[1] + v * b[1] + w * c[1]) / (u + v + w);
                } else y = fmaxf(a[1], fmaxf(b[1], c[1]));
                if (y > h[x * nz + z]) h[x * nz + z] = y;
            }
    }
}

static void line(const float *f, float *d, int n, int *v, float *z)
{
    int k = 0; v[0] = 0; z[0] = -1e20f; z[1] = 1e20f;
    for (int q = 1; q < n; q++) {
        float s;
        for (;;) { int p = v[k]; s = ((f[q] + (float)q * q) - (f[p] + (float)p * p)) / (2.f * (q - p)); if (s > z[k] || !k) break; k--; }
        if (s <= z[k]) { v[0] = q; z[0] = -1e20f; z[1] = 1e20f; k = 0; continue; }
        k++; v[k] = q; z[k] = s; z[k + 1] = 1e20f;
    }
    k = 0;
    for (int q = 0; q < n; q++) { while (z[k + 1] < q) k++; float e = q - v[k]; d[q] = e * e + f[v[k]]; }
}

static void squares(float *g, int nx, int ny, int nz)
{
    int m = nx > ny ? nx : ny; m = m > nz ? m : nz; float *a = malloc(4 * m), *b = malloc(4 * m), *z = malloc(4 * (m + 1)); int *v = malloc(4 * m);
    for (int x = 0; x < nx; x++) for (int y = 0; y < ny; y++) { float *r = g + (x * ny + y) * nz; line(r, b, nz, v, z); memcpy(r, b, 4 * nz); }
    for (int x = 0; x < nx; x++) for (int k = 0; k < nz; k++) { for (int y = 0; y < ny; y++) a[y] = g[(x * ny + y) * nz + k]; line(a, b, ny, v, z); for (int y = 0; y < ny; y++) g[(x * ny + y) * nz + k] = b[y]; }
    for (int y = 0; y < ny; y++) for (int k = 0; k < nz; k++) { for (int x = 0; x < nx; x++) a[x] = g[(x * ny + y) * nz + k]; line(a, b, nx, v, z); for (int x = 0; x < nx; x++) g[(x * ny + y) * nz + k] = b[x]; }
    free(a); free(b); free(z); free(v);
}

// How far each place is from what stands under that roof, less than nothing inside. The grid begins at the ground.
void far(const float *h, float *D, int nx, int ny, int nz, float s)
{
    int n = nx * ny * nz; float *in = malloc(4 * n);
    for (int x = 0; x < nx; x++) for (int y = 0; y < ny; y++) for (int z = 0; z < nz; z++) { int i = (x * ny + y) * nz + z; int solid = h[x * nz + z] >= y * s; D[i] = solid ? 0 : 1e12f; in[i] = solid ? 1e12f : 0; }
    squares(D, nx, ny, nz); squares(in, nx, ny, nz);
    for (int i = 0; i < n; i++) in[i] = (sqrtf(fminf(D[i], 1e8f)) - sqrtf(fminf(in[i], 1e8f)) + (in[i] > 0 ? .5f : -.5f)) * s;
    memcpy(D, in, 4 * n);
    for (int x = 1; x < nx - 1; x++) for (int y = 1; y < ny - 1; y++) for (int z = 1; z < nz - 1; z++) {          // rounds off the steps
        int i = (x * ny + y) * nz + z, X = ny * nz, Y = nz; D[i] = (in[i] * 2 + in[i - 1] + in[i + 1] + in[i - X] + in[i + X] + in[i - Y] + in[i + Y]) / 8;
    }
    free(in);
}

typedef struct { int nx, ny, nz; float x0, y0, z0, s; } Box;

static float at(const float *D, const Box *b, const float *p, float *g)
{
    float x = (p[0] - b->x0) / b->s, y = (p[1] - b->y0) / b->s, z = (p[2] - b->z0) / b->s;
    if (y < 0) y = 0;
    if (x < 0 || z < 0 || x >= b->nx - 1 || y >= b->ny - 1 || z >= b->nz - 1) { g[0] = g[1] = g[2] = 0; return 99; }
    int i = (int)x, j = (int)y, k = (int)z; float u = x - i, v = y - j, w = z - k; const float *c = D + ((i * b->ny + j) * b->nz + k); int X = b->ny * b->nz, Y = b->nz;
    float a0 = c[0], a1 = c[1], b0 = c[Y], b1 = c[Y + 1], c0 = c[X], c1 = c[X + 1], d0 = c[X + Y], d1 = c[X + Y + 1];
    float e0 = a0 + (a1 - a0) * w, e1 = b0 + (b1 - b0) * w, f0 = c0 + (c1 - c0) * w, f1 = d0 + (d1 - d0) * w, p0 = e0 + (e1 - e0) * v, p1 = f0 + (f1 - f0) * v;
    g[0] = p1 - p0; g[1] = (e1 - e0) * (1 - u) + (f1 - f0) * u; g[2] = ((a1 - a0) * (1 - v) + (b1 - b0) * v) * (1 - u) + ((c1 - c0) * (1 - v) + (d1 - d0) * v) * u;
    float l = sqrtf(g[0] * g[0] + g[1] * g[1] + g[2] * g[2]); if (l > 1e-9f) { g[0] /= l; g[1] /= l; g[2] /= l; } else g[1] = 1;
    return p0 + (p1 - p0) * u;
}

// How fast her skin moves nearest to each place
void nearest(const float *P, int n, const float *V, const float *U, int m, float *out, float *how)
{
    float *x = malloc(16 * (size_t)m), *y = x + m, *z = y + m, *d = z + m; for (int j = 0; j < m; j++) { x[j] = V[3 * j]; y[j] = V[3 * j + 1]; z[j] = V[3 * j + 2]; }
    for (int i = 0; i < n; i++) {
        float a = P[3 * i], b = P[3 * i + 1], c = P[3 * i + 2], best = 1e9f; int k = 0;
        for (int j = 0; j < m; j++) { float u = x[j] - a, v = y[j] - b, w = z[j] - c; d[j] = u * u + v * v + w * w; }
        for (int j = 0; j < m; j++) best = d[j] < best ? d[j] : best;
        while (k < m - 1 && d[k] > best) k++;
        memcpy(out + 3 * i, U + 3 * k, 12); how[i] = sqrtf(best);
    }
    free(x);
}

// One picture's time, in `sub` small steps. a, b, L: the ropes' pieces and how long they are (0: torn); soft: how much of a piece's being too short is mended; G, pull: where a place is wanted and how hard (0 to 1 a step); push: speed added a second
void step(int n, float *P, float *V, const float *w, const float *r, int m, const int *a, const int *b, const float *L, const float *soft, const float *D0, const float *D1, const Box *box, const float *U, const float *G0, const float *G1, const float *pull, const float *push, float dt, int sub, int turns, float rub, float air, unsigned char *touch)
{
    float h = dt / sub, *O = malloc(12 * n), *N = malloc(16 * n); memset(touch, 0, n);
    for (int s = 0; s < sub; s++) {
        float t = (s + 1.f) / sub; memcpy(O, P, 12 * n); memset(N, 0, 16 * n);
        for (int i = 0; i < n; i++) {
            float *v = V + 3 * i, sp = sqrtf(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]), k = 1 - fminf(air * sp * h, .5f);
            v[1] -= 9.81f * h; for (int c = 0; c < 3; c++) { v[c] = v[c] * k + push[3 * i + c] * h; P[3 * i + c] += v[c] * h; }
        }
        for (int q = 0; q < turns; q++) {
            for (int e = 0; e < m; e++) {
                int j = (s + q) & 1 ? m - 1 - e : e; if (L[j] <= 0) continue;
                float *x = P + 3 * a[j], *y = P + 3 * b[j], d[3] = {y[0] - x[0], y[1] - x[1], y[2] - x[2]}, l = sqrtf(d[0] * d[0] + d[1] * d[1] + d[2] * d[2]) + 1e-9f, g = l - L[j]; if (g < 0) g *= soft[j];
                float wa = w[a[j]], wb = w[b[j]], f = g / l / (wa + wb + 1e-9f); for (int c = 0; c < 3; c++) { x[c] += d[c] * f * wa; y[c] -= d[c] * f * wb; }
            }
            for (int i = 0; i < n; i++) {
                float *p = P + 3 * i;
                if (pull[i] > 0) for (int c = 0; c < 3; c++) p[c] += (G0[3 * i + c] + (G1[3 * i + c] - G0[3 * i + c]) * t - p[c]) * pull[i];
                if (D0) { float g0[3], g1[3], d0 = at(D0, box, p, g0), d1 = at(D1, box, p, g1), d = d0 + (d1 - d0) * t; if (d < r[i]) { float gx = g0[0] + (g1[0] - g0[0]) * t, gy = g0[1] + (g1[1] - g0[1]) * t, gz = g0[2] + (g1[2] - g0[2]) * t, l = sqrtf(gx * gx + gy * gy + gz * gz) + 1e-9f, e = fminf(r[i] - d, .12f); gx /= l; gy /= l; gz /= l; p[0] += gx * e; p[1] += gy * e; p[2] += gz * e; N[4 * i] = gx; N[4 * i + 1] = gy; N[4 * i + 2] = gz; N[4 * i + 3] = 1; touch[i] |= 1; } }
                if (p[1] < r[i]) { p[1] = r[i]; if (N[4 * i + 3] == 0) { N[4 * i + 1] = 1; N[4 * i + 3] = 2; } touch[i] |= 2; }
            }
        }
        for (int i = 0; i < n; i++) {
            float *v = V + 3 * i; for (int c = 0; c < 3; c++) v[c] = (P[3 * i + c] - O[3 * i + c]) / h;
            if (N[4 * i + 3] > 0) {          // it rubs on what it lies on, and goes along with it
                const float *u = N[4 * i + 3] == 1 ? U + 3 * i : 0; float z[3] = {0, 0, 0}; if (!u) u = z; float *g = N + 4 * i, d[3] = {v[0] - u[0], v[1] - u[1], v[2] - u[2]}, nn = d[0] * g[0] + d[1] * g[1] + d[2] * g[2]; float k = fminf(rub * h, 1); for (int c = 0; c < 3; c++) { float side = d[c] - nn * g[c]; v[c] -= side * k + (nn > 0 ? nn * g[c] * k : 0); }
            }
            float sp = sqrtf(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]); if (sp > 30) for (int c = 0; c < 3; c++) v[c] *= 30 / sp;
        }
    }
    free(O); free(N);
}
