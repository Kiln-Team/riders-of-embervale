// clay.h: the shape as soft clay. A list of strokes, one after the other: add, cut away, swell, crease. Every stroke is a line of places with a cross section of its own.
#pragma once
#include "core.h"

struct Knot { V3 p, s, u; float rs, ru, rd, e; };                                      // place, side, up, radius to the side, up, down, exponent (add, cut) or strength (swell)
struct Stroke {
    char op; float k, amp; int label; std::vector<Knot> n; V3 lo, hi; std::vector<V3> ax; std::vector<float> inv, mid;   // op: U add, S cut, B swell (amp metres, < 0 a dent), C crease (the same with a sharp middle), ( and ) a group, joined with k
    V3 c; float R = 0; bool one = false;                                                // one: only where it stands, not mirrored
    void ready() { lo = V3(1e9f, 1e9f, 1e9f); hi = V3(-1e9f, -1e9f, -1e9f); ax.clear(); inv.clear(); for (auto &q : n) { float r = std::max(q.rs, std::max(q.ru, q.rd)); lo = vmin(lo, q.p - V3(r, r, r)); hi = vmax(hi, q.p + V3(r, r, r)); } for (size_t i = 0; i + 1 < n.size(); i++) { V3 d = n[i + 1].p - n[i].p; ax.push_back(d); inv.push_back(1 / std::max(1e-12f, dot(d, d))); } c = (lo + hi) * .5f; R = len(hi - lo) * .5f; }
    // returns about the distance; m: 0 on the line, 1 on the surface; a: the strength there
    float at(V3 x, float &m, float &a) const {
        float best = 1e9f; m = 1e9f; a = 0;
        size_t N = n.size() > 1 ? n.size() - 1 : 1;
        for (size_t i = 0; i < N; i++) {
            const Knot &A = n[i], &B = n.size() > 1 ? n[i + 1] : n[i]; float t = 0; V3 q = x - A.p;
            if (n.size() > 1) { t = clampf(dot(q, ax[i]) * inv[i], 0, 1); q = x - (A.p + ax[i] * t); }
            float rs = mixf(A.rs, B.rs, t), ru = mixf(A.ru, B.ru, t), rd = mixf(A.rd, B.rd, t), big = std::max(rs, std::max(ru, rd)), l2 = dot(q, q);
            float reach = best + big; if (best < 1e8f && (reach < 0 || l2 > reach * reach)) continue;
            V3 s = mix(A.s, B.s, t), u = mix(A.u, B.u, t), w = cross(s, u); float ls = dot(q, s), lu = dot(q, u), lw = dot(q, w); if ((t <= 0 && i > 0) || (t >= 1 && i + 1 < N)) { float a2 = ls * ls + lu * lu, g = std::sqrt((a2 + lw * lw) / std::max(a2, 1e-12f)); if (g < 3) { ls *= g; lu *= g; lw = 0; } } float rb = lu > 0 ? ru : rd, rc = std::min(rs, std::min(ru, rd)), e = mixf(A.e, B.e, t);
            float X = ls / rs, Y = lu / rb, Z = lw / rc, k0, k1;
            if (op == 'U' || op == 'S') {
                if (e > 2.05f || e < 1.95f) { float ax_ = std::pow(std::fabs(X) + 1e-9f, e), ay = std::pow(std::fabs(Y) + 1e-9f, e), az = Z * Z; float in = std::pow(ax_ + ay, 2 / e); k0 = std::sqrt(in + az); float g = std::pow(ax_ + ay, 2 / e - 1); float dx = g * ax_ / (std::fabs(X) + 1e-9f) / rs, dy = g * ay / (std::fabs(Y) + 1e-9f) / rb, dz = Z / rc; k1 = std::sqrt(dx * dx + dy * dy + dz * dz) / std::max(k0, 1e-6f); }
                else { k0 = std::sqrt(X * X + Y * Y + Z * Z); float dx = X / rs, dy = Y / rb, dz = Z / rc; k1 = std::sqrt(dx * dx + dy * dy + dz * dz) / std::max(k0, 1e-6f); }
            } else { k0 = std::sqrt(X * X + Y * Y + Z * Z); float dx = X / rs, dy = Y / rb, dz = Z / rc; k1 = std::sqrt(dx * dx + dy * dy + dz * dz) / std::max(k0, 1e-6f); }
            float d = k0 < .05f ? (k0 - 1) * rc : (k0 - 1) / std::max(k1, 1e-6f); if (d < best) { best = d; m = k0; a = e; }
        }
        return best;
    }
};
static inline float smin(float a, float b, float k) { if (k <= 0) return std::min(a, b); float h = std::max(k - std::fabs(a - b), 0.f) / k; return std::min(a, b) - h * h * k * .25f; }

