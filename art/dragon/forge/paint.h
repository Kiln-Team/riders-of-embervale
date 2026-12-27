// paint.h: her colours, scale by scale: one dark main colour, bleached lighter below by the fog, sooty round the mouth. Two sets of tones: 0 basalt, 1 iron.
#pragma once
#include "scales.h"
enum { T_TIDE, T_SOFT, T_MOUTH, T_DEEP, T_LIP, T_EYE, T_DIRT, T_PALE, T_THROAT, T_SOOT, T_COUNT };
// height over the tide line (metres, > 0 dark), bare skin, inside of the mouth, depth of the throat, rim of the lips, round the eye, mud, more bleached, where rising fire shows through the throat, soot of its own breath
struct Look3 { V3 c; float rough = .6f, metal = 0, ao = 1, glow = 0, fire = 0; };
static inline V3 hex(uint32_t h) { auto f = [](float x) { x /= 255; return x <= .04045f ? x / 12.92f : std::pow((x + .055f) / 1.055f, 2.4f); }; return V3(f((float)(h >> 16 & 255)), f((float)(h >> 8 & 255)), f((float)(h & 255))); }
static inline V3 mul(V3 a, V3 b) { return {a.x * b.x, a.y * b.y, a.z * b.z}; }

struct Tones { V3 SLATE, BROWN, PETROL, RUST, OCHRE, BONE, ASH, SKIN, DARKSKIN; };
static const Tones TONE[2] = {{hex(0x3a3c3d), hex(0x453930), hex(0x2f3a38), hex(0x5f3d26), hex(0x6d6050), hex(0x847a6b), hex(0x67625a), hex(0x5f483d), hex(0x272220)}, {hex(0x4b352c), hex(0x5a3d2d), hex(0x372c2a), hex(0x6a3f24), hex(0x806344), hex(0x9d8968), hex(0x7b6a56), hex(0x68463b), hex(0x2b1e1b)}};

