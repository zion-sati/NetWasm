/* Compact collector for NetWasm (https://www.netwasm.com)
 * Copyright (c) 2026 Zion Sati
 * SPDX-License-Identifier: Apache-2.0
 */
/* Compact is NetWasm's size-first collector: a non-moving mark-sweep behind
 * NetWasmGC's interface (netwasm_gc.h), so the two share their runtime
 * adapters and lifetime layer. Small objects are packed into 64 KiB chunks,
 * each behind a one-word header holding its slot size and its mark, traced and
 * free flags. A bitmap per chunk records where objects start, so any address
 * resolves to its object. Objects over 4 KiB are allocated singly. Marking
 * uses a stack that grows on demand, and rescans the heap for marked objects
 * if it cannot grow.
 *
 * A sweep joins each stretch of dead objects and free space into one free
 * span and lists it by size. Allocation takes the smallest listed span that
 * fits, or a new chunk, and gives back what it does not use. An object below
 * NETWASM_ALLOCATION_RUN_LIMIT comes from a run (collector_allocation.h): a
 * stretch of a span, zeroed and charged to the heap at once, whose slots the
 * runtime takes by bumping its cursor without calling in. The slots taken get
 * their headers and start bits when the run is formatted: when it refills,
 * before a collection, and before anything resolves an address. */
#include "netwasm_gc.h"

#include <stdalign.h>
#include <string.h>

#ifndef NETWASM_GC_COMPACT
#error "compact_gc.c builds the Compact collector; define NETWASM_GC_COMPACT."
#endif
#ifdef NETWASM_GC_STATISTICS
#error "NetWasmGC statistics describe its blocks; Compact has none."
#endif

#define CHUNK_BYTES (64u * 1024u)
#define SMALL_LIMIT (4u * 1024u)
#define ALIGNMENT alignof(max_align_t)
#define GRANULES (CHUNK_BYTES / ALIGNMENT)
#define WORD_BITS (sizeof(uintptr_t) * 8u)
#define HEADER sizeof(size_t)
/* Header flags share the slot size's word; sizes are multiples of ALIGNMENT. */
#define MARKED ((size_t)1)
#define TRACED ((size_t)2)
#define FREE ((size_t)4)
#define FLAGS (MARKED | TRACED | FREE)
_Static_assert(ALIGNMENT > FLAGS && ALIGNMENT >= HEADER, "the header must fit a granule and leave flag bits");

/* A chunk's slots start where the first object is aligned behind its header,
 * and end at the last whole granule. */
#define FIRST_SLOT (ALIGNMENT - HEADER)
#define SLOT_SPACE ((CHUNK_BYTES - FIRST_SLOT) / ALIGNMENT * ALIGNMENT)
/* The slot of an object of `bytes`, header included; at least one byte. */
#define SLOT_BYTES(bytes) ((HEADER + ((bytes) == 0 ? 1 : (bytes)) + ALIGNMENT - 1) & ~(size_t)(ALIGNMENT - 1))
#define SMALL_SLOT_LIMIT SLOT_BYTES(SMALL_LIMIT)
/* A listed free span holds its header and the next span's address. */
#define SPAN_MINIMUM ((HEADER + sizeof(unsigned char *) + ALIGNMENT - 1) & ~(size_t)(ALIGNMENT - 1))
/* One list per span size up to the largest small slot, and one for every larger span. */
#define SPAN_LISTS (SMALL_SLOT_LIMIT / ALIGNMENT + 1)
#define SPAN_WORDS ((SPAN_LISTS + WORD_BITS - 1) / WORD_BITS)
#define RUN_CLASSES NETWASM_ALLOCATION_RUN_CLASSES
/* The bytes a run takes at once. Stress collects before every allocation, so a
 * run there is one slot: a longer one would be zeroed only to be swept. */
#ifdef NETWASM_GC_STRESS
#define RUN_BYTES ((size_t)0)
#else
#define RUN_BYTES ((size_t)1024)
#endif

_Static_assert(NETWASM_ALLOCATION_ALIGNMENT == ALIGNMENT,
               "runs are aligned as Compact's slots are");
_Static_assert(NETWASM_ALLOCATION_SLOT(1) == SLOT_BYTES(1) &&
                   NETWASM_ALLOCATION_SLOT(NETWASM_ALLOCATION_RUN_LIMIT - 1) ==
                       SLOT_BYTES(NETWASM_ALLOCATION_RUN_LIMIT - 1),
               "the runtime's run slot is Compact's slot, header included");
_Static_assert(RUN_CLASSES * ALIGNMENT == SLOT_BYTES(NETWASM_ALLOCATION_RUN_LIMIT - 1),
               "every object below the run limit has a run class");
