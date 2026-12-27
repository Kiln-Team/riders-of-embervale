// look.h: quick pictures in plain clay while shaping, drawn on the processor. The finished pictures come from Blender.
// look <list>: lines "scene", "mesh P.npy F.npy r g b kind [C.npy]" (kind 1: skin that lets light through), "cam out.npy w h  eye  at  degrees mode rays" (mode clay, black)
#pragma once
#include "core.h"
struct Piece { int f0, f1; V3 c; int kind; std::vector<V3> col; int v0; };
static inline void look(const std::string &list) {
    std::ifstream in(list); std::string line; std::vector<V3> P, N; std::vector<I3> F; std::vector<Piece> pc; Bvh b; bool built = false; const V3 sun = norm(V3(-.55f, .72f, .52f));
    while (std::getline(in, line)) {
        std::istringstream s(line); std::string w; if (!(s >> w)) continue;
        if (w == "scene") { P.clear(); N.clear(); F.clear(); pc.clear(); built = false; }
        else if (w == "mesh" || w == "pair") { std::string p, f, k; Piece q; s >> p >> f >> q.c.x >> q.c.y >> q.c.z >> q.kind; Mesh m; m.P = loadv3(p); m.F = loadi3(f); if (w == "pair") { int n = (int)m.P.size(), k = (int)m.F.size(); for (int i = 0; i < n; i++) m.P.push_back(V3(-m.P[i].x, m.P[i].y, m.P[i].z)); for (int i = 0; i < k; i++) m.F.push_back({m.F[i].a + n, m.F[i].c + n, m.F[i].b + n}); } normals(m); q.v0 = (int)P.size(); q.f0 = (int)F.size(); if (s >> k) q.col = loadv3(k); P.insert(P.end(), m.P.begin(), m.P.end()); N.insert(N.end(), m.N.begin(), m.N.end()); for (auto t : m.F) F.push_back({t.a + q.v0, t.b + q.v0, t.c + q.v0}); q.f1 = (int)F.size(); pc.push_back(q); built = false; }
        else if (w == "cam") {
            if (!built) { b.build(P, F); built = true; }
            std::string out, mode; int W, H, rays; V3 e, at; float fov; s >> out >> W >> H >> e.x >> e.y >> e.z >> at.x >> at.y >> at.z >> fov >> mode >> rays; bool black = mode == "black", under = e.y < 0; std::vector<uint8_t> img((size_t)W * H * 3);
            V3 d = norm(at - e), r = norm(cross(d, V3(0, 1, 0))), u = cross(r, d); float t = std::tan(fov * .0087266f); int AA = black ? 3 : 2;
            par(H, [&](int64_t y) { for (int x = 0; x < W; x++) { V3 sum; for (int a = 0; a < AA * AA; a++) { Rng g((uint32_t)(y * W + x) * 9u + a); float X = ((x + (a % AA + .5f) / AA) / W * 2 - 1) * t, Y = (1 - (y + (a / AA + .5f) / AA) / H * 2) * t * H / W; V3 dir = norm(d + r * X + u * Y); Hit h; V3 col;
                bool hit = b.ray(e, dir, h); float tg = !under && dir.y < 0 ? -e.y / dir.y : 1e30f; bool ground = tg < h.t;
                if (black) { col = hit && !ground ? V3(.012f, .012f, .014f) : V3(.86f, .86f, .84f); if (ground && !hit) col = V3(.80f, .80f, .78f); sum += col; continue; }
                V3 sky = mix(V3(.62f, .66f, .72f), V3(.30f, .38f, .50f), clampf(dir.y * 1.6f, 0, 1)); if (!hit && !ground) { sum += sky; continue; }
                V3 p, n, alb; int kind = 0; if (ground) { p = e + dir * tg; n = V3(0, 1, 0); alb = V3(.30f, .30f, .27f); }
                else { p = e + dir * h.t; I3 f = F[h.f]; n = norm(N[f.a] * (1 - h.u - h.v) + N[f.b] * h.u + N[f.c] * h.v); V3 fn = norm(cross(P[f.b] - P[f.a], P[f.c] - P[f.a])); for (auto &q : pc) if (h.f >= q.f0 && h.f < q.f1) { kind = q.kind; alb = q.c; if (!q.col.empty()) alb = q.col[f.a - q.v0] * (1 - h.u - h.v) + q.col[f.b - q.v0] * h.u + q.col[f.c - q.v0] * h.v; break; } if (dot(fn, dir) > 0) { fn = fn * -1; if (kind) n = n * -1; } if (dot(n, fn) < 0) n = fn; if (dot(n, dir) > 0) n = norm(n - dir * dot(n, dir)); }
                float eps = 2e-4f + 1e-4f * (ground ? tg : h.t); V3 o = p + n * eps; V3 L; float nl = dot(n, sun); V3 sd = norm(sun + V3(g() - .5f, g() - .5f, g() - .5f) * .05f);
                if (nl > 0) { Hit q; if (!b.ray(o, sd, q, true)) { L += V3(1.00f, .93f, .82f) * (2.3f * nl); V3 hv = norm(sun - dir); float sp = std::pow(std::max(0.f, dot(n, hv)), 40.f); L += V3(1, 1, 1) * (ground ? 0 : sp * .5f); } }
                else if (kind) { Hit q; if (!b.ray(p - n * eps, sd, q, true)) L += V3(1.4f, .62f, .34f) * (-nl * 1.0f); }
                int R = std::max(1, rays / (AA * AA)); V3 amb; for (int i = 0; i < R; i++) { V3 q = hemi(n, g(), g()); Hit z; z.t = 30; if (!b.ray(o, q, z, true)) amb += q.y > 0 || under ? mix(V3(.62f, .64f, .66f), V3(.42f, .52f, .68f), clampf(q.y, 0, 1)) : V3(.20f, .19f, .16f); else amb += V3(.05f, .05f, .05f); } L += amb * (1.0f / R);
                col = V3(alb.x * L.x, alb.y * L.y, alb.z * L.z); if (ground) { float f = smooth(25, 90, tg); col = mix(col, V3(.62f, .66f, .72f), f); } sum += col; }
                sum = sum * (1.f / (AA * AA)); for (int k = 0; k < 3; k++) { float c = sum[k]; if (!black) c = c * (2.51f * c + .03f) / (c * (2.43f * c + .59f) + .14f); img[(y * W + x) * 3 + k] = (uint8_t)clampf(std::pow(std::max(c, 0.f), 1 / 2.2f) * 255 + .5f, 0, 255); } } }, 4);
            save<uint8_t>(out, img.data(), {H, W, 3}); printf("SHOT %s\n", out.c_str());
        }
    }
}
