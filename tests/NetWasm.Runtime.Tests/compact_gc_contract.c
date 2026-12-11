// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT
/* Behavior particular to Compact's core (compact_gc.c): the mark stack's
 * rescan fallback, free-list reuse, runs bumped outside the collector, and
 * resolution through chunk bitmaps. */
#include "../../src/NetWasm.Runtime/collector/netwasm/netwasm_gc.h"
#include "netwasm_gc_test_layouts.h"

#include <assert.h>
#include <stdlib.h>
#include <string.h>

static size_t allocations, releases;
static bool fail_allocation;
/* Allocations of fewer bytes fail, so a chunk can be had but not the table that records it. */
static size_t fail_below;
static const size_t reference_offsets[] = {0};
static const NetWasmGcDescriptor reference = {reference_offsets, 1};

static void *allocate_memory(size_t bytes, size_t alignment)
{
    assert(alignment <= _Alignof(max_align_t));
    if (fail_allocation || bytes < fail_below) return NULL;
    allocations++;
    void *result = malloc(bytes);
    /* Backing memory is not assumed to be zero. */
    if (result != NULL) memset(result, 0xa5, bytes);
    return result;
}

static void release_memory(void *address, size_t bytes, size_t alignment)
{
    (void)bytes;
    (void)alignment;
    releases++;
    free(address);
}

typedef struct { const uintptr_t *values; size_t count; } Roots;

static void trace_roots(NetWasmGc *gc, void *state)
{
    const Roots *roots = state;
    for (size_t index = 0; index < roots->count; index++) netwasm_gc_mark(gc, roots->values[index]);
}

static NetWasmGc *create(Roots *roots)
{
    NetWasmGc *gc = NULL;
    assert(netwasm_gc_create(allocate_memory, release_memory, SIZE_MAX, &gc) == NETWASM_GC_OK);
    netwasm_gc_set_root_tracer(gc, trace_roots, roots);
    return gc;
}

static uintptr_t *allocate(NetWasmGc *gc, size_t words, const NetWasmGcDescriptor *descriptor)
{
    void *result = NULL;
    assert(test_allocate(gc, words, sizeof(uintptr_t), descriptor, &result) == NETWASM_GC_OK);
    for (size_t index = 0; index < words; index++) assert(((uintptr_t *)result)[index] == 0);
    return result;
}

/* A chain deeper than the first mark stack, marked once with the stack and
 * once with no memory for it at all. */
static void deep_chain_with_and_without_a_stack(void)
{
    uintptr_t head = 0;
    Roots roots = {&head, 1};
    NetWasmGc *gc = create(&roots);
    for (size_t index = 0; index < 5000; index++) {
        uintptr_t *node = allocate(gc, 1, &reference);
        node[0] = head;
        head = (uintptr_t)node;
    }
    (void)allocate(gc, 1, &reference);
    netwasm_gc_collect(gc);
    assert(netwasm_gc_object_count(gc) == 5000);
    /* Compact has one generation, so GC.Collect(0) collects every object. */
    (void)allocate(gc, 1, &reference);
    netwasm_gc_collect_young(gc);
    assert(netwasm_gc_object_count(gc) == 5000);
    /* The runs it publishes are what the runtime bumps; a collection closes them. */
    assert(netwasm_gc_allocation_runs(gc) != NULL);
    netwasm_gc_destroy(gc);

    head = 0;
    gc = create(&roots);
    for (size_t index = 0; index < 5000; index++) {
        uintptr_t *node = allocate(gc, 1, &reference);
        node[0] = head;
        head = (uintptr_t)node;
    }
    (void)allocate(gc, 1, &reference);
    fail_allocation = true;
    netwasm_gc_collect(gc);
    fail_allocation = false;
    assert(netwasm_gc_object_count(gc) == 5000);
    head = 0;
    netwasm_gc_collect(gc);
    assert(netwasm_gc_object_count(gc) == 0);
    netwasm_gc_destroy(gc);
}

