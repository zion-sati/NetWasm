// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Functions the managed side gets only as pointers, by their place in a table, and calls through delegates.
#include <errno.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

struct flags { int a; int on; };
struct pair { int x; long long y; };

static int touches;
static int (*kept[1000])(int, void *);
static int keptcount;

static int add(int a, int b) { return a + b; }
static double scale(double a, float b, long long c) { return a * b + (double)c; }
static int length(const char *text) { return text ? (int)strlen(text) : -1; }
static int first16(const uint16_t *text) { return text ? text[0] : -1; }
static int isone(int value) { return value == 1 ? 7 : value; }
static int truth(int value) { return value ? 256 : 0; }
static void bump(int *value) { *value += 5; }
static int total(int *values, int count)
{
    int sum = 0;
    for (int index = 0; index < count; index++) { sum += values[index]; values[index] = -values[index]; }
    return sum;
}
static int takeflags(struct flags value) { return value.on ? value.a : -value.a; }
static struct pair swap(struct pair value) { struct pair result = { (int)value.y, value.x }; return result; }
static int fail(int error) { errno = error; return -1; }
static const char *name(void) { return "native name"; }
static void touch(void) { touches++; }
static int touched(void) { return touches; }

int mule_apply(int (*function)(int, int), int a, int b) { return function(a, b); }
struct pair mule_swap(struct pair (*function)(struct pair), struct pair value) { return function(value); }
int mule_describe(char *(*function)(const char *, int, struct flags *), int on)
{
    struct flags flags = { 5, on };
    char *text = function("h\xc3\xa9", on, &flags);
    int result = (int)strlen(text) * 100 + flags.a * 10 + flags.on;
    free(text);
    return result;
}
struct operations { int tag; int (*first)(int, int); int on; int (*second)(int, int); };
/* Swaps the two functions the first time, when there is a first one, and gives its own the second. */
int mule_operate(struct operations *operations, int value)
{
    int (*first)(int, int) = operations->first;
    operations->tag++;
    operations->first = first ? 0 : add;
    int result = first ? first(value, value) * 100 + operations->on * 10 + (operations->second ? 1 : 2) : operations->second(value, value);
    operations->second = first;
    return result;
}
/* Passes its callee arrays of two strings and three numbers and a title; owns and frees the texts the callee leaves. */
int mule_catalog(void (*function)(char **, int, char **, const int *), char *output)
{
    char *names[2] = { strdup("one"), 0 };
    char *title = strdup("t\xc3\xa9");
    const int sizes[3] = { 3, 4, 5 };
    function(names, 2, &title, sizes);
    int length = sprintf(output, "%s|%s|%s", names[0] ? names[0] : "null", names[1] ? names[1] : "null", title ? title : "null");
    free(names[0]);
    free(names[1]);
    free(title);
    return length;
}
void mule_keep(int (*function)(int, void *)) { kept[keptcount++] = function; }
int mule_fire(void *data)
{
    int sum = 0;
    for (int index = 0; index < keptcount; index++) sum += kept[index](index, data);
    keptcount = 0;
    return sum;
}

void *mule_function(int index)
{
    static void *const functions[] = {
        (void *)add, (void *)scale, (void *)length, (void *)first16, (void *)isone, (void *)truth, (void *)bump,
        (void *)total, (void *)takeflags, (void *)swap, (void *)fail, (void *)name, (void *)touch, (void *)touched,
    };
    return functions[index];
}
