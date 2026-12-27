// core.h: vectors, threads, .npy files, triangle meshes, and rays against them. Our own code, no libraries.
#pragma once
#include <algorithm>
#include <array>
#include <atomic>
#include <cmath>
#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <fstream>
#include <functional>
#include <iostream>
#include <map>
#include <memory>
#include <mutex>
#include <sstream>
#include <string>
#include <thread>
#include <unordered_map>
#include <unordered_set>
#include <vector>

struct V3 { float x = 0, y = 0, z = 0; V3() {} V3(float a, float b, float c) : x(a), y(b), z(c) {} float &operator[](int i) { return (&x)[i]; } float operator[](int i) const { return (&x)[i]; } };
static inline V3 operator+(V3 a, V3 b) { return {a.x + b.x, a.y + b.y, a.z + b.z}; }
static inline V3 operator-(V3 a, V3 b) { return {a.x - b.x, a.y - b.y, a.z - b.z}; }
static inline V3 operator*(V3 a, float s) { return {a.x * s, a.y * s, a.z * s}; }
static inline V3 &operator+=(V3 &a, V3 b) { a.x += b.x; a.y += b.y; a.z += b.z; return a; }
static inline float dot(V3 a, V3 b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
static inline V3 cross(V3 a, V3 b) { return {a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x}; }
static inline float len(V3 a) { return std::sqrt(dot(a, a)); }
static inline V3 norm(V3 a) { float l = len(a); return l > 1e-20f ? a * (1 / l) : V3(0, 1, 0); }
static inline float clampf(float x, float a, float b) { return x < a ? a : x > b ? b : x; }
static inline float mixf(float a, float b, float t) { return a + (b - a) * t; }
static inline V3 mix(V3 a, V3 b, float t) { return a + (b - a) * t; }
static inline float smooth(float a, float b, float x) { float t = clampf((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
static inline V3 vmin(V3 a, V3 b) { return {std::min(a.x, b.x), std::min(a.y, b.y), std::min(a.z, b.z)}; }
static inline V3 vmax(V3 a, V3 b) { return {std::max(a.x, b.x), std::max(a.y, b.y), std::max(a.z, b.z)}; }
struct I3 { int a, b, c; int &operator[](int i) { return (&a)[i]; } int operator[](int i) const { return (&a)[i]; } };

static inline int threads() { static int n = [] { const char *e = getenv("JOBS"); int k = e ? atoi(e) : (int)std::thread::hardware_concurrency(); return std::max(1, k); }(); return n; }
template <class F> void par(int64_t n, F f, int64_t chunk = 0) {                       // f(i) for i in 0..n, on all cores
    if (n <= 0) return;
    int T = threads(); if (!chunk) chunk = std::max<int64_t>(1, n / (T * 16)); std::atomic<int64_t> at(0); std::vector<std::thread> th;
    auto run = [&] { for (;;) { int64_t a = at.fetch_add(chunk); if (a >= n) return; for (int64_t i = a, e = std::min(n, a + chunk); i < e; i++) f(i); } };
    for (int t = 1; t < T; t++) th.emplace_back(run); run(); for (auto &t : th) t.join();
}
static inline uint32_t hash32(uint32_t x) { x ^= x >> 16; x *= 0x7feb352du; x ^= x >> 15; x *= 0x846ca68bu; x ^= x >> 16; return x; }
struct Rng { uint32_t s; Rng(uint32_t k) : s(hash32(k + 0x9e3779b9u)) {} float operator()() { s = hash32(s + 0x9e3779b9u); return (s >> 8) * (1.f / 16777216.f); } };

// ---- .npy
template <class T> struct Arr { std::vector<int64_t> shape; std::vector<T> v; int64_t rows() const { return shape.empty() ? 0 : shape[0]; } int64_t cols() const { return shape.size() < 2 ? 1 : (int64_t)(v.size() / std::max<int64_t>(1, shape[0])); } };
template <class T> const char *npt(); template <> inline const char *npt<float>() { return "<f4"; } template <> inline const char *npt<int>() { return "<i4"; } template <> inline const char *npt<uint8_t>() { return "|u1"; } template <> inline const char *npt<uint16_t>() { return "<u2"; }
template <class T> void save(const std::string &p, const T *d, std::vector<int64_t> sh) {
    FILE *f = fopen(p.c_str(), "wb"); if (!f) { fprintf(stderr, "cannot write %s\n", p.c_str()); exit(2); }
    std::string h = std::string("{'descr': '") + npt<T>() + "', 'fortran_order': False, 'shape': ("; int64_t n = 1; for (auto s : sh) { h += std::to_string(s) + ","; n *= s; } h += "), }"; while ((10 + h.size() + 1) % 64) h += ' '; h += '\n';
    uint16_t l = (uint16_t)h.size(); fwrite("\x93NUMPY\x01\x00", 1, 8, f); fwrite(&l, 2, 1, f); fwrite(h.data(), 1, h.size(), f); fwrite(d, sizeof(T), n, f); fclose(f);
}
template <class T> Arr<T> loadnpy(const std::string &p) {
    FILE *f = fopen(p.c_str(), "rb"); if (!f) { fprintf(stderr, "cannot read %s\n", p.c_str()); exit(2); }
    char m[10]; if (fread(m, 1, 10, f) != 10) exit(2); uint16_t l; memcpy(&l, m + 8, 2); std::string h(l, ' '); if (fread(&h[0], 1, l, f) != l) exit(2);
    if (h.find(npt<T>()) == std::string::npos) { fprintf(stderr, "%s: wanted %s, is %s\n", p.c_str(), npt<T>(), h.c_str()); exit(2); }
    Arr<T> a; size_t i = h.find("'shape': (") + 10; int64_t n = 1; while (h[i] != ')') { if (isdigit(h[i])) { int64_t k = 0; while (isdigit(h[i])) k = k * 10 + (h[i++] - '0'); a.shape.push_back(k); n *= k; } else i++; }
    a.v.resize(n); if ((int64_t)fread(a.v.data(), sizeof(T), n, f) != n) { fprintf(stderr, "%s: cut short\n", p.c_str()); exit(2); } fclose(f); return a;
}
static inline std::vector<V3> loadv3(const std::string &p) { auto a = loadnpy<float>(p); std::vector<V3> r(a.v.size() / 3); if (!r.empty()) memcpy(r.data(), a.v.data(), r.size() * 12); return r; }
static inline std::vector<I3> loadi3(const std::string &p) { auto a = loadnpy<int>(p); std::vector<I3> r(a.v.size() / 3); if (!r.empty()) memcpy(r.data(), a.v.data(), r.size() * 12); return r; }
static inline void save(const std::string &p, const std::vector<V3> &v) { save<float>(p, (const float *)v.data(), {(int64_t)v.size(), 3}); }
static inline void save(const std::string &p, const std::vector<I3> &v) { save<int>(p, (const int *)v.data(), {(int64_t)v.size(), 3}); }
static inline bool there(const std::string &p) { FILE *f = fopen(p.c_str(), "rb"); if (f) fclose(f); return f != nullptr; }

struct Mesh { std::vector<V3> P, N; std::vector<I3> F; };
static inline void normals(Mesh &m) {
    m.N.assign(m.P.size(), V3());
    for (auto &f : m.F) { V3 a = m.P[f.a], b = m.P[f.b], c = m.P[f.c]; V3 n = cross(b - a, c - a); m.N[f.a] += n; m.N[f.b] += n; m.N[f.c] += n; }
    for (auto &n : m.N) n = norm(n);
}

// ---- rays: a plain tree of boxes over triangles
struct Hit { float t = 1e30f, u = 0, v = 0; int f = -1; };
struct Bvh {
    struct Node { V3 lo, hi; int left, count; };                                        // count > 0: triangles left .. left+count; else children left, left+1
    std::vector<Node> n; std::vector<int> id; std::vector<V3> A, E1, E2;
    void build(const std::vector<V3> &P, const std::vector<I3> &F) {
        int m = (int)F.size(); id.resize(m); std::vector<V3> lo(m), hi(m), ce(m);
        for (int i = 0; i < m; i++) { id[i] = i; lo[i] = vmin(P[F[i].a], vmin(P[F[i].b], P[F[i].c])); hi[i] = vmax(P[F[i].a], vmax(P[F[i].b], P[F[i].c])); ce[i] = (lo[i] + hi[i]) * .5f; }
        n.clear(); n.reserve(std::max(1, m)); n.push_back({V3(), V3(), 0, m}); std::vector<int> st{0};
        while (!st.empty()) {
            int k = st.back(); st.pop_back(); int a = n[k].left, c = n[k].count; V3 l(1e30f, 1e30f, 1e30f), h(-1e30f, -1e30f, -1e30f), cl = l, ch = h;
            for (int i = a; i < a + c; i++) { l = vmin(l, lo[id[i]]); h = vmax(h, hi[id[i]]); cl = vmin(cl, ce[id[i]]); ch = vmax(ch, ce[id[i]]); }
            n[k].lo = l; n[k].hi = h; if (c <= 4) continue;
            V3 e = ch - cl; int ax = e.x > e.y ? (e.x > e.z ? 0 : 2) : (e.y > e.z ? 1 : 2); if (e[ax] < 1e-12f) continue;
            const int B = 12; int cnt[B] = {}; V3 bl[B], bh[B]; for (int b = 0; b < B; b++) { bl[b] = V3(1e30f, 1e30f, 1e30f); bh[b] = V3(-1e30f, -1e30f, -1e30f); } float s = B / e[ax] * .9999f;
            for (int i = a; i < a + c; i++) { int b = (int)((ce[id[i]][ax] - cl[ax]) * s); cnt[b]++; bl[b] = vmin(bl[b], lo[id[i]]); bh[b] = vmax(bh[b], hi[id[i]]); }
            auto area = [](V3 l, V3 h) { V3 d = h - l; return d.x < 0 ? 0.f : d.x * d.y + d.y * d.z + d.z * d.x; }; float best = 1e30f; int at = -1;
            for (int q = 1; q < B; q++) { V3 l1(1e30f, 1e30f, 1e30f), h1(-1e30f, -1e30f, -1e30f), l2 = l1, h2 = h1; int c1 = 0, c2 = 0; for (int b = 0; b < B; b++) { if (b < q) { l1 = vmin(l1, bl[b]); h1 = vmax(h1, bh[b]); c1 += cnt[b]; } else { l2 = vmin(l2, bl[b]); h2 = vmax(h2, bh[b]); c2 += cnt[b]; } } if (!c1 || !c2) continue; float w = area(l1, h1) * c1 + area(l2, h2) * c2; if (w < best) { best = w; at = q; } }
            int mid; if (at < 0) { mid = a + c / 2; std::nth_element(&id[a], &id[mid], &id[a] + c, [&](int x, int y) { return ce[x][ax] < ce[y][ax]; }); }
            else mid = (int)(std::partition(id.begin() + a, id.begin() + a + c, [&](int x) { return (int)((ce[x][ax] - cl[ax]) * s) < at; }) - id.begin());
            int ch0 = (int)n.size(); n.push_back({V3(), V3(), a, mid - a}); n.push_back({V3(), V3(), mid, a + c - mid}); n[k].left = ch0; n[k].count = 0; st.push_back(ch0); st.push_back(ch0 + 1);
        }
        A.resize(m); E1.resize(m); E2.resize(m); for (int i = 0; i < m; i++) { const I3 &f = F[id[i]]; A[i] = P[f.a]; E1[i] = P[f.b] - P[f.a]; E2[i] = P[f.c] - P[f.a]; }
    }
    static inline float box(const Node &b, V3 o, V3 inv, float tmax) {
        float x0 = (b.lo.x - o.x) * inv.x, x1 = (b.hi.x - o.x) * inv.x, y0 = (b.lo.y - o.y) * inv.y, y1 = (b.hi.y - o.y) * inv.y, z0 = (b.lo.z - o.z) * inv.z, z1 = (b.hi.z - o.z) * inv.z;
        float a = std::max(std::max(std::min(x0, x1), std::min(y0, y1)), std::max(std::min(z0, z1), 0.f)), c = std::min(std::min(std::max(x0, x1), std::max(y0, y1)), std::min(std::max(z0, z1), tmax)); return a <= c ? a : 1e30f;
    }
    bool ray(V3 o, V3 d, Hit &h, bool any = false) const {
        if (n.empty() || A.empty()) return false; V3 inv(1 / (std::fabs(d.x) < 1e-12f ? 1e-12f : d.x), 1 / (std::fabs(d.y) < 1e-12f ? 1e-12f : d.y), 1 / (std::fabs(d.z) < 1e-12f ? 1e-12f : d.z)); int st[96], sp = 0, k = 0; bool got = false;
        if (box(n[0], o, inv, h.t) > 1e29f) return false;
        for (;;) {
            const Node &q = n[k];
            if (q.count) {
                for (int i = q.left; i < q.left + q.count; i++) { V3 p = cross(d, E2[i]); float det = dot(E1[i], p); if (std::fabs(det) < 1e-14f) continue; float r = 1 / det; V3 s = o - A[i]; float u = dot(s, p) * r; if (u < 0 || u > 1) continue; V3 w = cross(s, E1[i]); float v = dot(d, w) * r; if (v < 0 || u + v > 1) continue; float t = dot(E2[i], w) * r; if (t > 1e-5f && t < h.t) { h.t = t; h.u = u; h.v = v; h.f = id[i]; got = true; if (any) return true; } }
                if (!sp) return got; k = st[--sp];
            } else {
                float a = box(n[q.left], o, inv, h.t), b = box(n[q.left + 1], o, inv, h.t); int l = q.left, r = q.left + 1; if (b < a) { std::swap(a, b); std::swap(l, r); }
                if (a > 1e29f) { if (!sp) return got; k = st[--sp]; } else { if (b < 1e29f && sp < 95) st[sp++] = r; k = l; }
            }
        }
    }
};
static inline V3 hemi(V3 n, float a, float b) { float r = std::sqrt(a), p = 6.2831853f * b; V3 t = norm(std::fabs(n.x) < .7f ? cross(n, V3(1, 0, 0)) : cross(n, V3(0, 1, 0))), s = cross(n, t); return t * (r * std::cos(p)) + s * (r * std::sin(p)) + n * std::sqrt(std::max(0.f, 1 - a)); }
static inline V3 toward(V3 o, V3 to) { return norm(to - o); }

// ---- value noise, only for unevenness of colour and wear and for the warp of folds, never for scales
static inline float cell(int x, int y, int z) { return (hash32((uint32_t)x * 73856093u ^ hash32((uint32_t)y * 19349663u ^ hash32((uint32_t)z * 83492791u))) >> 8) * (1.f / 16777216.f); }
static inline float vnoise(V3 p) { int x = (int)std::floor(p.x), y = (int)std::floor(p.y), z = (int)std::floor(p.z); float u = p.x - x, v = p.y - y, w = p.z - z; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); w = w * w * (3 - 2 * w); float r = 0; for (int i = 0; i < 8; i++) r += cell(x + (i & 1), y + (i >> 1 & 1), z + (i >> 2)) * ((i & 1) ? u : 1 - u) * ((i >> 1 & 1) ? v : 1 - v) * ((i >> 2) ? w : 1 - w); return r * 2 - 1; }
static inline float fbm(V3 p, int oct) { float a = 1, s = 0, t = 0; for (int i = 0; i < oct; i++) { s += a * vnoise(p); t += a; a *= .5f; p = V3(p.x * 2.03f + 7.1f, p.y * 2.03f - 3.7f, p.z * 2.03f + 1.3f); } return s / t; }
