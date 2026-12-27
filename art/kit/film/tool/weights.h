// weights.h: which part of the clay a corner belongs to, and soft joints: weights spread over the skin like warmth, further where the body is thick.
#pragma once
#include "remesh.h"
static inline void labels(const Clay &c, const std::vector<V3> &P, const std::string &out, int K) {   // distance of every corner to the strokes of each label
    std::vector<float> o(P.size() * K, 9.f); Near nr(c, .25f); auto all = c.all(); par((int64_t)P.size(), [&](int64_t i) { std::vector<int> a; c.near(P[i], .45f, all, a); std::vector<float> m(16, 9.f); c.eval(P[i], a, m.data()); for (int k = 0; k < K; k++) o[i * K + k] = m[k]; }); save<float>(out, o.data(), {(int64_t)P.size(), K});
}
static inline void around(const Clay &c, const std::vector<V3> &P, const std::vector<V3> &N, const std::vector<float> &R, const std::string &out) {   // how hollow (< 0) or raised (> 0) the clay is over each length in R, and how thick it is
    int K = (int)R.size(); std::vector<float> o(P.size() * K); par((int64_t)P.size(), [&](int64_t i) { auto all = c.all(); std::vector<int> a; c.near(P[i], .5f, all, a); for (int k = 0; k < K; k++) { float r = R[k]; o[i * K + k] = r > 0 ? c.eval(P[i] + N[i] * r, a) / r - 1 : c.eval(P[i] + N[i] * r, a) / r; } }); save<float>(out, o.data(), {(int64_t)P.size(), K});
}
// (I + t L) w = w0 with t the square of the wanted reach in metres, a value per corner
static inline void warm(const Mesh &m, std::vector<float> &w, int K, const std::vector<float> &reach, int rounds) {
    std::vector<std::vector<std::pair<int, float>>> nb(m.P.size()); for (auto &f : m.F) for (int i = 0; i < 3; i++) { int a = f[i], b = f[(i + 1) % 3], c = f[(i + 2) % 3]; V3 u = m.P[a] - m.P[c], v = m.P[b] - m.P[c]; float q = clampf(dot(u, v) / std::max(1e-9f, len(cross(u, v))), .05f, 4.f) * .5f; auto put = [&](int x, int y) { for (auto &e : nb[x]) if (e.first == y) { e.second += q; return; } nb[x].push_back({y, q}); }; put(a, b); put(b, a); }
    std::vector<float> A(m.P.size(), 0); for (auto &f : m.F) { float a = len(cross(m.P[f.b] - m.P[f.a], m.P[f.c] - m.P[f.a])) / 6; A[f.a] += a; A[f.b] += a; A[f.c] += a; }
    auto w0 = w, n = w; for (int r = 0; r < rounds; r++) { par((int64_t)m.P.size(), [&](int64_t i) { float t = reach[i] * reach[i], d = std::max(A[i], 1e-9f); for (int k = 0; k < K; k++) n[i * K + k] = w0[i * K + k] * d; for (auto &e : nb[i]) { float q = e.second * t; d += q; for (int k = 0; k < K; k++) n[i * K + k] += q * w[(size_t)e.first * K + k]; } for (int k = 0; k < K; k++) n[i * K + k] /= d; }); std::swap(w, n); }
}
