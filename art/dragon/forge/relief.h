// relief.h: for every pixel of a picture of the finished net: its place, its direction, what the fine sculpt under it looks like (as slopes along the picture's own directions) and how high that stands over the plain forms
#pragma once
#include "bake.h"
struct Ground {                                                                          // one side of a sculpt; the other one is its mirror image
    Mesh m; Bvh b; void load(const std::string &p) { m.P = loadv3(p + ".P.npy"); m.F = loadi3(p + ".F.npy"); m.N = loadv3(p + ".N.npy"); b.build(m.P, m.F); }
    // along the direction n, up to far to both sides: the nearest skin that looks the same way. -> how far out it lies, 9 if there is none
    float at(V3 p, V3 n, float far, V3 &N) const { bool sw = p.x < 0; if (sw) p.x = -p.x, n.x = -n.x; float best = 9; for (int s = -1; s < 2; s += 2) { V3 d = n * (float)s, o = p - d * 1e-4f; float gone = 0; for (int k = 0; k < 4; k++) { Hit h; h.t = far - gone; if (h.t <= 0 || !b.ray(o, d, h)) break; auto &t = m.F[h.f]; V3 q = norm(m.N[t.a] * (1 - h.u - h.v) + m.N[t.b] * h.u + m.N[t.c] * h.v); gone += h.t; if (dot(q, n) > .1f) { if (gone < std::fabs(best)) best = gone * s, N = q; break; } o = o + d * (h.t + 1e-4f); } }
        if (sw) N.x = -N.x; return best; }
};
static inline void relief(const std::string &net, const std::string &fine, const std::string &forms, int which, int R, const std::string &out) {
    Mesh m; m.P = loadv3(net + ".P.npy"); m.F = loadi3(net + ".F.npy"); auto LN = loadv3(net + ".N.npy"); auto T = loadnpy<float>(net + ".T.npy"), E = loadnpy<float>(net + ".E.npy"); int K = (int)E.cols(), C = 9 + K; Flat fl; fl.load(net + ".uv.npy", net + ".sheet.npy", which, R, m.F); Ground a, b; a.load(fine); b.load(forms);
    std::vector<float> o((size_t)R * R * C, 0); std::vector<uint8_t> have((size_t)R * R, 0); std::atomic<size_t> all{0}, none{0};
    fl.each([&](size_t i, int f, float u, float v) {
        auto &t = m.F[f]; float w = 1 - u - v, *q = &o[i * C]; V3 p = m.P[t.a] * w + m.P[t.b] * u + m.P[t.c] * v, N = LN[t.a] * w + LN[t.b] * u + LN[t.c] * v, n = norm(N); for (int k = 0; k < K; k++) q[9 + k] = E.v[(size_t)t.a * K + k] * w + E.v[(size_t)t.b * K + k] * u + E.v[(size_t)t.c * K + k] * v; have[i] = 1; q[0] = p.x; q[1] = p.y; q[2] = p.z; q[3] = n.x; q[4] = n.y; q[5] = n.z;
        if (q[9] < 1e-3f) return; all++; V3 nf = n, nb = n; float hf = a.at(p, n, .07f, nf); if (hf > 8) { none++; return; } V3 p2 = p + n * hf; float hb = b.at(p2, nf, .05f, nb); q[8] = hb > 8 ? 0 : -hb;
        const float *A = &T.v[(size_t)t.a * 4], *B = &T.v[(size_t)t.b * 4], *D = &T.v[(size_t)t.c * 4]; V3 tn = V3(A[0], A[1], A[2]) * w + V3(B[0], B[1], B[2]) * u + V3(D[0], D[1], D[2]) * v; float sg = A[3] < 0 ? -1.f : 1.f; V3 bt = cross(N, tn) * sg, c0 = cross(bt, N), c1 = cross(N, tn), c2 = cross(tn, bt); float dd = dot(tn, c0); if (std::fabs(dd) < 1e-9f) return; V3 z = norm(V3(dot(nf, c0) / dd, dot(nf, c1) / dd, dot(nf, c2) / dd)); float k = 1 / std::max(z.z, .25f); q[6] = z.x * k; q[7] = z.y * k; });
    save<float>(out + ".geo.npy", o.data(), {R, R, C}); save<uint8_t>(out + ".have.npy", have.data(), {R, R}); printf("RELIEF %s %d x %d, %zu pixels on new skin, %zu without sculpt under them\n", out.c_str(), R, R, all.load(), none.load());
}
// open <P> <N> <F> <only where> <rays> <far> <out>: how much open sky the corners of a net see
static inline void openly(const std::vector<V3> &P, const std::vector<V3> &N, const std::vector<I3> &F, const std::vector<float> &on, int rays, float far, const std::string &out) {
    Bvh b; b.build(P, F); std::vector<float> o(P.size(), 1); par((int64_t)P.size(), [&](int64_t i) { if (on[i] < 1e-4f) return; Rng g((uint32_t)i); V3 q = P[i] + N[i] * .012f; float s = 0; for (int k = 0; k < rays; k++) { V3 d = hemi(N[i], (k + g()) / rays, g()); Hit h; h.t = far; s += b.ray(q, d, h) ? std::pow(h.t / far, .8f) : 1; } o[i] = s / rays; }); save<float>(out, o.data(), {(int64_t)o.size()});
}
