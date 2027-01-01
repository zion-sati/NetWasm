// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#include <stddef.h>
#include <stdint.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>

#include "native_target.h"
#include "gc_metric_reader.h"
#include "runtime_system_initializer.h"
#include "runtime_finalizer_safepoint.h"
#include "object_data_address_resolver.h"
#include "native_block_cache.h"
#include "unmanaged_allocator.h"
#include "collector/weak_handle_table.h"
#include "collector/strong_handle_table.h"
#include "collector/gc_handle_table.h"
#include "collector/collector_allocation.h"
#include "collector/collector_checked_access.h"
#include "collector/collector_collection.h"
#include "collector/collector_finalization.h"
#include "collector/collector_identity_hash.h"
#include "collector/collector_lifecycle.h"
#include "collector/collector_metadata.h"
#include "collector/collector_pinning.h"
#include "collector/collector_reference_store.h"
#include "collector/collector_roots.h"
#include "collector/collector_weak_reference.h"

#include "runtime_export.h"

typedef uint32_t u32;
typedef uint64_t u64;


_Static_assert(sizeof(netwasm_id_t) == sizeof(u32),
               "NetWasm semantic identifiers must remain i32");
_Static_assert(sizeof(netwasm_reference_t) == sizeof(void *),
               "A managed reference must match the selected Wasm address width");

/* The compiler emits each type's reference bitmap as words of this size. */
typedef uintptr_t NetWasmReferenceBitmapWord;

typedef struct {
    u32 base_type_id;
    netwasm_address_t size;
    netwasm_address_t assignable_type_ids_address;
    u32 assignable_type_id_count;
    u32 has_finalizer;
    u32 is_interface;
    netwasm_address_t value_size;
    netwasm_address_t boxed_payload_offset;
    int value_contains_references;
    int value_registered;
    int registered;
    const size_t *reference_offsets;
    size_t reference_count;
    const size_t *value_reference_offsets;
    size_t value_reference_count;
#if NETWASM_ALLOCATION_RUNS
    /* The allocation run (collector_allocation.h) that an object of this type
     * may take its slot from: its index plus one, or 0 when it calls the
     * allocator (finalizable or not small). Collectors without runs leave
     * them out, so their type table keeps its size. */
    u32 allocation_run;
    u32 allocation_slot;
#endif
} TypeDescriptor;

/* The frame arenas as they stood at a point managed code may later catch an
   exception. Methods do not release their frames when an exception passes
   through them; whatever catches it restores these marks instead. Frames
   without references are not on the value-frame list, so the value arena's
   own position is part of the marks. */
typedef struct {
    uintptr_t root;
    struct ValueFrame *value;
    struct FrameArenaChunk *value_chunk;
    uintptr_t value_cursor;
    u32 stack_trace;
} FrameMarks;

netwasm_address_t exception_cell_enter(netwasm_reference_t exception);
static FrameMarks frame_marks_capture(void);
static void frame_marks_restore(const FrameMarks *marks);
static void root_frame_rewind(uintptr_t mark);
static void value_frame_rewind_to_cursor(uintptr_t cursor);

typedef struct {
    netwasm_address_t metadata_address;
    u32 clause_count;
    netwasm_address_t environment;
    u32 has_filters;
    /* Search selects before unwind. Inner handled throws must not overwrite
       the clause already selected on an enclosing frame. */
    u32 target_clause;
    FrameMarks marks;
} ExceptionFrame;

typedef struct {
    u32 kind;
    u32 value;
    u32 reserved;
} ExceptionClause;

typedef struct {
    uint16_t *characters;
    u32 length;
} StackTraceSymbol;

typedef struct {
    u32 method_id;
    u32 symbol_id;
} StackTraceFrame;

_Static_assert(sizeof(ExceptionClause) == 12,
               "Exception-clause metadata must remain three u32 fields");

typedef struct FrameArenaChunk {
    struct FrameArenaChunk *next;
    /* Root frames are LIFO; ownership changes only when crossing chunks. */
    struct FrameArenaChunk *previous;
    uintptr_t saved_cursor;
    size_t capacity;
    unsigned char bytes[];
} FrameArenaChunk;

typedef struct {
    FrameArenaChunk *current;
    uintptr_t cursor, limit, begin;
} FrameArena;

static inline __attribute__((always_inline)) unsigned char *frame_arena_bytes(
    FrameArenaChunk *chunk);

/* The low bits of a value frame's chunk: a frame that holds references, and
   one whose map is longer than a word. */
enum { VALUE_FRAME_MAPPED = 1u, VALUE_FRAME_MAP_FOLLOWS = 2u };

/* A frame that holds references is on the value-frame list a collection
   traces. A frame without them is not: it only records the list as it stood
   when the frame was entered, which leaving it restores, so that leaving it
   also leaves any mapped frames an exception left above it. */
typedef struct ValueFrame {
    struct ValueFrame *previous;
    FrameArenaChunk *chunk;
    /* Only a mapped frame writes its map, one bit a reference-sized word of
       the bytes, set where the frame holds a reference. A collection traces
       those words as they are when it runs, so it sees a reference a callee
       stores through a span or a ref field. A map of one word is this word; a
       longer one follows the bytes, and this word holds its length above its
       offset from the bytes. */
    u64 references;
    _Alignas(16) unsigned char bytes[];
} ValueFrame;

_Static_assert(sizeof(ValueFrame) % 16u == 0,
               "Value-frame headers must preserve arena alignment");

typedef struct {
    void *allocation;
    netwasm_address_t size;
    netwasm_address_t alignment;
} ComponentAllocationHeader;

static TypeDescriptor *type_descriptors;
static uint8_t *type_data_kinds;
static u32 type_capacity;
/* The addresses of the program's static roots in ascending order, in its static data. */
static const u32 *static_roots;
static u32 static_root_count;
static FrameArena root_frame_arena;
static ValueFrame *value_frame;
static FrameArena value_frame_arena;
static StackTraceFrame *stack_trace_frames;
static u32 stack_trace_frame_capacity;
static u32 stack_trace_frame_top;
static StackTraceSymbol *stack_trace_symbols;
static u32 stack_trace_symbol_capacity;
static u32 stack_trace_exception_field_offset;
static u32 stack_trace_string_type_id;
static u32 stack_trace_initialized;
/* Objects below this address are the compiler's, frozen in static data. */
static netwasm_address_t static_data_end;
static ExceptionFrame *exception_frames;
static u32 exception_frame_capacity;
static u32 exception_frame_top;
static u32 filter_search_floor;
/* The registered frames with filter clauses. A catch without filters registers its frame only while one is (the
   compiler's FilterGuardedCatchFrame): with none, the first pass runs no filter, so a catch it cannot see changes
   nothing it does, and the catch's landing pad selects its own clause (exception_catch_select). */
static u32 exception_filter_frames;
#ifndef NETWASM_RUNTIME_PACK
static uintptr_t *tracked_allocations;
static u32 tracked_capacity;
static u32 tracked_count;
static u32 allocation_count;
static u32 collection_count;
static u32 collect_before_allocation;
static u32 track_allocations;
static u32 fail_next_allocation;
static u32 component_active_allocation_count;
static u32 fail_next_component_allocation;
#endif
static netwasm_reference_t dispatch_root;
static uintptr_t allocation_root;

netwasm_reference_t allocate_string(u32 value, u32 length, u32 type_id);
static netwasm_reference_t *type_object_cache;

__attribute__((import_module("netwasm.application.v1"),
               import_name("netwasm.filter")))
u32 netwasm_evaluate_filter(
    u32 funclet_id,
    netwasm_reference_t exception,
    netwasm_address_t environment);
#ifndef NETWASM_NO_FINALIZATION
static uintptr_t finalizer_root;
static u32 finalizer_count;
static int finalization_initialized;

__attribute__((import_module("netwasm.application.v1"),
               import_name("netwasm.finalize")))
void netwasm_managed_finalize(netwasm_reference_t object, u32 type_id);

static void managed_finalizer(void *raw_object, void *client_data)
{
    netwasm_reference_t object = (netwasm_reference_t)(uintptr_t)raw_object;
    u32 type_id = (u32)(uintptr_t)client_data;
    finalizer_root = (uintptr_t)raw_object;
    FrameMarks marks = frame_marks_capture();
    u32 saved_floor = filter_search_floor;
    /* .NET runs a finalizer on a thread of its own: no catch of the code that waits for it sees what it throws. */
    filter_search_floor = exception_frame_top;
    netwasm_managed_finalize(object, type_id);
    filter_search_floor = saved_floor;
    frame_marks_restore(&marks);
    finalizer_count++;
    finalizer_root = 0;
}
#endif
static int initialized;


static void write_diagnostic_bytes(const char *value, size_t length)
{
    while (length != 0) {
        ssize_t written = write(STDERR_FILENO, value, length);
        if (written <= 0) {
            return;
        }
        value += written;
        length -= (size_t)written;
    }
}

#ifdef NETWASM_STRUCTURED_COMMAND_DIAGNOSTICS
#include "command_diagnostics.h"
#endif

NETWASM_EXPORT("report_unobserved_task_exception")
void report_unobserved_task_exception(void)
{
    /* Naming the exception would bring type-name and message formatting into
     * every asynchronous application, so the handler of the standard event
     * receives it instead. */
    static const char line[] =
        "NetWasm: an unobserved managed Task exception was finalized\n";
    write_diagnostic_bytes(line, sizeof(line) - 1);
}

NETWASM_EXPORT("report_unhandled_exception")
void report_unhandled_exception(void)
{
    /* A build without structured diagnostics carries no exception names, so
     * the process says how to get them before it traps. */
    static const char line[] =
        "NetWasm: unhandled exception. Build with NetWasmStructuredDiagnostics "
        "set to true to report its type, message and stack trace.\n";
    write_diagnostic_bytes(line, sizeof(line) - 1);
}

NETWASM_EXPORT("report_dispatch_miss")
void report_dispatch_miss(void)
{
    /* A call met an object, delegate or function pointer whose type the
     * compiler's analysis ruled out there, which only unsafe code outside a
     * documented contract causes. The process traps after this line, which,
     * like the hints above, needs no managed formatting or stream, so a
     * program pays only for the line. Its first words are those of desktop
     * .NET's Environment.FailFast report. */
    static const char line[] =
        "Process terminated. A call reached an object, delegate or function pointer whose "
        "type does not match the type the program declared for it, which only "
        "unsafe code outside its documented contract causes (such as "
        "Unsafe.As<T>(o) where (T)o would fail).\n";
    write_diagnostic_bytes(line, sizeof(line) - 1);
}

static int grow_exception_frames(void)
{
    u32 capacity = exception_frame_capacity == 0 ? 16 :
        exception_frame_capacity * 2;
    ExceptionFrame *frames;
    if (capacity < exception_frame_capacity ||
        (size_t)capacity > SIZE_MAX / sizeof(ExceptionFrame)) {
        return 0;
    }
    frames = (ExceptionFrame *)collector_allocate_metadata(
        (size_t)capacity * sizeof(ExceptionFrame));
    if (frames == NULL) {
        return 0;
    }
    memset(frames, 0, (size_t)capacity * sizeof(ExceptionFrame));
    if (exception_frame_capacity != 0) {
        memcpy(frames, exception_frames,
               (size_t)exception_frame_capacity * sizeof(ExceptionFrame));
        collector_release_metadata(exception_frames);
    }
    exception_frames = frames;
    exception_frame_capacity = capacity;
    return 1;
}

static int grow_stack_trace_frames(void)
{
    u32 capacity = stack_trace_frame_capacity == 0 ? 32 :
        stack_trace_frame_capacity * 2;
    StackTraceFrame *frames;
    if (capacity < stack_trace_frame_capacity ||
        (size_t)capacity > SIZE_MAX / sizeof(StackTraceFrame)) {
        return 0;
    }
    frames = (StackTraceFrame *)collector_allocate_metadata(
        (size_t)capacity * sizeof(StackTraceFrame));
    if (frames == NULL) {
        return 0;
    }
    if (stack_trace_frame_top != 0) {
        memcpy(frames, stack_trace_frames,
               (size_t)stack_trace_frame_top * sizeof(StackTraceFrame));
    }
    if (stack_trace_frame_capacity != 0) {
        collector_release_metadata(stack_trace_frames);
    }
    stack_trace_frames = frames;
    stack_trace_frame_capacity = capacity;
    return 1;
}

NETWASM_EXPORT("stack_trace_frame_enter")
void stack_trace_frame_enter(u32 method_id)
{
    if (method_id == 0 ||
        (stack_trace_frame_top == stack_trace_frame_capacity &&
         !grow_stack_trace_frames())) {
        __builtin_trap();
    }
    stack_trace_frames[stack_trace_frame_top++] =
        (StackTraceFrame){ method_id, method_id };
}

NETWASM_EXPORT("stack_trace_frame_location")
void stack_trace_frame_location(u32 method_id, u32 symbol_id)
{
    if (method_id == 0 || symbol_id == 0 || stack_trace_frame_top == 0 ||
        stack_trace_frames[stack_trace_frame_top - 1].method_id != method_id) {
        __builtin_trap();
    }
    stack_trace_frames[stack_trace_frame_top - 1].symbol_id = symbol_id;
}

NETWASM_EXPORT("stack_trace_frame_leave")
void stack_trace_frame_leave(u32 method_id)
{
    if (method_id == 0 || stack_trace_frame_top == 0 ||
        stack_trace_frames[stack_trace_frame_top - 1].method_id != method_id) {
        __builtin_trap();
    }
    stack_trace_frame_top--;
}

static int grow_stack_trace_symbols(u32 method_id)
{
    u32 capacity = stack_trace_symbol_capacity == 0 ? 32 :
        stack_trace_symbol_capacity;
    while (capacity <= method_id) {
        if (capacity > UINT32_MAX / 2) {
            return 0;
        }
        capacity *= 2;
    }
    if ((size_t)capacity > SIZE_MAX / sizeof(StackTraceSymbol)) {
        return 0;
    }
    StackTraceSymbol *symbols = collector_allocate_metadata(
        (size_t)capacity * sizeof(StackTraceSymbol));
    if (symbols == NULL) {
        return 0;
    }
    memset(symbols, 0, (size_t)capacity * sizeof(StackTraceSymbol));
    if (stack_trace_symbol_capacity != 0) {
        memcpy(symbols, stack_trace_symbols,
            (size_t)stack_trace_symbol_capacity * sizeof(StackTraceSymbol));
        collector_release_metadata(stack_trace_symbols);
    }
    stack_trace_symbols = symbols;
    stack_trace_symbol_capacity = capacity;
    return 1;
}

NETWASM_EXPORT("stack_trace_initialize")
void stack_trace_initialize(u32 exception_field_offset, u32 string_type_id)
{
    if (exception_field_offset == 0 || string_type_id == 0) {
        __builtin_trap();
    }
    if (stack_trace_initialized &&
        (stack_trace_exception_field_offset != exception_field_offset ||
         stack_trace_string_type_id != string_type_id)) {
        __builtin_trap();
    }
    stack_trace_exception_field_offset = exception_field_offset;
    stack_trace_string_type_id = string_type_id;
    stack_trace_initialized = 1;
}

NETWASM_EXPORT("stack_trace_register_symbol")
void stack_trace_register_symbol(
    u32 method_id,
    netwasm_address_t characters,
    u32 length)
{
    if (method_id == 0) {
        __builtin_trap();
    }
    if (method_id < stack_trace_symbol_capacity &&
        stack_trace_symbols[method_id].characters != NULL) {
        return;
    }
    if (characters == 0 || length == 0 ||
        (method_id >= stack_trace_symbol_capacity &&
         !grow_stack_trace_symbols(method_id)) ||
        (size_t)length > SIZE_MAX / sizeof(uint16_t)) {
        __builtin_trap();
    }
    uint16_t *copy = collector_allocate_metadata(
        (size_t)length * sizeof(uint16_t));
    if (copy == NULL) {
        __builtin_trap();
    }
    memcpy(copy, (const void *)(uintptr_t)characters,
        (size_t)length * sizeof(uint16_t));
    stack_trace_symbols[method_id].characters = copy;
    stack_trace_symbols[method_id].length = length;
}

/* Names a symbol whether or not it has a name: a hot-reload patch moves the lines of the methods below an edit, and
   gives new lines names of their own. Only a hot-reload build imports it. */
NETWASM_EXPORT("stack_trace_rename_symbol")
void stack_trace_rename_symbol(
    u32 method_id,
    netwasm_address_t characters,
    u32 length)
{
    if (method_id < stack_trace_symbol_capacity &&
        stack_trace_symbols[method_id].characters != NULL) {
        collector_release_metadata(
            stack_trace_symbols[method_id].characters);
        stack_trace_symbols[method_id].characters = NULL;
    }
    stack_trace_register_symbol(method_id, characters, length);
}

static u32 decimal_digit_count(u32 value)
{
    u32 count = 1;
    while (value >= 10) {
        value /= 10;
        count++;
    }
    return count;
}

static uint16_t *write_decimal(uint16_t *destination, u32 value)
{
    u32 count = decimal_digit_count(value);
    uint16_t *end = destination + count;
    do {
        *--end = (uint16_t)('0' + value % 10);
        value /= 10;
    } while (value != 0);
    return destination + count;
}

static int add_trace_length(u32 *total, u32 addition)
{
    if (addition > UINT32_MAX - *total) {
        return 0;
    }
    *total += addition;
    return 1;
}

/* A frozen exception is PreallocatedOutOfMemoryException.Instance, which every
   throw that finds no room for a new one shares, so it records no trace, as
   NativeAOT records none into it. */
static void capture_stack_trace(netwasm_reference_t exception)
{
    if (!stack_trace_initialized || exception == 0 ||
        stack_trace_frame_top == 0 || exception < static_data_end) {
        return;
    }
    u32 length = 0;
    for (u32 index = stack_trace_frame_top; index != 0; index--) {
        StackTraceFrame frame = stack_trace_frames[index - 1];
        StackTraceSymbol *symbol = frame.symbol_id < stack_trace_symbol_capacity ?
            &stack_trace_symbols[frame.symbol_id] : NULL;
        u32 frame_length = symbol != NULL && symbol->characters != NULL ?
            symbol->length : 7 + decimal_digit_count(frame.symbol_id);
        if (!add_trace_length(&length, 3) ||
            !add_trace_length(&length, frame_length) ||
            (index != 1 && !add_trace_length(&length, 1))) {
            return;
        }
    }

    collector_register_roots(&exception, sizeof(exception));
    netwasm_reference_t trace = allocate_string(
        0,
        length,
        stack_trace_string_type_id);
    if (trace == 0) {
        collector_unregister_roots(&exception, sizeof(exception));
        return;
    }
    uint16_t *destination = (uint16_t *)(uintptr_t)(
        trace + NETWASM_STRING_DATA_OFFSET);
    for (u32 index = stack_trace_frame_top; index != 0; index--) {
        *destination++ = 'a';
        *destination++ = 't';
        *destination++ = ' ';
        StackTraceFrame frame = stack_trace_frames[index - 1];
        StackTraceSymbol *symbol = frame.symbol_id < stack_trace_symbol_capacity ?
            &stack_trace_symbols[frame.symbol_id] : NULL;
        if (symbol != NULL && symbol->characters != NULL) {
            memcpy(destination, symbol->characters,
                (size_t)symbol->length * sizeof(uint16_t));
            destination += symbol->length;
        } else {
            const char fallback[] = "method#";
            for (u32 character = 0; character < 7; character++) {
                *destination++ = (uint16_t)fallback[character];
            }
            destination = write_decimal(destination, frame.symbol_id);
        }
        if (index != 1) {
            *destination++ = '\n';
        }
    }
    netwasm_reference_t *slot = (netwasm_reference_t *)(uintptr_t)(
        exception + stack_trace_exception_field_offset);
    collector_store_reference(exception, slot, trace);
    collector_unregister_roots(&exception, sizeof(exception));
}