static void freed_slots_are_reused_zeroed(void)
{
    uintptr_t kept[8];
    Roots roots = {kept, 0};
    NetWasmGc *gc = create(&roots);
    uintptr_t *objects[16];
    for (size_t index = 0; index < 16; index++) {
        objects[index] = allocate(gc, 3, NULL);
        objects[index][1] = 0x5a5a;
        if (index % 2 == 0) kept[roots.count++] = (uintptr_t)objects[index];
    }
    uint64_t reserved = netwasm_gc_reserved_bytes(gc);
    netwasm_gc_collect(gc);
    assert(netwasm_gc_object_count(gc) == 8);
    for (size_t index = 1; index < 16; index += 2) {
        assert(!netwasm_gc_contains(gc, (uintptr_t)objects[index]));
        assert(netwasm_gc_base(gc, (uintptr_t)objects[index] + 1) == 0);
    }
    for (size_t index = 0; index < 8; index++) {
        uintptr_t *object = allocate(gc, 3, NULL);
        bool former = false;
        for (size_t candidate = 1; candidate < 16 && !former; candidate += 2)
            former = object == objects[candidate];
        assert(former);
    }
    assert(netwasm_gc_reserved_bytes(gc) == reserved);
    for (size_t index = 0; index < 8; index++) assert(((uintptr_t *)kept[index])[1] == 0x5a5a);
    netwasm_gc_destroy(gc);
}

/* Slots freed in several chunks, of two sizes taken in turn, are reused from the chunk each lies in: every new object
 * resolves to itself, so its start was recorded in its own chunk, and the heap reserves nothing more. Sizes a run
 * holds take them through their runs, larger ones one at a time from their lists. */
static void freed_slots_of_several_chunks_are_reused_in_their_chunks(size_t first_words, size_t second_words)
{
    enum { COUNT = 6000 };
    static uintptr_t kept[COUNT];
    static uintptr_t *objects[COUNT];
    Roots roots = {kept, 0};
    NetWasmGc *gc = create(&roots);
    for (size_t index = 0; index < COUNT; index++) {
        objects[index] = allocate(gc, index % 2 == 0 ? first_words : second_words, NULL);
        if (index % 3 == 0) kept[roots.count++] = (uintptr_t)objects[index];
    }
    uint64_t reserved = netwasm_gc_reserved_bytes(gc);
    netwasm_gc_collect(gc);
    assert(netwasm_gc_object_count(gc) == roots.count);
    for (size_t index = 0; index < COUNT; index++) {
        if (index % 3 == 0) continue;
        uintptr_t *object = allocate(gc, index % 2 == 0 ? first_words : second_words, NULL);
        assert(netwasm_gc_base(gc, (uintptr_t)object + 1) == (uintptr_t)object);
        assert(netwasm_gc_contains(gc, (uintptr_t)object));
    }
    assert(netwasm_gc_reserved_bytes(gc) == reserved);
    assert(netwasm_gc_object_count(gc) == COUNT);
    roots.count = 0;
    netwasm_gc_collect(gc);
    assert(netwasm_gc_object_count(gc) == 0);
    netwasm_gc_destroy(gc);
}

/* A new chunk whose area the heap cannot record goes back, and the allocation fails with nothing reserved: a run's
 * size, which opens a run in it, and a size past the runs, which takes one slot. Once memory is there again the same
 * allocations succeed and the objects allocated before are intact. */
static void a_chunk_whose_area_cannot_be_recorded_is_released(void)
{
    static const size_t sizes[] = {1, 40};
    for (size_t size = 0; size < sizeof(sizes) / sizeof(sizes[0]); size++) {
        uintptr_t kept[1];
        Roots roots = {kept, 0};
        NetWasmGc *gc = create(&roots);
        size_t released = releases;
        fail_below = 64u * 1024u;
        void *result = NULL;
        assert(test_allocate(gc, sizes[size], sizeof(uintptr_t), NULL, &result) != NETWASM_GC_OK);
        fail_below = 0;
        assert(releases > released);
        assert(netwasm_gc_reserved_bytes(gc) == 0);
        uintptr_t *object = allocate(gc, sizes[size], &reference);
        kept[roots.count++] = (uintptr_t)object;
        netwasm_gc_collect(gc);
        assert(netwasm_gc_object_count(gc) == 1 && netwasm_gc_base(gc, (uintptr_t)object + 1) == (uintptr_t)object);
        netwasm_gc_destroy(gc);
    }
}