// a finished net as a solid: how far a place lies from it, < 0 inside
struct Solid {
    std::vector<V3> P, fn, vn, A, en; std::vector<I3> F; float g = .12f; V3 lo; int nx, ny, nz; std::vector<std::vector<int>> c;
    void build(const std::vector<V3> &p, const std::vector<I3> &f, V3 a, V3 b) {
        P = p; F.clear(); for (auto &t : f) { V3 l = vmin(p[t.a], vmin(p[t.b], p[t.c])), h = vmax(p[t.a], vmax(p[t.b], p[t.c])); if (h.x < a.x || h.y < a.y || h.z < a.z || l.x > b.x || l.y > b.y || l.z > b.z) continue; V3 n = cross(p[t.b] - p[t.a], p[t.c] - p[t.a]); if (dot(n, n) < 1e-16f) continue; F.push_back(t); }
        vn.assign(P.size(), V3()); fn.resize(F.size()); en.assign(F.size() * 3, V3()); std::map<std::pair<int, int>, V3> e;
        for (size_t i = 0; i < F.size(); i++) { I3 t = F[i]; V3 n = fn[i] = norm(cross(P[t.b] - P[t.a], P[t.c] - P[t.a])); for (int k = 0; k < 3; k++) { V3 u = norm(P[t[(k + 1) % 3]] - P[t[k]]), v = norm(P[t[(k + 2) % 3]] - P[t[k]]); vn[t[k]] += n * std::acos(clampf(dot(u, v), -1, 1)); e[std::minmax(t[k], t[(k + 1) % 3])] += n; } }
        for (size_t i = 0; i < F.size(); i++) for (int k = 0; k < 3; k++) en[i * 3 + k] = e[std::minmax(F[i][k], F[i][(k + 1) % 3])];
        lo = a; nx = (int)std::ceil((b.x - a.x) / g) + 1; ny = (int)std::ceil((b.y - a.y) / g) + 1; nz = (int)std::ceil((b.z - a.z) / g) + 1; c.assign((size_t)nx * ny * nz, {});
        for (size_t i = 0; i < F.size(); i++) { V3 l = vmin(P[F[i].a], vmin(P[F[i].b], P[F[i].c])) - lo, h = vmax(P[F[i].a], vmax(P[F[i].b], P[F[i].c])) - lo; for (int z = std::max(0, (int)(l.z / g)); z <= std::min(nz - 1, (int)(h.z / g)); z++) for (int y = std::max(0, (int)(l.y / g)); y <= std::min(ny - 1, (int)(h.y / g)); y++) for (int x = std::max(0, (int)(l.x / g)); x <= std::min(nx - 1, (int)(h.x / g)); x++) c[((size_t)z * ny + y) * nx + x].push_back((int)i); }
    }
    float at(V3 p) const {
        V3 q = p - lo; int X = std::min(nx - 1, std::max(0, (int)(q.x / g))), Y = std::min(ny - 1, std::max(0, (int)(q.y / g))), Z = std::min(nz - 1, std::max(0, (int)(q.z / g))); float best = 1e9f, sg = 1; 
        for (int r = 0; r < 60; r++) {
            if (r && (r - 1) * g > best) break;
            for (int z = std::max(0, Z - r); z <= std::min(nz - 1, Z + r); z++) for (int y = std::max(0, Y - r); y <= std::min(ny - 1, Y + r); y++) { bool full = std::abs(z - Z) == r || std::abs(y - Y) == r; for (int x = X - r; x <= X + r; x += (full || r == 0) ? 1 : 2 * r) { if (x < 0 || x >= nx) continue; for (int i : c[((size_t)z * ny + y) * nx + x]) one(p, i, best, sg); } }
        }
        return best * sg;
    }
    void one(V3 p, int i, float &best, float &sg) const {                              // nearest place of a triangle, and which side: by the direction of the face, the edge or the corner that is nearest
        V3 a = P[F[i].a], b = P[F[i].b], d = P[F[i].c], ab = b - a, ac = d - a, ap = p - a, n = fn[i]; V3 q, m; float d1 = dot(ab, ap), d2 = dot(ac, ap); auto put = [&](V3 x, V3 y) { q = x; m = y; };
        V3 bp = p - b, cp = p - d; float d3 = dot(ab, bp), d4 = dot(ac, bp), d5 = dot(ab, cp), d6 = dot(ac, cp), vc = d1 * d4 - d3 * d2, vb = d5 * d2 - d1 * d6, va = d3 * d6 - d5 * d4;
        if (d1 <= 0 && d2 <= 0) put(a, vn[F[i].a]); else if (d3 >= 0 && d4 <= d3) put(b, vn[F[i].b]); else if (d6 >= 0 && d5 <= d6) put(d, vn[F[i].c]); else if (vc <= 0 && d1 >= 0 && d3 <= 0) put(a + ab * (d1 / (d1 - d3)), en[i * 3]); else if (vb <= 0 && d2 >= 0 && d6 <= 0) put(a + ac * (d2 / (d2 - d6)), en[i * 3 + 2]); else if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) put(b + (d - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6))), en[i * 3 + 1]); else { float k = 1 / (va + vb + vc); put(a + ab * (vb * k) + ac * (vc * k), n); }
        float l = len(p - q); if (l < best) { best = l; sg = dot(p - q, m) < 0 ? -1.f : 1.f; }
    }
};

