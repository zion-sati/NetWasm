/* NetWasmGC for NetWasm (https://www.netwasm.com)
 * Copyright (c) 2026 Zion Sati
 * SPDX-License-Identifier: Apache-2.0
 */
#include "diagnostic_line.h"
#include "runtime_state.h"
#include "../collector_allocation.h"
#include "../collector_checked_access.h"
#include "../../runtime_standard_output.h"

#include <stdlib.h>

_Noreturn void collector_stop_access(const char *what, uintptr_t address, size_t bytes)
{
    char line[192];
    size_t at = append_text(line, 0, "NetWasm: managed code accessed ");
    at = append_text(line, at, what);
    at = append_text(line, at, ": ");
    at = append_number(line, at, bytes);
    at = append_text(line, at, " bytes at ");
    at = append_number(line, at, address);
    at = append_text(line, at, "\n");
    runtime_write_standard_output(2, line, at);
    abort();
}

void collector_check_access(uintptr_t address, size_t bytes)
{
    uintptr_t object = netwasm_gc_base(netwasm_gc_runtime, address);
    if (object == 0) {
        if (netwasm_gc_holds(netwasm_gc_runtime, address))
            collector_stop_access("collected memory that is no object", address, bytes);
        return;
    }
    NetWasmCollectorLayout layout;
    collector_object_layout((const void *)object, &layout);
    size_t size = layout.fixed_bytes + layout.element_count * layout.element_size;
    size_t offset = (size_t)(address - object);
    if (offset > size || bytes > size - offset)
        collector_stop_access("memory past an object's end", address, bytes);
}
