// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The two C functions emmalloc's calloc and realloc call, for a program that links no C library with them.

#include <stddef.h>

__attribute__((weak)) void *memset(void *destination, int value, size_t count) {
  __asm__("local.get %0\nlocal.get %1\nlocal.get %2\nmemory.fill 0" ::"r"(destination), "r"(value), "r"(count));
  return destination;
}

__attribute__((weak)) void *memcpy(void *restrict destination, const void *restrict source, size_t count) {
  __asm__("local.get %0\nlocal.get %1\nlocal.get %2\nmemory.copy 0, 0" ::"r"(destination), "r"(source), "r"(count));
  return destination;
}