_Static_assert(SMALL_SLOT_LIMIT <= SLOT_SPACE, "a chunk holds the largest small slot");

/* A chunk's data, or a large object's payload, in address order. */
typedef struct {
    uintptr_t start;
    uintptr_t end;
    bool large;
} Area;

typedef struct Chunk {
    Area area;
    /* While a sweep runs, the next chunk it found empty. */
    struct Chunk *next_empty;
    uintptr_t starts[GRANULES / WORD_BITS];
    max_align_t alignment;
    unsigned char data[];
} Chunk;

typedef struct {
    Area area;
    size_t allocation_bytes;
    max_align_t alignment;
    unsigned char data[];
} Large;

struct NetWasmGc {
    NetWasmGcAllocate allocate;
    NetWasmGcRelease release;
    NetWasmGcTraceRoots trace_roots;
    void *root_state;
    NetWasmGcCompleteMark complete_mark;
    void *mark_state;
    Area **areas;
    size_t area_count;
    size_t area_capacity;
    /* The chunk that last held a span taken for allocation. */
    Chunk *recent;
    /* Free spans by size, through their headers; a bit per nonempty list. */
    unsigned char *spans[SPAN_LISTS];
    uintptr_t span_lists[SPAN_WORDS];
    /* The runs the runtime bumps, [slot / ALIGNMENT - 1][contains references].
     * Behind each run's cursor, the slots before `formatted` have headers and
     * start bits, and those after it are taken but not yet formatted. */
    NetWasmGcRun runs[RUN_CLASSES][2];
    unsigned char *formatted[RUN_CLASSES][2];
    Chunk *run_chunks[RUN_CLASSES][2];
    unsigned char **stack;
    size_t stack_count;
    size_t stack_capacity;
    /* Formatted objects; a run's whole stretch is occupied from when it opens. */
    size_t object_count;
    size_t occupied_bytes;
    size_t backing_bytes;
    size_t minimum_collection_budget;
    size_t next_collection;
    /* What the heap occupied after the last collection. */
    size_t survived_bytes;
    uint64_t collections;
    uint64_t allocated_bytes;
    bool collecting;
    bool overflowed;
};

static size_t *header(unsigned char *object) { return (size_t *)(void *)object - 1; }

static size_t highest_bit(uintptr_t bits)
{
#if UINTPTR_MAX == UINT32_MAX
    return 31u - (size_t)__builtin_clz((unsigned)bits);
#else
    return 63u - (size_t)__builtin_clzll((unsigned long long)bits);
#endif
}

static size_t lowest_bit(uintptr_t bits)
{
#if UINTPTR_MAX == UINT32_MAX
    return (size_t)__builtin_ctz((unsigned)bits);
#else
    return (size_t)__builtin_ctzll((unsigned long long)bits);
#endif
}

static unsigned char *chunk_slots(Chunk *chunk) { return chunk->data + FIRST_SLOT; }
static unsigned char *chunk_limit(Chunk *chunk) { return chunk->data + FIRST_SLOT + SLOT_SPACE; }

/* Sweeps clear every start bit and set the survivors' again. */
static void set_start(Chunk *chunk, unsigned char *object)
{
    size_t granule = (size_t)(object - chunk->data) / ALIGNMENT;
    chunk->starts[granule / WORD_BITS] |= (uintptr_t)1 << (granule % WORD_BITS);
}

/* The object a precise address names: its start, inside it, or one past it. */
static unsigned char *resolve_in(const Area *area, uintptr_t address)
{
    unsigned char *object;
    size_t bytes;
    if (area->large) {
        object = ((Large *)(uintptr_t)area)->data + ALIGNMENT;
        bytes = (size_t)(area->end - area->start);
    } else {
        const Chunk *chunk = (const Chunk *)area;
        size_t granule = (size_t)(address - area->start) / ALIGNMENT;
        if (granule >= GRANULES) granule = GRANULES - 1;
        size_t word = granule / WORD_BITS;
        uintptr_t bits = chunk->starts[word] & (UINTPTR_MAX >> (WORD_BITS - 1 - granule % WORD_BITS));
        while (bits == 0) {
            if (word == 0) return NULL;
            bits = chunk->starts[--word];
        }
        object = (unsigned char *)chunk->data + (word * WORD_BITS + highest_bit(bits)) * ALIGNMENT;
        if ((uintptr_t)object == address) return object;
        NetWasmCollectorLayout layout;
        collector_object_layout(object, &layout);
        bytes = layout.fixed_bytes + layout.element_count * layout.element_size;
    }
    uintptr_t first = (uintptr_t)object;
    return address >= first && address - first <= bytes ? object : NULL;
}