static inline Look3 paint(const Tones &c_, V3 p, V3 n0, V3 ns, const Skin::Pt &t, const float *q, const float *f, const float *ar, float ao, const Seed *s) {
    const V3 &SLATE = c_.SLATE, &BROWN = c_.BROWN, &PETROL = c_.PETROL, &RUST = c_.RUST, &OCHRE = c_.OCHRE, &BONE = c_.BONE, &ASH = c_.ASH, &SKIN = c_.SKIN, &DARKSKIN = c_.DARKSKIN; static const V3 GUM = hex(0x7a2f2c), PALATE = hex(0x93534a), GULLET = hex(0x2c0d0b), MUD = hex(0x4b3c2b), SCARP = hex(0xb08a7c), SCARD = hex(0x6f5a53);
    Look3 o; float r1 = t.rnd, r2 = std::fmod(t.rnd * 7.31f, 1.f), r3 = std::fmod(t.rnd * 23.7f, 1.f); float big = fbm(p * 1.3f, 4), mid = fbm(p * 5.1f + V3(3, 1, 7), 4), fine = fbm(p * 38.f, 3);
    float depth = std::max(.0005f, q[F_DEPTH] + q[F_LIFT] * .6f), rise = clampf((t.h - t.fold) / depth, -1.2f, 1.2f), groove = 1 - smooth(.0004f, .0030f + .10f * (s ? std::max(q[F_SIZE], .85f * std::min(s->r, s->a)) : q[F_SIZE]), t.edge); groove *= 1 - t.scar;
    // above the line, scale by scale
    float tide = f[T_TIDE] + .16f * big + .10f * mid + (r1 - .5f) * .17f, dark = smooth(-.045f, .055f, tide), rust = std::exp(-(tide + .02f) * (tide + .02f) / .0085f), high = smooth(.05f, .75f, f[T_TIDE]);
    V3 up = mix(mix(SLATE, BROWN, clampf(.45f + mid * .9f + (r2 - .5f) * .5f, 0, 1)), PETROL, clampf(.32f * high + (r3 - .7f) * .9f, 0, .75f)); up = up * (.80f + .50f * r1 - .18f * high); if (r3 > .94f) up = mix(up, OCHRE, .22f);
    V3 lo = mix(BONE, ASH, clampf(.35f + mid * .8f + (r2 - .5f) * .7f, 0, 1)); lo = lo * (.80f + .26f * r1); lo = mix(lo, OCHRE, clampf(.10f + .35f * big, 0, .35f)); V3 c = mix(lo, up, dark * (1 - .75f * f[T_PALE])); c = mix(c, mix(RUST, OCHRE, r2), .40f * rust * (1 - .6f * f[T_PALE]));
    // the skin between the scales, and bare skin
    V3 under = mix(mix(SKIN, BROWN, .35f), DARKSKIN, dark); float foot = clampf(f[T_DIRT] * 1.2f, 0, 1); c = c * (1 + foot * (.42f * (r3 - .55f) + .30f * mid - .10f)); c = mix(c, under, groove * mixf(.80f, .70f, dark) * (1 - .50f * foot)); V3 bare = mix(mix(SKIN, ASH, .45f + .3f * mid), mix(DARKSKIN, SKIN, .28f + .2f * mid), dark); c = mix(c, bare, clampf(f[T_SOFT], 0, 1) * .72f);
    // worn: the raised rims and keels are rubbed pale, hollows hold dirt
    float worn = clampf(rise * .9f - .25f + .6f * fine + .5f * mid, 0, 1) * (1 - groove) * (.35f + .65f * clampf(ar[0] * 2.2f + .25f, 0, 1)); c = mix(c, mix(ASH, BONE, .4f), worn * mixf(.10f, .24f, dark)); float hollow = clampf(-ar[1] * 2.0f, 0, 1); c = c * (1 - .38f * hollow); c = mix(c, mul(c, MUD) * 4.f, .25f * hollow);
    // scars: smooth, paler than what is round them
    c = mix(c, mix(SCARP, SCARD, dark) * (1 + .25f * fine), t.scar * .85f);
    float rough = mixf(.60f, .70f, 1 - dark) + .22f * groove - .10f * worn + .06f * fine + .12f * (r2 - .5f); rough = mixf(rough, .50f, t.scar * .8f); rough = mixf(rough, .74f, f[T_SOFT] * .5f);
    // mud and dust from below
    float mud = clampf(f[T_DIRT] * (1.1f + .9f * mid) + groove * f[T_DIRT] * .5f - .1f, 0, 1); c = mix(c, MUD * (1 + .3f * fine), mud * .75f); rough = mixf(rough, .88f, mud);
    // soot, thickest at the front of the lips and round the nostrils, rubbed off the high places
    float soot = clampf(f[T_SOOT] * (1.05f + 1.1f * mid + .5f * fine) + .25f * f[T_SOOT] * groove - .22f * worn, 0, 1); c = mix(c, hex(0x100d0c) * (1 + .4f * fine), soot * .66f); rough = mixf(rough, .82f, soot * .7f);
    // round the eye darker and damp, the lips dark and worn
    c = mix(c, c * .62f, clampf(f[T_EYE], 0, 1)); rough = mixf(rough, .38f, clampf(f[T_EYE] * 1.2f - .5f, 0, 1)); c = mix(c, mix(hex(0x2b2220), GUM, .22f), clampf(f[T_LIP], 0, 1) * .85f); rough = mixf(rough, .36f, clampf(f[T_LIP], 0, 1));
    // inside the mouth
    float m = clampf(f[T_MOUTH], 0, 1); if (m > 0) { V3 g = mix(PALATE, GUM, clampf(.5f + mid + .3f * big, 0, 1)); g = mix(g, hex(0x3a2426), clampf(fbm(p * 9.f + V3(5, 5, 5), 3) * 2.2f - .15f, 0, .75f)); g = mix(g, GULLET, clampf(f[T_DEEP], 0, 1)); g = g * (1 + .18f * fine) * (1 - .3f * groove); c = mix(c, g, m); rough = mixf(rough, .24f + .1f * fine, m); }
    float ember = clampf(f[T_DEEP] * 1.25f - .30f, 0, 1); o.glow = ember * ember * (.55f + .45f * clampf(groove + .5f + mid, 0, 1)) * m;
    { float sz = s ? std::min(s->r, s->a) : q[F_SIZE], bleed = std::exp(-std::max(0.f, t.edge) / (.0022f + .34f * sz)), patch = smooth(-.16f, .34f, mid + .7f * big), thin = .35f + 1.0f * r2; o.fire = std::max(m * clampf(f[T_DEEP] * 1.15f, 0, 1) * (.78f + .22f * patch), (1 - m) * clampf(f[T_THROAT], 0, 1) * (.10f + .90f * patch) * (.16f + .62f * bleed * thin)); }      // the fire before it comes out: the whole gullet, and from outside light that bleeds through thin scales from their edges, in patches
    float cav = 1 - .55f * groove * (1 - t.scar) - .25f * clampf(-rise, 0, 1); c = c * mixf(.72f, 1.f, clampf(ao * 1.15f, 0, 1)) * mixf(.80f, 1.f, cav); o.c = c; o.rough = clampf(rough, .12f, .97f); o.ao = clampf(ao * (.35f + .65f * cav) * 1.05f, 0, 1); return o;
}
