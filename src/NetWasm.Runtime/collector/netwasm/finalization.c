/* NetWasmGC for NetWasm (https://www.netwasm.com)
 * Copyright (c) 2026 Zion Sati
 * SPDX-License-Identifier: Apache-2.0
 */
#include "../../runtime_export.h"
#include "../collector_finalization.h"
#include "lifetime.h"

void collector_register_finalizer(
    void *object,
    NetWasmCollectorFinalizer finalizer,
    void *context,
    NetWasmCollectorFinalizer *previous,
    void **previous_context)
{
    netwasm_gc_register_finalizer(
        (uintptr_t)object,
        finalizer,
        context,
        previous,
        previous_context);
}

bool collector_has_pending_finalizers(void)
{
    return netwasm_gc_has_pending_finalizers();
}

/* Every call into a program checks whether a finalizer waits (runtime_run_queued_finalizers). The runtime's link exports this
 * function only so that the runtime policy can keep it out of that check: merged into it, it made every call slower. */
NETWASM_FINALIZATION_EXPORT("collector_invoke_finalizers")
int collector_invoke_finalizers(void)
{
    return netwasm_gc_invoke_finalizers();
}
