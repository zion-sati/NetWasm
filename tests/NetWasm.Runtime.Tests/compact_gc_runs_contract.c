// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT
/* Compact's allocation runs and free spans (compact_gc.c): what the runtime
 * bumps without calling in is zeroed, resolves before any collection, survives
 * or is freed by collections as its roots say, and is never handed out twice;
 * every size from one byte past the run limit to the large objects keeps its
 * own slot; a sweep joins what it frees; and a host that refuses memory makes
 * allocation report it without corrupting the heap. */
#include "../../src/NetWasm.Runtime/collector/netwasm/netwasm_gc.h"
#include "netwasm_gc_test_layouts.h"

#include <assert.h>
#include <stdlib.h>
#include <string.h>

#define ALIGNMENT _Alignof(max_align_t)

static size_t allocations, releases;
static bool fail_allocation;
/* Refuses only requests of this many bytes, as for the table of areas. */
static size_t fail_bytes;
static const size_t reference_offsets[] = {0};
static const NetWasmGcDescriptor reference = {reference_offsets, 1};

/* The host's memory in use, and a limit on it when not zero. */
static size_t host_bytes, host_limit;

static void *allocate_memory(size_t bytes, size_t alignment)
{
    assert(alignment <= ALIGNMENT);
    if (fail_allocation || (fail_bytes != 0 && bytes == fail_bytes)) return NULL;
    if (host_limit != 0 && bytes > host_limit - host_bytes) return NULL;
    host_bytes += bytes;
    allocations++;
    void *result = malloc(bytes);
    /* Backing memory is not assumed to be zero. */
    if (result != NULL) memset(result, 0xa5, bytes);
    return result;
}

static void release_memory(void *address, size_t bytes, size_t alignment)
{
    (void)alignment;
    host_bytes -= bytes;
    releases++;
    free(address);
}

typedef struct { uintptr_t *values; size_t count; } Roots;

static void trace_roots(NetWasmGc *gc, void *state)
{
    const Roots *roots = state;
    /* No run hands out a slot while the collector marks. */
    assert(netwasm_gc_try_allocate_available(gc, 16, false) == NULL);
    for (size_t index = 0; index < roots->count; index++) netwasm_gc_mark(gc, roots->values[index]);
}

static NetWasmGc *create(Roots *roots, size_t budget)
{
    NetWasmGc *gc = NULL;
    assert(netwasm_gc_create(allocate_memory, release_memory, budget, &gc) == NETWASM_GC_OK);
    netwasm_gc_set_root_tracer(gc, trace_roots, roots);
    return gc;
}

static bool zeroed(const unsigned char *bytes, size_t count)
{
    for (size_t index = 0; index < count; index++)
        if (bytes[index] != 0) return false;
    return true;
}

static bool filled(const unsigned char *bytes, size_t count, unsigned char value)
{
    for (size_t index = 0; index < count; index++)
        if (bytes[index] != value) return false;
    return true;
}

/* Takes an object of count elements of size bytes from its run as the runtime
 * does, without calling the collector: NULL when the run is exhausted. */
static unsigned char *bump(NetWasmGc *gc, size_t count, size_t size, const NetWasmGcDescriptor *descriptor)
{
    size_t bytes = count * size;
    if (bytes == 0 || bytes >= NETWASM_ALLOCATION_RUN_LIMIT) return NULL;
    size_t slot = NETWASM_ALLOCATION_SLOT(bytes);
    NetWasmGcRun *run = &netwasm_gc_allocation_runs(gc)[
        (slot / NETWASM_ALLOCATION_ALIGNMENT - 1) * 2 + (test_contains_references(count, descriptor) ? 1 : 0)];
    if ((uintptr_t)run->cursor + slot > (uintptr_t)run->end) return NULL;
    unsigned char *object = run->cursor;
    run->cursor += slot;
    test_record(object, count, size, descriptor);
    return object;
}