static void capture_stack_trace_if_missing(netwasm_reference_t exception)
{
    if (!stack_trace_initialized || exception == 0) {
        return;
    }
    netwasm_reference_t *slot = (netwasm_reference_t *)(uintptr_t)(
        exception + stack_trace_exception_field_offset);
    if (*slot == 0) {
        capture_stack_trace(exception);
    }
}


static void collect_internal(void)
{
    collector_collect();
#ifndef NETWASM_RUNTIME_PACK
    collection_count++;
#endif
}

NETWASM_EXPORT("collect")
void collect(void)
{
    collect_internal();
}

/* GC.Collect(0): a collection of the youngest generation alone, which is every object without generations. Only a
 * program for a collector with generations that asks imports it. */
NETWASM_EXPORT("gc_collect_young")
void gc_collect_young(void)
{
    collector_collect_young();
#ifndef NETWASM_RUNTIME_PACK
    collection_count++;
#endif
}

/* An embedder calls this when it is idle, between calls into the module: the collector collects when the
 * heap has grown enough since the last collection for one to be worth its while, so the collection the
 * program is heading for need not happen during its next call. Finalizers it queues run at the next
 * safepoint. Returns whether it collected. */
NETWASM_EXPORT("collect_when_idle")
u32 collect_when_idle(void)
{
    if (!collector_collect_when_idle()) return 0;
#ifndef NETWASM_RUNTIME_PACK
    collection_count++;
#endif
    return 1;
}

/* An embedder calls this once it has stayed quiet for a while after the module last ran: the collector
 * collects whatever the heap has grown by, since what the program dropped without allocating, as when it
 * clears a table, would otherwise wait for its next burst of allocation. The embedder owns the timer: the
 * runtime has no clock. Returns 0 when it did not collect, and otherwise 1 plus the share of the heap the
 * collection freed, in 255ths, by which the embedder paces the next one. */
NETWASM_EXPORT("collect_when_quiet")
u32 collect_when_quiet(void)
{
    u32 collected = collector_collect_when_quiet();
#ifndef NETWASM_RUNTIME_PACK
    if (collected != 0) collection_count++;
#endif
    return collected;
}

/* The write barrier of a collector with generations, which compiled code calls after it stores a reference into
 * memory that may be an object's: with the address it stored through, or the start of the object or value it
 * stored into. The link inlines it. Only a program compiled for such a collector calls it; elsewhere it is
 * empty and the link drops it. */
NETWASM_EXPORT("record_reference_write")
void record_reference_write(netwasm_address_t address)
{
    collector_record_reference_write((uintptr_t)address);
}

/* The same for a range of memory that received references at once, as a block copy does. */
NETWASM_EXPORT("record_reference_writes")
void record_reference_writes(netwasm_address_t address, netwasm_address_t bytes)
{
    collector_record_reference_writes((uintptr_t)address, (size_t)bytes);
}

#ifdef NETWASM_GC_STRESS
/* The first 1,024 bytes hold nothing: an access there went through a null or small invalid address. */
#define CHECKED_ACCESS_FIRST_ADDRESS 1024u

/* Stops when the access starts in one of the arena's chunks and is not all inside its frames. Whether it starts in one. */
static bool frame_arena_check_access(const FrameArena *arena, uintptr_t address, size_t bytes)
{
    FrameArenaChunk *chunk = arena->current;
    /* The chunks after the current one are kept for later and hold no frame. */
    for (FrameArenaChunk *next = chunk == NULL ? NULL : chunk->next; next != NULL; next = next->next) {
        if (address - (uintptr_t)frame_arena_bytes(next) < next->capacity)
            collector_stop_access("a frame that was left", address, bytes);
    }
    for (uintptr_t end = arena->cursor; chunk != NULL; chunk = chunk->previous) {
        uintptr_t begin = (uintptr_t)frame_arena_bytes(chunk);
        if (address - begin < chunk->capacity) {
            if (address >= end || bytes > end - address)
                collector_stop_access("memory outside the live frames", address, bytes);
            return true;
        }
        if (chunk->previous != NULL) end = chunk->previous->saved_cursor;
    }
    return false;
}

/* Qualification: a program compiled in the checked mode's Memory setting calls this before each access managed code
 * makes. An access outside live memory stops the program there, whatever removed its check. Only the stress build has
 * it: that build keeps no allocation runs, so all collected memory outside its objects is free, and it collects before
 * every allocation, so an object nothing roots is freed at once. */
NETWASM_TEST_EXPORT("checked_access")
void checked_access(netwasm_address_t address, netwasm_address_t bytes)
{
    uintptr_t first = (uintptr_t)address;
    size_t size = (size_t)bytes;
    if (size == 0) return;
    if (first < CHECKED_ACCESS_FIRST_ADDRESS || size > UINTPTR_MAX - first)
        collector_stop_access("an invalid address", first, size);
    if (frame_arena_check_access(&root_frame_arena, first, size) ||
        frame_arena_check_access(&value_frame_arena, first, size)) return;
    collector_check_access(first, size);
}
#endif

/* GC.GetGeneration: the oldest generation once the object has survived a collection, for a collector with
 * generations, and 0 otherwise. Only a program that asks imports it. */
NETWASM_EXPORT("gc_object_generation")
u32 gc_object_generation(netwasm_reference_t object)
{
    return collector_object_generation((uintptr_t)object);
}

static inline __attribute__((always_inline))
void collect_for_allocation_test(void)
{
#ifndef NETWASM_RUNTIME_PACK
    if (collect_before_allocation) {
        collect_internal();
    }
#endif
}

#ifndef NETWASM_RUNTIME_PACK
static __attribute__((noinline, cold))
void track_enabled(void *allocation)
{
    uintptr_t address = (uintptr_t)allocation;
    uintptr_t saved_root;
    for (u32 index = 0; index < tracked_count; index++) {
        if (tracked_allocations[index] == address) {
            return;
        }
    }
    if (tracked_count == tracked_capacity) {
        u32 capacity = tracked_capacity == 0 ? 16 : tracked_capacity * 2;
        uintptr_t *allocations;
        if (capacity < tracked_capacity ||
            (size_t)capacity > SIZE_MAX / sizeof(uintptr_t)) {
            return;
        }
        saved_root = allocation_root;
        allocation_root = address;
        allocations = (uintptr_t *)collector_allocate_metadata(
            (size_t)capacity * sizeof(uintptr_t));
        allocation_root = saved_root;
        if (allocations == NULL) {
            return;
        }
        if (tracked_count != 0) {
            memcpy(allocations, tracked_allocations,
                   (size_t)tracked_count * sizeof(uintptr_t));
            for (u32 index = 0; index < tracked_count; index++) {
                if (tracked_allocations[index] != 0) {
                    collector_unregister_weak_reference(
                        &tracked_allocations[index],
                        NETWASM_WEAK_REFERENCE_BEFORE_FINALIZATION);
                }
            }
            collector_release_metadata(tracked_allocations);
        }
        tracked_allocations = allocations;
        tracked_capacity = capacity;
        for (u32 index = 0; index < tracked_count; index++) {
            if (tracked_allocations[index] != 0 &&
                collector_register_short_weak_reference(
                    &tracked_allocations[index],
                    tracked_allocations[index]) == 0) {
                tracked_allocations[index] = 0;
            }
        }
    }
    tracked_allocations[tracked_count] = address;
    if (collector_register_short_weak_reference(
            &tracked_allocations[tracked_count], address) == 0) {
        tracked_allocations[tracked_count] = 0;
    }
    tracked_count++;
}

static inline __attribute__((always_inline))
void track(void *allocation)
{
    if (track_allocations) {
        track_enabled(allocation);
    }
}
#else
static inline __attribute__((always_inline))
void track(void *allocation)
{
    (void)allocation;
}
#endif

static void enumerate_managed_roots(void)
{
    collector_trace_root_range(&dispatch_root, &dispatch_root + 1);
    collector_trace_root_range(&allocation_root, &allocation_root + 1);
#ifndef NETWASM_NO_FINALIZATION
    collector_trace_root_range(&finalizer_root, &finalizer_root + 1);
#endif
    for (u32 index = 0; index < static_root_count; index++) {
        netwasm_reference_t *slot =
            (netwasm_reference_t *)(uintptr_t)static_roots[index];
        collector_trace_root_range(slot, slot + 1);
    }
    uintptr_t end = root_frame_arena.cursor;
    for (FrameArenaChunk *chunk = root_frame_arena.current; chunk != NULL; chunk = chunk->previous) {
        collector_trace_root_range(frame_arena_bytes(chunk), (void *)end);
        if (chunk->previous != NULL) end = chunk->previous->saved_cursor;
    }
    for (ValueFrame *frame = value_frame; frame != NULL; frame = frame->previous) {
        uintptr_t tag = (uintptr_t)frame->chunk;
        if ((tag & VALUE_FRAME_MAPPED) == 0) continue;
        const u64 *references = &frame->references;
        u32 reference_words = 1;
        if ((tag & VALUE_FRAME_MAP_FOLLOWS) != 0) {
            references = (const u64 *)(const void *)(frame->bytes + (u32)frame->references);
            reference_words = (u32)(frame->references >> 32);
        }
        for (u32 word = 0; word < reference_words; word++) {
            for (u64 bits = references[word]; bits != 0; bits &= bits - 1) {
                netwasm_reference_t *slot = (netwasm_reference_t *)(void *)frame->bytes +
                    (size_t)word * 64u + (size_t)__builtin_ctzll(bits);
                collector_trace_root_range(slot, slot + 1);
            }
        }
    }
}

/* Returns 1 when this call initialized the runtime, so that the program registers its types and roots once, and 0 when
   an earlier one had. */
NETWASM_EXPORT("initialize")
u32 initialize(netwasm_address_t static_data_limit, u32 required_type_capacity)
{
    if (initialized) {
        return 0;
    }
    static_data_end = static_data_limit;

    /*
     * The compiler publishes only semantically live managed references and
     * managed byrefs in exact shadow-root slots. A managed byref can point into
     * an object or array, so the collector must resolve that interior address
     * back to its containing allocation. This does not enable conventional stack
     * scanning; the registered shadow/static/runtime roots remain the complete
     * root set.
     */
    if (required_type_capacity == 0 ||
        (size_t)required_type_capacity > SIZE_MAX / sizeof(TypeDescriptor) ||
        (size_t)required_type_capacity > SIZE_MAX / sizeof(netwasm_reference_t)) {
        __builtin_trap();
    }
    runtime_initialize_system();
    collector_initialize();
    collector_clear_roots();
    type_descriptors = (TypeDescriptor *)collector_allocate_metadata(
        (size_t)required_type_capacity * sizeof(TypeDescriptor));
    type_data_kinds = collector_allocate_metadata(required_type_capacity * sizeof(uint8_t));
    type_object_cache = (netwasm_reference_t *)collector_allocate_metadata(
        (size_t)required_type_capacity * sizeof(netwasm_reference_t));
    if (type_descriptors == NULL || type_data_kinds == NULL || type_object_cache == NULL) {
        __builtin_trap();
    }
    memset(type_descriptors, 0,
           (size_t)required_type_capacity * sizeof(TypeDescriptor));
    memset(type_data_kinds, 0, required_type_capacity * sizeof(uint8_t));
    memset(type_object_cache, 0,
           (size_t)required_type_capacity * sizeof(netwasm_reference_t));
    type_capacity = required_type_capacity;
    collector_set_root_enumerator(enumerate_managed_roots);
    initialized = 1;
    return 1;
}

/* Whether initialize has run: an entry the host calls again and again asks this first, and calls the program's initializer
 * only when it has not. Small enough to be inlined at every optimization level. */
NETWASM_EXPORT("is_initialized")
u32 is_initialized(void)
{
    return (u32)initialized;
}

NETWASM_FINALIZATION_EXPORT("initialize_finalization")
void initialize_finalization(void)
{
#ifndef NETWASM_NO_FINALIZATION
    if (!initialized) {
        __builtin_trap();
    }
    if (finalization_initialized) {
        return;
    }
    finalization_initialized = 1;
#endif
}

static u32 is_type_assignable(u32 actual_type_id, u32 target_type_id)
{
    u32 index;
    if (actual_type_id == 0 || target_type_id == 0) {
        return 0;
    }
    while (actual_type_id != 0) {
        if (actual_type_id == target_type_id) {
            return 1;
        }
        if (actual_type_id >= type_capacity ||
            !type_descriptors[actual_type_id].registered) {
            return 0;
        }
        for (index = 0;
             index < type_descriptors[actual_type_id].assignable_type_id_count;
             index++) {
            const u32 *assignable_type_ids = (const u32 *)(uintptr_t)
                type_descriptors[actual_type_id].assignable_type_ids_address;
            if (assignable_type_ids[index] == target_type_id) {
                return 1;
            }
        }
        actual_type_id = type_descriptors[actual_type_id].base_type_id;
    }
    return 0;
}

NETWASM_EXPORT("is_assignable")
u32 is_assignable(netwasm_reference_t object, u32 target_type_id)
{
    return object == 0
        ? 0
        : is_type_assignable(*(u32 *)(uintptr_t)object, target_type_id);
}

/* Shared arrays (CoreLib's SharedArrays): Array.CreateInstance's arrays of a reference element the program has no
   array type of, which keep that element in their header as any array of references does. Their casting lists hold
   what every array of their shape converts to. A program that allocates them registers their type ids by shape (the
   vector, then ranks one to three), then for each array or vector interface type one may convert to, sorted by type
   id, the type, the shared type it needs and the element the header must hold: (type, shared type, element). Its
   casts, copies and stores call the _shared forms below; a program without shared arrays links none of them. */
#ifndef NETWASM_NO_SHARED_ARRAYS
#define SHARED_ARRAY_SHAPES 4u
static const u32 *shared_array_table;
static u32 shared_array_target_count;

NETWASM_EXPORT("register_shared_arrays")
void register_shared_arrays(netwasm_address_t table, u32 count)
{
    shared_array_table = (const u32 *)(uintptr_t)table;
    shared_array_target_count = count;
}

static u32 is_shared_array_type(u32 type_id)
{
    if (shared_array_table == NULL || type_id == 0) {
        return 0;
    }
    for (u32 shape = 0; shape < SHARED_ARRAY_SHAPES; shape++) {
        if (shared_array_table[shape] == type_id) {
            return 1;
        }
    }
    return 0;
}

/* Whether a shared array converts to the target by the element in its header. */
static u32 is_shared_array_assignable(
    netwasm_reference_t array, u32 shared_type_id, u32 target_type_id)
{
    const u32 *targets = shared_array_table + SHARED_ARRAY_SHAPES;
    u32 low = 0;
    u32 high = shared_array_target_count;
    while (low < high) {
        u32 middle = low + (high - low) / 2;
        u32 type_id = targets[middle * 3];
        if (type_id == target_type_id) {
            return targets[middle * 3 + 1] == shared_type_id &&
                is_type_assignable(
                    *(const u32 *)(uintptr_t)(array + NETWASM_ARRAY_ELEMENT_TYPE_ID_OFFSET),
                    targets[middle * 3 + 2]);
        }
        if (type_id < target_type_id) {
            low = middle + 1;
        } else {
            high = middle;
        }
    }
    return 0;
}

NETWASM_EXPORT("is_assignable_shared")
u32 is_assignable_shared(netwasm_reference_t object, u32 target_type_id)
{
    u32 type_id;
    if (object == 0) {
        return 0;
    }
    type_id = *(u32 *)(uintptr_t)object;
    return is_type_assignable(type_id, target_type_id) ||
        (is_shared_array_type(type_id) &&
            is_shared_array_assignable(object, type_id, target_type_id));
}
#else
static inline u32 is_shared_array_type(u32 type_id)
{
    (void)type_id;
    return 0;
}

static inline u32 is_assignable_shared(netwasm_reference_t object, u32 target_type_id)
{
    return is_assignable(object, target_type_id);
}
#endif

/* The root arena's mark: its cursor, which is 0 before its first chunk (the empty arena is all zeros), so a mark is one
   load, which Binaryen inlines at every level. */
static inline uintptr_t root_frame_mark(void)
{
    return root_frame_arena.cursor;
}

/* The frame arenas' marks, stored in place (frame_marks_capture returns them
   through the stack). */
static inline void frame_marks_store(FrameMarks *marks)
{
    marks->root = root_frame_mark();
    marks->value = value_frame;
    marks->value_chunk = value_frame_arena.current;
    marks->value_cursor = value_frame_arena.cursor;
    marks->stack_trace = stack_trace_frame_top;
}

/* exception_frame_enter's cold half: grows the frame stack, or traps on a
   full one it cannot grow or on clauses without metadata. Out of line, so the
   entry keeps no stack frame of its own. */
__attribute__((noinline, cold))
static void exception_frame_reserve(netwasm_address_t metadata_address, u32 clause_count)
{
    if ((clause_count != 0 && metadata_address == 0) ||
        (exception_frame_top == exception_frame_capacity &&
         !grow_exception_frames())) {
        __builtin_trap();
    }
}

NETWASM_EXPORT("exception_frame_enter")
u32 exception_frame_enter(netwasm_address_t metadata_address, u32 clause_count)
{
    ExceptionFrame *frame;
    if (__builtin_expect(exception_frame_top == exception_frame_capacity ||
                         (clause_count != 0 && metadata_address == 0), 0)) {
        exception_frame_reserve(metadata_address, clause_count);
    }
    frame = &exception_frames[exception_frame_top++];
    frame->metadata_address = metadata_address;
    frame->has_filters = clause_count >> 31;
    exception_filter_frames += clause_count >> 31;
    frame->clause_count = clause_count & 0x7fffffffu;
    frame->environment = 0;
    frame->target_clause = 0;
    frame_marks_store(&frame->marks);
    return exception_frame_top;
}

NETWASM_EXPORT("exception_frame_set_environment")
void exception_frame_set_environment(u32 token, netwasm_address_t environment)
{
    if (token == 0 || token > exception_frame_top ||
        !exception_frames[token - 1].has_filters) {
        __builtin_trap();
    }
    exception_frames[token - 1].environment = environment;
}

/* A popped frame is not read again, but for the target clause the landing pad
   reads after its unwind; exception_frame_enter writes every field. */
NETWASM_EXPORT("exception_frame_leave")
void exception_frame_leave(u32 token)
{
    if (token == 0 || token != exception_frame_top) {
        __builtin_trap();
    }
    exception_filter_frames -= exception_frames[token - 1].has_filters;
    exception_frame_top--;
}

/* Whether a registered frame with filter clauses is on the frame stack: a catch without filters registers its frame
   only then. One load, which Binaryen inlines. */
NETWASM_EXPORT("exception_filter_frames_live")
u32 exception_filter_frames_live(void)
{
    return exception_filter_frames;
}

/* A handler's landing pad: the exception has left every frame entered since
   this region began, so the arenas return to where they stood then. */
NETWASM_EXPORT("exception_frame_unwind")
void exception_frame_unwind(u32 token)
{
    if (token == 0 || token != exception_frame_top) {
        __builtin_trap();
    }
    frame_marks_restore(&exception_frames[token - 1].marks);
    exception_frame_leave(token);
}

/* Where an arena stands, read by a method whose landing pad returns that arena to it (frame_marks_rewind) because the
   method holds no frame of its own there: after its prologue, or as a protected block begins. One load each, which
   Binaryen inlines: each reads exactly what a frame's entry or leave stores, so a read right after one is forwarded
   from the store (a wider load over both cursors is not, and stalls). The value arena's cursor alone says where that
   arena and its list stood. */
NETWASM_EXPORT("frame_mark_root")
netwasm_address_t frame_mark_root(void)
{
    return (netwasm_address_t)root_frame_mark();
}

NETWASM_EXPORT("frame_mark_value_cursor")
netwasm_address_t frame_mark_value_cursor(void)
{
    return (netwasm_address_t)value_frame_arena.cursor;
}

NETWASM_EXPORT("frame_mark_stack_trace")
u32 frame_mark_stack_trace(void)
{
    return stack_trace_frame_top;
}

