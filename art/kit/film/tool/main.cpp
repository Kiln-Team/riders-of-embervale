// The film animals' sculpting tool: the dragon's (art/dragon/forge), with a step of its own for every corner in the last step.
#include "clay.h"
#include "remesh.h"
#include "scales.h"
#include "weights.h"
int main(int n, char **a) {
    std::vector<std::string> v(a + 1, a + n); if (v.empty()) return 1; auto num = [&](size_t i) { return (float)atof(v.at(i).c_str()); };
    if (v[0] == "skin") {                                                                // skin <clay.txt> <out> <cell metres> <half 0|1> [box low, high]
        Clay c; c.read(v[1]); V3 lo = c.lo, hi = c.hi; if (v.size() > 10) { lo = V3(num(5), num(6), num(7)); hi = V3(num(8), num(9), num(10)); } Mesh m = skin(c, num(3), v[4] == "1", lo, hi); save(v[2] + ".P.npy", m.P); save(v[2] + ".F.npy", m.F); save(v[2] + ".N.npy", m.N); printf("SKIN %s %zu points %zu triangles\n", v[2].c_str(), m.P.size(), m.F.size());
    } else if (v[0] == "remesh") {                                                       // remesh <clay.txt> <in> <sizes.txt> <out> <rounds>
        Clay c; c.read(v[1]); Mesh m; m.P = loadv3(v[2] + ".P.npy"); m.F = loadi3(v[2] + ".F.npy"); normals(m); Remesh r; r.run(c, m, v[3], (int)num(5)); Mesh o = r.out(); save(v[4] + ".P.npy", o.P); save(v[4] + ".F.npy", o.F); save(v[4] + ".N.npy", o.N); printf("REMESH %s %zu -> %zu points %zu triangles (one side)\n", v[4].c_str(), m.P.size(), o.P.size(), o.F.size());
    } else if (v[0] == "sow") { Skin k; k.load(v[1], v[2], v[3]); k.sow(v[4], v[5], (uint32_t)num(6));   // sow <net> <data> <clay.txt> <plates.npy> <seeds.npy> <number>
    } else if (v[0] == "sculpt") { Skin k; k.load(v[1], v[2], v[3]); k.seeds(v[4]); k.sculpt(v[5], loadnpy<float>(v[6]).v, V3(num(7), num(8), num(9)), V3(num(10), num(11), num(12)));   // sculpt <net> <data> <clay.txt> <seeds.npy> <out> <step.npy> <box low, high>
    } else if (v[0] == "labels") { Clay c; c.read(v[1]); labels(c, loadv3(v[2]), v[3], 12);             // labels <clay.txt> <P.npy> <out.npy>
    } else if (v[0] == "around") { Clay c; c.read(v[1]); std::vector<float> R; for (size_t i = 5; i < v.size(); i++) R.push_back(num(i)); around(c, loadv3(v[2]), loadv3(v[3]), R, v[4]);   // around <clay.txt> <P.npy> <N.npy> <out.npy> <length> ...
    } else { fprintf(stderr, "no step %s\n", v[0].c_str()); return 1; }
}