static unsigned char *allocate(NetWasmGc *gc, size_t count, size_t size, const NetWasmGcDescriptor *descriptor)
{
    unsigned char *object = bump(gc, count, size, descriptor);
    if (object != NULL) return object;
    void *result = NULL;
    assert(test_allocate(gc, count, size, descriptor, &result) == NETWASM_GC_OK);
    return result;
}

#ifndef NETWASM_GC_STRESS
/* These count what collections leave, which a stress build changes by
 * collecting before every allocation. */
static void runs_are_published_bumped_and_resolved(void)
{
    Roots roots = {NULL, 0};
    NetWasmGc *gc = create(&roots, SIZE_MAX);
    NetWasmGcRun *runs = netwasm_gc_allocation_runs(gc);
    assert(runs != NULL && netwasm_gc_allocation_runs(NULL) == NULL);
    for (size_t index = 0; index < NETWASM_ALLOCATION_RUN_CLASSES * 2; index++)
        assert(runs[index].cursor == runs[index].end);
    assert(netwasm_gc_try_allocate_available(NULL, 16, false) == NULL);
    assert(netwasm_gc_try_allocate_available(gc, 0, false) == NULL);
    assert(netwasm_gc_try_allocate_available(gc, NETWASM_ALLOCATION_RUN_LIMIT, false) == NULL);
    /* Nothing is open yet: a miss changes nothing. */
    assert(netwasm_gc_try_allocate_available(gc, 20, false) == NULL);
    assert(netwasm_gc_object_count(gc) == 0 && netwasm_gc_live_bytes(gc) == 0);
    assert(allocations == 1);

    /* The allocator opens the run; the rest of it is bumped. */
    const size_t bytes = 20, slot = NETWASM_ALLOCATION_SLOT(bytes);
    assert(slot >= bytes + sizeof(size_t) && slot % ALIGNMENT == 0);
    unsigned char *objects[256];
    size_t count = 0;
    objects[count++] = allocate(gc, bytes, 1, NULL);
    unsigned char *object;
    while ((object = bump(gc, bytes, 1, NULL)) != NULL) {
        assert(count < 256);
        assert(object == objects[count - 1] + slot);
        objects[count++] = object;
    }
    assert(count > 1);
    /* The collector's own fast path takes from the same run. */
    void *result = NULL;
    assert(netwasm_gc_allocate(gc, bytes, false, &result) == NETWASM_GC_OK);
    unsigned char *taken = result;
    assert(taken != objects[count - 1]);
    test_record(taken, bytes, 1, NULL);
    object = netwasm_gc_try_allocate_available(gc, bytes, false);
    assert(object == taken + slot);
    test_record(object, bytes, 1, NULL);
    objects[count++] = taken;
    objects[count++] = object;
    for (size_t index = 0; index < count; index++) {
        assert((uintptr_t)objects[index] % ALIGNMENT == 0);
        assert(zeroed(objects[index], bytes));
        /* Writing a whole object leaves its neighbors as they were. */
        memset(objects[index], 0xee, bytes);
    }
    /* What the runtime bumped resolves before any collection: its start,
     * inside it and one past it. */
    for (size_t index = 0; index < count; index++) {
        uintptr_t start = (uintptr_t)objects[index];
        assert(netwasm_gc_base(gc, start) == start);
        assert(netwasm_gc_base(gc, start + bytes / 2) == start);
        assert(netwasm_gc_base(gc, start + bytes) == start);
        assert(netwasm_gc_contains(gc, start) && !netwasm_gc_is_marked(gc, start));
        assert(filled(objects[index], bytes, 0xee));
    }
    assert(netwasm_gc_object_count(gc) == count);
    assert(netwasm_gc_live_bytes(gc) == count * slot);
    /* A run counts each slot it handed out, less the header. */
    assert(netwasm_gc_total_allocated_bytes(gc) == count * (slot - sizeof(size_t)));
    assert(netwasm_gc_reserved_bytes(gc) > 64 * 1024 && netwasm_gc_reserved_bytes(gc) < 66 * 1024);
    assert(netwasm_gc_collection_count(gc) == 0);

    /* A collection with nothing rooted frees them all, and the runs it closed
     * read as exhausted until they refill. */
    netwasm_gc_collect(gc);
    assert(netwasm_gc_object_count(gc) == 0 && netwasm_gc_live_bytes(gc) == 0);
    for (size_t index = 0; index < NETWASM_ALLOCATION_RUN_CLASSES * 2; index++)
        assert(runs[index].cursor == runs[index].end);
    for (size_t index = 0; index < count; index++) assert(!netwasm_gc_contains(gc, (uintptr_t)objects[index]));
    netwasm_gc_destroy(gc);
}