/* A landing pad whose method holds no value frame of its own there: the arenas return to the cursors read after the
   prologue or as the block began (value_frame_rewind_to_cursor finds the value list's head from the cursor), the root
   arena's to root, and the stack-trace frames to stack_trace of them unless it is UINT32_MAX (a program that records
   none). */
NETWASM_EXPORT("frame_marks_rewind")
void frame_marks_rewind(netwasm_address_t root, netwasm_address_t value_cursor, u32 stack_trace)
{
    if (stack_trace != UINT32_MAX && stack_trace > stack_trace_frame_top) {
        __builtin_trap();
    }
    root_frame_rewind((uintptr_t)root);
    value_frame_rewind_to_cursor((uintptr_t)value_cursor);
    if (stack_trace != UINT32_MAX) {
        stack_trace_frame_top = stack_trace;
    }
}

/* The landing pad of a catch without filters that registered no frame: the first of its clauses (the catch types at
   metadata_address) the exception is assignable to, from 1, or 0 when the exception passes it by. */
NETWASM_EXPORT("exception_catch_select")
u32 exception_catch_select(netwasm_reference_t exception, netwasm_address_t metadata_address, u32 clause_count)
{
    const u32 *catch_types = (const u32 *)(uintptr_t)metadata_address;
    for (u32 clause = 0; clause < clause_count; clause++) {
        if (is_assignable(exception, catch_types[clause])) {
            return clause + 1;
        }
    }
    return 0;
}

NETWASM_EXPORT("exception_frame_target_clause")
u32 exception_frame_target_clause(u32 token)
{
    if (token == 0 || token != exception_frame_top + 1) {
        __builtin_trap();
    }
    return exception_frames[token - 1].target_clause;
}

static void dispatch_exception(netwasm_reference_t exception)
{
    dispatch_root = exception;
    for (u32 token = exception_frame_top; token > filter_search_floor; token--) {
        ExceptionFrame *frame = &exception_frames[token - 1];
        frame->target_clause = 0;
        if (!frame->has_filters) {
            const u32 *catch_types =
                (const u32 *)(uintptr_t)frame->metadata_address;
            for (u32 clause = 0; clause < frame->clause_count; clause++) {
                if (is_assignable(exception, catch_types[clause])) {
                    frame->target_clause = clause + 1;
                    return;
                }
            }
            continue;
        }
        const ExceptionClause *clauses =
            (const ExceptionClause *)(uintptr_t)frame->metadata_address;
        for (u32 clause = 0; clause < frame->clause_count; clause++) {
            if (clauses[clause].kind == 0) {
                if (!is_assignable(exception, clauses[clause].value)) {
                    continue;
                }
            } else {
                u32 saved_floor = filter_search_floor;
                FrameMarks marks = frame_marks_capture();
                /* What the filter throws and catches itself takes dispatch_root, so a root frame above the marks keeps
                   this exception until the filter has answered. */
                netwasm_address_t cell = exception_cell_enter(exception);
                /* The filter runs above every frame that is there now, those between the throw and this one included, and
                   what it throws makes it false: only a frame it enters itself can catch it. */
                filter_search_floor = exception_frame_top;
                u32 accepted = netwasm_evaluate_filter(
                    clauses[clause].value,
                    exception,
                    frame->environment);
                exception = *(const netwasm_reference_t *)(uintptr_t)cell;
                frame_marks_restore(&marks);
                filter_search_floor = saved_floor;
                dispatch_root = exception;
                frame = &exception_frames[token - 1];
                if (!accepted) {
                    continue;
                }
            }
            {
                frame->target_clause = clause + 1;
                return;
            }
        }
    }
}

NETWASM_EXPORT("begin_throw")
void begin_throw(netwasm_reference_t exception)
{
    capture_stack_trace(exception);
    dispatch_exception(exception);
}

NETWASM_EXPORT("begin_rethrow")
void begin_rethrow(netwasm_reference_t exception)
{
    capture_stack_trace_if_missing(exception);
    dispatch_exception(exception);
}

NETWASM_EXPORT("end_catch")
void end_catch(void)
{
    dispatch_root = 0;
}

NETWASM_EXPORT("exception_get_active")
netwasm_reference_t exception_get_active(void)
{
    return dispatch_root;
}

NETWASM_EXPORT("exception_get_active_type_id")
u32 exception_get_active_type_id(void)
{
    if (dispatch_root == 0) {
        return 0;
    }
    return *(const u32 *)(uintptr_t)dispatch_root;
}

NETWASM_EXPORT("exception_clear_active")
void exception_clear_active(void)
{
    end_catch();
}

/* Whether a safepoint has anything to run, which an entry the host calls again and again asks before it calls one. */
NETWASM_FINALIZATION_EXPORT("finalizers_waiting")
u32 finalizers_waiting(void)
{
#ifndef NETWASM_NO_FINALIZATION
    return collector_has_pending_finalizers();
#else
    return 0;
#endif
}

NETWASM_FINALIZATION_EXPORT("finalizer_safepoint")
void finalizer_safepoint(void)
{
#ifndef NETWASM_NO_FINALIZATION
    runtime_run_queued_finalizers();
#endif
}

/* The byte offsets of a reference bitmap's set bits, one bit per reference slot. */
static const size_t *reference_offsets(
    netwasm_address_t bitmap_address,
    u32 bitmap_bits,
    size_t *count)
{
    const NetWasmReferenceBitmapWord *bitmap =
        (const NetWasmReferenceBitmapWord *)(uintptr_t)bitmap_address;
    size_t word_bits = sizeof(*bitmap) * 8;
    size_t total = 0;
    for (u32 bit = 0; bitmap != NULL && bit < bitmap_bits; bit++) {
        total += (bitmap[bit / word_bits] >> (bit % word_bits)) & 1;
    }
    *count = total;
    if (total == 0) {
        return NULL;
    }
    size_t *offsets = collector_allocate_metadata(total * sizeof(size_t));
    if (offsets == NULL) {
        __builtin_trap();
    }
    size_t index = 0;
    for (u32 bit = 0; bit < bitmap_bits; bit++) {
        if ((bitmap[bit / word_bits] >> (bit % word_bits)) & 1) {
            offsets[index++] = (size_t)bit * sizeof(netwasm_reference_t);
        }
    }
    return offsets;
}

static const size_t reference_element_offsets[] = {0};

void collector_object_layout(const void *object, NetWasmCollectorLayout *layout)
{
    netwasm_reference_t reference = (netwasm_reference_t)(uintptr_t)object;
    u32 type_id = *(const u32 *)object;
    const TypeDescriptor *type = &type_descriptors[type_id];
    *layout = (NetWasmCollectorLayout){0};
    switch (type_data_kinds[type_id]) {
    case NETWASM_OBJECT_DATA_STRING:
        /* The characters and the NUL that follows them, as CoreCLR lays a string out. */
        layout->fixed_bytes = NETWASM_STRING_DATA_OFFSET;
        layout->element_size = sizeof(uint16_t);
        layout->element_count =
            (size_t)*(const u32 *)(uintptr_t)(reference + NETWASM_STRING_LENGTH_OFFSET) + 1;
        return;
    case NETWASM_OBJECT_DATA_ARRAY: {
        const TypeDescriptor *element = &type_descriptors[
            *(const u32 *)(uintptr_t)(reference + NETWASM_ARRAY_ELEMENT_TYPE_ID_OFFSET)];
        /* Elements are inline, so the data pointer marks where the fields end. */
        layout->fixed_bytes = (size_t)(*(const netwasm_reference_t *)(uintptr_t)(
            reference + NETWASM_ARRAY_DATA_POINTER_OFFSET) - reference);
        layout->element_count =
            *(const u32 *)(uintptr_t)(reference + NETWASM_ARRAY_LENGTH_OFFSET);
        if (element->value_registered) {
            layout->element_offsets = element->value_reference_offsets;
            layout->element_reference_count = element->value_reference_count;
            layout->element_size = element->value_size;
        } else {
            layout->element_offsets = reference_element_offsets;
            layout->element_reference_count = 1;
            layout->element_size = sizeof(netwasm_reference_t);
        }
        return;
    }
    default:
        layout->fixed_offsets = type->reference_offsets;
        layout->fixed_reference_count = type->reference_count;
        layout->fixed_bytes = type->size;
        return;
    }
}

/* An object of a registered type; collectors read its layout from the type id. */
static void *allocate_typed(size_t bytes, const TypeDescriptor *type)
{
    return collector_allocate_object(bytes, type->reference_count != 0);
}

static void *allocate_untraced(size_t bytes)
{
    return collector_allocate_object(bytes, false);
}

static void register_type(
    u32 type_id,
    u32 base_type_id,
    netwasm_address_t size,
    netwasm_address_t bitmap_address,
    u32 bitmap_bits,
    netwasm_address_t assignable_type_ids_address,
    u32 assignable_type_id_count,
    u32 has_finalizer,
    u32 is_interface)
{
    TypeDescriptor *entry;
    if (type_id >= type_capacity) {
        __builtin_trap();
    }
    entry = &type_descriptors[type_id];
    if (entry->registered) {
        return;
    }
    entry->reference_offsets = reference_offsets(
        bitmap_address, bitmap_bits, &entry->reference_count);
    entry->size = size;
    entry->base_type_id = base_type_id;
    entry->assignable_type_ids_address = assignable_type_ids_address;
    entry->assignable_type_id_count = assignable_type_id_count;
    entry->has_finalizer = has_finalizer;
    entry->is_interface = is_interface;
#if NETWASM_ALLOCATION_RUNS
    if (!has_finalizer && size < NETWASM_ALLOCATION_RUN_LIMIT) {
        size_t slot = NETWASM_ALLOCATION_SLOT((size_t)size);
        entry->allocation_slot = (u32)slot;
        entry->allocation_run = (u32)((slot / NETWASM_ALLOCATION_ALIGNMENT - 1) * 2 +
            (entry->reference_count != 0 ? 1u : 0u)) + 1;
    }
#endif
    entry->registered = 1;
}

static void register_value_type(
    u32 type_id,
    netwasm_address_t size,
    netwasm_address_t boxed_payload_offset,
    netwasm_address_t bitmap_address,
    u32 bitmap_bits)
{
    TypeDescriptor *entry;
    if (type_id >= type_capacity || !type_descriptors[type_id].registered) {
        __builtin_trap();
    }
    entry = &type_descriptors[type_id];
    if (entry->value_registered) {
        if (entry->value_size != size) {
            __builtin_trap();
        }
        return;
    }
    entry->value_reference_offsets = reference_offsets(
        bitmap_address, bitmap_bits, &entry->value_reference_count);
    entry->value_size = size;
    entry->boxed_payload_offset = boxed_payload_offset;
    entry->value_contains_references = 0;
    for (u32 bit = 0; bitmap_address != 0 && bit < bitmap_bits; bit++) {
        const NetWasmReferenceBitmapWord *bitmap = (const NetWasmReferenceBitmapWord *)(uintptr_t)bitmap_address;
        if ((bitmap[bit / (sizeof(NetWasmReferenceBitmapWord) * 8)] &
             ((NetWasmReferenceBitmapWord)1 << (bit % (sizeof(NetWasmReferenceBitmapWord) * 8)))) != 0) {
            entry->value_contains_references = 1;
        }
    }
    entry->value_registered = 1;
}

/* The runtime type table (RuntimeTypeTableEncoder in the compiler): every registered type's
   runtime information in one bit stream, least significant bit first, offsets in bits. */
static u32 type_table_read(netwasm_address_t table, uint64_t offset, u32 width)
{
    uint64_t word;
    if (width == 0) {
        return 0;
    }
    memcpy(&word, (const void *)(uintptr_t)(table + (netwasm_address_t)(offset >> 3)), sizeof(word));
    word >>= offset & 7;
    return width == 32 ? (u32)word : (u32)(word & ((UINT64_C(1) << width) - 1));
}

/* The runtime type table's header: RuntimeTypeTableEncoder.HeaderFields 32-bit fields, then its flag words. */
#define TYPE_TABLE_HEADER_BITS (21u * 32u)

static u32 type_table_header(netwasm_address_t table, u32 field)
{
    return type_table_read(table, (uint64_t)field * 32, 32);
}

/* Expands pooled reference bitmap index (0: no references) into scratch, one bit per slot. */
static netwasm_address_t type_table_bitmap(
    netwasm_address_t table, u32 index, u32 bits, NetWasmReferenceBitmapWord *scratch)
{
    size_t word_bits = sizeof(*scratch) * 8;
    u32 offset_bits = type_table_header(table, 14) & 63;
    u32 length_bits = type_table_header(table, 14) >> 6 & 63;
    uint64_t start;
    u32 length;
    if (index == 0) {
        return 0;
    }
    start = type_table_header(table, 13) +
        (uint64_t)type_table_header(table, 12) * offset_bits +
        type_table_read(table, type_table_header(table, 13) + (uint64_t)(index - 1) * offset_bits, offset_bits);
    length = type_table_read(table, start, length_bits);
    for (u32 bit = 0; bit < bits; bit++) {
        NetWasmReferenceBitmapWord mask = (NetWasmReferenceBitmapWord)1 << (bit % word_bits);
        if (bit % word_bits == 0) {
            scratch[bit / word_bits] = 0;
        }
        if (bit < length && type_table_read(table, start + length_bits + bit, 1) != 0) {
            scratch[bit / word_bits] |= mask;
        }
    }
    return (netwasm_address_t)(uintptr_t)scratch;
}

/* Registers every type of the table: the GC, allocator, boxing and casting read only what this
   leaves in the registry, and CoreLib reads the table's other fields in place. */
NETWASM_EXPORT("register_types")
void register_types(netwasm_address_t table)
{
    u32 capacity = type_table_header(table, 1);
    u32 widths = type_table_header(table, 2);
    u32 id_bits = widths & 63;
    u32 shape_index_bits = widths >> 6 & 63;
    u32 flag_index_bits = widths >> 12 & 63;
    u32 layout_index_bits = widths >> 18 & 63;
    u32 shape_bits = widths >> 24 & 63;
    u32 count_bits = type_table_header(table, 3) & 63;
    u32 layout_widths = type_table_header(table, 11);
    u32 size_bits = layout_widths & 63;
    u32 bitmap_index_bits = layout_widths >> 6 & 63;
    u32 payload_bits = layout_widths >> 12 & 63;
    u32 explicit_bases = type_table_header(table, 15);
    u32 assignable = type_table_header(table, 16);
    uint64_t explicit_ids = (uint64_t)explicit_bases + capacity;
    uint64_t lists = (uint64_t)assignable + capacity;
    u32 largest_size = 0;
    NetWasmReferenceBitmapWord *scratch;
    if (capacity > type_capacity) {
        __builtin_trap();
    }
    for (u32 layout = 0; layout < type_table_header(table, 9); layout++) {
        u32 size = type_table_read(table, type_table_header(table, 10) +
            (uint64_t)layout * (2 * size_bits + 2 * bitmap_index_bits + payload_bits), size_bits);
        largest_size = size > largest_size ? size : largest_size;
    }
    /* A layout has at most one bitmap bit per reference slot of its object. */
    scratch = collector_allocate_metadata(
        (largest_size / sizeof(netwasm_reference_t) / (sizeof(*scratch) * 8) + 1) * sizeof(*scratch));
    if (scratch == NULL) {
        __builtin_trap();
    }
    for (u32 id = 1; id < capacity; id++) {
        uint64_t shape = type_table_header(table, 8) + (uint64_t)type_table_read(table,
            type_table_header(table, 6) + (uint64_t)id * shape_index_bits, shape_index_bits) * shape_bits;
        u32 flag_index = type_table_read(table, shape, flag_index_bits);
        u32 base = type_table_read(table, type_table_header(table, 5) + (uint64_t)flag_index * id_bits, id_bits);
        u32 count = 0;
        u32 *assignable_ids = NULL;
        if (type_table_read(table, (uint64_t)explicit_bases + id, 1) != 0) {
            base = type_table_read(table, explicit_ids, id_bits);
            explicit_ids += id_bits;
        }
        if (type_table_read(table, (uint64_t)assignable + id, 1) != 0) {
            count = type_table_read(table, lists, count_bits);
            lists += count_bits;
            assignable_ids = collector_allocate_metadata(count * sizeof(u32));
            if (assignable_ids == NULL) {
                __builtin_trap();
            }
            for (u32 index = 0; index < count; index++, lists += id_bits) {
                assignable_ids[index] = type_table_read(table, lists, id_bits);
            }
        }
        if (flag_index != 0) {
            u32 flags = type_table_read(table, TYPE_TABLE_HEADER_BITS + (uint64_t)flag_index * 32, 32);
            uint64_t layout = type_table_header(table, 10) +
                (uint64_t)type_table_read(table, shape + flag_index_bits, layout_index_bits) *
                (2 * size_bits + 2 * bitmap_index_bits + payload_bits);
            u32 size = type_table_read(table, layout, size_bits);
            u32 bits = (size + sizeof(netwasm_reference_t) - 1) / sizeof(netwasm_reference_t);
            register_type(id, base, size,
                type_table_bitmap(table, type_table_read(table, layout + size_bits, bitmap_index_bits), bits, scratch),
                bits, (netwasm_address_t)(uintptr_t)assignable_ids, count,
                (flags >> 29) & 1, (flags >> 2) & 1);
            if ((flags >> 30) & 1) {
                u32 value_size = type_table_read(table, layout + size_bits + bitmap_index_bits, size_bits);
                u32 value_bits = (value_size + sizeof(netwasm_reference_t) - 1) / sizeof(netwasm_reference_t);
                register_value_type(id, value_size,
                    type_table_read(table, layout + 2 * size_bits + bitmap_index_bits, payload_bits),
                    type_table_bitmap(table, type_table_read(table,
                        layout + 2 * size_bits + bitmap_index_bits + payload_bits, bitmap_index_bits),
                        value_bits, scratch),
                    value_bits);
            }
        }
    }
}

/* Registers every type again as an edit of a running program wrote the table: a type the program had keeps its id and the
   layout of its objects, but the edit may be the first to make objects of it or to give it a finalizer, and it may convert
   to a type the edit added. A type the table no longer has stays as it was. Only a hot-reload build imports it. */
NETWASM_EXPORT("extend_types")
void extend_types(netwasm_address_t table)
{
    u32 capacity = type_table_header(table, 1);
    u32 widths = type_table_header(table, 2);
    u32 shape_index_bits = widths >> 6 & 63;
    u32 flag_index_bits = widths >> 12 & 63;
    u32 shape_bits = widths >> 24 & 63;
    if (capacity > type_capacity) {
        __builtin_trap();
    }
    for (u32 id = 1; id < capacity; id++) {
        TypeDescriptor *entry = &type_descriptors[id];
        u32 shape = type_table_read(table, type_table_header(table, 6) + (uint64_t)id * shape_index_bits, shape_index_bits);
        if (type_table_read(table, type_table_header(table, 8) + (uint64_t)shape * shape_bits, flag_index_bits) == 0) {
            continue;
        }
        if (entry->reference_count != 0) {
            collector_release_metadata((void *)entry->reference_offsets);
        }
        if (entry->value_reference_count != 0) {
            collector_release_metadata((void *)entry->value_reference_offsets);
        }
        if (entry->assignable_type_id_count != 0) {
            collector_release_metadata((void *)(uintptr_t)entry->assignable_type_ids_address);
        }
        *entry = (TypeDescriptor){0};
    }
    register_types(table);
}

/* CoreLib's flags, the TypeCode and the rest that RuntimeTypeTableEncoder has in a type's flag word. */
static u32 type_table_flags(netwasm_address_t table, u32 type_id)
{
    u32 widths = type_table_header(table, 2);
    u32 shape_index_bits = widths >> 6 & 63;
    u32 shape = type_table_read(table, type_table_header(table, 6) + (uint64_t)type_id * shape_index_bits, shape_index_bits);
    u32 flags = type_table_read(table, type_table_header(table, 8) + (uint64_t)shape * (widths >> 24 & 63), widths >> 12 & 63);
    return type_table_read(table, TYPE_TABLE_HEADER_BITS + (uint64_t)flags * 32, 32);
}

