// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#include "runtime_environment_publisher.h"
#include "runtime_environment_reader.h"

/* libc's environment storage, with libc's ordinary symbol aliases. A runtime pack links this file only into a program
 * whose native code uses it, through getenv or environ, so any other program neither reads the environment nor imports
 * it. libc's own definition, which a constructor would fill from WASI Preview 1, is not in the pack. */
char **__environ;
#ifdef __wasm__
extern char **environ __attribute__((weak, alias("__environ")));
extern char **_environ __attribute__((weak, alias("__environ")));
extern char **___environ __attribute__((weak, alias("__environ")));
#endif

void runtime_publish_environment(void)
{
    __environ = runtime_read_environment();
}
