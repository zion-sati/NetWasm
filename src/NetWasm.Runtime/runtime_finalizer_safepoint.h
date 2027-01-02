// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#ifndef NETWASM_RUNTIME_FINALIZER_SAFEPOINT_H
#define NETWASM_RUNTIME_FINALIZER_SAFEPOINT_H

void runtime_run_queued_finalizers(void);
void runtime_wait_for_finalizers(void);

#endif
