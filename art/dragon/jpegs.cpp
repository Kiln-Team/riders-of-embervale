// SPDX-License-Identifier: MIT
// jpegs <quality> <in.ppm> ...: writes each picture beside itself as .jpg and removes the .ppm. Plain baseline JPEG after ITU T.81, full colour; for machines that have a compiler and nothing else.
#include <cmath>
#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <string>
#include <vector>
typedef std::vector<uint8_t> Bytes;
static const uint8_t ZZ[64] = {0, 1, 8, 16, 9, 2, 3, 10, 17, 24, 32, 25, 18, 11, 4, 5, 12, 19, 26, 33, 40, 48, 41, 34, 27, 20, 13, 6, 7, 14, 21, 28, 35, 42, 49, 56, 57, 50, 43, 36, 29, 22, 15, 23, 30, 37, 44, 51, 58, 59, 52, 45, 38, 31, 39, 46, 53, 60, 61, 54, 47, 55, 62, 63};
static const uint8_t QL[64] = {16, 11, 10, 16, 24, 40, 51, 61, 12, 12, 14, 19, 26, 58, 60, 55, 14, 13, 16, 24, 40, 57, 69, 56, 14, 17, 22, 29, 51, 87, 80, 62, 18, 22, 37, 56, 68, 109, 103, 77, 24, 35, 55, 64, 81, 104, 113, 92, 49, 64, 78, 87, 103, 121, 120, 101, 72, 92, 95, 98, 112, 100, 103, 99};
static const uint8_t DCN[16] = {0, 1, 5, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0}, ACN[16] = {0, 2, 1, 3, 3, 2, 4, 3, 5, 5, 4, 4, 0, 0, 1, 0x7d};
static const uint8_t ACV[162] = {1, 2, 3, 0, 4, 17, 5, 18, 33, 49, 65, 6, 19, 81, 97, 7, 34, 113, 20, 50, 129, 145, 161, 8, 35, 66, 177, 193, 21, 82, 209, 240, 36, 51, 98, 114, 130, 9, 10, 22, 23, 24, 25, 26, 37, 38, 39, 40, 41, 42, 52, 53, 54, 55, 56, 57, 58, 67, 68, 69, 70, 71, 72, 73, 74, 83, 84, 85, 86, 87, 88, 89, 90, 99, 100, 101, 102, 103, 104, 105, 106, 115, 116, 117, 118, 119, 120, 121, 122, 131, 132, 133, 134, 135, 136, 137, 138, 146, 147, 148, 149, 150, 151, 152, 153, 154, 162, 163, 164, 165, 166, 167, 168, 169, 170, 178, 179, 180, 181, 182, 183, 184, 185, 186, 194, 195, 196, 197, 198, 199, 200, 201, 202, 210, 211, 212, 213, 214, 215, 216, 217, 218, 225, 226, 227, 228, 229, 230, 231, 232, 233, 234, 241, 242, 243, 244, 245, 246, 247, 248, 249, 250};
struct Code { uint16_t c = 0; uint8_t n = 0; };
static void codes(const uint8_t *count, const uint8_t *v, Code *t) { int c = 0, k = 0; for (int l = 1; l <= 16; l++, c <<= 1) for (int i = 0; i < count[l - 1]; i++) { t[v[k]].c = (uint16_t)c++; t[v[k++]].n = (uint8_t)l; } }
struct Bits { Bytes &o; uint32_t b = 0; int n = 0; void put(uint32_t v, int k) { for (int i = k - 1; i >= 0; i--) { b = b << 1 | (v >> i & 1); if (++n == 8) { o.push_back((uint8_t)b); if ((b & 255) == 255) o.push_back(0); b = 0; n = 0; } } } void end() { while (n) put(1, 1); } };
int main(int c, char **a) {
    int quality = atoi(a[1]), s = quality < 50 ? 5000 / quality : 200 - 2 * quality; uint8_t Q[64], dv[12]; Code D[256], A[256]; for (int i = 0; i < 64; i++) { int q = (QL[i] * s + 50) / 100; Q[i] = (uint8_t)(q < 1 ? 1 : q > 255 ? 255 : q); } for (int i = 0; i < 12; i++) dv[i] = (uint8_t)i;
    codes(DCN, dv, D); codes(ACN, ACV, A); float cs[8][8]; for (int u = 0; u < 8; u++) for (int x = 0; x < 8; x++) cs[u][x] = (float)(std::cos((2 * x + 1) * u * M_PI / 16) * (u ? .5 : .5 / std::sqrt(2.)));
    for (int f = 2; f < c; f++) {
        FILE *in = fopen(a[f], "rb"); int w, h; if (!in || fscanf(in, "P6 %d %d 255", &w, &h) != 2) return 2; fgetc(in); Bytes p((size_t)w * h * 3), o; if (fread(p.data(), 1, p.size(), in) != p.size()) return 2; fclose(in);
        auto two = [&](int v) { o.push_back((uint8_t)(v >> 8)); o.push_back((uint8_t)v); }; two(0xFFD8); two(0xFFE0); two(16); for (uint8_t v : {'J', 'F', 'I', 'F', '\0'}) o.push_back(v); two(0x0101); o.push_back(0); two(1); two(1); two(0); two(0xFFDB); two(67); o.push_back(0); for (int i = 0; i < 64; i++) o.push_back(Q[ZZ[i]]);
        two(0xFFC0); two(17); o.push_back(8); two(h); two(w); o.push_back(3); for (int i = 1; i < 4; i++) { o.push_back((uint8_t)i); o.push_back(0x11); o.push_back(0); }
        two(0xFFC4); two(31); o.push_back(0); o.insert(o.end(), DCN, DCN + 16); o.insert(o.end(), dv, dv + 12); two(0xFFC4); two(181); o.push_back(0x10); o.insert(o.end(), ACN, ACN + 16); o.insert(o.end(), ACV, ACV + 162);
        two(0xFFDA); two(12); o.push_back(3); for (int i = 1; i < 4; i++) { o.push_back((uint8_t)i); o.push_back(0); } o.push_back(0); o.push_back(63); o.push_back(0); Bits b{o}; int last[3] = {0, 0, 0};
        for (int y = 0; y < h; y += 8) for (int x = 0; x < w; x += 8) for (int k = 0; k < 3; k++) {
            float m[8][8], t[8][8]; for (int j = 0; j < 8; j++) for (int i = 0; i < 8; i++) { const uint8_t *q = &p[((size_t)std::min(y + j, h - 1) * w + std::min(x + i, w - 1)) * 3]; float R = q[0], G = q[1], B = q[2]; m[j][i] = k == 0 ? .299f * R + .587f * G + .114f * B - 128 : k == 1 ? -.168736f * R - .331264f * G + .5f * B : .5f * R - .418688f * G - .081312f * B; }
            for (int j = 0; j < 8; j++) for (int u = 0; u < 8; u++) { t[j][u] = 0; for (int i = 0; i < 8; i++) t[j][u] += m[j][i] * cs[u][i]; } int z[64]; for (int i = 0; i < 64; i++) { int v = ZZ[i] / 8, u = ZZ[i] % 8; float e = 0; for (int j = 0; j < 8; j++) e += t[j][u] * cs[v][j]; z[i] = (int)std::lround(e / Q[ZZ[i]]); }
            auto val = [&](int v, const Code *T, int run) { int g = std::abs(v), n = 0; while (g >> n) n++; const Code &q = T[run << 4 | n]; b.put(q.c, q.n); if (n) b.put((uint32_t)(v < 0 ? v + (1 << n) - 1 : v), n); };
            val(z[0] - last[k], D, 0); last[k] = z[0]; int e = 63; while (e && !z[e]) e--; int run = 0; for (int i = 1; i <= e; i++) if (!z[i]) run++; else { while (run > 15) { b.put(A[240].c, A[240].n); run -= 16; } val(z[i], A, run); run = 0; } if (e < 63) b.put(A[0].c, A[0].n);
        }
        b.end(); two(0xFFD9); std::string n = a[f]; n = n.substr(0, n.size() - 3) + "jpg"; FILE *g = fopen(n.c_str(), "wb"); if (!g) return 2; fwrite(o.data(), 1, o.size(), g); fclose(g); remove(a[f]);
    }
}
