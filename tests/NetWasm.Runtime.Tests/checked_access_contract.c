/* SPDX-License-Identifier: MIT */
#define _POSIX_C_SOURCE 200809L
#include "../../src/NetWasm.Runtime/collector/collector_checked_access.h"
#include "../../src/NetWasm.Runtime/collector/netwasm/netwasm_gc.h"
#include "../../src/NetWasm.Runtime/runtime_standard_output.h"
#include "netwasm_gc_test_layouts.h"

#include <assert.h>
#include <setjmp.h>
#include <signal.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

/* Before an access, the collector says whether all of it is inside one live object. It stops the program for a freed
 * object, for a slot nothing took and past an object's end, and lets through memory it does not own. */

NetWasmGc *netwasm_gc_runtime;

static sigjmp_buf stopped;
static char report[256];

ssize_t runtime_write_standard_output(int descriptor, const void *contents, size_t length)
{
    assert(descriptor == 2 && length < sizeof(report));
    memcpy(report, contents, length);
    report[length] = 0;
    return (ssize_t)length;
}

static void on_abort(int signal_number)
{
    (void)signal_number;
    siglongjmp(stopped, 1);
}

/* What the check said of the access, or NULL when it let the access through. */
static const char *check(const void *address, size_t bytes)
{
    report[0] = 0;
    signal(SIGABRT, on_abort);
    bool passed = sigsetjmp(stopped, 1) == 0;
    if (passed) collector_check_access((uintptr_t)address, bytes);
    /* A failed assertion of this contract still aborts it. */
    signal(SIGABRT, SIG_DFL);
    return report[0] == 0 ? NULL : report;
}

static bool names(const char *line, const char *what, size_t bytes, const void *address)
{
    char expected[256];
    snprintf(expected, sizeof(expected), "NetWasm: managed code accessed %s: %zu bytes at %zu\n", what, bytes, (size_t)address);
    return line != NULL && strcmp(line, expected) == 0;
}

static const char *const past = "memory past an object's end";
static const char *const none = "collected memory that is no object";

static void *allocate_memory(size_t bytes, size_t alignment)
{
    assert(alignment <= _Alignof(max_align_t));
    return malloc(bytes);
}

static void release_memory(void *address, size_t bytes, size_t alignment)
{
    (void)bytes;
    (void)alignment;
    free(address);
}

static uintptr_t root;
static uintptr_t second_root;

static void trace_root(NetWasmGc *gc, void *state)
{
    (void)state;
    if (root != 0) netwasm_gc_mark(gc, root);
    if (second_root != 0) netwasm_gc_mark(gc, second_root);
}

int main(void)
{
    static const char outside[16];
    assert(check(outside, sizeof(outside)) == NULL);
    assert(netwasm_gc_create(allocate_memory, release_memory, SIZE_MAX, &netwasm_gc_runtime) == NETWASM_GC_OK);
    netwasm_gc_set_root_tracer(netwasm_gc_runtime, trace_root, NULL);
    assert(check(outside, sizeof(outside)) == NULL);
    assert(!netwasm_gc_holds(netwasm_gc_runtime, 0) && !netwasm_gc_holds(NULL, (uintptr_t)outside));
    assert(!netwasm_gc_holds(netwasm_gc_runtime, (uintptr_t)outside));

    /* Small objects, one per slot shape, and a large one: every range inside passes and every one that leaves stops. */
    const size_t sizes[] = {1, 8, 20, 24, 100, 3000, 100000};
    for (size_t index = 0; index < sizeof(sizes) / sizeof(sizes[0]); index++) {
        size_t bytes = sizes[index];
        void *allocation = NULL;
        assert(netwasm_gc_allocate(netwasm_gc_runtime, bytes, false, &allocation) == NETWASM_GC_OK);
        test_record(allocation, bytes, 1, NULL);
        unsigned char *object = allocation;
        root = (uintptr_t)object;
        assert(check(object, bytes) == NULL);
        assert(check(object + bytes - 1, 1) == NULL);
        assert(names(check(object, bytes + 1), past, bytes + 1, object));
        assert(names(check(object + bytes - 1, 2), past, 2, object + bytes - 1));
        assert(names(check(object + bytes - 1, SIZE_MAX), past, SIZE_MAX, object + bytes - 1));
        /* An address one past the end is still the object's, so an access there is past it. */
        assert(names(check(object + bytes, 1), past, 1, object + bytes));
        assert(netwasm_gc_holds(netwasm_gc_runtime, (uintptr_t)object));

        /* Rooted it survives; unrooted, its slot holds no object. A large object's memory goes back to the host. */
        netwasm_gc_collect(netwasm_gc_runtime);
        assert(check(object, bytes) == NULL);
        void *neighbor = NULL;
        assert(netwasm_gc_allocate(netwasm_gc_runtime, bytes, false, &neighbor) == NETWASM_GC_OK);
        test_record(neighbor, bytes, 1, NULL);
        root = 0;
        second_root = (uintptr_t)neighbor;
        netwasm_gc_collect(netwasm_gc_runtime);
        assert(check(neighbor, bytes) == NULL);
        if (bytes <= 3000) {
            assert(netwasm_gc_holds(netwasm_gc_runtime, (uintptr_t)object));
            assert(names(check(object, 1), none, 1, object));
        } else {
            assert(!netwasm_gc_holds(netwasm_gc_runtime, (uintptr_t)object));
        }
        second_root = 0;
    }
    netwasm_gc_destroy(netwasm_gc_runtime);
    return 0;
}
