// heal.h: mends the raw skin where two sheets touch: the spot is cut out on both and each hole is closed again. Afterwards every edge has two sides (one on the middle plane) and small tunnels are gone.
#pragma once
#include "core.h"

struct Heal {
    std::vector<V3> &P; std::vector<I3> &F; Heal(std::vector<V3> &p, std::vector<I3> &f) : P(p), F(f) {}
    static int64_t key(int a, int b) { return (int64_t)std::min(a, b) << 32 | (uint32_t)std::max(a, b); }
    std::vector<std::vector<int>> around() const { std::vector<std::vector<int>> v(P.size()); for (size_t f = 0; f < F.size(); f++) for (int i = 0; i < 3; i++) v[F[f][i]].push_back((int)f); return v; }
    // corners at which the skin is not one sheet: an edge with three sides, or two fans that only meet in a point
    std::vector<int> bad(const std::vector<std::vector<int>> &vf) const {
        std::vector<uint8_t> b(P.size(), 0); par((int64_t)P.size(), [&](int64_t v) { auto &fs = vf[v]; if (fs.empty()) return; int m = (int)fs.size(); std::vector<int> up(m); for (int i = 0; i < m; i++) up[i] = i; auto top = [&](int a) { while (up[a] != a) a = up[a]; return a; }; for (int i = 0; i < m; i++) for (int k = 0; k < 3; k++) { int w = F[fs[i]][k]; if (w == v) continue; int n = 0; for (int j = 0; j < m; j++) if (F[fs[j]].a == w || F[fs[j]].b == w || F[fs[j]].c == w) { n++; up[top(i)] = top(j); } if (n > 2) b[v] = 1; } int c = 0; for (int i = 0; i < m; i++) c += top(i) == i; if (c > 1) b[v] = 1; });
        std::vector<int> r; for (size_t i = 0; i < b.size(); i++) if (b[i]) r.push_back((int)i); return r;
    }
    void largest() { std::vector<int> up(P.size()); for (size_t i = 0; i < up.size(); i++) up[i] = (int)i; auto top = [&](int x) { while (up[x] != x) x = up[x] = up[up[x]]; return x; }; for (auto &f : F) { up[top(f.a)] = top(f.b); up[top(f.b)] = top(f.c); } std::unordered_map<int, int> c; for (auto &f : F) c[top(f.a)]++; int b = -1, n = 0; for (auto &k : c) if (k.second > n) n = k.second, b = k.first; std::vector<I3> G; for (auto &f : F) if (top(f.a) == b) G.push_back(f); if (c.size() > 1) printf("HEAL %zu loose pieces left out, %zu triangles\n", c.size() - 1, F.size() - G.size()); F.swap(G); }
    void say(const char *w) const { std::unordered_map<int64_t, int> e; std::unordered_set<int> v; for (auto &f : F) for (int i = 0; i < 3; i++) { e[key(f[i], f[(i + 1) % 3])]++; v.insert(f[i]); } int one = 0, odd = 0, off = 0; for (auto &q : e) { one += q.second == 1; odd += q.second > 2; if (q.second == 1) off += std::max(P[(int)(q.first >> 32)].x, P[(int)(uint32_t)q.first].x) > 1e-4f; } printf("HEAL %s: %zu triangles, euler %lld (1 is a whole half), open edges %d, off the middle %d, odd %d\n", w, F.size(), (long long)v.size() - (long long)e.size() + (long long)F.size(), one, off, odd); }
    int close() {                                                                        // fans over the holes; notches in the rim are closed along the middle plane
        std::unordered_map<int64_t, int> e; for (auto &f : F) for (int i = 0; i < 3; i++) e[key(f[i], f[(i + 1) % 3])]++; std::unordered_map<int, int> nx; for (auto &f : F) for (int i = 0; i < 3; i++) if (e[key(f[i], f[(i + 1) % 3])] == 1) nx[f[i]] = f[(i + 1) % 3]; std::unordered_set<int> seen; std::vector<int> st; for (auto &q : nx) st.push_back(q.first); std::sort(st.begin(), st.end()); int done = 0;
        for (int s : st) { if (seen.count(s)) continue; std::vector<int> l; int a = s; while (!seen.count(a)) { seen.insert(a); l.push_back(a); auto t = nx.find(a); if (t == nx.end()) break; a = t->second; } int n = (int)l.size(); if (n < 3) continue; float per = 0; int mid = -1, off = 0; for (int i = 0; i < n; i++) { per += len(P[l[i]] - P[l[(i + 1) % n]]); if (P[l[i]].x < 1e-4f) mid = i; else off++; }
            auto fan = [&](const std::vector<int> &q, bool ring, bool plane) { V3 c; for (int v : q) c += P[v]; c = c * (1.f / q.size()); if (plane) c.x = 0; int o = (int)P.size(); P.push_back(c); for (size_t i = 0; i + (ring ? 0 : 1) < q.size(); i++) F.push_back({q[(i + 1) % q.size()], q[i], o}); done++; };
            if (mid < 0) { fan(l, true, false); continue; } if (!off) { if (per < .6f) fan(l, true, true); continue; }
            std::vector<int> run; for (int i = 0; i <= n; i++) { int v = l[(mid + i) % n]; if (P[v].x < 1e-4f) { if (run.size() > 1) { run.push_back(v); fan(run, false, true); } run.assign(1, v); } else run.push_back(v); } }
        return done;
    }
    void run() {
        { std::unordered_map<int64_t, int> e; for (auto &f : F) for (int i = 0; i < 3; i++) e[key(f[i], f[(i + 1) % 3])]++; for (auto &q : e) if (q.second == 1) for (int v : {(int)(q.first >> 32), (int)(uint32_t)q.first}) if (P[v].x < .02f) P[v].x = 0; }   // the rim lies on the middle plane
        say("before"); std::unordered_set<int> sp; for (int r = 0; r < 12; r++) {
            for (int k = 0; k < 20; k++) { auto vf = around(); auto b = bad(vf); if (b.empty()) break; if (!k) for (int v : b) if (sp.size() < 4000) sp.insert(v); std::vector<uint8_t> z(P.size(), 0), cut(F.size(), 0); for (int v : b) z[v] = 1; for (int g = 0; g < (k ? 0 : 2 + r / 3); g++) { auto y = z; for (size_t f = 0; f < F.size(); f++) if (z[F[f].a] || z[F[f].b] || z[F[f].c]) y[F[f].a] = y[F[f].b] = y[F[f].c] = 1; z.swap(y); } std::vector<I3> G; for (auto &f : F) if (!(z[f.a] || z[f.b] || z[f.c])) G.push_back(f); F.swap(G); }
            largest(); int c = close(); auto vf = around(); auto b = bad(vf); if (b.empty()) { say(c ? "mended" : "sound"); break; } if (r == 11) say("NOT SOUND"); }
        if (!sp.empty()) { std::map<std::array<int, 3>, int> w; for (int v : sp) w[{(int)std::floor(P[v].x * 4), (int)std::floor(P[v].y * 4), (int)std::floor(P[v].z * 4)}]++; int n = 0; for (auto &q : w) if (n++ < 40) printf("HEAL touched near %.2f %.2f %.2f, %d corners\n", q.first[0] * .25f + .125f, q.first[1] * .25f + .125f, q.first[2] * .25f + .125f, q.second); }
    }
};