/* Whether objects of the one type hold the same number as those of the other, which is a number with a TypeCode of its own or
   an enum of one. What an edit adds to the table answers too. Only a hot-reload build imports it. */
NETWASM_EXPORT("type_shares_number")
u32 type_shares_number(netwasm_address_t table, u32 type_id, u32 other_type_id)
{
    return ((type_table_flags(table, type_id) ^ type_table_flags(table, other_type_id)) >> 24 & 31) == 0;
}

/* CoreLib's Type.BaseType and IsAssignableFrom ask the registry casting uses. */
NETWASM_EXPORT("type_base_id")
u32 type_base_id(u32 type_id)
{
    return type_id < type_capacity && type_descriptors[type_id].registered
        ? type_descriptors[type_id].base_type_id
        : 0;
}

NETWASM_EXPORT("type_is_assignable")
u32 type_is_assignable(u32 actual_type_id, u32 target_type_id)
{
    return is_type_assignable(actual_type_id, target_type_id);
}

/* The program's static roots: a count, then each root's address (StaticRootTableBuilder). The collector reads the table
   in place, so a second one, whose roots would replace the first one's, traps. */
NETWASM_EXPORT("register_static_roots")
void register_static_roots(netwasm_address_t table)
{
    if (static_roots != NULL) {
        __builtin_trap();
    }
    static_root_count = *(const u32 *)(uintptr_t)table;
    static_roots = (const u32 *)(uintptr_t)table + 1;
}

static NetWasmStrongHandleTable strong_handle_table;

enum { FRAME_ARENA_MINIMUM_CHUNK_SIZE = 4096 };
enum { ROOT_ARENA_INITIAL_CAPACITY = 128 * 1024 };


static FrameArenaChunk *frame_arena_create_chunk(size_t required_capacity)
{
    size_t capacity = required_capacity > FRAME_ARENA_MINIMUM_CHUNK_SIZE
        ? required_capacity
        : FRAME_ARENA_MINIMUM_CHUNK_SIZE;
    if (capacity > SIZE_MAX - sizeof(FrameArenaChunk) - 15u) {
        return NULL;
    }
    FrameArenaChunk *chunk = collector_allocate_metadata(
        sizeof(FrameArenaChunk) + 15u + capacity);
    if (chunk == NULL) {
        return NULL;
    }
    chunk->next = NULL;
    chunk->previous = NULL;
    chunk->saved_cursor = 0;
    chunk->capacity = capacity;
    return chunk;
}

static inline __attribute__((always_inline)) unsigned char *frame_arena_bytes(
    FrameArenaChunk *chunk)
{
    /* Metadata allocation need only satisfy the platform's natural alignment,
       which is eight bytes in Wasm. Value-frame storage requires sixteen. */
    return (unsigned char *)(((uintptr_t)chunk->bytes + 15u) & ~(uintptr_t)15u);
}

/* A frame the arena cannot hold is a stack overflow, and fails fast as desktop .NET's does. No caller of a frame entry
   checks its result, so returning no frame would let a method store its locals, roots and stackalloc blocks at
   address 0 and run on. */
static _Noreturn void frame_arena_exhausted(void)
{
    __builtin_trap();
}

/* Never returns NULL: a chunk it cannot allocate fails fast. */
static void *frame_arena_allocate_slow(
    FrameArena *arena,
    size_t size)
{
    FrameArenaChunk *chunk = arena->current;
    if (chunk == NULL) {
        chunk = frame_arena_create_chunk(size);
        if (chunk == NULL) {
            frame_arena_exhausted();
        }
    } else {
        FrameArenaChunk *next = chunk->next;
        if (next == NULL || next->capacity < size) {
            next = frame_arena_create_chunk(size);
            if (next == NULL) {
                frame_arena_exhausted();
            }
            next->next = chunk->next;
            chunk->next = next;
        }
        /* Do not publish a transition until allocation has succeeded. Cached
           successors can be reparented after insertion of a larger chunk. */
        chunk->saved_cursor = arena->cursor;
        next->previous = chunk;
        chunk = next;
    }

    uintptr_t start = (uintptr_t)frame_arena_bytes(chunk);
    arena->current = chunk;
    arena->begin = start;
    arena->cursor = start + size;
    arena->limit = start + chunk->capacity;
    return (void *)start;
}

/* Whether the value arena ever had a chunk: only entering a value frame gives it one. Unwinding asks this before it
   writes the arena or the list, so a link without the functions that enter value frames drops everything that handles
   them. The arena's own fields cannot tell the link that, since unwinding writes marks it read from memory to them. */
static bool value_arena_started;

static __attribute__((noinline)) void *value_frame_allocate_slow(size_t size)
{
    value_arena_started = true;
    return frame_arena_allocate_slow(&value_frame_arena, size);
}

static inline __attribute__((always_inline)) void *value_frame_allocate(size_t size)
{
    uintptr_t cursor = value_frame_arena.cursor;
    if (size <= value_frame_arena.limit - cursor) {
        value_frame_arena.cursor = cursor + size;
        return (void *)cursor;
    }
    return value_frame_allocate_slow(size);
}

static inline __attribute__((always_inline)) void frame_arena_rewind(
    FrameArena *arena,
    FrameArenaChunk *chunk,
    void *allocation)
{
    /* The leave operation has already proved this is an active frame. */
    if (arena->current != chunk) {
        arena->current = chunk;
        arena->begin = (uintptr_t)frame_arena_bytes(chunk);
        arena->limit = arena->begin + chunk->capacity;
    }
    arena->cursor = (uintptr_t)allocation;
}

NETWASM_EXPORT("handle_new") u32 handle_new(netwasm_reference_t target)
{
    return strong_handle_table_create(&strong_handle_table, target);
}

NETWASM_EXPORT("handle_get") netwasm_reference_t handle_get(u32 handle)
{
    return strong_handle_table_get(&strong_handle_table, handle);
}

NETWASM_EXPORT("handle_release") void handle_release(u32 handle)
{
    strong_handle_table_release(&strong_handle_table, handle);
}


/* root_frame_enter's cold half: a frame of no slots, the arena's first chunk (sized for a deep call chain), the next
   chunk, or a frame too large to address. A frame of no slots takes the cursor and stays in the current chunk, even a
   full one. The runtime policy keeps it a function of its own: Binaryen would inline it into its one caller, and a
   browser that inlines the frame entry into a method would spend its limited inlining budget on it. */
NETWASM_EXPORT("root_frame_enter_slow")
netwasm_address_t root_frame_enter_slow(u32 slot_count)
{
    if ((size_t)slot_count > SIZE_MAX / sizeof(netwasm_reference_t)) {
        frame_arena_exhausted();
    }
    size_t slot_bytes = (size_t)slot_count * sizeof(netwasm_reference_t);
    if (slot_bytes == 0 && root_frame_arena.current != NULL) {
        return (netwasm_address_t)root_frame_arena.cursor;
    }
    if (root_frame_arena.current == NULL) {
        size_t capacity = slot_bytes > ROOT_ARENA_INITIAL_CAPACITY
            ? slot_bytes : ROOT_ARENA_INITIAL_CAPACITY;
        void *initial = frame_arena_allocate_slow(&root_frame_arena, capacity);
        root_frame_arena.cursor = (uintptr_t)initial + slot_bytes;
        return (netwasm_address_t)(uintptr_t)initial;
    }
    return (netwasm_address_t)(uintptr_t)frame_arena_allocate_slow(&root_frame_arena, slot_bytes);
}

/* Inlined into every method with roots, so the common path is one bound test and a bump. The test counts slots, which
   cannot overflow as bytes can: an empty arena (all of its fields 0), a frame of no slots and one too large to address
   all fail it and take the cold half. */
NETWASM_EXPORT("root_frame_enter")
netwasm_address_t root_frame_enter(u32 slot_count)
{
    /* Every managed root slot is published before a collecting safepoint. */
    uintptr_t cursor = root_frame_arena.cursor;
    if (__builtin_expect(
            (size_t)slot_count - 1u < (root_frame_arena.limit - cursor) / sizeof(netwasm_reference_t), 1)) {
        root_frame_arena.cursor = cursor + (size_t)slot_count * sizeof(netwasm_reference_t);
        return (netwasm_address_t)cursor;
    }
    return root_frame_enter_slow(slot_count);
}

/* root_frame_leave's cold half: a frame at the start of its chunk returns to the chunk before it, if any. Every other
   frame traps, as does any frame of an empty arena, whose fields are all 0. A function of its own for the reason
   root_frame_enter's is. */
NETWASM_EXPORT("root_frame_leave_slow")
void root_frame_leave_slow(netwasm_address_t frame)
{
    uintptr_t address = (uintptr_t)frame;
    if (address != root_frame_arena.begin || root_frame_arena.current == NULL) {
        __builtin_trap();
    }
    if (root_frame_arena.current->previous != NULL) {
        FrameArenaChunk *previous = root_frame_arena.current->previous;
        root_frame_arena.current = previous;
        root_frame_arena.begin = (uintptr_t)frame_arena_bytes(previous);
        root_frame_arena.limit = root_frame_arena.begin + previous->capacity;
        root_frame_arena.cursor = previous->saved_cursor;
    } else {
        root_frame_arena.cursor = address;
    }
}

/* Traps unless the frame lies in the current chunk, at or below the cursor, on a slot boundary. One unsigned compare
   covers all of it: the frame's offset in the chunk, rotated so that the bits a slot boundary has clear come first, is
   a slot number for a frame on a boundary and larger than any for another. The chunk's first slot, 0 minus one, fails
   the compare with the frames that trap, and the cold half tells them apart. Inlined into every method with roots. */
NETWASM_EXPORT("root_frame_leave")
void root_frame_leave(netwasm_address_t frame)
{
    uintptr_t address = (uintptr_t)frame;
    uintptr_t begin = root_frame_arena.begin;
    uintptr_t offset = address - begin;
    uintptr_t slot = offset / sizeof(netwasm_reference_t) |
        offset % sizeof(netwasm_reference_t) * (UINTPTR_MAX / sizeof(netwasm_reference_t) + 1u);
    if (__builtin_expect(
            slot - 1u < (root_frame_arena.cursor - begin) / sizeof(netwasm_reference_t), 1)) {
        root_frame_arena.cursor = address;
        return;
    }
    root_frame_leave_slow(frame);
}

/* A landing pad's cell for the exception in flight: a one-slot root frame of its own, entered after the pad rewound the
   arenas. Out of line, so a method's landing pads stay a call each rather than an inlined frame entry. */
NETWASM_EXPORT("exception_cell_enter")
netwasm_address_t exception_cell_enter(netwasm_reference_t exception)
{
    netwasm_address_t cell = root_frame_enter(1);
    *(netwasm_reference_t *)(uintptr_t)cell = exception;
    return cell;
}

/* A catch handler that ends normally leaves its exception cell, the newest root frame. */
NETWASM_EXPORT("exception_cell_leave")
void exception_cell_leave(netwasm_address_t cell)
{
    root_frame_leave(cell);
}

/* Pushes a value frame whose bytes, rounded up to sixteen, are followed by
   extra bytes, and returns its bytes. A frame without a map writes nothing
   beyond its links, and only a mapped frame joins the list. */
static inline __attribute__((always_inline)) unsigned char *value_frame_push(
    netwasm_address_t byte_count,
    size_t extra,
    int mapped,
    netwasm_address_t *aligned)
{
    const netwasm_address_t alignment = 16u;
    netwasm_address_t aligned_count;
    ValueFrame *frame;
    if (byte_count > UINT32_MAX - (alignment - 1u) ||
        byte_count > SIZE_MAX - (alignment - 1u)) {
        frame_arena_exhausted();
    }
    aligned_count = (byte_count + alignment - 1u) & ~(alignment - 1u);
    if ((size_t)aligned_count > SIZE_MAX - sizeof(ValueFrame) - extra) {
        frame_arena_exhausted();
    }
    frame = (ValueFrame *)value_frame_allocate(
        sizeof(ValueFrame) + (size_t)aligned_count + extra);
    frame->previous = value_frame;
    frame->chunk = value_frame_arena.current;
    if (mapped) {
        value_frame = frame;
    }
    *aligned = aligned_count;
    return frame->bytes;
}

/* Rewinds the arena to a frame being left. A mapped frame's chunk carries its
   tags, so it never matches the current chunk and only it strips them. */
static inline __attribute__((always_inline)) void value_frame_arena_rewind(ValueFrame *frame)
{
    if (frame->chunk == value_frame_arena.current) {
        value_frame_arena.cursor = (uintptr_t)frame;
        return;
    }
    frame_arena_rewind(
        &value_frame_arena,
        (FrameArenaChunk *)((uintptr_t)frame->chunk &
            ~(uintptr_t)(VALUE_FRAME_MAPPED | VALUE_FRAME_MAP_FOLLOWS)),
        frame);
}

NETWASM_EXPORT("value_frame_enter")
netwasm_address_t value_frame_enter(netwasm_address_t byte_count)
{
    netwasm_address_t aligned;
    return (netwasm_address_t)(uintptr_t)value_frame_push(byte_count, 0, 0, &aligned);
}

NETWASM_EXPORT("value_frame_enter_mapped")
netwasm_address_t value_frame_enter_mapped(
    netwasm_address_t byte_count,
    u32 reference_words,
    u64 first_references)
{
    netwasm_address_t aligned;
    unsigned char *bytes;
    ValueFrame *frame;
    u64 *references;
    if (reference_words == 0) {
        return value_frame_enter(byte_count);
    }
    if (reference_words == 1) {
        bytes = value_frame_push(byte_count, 0, 1, &aligned);
        frame = value_frame;
        frame->references = first_references;
        frame->chunk = (FrameArenaChunk *)((uintptr_t)frame->chunk | VALUE_FRAME_MAPPED);
        return (netwasm_address_t)(uintptr_t)bytes;
    }
    if ((size_t)reference_words > (SIZE_MAX - sizeof(ValueFrame) - 15u) / sizeof(u64)) {
        frame_arena_exhausted();
    }
    /* A longer map's room is rounded up to sixteen too, so the frames entered
       after this one keep their bytes aligned. */
    bytes = value_frame_push(
        byte_count,
        ((size_t)reference_words * sizeof(u64) + 15u) & ~(size_t)15u,
        1,
        &aligned);
    frame = value_frame;
    /* The caller stores any later nonzero words before its first safepoint. */
    references = (u64 *)(void *)(bytes + aligned);
    references[0] = first_references;
    memset(references + 1, 0, (size_t)(reference_words - 1) * sizeof(u64));
    frame->references = (u64)reference_words << 32 | (u64)aligned;
    frame->chunk = (FrameArenaChunk *)((uintptr_t)frame->chunk |
        VALUE_FRAME_MAPPED | VALUE_FRAME_MAP_FOLLOWS);
    return (netwasm_address_t)(uintptr_t)bytes;
}

/* Leaving a frame the fast path did not: one from an earlier chunk, after
   the frames above it crossed into later ones, or an address that is not an
   active frame, such as a frame already left, which traps. The chunk must be one the arena passed through,
   and the frame inside it. */
static __attribute__((noinline)) void value_frame_leave_slow(uintptr_t bytes, ValueFrame *target)
{
    if (bytes == 0 || (bytes & 15u) != 0 || target->chunk == value_frame_arena.current) {
        __builtin_trap();
    }
    FrameArenaChunk *chunk = value_frame_arena.current;
    while (chunk != NULL && chunk != target->chunk) {
        chunk = chunk->previous;
    }
    if (chunk == NULL || (uintptr_t)target < (uintptr_t)frame_arena_bytes(chunk) ||
        (uintptr_t)target >= (uintptr_t)frame_arena_bytes(chunk) + chunk->capacity) {
        __builtin_trap();
    }
    value_frame = target->previous;
    frame_arena_rewind(&value_frame_arena, chunk, target);
}

/* Leaves a frame without references: the list returns to how it stood when
   the frame was entered, and the arena to the frame. A frame in the current
   chunk leaves at once and forgets its chunk, so leaving it again takes the
   slow path and traps; that store costs less than comparing the frame with
   the cursor on every leave. Anything else takes the slow path. */
NETWASM_EXPORT("value_frame_leave")
void value_frame_leave(netwasm_address_t frame)
{
    uintptr_t bytes = (uintptr_t)frame;
    ValueFrame *target = (ValueFrame *)(void *)(bytes - offsetof(ValueFrame, bytes));
    if (target->chunk == value_frame_arena.current) {
        value_frame = target->previous;
        target->chunk = NULL;
        value_frame_arena.cursor = (uintptr_t)target;
        return;
    }
    value_frame_leave_slow(bytes, target);
}

/* Leaving a mapped frame the fast path did not: one an exception left frames
   above, or one in an earlier chunk. It must still be on the list a collection
   traces. */
static __attribute__((noinline)) void value_frame_leave_mapped_slow(ValueFrame *target)
{
    ValueFrame *listed = value_frame;
    while (listed != NULL && listed != target) {
        listed = listed->previous;
    }
    if (listed == NULL) {
        __builtin_trap();
    }
    value_frame = target->previous;
    value_frame_arena_rewind(target);
}

/* Leaves a mapped frame. It is the newest on the list unless an exception left
   frames above it, and in the current chunk unless the frames above it crossed
   into later ones. */
NETWASM_EXPORT("value_frame_leave_mapped")
void value_frame_leave_mapped(netwasm_address_t frame)
{
    ValueFrame *target = (ValueFrame *)(void *)((unsigned char *)(uintptr_t)frame - offsetof(ValueFrame, bytes));
    if (target == value_frame &&
        ((uintptr_t)target->chunk & ~(uintptr_t)(VALUE_FRAME_MAPPED | VALUE_FRAME_MAP_FOLLOWS)) ==
            (uintptr_t)value_frame_arena.current) {
        value_frame = target->previous;
        value_frame_arena.cursor = (uintptr_t)target;
        return;
    }
    value_frame_leave_mapped_slow(target);
}

static void root_frame_rewind(uintptr_t mark)
{
    FrameArena *arena = &root_frame_arena;
    if (arena->current == NULL) {
        if (mark != 0) {
            __builtin_trap();
        }
        return;
    }
    /* A zero mark predates the first root frame: rewind to the empty arena. */
    int popped = 0;
    while (mark == 0 || !(arena->begin < mark && mark <= arena->limit)) {
        FrameArenaChunk *previous = arena->current->previous;
        if (previous == NULL) {
            if (mark != 0 && mark != arena->begin) {
                __builtin_trap();
            }
            mark = arena->begin;
            break;
        }
        arena->current = previous;
        arena->begin = (uintptr_t)frame_arena_bytes(previous);
        arena->limit = arena->begin + previous->capacity;
        popped = 1;
    }
    if (!popped && mark > arena->cursor) {
        __builtin_trap();
    }
    arena->cursor = mark;
}

/* Returns the value-frame list to a mark, and the arena to where it stood
   then. A mark taken before the arena had a chunk rewinds to its first. */
static void value_frame_rewind(const FrameMarks *marks)
{
    if (!value_arena_started) {
        if (marks->value != NULL || marks->value_chunk != NULL) {
            __builtin_trap();
        }
        return;
    }
    for (ValueFrame *frame = value_frame; frame != marks->value; frame = frame->previous) {
        if (frame == NULL) {
            __builtin_trap();
        }
    }
    value_frame = marks->value;
    FrameArenaChunk *chunk = marks->value_chunk;
    uintptr_t cursor = marks->value_cursor;
    if (chunk == NULL) {
        chunk = value_frame_arena.current;
        if (chunk == NULL) {
            return;
        }
        while (chunk->previous != NULL) {
            chunk = chunk->previous;
        }
        cursor = (uintptr_t)frame_arena_bytes(chunk);
    }
    frame_arena_rewind(&value_frame_arena, chunk, (void *)cursor);
}

