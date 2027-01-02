// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

/* Built with the environment (NETWASM_TEST_ENVIRONMENT), as in a program whose native code uses it, and without it, where
 * nothing may be read and nothing may be called through the missing function; and each with the snapshot's own file and,
 * as in a program built without a snapshot, without it (NETWASM_TEST_NO_SNAPSHOT). */
#include <assert.h>
#include "runtime_startup_snapshot.h"

void startup_snapshot_begin(void);
void startup_snapshot_resume(void);
int startup_snapshot_waiting(void);

static unsigned environment_reads;

#ifdef NETWASM_TEST_ENVIRONMENT
#define EXPECTED_READS 1u
void runtime_publish_environment(void) {
    ++environment_reads;
}
#else
#define EXPECTED_READS 0u
#endif

int main(void) {
    /* Without a snapshot, setup reads the host itself and a resume has nothing to do. */
    runtime_start_instance();
    assert(environment_reads == EXPECTED_READS);
#ifndef NETWASM_TEST_NO_SNAPSHOT
    startup_snapshot_resume();
    assert(environment_reads == EXPECTED_READS);

    assert(startup_snapshot_waiting() == 0);

    /* While a snapshot is made, setup reads nothing; the first resume of the instance reads, once. */
    environment_reads = 0;
    startup_snapshot_begin();
    runtime_start_instance();
    assert(environment_reads == 0);
    /* An entry asks whether the resume is still to come: only where there is something to read. */
    assert(startup_snapshot_waiting() == (int)EXPECTED_READS);
    startup_snapshot_resume();
    assert(startup_snapshot_waiting() == 0);
    assert(environment_reads == EXPECTED_READS);
    startup_snapshot_resume();
    assert(environment_reads == EXPECTED_READS);
#endif
    return 0;
}