/* Bumped objects survive as their roots say, keep what they hold, and what is
 * freed comes back zeroed before the heap grows. */
static void collections_keep_rooted_bumped_objects_and_reuse_the_rest(void)
{
    uintptr_t kept[2048];
    Roots roots = {kept, 0};
    NetWasmGc *gc = create(&roots, SIZE_MAX);
    unsigned char *objects[4096];
    for (size_t index = 0; index < 4096; index++) {
        objects[index] = allocate(gc, 3, sizeof(uintptr_t), &reference);
        assert(zeroed(objects[index], 3 * sizeof(uintptr_t)));
        /* Each kept object refers to the one before it, so half are kept
         * through a reference and not a root. */
        if (index % 2 == 1) ((uintptr_t *)objects[index])[0] = (uintptr_t)objects[index - 1];
        ((uintptr_t *)objects[index])[1] = 0x5a5a5a5a;
        if (index % 4 == 1) kept[roots.count++] = (uintptr_t)objects[index];
    }
    assert(netwasm_gc_object_count(gc) == 4096);
    uint64_t reserved = netwasm_gc_reserved_bytes(gc);
    netwasm_gc_collect(gc);
    assert(netwasm_gc_object_count(gc) == 2048);
    for (size_t index = 0; index < 4096; index++) {
        bool live = index % 4 < 2;
        assert(netwasm_gc_contains(gc, (uintptr_t)objects[index]) == live);
        if (live) assert(((uintptr_t *)objects[index])[1] == 0x5a5a5a5a);
    }
    for (size_t index = 0; index < 2048; index++) {
        unsigned char *object = allocate(gc, 3, sizeof(uintptr_t), &reference);
        assert(zeroed(object, 3 * sizeof(uintptr_t)));
        memset(object, 0x77, 3 * sizeof(uintptr_t));
    }
    assert(netwasm_gc_reserved_bytes(gc) == reserved);
    for (size_t index = 0; index < 4096; index++)
        if (index % 4 < 2) assert(((uintptr_t *)objects[index])[1] == 0x5a5a5a5a);
    roots.count = 0;
    netwasm_gc_collect(gc);
    assert(netwasm_gc_object_count(gc) == 0);
    netwasm_gc_destroy(gc);
}

/* A sweep joins neighboring dead objects, so freed small slots hold larger
 * objects without the heap growing. */
static void sweeps_join_what_they_free(void)
{
    Roots roots = {NULL, 0};
    NetWasmGc *gc = create(&roots, SIZE_MAX);
    for (size_t index = 0; index < 2000; index++) (void)allocate(gc, 24, 1, NULL);
    uint64_t reserved = netwasm_gc_reserved_bytes(gc);
    netwasm_gc_collect(gc);
    for (size_t index = 0; index < 8; index++) {
        unsigned char *object = allocate(gc, 4000, 1, NULL);
        assert(zeroed(object, 4000));
    }
    assert(netwasm_gc_reserved_bytes(gc) == reserved);
    netwasm_gc_destroy(gc);
}

