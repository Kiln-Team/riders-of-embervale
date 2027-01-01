/* SPDX-License-Identifier: MIT
 * The slow loops of lean_models.py: an order of a mesh's triangles in which the graphics card finds most points already worked out.
 * lean_models.py compiles this by itself (cc -O2 -shared). */
#include <math.h>
#include <stdint.h>
#include <stdlib.h>
#include <string.h>

#define LRU 32

/* Points a card with groups of at most `most_points` points and `most_triangles` triangles works out (NVIDIA's and AMD's way: nothing is kept from one group to the next). */
int64_t lean_groups(const uint32_t *index, int64_t n, int64_t points, int most_points, int most_triangles)
{
    int64_t *seen = malloc(points * sizeof *seen), group = 0, all = 0;
    int used = 0, triangles = 0;
    for (int64_t i = 0; i < points; i++) seen[i] = -1;
    for (int64_t t = 0; t + 2 < n; t += 3) {
        int fresh = 0;
        for (int k = 0; k < 3; k++) {
            int again = 0;
            for (int m = 0; m < k; m++) again |= index[t + m] == index[t + k];
            fresh += !again && seen[index[t + k]] != group;
        }
        if (used + fresh > most_points || triangles + 1 > most_triangles) {
            group++, used = 0, triangles = 0;
        }
        for (int k = 0; k < 3; k++)
            if (seen[index[t + k]] != group) seen[index[t + k]] = group, used++, all++;
        triangles++;
    }
    free(seen);
    return all;
}

static float score(int place, int left, float decay, float last, float boost, int cache)
{
    if (!left) return -1;
    float s = 0;
    if (place >= 0) s = place < 3 ? last : powf(1 - (float)(place - 3) / (cache - 3), decay);
    return s + boost / sqrtf((float)left);
}

/* Tom Forsyth's order ("Linear-Speed Vertex Cache Optimisation"): always the triangle whose points were used last and are soon done with. Writes the triangles' numbers. */
void lean_order(const uint32_t *index, int64_t n, int64_t points, int cache, float decay, float last, float boost, uint32_t *out)
{
    int64_t triangles = n / 3;
    if (cache > LRU) cache = LRU;
    uint32_t *first = calloc(points + 1, sizeof *first), *left = calloc(points, sizeof *left), *of = malloc(n * sizeof *of), *fill = malloc((points + 1) * sizeof *fill);
    float *worth = malloc(points * sizeof *worth), *sum = malloc(triangles * sizeof *sum);
    int8_t *place = malloc(points);
    uint8_t *done = calloc(triangles, 1);
    for (int64_t i = 0; i < n; i++) first[index[i] + 1]++, left[index[i]]++;
    for (int64_t i = 0; i < points; i++) first[i + 1] += first[i];
    memcpy(fill, first, (points + 1) * sizeof *fill);
    for (int64_t i = 0; i < n; i++) of[fill[index[i]]++] = (uint32_t)(i / 3);
    for (int64_t i = 0; i < points; i++) place[i] = -1, worth[i] = score(-1, left[i], decay, last, boost, cache);
    for (int64_t t = 0; t < triangles; t++) sum[t] = worth[index[3 * t]] + worth[index[3 * t + 1]] + worth[index[3 * t + 2]];
    uint32_t held[LRU + 3], next[LRU + 3];
    int holds = 0;
    int64_t start = 0, best = -1;
    for (int64_t made = 0; made < triangles; made++) {
        if (best < 0) {
            while (done[start]) start++;            /* nothing near is left: on with the first in the old order */
            best = start;
        }
        out[made] = (uint32_t)best;
        done[best] = 1;
        int count = 0;
        for (int k = 0; k < 3; k++) {
            uint32_t v = index[3 * best + k];
            int again = 0;
            for (int m = 0; m < count; m++) again |= next[m] == v;
            if (!again) next[count++] = v;
            for (uint32_t *p = of + first[v], *end = p + left[v]; p < end; p++)
                if (*p == (uint32_t)best) {
                    *p = end[-1], end[-1] = (uint32_t)best;
                    break;
                }
            left[v]--;
        }
        int own = count;
        for (int i = 0; i < holds; i++) {
            int again = 0;
            for (int m = 0; m < own; m++) again |= next[m] == held[i];
            if (!again) next[count++] = held[i];
        }
        for (int i = 0; i < count; i++) {
            uint32_t v = next[i];
            place[v] = i < cache ? (int8_t)i : -1;
            float now = score(place[v], left[v], decay, last, boost, cache), more = now - worth[v];
            worth[v] = now;
            for (uint32_t *p = of + first[v], *end = p + left[v]; p < end; p++) sum[*p] += more;
        }
        holds = count < cache ? count : cache;
        memcpy(held, next, holds * sizeof *held);
        best = -1;
        float top = -1e30f;
        for (int i = 0; i < holds; i++)
            for (uint32_t *p = of + first[held[i]], *end = p + left[held[i]]; p < end; p++)
                if (sum[*p] > top) top = sum[*p], best = *p;
    }
    free(first), free(left), free(of), free(fill), free(worth), free(sum), free(place), free(done);
}
