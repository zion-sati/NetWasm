/* NetWasmGC for NetWasm (https://www.netwasm.com)
 * Copyright (c) 2026 Zion Sati
 * SPDX-License-Identifier: Apache-2.0
 */
#ifndef NETWASM_COLLECTOR_CHECKED_ACCESS_H
#define NETWASM_COLLECTOR_CHECKED_ACCESS_H

#include <stddef.h>
#include <stdint.h>

/* Qualification (NETWASM_GC_STRESS) only: stops the program when managed code is about to access memory the
 * collector owns that is not all inside one live object: a freed object, a slot nothing took, or past an object's
 * end. Memory the collector does not own passes. */
void collector_check_access(uintptr_t address, size_t bytes);

/* Writes the line and stops. */
_Noreturn void collector_stop_access(const char *what, uintptr_t address, size_t bytes);

#endif