/* Returns the value arena to a cursor read earlier, and the value list to how it stood then, which a landing pad pays
   for instead of a load of the list's head and the arena's chunk on the normal path. The cursor lies in one chunk the
   arena still passes through (chunks' bytes are disjoint, and the arena returns to a chunk only through its successors'
   previous links); a zero cursor was read before the arena had a chunk. A listed frame is newer than the cursor when it
   lies in a later chunk, or in the cursor's chunk at or above it, and the frames newer than it lead the list, since
   frames enter the list in arena order. */
static void value_frame_rewind_to_cursor(uintptr_t cursor)
{
    if (!value_arena_started) {
        if (cursor != 0) {
            __builtin_trap();
        }
        return;
    }
    FrameArenaChunk *current = value_frame_arena.current;
    if (cursor == 0) {
        value_frame = NULL;
        if (current == NULL) {
            return;
        }
        while (current->previous != NULL) {
            current = current->previous;
        }
        frame_arena_rewind(&value_frame_arena, current, frame_arena_bytes(current));
        return;
    }
    FrameArenaChunk *chunk = current;
    while (chunk != NULL && !(cursor >= (uintptr_t)frame_arena_bytes(chunk) &&
                                cursor <= (uintptr_t)frame_arena_bytes(chunk) + chunk->capacity)) {
        chunk = chunk->previous;
    }
    if (chunk == NULL) {
        __builtin_trap();
    }
    /* later walks back from the current chunk toward the cursor's, so each chunk between them is passed once. */
    FrameArenaChunk *later = current;
    ValueFrame *frame = value_frame;
    while (frame != NULL) {
        FrameArenaChunk *own = (FrameArenaChunk *)((uintptr_t)frame->chunk &
            ~(uintptr_t)(VALUE_FRAME_MAPPED | VALUE_FRAME_MAP_FOLLOWS));
        if (own == chunk) {
            if ((uintptr_t)frame < cursor) {
                break;
            }
        } else {
            while (later != own && later != chunk) {
                later = later->previous;
            }
            if (later != own) {
                break;
            }
        }
        frame = frame->previous;
    }
    value_frame = frame;
    frame_arena_rewind(&value_frame_arena, chunk, (void *)cursor);
}

/* A landing pad whose method holds its value frame from its prologue: the exception has left every frame entered since
   the block began, and none of the method's own, so the arenas return to where the method stood then, read from its
   frames rather than from marks. The root arena's cursor returns to root_mark (the end of the method's newest root
   frame, or a mark); the value arena to the end of the method's frame (value_frame_bytes, entered for
   value_frame_size bytes; its header gives its chunk and the map that follows a long one), and the value list to the
   frame when it is mapped, otherwise to the list it was entered over; the stack-trace frames to stack_trace of them
   unless it is UINT32_MAX (a program that records none). */
NETWASM_EXPORT("frames_unwind")
void frames_unwind(netwasm_address_t root_mark, netwasm_address_t value_frame_bytes, netwasm_address_t value_frame_size,
    u32 stack_trace)
{
    root_frame_rewind((uintptr_t)root_mark);
    ValueFrame *frame = (ValueFrame *)((uintptr_t)value_frame_bytes - offsetof(ValueFrame, bytes));
    uintptr_t tags = (uintptr_t)frame->chunk & (uintptr_t)(VALUE_FRAME_MAPPED | VALUE_FRAME_MAP_FOLLOWS);
    FrameArenaChunk *chunk = (FrameArenaChunk *)((uintptr_t)frame->chunk & ~tags);
    size_t map = (tags & VALUE_FRAME_MAP_FOLLOWS) != 0
        ? (((size_t)(frame->references >> 32) * sizeof(u64)) + 15u) & ~(size_t)15u
        : 0;
    uintptr_t end = (uintptr_t)frame->bytes + (((size_t)value_frame_size + 15u) & ~(size_t)15u) + map;
    if (chunk == NULL || end > (uintptr_t)frame_arena_bytes(chunk) + chunk->capacity) {
        __builtin_trap();
    }
    value_frame = (tags & VALUE_FRAME_MAPPED) != 0 ? frame : frame->previous;
    frame_arena_rewind(&value_frame_arena, chunk, (void *)end);
    if (stack_trace != UINT32_MAX) {
        if (stack_trace > stack_trace_frame_top) {
            __builtin_trap();
        }
        stack_trace_frame_top = stack_trace;
    }
}

static FrameMarks frame_marks_capture(void)
{
    FrameMarks marks;
    frame_marks_store(&marks);
    return marks;
}

static void frame_marks_restore(const FrameMarks *marks)
{
    if (marks->stack_trace > stack_trace_frame_top) {
        __builtin_trap();
    }
    root_frame_rewind(marks->root);
    value_frame_rewind(marks);
    stack_trace_frame_top = marks->stack_trace;
}

/* Takes `bytes` (below NETWASM_ALLOCATION_RUN_LIMIT) of zeroed storage from the
 * run for its size and tracing into *object, or returns false when that run is
 * exhausted or the collector keeps no runs. The caller stores the type word.
 * The result is the run's bound check itself, so an inlined caller branches once. */
static inline bool allocate_from_run(size_t bytes, bool contains_references, uintptr_t *object)
{
#if NETWASM_ALLOCATION_RUNS
    size_t slot = NETWASM_ALLOCATION_SLOT(bytes);
    NetWasmAllocationRun *run = &collector_allocation_runs[
        (slot / NETWASM_ALLOCATION_ALIGNMENT - 1) * 2 + (contains_references ? 1u : 0u)];
    uintptr_t start = (uintptr_t)run->cursor;
    uintptr_t next = start + slot;
    if (next > (uintptr_t)run->end) {
        return false;
    }
    run->cursor = (unsigned char *)next;
#ifndef NETWASM_RUNTIME_PACK
    allocation_count++;
#endif
    *object = start;
    return true;
#else
    (void)bytes;
    (void)contains_references;
    (void)object;
    return false;
#endif
}

/* Whether a test build's allocation hooks are set; they apply on the
 * allocator's slow path only, so a hooked allocation does not take a run. */
static inline bool allocation_hooks_active(void)
{
#ifdef NETWASM_RUNTIME_PACK
    return false;
#else
    return collect_before_allocation || fail_next_allocation || track_allocations;
#endif
}

/* Out of line, so allocate's run fast path stays small enough to inline into
 * managed callers. */
static __attribute__((noinline)) netwasm_reference_t allocate_registered(
    netwasm_address_t size,
    u32 type_id)
{
    void *allocation;
    collect_for_allocation_test();
#ifndef NETWASM_RUNTIME_PACK
    if (fail_next_allocation) {
        fail_next_allocation = 0;
        return 0;
    }
#endif
    if (type_id >= type_capacity || !type_descriptors[type_id].registered ||
        size != type_descriptors[type_id].size) {
        __builtin_trap();
    }
    allocation = allocate_typed(size, &type_descriptors[type_id]);
    if (allocation == NULL) {
        return 0;
    }
    ((u32 *)allocation)[0] = type_id;
    allocation_root = (uintptr_t)allocation;
#ifndef NETWASM_RUNTIME_PACK
    allocation_count++;
#endif
    track(allocation);
    allocation_root = 0;
    type_data_kinds[type_id] = NETWASM_OBJECT_DATA_FIELDS;
    return (netwasm_reference_t)(uintptr_t)allocation;
}

NETWASM_EXPORT("allocate")
netwasm_reference_t allocate(netwasm_address_t size, u32 type_id)
{
    if (type_id >= type_capacity) {
        __builtin_trap();
    }
#if NETWASM_ALLOCATION_RUNS
    const TypeDescriptor *entry = &type_descriptors[type_id];
    u32 run_index = entry->allocation_run;
#ifndef NETWASM_RUNTIME_PACK
    /* The compiler passes the registered size and never a finalizable type
     * here; test builds check it, and their allocation hooks take the slow path. */
    if (entry->has_finalizer || (entry->registered && size != entry->size)) {
        __builtin_trap();
    }
    if (allocation_hooks_active()) {
        run_index = 0;
    }
#endif
    if (run_index != 0) {
        NetWasmAllocationRun *run = &collector_allocation_runs[run_index - 1];
        uintptr_t object = (uintptr_t)run->cursor;
        uintptr_t next = object + entry->allocation_slot;
        if (next <= (uintptr_t)run->end) {
            run->cursor = (unsigned char *)next;
            *(u32 *)object = type_id;
#ifndef NETWASM_RUNTIME_PACK
            allocation_count++;
#endif
            return (netwasm_reference_t)object;
        }
    }
#else
    if (type_descriptors[type_id].has_finalizer) {
        __builtin_trap();
    }
#endif
    return allocate_registered(size, type_id);
}

/* Allocates an object of a non-finalizable type whose size and references the
 * caller knows: compiled newobj, boxing and delegate construction. Inlined
 * with constant arguments, the run is a constant and the allocation reads only
 * its cursor and end. */
NETWASM_EXPORT("allocate_object")
netwasm_reference_t allocate_object(netwasm_address_t size, u32 type_id, u32 contains_references)
{
#if NETWASM_ALLOCATION_RUNS
    if ((size_t)size < NETWASM_ALLOCATION_RUN_LIMIT) {
#ifndef NETWASM_RUNTIME_PACK
        /* The compiler passes the registered size and whether the registered
         * layout has references; test builds check both. */
        size_t slot = NETWASM_ALLOCATION_SLOT((size_t)size);
        if (type_id >= type_capacity || !type_descriptors[type_id].registered ||
            type_descriptors[type_id].allocation_run !=
                (slot / NETWASM_ALLOCATION_ALIGNMENT - 1) * 2 + (contains_references != 0) + 1) {
            __builtin_trap();
        }
        if (allocation_hooks_active()) {
            return allocate(size, type_id);
        }
#endif
        uintptr_t object;
        if (allocate_from_run((size_t)size, contains_references != 0, &object)) {
            *(u32 *)object = type_id;
            return (netwasm_reference_t)object;
        }
    }
#else
    (void)contains_references;
#endif
    /* Out of line, so the inlined fast path stays a bump. */
    return allocate_registered(size, type_id);
}

/* The run that compiled newobj at O1 to O3 bumps inline for an object of `bytes`,
 * with allocation_slot: when cursor + slot <= end it takes the slot at cursor and
 * stores the type id, and otherwise publishes its roots and calls allocate. A
 * collector without runs, an object too large for one, and a test build's
 * allocation hooks get an exhausted run. Neither function collects; inlined with
 * constant arguments, each folds to a constant or one load. */
static NetWasmAllocationRun exhausted_allocation_run;

NETWASM_EXPORT("allocation_run")
NetWasmAllocationRun *allocation_run(netwasm_address_t size, u32 type_id, u32 contains_references)
{
#if NETWASM_ALLOCATION_RUNS
    if ((size_t)size < NETWASM_ALLOCATION_RUN_LIMIT) {
        size_t slot = NETWASM_ALLOCATION_SLOT((size_t)size);
        size_t index = (slot / NETWASM_ALLOCATION_ALIGNMENT - 1) * 2 + (contains_references != 0);
#ifndef NETWASM_RUNTIME_PACK
        /* The compiler passes the registered size and whether the registered
         * layout has references; test builds check both. */
        if (type_id >= type_capacity || !type_descriptors[type_id].registered ||
            type_descriptors[type_id].allocation_run != index + 1) {
            __builtin_trap();
        }
        if (allocation_hooks_active()) {
            return &exhausted_allocation_run;
        }
#endif
        return &collector_allocation_runs[index];
    }
#endif
    (void)size;
    (void)type_id;
    (void)contains_references;
    return &exhausted_allocation_run;
}

NETWASM_EXPORT("allocation_slot")
netwasm_address_t allocation_slot(netwasm_address_t size)
{
    return (netwasm_address_t)NETWASM_ALLOCATION_SLOT((size_t)size);
}

/* Whether this build's collector keeps runs, a constant once inlined, so the
 * inline bump folds away for collectors without them (Compact, Bump, stress). */
NETWASM_EXPORT("allocation_runs_enabled")
u32 allocation_runs_enabled(void)
{
    return NETWASM_ALLOCATION_RUNS;
}

/* The inline bump's fallback: the allocator itself, so once inlined the bump's
 * slow path calls it directly. */
NETWASM_EXPORT("allocate_object_fallback")
netwasm_reference_t allocate_object_fallback(netwasm_address_t size, u32 type_id)
{
    return allocate_registered(size, type_id);
}

NETWASM_EXPORT("boxed_value_clone")
netwasm_reference_t boxed_value_clone(netwasm_reference_t source)
{
    u32 type_id;
    TypeDescriptor *entry;
    netwasm_reference_t clone;
    if (source == 0) {
        __builtin_trap();
    }
    type_id = *(const u32 *)(uintptr_t)source;
    if (type_id >= type_capacity) {
        __builtin_trap();
    }
    entry = &type_descriptors[type_id];
    if (!entry->registered || !entry->value_registered ||
        entry->boxed_payload_offset > entry->size ||
        entry->value_size > entry->size - entry->boxed_payload_offset) {
        __builtin_trap();
    }
    clone = allocate_registered(entry->size, type_id);
    if (clone == 0) {
        return 0;
    }
    collector_move_value_range(
        clone,
        (void *)(uintptr_t)(clone + entry->boxed_payload_offset),
        (const void *)(uintptr_t)(source + entry->boxed_payload_offset),
        1,
        entry->value_size);
    return clone;
}

NETWASM_EXPORT("runtime_helpers_equals")
u32 runtime_helpers_equals(
    netwasm_reference_t left,
    netwasm_reference_t right)
{
    u32 left_type_id;
    u32 right_type_id;
    netwasm_address_t index;
    TypeDescriptor *entry;
    const unsigned char *left_bytes;
    const unsigned char *right_bytes;
    if (left == right) {
        return 1;
    }
    if (left == 0 || right == 0) {
        return 0;
    }
    left_type_id = *(const u32 *)(uintptr_t)left;
    right_type_id = *(const u32 *)(uintptr_t)right;
    if (left_type_id >= type_capacity || right_type_id >= type_capacity) {
        __builtin_trap();
    }
    if (left_type_id != right_type_id) {
        return 0;
    }
    entry = &type_descriptors[left_type_id];
    if (!entry->registered || !entry->value_registered) {
        return 0;
    }
    if (entry->boxed_payload_offset > entry->size ||
        entry->value_size > entry->size - entry->boxed_payload_offset) {
        __builtin_trap();
    }
    left_bytes = (const unsigned char *)(uintptr_t)(
        left + entry->boxed_payload_offset);
    right_bytes = (const unsigned char *)(uintptr_t)(
        right + entry->boxed_payload_offset);
    for (index = 0; index < entry->value_size; index++) {
        if (left_bytes[index] != right_bytes[index]) {
            return 0;
        }
    }
    return 1;
}

NETWASM_FINALIZATION_EXPORT("allocate_finalizable")
netwasm_reference_t allocate_finalizable(netwasm_address_t size, u32 type_id)
{
    netwasm_reference_t object;
#ifndef NETWASM_NO_FINALIZATION
    void *allocation;
    if (type_id >= type_capacity || !type_descriptors[type_id].registered ||
        size != type_descriptors[type_id].size ||
        !type_descriptors[type_id].has_finalizer) {
        __builtin_trap();
    }
    object = allocate_registered(size, type_id);
    allocation = (void *)(uintptr_t)object;
    if (allocation == NULL) {
        return 0;
    }
    allocation_root = (uintptr_t)allocation;
    collector_register_finalizer(
        allocation,
        managed_finalizer,
        (void *)(uintptr_t)type_id,
        NULL,
        NULL);
    allocation_root = 0;
    return object;
#else
    object = allocate_registered(size, type_id);
    return object;
#endif
}

static int is_power_of_two(netwasm_address_t value)
{
    return value != 0 && (value & (value - 1)) == 0;
}

NETWASM_EXPORT("component_free")
void component_free(netwasm_address_t address)
{
    ComponentAllocationHeader *header;
    if (address == 0) {
        return;
    }
#ifndef NETWASM_RUNTIME_PACK
    if (component_active_allocation_count == 0) {
        __builtin_trap();
    }
#endif
    header = (ComponentAllocationHeader *)(uintptr_t)address - 1;
#ifndef NETWASM_RUNTIME_PACK
    component_active_allocation_count--;
#endif
        netwasm_unmanaged_free(header->allocation);
}

NETWASM_EXPORT("component_realloc")
netwasm_address_t component_realloc(
    netwasm_address_t old_address,
    netwasm_address_t old_size,
    netwasm_address_t alignment,
    netwasm_address_t new_size)
{
    netwasm_address_t allocation_size;
    netwasm_address_t allocation_address;
    netwasm_address_t aligned_address;
    ComponentAllocationHeader *header;
    void *allocation;
    size_t copy_size;

    if (new_size == 0) {
        if (old_size != 0) {
            component_free(old_address);
        }
        return 0;
    }
    if (!is_power_of_two(alignment)) {
        __builtin_trap();
    }
#ifndef NETWASM_RUNTIME_PACK
    if (fail_next_component_allocation) {
        fail_next_component_allocation = 0;
        return 0;
    }
#endif
    if (alignment < sizeof(void *)) {
        alignment = sizeof(void *);
    }
    if (new_size > UINTPTR_MAX - sizeof(ComponentAllocationHeader) -
            (alignment - 1)) {
        return 0;
    }
#ifdef NETWASM_FORCE_COMPONENT_COLLECTION
    if (initialized) {
        collect_internal();
    }
#endif
    allocation_size = new_size + sizeof(ComponentAllocationHeader) +
        alignment - 1;
        allocation = netwasm_unmanaged_allocate((size_t)allocation_size);
    if (allocation == NULL) {
        return 0;
    }
    allocation_address = (netwasm_address_t)(uintptr_t)allocation +
        sizeof(ComponentAllocationHeader);
    aligned_address = netwasm_align_address(allocation_address, alignment);
    header = (ComponentAllocationHeader *)(uintptr_t)aligned_address - 1;
    header->allocation = allocation;
    header->size = new_size;
    header->alignment = alignment;
#ifndef NETWASM_RUNTIME_PACK
    component_active_allocation_count++;
#endif
    if (old_size != 0) {
        copy_size = old_size < new_size ? (size_t)old_size : (size_t)new_size;
        memcpy((void *)(uintptr_t)aligned_address,
               (const void *)(uintptr_t)old_address,
               copy_size);
        component_free(old_address);
    }
    return aligned_address;
}

/* NativeMemory, and Marshal's HGlobal and CoTaskMem memory over it, are libc's
   malloc, realloc and free, as on .NET for Unix: a block a native library
   allocates can be freed from managed code, and the other way round. The aligned
   forms follow upstream's System.Native (posix_memalign, and a realloc that
   copies the usable size). component_realloc keeps the canonical ABI's own
   header-carrying blocks. */
NETWASM_EXPORT("native_alloc")
netwasm_address_t native_alloc(netwasm_address_t size)
{
    size_t bytes = (size_t)(size == 0 ? 1 : size);
    void *block = native_block_cache_take(bytes);
    if (block == NULL) {
        block = netwasm_unmanaged_allocate(bytes);
    }
    return (netwasm_address_t)(uintptr_t)block;
}

NETWASM_EXPORT("native_realloc")
netwasm_address_t native_realloc(
    netwasm_address_t address,
    netwasm_address_t size)
{
    return (netwasm_address_t)(uintptr_t)netwasm_unmanaged_reallocate(
        (void *)(uintptr_t)address,
        (size_t)(size == 0 ? 1 : size));
}

NETWASM_EXPORT("native_free")
void native_free(netwasm_address_t address)
{
    void *block = (void *)(uintptr_t)address;
    if (block != NULL && !native_block_cache_keep(block)) {
        netwasm_unmanaged_free(block);
    }
}

