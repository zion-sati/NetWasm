// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#ifndef NETWASM_RUNTIME_STARTUP_SNAPSHOT_H
#define NETWASM_RUNTIME_STARTUP_SNAPSHOT_H

/* What setup does that needs the host. While a startup snapshot is made it does nothing, and the instance that starts
 * from the snapshot does it. */
void runtime_start_instance(void);

/* Whether setup has left the host for later. Not there at all in a program built without a startup snapshot, which then
 * keeps no flag and no test of one. */
extern int runtime_waiting_for_host __attribute__((weak));

/* Null in a program whose native code never uses the environment (runtime_environment_publisher.c). */
extern void runtime_publish_environment(void) __attribute__((weak));

#endif