/* The number of areas that start at or before address. */
static size_t areas_before(const NetWasmGc *gc, uintptr_t address)
{
    size_t low = 0, high = gc->area_count;
    while (low < high) {
        size_t middle = low + (high - low) / 2;
        if (gc->areas[middle]->start <= address) low = middle + 1;
        else high = middle;
    }
    return low;
}

static unsigned char *resolve(const NetWasmGc *gc, uintptr_t address)
{
    size_t low = areas_before(gc, address);
    /* An object's end can be the next area's start. */
    for (size_t index = low; index > 0 && index + 2 > low; index--) {
        const Area *area = gc->areas[index - 1];
        if (address > area->end) return NULL;
        unsigned char *object = resolve_in(area, address);
        if (object != NULL) return object;
    }
    return NULL;
}

static bool insert_area(NetWasmGc *gc, Area *area)
{
    if (gc->area_count == gc->area_capacity) {
        size_t capacity = gc->area_capacity == 0 ? 16 : gc->area_capacity * 2;
        if (capacity > SIZE_MAX / sizeof(Area *)) return false;
        Area **areas = gc->allocate(capacity * sizeof(Area *), alignof(Area *));
        if (areas == NULL) return false;
        if (gc->areas != NULL) {
            memcpy(areas, gc->areas, gc->area_count * sizeof(Area *));
            gc->release(gc->areas, gc->area_capacity * sizeof(Area *), alignof(Area *));
        }
        gc->areas = areas;
        gc->area_capacity = capacity;
    }
    size_t index = gc->area_count;
    while (index > 0 && gc->areas[index - 1]->start > area->start) {
        gc->areas[index] = gc->areas[index - 1];
        index--;
    }
    gc->areas[index] = area;
    gc->area_count++;
    return true;
}

/* The chunk holding a slot: most spans come from the chunk the last one did. */
static Chunk *chunk_of(NetWasmGc *gc, unsigned char *slot)
{
    Chunk *chunk = gc->recent;
    if (chunk == NULL || (uintptr_t)slot - chunk->area.start >= CHUNK_BYTES) {
        chunk = (Chunk *)gc->areas[areas_before(gc, (uintptr_t)slot) - 1];
        gc->recent = chunk;
    }
    return chunk;
}

static size_t span_list(size_t bytes)
{
    size_t granules = bytes / ALIGNMENT;
    return granules < SPAN_LISTS ? granules - 1 : SPAN_LISTS - 1;
}

/* Marks the bytes from slot free, as one span, and lists it if it can hold
 * its link. A shorter span waits for a sweep to join it to its neighbors. */
static void free_span(NetWasmGc *gc, unsigned char *slot, size_t bytes)
{
    *(size_t *)(void *)slot = bytes | FREE;
    if (bytes < SPAN_MINIMUM) return;
    size_t list = span_list(bytes);
    memcpy(slot + HEADER, &gc->spans[list], sizeof(unsigned char *));
    gc->spans[list] = slot;
    gc->span_lists[list / WORD_BITS] |= (uintptr_t)1 << (list % WORD_BITS);
}

/* Takes a stretch of whole `bytes` slots (bytes at most SMALL_SLOT_LIMIT), up
 * to `wanted`, from the smallest listed span that holds one slot, or from a new
 * chunk, and frees the rest of the span. *taken is the stretch's length. */
static unsigned char *take_span(NetWasmGc *gc, size_t bytes, size_t wanted, size_t *taken, Chunk **chunk)
{
    size_t list = span_list(bytes);
    size_t word = list / WORD_BITS;
    uintptr_t bits = gc->span_lists[word] & (UINTPTR_MAX << (list % WORD_BITS));
    while (bits == 0 && ++word < SPAN_WORDS) bits = gc->span_lists[word];
    unsigned char *slot;
    size_t span;
    if (bits != 0) {
        list = word * WORD_BITS + lowest_bit(bits);
        slot = gc->spans[list];
        memcpy(&gc->spans[list], slot + HEADER, sizeof(unsigned char *));
        /* An uninitialized object never reads the heap's own addresses. */
        memset(slot + HEADER, 0, sizeof(void *));
        if (gc->spans[list] == NULL) gc->span_lists[word] &= ~((uintptr_t)1 << (list % WORD_BITS));
        span = *(size_t *)(void *)slot & ~FLAGS;
        *chunk = chunk_of(gc, slot);
    } else {
        Chunk *fresh = gc->allocate(sizeof(Chunk) + CHUNK_BYTES, ALIGNMENT);
        if (fresh == NULL) return NULL;
        memset(fresh, 0, sizeof(Chunk));
        fresh->area.start = (uintptr_t)fresh->data;
        fresh->area.end = (uintptr_t)fresh->data + CHUNK_BYTES;
        if (!insert_area(gc, &fresh->area)) {
            gc->release(fresh, sizeof(Chunk) + CHUNK_BYTES, ALIGNMENT);
            return NULL;
        }
        gc->backing_bytes += sizeof(Chunk) + CHUNK_BYTES;
        gc->recent = fresh;
        slot = chunk_slots(fresh);
        span = SLOT_SPACE;
        *chunk = fresh;
    }
    /* A run takes whole slots; anything else takes `bytes`. */
    size_t take = span < wanted ? span / bytes * bytes : wanted;
    if (take < span) free_span(gc, slot + take, span - take);
    *taken = take;
    return slot;
}

