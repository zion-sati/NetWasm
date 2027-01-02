// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#include <assert.h>
#include "runtime_environment_publisher.h"
#include "runtime_environment_reader.h"

static unsigned environment_reads;
static char *environment[] = {"APP_MODE=unit", 0};
extern char **__environ;

char **runtime_read_environment(void) {
    ++environment_reads;
    return environment;
}

int main(void) {
    runtime_publish_environment();
    assert(environment_reads == 1);
    assert(__environ == environment);
    return 0;
}
