// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#include "runtime_finalizer_safepoint.h"

#include "collector/collector_collection.h"
#include "collector/collector_finalization.h"

#include <assert.h>
#include <stdlib.h>

static int queued;
static int drains;
static int reentries;
static int rounds;

bool collector_has_pending_finalizers(void)
{
    return queued != 0;
}

int collector_invoke_finalizers(void)
{
    drains++;
    /* A finalizer that calls back into the module reaches another safepoint. */
    if (reentries > 0) {
        reentries--;
        runtime_run_queued_finalizers();
        runtime_wait_for_finalizers();
    }
    int ran = queued;
    /* A finalizer's collection queues more. */
    queued = rounds > 0 ? rounds-- : 0;
    return ran;
}

/* A safepoint never collects: allocation paces collections. */
void collector_collect(void)
{
    abort();
}

int main(void)
{
    runtime_run_queued_finalizers();
    assert(drains == 0);

    queued = 2;
    runtime_run_queued_finalizers();
    assert(drains == 1 && queued == 0);
    runtime_run_queued_finalizers();
    assert(drains == 1);

    queued = 1;
    reentries = 1;
    runtime_run_queued_finalizers();
    assert(drains == 2 && queued == 0 && reentries == 0);

    queued = 1;
    runtime_run_queued_finalizers();
    assert(drains == 3 && queued == 0);

    runtime_wait_for_finalizers();
    assert(drains == 3);
    /* A wait ends once none is due, and a finalizer that waits goes on at once. */
    queued = 1;
    rounds = 2;
    reentries = 1;
    runtime_wait_for_finalizers();
    assert(drains == 6 && queued == 0 && reentries == 0);
    return 0;
}