/* Gives the run's taken slots their headers and start bits, and counts them. */
static void format_run(NetWasmGc *gc, size_t class_index, size_t traced)
{
    NetWasmGcRun *run = &gc->runs[class_index][traced];
    unsigned char *object = gc->formatted[class_index][traced];
    if (object == run->cursor) return;
    size_t size = (class_index + 1) * ALIGNMENT;
    size_t word = size | (traced ? TRACED : 0);
    Chunk *chunk = gc->run_chunks[class_index][traced];
    size_t count = (size_t)(run->cursor - object) / size;
    for (; object != run->cursor; object += size) {
        *header(object) = word;
        set_start(chunk, object);
    }
    gc->formatted[class_index][traced] = object;
    gc->object_count += count;
    gc->allocated_bytes += (uint64_t)count * (size - HEADER);
}

/* Formats the run and frees what it has not handed out. */
static void close_run(NetWasmGc *gc, size_t class_index, size_t traced)
{
    NetWasmGcRun *run = &gc->runs[class_index][traced];
    if (run->cursor == NULL) return;
    format_run(gc, class_index, traced);
    size_t unused = (size_t)(run->end - run->cursor);
    if (unused != 0) {
        free_span(gc, run->cursor - HEADER, unused);
        gc->occupied_bytes -= unused;
    }
    run->cursor = run->end = NULL;
    gc->formatted[class_index][traced] = NULL;
    gc->run_chunks[class_index][traced] = NULL;
}

static void format_runs(NetWasmGc *gc)
{
    for (size_t index = 0; index < RUN_CLASSES; index++) {
        format_run(gc, index, 0);
        format_run(gc, index, 1);
    }
}

/* The objects and bytes taken from open runs and not yet formatted, and the
 * bytes the runs hold but have not handed out. */
static void open_runs(const NetWasmGc *gc, size_t *objects, uint64_t *payload, size_t *unused)
{
    *objects = 0;
    *payload = 0;
    *unused = 0;
    for (size_t index = 0; index < RUN_CLASSES; index++) {
        size_t size = (index + 1) * ALIGNMENT;
        for (size_t traced = 0; traced < 2; traced++) {
            /* Closed runs are null throughout. */
            uintptr_t cursor = (uintptr_t)gc->runs[index][traced].cursor;
            size_t count = (size_t)(cursor - (uintptr_t)gc->formatted[index][traced]) / size;
            *objects += count;
            *payload += (uint64_t)count * (size - HEADER);
            *unused += (size_t)((uintptr_t)gc->runs[index][traced].end - cursor);
        }
    }
}

/* What the heap holds: every byte charged, less what open runs still hold. */
static size_t live_bytes(const NetWasmGc *gc)
{
    size_t objects, unused;
    uint64_t payload;
    open_runs(gc, &objects, &payload, &unused);
    return gc->occupied_bytes - unused;
}

/* Queries that resolve addresses see the objects runs have handed out. The
 * collector is never a const object; only these queries see it as one. */
static void format_before_query(const NetWasmGc *gc)
{
    if (!gc->collecting) format_runs((NetWasmGc *)(uintptr_t)gc);
}

static void collect_if_due(NetWasmGc *gc, size_t size)
{
#ifdef NETWASM_GC_STRESS
    // Qualification only: collect before every allocation, so a reference
    // held without a root is freed at the first chance.
    (void)size;
    if (gc->occupied_bytes != 0) netwasm_gc_collect(gc);
#else
    if ((size >= gc->next_collection || gc->occupied_bytes >= gc->next_collection - size) &&
        gc->occupied_bytes != 0) netwasm_gc_collect(gc);
#endif
}