struct Clay {
    std::vector<Stroke> s; V3 lo, hi; const Solid *old = nullptr;                       // old: a body the clay runs over into, before the hips and behind the root of the tail
    static float fresh(V3 x) { return std::max(smooth(-.10f, -.80f, x.z) * smooth(-5.66f, -5.06f, x.z), smooth(2.45f, 2.05f, x.y) * smooth(.2f, -.1f, x.z)); }      // 1: clay alone, 0: the old body alone
    void read(const std::string &path) {
        std::ifstream f(path); if (!f) { fprintf(stderr, "cannot read %s\n", path.c_str()); exit(2); } std::string op; lo = V3(1e9f, 1e9f, 1e9f); hi = V3(-1e9f, -1e9f, -1e9f);
        while (f >> op) { Stroke q; q.op = op[0]; q.one = op.size() > 1 && op[1] == '1'; int c; f >> q.k >> q.amp >> q.label >> c; for (int i = 0; i < c; i++) { Knot n; f >> n.p.x >> n.p.y >> n.p.z >> n.s.x >> n.s.y >> n.s.z >> n.u.x >> n.u.y >> n.u.z >> n.rs >> n.ru >> n.rd >> n.e; q.n.push_back(n); } if (c) { q.ready(); if (q.op == 'U') { lo = vmin(lo, q.lo); hi = vmax(hi, q.hi); } } s.push_back(q); }
    }
    std::vector<int> all() const { std::vector<int> a(s.size()); for (size_t i = 0; i < a.size(); i++) a[i] = (int)i; return a; }
    // the strokes that matter within R of c
    void near(V3 c, float R, const std::vector<int> &from, std::vector<int> &out) const {
        out.clear(); V3 x(std::fabs(c.x), c.y, c.z);
        for (int i : from) { const Stroke &q = s[i]; if (q.n.empty()) { out.push_back(i); continue; } V3 p = q.one ? c : x; float room = R * 2.2f + ((q.op == 'U' || q.op == 'S') ? q.k * 1.4f + .05f : .02f); V3 o = vmax(vmax(q.lo - p, p - q.hi), V3(0, 0, 0)); if (dot(o, o) > room * room) continue; float m, a; if (q.at(p, m, a) < room) out.push_back(i); }
    }
    float eval(V3 c, const std::vector<int> &act, float *mask = nullptr) const { if (!old) return clay(c, act, mask); float w = fresh(c); if (w >= .9999f) return clay(c, act, mask); float o = onto(c, act, old->at(V3(std::fabs(c.x), c.y, c.z))); return w <= .0001f ? o : mixf(o, clay(c, act, mask), w); }
    float onto(V3 c, const std::vector<int> &act, float d) const { V3 x(std::fabs(c.x), c.y, c.z); for (int i : act) if (s[i].label == 7) { const Stroke &q = s[i]; float m, a, e = q.at(x, m, a); if (q.op == 'U') d = smin(d, e, q.k); else if (q.op == 'S') d = -smin(-d, e, q.k); else if (m < 1) d -= q.amp * a * (q.op == 'B' ? (1 - m * m) * (1 - m * m) : (1 - m) * (1 - m) * (1 + 1.2f * m)); } return d; }      // label 7: laid onto the old body
    float clay(V3 c, const std::vector<int> &act, float *mask = nullptr) const {
        float st[8], sk[8]; int sp = 0; float d = 10; V3 x(std::fabs(c.x), c.y, c.z);
        for (int i : act) {
            const Stroke &q = s[i]; V3 p = q.one ? c : x;
            if (q.op == '(') { st[sp] = d; sk[sp++] = q.k; d = 10; continue; }
            if (q.op == ')') { --sp; d = smin(st[sp], d, sk[sp]); continue; }
            float m, a, e = q.at(p, m, a);
            if (q.op == 'U') d = smin(d, e, q.k); else if (q.op == 'S') d = -smin(-d, e, q.k);
            else if (m < 1) { float w = q.op == 'B' ? (1 - m * m) * (1 - m * m) : (1 - m) * (1 - m) * (1 + 1.2f * m); d -= q.amp * a * w; }
            if (mask && q.label >= 0) mask[q.label] = std::min(mask[q.label], e);
        }
        return d;
    }
    V3 grad(V3 p, const std::vector<int> &a, float h) const { float A = eval(p + V3(h, -h, -h), a), B = eval(p + V3(-h, -h, h), a), C = eval(p + V3(-h, h, -h), a), D = eval(p + V3(h, h, h), a); return V3(A - B - C + D, -A - B + C + D, -A + B - C + D) * (1 / (4 * h)); }
};