/* A new chunk or large object that the table of areas cannot grow to hold
 * is given back, and allocation reports it. */
static void a_full_area_table_is_reported(void)
{
    uintptr_t values[64];
    Roots roots = {values, 0};
    NetWasmGc *gc = create(&roots, SIZE_MAX);
    /* Sixteen areas fill the first table: one chunk and fifteen large objects. */
    values[roots.count++] = (uintptr_t)allocate(gc, 16, 1, NULL);
    for (size_t index = 0; index < 15; index++) values[roots.count++] = (uintptr_t)allocate(gc, 5000, 1, NULL);
    uint64_t reserved = netwasm_gc_reserved_bytes(gc);
    size_t before = allocations - releases;
    fail_bytes = 32 * sizeof(void *);
    void *result = NULL;
    assert(netwasm_gc_allocate(gc, 5000, false, &result) == NETWASM_GC_OUT_OF_MEMORY);
    /* Fill the chunk, then ask for another. */
    NetWasmGcResult status;
    size_t small = 0;
    while ((status = netwasm_gc_allocate(gc, 3000, false, &result)) == NETWASM_GC_OK) {
        test_record(result, 3000, 1, NULL);
        assert(roots.count < 64);
        values[roots.count++] = (uintptr_t)result;
        small++;
    }
    assert(status == NETWASM_GC_OUT_OF_MEMORY && small > 0);
    assert(allocations - releases == before && netwasm_gc_reserved_bytes(gc) == reserved);
    fail_bytes = 0;
    netwasm_gc_collect(gc);
    assert(netwasm_gc_object_count(gc) == roots.count);
    assert(netwasm_gc_allocate(gc, 5000, false, &result) == NETWASM_GC_OK);
    netwasm_gc_destroy(gc);
}

/* Without memory for its mark stack, marking rescans the heap for marked
 * objects it has not traced, large ones included. */
static void the_rescan_traces_large_objects(void)
{
    uintptr_t value = 0;
    Roots roots = {&value, 1};
    NetWasmGc *gc = create(&roots, SIZE_MAX);
    /* Over 4 KiB at every pointer width. */
    uintptr_t *large = (uintptr_t *)allocate(gc, 1100, sizeof(uintptr_t), &reference);
    for (size_t index = 0; index < 1100; index++) {
        uintptr_t *node = (uintptr_t *)allocate(gc, 2, sizeof(uintptr_t), &reference);
        node[0] = index == 0 ? 0 : large[index - 1];
        large[index] = (uintptr_t)node;
    }
    (void)allocate(gc, 2, sizeof(uintptr_t), &reference);
    value = (uintptr_t)large;
    fail_allocation = true;
    netwasm_gc_collect(gc);
    fail_allocation = false;
    assert(netwasm_gc_object_count(gc) == 1101);
    netwasm_gc_destroy(gc);
}

/* Chunks a collection leaves empty go back to the host, except as many as
 * the heap may grow into before the next collection. */
static void empty_chunks_go_back_to_the_host(void)
{
    uintptr_t head = 0;
    Roots roots = {&head, 1};
    const size_t budget = 128 * 1024;
    NetWasmGc *gc = create(&roots, budget);
    for (size_t index = 0; index < 100000; index++) {
        uintptr_t *node = (uintptr_t *)allocate(gc, 2, sizeof(uintptr_t), &reference);
        node[0] = head;
        head = (uintptr_t)node;
    }
    uint64_t grown = netwasm_gc_reserved_bytes(gc);
    assert(grown > 20 * 64 * 1024);
    size_t released = releases;
    head = 0;
    netwasm_gc_collect(gc);
    assert(netwasm_gc_object_count(gc) == 0 && releases > released);
    /* What it keeps covers the budget, within a chunk and its header. */
    uint64_t kept = netwasm_gc_reserved_bytes(gc);
    assert(kept >= budget && kept <= budget + 2 * (64 * 1024 + 2048));
    /* The heap grows again from what it kept and then from the host. */
    for (size_t index = 0; index < 1000; index++) {
        unsigned char *object = allocate(gc, 40, 1, NULL);
        assert(zeroed(object, 40));
        unsigned char *large = allocate(gc, 5000, 1, NULL);
        assert(zeroed(large, 5000));
    }
    netwasm_gc_destroy(gc);
}

