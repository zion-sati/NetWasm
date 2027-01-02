// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The native side of ConvertedMarshallingNativeMule: each function reads what a converted argument passes, answers with
// what it read, and changes it the way its mode says. Strings it hands back are malloc's, as desktop .NET frees them.
#include <stdlib.h>
#include <string.h>
#include <stdint.h>

typedef unsigned short u16;

/* mode 0 leaves what it is given, 1 replaces it, 2 clears it and 3 writes in place. Every function returns what it read. */
static char *dup8(const char *s)
{
    char *r = malloc(strlen(s) + 1);
    strcpy(r, s);
    return r;
}

static u16 *dup16(const char *s)
{
    size_t n = strlen(s);
    u16 *r = malloc((n + 1) * 2);
    for (size_t i = 0; i <= n; i++) r[i] = (unsigned char)s[i];
    return r;
}

int mule_ref8(char **p, int mode)
{
    int n = *p ? (int)strlen(*p) : -1;
    if (mode == 1) {
        free(*p);
        *p = dup8("new\xC3\xA9");
    }
    else if (mode == 2) {
        free(*p);
        *p = 0;
    }
    else if (mode == 3 && *p) (*p)[0] = 'X';
    return n;
}

int mule_ref16(u16 **p, int mode)
{
    int n = -1;
    if (*p) for (n = 0; (*p)[n]; n++) ;
    if (mode == 1) {
        free(*p);
        *p = dup16("new16");
    }
    else if (mode == 2) {
        free(*p);
        *p = 0;
    }
    else if (mode == 3 && *p) (*p)[0] = 'X';
    return n;
}

int mule_out8(char **p, int mode)
{
    int was = *p != 0;
    *p = mode ? dup8("out") : 0;
    return was;
}

int mule_out16(u16 **p, int mode)
{
    int was = *p != 0;
    *p = mode ? dup16("out16") : 0;
    return was;
}

int mule_sb8(char *p, int mode)
{
    if (!p) return -1;
    int n = (int)strlen(p);
    if (mode == 1) strcpy(p, "h\xC3\xA9llo");
    else if (mode == 2) p[0] = 0;
    else if (mode == 3) strcat(p, "+more");
    return n;
}

int mule_sb16(u16 *p, int mode)
{
    if (!p) return -1;
    int n = 0;
    while (p[n]) n++;
    if (mode == 1) {
        const char *s = "hello";
        for (int i = 0; i < 6; i++) p[i] = s[i];
    }
    else if (mode == 2) p[0] = 0;
    else if (mode == 3) {
        p[n] = '+';
        p[n + 1] = 0;
    }
    return n;
}

int mule_bool4(int32_t *p, int n)
{
    if (!p) return -1;
    int bits = 0;
    for (int i = 0; i < n; i++) {
        bits |= (p[i] == 1) << i;
        p[i] = p[i] ? 0 : 7;
    }
    return bits;
}

int mule_bool1(uint8_t *p, int n)
{
    if (!p) return -1;
    int bits = 0;
    for (int i = 0; i < n; i++) {
        bits |= (p[i] == 1) << i;
        p[i] = p[i] ? 0 : 9;
    }
    return bits;
}

int mule_chars8(uint8_t *p, int n)
{
    if (!p) return -1;
    int sum = 0;
    for (int i = 0; i < n; i++) {
        sum = sum * 31 + p[i];
        p[i] = 'a' + i;
    }
    return sum;
}

int mule_chars16(u16 *p, int n)
{
    if (!p) return -1;
    int sum = 0;
    for (int i = 0; i < n; i++) {
        sum = sum * 31 + p[i];
        p[i] = 'a' + i;
    }
    return sum;
}

int mule_strs8(char **p, int n, int mode)
{
    if (!p) return -1;
    int sum = 0;
    for (int i = 0; i < n; i++) {
        sum = sum * 31 + (p[i] ? (int)strlen(p[i]) : 99);
        if (mode == 1) {
            free(p[i]);
            p[i] = i == 1 ? 0 : dup8("s\xC3\xA9");
        }
    }
    return sum;
}

int mule_strs16(u16 **p, int n, int mode)
{
    if (!p) return -1;
    int sum = 0;
    for (int i = 0; i < n; i++) {
        int k = 99;
        if (p[i]) for (k = 0; p[i][k]; k++);
        sum = sum * 31 + k;
        if (mode == 1) {
            free(p[i]);
            p[i] = i == 1 ? 0 : dup16("w");
        }
    }
    return sum;
}

struct mixed { int32_t flag; uint8_t c; int64_t big; void *ptr; };
int mule_structs(struct mixed *p, int n)
{
    if (!p) return -1;
    int sum = 0;
    for (int i = 0; i < n; i++) {
        sum = sum * 31 + p[i].flag * 100 + p[i].c + (int)p[i].big;
        p[i].flag = !p[i].flag;
        p[i].c = 'z';
        p[i].big++;
    }
    return sum;
}

/* A struct whose strings are pointers to copies of their own, by value, by reference, returned, alone and in an array. */
struct named { int32_t id; char *name; u16 *wide; };
struct onlyname { char *name; };

static int sizes(const struct named *p)
{
    int w = -1;
    if (p->wide) for (w = 0; p->wide[w]; w++) ;
    return p->id * 10000 + (p->name ? (int)strlen(p->name) : 99) * 100 + w;
}

/* Moves the pointers it was given, as C may with its own parameter. */
int mule_named(struct named v)
{
    int n = sizes(&v);
    while (v.name && *v.name) v.name++;
    while (v.wide && *v.wide) v.wide++;
    return n;
}

int mule_onlyname(struct onlyname v) { return v.name ? (int)strlen(v.name) : -1; }

int mule_namedref(struct named *p, int mode)
{
    int n = sizes(p);
    if (mode == 1) {
        free(p->name);
        free(p->wide);
        p->id = -p->id;
        p->name = dup8("new\xC3\xA9");
        p->wide = 0;
    }
    else if (mode == 2 && p->name && p->name[0]) p->name[0] = 'X';
    return n;
}

struct named mule_makenamed(int id)
{
    struct named v = { id, id ? dup8("made\xC3\xA9") : 0, dup16("wide") };
    return v;
}

int mule_nameds(struct named *p, int n, int mode)
{
    if (!p) return -1;
    int sum = 0;
    for (int i = 0; i < n; i++) sum = sum * 31 + mule_namedref(p + i, mode);
    return sum;
}