/* Opens a new run of the class: zeroed, and charged to the heap whole. */
static bool refill_run(NetWasmGc *gc, size_t class_index, size_t traced)
{
    size_t size = (class_index + 1) * ALIGNMENT;
    const size_t run_bytes = RUN_BYTES;
    size_t wanted = run_bytes > size ? run_bytes / size * size : size;
    close_run(gc, class_index, traced);
    collect_if_due(gc, wanted);
    size_t taken;
    Chunk *chunk;
    unsigned char *slot = take_span(gc, size, wanted, &taken, &chunk);
    if (slot == NULL) return false;
    memset(slot, 0, taken);
    gc->occupied_bytes += taken;
    NetWasmGcRun *run = &gc->runs[class_index][traced];
    run->cursor = slot + HEADER;
    run->end = slot + HEADER + taken;
    gc->formatted[class_index][traced] = run->cursor;
    gc->run_chunks[class_index][traced] = chunk;
    return true;
}

/* A small object outside the runs: one slot from a span. */
static unsigned char *allocate_slot(NetWasmGc *gc, size_t size, bool contains_references, bool zero)
{
    collect_if_due(gc, size);
    size_t taken;
    Chunk *chunk;
    unsigned char *slot = take_span(gc, size, size, &taken, &chunk);
    if (slot == NULL) return NULL;
    unsigned char *object = slot + HEADER;
    *header(object) = size | (contains_references ? TRACED : 0);
    set_start(chunk, object);
    if (zero) memset(object, 0, size - HEADER);
    gc->object_count++;
    gc->occupied_bytes += size;
    return object;
}

static unsigned char *allocate_large(NetWasmGc *gc, size_t bytes, bool contains_references, bool zero)
{
    size_t allocation_bytes = (sizeof(Large) + ALIGNMENT + bytes + ALIGNMENT - 1) & ~(ALIGNMENT - 1);
    collect_if_due(gc, allocation_bytes);
    Large *large = gc->allocate(allocation_bytes, ALIGNMENT);
    if (large == NULL) return NULL;
    unsigned char *object = large->data + ALIGNMENT;
    large->area = (Area){(uintptr_t)object, (uintptr_t)object + bytes, true};
    large->allocation_bytes = allocation_bytes;
    if (!insert_area(gc, &large->area)) {
        gc->release(large, allocation_bytes, ALIGNMENT);
        return NULL;
    }
    gc->backing_bytes += allocation_bytes;
    *header(object) = allocation_bytes | (contains_references ? TRACED : 0);
    if (zero) memset(object, 0, bytes);
    gc->object_count++;
    gc->occupied_bytes += allocation_bytes;
    return object;
}

void *netwasm_gc_try_allocate_available(NetWasmGc *gc, size_t bytes, bool contains_references)
{
    if (gc == NULL || bytes == 0 || bytes >= NETWASM_ALLOCATION_RUN_LIMIT) return NULL;
    size_t size = SLOT_BYTES(bytes);
    NetWasmGcRun *run = &gc->runs[size / ALIGNMENT - 1][contains_references];
    /* Collection closes every run, so this never succeeds while collecting. */
    if ((uintptr_t)run->end - (uintptr_t)run->cursor < size) return NULL;
    unsigned char *object = run->cursor;
    run->cursor = object + size;
    return object;
}

static inline __attribute__((always_inline)) NetWasmGcResult allocate_object(
    NetWasmGc *gc,
    size_t bytes,
    bool contains_references,
    bool zero,
    void **result)
{
    if (gc == NULL || result == NULL || gc->collecting) return NETWASM_GC_INVALID_ARGUMENT;
    if (bytes > SIZE_MAX - HEADER - ALIGNMENT * 2 - sizeof(Large)) return NETWASM_GC_SIZE_OVERFLOW;
    size_t size = SLOT_BYTES(bytes);
    unsigned char *object;
    if (zero && bytes < NETWASM_ALLOCATION_RUN_LIMIT) {
        size_t class_index = size / ALIGNMENT - 1, traced = contains_references ? 1 : 0;
        NetWasmGcRun *run = &gc->runs[class_index][traced];
        /* Under stress every run is one slot, so this refills and collects. */
        if ((uintptr_t)run->end - (uintptr_t)run->cursor < size && !refill_run(gc, class_index, traced))
            return NETWASM_GC_OUT_OF_MEMORY;
        object = run->cursor;
        run->cursor = object + size;
    } else {
        object = size <= SMALL_SLOT_LIMIT
            ? allocate_slot(gc, size, contains_references, zero)
            : allocate_large(gc, bytes, contains_references, zero);
        if (object == NULL) return NETWASM_GC_OUT_OF_MEMORY;
        gc->allocated_bytes += bytes;
    }
    *result = object;
    return NETWASM_GC_OK;
}