// strokes near a place, kept in cells so that single points are fast too
struct Near {
    const Clay &c; float cell; std::unordered_map<int64_t, std::vector<int>> m; std::mutex mu[64]; std::unordered_map<int64_t, std::shared_ptr<std::vector<int>>> part[64]; std::vector<int> every;
    Near(const Clay &k, float cs) : c(k), cell(cs) { every = k.all(); }
    static int64_t key(int x, int y, int z) { return ((int64_t)(x + 1048576) << 42) | ((int64_t)(y + 1048576) << 21) | (z + 1048576); }
    std::shared_ptr<std::vector<int>> get(V3 p) {
        int x = (int)std::floor(p.x / cell), y = (int)std::floor(p.y / cell), z = (int)std::floor(p.z / cell); int64_t k = key(x, y, z); int b = (int)(((uint64_t)k * 0x9e3779b97f4a7c15ull) >> 58);
        { std::lock_guard<std::mutex> g(mu[b]); auto i = part[b].find(k); if (i != part[b].end()) return i->second; }
        auto v = std::make_shared<std::vector<int>>(); c.near(V3((x + .5f) * cell, (y + .5f) * cell, (z + .5f) * cell), cell * .9f + .05f, every, *v); std::lock_guard<std::mutex> g(mu[b]); return part[b].emplace(k, v).first->second;
    }
};

