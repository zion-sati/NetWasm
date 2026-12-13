// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Compiled with NWGC_VECTOR_ALIGNMENT above the host's max_align_t and NWGC_LARGE_ALIGNMENT above that, over a backing
// allocator that hands out memory only NWGC_ALIGNMENT aligned, so arenas and large objects start past their
// allocation's first bytes as on wasm32, and a large object aligned only as a slot fails.
#include "../../src/NetWasm.Runtime/collector/netwasm/netwasm_gc.c"
#include "netwasm_gc_test_layouts.h"
#include <assert.h>

_Static_assert(NWGC_VECTOR_ALIGNMENT > NWGC_ALIGNMENT && NWGC_LARGE_ALIGNMENT > NWGC_VECTOR_ALIGNMENT,
               "the contract reaches the aligning offsets and tells a large object's from a slot's");

#define BACKING_SLOTS 64u

typedef struct {
    unsigned char *base;
    unsigned char *handed;
    size_t bytes;
    size_t alignment;
} Backing;

static Backing backings[BACKING_SLOTS];
static size_t outstanding;

/* Memory exactly NWGC_ALIGNMENT past a NWGC_VECTOR_ALIGNMENT boundary, which meets every alignment the collector
 * asks for, filled so a missed zeroing shows. */
static void *misaligned_backing(size_t bytes, size_t alignment)
{
    assert(alignment <= NWGC_ALIGNMENT);
    unsigned char *base = aligned_alloc(NWGC_VECTOR_ALIGNMENT, bytes + NWGC_VECTOR_ALIGNMENT * 2);
    assert(base != NULL);
    memset(base, 0xA5, bytes + NWGC_VECTOR_ALIGNMENT * 2);
    unsigned char *handed = base + NWGC_ALIGNMENT;
    for (size_t index = 0; index < BACKING_SLOTS; index++) {
        if (backings[index].base == NULL) {
            backings[index] = (Backing){base, handed, bytes, alignment};
            outstanding++;
            return handed;
        }
    }
    assert(!"backing slots exhausted");
    return NULL;
}

/* Every release returns the pointer, size and alignment its allocation handed out. */
static void release_misaligned(void *value, size_t bytes, size_t alignment)
{
    for (size_t index = 0; index < BACKING_SLOTS; index++) {
        if (backings[index].handed == value) {
            assert(backings[index].bytes == bytes && backings[index].alignment == alignment);
            free(backings[index].base);
            backings[index] = (Backing){0};
            outstanding--;
            return;
        }
    }
    assert(!"released memory that was never handed out");
}

static void trace_root(NetWasmGc *gc, void *state)
{
    netwasm_gc_mark(gc, *(uintptr_t *)state);
}

static void large_objects_start_aligned_and_release_their_allocation(void)
{
    NetWasmGc *gc = NULL;
    assert(netwasm_gc_create(misaligned_backing, release_misaligned, 1024 * 1024, &gc) == NETWASM_GC_OK);
    size_t bytes = NWGC_SMALL_LIMIT * 16 + 3;
    void *object = NULL;
    assert(test_allocate(gc, 1, bytes, NULL, &object) == NETWASM_GC_OK);
    assert((uintptr_t)object % NWGC_LARGE_ALIGNMENT == 0);
    for (size_t offset = 0; offset < bytes; offset++) assert(((unsigned char *)object)[offset] == 0);
    assert(netwasm_gc_base(gc, (uintptr_t)object) == (uintptr_t)object);
    assert(netwasm_gc_base(gc, (uintptr_t)object + bytes - 1) == (uintptr_t)object);
    assert(netwasm_gc_base(gc, (uintptr_t)object + bytes) == (uintptr_t)object);
    assert(netwasm_gc_live_bytes(gc) == bytes);

    void *uninitialized = NULL;
    assert(netwasm_gc_allocate_uninitialized(gc, bytes, &uninitialized) == NETWASM_GC_OK);
    assert((uintptr_t)uninitialized % NWGC_LARGE_ALIGNMENT == 0);
    memset(uninitialized, 0x5A, bytes);

    uintptr_t root = (uintptr_t)object;
    netwasm_gc_set_root_tracer(gc, trace_root, &root);
    netwasm_gc_collect(gc);
    assert(netwasm_gc_object_count(gc) == 1);
    assert(netwasm_gc_base(gc, (uintptr_t)object + bytes / 2) == (uintptr_t)object);

    root = 0;
    netwasm_gc_collect(gc);
    assert(netwasm_gc_object_count(gc) == 0);
    netwasm_gc_destroy(gc);
    assert(outstanding == 0);
}

/* Every class past the runs fits its block with its first slot on NWGC_VECTOR_ALIGNMENT, and no further slot fits. */
static void classes_past_the_runs_fit_on_vector_alignment(void)
{
    for (size_t stride = NWGC_ALIGNMENT; stride <= NWGC_SMALL_LIMIT; stride += NWGC_ALIGNMENT) {
        size_t slot_bytes;
        assert(slot_size(stride - 1, &slot_bytes));
        if (slot_bytes != stride) {
            assert(stride > NETWASM_ALLOCATION_RUN_LIMIT && slot_bytes % NWGC_VECTOR_ALIGNMENT == 0);
            continue;
        }
        size_t words, offset;
        size_t slots = block_slot_count(stride, &words, &offset);
        assert(slots > 0 && offset % slot_alignment(stride) == 0 && offset + slots * stride <= NWGC_BLOCK_BYTES);
        if (stride > NETWASM_ALLOCATION_RUN_LIMIT) assert(offset % NWGC_VECTOR_ALIGNMENT == 0);
    }
}

/* Objects from the run limit to the small limit start on NWGC_VECTOR_ALIGNMENT, through the collector's own
 * allocation and through a bump of its open run. */
static void slots_past_the_runs_start_aligned(void)
{
    NetWasmGc *gc = NULL;
    assert(netwasm_gc_create(misaligned_backing, release_misaligned, 1024 * 1024, &gc) == NETWASM_GC_OK);
    for (size_t bytes = NETWASM_ALLOCATION_RUN_LIMIT; bytes < NWGC_SMALL_LIMIT; bytes += 24) {
        /* The allocation opens its class's run, so where a run holds more than one slot, a bump that follows finds
         * the same class's slots. */
        size_t bumps = 0;
        for (int copy = 0; copy < 3; copy++) {
            void *object = NULL;
            assert(test_allocate(gc, 1, bytes, NULL, &object) == NETWASM_GC_OK);
            assert((uintptr_t)object % NWGC_VECTOR_ALIGNMENT == 0);
            void *bumped = test_try_allocate_available(gc, 1, bytes, NULL);
            if (bumped == NULL) continue;
            bumps++;
            assert((uintptr_t)bumped % NWGC_VECTOR_ALIGNMENT == 0);
        }
        size_t slot_bytes;
        assert(slot_size(bytes, &slot_bytes));
        assert(bumps > 0 || NWGC_RUN_BYTES / slot_bytes < 2);
    }
    netwasm_gc_destroy(gc);
    assert(outstanding == 0);
}

int main(void)
{
    classes_past_the_runs_fit_on_vector_alignment();
    large_objects_start_aligned_and_release_their_allocation();
    slots_past_the_runs_start_aligned();
    return 0;
}