/* A free span links to the next in its list from where an object's payload
 * starts: an uninitialized object taken from it never reads that link. */
static void uninitialized_objects_never_read_a_link(void)
{
    uintptr_t values[8];
    Roots roots = {values, 0};
    NetWasmGc *gc = create(&roots, SIZE_MAX);
    /* Live, dead, live, dead, live: two dead 3000-byte objects become two
     * spans of the same size, one linked to the other. */
    for (size_t index = 0; index < 5; index++) {
        unsigned char *object = allocate(gc, 3000, 1, NULL);
        if (index % 2 == 0) values[roots.count++] = (uintptr_t)object;
    }
    netwasm_gc_collect(gc);
    for (size_t index = 0; index < 2; index++) {
        void *result = NULL;
        assert(netwasm_gc_allocate_uninitialized(gc, 3000, &result) == NETWASM_GC_OK);
        uintptr_t first;
        memcpy(&first, result, sizeof(first));
        assert(first == 0);
    }
    netwasm_gc_destroy(gc);
}

/* Allocation that goes only through runs still collects when the heap has
 * grown by the budget, and the heap stays bounded. */
static void runs_count_toward_collection(void)
{
    uintptr_t value = 0;
    Roots roots = {&value, 1};
    NetWasmGc *gc = create(&roots, 64 * 1024);
    for (size_t index = 0; index < 200000; index++) {
        uintptr_t *object = (uintptr_t *)allocate(gc, 2, sizeof(uintptr_t), &reference);
        object[0] = value;
        if (index % 64 == 0) value = (uintptr_t)object;
        else if (index % 64 == 63) value = 0;
    }
    assert(netwasm_gc_collection_count(gc) > 10);
    assert(netwasm_gc_reserved_bytes(gc) < 1024 * 1024);
    netwasm_gc_destroy(gc);
}

/* A host that refuses memory makes allocation report it, and the heap stays
 * whole: what was allocated survives, and allocation works once it relents. */
static void refused_memory_is_reported(void)
{
    uintptr_t values[4096];
    Roots roots = {values, 0};
    NetWasmGc *gc = create(&roots, SIZE_MAX);
    void *result = NULL;
    fail_allocation = true;
    assert(netwasm_gc_allocate(gc, 24, false, &result) == NETWASM_GC_OUT_OF_MEMORY);
    assert(netwasm_gc_allocate(gc, 3000, false, &result) == NETWASM_GC_OUT_OF_MEMORY);
    assert(netwasm_gc_allocate(gc, 100000, true, &result) == NETWASM_GC_OUT_OF_MEMORY);
    assert(netwasm_gc_allocate_uninitialized(gc, 24, &result) == NETWASM_GC_OUT_OF_MEMORY);
    assert(netwasm_gc_try_allocate_available(gc, 24, false) == NULL);
    assert(netwasm_gc_object_count(gc) == 0);
    fail_allocation = false;
    /* Fill the first chunk, then refuse the second partway through a run. */
    uint64_t reserved = 0;
    NetWasmGcResult status = NETWASM_GC_OK;
    while (roots.count < 4096) {
        status = test_allocate(gc, 40, 1, NULL, &result);
        if (status != NETWASM_GC_OK) break;
        memset(result, 0x3c, 40);
        values[roots.count++] = (uintptr_t)result;
        while (roots.count < 4096 && (result = bump(gc, 40, 1, NULL)) != NULL) {
            memset(result, 0x3c, 40);
            values[roots.count++] = (uintptr_t)result;
        }
        if (reserved == 0) reserved = netwasm_gc_reserved_bytes(gc);
        if (netwasm_gc_reserved_bytes(gc) == reserved) continue;
        fail_allocation = true;
    }
    assert(status == NETWASM_GC_OUT_OF_MEMORY && roots.count < 4096);
    assert(netwasm_gc_object_count(gc) == roots.count);
    netwasm_gc_collect(gc);
    assert(netwasm_gc_object_count(gc) == roots.count);
    for (size_t index = 0; index < roots.count; index++)
        assert(filled((const unsigned char *)values[index], 40, 0x3c));
    fail_allocation = false;
    assert(test_allocate(gc, 40, 1, NULL, &result) == NETWASM_GC_OK && zeroed(result, 40));
    roots.count = 0;
    netwasm_gc_collect(gc);
    assert(netwasm_gc_object_count(gc) == 0);
    netwasm_gc_destroy(gc);
}


