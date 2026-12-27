// SPDX-License-Identifier: MIT
// Draws a scene of clay on the processor alone, one picture on each core: rays against triangles, a low sun with its shadow, light from the sky that corners keep out. Our own code, no libraries.
// draw <folder> <view> <width> <height> <rays to the sky for each of 4 samples> <first> <end> <every n-th>
//   the folder (cpu.py writes it): P (N 3) J (N 4) W (N 4) corners at rest and what moves them; F (M 3) C (M 3) triangles and colours; hide (M) 1: not in this view; bones (pictures, joints 12);
//   SP SF SC: what stands still; cam (pictures 8): eye, at, degrees across, roll. Writes <view>-<picture>.ppm there.
#include <algorithm>
#include <atomic>
#include <cmath>
#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <string>
#include <thread>
#include <vector>

struct V3 { float x = 0, y = 0, z = 0; V3() {} V3(float a, float b, float c) : x(a), y(b), z(c) {} float &operator[](int i) { return (&x)[i]; } float operator[](int i) const { return (&x)[i]; } };
struct I3 { int a, b, c; };
static inline V3 operator+(V3 a, V3 b) { return {a.x + b.x, a.y + b.y, a.z + b.z}; }
static inline V3 operator-(V3 a, V3 b) { return {a.x - b.x, a.y - b.y, a.z - b.z}; }
static inline V3 operator*(V3 a, float s) { return {a.x * s, a.y * s, a.z * s}; }
static inline float dot(V3 a, V3 b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
static inline V3 cross(V3 a, V3 b) { return {a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x}; }
static inline V3 norm(V3 a) { float l = std::sqrt(dot(a, a)); return l > 1e-20f ? a * (1 / l) : V3(0, 1, 0); }
static inline float clampf(float x, float a, float b) { return x < a ? a : x > b ? b : x; }
static inline V3 mix(V3 a, V3 b, float t) { return a + (b - a) * t; }
static inline float smooth(float a, float b, float x) { float t = clampf((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
static inline V3 vmin(V3 a, V3 b) { return {std::min(a.x, b.x), std::min(a.y, b.y), std::min(a.z, b.z)}; }
static inline V3 vmax(V3 a, V3 b) { return {std::max(a.x, b.x), std::max(a.y, b.y), std::max(a.z, b.z)}; }
static inline uint32_t hash32(uint32_t x) { x ^= x >> 16; x *= 0x7feb352du; x ^= x >> 15; x *= 0x846ca68bu; x ^= x >> 16; return x; }
static inline float cell(int x, int y) { return (hash32((uint32_t)x * 73856093u ^ hash32((uint32_t)y * 19349663u)) >> 8) * (1.f / 16777216.f); }
static inline float noise(float x, float y) { int i = (int)std::floor(x), j = (int)std::floor(y); float u = x - i, v = y - j; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); return (cell(i, j) * (1 - u) + cell(i + 1, j) * u) * (1 - v) + (cell(i, j + 1) * (1 - u) + cell(i + 1, j + 1) * u) * v; }

template <class T> std::vector<T> raw(const std::string &p, bool must = true) {                             // a plain file of numbers
    std::vector<T> v; FILE *f = fopen(p.c_str(), "rb"); if (!f) { if (must) { fprintf(stderr, "cannot read %s\n", p.c_str()); exit(2); } return v; }
    fseek(f, 0, SEEK_END); long n = ftell(f); rewind(f); v.resize(n / sizeof(T)); if (fread(v.data(), sizeof(T), v.size(), f) != v.size()) exit(2); fclose(f); return v;
}

struct Hit { float t = 1e30f, u = 0, v = 0; int f = -1; };
struct Bvh {                                                                                                // a tree of boxes over triangles
    struct Node { V3 lo, hi; int left, count; };                                                            // count > 0: triangles left .. left + count; else children left, left + 1
    std::vector<Node> n; std::vector<int> id; std::vector<V3> A, E1, E2, lo, hi, ce;
    void build(const std::vector<V3> &P, const std::vector<I3> &F) {
        int m = (int)F.size(); id.resize(m); lo.resize(m); hi.resize(m); ce.resize(m);
        for (int i = 0; i < m; i++) { id[i] = i; V3 a = P[F[i].a], b = P[F[i].b], c = P[F[i].c]; lo[i] = vmin(a, vmin(b, c)); hi[i] = vmax(a, vmax(b, c)); ce[i] = (lo[i] + hi[i]) * .5f; }
        n.clear(); n.push_back({V3(), V3(), 0, m}); std::vector<int> st{0};
        while (!st.empty()) {
            int k = st.back(); st.pop_back(); int a = n[k].left, c = n[k].count; V3 l(1e30f, 1e30f, 1e30f), h(-1e30f, -1e30f, -1e30f), cl = l, ch = h;
            for (int i = a; i < a + c; i++) { int q = id[i]; l = vmin(l, lo[q]); h = vmax(h, hi[q]); cl = vmin(cl, ce[q]); ch = vmax(ch, ce[q]); }
            n[k].lo = l; n[k].hi = h; if (c <= 4) continue;
            V3 e = ch - cl; int ax = e.x > e.y ? (e.x > e.z ? 0 : 2) : (e.y > e.z ? 1 : 2); if (e[ax] < 1e-12f) continue;
            const int B = 12; int cnt[B] = {}; V3 bl[B], bh[B]; for (int b = 0; b < B; b++) { bl[b] = V3(1e30f, 1e30f, 1e30f); bh[b] = V3(-1e30f, -1e30f, -1e30f); }
            float s = B / e[ax] * .9999f;
            for (int i = a; i < a + c; i++) { int q = id[i], b = (int)((ce[q][ax] - cl[ax]) * s); cnt[b]++; bl[b] = vmin(bl[b], lo[q]); bh[b] = vmax(bh[b], hi[q]); }
            auto area = [](V3 l, V3 h) { V3 d = h - l; return d.x < 0 ? 0.f : d.x * d.y + d.y * d.z + d.z * d.x; };
            float best = 1e30f; int at = -1;
            for (int q = 1; q < B; q++) {
                V3 l1(1e30f, 1e30f, 1e30f), h1(-1e30f, -1e30f, -1e30f), l2 = l1, h2 = h1; int c1 = 0, c2 = 0;
                for (int b = 0; b < B; b++) if (b < q) { l1 = vmin(l1, bl[b]); h1 = vmax(h1, bh[b]); c1 += cnt[b]; } else { l2 = vmin(l2, bl[b]); h2 = vmax(h2, bh[b]); c2 += cnt[b]; }
                if (!c1 || !c2) continue;
                float w = area(l1, h1) * c1 + area(l2, h2) * c2; if (w < best) { best = w; at = q; }
            }
            int mid;
            if (at < 0) { mid = a + c / 2; std::nth_element(id.begin() + a, id.begin() + mid, id.begin() + a + c, [&](int x, int y) { return ce[x][ax] < ce[y][ax]; }); }
            else mid = (int)(std::partition(id.begin() + a, id.begin() + a + c, [&](int x) { return (int)((ce[x][ax] - cl[ax]) * s) < at; }) - id.begin());
            int at0 = (int)n.size(); n.push_back({V3(), V3(), a, mid - a}); n.push_back({V3(), V3(), mid, a + c - mid}); n[k].left = at0; n[k].count = 0; st.push_back(at0); st.push_back(at0 + 1);
        }
        A.resize(m); E1.resize(m); E2.resize(m); for (int i = 0; i < m; i++) { const I3 &f = F[id[i]]; A[i] = P[f.a]; E1[i] = P[f.b] - P[f.a]; E2[i] = P[f.c] - P[f.a]; }
    }
    static inline float box(const Node &b, V3 o, V3 v, float most) {
        float x0 = (b.lo.x - o.x) * v.x, x1 = (b.hi.x - o.x) * v.x, y0 = (b.lo.y - o.y) * v.y, y1 = (b.hi.y - o.y) * v.y, z0 = (b.lo.z - o.z) * v.z, z1 = (b.hi.z - o.z) * v.z;
        float a = std::max(std::max(std::min(x0, x1), std::min(y0, y1)), std::max(std::min(z0, z1), 0.f)), c = std::min(std::min(std::max(x0, x1), std::max(y0, y1)), std::min(std::max(z0, z1), most)); return a <= c ? a : 1e30f;
    }
    bool ray(V3 o, V3 d, Hit &h, bool any = false) const {
        if (A.empty()) return false;
        auto in = [](float x) { return 1 / (std::fabs(x) < 1e-12f ? 1e-12f : x); }; V3 v(in(d.x), in(d.y), in(d.z)); int st[96], sp = 0, k = 0; bool got = false;
        if (box(n[0], o, v, h.t) > 1e29f) return false;
        for (;;) {
            const Node &q = n[k];
            if (q.count) {
                for (int i = q.left; i < q.left + q.count; i++) {
                    V3 p = cross(d, E2[i]); float det = dot(E1[i], p); if (std::fabs(det) < 1e-14f) continue;
                    float r = 1 / det; V3 s = o - A[i]; float u = dot(s, p) * r; if (u < 0 || u > 1) continue;
                    V3 w = cross(s, E1[i]); float y = dot(d, w) * r; if (y < 0 || u + y > 1) continue;
                    float t = dot(E2[i], w) * r; if (t > 1e-5f && t < h.t) { h.t = t; h.u = u; h.v = y; h.f = id[i]; got = true; if (any) return true; }
                }
                if (!sp) return got;
                k = st[--sp];
            } else {
                float a = box(n[q.left], o, v, h.t), b = box(n[q.left + 1], o, v, h.t); int l = q.left, r = q.left + 1; if (b < a) { std::swap(a, b); std::swap(l, r); }
                if (a > 1e29f) { if (!sp) return got; k = st[--sp]; } else { if (b < 1e29f && sp < 95) st[sp++] = r; k = l; }
            }
        }
    }
};

struct Part { std::vector<V3> P, N, C; std::vector<I3> F; Bvh b;                                             // triangles, ready to be seen
    void ready() { N.assign(P.size(), V3()); for (auto &f : F) { V3 n = cross(P[f.b] - P[f.a], P[f.c] - P[f.a]); N[f.a] = N[f.a] + n; N[f.b] = N[f.b] + n; N[f.c] = N[f.c] + n; } for (auto &q : N) q = norm(q); b.build(P, F); } };

int main(int c, char **a) {
    if (c < 9) { fprintf(stderr, "draw <folder> <view> <w> <h> <rays> <first> <end> <every>\n"); return 2; }
    std::string D = std::string(a[1]) + "/", view = a[2]; const int W = atoi(a[3]), H = atoi(a[4]), rays = atoi(a[5]), first = atoi(a[6]), end = atoi(a[7]), every = atoi(a[8]);
    auto P0 = raw<V3>(D + "P"), C0 = raw<V3>(D + "C"); auto J = raw<int>(D + "J"); auto w = raw<float>(D + "W"); auto F0 = raw<I3>(D + "F"); auto hide = raw<uint8_t>(D + "hide." + view); auto bones = raw<float>(D + "bones"); auto cam = raw<float>(D + "cam." + view);
    const int pictures = (int)cam.size() / 8, joints = (int)bones.size() / 12 / pictures;
    std::vector<I3> F; std::vector<V3> C; for (size_t i = 0; i < F0.size(); i++) if (!hide[i]) { F.push_back(F0[i]); C.push_back(C0[i]); }
    Part still; still.P = raw<V3>(D + "SP"); still.F = raw<I3>(D + "SF"); still.C = raw<V3>(D + "SC"); still.ready();
    const auto suns = raw<V3>(D + "sun"); const V3 sky0(.62f, .66f, .72f), sky1(.30f, .38f, .50f); const float phi = 6.2831853f / 1.6180340f;
    std::vector<int> todo; for (int i = first; i < std::min(end, pictures); i += every) todo.push_back(i);
    std::atomic<int> next(0); const char *e = getenv("JOBS"); int T = std::max(1, e ? atoi(e) : (int)std::thread::hardware_concurrency()); std::vector<std::thread> th;
    auto work = [&] {
        Part m; m.F = F; m.C = C; m.P.resize(P0.size()); std::vector<uint8_t> img((size_t)W * H * 3);
        for (int q; (q = next.fetch_add(1)) < (int)todo.size();) {
            const int p = todo[q]; const V3 sun = suns[p]; const float *B = &bones[(size_t)p * joints * 12], *k = &cam[(size_t)p * 8];
            for (size_t i = 0; i < P0.size(); i++) { V3 r, x = P0[i]; for (int s = 0; s < 4; s++) { float g = w[i * 4 + s]; if (g == 0) continue; const float *M = B + J[i * 4 + s] * 12; for (int y = 0; y < 3; y++) r[y] += g * (M[y * 4] * x.x + M[y * 4 + 1] * x.y + M[y * 4 + 2] * x.z + M[y * 4 + 3]); } m.P[i] = r; }
            m.ready();
            V3 eye(k[0], k[1], k[2]), d = norm(V3(k[3], k[4], k[5]) - eye), r = norm(cross(d, V3(0, 1, 0))), u = cross(r, d); float t = std::tan(k[6] * .0087266463f), cr = std::cos(k[7] * .0174533f), sr = std::sin(k[7] * .0174533f); { V3 x = r * cr + u * sr, y = u * cr - r * sr; r = x; u = y; }
            auto seen = [&](V3 o, V3 v, Hit &h, const Part *&who) { bool g = m.b.ray(o, v, h); who = &m; if (still.b.ray(o, v, h)) { who = &still; g = true; } return g; };
            auto dark = [&](V3 o, V3 v, float far) { Hit h; h.t = far; return m.b.ray(o, v, h, true) || (h.t = far, still.b.ray(o, v, h, true)); };
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
                V3 sum; float turn = 52.9829189f * std::fmod(.06711056f * x + .00583715f * y, 1.f); turn = (turn - std::floor(turn)) * 6.2831853f;      // the same grain in every picture, spread so that the eye takes it for grey
                for (int s = 0; s < 4; s++) {
                    float X = ((x + (s % 2 * .5f + (s / 2 ? .125f : .375f))) / W * 2 - 1) * t, Y = (1 - (y + (s / 2 * .5f + (s % 2 ? .375f : .125f))) / H * 2) * t * H / W; V3 v = norm(d + r * X + u * Y);
                    Hit h; const Part *who = nullptr; bool hit = seen(eye, v, h, who); float tg = v.y < 0 && eye.y > 0 ? -eye.y / v.y : 1e30f; bool ground = tg < h.t;
                    V3 sky = mix(sky0, sky1, clampf(v.y * 1.6f, 0, 1)); if (!hit && !ground) { sum = sum + sky; continue; }
                    V3 at, n, alb; float far = ground ? tg : h.t;
                    if (ground) {                                                                            // squares of a metre: a foot that slides shows on them
                        at = eye + v * tg; n = V3(0, 1, 0); float g = noise(at.x * 3, at.z * 3) * .6f + noise(at.x * 11, at.z * 11) * .4f; bool odd = ((int)std::floor(at.x) + (int)std::floor(at.z)) & 1;
                        float even = smooth(25, 60, tg); V3 one = odd ? V3(.215f, .195f, .150f) : V3(.135f, .126f, .098f); alb = mix(one, V3(.175f, .160f, .124f), even) * (.78f + .44f * g);
                    } else { const I3 &f = who->F[h.f]; at = eye + v * h.t; n = norm(who->N[f.a] * (1 - h.u - h.v) + who->N[f.b] * h.u + who->N[f.c] * h.v); V3 fn = norm(cross(who->P[f.b] - who->P[f.a], who->P[f.c] - who->P[f.a])); if (dot(n, fn) < 0) n = fn; if (dot(fn, v) > 0) n = n * -1.f; alb = who->C[h.f]; }
                    V3 o = at + n * (3e-4f + 1e-4f * far), L; float nl = dot(n, sun);
                    if (nl > 0 && !dark(o, sun, 60)) { V3 half = norm(sun - v); float sp = std::pow(std::max(0.f, dot(n, half)), 30.f); L = V3(1.f, .93f, .82f) * (2.5f * nl); sum = sum + V3(1, 1, 1) * (ground ? 0.f : sp * .05f); }
                    V3 b1 = norm(std::fabs(n.x) < .7f ? cross(n, V3(1, 0, 0)) : cross(n, V3(0, 1, 0))), b2 = cross(n, b1), amb; const int R = far > 60 ? 0 : rays, all = rays * 4;
                    for (int i = 0; i < R; i++) { int j = i * 4 + s; float z = (j + .5f) / all, rr = std::sqrt(z), an = turn + j * phi; V3 g = b1 * (rr * std::cos(an)) + b2 * (rr * std::sin(an)) + n * std::sqrt(1 - z); amb = amb + (dark(o, g, 4) ? V3(.07f, .065f, .06f) : g.y > 0 ? mix(V3(.62f, .64f, .66f), V3(.42f, .52f, .68f), g.y) : V3(.20f, .19f, .16f)); }
                    L = L + (R ? amb * (.70f / R) : V3(.36f, .41f, .47f)); V3 col(alb.x * L.x, alb.y * L.y, alb.z * L.z); if (ground) col = mix(col, sky0, smooth(30, 110, tg)); sum = sum + col;
                }
                for (int i = 0; i < 3; i++) { float c = sum[i] * .25f; c = c * (2.51f * c + .03f) / (c * (2.43f * c + .59f) + .14f); img[((size_t)y * W + x) * 3 + i] = (uint8_t)clampf(std::pow(std::max(c, 0.f), 1 / 2.2f) * 255 + .5f, 0, 255); }
            }
            char name[64]; snprintf(name, sizeof name, "%s-%05d.ppm", view.c_str(), p); std::string out = D + name; FILE *f = fopen((out + ".part").c_str(), "wb"); if (!f) exit(2); fprintf(f, "P6\n%d %d\n255\n", W, H); fwrite(img.data(), 1, img.size(), f); fclose(f); rename((out + ".part").c_str(), out.c_str());
        }
    };
    for (int i = 0; i < T; i++) th.emplace_back(work);
    for (auto &x : th) x.join();
}
