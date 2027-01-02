// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#include "runtime_startup_snapshot.h"

void runtime_start_instance(void)
{
    if (runtime_publish_environment && !(&runtime_waiting_for_host && runtime_waiting_for_host)) {
        runtime_publish_environment();
    }
}