/* As on desktop .NET, a heap that one size of object exhausted serves any size
 * once those objects die: a program that catches the OutOfMemoryException,
 * drops what it built and collects can allocate smaller, larger and large
 * objects again from the memory the host already gave. */
static void an_exhausted_heap_serves_other_sizes_after_a_collection(void)
{
    uintptr_t head = 0;
    Roots roots = {&head, 1};
    host_limit = 4u * 1024u * 1024u;
    NetWasmGc *gc = create(&roots, 64 * 1024);
    size_t built = 0;
    for (;;) {
        uintptr_t *node = (uintptr_t *)bump(gc, 3, sizeof(uintptr_t), &reference);
        if (node == NULL) {
            void *result = NULL;
            NetWasmGcResult status = test_allocate(gc, 3, sizeof(uintptr_t), &reference, &result);
            if (status != NETWASM_GC_OK) {
                assert(status == NETWASM_GC_OUT_OF_MEMORY);
                break;
            }
            node = result;
        }
        node[0] = head;
        head = (uintptr_t)node;
        built++;
    }
    assert(built > 10000);
    head = 0;
    netwasm_gc_collect(gc);
    assert(netwasm_gc_object_count(gc) == 0);
    for (size_t index = 0; index < 100; index++) {
        unsigned char *small = allocate(gc, 2000, 1, NULL);
        assert(zeroed(small, 2000));
        unsigned char *tiny = allocate(gc, 8, 1, NULL);
        assert(zeroed(tiny, 8));
    }
    unsigned char *large = allocate(gc, 100000, 1, NULL);
    assert(zeroed(large, 100000));
    netwasm_gc_destroy(gc);
    host_limit = 0;
}

#endif

/* Every size from one byte to past the small limit has a slot of its own:
 * filling each object leaves the others as they were, through collections. */
