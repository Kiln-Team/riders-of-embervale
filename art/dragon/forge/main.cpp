// The dragon's own sculpting tool. Built and run on the Mac by art/dragon/job.sh.
#include "clay.h"
#include "look.h"
#include "remesh.h"
#include "scales.h"
#include "weights.h"
#include "bakery.h"
#include "relief.h"
int main(int n, char **a) {
    std::vector<std::string> v(a + 1, a + n); if (v.empty()) return 1; auto num = [&](size_t i) { return (float)atof(v.at(i).c_str()); };
    if (v[0] == "skin") {                                                                // skin <clay.txt> <out> <cell metres> <half 0|1> [box low, high]
        Clay c; c.read(v[1]); V3 lo = c.lo, hi = c.hi; if (v.size() > 10) { lo = V3(num(5), num(6), num(7)); hi = V3(num(8), num(9), num(10)); } Mesh m = skin(c, num(3), v[4] == "1", lo, hi); save(v[2] + ".P.npy", m.P); save(v[2] + ".F.npy", m.F); printf("SKIN %s %zu points %zu triangles\n", v[2].c_str(), m.P.size(), m.F.size());
    } else if (v[0] == "hind") {                                                         // hind <clay.txt> <old> <out> <cell>: the new hind part (hind.py), running over into the old body; one side
        Clay c; c.read(v[1]); Solid o; o.build(loadv3(v[2] + ".P.npy"), loadi3(v[2] + ".F.npy"), V3(-.4f, .5f, -7.f), V3(4.9f, 6.6f, 4.f)); c.old = &o; Mesh m = skin(c, num(4), true, V3(0, .55f, -5.75f), V3(4.1f, 5.9f, 3.0f)); save(v[3] + ".P.npy", m.P); save(v[3] + ".F.npy", m.F); save(v[3] + ".N.npy", m.N); printf("HIND %zu points %zu triangles\n", m.P.size(), m.F.size());
    } else if (v[0] == "remesh") {                                                       // remesh <clay.txt> <in> <sizes.txt> <out> <rounds>
        Clay c; c.read(v[1]); Mesh m; m.P = loadv3(v[2] + ".P.npy"); m.F = loadi3(v[2] + ".F.npy"); normals(m); Remesh r; r.run(c, m, v[3], (int)num(5)); Mesh o = r.out(); save(v[4] + ".P.npy", o.P); save(v[4] + ".F.npy", o.F); save(v[4] + ".N.npy", o.N); printf("REMESH %s %zu -> %zu points %zu triangles (one side)\n", v[4].c_str(), m.P.size(), o.P.size(), o.F.size());
    } else if (v[0] == "sow") { Skin k; k.load(v[1], v[2], v[3]); k.sow(v[4], v[5], (uint32_t)num(6));   // sow <net> <data> <clay.txt> <plates.npy> <seeds.npy> <number>
    } else if (v[0] == "sculpt") { Skin k; k.load(v[1], v[2], v[3]); k.seeds(v[4]); if (v.size() > 13) { k.sj = loadnpy<int>(v[1] + ".joints.npy").v; k.sw = loadnpy<float>(v[1] + ".weights.npy").v; k.pm = loadnpy<float>(v[13]).v; } k.sculpt(v[5], num(6), V3(num(7), num(8), num(9)), V3(num(10), num(11), num(12)));   // sculpt <net> <data> <clay.txt> <seeds.npy> <out> <step> <box low, high>
    } else if (v[0] == "labels") { Clay c; c.read(v[1]); labels(c, loadv3(v[2]), v[3], 12);             // labels <clay.txt> <P.npy> <out.npy>
    } else if (v[0] == "around") { Clay c; c.read(v[1]); std::vector<float> R; for (size_t i = 5; i < v.size(); i++) R.push_back(num(i)); around(c, loadv3(v[2]), loadv3(v[3]), R, v[4]);   // around <clay.txt> <P.npy> <N.npy> <out.npy> <length> ...
    } else if (v[0] == "warm") { Mesh m; m.P = loadv3(v[1] + ".P.npy"); m.F = loadi3(v[1] + ".F.npy"); auto w = loadnpy<float>(v[2]), t = loadnpy<float>(v[3]); warm(m, w.v, (int)w.cols(), t.v, (int)num(5)); save<float>(v[4], w.v.data(), w.shape);   // warm <net> <weights.npy> <reach.npy> <out.npy> <rounds>
    } else if (v[0] == "relief") relief(v[1], v[2], v[3], (int)num(4), (int)num(5), v[6]);              // relief <net> <fine sculpt> <plain forms> <which picture> <its size> <out>
    else if (v[0] == "open") openly(loadv3(v[1]), loadv3(v[2]), loadi3(v[3]), loadnpy<float>(v[4]).v, (int)num(5), num(6), v[7]);
    else if (v[0] == "look") look(v[1]);
    else if (bakery(v)) {}
    else { fprintf(stderr, "no step %s\n", v[0].c_str()); return 1; }
}
