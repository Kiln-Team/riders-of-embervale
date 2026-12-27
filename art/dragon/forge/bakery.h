// bakery.h: the steps from the sculpt to pictures
#pragma once
#include "bake.h"
#include "web.h"
#include "flat.h"
#include "horn.h"
static inline bool bakery(const std::vector<std::string> &v) {
    auto num = [&](size_t i) { return (float)atof(v.at(i).c_str()); };
    if (v[0] == "flat") { flat(v[1], v[2], v[3], v[4], v[5]); return true; }                                                                                  // flat <P> <F> <charts> <seams> <out.npy>
    if (v[0] == "raise") { Skin k; k.load(v[1], v[2], v[3]); k.seeds(v[4]); raise(k, v[5]); return true; }                                          // raise <net> <data> <clay> <seeds> <out.npy>
    if (v[0] == "shade") {                                                                // shade <net> <N.npy> <uv> <sheet> <which> <res> <rays> <far> <out> <other places, triangles> ...
        Mesh m; m.P = loadv3(v[1] + ".P.npy"); m.F = loadi3(v[1] + ".F.npy"); m.N = loadv3(v[2]); Flat fl; fl.load(v[3], v[4], (int)num(5), (int)num(6), m.F); std::vector<V3> P = m.P; std::vector<I3> F = m.F; for (size_t i = 10; i + 1 < v.size(); i += 2) { auto p = loadv3(v[i]); auto f = loadi3(v[i + 1]); int o = (int)P.size(); P.insert(P.end(), p.begin(), p.end()); for (auto t : f) F.push_back({t.a + o, t.b + o, t.c + o}); } Bvh b; b.build(P, F); shade(m, fl, b, (int)num(7), num(8), v[9]); return true; }
    if (v[0] == "bake") {                                                                 // bake <net> <data> <clay> <seeds> <uv> <sheet> <which> <res> <LN> <T> <paint> <around> <ao> <out>
        Skin k; k.load(v[1], v[2], v[3]); k.seeds(v[4]); Flat fl; fl.load(v[5], v[6], (int)num(7), (int)num(8), k.m.F); auto pf = loadnpy<float>(v[11]); auto ar = loadnpy<float>(v[12]), ao = loadnpy<float>(v[13]); bake(k, fl, loadv3(v[9]), loadnpy<float>(v[10]).v, pf.v, (int)pf.cols(), ar.v, ao.v, (int)ao.rows(), v[14]); return true; }
    if (v[0] == "web") {                                                                  // web <P> <F> <att> <uv> <res> <veins> <holes> <out>
        auto F = loadi3(v[2]); std::vector<int> one(F.size(), 0); save<int>(v[8] + "_one.npy", one.data(), {(int64_t)one.size()}); Flat fl; fl.load(v[4], v[8] + "_one.npy", 0, (int)num(5), F); Web w; w.load(v[6], v[7]); web(w, loadv3(v[1]), F, loadnpy<float>(v[3]).v, fl, v[8]); return true; }
    if (v[0] == "horn") { horns(loadnpy<float>(v[1]).v, (int)num(2), v[3]); return true; }                                                              // horn <rows> <res> <out>
    return false;
}