NetWasmGcResult netwasm_gc_allocate(
    NetWasmGc *gc,
    size_t bytes,
    bool contains_references,
    void **result)
{
    return allocate_object(gc, bytes, contains_references, true, result);
}

NetWasmGcResult netwasm_gc_allocate_uninitialized(
    NetWasmGc *gc,
    size_t bytes,
    void **result)
{
    return allocate_object(gc, bytes, false, false, result);
}

static void push(NetWasmGc *gc, unsigned char *object)
{
    if (gc->stack_count == gc->stack_capacity) {
        size_t capacity = gc->stack_capacity == 0 ? 256 : gc->stack_capacity * 2;
        unsigned char **stack = capacity <= SIZE_MAX / sizeof(*stack)
            ? gc->allocate(capacity * sizeof(*stack), alignof(unsigned char *)) : NULL;
        /* Marked but untraced objects are found again by the rescan. */
        if (stack == NULL) {
            gc->overflowed = true;
            return;
        }
        if (gc->stack != NULL) {
            memcpy(stack, gc->stack, gc->stack_count * sizeof(*stack));
            gc->release(gc->stack, gc->stack_capacity * sizeof(*stack), alignof(unsigned char *));
        }
        gc->stack = stack;
        gc->stack_capacity = capacity;
    }
    gc->stack[gc->stack_count++] = object;
}

static bool mark_object(NetWasmGc *gc, unsigned char *object)
{
    if (object == NULL || (*header(object) & MARKED) != 0) return false;
    *header(object) |= MARKED;
    if ((*header(object) & TRACED) != 0) push(gc, object);
    return true;
}

static void mark_slot(NetWasmGc *gc, const unsigned char *slot)
{
    uintptr_t reference;
    /* Packed reference fields need not be pointer-aligned. */
    memcpy(&reference, slot, sizeof(reference));
    if (reference != 0) mark_object(gc, resolve(gc, reference));
}

static void trace(NetWasmGc *gc, unsigned char *object)
{
    NetWasmCollectorLayout layout;
    collector_object_layout(object, &layout);
    for (size_t index = 0; index < layout.fixed_reference_count; index++)
        mark_slot(gc, object + layout.fixed_offsets[index]);
    if (layout.element_reference_count == 0) return;
    const unsigned char *element = object + layout.fixed_bytes;
    for (size_t count = 0; count < layout.element_count; count++, element += layout.element_size)
        for (size_t index = 0; index < layout.element_reference_count; index++)
            mark_slot(gc, element + layout.element_offsets[index]);
}

bool netwasm_gc_mark(NetWasmGc *gc, uintptr_t address)
{
    return gc != NULL && gc->collecting && address != 0 && mark_object(gc, resolve(gc, address));
}

void netwasm_gc_drain(NetWasmGc *gc)
{
    if (gc == NULL || !gc->collecting) return;
    for (;;) {
        while (gc->stack_count != 0) trace(gc, gc->stack[--gc->stack_count]);
        if (!gc->overflowed) return;
        gc->overflowed = false;
        for (size_t index = 0; index < gc->area_count; index++) {
            Area *area = gc->areas[index];
            if (area->large) {
                unsigned char *object = ((Large *)area)->data + ALIGNMENT;
                if ((*header(object) & (MARKED | TRACED)) == (MARKED | TRACED)) trace(gc, object);
                continue;
            }
            Chunk *chunk = (Chunk *)area;
            for (unsigned char *slot = chunk_slots(chunk); slot < chunk_limit(chunk);) {
                size_t word = *(size_t *)(void *)slot;
                if ((word & (MARKED | TRACED | FREE)) == (MARKED | TRACED)) trace(gc, slot + HEADER);
                slot += word & ~FLAGS;
            }
        }
    }
}

/* Frees every unmarked object and joins each stretch of free slots into one
 * listed span. Collection closed every run first, so each chunk is a sequence
 * of headed slots from its first slot to its limit. Chunks left empty beyond
 * what the heap may grow into before the next collection go back to the host,
 * whose other allocations (the runtime's own, large objects) can then use them. */