/* Code outside the collector bumps a class's run as the runtime does: each slot it passes is a zeroed object at once,
 * the slots not yet handed out are no objects, and the open run's objects and bytes count. A collection then frees
 * what died and returns what the run held: each is taken again, zeroed, before the heap grows, and no live object is
 * touched. */
static void runs_bumped_outside_and_returned_by_a_collection(void)
{
    enum { WORDS = 3 };
    uintptr_t kept[1];
    Roots roots = {kept, 0};
    NetWasmGc *gc = create(&roots);
    NetWasmGcRun *runs = netwasm_gc_allocation_runs(gc);
    assert(runs != NULL && netwasm_gc_allocation_runs(NULL) == NULL);
    size_t slot = NETWASM_ALLOCATION_SLOT(WORDS * sizeof(uintptr_t));
    assert(slot >= WORDS * sizeof(uintptr_t) + sizeof(size_t));
    NetWasmGcRun *run = &runs[(slot / NETWASM_ALLOCATION_ALIGNMENT - 1) * 2 + 1];
    uintptr_t *first = allocate(gc, WORDS, &reference);
    kept[roots.count++] = (uintptr_t)first;
    assert((unsigned char *)first + slot == run->cursor);
    uint64_t total = netwasm_gc_total_allocated_bytes(gc);
    uint64_t reserved = netwasm_gc_reserved_bytes(gc);
    static uintptr_t *bumped[128];
    size_t taken = 0;
    unsigned char *half = run->cursor + (size_t)(run->end - run->cursor) / slot / 2 * slot;
    while (run->cursor < half) {
        unsigned char *object = run->cursor;
        run->cursor += slot;
        for (size_t index = 0; index < slot - sizeof(size_t); index++) assert(object[index] == 0);
        test_record(object, WORDS, sizeof(uintptr_t), &reference);
        assert(netwasm_gc_base(gc, (uintptr_t)object + 1) == (uintptr_t)object);
        bumped[taken++] = (uintptr_t *)object;
    }
    unsigned char *held = run->cursor;
    unsigned char *end = run->end;
    assert(taken > 2 && held < end);
    assert(netwasm_gc_base(gc, (uintptr_t)held) == 0 && !netwasm_gc_contains(gc, (uintptr_t)held + 1));
    assert(netwasm_gc_object_count(gc) == taken + 1);
    assert(netwasm_gc_total_allocated_bytes(gc) == total + taken * slot);
    assert(netwasm_gc_live_bytes(gc) == (taken + 1) * slot);
    /* first, bumped[0], bumped[2], ... form a chain; the odd ones die. */
    first[0] = (uintptr_t)bumped[0];
    for (size_t index = 0; index + 2 < taken; index += 2) bumped[index][0] = (uintptr_t)bumped[index + 2];
    for (size_t index = 0; index < taken; index++) bumped[index][1] = 0x5a5a;
    netwasm_gc_collect(gc);
    assert(run->cursor == NULL && run->end == NULL);
    assert(netwasm_gc_object_count(gc) == 1 + (taken + 1) / 2);
    assert(netwasm_gc_live_bytes(gc) == (1 + (taken + 1) / 2) * slot);
    assert(netwasm_gc_total_allocated_bytes(gc) == total + taken * slot);
    assert(netwasm_gc_base(gc, (uintptr_t)held) == 0 && netwasm_gc_base(gc, (uintptr_t)bumped[1]) == 0);
    size_t freed = taken / 2 + (size_t)(end - held) / slot;
    static uintptr_t *again[128];
    for (size_t index = 0; index < freed; index++) {
        again[index] = allocate(gc, WORDS, &reference);
        unsigned char *object = (unsigned char *)again[index];
        bool former = object >= held && object < end && (size_t)(object - held) % slot == 0;
        for (size_t dead = 1; dead < taken && !former; dead += 2) former = again[index] == bumped[dead];
        for (size_t earlier = 0; earlier < index; earlier++) assert(again[earlier] != again[index]);
        assert(former);
    }
    assert(netwasm_gc_reserved_bytes(gc) == reserved);
    for (size_t index = 0; index < taken; index += 2) assert(bumped[index][1] == 0x5a5a);
    roots.count = 0;
    netwasm_gc_collect(gc);
    assert(netwasm_gc_object_count(gc) == 0 && netwasm_gc_live_bytes(gc) == 0);
    netwasm_gc_destroy(gc);
}

