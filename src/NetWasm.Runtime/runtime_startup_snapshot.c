// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

/* A startup snapshot is the memory that setup leaves behind, evaluated while the program is built and shipped as the
 * module's data. The build has no host, so what setup reads from one waits until an instance starts:
 *
 *   while building:  startup_snapshot_begin, then setup
 *   each instance:   startup_snapshot_resume, on every entry; only the first does anything
 *
 * A runtime pack links this file only into a program built with a snapshot. */
#include "runtime_export.h"
#include "runtime_startup_snapshot.h"

int runtime_waiting_for_host;

/* A program that reads nothing from the host has nothing to wait for: both functions are then empty, and its entries lose
 * their calls. */
NETWASM_EXPORT("startup_snapshot_begin")
void startup_snapshot_begin(void)
{
    if (runtime_publish_environment) {
        runtime_waiting_for_host = 1;
    }
}

NETWASM_EXPORT("startup_snapshot_resume")
void startup_snapshot_resume(void)
{
    if (runtime_publish_environment && runtime_waiting_for_host) {
        runtime_waiting_for_host = 0;
        runtime_publish_environment();
    }
}