static void every_size_keeps_its_slot(void)
{
    enum { SIZES = 300, EXTRA = 8 };
    static const size_t extra[EXTRA] = {511, 512, 1000, 4088, 4095, 4096, 4097, 10000};
    uintptr_t values[(SIZES + EXTRA) * 2];
    Roots roots = {values, 0};
    NetWasmGc *gc = create(&roots, SIZE_MAX);
    size_t sizes[(SIZES + EXTRA) * 2];
    for (size_t round = 0; round < 2; round++) {
        for (size_t index = 0; index < SIZES + EXTRA; index++) {
            size_t bytes = index < SIZES ? index + 1 : extra[index - SIZES];
            /* Each size once traced and once not, the first through the run
             * when it is small enough. */
            for (size_t traced = 0; traced < 2; traced++) {
                size_t count = traced ? bytes / sizeof(uintptr_t) : bytes;
                size_t size = traced ? sizeof(uintptr_t) : 1;
                const NetWasmGcDescriptor *descriptor = traced ? &reference : NULL;
                if (count == 0) {
                    count = bytes;
                    size = 1;
                    descriptor = NULL;
                }
                unsigned char *object = allocate(gc, count, size, descriptor);
                assert((uintptr_t)object % ALIGNMENT == 0);
                assert(zeroed(object, count * size));
                if (descriptor == NULL) memset(object, (int)(roots.count % 251 + 1), count * size);
                sizes[roots.count] = count * size;
                values[roots.count++] = (uintptr_t)object;
            }
        }
        for (size_t index = 0; index < roots.count; index++) {
            uintptr_t object = values[index];
            assert(netwasm_gc_base(gc, object + sizes[index]) == object);
        }
        netwasm_gc_collect(gc);
        assert(netwasm_gc_object_count(gc) == roots.count);
        for (size_t index = 0; index < roots.count; index++) {
            const unsigned char *object = (const unsigned char *)values[index];
            assert(netwasm_gc_base(gc, values[index] + sizes[index] / 2) == values[index]);
            bool traced = index % 2 == 1 && sizes[index] >= sizeof(uintptr_t);
            assert(traced ? zeroed(object, sizes[index]) : filled(object, sizes[index], (unsigned char)(index % 251 + 1)));
        }
        roots.count = 0;
        netwasm_gc_collect(gc);
        assert(netwasm_gc_object_count(gc) == 0 && netwasm_gc_live_bytes(gc) == 0);
    }
    netwasm_gc_destroy(gc);
}

/* Seeded graphs of every kind of object, bumped and allocated, queried
 * between collections and checked against a model after each. */
#define MODEL_OBJECTS 512
typedef struct {
    unsigned char *object;
    size_t bytes;
    size_t references;
    unsigned char fill;
    bool rooted;
} ModelObject;

static uint32_t next_random(uint32_t *seed)
{
    *seed = *seed * 1664525u + 1013904223u;
    return *seed >> 8;
}

static void mark_model(ModelObject *model, size_t count, size_t index, bool *reachable)
{
    if (reachable[index]) return;
    reachable[index] = true;
    for (size_t field = 0; field < model[index].references; field++) {
        uintptr_t target = ((uintptr_t *)model[index].object)[field];
        for (size_t other = 0; target != 0 && other < count; other++) {
            uintptr_t start = (uintptr_t)model[other].object;
            if (target >= start && target - start <= model[other].bytes) mark_model(model, count, other, reachable);
        }
    }
}

/* Which objects the model's roots reach. */
static void reach(ModelObject *model, size_t count, bool *reachable)
{
    memset(reachable, 0, MODEL_OBJECTS * sizeof(bool));
    for (size_t index = 0; index < count; index++)
        if (model[index].rooted) mark_model(model, count, index, reachable);
}

