// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#include "runtime_system_initializer.h"
#include "runtime_libc_initializer.h"
#include "runtime_startup_snapshot.h"

void runtime_initialize_system(void) {
    runtime_initialize_libc();
    runtime_start_instance();
}
