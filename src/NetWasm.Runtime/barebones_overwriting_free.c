// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The free of barebones programs built with NetWasmOverwriteFreedMemory, as Debug builds are. It comes before emmalloc's own, which
// is weak, and overwrites what it frees: a program that goes on using a deleted object then reads values that stand out.

#include <stddef.h>

void *memset(void *destination, int value, size_t count);
size_t emmalloc_usable_size(void *memory);
void emmalloc_free(void *memory);

void free(void *memory) {
  if (memory != NULL) memset(memory, 0xDD, emmalloc_usable_size(memory));
  emmalloc_free(memory);
}