static void sweep(NetWasmGc *gc)
{
    gc->object_count = 0;
    gc->occupied_bytes = 0;
    gc->recent = NULL;
    memset(gc->spans, 0, sizeof(gc->spans));
    memset(gc->span_lists, 0, sizeof(gc->span_lists));
    Chunk *empty = NULL;
    size_t kept = 0;
    for (size_t index = 0; index < gc->area_count; index++) {
        Area *area = gc->areas[index];
        if (area->large) {
            Large *large = (Large *)area;
            size_t *word = header(large->data + ALIGNMENT);
            if ((*word & MARKED) == 0) {
                gc->backing_bytes -= large->allocation_bytes;
                gc->release(large, large->allocation_bytes, ALIGNMENT);
                continue;
            }
            *word &= ~MARKED;
            gc->object_count++;
            gc->occupied_bytes += large->allocation_bytes;
        } else {
            Chunk *chunk = (Chunk *)area;
            /* Only marked objects keep their start bits. */
            memset(chunk->starts, 0, sizeof(chunk->starts));
            unsigned char *span = NULL;
            unsigned char *limit = chunk_limit(chunk);
            for (unsigned char *slot = chunk_slots(chunk); slot < limit;) {
                size_t *word = (size_t *)(void *)slot;
                size_t size = *word & ~FLAGS;
                if ((*word & MARKED) != 0) {
                    if (span != NULL) {
                        free_span(gc, span, (size_t)(slot - span));
                        span = NULL;
                    }
                    *word &= ~MARKED;
                    set_start(chunk, slot + HEADER);
                    gc->object_count++;
                    gc->occupied_bytes += size;
                } else {
#ifdef NETWASM_GC_STRESS
                    // A freed object reads as garbage, not as itself, until
                    // allocation zeroes its slot again.
                    if ((*word & FREE) == 0) memset(slot + HEADER, 0xA5, size - HEADER);
#endif
                    if (span == NULL) span = slot;
                }
                slot += size;
            }
            if (span == chunk_slots(chunk)) {
                chunk->next_empty = empty;
                empty = chunk;
            } else if (span != NULL) {
                free_span(gc, span, (size_t)(limit - span));
            }
        }
        gc->areas[kept++] = area;
    }
    gc->area_count = kept;
    gc->next_collection = gc->occupied_bytes > (SIZE_MAX - gc->minimum_collection_budget) / 2
        ? SIZE_MAX : gc->occupied_bytes * 2 + gc->minimum_collection_budget;
    gc->survived_bytes = gc->occupied_bytes;
    size_t headroom = gc->next_collection - gc->occupied_bytes, held = 0;
    bool released = false;
    for (Chunk *chunk = empty; chunk != NULL; chunk = chunk->next_empty) {
        if (held < headroom) {
            free_span(gc, chunk_slots(chunk), SLOT_SPACE);
            held += SLOT_SPACE;
        } else {
            /* Marked for release: no chunk's data ends at address 0. */
            chunk->area.end = 0;
            released = true;
        }
    }
    if (!released) return;
    kept = 0;
    for (size_t index = 0; index < gc->area_count; index++) {
        Area *area = gc->areas[index];
        if (!area->large && area->end == 0) {
            gc->backing_bytes -= sizeof(Chunk) + CHUNK_BYTES;
            gc->release(area, sizeof(Chunk) + CHUNK_BYTES, ALIGNMENT);
            continue;
        }
        gc->areas[kept++] = area;
    }
    gc->area_count = kept;
}

void netwasm_gc_collect(NetWasmGc *gc)
{
    if (gc == NULL || gc->collecting) return;
    /* Every object a run handed out gets its header; what the runs still
     * hold is freed, and the runtime finds them empty until they refill. */
    for (size_t index = 0; index < RUN_CLASSES; index++) {
        close_run(gc, index, 0);
        close_run(gc, index, 1);
    }
    gc->collecting = true;
    if (gc->trace_roots != NULL) gc->trace_roots(gc, gc->root_state);
    netwasm_gc_drain(gc);
    if (gc->complete_mark != NULL) gc->complete_mark(gc, gc->mark_state);
    netwasm_gc_drain(gc);
    sweep(gc);
    gc->collections++;
    gc->collecting = false;
}

bool netwasm_gc_collect_when_idle(NetWasmGc *gc)
{
    if (gc == NULL || gc->collecting) return false;
    size_t live = live_bytes(gc);
    if (live < gc->survived_bytes) return false;
    size_t grown = live - gc->survived_bytes;
    if (grown < gc->minimum_collection_budget / 4 || grown < gc->survived_bytes / 2) return false;
    netwasm_gc_collect(gc);
    return true;
}

unsigned netwasm_gc_collect_when_quiet(NetWasmGc *gc)
{
    if (gc == NULL || gc->collecting) return 0;
    size_t before = live_bytes(gc);
    if (before == 0) return 0;
    netwasm_gc_collect(gc);
    size_t freed = before > gc->occupied_bytes ? before - gc->occupied_bytes : 0;
    return 1u + (unsigned)((uint64_t)freed * 255u / before);
}