NETWASM_EXPORT("native_aligned_alloc")
netwasm_address_t native_aligned_alloc(
    netwasm_address_t size,
    netwasm_address_t alignment)
{
    if (!is_power_of_two(alignment)) {
        __builtin_trap();
    }
    if (alignment < sizeof(void *)) {
        alignment = sizeof(void *);
    }
    return (netwasm_address_t)(uintptr_t)netwasm_unmanaged_allocate_aligned(
        (size_t)alignment,
        (size_t)(size == 0 ? 1 : size));
}

NETWASM_EXPORT("native_aligned_realloc")
netwasm_address_t native_aligned_realloc(
    netwasm_address_t address,
    netwasm_address_t size,
    netwasm_address_t alignment)
{
    netwasm_address_t result = native_aligned_alloc(size, alignment);
    if (result != 0 && address != 0) {
        size_t old_size = netwasm_unmanaged_usable_size((void *)(uintptr_t)address);
        size_t new_size = (size_t)(size == 0 ? 1 : size);
        memcpy((void *)(uintptr_t)result,
               (const void *)(uintptr_t)address,
               old_size < new_size ? old_size : new_size);
        netwasm_unmanaged_free((void *)(uintptr_t)address);
    }
    return result;
}

NETWASM_EXPORT("native_aligned_free")
void native_aligned_free(netwasm_address_t address)
{
    netwasm_unmanaged_free((void *)(uintptr_t)address);
}

#ifndef NETWASM_RUNTIME_PACK
NETWASM_TEST_EXPORT("test_component_active_allocation_count")
u32 test_component_active_allocation_count(void)
{
    return component_active_allocation_count;
}

NETWASM_TEST_EXPORT("test_fail_next_component_allocation")
void test_fail_next_component_allocation(void)
{
    fail_next_component_allocation = 1;
}
#endif

/* The compiler's static Type objects, count of them stride bytes apart from
   first, each a facade header and the semantic type id it names. Each becomes
   its type's object for the instance and is never collected, so GetType returns
   the same object typeof does. */
NETWASM_EXPORT("register_type_objects")
void register_type_objects(netwasm_address_t first, u32 count, u32 stride)
{
    for (u32 index = 0; index < count; index++) {
        netwasm_reference_t object = first + (netwasm_address_t)index * stride;
        u32 facade_type_id = *(const u32 *)(uintptr_t)object;
        u32 semantic_type_id =
            *(const u32 *)(uintptr_t)(object + NETWASM_OBJECT_HEADER_SIZE);
        if (semantic_type_id == 0 || semantic_type_id >= type_capacity ||
            !type_descriptors[semantic_type_id].registered ||
            facade_type_id == 0 || facade_type_id >= type_capacity ||
            !type_descriptors[facade_type_id].registered ||
            type_descriptors[facade_type_id].size != netwasm_align_address(
                NETWASM_OBJECT_HEADER_SIZE + sizeof(u32),
                NETWASM_OBJECT_REFERENCE_SIZE) ||
            stride < type_descriptors[facade_type_id].size ||
            (type_object_cache[semantic_type_id] != 0 &&
             type_object_cache[semantic_type_id] != object)) {
            __builtin_trap();
        }
        type_object_cache[semantic_type_id] = object;
    }
}

/* Compiled GetType reads a type's cached Type object here before it calls
   get_type_object. The cache is allocated once, at initialization. */
NETWASM_EXPORT("type_object_cache_address")
netwasm_address_t type_object_cache_address(void)
{
    return (netwasm_address_t)(uintptr_t)type_object_cache;
}

NETWASM_EXPORT("get_type_object")
netwasm_reference_t get_type_object(u32 semantic_type_id, u32 facade_type_id)
{
    netwasm_reference_t object;
    if (semantic_type_id == 0 || semantic_type_id >= type_capacity ||
        !type_descriptors[semantic_type_id].registered ||
        facade_type_id == 0 || facade_type_id >= type_capacity ||
        !type_descriptors[facade_type_id].registered ||
        type_descriptors[facade_type_id].size != netwasm_align_address(
            NETWASM_OBJECT_HEADER_SIZE + sizeof(u32),
            NETWASM_OBJECT_REFERENCE_SIZE)) {
        __builtin_trap();
    }
    object = type_object_cache[semantic_type_id];
    if (object != 0) {
        return object;
    }
    object = allocate(
        netwasm_align_address(
            NETWASM_OBJECT_HEADER_SIZE + sizeof(u32),
            NETWASM_OBJECT_REFERENCE_SIZE),
        facade_type_id);
    if (object == 0) {
        return 0;
    }
    allocation_root = object;
    *(u32 *)(uintptr_t)(object + NETWASM_OBJECT_HEADER_SIZE) = semantic_type_id;
    type_object_cache[semantic_type_id] = object;
    if (collector_register_short_weak_reference(
            (uintptr_t *)&type_object_cache[semantic_type_id],
            (uintptr_t)object) == 0) {
        type_object_cache[semantic_type_id] = 0;
        allocation_root = 0;
        __builtin_trap();
    }
    allocation_root = 0;
    return object;
}

/* An array is one allocation: its fields, then its elements from
   NETWASM_ARRAY_INLINE_DATA_OFFSET. An empty array keeps one spare word so its
   data pointer stays inside the allocation for any collector. */
static NETWASM_ALLOCATION_SLOW_PATH netwasm_reference_t allocate_inline_array_slow(
    u32 type_id,
    u32 element_type_id,
    u32 length,
    size_t element_size,
    bool contains_references)
{
    size_t bytes;
    netwasm_reference_t array;
    if (length > NETWASM_ARRAY_MAX_LENGTH ||
        (element_size != 0 &&
         (size_t)length > (SIZE_MAX - NETWASM_ARRAY_INLINE_DATA_OFFSET -
             NETWASM_OBJECT_REFERENCE_SIZE) / element_size)) {
        return 0;
    }
    bytes = NETWASM_ARRAY_INLINE_DATA_OFFSET + (size_t)length * element_size;
    if (length == 0) {
        bytes += NETWASM_OBJECT_REFERENCE_SIZE;
    }
    type_data_kinds[type_id] = NETWASM_OBJECT_DATA_ARRAY;
    array = (netwasm_reference_t)(uintptr_t)collector_allocate_object(
        bytes, contains_references && length != 0);
    if (array == 0) {
        return 0;
    }
    *(u32 *)(uintptr_t)array = type_id;
    *(u32 *)(uintptr_t)(array + NETWASM_ARRAY_LENGTH_OFFSET) = length;
    *(netwasm_reference_t *)(uintptr_t)(array + NETWASM_ARRAY_DATA_POINTER_OFFSET) =
        array + NETWASM_ARRAY_INLINE_DATA_OFFSET;
    *(u32 *)(uintptr_t)(array + NETWASM_ARRAY_ELEMENT_TYPE_ID_OFFSET) =
        element_type_id;
#ifndef NETWASM_RUNTIME_PACK
    allocation_count++;
#endif
    allocation_root = array;
    track((void *)(uintptr_t)array);
    allocation_root = 0;
    return array;
}

/* A small array takes its slot from a run. With a constant element size, as
   the compiler passes, the inlined bound and size fold to constants. */
static inline netwasm_reference_t allocate_inline_array(
    u32 type_id,
    u32 element_type_id,
    u32 length,
    size_t element_size,
    bool contains_references)
{
#if NETWASM_ALLOCATION_RUNS
    size_t room = NETWASM_ALLOCATION_RUN_LIMIT - NETWASM_ARRAY_INLINE_DATA_OFFSET -
        NETWASM_OBJECT_REFERENCE_SIZE;
    if ((element_size == 0 || length <= room / element_size) && !allocation_hooks_active()) {
        size_t bytes = NETWASM_ARRAY_INLINE_DATA_OFFSET + (size_t)length * element_size +
            (length == 0 ? NETWASM_OBJECT_REFERENCE_SIZE : 0);
        uintptr_t array;
        if (allocate_from_run(bytes, contains_references && length != 0, &array)) {
            type_data_kinds[type_id] = NETWASM_OBJECT_DATA_ARRAY;
            *(u32 *)array = type_id;
            *(u32 *)(array + NETWASM_ARRAY_LENGTH_OFFSET) = length;
            *(netwasm_reference_t *)(array + NETWASM_ARRAY_DATA_POINTER_OFFSET) =
                (netwasm_reference_t)(array + NETWASM_ARRAY_INLINE_DATA_OFFSET);
            *(u32 *)(array + NETWASM_ARRAY_ELEMENT_TYPE_ID_OFFSET) = element_type_id;
            return (netwasm_reference_t)array;
        }
    }
#endif
    return allocate_inline_array_slow(type_id, element_type_id, length, element_size,
        contains_references);
}

NETWASM_EXPORT("allocate_reference_array")
netwasm_reference_t allocate_reference_array(
    u32 length,
    u32 type_id,
    u32 element_type_id)
{
#ifndef NETWASM_RUNTIME_PACK
    /* The compiler passes registered array and element types. */
    if (type_id >= type_capacity || !type_descriptors[type_id].registered ||
        type_descriptors[type_id].size != NETWASM_ARRAY_OBJECT_SIZE ||
        element_type_id >= type_capacity || !type_descriptors[element_type_id].registered) {
        __builtin_trap();
    }
#endif
    if ((size_t)length > SIZE_MAX / sizeof(netwasm_reference_t)) {
        return 0;
    }
    collect_for_allocation_test();
    return allocate_inline_array(
        type_id, element_type_id, length, sizeof(netwasm_reference_t), true);
}

NETWASM_EXPORT("allocate_value_array")
netwasm_reference_t allocate_value_array(
    u32 length,
    u32 type_id,
    u32 element_type_id,
    u32 element_size)
{
    TypeDescriptor *element;
#ifndef NETWASM_RUNTIME_PACK
    /* The compiler passes registered types and the element's registered size. */
    if (type_id >= type_capacity || !type_descriptors[type_id].registered ||
        type_descriptors[type_id].size != NETWASM_ARRAY_OBJECT_SIZE ||
        element_type_id >= type_capacity) {
        __builtin_trap();
    }
#endif
    element = &type_descriptors[element_type_id];
#ifndef NETWASM_RUNTIME_PACK
    if (!element->registered || !element->value_registered ||
        element->value_size != element_size) {
        __builtin_trap();
    }
#endif
    /* On wasm32 a valid length and element size can exceed the address space:
       report it as a failed allocation, which managed code throws as
       OutOfMemoryException. allocate_inline_array_slow checks again with the
       array's fields included before it sizes the allocation. */
    if (element_size != 0 && (size_t)length > SIZE_MAX / element_size) {
        return 0;
    }
    collect_for_allocation_test();
    return allocate_inline_array(type_id, element_type_id, length,
        element_size, element->value_contains_references != 0);
}

#ifndef NETWASM_NO_UNINITIALIZED_ARRAYS
/* GC.AllocateUninitializedArray for an element type without references: the array's
   fields are written and its elements keep what the collector's memory held, except
   where the collector zeroes in bulk (NetWasmGC's runs). */
NETWASM_EXPORT("allocate_uninitialized_value_array")
netwasm_reference_t allocate_uninitialized_value_array(
    u32 length,
    u32 type_id,
    u32 element_type_id,
    u32 element_size)
{
    size_t bytes;
    netwasm_reference_t array;
#ifndef NETWASM_RUNTIME_PACK
    /* The compiler passes registered types, the element's registered size, and only
       elements without references. */
    if (type_id >= type_capacity || !type_descriptors[type_id].registered ||
        type_descriptors[type_id].size != NETWASM_ARRAY_OBJECT_SIZE ||
        element_type_id >= type_capacity ||
        !type_descriptors[element_type_id].registered ||
        !type_descriptors[element_type_id].value_registered ||
        type_descriptors[element_type_id].value_size != element_size ||
        type_descriptors[element_type_id].value_contains_references) {
        __builtin_trap();
    }
#endif
    if (length > NETWASM_ARRAY_MAX_LENGTH ||
        (element_size != 0 &&
         (size_t)length > (SIZE_MAX - NETWASM_ARRAY_INLINE_DATA_OFFSET -
             NETWASM_OBJECT_REFERENCE_SIZE) / element_size)) {
        return 0;
    }
    collect_for_allocation_test();
    bytes = NETWASM_ARRAY_INLINE_DATA_OFFSET + (size_t)length * element_size;
    if (length == 0) {
        bytes += NETWASM_OBJECT_REFERENCE_SIZE;
    }
    type_data_kinds[type_id] = NETWASM_OBJECT_DATA_ARRAY;
    array = (netwasm_reference_t)(uintptr_t)collector_allocate_uninitialized_object(bytes);
    if (array == 0) {
        return 0;
    }
    *(u32 *)(uintptr_t)array = type_id;
    *(u32 *)(uintptr_t)(array + NETWASM_ARRAY_LENGTH_OFFSET) = length;
    *(netwasm_reference_t *)(uintptr_t)(array + NETWASM_ARRAY_DATA_POINTER_OFFSET) =
        array + NETWASM_ARRAY_INLINE_DATA_OFFSET;
    *(u32 *)(uintptr_t)(array + NETWASM_ARRAY_ELEMENT_TYPE_ID_OFFSET) =
        element_type_id;
#ifndef NETWASM_RUNTIME_PACK
    allocation_count++;
#endif
    allocation_root = array;
    track((void *)(uintptr_t)array);
    allocation_root = 0;
    return array;
}
#endif

/* What the rectangular array allocators write into a shape's first length
   when they return null: the exception the caller throws. */
enum {
    NETWASM_SHAPE_OUT_OF_MEMORY = 0,
    NETWASM_SHAPE_NEGATIVE_LENGTH = 1,
    NETWASM_SHAPE_BOUND_OVERFLOW = 2,
    NETWASM_SHAPE_VALID = 3,
};

/* As CoreCLR's AllocateArrayEx, dimension by dimension, first to last: a
   negative length (OverflowException) and a lower bound whose last index
   passes int.MaxValue (ArgumentOutOfRangeException) fail where they are met,
   as does an element count past 32 bits (out of memory); a length past
   Array.MaxLength is out of memory only once every dimension passed. */
static u32 rectangular_array_shape(
    u32 rank, const u32 *lengths, const u32 *lower_bounds, u32 *total)
{
    bool past_max_length = false;
    u64 count = 1;
    for (u32 dimension = 0; dimension < rank; dimension++) {
        int32_t length = (int32_t)lengths[dimension];
        if (length < 0) {
            return NETWASM_SHAPE_NEGATIVE_LENGTH;
        }
        if ((u32)length > NETWASM_ARRAY_MAX_LENGTH) {
            past_max_length = true;
        }
        if (lower_bounds != NULL && length > 0 &&
            (int64_t)(int32_t)lower_bounds[dimension] + length - 1 > INT32_MAX) {
            return NETWASM_SHAPE_BOUND_OVERFLOW;
        }
        count *= (u32)length;
        if (count > UINT32_MAX) {
            return NETWASM_SHAPE_OUT_OF_MEMORY;
        }
    }
    if (past_max_length) {
        return NETWASM_SHAPE_OUT_OF_MEMORY;
    }
    *total = (u32)count;
    return NETWASM_SHAPE_VALID;
}

static netwasm_reference_t allocate_shaped_rectangular_array(
    u32 rank,
    u32 *dimensions,
    const u32 *lower_bounds,
    u32 type_id,
    u32 element_type_id,
    u32 element_size,
    u32 elements_are_references)
{
    TypeDescriptor *element;
    u32 *shape;
    u32 total = 1;
    u32 stride = 1;
    u32 failure;
    netwasm_reference_t array;
    if (rank == 0 || rank > NETWASM_MAX_ARRAY_RANK || dimensions == NULL ||
        type_id >= type_capacity || !type_descriptors[type_id].registered ||
        type_descriptors[type_id].size != NETWASM_RECTANGULAR_ARRAY_OBJECT_SIZE ||
        element_type_id >= type_capacity) {
        __builtin_trap();
    }
    element = &type_descriptors[element_type_id];
    if (!element->registered ||
        (elements_are_references == 0 &&
         (!element->value_registered || element->value_size != element_size)) ||
        (elements_are_references != 0 && element_size != 0)) {
        __builtin_trap();
    }
    /* The shape first, as CoreCLR checks it, then its byte size against the
       address space. */
    failure = rectangular_array_shape(rank, dimensions, lower_bounds, &total);
    if (failure != NETWASM_SHAPE_VALID) {
        dimensions[0] = failure;
        return 0;
    }
    if ((size_t)rank > SIZE_MAX / NETWASM_RECTANGULAR_ARRAY_DIMENSION_SIZE ||
        (elements_are_references != 0 &&
         (size_t)total > SIZE_MAX / sizeof(netwasm_reference_t)) ||
        (elements_are_references == 0 && element_size != 0 &&
         (size_t)total > SIZE_MAX / element_size)) {
        dimensions[0] = NETWASM_SHAPE_OUT_OF_MEMORY;
        return 0;
    }

    collect_for_allocation_test();
    {
        /* One allocation: the fields, the shape with room for lower bounds,
           then the elements. */
        size_t element_bytes = elements_are_references != 0
            ? sizeof(netwasm_reference_t)
            : element->value_size;
        size_t shape_offset = NETWASM_RECTANGULAR_ARRAY_OBJECT_SIZE;
        size_t data_offset = (shape_offset + (size_t)rank * 3 * sizeof(u32) +
            NETWASM_INLINE_DATA_ALIGNMENT - 1) &
            ~(size_t)(NETWASM_INLINE_DATA_ALIGNMENT - 1);
        size_t bytes;
        if (element_bytes != 0 && (size_t)total >
                (SIZE_MAX - data_offset - NETWASM_OBJECT_REFERENCE_SIZE) / element_bytes) {
            dimensions[0] = NETWASM_SHAPE_OUT_OF_MEMORY;
            return 0;
        }
        bytes = data_offset + (size_t)total * element_bytes;
        if (total == 0) {
            bytes += NETWASM_OBJECT_REFERENCE_SIZE;
        }
        type_data_kinds[type_id] = NETWASM_OBJECT_DATA_ARRAY;
        array = (netwasm_reference_t)(uintptr_t)collector_allocate_object(bytes,
            total != 0 &&
                (elements_are_references != 0 || element->value_contains_references));
        if (array == 0) {
            dimensions[0] = NETWASM_SHAPE_OUT_OF_MEMORY;
            return 0;
        }
        *(u32 *)(uintptr_t)array = type_id;
        shape = (u32 *)(uintptr_t)(array + shape_offset);
        *(netwasm_reference_t *)(uintptr_t)(
            array + NETWASM_RECTANGULAR_ARRAY_SHAPE_POINTER_OFFSET) =
            (netwasm_reference_t)(uintptr_t)shape;
        for (u32 dimension = rank; dimension != 0; dimension--) {
            u32 index = dimension - 1;
            shape[index * 2] = dimensions[index];
            shape[index * 2 + 1] = stride;
            stride *= dimensions[index];
        }
        *(u32 *)(uintptr_t)(array + NETWASM_ARRAY_LENGTH_OFFSET) = total;
        *(netwasm_reference_t *)(uintptr_t)(
            array + NETWASM_ARRAY_DATA_POINTER_OFFSET) = array + data_offset;
        *(u32 *)(uintptr_t)(array + NETWASM_ARRAY_ELEMENT_TYPE_ID_OFFSET) =
            element_type_id;
        *(u32 *)(uintptr_t)(array + NETWASM_RECTANGULAR_ARRAY_RANK_OFFSET) = rank;
#ifndef NETWASM_RUNTIME_PACK
        allocation_count++;
#endif
        allocation_root = array;
        track((void *)(uintptr_t)array);
        allocation_root = 0;
        return array;
    }
}

NETWASM_EXPORT("allocate_rectangular_array")
netwasm_reference_t allocate_rectangular_array(
    u32 rank,
    netwasm_address_t dimensions_address,
    u32 type_id,
    u32 element_type_id,
    u32 element_size,
    u32 elements_are_references)
{
    return allocate_shaped_rectangular_array(
        rank, (u32 *)(uintptr_t)dimensions_address, NULL, type_id,
        element_type_id, element_size, elements_are_references);
}

