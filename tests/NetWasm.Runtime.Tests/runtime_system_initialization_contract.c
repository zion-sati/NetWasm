// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#include <assert.h>
#include "runtime_libc_initializer.h"
#include "runtime_startup_snapshot.h"
#include "runtime_system_initializer.h"

static unsigned libc_initializations;
static unsigned instance_starts;

void runtime_start_instance(void) {
    assert(libc_initializations == 1);
    ++instance_starts;
}

void runtime_initialize_libc(void) {
    assert(instance_starts == 0);
    ++libc_initializations;
}

int main(void) {
    runtime_initialize_system();
    assert(libc_initializations == 1);
    assert(instance_starts == 1);
    return 0;
}