NetWasmGcResult netwasm_gc_create(
    NetWasmGcAllocate allocate,
    NetWasmGcRelease release,
    size_t minimum_collection_budget,
    NetWasmGc **result)
{
    if (allocate == NULL || release == NULL || result == NULL ||
        minimum_collection_budget == 0)
        return NETWASM_GC_INVALID_ARGUMENT;
    NetWasmGc *gc = allocate(sizeof(*gc), alignof(NetWasmGc));
    if (gc == NULL) return NETWASM_GC_OUT_OF_MEMORY;
    memset(gc, 0, sizeof(*gc));
    gc->allocate = allocate;
    gc->release = release;
    gc->minimum_collection_budget = minimum_collection_budget;
    gc->next_collection = minimum_collection_budget;
    *result = gc;
    return NETWASM_GC_OK;
}

void netwasm_gc_set_root_tracer(NetWasmGc *gc, NetWasmGcTraceRoots trace_roots, void *state)
{
    gc->trace_roots = trace_roots;
    gc->root_state = state;
}

void netwasm_gc_set_mark_completion(NetWasmGc *gc, NetWasmGcCompleteMark complete_mark, void *state)
{
    gc->complete_mark = complete_mark;
    gc->mark_state = state;
}

bool netwasm_gc_is_marked(const NetWasmGc *gc, uintptr_t address)
{
    if (gc == NULL || address == 0) return false;
    format_before_query(gc);
    unsigned char *object = resolve(gc, address);
    return object != NULL && (*header(object) & MARKED) != 0;
}

uintptr_t netwasm_gc_base(const NetWasmGc *gc, uintptr_t address)
{
    if (gc == NULL || address == 0) return 0;
    format_before_query(gc);
    return (uintptr_t)resolve(gc, address);
}

bool netwasm_gc_contains(const NetWasmGc *gc, uintptr_t address)
{
    return netwasm_gc_base(gc, address) != 0;
}

bool netwasm_gc_holds(const NetWasmGc *gc, uintptr_t address)
{
    if (gc == NULL) return false;
    size_t before = areas_before(gc, address);
    return before != 0 && address < gc->areas[before - 1]->end;
}

bool netwasm_gc_is_collecting(const NetWasmGc *gc) { return gc != NULL && gc->collecting; }
uint64_t netwasm_gc_collection_count(const NetWasmGc *gc) { return gc == NULL ? 0 : gc->collections; }
/* Compact has one generation, which every collection collects. */
void netwasm_gc_collect_young(NetWasmGc *gc) { netwasm_gc_collect(gc); }
uint64_t netwasm_gc_oldest_generation_collection_count(const NetWasmGc *gc) { return netwasm_gc_collection_count(gc); }
unsigned netwasm_gc_object_generation(const NetWasmGc *gc, uintptr_t address) { (void)gc; (void)address; return 0; }

uint64_t netwasm_gc_total_allocated_bytes(const NetWasmGc *gc)
{
    if (gc == NULL) return 0;
    size_t objects, unused;
    uint64_t payload;
    open_runs(gc, &objects, &payload, &unused);
    return payload > UINT64_MAX - gc->allocated_bytes ? UINT64_MAX : gc->allocated_bytes + payload;
}

NetWasmGcRun *netwasm_gc_allocation_runs(NetWasmGc *gc) { return gc == NULL ? NULL : &gc->runs[0][0]; }
uint64_t netwasm_gc_live_bytes(const NetWasmGc *gc) { return gc == NULL ? 0 : live_bytes(gc); }
uint64_t netwasm_gc_reserved_bytes(const NetWasmGc *gc) { return gc == NULL ? 0 : gc->backing_bytes; }

size_t netwasm_gc_object_count(const NetWasmGc *gc)
{
    if (gc == NULL) return 0;
    size_t objects, unused;
    uint64_t payload;
    open_runs(gc, &objects, &payload, &unused);
    return gc->object_count + objects;
}

void netwasm_gc_destroy(NetWasmGc *gc)
{
    if (gc == NULL) return;
    for (size_t index = 0; index < gc->area_count; index++) {
        Area *area = gc->areas[index];
        if (area->large) gc->release(area, ((Large *)area)->allocation_bytes, ALIGNMENT);
        else gc->release(area, sizeof(Chunk) + CHUNK_BYTES, ALIGNMENT);
    }
    if (gc->areas != NULL) gc->release(gc->areas, gc->area_capacity * sizeof(Area *), alignof(Area *));
    if (gc->stack != NULL)
        gc->release(gc->stack, gc->stack_capacity * sizeof(*gc->stack), alignof(unsigned char *));
    NetWasmGcRelease release = gc->release;
    release(gc, sizeof(*gc), alignof(NetWasmGc));
}