NETWASM_EXPORT("array_rank")
u32 array_rank(netwasm_reference_t array)
{
    u32 type_id;
    if (array == 0) {
        __builtin_trap();
    }
    type_id = *(u32 *)(uintptr_t)array;
    if (type_id >= type_capacity || !type_descriptors[type_id].registered) {
        __builtin_trap();
    }
    return type_descriptors[type_id].size == NETWASM_RECTANGULAR_ARRAY_OBJECT_SIZE
        ? *(u32 *)(uintptr_t)(array + NETWASM_RECTANGULAR_ARRAY_RANK_OFFSET) & 0x7fffffffu
        : 1;
}

NETWASM_EXPORT("array_get_length")
int32_t array_get_length(netwasm_reference_t array, int32_t dimension)
{
    u32 type_id;
    u32 rank;
    u32 *shape;
    if (array == 0) {
        __builtin_trap();
    }
    type_id = *(u32 *)(uintptr_t)array;
    if (type_id >= type_capacity || !type_descriptors[type_id].registered) {
        __builtin_trap();
    }
    if (type_descriptors[type_id].size != NETWASM_RECTANGULAR_ARRAY_OBJECT_SIZE) {
        return dimension == 0
            ? (int32_t)*(u32 *)(uintptr_t)(array + NETWASM_ARRAY_LENGTH_OFFSET)
            : -1;
    }
    rank = *(u32 *)(uintptr_t)(array + NETWASM_RECTANGULAR_ARRAY_RANK_OFFSET) & 0x7fffffffu;
    if (dimension < 0 || (u32)dimension >= rank) {
        return -1;
    }
    shape = (u32 *)(uintptr_t)*(netwasm_reference_t *)(uintptr_t)(
        array + NETWASM_RECTANGULAR_ARRAY_SHAPE_POINTER_OFFSET);
    return (int32_t)shape[(u32)dimension * 2];
}

/* Bounds extend only the shape owned by an explicitly bounded ARRAY. The
   existing vector/object headers and zero-bound shape records are unchanged. */
NETWASM_EXPORT("allocate_bounded_rectangular_array")
netwasm_reference_t allocate_bounded_rectangular_array(
    u32 rank,
    netwasm_address_t dimensions_address,
    u32 type_id,
    u32 element_type_id,
    u32 element_size,
    u32 elements_are_references)
{
    u32 *dimensions = (u32 *)(uintptr_t)dimensions_address;
    netwasm_reference_t array = allocate_shaped_rectangular_array(
        rank, dimensions, dimensions + rank, type_id, element_type_id,
        element_size, elements_are_references);
    if (array == 0) {
        return 0;
    }
    {
        /* The inline shape already has room for the lower bounds. */
        u32 *shape = (u32 *)(uintptr_t)*(netwasm_reference_t *)(uintptr_t)(
            array + NETWASM_RECTANGULAR_ARRAY_SHAPE_POINTER_OFFSET);
        memcpy(shape + rank * 2, (u32 *)(uintptr_t)dimensions_address + rank,
            (size_t)rank * sizeof(u32));
        *(u32 *)(uintptr_t)(array + NETWASM_RECTANGULAR_ARRAY_RANK_OFFSET) =
            rank | 0x80000000u;
        return array;
    }
}

NETWASM_EXPORT("array_get_lower_bound")
int32_t array_get_lower_bound(netwasm_reference_t array, u32 dimension)
{
    u32 rank = array_rank(array);
    if (dimension >= rank) {
        __builtin_trap();
    }
    u32 type_id = *(u32 *)(uintptr_t)array;
    if (type_descriptors[type_id].size != NETWASM_RECTANGULAR_ARRAY_OBJECT_SIZE ||
        (*(u32 *)(uintptr_t)(array + NETWASM_RECTANGULAR_ARRAY_RANK_OFFSET) &
            0x80000000u) == 0) {
        return 0;
    }
    u32 *shape = (u32 *)(uintptr_t)*(netwasm_reference_t *)(uintptr_t)(
        array + NETWASM_RECTANGULAR_ARRAY_SHAPE_POINTER_OFFSET);
    return (int32_t)shape[rank * 2 + dimension];
}

/* Returns address 1 when boxing cannot allocate. Zero remains a valid null
   reference array element, so the managed emitter translates only the
   reserved sentinel into OutOfMemoryException. */
NETWASM_EXPORT("array_get_value")
netwasm_reference_t array_get_value(netwasm_reference_t array, u32 index,
    u32 nullable_underlying_type_id, netwasm_address_t nullable_value_offset)
{
    u32 array_type_id;
    u32 element_type_id;
    u32 length;
    TypeDescriptor *element;
    netwasm_reference_t data;
    netwasm_reference_t boxed;
    netwasm_address_t slot_offset;

    if (array == 0) {
        __builtin_trap();
    }
    array_type_id = *(u32 *)(uintptr_t)array;
    if (array_type_id >= type_capacity ||
        type_data_kinds[array_type_id] != NETWASM_OBJECT_DATA_ARRAY) {
        __builtin_trap();
    }
    length = *(u32 *)(uintptr_t)(array + NETWASM_ARRAY_LENGTH_OFFSET);
    if (index >= length) {
        __builtin_trap();
    }
    element_type_id = *(u32 *)(uintptr_t)(
        array + NETWASM_ARRAY_ELEMENT_TYPE_ID_OFFSET);
    if (element_type_id >= type_capacity ||
        !type_descriptors[element_type_id].registered) {
        __builtin_trap();
    }
    element = &type_descriptors[element_type_id];
    data = *(netwasm_reference_t *)(uintptr_t)(
        array + NETWASM_ARRAY_DATA_POINTER_OFFSET);
    if (!element->value_registered) {
        return ((netwasm_reference_t *)(uintptr_t)data)[index];
    }

    slot_offset = (netwasm_address_t)index * element->value_size;
    if (nullable_underlying_type_id != 0) {
        if (*(const unsigned char *)(uintptr_t)(data + slot_offset) == 0) {
            return 0;
        }
        if (nullable_underlying_type_id >= type_capacity ||
            !type_descriptors[nullable_underlying_type_id].value_registered) {
            __builtin_trap();
        }
        slot_offset += nullable_value_offset;
        element_type_id = nullable_underlying_type_id;
        element = &type_descriptors[element_type_id];
    }
    allocation_root = array;
    collect_for_allocation_test();
    boxed = (netwasm_reference_t)(uintptr_t)allocate_typed(element->size, element);
    if (boxed == 0) {
        allocation_root = 0;
        return (netwasm_reference_t)1;
    }
    *(u32 *)(uintptr_t)boxed = element_type_id;
    allocation_root = boxed;
    collector_move_value_range(
        boxed,
        (void *)(uintptr_t)(boxed + element->boxed_payload_offset),
        (const void *)(uintptr_t)(data + slot_offset),
        1,
        element->value_size);
#ifndef NETWASM_RUNTIME_PACK
    allocation_count++;
#endif
    track((void *)(uintptr_t)boxed);
    type_data_kinds[element_type_id] = NETWASM_OBJECT_DATA_FIELDS;
    allocation_root = 0;
    return boxed;
}

/* CoreLib validates public indices and performs permitted primitive widening.
   This leaf stores an already-normalized boxed value without allocation. Nullable
   layout arguments are supplied by the compiler, never inferred from slot size.
   Return 0 for success, 1 for an incompatible value. */
#ifndef NETWASM_NO_ARRAY_SET_VALUE
static inline __attribute__((always_inline)) u32 set_array_value(
    netwasm_reference_t array,
    u32 index,
    netwasm_reference_t value,
    u32 nullable_underlying_type_id,
    netwasm_address_t nullable_value_offset,
    bool shared)
{
    if (array == 0) {
        __builtin_trap();
    }
    u32 array_type_id = *(const u32 *)(uintptr_t)array;
    if (array_type_id >= type_capacity ||
        type_data_kinds[array_type_id] != NETWASM_OBJECT_DATA_ARRAY ||
        index >= *(const u32 *)(uintptr_t)(array + NETWASM_ARRAY_LENGTH_OFFSET)) {
        __builtin_trap();
    }
    u32 element_id = *(const u32 *)(uintptr_t)(array + NETWASM_ARRAY_ELEMENT_TYPE_ID_OFFSET);
    if (element_id >= type_capacity || !type_descriptors[element_id].registered) {
        __builtin_trap();
    }
    TypeDescriptor *element = &type_descriptors[element_id];
    netwasm_reference_t data = *(const netwasm_reference_t *)(uintptr_t)(
        array + NETWASM_ARRAY_DATA_POINTER_OFFSET);
    if (!element->value_registered) {
        if (value != 0 && !(shared ? is_assignable_shared(value, element_id) : is_assignable(value, element_id))) {
            return 1;
        }
        collector_store_reference(array, (netwasm_reference_t *)(uintptr_t)data + index, value);
        return 0;
    }
    void *slot = (void *)(uintptr_t)(data + (netwasm_address_t)index * element->value_size);
    if (value == 0) {
        collector_clear_value_range(array, slot, 1, element->value_size);
        return 0;
    }
    u32 value_type_id = *(const u32 *)(uintptr_t)value;
    u32 required_type_id = nullable_underlying_type_id != 0 ? nullable_underlying_type_id : element_id;
    if (value_type_id != required_type_id) {
        return 1;
    }
    if (required_type_id >= type_capacity ||
        !type_descriptors[required_type_id].registered ||
        !type_descriptors[required_type_id].value_registered) {
        __builtin_trap();
    }
    TypeDescriptor *underlying = &type_descriptors[required_type_id];
    if (nullable_underlying_type_id != 0) {
        if (nullable_value_offset == 0 || nullable_value_offset > element->value_size ||
            underlying->value_size > element->value_size - nullable_value_offset) {
            __builtin_trap();
        }
        collector_clear_value_range(array, slot, 1, element->value_size);
        *(unsigned char *)slot = 1;
        slot = (unsigned char *)slot + nullable_value_offset;
    }
    collector_move_value_range(array, slot,
        (const void *)(uintptr_t)(value + underlying->boxed_payload_offset),
        1, underlying->value_size);
    return 0;
}

NETWASM_EXPORT("array_set_value")
u32 array_set_value(
    netwasm_reference_t array,
    u32 index,
    netwasm_reference_t value,
    u32 nullable_underlying_type_id,
    netwasm_address_t nullable_value_offset)
{
    return set_array_value(array, index, value, nullable_underlying_type_id, nullable_value_offset, false);
}

#ifndef NETWASM_NO_SHARED_ARRAYS
NETWASM_EXPORT("array_set_value_shared")
u32 array_set_value_shared(
    netwasm_reference_t array,
    u32 index,
    netwasm_reference_t value,
    u32 nullable_underlying_type_id,
    netwasm_address_t nullable_value_offset)
{
    return set_array_value(array, index, value, nullable_underlying_type_id, nullable_value_offset, true);
}
#endif
#endif

static inline __attribute__((always_inline)) u32 copy_array(
    netwasm_reference_t source,
    u32 source_index,
    netwasm_reference_t destination,
    u32 destination_index,
    u32 length,
    bool shared)
{
    u32 source_type_id;
    u32 destination_type_id;
    u32 source_element_type_id;
    u32 destination_element_type_id;
    TypeDescriptor *source_element;
    TypeDescriptor *destination_element;
    netwasm_reference_t source_data;
    netwasm_reference_t destination_data;

    enum {
        ARRAY_COPY_SUCCESS = 0,
        ARRAY_COPY_TYPE_MISMATCH = 1,
        ARRAY_COPY_ELEMENT_CAST_FAILURE = 2,
        ARRAY_COPY_OUT_OF_MEMORY = 3
    };

    if (source == 0 || destination == 0) {
        return ARRAY_COPY_TYPE_MISMATCH;
    }
    source_type_id = *(u32 *)(uintptr_t)source;
    destination_type_id = *(u32 *)(uintptr_t)destination;
    if (source_type_id >= type_capacity || destination_type_id >= type_capacity ||
        type_data_kinds[source_type_id] != NETWASM_OBJECT_DATA_ARRAY ||
        type_data_kinds[destination_type_id] != NETWASM_OBJECT_DATA_ARRAY) {
        return ARRAY_COPY_TYPE_MISMATCH;
    }
    source_element_type_id = *(u32 *)(uintptr_t)(
        source + NETWASM_ARRAY_ELEMENT_TYPE_ID_OFFSET);
    destination_element_type_id = *(u32 *)(uintptr_t)(
        destination + NETWASM_ARRAY_ELEMENT_TYPE_ID_OFFSET);
    if (source_element_type_id >= type_capacity ||
        destination_element_type_id >= type_capacity) {
        return ARRAY_COPY_TYPE_MISMATCH;
    }
    source_element = &type_descriptors[source_element_type_id];
    destination_element = &type_descriptors[destination_element_type_id];
    if (!source_element->registered || !destination_element->registered) {
        return ARRAY_COPY_TYPE_MISMATCH;
    }
    if (source_element->value_registered == destination_element->value_registered) {
        /* A shared array's type says nothing of its element, so arrays of references compare by element when one
           is shared, as their array types would. */
        if (shared && (is_shared_array_type(source_type_id) || is_shared_array_type(destination_type_id))
                ? !is_type_assignable(source_element_type_id, destination_element_type_id) &&
                    !is_type_assignable(destination_element_type_id, source_element_type_id) &&
                    !source_element->is_interface && !destination_element->is_interface
                : !is_type_assignable(source_type_id, destination_type_id) &&
                    !is_type_assignable(destination_type_id, source_type_id) &&
                    !source_element->is_interface && !destination_element->is_interface) {
            return ARRAY_COPY_TYPE_MISMATCH;
        }
    } else if (source_element->value_registered) {
        if (!is_type_assignable(source_element_type_id, destination_element_type_id)) {
            return ARRAY_COPY_TYPE_MISMATCH;
        }
    } else if (!is_type_assignable(
            destination_element_type_id,
            source_element_type_id)) {
        return ARRAY_COPY_TYPE_MISMATCH;
    }
    if (source_element->value_registered &&
        destination_element->value_registered &&
        source_element->value_size != destination_element->value_size) {
        return ARRAY_COPY_TYPE_MISMATCH;
    }
    if (length == 0) {
        return ARRAY_COPY_SUCCESS;
    }
    source_data = *(netwasm_reference_t *)(uintptr_t)(
        source + NETWASM_ARRAY_DATA_POINTER_OFFSET);
    destination_data = *(netwasm_reference_t *)(uintptr_t)(
        destination + NETWASM_ARRAY_DATA_POINTER_OFFSET);

    if (source_element->value_registered &&
        !destination_element->value_registered) {
        netwasm_reference_t *destination_values =
            (netwasm_reference_t *)(uintptr_t)destination_data + destination_index;
        for (u32 offset = 0; offset < length; offset++) {
            netwasm_reference_t boxed;
            collect_for_allocation_test();
            boxed = (netwasm_reference_t)(uintptr_t)allocate_typed(
                source_element->size, source_element);
            if (boxed == 0) {
                return ARRAY_COPY_OUT_OF_MEMORY;
            }
            *(u32 *)(uintptr_t)boxed = source_element_type_id;
            allocation_root = boxed;
            collector_move_value_range(
                boxed,
                (void *)(uintptr_t)(boxed + source_element->boxed_payload_offset),
                (const void *)(uintptr_t)(source_data +
                    (netwasm_address_t)(source_index + offset) *
                        source_element->value_size),
                1,
                source_element->value_size);
#ifndef NETWASM_RUNTIME_PACK
            allocation_count++;
#endif
            track((void *)(uintptr_t)boxed);
            type_data_kinds[source_element_type_id] = NETWASM_OBJECT_DATA_FIELDS;
            collector_store_reference(
                destination,
                &destination_values[offset],
                boxed);
            allocation_root = 0;
        }
        return ARRAY_COPY_SUCCESS;
    }

    if (!source_element->value_registered &&
        destination_element->value_registered) {
        netwasm_reference_t *source_values =
            (netwasm_reference_t *)(uintptr_t)source_data + source_index;
        for (u32 offset = 0; offset < length; offset++) {
            netwasm_reference_t boxed = source_values[offset];
            u32 boxed_type_id;
            if (boxed == 0) {
                return ARRAY_COPY_ELEMENT_CAST_FAILURE;
            }
            boxed_type_id = *(u32 *)(uintptr_t)boxed;
            if (boxed_type_id != destination_element_type_id) {
                return ARRAY_COPY_ELEMENT_CAST_FAILURE;
            }
            collector_move_value_range(
                destination,
                (void *)(uintptr_t)(destination_data +
                    (netwasm_address_t)(destination_index + offset) *
                        destination_element->value_size),
                (const void *)(uintptr_t)(boxed +
                    destination_element->boxed_payload_offset),
                1,
                destination_element->value_size);
        }
        return ARRAY_COPY_SUCCESS;
    }

    if (!source_element->value_registered && !destination_element->value_registered) {
        netwasm_reference_t *source_values =
            (netwasm_reference_t *)(uintptr_t)source_data + source_index;
        netwasm_reference_t *destination_values =
            (netwasm_reference_t *)(uintptr_t)destination_data + destination_index;
        /* Elements of a type the destination's element type accepts need no
           check each: only a narrowing copy, such as object[] to string[],
           tests every element. */
        bool check_elements =
            !is_type_assignable(source_element_type_id, destination_element_type_id);
        if (source == destination && destination_index > source_index &&
            destination_index < source_index + length) {
            for (u32 offset = length; offset != 0; offset--) {
                netwasm_reference_t value = source_values[offset - 1];
                if (check_elements && value != 0 &&
                    !(shared ? is_assignable_shared(value, destination_element_type_id) : is_assignable(value, destination_element_type_id))) {
                    return ARRAY_COPY_ELEMENT_CAST_FAILURE;
                }
                collector_store_reference(
                    destination,
                    &destination_values[offset - 1],
                    value);
            }
        } else {
            for (u32 offset = 0; offset < length; offset++) {
                netwasm_reference_t value = source_values[offset];
                if (check_elements && value != 0 &&
                    !(shared ? is_assignable_shared(value, destination_element_type_id) : is_assignable(value, destination_element_type_id))) {
                    return ARRAY_COPY_ELEMENT_CAST_FAILURE;
                }
                collector_store_reference(
                    destination,
                    &destination_values[offset],
                    value);
            }
        }
        return ARRAY_COPY_SUCCESS;
    }

    collector_move_value_range(
        destination,
        (void *)(uintptr_t)(destination_data +
            (netwasm_address_t)destination_index * destination_element->value_size),
        (const void *)(uintptr_t)(source_data +
            (netwasm_address_t)source_index * source_element->value_size),
        length,
        source_element->value_size);
    return ARRAY_COPY_SUCCESS;
}

NETWASM_EXPORT("array_copy")
u32 array_copy(
    netwasm_reference_t source,
    u32 source_index,
    netwasm_reference_t destination,
    u32 destination_index,
    u32 length)
{
    return copy_array(source, source_index, destination, destination_index, length, false);
}

#ifndef NETWASM_NO_SHARED_ARRAYS
NETWASM_EXPORT("array_copy_shared")
u32 array_copy_shared(
    netwasm_reference_t source,
    u32 source_index,
    netwasm_reference_t destination,
    u32 destination_index,
    u32 length)
{
    return copy_array(source, source_index, destination, destination_index, length, true);
}
#endif