/* The largest object below the runtime's run limit has a run of its own, traced or not, and the next slot size past
 * the runs comes from the free lists without opening one. */
static void the_largest_run_slot_and_the_first_past_it(void)
{
    Roots roots = {NULL, 0};
    NetWasmGc *gc = create(&roots);
    NetWasmGcRun *runs = netwasm_gc_allocation_runs(gc);
    size_t classes = NETWASM_ALLOCATION_RUN_CLASSES;
    void *past = NULL;
    assert(netwasm_gc_allocate(gc, classes * NETWASM_ALLOCATION_ALIGNMENT, true, &past) == NETWASM_GC_OK);
    test_record(past, 1, classes * NETWASM_ALLOCATION_ALIGNMENT, NULL);
    for (size_t index = 0; index < 2 * classes; index++) assert(runs[index].cursor == NULL && runs[index].end == NULL);
    size_t bytes = NETWASM_ALLOCATION_RUN_LIMIT - 1;
    size_t slot = NETWASM_ALLOCATION_SLOT(bytes);
    assert(slot / NETWASM_ALLOCATION_ALIGNMENT == classes);
    for (size_t traced = 0; traced < 2; traced++) {
        void *object = NULL;
        assert(netwasm_gc_allocate(gc, bytes, traced != 0, &object) == NETWASM_GC_OK);
        test_record(object, 1, bytes, NULL);
        NetWasmGcRun *run = &runs[(classes - 1) * 2 + traced];
        assert((unsigned char *)object + slot == run->cursor && run->cursor <= run->end);
        for (size_t index = 0; index < bytes; index++) assert(((unsigned char *)object)[index] == 0);
        assert(netwasm_gc_base(gc, (uintptr_t)object + bytes) == (uintptr_t)object);
    }
    assert(netwasm_gc_object_count(gc) == 3);
    netwasm_gc_collect(gc);
    assert(netwasm_gc_object_count(gc) == 0);
    netwasm_gc_destroy(gc);
}

static void interior_and_endpoint_roots(void)
{
    uintptr_t values[3];
    Roots roots = {values, 3};
    NetWasmGc *gc = create(&roots);
    uintptr_t *small = allocate(gc, 4, NULL);
    uintptr_t *large = allocate(gc, 2000, &reference);
    uintptr_t *child = allocate(gc, 1, NULL);
    uintptr_t *dead = allocate(gc, 2000, NULL);
    large[1999] = (uintptr_t)child;
    values[0] = (uintptr_t)(small + 4);
    values[1] = (uintptr_t)large + 4321;
    values[2] = 0;
    assert(netwasm_gc_base(gc, values[0]) == (uintptr_t)small);
    assert(netwasm_gc_base(gc, (uintptr_t)(large + 2000)) == (uintptr_t)large);
    netwasm_gc_collect(gc);
    assert(netwasm_gc_object_count(gc) == 3);
    assert(netwasm_gc_contains(gc, (uintptr_t)child) && !netwasm_gc_contains(gc, (uintptr_t)dead));
    values[0] = values[1] = 0;
    netwasm_gc_collect(gc);
    assert(netwasm_gc_object_count(gc) == 0);
    netwasm_gc_destroy(gc);
}

static void seeded_reachability(void)
{
    uint32_t seed = 1234567;
    for (int iteration = 0; iteration < 50; iteration++) {
        uintptr_t published[3];
        Roots roots = {published, 3};
        NetWasmGc *gc = create(&roots);
        uintptr_t *nodes[96];
        unsigned edges[96];
        bool reachable[96] = {0};
        for (int index = 0; index < 96; index++)
            nodes[index] = allocate(gc, 1 + (size_t)index % 5, &reference);
        for (int index = 0; index < 96; index++) {
            seed = seed * 1664525u + 1013904223u;
            edges[index] = seed % 97;
            nodes[index][0] = edges[index] < 96 ? (uintptr_t)nodes[edges[index]] : 0;
        }
        const unsigned starts[] = {0, 31, 80};
        for (size_t index = 0; index < 3; index++)
            for (unsigned node = starts[index]; node < 96 && !reachable[node]; node = edges[node])
                reachable[node] = true;
        published[0] = (uintptr_t)nodes[0];
        published[1] = (uintptr_t)nodes[31] + 1;
        published[2] = (uintptr_t)nodes[80];
        netwasm_gc_collect(gc);
        size_t expected = 0;
        for (int index = 0; index < 96; index++) {
            assert(netwasm_gc_contains(gc, (uintptr_t)nodes[index]) == reachable[index]);
            expected += reachable[index];
        }
        assert(netwasm_gc_object_count(gc) == expected);
        netwasm_gc_destroy(gc);
    }
}