static void seeded_graphs(void)
{
    static ModelObject model[MODEL_OBJECTS];
    static uintptr_t values[MODEL_OBJECTS];
    static bool reachable[MODEL_OBJECTS];
    uint32_t seed = 20261211;
    for (size_t iteration = 0; iteration < 40; iteration++) {
        Roots roots = {values, 0};
        NetWasmGc *gc = create(&roots, iteration % 2 == 0 ? SIZE_MAX : 16 * 1024);
        size_t count = 0;
        for (size_t step = 0; step < 3000; step++) {
            uint32_t choice = next_random(&seed) % 100;
            if (choice < 60 && count < MODEL_OBJECTS) {
                uint32_t kind = next_random(&seed) % 10;
                size_t bytes = kind < 7 ? 1 + next_random(&seed) % 255
                    : kind < 9 ? 256 + next_random(&seed) % 4000 : 4097 + next_random(&seed) % 20000;
                bool traced = next_random(&seed) % 2 == 0 && bytes >= sizeof(uintptr_t);
                size_t references = traced ? bytes / sizeof(uintptr_t) : 0;
                unsigned char *object = traced
                    ? allocate(gc, references, sizeof(uintptr_t), &reference)
                    : allocate(gc, bytes, 1, NULL);
                if (traced) bytes = references * sizeof(uintptr_t);
                assert((uintptr_t)object % ALIGNMENT == 0 && zeroed(object, bytes));
                /* A collection before this allocation may have freed what the
                 * model still lists; what the new object overlaps must have
                 * been unreachable, and leaves the model. */
                bool reached = false;
                for (size_t index = 0; index < count;) {
                    uintptr_t start = (uintptr_t)model[index].object;
                    if (start + model[index].bytes < (uintptr_t)object || start > (uintptr_t)object + bytes) {
                        index++;
                        continue;
                    }
                    if (!reached) reach(model, count, reachable);
                    reached = true;
                    assert(!reachable[index]);
                    model[index] = model[--count];
                    reachable[index] = reachable[count];
                }
                unsigned char fill = (unsigned char)(next_random(&seed) % 255 + 1);
                if (!traced) memset(object, fill, bytes);
                /* Rooted at once: a stress build collects at the next allocation. */
                model[count] = (ModelObject){object, bytes, references, fill, true};
                count++;
            } else if (choice < 80 && count != 0) {
                /* A reference from one rooted object to another. */
                size_t from = next_random(&seed) % count, to = next_random(&seed) % count;
                if (model[from].references != 0 && model[from].rooted && model[to].rooted)
                    ((uintptr_t *)model[from].object)[next_random(&seed) % model[from].references] =
                        (uintptr_t)model[to].object + (next_random(&seed) % 2 == 0 ? 0 : model[to].bytes);
            } else if (choice < 92 && count != 0) {
                model[next_random(&seed) % count].rooted = false;
            } else if (choice < 96 && count != 0) {
                /* Any address of a live object resolves to it, formatted or not. */
                size_t index = next_random(&seed) % count;
                if (model[index].rooted) {
                    uintptr_t start = (uintptr_t)model[index].object;
                    assert(netwasm_gc_base(gc, start + next_random(&seed) % (model[index].bytes + 1)) == start);
                }
            } else {
                roots.count = 0;
                for (size_t index = 0; index < count; index++)
                    if (model[index].rooted) values[roots.count++] = (uintptr_t)model[index].object;
                netwasm_gc_collect(gc);
                reach(model, count, reachable);
                size_t kept = 0;
                for (size_t index = 0; index < count; index++) {
                    ModelObject *object = &model[index];
                    if (!reachable[index]) {
                        assert(!netwasm_gc_contains(gc, (uintptr_t)object->object));
                        continue;
                    }
                    assert(netwasm_gc_base(gc, (uintptr_t)object->object) == (uintptr_t)object->object);
                    if (object->references == 0) assert(filled(object->object, object->bytes, object->fill));
                    /* Unrooted but reachable objects stay, rooted from here on. */
                    object->rooted = true;
                    model[kept++] = *object;
                }
                count = kept;
                assert(netwasm_gc_object_count(gc) == count);
            }
            roots.count = 0;
            for (size_t index = 0; index < count; index++)
                if (model[index].rooted) values[roots.count++] = (uintptr_t)model[index].object;
        }
        netwasm_gc_destroy(gc);
    }
}

int main(void)
{
#ifndef NETWASM_GC_STRESS
    runs_are_published_bumped_and_resolved();
    collections_keep_rooted_bumped_objects_and_reuse_the_rest();
    sweeps_join_what_they_free();
    runs_count_toward_collection();
    refused_memory_is_reported();
    uninitialized_objects_never_read_a_link();
    a_full_area_table_is_reported();
    the_rescan_traces_large_objects();
    empty_chunks_go_back_to_the_host();
    an_exhausted_heap_serves_other_sizes_after_a_collection();
#endif
    every_size_keeps_its_slot();
    seeded_graphs();
    assert(allocations == releases);
    return 0;
}