// clay -> triangles: one point in every cell that the surface goes through. half: only x >= 0, the rim lies on x = 0
static inline Mesh skin(const Clay &c, float h, bool half, V3 lo, V3 hi) {
    const int B = 16; lo = lo - V3(3 * h, 3 * h, 3 * h); hi = hi + V3(3 * h, 3 * h, 3 * h); if (half) lo.x = 0; int bx = (int)std::ceil((hi.x - lo.x) / h / B), by = (int)std::ceil((hi.y - lo.y) / h / B), bz = (int)std::ceil((hi.z - lo.z) / h / B);
    struct Block { std::vector<float> d; std::vector<int> v; }; std::vector<std::unique_ptr<Block>> bl((size_t)bx * by * bz); auto all = c.all(); std::vector<std::vector<int>> top; const int S = 4; int tx = (bx + S - 1) / S, ty = (by + S - 1) / S, tz = (bz + S - 1) / S; top.resize((size_t)tx * ty * tz);
    par((int64_t)top.size(), [&](int64_t i) { int x = i % tx, y = i / tx % ty, z = (int)(i / tx / ty); float e = h * B * S; V3 m = lo + V3((x + .5f) * e, (y + .5f) * e, (z + .5f) * e); c.near(m, e * .87f, all, top[i]); }, 1);
    const int E = B + 1;
    par((int64_t)bl.size(), [&](int64_t i) {
        int x = i % bx, y = i / bx % by, z = (int)(i / bx / by); auto &T = top[(size_t)(z / S) * ty * tx + (y / S) * tx + x / S]; if (T.empty() && !c.old) return; V3 o = lo + V3(x * h * B, y * h * B, z * h * B), m = o + V3(h * B * .5f, h * B * .5f, h * B * .5f); std::vector<int> a; c.near(m, h * B * .87f, T, a); bool any = false; for (int q : a) any |= c.s[q].op == 'U'; if (!any && !(c.old && Clay::fresh(m) < .999f)) return;
        if (std::fabs(c.eval(m, a)) > h * B * 2.4f + .12f) return; auto b = std::make_unique<Block>(); b->d.resize(E * E * E); bool pos = false, neg = false;
        for (int k = 0; k < E; k++) for (int j = 0; j < E; j++) for (int l = 0; l < E; l++) { float d = c.eval(o + V3(l * h, j * h, k * h), a); b->d[(k * E + j) * E + l] = d; (d < 0 ? neg : pos) = true; } if (pos && neg) { b->v.assign(B * B * B, -1); bl[i] = std::move(b); } }, 1);
    Mesh M; auto D = [&](const Block &b, int x, int y, int z) { return b.d[(z * E + y) * E + x]; };
    for (size_t i = 0; i < bl.size(); i++) if (bl[i]) { Block &b = *bl[i]; int x0 = i % bx, y0 = i / bx % by, z0 = (int)(i / bx / by);
        for (int z = 0; z < B; z++) for (int y = 0; y < B; y++) for (int x = 0; x < B; x++) { float v[8]; int s = 0; for (int q = 0; q < 8; q++) { v[q] = D(b, x + (q & 1), y + (q >> 1 & 1), z + (q >> 2)); s += v[q] < 0; } if (s == 0 || s == 8) continue; V3 p; int k = 0;
            for (int q = 0; q < 8; q++) for (int ax = 0; ax < 3; ax++) if (!(q >> ax & 1)) { int r = q | 1 << ax; if ((v[q] < 0) != (v[r] < 0)) { float t = v[q] / (v[q] - v[r]); V3 w((float)(q & 1), (float)(q >> 1 & 1), (float)(q >> 2)); w[ax] += t; p += w; k++; } }
            p = p * (1.f / k); b.v[(z * B + y) * B + x] = (int)M.P.size(); M.P.push_back(lo + V3((x0 * B + x + p.x) * h, (y0 * B + y + p.y) * h, (z0 * B + z + p.z) * h)); } }
    auto id = [&](int x, int y, int z) -> int { if (x < 0 || y < 0 || z < 0) return -1; int X = x / B, Y = y / B, Z = z / B; if (X >= bx || Y >= by || Z >= bz) return -1; auto &b = bl[((size_t)Z * by + Y) * bx + X]; return b ? b->v[((z % B) * B + y % B) * B + x % B] : -1; };
    for (size_t i = 0; i < bl.size(); i++) if (bl[i]) { Block &b = *bl[i]; int x0 = (int)(i % bx) * B, y0 = (int)(i / bx % by) * B, z0 = (int)(i / bx / by) * B;
        for (int z = 0; z < B; z++) for (int y = 0; y < B; y++) for (int x = 0; x < B; x++) { bool in = D(b, x, y, z) < 0; for (int ax = 0; ax < 3; ax++) { bool on = D(b, x + (ax == 0), y + (ax == 1), z + (ax == 2)) < 0; if (in == on) continue; int X = x0 + x, Y = y0 + y, Z = z0 + z, q[4];
            if (ax == 0) { q[0] = id(X, Y - 1, Z - 1); q[1] = id(X, Y, Z - 1); q[2] = id(X, Y, Z); q[3] = id(X, Y - 1, Z); } else if (ax == 1) { q[0] = id(X - 1, Y, Z - 1); q[1] = id(X - 1, Y, Z); q[2] = id(X, Y, Z); q[3] = id(X, Y, Z - 1); } else { q[0] = id(X - 1, Y - 1, Z); q[1] = id(X, Y - 1, Z); q[2] = id(X, Y, Z); q[3] = id(X - 1, Y, Z); }
            if (q[0] < 0 || q[1] < 0 || q[2] < 0 || q[3] < 0) continue; if (!in) std::swap(q[1], q[3]); if (len(M.P[q[0]] - M.P[q[2]]) < len(M.P[q[1]] - M.P[q[3]])) { M.F.push_back({q[0], q[1], q[2]}); M.F.push_back({q[0], q[2], q[3]}); } else { M.F.push_back({q[0], q[1], q[3]}); M.F.push_back({q[1], q[2], q[3]}); } } } }
    Near nr(c, .25f); par((int64_t)M.P.size(), [&](int64_t i) { auto a = nr.get(M.P[i]); for (int k = 0; k < 3; k++) { V3 g = c.grad(M.P[i], *a, h * .3f); float d = c.eval(M.P[i], *a), l = dot(g, g); V3 st = g * (clampf(d, -h, h) / std::max(.2f, l)); M.P[i] = M.P[i] - st; } }); normals(M); return M;
}