NETWASM_EXPORT("array_clone")
netwasm_reference_t array_clone(
    netwasm_reference_t source,
    u32 source_index,
    u32 requested_length)
{
    u32 type_id;
    u32 element_type_id;
    u32 source_length;
    u32 length;
    TypeDescriptor *element;
    netwasm_reference_t clone;
    netwasm_reference_t source_data;
    netwasm_reference_t clone_data;

    if (source == 0) {
        __builtin_trap();
    }
    type_id = *(u32 *)(uintptr_t)source;
    if (type_id >= type_capacity ||
        type_data_kinds[type_id] != NETWASM_OBJECT_DATA_ARRAY) {
        __builtin_trap();
    }
    element_type_id = *(u32 *)(uintptr_t)(
        source + NETWASM_ARRAY_ELEMENT_TYPE_ID_OFFSET);
    if (element_type_id >= type_capacity ||
        !type_descriptors[element_type_id].registered) {
        __builtin_trap();
    }
    element = &type_descriptors[element_type_id];
    source_length = *(u32 *)(uintptr_t)(source + NETWASM_ARRAY_LENGTH_OFFSET);
    if (requested_length == UINT32_MAX) {
        source_index = 0;
        length = source_length;
    } else {
        length = requested_length;
        if (source_index > source_length || length > source_length - source_index) {
            __builtin_trap();
        }
    }

    if (type_descriptors[type_id].size == NETWASM_RECTANGULAR_ARRAY_OBJECT_SIZE) {
        if (requested_length != UINT32_MAX) {
            __builtin_trap();
        }
        u32 rank_flags = *(u32 *)(uintptr_t)(
            source + NETWASM_RECTANGULAR_ARRAY_RANK_OFFSET);
        u32 rank = rank_flags & 0x7fffffffu;
        u32 *shape = (u32 *)(uintptr_t)*(netwasm_reference_t *)(uintptr_t)(
            source + NETWASM_RECTANGULAR_ARRAY_SHAPE_POINTER_OFFSET);
        u32 dimensions[NETWASM_MAX_ARRAY_RANK];
        for (u32 dimension = 0; dimension < rank; dimension++) {
            dimensions[dimension] = shape[dimension * 2];
        }
        clone = allocate_rectangular_array(
            rank,
            (netwasm_address_t)(uintptr_t)dimensions,
            type_id,
            element_type_id,
            element->value_registered ? element->value_size : 0,
            element->value_registered ? 0 : 1);
        if (clone != 0 && (rank_flags & 0x80000000u) != 0) {
            /* Each array carries its shape inline, room for lower bounds included. */
            memcpy((u32 *)(uintptr_t)*(netwasm_reference_t *)(uintptr_t)(
                    clone + NETWASM_RECTANGULAR_ARRAY_SHAPE_POINTER_OFFSET) + rank * 2,
                shape + rank * 2, (size_t)rank * sizeof(u32));
            *(u32 *)(uintptr_t)(clone + NETWASM_RECTANGULAR_ARRAY_RANK_OFFSET) = rank_flags;
        }
    } else if (type_descriptors[type_id].size == NETWASM_ARRAY_OBJECT_SIZE) {
        clone = element->value_registered
            ? allocate_value_array(
                length,
                type_id,
                element_type_id,
                element->value_size)
            : allocate_reference_array(length, type_id, element_type_id);
    } else {
        __builtin_trap();
    }

    if (clone == 0) {
        return 0;
    }
    if (length == 0) {
        return clone;
    }
    source_data = *(netwasm_reference_t *)(uintptr_t)(
        source + NETWASM_ARRAY_DATA_POINTER_OFFSET);
    clone_data = *(netwasm_reference_t *)(uintptr_t)(
        clone + NETWASM_ARRAY_DATA_POINTER_OFFSET);
    if (!element->value_registered) {
        netwasm_reference_t *source_values =
            (netwasm_reference_t *)(uintptr_t)source_data;
        netwasm_reference_t *clone_values =
            (netwasm_reference_t *)(uintptr_t)clone_data;
        for (u32 index = 0; index < length; index++) {
            collector_store_reference(
                clone,
                &clone_values[index],
                source_values[source_index + index]);
        }
    } else {
        collector_move_value_range(
            clone,
            (void *)(uintptr_t)clone_data,
            (const void *)(uintptr_t)(source_data +
                (netwasm_address_t)source_index * element->value_size),
            length,
            element->value_size);
    }
    return clone;
}

NETWASM_EXPORT("array_clear")
void array_clear(netwasm_reference_t array, u32 index, u32 length)
{
    u32 type_id;
    u32 element_type_id;
    TypeDescriptor *element;
    netwasm_reference_t data;

    if (array == 0) {
        __builtin_trap();
    }
    type_id = *(u32 *)(uintptr_t)array;
    if (type_id >= type_capacity ||
        type_data_kinds[type_id] != NETWASM_OBJECT_DATA_ARRAY) {
        __builtin_trap();
    }
    element_type_id = *(u32 *)(uintptr_t)(
        array + NETWASM_ARRAY_ELEMENT_TYPE_ID_OFFSET);
    if (element_type_id >= type_capacity ||
        !type_descriptors[element_type_id].registered) {
        __builtin_trap();
    }
    if (length == 0) {
        return;
    }
    element = &type_descriptors[element_type_id];
    data = *(netwasm_reference_t *)(uintptr_t)(
        array + NETWASM_ARRAY_DATA_POINTER_OFFSET);
    if (!element->value_registered) {
        netwasm_reference_t *values =
            (netwasm_reference_t *)(uintptr_t)data + index;
        for (u32 offset = 0; offset < length; offset++) {
            collector_store_reference(array, &values[offset], 0);
        }
        return;
    }
    collector_clear_value_range(
        array,
        (void *)(uintptr_t)(data +
            (netwasm_address_t)index * element->value_size),
        length,
        element->value_size);
}

static NETWASM_ALLOCATION_SLOW_PATH netwasm_reference_t allocate_string_slow(
    u32 value, u32 length, u32 type_id)
{
    netwasm_address_t byte_count;
    netwasm_reference_t string;
    uint16_t *characters;
    if (type_id >= type_capacity || !type_descriptors[type_id].registered ||
        type_descriptors[type_id].size != netwasm_align_address(
            NETWASM_STRING_MIN_OBJECT_SIZE,
            NETWASM_OBJECT_REFERENCE_SIZE)) {
        __builtin_trap();
    }
    if (length > NETWASM_STRING_MAX_LENGTH) {
        return 0;
    }
    collect_for_allocation_test();
#ifndef NETWASM_RUNTIME_PACK
    if (fail_next_allocation) {
        fail_next_allocation = 0;
        return 0;
    }
#endif
    byte_count = NETWASM_STRING_DATA_OFFSET + ((netwasm_address_t)length + 1) * sizeof(uint16_t);
    type_data_kinds[type_id] = NETWASM_OBJECT_DATA_STRING;
    string = (netwasm_reference_t)(uintptr_t)allocate_untraced(byte_count);
    if (string == 0) {
        return 0;
    }
    *(u32 *)(uintptr_t)string = type_id;
    *(u32 *)(uintptr_t)(string + NETWASM_STRING_LENGTH_OFFSET) = length;
    characters = (uint16_t *)(uintptr_t)(string + NETWASM_STRING_DATA_OFFSET);
    if (value != 0) {
        for (u32 index = 0; index < length; index++) {
            characters[index] = (uint16_t)value;
        }
    }
    characters[length] = 0;
    allocation_root = string;
#ifndef NETWASM_RUNTIME_PACK
    allocation_count++;
#endif
    track((void *)(uintptr_t)string);
    allocation_root = 0;
    return string;
}

/* A short string's slot from a run, or 0 where the string needs the collector: it
   never collects, so compiled code that calls this inline publishes its roots only
   before the fallback. A string's characters are followed by a NUL, as CoreCLR
   guarantees: native code given a pinned string reads up to it. */
NETWASM_EXPORT("allocate_string_from_run")
netwasm_reference_t allocate_string_from_run(u32 length, u32 type_id)
{
#if NETWASM_ALLOCATION_RUNS
    if (length < (NETWASM_ALLOCATION_RUN_LIMIT - NETWASM_STRING_DATA_OFFSET) / sizeof(uint16_t) - 1) {
#ifndef NETWASM_RUNTIME_PACK
        if (type_id >= type_capacity || !type_descriptors[type_id].registered ||
            type_descriptors[type_id].size != netwasm_align_address(
                NETWASM_STRING_MIN_OBJECT_SIZE,
                NETWASM_OBJECT_REFERENCE_SIZE)) {
            __builtin_trap();
        }
        if (allocation_hooks_active()) {
            return 0;
        }
#endif
        uintptr_t string;
        if (allocate_from_run(
                NETWASM_STRING_DATA_OFFSET + ((size_t)length + 1) * sizeof(uint16_t), false, &string)) {
            type_data_kinds[type_id] = NETWASM_OBJECT_DATA_STRING;
            *(u32 *)string = type_id;
            *(u32 *)(string + NETWASM_STRING_LENGTH_OFFSET) = length;
            *(uint16_t *)(string + NETWASM_STRING_DATA_OFFSET + (size_t)length * sizeof(uint16_t)) = 0;
            return (netwasm_reference_t)string;
        }
    }
#else
    (void)length;
    (void)type_id;
#endif
    return 0;
}

/* What an inline string allocation falls back to: refills the run and can collect. */
NETWASM_EXPORT("allocate_string_fallback")
netwasm_reference_t allocate_string_fallback(u32 length, u32 type_id)
{
    return allocate_string_slow(0, length, type_id);
}

/* The two together. The runtime inlines this at O1 to O3, so a short string takes
   its slot without a call. */
NETWASM_EXPORT("allocate_string")
netwasm_reference_t allocate_string(u32 value, u32 length, u32 type_id)
{
    netwasm_reference_t string = allocate_string_from_run(length, type_id);
    if (string == 0) {
        return allocate_string_slow(value, length, type_id);
    }
    if (value != 0) {
        uint16_t *characters = (uint16_t *)(uintptr_t)(string + NETWASM_STRING_DATA_OFFSET);
        for (u32 index = 0; index < length; index++) {
            characters[index] = (uint16_t)value;
        }
    }
    return string;
}

/* Shallow cloning preserves managed fields but allocates independent collector,
   identity and finalization state. The caller publishes the source as a GC root. */
#if !defined(NETWASM_NO_OBJECT_CLONE)
NETWASM_EXPORT("object_clone")
netwasm_reference_t object_clone(netwasm_reference_t source)
{
    if (source == 0) {
        __builtin_trap();
    }
    u32 type_id = *(const u32 *)(uintptr_t)source;
    if (type_id >= type_capacity || !type_descriptors[type_id].registered) {
        __builtin_trap();
    }
    if (type_data_kinds[type_id] == NETWASM_OBJECT_DATA_ARRAY) {
        return array_clone(source, 0, UINT32_MAX);
    }
    if (type_data_kinds[type_id] == NETWASM_OBJECT_DATA_STRING) {
        u32 length = *(const u32 *)(uintptr_t)(source + NETWASM_STRING_LENGTH_OFFSET);
        netwasm_reference_t clone = allocate_string(0, length, type_id);
        if (clone != 0) {
            memcpy((void *)(uintptr_t)(clone + NETWASM_STRING_DATA_OFFSET),
                (const void *)(uintptr_t)(source + NETWASM_STRING_DATA_OFFSET),
                (size_t)length * sizeof(uint16_t));
        }
        return clone;
    }
    TypeDescriptor *entry = &type_descriptors[type_id];
    netwasm_reference_t clone = entry->has_finalizer
        ? allocate_finalizable(entry->size, type_id)
        : allocate_registered(entry->size, type_id);
    if (clone != 0) {
        collector_move_value_range(clone,
            (void *)(uintptr_t)clone,
            (const void *)(uintptr_t)source,
            1, entry->size);
    }
    return clone;
}
#endif

NETWASM_FINALIZATION_EXPORT("suppress_finalize")
void suppress_finalize(netwasm_reference_t object)
{
    if (object == 0) {
        __builtin_trap();
    }
#ifndef NETWASM_NO_FINALIZATION
    /* Only an object of a type with a finalizer is ever registered (allocate_finalizable, reregister_for_finalize), so
       one of a registered type without a finalizer has nothing to unregister and skips the collector's lookup of it,
       which Dispose's SuppressFinalize otherwise paid on every disposable object. */
    u32 type_id = *(u32 *)(uintptr_t)object;
    if (type_id < type_capacity && type_descriptors[type_id].registered && !type_descriptors[type_id].has_finalizer) {
        return;
    }
    allocation_root = object;
    collector_register_finalizer(
        (void *)(uintptr_t)object,
        NULL,
        NULL,
        NULL,
        NULL);
    allocation_root = 0;
#endif
}

NETWASM_FINALIZATION_EXPORT("reregister_for_finalize")
void reregister_for_finalize(netwasm_reference_t object)
{
    u32 type_id;
    if (object == 0) {
        __builtin_trap();
    }
    type_id = *(u32 *)(uintptr_t)object;
#ifndef NETWASM_NO_FINALIZATION
    if (type_id >= type_capacity || !type_descriptors[type_id].registered) {
        __builtin_trap();
    }
    if (!type_descriptors[type_id].has_finalizer) {
        return;
    }
    allocation_root = object;
    collector_register_finalizer(
        (void *)(uintptr_t)object,
        managed_finalizer,
        (void *)(uintptr_t)type_id,
        NULL,
        NULL);
    allocation_root = 0;
#else
    (void)type_id;
#endif
}

#ifndef NETWASM_RUNTIME_PACK
NETWASM_TEST_EXPORT("test_collect")
u32 test_collect(void)
{
    collect_internal();
    return collection_count;
}

NETWASM_TEST_EXPORT("test_collect_before_allocation")
void test_collect_before_allocation(u32 enabled)
{
    collect_before_allocation = enabled != 0;
}

NETWASM_TEST_EXPORT("test_track_allocations")
void test_track_allocations(u32 enabled)
{
    track_allocations = enabled != 0;
}

NETWASM_TEST_EXPORT("test_marked_count")
u32 test_marked_count(void)
{
    u32 result = 0;
    for (u32 index = 0; index < tracked_count; index++) {
        result += tracked_allocations[index] != 0;
    }
    return result;
}

NETWASM_TEST_EXPORT("test_clear_static_roots")
void test_clear_static_roots(void)
{
    for (u32 index = 0; index < static_root_count; index++) {
        netwasm_address_t address = static_roots[index];
        *(netwasm_reference_t *)(uintptr_t)address = 0;
        collector_unregister_root_range(
            (void *)(uintptr_t)address,
            (void *)(uintptr_t)(address + sizeof(netwasm_reference_t)));
    }
    static_root_count = 0;
}

NETWASM_TEST_EXPORT("test_allocation_count")
u32 test_allocation_count(void)
{
    return allocation_count;
}

NETWASM_TEST_EXPORT("test_tracked_allocation_count")
u32 test_tracked_allocation_count(void)
{
    return tracked_count;
}

NETWASM_TEST_EXPORT("test_collection_count")
u32 test_collection_count(void)
{
    return collection_count;
}

NETWASM_TEST_EXPORT("test_handle_count")
u32 test_handle_count(void)
{
    return strong_handle_table_count(&strong_handle_table);
}

NETWASM_TEST_EXPORT("test_fail_next_allocation")
void test_fail_next_allocation(void)
{
    fail_next_allocation = 1;
}

NETWASM_TEST_EXPORT("test_registered_type_count")
u32 test_registered_type_count(void)
{
    u32 result = 0;
    for (u32 index = 0; index < type_capacity; index++) {
        result += type_descriptors[index].registered != 0;
    }
    return result;
}

NETWASM_TEST_EXPORT("test_type_capacity")
u32 test_type_capacity(void)
{
    return type_capacity;
}

NETWASM_TEST_EXPORT("test_static_root_count")
u32 test_static_root_count(void)
{
    return static_root_count;
}

NETWASM_TEST_EXPORT("test_shadow_depth")
u32 test_shadow_depth(void)
{
    u32 depth = 0;
    uintptr_t end = root_frame_arena.cursor;
    for (FrameArenaChunk *chunk = root_frame_arena.current; chunk != NULL; chunk = chunk->previous) {
        depth += (end - (uintptr_t)frame_arena_bytes(chunk)) / sizeof(netwasm_reference_t);
        if (chunk->previous != NULL) end = chunk->previous->saved_cursor;
    }
    return depth;
}

NETWASM_TEST_EXPORT("test_exception_frame_depth")
u32 test_exception_frame_depth(void)
{
    return exception_frame_top;
}

#ifndef NETWASM_NO_FINALIZATION
NETWASM_TEST_EXPORT("test_make_finalizers_pending")
u32 test_make_finalizers_pending(void)
{
    for (u32 attempt = 0; attempt < 8; attempt++) {
        collect_internal();
        if (collector_has_pending_finalizers()) {
            return 1;
        }
    }
    return 0;
}

NETWASM_TEST_EXPORT("test_drain_finalizers")
void test_drain_finalizers(void)
{
    (void)collector_invoke_finalizers();
}

NETWASM_TEST_EXPORT("test_finalizer_count")
u32 test_finalizer_count(void)
{
    return finalizer_count;
}
#endif
#endif
static NetWasmWeakHandleTable weak_handle_table;

NETWASM_EXPORT("weak_handle_new") u32 weak_handle_new(
    netwasm_reference_t target,
    u32 track_resurrection)
{
    return weak_handle_table_create(&weak_handle_table, target, track_resurrection != 0);
}

NETWASM_EXPORT("weak_handle_get") netwasm_reference_t weak_handle_get(u32 handle)
{
    return weak_handle_table_get(&weak_handle_table, handle);
}

NETWASM_EXPORT("weak_handle_set") void weak_handle_set(
    u32 handle,
    netwasm_reference_t target)
{
    weak_handle_table_set(&weak_handle_table, handle, target);
}

NETWASM_EXPORT("weak_handle_release") void weak_handle_release(u32 handle)
{
    weak_handle_table_release(&weak_handle_table, handle);
}

static NetWasmGcHandleTable gc_handle_table;

NETWASM_EXPORT("gc_handle_new") u32 gc_handle_new(
    netwasm_reference_t target,
    u32 kind)
{
    return gc_handle_table_create(&gc_handle_table, target, kind);
}

NETWASM_EXPORT("gc_handle_get") netwasm_reference_t gc_handle_get(u32 handle)
{
    return gc_handle_table_get(&gc_handle_table, handle);
}

NETWASM_EXPORT("gc_handle_set") void gc_handle_set(
    u32 handle,
    netwasm_reference_t target)
{
    gc_handle_table_set(&gc_handle_table, handle, target);
}

NETWASM_EXPORT("gc_handle_release") void gc_handle_release(u32 handle)
{
    gc_handle_table_release(&gc_handle_table, handle);
}
NETWASM_EXPORT("gc_handle_address") netwasm_address_t gc_handle_address(u32 handle)
{
    netwasm_reference_t target = gc_handle_table_get(&gc_handle_table, handle);
    return object_data_address_resolve(
        target,
        type_capacity,
        type_data_kinds,
        NETWASM_OBJECT_HEADER_SIZE,
        NETWASM_STRING_DATA_OFFSET,
        NETWASM_ARRAY_DATA_POINTER_OFFSET);
}

/* Marshal.IsPinnable: whether the object's fields or elements hold references,
   from the layout the collector reads. An array's element type decides even
   when it has no elements, as CoreCLR's type flag does. */
NETWASM_EXPORT("object_contains_references")
u32 object_contains_references(netwasm_reference_t object)
{
    NetWasmCollectorLayout layout;
    collector_object_layout((const void *)(uintptr_t)object, &layout);
    return layout.fixed_reference_count != 0 || layout.element_reference_count != 0;
}

NETWASM_EXPORT("gc_get_metric") uint64_t gc_get_metric(u32 metric)
{
    return gc_metric_read(metric);
}

NETWASM_EXPORT("gc_metric_is_supported") u32 gc_metric_is_supported(u32 metric)
{
    return gc_metric_supports(metric) ? 1 : 0;
}

NETWASM_EXPORT("object_identity_hash") u32 object_identity_hash(netwasm_reference_t object)
{
    return collector_identity_hash(object);
}

NETWASM_FINALIZATION_EXPORT("gc_wait_for_pending_finalizers")
void gc_wait_for_pending_finalizers(void)
{
    runtime_wait_for_finalizers();
}