/* An idle embedder's collection is worth its while once the heap has grown by a quarter of the minimum
 * budget and by half of what survived the last collection. */
static void idle_collects_once_the_heap_has_grown_enough(void)
{
    NetWasmGc *gc = NULL;
    assert(netwasm_gc_create(allocate_memory, release_memory, 1024 * 1024, &gc) == NETWASM_GC_OK);
    assert(!netwasm_gc_collect_when_idle(gc));
    for (size_t index = 0; index < 50; index++) {
        void *object = NULL;
        assert(test_allocate(gc, 3000, 1, NULL, &object) == NETWASM_GC_OK);
    }
    assert(!netwasm_gc_collect_when_idle(gc));
    for (size_t index = 0; index < 50; index++) {
        void *object = NULL;
        assert(test_allocate(gc, 3000, 1, NULL, &object) == NETWASM_GC_OK);
    }
    assert(netwasm_gc_collect_when_idle(gc));
    assert(netwasm_gc_collection_count(gc) == 1);
    assert(!netwasm_gc_collect_when_idle(gc));
    assert(!netwasm_gc_collect_when_idle(NULL));
    netwasm_gc_destroy(gc);
}

/* A quiet embedder's collection runs whatever the growth and reports the share of the heap it freed. */
static void quiet_collects_whatever_the_growth_and_reports_what_it_freed(void)
{
    uintptr_t kept[8];
    Roots roots = {kept, 0};
    NetWasmGc *gc = create(&roots);
    assert(netwasm_gc_collect_when_quiet(gc) == 0);
    for (size_t index = 0; index < 8; index++) kept[index] = (uintptr_t)allocate(gc, 16, NULL);
    for (size_t index = 0; index < 8; index++) (void)allocate(gc, 16, NULL);
    /* Eight objects are rooted and eight are not: about half is freed. */
    roots.count = 8;
    unsigned half = netwasm_gc_collect_when_quiet(gc);
    assert(half > 1 + 255 / 2 - 16 && half < 1 + 255 / 2 + 16);
    /* What stays is traced and nothing is freed. */
    assert(netwasm_gc_collect_when_quiet(gc) == 1);
    /* Dropped without allocating: the next quiet collection frees all of it, and then there is nothing. */
    roots.count = 0;
    assert(netwasm_gc_collect_when_quiet(gc) == 256);
    assert(netwasm_gc_collect_when_quiet(gc) == 0);
    assert(netwasm_gc_collection_count(gc) == 3);
    assert(netwasm_gc_collect_when_quiet(NULL) == 0);
    /* One generation, which every collection collects. */
    assert(netwasm_gc_oldest_generation_collection_count(gc) == 3);
    kept[0] = (uintptr_t)allocate(gc, 16, NULL);
    roots.count = 1;
    netwasm_gc_collect(gc);
    assert(netwasm_gc_object_generation(gc, kept[0]) == 0);
    netwasm_gc_destroy(gc);
}

int main(void)
{
    deep_chain_with_and_without_a_stack();
    freed_slots_are_reused_zeroed();
    freed_slots_of_several_chunks_are_reused_in_their_chunks(1, 4);
    freed_slots_of_several_chunks_are_reused_in_their_chunks(40, 48);
    a_chunk_whose_area_cannot_be_recorded_is_released();
    runs_bumped_outside_and_returned_by_a_collection();
    the_largest_run_slot_and_the_first_past_it();
    interior_and_endpoint_roots();
    seeded_reachability();
    idle_collects_once_the_heap_has_grown_enough();
    quiet_collects_whatever_the_growth_and_reports_what_it_freed();
    assert(allocations == releases);
    return 0;
}
